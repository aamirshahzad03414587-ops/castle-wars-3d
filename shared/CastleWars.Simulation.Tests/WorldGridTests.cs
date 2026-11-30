using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

/// <summary>M10c (t102u-t104u, spec/WORLD_GRID_SPEC.yaml): the 1200-tile state grid, footprints, chunks and occupancy.</summary>
public class WorldGridTests
{
    private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Spec_numbers()
    {
        Assert.Equal(20, WorldGrid.TileMeters);
        Assert.Equal(1200, WorldGrid.StateTiles);
        Assert.Equal(1200, WorldDesk.MapSize);
        Assert.Equal(32, WorldGrid.ChunkTiles);
        var expect = new Dictionary<WorldObjectKind, (int, int)>
        {
            [WorldObjectKind.PlayerCastle] = (2, 2), [WorldObjectKind.ResourceTile] = (1, 1), [WorldObjectKind.NormalMonster] = (1, 1),
            [WorldObjectKind.EliteMonster] = (2, 2), [WorldObjectKind.RebelCamp] = (2, 2), [WorldObjectKind.AllianceTower] = (2, 2),
            [WorldObjectKind.AllianceFortress] = (4, 4), [WorldObjectKind.RegionalCity] = (6, 6), [WorldObjectKind.StateCapital] = (10, 10)
        };
        foreach (var kv in expect) Assert.Equal(kv.Value, WorldGrid.Footprint(kv.Key));
        var cap = WorldGrid.Capital;
        Assert.Equal(new TileRect(595, 595, 10, 10), cap);
        Assert.True(cap.Contains(599, 600) && cap.Contains(600, 599));
    }

    [Fact]
    public void Overlap_bounds_and_terrain_are_checked_on_tiles()
    {
        var o = new WorldOccupancy();
        Assert.Equal("", o.Check(WorldObjectKind.PlayerCastle, 100, 100));
        Assert.True(o.Add("a", WorldObjectKind.PlayerCastle, 100, 100));
        // the 2x2 keep owns 100..101 x 100..101
        Assert.Equal("occupied", o.Check(WorldObjectKind.ResourceTile, 101, 101));
        Assert.Equal("", o.Check(WorldObjectKind.ResourceTile, 102, 101));
        Assert.Equal("occupied", o.Check(WorldObjectKind.PlayerCastle, 99, 99));
        Assert.Equal("", o.Check(WorldObjectKind.PlayerCastle, 98, 98));
        Assert.False(o.Add("b", WorldObjectKind.EliteMonster, 101, 99));
        Assert.Equal("out_of_bounds", o.Check(WorldObjectKind.PlayerCastle, 1199, 10));
        Assert.Equal("out_of_bounds", o.Check(WorldObjectKind.RegionalCity, -1, 10));
        // the straits are open water
        Assert.Equal("terrain", o.Check(WorldObjectKind.PlayerCastle, 600, 100));
        // the capital stands in the middle
        Assert.Equal("occupied", o.Check(WorldObjectKind.ResourceTile, 595, 595));
        Assert.Equal("terrain", o.Check(WorldObjectKind.AllianceFortress, 592, 592)); // the strait round the island
        Assert.Equal("capital", o.At(600, 600).Id);
    }

    [Fact]
    public void Chunks_are_32_tiles_and_big_footprints_sit_in_every_chunk_they_touch()
    {
        Assert.Equal((0, 0), WorldGrid.ChunkOf(31, 31));
        Assert.Equal((1, 0), WorldGrid.ChunkOf(32, 0));
        Assert.Equal(38, WorldGrid.Chunks);
        Assert.Equal(9, WorldGrid.ChunksAround(500, 500, 1).Count);
        Assert.Equal(4, WorldGrid.ChunksAround(0, 0, 1).Count);
        var o = new WorldOccupancy();
        o.Add("city", WorldObjectKind.RegionalCity, 61, 61);
        Assert.Equal(4, WorldGrid.ChunksOf(WorldGrid.Rect(WorldObjectKind.RegionalCity, 61, 61)).Count);
        Assert.Single(o.InChunks(new[] { (1, 1) }), e => e.Id == "city");
        Assert.Single(o.InChunks(new[] { (2, 2), (1, 2) }), e => e.Id == "city");
    }

    [Fact]
    public void Teleport_moves_on_free_tiles_only_and_ignores_its_own_old_tiles()
    {
        var o = new WorldOccupancy();
        o.Add("me", WorldObjectKind.PlayerCastle, 200, 200);
        o.Add("you", WorldObjectKind.PlayerCastle, 210, 200);
        Assert.Equal("occupied", o.Move("me", 209, 201));
        Assert.Equal("", o.Move("me", 201, 201)); // overlaps only its own old tiles
        Assert.Equal(new TileRect(201, 201, 2, 2), o.Get("me").Rect);
        Assert.Null(o.At(200, 200));
        Assert.True(o.Nearest(WorldObjectKind.PlayerCastle, 210, 200, 5, out int fx, out int fy));
        Assert.Equal("", o.Check(WorldObjectKind.PlayerCastle, fx, fy));
    }

    [Fact]
    public void Coordinates_parse_and_format()
    {
        Assert.True(WorldGrid.TryParseCoords("X:123 Y:456", out int x, out int y)); Assert.Equal((123, 456), (x, y));
        Assert.True(WorldGrid.TryParseCoords("12,34", out x, out y)); Assert.Equal((12, 34), (x, y));
        Assert.False(WorldGrid.TryParseCoords("1200 5", out _, out _));
        Assert.False(WorldGrid.TryParseCoords("abc", out _, out _));
        Assert.Equal("X:7 Y:9", WorldGrid.FormatCoords(7, 9));
    }

    [Fact]
    public void A_generated_state_has_no_overlapping_footprints()
    {
        var w = WorldDesk.Generate("state-1", "Ember March", 1, 960, 3, T0, false);
        var o = new WorldOccupancy();
        foreach (var c in w.castles) Assert.True(o.Add(c.id, WorldObjectKind.PlayerCastle, c.x, c.y), "keep " + c.id + " at " + c.x + "," + c.y + ": " + o.Check(WorldObjectKind.PlayerCastle, c.x, c.y));
        foreach (var n in w.nodes) Assert.True(o.Add(n.id, WorldObjectKind.ResourceTile, n.x, n.y), "site " + n.id + " " + o.Check(WorldObjectKind.ResourceTile, n.x, n.y));
    }

    [Fact]
    public void The_400_tile_layout_migrates_to_1200_and_rolls_back_exactly()
    {
        var w = WorldDesk.Generate("state-1", "Ember March", 1, 200, 3, T0, false);
        var before = w.castles.Select(c => (c.id, c.x, c.y)).ToList();
        var nodes = w.nodes.Select(n => (n.id, n.x, n.y)).ToList();
        // pretend it was saved by v0.11 on the 400-tile map
        WorldDesk.RollbackLayoutV3(w);
        Assert.Equal(2, w.layout);
        WorldDesk.EnsureLayout(w);
        Assert.Equal(WorldDesk.LayoutVersion, w.layout);
        Assert.Equal(before.Select(b => b.id), w.castles.Select(c => c.id));
        for (int i = 0; i < before.Count; i++)
        {
            Assert.InRange(w.castles[i].x, before[i].x - 2, before[i].x + 2);
            Assert.Equal(0, w.castles[i].x % WorldDesk.GridScale);
        }
        Assert.Equal(nodes.Count, w.nodes.Count);
        // a v0.11 world: x3 up, /3 down is exact
        var old = WorldDesk.Generate("state-2", "Old", 2, 100, 3, T0, false);
        WorldDesk.RollbackLayoutV3(old);
        var saved = old.castles.Select(c => (c.x, c.y)).ToList();
        WorldDesk.EnsureLayout(old);
        Assert.Equal(saved.Select(p => (p.x * 3, p.y * 3)), old.castles.Select(c => (c.x, c.y)));
        WorldDesk.RollbackLayoutV3(old);
        Assert.Equal(saved, old.castles.Select(c => (c.x, c.y)));
    }
}
