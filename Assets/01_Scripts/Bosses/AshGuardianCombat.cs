using System;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    public sealed class AshGuardianMove
    {
        public BossPattern Pattern;
        [Min(0)] public float Heat;
        [Min(0)] public float Travel;
        [Min(0)] public float Width;
        public AttackDefinition Attack;

    }

    [Serializable]
    public sealed class AshGuardianCombat
    {
        internal const int MinRushCount = 3;
        internal const int MaxRushCount = 5;

        public AshGuardianMove[] Moves = Array.Empty<AshGuardianMove>();
        [Range(0, 1)] public float PhaseIgnitionFraction = .21f;
        [Min(1)] public float HeatLimit = 135;
        [Min(.1f)] public float OverloadDuration = 2.9f;
        [Min(1)] public float OverloadDamageMultiplier = 1.35f;
        [Min(1)] public float OverloadPostureMultiplier = 1.6f;
        [Range(0, 1)] public float SingleSlashChance = .20f;
        [Range(0, 1)] public float DelayedSlashChance = .63f;
        [Min(.1f)] public float RushLinkRecovery = .31f;
        [Min(.1f)] public float EruptionSpacing = 4.28f;
        [Min(.1f)] public float TrailWarning = .5f;
        [Min(.1f)] public float TrailDuration = 1.25f;
        [Min(0)] public float StrafeSpeed = 2.05f;
        [Min(.1f)] public float SingleSlashRecovery = .95f;
        public AttackDefinition DescentWave;

        internal static int BatchCount(float roll, int minimum, int maximum) =>
            Mathf.Min(maximum, minimum + (int)(roll * (maximum - minimum + 1)));

        public AshGuardianMove Move(BossPattern pattern)
        {
            foreach (var move in Moves)
                if (move.Pattern == pattern) return move;
            return null;
        }

    }
}
