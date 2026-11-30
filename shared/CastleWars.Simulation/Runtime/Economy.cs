using System;
using System.Collections.Generic;
using System.Globalization;

namespace CastleWars.Simulation
{
    // ------------------------------------------------------------------------------------------------
    // Gold coins, speed-up items, the shop, the daily login reward and the daily event (t74u).
    // Gold is the premium currency: no building mints it. It comes from the starter quests, daily and
    // weekly quests, the login reward and the daily event, and is spent in the shop. Real-money gold packs
    // are listed but disabled: there is no purchase path in this build.
    // Everything is a pure function over Progress plus the city purse; the server and the offline realm
    // both call these through ProgressionDesk.
    // ------------------------------------------------------------------------------------------------

    public sealed class ItemDef
    {
        public string Id;
        public string Name;
        /// <summary>"build", "train" or "any" (build, train or research).</summary>
        public string Kind;
        public int Seconds;
    }

    public static class Items
    {
        public static readonly IReadOnlyList<ItemDef> All = new List<ItemDef>
        {
            I("speed_build_5m", "Build speed-up 5m", "build", 300),
            I("speed_build_15m", "Build speed-up 15m", "build", 900),
            I("speed_build_60m", "Build speed-up 1h", "build", 3600),
            I("speed_train_5m", "Training speed-up 5m", "train", 300),
            I("speed_train_15m", "Training speed-up 15m", "train", 900),
            I("speed_train_60m", "Training speed-up 1h", "train", 3600),
            I("speed_any_1m", "Speed-up 1m", "any", 60),
            I("speed_any_5m", "Speed-up 5m", "any", 300),
            I("speed_any_15m", "Speed-up 15m", "any", 900),
            I("speed_any_60m", "Speed-up 1h", "any", 3600),
            I("speed_any_3h", "Speed-up 3h", "any", 10800)
        };

        private static ItemDef I(string id, string name, string kind, int seconds) => new ItemDef { Id = id, Name = name, Kind = kind, Seconds = seconds };

        public static ItemDef Get(string id)
        {
            foreach (var i in All) if (i.Id == id) return i;
            return null;
        }

        public static int Count(Progress p, string id)
        {
            foreach (var e in p.items) if (e.id == id) return e.level;
            return 0;
        }

        public static void Add(Progress p, string id, int n)
        {
            if (n <= 0 || Get(id) == null) return;
            foreach (var e in p.items) if (e.id == id) { e.level += n; return; }
            p.items.Add(new LevelEntry { id = id, level = n });
        }

        public static bool Take(Progress p, string id, int n)
        {
            for (int i = 0; i < p.items.Count; i++)
            {
                var e = p.items[i];
                if (e.id != id) continue;
                if (e.level < n) return false;
                e.level -= n;
                if (e.level == 0) p.items.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>Whether an item of this kind can shorten that timer ("build", "train" or "research").</summary>
        public static bool Fits(ItemDef item, string target) => item.Kind == "any" || item.Kind == target;

        public static string Describe(List<LevelEntry> grants)
        {
            var parts = new List<string>();
            if (grants != null) foreach (var g in grants) { var d = Get(g.id); parts.Add(g.level + "× " + (d != null ? d.Name : g.id)); }
            return string.Join(", ", parts);
        }
    }

    /// <summary>The running timers a speed-up can land on, as the host sees them (the desk does not own training orders or build rows).</summary>
    public sealed class DeskTimers
    {
        public int BuildSecondsLeft;
        public string BuildLabel = "";
        public int TrainSecondsLeft;
        public string TrainLabel = "";
    }

    public sealed class ShopOffer
    {
        public string Id;
        public string Name;
        /// <summary>"resource", "item", "ticket", "skin" or "pack".</summary>
        public string Kind;
        public int Gold;
        public ResourceBag Grant = new ResourceBag();
        public string ItemId = "";
        public int ItemCount;
        public int Tickets;
        public bool Enabled = true;
        public string Note = "";
    }

    public static class Shop
    {
        public static readonly IReadOnlyList<ShopOffer> Offers = new List<ShopOffer>
        {
            Res("crate_food", "Food crate (1,000 food)", 20, ResourceId.Food, 1000),
            Res("crate_lumber", "Lumber crate (1,000 lumber)", 20, ResourceId.Lumber, 1000),
            Res("crate_stone", "Stone crate (1,000 stone)", 20, ResourceId.Stone, 1000),
            Res("crate_ore", "Ore crate (500 ore)", 25, ResourceId.Ore, 500),
            Item("buy_speed_any_1m", "speed_any_1m", 2),
            Item("buy_speed_any_5m", "speed_any_5m", 10),
            Item("buy_speed_any_15m", "speed_any_15m", 25),
            Item("buy_speed_any_60m", "speed_any_60m", 80),
            Item("buy_speed_any_3h", "speed_any_3h", 200),
            new ShopOffer { Id = "ticket", Name = "Summon ticket", Kind = "ticket", Gold = HeroSummons.TicketGoldPrice, Tickets = 1 },
            Off("skin_ember_banner", "Ember Crown banners (keep skin)", "skin", 300, "Skins are coming soon."),
            Off("skin_winter_keep", "Winter keep (keep skin)", "skin", 500, "Skins are coming soon."),
            Off("pack_gold_100", "100 gold", "pack", 0, "Real-money purchases are coming soon."),
            Off("pack_gold_550", "550 gold", "pack", 0, "Real-money purchases are coming soon."),
            Off("pack_gold_1200", "1,200 gold", "pack", 0, "Real-money purchases are coming soon."),
            Off("pack_gold_2500", "2,500 gold", "pack", 0, "Real-money purchases are coming soon.")
        };

        private static ShopOffer Res(string id, string name, int gold, ResourceId res, int amount) => new ShopOffer { Id = id, Name = name, Kind = "resource", Gold = gold, Grant = ResourceBag.Of((res, amount)) };
        private static ShopOffer Item(string id, string item, int gold) => new ShopOffer { Id = id, Name = Items.Get(item).Name, Kind = "item", Gold = gold, ItemId = item, ItemCount = 1 };
        private static ShopOffer Off(string id, string name, string kind, int gold, string note) => new ShopOffer { Id = id, Name = name, Kind = kind, Gold = gold, Enabled = false, Note = note };

        public static ShopOffer Get(string id)
        {
            foreach (var o in Offers) if (o.Id == id) return o;
            return null;
        }

        public static ProgressResult Buy(Progress p, string offerId, int count, ResourceBag purse)
        {
            var offer = Get(offerId ?? "");
            if (offer == null) return ProgressResult.Fail(RuleCodes.NotFound, "That is not on the merchant's table.");
            if (!offer.Enabled) return ProgressResult.Fail("coming_soon", offer.Note);
            if (count < 1) count = 1;
            if (count > 50) return ProgressResult.Fail("bad_request", "Buy at most 50 at a time.");
            var cost = ResourceBag.Of((ResourceId.Gold, (decimal)offer.Gold * count));
            if (!purse.CanAfford(cost)) return ProgressResult.Fail(RuleCodes.CannotAfford, offer.Name + " costs " + offer.Gold * count + " gold. You have " + (int)purse[ResourceId.Gold] + ".");
            var r = ProgressResult.Done();
            r.Spent = cost;
            var grant = new ResourceBag();
            for (int i = 0; i < count; i++) grant = grant.Add(offer.Grant);
            r.Granted = grant;
            if (!string.IsNullOrEmpty(offer.ItemId)) Items.Add(p, offer.ItemId, offer.ItemCount * count);
            if (offer.Tickets > 0) { p.tickets += offer.Tickets * count; r.TicketsGranted = offer.Tickets * count; }
            p.Bump("shop_bought", count);
            return r;
        }
    }

    public sealed class LoginDay { public int Day; public int Gold; public string ItemId = ""; public int ItemCount; }

    /// <summary>A seven-day login calendar. One claim per UTC day; missing a day starts the week again.</summary>
    public static class LoginRewards
    {
        public static readonly IReadOnlyList<LoginDay> Days = new List<LoginDay>
        {
            new LoginDay { Day = 1, Gold = 20, ItemId = "speed_build_5m", ItemCount = 2 },
            new LoginDay { Day = 2, Gold = 30, ItemId = "speed_train_5m", ItemCount = 2 },
            new LoginDay { Day = 3, Gold = 40, ItemId = "speed_build_15m", ItemCount = 1 },
            new LoginDay { Day = 4, Gold = 50, ItemId = "speed_any_15m", ItemCount = 1 },
            new LoginDay { Day = 5, Gold = 60, ItemId = "speed_train_15m", ItemCount = 2 },
            new LoginDay { Day = 6, Gold = 80, ItemId = "speed_build_60m", ItemCount = 1 },
            new LoginDay { Day = 7, Gold = 120, ItemId = "speed_any_60m", ItemCount = 2 }
        };

        public static bool ClaimedToday(Progress p, DateTimeOffset now) => p.loginKey == Quests.DayKey(now);

        /// <summary>The calendar day the next claim pays (1..7).</summary>
        public static int NextDay(Progress p, DateTimeOffset now)
        {
            if (ClaimedToday(p, now)) return ((p.loginStreak - 1) % 7) + 1;
            bool chained = p.loginKey == Quests.DayKey(now.AddDays(-1));
            return chained ? (p.loginStreak % 7) + 1 : 1;
        }

        public static ProgressResult Claim(Progress p, DateTimeOffset now)
        {
            if (ClaimedToday(p, now)) return ProgressResult.Fail("claimed", "Today's reward is already in your stores. Come back after 04:00 Dubai (00:00 UTC).");
            bool chained = p.loginKey == Quests.DayKey(now.AddDays(-1));
            p.loginStreak = chained ? p.loginStreak + 1 : 1;
            p.loginKey = Quests.DayKey(now);
            var day = Days[(p.loginStreak - 1) % 7];
            Items.Add(p, day.ItemId, day.ItemCount);
            p.Bump("login_claims", 1);
            var r = ProgressResult.Done();
            r.Granted = ResourceBag.Of((ResourceId.Gold, day.Gold));
            return r;
        }
    }

    public sealed class DailyEventDef
    {
        public string Id;
        public string Title;
        public string Blurb;
        public QuestEvent Event;
        public int[] Tiers;
        public int[] Gold;
    }

    /// <summary>One event a day, rotating by the UTC date: build, train or gather toward three gold tiers.</summary>
    public static class DailyEvents
    {
        public static readonly IReadOnlyList<DailyEventDef> All = new List<DailyEventDef>
        {
            new DailyEventDef { Id = "builders_day", Title = "Builders' Day", Blurb = "Every construction or upgrade you order today counts.", Event = QuestEvent.Upgrade, Tiers = new[] { 2, 5, 10 }, Gold = new[] { 30, 60, 120 } },
            new DailyEventDef { Id = "muster_day", Title = "Muster Day", Blurb = "Every soldier you put into training today counts.", Event = QuestEvent.Train, Tiers = new[] { 20, 60, 150 }, Gold = new[] { 30, 60, 120 } },
            new DailyEventDef { Id = "harvest_day", Title = "Harvest Day", Blurb = "Every load your gatherers bring home today counts.", Event = QuestEvent.Gather, Tiers = new[] { 200, 1000, 3000 }, Gold = new[] { 30, 60, 120 } }
        };

        public static DailyEventDef Today(DateTimeOffset now)
        {
            int days = (int)(now.UtcDateTime.Date - new DateTime(2026, 1, 1)).TotalDays;
            return All[((days % All.Count) + All.Count) % All.Count];
        }

        public static void Roll(Progress p, DateTimeOffset now)
        {
            string key = Quests.DayKey(now) + ":" + Today(now).Id;
            if (p.eventKey == key) return;
            p.eventKey = key;
            p.eventProgress = 0;
            p.eventClaimed = 0;
        }

        public static void Record(Progress p, QuestEvent ev, int amount, DateTimeOffset now)
        {
            Roll(p, now);
            var e = Today(now);
            if (e.Event == ev && amount > 0) p.eventProgress += amount;
        }

        public static ProgressResult Claim(Progress p, int tier, DateTimeOffset now)
        {
            Roll(p, now);
            var e = Today(now);
            if (tier < 1 || tier > e.Tiers.Length) return ProgressResult.Fail("bad_request", "No such tier.");
            if ((p.eventClaimed & (1 << (tier - 1))) != 0) return ProgressResult.Fail("claimed", "That tier is already claimed.");
            if (p.eventProgress < e.Tiers[tier - 1]) return ProgressResult.Fail("not_done", e.Title + ": " + p.eventProgress + "/" + e.Tiers[tier - 1] + ".");
            p.eventClaimed |= 1 << (tier - 1);
            p.Bump("event_claims", 1);
            var r = ProgressResult.Done();
            r.Granted = ResourceBag.Of((ResourceId.Gold, e.Gold[tier - 1]));
            return r;
        }

        /// <summary>Seconds until the next event (00:00 UTC).</summary>
        public static int SecondsLeft(DateTimeOffset now) => (int)(now.UtcDateTime.Date.AddDays(1) - now.UtcDateTime).TotalSeconds;
    }

    public static class SpeedUps
    {
        /// <summary>Gold per started minute for FINISH NOW: the shop's price of a 1-minute speed-up (2 gold).</summary>
        public const int GoldPerMinute = 2;

        public static int FinishGold(int secondsLeft) => secondsLeft <= 0 ? 0 : Math.Max(1, (secondsLeft + 59) / 60) * GoldPerMinute;

        private static int Left(Progress p, string target, DeskTimers timers, DateTimeOffset now)
        {
            timers = timers ?? new DeskTimers();
            if (target == "build") return timers.BuildSecondsLeft;
            if (target == "train") return timers.TrainSecondsLeft;
            return p.hasResearchJob ? (int)Math.Max(0, p.researchJob.finishesAt - now.ToUnixTimeSeconds()) : 0;
        }

        /// <summary>
        /// FINISH NOW (t87u): pays gold (FinishGold of the time left) to end one running timer at once. Like the items,
        /// build and train seconds come back in the effects for the host; research completes here.
        /// </summary>
        public static ProgressResult FinishNow(Progress p, string target, DeskTimers timers, DateTimeOffset now, DeskEffects fx, ResourceBag purse)
        {
            target = target ?? "";
            if (target != "build" && target != "train" && target != "research") return ProgressResult.Fail("bad_request", "Pick a build, training or research timer.");
            int left = Left(p, target, timers, now);
            if (left <= 0) return ProgressResult.Fail("nothing_running", target == "build" ? "Nothing is being built." : target == "train" ? "No soldiers are in training." : "Nothing is being studied.");
            int gold = FinishGold(left);
            var cost = ResourceBag.Of((ResourceId.Gold, (decimal)gold));
            if (purse == null || !purse.CanAfford(cost)) return ProgressResult.Fail(RuleCodes.CannotAfford, "Finishing now costs " + gold + " gold. You have " + (purse == null ? 0 : (int)purse[ResourceId.Gold]) + ".");
            if (target == "build") fx.BuildSecondsSaved += left;
            else if (target == "train") fx.TrainSecondsSaved += left;
            else { p.researchJob.finishesAt -= left; Research.Complete(p, now); }
            p.Bump("finish_now", 1);
            var r = ProgressResult.Done();
            r.Spent = cost;
            r.SecondsSaved = left;
            return r;
        }

        /// <summary>
        /// Spends speed-up items on one running timer. Build and train timers belong to the host (city rows and
        /// training orders), so the seconds come back in the effects for the host to apply; research is applied here.
        /// The count is capped so no more items are burned than the timer needs.
        /// </summary>
        public static ProgressResult Use(Progress p, string itemId, string target, int count, DeskTimers timers, DateTimeOffset now, DeskEffects fx)
        {
            var item = Items.Get(itemId ?? "");
            if (item == null) return ProgressResult.Fail(RuleCodes.NotFound, "No such item.");
            target = target ?? "";
            if (target != "build" && target != "train" && target != "research") return ProgressResult.Fail("bad_request", "Pick a build, training or research timer.");
            if (!Items.Fits(item, target)) return ProgressResult.Fail("wrong_item", item.Name + " only works on " + (item.Kind == "build" ? "construction" : "training") + " timers.");
            if (count < 1) count = 1;
            int have = Items.Count(p, item.Id);
            if (have < 1) return ProgressResult.Fail("no_item", "You have no " + item.Name + ".");
            if (count > have) count = have;
            timers = timers ?? new DeskTimers();
            int left;
            if (target == "build") left = timers.BuildSecondsLeft;
            else if (target == "train") left = timers.TrainSecondsLeft;
            else left = p.hasResearchJob ? (int)Math.Max(0, p.researchJob.finishesAt - now.ToUnixTimeSeconds()) : 0;
            if (left <= 0) return ProgressResult.Fail("nothing_running", target == "build" ? "Nothing is being built." : target == "train" ? "No soldiers are in training." : "Nothing is being studied.");
            int needed = (left + item.Seconds - 1) / item.Seconds;
            if (count > needed) count = needed;
            Items.Take(p, item.Id, count);
            int seconds = Math.Min(left, count * item.Seconds);
            if (target == "build") fx.BuildSecondsSaved += seconds;
            else if (target == "train") fx.TrainSecondsSaved += seconds;
            else { p.researchJob.finishesAt -= seconds; Research.Complete(p, now); }
            p.Bump("items_used", count);
            var r = ProgressResult.Done();
            r.SecondsSaved = seconds;
            r.ItemsUsed = count;
            return r;
        }
    }
}
