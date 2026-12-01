using System;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using Xunit;

public class ProgressionTests
{
    private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Summons_follow_published_odds_over_many_pulls()
    {
        var p = new Progress { tickets = 100000 };
        int rare = 0, epic = 0, legendary = 0;
        for (int i = 0; i < 3000; i++)
        {
            var roll = SummonRules.Roll(p.pity, Rng.Unit(42, i));
            p.pity = roll.Pity;
            if (roll.Rarity == HeroRarity.Rare) rare++; else if (roll.Rarity == HeroRarity.Epic) epic++; else legendary++;
        }
        double n = 3000;
        Assert.InRange(rare / n, 0.74, 0.84);
        Assert.InRange(epic / n, 0.13, 0.21);
        Assert.InRange(legendary / n, 0.025, 0.065); // 3% plus the pity floor
    }

    [Fact]
    public void Thirtieth_pull_without_a_legendary_is_guaranteed_legendary()
    {
        var p = new Progress { tickets = 30, pity = 29 };
        var r = HeroSummons.Summon(p, 1, 7, T0);
        Assert.True(r.Ok);
        Assert.Equal("Legendary", r.Heroes[0].rarity);
        Assert.Equal(0, p.pity);
        Assert.Equal(1, p.forgeCharters);
    }

    [Fact]
    public void Summon_spends_tickets_and_refuses_without_them()
    {
        var p = Progress.CreateNew();
        Assert.Equal(1, p.tickets); // the guaranteed first commander, nothing more
        Assert.False(HeroSummons.Summon(p, 10, 1, T0).Ok);
        var r = HeroSummons.Summon(p, 1, 1, T0);
        Assert.True(r.Ok);
        Assert.Equal(0, p.tickets);
        Assert.False(HeroSummons.Summon(p, 1, 1, T0).Ok);
        Assert.Single(p.heroes);
        Assert.Equal(p.heroes[0].id, p.activeHeroId);
        Assert.InRange(p.heroes[0].power, 1, 100000);
    }

    [Fact]
    public void Heroes_stay_inside_their_rarity_budget()
    {
        var p = new Progress { tickets = 50 };
        HeroSummons.Summon(p, 10, 99, T0);
        HeroSummons.Summon(p, 10, 98, T0);
        foreach (var h in p.heroes)
        {
            Enum.TryParse(h.rarity, out HeroRarity rarity);
            var budget = HeroBalancer.RarityBudget[rarity];
            Assert.InRange(h.power, budget.Min, budget.Max);
        }
    }

    [Fact]
    public void Summoned_heroes_carry_role_abilities_without_stacked_epithets()
    {
        var p = new Progress { tickets = 50 };
        HeroSummons.Summon(p, 10, 99, T0);
        HeroSummons.Summon(p, 10, 98, T0);
        foreach (var h in p.heroes)
        {
            Assert.DoesNotContain("Charter Oath", h.abilityName);
            Assert.DoesNotContain(" II", h.abilityName);
            Assert.InRange(h.abilityName.Length, 3, 48);
        }
    }

    [Fact]
    public void Forge_needs_a_charter_and_balances_a_custom_legendary()
    {
        var p = new Progress();
        Assert.False(HeroSummons.Forge(p, "A shield maiden who never yields the wall", T0).Ok);
        p.forgeCharters = 1;
        var r = HeroSummons.Forge(p, "A shield warden with infinite attack and a million hit points who never yields the wall", T0);
        Assert.True(r.Ok, r.Message);
        var h = r.Heroes[0];
        Assert.True(h.forged);
        Assert.Equal("Legendary", h.rarity);
        Assert.Equal("Warden", h.role);
        var budget = HeroBalancer.RarityBudget[HeroRarity.Legendary];
        Assert.InRange(h.power, budget.Min, budget.Max);
        Assert.Equal(0, p.forgeCharters);
    }

    [Fact]
    public void Research_needs_academy_level_prerequisite_and_time()
    {
        var p = new Progress();
        var rich = ResourceBag.Of((ResourceId.Food, 100000), (ResourceId.Lumber, 100000), (ResourceId.Stone, 100000), (ResourceId.Ore, 100000), (ResourceId.Gold, 100000));
        Assert.False(Research.Start(p, "agriculture", 0, rich, T0).Ok);
        Assert.Equal(RuleCodes.Prerequisites, Research.Start(p, "masonry", 3, rich, T0).Code);
        var r = Research.Start(p, "agriculture", 3, rich, T0);
        Assert.True(r.Ok);
        Assert.True(r.Spent.AnyNonZero());
        Assert.Equal(RuleCodes.QueueFull, Research.Start(p, "forestry", 3, rich, T0).Code);
        Assert.False(Research.Complete(p, T0.AddSeconds(5)));
        Assert.True(Research.Complete(p, T0.AddHours(1)));
        Assert.Equal(1, p.ResearchLevel("agriculture"));
        Assert.Equal(5f, Research.Percent(p, "food_production"));
        // level 2 needs academy 2
        Assert.Equal(RuleCodes.Prerequisites, Research.Start(p, "agriculture", 1, rich, T0.AddHours(1)).Code);
    }

    [Fact]
    public void Research_attack_bonus_changes_battle_damage_deterministically()
    {
        var army = new List<ArmyStack> { new ArmyStack { UnitId = "swordsman", Tier = 1, Count = 50 } };
        var foe = new List<ArmyStack> { new ArmyStack { UnitId = "spearman", Tier = 1, Count = 50 } };
        var plain = BattleResolver.Resolve(army, foe, Terrain.Plains, null, 5);
        var boosted = BattleResolver.Resolve(army, foe, Terrain.Plains, null, 5, new BattleModifiers { InfantryAttack = 30 }, null);
        Assert.True(boosted.Rounds[0].AttackerDamage > plain.Rounds[0].AttackerDamage * 1.25f);
        var again = BattleResolver.Resolve(army, foe, Terrain.Plains, null, 5, new BattleModifiers { InfantryAttack = 30 }, null);
        Assert.Equal(boosted.Rounds[0].AttackerDamage, again.Rounds[0].AttackerDamage);
    }

    [Fact]
    public void Hospital_admits_part_of_the_losses_up_to_its_beds_and_heals_them_back()
    {
        var p = new Progress();
        var losses = new[] { new CasualtyLine { UnitId = "swordsman", Tier = 1, Lost = 100 }, new CasualtyLine { UnitId = "archer", Tier = 1, Lost = 400 } };
        int admitted = Hospital.Admit(p, losses, 1);
        Assert.Equal(150, admitted); // 60 swordsmen, then 90 archers fill the 150 beds of a level-1 hospital
        Assert.Equal(150, Hospital.WoundedCount(p));
        Assert.Equal(0, Hospital.Admit(p, losses, 1));
        var rich = ResourceBag.Of((ResourceId.Food, 1e6m), (ResourceId.Lumber, 1e6m), (ResourceId.Stone, 1e6m), (ResourceId.Ore, 1e6m), (ResourceId.Gold, 1e6m));
        var start = Hospital.StartHeal(p, 1, rich, T0);
        Assert.True(start.Ok, start.Message);
        Assert.True(start.Spent.AnyNonZero());
        Assert.Empty(Hospital.Complete(p, T0));
        var healed = Hospital.Complete(p, T0.AddHours(2));
        Assert.Equal(150, healed.Sum(h => h.count));
        Assert.Equal(0, Hospital.WoundedCount(p));
    }

    [Fact]
    public void Daily_quests_reset_at_midnight_utc_and_pay_once()
    {
        var p = new Progress();
        Quests.Record(p, QuestEvent.Train, 25, T0);
        var claim = Quests.Claim(p, "d_train", T0);
        Assert.True(claim.Ok);
        Assert.Equal(1500m, claim.Granted[ResourceId.Food]);
        Assert.Equal("claimed", Quests.Claim(p, "d_train", T0).Code);
        Assert.Equal("not_done", Quests.Claim(p, "d_battle", T0).Code);
        var tomorrow = T0.AddDays(1);
        Quests.Roll(p, tomorrow);
        Assert.Equal(0, p.daily.First(q => q.id == "d_train").progress);
        Assert.Equal(25, p.weekly.First(q => q.id == "w_train").progress); // same week (Monday 30 Nov -> Tuesday)
        Quests.Roll(p, T0.AddDays(7));
        Assert.Equal(0, p.weekly.First(q => q.id == "w_train").progress);
    }

    [Fact]
    public void Week_key_starts_on_monday()
    {
        Assert.Equal(Quests.WeekKey(new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero)), Quests.WeekKey(new DateTimeOffset(2026, 12, 6, 23, 0, 0, TimeSpan.Zero)));
        Assert.NotEqual(Quests.WeekKey(new DateTimeOffset(2026, 12, 6, 23, 0, 0, TimeSpan.Zero)), Quests.WeekKey(new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Campaign_opening_follows_the_last_banner_against_the_real_city()
    {
        var p = Progress.CreateNew();
        var city = CityEngine.CreateNew(T0, Guid.NewGuid());
        Assert.Contains("opened them", Campaign.Intro);
        Assert.Equal("t01_farm", Campaign.Current(p).Id);
        var early = Campaign.Claim(p, city);
        Assert.False(early.Ok); // the farm is still burned
        // the damaged farm is a real level-0 hall that may be repaired beside the ruined keep, in 5 s
        var farm = city.Buildings.Single(b => b.Kind == BuildingId.Farm);
        Assert.True(CityEngine.IsDamaged(farm));
        var fix = CityEngine.Upgrade(city, farm.Id, T0);
        Assert.True(fix.Ok, fix.Message);
        Assert.Equal(T0.AddSeconds(CityEngine.RepairSeconds), fix.State.Buildings.Single(b => b.Kind == BuildingId.Farm).FinishesAt);
        var repaired = CityEngine.Settle(fix.State, T0.AddSeconds(6)).State;
        Assert.Equal(0, CityEngine.CastleLevel(repaired));
        var first = Campaign.Claim(p, repaired);
        Assert.True(first.Ok, first.Message);
        Assert.Equal("t02_harvest", Campaign.Current(p).Id);
        // a look-here step: only the current step may be marked, a city step cannot be
        Assert.False(Campaign.MarkSeen(p, "t12_map").Ok);
        Assert.False(Campaign.Claim(p, repaired).Ok);
        Assert.True(Campaign.MarkSeen(p, "t02_harvest").Ok);
        Assert.True(Campaign.Claim(p, repaired).Ok);
        Assert.Equal("c1_oath", Campaign.Current(p).Id);
        Assert.False(Campaign.MarkSeen(p, "c1_oath").Ok);
        Assert.Equal(1, p.tickets);
        Assert.Equal(0m, first.Granted[ResourceId.Gold]);
        Assert.Equal(1, Items.Count(p, "speed_build_5m")); // the harvest pays a speed-up
        // a claimed reward is recorded under its transaction id and never paid twice
        Assert.Equal(1, p.Counter("story:t01_farm"));
        p.campaignStep = 0;
        var again = Campaign.Claim(p, repaired);
        Assert.False(again.Ok);
        Assert.Equal("claimed", again.Code);
    }

    [Fact]
    public void The_first_summon_is_always_captain_tareth()
    {
        for (int seed = 1; seed < 40; seed++)
        {
            var p = Progress.CreateNew();
            var r = HeroSummons.Summon(p, 1, seed, T0);
            Assert.True(r.Ok, r.Message);
            Assert.Equal(Campaign.GuaranteedHero, p.heroes[0].name);
            Assert.Equal(p.heroes[0].id, p.activeHeroId);
            p.tickets = 1;
            HeroSummons.Summon(p, 1, seed, T0);
            Assert.NotEqual(Campaign.GuaranteedHero, p.heroes[1].name);
        }
    }

    [Fact]
    public void The_last_banner_has_twenty_tutorial_steps_and_ten_chapters()
    {
        var ids = Campaign.Steps.Select(s => s.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        var tutorial = Campaign.Steps.Where(s => s.Tutorial.Length > 0).Select(s => s.Tutorial).ToList();
        Assert.Equal(Enumerable.Range(1, 20).Select(i => "T" + i.ToString("00")), tutorial);
        Assert.Equal(Enumerable.Range(1, 10), Campaign.Steps.Select(s => s.Chapter).Distinct());
        Assert.True(Campaign.Steps.Select(s => s.Chapter).SequenceEqual(Campaign.Steps.Select(s => s.Chapter).OrderBy(c => c)));
        Assert.All(Campaign.Steps, s =>
        {
            Assert.Contains(s.Speaker, Campaign.Speakers);
            Assert.False(string.IsNullOrEmpty(s.Selector), s.Id);
            Assert.False(string.IsNullOrEmpty(s.Hint), s.Id);
            Assert.False(string.IsNullOrEmpty(Campaign.ChapterName(s.Chapter)), s.Id);
            Assert.Equal("story:" + s.Id, s.RewardTx);
            Assert.True(s.Reward[ResourceId.Water] > 0 || s.Reward[ResourceId.Food] == 0, s.Id);
        });
        // the stable ids saved games and the client know
        Assert.Equal("t01_farm", ids[0]);
        Assert.Contains("c1_oath", ids);
        Assert.True(ids.IndexOf("c1_oath") < ids.IndexOf("t03_catalog"));
    }

    [Fact]
    public void Tareth_only_speaks_once_he_has_answered_the_summons()
    {
        int summon = Campaign.Steps.ToList().FindIndex(s => s.Tutorial == "T10");
        // the steps before the summon, and the summon itself, are never his in the table
        for (int i = 0; i <= summon; i++) Assert.NotEqual("tareth", Campaign.Steps[i].Speaker);
        // a lord without him (a save from before M11 that summoned someone else) hears Maerith on his later steps
        var hospital = Campaign.Steps.First(s => s.Tutorial == "T17");
        Assert.Equal("tareth", hospital.Speaker);
        var p = Progress.CreateNew();
        Assert.Equal("maerith", Campaign.SpeakerFor(hospital, p));
        Assert.True(HeroSummons.Summon(p, 1, 5, T0).Ok);
        Assert.Equal("tareth", Campaign.SpeakerFor(hospital, p));
    }

    [Fact]
    public void Chapters_four_to_ten_open_with_their_speakers_own_words()
    {
        Assert.All(Campaign.Steps.Where(s => s.Chapter >= 4), s =>
        {
            Assert.False(string.IsNullOrEmpty(s.Spoken), s.Id);
            Assert.True(s.Spoken.Length <= 160, s.Id + " is too long for the strip");
        });
        var city = CastleWars.Simulation.Tests.TestStarts.Repaired(T0);
        var p = Progress.CreateNew();
        p.campaignStep = Campaign.Steps.ToList().FindIndex(s => s.Id == "c4_watch");
        var v = ProgressionDesk.View(p, city, T0);
        Assert.Equal("ilyen", v.campaign.speaker);
        Assert.StartsWith("A royal rider", v.campaign.line);
    }

    [Fact]
    public void Report_inbox_keeps_the_latest_fifty()
    {
        var p = new Progress();
        for (int i = 0; i < 60; i++) ReportInbox.Add(p, "battle", "Battle " + i, "attacker", "", "{}", T0.AddMinutes(i));
        Assert.Equal(50, p.reports.Count);
        Assert.Equal("Battle 59", p.reports[0].title);
        Assert.Equal(50, ReportInbox.Unread(p));
        Assert.True(ReportInbox.MarkRead(p, p.reports[0].id));
        Assert.Equal(49, ReportInbox.Unread(p));
    }

    [Fact]
    public void Garrison_obeys_the_keep_cap_and_recalls()
    {
        var host = new Progress();
        Assert.Equal(100, Garrison.Cap(5, host));
        var ok = Garrison.Accept(host, 5, "ally-1", "Edith", new[] { new UnitCount { unitId = "spearman", tier = 1, count = 80 } }, T0);
        Assert.True(ok.Ok);
        var full = Garrison.Accept(host, 5, "ally-2", "Hugh", new[] { new UnitCount { unitId = "archer", tier = 1, count = 30 } }, T0);
        Assert.Equal("garrison_full", full.Code);
        var back = Garrison.Recall(host, "ally-1");
        Assert.Equal(80, back.Sum(b => b.count));
        Assert.Equal(0, Garrison.Count(host));
    }

    [Fact]
    public void Research_production_bonus_respects_storage()
    {
        var p = new Progress();
        p.research.Add(new LevelEntry { id = "agriculture", level = 4 });
        var city = CityEngine.CreateNew(T0, Guid.NewGuid());
        var accrued = ResourceBag.Of((ResourceId.Food, 1000));
        var bonus = Research.ProductionBonus(p, accrued, city);
        Assert.Equal(200m, bonus[ResourceId.Food]);
    }
}
