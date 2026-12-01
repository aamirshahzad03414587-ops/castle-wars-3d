using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

/// <summary>M10b (t101u): water, houses, citizens, happiness and desertion.</summary>
public class PopulationTests
{
    private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

    private static CityState City(int keep = 3)
    {
        var c = CityEngine.CreateNew(T0);
        c.Buildings[0].Level = keep;
        return c;
    }

    private static void Add(CityState c, BuildingId k, int level, int x, int y) => c.Buildings.Add(new PlacedBuilding { Id = Guid.NewGuid(), Kind = k, Level = level, X = x, Y = y });

    [Fact]
    public void Houses_shelter_citizens_who_eat_and_drink()
    {
        var c = City(3);
        int keepOnly = Population.Citizens(c);
        Assert.Equal(Population.KeepBase + 3 * Population.KeepPerLevel, keepOnly);
        Add(c, BuildingId.House, 2, 0, 0);
        Assert.Equal(keepOnly + Population.HouseBase + 2 * Population.HousePerLevel, Population.Citizens(c));
        Assert.Equal(Population.Citizens(c) * Population.WaterPerCitizen, Population.WaterPerHour(c));
        Assert.True(Population.FoodPerHour(c) > 0m);
    }

    [Fact]
    public void Wells_produce_water_and_several_houses_and_wells_may_stand()
    {
        var c = City(3);
        c.Resources = c.Resources.Add(ResourceBag.Of((ResourceId.Lumber, 9999m), (ResourceId.Stone, 9999m), (ResourceId.Food, 9999m)));
        var a = CityEngine.Place(c, Guid.NewGuid(), BuildingId.Well, G.O + 0, G.O + 0, T0);
        Assert.True(a.Ok, a.Message);
        var done = CityEngine.Settle(a.State, T0.AddHours(1)).State;
        var b = CityEngine.Place(done, Guid.NewGuid(), BuildingId.Well, G.O + 2, G.O + 0, T0.AddHours(1));
        Assert.True(b.Ok, b.Message);
        Assert.Equal(2, CityEngine.CountKind(b.State, BuildingId.Well));
        Assert.True(BuildingCatalog.Level(BuildingId.Well, 1).ProductionPerHour[ResourceId.Water] > 0m);
        // the water tower is still one per city
        Assert.Equal(1, BuildingCatalog.Get(BuildingId.WaterTower).MaxCount);
    }

    [Fact]
    public void Running_dry_splits_the_hour_and_applies_the_penalty_from_that_moment()
    {
        var c = City(3);
        Add(c, BuildingId.LumberMill, 3, 0, 0);
        decimal drink = Population.WaterPerHour(c);
        c.Resources = c.Resources.Set(ResourceId.Water, drink * 0.5m).Set(ResourceId.Food, 5000m).Set(ResourceId.Lumber, 0m);
        var later = CityEngine.Settle(c, T0.AddHours(1)).State;
        decimal lumber = CityEngine.ProductionPerHour(c)[ResourceId.Lumber];
        // half an hour at full rate, half at the thirsty rate
        Assert.InRange(later.Resources[ResourceId.Lumber], lumber * (0.5m + 0.5m * Population.OneEmptyFactor) - 0.05m, lumber * (0.5m + 0.5m * Population.OneEmptyFactor) + 0.05m);
        Assert.Equal(0m, later.Resources[ResourceId.Water]);
        Assert.True(Population.Unhappy(later));
        Assert.Equal(60, Population.Happiness(later));
        Assert.Null(later.StarvedSince);
    }

    [Fact]
    public void Troops_desert_only_when_food_and_water_are_both_empty_past_the_grace()
    {
        var c = City(3);
        c.Resources = c.Resources.Set(ResourceId.Water, 0m).Set(ResourceId.Food, 0m);
        c.Troops.Add(new TroopStack { UnitId = UnitCatalog.All.First().Id, Tier = 1, Count = 100 });
        var early = CityEngine.Settle(c, T0.AddHours(1.5));
        Assert.Equal(0, early.Deserted);
        Assert.Equal(T0, early.State.StarvedSince);
        Assert.Equal(20, Population.Happiness(early.State));
        var late = CityEngine.Settle(early.State, T0.AddHours(4));
        Assert.True(late.Deserted > 0);
        Assert.True(late.State.Troops[0].Count < 100);

        // only water empty: nobody leaves
        var thirsty = City(3);
        thirsty.Resources = thirsty.Resources.Set(ResourceId.Water, 0m).Set(ResourceId.Food, 99999m);
        thirsty.Troops.Add(new TroopStack { UnitId = UnitCatalog.All.First().Id, Tier = 1, Count = 100 });
        var r = CityEngine.Settle(thirsty, T0.AddHours(12));
        Assert.Equal(0, r.Deserted);
        Assert.Equal(100, r.State.Troops[0].Count);
    }

    [Fact]
    public void Old_saves_move_to_the_last_banner_unpaid_and_can_roll_back()
    {
        // a rev-0 save at old step 5 was step 7 of the rev-1 chain (s_speed after the M10b insert)
        var old = new Progress { campaignStep = 5, campaignRev = 0 };
        old.Normalise();
        Assert.Equal(Campaign.Revision, old.campaignRev);
        Assert.Equal(0, old.campaignStep);
        Assert.Equal(8, old.Counter(Campaign.LegacyCounter));
        Assert.Equal("s_login", Campaign.LegacyIds[7 - 2]);
        // a keep-6 city from before M11 (no damaged starters): reconcile walks it past everything already done, unpaid
        var city = City(6);
        city.Buildings.RemoveAll(CityEngine.IsDamaged);
        var view = ProgressionDesk.View(old, city, T0);
        Assert.NotEqual("t01_farm", view.campaign.stepId);
        int at = old.campaignStep;
        Assert.True(at > Campaign.IndexOf("c1_oath"));
        Assert.True(old.Counter("story:t01_farm") > 0); // counted as paid, so never claimable
        Assert.Equal(0, old.Counter(Campaign.ReconcileCounter));
        Assert.False(Campaign.Reconcile(old, city)); // once only
        // the down migration restores the rev-1 index
        Campaign.Downgrade(old);
        Assert.Equal(1, old.campaignRev);
        Assert.Equal(7, old.campaignStep);
        Assert.Equal(0, old.Counter(Campaign.LegacyCounter));
        var made = Progress.CreateNew();
        made.Normalise();
        Assert.Equal(0, made.campaignStep);
        Assert.Equal(0, made.Counter(Campaign.ReconcileCounter));
    }

    [Fact]
    public void Water_is_a_cost_from_level_three_but_not_for_the_first_levels()
    {
        Assert.Equal(0m, BuildingCatalog.Level(BuildingId.RoyalCastle, 1).Cost[ResourceId.Water]);
        Assert.Equal(0m, BuildingCatalog.Level(BuildingId.Farm, 2).Cost[ResourceId.Water]);
        Assert.True(BuildingCatalog.Level(BuildingId.RoyalCastle, 3).Cost[ResourceId.Water] > 0m);
        Assert.Equal(0m, BuildingCatalog.Level(BuildingId.Well, 10).Cost[ResourceId.Water]);
    }
}
