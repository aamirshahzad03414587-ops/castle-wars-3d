using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    public sealed class CommanderEffect
    {
        public string Name { get; set; }
        public int ArmyBoost { get; set; }
        public AbilityType AbilityType { get; set; }
        public int AbilityDamage { get; set; }
        public int AbilityCooldown { get; set; }
        public int AbilityBonus { get; set; }
    }

    /// <summary>Percent bonuses one side brings from research (attack per troop class, health for all).</summary>
    public sealed class BattleModifiers
    {
        public float InfantryAttack;
        public float SpearAttack;
        public float RangedAttack;
        public float CavalryAttack;
        public float Health;

        public float AttackFor(UnitClass cls)
        {
            switch (cls)
            {
                case UnitClass.Spear: return SpearAttack;
                case UnitClass.Ranged: return RangedAttack;
                case UnitClass.Cavalry: return CavalryAttack;
                default: return InfantryAttack;
            }
        }
    }

    public sealed class BattleRound
    {
        public int Number { get; set; }
        public float AttackerDamage { get; set; }
        public float DefenderDamage { get; set; }
        public float AttackerMorale { get; set; }
        public float DefenderMorale { get; set; }
        public string Note { get; set; }
    }

    public sealed class CasualtyLine
    {
        public string UnitId { get; set; }
        public int Tier { get; set; }
        public int Lost { get; set; }
        public int Remaining { get; set; }
    }

    public sealed class BattleReport
    {
        public int Seed { get; set; }
        public string Winner { get; set; }
        public string Terrain { get; set; }
        public string CommanderName { get; set; }
        public string Summary { get; set; }
        public List<BattleRound> Rounds { get; set; }
        public List<CasualtyLine> Attacker { get; set; }
        public List<CasualtyLine> Defender { get; set; }
    }

    /// <summary>
    /// Deterministic battle. The same stacks, terrain, commander and seed always produce the same report.
    /// The client is expected to play the rounds back. It does not get to file a different winner.
    /// </summary>
    public static class BattleResolver
    {
        public const int MaxRounds = 10;

        public static BattleReport Resolve(
            IReadOnlyList<ArmyStack> attackers,
            IReadOnlyList<ArmyStack> defenders,
            Terrain terrain,
            CommanderEffect? attackerCommander,
            int seed)
        {
            return Resolve(attackers, defenders, terrain, attackerCommander, seed, null, null);
        }

        public static BattleReport Resolve(
            IReadOnlyList<ArmyStack> attackers,
            IReadOnlyList<ArmyStack> defenders,
            Terrain terrain,
            CommanderEffect? attackerCommander,
            int seed,
            BattleModifiers? attackerMods,
            BattleModifiers? defenderMods)
        {
            var left = Build(attackers, terrain, attackerMods);
            var right = Build(defenders, terrain, defenderMods);
            float leftMorale = AverageMorale(left);
            float rightMorale = AverageMorale(right);
            var rounds = new List<BattleRound>();
            string winner = "defender";
            int abilityRound = attackerCommander == null ? -1 : Math.Max(1, attackerCommander.AbilityCooldown / 4);

            for (int round = 1; round <= MaxRounds; round++)
            {
                if (TotalHp(left) <= 0f || leftMorale < 12f) { winner = "defender"; break; }
                if (TotalHp(right) <= 0f || rightMorale < 12f) { winner = "attacker"; break; }

                float atk = Strike(left, right, leftMorale, attackerCommander, seed);
                float def = Strike(right, left, rightMorale, null, seed + 1);
                string note = "The lines meet.";
                if (attackerCommander != null && round == abilityRound)
                {
                    note = attackerCommander.Name + " uses " + attackerCommander.AbilityType + ".";
                    if (attackerCommander.AbilityType == AbilityType.Strike || attackerCommander.AbilityType == AbilityType.Sunder)
                    {
                        atk += attackerCommander.AbilityDamage * 2f;
                    }
                    else if (attackerCommander.AbilityType == AbilityType.Heal)
                    {
                        Heal(left, 0.08f);
                    }
                    else
                    {
                        def *= 0.85f;
                        atk *= 1f + attackerCommander.AbilityBonus * 0.01f;
                    }
                }

                float leftBefore = TotalHp(left);
                float rightBefore = TotalHp(right);
                ApplyDamage(right, atk);
                ApplyDamage(left, def);
                float leftLost = Math.Max(0f, leftBefore - TotalHp(left));
                float rightLost = Math.Max(0f, rightBefore - TotalHp(right));
                if (leftBefore > 0f) leftMorale -= (leftLost / leftBefore) * 55f;
                if (rightBefore > 0f) rightMorale -= (rightLost / rightBefore) * 55f;
                if (leftMorale < 0f) leftMorale = 0f;
                if (rightMorale < 0f) rightMorale = 0f;

                rounds.Add(new BattleRound
                {
                    Number = round,
                    AttackerDamage = atk,
                    DefenderDamage = def,
                    AttackerMorale = leftMorale,
                    DefenderMorale = rightMorale,
                    Note = note
                });

                if (TotalHp(right) <= 0f || rightMorale < 12f) { winner = "attacker"; break; }
                if (TotalHp(left) <= 0f || leftMorale < 12f) { winner = "defender"; break; }
                if (round == MaxRounds)
                {
                    winner = TotalHp(left) > TotalHp(right) ? "attacker" : "defender";
                }
            }

            if (rounds.Count == 0)
            {
                winner = TotalHp(left) > 0f && leftMorale >= 12f && (TotalHp(right) <= 0f || rightMorale < 12f)
                    ? "attacker"
                    : "defender";
            }

            return new BattleReport
            {
                Seed = seed,
                Winner = winner,
                Terrain = terrain.ToString(),
                CommanderName = attackerCommander == null ? "" : attackerCommander.Name,
                Summary = winner == "attacker" ? "The field is yours." : "The march breaks.",
                Rounds = rounds,
                Attacker = Casualties(left),
                Defender = Casualties(right)
            };
        }

        private sealed class LiveStack
        {
            public string UnitId;
            public UnitClass Class;
            public int Tier;
            public int Count;
            public float Hp;
            public float InitialHp;
            public float Attack;
            public float Armor;
            public float Morale;
        }

        private static List<LiveStack> Build(IReadOnlyList<ArmyStack> stacks, Terrain terrain, BattleModifiers? mods = null)
        {
            var list = new List<LiveStack>();
            if (stacks == null) return list;
            for (int i = 0; i < stacks.Count; i++)
            {
                var stack = stacks[i];
                if (stack == null || stack.Count <= 0) continue;
                UnitDefinition unit;
                if (!UnitCatalog.TryGet(stack.UnitId, out unit)) continue;
                var stats = UnitMath.Effective(unit, stack.Tier, terrain);
                float hp = stats.Health * stack.Count * (mods == null ? 1f : 1f + mods.Health / 100f);
                list.Add(new LiveStack
                {
                    UnitId = unit.Id,
                    Class = unit.Class,
                    Tier = stack.Tier,
                    Count = stack.Count,
                    Hp = hp,
                    InitialHp = hp,
                    Attack = stats.Attack * stack.Count * (mods == null ? 1f : 1f + mods.AttackFor(unit.Class) / 100f),
                    Armor = stats.Armor,
                    Morale = stats.Morale
                });
            }
            return list;
        }

        private static float Strike(List<LiveStack> from, List<LiveStack> against, float morale, CommanderEffect commander, int seed)
        {
            if (from.Count == 0 || against.Count == 0) return 0f;
            var target = Primary(against);
            float armor = 0f;
            float hp = 0f;
            for (int i = 0; i < against.Count; i++)
            {
                armor += against[i].Armor * against[i].Hp;
                hp += against[i].Hp;
            }
            if (hp > 0f) armor /= hp;
            float dealt = 0f;
            float moraleFactor = morale / 50f;
            if (moraleFactor < 0.35f) moraleFactor = 0.35f;
            if (moraleFactor > 1.5f) moraleFactor = 1.5f;
            float command = commander == null ? 1f : 1f + commander.ArmyBoost * 0.015f;
            float jitter = 1f + ((Math.Abs(seed) % 7) - 3) * 0.01f;
            for (int i = 0; i < from.Count; i++)
            {
                var stack = from[i];
                if (stack.Hp <= 0f || stack.InitialHp <= 0f) continue;
                float alive = stack.Hp / stack.InitialHp;
                float counter = UnitMath.Counter(stack.Class, target);
                dealt += stack.Attack * alive * counter * moraleFactor * command * jitter;
            }
            dealt *= 40f / (40f + armor);
            return dealt;
        }

        private static UnitClass Primary(List<LiveStack> stacks)
        {
            UnitClass best = stacks[0].Class;
            float hp = -1f;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i].Hp > hp)
                {
                    hp = stacks[i].Hp;
                    best = stacks[i].Class;
                }
            }
            return best;
        }

        private static void ApplyDamage(List<LiveStack> stacks, float damage)
        {
            float hp = TotalHp(stacks);
            if (hp <= 0f || damage <= 0f) return;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i].Hp <= 0f) continue;
                stacks[i].Hp -= damage * (stacks[i].Hp / hp);
                if (stacks[i].Hp < 0f) stacks[i].Hp = 0f;
            }
        }

        private static void Heal(List<LiveStack> stacks, float fraction)
        {
            for (int i = 0; i < stacks.Count; i++)
            {
                stacks[i].Hp += stacks[i].InitialHp * fraction;
                if (stacks[i].Hp > stacks[i].InitialHp) stacks[i].Hp = stacks[i].InitialHp;
            }
        }

        private static float TotalHp(List<LiveStack> stacks)
        {
            float hp = 0f;
            for (int i = 0; i < stacks.Count; i++) hp += stacks[i].Hp;
            return hp;
        }

        private static float AverageMorale(List<LiveStack> stacks)
        {
            if (stacks.Count == 0) return 0f;
            float total = 0f;
            int count = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                total += stacks[i].Morale * stacks[i].Count;
                count += stacks[i].Count;
            }
            return count == 0 ? 0f : total / count;
        }

        private static List<CasualtyLine> Casualties(List<LiveStack> stacks)
        {
            var lines = new List<CasualtyLine>();
            for (int i = 0; i < stacks.Count; i++)
            {
                var stack = stacks[i];
                float remainFraction = stack.InitialHp <= 0f ? 0f : stack.Hp / stack.InitialHp;
                int remaining = (int)Math.Round(stack.Count * remainFraction, MidpointRounding.AwayFromZero);
                if (remaining < 0) remaining = 0;
                if (remaining > stack.Count) remaining = stack.Count;
                lines.Add(new CasualtyLine
                {
                    UnitId = stack.UnitId,
                    Tier = stack.Tier,
                    Lost = stack.Count - remaining,
                    Remaining = remaining
                });
            }
            return lines;
        }
    }
}
