using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    /// <summary>
    /// The four troop types. Infantry is the swordsman (all-round), Spear is the spearman with shield.
    /// Counter triangle: spear beats cavalry, cavalry beats archers, archers beat spears.
    /// </summary>
    public enum UnitClass
    {
        Infantry = 0,
        Ranged = 1,
        Cavalry = 2,
        Spear = 3
    }

    public enum Terrain
    {
        Plains = 0,
        Forest = 1,
        Hills = 2,
        Mountains = 3,
        Swamp = 4
    }

    /// <summary>
    /// A named unit type. Tier is separate: the castle unlocks tiers 1–6,
    /// and a type can be trained at any unlocked tier at or above its minimum.
    /// There are exactly four types: archer, swordsman, cavalry and spearman. Each trains at tiers 1–6.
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
                U("swordsman", "Swordsman", UnitClass.Infantry, 1, BuildingId.Barracks, 10, 9, 36, 0.78f, 1.8f, 18, 5, 0.26m, 44, 3, 10, 6, 0, 0, 2),
                U("spearman", "Spearman", UnitClass.Spear, 1, BuildingId.Barracks, 8, 12, 38, 0.72f, 2.4f, 16, 5, 0.26m, 46, 4, 9, 6, 2, 0, 1),
                U("archer", "Archer", UnitClass.Ranged, 1, BuildingId.ArcheryRange, 12, 4, 24, 0.70f, 18f, 12, 6, 0.24m, 38, 1, 12, 6, 4, 0, 0),
                U("cavalry", "Cavalry", UnitClass.Cavalry, 1, BuildingId.CavalryStables, 14, 8, 46, 1.10f, 2f, 28, 8, 0.55m, 48, 4, 20, 12, 0, 0, 4)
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
                // a soldier takes 4x the old drill time (t70u: an army has to be trained, not handed out)
                TrainSeconds = seconds * 4,
                UpkeepPerHour = upkeep,
                Morale = morale,
                Armor = armor,
                // four materials only (t68u): the old gold price goes half to food and half to the arm's material
                // (lumber for bows, ore for blades, points and horse tack)
                Cost = ResourceBag.Of(
                    (ResourceId.Food, food + (gold + 1) / 2),
                    (ResourceId.Lumber, wood + (cls == UnitClass.Ranged ? gold / 2 : 0)),
                    (ResourceId.Stone, stone),
                    (ResourceId.Ore, iron + (cls == UnitClass.Ranged ? 0 : gold / 2)))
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
                unit.Speed * (terrain == Terrain.Swamp ? 0.85f : 1f),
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
            if (terrain == Terrain.Forest && cls == UnitClass.Cavalry) return 0.75f;
            if (terrain == Terrain.Forest && cls == UnitClass.Ranged) return 0.85f;
            if (terrain == Terrain.Hills && cls == UnitClass.Infantry) return 1.10f;
            if (terrain == Terrain.Mountains && cls == UnitClass.Cavalry) return 0.70f;
            if (terrain == Terrain.Hills && cls == UnitClass.Spear) return 1.10f;
            if (terrain == Terrain.Swamp && cls == UnitClass.Cavalry) return 0.80f;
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
            int n = Enum.GetValues(typeof(UnitClass)).Length;
            var table = new float[n, n];
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++) table[r, c] = 1f;
            }
            // the triangle
            Set(table, UnitClass.Spear, UnitClass.Cavalry, 1.45f);
            Set(table, UnitClass.Cavalry, UnitClass.Ranged, 1.45f);
            Set(table, UnitClass.Ranged, UnitClass.Spear, 1.40f);
            // and its weak sides
            Set(table, UnitClass.Cavalry, UnitClass.Spear, 0.70f);
            Set(table, UnitClass.Ranged, UnitClass.Cavalry, 0.72f);
            Set(table, UnitClass.Spear, UnitClass.Ranged, 0.78f);
            // the swordsman is all-round: no big edge and no big weakness
            Set(table, UnitClass.Infantry, UnitClass.Spear, 1.08f);
            Set(table, UnitClass.Infantry, UnitClass.Ranged, 1.05f);
            Set(table, UnitClass.Infantry, UnitClass.Cavalry, 0.95f);
            return table;
        }

        private static void Set(float[,] table, UnitClass a, UnitClass d, float value)
        {
            table[(int)a, (int)d] = value;
        }
    }
}
