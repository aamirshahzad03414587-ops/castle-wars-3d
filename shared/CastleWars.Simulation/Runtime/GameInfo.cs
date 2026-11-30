namespace CastleWars.Simulation
{
    /// <summary>
    /// Product identity. The campaign title is the name of the original story,
    /// not a second game.
    /// </summary>
    public static class GameInfo
    {
        public const string ProductName = "Castle Wars";
        public const string CampaignName = "Thrones of the Eternal War";
        public const string Studio = "Daily Trend Co";
        public const string BundleId = "co.dailytrend.castlewars";
        public const string SimulationVersion = "0.1.0";

        /// <summary>
        /// Live 2D game this rebuild continues. Migration is described in docs/ARCHITECTURE.md.
        /// </summary>
        public const string LegacyRepository = "https://github.com/aamirshahzad03414587-ops/castle-wars";

        public const string LegacyFirebaseProject = "castle-wars-dtc";
    }
}
