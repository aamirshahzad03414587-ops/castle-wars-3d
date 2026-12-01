using System;
using System.Collections.Generic;
using System.Globalization;

namespace CastleWars.Simulation
{
    // Plain public-field DTOs so the same shapes serialise with System.Text.Json (IncludeFields) on the server
    // and JsonUtility in the Unity client.

    [Serializable] public sealed class DeskRequest { public string action = ""; public int pulls; public string heroId = ""; public string description = ""; public string nodeId = ""; public string questId = ""; public string reportId = ""; public string fromId = ""; public string itemId = ""; public string target = ""; public int count; public string offerId = ""; public int tier; public string stepId = ""; }
    [Serializable] public sealed class CostLine { public string id; public int amount; }
    [Serializable] public sealed class ResearchView { public string id; public string name; public string tree; public string effect; public float perLevel; public int level; public int maxLevel; public string requires; public bool available; public string blockMessage; public int nextSeconds; public List<CostLine> nextCost = new List<CostLine>(); public float percent; }
    [Serializable] public sealed class QuestView { public string id; public string title; public int progress; public int target; public bool claimed; public bool done; public string reward; }
    [Serializable] public sealed class CampaignView { public string chapter; public string intro; public int index; public int total; public bool finished; public string stepId; public string title; public string story; public string goal; public bool done; public string reward; public int value; public int target; public int band; public List<CampaignPeek> next = new List<CampaignPeek>();
        // M11 tutorial contract (spec/ADDENDUM_LAST_BANNER.md §4)
        public int chapterNo; public string chapterTitle; public string speaker; public string speakerName; public string selector; public string hint; public string camera; public bool mark; public string tutorial; public string locKey; public string rewardTx; public string nextId; public int chapterStep; public int chapterSteps;
        /// <summary>M12: the speaker's own words when the step opens (chapters 4 to 10).</summary>
        public string line; }
    [Serializable] public sealed class CampaignPeek { public string title; public string goal; public int band; }
    [Serializable] public sealed class ItemView { public string id; public string name; public string kind; public int seconds; public int count; }
    [Serializable] public sealed class OfferView { public string id; public string name; public string kind; public int gold; public bool enabled; public bool affordable; public string note; public string grants; }
    [Serializable] public sealed class LoginDayView { public int day; public int gold; public string item; public bool claimed; public bool today; }
    [Serializable] public sealed class LoginView { public bool claimedToday; public int nextDay; public int streak; public List<LoginDayView> days = new List<LoginDayView>(); }
    [Serializable] public sealed class EventTierView { public int tier; public int target; public int gold; public bool done; public bool claimed; }
    [Serializable] public sealed class EventView { public string id; public string title; public string blurb; public int progress; public int secondsLeft; public List<EventTierView> tiers = new List<EventTierView>(); }
    [Serializable] public sealed class GarrisonView { public int cap; public int count; public List<GarrisonEntry> entries = new List<GarrisonEntry>(); }

    [Serializable]
    public sealed class ProgressView
    {
        public string serverNow;
        public int tickets;
        public int pity;
        public int pityLeft;
        public int forgeCharters;
        public int ticketGoldPrice;
        public string odds;
        public string activeHeroId;
        public List<HeroCard> heroes = new List<HeroCard>();
        public int academyLevel;
        public bool researching;
        public string researchId = "";
        public string researchName = "";
        public int researchToLevel;
        public string researchFinishesAt = "";
        public List<ResearchView> research = new List<ResearchView>();
        public int hospitalLevel;
        public int hospitalCapacity;
        public int woundedCount;
        public List<UnitCount> wounded = new List<UnitCount>();
        public bool healing;
        public int healingCount;
        public string healFinishesAt = "";
        public List<CostLine> healCost = new List<CostLine>();
        public int healSeconds;
        public List<QuestView> daily = new List<QuestView>();
        public List<QuestView> weekly = new List<QuestView>();
        public CampaignView campaign = new CampaignView();
        public int unread;
        public List<ReportEntry> reports = new List<ReportEntry>();
        public GarrisonView garrison = new GarrisonView();
        public int gold;
        public List<ItemView> items = new List<ItemView>();
        public List<OfferView> shop = new List<OfferView>();
        public LoginView login = new LoginView();
        public EventView dailyEvent = new EventView();
        /// <summary>Running timers a speed-up can land on, as the host reported them (0 = idle).</summary>
        public int buildSecondsLeft;
        public string buildLabel = "";
        public int trainSecondsLeft;
        public string trainLabel = "";
        public int researchSecondsLeft;
    }

    [Serializable]
    public sealed class DeskReply
    {
        public string error = "";
        public string message = "";
        public List<HeroCard> newHeroes = new List<HeroCard>();
        public List<CostLine> granted = new List<CostLine>();
        public int ticketsGranted;
        public List<LevelEntry> itemsGranted = new List<LevelEntry>();
        public int secondsSaved;
        public ProgressView progress;
    }

    /// <summary>What a desk action did to the city outside the Progress record: resources and soldiers at home.</summary>
    public sealed class DeskEffects
    {
        public ResourceBag Spent = new ResourceBag();
        public ResourceBag Granted = new ResourceBag();
        public List<UnitCount> TroopsHome = new List<UnitCount>();
        /// <summary>Seconds a speed-up took off the running construction / the training queue; the host owns those timers.</summary>
        public int BuildSecondsSaved;
        public int TrainSecondsSaved;
    }

    /// <summary>
    /// The one place progression routes are decided. The ASP.NET server (Postgres) and the offline realm (phone save)
    /// both call these methods with the account's Progress and CityState, then persist the result. Neither side has
    /// its own copy of the rules.
    /// </summary>
    public static class ProgressionDesk
    {
        /// <summary>Timers that finish on their own: research levels, healed soldiers, and the quest day/week roll.</summary>
        public static DeskEffects Tick(Progress p, DateTimeOffset now)
        {
            p.Normalise();
            var fx = new DeskEffects();
            Quests.Roll(p, now);
            Research.Complete(p, now);
            fx.TroopsHome.AddRange(Hospital.Complete(p, now));
            return fx;
        }

        public static DeskEffects Apply(Progress p, DeskRequest req, CityState city, DateTimeOffset now, int seed, out ProgressResult result, DeskTimers timers = null)
        {
            p.Normalise();
            var fx = Tick(p, now);
            var purse = city.Resources;
            string action = req == null ? "" : (req.action ?? "");
            switch (action)
            {
                case "buy_ticket": result = HeroSummons.BuyTicket(p, purse); break;
                case "summon": result = HeroSummons.Summon(p, req.pulls <= 0 ? 1 : req.pulls, seed, now); break;
                case "forge": result = HeroSummons.Forge(p, req.description, now); break;
                case "assign": result = HeroSummons.Assign(p, req.heroId); if (result.Ok) p.Bump("hero_assigned", 1); break;
                case "research": result = Research.Start(p, req.nodeId, Level(city, BuildingId.Academy), purse, now); break;
                case "heal": result = Hospital.StartHeal(p, Level(city, BuildingId.Hospital), purse, now); break;
                case "claim_quest": result = Quests.Claim(p, req.questId, now); break;
                case "claim_campaign": result = Campaign.Claim(p, city); break;
                case "story_mark": Campaign.Reconcile(p, city); result = Campaign.MarkSeen(p, req.stepId); break;
                case "use_item": result = SpeedUps.Use(p, req.itemId, req.target, req.count, timers, now, fx); break;
                case "finish_now": result = SpeedUps.FinishNow(p, req.target, timers, now, fx, purse); break;
                case "buy": result = Shop.Buy(p, req.offerId, req.count, purse); break;
                case "claim_login": result = LoginRewards.Claim(p, now); break;
                case "claim_event": result = DailyEvents.Claim(p, req.tier, now); break;
                case "read_report": result = ReportInbox.MarkRead(p, req.reportId) ? ProgressResult.Done() : ProgressResult.Fail(RuleCodes.NotFound, "No such report."); if (result.Ok) p.Bump("reports_read", 1); break;
                case "read_all": foreach (var r in p.reports) r.read = true; result = ProgressResult.Done(); break;
                case "recall_garrison":
                    var back = Garrison.Recall(p, req.fromId);
                    // the soldiers belong to their sender: the world record marches them home (WorldDesk.Sync), the host keeps none
                    result = back.Count > 0 ? ProgressResult.Done() : ProgressResult.Fail(RuleCodes.NotFound, "No soldiers from that lord are here.");
                    break;
                default: result = ProgressResult.Fail("bad_request", "Unknown progression action '" + action + "'."); break;
            }
            if (result.Ok)
            {
                fx.Spent = result.Spent ?? new ResourceBag();
                fx.Granted = result.Granted ?? new ResourceBag();
            }
            return fx;
        }

        /// <summary>M11 (T14): a march left the keep (a field attack or a gather column); the story counts it.</summary>
        public static void AfterMarch(Progress p)
        {
            p.Normalise();
            p.Bump("marches", 1);
        }

        /// <summary>After a resolved battle: the wounded go to the hospital, the report to the inbox, a win to the quests.</summary>
        public static int AfterBattle(Progress p, BattleReport report, string title, int hospitalLevel, string payload, DateTimeOffset now)
        {
            p.Normalise();
            int admitted = Hospital.Admit(p, report.Attacker, hospitalLevel);
            string summary = (report.Summary ?? "") + (admitted > 0 ? " " + admitted + " wounded were carried to the hospital." : "");
            ReportInbox.Add(p, "battle", title, report.Winner, summary, payload ?? "", now);
            if (report.Winner == "attacker") Quests.Record(p, QuestEvent.BattleWon, 1, now);
            return admitted;
        }

        /// <summary>The commander for a march: the active summoned hero if there is one.</summary>
        public static CommanderEffect Commander(Progress p)
        {
            var h = p == null ? null : HeroSummons.Active(p);
            return h == null ? null : HeroSummons.Effect(h);
        }

        public static ProgressView View(Progress p, CityState city, DateTimeOffset now, DeskTimers timers = null)
        {
            p.Normalise();
            Quests.Roll(p, now);
            int academy = Level(city, BuildingId.Academy), hospital = Level(city, BuildingId.Hospital);
            var v = new ProgressView
            {
                serverNow = now.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
                tickets = p.tickets, pity = p.pity, pityLeft = Math.Max(1, SummonRules.PityAt - p.pity), forgeCharters = p.forgeCharters,
                ticketGoldPrice = HeroSummons.TicketGoldPrice, odds = "Rare 80% · Epic 17% · Legendary 3% · legendary guaranteed by pull " + SummonRules.PityAt,
                activeHeroId = p.activeHeroId ?? "", academyLevel = academy, hospitalLevel = hospital
            };
            v.heroes.AddRange(p.heroes);
            v.heroes.Sort((a, b) => b.power.CompareTo(a.power));
            if (p.hasResearchJob)
            {
                var node = ResearchCatalog.Get(p.researchJob.id);
                v.researching = true; v.researchId = p.researchJob.id; v.researchName = node != null ? node.Name : p.researchJob.id;
                v.researchToLevel = p.researchJob.toLevel; v.researchFinishesAt = Iso(p.researchJob.finishesAt);
            }
            foreach (var node in ResearchCatalog.All)
            {
                int level = p.ResearchLevel(node.Id);
                var rv = new ResearchView
                {
                    id = node.Id, name = node.Name, tree = node.Tree.ToString(), effect = node.Effect, perLevel = node.PerLevel, level = level,
                    maxLevel = node.MaxLevel, requires = node.Requires ?? "", percent = level * node.PerLevel
                };
                if (level < node.MaxLevel)
                {
                    rv.nextSeconds = ResearchCatalog.Seconds(node, level + 1, Math.Max(1, academy));
                    rv.nextCost = Lines(ResearchCatalog.Cost(node, level + 1));
                    if (academy < 1) rv.blockMessage = "Build the Academy first.";
                    else if (academy < level + 1) rv.blockMessage = "Needs Academy level " + (level + 1) + ".";
                    else if (!string.IsNullOrEmpty(node.Requires) && p.ResearchLevel(node.Requires) < 1) rv.blockMessage = "Needs " + ResearchCatalog.Get(node.Requires).Name + " first.";
                    else if (p.hasResearchJob) rv.blockMessage = "The scholars are busy.";
                    else if (!city.Resources.CanAfford(ResearchCatalog.Cost(node, level + 1))) rv.blockMessage = "Not enough in the stores.";
                    rv.available = string.IsNullOrEmpty(rv.blockMessage);
                }
                else rv.blockMessage = "Mastered.";
                v.research.Add(rv);
            }
            v.hospitalCapacity = hospital > 0 ? Hospital.Capacity(hospital, p) : 0;
            v.woundedCount = Hospital.WoundedCount(p);
            v.wounded.AddRange(p.wounded);
            if (p.hasHealJob)
            {
                v.healing = true;
                foreach (var t in p.healJob.troops) v.healingCount += t.count;
                v.healFinishesAt = Iso(p.healJob.finishesAt);
            }
            if (v.woundedCount > 0)
            {
                v.healCost = Lines(Hospital.HealCost(p.wounded));
                v.healSeconds = Hospital.HealSeconds(v.woundedCount, Math.Max(1, hospital));
            }
            foreach (var e in p.daily) v.daily.Add(Quest(e, Quests.Find(Quests.Daily, e.id)));
            foreach (var e in p.weekly) v.weekly.Add(Quest(e, Quests.Find(Quests.Weekly, e.id)));
            Campaign.Reconcile(p, city);
            var step = Campaign.Current(p);
            v.campaign = new CampaignView { chapter = Campaign.ChapterTitle, intro = Campaign.Intro, index = p.campaignStep, total = Campaign.Steps.Count, finished = step == null };
            if (step != null)
            {
                v.campaign.stepId = step.Id; v.campaign.title = step.Title; v.campaign.story = step.Story; v.campaign.goal = step.Goal;
                v.campaign.done = step.Done(city, p); v.campaign.reward = Reward(step.Reward, step.Tickets) + (step.Items.Count > 0 ? ", " + Items.Describe(step.Items) : "");
                v.campaign.value = Math.Min(step.Target, step.Value(city, p)); v.campaign.target = step.Target; v.campaign.band = step.Band;
                var c = v.campaign;
                c.chapterNo = step.Chapter; c.chapterTitle = Campaign.ChapterName(step.Chapter); c.speaker = Campaign.SpeakerFor(step, p); c.speakerName = Campaign.SpeakerName(c.speaker); c.line = step.Spoken;
                c.selector = step.Selector; c.hint = step.Hint; c.camera = step.Camera; c.mark = step.Mark; c.tutorial = step.Tutorial; c.locKey = step.LocKey; c.rewardTx = step.RewardTx;
                c.nextId = p.campaignStep + 1 < Campaign.Steps.Count ? Campaign.Steps[p.campaignStep + 1].Id : "";
                for (int i = 0; i < Campaign.Steps.Count; i++)
                {
                    if (Campaign.Steps[i].Chapter != step.Chapter) continue;
                    c.chapterSteps++;
                    if (i < p.campaignStep) c.chapterStep++;
                }
                for (int i = p.campaignStep + 1; i < Campaign.Steps.Count && i <= p.campaignStep + 3; i++)
                    v.campaign.next.Add(new CampaignPeek { title = Campaign.Steps[i].Title, goal = Campaign.Steps[i].Goal, band = Campaign.Steps[i].Band });
            }
            Economy(v, p, city, now, timers);
            v.unread = ReportInbox.Unread(p);
            v.reports.AddRange(p.reports);
            v.garrison.cap = Garrison.Cap(Level(city, BuildingId.RoyalCastle), p);
            v.garrison.count = Garrison.Count(p);
            v.garrison.entries.AddRange(p.garrison);
            return v;
        }

        private static void Economy(ProgressView v, Progress p, CityState city, DateTimeOffset now, DeskTimers timers)
        {
            var purse = city.Resources;
            v.gold = (int)purse[ResourceId.Gold];
            foreach (var def in Items.All)
            {
                int n = Items.Count(p, def.Id);
                if (n > 0) v.items.Add(new ItemView { id = def.Id, name = def.Name, kind = def.Kind, seconds = def.Seconds, count = n });
            }
            foreach (var o in Shop.Offers)
            {
                string grants = o.Kind == "resource" ? Reward(o.Grant, 0) : o.Kind == "item" ? o.ItemCount + "× " + Items.Get(o.ItemId).Name : o.Kind == "ticket" ? "1 summon ticket" : "";
                v.shop.Add(new OfferView { id = o.Id, name = o.Name, kind = o.Kind, gold = o.Gold, enabled = o.Enabled, affordable = o.Enabled && purse[ResourceId.Gold] >= o.Gold, note = o.Note ?? "", grants = grants });
            }
            bool today = LoginRewards.ClaimedToday(p, now);
            int nextDay = LoginRewards.NextDay(p, now);
            v.login = new LoginView { claimedToday = today, nextDay = nextDay, streak = p.loginStreak };
            foreach (var d in LoginRewards.Days)
                v.login.days.Add(new LoginDayView { day = d.Day, gold = d.Gold, item = d.ItemCount + "× " + Items.Get(d.ItemId).Name, today = d.Day == nextDay, claimed = d.Day < nextDay || (today && d.Day == nextDay) });
            DailyEvents.Roll(p, now);
            var e = DailyEvents.Today(now);
            v.dailyEvent = new EventView { id = e.Id, title = e.Title, blurb = e.Blurb, progress = p.eventProgress, secondsLeft = DailyEvents.SecondsLeft(now) };
            for (int i = 0; i < e.Tiers.Length; i++)
                v.dailyEvent.tiers.Add(new EventTierView { tier = i + 1, target = e.Tiers[i], gold = e.Gold[i], done = p.eventProgress >= e.Tiers[i], claimed = (p.eventClaimed & (1 << i)) != 0 });
            if (timers != null)
            {
                v.buildSecondsLeft = timers.BuildSecondsLeft; v.buildLabel = timers.BuildLabel ?? "";
                v.trainSecondsLeft = timers.TrainSecondsLeft; v.trainLabel = timers.TrainLabel ?? "";
            }
            v.researchSecondsLeft = p.hasResearchJob ? (int)Math.Max(0, p.researchJob.finishesAt - now.ToUnixTimeSeconds()) : 0;
        }

        /// <summary>
        /// Quest bookkeeping after a world action, in one place for both hosts: chat lines sent, alliance joined (or already
        /// a member from before the counter existed) and every gather column that came home.
        /// </summary>
        public static void AfterWorld(Progress p, WorldRequest req, WorldResult result, WorldEffects fx, bool inAlliance, DateTimeOffset now)
        {
            p.Normalise();
            if (req != null && result != null && result.Ok)
            {
                if (req.action == "chat") Quests.Record(p, QuestEvent.Chat, 1, now);
                if (req.action == "chat" && (req.kind ?? "") == "kingdom") p.Bump("kingdom_chat", 1);
            }
            if (inAlliance && p.Counter("alliance_joined") == 0) Quests.Record(p, QuestEvent.Alliance, 1, now);
            if (fx != null) foreach (var g in fx.Gathered) Quests.Record(p, QuestEvent.Gather, g.Amount, now);
            // M12 war counters (for quests and the story to come)
            if (req != null && result != null && result.Ok)
            {
                if (req.action == "scout") p.Bump("scouts_sent", 1);
                if (req.action == "start_rally") p.Bump("rallies_led", 1);
                if (req.action == "join_rally") p.Bump("rallies_joined", 1);
                if (req.action == "build_structure") p.Bump("structures_built", 1);
            }
        }

        /// <summary>The running construction and training as plain timers, for speed-ups and the tracker.</summary>
        public static DeskTimers Timers(CityState city, IEnumerable<(DateTimeOffset finishesAt, string label)> training, DateTimeOffset now)
        {
            var t = new DeskTimers();
            if (city != null && city.Buildings != null)
                foreach (var b in city.Buildings)
                {
                    if (!b.FinishesAt.HasValue || b.FinishesAt.Value <= now) continue;
                    int left = (int)Math.Ceiling((b.FinishesAt.Value - now).TotalSeconds);
                    if (t.BuildSecondsLeft == 0 || left < t.BuildSecondsLeft) { t.BuildSecondsLeft = left; t.BuildLabel = BuildingCatalog.Get(b.Kind).Name + " to level " + (b.Level + 1); }
                }
            if (training != null)
                foreach (var o in training)
                {
                    if (o.finishesAt <= now) continue;
                    int left = (int)Math.Ceiling((o.finishesAt - now).TotalSeconds);
                    if (left > t.TrainSecondsLeft) { t.TrainSecondsLeft = left; t.TrainLabel = o.label; }
                }
            return t;
        }

        private static QuestView Quest(QuestEntry e, QuestDef def)
        {
            if (def == null) return new QuestView { id = e.id, title = e.id };
            return new QuestView { id = e.id, title = def.Title, progress = e.progress, target = def.Target, claimed = e.claimed, done = e.progress >= def.Target, reward = Reward(def.Reward, def.Tickets) };
        }

        public static string Reward(ResourceBag bag, int tickets)
        {
            var parts = new List<string>();
            foreach (var line in Lines(bag)) parts.Add(line.amount.ToString("N0", CultureInfo.InvariantCulture) + " " + line.id);
            if (tickets > 0) parts.Add(tickets + " ticket" + (tickets > 1 ? "s" : ""));
            return string.Join(", ", parts);
        }

        public static List<CostLine> Lines(ResourceBag bag)
        {
            var list = new List<CostLine>();
            if (bag == null) return list;
            foreach (var id in new[] { ResourceId.Gold, ResourceId.Food, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore })
            {
                int amount = (int)bag[id];
                if (amount > 0) list.Add(new CostLine { id = ResourceIds.Key(id), amount = amount });
            }
            return list;
        }

        public static int Level(CityState city, BuildingId kind)
        {
            int best = 0;
            if (city == null || city.Buildings == null) return 0;
            foreach (var b in city.Buildings) if (b.Kind == kind && b.Level > best) best = b.Level;
            return best;
        }

        private static string Iso(long unixSeconds) => unixSeconds <= 0 ? "" : DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToString("o", CultureInfo.InvariantCulture);
    }
}
