using CastleWars.Simulation;
using NUnit.Framework;

namespace CastleWars.Client.Tests
{
    /// <summary>
    /// These EditMode tests were not executed in the environment that authored the project.
    /// The same assertions live in CastleWars.Simulation.Tests, which was executed.
    /// </summary>
    public class CatalogEditModeTests
    {
        [Test]
        public void TheSharedCatalogHasTwentySevenBuildings()
        {
            Assert.AreEqual(27, BuildingCatalog.All.Count);
            Assert.AreEqual(30, BuildingCatalog.MaxLevel);
        }

        [Test]
        public void ZoomBandsReachTheWorldAltitude()
        {
            Assert.AreEqual(ZoomBand.World, ZoomBands.FromDistance(ZoomBands.DefaultDistance(ZoomBand.World)));
        }
    }
}
