using System;

namespace CastleWars.Simulation
{
    public sealed class Civilization
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Summary { get; set; }
    }

    /// <summary>
    /// One civilization: a single human medieval kingdom of knights, archers and townsfolk.
    /// It is the frame every city belongs to, so it carries no bonus over anyone.
    /// </summary>
    public static class Civilizations
    {
        public const bool AppliesModifiers = false;

        public static readonly Civilization Human = new Civilization
        {
            Id = "human",
            Name = "Human Kingdom",
            Summary = "A medieval realm of stone keeps, knights, archers, riders and townsfolk."
        };

        public static readonly Civilization[] All = new[] { Human };
    }

    public static class ResearchBranches
    {
        public const bool EffectsImplemented = false;

        public static readonly string[] All = new[]
        {
            "Agriculture",
            "Forestry",
            "Masonry",
            "Metallurgy",
            "Military",
            "Ranged",
            "Cavalry",
            "Economy",
            "Fortification",
            "Leadership",
            "Horsemanship"
        };
    }

    public enum Formation
    {
        ShieldWall = 0,
        SpearLine = 1,
        Wedge = 2,
        Square = 3,
        RangedFormation = 4,
        CavalryFlank = 5
    }

    public static class Formations
    {
        public const bool EffectsImplemented = false;

        public static Formation[] All
        {
            get { return (Formation[])Enum.GetValues(typeof(Formation)); }
        }
    }
}
