using System;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    public sealed class AshGuardianMove
    {
        public BossPattern Pattern;
        [Range(1, 2)] public int FirstPhase = 1;
        [Min(0)] public float MinimumDistance;
        [Min(0.1f)] public float MaximumDistance = 4;
        [Min(0)] public float Weight = 1;
        [Min(0)] public float Cooldown = 2;
        [Min(0)] public float Heat;
        [Min(0)] public float Travel;
        [Min(0)] public float Width;
        public AttackDefinition Attack;

        public float SelectionWeight(float distance, int phase, int hunters, bool onFlank, int tick, int readyTick,
            BossPattern last, BossPattern previous)
        {
            if (phase < FirstPhase || distance < MinimumDistance || distance > MaximumDistance || tick < readyTick) return 0;
            float weight = Pattern == last ? Weight * .16f : Pattern == previous ? Weight * .52f : Weight;
            if (hunters > 1 && Pattern is BossPattern.AshEruption or BossPattern.AshBlast) weight *= 1.35f;
            if (onFlank && Pattern is BossPattern.Combo or BossPattern.AshBlast) weight *= 1.5f;
            return weight;
        }
    }

    [Serializable]
    public sealed class AshGuardianCombat
    {
        public const int MoveCapacity = 9;
        public AshGuardianMove[] Moves = Array.Empty<AshGuardianMove>();
        [Range(0, 1)] public float PhaseIgnitionFraction = .21f;
        [Min(1)] public float HeatLimit = 100;
        [Min(.1f)] public float OverloadDuration = 3.4f;
        [Min(1)] public float OverloadDamageMultiplier = 1.35f;
        [Min(1)] public float OverloadPostureMultiplier = 1.6f;
        public Vector2 PhaseOneSequencePause = new Vector2(.32f, .85f);
        public Vector2 PhaseTwoSequencePause = new Vector2(.16f, .54f);
        [Range(0, 1)] public float SingleSlashChance = .20f;
        [Range(0, 1)] public float DelayedSlashChance = .63f;
        [Range(0, 1)] public float RushLinkChance = .68f;
        [Min(.1f)] public float RushLinkRecovery = .52f;
        [Min(.1f)] public float EruptionSpacing = 4.4f;
        [Min(.1f)] public float TrailWarning = .5f;
        [Min(.1f)] public float TrailDuration = 1.25f;
        [Min(0)] public float StrafeSpeed = 2.05f;
        [Min(0)] public float StrafeDuration = .44f;
        [Min(.1f)] public float SingleSlashRecovery = .95f;
        public AttackDefinition DescentWave;

        public AshGuardianMove Move(BossPattern pattern)
        {
            foreach (var move in Moves)
                if (move.Pattern == pattern) return move;
            return null;
        }

        public float NextSequencePause(int phase, int tick, int sequence, int attempt)
        {
            var range = phase == 1 ? PhaseOneSequencePause : PhaseTwoSequencePause;
            float minimum = Mathf.Max(0, range.x);
            return Mathf.Lerp(minimum, Mathf.Max(minimum, range.y), Roll(tick, sequence, attempt + 47));
        }

        public static int SlashCount(int phase, float distance, float angle, float range, float roll, float singleChance, float delayedChance)
        {
            if (distance > range * .93f || roll < singleChance) return 1;
            return phase == 2 && distance >= range * .48f && angle <= 35 && roll >= 1 - delayedChance ? 3 : 2;
        }

        // Use replicated encounter inputs for rolls so another simulation can reproduce the same commitment.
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
