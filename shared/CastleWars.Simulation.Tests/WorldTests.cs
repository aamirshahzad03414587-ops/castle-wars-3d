using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

public class WorldTests
{
    private static readonly DateTimeOffset Peace = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);   // Monday
    private static readonly DateTimeOffset War = new DateTimeOffset(2026, 12, 4, 19, 0, 0, TimeSpan.Zero);     // Friday 19:00 UTC

    private static WorldActor Lord(string id, string name, int keep = 10, params (string unit, int tier, int count)[] home)
    {
        var a = new WorldActor { Id = id, Name = name, KeepLevel = keep };
        foreach (var h in home) a.Home.Add(new UnitCount { unitId = h.unit, tier = h.tier, count = h.count });
        return a;
    }

    private static CityState Rich()
    {
        return new CityState { Buildings = new List<PlacedBuilding>(), Troops = new List<TroopStack>(), Resources = ResourceBag.Of((ResourceId.Gold, 50000), (ResourceId.Food, 50000)) };
    }

    private static WorldData Empty(string id = "state-001", int seq = 1) => new WorldData { stateId = id, stateName = KingdomRules.StateName(seq), sequence = seq, filled = true };

    [Fact]
    public void A_generated_state_holds_up_to_a_thousand_castles_on_the_map()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 999, 7, Peace, false);
        WorldDesk.Sync(w, null, Lord("me", "Aamir"), Peace);
        Assert.Equal(1000, w.castles.Count);
        Assert.Equal(1000, w.castles.Select(c => c.id).Distinct().Count());
        Assert.All(w.castles, c => { Assert.InRange(c.x, 0, WorldDesk.MapSize - 1); Assert.InRange(c.y, 0, WorldDesk.MapSize - 1); });
        Assert.True(w.alliances.Count >= 2);
        Assert.All(w.alliances, a => Assert.InRange(a.members.Count, 1, WorldDesk.AllianceMembers));
        var view = WorldDesk.View(w, null, Lord("me", "Aamir"), Peace);
        Assert.Equal(1000, view.castleCount);
        Assert.True(view.nearby.Count > 30);
        Assert.True(view.nearby[0].you);
    }

    [Fact]
    public void Founding_an_alliance_costs_gold_and_names_are_unique_then_members_chat_and_leave()
    {
        var w = Empty();
        var a = Lord("a", "Alice"); var b = Lord("b", "Bors");
        WorldDesk.Sync(w, null, b, Peace);
        var fx = WorldDesk.Apply(w, null, a, new WorldRequest { action = "create_alliance", name = "Iron Oath", tag = "iox" }, Rich(), Peace, 1, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(WorldDesk.AllianceGold, (int)fx.Spent[ResourceId.Gold]);
        Assert.Equal("IOX", w.alliances[0].tag);
        WorldDesk.Apply(w, null, b, new WorldRequest { action = "create_alliance", name = "iron oath", tag = "ZZ" }, Rich(), Peace, 1, out r);
        Assert.False(r.Ok);
        var poor = new CityState { Buildings = new List<PlacedBuilding>(), Troops = new List<TroopStack>(), Resources = new ResourceBag() };
        WorldDesk.Apply(w, null, b, new WorldRequest { action = "create_alliance", name = "Other", tag = "OT" }, poor, Peace, 1, out r);
        Assert.Equal(RuleCodes.CannotAfford, r.Code);
        WorldDesk.Apply(w, null, b, new WorldRequest { action = "join_alliance", allianceId = w.alliances[0].id }, Rich(), Peace, 1, out r);
        Assert.True(r.Ok);
        WorldDesk.Apply(w, null, b, new WorldRequest { action = "chat", text = "Hold the <b>gate</b>!" }, Rich(), Peace, 1, out r);
        Assert.True(r.Ok);
        Assert.Contains(w.alliances[0].chat, c => c.fromName == "Bors" && c.text == "Hold the bgate/b!");
        WorldDesk.Apply(w, null, a, new WorldRequest { action = "leave_alliance" }, Rich(), Peace, 1, out r);
        Assert.True(r.Ok);
        Assert.Equal("b", w.alliances[0].leaderId);
    }

    [Fact]
    public void Allies_help_a_build_timer_and_the_requester_collects_the_seconds()
    {
        var w = Empty();
        var a = Lord("a", "Alice"); a.Building = true; a.BuildingLabel = "Barracks 5";
        var b = Lord("b", "Bors"); var c = Lord("c", "Cai");
        WorldDesk.Apply(w, null, a, new WorldRequest { action = "create_alliance", name = "Hearth", tag = "HH" }, Rich(), Peace, 1, out _);
        foreach (var x in new[] { b, c }) WorldDesk.Apply(w, null, x, new WorldRequest { action = "join_alliance", allianceId = w.alliances[0].id }, Rich(), Peace, 1, out _);
        WorldDesk.Apply(w, null, a, new WorldRequest { action = "request_help", kind = "build" }, Rich(), Peace, 1, out var r);
        Assert.True(r.Ok, r.Message);
        WorldDesk.Apply(w, null, a, new WorldRequest { action = "request_help", kind = "research" }, Rich(), Peace, 1, out r);
        Assert.Equal("nothing_running", r.Code);
        WorldDesk.Apply(w, null, b, new WorldRequest { action = "help_all" }, Rich(), Peace, 1, out r);
        Assert.True(r.Ok);
        WorldDesk.Apply(w, null, b, new WorldRequest { action = "help_all" }, Rich(), Peace, 1, out r);
        Assert.False(r.Ok); // one help per ally per request
        WorldDesk.Apply(w, null, c, new WorldRequest { action = "help", requestId = w.alliances[0].help[0].id }, Rich(), Peace, 1, out r);
        var fx = WorldDesk.Sync(w, null, a, Peace.AddSeconds(5));
        Assert.Equal(2 * WorldDesk.HelpSeconds, fx.BuildSecondsSaved);
        Assert.Equal(0, WorldDesk.Sync(w, null, a, Peace.AddSeconds(6)).BuildSecondsSaved); // paid once
    }

    [Fact]
    public void Reinforcements_leave_home_respect_the_keep_cap_and_come_back()
    {
        var w = Empty();
        var a = Lord("a", "Alice", 10, ("spearman", 2, 500));
        var b = Lord("b", "Bors", 1);
        WorldDesk.Apply(w, null, a, new WorldRequest { action = "create_alliance", name = "Hearth", tag = "HH" }, Rich(), Peace, 1, out _);
        WorldDesk.Apply(w, null, b, new WorldRequest { action = "join_alliance", allianceId = w.alliances[0].id }, Rich(), Peace, 1, out _);
        var send = new List<UnitCount> { new UnitCount { unitId = "spearman", tier = 2, count = Reinforcements.Cap(1) + 1 } };
        WorldDesk.Apply(w, null, a, new WorldRequest { action = "reinforce", targetId = "b", troops = send }, Rich(), Peace, 1, out var r);
        Assert.Equal("garrison_full", r.Code);
        send[0].count = 10;
        var fx = WorldDesk.Apply(w, null, a, new WorldRequest { action = "reinforce", targetId = "b", troops = send }, Rich(), Peace, 1, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(10, fx.TroopsOut.Sum(t => t.count));
        var change = Assert.Single(fx.Garrison);
        Assert.Equal("b", change.TargetId);
        var host = Progress.CreateNew();
        WorldDesk.House(host, change, Peace);
        Assert.Equal(10, Garrison.Count(host));
        fx = WorldDesk.Apply(w, null, a, new WorldRequest { action = "recall_reinforcement", targetId = "b" }, Rich(), Peace, 1, out r);
        Assert.True(r.Ok);
        Assert.Equal(10, fx.TroopsBack.Sum(t => t.count));
        Assert.True(Assert.Single(fx.Garrison).Remove);
    }

    [Fact]
    public void A_host_that_sends_allies_home_returns_them_to_their_sender()
    {
        var w = Empty();
        var a = Lord("a", "Alice", 10, ("archer", 1, 40));
        var b = Lord("b", "Bors", 5);
        WorldDesk.Apply(w, null, a, new WorldRequest { action = "create_alliance", name = "Hearth", tag = "HH" }, Rich(), Peace, 1, out _);
        WorldDesk.Apply(w, null, b, new WorldRequest { action = "join_alliance", allianceId = w.alliances[0].id }, Rich(), Peace, 1, out _);
        WorldDesk.Apply(w, null, a, new WorldRequest { action = "reinforce", targetId = "b", troops = new List<UnitCount> { new UnitCount { unitId = "archer", tier = 1, count = 12 } } }, Rich(), Peace, 1, out var r);
        Assert.True(r.Ok);
        b.GarrisonFrom.Clear();          // Bors pressed SEND HOME in his garrison tab
        WorldDesk.Sync(w, null, b, Peace.AddMinutes(1));
        var fx = WorldDesk.Sync(w, null, a, Peace.AddMinutes(2));
        Assert.Equal(12, fx.TroopsBack.Sum(t => t.count));
        Assert.Empty(w.reinforcements);
    }

    [Fact]
    public void Cross_state_raids_only_happen_in_the_weekend_war_and_score_for_the_state()
    {
        var w = Empty("state-001", 1);
        var enemy = WorldDesk.Generate("state-002", "River Crown", 2, 50, 3, Peace, false);
        var a = Lord("a", "Alice", 20, ("cavalry", 4, 400), ("spearman", 4, 400));
        var weakest = enemy.castles.OrderBy(c => c.power).First();
        var army = new List<UnitCount> { new UnitCount { unitId = "cavalry", tier = 4, count = 300 }, new UnitCount { unitId = "spearman", tier = 4, count = 300 } };
        WorldDesk.Apply(w, enemy, a, new WorldRequest { action = "attack", targetId = weakest.id, troops = army }, Rich(), Peace, 9, out var r);
        Assert.Equal("war_closed", r.Code);
        var sent = WorldDesk.Apply(w, enemy, a, new WorldRequest { action = "attack", targetId = weakest.id, troops = army }, Rich(), War, 9, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Null(sent.Battle);                              // the column marches first
        Assert.Equal(600, sent.TroopsOut.Sum(t => t.count));
        var marching = WorldDesk.View(w, enemy, a, War).war.marching;
        Assert.Single(marching);
        Assert.Equal(War.ToUnixTimeSeconds() + WorldDesk.RaidMarchSeconds, marching[0].arrivesAt);
        a.Home = new List<UnitCount> { new UnitCount { unitId = "cavalry", tier = 4, count = 100 }, new UnitCount { unitId = "spearman", tier = 4, count = 100 } };
        Assert.Null(WorldDesk.Sync(w, enemy, a, War.AddMinutes(2)).Battle);
        var fx = WorldDesk.Sync(w, enemy, a, War.AddSeconds(WorldDesk.RaidMarchSeconds));
        Assert.NotNull(fx.Battle);
        Assert.Single(fx.Battles);
        Assert.Equal("attacker", fx.Battle.Winner);
        Assert.True(w.war.ourScore > 0);
        Assert.Equal(w.war.ourScore, enemy.war.theirScore);
        Assert.True(weakest.shieldUntil > War.ToUnixTimeSeconds());
        Assert.Empty(w.raids);
        // M12: the survivors and the loot walk home; they are paid when the return column reaches the keep
        Assert.Empty(fx.TroopsBack);
        Assert.Equal(0, fx.Granted[ResourceId.Ore]);
        var road = WorldDesk.View(w, enemy, a, War.AddSeconds(WorldDesk.RaidMarchSeconds + 10)).columns;
        Assert.Single(road);
        Assert.Equal("return", road[0].kind);
        Assert.Contains("ore", road[0].loot);
        var home = WorldDesk.Sync(w, enemy, a, War.AddSeconds(2 * WorldDesk.RaidMarchSeconds));
        Assert.InRange(home.TroopsBack.Sum(t => t.count), 1, 600);
        Assert.True(home.Granted[ResourceId.Ore] > 0); // war loot is ore now; gold is premium
        Assert.Empty(w.marches);
        WorldDesk.Apply(w, enemy, a, new WorldRequest { action = "attack", targetId = weakest.id, troops = new List<UnitCount> { new UnitCount { unitId = "cavalry", tier = 4, count = 10 } } }, Rich(), War.AddMinutes(4), 9, out r);
        Assert.Equal("shielded", r.Code);
        var view = WorldDesk.View(w, enemy, a, War);
        Assert.True(view.war.open);
        Assert.Equal("River Crown", view.war.enemyStateName);
        Assert.NotEmpty(view.war.targets);
    }

    [Fact]
    public void Bot_allies_chat_answer_help_calls_and_garrison_a_player_over_time()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 300, 11, Peace, false);
        var me = Lord("me", "Aamir", 12); me.Building = true; me.BuildingLabel = "Academy 9";
        var al = w.alliances.OrderByDescending(x => x.members.Count).First();
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "join_alliance", allianceId = al.id }, Rich(), Peace, 1, out var r);
        Assert.True(r.Ok);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "request_help", kind = "build" }, Rich(), Peace, 1, out r);
        int chatBefore = al.chat.Count;
        var fx = WorldDesk.Sync(w, null!, me, Peace.AddHours(12));
        Assert.True(fx.BuildSecondsSaved > 0, "help=" + al.help.Count + " members=" + al.members.Count + " in=" + w.Castle("me").allianceId + " al=" + al.id + " tick=" + w.lastBotTick);
        Assert.True(al.chat.Count > chatBefore || al.chat.Count == WorldDesk.ChatKeep);
        Assert.Contains(fx.Garrison, g => g.TargetId == "me");
    }

    [Fact]
    public void States_pair_up_for_the_war()
    {
        Assert.Equal(2, WorldDesk.WarPartner(1));
        Assert.Equal(1, WorldDesk.WarPartner(2));
        Assert.Equal(4, WorldDesk.WarPartner(3));
    }

    [Fact]
    public void A_column_that_arrives_after_the_war_window_turns_back_unfought()
    {
        var w = Empty("state-001", 1);
        var enemy = WorldDesk.Generate("state-002", "River Crown", 2, 50, 3, Peace, false);
        var a = Lord("a", "Alice", 20, ("cavalry", 4, 400));
        var target = enemy.castles.First(c => c.bot);
        var lastMinute = WarWindow.Evaluate(War).EndsAt.AddSeconds(-60);
        WorldDesk.Apply(w, enemy, a, new WorldRequest { action = "attack", targetId = target.id, troops = new List<UnitCount> { new UnitCount { unitId = "cavalry", tier = 4, count = 50 } } }, Rich(), lastMinute, 9, out var r);
        Assert.True(r.Ok, r.Message);
        var fx = WorldDesk.Sync(w, enemy, a, lastMinute.AddSeconds(WorldDesk.RaidMarchSeconds));
        Assert.Null(fx.Battle);
        Assert.Empty(fx.TroopsBack);                       // M12: they walk home first
        fx = WorldDesk.Sync(w, enemy, a, lastMinute.AddSeconds(2 * WorldDesk.RaidMarchSeconds));
        Assert.Equal(50, fx.TroopsBack.Sum(t => t.count));
    }

    [Fact]
    public void Raided_bot_keeps_grow_their_garrison_back_slowly()
    {
        var enemy = WorldDesk.Generate("state-002", "River Crown", 2, 20, 3, Peace, false);
        var keep = enemy.castles.First(c => c.bot);
        int full = keep.full.Sum(d => d.count);
        Assert.Equal(full, keep.defense.Sum(d => d.count));
        keep.defense.Clear();
        long t = Peace.ToUnixTimeSeconds();
        WorldDesk.Recover(enemy, t);                       // first call only starts the clock
        WorldDesk.Recover(enemy, t + 10 * 60);             // under one step: nothing yet
        Assert.Equal(0, keep.defense.Sum(d => d.count));
        WorldDesk.Recover(enemy, t + 3600);                // four 15-minute steps
        int hour = keep.defense.Sum(d => d.count);
        Assert.InRange(hour, 0, Math.Max(1, full * 4 / 100));   // 1% of full per step
        for (int h = 2; h <= 30; h++) WorldDesk.Recover(enemy, t + 3600 * h);   // hourly visits for a day and more: full, never above
        Assert.Equal(full, keep.defense.Sum(d => d.count));
    }

    [Fact]
    public void Bot_chat_uses_proper_plurals()
    {
        Assert.Equal("swordsmen", WorldDesk.Plural("swordsman", 13));
        Assert.Equal("spearmen", WorldDesk.Plural("spearman", 2));
        Assert.Equal("archers", WorldDesk.Plural("archer", 5));
        Assert.Equal("swordsman", WorldDesk.Plural("swordsman", 1));
    }
}
