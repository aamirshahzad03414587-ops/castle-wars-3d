using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

public class EconomyChatTests
{
    private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private static CityState City(int gold)
    {
        var city = CityEngine.CreateNew(T0, Guid.NewGuid());
        city.Resources = ResourceBag.Of((ResourceId.Food, 5000), (ResourceId.Lumber, 5000), (ResourceId.Stone, 5000), (ResourceId.Ore, 5000), (ResourceId.Gold, gold));
        return city;
    }

    [Fact]
    public void No_building_mints_gold_any_more()
    {
        foreach (var def in BuildingCatalog.All)
            for (int lv = 1; lv <= 30; lv++) Assert.Equal(0m, def.Levels[lv - 1].ProductionPerHour[ResourceId.Gold]);
        var city = City(0);
        Assert.False(CityEngine.Place(city, Guid.NewGuid(), BuildingId.GoldMine, G.O + 0, G.O + 0, T0).Ok);
        Assert.DoesNotContain(CityEngine.BuildOptions(city, T0), o => o.Kind == BuildingId.GoldMine);
    }

    [Fact]
    public void Shop_spends_gold_for_crates_items_and_tickets_and_refuses_disabled_packs()
    {
        var p = Progress.CreateNew();
        var city = City(100);
        var fx = ProgressionDesk.Apply(p, new DeskRequest { action = "buy", offerId = "crate_lumber" }, city, T0, 1, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(20m, fx.Spent[ResourceId.Gold]);
        Assert.Equal(1000m, fx.Granted[ResourceId.Lumber]);
        ProgressionDesk.Apply(p, new DeskRequest { action = "buy", offerId = "buy_speed_any_15m", count = 2 }, city, T0, 1, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(2, Items.Count(p, "speed_any_15m"));
        ProgressionDesk.Apply(p, new DeskRequest { action = "buy", offerId = "pack_gold_550" }, city, T0, 1, out r);
        Assert.Equal("coming_soon", r.Code);
        ProgressionDesk.Apply(p, new DeskRequest { action = "buy", offerId = "skin_winter_keep" }, city, T0, 1, out r);
        Assert.Equal("coming_soon", r.Code);
        ProgressionDesk.Apply(p, new DeskRequest { action = "buy", offerId = "ticket" }, City(10), T0, 1, out r);
        Assert.Equal(RuleCodes.CannotAfford, r.Code);
        var view = ProgressionDesk.View(p, city, T0);
        Assert.Contains(view.shop, o => o.kind == "pack" && !o.enabled);
        Assert.Equal(2, p.Counter("shop_bought") - 1); // 1 crate + 2 items
    }

    [Fact]
    public void Login_reward_once_a_day_and_a_missed_day_restarts_the_week()
    {
        var p = Progress.CreateNew();
        var city = City(0);
        var fx = ProgressionDesk.Apply(p, new DeskRequest { action = "claim_login" }, city, T0, 1, out var r);
        Assert.True(r.Ok);
        Assert.Equal(20m, fx.Granted[ResourceId.Gold]);
        ProgressionDesk.Apply(p, new DeskRequest { action = "claim_login" }, city, T0.AddHours(3), 1, out r);
        Assert.Equal("claimed", r.Code);
        fx = ProgressionDesk.Apply(p, new DeskRequest { action = "claim_login" }, city, T0.AddDays(1), 1, out r);
        Assert.Equal(30m, fx.Granted[ResourceId.Gold]);
        Assert.Equal(2, p.loginStreak);
        fx = ProgressionDesk.Apply(p, new DeskRequest { action = "claim_login" }, city, T0.AddDays(3), 1, out r);
        Assert.Equal(20m, fx.Granted[ResourceId.Gold]);
        Assert.Equal(1, p.loginStreak);
    }

    [Fact]
    public void Daily_event_counts_todays_actions_and_pays_each_tier_once()
    {
        var p = Progress.CreateNew();
        var e = DailyEvents.Today(T0);
        Quests.Record(p, e.Event, e.Tiers[0], T0);
        var fx = ProgressionDesk.Apply(p, new DeskRequest { action = "claim_event", tier = 1 }, City(0), T0, 1, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal((decimal)e.Gold[0], fx.Granted[ResourceId.Gold]);
        ProgressionDesk.Apply(p, new DeskRequest { action = "claim_event", tier = 1 }, City(0), T0, 1, out r);
        Assert.Equal("claimed", r.Code);
        ProgressionDesk.Apply(p, new DeskRequest { action = "claim_event", tier = 2 }, City(0), T0, 1, out r);
        Assert.Equal("not_done", r.Code);
        // tomorrow is another contest, progress starts over
        var view = ProgressionDesk.View(p, City(0), T0.AddDays(1));
        Assert.NotEqual(e.Id, view.dailyEvent.id);
        Assert.Equal(0, view.dailyEvent.progress);
    }

    [Fact]
    public void Speed_ups_only_fit_their_timer_and_never_burn_more_than_needed()
    {
        var p = Progress.CreateNew();
        Items.Add(p, "speed_build_15m", 3);
        Items.Add(p, "speed_train_5m", 1);
        var timers = new DeskTimers { BuildSecondsLeft = 1000, TrainSecondsLeft = 0 };
        var fx = ProgressionDesk.Apply(p, new DeskRequest { action = "use_item", itemId = "speed_build_15m", target = "build", count = 3 }, City(0), T0, 1, out var r, timers);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(2, r.ItemsUsed);           // 2 × 900 s covers 1,000 s
        Assert.Equal(1000, fx.BuildSecondsSaved);
        Assert.Equal(1, Items.Count(p, "speed_build_15m"));
        ProgressionDesk.Apply(p, new DeskRequest { action = "use_item", itemId = "speed_build_15m", target = "train" }, City(0), T0, 1, out r, timers);
        Assert.Equal("wrong_item", r.Code);
        ProgressionDesk.Apply(p, new DeskRequest { action = "use_item", itemId = "speed_train_5m", target = "train" }, City(0), T0, 1, out r, timers);
        Assert.Equal("nothing_running", r.Code);
        ProgressionDesk.Apply(p, new DeskRequest { action = "use_item", itemId = "speed_any_60m", target = "build" }, City(0), T0, 1, out r, timers);
        Assert.Equal("no_item", r.Code);
    }

    [Fact]
    public void A_speed_up_on_research_finishes_the_study()
    {
        var p = Progress.CreateNew();
        p.hasResearchJob = true;
        p.researchJob = new ResearchJob { id = "agriculture", toLevel = 1, finishesAt = T0.AddSeconds(200).ToUnixTimeSeconds() };
        Items.Add(p, "speed_any_5m", 1);
        ProgressionDesk.Apply(p, new DeskRequest { action = "use_item", itemId = "speed_any_5m", target = "research" }, City(0), T0, 1, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.False(p.hasResearchJob);
        Assert.Equal(1, p.ResearchLevel("agriculture"));
    }

    [Fact]
    public void Finish_now_spends_two_gold_per_started_minute_and_hands_the_seconds_to_the_host()
    {
        var p = Progress.CreateNew();
        var timers = new DeskTimers { BuildSecondsLeft = 125, BuildLabel = "Farm 2" };
        var poor = City(0);
        poor.Resources = poor.Resources.Set(ResourceId.Gold, 5);
        var fx = ProgressionDesk.Apply(p, new DeskRequest { action = "finish_now", target = "build" }, poor, T0, 1, out var r, timers);
        Assert.Equal(RuleCodes.CannotAfford, r.Code);
        Assert.Equal(0, fx.BuildSecondsSaved);
        var rich = City(0);
        rich.Resources = rich.Resources.Set(ResourceId.Gold, 100);
        fx = ProgressionDesk.Apply(p, new DeskRequest { action = "finish_now", target = "build" }, rich, T0, 1, out r, timers);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(6m, fx.Spent[ResourceId.Gold]); // 3 started minutes × 2 gold
        Assert.Equal(125, fx.BuildSecondsSaved);
        ProgressionDesk.Apply(p, new DeskRequest { action = "finish_now", target = "train" }, rich, T0, 1, out r, timers);
        Assert.Equal("nothing_running", r.Code);
        Assert.Equal(2, Shop.Get("buy_speed_any_1m").Gold);
        Assert.Equal(60, Items.Get("speed_any_1m").Seconds);
    }

    // ---------------- chat ----------------

    private static WorldActor Lord(string id, string name, int keep) => new WorldActor { Id = id, Name = name, KeepLevel = keep, Power = 100 };

    private static WorldData Small()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 40, 3, T0, false);
        return w;
    }

    [Fact]
    public void Chat_opens_at_keep_4_with_kingdom_alliance_and_private_channels()
    {
        var w = Small();
        var low = Lord("low", "Lowly", 3);
        var me = Lord("me", "Aamir", 4);
        WorldDesk.Apply(w, null, low, new WorldRequest { action = "chat", kind = "kingdom", text = "hello" }, City(0), T0, 1, out var r);
        Assert.Equal("chat_locked", r.Code);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "kingdom", text = "Hello Ember March" }, City(0), T0, 1, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Contains(w.kingdomChat, c => c.fromId == "me" && c.text == "Hello Ember March");
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "alliance", text = "hi allies" }, City(0), T0.AddSeconds(5), 1, out r);
        Assert.Equal("no_alliance", r.Code);
        var bot = w.castles.First(c => c.bot);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "private", targetId = bot.id, text = "Well met" }, City(0), T0.AddSeconds(10), 1, out r);
        Assert.True(r.Ok, r.Message);
        var view = WorldDesk.View(w, null, me, T0.AddSeconds(10));
        Assert.True(view.chatUnlocked);
        Assert.Contains(view.privateChat, c => c.toId == bot.id && c.text == "Well met");
        Assert.DoesNotContain(WorldDesk.View(w, null, low, T0.AddSeconds(10)).privateChat, c => c.text == "Well met");
        // the bot lord answers on a later step
        WorldDesk.Sync(w, null, me, T0.AddMinutes(25));
        Assert.Contains(w.dms, c => c.fromId == bot.id && c.toId == "me");
    }

    [Fact]
    public void Chat_enforces_length_rate_limit_and_masks_profanity()
    {
        var w = Small();
        var me = Lord("me", "Aamir", 5);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "kingdom", text = new string('a', 201) }, City(0), T0, 1, out var r);
        Assert.Equal("too_long", r.Code);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "kingdom", text = "   " }, City(0), T0, 1, out r);
        Assert.Equal("bad_request", r.Code);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "kingdom", text = "what the fuck, sh1t happens at Scunthorpe" }, City(0), T0, 1, out r);
        Assert.True(r.Ok);
        Assert.Equal("what the f***, s*** happens at Scunthorpe", w.kingdomChat.Last().text);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "kingdom", text = "too fast" }, City(0), T0.AddSeconds(1), 1, out r);
        Assert.Equal("rate_limited", r.Code);
        for (int i = 1; i <= 4; i++)
        {
            WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "kingdom", text = "line " + i }, City(0), T0.AddSeconds(3 * i), 1, out r);
            Assert.True(r.Ok, r.Message);
        }
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "kingdom", text = "sixth" }, City(0), T0.AddSeconds(15), 1, out r);
        Assert.Equal("rate_limited", r.Code);
        WorldDesk.Apply(w, null, me, new WorldRequest { action = "chat", kind = "kingdom", text = "later" }, City(0), T0.AddSeconds(40), 1, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal("a******", ChatFilter.Mask("asshole"));
        Assert.Equal("classic assassin cocktail", ChatFilter.Mask("classic assassin cocktail"));
    }

    [Fact]
    public void Bot_lords_post_in_the_kingdom_channel_over_time()
    {
        var w = Small();
        var me = Lord("me", "Aamir", 4);
        WorldDesk.Sync(w, null, me, T0);
        int before = w.kingdomChat.Count;
        WorldDesk.Sync(w, null, me, T0.AddHours(6));
        Assert.True(w.kingdomChat.Count > before);
        Assert.All(w.kingdomChat, c => Assert.StartsWith("state-001-bot-", c.fromId));
    }

    [Fact]
    public void After_world_records_chat_alliance_and_gathered_loads_for_quests()
    {
        var p = Progress.CreateNew();
        var fx = new WorldEffects();
        fx.Gathered.Add(new GatherReturn { Id = "g1", Resource = ResourceId.Ore, Amount = 54, Soldiers = 3 });
        ProgressionDesk.AfterWorld(p, new WorldRequest { action = "chat", kind = "kingdom" }, WorldResult.Done(), fx, true, T0);
        Assert.Equal(1, p.Counter("chat_sent"));
        Assert.Equal(1, p.Counter("kingdom_chat"));
        Assert.Equal(1, p.Counter("alliance_joined"));
        Assert.Equal(54, p.Counter("gathered"));
        ProgressionDesk.AfterWorld(p, new WorldRequest { action = "chat" }, WorldResult.Fail("rate_limited", ""), null, true, T0);
        Assert.Equal(1, p.Counter("chat_sent"));
        Assert.Equal(1, p.Counter("alliance_joined"));
    }
}
