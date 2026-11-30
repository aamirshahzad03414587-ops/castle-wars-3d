using CastleWars.Simulation;
using Xunit;

namespace CastleWars.Simulation.Tests;

/// <summary>The real opening of a new account: repair the ruined keep, then claim the oath step.</summary>
public static class TestStarts
{
    public static CityState Repaired(DateTimeOffset now)
    {
        var city = CityEngine.CreateNew(now);
        var repair = CityEngine.Upgrade(city, city.Buildings[0].Id, now);
        Assert.True(repair.Ok, repair.Message);
        var done = CityEngine.Settle(repair.State, repair.State.Buildings[0].FinishesAt!.Value).State;
        Assert.Equal(1, CityEngine.CastleLevel(done));
        var oath = Campaign.Claim(Progress.CreateNew(), done);
        Assert.True(oath.Ok, oath.Message);
        done.Resources = done.Resources.Add(oath.Granted);
        // rewind the clock fields so callers can keep using their own T0
        done.LastResourceAt = now;
        return done;
    }
}
