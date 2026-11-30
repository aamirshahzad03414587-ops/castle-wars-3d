using CastleWars.Simulation;
using Xunit;

namespace CastleWars.Simulation.Tests;

public class MilitaryTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_ruined_purse_can_raise_one_drill_hall()
    {
        var city = TestStarts.Repaired(T0);
        var barracks = CityEngine.Place(city, Guid.NewGuid(), BuildingId.Barracks, G.O + 0, G.O + 0, T0);
        Assert.True(barracks.Ok, barracks.Message);
        var range = CityEngine.Place(city, Guid.NewGuid(), BuildingId.ArcheryRange, G.O + 4, G.O + 0, T0);
        Assert.True(range.Ok, range.Message);
        Assert.False(barracks.State.Resources.CanAfford(BuildingCatalog.Level(BuildingId.ArcheryRange, 1).Cost));
        Assert.False(range.State.Resources.CanAfford(BuildingCatalog.Level(BuildingId.Barracks, 1).Cost));
    }

    [Fact]
    public void All_four_types_train_and_the_queue_is_sequential()
    {
        Assert.True(UnitCatalog.TryGet("swordsman", out var swordsman));
        Assert.True(UnitCatalog.TryGet("archer", out var archer));
        Assert.True(UnitCatalog.TryGet("cavalry", out var horse));
        Assert.True(UnitCatalog.TryGet("spearman", out var spear));
        Assert.False(UnitCatalog.TryGet("militia", out _));
        Assert.False(UnitCatalog.TryGet("rams", out _));
        Assert.True(TrainingRules.IsDrillClass(swordsman.Class));
        Assert.True(TrainingRules.IsDrillClass(archer.Class));
        Assert.True(TrainingRules.IsDrillClass(horse.Class));
        Assert.True(TrainingRules.IsDrillClass(spear.Class));
        Assert.True(UnitMath.CanTrain(1, 1, swordsman, 1));
        Assert.False(UnitMath.CanTrain(1, 1, archer, 2));
        Assert.Equal(1, TrainingRules.QueueSlots(1));
        Assert.Equal(40, TrainingRules.DurationSeconds(swordsman, 2, 1)); // 20 s a swordsman (t70u)

        var first = new TrainingOrder { Id = Guid.NewGuid(), Hall = BuildingId.Barracks, FinishesAt = T0.AddSeconds(10) };
        var finish = TrainingRules.ScheduleFinish(new[] { first }, T0, 10);
        Assert.Equal(T0.AddSeconds(20), finish);
        var due = TrainingRules.Due(new[]
        {
            new TrainingOrder { Id = Guid.NewGuid(), FinishesAt = T0.AddSeconds(20) },
            first
        }, T0.AddSeconds(10));
        Assert.Single(due);
        Assert.Equal(first.Id, due[0].Id);
    }

    [Fact]
    public void March_time_follows_distance_and_the_slowest_company()
    {
        var camp = NpcCamps.ForNewCity()[0];
        double distance = MarchMath.Distance(camp.X, camp.Y);
        var stacks = new[] { new ArmyStack { UnitId = "swordsman", Tier = 1, Count = 3 } };
        int seconds = MarchMath.TravelSeconds(distance, MarchMath.SlowestSpeed(stacks));
        Assert.True(seconds >= 20);
        Assert.True(seconds > MarchMath.TravelSeconds(1, 2f));
        Assert.Equal(3, NpcCamps.ForNewCity().Count);
    }

    [Fact]
    public void Battle_uses_counters_morale_and_the_commander_and_does_not_roll_a_new_winner()
    {
        var cavalry = new[] { new ArmyStack { UnitId = "cavalry", Tier = 1, Count = 8 } };
        var archers = new[] { new ArmyStack { UnitId = "archer", Tier = 1, Count = 8 } };
        var spears = new[] { new ArmyStack { UnitId = "spearman", Tier = 1, Count = 8 } };
        var infantry = new[] { new ArmyStack { UnitId = "swordsman", Tier = 1, Count = 8 } };
        var ranged = BattleResolver.Resolve(archers, cavalry, Terrain.Plains, null, 3);
        var pikes = BattleResolver.Resolve(spears, cavalry, Terrain.Plains, null, 3);
        Assert.True(pikes.Rounds[0].AttackerDamage > ranged.Rounds[0].AttackerDamage);
        var charge = BattleResolver.Resolve(cavalry, archers, Terrain.Plains, null, 3);
        var intoPikes = BattleResolver.Resolve(cavalry, spears, Terrain.Plains, null, 3);
        Assert.True(charge.Rounds[0].AttackerDamage > intoPikes.Rounds[0].AttackerDamage * 1.4f);
        var volley = BattleResolver.Resolve(archers, spears, Terrain.Plains, null, 3);
        Assert.True(volley.Rounds[0].AttackerDamage > ranged.Rounds[0].AttackerDamage * 1.4f);

        var plain = BattleResolver.Resolve(infantry, infantry, Terrain.Plains, null, 1);
        var led = BattleResolver.Resolve(infantry, infantry, Terrain.Plains, new CommanderEffect
        {
            Name = "Mara",
            ArmyBoost = 24,
            AbilityType = AbilityType.Strike,
            AbilityDamage = 40,
            AbilityCooldown = 8
        }, 1);
        Assert.True(led.Rounds[0].AttackerDamage > plain.Rounds[0].AttackerDamage);
        Assert.Equal("Mara", led.CommanderName);
        Assert.Contains(led.Rounds, round => round.Note.Contains("Mara"));

        var again = BattleResolver.Resolve(archers, cavalry, Terrain.Plains, null, 3);
        Assert.Equal(ranged.Rounds[0].AttackerDamage, again.Rounds[0].AttackerDamage);
        Assert.Equal(ranged.Winner, again.Winner);

        var swarm = new[] { new ArmyStack { UnitId = "swordsman", Tier = 1, Count = 30 } };
        var few = new[] { new ArmyStack { UnitId = "swordsman", Tier = 1, Count = 2 } };
        var win = BattleResolver.Resolve(swarm, few, Terrain.Plains, null, 2);
        Assert.Equal("attacker", win.Winner);
        Assert.True(win.Defender.Sum(line => line.Lost) > 0);
        Assert.True(win.Rounds.Last().DefenderMorale < win.Rounds[0].DefenderMorale || win.Rounds.Count == 1);
        Assert.Equal(10, NpcCamps.VictoryLoot(1)[ResourceId.Gold]); // gold is premium (t74u): camps pay a few coins

        var loss = BattleResolver.Resolve(few, swarm, Terrain.Plains, null, 2);
        Assert.Equal("defender", loss.Winner);
    }

    [Fact]
    public void Mesh_recipes_match_the_seven_core_halls()
    {
        Assert.True(MeshRecipes.Boxes("RoyalCastle", 1, 3, 3).Count >= 5);
        Assert.True(MeshRecipes.Boxes("Farm", 1, 2, 2).Count >= 3);
        Assert.Contains("TEMPORARY", MeshRecipes.Label);
        var gold = MeshRecipes.Boxes("GoldMine", 2, 2, 2);
        var iron = MeshRecipes.Boxes("IronMine", 2, 2, 2);
        Assert.Equal(gold.Count, iron.Count);
        Assert.NotEqual(gold[0].R, iron[0].R);
    }
}
