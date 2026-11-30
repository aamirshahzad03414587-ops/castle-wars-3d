using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    /// <summary>
    /// Kingdom rules carried from the live game: 1,000 castles to a state,
    /// and a weekend war that opens Friday 18:00 UTC for 48 hours.
    /// </summary>
    public static class KingdomRules
    {
        public const int DefaultCastleCap = 1000;

        private static readonly string[] StateNames =
        {
            "Ember March",
            "River Crown",
            "Ashen Holt",
            "Goldwater",
            "High Cairn",
            "Mourne Reach",
            "Lantern Vale",
            "Iron Orchard"
        };

        public static string StateIdFor(int sequence)
        {
            return "state-" + sequence.ToString("000");
        }

        public static string StateName(int sequence)
        {
            if (sequence < 1) sequence = 1;
            string baseName = StateNames[(sequence - 1) % StateNames.Length];
            int cycle = (sequence - 1) / StateNames.Length;
            return cycle > 0 ? baseName + " " + (cycle + 1) : baseName;
        }

        public static StateAssignment AssignCastle(IReadOnlyList<StateSlot> states, int cap)
        {
            int limit = Math.Max(1, cap);
            var sorted = new List<StateSlot>();
            if (states != null)
            {
                for (int i = 0; i < states.Count; i++) sorted.Add(states[i].Copy());
            }
            sorted.Sort((a, b) => a.Sequence.CompareTo(b.Sequence));

            StateSlot open = null;
            for (int i = sorted.Count - 1; i >= 0; i--)
            {
                var slot = sorted[i];
                int slotLimit = Math.Min(slot.Cap, limit);
                if (slot.Status == "open" && slot.CastleCount < slotLimit)
                {
                    open = slot;
                    break;
                }
            }

            if (open != null)
            {
                int count = open.CastleCount + 1;
                string status = count >= limit ? "full" : "open";
                var next = new List<StateSlot>(sorted.Count);
                for (int i = 0; i < sorted.Count; i++)
                {
                    var slot = sorted[i];
                    if (slot.Id == open.Id)
                    {
                        next.Add(new StateSlot
                        {
                            Id = slot.Id,
                            Sequence = slot.Sequence,
                            CastleCount = count,
                            Cap = limit,
                            Status = status
                        });
                    }
                    else
                    {
                        next.Add(slot);
                    }
                }
                return new StateAssignment
                {
                    StateId = open.Id,
                    Sequence = open.Sequence,
                    OpenedNew = false,
                    States = next
                };
            }

            int sequence = sorted.Count == 0 ? 1 : sorted[sorted.Count - 1].Sequence + 1;
            var created = new StateSlot
            {
                Id = StateIdFor(sequence),
                Sequence = sequence,
                CastleCount = 1,
                Cap = limit,
                Status = limit <= 1 ? "full" : "open"
            };
            sorted.Add(created);
            return new StateAssignment
            {
                StateId = created.Id,
                Sequence = sequence,
                OpenedNew = true,
                States = sorted
            };
        }
    }

    public sealed class StateSlot
    {
        public string Id { get; set; }
        public int Sequence { get; set; }
        public int CastleCount { get; set; }
        public int Cap { get; set; }
        public string Status { get; set; }

        public StateSlot Copy()
        {
            return new StateSlot
            {
                Id = Id,
                Sequence = Sequence,
                CastleCount = CastleCount,
                Cap = Cap,
                Status = Status
            };
        }
    }

    public sealed class StateAssignment
    {
        public string StateId { get; set; }
        public int Sequence { get; set; }
        public bool OpenedNew { get; set; }
        public List<StateSlot> States { get; set; }
    }

    public sealed class WarWindowConfig
    {
        public int StartWeekday { get; set; }
        public int StartHourUtc { get; set; }
        public int DurationHours { get; set; }

        public static WarWindowConfig Default()
        {
            return new WarWindowConfig
            {
                StartWeekday = 5,
                StartHourUtc = 18,
                DurationHours = 48
            };
        }
    }

    public readonly struct WarWindowState
    {
        public readonly bool Open;
        public readonly DateTimeOffset StartsAt;
        public readonly DateTimeOffset EndsAt;
        public readonly string Key;

        public WarWindowState(bool open, DateTimeOffset startsAt, DateTimeOffset endsAt, string key)
        {
            Open = open;
            StartsAt = startsAt;
            EndsAt = endsAt;
            Key = key;
        }
    }

    public readonly struct CrossStateRuling
    {
        public readonly bool Allowed;
        public readonly bool WindowOpen;
        public readonly string Reason;

        public CrossStateRuling(bool allowed, bool windowOpen, string reason)
        {
            Allowed = allowed;
            WindowOpen = windowOpen;
            Reason = reason;
        }
    }

    public static class WarWindow
    {
        public static WarWindowState Evaluate(DateTimeOffset now)
        {
            return Evaluate(now, WarWindowConfig.Default());
        }

        public static WarWindowState Evaluate(DateTimeOffset now, WarWindowConfig config)
        {
            if (config == null) config = WarWindowConfig.Default();
            int hours = config.DurationHours;
            if (hours < 1) hours = 1;
            if (hours > 7 * 24) hours = 7 * 24;
            var duration = TimeSpan.FromHours(hours);
            DateTimeOffset start = WeekdayStart(now, config.StartWeekday, config.StartHourUtc);
            DateTimeOffset end = start + duration;
            if (now >= start && now < end)
            {
                return new WarWindowState(true, start, end, start.ToUnixTimeMilliseconds().ToString());
            }
            DateTimeOffset next = start.AddDays(7);
            return new WarWindowState(false, next, next + duration, next.ToUnixTimeMilliseconds().ToString());
        }

        public static CrossStateRuling Judge(string attackerStateId, string defenderStateId, DateTimeOffset now)
        {
            var window = Evaluate(now);
            if (attackerStateId == defenderStateId)
            {
                return new CrossStateRuling(true, window.Open, "same-state");
            }
            if (!window.Open)
            {
                return new CrossStateRuling(false, false, "The kingdoms are at peace. Cross-state marches open with the weekend war.");
            }
            return new CrossStateRuling(true, true, "war-window");
        }

        private static DateTimeOffset WeekdayStart(DateTimeOffset now, int weekday, int hour)
        {
            DateTimeOffset utc = now.ToUniversalTime();
            var midnight = new DateTimeOffset(utc.Year, utc.Month, utc.Day, hour, 0, 0, TimeSpan.Zero);
            int day = (int)midnight.DayOfWeek;
            int delta = (day - weekday + 7) % 7;
            DateTimeOffset start = midnight.AddDays(-delta);
            if (start > utc)
            {
                start = start.AddDays(-7);
            }
            return start;
        }
    }

    public static class Reinforcements
    {
        /// <summary>Live rule: a keep houses keepLevel × 20 visiting soldiers, and never fewer than 15.</summary>
        public static int Cap(int keepLevel)
        {
            return Math.Max(15, keepLevel * 20);
        }
    }

    public static class Cosmetics
    {
        public const bool AffectsStats = false;

        public static int PowerAdjustment(string castleSkinId, string legionSkinId)
        {
            return 0;
        }
    }
}
