using System;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

namespace CastleWars.Simulation.Tests;

/// <summary>t75u upgrade rules: castle cap, castle needs, steep costs, production by level and time.</summary>
public class UpgradeRulesTests
{
    private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private static CityState Rich(int keep)
    {
        var city = TestStarts.Repaired(T0);
        city.Buildings.Single(b => b.Kind == BuildingId.RoyalCastle).Level = keep;
        foreach (var r in new[] { ResourceId.Food, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore }) city.Resources = city.Resources.Set(r, 5_000_000m);
        return city;
    }

    private static PlacedBuilding Add(CityState city, BuildingId kind, int level, int x, int y)
    {
        var b = new PlacedBuilding { Id = Guid.NewGuid(), Kind = kind, Level = level, X = x, Y = y };
        city.Buildings.Add(b);
        return b;
    }

    [Fact]
    public void No_hall_rises_above_the_royal_castle()
    {
        var city = Rich(3);
        var farm = Add(city, BuildingId.Farm, 3, 0, 0);
        var blocked = CityEngine.Upgrade(city, farm.Id, T0);
        Assert.False(blocked.Ok);
        Assert.Equal(RuleCodes.AboveCastle, blocked.Code);
        Assert.Contains("level 4", blocked.Message);
        farm.Level = 2;
        Assert.True(CityEngine.Upgrade(city, farm.Id, T0).Ok, "level 3 under a level-3 castle is fine");
    }

    [Fact]
    public void The_castle_needs_its_listed_halls_first()
    {
        var city = Rich(1);
        var keep = city.Buildings.Single(b => b.Kind == BuildingId.RoyalCastle);
        var blocked = CityEngine.Upgrade(city, keep.Id, T0);
        Assert.Equal(RuleCodes.CastleNeeds, blocked.Code);
        Assert.Contains("Farm level 1", blocked.Message);
        Assert.Contains("Lumber Mill level 1", blocked.Message);
        Add(city, BuildingId.Farm, 1, 0, 0);
        Assert.Single(CityEngine.MissingForCastle(city, 2));
        Add(city, BuildingId.LumberMill, 1, 3, 0);
        Assert.Empty(CityEngine.MissingForCastle(city, 2));
        Assert.True(CityEngine.Upgrade(city, keep.Id, T0).Ok);
    }

    [Fact]
    public void Every_castle_level_has_needs_that_the_castle_cap_allows()
    {
        for (int target = 2; target <= BuildingCatalog.MaxLevel; target++)
        {
            var needs = UpgradeRules.CastleNeeds(target);
            Assert.NotEmpty(needs);
            foreach (var n in needs)
            {
                Assert.True(n.level >= 1 && n.level <= target - 1, $"keep {target} needs {n.kind} {n.level}: must be buildable under keep {target - 1}");
                Assert.True(BuildingCatalog.Get(n.kind).MinCastleLevel <= target - 1, $"{n.kind} unlocks after keep {target - 1}");
                Assert.False(BuildingCatalog.Retired(n.kind));
            }
        }
    }

    [Fact]
    public void Costs_rise_steeply_past_the_starter_band_and_the_starter_band_is_unchanged()
    {
        Assert.Equal(1.0, UpgradeRules.CostFactor(BuildingId.Farm, 6));
        decimal Total(BuildingId id, int level) { var c = BuildingCatalog.Level(id, level).Cost; return c[ResourceId.Food] + c[ResourceId.Lumber] + c[ResourceId.Stone] + c[ResourceId.Ore]; }
        // each level past 6 costs at least 20% more than the one before; the castle 26%
        for (int l = 7; l <= 30; l++)
        {
            Assert.True(Total(BuildingId.Farm, l) > Total(BuildingId.Farm, l - 1) * 1.20m, $"farm {l}");
            Assert.True(Total(BuildingId.RoyalCastle, l) > Total(BuildingId.RoyalCastle, l - 1) * 1.26m, $"castle {l}");
        }
        Assert.True(Total(BuildingId.RoyalCastle, 30) > Total(BuildingId.RoyalCastle, 10) * 60m);
        Assert.True(BuildingCatalog.Level(BuildingId.RoyalCastle, 20).Seconds > BuildingCatalog.Level(BuildingId.RoyalCastle, 10).Seconds * 8);
    }

    [Fact]
    public void Resource_halls_produce_by_level_and_time()
    {
        foreach (var (kind, res) in new[] { (BuildingId.Farm, ResourceId.Food), (BuildingId.LumberMill, ResourceId.Lumber), (BuildingId.StoneQuarry, ResourceId.Stone), (BuildingId.IronMine, ResourceId.Ore) })
        {
            decimal last = 0m;
            for (int l = 1; l <= 30; l++)
            {
                decimal rate = BuildingCatalog.Level(kind, l).ProductionPerHour[res];
                Assert.True(rate > last, $"{kind} {l}");
                last = rate;
            }
        }
        var city = Rich(5);
        city.Resources = city.Resources.Set(ResourceId.Food, 0m).Set(ResourceId.Water, 5000m);
        Add(city, BuildingId.Farm, 5, 0, 0);
        decimal perHour = CityEngine.ProductionPerHour(city)[ResourceId.Food] - Population.FoodPerHour(city);
        var later = CityEngine.Settle(city, city.LastResourceAt.AddHours(2)).State;
        Assert.Equal(decimal.Round(perHour * 2m, 2), later.Resources[ResourceId.Food]);
    }
}

public class UpgradeRulesStorageTests
{
    [Fact]
    public void Every_level_fits_the_storage_a_lord_can_have_when_it_unlocks()
    {
        var problems = new System.Collections.Generic.List<string>();
        foreach (var def in BuildingCatalog.All)
        {
            if (BuildingCatalog.Retired(def.Id)) continue;
            for (int l = 2; l <= BuildingCatalog.MaxLevel; l++)
            {
                // the castle at l needs warehouse l-2 under a castle at l-1; other halls at l need castle l (warehouse up to l)
                int castle = def.Id == BuildingId.RoyalCastle ? l - 1 : l;
                int warehouse = def.Id == BuildingId.RoyalCastle ? Math.Max(0, l - 2) : (def.Id == BuildingId.Warehouse ? l - 1 : l);
                var cost = BuildingCatalog.Level(def.Id, l).Cost;
                foreach (var r in new[] { ResourceId.Food, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore })
                {
                    decimal cap = BuildingCatalog.StorageCap(r, castle, warehouse, 0);
                    if (cost[r] > cap) problems.Add($"{def.Id} {l} {r} {cost[r]:0} > cap {cap:0}");
                }
            }
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(40)));
    }
}

public class CastleExteriorTests
{
    [Fact]
    public void The_castle_grows_from_a_small_house_into_a_great_castle_every_level()
    {
        Assert.Equal("Village/House", CastleExterior.Form(1).Hall);
        Assert.Equal("Castle/Castle_GreatKeep", CastleExterior.Form(30).Hall);
        for (int l = 2; l <= 30; l++)
            Assert.True(CastleExterior.Form(l).Grandeur > CastleExterior.Form(l - 1).Grandeur, $"level {l} must look bigger than {l - 1}");
        Assert.Equal(1, CastleExterior.Form(1).Ring);
        Assert.Equal(3, CastleExterior.Form(11).Ring);
        Assert.True(CastleExterior.Form(20).Gatehouse);
    }
}
