using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

/// <summary>M12: scouting, rallies, return marches and recall, and alliance territory, all on the shared WorldDesk
/// the server and the offline realm both run.</summary>
public class WarTests
{
    private static readonly DateTimeOffset Peace = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);   // Monday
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

    private static CityState Poor() => new CityState { Buildings = new List<PlacedBuilding>(), Troops = new List<TroopStack>(), Resources = new ResourceBag() };

    private static WorldEffects Do(WorldData w, WorldData enemy, WorldActor a, WorldRequest req, DateTimeOffset now, out WorldResult r, CityState city = null)
    {
        var fx = WorldDesk.Apply(w, enemy, a, req, city ?? Rich(), now, 9, out r);
        // the host applies the effects to the lord's soldiers, as the server and the offline realm do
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

    private static int Men(List<UnitCount> l) => l.Sum(x => x.count);

    private static (WorldData w, WorldActor me, Alliance al) BigState()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 300, 11, Peace, false);
        var me = Lord("me", "Aamir", 10, ("spearman", 4, 200), ("cavalry", 4, 200));
        me.WatchtowerLevel = 3;
        var al = w.alliances.OrderByDescending(x => x.members.Count).First();
        Do(w, null, me, new WorldRequest { action = "join_alliance", allianceId = al.id }, Peace, out var r);
        Assert.True(r.Ok, r.Message);
        return (w, me, al);
    }

    [Fact]
    public void A_scout_needs_a_watchtower_and_food_and_reports_what_it_saw_then_rides_home()
    {
        var (w, me, _) = BigState();
        var keep = w.Castle(me.Id);
        var target = w.castles.Where(c => c.bot && c.id != me.Id && c.defense.Sum(d => d.count) > 0).OrderBy(c => Math.Abs(c.x - keep.x) + Math.Abs(c.y - keep.y)).First();
        me.WatchtowerLevel = 0;
        Do(w, null, me, new WorldRequest { action = "scout", targetId = target.id }, Peace, out var r);
        Assert.Equal("no_watchtower", r.Code);
        me.WatchtowerLevel = 3;
        Do(w, null, me, new WorldRequest { action = "scout", targetId = target.id }, Peace, out r, Poor());
        Assert.Equal(RuleCodes.CannotAfford, r.Code);
        var fx = Do(w, null, me, new WorldRequest { action = "scout", targetId = target.id }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(WorldDesk.ScoutFood, (int)fx.Spent[ResourceId.Food]);
        Assert.Empty(fx.TroopsOut);                                   // a rider, not soldiers
        Do(w, null, me, new WorldRequest { action = "scout", targetId = target.id }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        Do(w, null, me, new WorldRequest { action = "scout", targetId = target.id }, Peace, out r);
        Assert.Equal("scouts_out", r.Code);
        var col = WorldDesk.View(w, null, me, Peace).columns.First();
        Assert.Equal("scout", col.kind);
        var arrive = DateTimeOffset.FromUnixTimeSeconds(col.arrivesAt);
        Visit(w, null, me, arrive);
        var v = WorldDesk.View(w, null, me, arrive);
        var rep = v.scoutReports.First();
        Assert.Equal(target.id, rep.targetId);
        Assert.Equal(10, rep.precision);                              // watchtower 3: to the nearest ten
        Assert.All(rep.troops, t => Assert.Equal(0, t.count % 10));
        Assert.InRange(rep.defenders, target.defense.Sum(d => d.count) - 5 * target.defense.Count, target.defense.Sum(d => d.count) + 10 * target.defense.Count);
        Assert.Equal(target.keepLevel, rep.keepLevel);
        Assert.NotEmpty(rep.loot);
        var home = v.columns.First(c => c.id == col.id);
        Assert.Equal("return", home.kind);
        Assert.Equal(col.arrivesAt + (col.arrivesAt - col.departsAt), home.arrivesAt);
        Visit(w, null, me, DateTimeOffset.FromUnixTimeSeconds(home.arrivesAt + 100));
        Assert.DoesNotContain(w.marches, m => m.id == col.id);
        // watchtower 5 counts exactly
        me.WatchtowerLevel = 5;
        Assert.Equal(1, WorldDesk.ScoutPrecision(5));
    }

    [Fact]
    public void A_raid_can_be_recalled_on_the_road_and_walks_home_for_as_long_as_it_was_out()
    {
        var w = new WorldData { stateId = "state-001", stateName = "Ember March", sequence = 1, filled = true };
        var enemy = WorldDesk.Generate("state-002", "River Crown", 2, 50, 3, Peace, false);
        var a = Lord("a", "Alice", 20, ("cavalry", 4, 400));
        var target = enemy.castles.First(c => c.bot);
        Do(w, enemy, a, new WorldRequest { action = "attack", targetId = target.id, troops = new List<UnitCount> { new UnitCount { unitId = "cavalry", tier = 4, count = 50 } } }, War, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(350, Men(a.Home));
        var raid = w.raids.Single();
        Do(w, enemy, a, new WorldRequest { action = "recall_march", requestId = raid.id }, War.AddSeconds(40), out r);
        Assert.True(r.Ok, r.Message);
        Assert.Empty(w.raids);
        var back = w.marches.Single();
        Assert.Equal(War.AddSeconds(80).ToUnixTimeSeconds(), back.arrivesAt);
        Assert.Empty(Visit(w, enemy, a, War.AddSeconds(79)).TroopsBack);
        Assert.Equal(50, Men(Visit(w, enemy, a, War.AddSeconds(80)).TroopsBack));
        Assert.Equal(400, Men(a.Home));
        // nothing fought: the target is untouched
        Assert.Equal(target.full.Sum(d => d.count), target.defense.Sum(d => d.count));
        Do(w, enemy, a, new WorldRequest { action = "recall_march", requestId = raid.id }, War.AddSeconds(90), out r);
        Assert.Equal(RuleCodes.NotFound, r.Code);
    }

    [Fact]
    public void Bot_alliances_hold_towers_with_territory_on_the_world_grid_footprints()
    {
        var (w, me, al) = BigState();
        Assert.True(w.territorySeeded);
        Assert.NotEmpty(w.structures);
        Assert.Contains(w.structures, s => s.kind == "AllianceFortress");
        var occ = WorldDesk.Occupancy(w);
        foreach (var s in w.structures)
        {
            var e = occ.Get(s.id);
            Assert.NotNull(e);
            Assert.Equal(WorldGrid.Footprint(WorldDesk.StructureKind(s)), (e.Rect.W, e.Rect.H));
            var claim = WorldDesk.ClaimRect(s);
            int r = WorldDesk.Claim(WorldDesk.StructureKind(s));
            Assert.Equal(e.Rect.W + 2 * r, claim.W);
            // territories of different alliances never overlap
            foreach (var o in w.structures) if (o.allianceId != s.allianceId) Assert.False(claim.Overlaps(WorldDesk.ClaimRect(o)), s.id + " overlaps " + o.id);
        }
        // seeding is once: a second visit adds nothing
        int n = w.structures.Count;
        Visit(w, null, me, Peace.AddHours(1));
        Assert.Equal(n, w.structures.Count);
    }

    [Fact]
    public void A_rally_musters_allied_bots_then_razes_a_rival_tower_and_every_seat_walks_home_with_its_share()
    {
        var (w, me, al) = BigState();
        var rival = w.structures.First(s => s.allianceId != al.id && s.kind == "AllianceTower");
        var army = new List<UnitCount> { new UnitCount { unitId = "spearman", tier = 4, count = 150 }, new UnitCount { unitId = "cavalry", tier = 4, count = 150 } };
        var own = w.structures.FirstOrDefault(s => s.allianceId == al.id);
        if (own != null)
        {
            Do(w, null, me, new WorldRequest { action = "start_rally", targetId = own.id, troops = army, seconds = 60 }, Peace, out var mine);
            Assert.Equal("own_structure", mine.Code);
        }
        var fx = Do(w, null, me, new WorldRequest { action = "start_rally", targetId = rival.id, troops = army, seconds = 60 }, Peace, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(300, Men(fx.TroopsOut));
        Do(w, null, me, new WorldRequest { action = "start_rally", targetId = rival.id, troops = army, seconds = 60 }, Peace, out r);
        Assert.Equal("rally_open", r.Code);
        var rally = w.rallies.Single();
        Assert.Equal(Peace.ToUnixTimeSeconds() + 60 + rally.travel, rally.arrivesAt);
        // a lord of another alliance cannot join
        var stranger = Lord("x", "Xan", 5, ("spearman", 1, 10));
        Do(w, null, stranger, new WorldRequest { action = "join_rally", requestId = rally.id, troops = stranger.Home.ToList() }, Peace, out r);
        Assert.Equal("not_ally", r.Code);
        // allied bots answer after a few seconds, out of their own garrisons
        int garrisons = al.members.Select(w.Castle).Where(c => c != null && c.bot).Sum(c => c.defense.Sum(d => d.count));
        Visit(w, null, me, Peace.AddSeconds(30));
        Assert.True(rally.seats.Count > 1, "no bot joined");
        int lent = rally.seats.Where(s => s.bot).Sum(s => Men(s.troops));
        Assert.Equal(garrisons - lent, al.members.Select(w.Castle).Where(c => c != null && c.bot).Sum(c => c.defense.Sum(d => d.count)));
        Assert.True(WorldDesk.RallyCount(rally) <= rally.cap);
        var view = WorldDesk.View(w, null, me, Peace.AddSeconds(30)).rallies.Single();
        Assert.Equal("mustering", view.phase);
        Assert.True(view.leader && view.joined);
        // the column lands and fights as one army
        var land = Visit(w, null, me, DateTimeOffset.FromUnixTimeSeconds(rally.arrivesAt));
        var battle = Assert.Single(land.Battles);
        Assert.Equal("attacker", battle.Report.Winner);
        Assert.DoesNotContain(w.structures, s => s.id == rival.id);       // razed: its territory is gone
        Assert.Null(WorldDesk.TerritoryAt(w, rival.x, rival.y, rally.arrivesAt));
        Assert.Empty(w.rallies);
        // every seat has its own column home; survivors never exceed what each sent
        var homeward = w.marches.Where(m => m.kind == "return" && m.origin == "rally").ToList();
        Assert.Equal(rally.seats.Count, homeward.Count);
        foreach (var s in rally.seats) Assert.True(Men(homeward.First(m => m.ownerId == s.ownerId).troops) <= Men(s.troops));
        var mineHome = homeward.First(m => m.ownerId == me.Id);
        Assert.NotEmpty(mineHome.loot);
        var paid = Visit(w, null, me, DateTimeOffset.FromUnixTimeSeconds(homeward.Max(m => m.arrivesAt)));
        Assert.Equal(Men(mineHome.troops), Men(paid.TroopsBack));
        Assert.True(paid.Granted[ResourceId.Stone] > 0);
        Assert.Empty(w.marches);                                          // the bots' columns went back to their garrisons
    }

    [Fact]
    public void The_leader_can_call_off_a_mustering_rally_and_everyone_is_home_at_once()
    {
        var (w, me, al) = BigState();
        var rival = w.structures.First(s => s.allianceId != al.id);
        var army = new List<UnitCount> { new UnitCount { unitId = "spearman", tier = 4, count = 100 } };
        Do(w, null, me, new WorldRequest { action = "start_rally", targetId = rival.id, troops = army, seconds = 300 }, Peace, out var r);
        Assert.True(r.Ok, r.Message);
        Visit(w, null, me, Peace.AddSeconds(30));
        var rally = w.rallies.Single();
        int bots = rally.seats.Count(s => s.bot);
        var fx = Do(w, null, me, new WorldRequest { action = "recall_march", requestId = rally.id }, Peace.AddSeconds(40), out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(100, Men(fx.TroopsBack));
        Assert.Empty(w.rallies);
        Assert.Equal(bots, w.marches.Count);
        Visit(w, null, me, Peace.AddSeconds(41));
        Assert.Empty(w.marches);
    }

    [Fact]
    public void Towers_claim_territory_by_a_members_keep_fortresses_need_a_tower_and_rivals_may_not_overlap_or_move_in()
    {
        var w = new WorldData { stateId = "state-001", stateName = "Ember March", sequence = 1, filled = true };
        var a = Lord("a", "Alice", 10, ("spearman", 1, 50));
        var b = Lord("b", "Bram", 10, ("spearman", 1, 50));
        Visit(w, null, a, Peace); Visit(w, null, b, Peace);
        Do(w, null, a, new WorldRequest { action = "build_structure", kind = "tower", x = 10, y = 10 }, Peace, out var r);
        Assert.Equal("no_alliance", r.Code);
        Do(w, null, a, new WorldRequest { action = "create_alliance", name = "Iron Oath", tag = "IOTH" }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        Do(w, null, b, new WorldRequest { action = "create_alliance", name = "Red Fen", tag = "RFEN" }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        var ka = w.Castle("a");
        var occ = WorldDesk.Occupancy(w);
        Assert.True(occ.Nearest(WorldObjectKind.AllianceTower, ka.x + 3, ka.y + 3, 6, out int tx, out int ty));
        Do(w, null, a, new WorldRequest { action = "build_structure", kind = "tower", x = (tx + 300) % 1200, y = ty }, Peace, out r);
        Assert.True(r.Code == "not_connected" || r.Code == "terrain", r.Code);
        Do(w, null, a, new WorldRequest { action = "build_structure", kind = "tower", x = tx, y = ty }, Peace, out r, Poor());
        Assert.Equal(RuleCodes.CannotAfford, r.Code);
        Do(w, null, a, new WorldRequest { action = "build_structure", kind = "fortress", x = tx, y = ty }, Peace, out r);
        Assert.Equal("needs_tower", r.Code);
        var fx = Do(w, null, a, new WorldRequest { action = "build_structure", kind = "tower", x = tx, y = ty }, Peace, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(400, (int)fx.Spent[ResourceId.Stone]);
        Do(w, null, a, new WorldRequest { action = "build_structure", kind = "tower", x = tx, y = ty }, Peace, out r);
        Assert.Equal("occupied", r.Code);
        var tower = w.structures.Single();
        // no territory until it is finished
        Assert.Null(WorldDesk.TerritoryAt(w, tx, ty, Peace.ToUnixTimeSeconds()));
        var done = Peace.AddSeconds(WorldDesk.TowerSeconds);
        Assert.Equal(tower, WorldDesk.TerritoryAt(w, tx, ty, done.ToUnixTimeSeconds()));
        var v = WorldDesk.View(w, null, a, done);
        var t = Assert.Single(v.territories);
        Assert.True(t.mine);
        Assert.Equal(2 + 2 * WorldDesk.TowerClaim, t.w);
        Assert.Contains(v.objects, o => o.id == tower.id && o.kind == "AllianceTower" && o.w == 2 && o.h == 2);
        // the fortress must touch held ground
        var claim = WorldDesk.ClaimRect(tower);
        Assert.True(occ.Nearest(WorldObjectKind.AllianceFortress, claim.X + claim.W, claim.Y, 6, out int fx0, out int fy0));
        Do(w, null, a, new WorldRequest { action = "build_structure", kind = "fortress", x = fx0, y = fy0 }, done, out r);
        Assert.True(r.Ok, r.Message);
        Do(w, null, a, new WorldRequest { action = "build_structure", kind = "fortress", x = fx0 + 20, y = fy0 }, done, out r);
        Assert.Equal("limit", r.Code);
        // a rival's tower whose territory would overlap is refused, and its lord cannot move into the territory
        var kb = w.Castle("b");
        Do(w, null, b, new WorldRequest { action = "build_structure", kind = "tower", x = claim.X + claim.W, y = claim.Y }, done, out r);
        Assert.True(r.Code == "territory" || r.Code == "not_connected" || r.Code == "occupied", r.Code);
        var free = new WorldOccupancy();
        int inX = -1, inY = -1;
        for (int x = claim.X; x < claim.X + claim.W - 1 && inX < 0; x++)
            for (int y = claim.Y; y < claim.Y + claim.H - 1; y++)
                if (WorldDesk.Occupancy(w).Check(WorldObjectKind.PlayerCastle, x, y, "b").Length == 0) { inX = x; inY = y; break; }
        Assert.True(inX >= 0);
        Do(w, null, b, new WorldRequest { action = "teleport", x = inX, y = inY }, done, out r);
        Assert.Equal("territory", r.Code);
        Assert.Equal(kb.x, w.Castle("b").x);
        // gathering inside your own territory is faster
        w.nodes.Add(new ResourceNode { id = "node-in", kind = "food", level = 1, x = inX, y = inY, amount = 1000, max = 1000 });
        var node = WorldDesk.View(w, null, a, done).nodes.First(n => n.id == "node-in");
        Assert.Equal(WorldDesk.TerritoryGatherBonus, node.bonus);
        Do(w, null, a, new WorldRequest { action = "gather", targetId = "node-in", troops = new List<UnitCount> { new UnitCount { unitId = "spearman", tier = 1, count = 20 } } }, done, out r);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(WorldDesk.TerritoryGatherBonus, w.gathers.Single().bonus);
        // the leader can pull a structure down
        Do(w, null, a, new WorldRequest { action = "demolish_structure", targetId = tower.id }, done, out r);
        Assert.True(r.Ok, r.Message);
    }

    [Fact]
    public void Rollback_sends_every_soldier_on_the_road_home_through_the_old_reinforcement_path()
    {
        var (w, me, al) = BigState();
        var rival = w.structures.First(s => s.allianceId != al.id);
        Do(w, null, me, new WorldRequest { action = "start_rally", targetId = rival.id, troops = new List<UnitCount> { new UnitCount { unitId = "spearman", tier = 4, count = 120 } }, seconds = 300 }, Peace, out var r);
        Assert.True(r.Ok, r.Message);
        Visit(w, null, me, Peace.AddSeconds(30));
        int botsLent = w.rallies.Single().seats.Where(s => s.bot).Sum(s => Men(s.troops));
        int botsBefore = w.castles.Where(c => c.bot).Sum(c => c.defense.Sum(d => d.count));
        WorldDesk.RollbackM12(w);
        Assert.Empty(w.rallies); Assert.Empty(w.marches); Assert.Empty(w.structures);
        Assert.Equal(botsBefore + botsLent, w.castles.Where(c => c.bot).Sum(c => c.defense.Sum(d => d.count)));
        var owed = w.reinforcements.Where(x => x.fromId == me.Id && x.returning).Sum(x => x.count);
        Assert.Equal(120, owed);
        // the older Sync path (returning reinforcements) pays them on the next visit
        var fx = Visit(w, null, me, Peace.AddSeconds(40));
        Assert.Equal(120, Men(fx.TroopsBack));
    }

    [Fact]
    public void A_world_saved_before_m12_gains_empty_lists()
    {
        var w = new WorldData { rallies = null, marches = null, scoutReports = null, structures = null };
        w.Normalise();
        Assert.NotNull(w.rallies); Assert.NotNull(w.marches); Assert.NotNull(w.scoutReports); Assert.NotNull(w.structures);
    }
}
