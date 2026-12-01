using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    public sealed class ArmyStack
    {
        public string UnitId { get; set; }
        public int Tier { get; set; }
        public int Count { get; set; }

        public ArmyStack Copy()
        {
            return new ArmyStack { UnitId = UnitId, Tier = Tier, Count = Count };
        }
    }

    public sealed class TrainingOrder
    {
        public Guid Id { get; set; }
        public string UnitId { get; set; }
        public int Tier { get; set; }
        public int Count { get; set; }
        public BuildingId Hall { get; set; }
        public DateTimeOffset FinishesAt { get; set; }
    }

    /// <summary>
    /// Infantry and archers only. Other classes stay in the catalog for later halls.
    /// Orders in one hall run one after another. Finish times are absolute, so offline
    /// completion is a single pass, not a simulated clock.
    /// </summary>
    public static class TrainingRules
    {
        public const int MaxCount = 200;

        public static bool IsDrillClass(UnitClass cls)
        {
            return cls == UnitClass.Infantry || cls == UnitClass.Ranged || cls == UnitClass.Cavalry || cls == UnitClass.Spear;
        }

        public static int QueueSlots(int hallLevel)
        {
            if (hallLevel < 1) return 0;
            int slots = 1 + hallLevel / 5;
            if (slots > 3) slots = 3;
            return slots;
        }

        public static int DurationSeconds(UnitDefinition unit, int count, int hallLevel)
        {
            if (count < 1) count = 1;
            double speed = 1d + Math.Max(0, hallLevel - 1) * 0.07d;
            return Math.Max(3, (int)Math.Round(unit.TrainSeconds * count / speed, MidpointRounding.AwayFromZero));
        }

        public static DateTimeOffset ScheduleFinish(IReadOnlyList<TrainingOrder> hallQueue, DateTimeOffset now, int seconds)
        {
            var tail = now;
            if (hallQueue != null)
            {
                for (int i = 0; i < hallQueue.Count; i++)
                {
                    if (hallQueue[i].FinishesAt > tail) tail = hallQueue[i].FinishesAt;
                }
            }
            return tail.AddSeconds(seconds);
        }

        public static List<TrainingOrder> Due(IReadOnlyList<TrainingOrder> orders, DateTimeOffset now)
        {
            var due = new List<TrainingOrder>();
            if (orders == null) return due;
            for (int i = 0; i < orders.Count; i++)
            {
                if (orders[i].FinishesAt <= now) due.Add(orders[i]);
            }
            due.Sort((a, b) =>
            {
                int time = a.FinishesAt.CompareTo(b.FinishesAt);
                return time != 0 ? time : a.Id.CompareTo(b.Id);
            });
            return due;
        }
    }

    public static class MarchMath
    {
        public static double Distance(int x, int y)
        {
            return Math.Sqrt(x * (double)x + y * (double)y);
        }

        /// <summary>Seconds from the player's castle at region (0, 0). The slowest company sets the pace.</summary>
        public static int TravelSeconds(double distance, float slowestSpeed)
        {
            if (slowestSpeed < 0.05f) slowestSpeed = 0.05f;
            if (distance < 0d) distance = 0d;
            return Math.Max(20, (int)Math.Round(distance / slowestSpeed * 10d, MidpointRounding.AwayFromZero));
        }

        public static float SlowestSpeed(IReadOnlyList<ArmyStack> stacks)
        {
            float slowest = 99f;
            bool any = false;
            if (stacks == null) return 0.5f;
            for (int i = 0; i < stacks.Count; i++)
            {
                UnitDefinition unit;
                if (!UnitCatalog.TryGet(stacks[i].UnitId, out unit)) continue;
                var stats = UnitMath.Effective(unit, stacks[i].Tier, Terrain.Plains);
                if (stats.Speed < slowest) slowest = stats.Speed;
                any = true;
            }
            return any ? slowest : 0.5f;
        }
    }

    public sealed class NpcCamp
    {
        public string CampId { get; set; }
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public Terrain Terrain { get; set; }
        public int Level { get; set; }
        public List<ArmyStack> Troops { get; set; }
    }

    public static class NpcCamps
    {
        public static IReadOnlyList<NpcCamp> ForNewCity()
        {
            // M11: the camps fly the Ash Standard's black pennants (names only; the camp ids saved games use are unchanged)
            return new List<NpcCamp>
            {
                Camp("broken-toll", "Ash Standard at the Broken Toll", 8, 2, Terrain.Plains, 1, Stack("swordsman", 1, 2)),
                Camp("ash-camp", "Ash Standard War Camp", 14, 10, Terrain.Hills, 2, Stack("spearman", 1, 6), Stack("archer", 1, 4)),
                Camp("river-watch", "Ash Standard River Watch", -6, 16, Terrain.Forest, 3, Stack("archer", 1, 10), Stack("cavalry", 1, 4), Stack("swordsman", 1, 6))
            };
        }

        public static ResourceBag VictoryLoot(int level)
        {
            if (level < 1) level = 1;
            return ResourceBag.Of(
                (ResourceId.Gold, 5 + level * 5),
                (ResourceId.Food, 20 + level * 10),
                (ResourceId.Lumber, 10 * level),
                (ResourceId.HeroXp, 15 * level));
        }

        private static NpcCamp Camp(string id, string name, int x, int y, Terrain terrain, int level, params ArmyStack[] troops)
        {
            return new NpcCamp
            {
                CampId = id,
                Name = name,
                X = x,
                Y = y,
                Terrain = terrain,
                Level = level,
                Troops = new List<ArmyStack>(troops)
            };
        }

        private static ArmyStack Stack(string unitId, int tier, int count)
        {
            return new ArmyStack { UnitId = unitId, Tier = tier, Count = count };
        }
    }
}
