using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    /// <summary>
    /// City resources. Upgrades and training cost only the four materials: food, lumber, stone and ore
    /// (owner request t68u, 30 Nov 2026). Gold is a currency only (alliance founding, summon tickets).
    /// Steel, horses, influence, rare crystals and relics are retired ids kept so old saves still parse;
    /// nothing produces or spends them and the HUD does not show them.
    /// Tickets, hero XP and shards are carried over from the live 2D game. Nothing is sold for real money.
    /// Wire keys were "wood"/"iron" before v3d-0.6; TryParse still accepts them (migration FourResources).
    /// </summary>
    public enum ResourceId
    {
        Food = 0,
        Lumber = 1,
        Stone = 2,
        Ore = 3,
        Gold = 4,
        Steel = 5,
        Horses = 6,
        Influence = 7,
        RareCrystals = 8,
        Relics = 9,
        Tickets = 10,
        HeroXp = 11,
        Shards = 12,
        /// <summary>M10b (t101u): the fifth material. Wells and the water tower draw it; citizens and troops drink it.</summary>
        Water = 13
    }

    public static class ResourceIds
    {
        public const int Count = 14;

        public static readonly ResourceId[] All = (ResourceId[])Enum.GetValues(typeof(ResourceId));

        public static string Key(ResourceId id)
        {
            switch (id)
            {
                case ResourceId.Food: return "food";
                case ResourceId.Lumber: return "lumber";
                case ResourceId.Stone: return "stone";
                case ResourceId.Ore: return "ore";
                case ResourceId.Gold: return "gold";
                case ResourceId.Steel: return "steel";
                case ResourceId.Horses: return "horses";
                case ResourceId.Influence: return "influence";
                case ResourceId.RareCrystals: return "rareCrystals";
                case ResourceId.Relics: return "relics";
                case ResourceId.Tickets: return "tickets";
                case ResourceId.HeroXp: return "heroXp";
                case ResourceId.Shards: return "shards";
                case ResourceId.Water: return "water";
                default: return "unknown";
            }
        }

        public static bool TryParse(string key, out ResourceId id)
        {
            if (key != null)
            {
                // keys used before the four-resource change (old phone saves, ledger history)
                if (string.Equals(key, "wood", StringComparison.OrdinalIgnoreCase)) { id = ResourceId.Lumber; return true; }
                if (string.Equals(key, "iron", StringComparison.OrdinalIgnoreCase)) { id = ResourceId.Ore; return true; }
                for (int i = 0; i < All.Length; i++)
                {
                    if (string.Equals(Key(All[i]), key, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(All[i].ToString(), key, StringComparison.OrdinalIgnoreCase))
                    {
                        id = All[i];
                        return true;
                    }
                }
            }
            id = ResourceId.Food;
            return false;
        }

        /// <summary>The five materials, in HUD order (water joined in M10b, t101u).</summary>
        public static readonly ResourceId[] Materials = { ResourceId.Food, ResourceId.Water, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore };

        public static bool IsMaterial(ResourceId id) => id == ResourceId.Food || id == ResourceId.Water || id == ResourceId.Lumber || id == ResourceId.Stone || id == ResourceId.Ore;

        /// <summary>Stocks a raid will eventually be able to steal. Not a raid implementation.</summary>
        public static bool IsProtectable(ResourceId id)
        {
            return id == ResourceId.Food
                || id == ResourceId.Lumber
                || id == ResourceId.Stone
                || id == ResourceId.Ore
                || id == ResourceId.Gold
                || id == ResourceId.Steel
                || id == ResourceId.Horses
                || id == ResourceId.Water;
        }
    }

    /// <summary>Immutable stock vector. Amounts are decimal so accrual does not drift in binary floating point.</summary>
    public sealed class ResourceBag
    {
        private readonly decimal[] _values;

        public ResourceBag()
        {
            _values = new decimal[ResourceIds.Count];
        }

        private ResourceBag(decimal[] values)
        {
            _values = values;
        }

        public decimal this[ResourceId id]
        {
            get { return _values[(int)id]; }
        }

        public ResourceBag Set(ResourceId id, decimal amount)
        {
            var next = (decimal[])_values.Clone();
            next[(int)id] = amount;
            return new ResourceBag(next);
        }

        public static ResourceBag Of(params (ResourceId id, decimal amount)[] entries)
        {
            var bag = new ResourceBag();
            for (int i = 0; i < entries.Length; i++)
            {
                bag = bag.Set(entries[i].id, entries[i].amount);
            }
            return bag;
        }

        public bool CanAfford(ResourceBag cost)
        {
            for (int i = 0; i < ResourceIds.All.Length; i++)
            {
                var id = ResourceIds.All[i];
                if (decimal.Floor(this[id]) < cost[id])
                {
                    return false;
                }
            }
            return true;
        }

        public ResourceBag Spend(ResourceBag cost)
        {
            var next = (decimal[])_values.Clone();
            for (int i = 0; i < next.Length; i++)
            {
                next[i] -= cost._values[i];
            }
            return new ResourceBag(next);
        }

        public ResourceBag Add(ResourceBag other)
        {
            var next = (decimal[])_values.Clone();
            for (int i = 0; i < next.Length; i++)
            {
                next[i] += other._values[i];
            }
            return new ResourceBag(next);
        }

        public ResourceBag Subtract(ResourceBag other)
        {
            var next = (decimal[])_values.Clone();
            for (int i = 0; i < next.Length; i++)
            {
                next[i] -= other._values[i];
            }
            return new ResourceBag(next);
        }

        public bool AnyNonZero()
        {
            for (int i = 0; i < _values.Length; i++)
            {
                if (_values[i] != 0m)
                {
                    return true;
                }
            }
            return false;
        }

        public IReadOnlyList<ResourceAmount> Entries()
        {
            var list = new List<ResourceAmount>(ResourceIds.Count);
            for (int i = 0; i < ResourceIds.All.Length; i++)
            {
                var id = ResourceIds.All[i];
                list.Add(new ResourceAmount(id, this[id]));
            }
            return list;
        }
    }

    public readonly struct ResourceAmount
    {
        public readonly ResourceId Id;
        public readonly decimal Amount;

        public ResourceAmount(ResourceId id, decimal amount)
        {
            Id = id;
            Amount = amount;
        }
    }
}
