using System;
using System.Collections.Generic;
using System.Globalization;

namespace CastleWars.Simulation
{
    // ------------------------------------------------------------------------------------------------
    // Player progression that sits beside the city: heroes and summons, research, the hospital,
    // daily and weekly quests, the campaign intro, the battle-report inbox and allied garrisons.
    // Everything here is a pure function over a plain, serialisable Progress record. The server keeps
    // the record per account and is the only writer online; the phone's offline realm runs the same
    // functions on its own save. Public fields (not properties) so both System.Text.Json (IncludeFields)
    // and Unity's JsonUtility can store it unchanged.
    // ------------------------------------------------------------------------------------------------

    [Serializable]
    public sealed class HeroCard
    {
        public string id;
        public string name;
        public string title;
        public string story;
        public string role;
        public string rarity;
        public int attack;
        public int defense;
        public int health;
        public int armyBoost;
        public int power;
        public string abilityName;
        public string abilityType;
        public string abilityDescription;
        public int abilityDamage;
        public int abilityCooldown;
        public int abilityDuration;
        public int abilityBonus;
        public bool forged;
        public long obtainedAt;
    }

    [Serializable] public sealed class LevelEntry { public string id; public int level; }
    [Serializable] public sealed class UnitCount { public string unitId; public int tier; public int count; }
    [Serializable] public sealed class ResearchJob { public string id; public int toLevel; public long finishesAt; }
    [Serializable] public sealed class HealJob { public List<UnitCount> troops = new List<UnitCount>(); public long finishesAt; }
    [Serializable] public sealed class QuestEntry { public string id; public int progress; public bool claimed; }

    [Serializable]
    public sealed class ReportEntry
    {
        public string id;
        public long at;
        public string kind;
        public string title;
        public string winner;
        public string summary;
        public string payload;
        public bool read;
    }

    [Serializable]
    public sealed class GarrisonEntry
    {
        public string fromId;
        public string fromName;
        public string unitId;
        public int tier;
        public int count;
        public long arrivedAt;
    }

    [Serializable]
    public sealed class Progress
    {
        public int version = 1;
        public List<HeroCard> heroes = new List<HeroCard>();
        public string activeHeroId = "";
        public int tickets;
        public int pity;
        public int forgeCharters;
        public int pullsTotal;
        public List<LevelEntry> research = new List<LevelEntry>();
        public bool hasResearchJob;
        public ResearchJob researchJob = new ResearchJob();
        public List<UnitCount> wounded = new List<UnitCount>();
        public bool hasHealJob;
        public HealJob healJob = new HealJob();
        public string dailyKey = "";
        public string weeklyKey = "";
        public List<QuestEntry> daily = new List<QuestEntry>();
        public List<QuestEntry> weekly = new List<QuestEntry>();
        public List<LevelEntry> counters = new List<LevelEntry>();
        public int campaignStep;
        /// <summary>Starter chain revision. 0 = saves from before M10b, when the well and house steps were inserted at index 2.</summary>
        public int campaignRev;
        public List<ReportEntry> reports = new List<ReportEntry>();
        public List<GarrisonEntry> garrison = new List<GarrisonEntry>();
        /// <summary>Speed-up items by id (LevelEntry.level is the count).</summary>
        public List<LevelEntry> items = new List<LevelEntry>();
        public string loginKey = "";
        public int loginStreak;
        public string eventKey = "";
        public int eventProgress;
        public int eventClaimed;

        public static Progress CreateNew()
        {
            // one ticket: the guaranteed first commander (spec §2 chapter 4). Everything else is earned (t70u).
            return new Progress { tickets = 1, campaignRev = Campaign.Revision };
        }

        public void Normalise()
        {
            if (heroes == null) heroes = new List<HeroCard>();
            if (research == null) research = new List<LevelEntry>();
            if (researchJob == null) researchJob = new ResearchJob();
            if (wounded == null) wounded = new List<UnitCount>();
            if (healJob == null) healJob = new HealJob();
            if (healJob.troops == null) healJob.troops = new List<UnitCount>();
            if (daily == null) daily = new List<QuestEntry>();
            if (weekly == null) weekly = new List<QuestEntry>();
            if (counters == null) counters = new List<LevelEntry>();
            if (reports == null) reports = new List<ReportEntry>();
            if (garrison == null) garrison = new List<GarrisonEntry>();
            if (items == null) items = new List<LevelEntry>();
            if (loginKey == null) loginKey = "";
            if (eventKey == null) eventKey = "";
            if (activeHeroId == null) activeHeroId = "";
            if (dailyKey == null) dailyKey = "";
            if (weeklyKey == null) weeklyKey = "";
            // M10b: two steps (well, house) were inserted after "Build a Farm"; old saves past it keep their place
            if (campaignRev < 1)
            {
                if (campaignStep >= Campaign.InsertedAt) campaignStep += Campaign.InsertedCount;
                campaignRev = 1;
            }
            // M11: the rev-1 chain became the Last Banner. The old index is kept (rollback: Campaign.Downgrade), the lord
            // restarts at the first step and Campaign.Reconcile walks past what the city already shows done, unpaid.
            if (campaignRev < 2)
            {
                Bump(Campaign.LegacyCounter, campaignStep + 1 - Counter(Campaign.LegacyCounter));
                Bump(Campaign.ReconcileCounter, 1 - Counter(Campaign.ReconcileCounter));
                campaignStep = 0;
                campaignRev = 2;
            }
        }

        public int Counter(string id)
        {
            foreach (var c in counters) if (c.id == id) return c.level;
            return 0;
        }

        public void Bump(string id, int amount)
        {
            foreach (var c in counters) if (c.id == id) { c.level += amount; return; }
            counters.Add(new LevelEntry { id = id, level = amount });
        }

        public int ResearchLevel(string id)
        {
            foreach (var r in research) if (r.id == id) return r.level;
            return 0;
        }
    }

    public sealed class ProgressResult
    {
        public bool Ok;
        public string Code;
        public string Message;
        public ResourceBag Spent = new ResourceBag();
        public ResourceBag Granted = new ResourceBag();
        public int TicketsGranted;
        public List<HeroCard> Heroes = new List<HeroCard>();
        public List<UnitCount> Troops = new List<UnitCount>();
        public List<LevelEntry> ItemsGranted = new List<LevelEntry>();
        public int SecondsSaved;
        public int ItemsUsed;

        public static ProgressResult Fail(string code, string message) => new ProgressResult { Ok = false, Code = code, Message = message };
        public static ProgressResult Done() => new ProgressResult { Ok = true };
    }

    // ================================================================ heroes and summons

    /// <summary>
    /// Ticket summons at the published 80 / 17 / 3 odds with the legendary guaranteed on pull 30
    /// (<see cref="SummonRules"/>). Every legendary also grants one forge charter: the lord may then describe
    /// a custom legendary in words, and <see cref="HeroForge"/> plus <see cref="HeroBalancer"/> turn it into a
    /// hero inside the legendary budget, so a description can never buy more power than a lucky pull.
    /// </summary>
    public static class HeroSummons
    {
        public const int MaxRoster = 60;
        public const int TicketGoldPrice = 150;

        private static readonly string[] Given =
        {
            "Aldric", "Bertrand", "Cedric", "Edmund", "Godfrey", "Hugh", "Leofric", "Osric", "Roland", "Tristan",
            "Wulfstan", "Alys", "Beatrice", "Edith", "Isolde", "Matilda", "Rowena", "Sibyl", "Gareth", "Percival",
            "Baldwin", "Eustace", "Geoffrey", "Joan", "Margery", "Ranulf", "Simon", "Walter", "Yvain", "Elaine"
        };

        private static readonly string[] Houses =
        {
            "of Ashford", "of the Marches", "Greycloak", "of Highcairn", "Ironside", "of Lanternvale", "the Bold",
            "Stoneward", "of Riverbend", "the Steadfast", "Oakheart", "of Goldwater", "Blackmere", "the Just"
        };

        public static ProgressResult BuyTicket(Progress p, ResourceBag purse)
        {
            var cost = ResourceBag.Of((ResourceId.Gold, TicketGoldPrice));
            if (!purse.CanAfford(cost)) return ProgressResult.Fail(RuleCodes.CannotAfford, "A summon ticket costs " + TicketGoldPrice + " gold.");
            p.tickets += 1;
            var r = ProgressResult.Done();
            r.Spent = cost;
            return r;
        }

        public static ProgressResult Summon(Progress p, int pulls, int seed, DateTimeOffset now)
        {
            p.Normalise();
            if (pulls != 1 && pulls != 10) return ProgressResult.Fail("bad_request", "Summon one or ten at a time.");
            if (p.tickets < pulls) return ProgressResult.Fail("no_tickets", "You need " + pulls + " summon ticket" + (pulls > 1 ? "s" : "") + ".");
            if (p.heroes.Count + pulls > MaxRoster) return ProgressResult.Fail("roster_full", "The hero hall is full (" + MaxRoster + ").");
            var result = ProgressResult.Done();
            for (int i = 0; i < pulls; i++)
            {
                double roll = Rng.Unit(seed, p.pullsTotal + i);
                var outcome = SummonRules.Roll(p.pity, roll);
                p.pity = outcome.Pity;
                if (outcome.Rarity == HeroRarity.Legendary) p.forgeCharters += 1;
                // M11 (T10): the very first summon is always Captain Tareth Ruun, so the tutorial never fails on a roll
                var hero = p.pullsTotal + i == 0 && !HasHero(p, Campaign.GuaranteedHero)
                    ? Generate(outcome.Rarity, seed + 7919, p, now, Campaign.GuaranteedHero, HeroRole.Marshal)
                    : Generate(outcome.Rarity, seed + 7919 * (p.pullsTotal + i + 1), p, now);
                p.heroes.Add(hero);
                result.Heroes.Add(hero);
            }
            p.tickets -= pulls;
            p.pullsTotal += pulls;
            if (string.IsNullOrEmpty(p.activeHeroId) && p.heroes.Count > 0) p.activeHeroId = Strongest(p).id;
            Quests.Record(p, QuestEvent.Summon, pulls, now);
            return result;
        }

        /// <summary>Spends a forge charter on a custom legendary described in the lord's own words.</summary>
        public static ProgressResult Forge(Progress p, string description, DateTimeOffset now)
        {
            p.Normalise();
            if (p.forgeCharters <= 0) return ProgressResult.Fail("no_charter", "A forge charter comes with every legendary summon.");
            if (string.IsNullOrWhiteSpace(description) || description.Trim().Length < 12)
                return ProgressResult.Fail("bad_request", "Describe your champion in at least a sentence.");
            if (p.heroes.Count >= MaxRoster) return ProgressResult.Fail("roster_full", "The hero hall is full (" + MaxRoster + ").");
            var balanced = HeroForge.FromDescription(description, HeroRarity.Legendary, Signatures(p));
            var card = ToCard(balanced, Guid.NewGuid().ToString(), now);
            card.forged = true;
            p.heroes.Add(card);
            p.forgeCharters -= 1;
            var r = ProgressResult.Done();
            r.Heroes.Add(card);
            return r;
        }

        public static ProgressResult Assign(Progress p, string heroId)
        {
            p.Normalise();
            foreach (var h in p.heroes)
            {
                if (h.id == heroId) { p.activeHeroId = h.id; return ProgressResult.Done(); }
            }
            return ProgressResult.Fail(RuleCodes.NotFound, "That hero is not in your hall.");
        }

        public static HeroCard Active(Progress p)
        {
            if (p == null || p.heroes == null) return null;
            foreach (var h in p.heroes) if (h.id == p.activeHeroId) return h;
            return null;
        }

        public static HeroCard Strongest(Progress p)
        {
            HeroCard best = null;
            foreach (var h in p.heroes) if (best == null || h.power > best.power) best = h;
            return best;
        }

        public static CommanderEffect Effect(HeroCard h)
        {
            if (h == null) return null;
            Enum.TryParse(h.abilityType, out AbilityType type);
            return new CommanderEffect
            {
                Name = h.name,
                ArmyBoost = h.armyBoost,
                AbilityType = type,
                AbilityDamage = h.abilityDamage,
                AbilityCooldown = h.abilityCooldown,
                AbilityBonus = h.abilityBonus
            };
        }

        // summoned heroes get a role ability with its own name, so the balancer's duplicate breaker rarely needs epithets
        private static readonly string[] AbilityWords = { "Iron", "Ember", "Oak", "Storm", "Dawn", "Grey", "Wolf", "Lantern", "Thorn", "River", "High", "Winter" };
        private static readonly string[] RoleNouns = { "Onslaught", "Bulwark", "Banner", "Ram", "Balm", "Volley", "Ward" };
        private static int RoleIndex(HeroRole r) => r == HeroRole.Castellan ? 6 : Math.Max(0, Math.Min(5, (int)r));
        private static readonly string[] RoleLines =
        {
            "Leads the charge and strikes the enemy line.",
            "Holds the line; the column takes less harm.",
            "Rallies the column; every troop hits harder for a time.",
            "Breaks shields and armour in the enemy front rank.",
            "Tends the wounded between rounds.",
            "Picks out the enemy's weak flank for the archers.",
            "Keeps the walls; defenders stand longer."
        };

        private static bool HasHero(Progress p, string name) { foreach (var h in p.heroes) if (h.name == name) return true; return false; }

        private static HeroCard Generate(HeroRarity rarity, int seed, Progress p, DateTimeOffset now, string fixedName = null, HeroRole? fixedRole = null)
        {
            var roles = new[] { HeroRole.Striker, HeroRole.Warden, HeroRole.Marshal, HeroRole.Breaker, HeroRole.Mender, HeroRole.Tracker, HeroRole.Castellan };
            var role = fixedRole ?? roles[(int)(Rng.Unit(seed, 1) * roles.Length) % roles.Length];
            string name = fixedName ?? Given[(int)(Rng.Unit(seed, 2) * Given.Length) % Given.Length] + " " + Houses[(int)(Rng.Unit(seed, 3) * Houses.Length) % Houses.Length];
            var draft = new HeroDraft
            {
                Name = name,
                Role = role,
                // leave the numbers open so the balancer places the hero inside its rarity band
                Attack = 40 + Rng.Unit(seed, 4) * 60,
                Defense = 40 + Rng.Unit(seed, 5) * 60,
                Health = 400 + Rng.Unit(seed, 6) * 400,
                AbilityName = AbilityWords[(int)(Rng.Unit(seed, 7) * AbilityWords.Length) % AbilityWords.Length] + " " + RoleNouns[RoleIndex(role)],
                AbilityDescription = RoleLines[RoleIndex(role)]
            };
            var balanced = HeroBalancer.Balance(draft, Signatures(p), rarity);
            return ToCard(balanced, Guid.NewGuid().ToString(), now);
        }

        private static List<AbilitySignature> Signatures(Progress p)
        {
            var list = new List<AbilitySignature>();
            foreach (var h in p.heroes)
            {
                Enum.TryParse(h.abilityType, out AbilityType t);
                list.Add(new AbilitySignature { Name = h.abilityName, Type = t, Damage = h.abilityDamage, CooldownSec = h.abilityCooldown });
            }
            return list;
        }

        public static HeroCard ToCard(BalancedHero b, string id, DateTimeOffset now)
        {
            return new HeroCard
            {
                id = id,
                name = b.Name,
                title = b.Title,
                story = b.Story,
                role = b.Role.ToString(),
                rarity = b.Rarity.ToString(),
                attack = b.Attack,
                defense = b.Defense,
                health = b.Health,
                armyBoost = b.ArmyBoost,
                power = b.Power,
                abilityName = b.Ability != null ? b.Ability.Name : "",
                abilityType = b.Ability != null ? b.Ability.Type.ToString() : "Strike",
                abilityDescription = b.Ability != null ? b.Ability.Description : "",
                abilityDamage = b.Ability != null ? b.Ability.Damage : 0,
                abilityCooldown = b.Ability != null ? b.Ability.CooldownSec : 0,
                abilityDuration = b.Ability != null ? b.Ability.DurationSec : 0,
                abilityBonus = b.Ability != null ? b.Ability.Bonus : 0,
                obtainedAt = now.ToUnixTimeSeconds()
            };
        }
    }

    // ================================================================ research

    public enum ResearchTree { Economy, Military, Defense }

    public sealed class ResearchNode
    {
        public string Id;
        public string Name;
        public ResearchTree Tree;
        public string Effect;
        public float PerLevel;
        public string Requires;
        public int MaxLevel = 10;
        public int BaseSeconds;
        public ResourceBag BaseCost;
    }

    /// <summary>
    /// Three research trees run from the Academy. A level needs the Academy at least at that level, and the second
    /// node of each branch needs the first. Costs grow 1.55x and time 1.45x per level.
    /// </summary>
    public static class ResearchCatalog
    {
        public static readonly IReadOnlyList<ResearchNode> All = new List<ResearchNode>
        {
            N("agriculture", "Agriculture", ResearchTree.Economy, "food_production", 5, null, 90, 400, 300, 200, 0),
            N("forestry", "Forestry", ResearchTree.Economy, "wood_production", 5, null, 90, 300, 400, 200, 0),
            N("masonry", "Masonry", ResearchTree.Economy, "stone_production", 5, "forestry", 120, 300, 500, 300, 0),
            N("metallurgy", "Metallurgy", ResearchTree.Economy, "iron_production", 5, "masonry", 150, 400, 500, 500, 0),
            N("coinage", "Coinage", ResearchTree.Economy, "gold_production", 5, "agriculture", 150, 500, 400, 400, 100),
            N("logistics", "Logistics", ResearchTree.Economy, "march_speed", 4, "coinage", 180, 600, 600, 300, 100),
            N("swordcraft", "Swordcraft", ResearchTree.Military, "infantry_attack", 3, null, 120, 500, 300, 300, 150),
            N("spearcraft", "Spearcraft", ResearchTree.Military, "spear_attack", 3, null, 120, 500, 400, 200, 150),
            N("archery", "Archery", ResearchTree.Military, "ranged_attack", 3, null, 120, 500, 500, 100, 100),
            N("horsemanship", "Horsemanship", ResearchTree.Military, "cavalry_attack", 3, "swordcraft", 150, 700, 400, 200, 200),
            N("drill", "Drill", ResearchTree.Military, "training_speed", 4, "spearcraft", 150, 600, 300, 300, 100),
            N("leadership", "Leadership", ResearchTree.Military, "troop_health", 2, "archery", 180, 800, 400, 400, 200),
            N("fortification", "Fortification", ResearchTree.Defense, "defense_health", 4, null, 120, 400, 300, 600, 100),
            N("medicine", "Medicine", ResearchTree.Defense, "hospital_capacity", 8, null, 120, 600, 300, 200, 0),
            N("garrison", "Garrison Halls", ResearchTree.Defense, "reinforcement_cap", 10, "fortification", 150, 500, 500, 500, 100)
        };

        private static ResearchNode N(string id, string name, ResearchTree tree, string effect, float perLevel, string requires, int seconds, int food, int wood, int stone, int iron)
        {
            return new ResearchNode
            {
                Id = id, Name = name, Tree = tree, Effect = effect, PerLevel = perLevel, Requires = requires, BaseSeconds = seconds,
                BaseCost = ResourceBag.Of((ResourceId.Food, food), (ResourceId.Lumber, wood), (ResourceId.Stone, stone), (ResourceId.Ore, iron + food / 2))
            };
        }

        public static ResearchNode Get(string id)
        {
            foreach (var n in All) if (n.Id == id) return n;
            return null;
        }

        public static ResourceBag Cost(ResearchNode node, int level)
        {
            double m = Math.Pow(1.55, Math.Max(0, level - 1));
            var bag = new ResourceBag();
            foreach (var e in node.BaseCost.Entries()) bag = bag.Set(e.Id, decimal.Round(e.Amount * (decimal)m));
            return bag;
        }

        public static int Seconds(ResearchNode node, int level, int academyLevel)
        {
            double speed = 1d + Math.Max(0, academyLevel - 1) * 0.05d;
            return Math.Max(10, (int)Math.Round(node.BaseSeconds * Math.Pow(1.45, Math.Max(0, level - 1)) / speed));
        }
    }

    public static class Research
    {
        public static float Percent(Progress p, string effect)
        {
            if (p == null || p.research == null) return 0f;
            float total = 0f;
            foreach (var r in p.research)
            {
                var node = ResearchCatalog.Get(r.id);
                if (node != null && node.Effect == effect) total += node.PerLevel * r.level;
            }
            return total;
        }

        public static string ProductionEffect(ResourceId id)
        {
            switch (id)
            {
                case ResourceId.Food: return "food_production";
                case ResourceId.Lumber: return "wood_production";
                case ResourceId.Stone: return "stone_production";
                case ResourceId.Ore: return "iron_production";
                case ResourceId.Gold: return "gold_production";
                default: return null;
            }
        }

        public static string AttackEffect(UnitClass cls)
        {
            switch (cls)
            {
                case UnitClass.Spear: return "spear_attack";
                case UnitClass.Ranged: return "ranged_attack";
                case UnitClass.Cavalry: return "cavalry_attack";
                default: return "infantry_attack";
            }
        }

        public static ProgressResult Start(Progress p, string nodeId, int academyLevel, ResourceBag purse, DateTimeOffset now)
        {
            p.Normalise();
            Complete(p, now);
            var node = ResearchCatalog.Get(nodeId ?? "");
            if (node == null) return ProgressResult.Fail(RuleCodes.NotFound, "No such research.");
            if (academyLevel < 1) return ProgressResult.Fail(RuleCodes.Prerequisites, "Build an Academy first.");
            if (p.hasResearchJob) return ProgressResult.Fail(RuleCodes.QueueFull, "The scholars are already working.");
            int next = p.ResearchLevel(node.Id) + 1;
            if (next > node.MaxLevel) return ProgressResult.Fail(RuleCodes.MaxLevel, node.Name + " is complete.");
            if (academyLevel < next) return ProgressResult.Fail(RuleCodes.Prerequisites, "Level " + next + " needs Academy level " + next + ".");
            if (node.Requires != null && p.ResearchLevel(node.Requires) < 1)
                return ProgressResult.Fail(RuleCodes.Prerequisites, "Research " + ResearchCatalog.Get(node.Requires).Name + " first.");
            var cost = ResearchCatalog.Cost(node, next);
            if (!purse.CanAfford(cost)) return ProgressResult.Fail(RuleCodes.CannotAfford, "Not enough resources for " + node.Name + ".");
            p.hasResearchJob = true;
            p.researchJob = new ResearchJob { id = node.Id, toLevel = next, finishesAt = now.AddSeconds(ResearchCatalog.Seconds(node, next, academyLevel)).ToUnixTimeSeconds() };
            var r = ProgressResult.Done();
            r.Spent = cost;
            return r;
        }

        /// <summary>Finishes the running study if its time has passed. Returns true when a level was granted.</summary>
        public static bool Complete(Progress p, DateTimeOffset now)
        {
            if (!p.hasResearchJob || p.researchJob == null || p.researchJob.finishesAt > now.ToUnixTimeSeconds()) return false;
            var job = p.researchJob;
            bool found = false;
            foreach (var r in p.research) if (r.id == job.id) { r.level = Math.Max(r.level, job.toLevel); found = true; }
            if (!found) p.research.Add(new LevelEntry { id = job.id, level = job.toLevel });
            p.hasResearchJob = false;
            p.researchJob = new ResearchJob();
            p.Bump("research_done", 1);
            Quests.Record(p, QuestEvent.Research, 1, DateTimeOffset.FromUnixTimeSeconds(job.finishesAt));
            return true;
        }

        /// <summary>Research bonus on top of what the halls produced over a settle window, held under the storage cap.</summary>
        public static ResourceBag ProductionBonus(Progress p, ResourceBag accrued, CityState city)
        {
            var bonus = new ResourceBag();
            if (p == null || accrued == null || city == null) return bonus;
            int castle = CityEngine.CastleLevel(city), warehouse = CityEngine.WarehouseLevel(city), heroHall = CityEngine.HeroHallLevel(city);
            foreach (var id in new[] { ResourceId.Food, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore, ResourceId.Gold })
            {
                float pct = Percent(p, ProductionEffect(id));
                if (pct <= 0f || accrued[id] <= 0) continue;
                decimal extra = decimal.Floor(accrued[id] * (decimal)(pct / 100f));
                decimal room = BuildingCatalog.StorageCap(id, castle, warehouse, heroHall) - city.Resources[id];
                if (room <= 0) continue;
                bonus = bonus.Set(id, Math.Min(extra, room));
            }
            return bonus;
        }

        /// <summary>A duration shortened by a speed research ("training_speed", "march_speed"); never below one second.</summary>
        public static int Faster(Progress p, string effect, int seconds)
        {
            float pct = p == null ? 0f : Percent(p, effect);
            if (pct <= 0f) return seconds;
            return Math.Max(1, (int)Math.Round(seconds / (1f + pct / 100f)));
        }

        /// <summary>The research-driven multipliers for one side of a battle.</summary>
        public static BattleModifiers Modifiers(Progress p, bool defendingHome)
        {
            var m = new BattleModifiers();
            if (p == null) return m;
            m.InfantryAttack = Percent(p, "infantry_attack");
            m.SpearAttack = Percent(p, "spear_attack");
            m.RangedAttack = Percent(p, "ranged_attack");
            m.CavalryAttack = Percent(p, "cavalry_attack");
            m.Health = Percent(p, "troop_health") + (defendingHome ? Percent(p, "defense_health") : 0f);
            return m;
        }
    }

    // ================================================================ hospital

    /// <summary>
    /// Part of every company that falls is carried home wounded instead of dying, up to the Hospital's beds.
    /// Healing costs a third of the training price and returns the soldiers to the city.
    /// </summary>
    public static class Hospital
    {
        public const float WoundedShare = 0.6f;

        public static int Capacity(int hospitalLevel, Progress p)
        {
            if (hospitalLevel <= 0) return 0;
            float pct = Research.Percent(p, "hospital_capacity");
            return (int)Math.Round(hospitalLevel * 150 * (1f + pct / 100f));
        }

        public static int WoundedCount(Progress p)
        {
            int n = 0;
            foreach (var w in p.wounded) n += w.count;
            if (p.hasHealJob) foreach (var w in p.healJob.troops) n += w.count;
            return n;
        }

        /// <summary>Takes battle losses; returns how many were admitted as wounded (the rest are dead).</summary>
        public static int Admit(Progress p, IEnumerable<CasualtyLine> losses, int hospitalLevel)
        {
            p.Normalise();
            int room = Capacity(hospitalLevel, p) - WoundedCount(p);
            int admitted = 0;
            if (losses == null) return 0;
            foreach (var l in losses)
            {
                if (room <= 0) break;
                int n = Math.Min(room, (int)Math.Floor(l.Lost * WoundedShare));
                if (n <= 0) continue;
                Add(p.wounded, l.UnitId, l.Tier, n);
                room -= n;
                admitted += n;
            }
            return admitted;
        }

        public static ResourceBag HealCost(IEnumerable<UnitCount> troops)
        {
            var bag = new ResourceBag();
            foreach (var t in troops)
            {
                if (!UnitCatalog.TryGet(t.unitId, out var unit)) continue;
                var full = UnitMath.TrainCost(unit, t.count, t.tier);
                foreach (var e in full.Entries()) bag = bag.Set(e.Id, bag[e.Id] + decimal.Ceiling(e.Amount / 3m));
            }
            return bag;
        }

        public static int HealSeconds(int count, int hospitalLevel)
        {
            double speed = 1d + Math.Max(0, hospitalLevel - 1) * 0.06d;
            return Math.Max(5, (int)Math.Round(count * 2.5 / speed));
        }

        public static ProgressResult StartHeal(Progress p, int hospitalLevel, ResourceBag purse, DateTimeOffset now)
        {
            p.Normalise();
            if (hospitalLevel < 1) return ProgressResult.Fail(RuleCodes.Prerequisites, "Build a Hospital first.");
            if (p.hasHealJob) return ProgressResult.Fail(RuleCodes.QueueFull, "The healers are busy.");
            int count = 0;
            foreach (var w in p.wounded) count += w.count;
            if (count == 0) return ProgressResult.Fail("nothing_to_heal", "No wounded are waiting.");
            var cost = HealCost(p.wounded);
            if (!purse.CanAfford(cost)) return ProgressResult.Fail(RuleCodes.CannotAfford, "Not enough resources to heal everyone.");
            p.healJob = new HealJob { troops = new List<UnitCount>(p.wounded), finishesAt = now.AddSeconds(HealSeconds(count, hospitalLevel)).ToUnixTimeSeconds() };
            p.hasHealJob = true;
            p.wounded = new List<UnitCount>();
            var r = ProgressResult.Done();
            r.Spent = cost;
            return r;
        }

        /// <summary>Returns the healed soldiers when the job is due (the caller adds them to the city's troops).</summary>
        public static List<UnitCount> Complete(Progress p, DateTimeOffset now)
        {
            var healed = new List<UnitCount>();
            if (!p.hasHealJob || p.healJob == null || p.healJob.finishesAt > now.ToUnixTimeSeconds()) return healed;
            healed.AddRange(p.healJob.troops);
            int n = 0;
            foreach (var h in healed) n += h.count;
            p.hasHealJob = false;
            p.healJob = new HealJob();
            p.Bump("healed", n);
            Quests.Record(p, QuestEvent.Heal, n, now);
            return healed;
        }

        public static void Add(List<UnitCount> list, string unitId, int tier, int count)
        {
            foreach (var u in list) if (u.unitId == unitId && u.tier == tier) { u.count += count; return; }
            list.Add(new UnitCount { unitId = unitId, tier = tier, count = count });
        }
    }

    // ================================================================ quests and campaign

    public enum QuestEvent { Login, Collect, Upgrade, Train, BattleWon, Research, Summon, Heal, Reinforce, Gather, Chat, Alliance }

    public sealed class QuestDef
    {
        public string Id;
        public string Title;
        public QuestEvent Event;
        public int Target;
        public ResourceBag Reward;
        public int Tickets;
    }

    /// <summary>Daily quests reset at 00:00 UTC, weekly quests on Monday 00:00 UTC.</summary>
    public static class Quests
    {
        public static readonly IReadOnlyList<QuestDef> Daily = new List<QuestDef>
        {
            Q("d_login", "Hold court today", QuestEvent.Login, 1, 300, 300, 0, 10, 0),
            Q("d_collect", "Collect taxes three times", QuestEvent.Collect, 3, 800, 800, 400, 0, 0),
            Q("d_upgrade", "Order two constructions", QuestEvent.Upgrade, 2, 0, 1200, 1200, 0, 0),
            Q("d_train", "Train 20 soldiers", QuestEvent.Train, 20, 1500, 0, 0, 0, 0),
            Q("d_battle", "Win a battle", QuestEvent.BattleWon, 1, 800, 0, 800, 30, 1),
            Q("d_research", "Finish a study", QuestEvent.Research, 1, 600, 600, 600, 20, 0),
            Q("d_summon", "Summon a hero", QuestEvent.Summon, 1, 500, 500, 0, 20, 0),
            Q("d_gather", "Gather 500 resources on the map", QuestEvent.Gather, 500, 400, 400, 400, 20, 0)
        };

        public static readonly IReadOnlyList<QuestDef> Weekly = new List<QuestDef>
        {
            Q("w_upgrade", "Order fifteen constructions", QuestEvent.Upgrade, 15, 5000, 8000, 8000, 50, 1),
            Q("w_train", "Train 300 soldiers", QuestEvent.Train, 300, 12000, 0, 0, 80, 1),
            Q("w_battle", "Win ten battles", QuestEvent.BattleWon, 10, 6000, 0, 6000, 150, 3),
            Q("w_research", "Finish five studies", QuestEvent.Research, 5, 6000, 6000, 6000, 100, 1),
            Q("w_heal", "Heal 50 wounded", QuestEvent.Heal, 50, 4000, 0, 0, 60, 1)
        };

        private static QuestDef Q(string id, string title, QuestEvent ev, int target, int food, int wood, int stone, int gold, int tickets)
        {
            return new QuestDef
            {
                Id = id, Title = title, Event = ev, Target = target, Tickets = tickets,
                Reward = ResourceBag.Of((ResourceId.Food, food), (ResourceId.Lumber, wood), (ResourceId.Stone, stone), (ResourceId.Gold, gold))
            };
        }

        public static string DayKey(DateTimeOffset now) => now.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static string WeekKey(DateTimeOffset now)
        {
            var d = now.UtcDateTime.Date;
            int offset = ((int)d.DayOfWeek + 6) % 7; // Monday = 0
            return "w" + d.AddDays(-offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>Starts a fresh day or week when the key changed.</summary>
        public static void Roll(Progress p, DateTimeOffset now)
        {
            p.Normalise();
            string day = DayKey(now), week = WeekKey(now);
            if (p.dailyKey != day)
            {
                p.dailyKey = day;
                p.daily = new List<QuestEntry>();
                foreach (var q in Daily) p.daily.Add(new QuestEntry { id = q.Id });
            }
            if (p.weeklyKey != week)
            {
                p.weeklyKey = week;
                p.weekly = new List<QuestEntry>();
                foreach (var q in Weekly) p.weekly.Add(new QuestEntry { id = q.Id });
            }
        }

        public static void Record(Progress p, QuestEvent ev, int amount, DateTimeOffset now)
        {
            if (amount <= 0) return;
            Roll(p, now);
            Bump(p.daily, Daily, ev, amount);
            Bump(p.weekly, Weekly, ev, amount);
            switch (ev)
            {
                case QuestEvent.Train: p.Bump("trained", amount); break;
                case QuestEvent.BattleWon: p.Bump("battles_won", amount); break;
                case QuestEvent.Upgrade: p.Bump("upgrades", amount); break;
                case QuestEvent.Gather: p.Bump("gathered", amount); break;
                case QuestEvent.Chat: p.Bump("chat_sent", amount); break;
                case QuestEvent.Alliance: p.Bump("alliance_joined", amount); break;
            }
            DailyEvents.Record(p, ev, amount, now);
        }

        private static void Bump(List<QuestEntry> entries, IReadOnlyList<QuestDef> defs, QuestEvent ev, int amount)
        {
            foreach (var e in entries)
            {
                var def = Find(defs, e.id);
                if (def != null && def.Event == ev && !e.claimed) e.progress = Math.Min(def.Target, e.progress + amount);
            }
        }

        public static QuestDef Find(IReadOnlyList<QuestDef> defs, string id)
        {
            foreach (var d in defs) if (d.Id == id) return d;
            return null;
        }

        public static ProgressResult Claim(Progress p, string questId, DateTimeOffset now)
        {
            Roll(p, now);
            foreach (var pair in new[] { (p.daily, Daily), (p.weekly, Weekly) })
            {
                foreach (var e in pair.Item1)
                {
                    if (e.id != questId) continue;
                    var def = Find(pair.Item2, e.id);
                    if (e.claimed) return ProgressResult.Fail("claimed", "Already claimed.");
                    if (e.progress < def.Target) return ProgressResult.Fail("not_done", def.Title + ": " + e.progress + "/" + def.Target + ".");
                    e.claimed = true;
                    p.tickets += def.Tickets;
                    var r = ProgressResult.Done();
                    r.Granted = def.Reward;
                    r.TicketsGranted = def.Tickets;
                    return r;
                }
            }
            return ProgressResult.Fail(RuleCodes.NotFound, "No such quest today.");
        }
    }

    public sealed class CampaignStep
    {
        public string Id;
        public string Title;
        public string Story;
        public string Goal;
        /// <summary>The tracked number (keep level, building level, a counter) and the number it has to reach.</summary>
        public Func<CityState, Progress, int> Value;
        public int Target;
        public ResourceBag Reward;
        public int Tickets;
        public List<LevelEntry> Items = new List<LevelEntry>();
        /// <summary>M11: the Last Banner chapter (1 to 10) this step belongs to. Band stays as the old name for it.</summary>
        public int Chapter;
        public int Band { get => Chapter; set => Chapter = value; }
        /// <summary>Who speaks the step: maerith (quartermaster), tareth (the captain) or ilyen (the scout).</summary>
        public string Speaker = "maerith";
        /// <summary>The tutorial target the client points at: "building:Farm", "hud:build", "hud:map", "hud:field",
        /// "hud:heroes", "hud:research", "hud:alliance", "hud:chat", "hud:shop", "hud:items", "hud:collect"...</summary>
        public string Selector = "";
        /// <summary>What to do when the lord is lost (shown on the guide's second line and after a reconnect).</summary>
        public string Hint = "";
        /// <summary>Optional camera cue: "focus:&lt;BuildingId&gt;", "map:home", "field:camp" or "".</summary>
        public string Camera = "";
        /// <summary>A step the client completes by showing the lord something (story_mark), not a city fact.</summary>
        public bool Mark;
        /// <summary>The Last Banner table id (T01..T20) when the step is one of the tutorial's twenty.</summary>
        public string Tutorial = "";
        /// <summary>Localisation keys: story.&lt;id&gt;.title / .story / .goal / .hint.</summary>
        public string LocKey => "story." + Id;
        /// <summary>The reward's transaction id; a claim is refused once it is on the progress record (exactly once).</summary>
        public string RewardTx => "story:" + Id;
        public bool Done(CityState c, Progress p) => Value(c, p) >= Target;
        /// <summary>Adds water to the reward (M10b).</summary>
        public CampaignStep Water(int n) { Reward = Reward.Set(ResourceId.Water, n); return this; }
        public CampaignStep Says(string speaker, string selector, string hint, string camera = "") { Speaker = speaker; Selector = selector; Hint = hint; Camera = camera; return this; }
        public CampaignStep T(string tutorial) { Tutorial = tutorial; return this; }
        /// <summary>M12: what the speaker says when the step opens (chapters 4 to 10), before the hint.</summary>
        public string Spoken = "";
        public CampaignStep Line(string line) { Spoken = line; return this; }
        public CampaignStep Looks() { Mark = true; return this; }
    }

    /// <summary>
    /// M11: the Last Banner campaign (spec/ADDENDUM_LAST_BANNER.md). Avarren's capital fell when its northern gate was
    /// opened from within; the lord leads the survivors to a burned frontier fortress. Chapter 1 to 3 are the twenty
    /// tutorial steps (T01..T20) around the level-0 keep (owner override: the keep starts as a ruin, the purse holds all
    /// five resources); chapters 4 to 10 continue the arc on the systems the game already has. Steps unlock in order
    /// and are checked against the real city and counters on the server (or the offline realm, same rules); the client
    /// only presents them. Every reward is paid once, under its RewardTx.
    /// </summary>
    public static class Campaign
    {
        public const string ChapterTitle = "The Last Banner";
        public const string Intro =
            "Avarren did not fall because its walls were weak. Someone opened them. Three days down the frontier road, the " +
            "survivors reach a burned fortress: a broken keep, a scorched farm, two roofless cottages. Feed the people, " +
            "mend the walls, raise a banner, and find out who opened the gate.";

        public static readonly string[] Chapters =
        {
            "", "A Roof Before a Crown", "The Broken Road", "Those Who Remain", "The Missing Seal", "A Debt of Steel",
            "The Neighbor's Banner", "Winter Stores", "The False Regent", "Beyond the Frontier", "A Crown of Our Own"
        };

        public static readonly string[] Speakers = { "maerith", "tareth", "ilyen" };

        /// <summary>M12: the captain only speaks once he has answered the summons (T10); until then Maerith speaks his steps.</summary>
        public static string SpeakerFor(CampaignStep step, Progress p)
        {
            if (step.Speaker != "tareth") return step.Speaker;
            if (p?.heroes != null) foreach (var h in p.heroes) if (h.name == GuaranteedHero) return "tareth";
            return "maerith";
        }

        public static string SpeakerName(string id) =>
            id == "tareth" ? "Captain Tareth Ruun" : id == "ilyen" ? "Ilyen Marr, scout" : "Maerith Senn, quartermaster";

        private static int Keep(CityState c) => CityEngine.CastleLevel(c);
        private static int B(CityState c, BuildingId k) { int best = 0; foreach (var b in c.Buildings) if (b.Kind == k && b.Level > best) best = b.Level; return best; }
        /// <summary>How many halls of a kind stand repaired or built (level 1 or more).</summary>
        private static int N(CityState c, BuildingId k) { int n = 0; foreach (var b in c.Buildings) if (b.Kind == k && b.Level >= 1) n++; return n; }
        private static int M(Progress p, string id) => p.Counter("mark:" + id);
        public const string GuaranteedHero = "Tareth Ruun";

        public static readonly IReadOnlyList<CampaignStep> Steps = new List<CampaignStep>
        {
            // ---------------------------------------------------------------- chapter 1: A Roof Before a Crown
            S("t01_farm", 1, "Bread before banners", "\"Before we raise a banner, we need to feed the people beneath it.\" The farm by the keep is burned but the soil is good.", "Repair the damaged Farm",
                // pays back the repair (70 lumber, 55 stone), so the purse still covers the keep after it
                (c, p) => B(c, BuildingId.Farm), 1, 0, 70, 55, 0, 0, 0)
                .Says("maerith", "building:Farm", "Tap the scorched farm west of the keep, then REPAIR.", "focus:Farm").T("T01"),
            S("t02_harvest", 1, "The first harvest", "\"There. Our first harvest. Now we have something worth defending.\"", "Collect the harvest",
                (c, p) => M(p, "t02_harvest"), 1, 60, 0, 0, 0, 0, 0, ("speed_build_5m", 1))
                .Says("maerith", "hud:collect", "Press COLLECT on the right to bring the grain in.").Looks().T("T02"),
            // the id stays c1_oath: saved progress and the opening cinematic know it
            S("c1_oath", 1, "The oath at the ruin", "The survivors kneel at the broken gate. Clear the rubble so the keep stands again; nothing else can rise while it lies in ruin.", "Repair the keep (Royal Castle level 1)",
                (c, p) => Keep(c), 1, 120, 200, 120, 0, 0, 0)
                .Says("maerith", "building:RoyalCastle", "Tap the ruined keep and press REPAIR.", "focus:RoyalCastle"),
            S("t03_catalog", 1, "Plans for a mill", "\"Timber first. Every roof and every spear starts as a tree.\" Open the builders' book and choose a Lumber Mill; green ground takes it, red ground does not.", "Choose a Lumber Mill in the build catalog",
                (c, p) => Math.Max(M(p, "t03_catalog"), B(c, BuildingId.LumberMill)), 1, 0, 80, 40, 0, 0, 0)
                .Says("maerith", "hud:build", "Press BUILD, pick the Lumber Mill and move it onto green tiles.").Looks().T("T03"),
            S("t04_mill", 1, "Timber from the river", "Set the mill where the plot glows green and let the sawyers work.", "Place and finish a Lumber Mill",
                (c, p) => B(c, BuildingId.LumberMill), 1, 150, 300, 250, 0, 10, 0)
                .Says("maerith", "hud:build", "Confirm the mill with the green tick, then wait for the masons or use a speed-up.", "focus:LumberMill").T("T04"),
            S("t05_house", 1, "A roof for a family", "A family sleeps under a broken roof. Mend the cottage; every house shelters more citizens, and every citizen eats and drinks.", "Repair a damaged House",
                (c, p) => N(c, BuildingId.House), 1, 80, 150, 80, 0, 0, 0)
                .Says("maerith", "building:House", "Tap one of the roofless cottages east of the keep and press REPAIR.", "focus:House").T("T05").Water(120),
            S("s_well", 1, "Sweet water", "The old cistern is cracked and the river is a long walk. Dig a well; people and soldiers drink every hour.", "Build a Well",
                (c, p) => B(c, BuildingId.Well), 1, 60, 150, 120, 0, 10, 0, ("speed_build_5m", 1))
                .Says("maerith", "hud:build", "BUILD, then the Well: it is small and cheap.").Water(200),
            S("t06_inspect", 1, "What the keep needs", "Masons will not raise a keep on hungry fields. The keep's card lists what must stand first, and takes you to it.", "Open the keep and read what level 2 needs",
                (c, p) => Math.Max(M(p, "t06_inspect"), Keep(c) >= 2 ? 1 : 0), 1, 60, 100, 100, 0, 0, 0)
                .Says("maerith", "building:RoyalCastle", "Tap the keep; its card lists the halls level 2 needs.", "focus:RoyalCastle").Looks().T("T06"),
            S("t07_keep2", 1, "Raise the keep", "Masons clear the rubble from the great hall.", "Royal Castle level 2",
                (c, p) => Keep(c), 2, 200, 600, 500, 100, 30, 0, ("speed_build_15m", 1))
                .Says("maerith", "building:RoyalCastle", "Tap the keep and UPGRADE once the farm and mill stand.", "focus:RoyalCastle").T("T07"),

            // ---------------------------------------------------------------- chapter 2: The Broken Road
            S("t08_quarry", 2, "Stone and a safe store", "\"Pale stone for the walls, and a locked store for what we keep. Raiders take what lies in the open.\"", "Build a Stone Quarry and a Warehouse",
                (c, p) => Math.Min(1, B(c, BuildingId.StoneQuarry)) + Math.Min(1, B(c, BuildingId.Warehouse)), 2, 200, 500, 400, 0, 10, 0)
                .Says("maerith", "hud:build", "BUILD a Stone Quarry, then a Warehouse; tap the warehouse to see what it protects.").T("T08"),
            S("t09_barracks", 2, "Twenty spears", "Farmhands with spears are still farmhands. Raise a yard for them and drill the first twenty.", "Build a Barracks and train 20 infantry",
                (c, p) => B(c, BuildingId.Barracks) >= 1 ? p.Counter("trained") : 0, 20, 200, 350, 300, 100, 20, 0, ("speed_train_5m", 3))
                .Says("maerith", "hud:build", "BUILD a Barracks, tap it and TRAIN 20 swordsmen.", "focus:Barracks").T("T09"),
            S("c2_farm2", 2, "Full granaries", "More mouths, more fields. No hall may stand above the keep, so level 2 is the most a keep-2 farm can reach.", "Farm level 2",
                (c, p) => B(c, BuildingId.Farm), 2, 200, 700, 600, 0, 20, 0, ("speed_build_5m", 2))
                .Says("maerith", "building:Farm", "Tap the farm and UPGRADE.", "focus:Farm"),
            S("c2_keep3", 2, "Walls of stone", "The keep rises above the river; the road can be watched from its tower.", "Royal Castle level 3",
                (c, p) => Keep(c), 3, 350, 1200, 1000, 200, 40, 0, ("speed_build_15m", 1))
                .Says("maerith", "building:RoyalCastle", "Tap the keep and UPGRADE.", "focus:RoyalCastle"),
            S("t10_hero", 2, "The captain's oath", "The oath's ticket buys a summons at the hero hall. Whoever answers will lead your soldiers.", "Recruit Captain Tareth Ruun",
                (c, p) => p.pullsTotal, 1, 100, 250, 200, 0, 30, 0, ("speed_train_15m", 1))
                .Says("maerith", "hud:heroes", "KINGDOM, then HEROES: spend the ticket. The first summon brings us a captain.").T("T10"),
            S("t11_legion", 2, "The first legion", "\"I held the north gate until it was opened behind me. Give me a company and I will hold this one.\" Set Tareth at the head of your infantry.", "Assign a hero to lead your legion",
                (c, p) => Math.Max(p.Counter("hero_assigned"), string.IsNullOrEmpty(p.activeHeroId) ? 0 : 1), 1, 100, 200, 150, 0, 10, 0)
                .Says("tareth", "hud:heroes", "In HEROES, press ASSIGN on Tareth.").T("T11"),
            S("t12_map", 2, "Where we stand", "\"Your keep is a dot on a very large map. Learn where it is before someone else does.\"", "Open the state map and find your home",
                (c, p) => M(p, "t12_map"), 1, 100, 150, 150, 50, 0, 0)
                .Says("ilyen", "hud:map", "Press STATE; your keep sits under the YOU plate, HOME brings you back.", "map:home").Looks().T("T12"),
            S("t13_threat", 2, "Ash on the road", "\"Black pennants on the old toll road. The Ash Standard. Look at them before you fight them.\"", "Inspect an Ash Standard camp in the FIELD",
                (c, p) => M(p, "t13_threat"), 1, 100, 150, 150, 50, 0, 0)
                .Says("ilyen", "hud:field", "Press FIELD and tap the nearest camp: its strength, march time and loot are on the card.", "field:camp").Looks().T("T13"),
            S("t14_dispatch", 2, "Columns out", "The legion marches with Tareth at its head.", "Dispatch your legion to the camp",
                (c, p) => p.Counter("marches"), 1, 150, 250, 200, 50, 10, 0)
                .Says("tareth", "hud:field", "On the camp's card press ATTACK.", "field:camp").T("T14"),
            S("t15_win", 2, "Clear the road", "\"They'll know we're here now. Let them come.\"", "Win the battle at the camp",
                (c, p) => p.Counter("battles_won"), 1, 250, 500, 400, 100, 30, 0)
                .Says("tareth", "hud:field", "If the battle was lost, heal or train and attack the weakest camp again.", "field:camp").T("T15"),
            S("t16_loot", 2, "Home with the spoils", "The column comes home with what the Ash Standard left behind. The report lists every sack.", "Read the battle report",
                (c, p) => Math.Max(p.Counter("reports_read"), M(p, "t16_loot")), 1, 150, 300, 250, 50, 10, 0)
                .Says("tareth", "hud:reports", "KINGDOM, then REPORTS: open the battle.").T("T16"),

            // ---------------------------------------------------------------- chapter 3: Those Who Remain
            S("c3_mine", 3, "Ore from the hills", "Blades and spear points need ore. Sink a shaft.", "Build an Iron Mine",
                (c, p) => B(c, BuildingId.IronMine), 1, 100, 300, 250, 100, 0, 0)
                .Says("maerith", "hud:build", "BUILD an Iron Mine."),
            S("c3_academy", 3, "A council of scholars", "Old imperial books came with the carts. Give the scholars a roof.", "Build an Academy",
                (c, p) => B(c, BuildingId.Academy), 1, 250, 500, 400, 200, 0, 0)
                .Says("maerith", "hud:build", "BUILD an Academy."),
            S("c3_keep4", 3, "The great hall", "The hall is roofed again; envoys can be received.", "Royal Castle level 4",
                (c, p) => Keep(c), 4, 500, 1700, 1400, 300, 50, 0, ("speed_build_15m", 1))
                .Says("maerith", "building:RoyalCastle", "Tap the keep and UPGRADE.", "focus:RoyalCastle"),
            S("t17_hospital", 3, "Beds for the wounded", "\"Six in ten who fall can be saved, if there are beds.\" Build the hospital and heal whoever came home hurt.", "Build a Hospital and heal the wounded",
                (c, p) => B(c, BuildingId.Hospital) >= 1 && Hospital.WoundedCount(p) == 0 ? 1 : 0, 1, 300, 700, 600, 200, 0, 0)
                .Says("tareth", "hud:build", "BUILD a Hospital; then KINGDOM, HOSPITAL, HEAL. With no wounded it is done at once.").T("T17"),
            S("c3_houses", 3, "Room for those who remain", "More families walk in from the road every day. Mend the second cottage.", "Have 2 repaired Houses",
                (c, p) => N(c, BuildingId.House), 2, 100, 200, 100, 0, 10, 0)
                .Says("maerith", "building:House", "Tap the second cottage and REPAIR.", "focus:House").Water(150),
            S("t18_gather", 3, "Wood from the wilds", "\"The forests past the river belong to whoever cuts them.\"", "Gather 100 resources on the state map",
                (c, p) => p.Counter("gathered"), 100, 200, 350, 300, 100, 20, 0)
                .Says("ilyen", "hud:map", "STATE, tap a forest and GATHER; the column comes home with the wood.", "map:home").T("T18"),
            S("t19_research", 3, "The first study", "Put the books to use: better ploughs before better swords.", "Finish one economy study at the Academy",
                (c, p) => p.Counter("research_done"), 1, 250, 600, 500, 200, 40, 0, ("speed_any_15m", 1))
                .Says("maerith", "hud:research", "KINGDOM, then RESEARCH: start Agriculture.").T("T19"),
            S("t20_alliance", 3, "No keep stands alone", "Lords of the frontier ride under shared banners. Look at who is out there; joining can wait.", "Open the alliance menu",
                (c, p) => Math.Max(M(p, "t20_alliance"), p.Counter("alliance_joined")), 1, 200, 350, 300, 0, 50, 0)
                .Says("ilyen", "hud:alliance", "Press ALLIANCE. Join one, or close it and decide later.").Looks().T("T20"),

            // ---------------------------------------------------------------- chapter 4: The Missing Seal
            S("c4_watch", 4, "Eyes on the road", "\"A royal rider left the capital the night it fell. He never arrived. Someone took his dispatch.\" Build a watchtower.", "Build a Watchtower",
                (c, p) => B(c, BuildingId.Watchtower), 1, 200, 400, 400, 100, 20, 0)
                .Says("ilyen", "hud:build", "BUILD a Watchtower.").Line("A royal rider left Avarren the night it fell and never reached us. From a tower I can read the whole road, my lord."),
            S("c4_chat", 4, "Ask the realm", "Other lords may have seen the rider. Ask in the kingdom chat.", "Send a message in Kingdom chat",
                (c, p) => p.Counter("chat_sent"), 1, 200, 350, 300, 0, 30, 0)
                .Says("ilyen", "hud:chat", "Press CHAT and greet the lords of your state.").Line("Someone in this state saw that rider. Lords talk, if you talk to them first."),
            S("c4_battles", 4, "The rider's trail", "The trail leads through two Ash Standard camps.", "Win 3 battles",
                (c, p) => p.Counter("battles_won"), 3, 300, 600, 500, 200, 30, 0)
                .Says("tareth", "hud:field", "FIELD: attack the camps in order.").Line("Ilyen found hoofprints leading into two Ash Standard camps. My spears are ready when you are."),
            S("c4_keep5", 4, "The seal recovered", "In the last camp's strongbox: the royal seal, and a letter in a hand you know.", "Royal Castle level 5",
                (c, p) => Keep(c), 5, 600, 2150, 1800, 400, 60, 0, ("speed_build_15m", 1))
                .Says("maerith", "building:RoyalCastle", "Tap the keep and read what level 5 needs.", "focus:RoyalCastle").Line("The rider's strongbox held the royal seal. A keep that guards a seal had better stand taller than this one."),

            // ---------------------------------------------------------------- chapter 5: A Debt of Steel
            S("c5_smith", 5, "A debt of steel", "\"Their blades were imperial issue. Someone armed them.\" Build a forge of your own.", "Build a Blacksmith",
                (c, p) => B(c, BuildingId.Blacksmith), 1, 400, 800, 700, 300, 30, 0)
                .Says("tareth", "hud:build", "BUILD a Blacksmith.").Line("Those blades were imperial issue, my lord. Somebody armed the Ash Standard. We forge our own."),
            S("c5_archers", 5, "Bows on the wall", "Spears hold a gate; bows hold a wall.", "Build an Archery Range",
                (c, p) => B(c, BuildingId.ArcheryRange), 1, 300, 600, 500, 200, 20, 0)
                .Says("tareth", "hud:build", "BUILD an Archery Range.").Line("Spears hold a gate. Bows hold a wall. We will need both before the year is out."),
            S("c5_horse", 5, "Riders for the road", "Ilyen's scouts need horses, and so will your heavy cavalry.", "Build Cavalry Stables",
                (c, p) => B(c, BuildingId.CavalryStables), 1, 300, 600, 500, 200, 20, 0)
                .Says("ilyen", "hud:build", "BUILD the Cavalry Stables.").Line("My scouts walk while the Ash Standard rides. Give me stables and I will give you the roads."),
            S("c5_research", 5, "Lessons in war", "The scholars turn from ploughs to tactics.", "Finish 3 studies in total",
                (c, p) => p.Counter("research_done"), 3, 400, 800, 700, 300, 40, 0, ("speed_any_15m", 2))
                .Says("maerith", "hud:research", "KINGDOM, RESEARCH.").Line("The scholars have turned from ploughs to tactics. Let them study; books cost less than graves."),

            // ---------------------------------------------------------------- chapter 6: The Neighbor's Banner
            S("c6_alliance", 6, "The neighbor's banner", "A banner on the next hill: a lord who also lost a city. Allies share help and watch each other's walls.", "Join or found an alliance",
                (c, p) => p.Counter("alliance_joined"), 1, 300, 600, 500, 0, 50, 0)
                .Says("ilyen", "hud:alliance", "ALLIANCE: join one or found your own. It is your choice.").Line("There is a banner on the next hill, a lord who lost a city too. We could stand together."),
            S("c6_keep6", 6, "The ruin rebuilt", "Banners fly over the frontier again.", "Royal Castle level 6",
                (c, p) => Keep(c), 6, 900, 3350, 2800, 400, 100, 1, ("speed_any_3h", 1))
                .Says("maerith", "building:RoyalCastle", "Tap the keep and UPGRADE.", "focus:RoyalCastle").Line("Banners fly over the frontier again. The keep should rise to meet them."),
            S("c6_embassy", 6, "An envoy's house", "Allies send soldiers; an embassy gives them a roof.", "Build an Embassy",
                (c, p) => B(c, BuildingId.Embassy), 1, 500, 1000, 900, 300, 40, 0)
                .Says("maerith", "hud:build", "BUILD an Embassy.").Line("Allies who send soldiers need a roof for them. An embassy says we keep our word."),

            // ---------------------------------------------------------------- chapter 7: Winter Stores
            S("c7_tower", 7, "Water for the winter", "The river freezes at the edges. A water tower will not.", "Build a Water Tower",
                (c, p) => B(c, BuildingId.WaterTower), 1, 600, 1200, 1000, 300, 40, 0)
                .Says("maerith", "hud:build", "BUILD a Water Tower.").Line("The river freezes at the edges in winter. A water tower will not, my lord.").Water(1500),
            S("c7_stores", 7, "Winter stores", "Fill the granaries before the snow; storage protects what you cannot spend.", "Warehouse level 5",
                (c, p) => B(c, BuildingId.Warehouse), 5, 800, 1500, 1300, 400, 50, 0, ("speed_build_60m", 1))
                .Says("maerith", "building:Warehouse", "Tap the Warehouse and UPGRADE.", "focus:Warehouse").Line("Fill the granaries before the snow. What the warehouse guards, no raider can carry off."),
            S("c7_event", 7, "The winter fair", "Every day the realm holds a contest. Win a tier for the stores.", "Claim a daily event reward",
                (c, p) => p.Counter("event_claims"), 1, 500, 1000, 900, 200, 50, 0)
                .Says("maerith", "hud:events", "Open the day's contest and claim a tier.").Line("The realm holds a winter fair. Our people need the cheer as much as the prize."),
            S("c7_keep7", 7, "Through the snow", "The keep's new towers watch over a fed and watered town.", "Royal Castle level 7",
                (c, p) => Keep(c), 7, 1200, 4000, 3500, 800, 100, 1, ("speed_build_60m", 1))
                .Says("maerith", "building:RoyalCastle", "Tap the keep and UPGRADE.", "focus:RoyalCastle").Line("We came through the snow fed and watered. Let the keep show it."),

            // ---------------------------------------------------------------- chapter 8: The False Regent
            S("c8_battles", 8, "The false regent", "The letter's hand is the regent's own. He opened the gate, and he pays the Ash Standard. Prove it in the field.", "Win 10 battles",
                (c, p) => p.Counter("battles_won"), 10, 1000, 2000, 1800, 600, 80, 0)
                .Says("tareth", "hud:field", "FIELD: keep beating the camps.").Line("The letter is in the regent's hand. He opened Avarren's gate and he pays the Ash Standard. We prove it in the field."),
            S("c8_heal", 8, "Mend the column", "Every veteran saved is a recruit you do not need to train.", "Heal wounded soldiers at the Hospital",
                (c, p) => p.Counter("healed"), 1, 500, 1000, 900, 300, 40, 0)
                .Says("tareth", "hud:hospital", "KINGDOM, HOSPITAL, HEAL.").Line("Every veteran we save is a recruit we never have to train. Get the wounded to the hospital."),
            S("c8_keep8", 8, "Witnesses", "Lords will only believe a strong keep.", "Royal Castle level 8",
                (c, p) => Keep(c), 8, 1500, 5000, 4500, 1000, 120, 1, ("speed_build_60m", 2))
                .Says("maerith", "building:RoyalCastle", "Tap the keep and UPGRADE.", "focus:RoyalCastle").Line("Lords only believe a strong keep. Make ours one they cannot ignore."),

            // ---------------------------------------------------------------- chapter 9: Beyond the Frontier
            S("c9_gather", 9, "Beyond the frontier", "\"The province is bigger than the road. Its fields and veins are there for whoever holds them.\"", "Gather 5,000 resources in total",
                (c, p) => p.Counter("gathered"), 5000, 1200, 2500, 2200, 800, 80, 0)
                .Says("ilyen", "hud:map", "STATE: keep columns on the resource sites.", "map:home").Line("The province is bigger than the road. Its fields and veins belong to whoever holds them."),
            S("c9_train", 9, "A provincial army", "The regent's riders are many. So must yours be.", "Train 500 soldiers in total",
                (c, p) => p.Counter("trained"), 500, 1500, 3000, 2500, 1000, 80, 0, ("speed_train_60m", 2))
                .Says("tareth", "hud:train", "Train in the Barracks, Range and Stables.").Line("The regent's riders are many. Ours must be more."),
            S("c9_keep9", 9, "A banner over the province", "Your keep is the strongest on the frontier.", "Royal Castle level 9",
                (c, p) => Keep(c), 9, 2000, 6000, 5500, 1500, 150, 1, ("speed_build_60m", 2))
                .Says("maerith", "building:RoyalCastle", "Tap the keep and UPGRADE.", "focus:RoyalCastle").Line("Ours is already the strongest keep on the frontier. One more level and nobody will doubt it."),

            // ---------------------------------------------------------------- chapter 10: A Crown of Our Own
            S("c10_battles", 10, "The regent's stronghold", "The last camp is the regent's own guard.", "Win 25 battles",
                (c, p) => p.Counter("battles_won"), 25, 2000, 4000, 3500, 1200, 150, 0)
                .Says("tareth", "hud:field", "FIELD: the strongest camps fall last.").Line("The last camp is the regent's own guard. When it falls, so does his lie."),
            S("c10_keep10", 10, "A crown of our own", "\"Avarren had a king who trusted the wrong man. It can have a better one.\" The banner rises over a crown you built.", "Royal Castle level 10",
                (c, p) => Keep(c), 10, 3000, 8000, 7000, 2000, 300, 2, ("speed_any_3h", 2))
                .Says("maerith", "building:RoyalCastle", "Tap the keep and UPGRADE.", "focus:RoyalCastle").Line("Avarren had a king who trusted the wrong man. It can have a better one, my lord.")
        };

        private static CampaignStep S(string id, int chapter, string title, string story, string goal, Func<CityState, Progress, int> value, int target,
            int food, int lumber, int stone, int ore, int gold, int tickets, params (string id, int n)[] items)
        {
            var step = new CampaignStep
            {
                Id = id, Chapter = chapter, Title = title, Story = story, Goal = goal, Value = value, Target = target, Tickets = tickets,
                // M10b: every step also pays water, about as much as its food plus a share of its lumber
                Reward = ResourceBag.Of((ResourceId.Food, food), (ResourceId.Lumber, lumber), (ResourceId.Stone, stone), (ResourceId.Ore, ore), (ResourceId.Gold, gold),
                    (ResourceId.Water, (int)Math.Round((food + lumber * 0.4) * 0.6 / 10.0) * 10))
            };
            foreach (var i in items) step.Items.Add(new LevelEntry { id = i.id, level = i.n });
            return step;
        }

        /// <summary>M11: revision 2 is the Last Banner chain. Revision 1 was the M10b chain (31 steps, c1_oath..s_keep6).</summary>
        public const int Revision = 2;
        /// <summary>M10b: rev 1 inserted s_well and s_house at index 2 of the rev-0 chain (see Progress.Normalise).</summary>
        public const int InsertedAt = 2;
        public const int InsertedCount = 2;
        /// <summary>The rev-1 chain's ids, kept so an old save can be read (and the migration rolled back).</summary>
        public static readonly string[] LegacyIds =
        {
            "c1_oath", "s_farm", "s_well", "s_house", "s_speed", "s_login", "s_mill", "s_quarry", "s_barracks", "s_train5", "s_keep2",
            "s_mine", "s_farm3", "s_gather", "s_hero", "s_battle", "s_shop", "s_keep3", "s_academy", "s_research", "s_alliance",
            "s_train25", "s_warehouse", "s_keep4", "s_chat", "s_hospital", "s_gather2", "s_event", "s_keep5", "s_barracks3", "s_keep6"
        };
        /// <summary>Counters the rev-1 to rev-2 migration writes: the old index + 1, and a flag for the city check.</summary>
        public const string LegacyCounter = "campaign_legacy_step", ReconcileCounter = "campaign_reconcile";

        public static int IndexOf(string id) { for (int i = 0; i < Steps.Count; i++) if (Steps[i].Id == id) return i; return -1; }
        public static CampaignStep Find(string id) { int i = IndexOf(id); return i < 0 ? null : Steps[i]; }
        public static string ChapterName(int chapter) => chapter >= 1 && chapter < Chapters.Length ? Chapters[chapter] : "";

        public static CampaignStep Current(Progress p) => p.campaignStep < Steps.Count ? Steps[p.campaignStep] : null;

        /// <summary>
        /// After the rev-2 migration (flagged by Progress.Normalise), walks an old lord past the steps the city already
        /// shows done, WITHOUT paying them (their old chain paid for that work): finished halls and counters, the
        /// starter repairs a pre-M11 city never had, and look-here steps the lord is clearly past. Runs once.
        /// </summary>
        public static bool Reconcile(Progress p, CityState city)
        {
            if (p.Counter(ReconcileCounter) <= 0 || city == null) return false;
            while (p.campaignStep < Steps.Count)
            {
                var s = Steps[p.campaignStep];
                bool skip = s.Done(city, p);
                // a pre-M11 city has no damaged farm or cottage to repair
                if (!skip && (s.Id == "t01_farm" || s.Id == "t05_house" || s.Id == "c3_houses") && !HasDamaged(city, s.Id == "t01_farm" ? BuildingId.Farm : BuildingId.House)) skip = true;
                if (!skip && s.Mark && NextHardDone(p, city, p.campaignStep)) skip = true;
                if (!skip) break;
                p.Bump(s.RewardTx, 1); // already counted: never paid twice
                p.campaignStep += 1;
            }
            p.Bump(ReconcileCounter, -p.Counter(ReconcileCounter));
            return true;
        }

        private static bool HasDamaged(CityState city, BuildingId kind)
        {
            foreach (var b in city.Buildings) if (b.Kind == kind && CityEngine.IsDamaged(b)) return true;
            return false;
        }

        private static bool NextHardDone(Progress p, CityState city, int from)
        {
            for (int i = from + 1; i < Steps.Count; i++)
                if (!Steps[i].Mark) return Steps[i].Done(city, p);
            return false;
        }

        /// <summary>Rolls a migrated record back to the rev-1 chain (the down half of the migration; run before an old build reads it).</summary>
        public static void Downgrade(Progress p)
        {
            int legacy = p.Counter(LegacyCounter);
            if (p.campaignRev < 2 || legacy <= 0) return;
            p.campaignStep = legacy - 1;
            p.campaignRev = 1;
            p.counters.RemoveAll(c => c.id == LegacyCounter || c.id == ReconcileCounter || c.id.StartsWith("story:") || c.id.StartsWith("mark:"));
        }

        /// <summary>M11 tutorial: the client tells the server the lord has looked at what a look-here step points to.
        /// Only the current step, only a Mark step; anything else is refused.</summary>
        public static ProgressResult MarkSeen(Progress p, string stepId)
        {
            var step = Current(p);
            if (step == null || step.Id != stepId) return ProgressResult.Fail("not_current", "That is not the current story step.");
            if (!step.Mark) return ProgressResult.Fail("bad_request", "That step is done in the city, not by looking.");
            if (p.Counter("mark:" + stepId) <= 0) p.Bump("mark:" + stepId, 1);
            return ProgressResult.Done();
        }

        public static ProgressResult Claim(Progress p, CityState city)
        {
            Reconcile(p, city);
            var step = Current(p);
            if (step == null) return ProgressResult.Fail("complete", "The Last Banner is complete.");
            if (p.Counter(step.RewardTx) > 0) { p.campaignStep += 1; return ProgressResult.Fail("claimed", "That reward was already paid."); }
            if (!step.Done(city, p)) return ProgressResult.Fail("not_done", step.Goal + " first.");
            p.Bump(step.RewardTx, 1);
            p.campaignStep += 1;
            p.tickets += step.Tickets;
            foreach (var i in step.Items) Items.Add(p, i.id, i.level);
            var r = ProgressResult.Done();
            r.Granted = step.Reward;
            r.TicketsGranted = step.Tickets;
            foreach (var i in step.Items) r.ItemsGranted.Add(new LevelEntry { id = i.id, level = i.level });
            return r;
        }
    }

    // ================================================================ reports inbox

    public static class ReportInbox
    {
        public const int Keep = 50;

        public static ReportEntry Add(Progress p, string kind, string title, string winner, string summary, string payload, DateTimeOffset now)
        {
            p.Normalise();
            var e = new ReportEntry { id = Guid.NewGuid().ToString(), at = now.ToUnixTimeSeconds(), kind = kind, title = title, winner = winner, summary = summary, payload = payload, read = false };
            p.reports.Insert(0, e);
            if (p.reports.Count > Keep) p.reports.RemoveRange(Keep, p.reports.Count - Keep);
            return e;
        }

        public static int Unread(Progress p)
        {
            int n = 0;
            foreach (var r in p.reports) if (!r.read) n++;
            return n;
        }

        public static bool MarkRead(Progress p, string id)
        {
            foreach (var r in p.reports) if (r.id == id || id == "all") { r.read = true; if (id != "all") return true; }
            return id == "all";
        }
    }

    // ================================================================ reinforcements

    /// <summary>
    /// Allied soldiers stationed in a castle. The keep houses keepLevel × 20 (at least 15), raised by Garrison Halls research.
    /// They defend the castle with its own troops and go home when recalled.
    /// </summary>
    public static class Garrison
    {
        public static int Cap(int keepLevel, Progress p)
        {
            float pct = Research.Percent(p, "reinforcement_cap");
            return (int)Math.Round(Reinforcements.Cap(keepLevel) * (1f + pct / 100f));
        }

        public static int Count(Progress p)
        {
            int n = 0;
            foreach (var g in p.garrison) n += g.count;
            return n;
        }

        public static ProgressResult Accept(Progress host, int hostKeepLevel, string fromId, string fromName, IEnumerable<UnitCount> troops, DateTimeOffset now)
        {
            host.Normalise();
            int incoming = 0;
            foreach (var t in troops) incoming += Math.Max(0, t.count);
            if (incoming <= 0) return ProgressResult.Fail("bad_request", "Send at least one soldier.");
            int room = Cap(hostKeepLevel, host) - Count(host);
            if (incoming > room) return ProgressResult.Fail("garrison_full", "That keep can house " + Math.Max(0, room) + " more allied soldiers.");
            foreach (var t in troops)
            {
                if (t.count <= 0) continue;
                bool merged = false;
                foreach (var g in host.garrison)
                    if (g.fromId == fromId && g.unitId == t.unitId && g.tier == t.tier) { g.count += t.count; merged = true; }
                if (!merged) host.garrison.Add(new GarrisonEntry { fromId = fromId, fromName = fromName, unitId = t.unitId, tier = t.tier, count = t.count, arrivedAt = now.ToUnixTimeSeconds() });
            }
            return ProgressResult.Done();
        }

        public static List<UnitCount> Recall(Progress host, string fromId)
        {
            var back = new List<UnitCount>();
            for (int i = host.garrison.Count - 1; i >= 0; i--)
            {
                var g = host.garrison[i];
                if (g.fromId != fromId) continue;
                back.Add(new UnitCount { unitId = g.unitId, tier = g.tier, count = g.count });
                host.garrison.RemoveAt(i);
            }
            return back;
        }
    }
}
