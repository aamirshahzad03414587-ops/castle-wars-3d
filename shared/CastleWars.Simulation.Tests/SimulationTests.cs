using CastleWars.Simulation;
using Xunit;

namespace CastleWars.Simulation.Tests;

public class IdentityTests
{
    [Fact]
    public void Product_is_Castle_Wars()
    {
        Assert.Equal("Castle Wars", GameInfo.ProductName);
        Assert.Equal("Thrones of the Eternal War", GameInfo.CampaignName);
        Assert.Equal("Daily Trend Co", GameInfo.Studio);
        Assert.Equal("co.dailytrend.castlewars", GameInfo.BundleId);
    }
}

public class RngTests
{
    [Fact]
    public void Mulberry_matches_the_live_game_vectors()
    {
        double value;
        int state = Rng.NextMulberryState(1, out value);
        Assert.Equal(1831565814, state);
        Assert.Equal(0.6270739405881613, value, 12);
        state = Rng.NextMulberryState(state, out value);
        Assert.Equal(-631835669, state);
        Assert.Equal(0.002735721180215478, value, 12);
    }

    [Fact]
    public void Hash_matches_the_live_game()
    {
        Assert.Equal(1612554986u, Rng.HashString("Charter Oath:0"));
    }
}

public class BuildingCatalogTests
{
    [Fact]
    public void There_are_25_buildings_with_30_levels()
    {
        // 25 halls plus the M10b house, well and water tower, plus the M10c road and decoration tiles
        Assert.Equal(30, BuildingCatalog.All.Count);
        Assert.Equal(30, Enum.GetValues<BuildingId>().Length);
        foreach (var def in BuildingCatalog.All)
        {
            Assert.Equal(BuildingCatalog.MaxLevel, def.Levels.Length);
            bool tile = def.Id == BuildingId.Road || def.Id == BuildingId.Decoration;
            Assert.Equal(!tile, def.Unique);
            Assert.Equal(tile ? 1 : BuildingCatalog.MaxLevel, def.TopLevel);
        }
    }

    [Fact]
    public void Core_city_buildings_have_bespoke_meshes()
    {
        var bespoke = BuildingCatalog.All.Where(b => b.BespokeMesh).Select(b => b.Id).ToHashSet();
        Assert.Contains(BuildingId.RoyalCastle, bespoke);
        Assert.Contains(BuildingId.Farm, bespoke);
        Assert.Contains(BuildingId.LumberMill, bespoke);
        Assert.Contains(BuildingId.StoneQuarry, bespoke);
        Assert.Contains(BuildingId.IronMine, bespoke);
        Assert.Contains(BuildingId.GoldMine, bespoke);
        Assert.Contains(BuildingId.Warehouse, bespoke);
    }

    [Fact]
    public void Material_cost_and_time_rise_with_level_and_gold_is_never_a_cost()
    {
        static decimal Materials(ResourceBag c) => c[ResourceId.Food] + c[ResourceId.Lumber] + c[ResourceId.Stone] + c[ResourceId.Ore];
        foreach (var def in BuildingCatalog.All)
        {
            if (def.TopLevel == 1) continue; // roads and decorations have one level
            for (int level = 2; level <= BuildingCatalog.MaxLevel; level++)
            {
                var prev = def.Levels[level - 2];
                var next = def.Levels[level - 1];
                Assert.Equal(0m, next.Cost[ResourceId.Gold]);
                foreach (var e in next.Cost.Entries()) if (!ResourceIds.IsMaterial(e.Id)) Assert.Equal(0m, e.Amount);
                Assert.True(Materials(next.Cost) > Materials(prev.Cost), def.Name + " materials " + level);
                Assert.True(next.Seconds > prev.Seconds, def.Name + " time " + level);
                Assert.True(next.Power >= prev.Power, def.Name + " power " + level);
            }
        }
    }

    [Fact]
    public void Iron_is_free_at_level_1_for_a_farm_and_required_later()
    {
        Assert.Equal(0, BuildingCatalog.Level(BuildingId.Farm, 1).Cost[ResourceId.Ore]);
        Assert.True(BuildingCatalog.Level(BuildingId.Farm, 10).Cost[ResourceId.Ore] > 0);
    }

    [Fact]
    public void Live_production_curves_are_kept_for_the_old_halls()
    {
        Assert.Equal(36m, BuildingCatalog.Level(BuildingId.Farm, 1).ProductionPerHour[ResourceId.Food]);
        Assert.Equal(28m, BuildingCatalog.Level(BuildingId.LumberMill, 1).ProductionPerHour[ResourceId.Lumber]);
        Assert.Equal(24m, BuildingCatalog.Level(BuildingId.StoneQuarry, 1).ProductionPerHour[ResourceId.Stone]);
        Assert.Equal(0m, BuildingCatalog.Level(BuildingId.GoldMine, 1).ProductionPerHour[ResourceId.Gold]); // retired in t74u
        Assert.Equal(0.08m, BuildingCatalog.Level(BuildingId.HeroHall, 1).ProductionPerHour[ResourceId.Tickets]);
        Assert.Equal(14m, BuildingCatalog.Level(BuildingId.HeroHall, 1).ProductionPerHour[ResourceId.HeroXp]);
        Assert.Equal(0.18m, BuildingCatalog.Level(BuildingId.HeroHall, 1).ProductionPerHour[ResourceId.Shards]);
    }

    [Fact]
    public void Level_1_farm_is_the_published_base_cost()
    {
        var cost = BuildingCatalog.Level(BuildingId.Farm, 1).Cost;
        Assert.Equal(0, cost[ResourceId.Gold]);
        Assert.Equal(70, cost[ResourceId.Lumber]); // 30 + half of the old 80 gold
        Assert.Equal(55, cost[ResourceId.Stone]);  // 15 + the other half
        Assert.Equal(20, BuildingCatalog.Level(BuildingId.Farm, 1).Seconds);
    }

    [Fact]
    public void Visual_stages_cover_the_live_five_and_a_sixth_for_26_to_30()
    {
        Assert.Equal(0, BuildingCatalog.VisualStage(0));
        Assert.Equal(1, BuildingCatalog.VisualStage(1));
        Assert.Equal(1, BuildingCatalog.VisualStage(5));
        Assert.Equal(2, BuildingCatalog.VisualStage(6));
        Assert.Equal(5, BuildingCatalog.VisualStage(25));
        Assert.Equal(6, BuildingCatalog.VisualStage(26));
        Assert.Equal(6, BuildingCatalog.VisualStage(30));
    }

    [Fact]
    public void Legacy_ids_still_resolve()
    {
        Assert.True(BuildingCatalog.TryGet("keep", out var keep));
        Assert.Equal(BuildingId.RoyalCastle, keep.Id);
        Assert.True(BuildingCatalog.TryGet("shrine", out var shrine));
        Assert.Equal(BuildingId.HeroHall, shrine.Id);
        Assert.True(BuildingCatalog.TryGet("quarry", out var quarry));
        Assert.Equal(BuildingId.StoneQuarry, quarry.Id);
    }

    [Fact]
    public void Warehouse_raises_the_cap_and_the_protected_stock()
    {
        decimal bare = BuildingCatalog.StorageCap(ResourceId.Food, 1, 0, 0);
        decimal withHouse = BuildingCatalog.StorageCap(ResourceId.Food, 1, 2, 0);
        Assert.Equal(2840m, bare);
        Assert.Equal(bare + 5000m, withHouse);
        Assert.Equal(800m, BuildingCatalog.ProtectedAmount(ResourceId.Food, 2));
        Assert.Equal(0m, BuildingCatalog.ProtectedAmount(ResourceId.Tickets, 2));
        Assert.Equal(100m, BuildingCatalog.RaidableAmount(500m, 400m));
        Assert.Equal(0m, BuildingCatalog.RaidableAmount(100m, 400m));
    }

    [Fact]
    public void Nothing_produces_steel_horses_influence_crystals_or_relics()
    {
        foreach (var def in BuildingCatalog.All)
        {
            var produced = def.Levels[0].ProductionPerHour;
            Assert.Equal(0m, produced[ResourceId.Steel]);
            Assert.Equal(0m, produced[ResourceId.Horses]);
            Assert.Equal(0m, produced[ResourceId.Influence]);
            Assert.Equal(0m, produced[ResourceId.RareCrystals]);
            Assert.Equal(0m, produced[ResourceId.Relics]);
        }
    }
}

public class CityEngineTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_new_city_is_a_level_0_ruin_with_a_starter_only_purse()
    {
        var city = CityEngine.CreateNew(T0);
        // M11: the ruin, a burned farm and two roofless cottages (real level-0 halls, repaired in the tutorial)
        Assert.Equal(4, city.Buildings.Count);
        Assert.Equal(BuildingId.RoyalCastle, city.Buildings[0].Kind);
        Assert.All(city.Buildings.Skip(1), b => Assert.True(CityEngine.IsDamaged(b)));
        Assert.Equal(0, city.Buildings[0].Level);
        Assert.Equal(0, CityEngine.CastleLevel(city));
        Assert.Empty(city.Troops);
        foreach (var e in city.Resources.Entries()) if (!ResourceIds.IsMaterial(e.Id)) Assert.Equal(0m, e.Amount);
        Assert.False(CityEngine.ProductionPerHour(city).AnyNonZero());

        // nothing new can be built on a ruin, and the refusal says why
        var mill = CityEngine.Place(city, Guid.NewGuid(), BuildingId.LumberMill, G.O + 0, G.O + 0, T0);
        Assert.Equal(RuleCodes.Prerequisites, mill.Code);
        Assert.Contains("ruin", mill.Message);
        Assert.All(CityEngine.BuildOptions(city, T0), o => Assert.False(o.Available));

        // the purse repairs the keep, and only just; the farm repair alone also fits (its reward pays it back)
        var repair = CityEngine.Upgrade(city, city.Buildings[0].Id, T0);
        Assert.True(repair.Ok, repair.Message);
        Assert.False(repair.State.Resources.CanAfford(BuildingCatalog.Level(BuildingId.Farm, 1).Cost));
        Assert.True(CityEngine.Upgrade(city, city.Buildings[1].Id, T0).Ok);
        // a damaged starter can be repaired once, and only back to level 1 beside a level-0 keep
        var fixedFarm = CityEngine.Settle(CityEngine.Upgrade(city, city.Buildings[1].Id, T0).State, T0.AddSeconds(5)).State;
        Assert.Equal(1, fixedFarm.Buildings[1].Level);
        Assert.Equal(RuleCodes.AboveCastle, CityEngine.Upgrade(fixedFarm, fixedFarm.Buildings[1].Id, T0.AddSeconds(5)).Code);

        // after the repair and the oath reward the lord can afford one farm and then one mill, not a drill hall too
        var start = TestStarts.Repaired(T0);
        var first = CityEngine.Place(start, Guid.NewGuid(), BuildingId.Farm, G.O + 0, G.O + 0, T0);
        Assert.True(first.Ok, first.Message);
    }

    [Fact]
    public void Placement_rejects_overlap_bounds_and_a_second_copy()
    {
        var city = TestStarts.Repaired(T0);
        // M10c: the 6x6 keep owns tiles 61..66; a 2x2 farm at 60,60 touches its corner tile
        var overlap = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, CityGrid.CastleX - 1, CityGrid.CastleY - 1, T0);
        Assert.Equal(RuleCodes.Overlap, overlap.Code);
        Assert.True(CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, CityGrid.CastleX - 2, CityGrid.CastleY - 2, T0).Ok);

        // the starting land is tiles 48..79: a 2x2 at 79 spills one tile out
        var outside = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, G.O + 31, G.O + 30, T0);
        Assert.Equal(RuleCodes.OutOfBounds, outside.Code);
        Assert.True(CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, G.O + 30, G.O + 30, T0).Ok);

        var farm = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, G.O + 0, G.O + 0, T0);
        var again = CityEngine.Place(farm.State, Guid.NewGuid(), BuildingId.Farm, G.O + 4, G.O + 0, T0);
        Assert.Equal(RuleCodes.Duplicate, again.Code);
    }

    [Fact]
    public void Trade_center_waits_on_castle_8_and_the_queue_is_one_mason()
    {
        var city = WithResources(TestStarts.Repaired(T0));
        var trade = CityEngine.Place(city, Guid.NewGuid(), BuildingId.TradeCenter, G.O + 0, G.O + 0, T0);
        Assert.Equal(RuleCodes.Prerequisites, trade.Code);

        var farm = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, G.O + 0, G.O + 0, T0);
        Assert.True(farm.Ok);
        var mill = CityEngine.Place(farm.State, Guid.NewGuid(), BuildingId.LumberMill, G.O + 4, G.O + 0, T0);
        Assert.Equal(RuleCodes.QueueFull, mill.Code);
    }

    [Fact]
    public void Construction_completes_from_the_server_clock_and_then_produces()
    {
        var city = TestStarts.Repaired(T0);
        var placed = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, G.O + 0, G.O + 0, T0);
        Assert.Equal(0, placed.State.Buildings.Single(b => b.Kind == BuildingId.Farm).Level);
        int seconds = BuildingCatalog.Level(BuildingId.Farm, 1).Seconds;

        var tooSoon = CityEngine.Settle(placed.State, T0.AddSeconds(seconds - 1));
        Assert.Equal(0, tooSoon.State.Buildings.Single(b => b.Kind == BuildingId.Farm).Level);

        var done = CityEngine.Settle(placed.State, T0.AddSeconds(seconds));
        var farm = done.State.Buildings.Single(b => b.Kind == BuildingId.Farm);
        Assert.Equal(1, farm.Level);
        Assert.Null(farm.FinishesAt);

        var later = CityEngine.Settle(done.State, T0.AddSeconds(seconds).AddHours(1));
        // M10b: the citizens eat every hour too
        Assert.Equal(done.State.Resources[ResourceId.Food] + 36m - Population.FoodPerHour(done.State), later.State.Resources[ResourceId.Food]);
    }

    [Fact]
    public void Offline_progress_splits_production_at_the_moment_an_upgrade_finishes()
    {
        var city = TestStarts.Repaired(T0);
        city.Buildings.Single(b => b.Kind == BuildingId.RoyalCastle).Level = 2; // a farm may not rise above the castle
        city.Resources = city.Resources
            .Set(ResourceId.Gold, 2000m)
            .Set(ResourceId.Lumber, 2000m)
            .Set(ResourceId.Stone, 2000m)
            .Set(ResourceId.Ore, 2000m)
            .Set(ResourceId.Food, 100m);
        var farmId = Guid.NewGuid();
        var placed = CityEngine.Place(city, farmId, BuildingId.Farm, G.O + 0, G.O + 0, T0);
        var built = CityEngine.Settle(placed.State, placed.State.Buildings.Single(b => b.Id == farmId).FinishesAt!.Value);
        var started = CityEngine.Upgrade(built.State, farmId, built.State.LastResourceAt);
        Assert.True(started.Ok, started.Message);
        var finish = started.State.Buildings.Single(b => b.Id == farmId).FinishesAt!.Value;
        var hourAfter = CityEngine.Settle(started.State, finish.AddHours(1));
        decimal level1 = BuildingCatalog.Level(BuildingId.Farm, 1).ProductionPerHour[ResourceId.Food];
        decimal level2 = BuildingCatalog.Level(BuildingId.Farm, 2).ProductionPerHour[ResourceId.Food];
        Assert.True(level2 > level1);
        decimal hoursAtLevel1 = (decimal)(finish - started.State.LastResourceAt).TotalHours;
        decimal eat = Population.FoodPerHour(started.State); // M10b: citizens eat
        decimal expected = decimal.Round((level1 - eat) * hoursAtLevel1, 2, MidpointRounding.AwayFromZero)
            + decimal.Round((level2 - eat) * 1m, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(started.State.Resources[ResourceId.Food] + expected, hourAfter.State.Resources[ResourceId.Food]);
        Assert.Equal(2, hourAfter.State.Buildings.Single(b => b.Id == farmId).Level);
    }

    [Fact]
    public void Storage_cap_stops_accrual()
    {
        var city = CityEngine.CreateNew(T0);
        decimal cap = BuildingCatalog.StorageCap(ResourceId.Food, 1, 0, 0);
        city.Resources = city.Resources.Set(ResourceId.Food, cap);
        city.Buildings.Add(new PlacedBuilding
        {
            Id = Guid.NewGuid(),
            Kind = BuildingId.Farm,
            Level = 5,
            X = 0,
            Y = 0
        });
        var settled = CityEngine.Settle(city, T0.AddHours(10));
        Assert.Equal(cap, settled.State.Resources[ResourceId.Food]);
        Assert.Equal(0m, settled.Accrued[ResourceId.Food]);
    }

    [Fact]
    public void Upkeep_eats_food_only_when_troops_are_passed_in()
    {
        var city = CityEngine.CreateNew(T0);
        city.Buildings.Add(new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.Farm, Level = 1, X = 0, Y = 0 });
        decimal start = city.Resources[ResourceId.Food];
        var idle = CityEngine.Settle(city, T0.AddHours(1));
        Assert.Equal(start + 36m, idle.State.Resources[ResourceId.Food]);

        city.Troops.Add(new TroopStack { UnitId = "swordsman", Tier = 1, Count = 1000 });
        var hungry = CityEngine.Settle(city, T0.AddHours(1));
        Assert.True(hungry.State.Resources[ResourceId.Food] < idle.State.Resources[ResourceId.Food]);
    }

    [Fact]
    public void A_building_stops_at_level_30()
    {
        var city = WithResources(CityEngine.CreateNew(T0));
        city.Buildings[0].Level = 30;
        var upgrade = CityEngine.Upgrade(city, city.Buildings[0].Id, T0);
        Assert.Equal(RuleCodes.MaxLevel, upgrade.Code);
    }

    [Fact]
    public void Settling_twice_at_the_same_instant_accrues_nothing()
    {
        var city = CityEngine.CreateNew(T0);
        var once = CityEngine.Settle(city, T0.AddHours(2));
        var twice = CityEngine.Settle(once.State, once.State.LastResourceAt);
        Assert.False(twice.Accrued.AnyNonZero());
        Assert.Equal(once.State.Resources[ResourceId.Gold], twice.State.Resources[ResourceId.Gold]);
    }

    [Fact]
    public void Castle_tax_lets_a_farm_builder_afford_the_next_hall()
    {
        var city = TestStarts.Repaired(T0);
        var farm = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Farm, G.O + 0, G.O + 0, T0);
        var later = CityEngine.Settle(farm.State, T0.AddHours(2));
        Assert.True(later.State.Resources[ResourceId.Lumber] > farm.State.Resources[ResourceId.Lumber]);
        Assert.Equal(farm.State.Resources[ResourceId.Gold], later.State.Resources[ResourceId.Gold]); // gold is premium: nothing mints it
        var mill = CityEngine.Place(later.State, Guid.NewGuid(), BuildingId.LumberMill, G.O + 4, G.O + 0, T0.AddHours(2));
        Assert.True(mill.Ok, mill.Message);
    }

    [Fact]
    public void Queue_grows_at_castle_10_and_20()
    {
        Assert.Equal(1, BuildingCatalog.QueueSlotsForCastleLevel(1));
        Assert.Equal(2, BuildingCatalog.QueueSlotsForCastleLevel(10));
        Assert.Equal(3, BuildingCatalog.QueueSlotsForCastleLevel(20));
        Assert.Equal(3, BuildingCatalog.QueueSlotsForCastleLevel(30));
    }

    private static CityState WithResources(CityState city)
    {
        city.Resources = ResourceBag.Of(
            (ResourceId.Gold, 5_000_000m),
            (ResourceId.Food, 5_000_000m),
            (ResourceId.Lumber, 5_000_000m),
            (ResourceId.Stone, 5_000_000m),
            (ResourceId.Ore, 5_000_000m));
        return city;
    }
}

public class ContinuityRuleTests
{
    [Fact]
    public void Troop_tiers_unlock_every_five_castle_levels_through_25()
    {
        Assert.Equal(6, TroopTiers.MaxTier);
        Assert.Equal(1, TroopTiers.CastleLevelForTier(1));
        Assert.Equal(5, TroopTiers.CastleLevelForTier(2));
        Assert.Equal(10, TroopTiers.CastleLevelForTier(3));
        Assert.Equal(15, TroopTiers.CastleLevelForTier(4));
        Assert.Equal(20, TroopTiers.CastleLevelForTier(5));
        Assert.Equal(25, TroopTiers.CastleLevelForTier(6));
        Assert.Equal(5, TroopTiers.HighestTier(24));
        Assert.Equal(6, TroopTiers.HighestTier(25));
        Assert.Equal(6, TroopTiers.HighestTier(30));
    }

    [Fact]
    public void The_roster_is_exactly_four_troop_types_each_with_six_tiers()
    {
        Assert.Equal(4, UnitCatalog.All.Count);
        Assert.Equal(new[] { "archer", "cavalry", "spearman", "swordsman" }, UnitCatalog.All.Select(u => u.Id).OrderBy(id => id).ToArray());
        Assert.Equal(1, UnitCatalog.CountOfClass(UnitClass.Infantry));
        Assert.Equal(1, UnitCatalog.CountOfClass(UnitClass.Ranged));
        Assert.Equal(1, UnitCatalog.CountOfClass(UnitClass.Cavalry));
        Assert.Equal(1, UnitCatalog.CountOfClass(UnitClass.Spear));
        Assert.Equal(4, Enum.GetValues(typeof(UnitClass)).Length);
        Assert.All(UnitCatalog.All, u => Assert.Equal(1, u.MinTier));
        Assert.Equal(6, TroopTiers.MaxTier);
        Assert.True(CounterTable.IsComplete());
        Assert.False(Enum.IsDefined(typeof(BuildingId), "SiegeWorkshop"));
        Assert.False(Enum.IsDefined(typeof(BuildingId), "Harbor"));
    }

    [Fact]
    public void Counter_triangle_spear_beats_cavalry_beats_archer_beats_spear()
    {
        Assert.True(UnitMath.Counter(UnitClass.Spear, UnitClass.Cavalry) > 1.3f);
        Assert.True(UnitMath.Counter(UnitClass.Cavalry, UnitClass.Ranged) > 1.3f);
        Assert.True(UnitMath.Counter(UnitClass.Ranged, UnitClass.Spear) > 1.3f);
        Assert.True(UnitMath.Counter(UnitClass.Cavalry, UnitClass.Spear) < 1f);
        Assert.True(UnitMath.Counter(UnitClass.Ranged, UnitClass.Cavalry) < 1f);
        Assert.True(UnitMath.Counter(UnitClass.Spear, UnitClass.Ranged) < 1f);
        foreach (UnitClass other in Enum.GetValues(typeof(UnitClass)))
        {
            Assert.InRange(UnitMath.Counter(UnitClass.Infantry, other), 0.9f, 1.1f);
            Assert.InRange(UnitMath.Counter(other, UnitClass.Infantry), 0.9f, 1.1f);
        }
    }

    [Fact]
    public void Training_gates_use_castle_tier_and_hall_level()
    {
        Assert.True(UnitCatalog.TryGet("swordsman", out var sword));
        Assert.True(UnitMath.CanTrain(1, 1, sword, 1));
        Assert.False(UnitMath.CanTrain(1, 1, sword, 2));

        Assert.True(UnitCatalog.TryGet("spearman", out var spear));
        Assert.False(UnitMath.CanTrain(24, 6, spear, 6));
        Assert.False(UnitMath.CanTrain(25, 5, spear, 6));
        Assert.True(UnitMath.CanTrain(25, 6, spear, 6));

        Assert.True(UnitCatalog.TryGet("cavalry", out var horse));
        Assert.Equal(BuildingId.CavalryStables, horse.Hall);
        Assert.False(UnitMath.CanTrain(15, 3, horse, 4));
        Assert.True(UnitMath.CanTrain(15, 4, horse, 4));
    }

    [Fact]
    public void Tier_multiplier_keeps_the_live_curve_and_adds_a_sixth()
    {
        Assert.Equal(1d, TroopTiers.Multiplier(1));
        Assert.Equal(1.6d, TroopTiers.Multiplier(2));
        Assert.Equal(4.5d, TroopTiers.Multiplier(5));
        Assert.Equal(6.0d, TroopTiers.Multiplier(6));
        var stats = UnitMath.Effective(UnitCatalog.All.Single(u => u.Id == "swordsman"), 2, Terrain.Plains);
        Assert.Equal(10f * 1.6f, stats.Attack);
    }

    [Fact]
    public void Terrain_changes_a_stat_and_is_not_a_battle()
    {
        var horse = UnitCatalog.All.Single(u => u.Id == "cavalry");
        var forest = UnitMath.Effective(horse, 1, Terrain.Forest);
        var plains = UnitMath.Effective(horse, 1, Terrain.Plains);
        Assert.True(forest.Attack < plains.Attack);
        Assert.Equal(1.45f, UnitMath.Counter(UnitClass.Spear, UnitClass.Cavalry));
    }

    [Fact]
    public void Summon_odds_and_pity_match_the_live_game()
    {
        Assert.Equal(HeroRarity.Legendary, SummonRules.RollBase(0.0));
        Assert.Equal(HeroRarity.Epic, SummonRules.RollBase(0.05));
        Assert.Equal(HeroRarity.Rare, SummonRules.RollBase(0.5));

        int pity = 0;
        for (int i = 0; i < 29; i++)
        {
            var roll = SummonRules.Roll(pity, 0.5);
            Assert.Equal(HeroRarity.Rare, roll.Rarity);
            pity = roll.Pity;
        }
        Assert.Equal(29, pity);
        var forced = SummonRules.Roll(pity, 0.5);
        Assert.Equal(HeroRarity.Legendary, forced.Rarity);
        Assert.True(forced.ForcedByPity);
        Assert.Equal(0, forced.Pity);

        var early = SummonRules.Roll(3, 0.0);
        Assert.Equal(HeroRarity.Legendary, early.Rarity);
        Assert.Equal(0, early.Pity);
    }

    [Fact]
    public void States_cap_at_1000_and_the_next_signup_opens_a_kingdom()
    {
        var states = new List<StateSlot>();
        StateAssignment last = new();
        for (int i = 0; i < 1000; i++)
        {
            last = KingdomRules.AssignCastle(states, KingdomRules.DefaultCastleCap);
            states = last.States;
        }
        Assert.Equal("state-001", last.StateId);
        Assert.Equal("full", states[0].Status);
        Assert.Equal(1000, states[0].CastleCount);
        Assert.Equal("Ember March", KingdomRules.StateName(1));

        var opened = KingdomRules.AssignCastle(states, 1000);
        Assert.True(opened.OpenedNew);
        Assert.Equal("state-002", opened.StateId);
        Assert.Equal("River Crown", KingdomRules.StateName(2));
    }

    [Fact]
    public void Weekend_war_is_Friday_18_UTC_for_48_hours()
    {
        var before = new DateTimeOffset(2026, 11, 27, 17, 59, 0, TimeSpan.Zero);
        var open = new DateTimeOffset(2026, 11, 27, 18, 0, 0, TimeSpan.Zero);
        var still = new DateTimeOffset(2026, 11, 29, 17, 59, 0, TimeSpan.Zero);
        var closed = new DateTimeOffset(2026, 11, 29, 18, 0, 0, TimeSpan.Zero);
        Assert.False(WarWindow.Evaluate(before).Open);
        Assert.True(WarWindow.Evaluate(open).Open);
        Assert.True(WarWindow.Evaluate(still).Open);
        Assert.False(WarWindow.Evaluate(closed).Open);

        Assert.True(WarWindow.Judge("state-001", "state-001", before).Allowed);
        Assert.False(WarWindow.Judge("state-001", "state-002", before).Allowed);
        Assert.True(WarWindow.Judge("state-001", "state-002", open).Allowed);
    }

    [Fact]
    public void Reinforcement_cap_is_keep_level_times_20()
    {
        Assert.Equal(20, Reinforcements.Cap(1));
        Assert.Equal(15, Reinforcements.Cap(0));
        Assert.Equal(500, Reinforcements.Cap(25));
    }

    [Fact]
    public void Cosmetics_do_not_change_power()
    {
        Assert.False(Cosmetics.AffectsStats);
        Assert.Equal(0, Cosmetics.PowerAdjustment("royal-gold", "crimson-legion"));
        Assert.Equal(0, Cosmetics.PowerAdjustment(null, null));
    }

    [Theory]
    [InlineData(HeroRarity.Rare)]
    [InlineData(HeroRarity.Epic)]
    [InlineData(HeroRarity.Legendary)]
    public void Balancer_holds_the_published_budget_for_an_empty_or_garbage_draft(HeroRarity rarity)
    {
        var budget = HeroBalancer.RarityBudget[rarity];
        var empty = HeroBalancer.Balance(new HeroDraft(), Array.Empty<AbilitySignature>(), rarity);
        Assert.InRange(empty.Power, budget.Min, budget.Max);

        var garbage = new HeroDraft
        {
            Name = "<script>alert(1)</script>",
            Attack = 100000,
            Defense = double.NaN,
            Health = double.PositiveInfinity,
            ArmyBoost = -50,
            Damage = 999999,
            CooldownSec = 0,
            Bonus = 999
        };
        var tempered = HeroBalancer.Balance(garbage, new[] { HeroBalancer.SignatureOf(empty) }, rarity);
        Assert.InRange(tempered.Power, budget.Min, budget.Max);
        Assert.DoesNotContain("<", tempered.Name);
    }

    [Fact]
    public void A_near_duplicate_ability_is_shifted()
    {
        var first = HeroBalancer.Balance(new HeroDraft { AbilityName = "Charter Oath" }, Array.Empty<AbilitySignature>(), HeroRarity.Legendary);
        var second = HeroBalancer.Balance(
            new HeroDraft { AbilityName = "Charter Oath", Damage = first.Ability.Damage, CooldownSec = first.Ability.CooldownSec, AbilityType = first.Ability.Type },
            new[] { HeroBalancer.SignatureOf(first) },
            HeroRarity.Legendary);
        Assert.NotEqual(first.Ability.Name, second.Ability.Name);
        Assert.Contains(second.Adjustments, note => note.Contains("Too close", StringComparison.Ordinal));
    }

    [Fact]
    public void Forge_is_rule_based_and_does_not_call_a_model()
    {
        Assert.False(HeroForge.ModelCallWired);
        var healer = HeroForge.FromDescription("a healer of the gate", HeroRarity.Legendary, Array.Empty<AbilitySignature>());
        Assert.Equal(HeroRole.Mender, healer.Role);
        Assert.InRange(healer.Power, 186, 210);
        var blank = HeroForge.FromDescription("   ", HeroRarity.Rare, Array.Empty<AbilitySignature>());
        Assert.InRange(blank.Power, 92, 110);
        Assert.Equal(7, Commanders.Categories.Count);
        Assert.False(Commanders.SkillTreesImplemented);
    }

    [Fact]
    public void Rarity_budgets_do_not_overlap()
    {
        Assert.True(HeroBalancer.RarityBudget[HeroRarity.Rare].Max < HeroBalancer.RarityBudget[HeroRarity.Epic].Min);
        Assert.True(HeroBalancer.RarityBudget[HeroRarity.Epic].Max < HeroBalancer.RarityBudget[HeroRarity.Legendary].Min);
    }
}

public class PresentationTests
{
    [Fact]
    public void Zoom_has_four_bands_from_close_up_to_the_world()
    {
        Assert.Equal(ZoomBand.CloseUp, ZoomBands.FromDistance(10f));
        Assert.Equal(ZoomBand.City, ZoomBands.FromDistance(40f));
        Assert.Equal(ZoomBand.Region, ZoomBands.FromDistance(100f));
        Assert.Equal(ZoomBand.World, ZoomBands.FromDistance(300f));
        Assert.Equal(ZoomBand.CloseUp, ZoomBands.FromDistance(ZoomBands.DefaultDistance(ZoomBand.CloseUp)));
        Assert.Equal(ZoomBand.World, ZoomBands.FromDistance(ZoomBands.DefaultDistance(ZoomBand.World)));
    }

    [Fact]
    public void Noon_is_brighter_than_midnight()
    {
        var noon = DayNightMath.Evaluate(0.5f);
        var midnight = DayNightMath.Evaluate(0f);
        Assert.True(noon.SunIntensity > midnight.SunIntensity);
        Assert.True(noon.SunPitchDegrees > 0f);
        Assert.True(midnight.SunPitchDegrees < 0f);
        Assert.True(midnight.IsNight);
        Assert.False(noon.IsNight);
    }

    [Fact]
    public void Graphics_presets_target_30_or_60()
    {
        Assert.Equal(30, GraphicsPresets.Get(GraphicsPreset.Low).TargetFps);
        Assert.False(GraphicsPresets.Get(GraphicsPreset.Low).Shadows);
        Assert.Equal(30, GraphicsPresets.Get(GraphicsPreset.Medium).TargetFps);
        Assert.Equal(60, GraphicsPresets.Get(GraphicsPreset.High).TargetFps);
        Assert.Equal(60, GraphicsPresets.Get(GraphicsPreset.Ultra).TargetFps);
        Assert.True(GraphicsPresets.Get(GraphicsPreset.Ultra).ShadowDistance > GraphicsPresets.Get(GraphicsPreset.Low).ShadowDistance);
    }

    [Fact]
    public void Market_quotes_take_a_fee_and_do_not_trade_tickets()
    {
        Assert.True(MarketQuotes.TrySellForGold(ResourceId.Lumber, 10m, out var gold, out var code));
        Assert.Equal(string.Empty, code);
        Assert.Equal(3.60m, gold);
        Assert.False(MarketQuotes.TrySellForGold(ResourceId.Tickets, 1m, out _, out var blocked));
        Assert.Equal("not_tradable", blocked);
    }

    [Fact]
    public void World_lists_are_the_spec_and_they_do_not_apply_effects()
    {
        Assert.Single(Civilizations.All);
        Assert.Equal("human", Civilizations.All[0].Id);
        Assert.Same(Civilizations.Human, Civilizations.All[0]);
        Assert.False(Civilizations.AppliesModifiers);
        Assert.Equal(11, ResearchBranches.All.Length);
        Assert.False(ResearchBranches.EffectsImplemented);
        Assert.Equal(6, Formations.All.Length);
        Assert.False(Formations.EffectsImplemented);
    }

    [Fact]
    public void A_bad_first_build_cannot_deadlock_the_starter_city()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var city = TestStarts.Repaired(now);
        Assert.False(CityEngine.Place(city, Guid.NewGuid(), BuildingId.GoldMine, G.O + 6, G.O + 10, now).Ok); // retired: gold is premium
        var placed = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Warehouse, G.O + 6, G.O + 10, now);
        Assert.True(placed.Ok, placed.Message);
        var later = CityEngine.Settle(placed.State, now.AddHours(24)).State;
        Assert.True(later.Resources.CanAfford(BuildingCatalog.Level(BuildingId.LumberMill, 1).Cost));
        Assert.True(later.Resources.CanAfford(BuildingCatalog.Level(BuildingId.StoneQuarry, 1).Cost));
    }
}
