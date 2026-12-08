using System;
using UnityEngine;

namespace ContractSlayers
{
    public enum BossAttackCategory { Melee, Projectile, Area, Charge, Summon, Terrain, Special, Ultimate, Reposition }
    public enum BossCooldownGroup { None, Projectile, Terrain, Summon, Mobility, Ultimate }

    [Flags]
    public enum BossThreat
    {
        None = 0, Projectile = 1, Area = 2, Obstacle = 4, Control = 8, Summon = 16, Ultimate = 32, SummonStrike = 64
    }

    [Serializable]
    public sealed class BossMoveTuning
    {
        public BossPattern Pattern;
        public BossAttackCategory Category;
        [Min(0)] public float MinimumDistance;
        [Min(.1f)] public float MaximumDistance = 4;
        [Min(0)] public float Weight = 1;
        [Min(0)] public float Cooldown = 2;
        [Min(0)] public float MinimumCooldown;
        public BossCooldownGroup Group;
        [Min(0)] public float SharedCooldown;
        public BossThreat Threats;
        [Min(0)] public int Pressure;
        public bool CanCastThroughCover;
        [Range(0, 180)] public float FacingLimit = 24;
        [Range(.5f, 1)] public float LinkRecoveryFraction = 1;

        public float CooldownSeconds(BossAggression pace) => Mathf.Max(MinimumCooldown, Cooldown * pace.CooldownMultiplier);
    }

    [Serializable]
    public sealed class BossComboLink
    {
        public BossPattern From;
        public BossPattern To;
        [Range(0, 1)] public float Chance = .5f;
        [Min(0)] public float Weight = 1;
    }

    [Serializable]
    public sealed class BossAggression
    {
        [Min(1)] public float AttackSpeed = 1;
        [Min(.1f)] public float MoveMultiplier = 1;
        [Range(.65f, 1.15f)] public float SpacingMultiplier = 1;
        [Range(.15f, 1)] public float CooldownMultiplier = 1;
        [Range(.25f, 1)] public float RecoveryMultiplier = 1;
        [Min(0)] public float SpecialWeight = 1;
        [Range(0, 1)] public float ComboChance = .4f;
        [Range(.5f, 1)] public float LinkTimeMultiplier = 1;
        [Min(0)] public float DecisionInterval = .15f;
        [Min(.1f)] public float ArenaHazardDelay = 6;
        [Min(1)] public int SoloPressure = 4;
        [Min(0)] public int ExtraHunterPressure = 1;

        public int PressureBudget(int activeHunters) => SoloPressure + Mathf.Clamp(activeHunters - 1, 0, 3) * ExtraHunterPressure;

        public float Accelerate(float authored, float minimum) =>
            Mathf.Max(Mathf.Min(authored, minimum), authored / Mathf.Max(1, AttackSpeed));
    }

    [Serializable]
    public sealed class BossTactics
    {
        public const int MoveCapacity = 24, HistoryCapacity = 6;
        public const int GroupCount = (int)BossCooldownGroup.Ultimate + 1;
        public BossMoveTuning[] Moves = Array.Empty<BossMoveTuning>();
        public BossComboLink[] Links = Array.Empty<BossComboLink>();
        public BossAggression[] Phases = { new BossAggression() };
        [Header("Pursuit")]
        [Range(.5f, 1)] public float StrafeSpeed = .7f;

        public BossAggression Aggression(int phase) => Phases[Mathf.Clamp(phase - 1, 0, Phases.Length - 1)];
    }

    public readonly struct BossAttackContext
    {
        public readonly float Distance, Angle, PostureFraction;
        public readonly int Hunters, Grouped;
        public readonly bool Visible, Flanked, TargetFacing, AtEdge;

        public BossAttackContext(float distance, float angle, float postureFraction, int hunters, int grouped,
            bool visible, bool flanked, bool targetFacing, bool atEdge)
        {
            Distance = distance; Angle = angle; PostureFraction = postureFraction; Hunters = hunters; Grouped = grouped;
            Visible = visible; Flanked = flanked; TargetFacing = targetFacing; AtEdge = atEdge;
        }
    }

    public static class BossTacticsRules
    {
        public static float ContextWeight(BossMoveTuning move, BossAttackContext context, BossAggression aggression)
        {
            if (move.Weight <= 0 || context.Distance < move.MinimumDistance || context.Distance > move.MaximumDistance ||
                (!move.CanCastThroughCover && !context.Visible) ||
                (move.Pattern == BossPattern.Tail ? context.Angle < 116 : context.Angle > move.FacingLimit)) return 0;

            float weight = move.Weight;
            switch (move.Category)
            {
                case BossAttackCategory.Melee:
                    weight *= context.Distance < 3.25f ? 1.3f : 1;
                    weight *= context.TargetFacing ? 1 : .92f;
                    break;
                case BossAttackCategory.Projectile:
                    weight *= (context.Distance >= 6 ? 1.28f : .88f) * (context.Grouped > 1 ? .9f : 1.1f);
                    break;
                case BossAttackCategory.Area:
                    weight *= (context.Grouped > 1 ? 1.4f : 1) * (context.Flanked ? 1.35f : 1);
                    break;
                case BossAttackCategory.Terrain:
                    weight *= (context.AtEdge ? .65f : 1) * (context.Grouped > 1 ? 1.2f : 1) * (1 + .04f * (context.Hunters - 1));
                    break;
                case BossAttackCategory.Summon:
                    weight *= 1 + .08f * (context.Hunters - 1);
                    break;
                case BossAttackCategory.Charge:
                    weight *= context.AtEdge ? .72f : 1;
                    break;
            }
            if (move.Category != BossAttackCategory.Melee)
                weight *= aggression.SpecialWeight * (context.PostureFraction >= .85f ? .85f : 1);
            return weight;
        }

        public static float HistoryWeight(int move, ReadOnlySpan<int> history, BossMoveTuning[] moves)
        {
            int recentMoves = 0, recentCategories = 0;
            float novelty = 1;
            for (int i = 0; i < history.Length && history[i] != 0; i++)
            {
                int previous = history[i] - 1;
                if (previous == move)
                {
                    recentMoves++;
                    novelty *= Mathf.Lerp(.09f, .85f, (float)i / BossTactics.HistoryCapacity);
                }
                if (moves[previous].Category == moves[move].Category) recentCategories++;
            }
            return novelty / (1 + .42f * recentCategories + .18f * recentMoves);
        }

        public static bool FitsPressure(int budget, int activePressure, BossThreat active, BossMoveTuning move)
        {
            const BossThreat exclusive = BossThreat.Control | BossThreat.Ultimate;
            if ((active & (exclusive | BossThreat.SummonStrike)) != 0) return false;
            if (move.Threats == BossThreat.None)
                return move.Category != BossAttackCategory.Charge || (active & BossThreat.Area) == 0;
            if (activePressure + move.Pressure > budget) return false;
            if ((move.Threats & exclusive) != 0) return active == BossThreat.None;
            if ((active & BossThreat.Area) != 0 || (active & BossThreat.Projectile) != 0 &&
                (move.Threats & (BossThreat.Projectile | BossThreat.Area | BossThreat.Obstacle | BossThreat.Summon)) != 0) return false;
            if ((active & BossThreat.Summon) != 0 &&
                (move.Threats & (BossThreat.Summon | BossThreat.Area | BossThreat.Obstacle)) != 0) return false;
            return (active & BossThreat.Obstacle & move.Threats) == 0;
        }

        public static int Pick(ReadOnlySpan<float> weights, float roll)
        {
            float total = 0;
            foreach (float weight in weights) total += weight;
            if (total <= 0) return -1;
            float draw = total * Mathf.Clamp(roll, 0, .99999994f);
            int last = -1;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0) continue;
                last = i;
                draw -= weights[i];
                if (draw < 0) return i;
            }
            return last;
        }

        public static int ComboKey(int prefix, BossPattern pattern) => unchecked(prefix * 67 + (int)pattern + 1);
        public static int NativeComboKey(BossPattern pattern, int strikes) => -((int)pattern * 9 + strikes);

        public static float ComboNovelty(int key, ReadOnlySpan<int> history)
        {
            float weight = 1;
            for (int i = 0; i < history.Length; i++)
                if (key != 0 && key == history[i]) weight *= i < 2 ? .38f : .72f;
            return weight;
        }

        public static float LinkRecovery(float recovery, float fraction, float phaseMultiplier) => fraction >= 1 ? recovery :
            Mathf.Min(recovery, Mathf.Max(.38f, recovery * fraction * phaseMultiplier));

        public static float Roll(int tick, int sequence, int salt)
        {
            unchecked
            {
                uint value = (uint)tick * 0x9e3779b9u ^ (uint)sequence * 0x85ebca6bu ^ (uint)salt * 0xc2b2ae35u;
                value ^= value >> 16;
                value *= 0x7feb352du;
                value ^= value >> 15;
                return (value & 0xffffffu) / 16777216f;
            }
        }
    }
}
