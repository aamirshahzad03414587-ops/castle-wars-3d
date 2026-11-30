using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CastleWars.Simulation
{
    public enum HeroRole
    {
        Striker = 0,
        Warden = 1,
        Marshal = 2,
        Breaker = 3,
        Mender = 4,
        Tracker = 5,
        Castellan = 7
    }

    public enum AbilityType
    {
        Strike = 0,
        Rally = 1,
        Shield = 2,
        Sunder = 3,
        Heal = 4
    }

    public sealed class AbilityStats
    {
        public string Name { get; set; }
        public AbilityType Type { get; set; }
        public string Description { get; set; }
        public int Damage { get; set; }
        public int CooldownSec { get; set; }
        public int DurationSec { get; set; }
        public int Bonus { get; set; }
    }

    public sealed class AbilitySignature
    {
        public string Name { get; set; }
        public AbilityType Type { get; set; }
        public int Damage { get; set; }
        public int CooldownSec { get; set; }
    }

    public sealed class HeroDraft
    {
        public string Name { get; set; }
        public string Title { get; set; }
        public string Story { get; set; }
        public HeroRole? Role { get; set; }
        public double? Attack { get; set; }
        public double? Defense { get; set; }
        public double? Health { get; set; }
        public double? ArmyBoost { get; set; }
        public string AbilityName { get; set; }
        public AbilityType? AbilityType { get; set; }
        public string AbilityDescription { get; set; }
        public double? Damage { get; set; }
        public double? CooldownSec { get; set; }
        public double? DurationSec { get; set; }
        public double? Bonus { get; set; }
    }

    public sealed class BalancedHero
    {
        public string Name { get; set; }
        public string Title { get; set; }
        public string Story { get; set; }
        public HeroRole Role { get; set; }
        public HeroRarity Rarity { get; set; }
        public int Attack { get; set; }
        public int Defense { get; set; }
        public int Health { get; set; }
        public int ArmyBoost { get; set; }
        public AbilityStats Ability { get; set; }
        public int Power { get; set; }
        public List<string> Adjustments { get; set; }
    }

    /// <summary>
    /// Power weights copied from the live game's shared/src/power.ts.
    /// Hero level and star scaling are not implemented. The budget is the level-1, one-star budget.
    /// </summary>
    public static class HeroPowerMath
    {
        public static double AbilityPower(AbilityStats ability)
        {
            double cooldown = Math.Max(4, ability.CooldownSec);
            double dps = ability.Damage / cooldown;
            double uptime = Math.Min(1d, Math.Max(0d, ability.DurationSec) / cooldown);
            double power = dps * 4.5d;
            if (ability.Type == AbilityType.Rally) power += ability.Bonus * uptime * 1.4d;
            if (ability.Type == AbilityType.Shield) power += ability.Bonus * uptime * 1.1d;
            if (ability.Type == AbilityType.Heal) power += dps * 2.2d;
            if (ability.Type == AbilityType.Sunder) power += dps * 1.2d;
            if (ability.Type == AbilityType.Strike) power += dps * 0.6d;
            return power;
        }

        public static double Score(int attack, int defense, int health, int armyBoost, AbilityStats ability)
        {
            return attack * 0.62d + defense * 0.5d + health * 0.085d + armyBoost * 2.4d + AbilityPower(ability);
        }
    }

    public static class HeroBalancer
    {
        public struct Budget
        {
            public int Min;
            public int Max;
        }

        public struct Range
        {
            public int Min;
            public int Max;
        }

        public struct Caps
        {
            public Range Attack;
            public Range Defense;
            public Range Health;
            public Range ArmyBoost;
            public Range Damage;
            public Range CooldownSec;
            public Range DurationSec;
            public Range Bonus;
        }

        public static readonly Dictionary<HeroRarity, Budget> RarityBudget = BuildBudgets();
        public static readonly Dictionary<HeroRarity, Caps> RarityCaps = BuildCaps();

        private static readonly string[] Epithets =
        {
            "of the Second Dawn",
            "the Unburnt",
            "Ash-Sworn",
            "Gatebreaker",
            "the Patient",
            "Embercrowned"
        };

        private static readonly Regex Whitespace = new Regex(@"[^\S\n]+", RegexOptions.Compiled);
        private static readonly Regex BadChars = new Regex(@"[^\p{L}\p{N} '.,!?:\-]", RegexOptions.Compiled);

        public static BalancedHero Balance(HeroDraft draft, IReadOnlyList<AbilitySignature> existing, HeroRarity rarity)
        {
            if (draft == null) draft = new HeroDraft();
            if (existing == null) existing = Array.Empty<AbilitySignature>();
            var notes = new List<string>();
            Caps caps = RarityCaps[rarity];
            HeroRole role = draft.Role ?? HeroRole.Striker;
            AbilityType abilityType = draft.AbilityType ?? RoleAbility(role);
            if (draft.AbilityType.HasValue && draft.AbilityType.Value != abilityType)
            {
                notes.Add("The ability was rewritten into a form the realm allows.");
            }
            // The live balancer rewrites an ability whose type is not in the allowed list.
            // Every AbilityType value is allowed, so a provided type is kept.
            if (draft.AbilityType.HasValue)
            {
                abilityType = draft.AbilityType.Value;
            }
            else if (notes.Count > 0)
            {
                notes.Clear();
            }

            Charter seeded = MakeCharter(role, rarity);
            var next = new Working
            {
                Name = CleanText(draft.Name, 28, "Unnamed"),
                Title = CleanText(draft.Title, 36, "the Sworn"),
                Story = CleanText(draft.Story, 320, "A hero stepped out of the shrine with no story but steel."),
                Role = role,
                Attack = Num(draft.Attack, seeded.Attack),
                Defense = Num(draft.Defense, seeded.Defense),
                Health = Num(draft.Health, seeded.Health),
                ArmyBoost = Num(draft.ArmyBoost, seeded.ArmyBoost),
                AbilityName = CleanText(draft.AbilityName, 32, seeded.AbilityName),
                AbilityType = abilityType,
                AbilityDescription = CleanText(draft.AbilityDescription, 180, seeded.AbilityDescription),
                Damage = Num(draft.Damage, seeded.Damage),
                CooldownSec = Num(draft.CooldownSec, seeded.CooldownSec),
                DurationSec = Num(draft.DurationSec, seeded.DurationSec),
                Bonus = Num(draft.Bonus, seeded.Bonus)
            };

            double before = HeroPowerMath.Score(
                ApplyCaps(next, caps).Attack,
                ApplyCaps(next, caps).Defense,
                ApplyCaps(next, caps).Health,
                ApplyCaps(next, caps).ArmyBoost,
                ApplyCaps(next, caps).ToAbility());

            next = BreakDuplicates(next, existing, notes);
            next = FitBudget(next, rarity);
            next = BreakDuplicates(next, existing, notes);
            next = FitBudget(next, rarity);
            double power = Score(next);
            Budget budget = RarityBudget[rarity];
            if (power > budget.Max || power < budget.Min)
            {
                Charter fallback = MakeCharter(role, rarity);
                next.Attack = fallback.Attack;
                next.Defense = fallback.Defense;
                next.Health = fallback.Health;
                next.ArmyBoost = fallback.ArmyBoost;
                string keptName = next.AbilityName;
                string keptDescription = next.AbilityDescription;
                next.AbilityName = keptName;
                next.AbilityType = fallback.AbilityType;
                next.AbilityDescription = keptDescription;
                next.Damage = fallback.Damage;
                next.CooldownSec = fallback.CooldownSec;
                next.DurationSec = fallback.DurationSec;
                next.Bonus = fallback.Bonus;
                next = FitBudget(next, rarity);
                power = Score(next);
                notes.Add("The numbers were rebuilt on the charter so the hero stays fair.");
            }
            if (Math.Abs(power - before) > 8d)
            {
                notes.Add("Stats were tempered to the power budget for this rarity.");
            }

            var ability = next.ToAbility();
            return new BalancedHero
            {
                Name = next.Name,
                Title = next.Title,
                Story = next.Story,
                Role = next.Role,
                Rarity = rarity,
                Attack = next.Attack,
                Defense = next.Defense,
                Health = next.Health,
                ArmyBoost = next.ArmyBoost,
                Ability = ability,
                Power = (int)Math.Round(power, MidpointRounding.AwayFromZero),
                Adjustments = Distinct(notes)
            };
        }

        public static bool IsNearDuplicate(AbilitySignature a, AbilitySignature b)
        {
            if (a == null || b == null || a.Type != b.Type) return false;
            double names = NameSimilarity(a.Name, b.Name);
            double denom = Math.Max(a.Damage, Math.Max(b.Damage, 1));
            bool damageClose = Math.Abs(a.Damage - b.Damage) / denom <= 0.15d;
            bool cooldownClose = Math.Abs(a.CooldownSec - b.CooldownSec) <= 2;
            if (names >= 0.8d) return true;
            if (names >= 0.6d && damageClose) return true;
            if (damageClose && cooldownClose && names >= 0.34d) return true;
            return false;
        }

        public static AbilitySignature SignatureOf(BalancedHero hero)
        {
            return new AbilitySignature
            {
                Name = hero.Ability.Name,
                Type = hero.Ability.Type,
                Damage = hero.Ability.Damage,
                CooldownSec = hero.Ability.CooldownSec
            };
        }

        public static AbilityType RoleAbility(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Warden: return AbilityType.Shield;
                case HeroRole.Marshal: return AbilityType.Rally;
                case HeroRole.Breaker: return AbilityType.Sunder;
                case HeroRole.Mender: return AbilityType.Heal;
                case HeroRole.Tracker: return AbilityType.Strike;
                case HeroRole.Castellan: return AbilityType.Shield;
                default: return AbilityType.Strike;
            }
        }

        private static Working BreakDuplicates(Working draft, IReadOnlyList<AbilitySignature> existing, List<string> notes)
        {
            Working next = draft;
            string root = draft.AbilityName ?? "";
            foreach (var e in Epithets)
                if (root.EndsWith(" " + e, StringComparison.Ordinal)) root = root.Substring(0, root.Length - e.Length - 1);
            for (int pass = 0; pass < 4; pass++)
            {
                var sig = new AbilitySignature
                {
                    Name = next.AbilityName,
                    Type = next.AbilityType,
                    Damage = next.Damage,
                    CooldownSec = next.CooldownSec
                };
                AbilitySignature clash = null;
                for (int i = 0; i < existing.Count; i++)
                {
                    if (IsNearDuplicate(sig, existing[i]))
                    {
                        clash = existing[i];
                        break;
                    }
                }
                if (clash == null) return next;
                uint hash = Rng.HashString(next.AbilityName + ":" + pass);
                string epithet = Epithets[hash % (uint)Epithets.Length];
                // one epithet at most: a later pass swaps it rather than stacking "II II II"
                string name = next.AbilityName.IndexOf(epithet, StringComparison.Ordinal) >= 0
                    ? root + " " + Epithets[(hash + 1) % (uint)Epithets.Length]
                    : root + " " + epithet;
                next = next.Copy();
                next.AbilityName = name;
                next.Damage = (int)Math.Round(next.Damage * 0.82d, MidpointRounding.AwayFromZero);
                next.CooldownSec = Clamp(next.CooldownSec + 2, 4, 30);
                notes.Add("Too close to " + clash.Name + ". The charter shifted its timing and force.");
            }
            return next;
        }

        private static Working FitBudget(Working draft, HeroRarity rarity)
        {
            Caps caps = RarityCaps[rarity];
            Budget budget = RarityBudget[rarity];
            Working next = ApplyCaps(draft, caps);
            for (int i = 0; i < 18 && Score(next) > budget.Max; i++)
            {
                next = next.Copy();
                next.Attack = Math.Max(caps.Attack.Min, (int)Math.Round(next.Attack * 0.96d, MidpointRounding.AwayFromZero));
                next.Health = Math.Max(caps.Health.Min, (int)Math.Round(next.Health * 0.97d, MidpointRounding.AwayFromZero));
                next.ArmyBoost = Math.Max(caps.ArmyBoost.Min, (int)Math.Round(next.ArmyBoost * 0.96d, MidpointRounding.AwayFromZero));
                int bonusFloor = next.AbilityType == AbilityType.Strike || next.AbilityType == AbilityType.Sunder ? 0 : caps.Bonus.Min;
                next.Damage = Math.Max(caps.Damage.Min, (int)Math.Round(next.Damage * 0.92d, MidpointRounding.AwayFromZero));
                next.Bonus = Math.Max(bonusFloor, (int)Math.Round(next.Bonus * 0.92d, MidpointRounding.AwayFromZero));
                next.CooldownSec = Math.Min(caps.CooldownSec.Max, next.CooldownSec + 1);
                next = ApplyCaps(next, caps);
            }
            for (int i = 0; i < 18 && Score(next) < budget.Min; i++)
            {
                next = next.Copy();
                next.Attack = Math.Min(caps.Attack.Max, next.Attack + 2);
                next.Defense = Math.Min(caps.Defense.Max, next.Defense + 1);
                next.Health = Math.Min(caps.Health.Max, next.Health + 10);
                next.ArmyBoost = Math.Min(caps.ArmyBoost.Max, next.ArmyBoost + 1);
                next.Damage = Math.Min(caps.Damage.Max, next.Damage + 4);
                next = ApplyCaps(next, caps);
            }
            return next;
        }

        private static Working ApplyCaps(Working draft, Caps caps)
        {
            var next = draft.Copy();
            next.Damage = Clamp((int)Math.Round((double)draft.Damage, MidpointRounding.AwayFromZero), caps.Damage.Min, caps.Damage.Max);
            next.CooldownSec = Clamp((int)Math.Round((double)draft.CooldownSec, MidpointRounding.AwayFromZero), caps.CooldownSec.Min, caps.CooldownSec.Max);
            if (draft.AbilityType == AbilityType.Rally || draft.AbilityType == AbilityType.Shield)
            {
                next.DurationSec = Clamp((int)Math.Round((double)draft.DurationSec, MidpointRounding.AwayFromZero), caps.DurationSec.Min, caps.DurationSec.Max);
                next.Bonus = Clamp((int)Math.Round((double)draft.Bonus, MidpointRounding.AwayFromZero), caps.Bonus.Min, caps.Bonus.Max);
            }
            else
            {
                next.DurationSec = Clamp((int)Math.Round((double)draft.DurationSec, MidpointRounding.AwayFromZero), 0, caps.DurationSec.Max);
                if (draft.AbilityType == AbilityType.Strike || draft.AbilityType == AbilityType.Sunder)
                {
                    next.Bonus = 0;
                }
                else
                {
                    next.Bonus = Clamp((int)Math.Round((double)draft.Bonus, MidpointRounding.AwayFromZero), caps.Bonus.Min, caps.Bonus.Max);
                }
            }
            next.Attack = Clamp((int)Math.Round((double)draft.Attack, MidpointRounding.AwayFromZero), caps.Attack.Min, caps.Attack.Max);
            next.Defense = Clamp((int)Math.Round((double)draft.Defense, MidpointRounding.AwayFromZero), caps.Defense.Min, caps.Defense.Max);
            next.Health = Clamp((int)Math.Round((double)draft.Health, MidpointRounding.AwayFromZero), caps.Health.Min, caps.Health.Max);
            next.ArmyBoost = Clamp((int)Math.Round((double)draft.ArmyBoost, MidpointRounding.AwayFromZero), caps.ArmyBoost.Min, caps.ArmyBoost.Max);
            return next;
        }

        private static Charter MakeCharter(HeroRole role, HeroRarity rarity)
        {
            Caps caps = RarityCaps[rarity];
            AbilityType abilityType = RoleAbility(role);
            int damageBias = abilityType == AbilityType.Strike || abilityType == AbilityType.Sunder ? 55 : 40;
            var charter = new Charter
            {
                Attack = Mid(caps.Attack, 55),
                Defense = Mid(caps.Defense, 50),
                Health = Mid(caps.Health, 45),
                ArmyBoost = Mid(caps.ArmyBoost, 45),
                AbilityName = "Charter Oath",
                AbilityType = abilityType,
                AbilityDescription = "A measured gift, sworn inside the legendary charter.",
                Damage = Mid(caps.Damage, damageBias),
                CooldownSec = Mid(caps.CooldownSec, 45),
                DurationSec = abilityType == AbilityType.Strike || abilityType == AbilityType.Sunder ? 0 : Mid(caps.DurationSec, 50),
                Bonus = abilityType == AbilityType.Strike || abilityType == AbilityType.Sunder ? 0 : Mid(caps.Bonus, 45)
            };
            if (role == HeroRole.Striker || role == HeroRole.Tracker) charter.Attack = Mid(caps.Attack, 72);
            if (role == HeroRole.Warden || role == HeroRole.Castellan) charter.Defense = Mid(caps.Defense, 75);
            if (role == HeroRole.Marshal) charter.ArmyBoost = Mid(caps.ArmyBoost, 70);
            if (role == HeroRole.Mender) charter.Health = Mid(caps.Health, 70);
            if (role == HeroRole.Breaker) charter.Damage = Mid(caps.Damage, 70);
            return charter;
        }

        private static int Mid(Range range, int biasPercent)
        {
            return (int)Math.Round(range.Min + (range.Max - range.Min) * (biasPercent / 100d), MidpointRounding.AwayFromZero);
        }

        private static double Score(Working hero)
        {
            return HeroPowerMath.Score(hero.Attack, hero.Defense, hero.Health, hero.ArmyBoost, hero.ToAbility());
        }

        private static int Num(double? value, int fallback)
        {
            if (!value.HasValue || double.IsNaN(value.Value) || double.IsInfinity(value.Value))
            {
                return fallback;
            }
            return (int)Math.Round(value.Value, MidpointRounding.AwayFromZero);
        }

        public static string CleanText(string input, int max, string fallback)
        {
            if (input == null) input = string.Empty;
            string collapsed = Whitespace.Replace(input, " ");
            string cleaned = BadChars.Replace(collapsed, string.Empty).Trim();
            if (cleaned.Length > max) cleaned = cleaned.Substring(0, max);
            return cleaned.Length >= 2 ? cleaned : fallback;
        }

        private static double NameSimilarity(string a, string b)
        {
            var left = Tokens(a);
            var right = Tokens(b);
            if (left.Count == 0 || right.Count == 0) return 0d;
            int shared = 0;
            foreach (var word in left)
            {
                if (right.Contains(word)) shared++;
            }
            return (double)shared / Math.Max(left.Count, right.Count);
        }

        private static HashSet<string> Tokens(string name)
        {
            var set = new HashSet<string>();
            if (string.IsNullOrEmpty(name)) return set;
            string[] parts = Regex.Split(name.ToLowerInvariant(), "[^a-z0-9]+");
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length > 2) set.Add(parts[i]);
            }
            return set;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static List<string> Distinct(List<string> notes)
        {
            var seen = new HashSet<string>();
            var list = new List<string>();
            for (int i = 0; i < notes.Count; i++)
            {
                if (seen.Add(notes[i])) list.Add(notes[i]);
            }
            return list;
        }

        private static Dictionary<HeroRarity, Budget> BuildBudgets()
        {
            return new Dictionary<HeroRarity, Budget>
            {
                { HeroRarity.Rare, new Budget { Min = 92, Max = 110 } },
                { HeroRarity.Epic, new Budget { Min = 132, Max = 154 } },
                { HeroRarity.Legendary, new Budget { Min = 186, Max = 210 } }
            };
        }

        private static Dictionary<HeroRarity, Caps> BuildCaps()
        {
            return new Dictionary<HeroRarity, Caps>
            {
                { HeroRarity.Rare, CapsOf(22, 40, 18, 34, 120, 220, 4, 10, 20, 55, 10, 18, 3, 6, 4, 14) },
                { HeroRarity.Epic, CapsOf(36, 58, 28, 50, 180, 320, 8, 16, 40, 100, 9, 16, 3, 7, 8, 24) },
                { HeroRarity.Legendary, CapsOf(48, 86, 36, 74, 240, 460, 12, 24, 70, 160, 8, 16, 3, 8, 10, 32) }
            };
        }

        private static Caps CapsOf(int a0, int a1, int d0, int d1, int h0, int h1, int b0, int b1, int dmg0, int dmg1, int c0, int c1, int dur0, int dur1, int bonus0, int bonus1)
        {
            return new Caps
            {
                Attack = new Range { Min = a0, Max = a1 },
                Defense = new Range { Min = d0, Max = d1 },
                Health = new Range { Min = h0, Max = h1 },
                ArmyBoost = new Range { Min = b0, Max = b1 },
                Damage = new Range { Min = dmg0, Max = dmg1 },
                CooldownSec = new Range { Min = c0, Max = c1 },
                DurationSec = new Range { Min = dur0, Max = dur1 },
                Bonus = new Range { Min = bonus0, Max = bonus1 }
            };
        }

        private struct Charter
        {
            public int Attack;
            public int Defense;
            public int Health;
            public int ArmyBoost;
            public string AbilityName;
            public AbilityType AbilityType;
            public string AbilityDescription;
            public int Damage;
            public int CooldownSec;
            public int DurationSec;
            public int Bonus;
        }

        private struct Working
        {
            public string Name;
            public string Title;
            public string Story;
            public HeroRole Role;
            public int Attack;
            public int Defense;
            public int Health;
            public int ArmyBoost;
            public string AbilityName;
            public AbilityType AbilityType;
            public string AbilityDescription;
            public int Damage;
            public int CooldownSec;
            public int DurationSec;
            public int Bonus;

            public Working Copy()
            {
                return this;
            }

            public AbilityStats ToAbility()
            {
                return new AbilityStats
                {
                    Name = AbilityName,
                    Type = AbilityType,
                    Description = AbilityDescription,
                    Damage = Damage,
                    CooldownSec = CooldownSec,
                    DurationSec = DurationSec,
                    Bonus = Bonus
                };
            }
        }
    }

    /// <summary>
    /// Rule-based stand-in for the live game's forge. No model is called.
    /// If a description is empty or nonsense, the charter still produces a hero inside the published budget.
    /// </summary>
    public static class HeroForge
    {
        public const bool ModelCallWired = false;

        public static BalancedHero FromDescription(string description, HeroRarity rarity, IReadOnlyList<AbilitySignature> existing)
        {
            string text = description ?? string.Empty;
            var draft = new HeroDraft
            {
                Name = FirstWords(text, 28),
                Title = "the Sworn",
                Story = text,
                Role = GuessRole(text),
                AbilityName = string.IsNullOrWhiteSpace(text) ? null : "Oath",
                AbilityDescription = text
            };
            return HeroBalancer.Balance(draft, existing, rarity);
        }

        public static HeroRole GuessRole(string text)
        {
            string lower = (text ?? string.Empty).ToLowerInvariant();
            if (ContainsAny(lower, "heal", "mend", "mender")) return HeroRole.Mender;
            if (ContainsAny(lower, "tracker", "spy", "hunter")) return HeroRole.Tracker;
            if (ContainsAny(lower, "castellan", "steward")) return HeroRole.Castellan;
            if (ContainsAny(lower, "breaker", "sunder", "smash")) return HeroRole.Breaker;
            if (ContainsAny(lower, "shield", "warden", "bulwark")) return HeroRole.Warden;
            if (ContainsAny(lower, "marshal", "rally", "banner")) return HeroRole.Marshal;
            return HeroRole.Striker;
        }

        private static bool ContainsAny(string text, params string[] words)
        {
            for (int i = 0; i < words.Length; i++)
            {
                if (text.IndexOf(words[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        private static string FirstWords(string text, int max)
        {
            string cleaned = HeroBalancer.CleanText(text, max, string.Empty);
            return string.IsNullOrEmpty(cleaned) ? null : cleaned;
        }
    }

    public static class Commanders
    {
        public const bool SkillTreesImplemented = false;
        public const bool EquipmentImplemented = false;

        public static IReadOnlyList<HeroRole> Categories
        {
            get { return (HeroRole[])Enum.GetValues(typeof(HeroRole)); }
        }
    }
}
