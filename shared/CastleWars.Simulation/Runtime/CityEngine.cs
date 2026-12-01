using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    public static class RuleCodes
    {
        public const string UnknownBuilding = "unknown_building";
        public const string Duplicate = "duplicate_building";
        public const string OutOfBounds = "out_of_bounds";
        public const string Overlap = "overlap";
        public const string Prerequisites = "prerequisites";
        public const string CannotAfford = "insufficient_resources";
        public const string QueueFull = "queue_full";
        public const string Busy = "busy";
        public const string MaxLevel = "max_level";
        public const string NotFound = "not_found";
        public const string AboveCastle = "above_castle";
        public const string CastleNeeds = "castle_needs";
        /// <summary>M10c: the footprint would stand on water (the river through the grounds).</summary>
        public const string Terrain = "terrain";
        /// <summary>M10c: only 0, 90, 180 and 270 degrees.</summary>
        public const string BadRotation = "bad_rotation";
        /// <summary>M10c: the grounds are already as large as they get, or the keep is too low for the next ring.</summary>
        public const string LandLocked = "land_locked";
        /// <summary>M15: the Royal Castle, or a hall the castle's current level stands on, may not be torn down or moved.</summary>
        public const string Protected = "protected";
        /// <summary>M15: cancel needs masons at work.</summary>
        public const string NotBusy = "not_busy";
    }

    public sealed class PlacedBuilding
    {
        public Guid Id { get; set; }
        public BuildingId Kind { get; set; }
        public int Level { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public DateTimeOffset? FinishesAt { get; set; }
        /// <summary>M10c: 0, 90, 180 or 270 degrees. The logical footprint turns with it; the anchor (X, Y) stays the min corner.</summary>
        public int Rotation { get; set; }
        /// <summary>M10c: the tile on the old 24x24 grid before the 128-frame migration (null for halls placed since). Rollback only.</summary>
        public int? LegacyX { get; set; }
        public int? LegacyY { get; set; }

        public PlacedBuilding Copy()
        {
            return new PlacedBuilding
            {
                Id = Id,
                Kind = Kind,
                Level = Level,
                X = X,
                Y = Y,
                FinishesAt = FinishesAt,
                Rotation = Rotation,
                LegacyX = LegacyX,
                LegacyY = LegacyY
            };
        }
    }

    /// <summary>
    /// A troop stack used only by the upkeep formula. This build does not store troops.
    /// </summary>
    public sealed class TroopStack
    {
        public string UnitId { get; set; }
        public int Tier { get; set; }
        public int Count { get; set; }
    }

    public sealed class CityState
    {
        public List<PlacedBuilding> Buildings { get; set; }
        public ResourceBag Resources { get; set; }
        public DateTimeOffset LastResourceAt { get; set; }
        public List<TroopStack> Troops { get; set; }
        /// <summary>M10b: when food and water both ran dry (null while either store holds any). Drives desertion.</summary>
        public DateTimeOffset? StarvedSince { get; set; }
        /// <summary>M10c: the side of the square of buildable land (32 at the start, up to 128 via land unlocks), centred in the 128 frame.</summary>
        public int GridSize { get; set; } = CityGrid.StartSize;
        /// <summary>M10c: 1 = the old 24x24 coordinates, 2 = the 128-tile frame (CityGrid.Version).</summary>
        public int GridVersion { get; set; } = CityGrid.Version;
        internal int DesertedPending;

        public CityState Clone()
        {
            var buildings = new List<PlacedBuilding>(Buildings.Count);
            for (int i = 0; i < Buildings.Count; i++)
            {
                buildings.Add(Buildings[i].Copy());
            }
            var troops = new List<TroopStack>(Troops.Count);
            for (int i = 0; i < Troops.Count; i++)
            {
                var troop = Troops[i];
                troops.Add(new TroopStack { UnitId = troop.UnitId, Tier = troop.Tier, Count = troop.Count });
            }
            return new CityState
            {
                Buildings = buildings,
                Resources = Resources,
                LastResourceAt = LastResourceAt,
                Troops = troops,
                StarvedSince = StarvedSince,
                GridSize = GridSize,
                GridVersion = GridVersion
            };
        }
    }

    public sealed class SettleResult
    {
        public CityState State { get; set; }
        public ResourceBag Accrued { get; set; }
        /// <summary>M10b: soldiers who deserted during this settle (both stores empty past the grace period).</summary>
        public int Deserted { get; set; }
    }

    public sealed class ActionResult
    {
        public bool Ok { get; set; }
        public string Code { get; set; }
        public string Message { get; set; }
        public CityState State { get; set; }
        public ResourceBag Accrued { get; set; }
        public ResourceBag Spent { get; set; }
    }

    public sealed class BuildOption
    {
        public BuildingId Kind { get; set; }
        public string Name { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public ResourceBag Cost { get; set; }
        public int Seconds { get; set; }
        public bool Available { get; set; }
        public string BlockCode { get; set; }
        public string BlockMessage { get; set; }
        public bool BespokeMesh { get; set; }
        /// <summary>M10c: road, decoration, small, standard, large or main (CityGrid.ClassName).</summary>
        public string Footprint { get; set; }
        public int MaxCount { get; set; } = 1;
        /// <summary>Roads and decorations are laid at once and do not take a mason.</summary>
        public bool Instant { get; set; }
    }

    /// <summary>
    /// Pure city rules. The server loads a city, calls this, and writes the result back.
    /// Offline time is one closed-form pass between real timestamps. Cities are not simulated while nobody is looking.
    /// </summary>
    public static partial class CityEngine
    {
        public static CityState CreateNew(DateTimeOffset now)
        {
            return new CityState
            {
                LastResourceAt = now,
                Resources = StarterResources(),
                Troops = new List<TroopStack>(),
                Buildings = new List<PlacedBuilding>
                {
                    new PlacedBuilding
                    {
                        Id = Guid.NewGuid(),
                        Kind = BuildingId.RoyalCastle,
                        // a ruin: level 0 produces nothing and unlocks nothing until it is repaired to level 1
                        Level = 0,
                        X = CityGrid.CastleX,
                        Y = CityGrid.CastleY,
                        FinishesAt = null
                    },
                    // M11 (Last Banner T01/T05, §3): a burned farm and two roofless cottages stand by the ruin; the first two
                    // lessons repair them (5 s each) before the keep itself
                    Damaged(BuildingId.Farm, StarterFarmX, StarterFarmY),
                    Damaged(BuildingId.House, StarterHouseX, StarterHouseY),
                    Damaged(BuildingId.House, StarterHouseX, StarterHouseY - 2)
                }
            };
        }

        /// <summary>M11: where a new city's damaged farm (2x2) and two cottages (1x1) stand, west and east of the keep.</summary>
        public const int StarterFarmX = 57, StarterFarmY = 61, StarterHouseX = 68, StarterHouseY = 63;
        /// <summary>M11: repairing a damaged starter hall takes this long (Last Banner T02: "a 5 s repair").</summary>
        public const int RepairSeconds = 5;

        private static PlacedBuilding Damaged(BuildingId kind, int x, int y) =>
            new PlacedBuilding { Id = Guid.NewGuid(), Kind = kind, Level = 0, X = x, Y = y, FinishesAt = null };

        /// <summary>M11: a hall standing damaged (level 0, no masons at work). Only a new city's starter farm and cottage
        /// are ever like this; the ruined keep is the Royal Castle's own level 0 and is not counted here.</summary>
        public static bool IsDamaged(PlacedBuilding b) => b.Kind != BuildingId.RoyalCastle && b.Level == 0 && !b.FinishesAt.HasValue;

        public static CityState CreateNew(DateTimeOffset now, Guid castleId)
        {
            var city = CreateNew(now);
            city.Buildings[0].Id = castleId;
            return city;
        }

        /// <summary>
        /// Starter-only purse for a level-0 ruin (t68u/t70u): enough to repair the keep (level 1 costs
        /// 24 food, 110 lumber, 105 stone) with a little slack; the oath reward then pays for the first farm and mill.
        /// No gold, no troops, no heroes, no tickets: the first commander comes from Progress (one ticket).
        /// </summary>
        public static ResourceBag StarterResources()
        {
            return ResourceBag.Of(
                (ResourceId.Food, 120m),
                (ResourceId.Lumber, 150m),
                (ResourceId.Stone, 120m),
                (ResourceId.Ore, 60m),
                (ResourceId.Water, 150m));
        }

        public static SettleResult Settle(CityState city, DateTimeOffset now)
        {
            var state = city.Clone();
            CityGrid.Migrate(state);
            var before = state.Resources;
            if (now <= state.LastResourceAt)
            {
                // no time to accrue, but a timer a speed-up moved to "now" still finishes
                for (int i = 0; i < state.Buildings.Count; i++)
                {
                    var b = state.Buildings[i];
                    if (b.FinishesAt.HasValue && b.FinishesAt.Value <= now) Complete(b);
                }
                return new SettleResult { State = state, Accrued = new ResourceBag() };
            }

            var events = new List<PlacedBuilding>();
            for (int i = 0; i < state.Buildings.Count; i++)
            {
                var building = state.Buildings[i];
                if (building.FinishesAt.HasValue && building.FinishesAt.Value <= now)
                {
                    events.Add(building);
                }
            }
            events.Sort(CompareEvents);

            DateTimeOffset cursor = state.LastResourceAt;
            for (int i = 0; i < events.Count; i++)
            {
                DateTimeOffset at = events[i].FinishesAt.Value;
                if (at < cursor)
                {
                    at = cursor;
                }
                if (at > cursor)
                {
                    Accrue(state, cursor, at);
                    cursor = at;
                }
                Complete(events[i]);
            }
            if (cursor < now)
            {
                Accrue(state, cursor, now);
            }
            state.LastResourceAt = now;
            return new SettleResult
            {
                State = state,
                Accrued = state.Resources.Subtract(before),
                Deserted = state.DesertedPending
            };
        }

        public static ActionResult Place(CityState city, Guid id, BuildingId kind, int x, int y, DateTimeOffset now) => Place(city, id, kind, x, y, now, 0);

        /// <summary>
        /// Places a hall (M10c): the logical footprint (turned by <paramref name="rotation"/>) must sit inside the unlocked land,
        /// off the river and off every other footprint. The same rule runs on the server and in the offline realm.
        /// </summary>
        public static ActionResult Place(CityState city, Guid id, BuildingId kind, int x, int y, DateTimeOffset now, int rotation)
        {
            var settled = Settle(city, now);
            BuildingDefinition def;
            try
            {
                def = BuildingCatalog.Get(kind);
            }
            catch (ArgumentOutOfRangeException)
            {
                return Fail(settled, RuleCodes.UnknownBuilding, "That building is not in the ledger.");
            }
            if (BuildingCatalog.Retired(kind))
            {
                return Fail(settled, RuleCodes.UnknownBuilding, def.Name + " is retired: gold now comes from quests, the daily reward and events.");
            }
            if (kind == BuildingId.RoyalCastle || CountKind(settled.State, kind) >= def.MaxCount)
            {
                return Fail(settled, RuleCodes.Duplicate, "You already have a " + def.Name + ".");
            }
            if (!CityGrid.ValidRotation(rotation))
            {
                return Fail(settled, RuleCodes.BadRotation, "Turn a hall by 90 degrees at a time.");
            }
            string ground = CheckGround(settled.State, def, x, y, rotation, Guid.Empty);
            if (ground.Length > 0)
            {
                return Fail(settled, ground, GroundMessage(ground));
            }
            int castleLevel = CastleLevel(settled.State);
            if (castleLevel < def.MinCastleLevel)
            {
                return Fail(settled, RuleCodes.Prerequisites, castleLevel == 0
                    ? "The keep is still a ruin. Repair the Royal Castle to level 1 first."
                    : def.Name + " needs the Royal Castle at level " + def.MinCastleLevel + ". Yours is " + castleLevel + ".");
            }
            if (!def.Instant && QueueUsed(settled.State, now) >= BuildingCatalog.QueueSlotsForCastleLevel(castleLevel))
            {
                return Fail(settled, RuleCodes.QueueFull, "Every mason is already at work.");
            }
            var spec = BuildingCatalog.Level(kind, 1);
            if (!settled.State.Resources.CanAfford(spec.Cost))
            {
                return Fail(settled, RuleCodes.CannotAfford, "The stores cannot cover that.");
            }
            var spentFrom = settled.State.Resources;
            settled.State.Resources = settled.State.Resources.Spend(spec.Cost);
            settled.State.Buildings.Add(new PlacedBuilding
            {
                Id = id,
                Kind = kind,
                Level = def.Instant ? 1 : 0,
                X = x,
                Y = y,
                Rotation = rotation,
                FinishesAt = def.Instant ? (DateTimeOffset?)null : now.AddSeconds(spec.Seconds)
            });
            return new ActionResult
            {
                Ok = true,
                Code = string.Empty,
                Message = string.Empty,
                State = settled.State,
                Accrued = settled.Accrued,
                Spent = spentFrom.Subtract(settled.State.Resources)
            };
        }

        public static ActionResult Upgrade(CityState city, Guid id, DateTimeOffset now)
        {
            var settled = Settle(city, now);
            PlacedBuilding building = Find(settled.State, id);
            if (building == null)
            {
                return Fail(settled, RuleCodes.NotFound, "That building is not in your city.");
            }
            if (building.FinishesAt.HasValue && building.FinishesAt.Value > now)
            {
                return Fail(settled, RuleCodes.Busy, "Masons are already working here.");
            }
            if (building.Level >= BuildingCatalog.Get(building.Kind).TopLevel)
            {
                var top = BuildingCatalog.Get(building.Kind);
                return Fail(settled, RuleCodes.MaxLevel, top.TopLevel < BuildingCatalog.MaxLevel ? top.Name + " has no levels to raise." : "This building has reached level 30.");
            }
            int castleLevel = CastleLevel(settled.State);
            string rule = RankBlock(settled.State, building, out var rankMessage);
            if (rule.Length > 0)
            {
                return Fail(settled, rule, rankMessage);
            }
            if (QueueUsed(settled.State, now) >= BuildingCatalog.QueueSlotsForCastleLevel(castleLevel))
            {
                return Fail(settled, RuleCodes.QueueFull, "Every mason is already at work.");
            }
            var spec = BuildingCatalog.Level(building.Kind, building.Level + 1);
            if (!settled.State.Resources.CanAfford(spec.Cost))
            {
                return Fail(settled, RuleCodes.CannotAfford, "The stores cannot cover that.");
            }
            var spentFrom = settled.State.Resources;
            settled.State.Resources = settled.State.Resources.Spend(spec.Cost);
            // M11: a damaged starter hall is patched up in moments, not built from scratch
            building.FinishesAt = now.AddSeconds(IsDamaged(building) ? RepairSeconds : spec.Seconds);
            return new ActionResult
            {
                Ok = true,
                Code = string.Empty,
                Message = string.Empty,
                State = settled.State,
                Accrued = settled.Accrued,
                Spent = spentFrom.Subtract(settled.State.Resources)
            };
        }

        /// <summary>
        /// The rank rules for raising <paramref name="building"/> one level (t75u): a hall never rises above the Royal
        /// Castle, and the castle needs its listed halls first. Returns "" when allowed, else a RuleCodes value.
        /// </summary>
        public static string RankBlock(CityState city, PlacedBuilding building, out string message)
        {
            message = "";
            int next = building.Level + 1;
            int castle = CastleLevel(city);
            if (building.Kind != BuildingId.RoyalCastle)
            {
                // M11: repairing a damaged starter hall (back to level 1) is allowed beside the ruined keep
                if (IsDamaged(building)) return "";
                if (next > castle)
                {
                    message = "No hall may stand above the Royal Castle: raise the castle to level " + next + " first.";
                    return RuleCodes.AboveCastle;
                }
                return "";
            }
            var missing = MissingForCastle(city, next);
            if (missing.Count > 0)
            {
                message = "The Royal Castle needs " + UpgradeRules.Describe(missing) + " before level " + next + ".";
                return RuleCodes.CastleNeeds;
            }
            return "";
        }

        /// <summary>Castle needs for <paramref name="target"/> that the city does not meet yet.</summary>
        public static List<(BuildingId kind, int level)> MissingForCastle(CityState city, int target)
        {
            var missing = new List<(BuildingId, int)>();
            foreach (var need in UpgradeRules.CastleNeeds(target))
            {
                int have = 0;
                foreach (var b in city.Buildings) if (b.Kind == need.kind && b.Level > have) have = b.Level;
                if (have < need.level) missing.Add(need);
            }
            return missing;
        }

        public static IReadOnlyList<BuildOption> BuildOptions(CityState settledCity, DateTimeOffset now)
        {
            int castleLevel = CastleLevel(settledCity);
            bool queueFull = QueueUsed(settledCity, now) >= BuildingCatalog.QueueSlotsForCastleLevel(castleLevel);
            var options = new List<BuildOption>(BuildingCatalog.All.Count);
            for (int i = 0; i < BuildingCatalog.All.Count; i++)
            {
                var def = BuildingCatalog.All[i];
                if (def.Id == BuildingId.RoyalCastle || BuildingCatalog.Retired(def.Id))
                {
                    continue;
                }
                var spec = BuildingCatalog.Level(def.Id, 1);
                string code = string.Empty;
                string message = string.Empty;
                bool available = true;
                if (CountKind(settledCity, def.Id) >= def.MaxCount)
                {
                    available = false;
                    code = RuleCodes.Duplicate;
                    message = def.MaxCount > 1 ? "The city has room for " + def.MaxCount + " of these." : "You already have a " + def.Name + ".";
                }
                else if (castleLevel < def.MinCastleLevel)
                {
                    available = false;
                    code = RuleCodes.Prerequisites;
                    message = castleLevel == 0 ? "Repair the ruined keep (Royal Castle level 1) first." : def.Name + " needs the Royal Castle at level " + def.MinCastleLevel + ".";
                }
                else if (queueFull && !def.Instant)
                {
                    available = false;
                    code = RuleCodes.QueueFull;
                    message = "Every mason is already at work.";
                }
                else if (!settledCity.Resources.CanAfford(spec.Cost))
                {
                    available = false;
                    code = RuleCodes.CannotAfford;
                    message = "The stores cannot cover that.";
                }
                options.Add(new BuildOption
                {
                    Kind = def.Id,
                    Name = def.Name,
                    Width = def.Width,
                    Height = def.Height,
                    Cost = spec.Cost,
                    Seconds = spec.Seconds,
                    Available = available,
                    BlockCode = code,
                    BlockMessage = message,
                    BespokeMesh = def.BespokeMesh,
                    Footprint = CityGrid.ClassName(def.Footprint),
                    MaxCount = def.MaxCount,
                    Instant = def.Instant
                });
            }
            return options;
        }

        public static int QueueUsed(CityState city, DateTimeOffset now)
        {
            int used = 0;
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                var finish = city.Buildings[i].FinishesAt;
                if (finish.HasValue && finish.Value > now)
                {
                    used++;
                }
            }
            return used;
        }

        public static int CastleLevel(CityState city)
        {
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                if (city.Buildings[i].Kind == BuildingId.RoyalCastle)
                {
                    return city.Buildings[i].Level;
                }
            }
            return 1;
        }

        public static int WarehouseLevel(CityState city)
        {
            return LevelOf(city, BuildingId.Warehouse);
        }

        public static int HeroHallLevel(CityState city)
        {
            return LevelOf(city, BuildingId.HeroHall);
        }

        public static int CityPower(CityState city)
        {
            int power = 0;
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                power += BuildingCatalog.Power(city.Buildings[i].Kind, city.Buildings[i].Level);
            }
            return power;
        }

        public static ResourceBag ProductionPerHour(CityState city)
        {
            var total = new ResourceBag();
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                var building = city.Buildings[i];
                if (building.Level <= 0)
                {
                    continue;
                }
                var spec = BuildingCatalog.Level(building.Kind, building.Level);
                total = total.Add(spec.ProductionPerHour);
            }
            return total;
        }

        public static decimal FoodUpkeepPerHour(IReadOnlyList<TroopStack> troops)
        {
            if (troops == null || troops.Count == 0)
            {
                return 0m;
            }
            decimal food = 0m;
            for (int i = 0; i < troops.Count; i++)
            {
                var stack = troops[i];
                if (stack.Count <= 0)
                {
                    continue;
                }
                UnitDefinition unit;
                if (!UnitCatalog.TryGet(stack.UnitId, out unit))
                {
                    continue;
                }
                int tier = stack.Tier < 1 ? 1 : stack.Tier;
                decimal tierScale = 1m + (tier - 1) * 0.18m;
                food += stack.Count * unit.UpkeepPerHour * tierScale;
            }
            return decimal.Round(food, 4, MidpointRounding.AwayFromZero);
        }

        /// <summary>Whether the kind's logical footprint fits the starting land at (x, y) (bounds only).</summary>
        public static bool FootprintFits(BuildingId kind, int x, int y) => FootprintFits(kind, x, y, CityGrid.StartSize, 0);

        public static bool FootprintFits(BuildingId kind, int x, int y, int gridSize, int rotation)
        {
            var def = BuildingCatalog.Get(kind);
            var size = CityGrid.Rotated(def.Width, def.Height, rotation);
            return CityGrid.InPlay(gridSize, x, y, size.w, size.h);
        }

        /// <summary>The logical tile rectangle a placed hall owns (anchor at the min corner, rotation applied).</summary>
        public static (int x, int y, int w, int h) TilesOf(PlacedBuilding b)
        {
            var def = BuildingCatalog.Get(b.Kind);
            var size = CityGrid.Rotated(def.Width, def.Height, b.Rotation);
            return (b.X, b.Y, size.w, size.h);
        }

        /// <summary>"" when the footprint may stand there, else out_of_bounds, terrain or overlap.</summary>
        public static string CheckGround(CityState city, BuildingDefinition def, int x, int y, int rotation, Guid ignore)
        {
            var size = CityGrid.Rotated(def.Width, def.Height, rotation);
            int grid = city.GridVersion >= CityGrid.Version ? city.GridSize : CityGrid.StartSize;
            if (!CityGrid.InPlay(grid, x, y, size.w, size.h)) return RuleCodes.OutOfBounds;
            if (!CityGrid.Buildable(x, y, size.w, size.h)) return RuleCodes.Terrain;
            if (OverlapsAny(city, x, y, size.w, size.h, ignore)) return RuleCodes.Overlap;
            return "";
        }

        private static string GroundMessage(string code)
        {
            if (code == RuleCodes.OutOfBounds) return "That plot is outside your land.";
            if (code == RuleCodes.Terrain) return "Nothing can stand in the river.";
            return "That ground is taken.";
        }

        /// <summary>M10c: turns a hall in place by a quarter turn. The turned footprint must still fit and be free.</summary>
        public static ActionResult Rotate(CityState city, Guid id, int rotation, DateTimeOffset now)
        {
            var settled = Settle(city, now);
            var building = Find(settled.State, id);
            if (building == null) return Fail(settled, RuleCodes.NotFound, "That building is not in your city.");
            if (!CityGrid.ValidRotation(rotation)) return Fail(settled, RuleCodes.BadRotation, "Turn a hall by 90 degrees at a time.");
            var def = BuildingCatalog.Get(building.Kind);
            string ground = CheckGround(settled.State, def, building.X, building.Y, rotation, building.Id);
            if (ground.Length > 0) return Fail(settled, ground, GroundMessage(ground));
            building.Rotation = rotation;
            return new ActionResult { Ok = true, Code = "", Message = "", State = settled.State, Accrued = settled.Accrued, Spent = new ResourceBag() };
        }

        /// <summary>M10c: buys the next ring of land (16 tiles wider), if the keep is high enough and the stores can pay.</summary>
        public static ActionResult UnlockLand(CityState city, DateTimeOffset now)
        {
            var settled = Settle(city, now);
            int next = settled.State.GridSize + CityGrid.UnlockStep;
            if (settled.State.GridSize >= CityGrid.MaxSize) return Fail(settled, RuleCodes.LandLocked, "Your grounds already reach the edge of the valley.");
            int need = CityGrid.UnlockKeepLevel(next);
            if (CastleLevel(settled.State) < need) return Fail(settled, RuleCodes.LandLocked, "The next ring of land needs the Royal Castle at level " + need + ".");
            var cost = CityGrid.UnlockCost(next);
            if (!settled.State.Resources.CanAfford(cost)) return Fail(settled, RuleCodes.CannotAfford, "The stores cannot cover that.");
            var spentFrom = settled.State.Resources;
            settled.State.Resources = settled.State.Resources.Spend(cost);
            settled.State.GridSize = next;
            return new ActionResult { Ok = true, Code = "", Message = "Your grounds now span " + next + " x " + next + " tiles.", State = settled.State, Accrued = settled.Accrued, Spent = spentFrom.Subtract(settled.State.Resources) };
        }

        public static bool FootprintsOverlap(int ax, int ay, int aw, int ah, int bx, int by, int bw, int bh)
        {
            return ax < bx + bw && ax + aw > bx && ay < by + bh && ay + ah > by;
        }

        private static int LevelOf(CityState city, BuildingId kind)
        {
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                if (city.Buildings[i].Kind == kind)
                {
                    return city.Buildings[i].Level;
                }
            }
            return 0;
        }

        /// <summary>
        /// Closed-form accrual between two instants (M10b): production (scaled down while food or water is empty)
        /// minus what citizens and troops eat and drink. The span is split where a store runs dry, so the penalty
        /// starts exactly then. Troops desert only after both stores have been empty for the grace period.
        /// </summary>
        private static void Accrue(CityState state, DateTimeOffset from, DateTimeOffset to)
        {
            for (int guard = 0; guard < 4 && from < to; guard++)
            {
                var end = AccrueSpan(state, from, to);
                from = end;
            }
        }

        private static DateTimeOffset AccrueSpan(CityState state, DateTimeOffset from, DateTimeOffset to)
        {
            var rate = ProductionPerHour(state);
            decimal eat = Population.FoodPerHour(state);
            decimal drink = Population.WaterPerHour(state);
            bool foodEmpty = state.Resources[ResourceId.Food] <= 0m && rate[ResourceId.Food] * Population.Factor(true, state.Resources[ResourceId.Water] <= 0m) < eat;
            bool waterEmpty = state.Resources[ResourceId.Water] <= 0m && rate[ResourceId.Water] * Population.Factor(state.Resources[ResourceId.Food] <= 0m, true) < drink;
            decimal factor = Population.Factor(foodEmpty, waterEmpty);
            decimal foodNet = rate[ResourceId.Food] * factor - eat;
            decimal waterNet = rate[ResourceId.Water] * factor - drink;

            // the first moment a store that is still full runs dry ends this span
            DateTimeOffset end = to;
            if (!foodEmpty && foodNet < 0m) end = Earlier(end, from, state.Resources[ResourceId.Food] / -foodNet);
            if (!waterEmpty && waterNet < 0m) end = Earlier(end, from, state.Resources[ResourceId.Water] / -waterNet);
            if (end <= from) end = to;

            decimal hours = (decimal)(end - from).TotalHours;
            int castle = CastleLevel(state);
            int warehouse = WarehouseLevel(state);
            int heroHall = HeroHallLevel(state);
            var resources = state.Resources;
            for (int i = 0; i < ResourceIds.All.Length; i++)
            {
                var id = ResourceIds.All[i];
                decimal perHour = rate[id];
                if (ResourceIds.IsMaterial(id)) perHour *= factor;
                if (id == ResourceId.Food) perHour -= eat;
                if (id == ResourceId.Water) perHour -= drink;
                if (perHour == 0m) continue;
                decimal gain = decimal.Round(perHour * hours, 2, MidpointRounding.AwayFromZero);
                decimal next = resources[id] + gain;
                if (end < to && (id == ResourceId.Food || id == ResourceId.Water) && next < 0.01m) next = 0m;
                if (next < 0m) next = 0m;
                decimal cap = BuildingCatalog.StorageCap(id, castle, warehouse, heroHall);
                if (next > cap) next = cap;
                resources = resources.Set(id, next);
            }
            state.Resources = resources;

            // desertion: both stores empty for longer than the grace period
            bool bothDry = resources[ResourceId.Food] <= 0m && resources[ResourceId.Water] <= 0m;
            if (!bothDry) state.StarvedSince = null;
            else
            {
                if (!state.StarvedSince.HasValue) state.StarvedSince = foodEmpty && waterEmpty ? from : end;
                var graceEnd = state.StarvedSince.Value + Population.DesertionGrace;
                var start = from > graceEnd ? from : graceEnd;
                if (end > start && Population.TroopCount(state.Troops) > 0)
                {
                    double h = (end - start).TotalHours;
                    double fraction = 1 - Math.Pow(1 - Population.DesertionPerHour, h);
                    state.DesertedPending += Population.Desert(state.Troops, fraction);
                }
            }
            return end;
        }

        private static DateTimeOffset Earlier(DateTimeOffset current, DateTimeOffset from, decimal hours)
        {
            if (hours <= 0m) return from;
            double h = (double)hours;
            if (h > 1e6) return current;
            var at = from.AddHours(h);
            return at < current ? at : current;
        }

        private static void Complete(PlacedBuilding building)
        {
            if (!building.FinishesAt.HasValue)
            {
                return;
            }
            int next = building.Level + 1;
            if (next > BuildingCatalog.MaxLevel)
            {
                next = BuildingCatalog.MaxLevel;
            }
            building.Level = next;
            building.FinishesAt = null;
        }

        private static int CompareEvents(PlacedBuilding a, PlacedBuilding b)
        {
            int time = a.FinishesAt.Value.CompareTo(b.FinishesAt.Value);
            if (time != 0)
            {
                return time;
            }
            return a.Id.CompareTo(b.Id);
        }

        private static ActionResult Fail(SettleResult settled, string code, string message)
        {
            return new ActionResult
            {
                Ok = false,
                Code = code,
                Message = message,
                State = settled.State,
                Accrued = settled.Accrued,
                Spent = new ResourceBag()
            };
        }

        public static int CountKind(CityState city, BuildingId kind)
        {
            int n = 0;
            for (int i = 0; i < city.Buildings.Count; i++) if (city.Buildings[i].Kind == kind) n++;
            return n;
        }

        private static bool ContainsKind(CityState city, BuildingId kind)
        {
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                if (city.Buildings[i].Kind == kind)
                {
                    return true;
                }
            }
            return false;
        }

        private static PlacedBuilding Find(CityState city, Guid id)
        {
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                if (city.Buildings[i].Id == id)
                {
                    return city.Buildings[i];
                }
            }
            return null;
        }

        private static bool OverlapsAny(CityState city, int x, int y, int width, int height, Guid ignore)
        {
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                var other = city.Buildings[i];
                if (other.Id == ignore)
                {
                    continue;
                }
                var t = TilesOf(other);
                if (FootprintsOverlap(x, y, width, height, t.x, t.y, t.w, t.h))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
