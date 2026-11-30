using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    public enum UnitClass
    {
        Infantry = 0,
        Ranged = 1,
        Cavalry = 2,
        Siege = 3,
        Naval = 4
    }

    public enum Terrain
    {
        Plains = 0,
        Forest = 1,
        Hills = 2,
        Mountains = 3,
        Swamp = 4,
        Coast = 5,
        Sea = 6
    }

    /// <summary>
    /// A named unit type. Tier is separate: the castle unlocks tiers 1–6,
    /// and a type can be trained at any unlocked tier at or above its minimum.
    /// Naval has four types, as in the spec. Tier 6 strengthens a type; it does not invent a fifth ship.
    /// Stats are temporary balance, not a claim that battles resolve.
    /// </summary>
    public sealed class UnitDefinition
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public UnitClass Class { get; set; }
        public int MinTier { get; set; }
        public BuildingId Hall { get; set; }
        public int Attack { get; set; }
        public int Defense { get; set; }
        public int Health { get; set; }
        public float Speed { get; set; }
        public float Range { get; set; }
        public int Load { get; set; }
        public int TrainSeconds { get; set; }
        public decimal UpkeepPerHour { get; set; }
        public float Morale { get; set; }
        public float Armor { get; set; }
        public ResourceBag Cost { get; set; }
    }

    public readonly struct UnitStats
    {
        public readonly float Attack;
        public readonly float Defense;
        public readonly float Health;
        public readonly float Speed;
        public readonly float Range;
        public readonly float Load;
        public readonly float Morale;
        public readonly float Armor;

        public UnitStats(float attack, float defense, float health, float speed, float range, float load, float morale, float armor)
        {
            Attack = attack;
            Defense = defense;
            Health = health;
            Speed = speed;
            Range = range;
            Load = load;
            Morale = morale;
            Armor = armor;
        }
    }

    public static class TroopTiers
    {
        public const int MaxTier = 6;

        /// <summary>Live rule: a new tier every five castle levels. Tier 6 is the rebuild's extra tier, still inside levels 1–25.</summary>
        public static int CastleLevelForTier(int tier)
        {
            if (tier <= 1)
            {
                return 1;
            }
            return (tier - 1) * 5;
        }

        /// <summary>The matching hall must be at least this level. Tier 6 needs the hall at 6. The live game stopped at 5.</summary>
        public static int HallLevelForTier(int tier)
        {
            if (tier < 1) return 1;
            if (tier > MaxTier) return MaxTier;
            return tier;
        }

        public static int HighestTier(int castleLevel)
        {
            int tier = 1;
            for (int t = 2; t <= MaxTier; t++)
            {
                if (castleLevel >= CastleLevelForTier(t))
                {
                    tier = t;
                }
            }
            return tier;
        }

        /// <summary>The first five multipliers are the live game's. 6.0 is the new sixth tier.</summary>
        public static double Multiplier(int tier)
        {
            double[] table = { 1d, 1.6d, 2.35d, 3.3d, 4.5d, 6.0d };
            int index = tier - 1;
            if (index < 0) index = 0;
            if (index >= table.Length) index = table.Length - 1;
            return table[index];
        }
    }

    public static class UnitCatalog
    {
        public const string BalanceLabel = "temporary";
        public static IReadOnlyList<UnitDefinition> All { get; private set; }
        private static readonly Dictionary<string, UnitDefinition> ById = new Dictionary<string, UnitDefinition>(StringComparer.OrdinalIgnoreCase);

        static UnitCatalog()
        {
            var list = new List<UnitDefinition>
            {
                U("militia", "Militia", UnitClass.Infantry, 1, BuildingId.Barracks, 8, 6, 30, 0.80f, 1.6f, 18, 5, 0.22m, 38, 1, 8, 5, 0, 0, 0),
                U("spearmen", "Spearmen", UnitClass.Infantry, 2, BuildingId.Barracks, 10, 12, 36, 0.74f, 2.2f, 16, 6, 0.28m, 44, 3, 12, 7, 0, 0, 0),
                U("swordsmen", "Swordsmen", UnitClass.Infantry, 3, BuildingId.Barracks, 14, 11, 48, 0.72f, 1.8f, 20, 7, 0.35m, 50, 6, 16, 10, 0, 0, 0),
                U("heavyInfantry", "Heavy Infantry", UnitClass.Infantry, 4, BuildingId.Barracks, 16, 18, 70, 0.58f, 1.6f, 22, 10, 0.48m, 62, 12, 22, 12, 4, 0, 0),
                U("royalGuards", "Royal Guards", UnitClass.Infantry, 5, BuildingId.Barracks, 20, 16, 78, 0.66f, 1.8f, 18, 12, 0.55m, 70, 14, 28, 14, 6, 0, 0),

                U("bowmen", "Bowmen", UnitClass.Ranged, 1, BuildingId.ArcheryRange, 12, 4, 22, 0.70f, 16f, 12, 7, 0.24m, 36, 1, 14, 6, 4, 0, 0),
                U("crossbowmen", "Crossbowmen", UnitClass.Ranged, 2, BuildingId.ArcheryRange, 16, 6, 26, 0.60f, 18f, 12, 9, 0.30m, 40, 4, 18, 8, 6, 0, 0),
                U("longbowmen", "Longbowmen", UnitClass.Ranged, 3, BuildingId.ArcheryRange, 18, 5, 28, 0.62f, 26f, 10, 10, 0.32m, 42, 2, 20, 8, 8, 0, 0),
                U("marksmen", "Marksmen", UnitClass.Ranged, 4, BuildingId.ArcheryRange, 22, 6, 30, 0.64f, 30f, 10, 12, 0.36m, 48, 3, 26, 8, 10, 0, 0),

                U("scouts", "Scouts", UnitClass.Cavalry, 1, BuildingId.CavalryStables, 9, 5, 28, 1.15f, 2f, 30, 6, 0.40m, 40, 2, 16, 8, 0, 0, 0),
                U("lightCavalry", "Light Cavalry", UnitClass.Cavalry, 2, BuildingId.CavalryStables, 14, 8, 40, 1.05f, 2f, 28, 8, 0.62m, 46, 4, 22, 12, 0, 4, 0),
                U("mountedArchers", "Mounted Archers", UnitClass.Cavalry, 3, BuildingId.CavalryStables, 15, 6, 34, 1.00f, 14f, 16, 10, 0.58m, 44, 2, 24, 10, 4, 6, 0),
                U("heavyCavalry", "Heavy Cavalry", UnitClass.Cavalry, 4, BuildingId.CavalryStables, 20, 14, 64, 0.82f, 2f, 24, 12, 0.90m, 58, 10, 36, 18, 0, 8, 0),
                U("royalKnights", "Royal Knights", UnitClass.Cavalry, 5, BuildingId.CavalryStables, 24, 18, 80, 0.78f, 2f, 22, 14, 1.05m, 68, 14, 44, 20, 0, 12, 0),

                U("rams", "Rams", UnitClass.Siege, 1, BuildingId.SiegeWorkshop, 8, 7, 96, 0.32f, 2f, 8, 18, 0.55m, 30, 4, 36, 12, 30, 22, 0),
                U("ballistae", "Ballistae", UnitClass.Siege, 2, BuildingId.SiegeWorkshop, 22, 5, 40, 0.36f, 22f, 6, 16, 0.48m, 34, 2, 30, 8, 20, 10, 8),
                U("catapults", "Catapults", UnitClass.Siege, 3, BuildingId.SiegeWorkshop, 28, 6, 48, 0.30f, 26f, 6, 20, 0.60m, 32, 3, 28, 10, 24, 18, 10),
                U("trebuchets", "Trebuchets", UnitClass.Siege, 4, BuildingId.SiegeWorkshop, 36, 7, 56, 0.26f, 32f, 4, 24, 0.72m, 30, 4, 24, 8, 36, 24, 12),
                U("siegeTowers", "Siege Towers", UnitClass.Siege, 5, BuildingId.SiegeWorkshop, 12, 14, 120, 0.24f, 3f, 10, 28, 0.80m, 36, 8, 40, 16, 40, 30, 8),

                U("cutter", "Cutter", UnitClass.Naval, 1, BuildingId.Harbor, 10, 6, 50, 0.90f, 6f, 40, 12, 0.50m, 36, 2, 20, 8, 16, 8, 0),
                U("galley", "Galley", UnitClass.Naval, 2, BuildingId.Harbor, 16, 10, 80, 0.70f, 8f, 50, 18, 0.80m, 42, 4, 36, 12, 24, 16, 0),
                U("warGalley", "War Galley", UnitClass.Naval, 3, BuildingId.Harbor, 24, 14, 110, 0.62f, 12f, 40, 24, 1.10m, 48, 6, 48, 16, 30, 20, 8),
                U("flagship", "Flagship", UnitClass.Naval, 4, BuildingId.Harbor, 30, 20, 160, 0.50f, 16f, 60, 32, 1.40m, 60, 10, 70, 24, 40, 30, 12)
            };
            All = list;
            for (int i = 0; i < list.Count; i++)
            {
                ById[list[i].Id] = list[i];
            }
        }

        public static bool TryGet(string id, out UnitDefinition unit)
        {
            if (id == null)
            {
                unit = null;
                return false;
            }
            return ById.TryGetValue(id, out unit);
        }

        public static int CountOfClass(UnitClass cls)
        {
            int count = 0;
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Class == cls) count++;
            }
            return count;
        }

        private static UnitDefinition U(
            string id, string name, UnitClass cls, int minTier, BuildingId hall,
            int atk, int def, int hp, float speed, float range, int load, int seconds, decimal upkeep,
            float morale, float armor,
            int gold, int food, int wood, int stone, int iron)
        {
            return new UnitDefinition
            {
                Id = id,
                Name = name,
                Class = cls,
                MinTier = minTier,
                Hall = hall,
                Attack = atk,
                Defense = def,
                Health = hp,
                Speed = speed,
                Range = range,
                Load = load,
                TrainSeconds = seconds,
                UpkeepPerHour = upkeep,
                Morale = morale,
                Armor = armor,
                Cost = ResourceBag.Of(
                    (ResourceId.Gold, gold),
                    (ResourceId.Food, food),
                    (ResourceId.Wood, wood),
                    (ResourceId.Stone, stone),
                    (ResourceId.Iron, iron))
            };
        }
    }

    public static class UnitMath
    {
        public static bool CanTrain(int castleLevel, int hallLevel, UnitDefinition unit, int tier)
        {
            if (unit == null) return false;
            if (tier < unit.MinTier || tier > TroopTiers.MaxTier) return false;
            if (castleLevel < TroopTiers.CastleLevelForTier(tier)) return false;
            if (hallLevel < TroopTiers.HallLevelForTier(tier)) return false;
            return true;
        }

        public static ResourceBag TrainCost(UnitDefinition unit, int count, int tier)
        {
            if (count < 0) count = 0;
            if (tier < 1) tier = 1;
            double mult = Math.Pow(1.85d, tier - 1);
            var cost = new ResourceBag();
            for (int i = 0; i < ResourceIds.All.Length; i++)
            {
                var id = ResourceIds.All[i];
                decimal raw = unit.Cost[id];
                if (raw == 0m) continue;
                int amount = (int)Math.Round((double)raw * count * mult, MidpointRounding.AwayFromZero);
                cost = cost.Set(id, amount);
            }
            return cost;
        }

        public static UnitStats Effective(UnitDefinition unit, int tier, Terrain terrain)
        {
            double mult = TroopTiers.Multiplier(tier);
            float terrainMod = TerrainTable.Modifier(unit.Class, terrain);
            float counterNote = 1f;
            return new UnitStats(
                (float)(unit.Attack * mult * terrainMod),
                (float)(unit.Defense * mult),
                (float)(unit.Health * mult),
                unit.Speed * (terrain == Terrain.Swamp && unit.Class != UnitClass.Naval ? 0.85f : 1f),
                unit.Range,
                unit.Load,
                unit.Morale * counterNote,
                unit.Armor);
        }

        /// <summary>Class-versus-class multiplier. BattleResolver multiplies attack by this.</summary>
        public static float Counter(UnitClass attacker, UnitClass defender)
        {
            return CounterTable.Value(attacker, defender);
        }
    }

    public static class TerrainTable
    {
        public static float Modifier(UnitClass cls, Terrain terrain)
        {
            if (cls == UnitClass.Naval)
            {
                if (terrain == Terrain.Sea) return 1.25f;
                if (terrain == Terrain.Coast) return 1.05f;
                return 0.15f;
            }
            if (terrain == Terrain.Sea) return 0.05f;
            if (terrain == Terrain.Coast && cls == UnitClass.Siege) return 0.85f;
            if (terrain == Terrain.Forest && cls == UnitClass.Cavalry) return 0.75f;
            if (terrain == Terrain.Forest && cls == UnitClass.Ranged) return 0.85f;
            if (terrain == Terrain.Hills && cls == UnitClass.Infantry) return 1.10f;
            if (terrain == Terrain.Mountains && cls == UnitClass.Cavalry) return 0.70f;
            if (terrain == Terrain.Swamp && cls == UnitClass.Siege) return 0.80f;
            return 1f;
        }
    }

    /// <summary>Temporary counter table. Rows attack columns.</summary>
    public static class CounterTable
    {
        private static readonly float[,] Values = Build();

        public static float Value(UnitClass attacker, UnitClass defender)
        {
            return Values[(int)attacker, (int)defender];
        }

        public static bool IsComplete()
        {
            int n = Enum.GetValues(typeof(UnitClass)).Length;
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    if (Values[r, c] <= 0f) return false;
                }
            }
            return true;
        }

        private static float[,] Build()
        {
            int n = 5;
            var table = new float[n, n];
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++) table[r, c] = 1f;
            }
            Set(table, UnitClass.Infantry, UnitClass.Cavalry, 0.78f);
            Set(table, UnitClass.Infantry, UnitClass.Siege, 1.30f);
            Set(table, UnitClass.Ranged, UnitClass.Infantry, 0.88f);
            Set(table, UnitClass.Ranged, UnitClass.Cavalry, 1.32f);
            Set(table, UnitClass.Cavalry, UnitClass.Infantry, 1.34f);
            Set(table, UnitClass.Cavalry, UnitClass.Ranged, 1.20f);
            Set(table, UnitClass.Siege, UnitClass.Infantry, 0.48f);
            Set(table, UnitClass.Siege, UnitClass.Ranged, 0.55f);
            Set(table, UnitClass.Siege, UnitClass.Cavalry, 0.50f);
            Set(table, UnitClass.Naval, UnitClass.Naval, 1.10f);
            Set(table, UnitClass.Naval, UnitClass.Siege, 0.70f);
            Set(table, UnitClass.Ranged, UnitClass.Naval, 1.15f);
            return table;
        }

        private static void Set(float[,] table, UnitClass a, UnitClass d, float value)
        {
            table[(int)a, (int)d] = value;
        }
    }
}
