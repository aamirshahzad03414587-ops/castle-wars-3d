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

    private static CityState Purse() => new CityState { Buildings = new List<PlacedBuilding>(), Troops = new List<TroopStack>(), Resources = new ResourceBag() };

    [Fact]
    public void Teleport_is_server_side_footprint_checked_and_has_a_cooldown()
    {
        var w = new WorldData { stateId = "state-001", stateName = "Ember March", sequence = 1 };
        var me = new WorldActor { Id = "p1", Name = "Aamir", KeepLevel = 5 };
        WorldDesk.Sync(w, null, me, T0);
        var keep = w.Castle("p1");
        var other = w.castles.First(c => c.id != "p1");
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "teleport", x = other.x + 1, y = other.y }, Purse(), T0, 1, out var r);
        Assert.Equal("occupied", r.Code);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "teleport", x = 600, y = 100 }, Purse(), T0, 1, out r);
        Assert.Equal("terrain", r.Code);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "teleport", x = 1199, y = 100 }, Purse(), T0, 1, out r);
        Assert.Equal("out_of_bounds", r.Code);
        var occ = WorldDesk.Occupancy(w);
        Assert.True(occ.Nearest(WorldObjectKind.PlayerCastle, 300, 300, 50, out int fx, out int fy));
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "teleport", x = fx, y = fy }, Purse(), T0, 1, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal((fx, fy), (keep.x, keep.y));
        Assert.Contains(WorldGrid.FormatCoords(fx, fy), r.Message);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "teleport", x = fx + 4, y = fy + 4 }, Purse(), T0.AddMinutes(5), 1, out r);
        Assert.Equal("cooldown", r.Code);
        // the view now streams the chunks round the new keep, with logical footprints
        var v = WorldDesk.View(w, null, me, T0.AddMinutes(5));
        Assert.Equal((fx, fy), (v.focusX, v.focusY));
        Assert.Contains(v.objects, o => o.id == "p1" && o.w == 2 && o.h == 2 && o.x == fx && o.y == fy);
        Assert.All(v.objects, o => Assert.Contains(WorldGrid.ChunkOf(o.x, o.y).cx + "," + WorldGrid.ChunkOf(o.x, o.y).cy, v.chunks.Concat(new[] { "x" }).Concat(Neighbours(v.chunks))));
    }

    private static IEnumerable<string> Neighbours(List<string> chunks)
    {
        // an object's anchor may sit one chunk off when its footprint crosses into a streamed chunk
        foreach (var c in chunks)
        {
            var p = c.Split(',');
            int x = int.Parse(p[0]), y = int.Parse(p[1]);
            for (int dx = -1; dx <= 0; dx++) for (int dy = -1; dy <= 0; dy++) yield return (x + dx) + "," + (y + dy);
        }
    }

    [Fact]
    public void The_view_follows_a_focus_tile_for_coordinate_jumps()
    {
        var w = new WorldData { stateId = "state-001", stateName = "Ember March", sequence = 1 };
        var me = new WorldActor { Id = "p1", Name = "Aamir", KeepLevel = 5 };
        WorldDesk.Sync(w, null, me, T0);
        var v = WorldDesk.View(w, null, me, T0, 600, 600);
        Assert.Equal(9, v.chunks.Count);
        Assert.Contains(v.objects, o => o.id == "capital" && o.w == 10 && o.h == 10);
        var bad = WorldDesk.View(w, null, me, T0, 5000, 5);
        Assert.Equal((w.Castle("p1").x, w.Castle("p1").y), (bad.focusX, bad.focusY));
    }
}
