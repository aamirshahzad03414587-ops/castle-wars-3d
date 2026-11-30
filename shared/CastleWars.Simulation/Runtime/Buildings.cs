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
        SiegeWorkshop = 4,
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
        Harbor = 25,
        Treasury = 26
    }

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
                    new[] { Prod(ResourceId.Gold, 30m, 1.05m, ProductionCurve.Scaled) }, 100, 24, 60, 55, 0, 18),
                Def(BuildingId.Barracks, "Barracks", "Infantry are raised here. A ruined start can afford this hall or the archery range, not both.", 2, 2, 1, "barracks", false, 2,
                    Array.Empty<ProductionRule>(), 90, 55, 60, 40, 0, 16),
                Def(BuildingId.ArcheryRange, "Archery Range", "Archers are raised here. A ruined start can afford this range or the barracks, not both.", 2, 2, 1, "archeryRange", false, 2,
                    Array.Empty<ProductionRule>(), 85, 30, 55, 25, 0, 16),
                Def(BuildingId.CavalryStables, "Cavalry Stables", "Horses and heavy cavalry. The live game called this the stables.", 2, 2, 2, "stables", false, 2,
                    Array.Empty<ProductionRule>(), 110, 70, 80, 45, 10, 18),
                Def(BuildingId.SiegeWorkshop, "Siege Workshop", "Rams, engines and towers. Replaces the live game's habit of building rams from the walls.", 2, 2, 4, null, false, 2,
                    Array.Empty<ProductionRule>(), 140, 40, 110, 80, 20, 22),
                Def(BuildingId.Academy, "Academy", "The future home of the research tree. No branch can be researched yet.", 2, 2, 3, null, false, 1,
                    Array.Empty<ProductionRule>(), 120, 20, 70, 60, 0, 20),
                Def(BuildingId.Hospital, "Hospital", "Wounded soldiers will recover here. There is no casualty system yet.", 2, 2, 4, null, false, 1,
                    Array.Empty<ProductionRule>(), 100, 60, 50, 40, 0, 18),
                Def(BuildingId.Marketplace, "Marketplace", "Market rates exist as a quote table. Nobody can trade yet.", 2, 2, 5, null, false, 1,
                    Array.Empty<ProductionRule>(), 130, 20, 60, 50, 0, 18),
                Def(BuildingId.Embassy, "Embassy", "Alliance diplomacy will pass through here. Alliances are not implemented.", 2, 2, 6, null, false, 1,
                    Array.Empty<ProductionRule>(), 150, 30, 80, 70, 0, 22),
                Def(BuildingId.Blacksmith, "Blacksmith", "Steel and equipment will be worked here. Steel is not produced yet.", 2, 2, 4, null, false, 1,
                    Array.Empty<ProductionRule>(), 110, 20, 40, 60, 30, 18),
                Def(BuildingId.Watchtower, "Watchtower", "Scouting will start from this tower. The map is not implemented.", 1, 1, 2, null, false, 1,
                    Array.Empty<ProductionRule>(), 70, 10, 40, 50, 0, 14),
                Def(BuildingId.Warehouse, "Warehouse", "Raises the storage cap and the amount of basic stock protected from a future raid.", 2, 2, 1, null, true, 1,
                    Array.Empty<ProductionRule>(), 70, 0, 60, 40, 0, 16),
                Def(BuildingId.Farm, "Farm", "Fields and pens. Food for the city, and later for the army.", 2, 2, 1, "farm", true, 1,
                    new[] { Prod(ResourceId.Food, 36m, 1.12m, ProductionCurve.Scaled) }, 80, 0, 30, 15, 0, 14),
                Def(BuildingId.LumberMill, "Lumber Mill", "River timber. The live game called this the lumber mill.", 2, 2, 1, "lumberMill", true, 1,
                    new[] { Prod(ResourceId.Wood, 28m, 1.11m, ProductionCurve.Scaled) }, 80, 0, 10, 30, 0, 14),
                Def(BuildingId.StoneQuarry, "Stone Quarry", "Pale stone for walls and the keep. The live game called this the quarry.", 2, 2, 1, "quarry", true, 1,
                    new[] { Prod(ResourceId.Stone, 24m, 1.11m, ProductionCurve.Scaled) }, 80, 0, 40, 10, 0, 14),
                Def(BuildingId.IronMine, "Iron Mine", "New in the 3D rebuild. Iron is a building cost from level 6 upward.", 2, 2, 1, null, true, 1,
                    new[] { Prod(ResourceId.Iron, 22m, 1.11m, ProductionCurve.Scaled) }, 100, 10, 40, 40, 0, 16),
                Def(BuildingId.GoldMine, "Gold Mine", "The vein that pays the masons. The keep also collects a small tax so a first farm does not deadlock the purse.", 2, 2, 1, "goldMine", true, 1,
                    new[] { Prod(ResourceId.Gold, 40m, 1.12m, ProductionCurve.Scaled) }, 90, 10, 50, 30, 0, 14),
                Def(BuildingId.TrainingGrounds, "Training Grounds", "Drill speed will live here. Troops cannot be trained yet.", 2, 2, 3, null, false, 1,
                    Array.Empty<ProductionRule>(), 90, 40, 50, 30, 0, 16),
                Def(BuildingId.HeroHall, "Hero Hall", "The live game's hero shrine. Tickets, hero XP and shards. Summoning is not exposed as an endpoint yet.", 2, 2, 2, "shrine", false, 2,
                    new[]
                    {
                        Prod(ResourceId.Tickets, 0.08m, 1m, ProductionCurve.Linear),
                        Prod(ResourceId.HeroXp, 14m, 1m, ProductionCurve.Linear),
                        Prod(ResourceId.Shards, 0.18m, 1m, ProductionCurve.Linear)
                    }, 110, 30, 40, 70, 0, 20),
                Def(BuildingId.AllianceCenter, "Alliance Center", "Help, rallies and territory will be organised here. Not implemented.", 2, 2, 6, null, false, 1,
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
                Def(BuildingId.Harbor, "Harbor", "Four ship types will berth here once naval training exists. Requires a high castle.", 3, 3, 15, null, false, 2,
                    Array.Empty<ProductionRule>(), 200, 40, 140, 100, 20, 28),
                Def(BuildingId.Treasury, "Treasury", "The purse of the kingdom. It does not mint gold; the mine and the castle tax do that.", 2, 2, 4, null, false, 1,
                    Array.Empty<ProductionRule>(), 150, 10, 40, 60, 0, 18)
            };

            All = defs;
            for (int i = 0; i < defs.Count; i++)
            {
                ById[defs[i].Id] = defs[i];
            }
        }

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
            return castle + warehouseLevel * 2500m;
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
            var cost = ResourceBag.Of(
                (ResourceId.Gold, RoundInt(gold * Math.Pow(n, 1.72))),
                (ResourceId.Food, RoundInt(food * Math.Pow(n, 1.50))),
                (ResourceId.Wood, RoundInt(wood * Math.Pow(n, 1.62))),
                (ResourceId.Stone, RoundInt(stone * Math.Pow(n, 1.66))),
                (ResourceId.Iron, ironCost));
            int time = Math.Max(20, RoundInt(seconds * Math.Pow(n, 2.65)));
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
}
