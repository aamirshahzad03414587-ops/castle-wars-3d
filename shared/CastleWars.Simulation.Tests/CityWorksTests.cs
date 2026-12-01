using System;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

/// <summary>M15: cancel a construction (half back), demolish (keep and the keep's needs protected), move under the placement rules.</summary>
public class CityWorksTests
{
    private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

    private static CityState Rich(int keep = 8)
    {
        var city = CityEngine.CreateNew(T0);
        city.Buildings[0].Level = keep;
        city.Buildings.RemoveAll(CityEngine.IsDamaged);
        var bag = new ResourceBag();
        foreach (var r in new[] { ResourceId.Food, ResourceId.Water, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore }) bag = bag.Set(r, 1_000_000m);
        city.Resources = bag;
        return city;
    }

    private static PlacedBuilding Add(CityState city, BuildingId kind, int level, int x, int y)
    {
        var b = new PlacedBuilding { Id = Guid.NewGuid(), Kind = kind, Level = level, X = x, Y = y };
        city.Buildings.Add(b);
        return b;
    }

    [Fact]
    public void Cancelling_a_new_hall_takes_it_down_and_returns_half_the_cost()
    {
        var city = Rich();
        var placed = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Tavern, 50, 50, T0, 0);
        Assert.True(placed.Ok, placed.Message);
        var tavern = placed.State.Buildings.Last();
        var cost = BuildingCatalog.Level(BuildingId.Tavern, 1).Cost;
        var before = placed.State.Resources;
        var cancel = CityEngine.CancelWork(placed.State, tavern.Id, T0);
        Assert.True(cancel.Ok, cancel.Message);
        Assert.DoesNotContain(cancel.State.Buildings, b => b.Id == tavern.Id);
        foreach (var e in cost.Entries()) Assert.Equal(before[e.Id] + decimal.Floor(e.Amount * 0.5m), cancel.State.Resources[e.Id]);
        Assert.Contains("returned", cancel.Message);
        // the plot is free again
        Assert.True(CityEngine.Place(cancel.State, Guid.NewGuid(), BuildingId.Tavern, 50, 50, T0, 0).Ok);
    }

    [Fact]
    public void Cancelling_an_upgrade_keeps_the_level_and_frees_the_mason()
    {
        var city = Rich();
        var farm = Add(city, BuildingId.Farm, 3, 50, 50);
        var up = CityEngine.Upgrade(city, farm.Id, T0);
        Assert.True(up.Ok, up.Message);
        Assert.Equal(1, CityEngine.QueueUsed(up.State, T0));
        var spent = up.Spent;
        var cancel = CityEngine.CancelWork(up.State, farm.Id, T0);
        Assert.True(cancel.Ok, cancel.Message);
        var after = cancel.State.Buildings.First(b => b.Id == farm.Id);
        Assert.Equal(3, after.Level);
        Assert.Null(after.FinishesAt);
        Assert.Equal(0, CityEngine.QueueUsed(cancel.State, T0));
        foreach (var e in spent.Entries()) Assert.Equal(up.State.Resources[e.Id] + decimal.Floor(e.Amount * 0.5m), cancel.State.Resources[e.Id]);
        Assert.Equal(RuleCodes.NotBusy, CityEngine.CancelWork(cancel.State, farm.Id, T0).Code);
    }

    [Fact]
    public void Refund_is_half_the_level_cost()
    {
        var b = new PlacedBuilding { Id = Guid.NewGuid(), Kind = BuildingId.Farm, Level = 3 };
        var cost = BuildingCatalog.Level(BuildingId.Farm, 4).Cost;
        var refund = CityEngine.CancelRefund(b);
        foreach (var e in cost.Entries()) Assert.Equal(decimal.Floor(e.Amount / 2m), refund[e.Id]);
        Assert.True(refund.AnyNonZero());
    }

    [Fact]
    public void Cancelling_the_keeps_repair_leaves_a_ruin()
    {
        var city = CityEngine.CreateNew(T0);
        var keep = city.Buildings.First(b => b.Kind == BuildingId.RoyalCastle);
        keep.Level = 0; keep.FinishesAt = T0.AddMinutes(10);
        var cancel = CityEngine.CancelWork(city, keep.Id, T0);
        Assert.True(cancel.Ok, cancel.Message);
        var k = cancel.State.Buildings.First(b => b.Kind == BuildingId.RoyalCastle);
        Assert.Equal(0, k.Level);
        Assert.Null(k.FinishesAt);
    }

    [Fact]
    public void The_keep_and_the_halls_it_stands_on_cannot_be_demolished()
    {
        var city = Rich(6);
        var keep = city.Buildings.First(b => b.Kind == BuildingId.RoyalCastle);
        var farm = Add(city, BuildingId.Farm, 4, 50, 50);       // keep 6 needs Farm 4
        var tavern = Add(city, BuildingId.Tavern, 2, 56, 50);   // not a castle need
        var r = CityEngine.Demolish(city, keep.Id, T0);
        Assert.Equal(RuleCodes.Protected, r.Code);
        r = CityEngine.Demolish(city, farm.Id, T0);
        Assert.Equal(RuleCodes.Protected, r.Code);
        Assert.Contains("Farm level 4", r.Message);
        r = CityEngine.Demolish(city, tavern.Id, T0);
        Assert.True(r.Ok, r.Message);
        Assert.DoesNotContain(r.State.Buildings, b => b.Id == tavern.Id);
        Assert.Equal(city.Resources[ResourceId.Lumber], r.State.Resources[ResourceId.Lumber], 0);
    }

    [Fact]
    public void A_second_hall_of_a_kind_frees_the_first_and_busy_halls_must_be_cancelled_first()
    {
        var city = Rich(4);
        var a = Add(city, BuildingId.Well, 2, 50, 50);
        var b = Add(city, BuildingId.Well, 2, 52, 50);
        Assert.True(CityEngine.Demolish(city, a.Id, T0).Ok);
        var busy = CityEngine.Upgrade(city, b.Id, T0);
        Assert.True(busy.Ok, busy.Message);
        Assert.Equal(RuleCodes.Busy, CityEngine.Demolish(busy.State, b.Id, T0.AddSeconds(1)).Code);
        Assert.Equal(RuleCodes.NotFound, CityEngine.Demolish(city, Guid.NewGuid(), T0).Code);
    }

    [Fact]
    public void Moving_follows_the_grid_footprint_and_rotation_rules()
    {
        var city = Rich();
        var farm = Add(city, BuildingId.Farm, 5, 50, 50);
        var mill = Add(city, BuildingId.LumberMill, 5, 54, 50);
        var keep = city.Buildings.First(b => b.Kind == BuildingId.RoyalCastle);
        Assert.Equal(RuleCodes.Protected, CityEngine.Move(city, keep.Id, 40, 40, 0, T0).Code);
        Assert.Equal(RuleCodes.Overlap, CityEngine.Move(city, farm.Id, 55, 50, 0, T0).Code);
        Assert.Equal(RuleCodes.BadRotation, CityEngine.Move(city, farm.Id, 50, 54, 45, T0).Code);
        Assert.Equal(RuleCodes.OutOfBounds, CityEngine.Move(city, farm.Id, 2, 2, 0, T0).Code);
        // a one-tile nudge onto its own old ground is fine (it does not collide with itself)
        var nudge = CityEngine.Move(city, farm.Id, 51, 50, 0, T0);
        Assert.True(nudge.Ok, nudge.Message);
        var moved = CityEngine.Move(nudge.State, farm.Id, 50, 54, 90, T0);
        Assert.True(moved.Ok, moved.Message);
        var f = moved.State.Buildings.First(b => b.Id == farm.Id);
        Assert.Equal((50, 54, 90, 5), (f.X, f.Y, f.Rotation, f.Level));
        Assert.Equal(city.Resources[ResourceId.Stone], moved.State.Resources[ResourceId.Stone], 0);
        // the old plot is free for another hall; work in progress travels with the hall
        Assert.True(CityEngine.Move(moved.State, mill.Id, 50, 50, 0, T0).Ok);
        var up = CityEngine.Upgrade(moved.State, farm.Id, T0);
        var busyMove = CityEngine.Move(up.State, farm.Id, 50, 58, 0, T0.AddSeconds(1));
        Assert.True(busyMove.Ok, busyMove.Message);
        Assert.NotNull(busyMove.State.Buildings.First(b => b.Id == farm.Id).FinishesAt);
    }
}
