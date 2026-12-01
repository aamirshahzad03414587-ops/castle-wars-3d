using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

/// <summary>M10c (spec CASTLE_INTERIOR / PLACEMENT_RULES): 4 m tiles, a 32 grid growing to 128, spec footprints, rotation, river, migration.</summary>
public class InteriorGridTests
{
    private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

    private static CityState Rich(int keep = 30)
    {
        var city = CityEngine.CreateNew(T0);
        city.Buildings[0].Level = keep;
        city.Buildings.RemoveAll(CityEngine.IsDamaged); // a bare keep: these tests lay out their own halls
        var bag = new ResourceBag();
        foreach (var r in new[] { ResourceId.Food, ResourceId.Water, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore }) bag = bag.Set(r, 50_000_000m);
        city.Resources = bag;
        return city;
    }

    [Fact]
    public void Spec_numbers_and_classes()
    {
        Assert.Equal(4, CityGrid.TileMeters);
        Assert.Equal(32, CityGrid.StartSize);
        Assert.Equal(128, CityGrid.MaxSize);
        Assert.Equal((1, 1), CityGrid.Footprint(FootprintClass.Road));
        Assert.Equal((1, 1), CityGrid.Footprint(FootprintClass.Decoration));
        Assert.Equal((1, 1), CityGrid.Footprint(FootprintClass.Small));
        Assert.Equal((2, 2), CityGrid.Footprint(FootprintClass.Standard));
        Assert.Equal((3, 3), CityGrid.Footprint(FootprintClass.Large));
        Assert.Equal((6, 6), CityGrid.Footprint(FootprintClass.MainCastle));
        foreach (var def in BuildingCatalog.All)
            Assert.Equal(CityGrid.Footprint(def.Footprint), (def.Width, def.Height));
        Assert.Equal(FootprintClass.MainCastle, BuildingCatalog.Get(BuildingId.RoyalCastle).Footprint);
        Assert.Equal(FootprintClass.Small, BuildingCatalog.Get(BuildingId.House).Footprint);
        Assert.Equal(FootprintClass.Large, BuildingCatalog.Get(BuildingId.Marketplace).Footprint);
        // the keep sits in the middle of the frame and of every land size
        Assert.Equal(64, CityGrid.CastleX + 3);
        for (int g = 32; g <= 128; g += 16) Assert.True(CityGrid.InPlay(g, CityGrid.CastleX, CityGrid.CastleY, 6, 6));
    }

    [Fact]
    public void Rotation_turns_the_footprint_and_only_quarter_turns_are_allowed()
    {
        Assert.Equal((3, 2), CityGrid.Rotated(2, 3, 90));
        Assert.Equal((2, 3), CityGrid.Rotated(2, 3, 180));
        Assert.Equal((3, 2), CityGrid.Rotated(2, 3, 270));
        var city = Rich();
        Assert.Equal(RuleCodes.BadRotation, CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, 50, 50, T0, 45).Code);
        var farm = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, 50, 50, T0, 270);
        Assert.True(farm.Ok, farm.Message);
        var placed = farm.State.Buildings.Last();
        Assert.Equal(270, placed.Rotation);
        // a turn in place keeps the square footprint on the same tiles
        var turned = CityEngine.Rotate(farm.State, placed.Id, 90, T0);
        Assert.True(turned.Ok);
        Assert.Equal(90, turned.State.Buildings.Last().Rotation);
        Assert.Equal((50, 50, 2, 2), CityEngine.TilesOf(turned.State.Buildings.Last()));
        Assert.Equal(RuleCodes.BadRotation, CityEngine.Rotate(farm.State, placed.Id, 100, T0).Code);
    }

    [Fact]
    public void Roads_and_decorations_are_laid_at_once_many_times_and_never_overlap()
    {
        var city = Rich(1);
        var a = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Road, 60, 58, T0);
        Assert.True(a.Ok, a.Message);
        var road = a.State.Buildings.Last();
        Assert.Equal(1, road.Level);
        Assert.Null(road.FinishesAt);
        // the queue stays free: a second road and a farm at the same time
        var b = CityEngine.Place(a.State, Guid.NewGuid(), BuildingId.Road, 61, 58, T0);
        Assert.True(b.Ok);
        Assert.True(CityEngine.Place(b.State, Guid.NewGuid(), BuildingId.Farm, 50, 50, T0).Ok);
        Assert.Equal(RuleCodes.Overlap, CityEngine.Place(b.State, Guid.NewGuid(), BuildingId.Decoration, 61, 58, T0).Code);
        Assert.True(CityEngine.Place(b.State, Guid.NewGuid(), BuildingId.Decoration, 62, 58, T0).Ok);
        Assert.Equal(RuleCodes.MaxLevel, CityEngine.Upgrade(b.State, road.Id, T0).Code);
    }

    [Fact]
    public void The_river_cannot_be_built_on_and_land_unlocks_grow_the_square()
    {
        // tiles in the river's band are water at every column
        for (int x = 0; x < CityGrid.Frame; x++)
        {
            int y = (int)Math.Floor(CityGrid.RiverCenter(x + 0.5));
            Assert.Equal("water", CityGrid.TerrainAt(x, y));
            Assert.Equal("grass", CityGrid.TerrainAt(x, y + 4));
            Assert.Equal("grass", CityGrid.TerrainAt(x, y - 4));
        }
        // the starting land is dry
        Assert.True(CityGrid.Buildable(48, 48, 32, 32));
        var city = Rich();
        Assert.Equal(RuleCodes.OutOfBounds, CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, 40, 40, T0).Code);
        var low = Rich(4);
        Assert.Equal(RuleCodes.LandLocked, CityEngine.UnlockLand(low, T0).Code);
        var one = CityEngine.UnlockLand(city, T0);
        Assert.True(one.Ok, one.Message);
        Assert.Equal(48, one.State.GridSize);
        Assert.Equal(CityGrid.UnlockCost(48)[ResourceId.Stone], one.Spent[ResourceId.Stone]);
        Assert.True(CityEngine.Place(one.State, Guid.NewGuid(), BuildingId.Farm, 40, 50, T0).Ok);
        int rx = 41, ry = (int)Math.Floor(CityGrid.RiverCenter(rx + 0.5));
        Assert.Equal(RuleCodes.Terrain, CityEngine.Place(one.State, Guid.NewGuid(), BuildingId.Farm, rx, ry, T0).Code);
        var s = one.State;
        while (s.GridSize < CityGrid.MaxSize) { var r = CityEngine.UnlockLand(s, T0); Assert.True(r.Ok, r.Message); s = r.State; }
        Assert.Equal(128, s.GridSize);
        Assert.Equal(RuleCodes.LandLocked, CityEngine.UnlockLand(s, T0).Code);
        Assert.True(CityEngine.Place(s, Guid.NewGuid(), BuildingId.Farm, 0, 0, T0).Ok);
        Assert.Equal(RuleCodes.OutOfBounds, CityEngine.Place(s, Guid.NewGuid(), BuildingId.Farm, 127, 0, T0).Code);
    }

    [Fact]
    public void An_old_24_grid_city_migrates_into_the_frame_without_overlaps_and_rolls_back()
    {
        // a v0.11 city: keep 3x3 at 10,10 and halls packed on the 24 grid
        var old = new CityState
        {
            LastResourceAt = T0, Resources = new ResourceBag(), Troops = new List<TroopStack>(), GridVersion = 1, GridSize = 0,
            Buildings = new List<PlacedBuilding>
            {
                new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.Farm, Level = 3, X = 13, Y = 10 },
                new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.RoyalCastle, Level = 7, X = 10, Y = 10 },
                new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.Marketplace, Level = 1, X = 0, Y = 0 },
                new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.CityWalls, Level = 2, X = 2, Y = 0 },
                new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.House, Level = 1, X = 23, Y = 23 },
                new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.Well, Level = 1, X = 22, Y = 23 }
            }
        };
        var before = old.Buildings.Select(b => (b.Id, b.X, b.Y)).ToList();
        var settled = CityEngine.Settle(old, T0).State;
        Assert.Equal(CityGrid.Version, settled.GridVersion);
        Assert.Equal(32, settled.GridSize);
        var keep = settled.Buildings.Single(b => b.Kind == BuildingId.RoyalCastle);
        Assert.Equal((61, 61), (keep.X, keep.Y));
        var rects = settled.Buildings.Select(CityEngine.TilesOf).ToList();
        foreach (var r in rects) Assert.True(CityGrid.InPlay(32, r.x, r.y, r.w, r.h) && CityGrid.Buildable(r.x, r.y, r.w, r.h), r.ToString());
        for (int i = 0; i < rects.Count; i++)
            for (int j = i + 1; j < rects.Count; j++)
                Assert.False(CityEngine.FootprintsOverlap(rects[i].x, rects[i].y, rects[i].w, rects[i].h, rects[j].x, rects[j].y, rects[j].w, rects[j].h), i + " vs " + j);
        // levels and ids are untouched; the input is not mutated
        Assert.Equal(old.Buildings.Select(b => (b.Id, b.Level)), settled.Buildings.Select(b => (b.Id, b.Level)));
        Assert.Equal(1, old.GridVersion);
        // migrating again is a no-op
        Assert.False(CityGrid.Migrate(settled));
        CityGrid.Rollback(settled);
        Assert.Equal(before, settled.Buildings.Select(b => (b.Id, b.X, b.Y)).ToList());
        Assert.Equal(1, settled.GridVersion);
    }

    [Fact]
    public void Two_racing_placements_on_one_snapshot_cannot_both_land()
    {
        // the server serialises city writes (row lock); replaying the loser on the winner's state is refused
        var city = Rich();
        var a = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, 50, 50, T0);
        var b = CityEngine.Place(a.State, Guid.NewGuid(), BuildingId.Barracks, 51, 51, T0);
        Assert.True(a.Ok);
        Assert.Equal(RuleCodes.Overlap, b.Code);
    }
}
