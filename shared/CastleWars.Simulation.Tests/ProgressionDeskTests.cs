using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CastleWars.Simulation;
using Xunit;

public class ProgressionDeskTests
{
    private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };

    private static CityState RichCity()
    {
        var city = CityEngine.CreateNew(T0, Guid.NewGuid());
        city.Resources = ResourceBag.Of((ResourceId.Food, 50000), (ResourceId.Lumber, 50000), (ResourceId.Stone, 50000), (ResourceId.Ore, 50000), (ResourceId.Gold, 50000));
        city.Buildings.Add(new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.Academy, Level = 3, X = 1, Y = 1 });
        city.Buildings.Add(new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.Hospital, Level = 2, X = 4, Y = 1 });
        return city;
    }

    [Fact]
    public void Summon_through_the_desk_and_the_view_survives_a_json_round_trip()
    {
        var p = Progress.CreateNew();
        var city = RichCity();
        var fx = ProgressionDesk.Apply(p, new DeskRequest { action = "summon", pulls = 1 }, city, T0, 11, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.Single(r.Heroes);
        var view = ProgressionDesk.View(p, city, T0);
        Assert.Equal(0, view.tickets);
        Assert.Equal(r.Heroes[0].id, view.activeHeroId);
        var back = JsonSerializer.Deserialize<ProgressView>(JsonSerializer.Serialize(view, Json), Json);
        Assert.Equal(view.heroes[0].name, back.heroes[0].name);
        Assert.Equal(15, back.research.Count);
        Assert.Equal(7, back.daily.Count);
        Assert.Equal(1, back.daily.First(q => q.id == "d_summon").progress);
        var saved = JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(p, Json), Json);
        Assert.Equal(p.heroes[0].power, saved.heroes[0].power);
    }

    [Fact]
    public void Research_spends_from_the_purse_and_finishes_on_tick()
    {
        var p = new Progress();
        var city = RichCity();
        var fx = ProgressionDesk.Apply(p, new DeskRequest { action = "research", nodeId = "swordcraft" }, city, T0, 1, out var r);
        Assert.True(r.Ok, r.Message);
        Assert.True(fx.Spent.AnyNonZero());
        Assert.True(ProgressionDesk.View(p, city, T0).researching);
        ProgressionDesk.Tick(p, T0.AddDays(1));
        Assert.Equal(1, p.ResearchLevel("swordcraft"));
        Assert.True(ProgressionDesk.View(p, city, T0.AddDays(1)).research.First(n => n.id == "swordcraft").percent > 0);
    }

    [Fact]
    public void Battle_sends_wounded_to_hospital_a_report_to_the_inbox_and_heals_back()
    {
        var p = new Progress();
        var city = RichCity();
        var army = new List<ArmyStack> { new ArmyStack { UnitId = "archer", Tier = 1, Count = 60 } };
        var foe = new List<ArmyStack> { new ArmyStack { UnitId = "cavalry", Tier = 2, Count = 80 } };
        var report = BattleResolver.Resolve(army, foe, Terrain.Plains, null, 3);
        int admitted = ProgressionDesk.AfterBattle(p, report, "Battle of Ash Camp", 2, "{}", T0);
        Assert.True(admitted > 0);
        Assert.Single(p.reports);
        Assert.Equal(1, ProgressionDesk.View(p, city, T0).unread);
        var fx = ProgressionDesk.Apply(p, new DeskRequest { action = "heal" }, city, T0, 1, out var r);
        Assert.True(r.Ok, r.Message);
        var home = ProgressionDesk.Tick(p, T0.AddDays(1)).TroopsHome;
        Assert.Equal(admitted, home.Sum(t => t.count));
        ProgressionDesk.Apply(p, new DeskRequest { action = "read_report", reportId = p.reports[0].id }, city, T0, 1, out var read);
        Assert.True(read.Ok);
    }

    [Fact]
    public void Active_hero_becomes_the_march_commander()
    {
        var p = new Progress { tickets = 1 };
        Assert.Null(ProgressionDesk.Commander(p));
        HeroSummons.Summon(p, 1, 5, T0);
        var effect = ProgressionDesk.Commander(p);
        Assert.NotNull(effect);
        Assert.Equal(p.heroes[0].name, effect.Name);
    }

    [Fact]
    public void Unknown_action_is_refused()
    {
        ProgressionDesk.Apply(new Progress(), new DeskRequest { action = "free_gold" }, RichCity(), T0, 1, out var r);
        Assert.False(r.Ok);
    }
}
