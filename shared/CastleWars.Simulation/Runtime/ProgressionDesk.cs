using System;
using System.Collections.Generic;
using System.Globalization;

namespace CastleWars.Simulation
{
    // Plain public-field DTOs so the same shapes serialise with System.Text.Json (IncludeFields) on the server
    // and JsonUtility in the Unity client.

    [Serializable] public sealed class DeskRequest { public string action = ""; public int pulls; public string heroId = ""; public string description = ""; public string nodeId = ""; public string questId = ""; public string reportId = ""; public string fromId = ""; }
    [Serializable] public sealed class CostLine { public string id; public int amount; }
    [Serializable] public sealed class ResearchView { public string id; public string name; public string tree; public string effect; public float perLevel; public int level; public int maxLevel; public string requires; public bool available; public string blockMessage; public int nextSeconds; public List<CostLine> nextCost = new List<CostLine>(); public float percent; }
    [Serializable] public sealed class QuestView { public string id; public string title; public int progress; public int target; public bool claimed; public bool done; public string reward; }
    [Serializable] public sealed class CampaignView { public string chapter; public string intro; public int index; public int total; public bool finished; public string stepId; public string title; public string story; public string goal; public bool done; public string reward; }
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
    }

    [Serializable]
    public sealed class DeskReply
    {
        public string error = "";
        public string message = "";
        public List<HeroCard> newHeroes = new List<HeroCard>();
        public List<CostLine> granted = new List<CostLine>();
        public int ticketsGranted;
        public ProgressView progress;
    }

    /// <summary>What a desk action did to the city outside the Progress record: resources and soldiers at home.</summary>
    public sealed class DeskEffects
    {
        public ResourceBag Spent = new ResourceBag();
        public ResourceBag Granted = new ResourceBag();
        public List<UnitCount> TroopsHome = new List<UnitCount>();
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

        public static DeskEffects Apply(Progress p, DeskRequest req, CityState city, DateTimeOffset now, int seed, out ProgressResult result)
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
                case "assign": result = HeroSummons.Assign(p, req.heroId); break;
                case "research": result = Research.Start(p, req.nodeId, Level(city, BuildingId.Academy), purse, now); break;
                case "heal": result = Hospital.StartHeal(p, Level(city, BuildingId.Hospital), purse, now); break;
                case "claim_quest": result = Quests.Claim(p, req.questId, now); break;
                case "claim_campaign": result = Campaign.Claim(p, city); break;
                case "read_report": result = ReportInbox.MarkRead(p, req.reportId) ? ProgressResult.Done() : ProgressResult.Fail(RuleCodes.NotFound, "No such report."); break;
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

        public static ProgressView View(Progress p, CityState city, DateTimeOffset now)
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
            var step = Campaign.Current(p);
            v.campaign = new CampaignView { chapter = Campaign.ChapterTitle, intro = Campaign.Intro, index = p.campaignStep, total = Campaign.Steps.Count, finished = step == null };
            if (step != null)
            {
                v.campaign.stepId = step.Id; v.campaign.title = step.Title; v.campaign.story = step.Story; v.campaign.goal = step.Goal;
                v.campaign.done = step.Done(city, p); v.campaign.reward = Reward(step.Reward, step.Tickets);
            }
            v.unread = ReportInbox.Unread(p);
            v.reports.AddRange(p.reports);
            v.garrison.cap = Garrison.Cap(Level(city, BuildingId.RoyalCastle), p);
            v.garrison.count = Garrison.Count(p);
            v.garrison.entries.AddRange(p.garrison);
            return v;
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
