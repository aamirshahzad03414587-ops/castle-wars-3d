using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

/// <summary>t68u: a full state map, four resource sites on it, and the gather march (out, gather, home) with real carry, depletion and respawn.</summary>
public class GatherTests
{
    private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);

    private static WorldActor Lord(string id, string name, int keep, params (string unit, int count)[] home)
    {
        var a = new WorldActor { Id = id, Name = name, KeepLevel = keep };
        foreach (var h in home) a.Home.Add(new UnitCount { unitId = h.unit, tier = 1, count = h.count });
        return a;
    }

    private static CityState Purse() => new CityState { Buildings = new List<PlacedBuilding>(), Troops = new List<TroopStack>(), Resources = new ResourceBag() };

    private static WorldData Real() => new WorldData { stateId = "state-001", stateName = "Ember March", sequence = 1 };

    [Fact]
    public void A_real_state_fills_with_bots_once_and_a_newcomer_gets_a_level_0_keep_under_a_72h_shield()
    {
        var w = Real();
        var fx = WorldDesk.Sync(w, null, Lord("p1", "Aamir", 0), T0);
        Assert.Equal(w.cap - WorldDesk.NewcomerRoom + 1, w.castles.Count);
        Assert.True(w.filled);
        Assert.Equal(w.castles.Count - 1, w.castles.Count(c => c.bot));
        var me = w.Castle("p1");
        Assert.Equal(0, me.keepLevel);
        Assert.Equal(T0.ToUnixTimeSeconds() + 72 * 3600, me.shieldUntil);
        Assert.True(w.alliances.Count >= 2 && w.alliances.All(a => a.members.All(m => w.Castle(m) != null)));
        Assert.Equal(w.castles.Count, w.castles.Select(c => (c.x, c.y)).Distinct().Count());
        // a second visit does not add more bots
        int n = w.castles.Count;
        WorldDesk.Sync(w, null, Lord("p1", "Aamir", 0), T0.AddHours(1));
        Assert.Equal(n, w.castles.Count);
        var view = WorldDesk.View(w, null, Lord("p1", "Aamir", 0), T0);
        Assert.True(view.you.shielded);
        Assert.True(view.nearby.Count > 30);
    }

    [Fact]
    public void A_full_state_seats_a_newcomer_in_a_bots_place_and_never_over_the_cap()
    {
        var w = Real();
        w.cap = 60;
        WorldDesk.Sync(w, null, Lord("p0", "First", 0), T0);
        Assert.Equal(21, w.castles.Count); // 20 bots (60 - 40 newcomer slots) and the first lord
        // 39 more newcomers take the free slots, the next 10 each take a bot's place
        for (int i = 1; i < 50; i++) WorldDesk.Sync(w, null, Lord("p" + i, "Lord " + i, 0), T0);
        Assert.Equal(60, w.castles.Count);
        Assert.Equal(10, w.castles.Count(c => c.bot));
        Assert.All(w.alliances, a => Assert.All(a.members, m => Assert.NotNull(w.Castle(m))));
        Assert.Equal(60, w.castles.Select(c => (c.x, c.y)).Distinct().Count());
    }

    [Fact]
    public void The_map_has_all_four_sites_off_the_castle_slots()
    {
        var w = WorldDesk.Generate("state-1", "Ember March", 1, 960, 3, T0, false);
        Assert.InRange(w.nodes.Count, 200, WorldDesk.NodeCount + WorldDesk.WaterSiteCount);
        foreach (var kind in new[] { "food", "lumber", "stone", "ore", "water" }) Assert.Contains(w.nodes, n => n.kind == kind);
        Assert.All(w.nodes, n => Assert.InRange(n.level, 1, 5));
        Assert.All(w.nodes, n => Assert.Equal(WorldDesk.NodeAmount(n.level), n.amount));
        var castleSpots = new HashSet<(int, int)>(w.castles.Select(c => (c.x, c.y)));
        Assert.DoesNotContain(w.nodes, n => castleSpots.Contains((n.x, n.y)));
        Assert.Equal(w.nodes.Count, w.nodes.Select(n => (n.x, n.y)).Distinct().Count());
        // the same state seeds the same map
        var again = WorldDesk.Generate("state-1", "Ember March", 1, 960, 3, T0, false);
        Assert.Equal(w.nodes.Select(n => n.id + n.kind + n.x + "," + n.y), again.nodes.Select(n => n.id + n.kind + n.x + "," + n.y));
    }

    [Fact]
    public void A_gather_march_goes_out_gathers_its_carry_and_brings_it_home()
    {
        var w = WorldDesk.Generate("state-1", "Ember March", 1, 960, 3, T0, false);
        var me = Lord("p1", "Aamir", 1, ("swordsman", 5), ("archer", 2));
        WorldDesk.Sync(w, null, me, T0);
        var view = WorldDesk.View(w, null, me, T0);
        Assert.True(view.nodes.Count >= 20);
        var site = view.nodes.First(n => n.kind == "lumber");
        var node = WorldDesk.Node(w, site.id);
        UnitCatalog.TryGet("swordsman", out var sword);
        int load = 5 * sword.Load;

        var fx = WorldDesk.Apply(w, null, me, new WorldRequest { action = "gather", targetId = site.id, troops = new List<UnitCount> { new UnitCount { unitId = "swordsman", tier = 1, count = 5 } } }, Purse(), T0, 1, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(5, fx.TroopsOut.Sum(t => t.count));
        me.Home[0].count = 0; // the host took them out of the barracks
        var g = w.gathers.Single();
        Assert.Equal(load, g.capacity);
        Assert.Equal(site.marchSeconds, g.travel);
        Assert.Equal(node.id, g.nodeId);

        // a second column cannot work the same site
        var other = Lord("p2", "Bors", 1, ("archer", 3));
        WorldDesk.Apply(w, null, other, new WorldRequest { action = "gather", targetId = site.id, troops = new List<UnitCount> { new UnitCount { unitId = "archer", tier = 1, count = 3 } } }, Purse(), T0, 1, out r);
        Assert.Equal("occupied", r.Code);
        // and the one slot of a level-1 keep is in use
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "gather", targetId = view.nodes.First(n => n.kind == "stone").id, troops = new List<UnitCount> { new UnitCount { unitId = "archer", tier = 1, count = 2 } } }, Purse(), T0, 1, out r);
        Assert.Equal("march_slots", r.Code);

        // on the road: nothing reserved yet
        var mid = T0.AddSeconds(g.travel - 1);
        Assert.Empty(WorldDesk.Sync(w, null, me, mid).TroopsBack);
        Assert.Equal("outbound", WorldDesk.View(w, null, me, mid).gathers[0].phase);
        Assert.Equal(node.max, node.amount);

        // at the site: the carry is taken from the stock and the gathering takes carry / rate seconds
        var at = T0.AddSeconds(g.travel + 1);
        WorldDesk.Sync(w, null, me, at);
        Assert.Equal(node.max - load, node.amount);
        Assert.Equal("gathering", WorldDesk.View(w, null, me, at).gathers[0].phase);
        long gatherSeconds = (long)Math.Ceiling(load / WorldDesk.GatherRate(node.level));
        Assert.Equal(g.arrivesAt + gatherSeconds, g.gatherEndsAt);
        Assert.Equal(g.gatherEndsAt + g.travel, g.returnsAt);

        // on the way home the cargo is not paid yet; home, it is, with the soldiers
        var back = DateTimeOffset.FromUnixTimeSeconds(g.returnsAt - 1);
        var early = WorldDesk.Sync(w, null, me, back);
        Assert.Empty(early.TroopsBack);
        Assert.Equal("returning", WorldDesk.View(w, null, me, back).gathers[0].phase);
        Assert.True(string.IsNullOrEmpty(node.gatherId)); // the site is free for the next column
        var home = WorldDesk.Sync(w, null, me, DateTimeOffset.FromUnixTimeSeconds(g.returnsAt));
        Assert.Equal(5, home.TroopsBack.Sum(t => t.count));
        Assert.Equal(load, (int)home.Granted[ResourceId.Lumber]);
        Assert.Empty(w.gathers);
        // paid once
        Assert.False(WorldDesk.Sync(w, null, me, DateTimeOffset.FromUnixTimeSeconds(g.returnsAt + 60)).Granted.AnyNonZero());
    }

    [Fact]
    public void A_site_runs_dry_then_grows_back_and_a_recall_pays_only_what_was_gathered()
    {
        var w = WorldDesk.Generate("state-1", "Ember March", 1, 960, 3, T0, false);
        var me = Lord("p1", "Aamir", 20, ("cavalry", 400), ("swordsman", 10));
        WorldDesk.Sync(w, null, me, T0);
        var site = WorldDesk.View(w, null, me, T0).nodes.First(n => n.kind == "ore");
        var node = WorldDesk.Node(w, site.id);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "gather", targetId = site.id, troops = new List<UnitCount> { new UnitCount { unitId = "cavalry", tier = 1, count = 400 } } }, Purse(), T0, 1, out var r);
        Assert.True(r.Ok, r.Message);
        var g = w.gathers.Single();
        Assert.True(g.capacity > node.max);
        var done = DateTimeOffset.FromUnixTimeSeconds(T0.ToUnixTimeSeconds() + g.travel + 1);
        WorldDesk.Sync(w, null, me, done);
        Assert.Equal(node.max, g.cargo); // carry is capped by what the site holds
        Assert.Equal(0, node.amount);
        var home = WorldDesk.Sync(w, null, me, DateTimeOffset.FromUnixTimeSeconds(g.returnsAt));
        Assert.Equal(node.max, (int)home.Granted[ResourceId.Ore]);
        Assert.True(node.respawnAt > 0);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "gather", targetId = site.id, troops = new List<UnitCount> { new UnitCount { unitId = "swordsman", tier = 1, count = 10 } } }, Purse(), DateTimeOffset.FromUnixTimeSeconds(g.returnsAt), 1, out r);
        Assert.Equal("depleted", r.Code);
        WorldDesk.Sync(w, null, me, DateTimeOffset.FromUnixTimeSeconds(node.respawnAt));
        Assert.Equal(node.max, node.amount);
        Assert.Equal(0, node.respawnAt);

        // recall while gathering: only the gathered part comes home, the rest goes back to the site
        var t1 = DateTimeOffset.FromUnixTimeSeconds(node.max > 0 ? w.lastBotTick + 86400 : 0);
        WorldDesk.Sync(w, null, me, t1);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "gather", targetId = site.id, troops = new List<UnitCount> { new UnitCount { unitId = "swordsman", tier = 1, count = 10 } } }, Purse(), t1, 1, out r);
        Assert.True(r.Ok, r.Message);
        var g2 = w.gathers.Single();
        var working = t1.AddSeconds(g2.travel + 60);
        WorldDesk.Sync(w, null, me, working);
        int reserved = g2.cargo;
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "recall_gather", requestId = g2.id }, Purse(), working, 1, out r);
        Assert.True(r.Ok, r.Message);
        int gathered = (int)Math.Floor(WorldDesk.GatherRate(node.level) * 60);
        Assert.Equal(gathered, g2.cargo);
        Assert.Equal(node.max - gathered, node.amount);
        Assert.True(reserved > gathered);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "recall_gather", requestId = g2.id }, Purse(), working, 1, out r);
        Assert.Equal("returning", r.Code);
        var paid = WorldDesk.Sync(w, null, me, working.AddSeconds(g2.travel));
        Assert.Equal(gathered, (int)paid.Granted[ResourceId.Ore]);
        Assert.Equal(10, paid.TroopsBack.Sum(t => t.count));
    }

    [Fact]
    public void Recalled_on_the_road_comes_home_empty_in_the_time_it_walked()
    {
        var w = WorldDesk.Generate("state-1", "Ember March", 1, 960, 3, T0, false);
        var me = Lord("p1", "Aamir", 1, ("spearman", 4));
        WorldDesk.Sync(w, null, me, T0);
        var site = WorldDesk.View(w, null, me, T0).nodes.First(n => n.kind == "food");
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "gather", targetId = site.id, troops = new List<UnitCount> { new UnitCount { unitId = "spearman", tier = 1, count = 4 } } }, Purse(), T0, 1, out var r);
        var g = w.gathers.Single();
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "recall_gather", requestId = g.id }, Purse(), T0.AddSeconds(10), 1, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(T0.ToUnixTimeSeconds() + 20, g.returnsAt);
        var home = WorldDesk.Sync(w, null, me, T0.AddSeconds(20));
        Assert.Equal(4, home.TroopsBack.Sum(t => t.count));
        Assert.False(home.Granted.AnyNonZero());
        Assert.Equal(WorldDesk.Node(w, site.id).max, WorldDesk.Node(w, site.id).amount);
    }
}
