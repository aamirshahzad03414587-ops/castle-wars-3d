using System.Linq;
using CastleWars.Simulation;
using Xunit;

namespace CastleWars.Simulation.Tests;

/// <summary>The real opening of a new account (M11 Last Banner): repair the burned farm (T01), bring the harvest in
/// (T02), repair the ruined keep and swear the oath (c1_oath). Returns the city with every reward added.</summary>
public static class TestStarts
{
    /// <summary>The opening, then the starter farm and cottages are cleared so rule tests start from a bare keep
    /// (as every city did before M11) with the purse the opening leaves.</summary>
    public static CityState Repaired(DateTimeOffset now)
    {
        var city = Repaired(now, Progress.CreateNew());
        city.Buildings.RemoveAll(b => b.Kind != BuildingId.RoyalCastle);
        return city;
    }

    public static CityState Repaired(DateTimeOffset now, Progress p)
    {
        var city = CityEngine.CreateNew(now);
        var farm = city.Buildings.First(b => b.Kind == BuildingId.Farm);
        var fix = CityEngine.Upgrade(city, farm.Id, now);
        Assert.True(fix.Ok, fix.Message);
        var t = now.AddSeconds(CityEngine.RepairSeconds);
        city = CityEngine.Settle(fix.State, t).State;
        Claim(p, city);
        Assert.True(ProgressionDesk.Apply(p, new DeskRequest { action = "story_mark", stepId = "t02_harvest" }, city, t, 1, out var mark).Granted != null && mark.Ok, mark.Message);
        Claim(p, city);
        var keep = city.Buildings.First(b => b.Kind == BuildingId.RoyalCastle);
        var repair = CityEngine.Upgrade(city, keep.Id, t);
        Assert.True(repair.Ok, repair.Message);
        var done = CityEngine.Settle(repair.State, repair.State.Buildings.First(b => b.Kind == BuildingId.RoyalCastle).FinishesAt!.Value).State;
        Assert.Equal(1, CityEngine.CastleLevel(done));
        Assert.Equal("c1_oath", Campaign.Current(p).Id);
        Claim(p, done);
        // rewind the clock fields so callers can keep using their own T0
        done.LastResourceAt = now;
        return done;

        void Claim(Progress pr, CityState c)
        {
            var r = Campaign.Claim(pr, c);
            Assert.True(r.Ok, r.Message);
            c.Resources = c.Resources.Add(r.Granted);
        }
    }
}
