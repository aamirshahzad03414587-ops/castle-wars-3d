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
    /// The six civilizations. None of them change stats in this build.
    /// A flag that is false on purpose is better than a silent bonus.
    /// </summary>
    public static class Civilizations
    {
        public const bool AppliesModifiers = false;

        public static readonly Civilization[] All = new[]
        {
            new Civilization { Id = "aurelian", Name = "Aurelian Dominion", Summary = "Imperial law, stone roads and heavy infantry." },
            new Civilization { Id = "veyrath", Name = "Veyrath Clans", Summary = "Hill clans who fight from the horse and the ridge." },
            new Civilization { Id = "sahrevan", Name = "Sahrevan Sultanate", Summary = "Desert courts, caravans and patient sieges." },
            new Civilization { Id = "elarith", Name = "Elarith Confederacy", Summary = "Forest leagues, longbows and a distrust of crowns." },
            new Civilization { Id = "thalassar", Name = "Thalassar League", Summary = "Harbour cities bound by tide and treaty." },
            new Civilization { Id = "qinzhar", Name = "Qinzhar Dynasty", Summary = "A river empire of walls, granaries and examiners." }
        };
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
            "Siege",
            "Naval",
            "Economy",
            "Fortification",
            "Leadership",
            "Arcana"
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
