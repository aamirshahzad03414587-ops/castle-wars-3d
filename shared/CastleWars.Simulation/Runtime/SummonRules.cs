using System;

namespace CastleWars.Simulation
{
    public enum HeroRarity
    {
        Rare = 0,
        Epic = 1,
        Legendary = 2
    }

    /// <summary>
    /// Published summon odds from the live game: 80 / 17 / 3, with a legendary forced on pull 30.
    /// The shrine endpoint is not wired in this build. The odds are here so they cannot drift later.
    /// </summary>
    public static class SummonRules
    {
        public const int PityAt = 30;
        public const double RareRate = 0.80;
        public const double EpicRate = 0.17;
        public const double LegendaryRate = 0.03;

        public static HeroRarity RollBase(double roll)
        {
            if (roll < LegendaryRate) return HeroRarity.Legendary;
            if (roll < LegendaryRate + EpicRate) return HeroRarity.Epic;
            return HeroRarity.Rare;
        }

        public static SummonRoll Roll(int pity, double roll)
        {
            int next = pity + 1;
            if (next >= PityAt)
            {
                return new SummonRoll(HeroRarity.Legendary, 0, true);
            }
            HeroRarity rarity = RollBase(roll);
            if (rarity == HeroRarity.Legendary)
            {
                return new SummonRoll(rarity, 0, false);
            }
            return new SummonRoll(rarity, next, false);
        }
    }

    public readonly struct SummonRoll
    {
        public readonly HeroRarity Rarity;
        public readonly int Pity;
        public readonly bool ForcedByPity;

        public SummonRoll(HeroRarity rarity, int pity, bool forcedByPity)
        {
            Rarity = rarity;
            Pity = pity;
            ForcedByPity = forcedByPity;
        }
    }
}
