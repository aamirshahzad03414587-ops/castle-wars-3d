using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

/// <summary>M13: unique bot names, mail, rankings, timed events and chat moderation on the shared WorldDesk the server
/// and the offline realm both run.</summary>
public class SocialTests
{
    private static readonly DateTimeOffset Peace = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);   // Monday

    [Fact]
    public void Every_bot_lord_of_a_state_has_his_own_name_and_old_worlds_are_renamed_reversibly()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 960, 11, Peace, false);
        var bots = w.castles.Where(c => c.bot).ToList();
        Assert.Equal(960, bots.Count);
        Assert.Equal(bots.Count, bots.Select(c => c.lord).Distinct().Count());
        Assert.Contains(bots, c => c.lord.EndsWith(" II"));            // past the 480 pairings
        // a world saved before M13 with clashing names
        var old = WorldDesk.Generate("state-002", "River Crown", 2, 40, 3, Peace, false);
        old.castles[1].lord = old.castles[0].lord; old.castles[2].lord = old.castles[0].lord;
        string clash = old.castles[0].lord;
        old.namesUnique = false;
        old.Normalise();
        Assert.Equal(old.castles.Count, old.castles.Select(c => c.lord).Distinct().Count());
        Assert.Equal(clash, old.castles[1].lordWas);
        Assert.StartsWith("Keep of ", old.castles[1].name);
        WorldDesk.RollbackNames(old);
        Assert.Equal(clash, old.castles[1].lord);
        Assert.Equal(clash, old.castles[2].lord);
    }

    private static readonly DateTimeOffset War = new DateTimeOffset(2026, 12, 4, 19, 0, 0, TimeSpan.Zero);     // Friday 19:00 UTC

    private static WorldActor Lord(string id, string name, int keep = 10, params (string unit, int tier, int count)[] home)
    {
        var a = new WorldActor { Id = id, Name = name, KeepLevel = keep };
        foreach (var h in home) a.Home.Add(new UnitCount { unitId = h.unit, tier = h.tier, count = h.count });
        return a;
    }

    private static CityState Rich() => new CityState
    {
        Buildings = new List<PlacedBuilding>(), Troops = new List<TroopStack>(),
        Resources = ResourceBag.Of((ResourceId.Gold, 50000), (ResourceId.Food, 50000), (ResourceId.Stone, 50000), (ResourceId.Lumber, 50000))
    };

    private static WorldEffects Do(WorldData w, WorldData enemy, WorldActor a, WorldRequest req, DateTimeOffset now, out WorldResult r)
    {
        var fx = WorldDesk.Apply(w, enemy, a, req, Rich(), now, 9, out r);
        foreach (var t in fx.TroopsOut) Add(a.Home, t, -t.count);
        foreach (var t in fx.TroopsBack) Add(a.Home, t, t.count);
        return fx;
    }

    private static WorldEffects Visit(WorldData w, WorldData enemy, WorldActor a, DateTimeOffset now)
    {
        var fx = WorldDesk.Sync(w, enemy, a, now);
        foreach (var t in fx.TroopsBack) Add(a.Home, t, t.count);
        return fx;
    }

    private static void Add(List<UnitCount> home, UnitCount t, int delta)
    {
        var row = home.FirstOrDefault(x => x.unitId == t.unitId && x.tier == t.tier);
        if (row == null) home.Add(new UnitCount { unitId = t.unitId, tier = t.tier, count = delta }); else row.count += delta;
        home.RemoveAll(x => x.count <= 0);
    }

    private static WorldData State(int bots = 120) => WorldDesk.Generate("state-001", "Ember March", 1, bots, 11, Peace, false);

    [Fact]
    public void A_new_lord_gets_a_welcome_letter_with_gold_to_claim_once_and_mail_can_be_read_and_deleted()
    {
        var w = State();
        var me = Lord("me", "Aamir");
        Visit(w, null, me, Peace);
        var v = WorldDesk.View(w, null, me, Peace);
        var welcome = Assert.Single(v.mail);
        Assert.Equal("system", welcome.kind);
        Assert.Equal(WorldDesk.WelcomeGold, welcome.gold);
        Assert.Equal(1, v.mailUnread);
        Do(w, null, me, new WorldRequest { action = "mail_delete", requestId = welcome.id }, Peace, out var r);
        Assert.Equal("unclaimed", r.Code);                                     // gold first
        var fx = Do(w, null, me, new WorldRequest { action = "mail_claim", requestId = welcome.id }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(WorldDesk.WelcomeGold, (int)fx.Granted[ResourceId.Gold]);
        fx = Do(w, null, me, new WorldRequest { action = "mail_claim", requestId = welcome.id }, Peace, out r);
        Assert.Equal("nothing_to_claim", r.Code);
        Assert.Equal(0, (int)fx.Granted[ResourceId.Gold]);
        Visit(w, null, me, Peace.AddDays(1));
        Assert.Single(WorldDesk.View(w, null, me, Peace).mail);           // welcomed only once
        Do(w, null, me, new WorldRequest { action = "mail_delete", requestId = "read" }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Empty(WorldDesk.View(w, null, me, Peace).mail);
    }

    [Fact]
    public void Scouts_and_raids_write_letters_and_raids_count_kills_for_the_rankings()
    {
        var w = State();
        var me = Lord("me", "Aamir", 10, ("cavalry", 4, 400));
        me.WatchtowerLevel = 5;
        Visit(w, null, me, Peace);
        var keep = w.Castle("me");
        var target = w.castles.Where(c => c.bot && c.defense.Sum(d => d.count) > 0).OrderBy(c => Math.Abs(c.x - keep.x) + Math.Abs(c.y - keep.y)).First();
        Do(w, null, me, new WorldRequest { action = "scout", targetId = target.id }, Peace, out var r);
        Assert.True(r.Ok, r.Message);
        var col = WorldDesk.View(w, null, me, Peace).columns.Single();
        var at = DateTimeOffset.FromUnixTimeSeconds(col.arrivesAt + 1);
        Visit(w, null, me, at);
        var scoutMail = WorldDesk.View(w, null, me, at).mail.First(m => m.kind == "scout");
        Assert.Contains(target.name, scoutMail.subject);
        Assert.Contains("defenders", scoutMail.body);

        var home = new WorldData { stateId = "state-001", stateName = "Ember March", sequence = 1, filled = true };
        var enemy = WorldDesk.Generate("state-002", "River Crown", 2, 50, 3, Peace, false);
        var a = Lord("a", "Alice", 20, ("cavalry", 4, 400));
        var foe = enemy.castles.First(c => c.bot);
        Do(home, enemy, a, new WorldRequest { action = "attack", targetId = foe.id, troops = new List<UnitCount> { new UnitCount { unitId = "cavalry", tier = 4, count = 200 } } }, War, out r);
        Assert.True(r.Ok, r.Message);
        Visit(home, enemy, a, War.AddHours(1));
        var v = WorldDesk.View(home, enemy, a, War.AddHours(1));
        var battle = v.mail.First(m => m.kind == "battle");
        Assert.Contains(foe.name, battle.subject);
        Assert.True(v.kills > 0);
        Assert.Equal(v.kills, home.Castle("a").kills);
        Assert.Contains(v.rankKills, x => x.you && x.value == v.kills);
    }

    [Fact]
    public void Rankings_list_the_top_lords_and_alliances_with_your_own_row()
    {
        var w = State(300);
        var me = Lord("me", "Aamir", 2);
        Visit(w, null, me, Peace);
        var v = WorldDesk.View(w, null, me, Peace);
        Assert.Equal(21, v.rankPower.Count);                                  // top 20 + you
        Assert.True(v.rankPower.Take(20).Zip(v.rankPower.Skip(1).Take(19), (x, y) => x.value >= y.value).All(b => b));
        var mine = v.rankPower.Last();
        Assert.True(mine.you);
        Assert.Equal(v.youPowerRank, mine.rank);
        Assert.True(v.rankKills.Count >= 20 && v.rankKills[0].value > 0);   // bot lords have fought before
        Assert.NotEmpty(v.rankAlliances);
        Assert.True(v.rankAlliances.Zip(v.rankAlliances.Skip(1), (x, y) => x.value >= y.value).All(b => b));
    }

    [Fact]
    public void Timed_events_rotate_every_three_days_pay_gold_tiers_and_settle_rank_rewards_by_letter()
    {
        var w = State();
        var me = Lord("me", "Aamir");
        // find a Harvest Rush
        var t0 = Peace;
        while (WorldDesk.EventAt(t0.ToUnixTimeSeconds()).kind != "harvest") t0 = t0.AddDays(1);
        var ev = WorldDesk.EventAt(t0.ToUnixTimeSeconds());
        var start = DateTimeOffset.FromUnixTimeSeconds(ev.startsAt + 60);
        Assert.Equal(WorldDesk.EventSeconds, ev.endsAt - ev.startsAt);
        Assert.NotEqual(ev.kind, WorldDesk.EventAt(ev.endsAt).kind);
        Visit(w, null, me, start);
        Do(w, null, me, new WorldRequest { action = "event_claim", x = 0 }, start, out var r);
        Assert.Equal("not_yet", r.Code);
        WorldDesk.EventPoints(w, "me", "Aamir", "warpath", 5000, start.ToUnixTimeSeconds());   // the wrong event: nothing
        WorldDesk.EventPoints(w, "me", "Aamir", "harvest", 450, start.ToUnixTimeSeconds());
        var v = WorldDesk.View(w, null, me, start);
        Assert.Equal("Harvest Rush", v.events.name);
        Assert.Equal(450, v.events.points);
        Assert.True(v.events.tiers[1].reached && !v.events.tiers[2].reached);
        var fx = Do(w, null, me, new WorldRequest { action = "event_claim", x = 0 }, start, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(WorldDesk.EventTierGold[0], (int)fx.Granted[ResourceId.Gold]);
        Do(w, null, me, new WorldRequest { action = "event_claim", x = 0 }, start, out r);
        Assert.Equal("claimed", r.Code);
        // the event ends: rank gold (top ten, bots compete) and the unclaimed second tier arrive by letter, once
        WorldDesk.EventPoints(w, "me", "Aamir", "harvest", 5000, start.ToUnixTimeSeconds());
        var after = DateTimeOffset.FromUnixTimeSeconds(ev.endsAt + 30);
        Visit(w, null, me, after);
        Visit(w, null, me, after.AddMinutes(5));
        var results = WorldDesk.View(w, null, me, after).mail.Where(m => m.subject.StartsWith("Harvest Rush")).ToList();
        var letter = Assert.Single(results);
        Assert.Equal(WorldDesk.EventRankGold[0] + WorldDesk.EventTierGold[1] + WorldDesk.EventTierGold[2], letter.gold);
        Assert.Contains("1st", letter.body);
    }

    [Fact]
    public void Chat_moderation_masks_words_mutes_for_one_lord_and_three_reports_silence_for_an_hour()
    {
        var w = State();
        var lords = Enumerable.Range(0, 4).Select(i => Lord("p" + i, "Lord" + i, 6)).ToList();
        foreach (var l in lords) Visit(w, null, l, Peace);
        var talker = lords[0];
        Do(w, null, talker, new WorldRequest { action = "chat", kind = "kingdom", text = "you shit lords" }, Peace, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.Contains("s***", w.kingdomChat.Last().text);
        Do(w, null, lords[1], new WorldRequest { action = "mute", targetId = talker.Id }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        Assert.DoesNotContain(WorldDesk.View(w, null, lords[1], Peace).kingdomChat, l => l.fromId == talker.Id);
        Assert.Contains(WorldDesk.View(w, null, lords[2], Peace).kingdomChat, l => l.fromId == talker.Id);
        Do(w, null, lords[1], new WorldRequest { action = "unmute", targetId = talker.Id }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Contains(WorldDesk.View(w, null, lords[1], Peace).kingdomChat, l => l.fromId == talker.Id);
        for (int i = 1; i <= 3; i++)
        {
            Do(w, null, lords[i], new WorldRequest { action = "report_chat", targetId = talker.Id, text = "you s*** lords", kind = "kingdom" }, Peace.AddSeconds(i), out r);
            Assert.True(r.Ok, r.Message);
            Assert.Contains(WorldDesk.View(w, null, lords[i], Peace).mail, m => m.subject == "Report received");
        }
        Do(w, null, lords[1], new WorldRequest { action = "report_chat", targetId = talker.Id }, Peace.AddSeconds(9), out r);
        Assert.Contains("already reported", r.Message);
        Assert.Equal(3, w.chatReports.Count);
        var tv = WorldDesk.View(w, null, talker, Peace.AddSeconds(10));
        Assert.True(tv.silencedFor > 3500);
        Assert.Contains(tv.mail, m => m.subject.Contains("silenced"));
        Do(w, null, talker, new WorldRequest { action = "chat", kind = "kingdom", text = "hello" }, Peace.AddSeconds(20), out r);
        Assert.Equal("silenced", r.Code);
        Do(w, null, talker, new WorldRequest { action = "chat", kind = "kingdom", text = "hello again" }, Peace.AddSeconds(WorldDesk.SilenceSeconds + 30), out r);
        Assert.True(r.Ok, r.Message);
    }

    [Fact]
    public void Alliance_mail_reaches_every_lord_masked_and_once_every_ten_minutes()
    {
        var w = State();
        var a = Lord("a", "Alice", 6); var b = Lord("b", "Bob", 6);
        Visit(w, null, a, Peace); Visit(w, null, b, Peace);
        Do(w, null, a, new WorldRequest { action = "create_alliance", name = "Lantern Watch", tag = "LW" }, Peace, out var r);
        Assert.True(r.Ok, r.Message);
        Do(w, null, b, new WorldRequest { action = "join_alliance", allianceId = w.Castle("a").allianceId }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        Do(w, null, b, new WorldRequest { action = "alliance_mail", name = "Muster", text = "Rally at dusk, bring that bastard ore" }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        var got = WorldDesk.View(w, null, a, Peace).mail.First(m => m.kind == "alliance");
        Assert.Equal("Muster", got.subject);
        Assert.Contains("b******", got.body);
        Assert.Contains(WorldDesk.View(w, null, b, Peace).mail, m => m.kind == "alliance");
        Do(w, null, b, new WorldRequest { action = "alliance_mail", text = "again" }, Peace.AddMinutes(5), out r);
        Assert.Equal("rate_limited", r.Code);
        Do(w, null, b, new WorldRequest { action = "alliance_mail", text = "again" }, Peace.AddMinutes(11), out r);
        Assert.True(r.Ok, r.Message);
    }

    [Fact]
    public void Rollback_m13_drops_the_social_records()
    {
        var w = State();
        var me = Lord("me", "Aamir");
        Visit(w, null, me, Peace);
        Assert.NotEmpty(w.mail);
        WorldDesk.RollbackM13(w);
        Assert.Empty(w.mail);
        Assert.All(w.castles, c => Assert.Equal(0, c.kills));
        Assert.Equal(0, w.socialRev);
    }
}
