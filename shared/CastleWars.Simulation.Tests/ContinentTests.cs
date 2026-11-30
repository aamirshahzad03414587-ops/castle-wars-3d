using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

namespace CastleWars.Simulation.Tests;

/// <summary>t75u/t76u: one state = one map with all four continents, 900-1,000 keeps in total, random landing.</summary>
public class ContinentTests
{
    private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);
    private static WorldActor Lord(string id, string name) => new WorldActor { Id = id, Name = name, KeepLevel = 1 };

    [Fact]
    public void A_full_state_spreads_a_thousand_keeps_over_four_continents_on_land()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 1000, 7, Now, false);
        Assert.Equal(1000, w.castles.Count);
        var by = w.castles.GroupBy(c => Continents.At(c.x, c.y)).ToDictionary(g => g.Key, g => g.Count());
        Assert.False(by.ContainsKey(Continents.Water), "no keep stands in the straits");
        foreach (var id in Continents.All) Assert.InRange(by[id], 240, 260);
        Assert.Equal(1000, w.castles.Select(c => (c.x, c.y)).Distinct().Count());
        Assert.All(w.castles, c => { Assert.InRange(c.x, 0, WorldDesk.MapSize - 1); Assert.InRange(c.y, 0, WorldDesk.MapSize - 1); });
        // much larger than the old 210-tile round realm
        Assert.True(WorldDesk.MapSize >= 400);
        int spread = w.castles.Max(c => c.x) - w.castles.Min(c => c.x);
        Assert.True(spread > 300, "keeps cover the whole map, " + spread);
        var nodes = w.nodes.GroupBy(n => Continents.At(n.x, n.y)).ToDictionary(g => g.Key, g => g.Count());
        Assert.False(nodes.ContainsKey(Continents.Water));
        foreach (var id in Continents.All) Assert.True(nodes[id] >= 100, id + " sites " + nodes[id]);
    }

    [Fact]
    public void Newcomers_land_on_a_random_continent_and_the_state_holds_a_thousand_in_total()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 960, 7, Now, false);
        var landed = new Dictionary<string, int>();
        for (int i = 0; i < 80; i++)
        {
            var id = "player-" + i;
            WorldDesk.Sync(w, null, Lord(id, "Lord " + i), Now.AddSeconds(i));
            var c = w.Castle(id);
            var at = Continents.At(c.x, c.y);
            Assert.Equal(Continents.All[Continents.LandingFor(id)], at);
            landed[at] = landed.TryGetValue(at, out var n) ? n + 1 : 1;
        }
        Assert.Equal(4, landed.Count);
        Assert.All(landed.Values, n => Assert.InRange(n, 8, 40));
        Assert.Equal(1000, w.castles.Count);
        Assert.Equal(w.castles.Count, w.castles.Select(c => (c.x, c.y)).Distinct().Count());
        Assert.Equal(80, w.castles.Count(c => !c.bot));
    }

    [Fact]
    public void An_old_round_realm_is_laid_out_again_without_losing_anyone()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 300, 7, Now, false);
        foreach (var c in w.castles) { c.x = 100 + c.x % 10; c.y = 100; } // pretend: old 210-tile positions
        w.layout = 0;
        var before = w.castles.Select(c => (c.id, c.keepLevel, c.allianceId)).ToList();
        WorldDesk.Sync(w, null, Lord("me", "Aamir"), Now);
        Assert.Equal(WorldDesk.LayoutVersion, w.layout);
        Assert.Equal(before, w.castles.Where(c => c.id != "me").Select(c => (c.id, c.keepLevel, c.allianceId)).ToList());
        Assert.All(w.castles, c => Assert.NotEqual(Continents.Water, Continents.At(c.x, c.y)));
        Assert.Equal(w.castles.Count, w.castles.Select(c => (c.x, c.y)).Distinct().Count());
        Assert.True(w.nodes.Count >= WorldDesk.NodeCount - 10);
    }

    [Fact]
    public void The_view_names_each_continent_and_the_one_you_stand_on()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 900, 7, Now, false);
        WorldDesk.Sync(w, null, Lord("me", "Aamir"), Now);
        var v = WorldDesk.View(w, null, Lord("me", "Aamir"), Now);
        Assert.Equal(WorldDesk.MapSize, v.mapSize);
        Assert.Equal(4, v.continents.Count);
        Assert.Single(v.continents, c => c.yours);
        Assert.Equal(v.you.continent, v.continents.Single(c => c.yours).id);
        Assert.Equal(901, v.continents.Sum(c => c.keeps));
        Assert.Equal(1, v.continents.Sum(c => c.players));
        Assert.All(v.nearby, c => Assert.Contains(c.continent, Continents.All));
        Assert.True(v.nearby.Count <= 72 && v.nodes.Count <= 48, "the client still draws a bounded neighbourhood");
        Assert.Equal(Terrain.Mountains, Continents.Battlefield(Continents.Snow));
        Assert.Equal(Terrain.Swamp, Continents.Battlefield(Continents.Marsh));
    }
}
