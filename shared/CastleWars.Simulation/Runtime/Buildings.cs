using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    public enum BuildingId
    {
        RoyalCastle = 0,
        Barracks = 1,
        ArcheryRange = 2,
        CavalryStables = 3,
        Academy = 5,
        Hospital = 6,
        Marketplace = 7,
        Embassy = 8,
        Blacksmith = 9,
        Watchtower = 10,
        Warehouse = 11,
        Farm = 12,
        LumberMill = 13,
        StoneQuarry = 14,
        IronMine = 15,
        GoldMine = 16,
        TrainingGrounds = 17,
        HeroHall = 18,
        AllianceCenter = 19,
        Tavern = 20,
        TradeCenter = 21,
        Prison = 22,
        CityWalls = 23,
        DefensiveTowers = 24,
        Treasury = 26,
        /// <summary>M10b (t101u): cottages that house the citizens. Several may stand.</summary>
        House = 27,
        /// <summary>M10b: a stone well that draws water. Several may stand.</summary>
        Well = 28,
        /// <summary>M10b: the water tower, one per city, a big water producer from keep level 5.</summary>
        WaterTower = 29,
        /// <summary>M10c (spec CASTLE_INTERIOR): a 1x1 cobbled road tile. Laid at once, many may be laid, no levels.</summary>
        Road = 30,
        /// <summary>M10c: a 1x1 decoration (a planter with a little tree). Laid at once, no levels.</summary>
        Decoration = 31
    }

    /// <summary>M10c footprint classes (spec/WORLD_GRID_SPEC.yaml CASTLE_INTERIOR.building_footprints).</summary>
    public enum FootprintClass { Road, Decoration, Small, Standard, Large, MainCastle }

    public enum ProductionCurve
    {
        /// <summary>base * level * growth^(level-1). Used by the live game's halls.</summary>
        Scaled = 0,
        /// <summary>base * level. Used by the live shrine's tickets, hero XP and shards.</summary>
        Linear = 1
    }

    public readonly struct ProductionRule
    {
        public readonly ResourceId Resource;
        public readonly decimal Base;
        public readonly decimal Growth;
        public readonly ProductionCurve Curve;

        public ProductionRule(ResourceId resource, decimal @base, decimal growth, ProductionCurve curve)
        {
            Resource = resource;
            Base = @base;
            Growth = growth;
            Curve = curve;
        }
    }

    /// <summary>
    /// One row of the per-level table. Cost and seconds are what it takes to REACH this level.
    /// Balance numbers are temporary. They use the live game's exponents where a hall existed there.
    /// </summary>
    public sealed class BuildingLevelSpec
    {
        public int Level { get; set; }
        public ResourceBag Cost { get; set; }
        public int Seconds { get; set; }
        public ResourceBag ProductionPerHour { get; set; }
        public int Power { get; set; }
        public int StorageBonus { get; set; }
        public int ProtectedBonus { get; set; }
    }

    public sealed class BuildingDefinition
    {
        public BuildingId Id { get; set; }
        public string Name { get; set; }
        public string Summary { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int MinCastleLevel { get; set; }
        public bool Unique { get; set; }
        /// <summary>How many of this hall one city may hold (1 for most; houses and wells may repeat, M10b).</summary>
        public int MaxCount { get; set; } = 1;
        /// <summary>M10c: the logical footprint class; Width/Height are always CityGrid.Footprint(class).</summary>
        public FootprintClass Footprint { get; set; } = FootprintClass.Standard;
        /// <summary>The highest level this kind reaches (30; roads and decorations stay at 1).</summary>
        public int TopLevel { get; set; } = BuildingCatalog.MaxLevel;
        /// <summary>Laid at once without a mason (roads, decorations).</summary>
        public bool Instant { get; set; }
        public string LegacyId { get; set; }
        /// <summary>The client has a bespoke procedural mesh for this building. Others use a labeled generic mesh.</summary>
        public bool BespokeMesh { get; set; }
        public int PowerWeight { get; set; }
        public ProductionRule[] Production { get; set; }
        public BuildingLevelSpec[] Levels { get; set; }
    }

    public static class BuildingCatalog
    {
        public const int MaxLevel = 30;
        public const string BalanceLabel = "temporary";

        private static readonly Dictionary<BuildingId, BuildingDefinition> ById = new Dictionary<BuildingId, BuildingDefinition>();

        public static IReadOnlyList<BuildingDefinition> All { get; private set; }

        static BuildingCatalog()
        {
            var defs = new List<BuildingDefinition>
            {
                Def(BuildingId.RoyalCastle, "Royal Castle", "The keep. Levels 1 to 25 still decide which troop tier the kingdom can field. The building itself continues to 30.", 3, 3, 1, "keep", true, 3,
                    new[] { Prod(ResourceId.Lumber, 6m, 1.05m, ProductionCurve.Scaled), Prod(ResourceId.Stone, 5m, 1.05m, ProductionCurve.Scaled) }, 100, 24, 60, 55, 0, 18),
                Def(BuildingId.Barracks, "Barracks", "Infantry are raised here. A ruined start can afford this hall or the archery range, not both.", 2, 2, 1, "barracks", false, 2,
                    Array.Empty<ProductionRule>(), 90, 55, 60, 40, 0, 16),
                Def(BuildingId.ArcheryRange, "Archery Range", "Archers are raised here. A ruined start can afford this range or the barracks, not both.", 2, 2, 1, "archeryRange", false, 2,
                    Array.Empty<ProductionRule>(), 85, 30, 55, 25, 0, 16),
                Def(BuildingId.CavalryStables, "Cavalry Stables", "Horses and heavy cavalry. The live game called this the stables.", 2, 2, 2, "stables", false, 2,
                    Array.Empty<ProductionRule>(), 110, 70, 80, 45, 10, 18),
                Def(BuildingId.Academy, "Academy", "Scholars study the economy, military and defense trees. Each research level needs the Academy at that level.", 2, 2, 3, null, false, 1,
                    Array.Empty<ProductionRule>(), 120, 20, 70, 60, 0, 20),
                Def(BuildingId.Hospital, "Hospital", "Six in ten fallen soldiers are carried home wounded, up to the beds here, and healed for a third of their training cost.", 2, 2, 4, null, false, 1,
                    Array.Empty<ProductionRule>(), 100, 60, 50, 40, 0, 18),
                Def(BuildingId.Marketplace, "Marketplace", "Market rates exist as a quote table. Nobody can trade yet.", 2, 2, 5, null, false, 1,
                    Array.Empty<ProductionRule>(), 130, 20, 60, 50, 0, 18),
                Def(BuildingId.Embassy, "Embassy", "Alliance diplomacy passes through here. Alliances need the online server.", 2, 2, 6, null, false, 1,
                    Array.Empty<ProductionRule>(), 150, 30, 80, 70, 0, 22),
                Def(BuildingId.Blacksmith, "Blacksmith", "Steel and equipment will be worked here. Steel is not produced yet.", 2, 2, 4, null, false, 1,
                    Array.Empty<ProductionRule>(), 110, 20, 40, 60, 30, 18),
                Def(BuildingId.Watchtower, "Watchtower", "Its riders scout keeps, towers and fortresses on the state map; from level 5 they count every soldier exactly.", 1, 1, 2, null, false, 1,
                    Array.Empty<ProductionRule>(), 70, 10, 40, 50, 0, 14),
                Def(BuildingId.Warehouse, "Warehouse", "Raises the storage cap and the amount of basic stock protected from a future raid.", 2, 2, 1, null, true, 1,
                    Array.Empty<ProductionRule>(), 70, 0, 60, 40, 0, 16),
                Def(BuildingId.Farm, "Farm", "Fields and pens. Food for the city, and later for the army.", 2, 2, 1, "farm", true, 1,
                    new[] { Prod(ResourceId.Food, 36m, 1.12m, ProductionCurve.Scaled) }, 80, 0, 30, 15, 0, 14),
                Def(BuildingId.LumberMill, "Lumber Mill", "River timber. The live game called this the lumber mill.", 2, 2, 1, "lumberMill", true, 1,
                    new[] { Prod(ResourceId.Lumber, 28m, 1.11m, ProductionCurve.Scaled) }, 80, 0, 10, 30, 0, 14),
                Def(BuildingId.StoneQuarry, "Stone Quarry", "Pale stone for walls and the keep. The live game called this the quarry.", 2, 2, 1, "quarry", true, 1,
                    new[] { Prod(ResourceId.Stone, 24m, 1.11m, ProductionCurve.Scaled) }, 80, 0, 40, 10, 0, 14),
                Def(BuildingId.IronMine, "Iron Mine", "New in the 3D rebuild. Iron is a building cost from level 6 upward.", 2, 2, 1, null, true, 1,
                    new[] { Prod(ResourceId.Ore, 22m, 1.11m, ProductionCurve.Scaled) }, 100, 10, 40, 40, 0, 16),
                Def(BuildingId.GoldMine, "Gold Mine", "Retired (t74u): gold coins are the premium currency and come from quests, the daily reward and events. Old mines stand but mint nothing, and no new mine can be dug.", 2, 2, 1, "goldMine", true, 1,
                    Array.Empty<ProductionRule>(), 90, 10, 50, 30, 0, 14),
                Def(BuildingId.TrainingGrounds, "Training Grounds", "Drill speed will live here. Troops cannot be trained yet.", 2, 2, 3, null, false, 1,
                    Array.Empty<ProductionRule>(), 90, 40, 50, 30, 0, 16),
                Def(BuildingId.HeroHall, "Hero Hall", "Summon heroes with tickets (80/17/3, legendary guaranteed by pull 30) and forge a custom legendary with a charter.", 2, 2, 2, "shrine", false, 2,
                    new[]
                    {
                        Prod(ResourceId.Tickets, 0.08m, 1m, ProductionCurve.Linear),
                        Prod(ResourceId.HeroXp, 14m, 1m, ProductionCurve.Linear),
                        Prod(ResourceId.Shards, 0.18m, 1m, ProductionCurve.Linear)
                    }, 110, 30, 40, 70, 0, 20),
                Def(BuildingId.AllianceCenter, "Alliance Center", "Help is organised here. Rallies, towers and territory are run from the state map. The hall itself is not built yet.", 2, 2, 6, null, false, 1,
                    Array.Empty<ProductionRule>(), 160, 40, 90, 80, 0, 24),
                Def(BuildingId.Tavern, "Tavern", "Rumours and recruits. No quest board is served from here yet.", 2, 2, 3, null, false, 1,
                    Array.Empty<ProductionRule>(), 80, 30, 50, 30, 0, 14),
                Def(BuildingId.TradeCenter, "Trade Center", "Caravans will leave from here. There is no caravan simulation.", 2, 2, 8, null, false, 1,
                    Array.Empty<ProductionRule>(), 180, 20, 100, 80, 10, 24),
                Def(BuildingId.Prison, "Prison", "Captured commanders will be held here. Capture is not implemented.", 2, 2, 7, null, false, 1,
                    Array.Empty<ProductionRule>(), 120, 20, 60, 90, 0, 20),
                Def(BuildingId.CityWalls, "City Walls", "The live game's walls. They will matter again when combat exists.", 3, 2, 1, "walls", false, 2,
                    Array.Empty<ProductionRule>(), 70, 20, 40, 140, 0, 18),
                Def(BuildingId.DefensiveTowers, "Defensive Towers", "Towers on the curtain wall. They do not shoot in this build.", 1, 1, 5, null, false, 2,
                    Array.Empty<ProductionRule>(), 90, 10, 30, 80, 10, 16),
                Def(BuildingId.Treasury, "Treasury", "The purse of the kingdom. It does not mint gold; the mine and the castle tax do that.", 2, 2, 4, null, false, 1,
                    Array.Empty<ProductionRule>(), 150, 10, 40, 60, 0, 18),
                // M10b (t101u): water and the people who drink it
                Def(BuildingId.House, "House", "A timber cottage for a family. Every house raises the population the city can shelter; citizens eat food and drink water.", 1, 1, 1, null, true, 1,
                    Array.Empty<ProductionRule>(), 40, 10, 30, 10, 0, 10),
                Def(BuildingId.Well, "Well", "A stone well with a bucket and windlass. Draws water for the citizens and the army.", 1, 1, 1, null, true, 1,
                    new[] { Prod(ResourceId.Water, 30m, 1.11m, ProductionCurve.Scaled) }, 30, 0, 20, 30, 0, 10),
                Def(BuildingId.WaterTower, "Water Tower", "A timber tank on a stone tower, its pump wheel turning. A large water supply for a growing city.", 2, 2, 5, null, true, 1,
                    new[] { Prod(ResourceId.Water, 90m, 1.12m, ProductionCurve.Scaled) }, 120, 20, 80, 90, 20, 18),
                // M10c: roads and decorations on the 4 m interior grid
                Def(BuildingId.Road, "Road", "A cobbled road tile. Lay them to join your halls; carriers keep to the roads.", 1, 1, 1, null, false, 0,
                    Array.Empty<ProductionRule>(), 0, 0, 0, 6, 0, 1),
                Def(BuildingId.Decoration, "Planter", "A stone planter with a little tree. For the look of the place.", 1, 1, 1, null, false, 0,
                    Array.Empty<ProductionRule>(), 0, 0, 10, 10, 0, 1)
            };
            foreach (var d in defs)
            {
                if (d.Id == BuildingId.House) d.MaxCount = Population.MaxHouses;
                else if (d.Id == BuildingId.Well) d.MaxCount = Population.MaxWells;
                else if (d.Id == BuildingId.Road) { d.MaxCount = CityGrid.MaxRoads; d.TopLevel = 1; d.Instant = true; d.Unique = false; }
                else if (d.Id == BuildingId.Decoration) { d.MaxCount = CityGrid.MaxDecorations; d.TopLevel = 1; d.Instant = true; d.Unique = false; }
                // M10c: the logical footprint comes from the spec class, never from the model's size
                d.Footprint = CityGrid.ClassOf(d.Id);
                var f = CityGrid.Footprint(d.Footprint);
                d.Width = f.w; d.Height = f.h;
            }

            All = defs;
            for (int i = 0; i < defs.Count; i++)
            {
                ById[defs[i].Id] = defs[i];
            }
        }

        /// <summary>Buildings that stay in the ledger for old saves but can no longer be placed.</summary>
        public static bool Retired(BuildingId id) => id == BuildingId.GoldMine;

        public static BuildingDefinition Get(BuildingId id)
        {
            BuildingDefinition def;
            if (!ById.TryGetValue(id, out def))
            {
                throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown building.");
            }
            return def;
        }

        public static bool TryGet(string key, out BuildingDefinition def)
        {
            def = null;
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }
            for (int i = 0; i < All.Count; i++)
            {
                if (string.Equals(All[i].Id.ToString(), key, StringComparison.OrdinalIgnoreCase)
                    || (All[i].LegacyId != null && string.Equals(All[i].LegacyId, key, StringComparison.OrdinalIgnoreCase)))
                {
                    def = All[i];
                    return true;
                }
            }
            return false;
        }

        public static BuildingLevelSpec Level(BuildingId id, int level)
        {
            if (level < 1 || level > MaxLevel)
            {
                throw new ArgumentOutOfRangeException(nameof(level), level, "Building levels run from 1 to 30.");
            }
            return Get(id).Levels[level - 1];
        }

        public static int Power(BuildingId id, int level)
        {
            if (level <= 0)
            {
                return 0;
            }
            return Level(id, level).Power;
        }

        /// <summary>
        /// Six visual stages. The live keep had five paintings across levels 1–25.
        /// Stage 6 is the new band for levels 26–30. Stage 0 is an unbuilt plot or a scaffold.
        /// </summary>
        public static int VisualStage(int level)
        {
            if (level <= 0) return 0;
            if (level <= 5) return 1;
            if (level <= 10) return 2;
            if (level <= 15) return 3;
            if (level <= 20) return 4;
            if (level <= 25) return 5;
            return 6;
        }

        public static int QueueSlotsForCastleLevel(int castleLevel)
        {
            if (castleLevel < 1)
            {
                castleLevel = 1;
            }
            int slots = 1;
            if (castleLevel >= 10) slots++;
            if (castleLevel >= 20) slots++;
            return slots;
        }

        public static decimal StorageCap(ResourceId resource, int castleLevel, int warehouseLevel, int heroHallLevel)
        {
            if (castleLevel < 1) castleLevel = 1;
            if (warehouseLevel < 0) warehouseLevel = 0;
            if (heroHallLevel < 0) heroHallLevel = 0;
            if (resource == ResourceId.Tickets) return 999m;
            if (resource == ResourceId.HeroXp) return 800m + heroHallLevel * 600m;
            if (resource == ResourceId.Shards) return 40m + heroHallLevel * 35m;
            decimal castle = 1800m + castleLevel * 900m + castleLevel * castleLevel * 140m;
            // t75u: storage keeps pace with the steep costs past the starter band, so every level stays reachable
            double grow = castleLevel <= UpgradeRules.StarterBand ? 1.0 : Math.Pow(1.20, castleLevel - UpgradeRules.StarterBand);
            return decimal.Round(castle * (decimal)grow, 0) + warehouseLevel * 2500m;
        }

        public static decimal ProtectedAmount(ResourceId resource, int warehouseLevel)
        {
            if (!ResourceIds.IsProtectable(resource) || warehouseLevel <= 0)
            {
                return 0m;
            }
            return warehouseLevel * 400m;
        }

        public static decimal RaidableAmount(decimal stored, decimal protectedAmount)
        {
            decimal safe = protectedAmount;
            if (safe < 0m) safe = 0m;
            decimal left = stored - safe;
            return left < 0m ? 0m : left;
        }

        public static decimal ProductionPerHour(ProductionRule rule, int level)
        {
            if (level <= 0)
            {
                return 0m;
            }
            if (rule.Curve == ProductionCurve.Linear)
            {
                return decimal.Round(rule.Base * level, 4, MidpointRounding.AwayFromZero);
            }
            double scaled = (double)rule.Base * level * Math.Pow((double)rule.Growth, level - 1);
            return decimal.Round((decimal)scaled, 4, MidpointRounding.AwayFromZero);
        }

        private static ProductionRule Prod(ResourceId resource, decimal @base, decimal growth, ProductionCurve curve)
        {
            return new ProductionRule(resource, @base, growth, curve);
        }

        private static BuildingDefinition Def(
            BuildingId id,
            string name,
            string summary,
            int width,
            int height,
            int minCastle,
            string legacyId,
            bool bespoke,
            int powerWeight,
            ProductionRule[] production,
            int gold,
            int food,
            int wood,
            int stone,
            int iron,
            int seconds)
        {
            var def = new BuildingDefinition
            {
                Id = id,
                Name = name,
                Summary = summary,
                Width = width,
                Height = height,
                MinCastleLevel = minCastle,
                Unique = true,
                LegacyId = legacyId,
                BespokeMesh = bespoke,
                PowerWeight = powerWeight,
                Production = production ?? Array.Empty<ProductionRule>(),
                Levels = new BuildingLevelSpec[MaxLevel]
            };
            for (int level = 1; level <= MaxLevel; level++)
            {
                def.Levels[level - 1] = MakeLevel(def, level, gold, food, wood, stone, iron, seconds);
            }
            return def;
        }

        private static BuildingLevelSpec MakeLevel(BuildingDefinition def, int level, int gold, int food, int wood, int stone, int iron, int seconds)
        {
            double n = level;
            int ironCost = RoundInt(iron * Math.Pow(n, 1.70));
            if (level >= 6)
            {
                ironCost += RoundInt(12 * Math.Pow(n, 1.45));
            }
            // four materials only (t68u): the old gold price is folded half into lumber and half into stone
            // t75u: past the starter band every level costs a growing premium on top of the power curve
            double steep = UpgradeRules.CostFactor(def.Id, level);
            var cost = ResourceBag.Of(
                (ResourceId.Food, RoundInt(food * Math.Pow(n, 1.50) * steep)),
                (ResourceId.Lumber, RoundInt((wood + gold * 0.5) * Math.Pow(n, 1.62) * steep)),
                (ResourceId.Stone, RoundInt((stone + gold * 0.5) * Math.Pow(n, 1.66) * steep)),
                (ResourceId.Ore, RoundInt(ironCost * steep)));
            // M10b (t101u): water joins the bill from level 3 (mortar and thirsty masons); levels 1-2 stay as before
            if (level >= 3 && def.Id != BuildingId.Well && def.Id != BuildingId.WaterTower)
                cost = cost.Set(ResourceId.Water, RoundInt((food + wood * 0.4) * 0.45 * Math.Pow(n, 1.50) * steep));
            int time = Math.Max(20, RoundInt(seconds * Math.Pow(n, 2.65) * UpgradeRules.TimeFactor(level)));
            var production = new ResourceBag();
            for (int i = 0; i < def.Production.Length; i++)
            {
                var rule = def.Production[i];
                production = production.Set(rule.Resource, ProductionPerHour(rule, level));
            }
            int storage = def.Id == BuildingId.Warehouse ? level * 2500 : 0;
            int protect = def.Id == BuildingId.Warehouse ? level * 400 : 0;
            int power = RoundInt(20 * Math.Pow(level, 1.35) * def.PowerWeight);
            return new BuildingLevelSpec
            {
                Level = level,
                Cost = cost,
                Seconds = time,
                ProductionPerHour = production,
                Power = power,
                StorageBonus = storage,
                ProtectedBonus = protect
            };
        }

        private static int RoundInt(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// Upgrade rules (t75u): no hall may rise above the Royal Castle, the castle needs named halls at set levels before it
    /// can rise, and costs climb steeply once a lord leaves the starter band (levels 1-6 keep their old prices so the
    /// starter chain stays tuned).
    /// </summary>
    public static class UpgradeRules
    {
        public const int StarterBand = 6;

        /// <summary>Cost multiplier for reaching <paramref name="level"/>: 1 up to level 6, then 16 % compounding per level
        /// (22 % for the castle itself). Level 10 costs about 1.8×, level 20 about 8×, level 30 about 35× the old curve.</summary>
        public static double CostFactor(BuildingId id, int level)
        {
            if (level <= StarterBand) return 1.0;
            return Math.Pow(id == BuildingId.RoyalCastle ? 1.22 : 1.16, level - StarterBand);
        }

        /// <summary>Build-time multiplier: 8 % compounding past level 6.</summary>
        public static double TimeFactor(int level) => level <= StarterBand ? 1.0 : Math.Pow(1.08, level - StarterBand);

        private static readonly (BuildingId kind, int level)[][] Early =
        {
            new (BuildingId, int)[0],                                                                   // 0 (unused)
            new (BuildingId, int)[0],                                                                   // 1: repair the ruin
            new[] { (BuildingId.Farm, 1), (BuildingId.LumberMill, 1) },                                 // 2
            new[] { (BuildingId.Farm, 2), (BuildingId.StoneQuarry, 1), (BuildingId.Barracks, 1) },      // 3
            new[] { (BuildingId.IronMine, 1), (BuildingId.Academy, 1), (BuildingId.Warehouse, 1) },     // 4
            new[] { (BuildingId.LumberMill, 3), (BuildingId.Hospital, 1), (BuildingId.Barracks, 2) },   // 5
            new[] { (BuildingId.Farm, 4), (BuildingId.Warehouse, 3), (BuildingId.Barracks, 3) },        // 6
        };

        /// <summary>The halls (and their levels) the Royal Castle needs before it can be raised to <paramref name="target"/>.</summary>
        public static IReadOnlyList<(BuildingId kind, int level)> CastleNeeds(int target)
        {
            if (target < Early.Length) return target < 0 ? Early[0] : Early[target];
            var list = new List<(BuildingId, int)>
            {
                (BuildingId.Warehouse, target - 2), (BuildingId.CityWalls, target - 2), (BuildingId.Farm, target - 2),
                (BuildingId.LumberMill, target - 2), (BuildingId.StoneQuarry, target - 2),
                (BuildingId.Barracks, target - 3), (BuildingId.IronMine, target - 3)
            };
            if (target >= 10) { list.Add((BuildingId.Academy, target - 4)); list.Add((BuildingId.Hospital, target - 4)); }
            if (target >= 15) { list.Add((BuildingId.Watchtower, target - 6)); list.Add((BuildingId.Blacksmith, target - 6)); }
            if (target >= 20) { list.Add((BuildingId.DefensiveTowers, target - 8)); list.Add((BuildingId.TrainingGrounds, target - 8)); }
            return list;
        }

        /// <summary>Human line for missing castle needs, e.g. "Farm level 4, Warehouse level 3".</summary>
        public static string Describe(IEnumerable<(BuildingId kind, int level)> needs)
        {
            var parts = new List<string>();
            foreach (var n in needs) parts.Add(BuildingCatalog.Get(n.kind).Name + " level " + n.level);
            return string.Join(", ", parts);
        }
    }
}
