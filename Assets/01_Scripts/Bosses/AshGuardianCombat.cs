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
        public AshGuardianMove[] Moves = Array.Empty<AshGuardianMove>();
        [Range(0, 1)] public float PhaseIgnitionFraction = .21f;
        [Min(1)] public float HeatLimit = 100;
        [Min(.1f)] public float OverloadDuration = 3.4f;
        [Min(1)] public float OverloadDamageMultiplier = 1.35f;
        [Min(1)] public float OverloadPostureMultiplier = 1.6f;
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

    }
}
