using System.Collections.Generic;
using System.Linq;
using CastleWars.Client;
using CastleWars.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace CastleWars.Client.Tests
{
    /// <summary>
    /// t104u: the logical footprint (tiles) is the truth; the model is only a look. Every building at every visual stage,
    /// idle and under scaffolding, in every quarter turn, must keep its ground-plane (XZ) bounds inside its tiles.
    /// </summary>
    public class FootprintFitEditModeTests
    {
        private static readonly int[] Levels = { 0, 1, 5, 10, 15, 20, 25, 30 };
        private static readonly int[] Turns = { 0, 90, 180, 270 };
        private const float Epsilon = 0.01f;

        [Test]
        public void EveryBuildingModelFitsItsFootprint()
        {
            // renderer.material in edit mode logs a leak warning-as-error; the geometry is what this test is about
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            var parent = new GameObject("FootprintFitTest").transform;
            var spills = new List<string>();
            int checkedModels = 0;
            try
            {
                foreach (var def in BuildingCatalog.All)
                {
                    var fp = CityGrid.Footprint(def.Footprint);
                    Assert.AreEqual(fp.w, def.Width, def.Id + " width follows its footprint class");
                    Assert.AreEqual(fp.h, def.Height, def.Id + " height follows its footprint class");
                    foreach (int level in Levels.Where(l => l <= def.TopLevel).Append(def.TopLevel).Distinct())
                        foreach (bool busy in new[] { false, true })
                            foreach (int turn in Turns)
                            {
                                if (busy && level <= 0 && def.Id != BuildingId.RoyalCastle) continue;
                                var size = CityGrid.Rotated(def.Width, def.Height, turn);
                                int x = 40 + (checkedModels % 3) * 20, y = 50 + (checkedModels % 2) * 20;
                                var view = BuildingVisuals.Create(parent, "fit-" + checkedModels, def.Id.ToString(), level, x, y, size.w, size.h, false, busy, false, turn);
                                var b = BuildingVisuals.GroundBounds(view.transform, view.transform);
                                float hx = size.w * CityTerrain.Cell * 0.5f + Epsilon, hz = size.h * CityTerrain.Cell * 0.5f + Epsilon;
                                if (b.min.x < -hx || b.max.x > hx || b.min.z < -hz || b.max.z > hz)
                                    spills.Add($"{def.Id} lv{level}{(busy ? " busy" : "")} r{turn}: x {b.min.x:0.00}..{b.max.x:0.00} z {b.min.z:0.00}..{b.max.z:0.00} > ±{hx:0.00}/±{hz:0.00}");
                                checkedModels++;
                                Object.DestroyImmediate(view.gameObject);
                            }
                }
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
            }
            Assert.Greater(checkedModels, 30 * 8);
            Assert.IsEmpty(spills, "Models spilling past their tiles:\n" + string.Join("\n", spills.Take(40)));
        }

        [Test]
        public void StateMapMarkersFitTheirWorldFootprints()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            var spills = new List<string>();
            var root = new GameObject("MarkerFitTest").transform;
            try
            {
                var keep = WorldGrid.Footprint(WorldObjectKind.PlayerCastle);
                foreach (int level in new[] { 1, 8, 15, 20, 30 })
                    foreach (bool ally in new[] { false, true })
                        for (int yawStep = 0; yawStep < 4; yawStep++)
                        {
                            var marker = new GameObject("castle").transform;
                            marker.SetParent(root, false);
                            var c = new CastleView { id = "c" + level, lord = "Test", keepLevel = level, ally = ally, x = 600, y = 600 };
                            WorldMapPresenter.CastleBody(marker, c, yawStep * 37f);
                            Check(marker, keep.w, keep.h, "castle lv" + level + (ally ? " ally" : "") + " yaw" + yawStep, spills);
                            Object.DestroyImmediate(marker.gameObject);
                        }
                foreach (var kind in new[] { WorldObjectKind.StateCapital, WorldObjectKind.RegionalCity, WorldObjectKind.AllianceFortress })
                {
                    var fp = WorldGrid.Footprint(kind);
                    var marker = new GameObject("landmark").transform;
                    marker.SetParent(root, false);
                    WorldMapPresenter.LandmarkBody(marker, new MapObjectView { id = kind.ToString(), kind = kind.ToString(), x = 595, y = 595, w = fp.w, h = fp.h });
                    Check(marker, fp.w, fp.h, kind.ToString(), spills);
                    Object.DestroyImmediate(marker.gameObject);
                }
                var tile = WorldGrid.Footprint(WorldObjectKind.ResourceTile);
                foreach (var kind in new[] { "food", "lumber", "stone", "iron", "water" })
                    foreach (int level in new[] { 1, 3, 5 })
                    {
                        var marker = new GameObject("site").transform;
                        marker.SetParent(root, false);
                        WorldMapPresenter.SiteBody(marker, new NodeView { id = kind + level, kind = kind, level = level, amount = 100, max = 100, x = 300 + level, y = 300 });
                        Check(marker, tile.w, tile.h, kind + " site lv" + level, spills);
                        Object.DestroyImmediate(marker.gameObject);
                    }
            }
            finally { Object.DestroyImmediate(root.gameObject); }
            Assert.IsEmpty(spills, string.Join("\n", spills));
        }

        private static void Check(Transform marker, int w, int h, string what, List<string> spills)
        {
            var b = BuildingVisuals.GroundBounds(marker, marker);
            float hx = w * WorldMapPresenter.Spacing * 0.5f + Epsilon, hz = h * WorldMapPresenter.Spacing * 0.5f + Epsilon;
            Assert.Greater(b.size.x, 0.1f, what + " has a model");
            if (b.min.x < -hx || b.max.x > hx || b.min.z < -hz || b.max.z > hz)
                spills.Add($"{what}: x {b.min.x:0.00}..{b.max.x:0.00} z {b.min.z:0.00}..{b.max.z:0.00} > ±{hx:0.00}/±{hz:0.00}");
        }

        [Test]
        public void SpecFootprintClasses()
        {
            Assert.AreEqual((1, 1), CityGrid.Footprint(FootprintClass.Road));
            Assert.AreEqual((1, 1), CityGrid.Footprint(FootprintClass.Decoration));
            Assert.AreEqual((1, 1), CityGrid.Footprint(FootprintClass.Small));
            Assert.AreEqual((2, 2), CityGrid.Footprint(FootprintClass.Standard));
            Assert.AreEqual((3, 3), CityGrid.Footprint(FootprintClass.Large));
            Assert.AreEqual((6, 6), CityGrid.Footprint(FootprintClass.MainCastle));
            Assert.AreEqual(4f, CityTerrain.Cell);
        }
    }
}
