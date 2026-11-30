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
            if (campaignRev < Campaign.Revision)
            {
                if (campaignStep >= Campaign.InsertedAt) campaignStep += Campaign.InsertedCount;
                campaignRev = Campaign.Revision;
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
                var hero = Generate(outcome.Rarity, seed + 7919 * (p.pullsTotal + i + 1), p, now);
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

        private static HeroCard Generate(HeroRarity rarity, int seed, Progress p, DateTimeOffset now)
        {
            var roles = new[] { HeroRole.Striker, HeroRole.Warden, HeroRole.Marshal, HeroRole.Breaker, HeroRole.Mender, HeroRole.Tracker, HeroRole.Castellan };
            var role = roles[(int)(Rng.Unit(seed, 1) * roles.Length) % roles.Length];
            string name = Given[(int)(Rng.Unit(seed, 2) * Given.Length) % Given.Length] + " " + Houses[(int)(Rng.Unit(seed, 3) * Houses.Length) % Houses.Length];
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
        /// <summary>The keep level this step belongs to (the tracker groups by it).</summary>
        public int Band;
        public bool Done(CityState c, Progress p) => Value(c, p) >= Target;
        /// <summary>Adds water to the reward (M10b).</summary>
        public CampaignStep Water(int n) { Reward = Reward.Set(ResourceId.Water, n); return this; }
    }

    /// <summary>
    /// The starter quest chain (t74u), "Thrones of the Eternal War" chapter one: the empire has collapsed and the lord
    /// rebuilds a ruined keep. Short guided steps from keep 0 to keep 5 that teach every core system (build, upgrade,
    /// speed-ups, daily reward, train, gather, heroes, battle, shop, research, alliance, chat, hospital, the daily event)
    /// and pay resources, speed-up items and gold. Following them takes a new lord to keep 6, and the last reward pays
    /// for most of keep 7. Steps unlock in order and are checked against the real city and counters.
    /// </summary>
    public static class Campaign
    {
        public const string ChapterTitle = "Chapter I: Ashes of the Empire";
        public const string Intro =
            "The Eternal Empire is gone. Its emperor fell at the Ember Gate, his legions broke into warbands, and the roads " +
            "belong to bandits. You hold one thing: a burned keep in the Ember March and the people who stayed. " +
            "Rebuild the ruin, raise a company, and make the March a kingdom again.";

        private static int Keep(CityState c) => CityEngine.CastleLevel(c);
        private static int B(CityState c, BuildingId k) { int best = 0; foreach (var b in c.Buildings) if (b.Kind == k && b.Level > best) best = b.Level; return best; }

        public static readonly IReadOnlyList<CampaignStep> Steps = new List<CampaignStep>
        {
            // the id stays c1_oath so saved progress keeps its index
            S("c1_oath", 0, "The oath at the ruin", "The survivors kneel at the broken gate. Clear the rubble and make the keep stand again.", "Repair the keep (Royal Castle level 1)",
                (c, p) => Keep(c), 1, 120, 200, 120, 0, 0, 0, ("speed_build_5m", 1)),
            S("s_farm", 1, "Bread for the March", "Hungry people do not stay. Plough the old fields.", "Build a Farm",
                (c, p) => B(c, BuildingId.Farm), 1, 100, 300, 200, 0, 10, 0, ("speed_build_5m", 1)),
            S("s_well", 1, "Sweet water", "The old cistern is cracked and the river is a long walk. Dig a well by the keep; people and soldiers drink every hour.", "Build a Well",
                (c, p) => B(c, BuildingId.Well), 1, 60, 150, 120, 0, 10, 0, ("speed_build_5m", 1)).Water(200),
            S("s_house", 1, "A roof for every family", "Families sleep in the ruins. Raise a house; every house shelters more citizens, and every citizen eats and drinks.", "Build a House",
                (c, p) => B(c, BuildingId.House), 1, 80, 150, 80, 0, 0, 0).Water(120),
            S("s_speed", 1, "Hurry the masons", "A purse of coin buys extra hands. Open ITEMS and spend a speed-up on a timer.", "Use a speed-up item",
                (c, p) => p.Counter("items_used"), 1, 100, 200, 150, 0, 10, 0, ("speed_build_5m", 1)),
            S("s_login", 1, "Hold court", "Lords who hold court every day are remembered. Claim today's reward in the SHOP.", "Claim the daily login reward",
                (c, p) => p.Counter("login_claims"), 1, 100, 100, 100, 50, 0, 0),
            S("s_mill", 1, "Timber from the river", "The old mill wheel still turns. Put sawyers to work.", "Build a Lumber Mill",
                (c, p) => B(c, BuildingId.LumberMill), 1, 150, 300, 250, 0, 10, 0),
            S("s_quarry", 1, "Stone for the walls", "Pale stone lies under the moss. Open the quarry.", "Build a Stone Quarry",
                (c, p) => B(c, BuildingId.StoneQuarry), 1, 150, 300, 250, 0, 0, 0),
            S("s_barracks", 1, "Steel for the realm", "A drill yard turns farmhands into soldiers.", "Build a Barracks",
                (c, p) => B(c, BuildingId.Barracks), 1, 200, 200, 150, 100, 10, 0, ("speed_train_5m", 2)),
            S("s_train5", 1, "The first muster", "Train the first company of the new kingdom.", "Train 5 soldiers",
                (c, p) => p.Counter("trained"), 5, 100, 350, 300, 0, 20, 0, ("speed_train_5m", 2)),
            S("s_keep2", 1, "Raise the keep", "Masons clear the rubble from the great hall.", "Royal Castle level 2",
                (c, p) => Keep(c), 2, 200, 600, 500, 100, 30, 0, ("speed_build_15m", 1)),
            S("s_mine", 2, "Ore from the hills", "Blades and spear points need ore. Sink a shaft.", "Build an Iron Mine",
                (c, p) => B(c, BuildingId.IronMine), 1, 100, 300, 250, 100, 0, 0),
            S("s_farm3", 2, "Full granaries", "More mouths, more fields. No hall may stand above the castle, so level 2 is the most a keep-2 farm can reach.", "Farm level 2",
                (c, p) => B(c, BuildingId.Farm), 2, 200, 700, 600, 0, 20, 0, ("speed_build_5m", 2)),
            S("s_gather", 2, "Riches of the March", "Abandoned fields and veins lie on the state map. Send soldiers to gather.", "Gather 100 resources on the state map",
                (c, p) => p.Counter("gathered"), 100, 200, 350, 300, 100, 20, 0),
            S("s_hero", 2, "A commander", "Every company needs a captain. Spend your ticket in the Hero Hall.", "Summon a hero",
                (c, p) => p.pullsTotal, 1, 100, 250, 200, 0, 30, 0, ("speed_train_15m", 1)),
            S("s_battle", 2, "Clear the road", "Bandits hold the old toll. Drive them out from the FIELD.", "Win a battle",
                (c, p) => p.Counter("battles_won"), 1, 250, 500, 400, 100, 30, 0),
            S("s_shop", 2, "The merchant's tent", "A merchant sells crates and speed-ups for gold coins.", "Buy anything in the Shop",
                (c, p) => p.Counter("shop_bought"), 1, 200, 350, 300, 0, 0, 0),
            S("s_keep3", 2, "Walls of stone", "The keep rises above the river.", "Royal Castle level 3",
                (c, p) => Keep(c), 3, 350, 1200, 1000, 200, 40, 0, ("speed_build_15m", 1)),
            S("s_academy", 3, "A council of scholars", "Old imperial books survive. Give the scholars a roof.", "Build an Academy",
                (c, p) => B(c, BuildingId.Academy), 1, 250, 500, 400, 200, 0, 0),
            S("s_research", 3, "The first study", "Put the books to use.", "Finish one study at the Academy",
                (c, p) => p.Counter("research_done"), 1, 250, 600, 500, 200, 40, 0, ("speed_any_15m", 1)),
            S("s_alliance", 3, "No keep stands alone", "Lords of the March ride under shared banners.", "Join or found an alliance",
                (c, p) => p.Counter("alliance_joined"), 1, 200, 350, 300, 0, 50, 0),
            S("s_train25", 3, "A real company", "Twenty more spears for the walls.", "Train 25 soldiers in total",
                (c, p) => p.Counter("trained"), 25, 300, 600, 500, 200, 30, 0, ("speed_train_15m", 2)),
            S("s_warehouse", 3, "A safe store", "Raiders take what is not locked away.", "Build a Warehouse",
                (c, p) => B(c, BuildingId.Warehouse), 1, 200, 850, 700, 0, 0, 0),
            S("s_keep4", 3, "The great hall", "The hall is roofed again; envoys can be received.", "Royal Castle level 4",
                (c, p) => Keep(c), 4, 500, 1700, 1400, 300, 50, 0, ("speed_build_15m", 1)),
            S("s_chat", 4, "Speak to the realm", "Chat opens at keep 4. Greet the lords of your state.", "Send a message in Kingdom chat",
                (c, p) => p.Counter("chat_sent"), 1, 200, 350, 300, 0, 30, 0),
            S("s_hospital", 4, "Beds for the wounded", "Six in ten fallen can be saved with beds and surgeons.", "Build a Hospital",
                (c, p) => B(c, BuildingId.Hospital), 1, 300, 700, 600, 200, 0, 0),
            S("s_gather2", 4, "Caravans home", "Keep the gatherers on the roads.", "Gather 1,000 resources in total",
                (c, p) => p.Counter("gathered"), 1000, 350, 700, 600, 300, 40, 0),
            S("s_event", 4, "The day's contest", "Every day has its contest: building, mustering or harvesting. Win a tier.", "Claim a daily event reward",
                (c, p) => p.Counter("event_claims"), 1, 300, 600, 500, 0, 30, 0),
            S("s_keep5", 4, "Banners on the towers", "The March sees your banners from the river.", "Royal Castle level 5",
                (c, p) => Keep(c), 5, 600, 2150, 1800, 400, 60, 0, ("speed_build_15m", 1)),
            S("s_barracks3", 5, "Drill masters", "Better yards, faster drills.", "Barracks level 3",
                (c, p) => B(c, BuildingId.Barracks), 3, 500, 1450, 1200, 300, 40, 0, ("speed_train_60m", 1)),
            S("s_keep6", 5, "The ruin rebuilt", "Banners fly over the Ember March again. Keep 7 is within reach.", "Royal Castle level 6",
                (c, p) => Keep(c), 6, 900, 3350, 2800, 400, 100, 1, ("speed_any_3h", 1))
        };

        private static CampaignStep S(string id, int band, string title, string story, string goal, Func<CityState, Progress, int> value, int target,
            int food, int lumber, int stone, int ore, int gold, int tickets, params (string id, int n)[] items)
        {
            var step = new CampaignStep
            {
                Id = id, Band = band, Title = title, Story = story, Goal = goal, Value = value, Target = target, Tickets = tickets,
                // M10b: every step also pays water, about as much as its food plus a share of its lumber
                Reward = ResourceBag.Of((ResourceId.Food, food), (ResourceId.Lumber, lumber), (ResourceId.Stone, stone), (ResourceId.Ore, ore), (ResourceId.Gold, gold),
                    (ResourceId.Water, (int)Math.Round((food + lumber * 0.4) * 0.6 / 10.0) * 10))
            };
            foreach (var i in items) step.Items.Add(new LevelEntry { id = i.id, level = i.n });
            return step;
        }

        /// <summary>M10b: rev 1 inserted s_well and s_house at index 2 (see Progress.Normalise).</summary>
        public const int Revision = 1;
        public const int InsertedAt = 2;
        public const int InsertedCount = 2;

        public static CampaignStep Current(Progress p) => p.campaignStep < Steps.Count ? Steps[p.campaignStep] : null;

        public static ProgressResult Claim(Progress p, CityState city)
        {
            var step = Current(p);
            if (step == null) return ProgressResult.Fail("complete", "Chapter I is complete.");
            if (!step.Done(city, p)) return ProgressResult.Fail("not_done", step.Goal + " first.");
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
