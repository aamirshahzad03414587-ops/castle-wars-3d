using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// M11 ledger check (spec ADDENDUM_LAST_BANNER §3/§4): a scripted new lord who does only what the Last Banner asks
/// (and spends the speed-ups it pays) plays T01..T20 from the level-0 ruin, the starter purse and the damaged starters,
/// through the real rules, without long waits for resources.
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
    public void A_new_lord_plays_the_last_banner_tutorial_T01_to_T20_on_the_starter_purse(int y, int m, int d)
    {
        var t0 = new DateTimeOffset(y, m, d, 6, 0, 0, TimeSpan.Zero);
        var L = new Lord { Now = t0, City = CityEngine.CreateNew(t0, Guid.NewGuid()) };
        // M11: the level-0 start holds all five resources and the damaged starters
        foreach (var id in new[] { ResourceId.Food, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore, ResourceId.Water })
            Assert.True(L.City.Resources[id] > 0m, id + " missing from the starter purse");
        Assert.Equal(0, CityEngine.CastleLevel(L.City));
        Assert.Equal(1, L.City.Buildings.Count(b => b.Kind == BuildingId.Farm && CityEngine.IsDamaged(b)));
        Assert.Equal(2, L.City.Buildings.Count(b => b.Kind == BuildingId.House && CityEngine.IsDamaged(b)));
        foreach (var b in L.City.Buildings)
        {
            var (w, h) = CityGrid.Rotated(BuildingCatalog.Get(b.Kind).Width, BuildingCatalog.Get(b.Kind).Height, b.Rotation);
            Assert.True(CityGrid.InPlay(L.City.GridSize, b.X, b.Y, w, h) && CityGrid.Buildable(b.X, b.Y, w, h), b.Kind + " off the land");
            foreach (var o in L.City.Buildings)
            {
                if (o == b) continue;
                var (ow, oh) = CityGrid.Rotated(BuildingCatalog.Get(o.Kind).Width, BuildingCatalog.Get(o.Kind).Height, o.Rotation);
                Assert.False(b.X < o.X + ow && o.X < b.X + w && b.Y < o.Y + oh && o.Y < b.Y + h, b.Kind + " overlaps " + o.Kind);
            }
        }
        var seen = new List<string>();
        int end = Campaign.IndexOf("t20_alliance");
        long minLeast = long.MaxValue;
        for (int guard = 0; guard < 4000 && L.P.campaignStep <= end; guard++)
        {
            Settle(L);
            var step = Campaign.Current(L.P);
            if (!seen.Contains(step.Id)) seen.Add(step.Id);
            if (step.Done(L.City, L.P))
            {
                var fx = ProgressionDesk.Apply(L.P, new DeskRequest { action = "claim_campaign" }, L.City, L.Now, 1, out var r);
                Assert.True(r.Ok, r.Message);
                L.City.Resources = L.City.Resources.Add(fx.Granted);
                foreach (var id in ResourceIds.Materials) minLeast = Math.Min(minLeast, (long)L.City.Resources[id]);
                L.Log.Add($"{(L.Now - t0).TotalMinutes,6:0}m keep {CityEngine.CastleLevel(L.City)} claimed {step.Id} {step.Tutorial}");
                continue;
            }
            Act(L, step);
        }
        foreach (var line in L.Log) _out.WriteLine(line);
        var elapsed = L.Now - t0;
        _out.WriteLine($"elapsed {elapsed.TotalHours:0.0} h, waiting for resources {L.WaitSeconds / 60} min, items spent {L.ItemsSpent}, lowest stock after a claim {minLeast}");
        Assert.Equal("c4_watch", Campaign.Current(L.P).Id);
        var tutorial = Campaign.Steps.Where(s => s.Tutorial.Length > 0).Select(s => s.Id).ToList();
        Assert.Equal(tutorial, seen.Where(tutorial.Contains).ToList());
        Assert.Equal(4, CityEngine.CastleLevel(L.City));
        Assert.Contains(L.P.heroes, h => h.name == Campaign.GuaranteedHero);
        // the ledger's safety margin: the purse never forces a long wait
        Assert.True(L.WaitSeconds < elapsed.TotalSeconds * 0.25, "waited " + L.WaitSeconds / 60 + " of " + (int)elapsed.TotalMinutes + " min for resources");
        Assert.True(elapsed.TotalHours < 4, "the tutorial took " + elapsed.TotalHours.ToString("0.0") + " h");
        // the first five minutes run on the starter purse alone: repair the farm, then the keep, without waiting
        Assert.Contains(L.Log, l => l.Contains("claimed c1_oath"));
        Assert.DoesNotContain(L.Log.TakeWhile(l => !l.Contains("claimed c1_oath")), l => l.Contains("wait"));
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
        if (step.Mark) { Desk(L, new DeskRequest { action = "story_mark", stepId = step.Id }); return; }
        switch (step.Id)
        {
            case "c1_oath": case "t07_keep2": case "c2_keep3": case "c3_keep4":
                Build(L, BuildingId.RoyalCastle, step.Target); return;
            case "t01_farm": Repair(L, BuildingId.Farm); return;
            case "t05_house": case "c3_houses": Repair(L, BuildingId.House); return;
            case "t04_mill": Build(L, BuildingId.LumberMill, 1); return;
            case "s_well": Build(L, BuildingId.Well, 1); return;
            case "t08_quarry":
                if (BuildingLevel(L, BuildingId.StoneQuarry) < 1) Build(L, BuildingId.StoneQuarry, 1); else Build(L, BuildingId.Warehouse, 1);
                return;
            case "t09_barracks":
                if (BuildingLevel(L, BuildingId.Barracks) < 1) { Build(L, BuildingId.Barracks, 1); return; }
                Train(L, step.Target - L.P.Counter("trained")); return;
            case "c2_farm2": Build(L, BuildingId.Farm, 2); return;
            case "c3_mine": Build(L, BuildingId.IronMine, 1); return;
            case "c3_academy": Build(L, BuildingId.Academy, 1); return;
            case "t17_hospital": Build(L, BuildingId.Hospital, 1); return;
            case "t10_hero": Desk(L, new DeskRequest { action = "summon", pulls = 1 }); return;
            case "t11_legion": Desk(L, new DeskRequest { action = "assign", heroId = L.P.heroes[0].id }); return;
            case "t14_dispatch": ProgressionDesk.AfterMarch(L.P); Advance(L, 60); return;
            case "t15_win":
                Quests.Record(L.P, QuestEvent.BattleWon, 1, L.Now);
                L.City.Resources = L.City.Resources.Add(NpcCamps.VictoryLoot(1));
                ReportInbox.Add(L.P, "battle", "Victory at the toll road", "attacker", "The Ash Standard broke.", "", L.Now);
                Advance(L, 120); return;
            case "t16_loot": Desk(L, new DeskRequest { action = "read_report", reportId = L.P.reports[0].id }); return;
            case "t18_gather": Gather(L); return;
            case "t19_research":
                if (L.P.hasResearchJob) { Hurry(L, "research"); if (L.P.hasResearchJob) Advance(L, (int)(L.P.researchJob.finishesAt - L.Now.ToUnixTimeSeconds())); return; }
                if (!TryDesk(L, new DeskRequest { action = "research", nodeId = "agriculture" })) WaitForResources(L);
                return;
            default: throw new InvalidOperationException("no script for " + step.Id);
        }
    }

    /// <summary>Repairs the first damaged starter of a kind (5 s), waiting out any mason already at work.</summary>
    private static void Repair(Lord L, BuildingId kind)
    {
        var running = L.City.Buildings.FirstOrDefault(b => b.FinishesAt.HasValue && b.FinishesAt > L.Now);
        if (running != null) { Advance(L, (int)Math.Ceiling((running.FinishesAt.Value - L.Now).TotalSeconds)); return; }
        var damaged = L.City.Buildings.First(b => b.Kind == kind && CityEngine.IsDamaged(b));
        var a = CityEngine.Upgrade(L.City, damaged.Id, L.Now);
        if (!a.Ok) { Assert.Equal(RuleCodes.CannotAfford, a.Code); WaitForResources(L); return; }
        L.City = a.State;
        Quests.Record(L.P, QuestEvent.Upgrade, 1, L.Now);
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
