using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

/// <summary>M13: unique bot names, mail, rankings, timed events and chat moderation on the shared WorldDesk the server
/// and the offline realm both run.</summary>
public class SocialTests
{
    private static readonly DateTimeOffset Peace = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);   // Monday

    [Fact]
    public void Every_bot_lord_of_a_state_has_his_own_name_and_old_worlds_are_renamed_reversibly()
    {
        var w = WorldDesk.Generate("state-001", "Ember March", 1, 960, 11, Peace, false);
        var bots = w.castles.Where(c => c.bot).ToList();
        Assert.Equal(960, bots.Count);
        Assert.Equal(bots.Count, bots.Select(c => c.lord).Distinct().Count());
        Assert.Contains(bots, c => c.lord.EndsWith(" II"));            // past the 480 pairings
        // a world saved before M13 with clashing names
        var old = WorldDesk.Generate("state-002", "River Crown", 2, 40, 3, Peace, false);
        old.castles[1].lord = old.castles[0].lord; old.castles[2].lord = old.castles[0].lord;
        string clash = old.castles[0].lord;
        old.namesUnique = false;
        old.Normalise();
        Assert.Equal(old.castles.Count, old.castles.Select(c => c.lord).Distinct().Count());
        Assert.Equal(clash, old.castles[1].lordWas);
        Assert.StartsWith("Keep of ", old.castles[1].name);
        WorldDesk.RollbackNames(old);
        Assert.Equal(clash, old.castles[1].lord);
        Assert.Equal(clash, old.castles[2].lord);
    }
}
