using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// t74u tuning check: a scripted new lord who does only what the starter quest tracker asks (and spends the speed-ups
/// it pays) goes from a level-0 ruin to keep 6 with every core system touched, without long waits for resources.
/// </summary>
public class StarterChainTests
{
    private readonly ITestOutputHelper _out;
    public StarterChainTests(ITestOutputHelper output) { _out = output; }

    private static readonly (int x, int y)[] Spots = { (G.O + 0, G.O + 0), (G.O + 3, G.O + 0), (G.O + 6, G.O + 0), (G.O + 0, G.O + 3), (G.O + 3, G.O + 3), (G.O + 6, G.O + 3), (G.O + 0, G.O + 6), (G.O + 3, G.O + 6), (G.O + 6, G.O + 6), (G.O + 20, G.O + 0), (G.O + 23, G.O + 0), (G.O + 26, G.O + 0), (G.O + 20, G.O + 3), (G.O + 23, G.O + 3), (G.O + 26, G.O + 3) };

    private sealed class Lord
    {
        public DateTimeOffset Now;
        public CityState City;
        public Progress P = Progress.CreateNew();
        public List<(DateTimeOffset at, int n)> Training = new List<(DateTimeOffset, int)>();
        public int Troops;
        public int Spot;
        public long WaitSeconds;
        public int ItemsSpent;
        public List<string> Log = new List<string>();
    }

    [Theory]
    [InlineData(2026, 11, 30)]
    [InlineData(2026, 12, 1)]
    [InlineData(2026, 12, 2)]
    public void Following_the_starter_quests_reaches_keep_6_and_most_of_keep_7(int y, int m, int d)
    {
        var t0 = new DateTimeOffset(y, m, d, 6, 0, 0, TimeSpan.Zero);
        var L = new Lord { Now = t0, City = CityEngine.CreateNew(t0, Guid.NewGuid()) };
        var seen = new HashSet<string>();
        for (int guard = 0; guard < 4000 && Campaign.Current(L.P) != null; guard++)
        {
            Settle(L);
            var step = Campaign.Current(L.P);
            seen.Add(step.Id);
            if (step.Done(L.City, L.P))
            {
                var fx = ProgressionDesk.Apply(L.P, new DeskRequest { action = "claim_campaign" }, L.City, L.Now, 1, out var r);
                Assert.True(r.Ok, r.Message);
                L.City.Resources = L.City.Resources.Add(fx.Granted);
                L.Log.Add($"{(L.Now - t0).TotalMinutes,6:0}m keep {CityEngine.CastleLevel(L.City)} claimed {step.Id}");
                continue;
            }
            Act(L, step);
        }
        foreach (var line in L.Log) _out.WriteLine(line);
        var elapsed = L.Now - t0;
        _out.WriteLine($"elapsed {elapsed.TotalHours:0.0} h, waiting for resources {L.WaitSeconds / 60} min, items spent {L.ItemsSpent}, gold {L.City.Resources[ResourceId.Gold]}");
        Assert.Null(Campaign.Current(L.P));
        Assert.Equal(Campaign.Steps.Count, seen.Count);
        Assert.Equal(6, CityEngine.CastleLevel(L.City));
        Assert.True(L.WaitSeconds < elapsed.TotalSeconds * 0.25, "waited " + L.WaitSeconds / 60 + " of " + (int)elapsed.TotalMinutes + " min for resources");
        Assert.True(elapsed.TotalHours < 6, "the chain took " + elapsed.TotalHours.ToString("0.0") + " h");
        // the last reward pays most of keep 7
        var keep7 = BuildingCatalog.Level(BuildingId.RoyalCastle, 7).Cost;
        foreach (var id in ResourceIds.Materials) Assert.True(L.City.Resources[id] >= keep7[id] * 0.8m, id + ": " + L.City.Resources[id] + " of " + keep7[id]);
        Assert.True(L.City.Resources[ResourceId.Gold] >= 300m, "gold " + L.City.Resources[ResourceId.Gold]);
    }

    private static void Settle(Lord L)
    {
        L.City = CityEngine.Settle(L.City, L.Now).State;
        ProgressionDesk.Tick(L.P, L.Now);
        for (int i = L.Training.Count - 1; i >= 0; i--)
            if (L.Training[i].at <= L.Now) { L.Troops += L.Training[i].n; L.Training.RemoveAt(i); }
    }

    private static DeskTimers Timers(Lord L) => ProgressionDesk.Timers(L.City, L.Training.Select(o => (o.at, "Swordsmen")), L.Now);

    /// <summary>Spends speed-ups on the running timers like a player would from the ITEMS screen, then waits out the rest.</summary>
    private static void Hurry(Lord L, string target)
    {
        foreach (var item in Items.All.OrderByDescending(i => i.Seconds))
        {
            while (Items.Count(L.P, item.Id) > 0 && Items.Fits(item, target))
            {
                var t = Timers(L);
                int left = target == "build" ? t.BuildSecondsLeft : target == "train" ? t.TrainSecondsLeft : (L.P.hasResearchJob ? (int)(L.P.researchJob.finishesAt - L.Now.ToUnixTimeSeconds()) : 0);
                // do not burn a long item on a short tail
                if (left <= 0 || left < item.Seconds / 2) break;
                var fx = ProgressionDesk.Apply(L.P, new DeskRequest { action = "use_item", itemId = item.Id, target = target, count = 1 }, L.City, L.Now, 1, out var r, t);
                Assert.True(r.Ok, r.Message);
                L.ItemsSpent += r.ItemsUsed;
                if (fx.BuildSecondsSaved > 0)
                {
                    var job = L.City.Buildings.Where(b => b.FinishesAt.HasValue && b.FinishesAt > L.Now).OrderBy(b => b.FinishesAt).First();
                    var at = job.FinishesAt.Value.AddSeconds(-fx.BuildSecondsSaved);
                    job.FinishesAt = at < L.Now ? L.Now : at;
                }
                if (fx.TrainSecondsSaved > 0)
                    for (int i = 0; i < L.Training.Count; i++) { var at = L.Training[i].at.AddSeconds(-fx.TrainSecondsSaved); L.Training[i] = (at < L.Now ? L.Now : at, L.Training[i].n); }
            }
        }
    }

    private static void Advance(Lord L, int seconds) { L.Now = L.Now.AddSeconds(Math.Max(1, seconds)); }

    private static void WaitForResources(Lord L) { L.WaitSeconds += 120; Advance(L, 120); L.Log.Add($"  wait 2m at {Campaign.Current(L.P).Id} purse {L.City.Resources[ResourceId.Food]:0}/{L.City.Resources[ResourceId.Lumber]:0}/{L.City.Resources[ResourceId.Stone]:0}/{L.City.Resources[ResourceId.Ore]:0}"); }

    private static void Act(Lord L, CampaignStep step)
    {
        var t = Timers(L);
        switch (step.Id)
        {
            case "c1_oath": case "s_keep2": case "s_keep3": case "s_keep4": case "s_keep5": case "s_keep6":
                Build(L, BuildingId.RoyalCastle, step.Target); return;
            case "s_farm": Build(L, BuildingId.Farm, 1); return;
            case "s_well": Build(L, BuildingId.Well, 1); return;
            case "s_house": Build(L, BuildingId.House, 1); return;
            case "s_farm3": Build(L, BuildingId.Farm, 2); return;
            case "s_mill": Build(L, BuildingId.LumberMill, 1); return;
            case "s_quarry": Build(L, BuildingId.StoneQuarry, 1); return;
            case "s_mine": Build(L, BuildingId.IronMine, 1); return;
            case "s_barracks": Build(L, BuildingId.Barracks, 1); return;
            case "s_barracks3": Build(L, BuildingId.Barracks, 3); return;
            case "s_academy": Build(L, BuildingId.Academy, 1); return;
            case "s_warehouse": Build(L, BuildingId.Warehouse, 1); return;
            case "s_hospital": Build(L, BuildingId.Hospital, 1); return;
            case "s_speed":
                if (t.BuildSecondsLeft <= 0) { Build(L, BuildingId.LumberMill, 1); return; }
                var fx = ProgressionDesk.Apply(L.P, new DeskRequest { action = "use_item", itemId = "speed_build_5m", target = "build", count = 1 }, L.City, L.Now, 1, out var r, t);
                Assert.True(r.Ok, r.Message);
                var job = L.City.Buildings.Where(b => b.FinishesAt.HasValue && b.FinishesAt > L.Now).OrderBy(b => b.FinishesAt).First();
                var at = job.FinishesAt.Value.AddSeconds(-fx.BuildSecondsSaved); job.FinishesAt = at < L.Now ? L.Now : at;
                return;
            case "s_login": Desk(L, new DeskRequest { action = "claim_login" }); return;
            case "s_train5": case "s_train25": Train(L, step.Target - L.P.Counter("trained")); return;
            case "s_gather": case "s_gather2": Gather(L); return;
            case "s_hero": Desk(L, new DeskRequest { action = "summon", pulls = 1 }); return;
            case "s_battle":
                Quests.Record(L.P, QuestEvent.BattleWon, 1, L.Now);
                L.City.Resources = L.City.Resources.Add(NpcCamps.VictoryLoot(1));
                Advance(L, 120); return;
            case "s_shop": Desk(L, new DeskRequest { action = "buy", offerId = "buy_speed_any_5m" }); return;
            case "s_research":
                if (L.P.hasResearchJob) { Hurry(L, "research"); if (L.P.hasResearchJob) Advance(L, (int)(L.P.researchJob.finishesAt - L.Now.ToUnixTimeSeconds())); return; }
                if (!TryDesk(L, new DeskRequest { action = "research", nodeId = "agriculture" })) WaitForResources(L);
                return;
            case "s_alliance": Quests.Record(L.P, QuestEvent.Alliance, 1, L.Now); return;
            case "s_chat": Quests.Record(L.P, QuestEvent.Chat, 1, L.Now); return;
            case "s_event":
            {
                var e = DailyEvents.Today(L.Now);
                if (L.P.eventProgress >= e.Tiers[0]) { Desk(L, new DeskRequest { action = "claim_event", tier = 1 }); return; }
                if (e.Event == QuestEvent.Train) Train(L, Math.Max(1, e.Tiers[0] - L.P.eventProgress));
                else if (e.Event == QuestEvent.Gather) Gather(L);
                else
                {
                    int keep = BuildingLevel(L, BuildingId.RoyalCastle);
                    var low = new[] { BuildingId.LumberMill, BuildingId.Farm, BuildingId.StoneQuarry, BuildingId.Barracks }.First(k => BuildingLevel(L, k) < keep);
                    Build(L, low, BuildingLevel(L, low) + 1);
                }
                return;
            }
            default: throw new InvalidOperationException("no script for " + step.Id);
        }
    }

    private static int BuildingLevel(Lord L, BuildingId k) => L.City.Buildings.Where(b => b.Kind == k).Select(b => b.Level).DefaultIfEmpty(0).Max();

    private static void Build(Lord L, BuildingId kind, int level)
    {
        var running = L.City.Buildings.FirstOrDefault(b => b.FinishesAt.HasValue && b.FinishesAt > L.Now);
        if (running != null)
        {
            Hurry(L, "build");
            running = L.City.Buildings.FirstOrDefault(b => b.FinishesAt.HasValue && b.FinishesAt > L.Now);
            if (running != null) Advance(L, (int)Math.Ceiling((running.FinishesAt.Value - L.Now).TotalSeconds));
            return;
        }
        var have = L.City.Buildings.FirstOrDefault(b => b.Kind == kind);
        if (have != null && have.Level >= level) return;
        ActionResult a = have == null
            ? CityEngine.Place(L.City, Guid.NewGuid(), kind, Spots[L.Spot].x, Spots[L.Spot].y, L.Now)
            : CityEngine.Upgrade(L.City, have.Id, L.Now);
        if (!a.Ok && a.Code == RuleCodes.CastleNeeds)
        {
            // the castle lists the halls it needs; a lord builds the first missing one
            var need = CityEngine.MissingForCastle(L.City, have!.Level + 1)[0];
            L.Log.Add($"  castle needs {need.kind} {need.level}");
            Build(L, need.kind, need.level);
            return;
        }
        if (!a.Ok)
        {
            Assert.Equal(RuleCodes.CannotAfford, a.Code);
            WaitForResources(L);
            return;
        }
        if (have == null) L.Spot++;
        L.City = a.State;
        Quests.Record(L.P, QuestEvent.Upgrade, 1, L.Now);
    }

    private static void Train(Lord L, int count)
    {
        if (L.Training.Count > 0)
        {
            Hurry(L, "train");
            if (L.Training.Count > 0) Advance(L, (int)Math.Ceiling((L.Training.Max(o => o.at) - L.Now).TotalSeconds));
            return;
        }
        UnitCatalog.TryGet("swordsman", out var unit);
        var cost = UnitMath.TrainCost(unit, count, 1);
        if (!L.City.Resources.CanAfford(cost)) { WaitForResources(L); return; }
        L.City.Resources = L.City.Resources.Spend(cost);
        int hall = BuildingLevel(L, BuildingId.Barracks);
        L.Training.Add((L.Now.AddSeconds(Research.Faster(L.P, "training_speed", TrainingRules.DurationSeconds(unit, count, hall))), count));
        Quests.Record(L.P, QuestEvent.Train, count, L.Now);
    }

    /// <summary>One gather column of every soldier at home to a level-1 site 5 tiles out (WorldGather's march and rate).</summary>
    private static void Gather(Lord L)
    {
        if (L.Troops == 0) { Train(L, 3); return; }
        int carry = L.Troops * 18;
        int march = 20 + 3 * 5;
        Advance(L, march * 2 + (int)Math.Ceiling(carry / 0.5));
        L.City.Resources = L.City.Resources.Add(ResourceBag.Of((ResourceId.Ore, carry)));
        Quests.Record(L.P, QuestEvent.Gather, carry, L.Now);
    }

    private static void Desk(Lord L, DeskRequest req) => Assert.True(TryDesk(L, req), req.action);

    private static bool TryDesk(Lord L, DeskRequest req)
    {
        var fx = ProgressionDesk.Apply(L.P, req, L.City, L.Now, 7, out var r, Timers(L));
        if (!r.Ok) return false;
        L.City.Resources = L.City.Resources.Spend(fx.Spent).Add(fx.Granted);
        return true;
    }
}
