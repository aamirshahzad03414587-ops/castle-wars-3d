using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    /// <summary>
    /// M15: stop the masons (part of the cost comes back), tear a hall down (the keep and the halls the keep stands on
    /// are protected), and move a hall to another plot under the same grid, footprint and rotation rules as placing one.
    /// The same code runs on the server and in the offline realm.
    /// </summary>
    public static partial class CityEngine
    {
        /// <summary>The share of the level's cost that comes back when the work is cancelled.</summary>
        public const decimal CancelRefundShare = 0.5m;

        /// <summary>What cancelling the work on <paramref name="building"/> would return (half its level's cost, rounded down).</summary>
        public static ResourceBag CancelRefund(PlacedBuilding building)
        {
            var spec = BuildingCatalog.Level(building.Kind, Math.Min(building.Level + 1, BuildingCatalog.Get(building.Kind).TopLevel));
            var bag = new ResourceBag();
            foreach (var e in spec.Cost.Entries()) bag = bag.Set(e.Id, decimal.Floor(e.Amount * CancelRefundShare));
            return bag;
        }

        /// <summary>
        /// Stops the work on a hall. An upgrade stops at the level it had; a new hall is taken down again; the keep (and a
        /// starter hall in its last repair seconds) goes back to a ruin. Half the level's cost returns to the stores.
        /// </summary>
        public static ActionResult CancelWork(CityState city, Guid id, DateTimeOffset now)
        {
            var settled = Settle(city, now);
            var building = Find(settled.State, id);
            if (building == null) return Fail(settled, RuleCodes.NotFound, "That building is not in your city.");
            if (!building.FinishesAt.HasValue || building.FinishesAt.Value <= now) return Fail(settled, RuleCodes.NotBusy, "No masons are at work here.");
            var def = BuildingCatalog.Get(building.Kind);
            var refund = CancelRefund(building);
            double left = (building.FinishesAt.Value - now).TotalSeconds;
            string message;
            if (building.Level >= 1)
            {
                building.FinishesAt = null;
                message = "Work on level " + (building.Level + 1) + " stopped. The " + def.Name + " stays at level " + building.Level + ".";
            }
            else if (building.Kind == BuildingId.RoyalCastle || left <= RepairSeconds)
            {
                building.FinishesAt = null;
                message = "The repair stopped. The " + def.Name + " is a ruin again.";
            }
            else
            {
                settled.State.Buildings.Remove(building);
                message = "The " + def.Name + " is taken down before it was finished. The plot is free.";
            }
            settled.State.Resources = settled.State.Resources.Add(refund);
            return new ActionResult
            {
                Ok = true, Code = "", Message = message + " " + RefundLine(refund) + " returned to the stores.",
                // a negative spend: the ledger records the refund as a gain
                State = settled.State, Accrued = settled.Accrued, Spent = new ResourceBag().Subtract(refund)
            };
        }

        /// <summary>"" when the hall may be torn down or moved, else a RuleCodes value with the reason.</summary>
        public static string ProtectedBy(CityState city, PlacedBuilding building, bool moving, out string message)
        {
            message = "";
            var def = BuildingCatalog.Get(building.Kind);
            if (building.Kind == BuildingId.RoyalCastle)
            {
                message = moving ? "The Royal Castle stands where the city was founded." : "The Royal Castle cannot be torn down.";
                return RuleCodes.Protected;
            }
            if (moving) return "";
            int castle = CastleLevel(city);
            int others = 0;
            foreach (var b in city.Buildings) if (b.Id != building.Id && b.Kind == building.Kind && b.Level > others) others = b.Level;
            for (int level = castle; level >= 2; level--)
            {
                foreach (var need in UpgradeRules.CastleNeeds(level))
                {
                    if (need.kind != building.Kind || building.Level < 1 || others >= need.level) continue;
                    message = "The Royal Castle at level " + castle + " stands on this " + def.Name + " (it needs " + def.Name + " level " + need.level + ").";
                    return RuleCodes.Protected;
                }
            }
            return "";
        }

        /// <summary>Tears a hall down. Nothing is refunded; the keep and the halls it stands on are protected; busy halls are cancelled first.</summary>
        public static ActionResult Demolish(CityState city, Guid id, DateTimeOffset now)
        {
            var settled = Settle(city, now);
            var building = Find(settled.State, id);
            if (building == null) return Fail(settled, RuleCodes.NotFound, "That building is not in your city.");
            string rule = ProtectedBy(settled.State, building, false, out var why);
            if (rule.Length > 0) return Fail(settled, rule, why);
            if (building.FinishesAt.HasValue && building.FinishesAt.Value > now) return Fail(settled, RuleCodes.Busy, "Masons are at work here: cancel the work first.");
            var def = BuildingCatalog.Get(building.Kind);
            settled.State.Buildings.Remove(building);
            return new ActionResult
            {
                Ok = true, Code = "", Message = "The " + def.Name + " is torn down. The plot is free.",
                State = settled.State, Accrued = settled.Accrued, Spent = new ResourceBag()
            };
        }

        /// <summary>Moves a hall (with its level and any work in progress) to a new anchor and rotation. Free; the keep stays.</summary>
        public static ActionResult Move(CityState city, Guid id, int x, int y, int rotation, DateTimeOffset now)
        {
            var settled = Settle(city, now);
            var building = Find(settled.State, id);
            if (building == null) return Fail(settled, RuleCodes.NotFound, "That building is not in your city.");
            string rule = ProtectedBy(settled.State, building, true, out var why);
            if (rule.Length > 0) return Fail(settled, rule, why);
            if (!CityGrid.ValidRotation(rotation)) return Fail(settled, RuleCodes.BadRotation, "Turn a hall by 90 degrees at a time.");
            var def = BuildingCatalog.Get(building.Kind);
            string ground = CheckGround(settled.State, def, x, y, rotation, building.Id);
            if (ground.Length > 0) return Fail(settled, ground, GroundMessage(ground));
            building.X = x;
            building.Y = y;
            building.Rotation = rotation;
            building.LegacyX = null;
            building.LegacyY = null;
            return new ActionResult
            {
                Ok = true, Code = "", Message = "The " + def.Name + " now stands on its new plot.",
                State = settled.State, Accrued = settled.Accrued, Spent = new ResourceBag()
            };
        }

        private static string RefundLine(ResourceBag bag)
        {
            var parts = new List<string>();
            foreach (var e in bag.Entries()) if (e.Amount > 0) parts.Add(e.Amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " " + ResourceIds.Key(e.Id));
            return parts.Count == 0 ? "Nothing" : string.Join(", ", parts);
        }
    }
}
