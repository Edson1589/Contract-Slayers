namespace ContractSlayers
{
    public static class LaterBossRules
    {
        public static bool IsRoyalChain(BossPattern pattern) => pattern == BossPattern.RoyalWaveChain || pattern == BossPattern.RoyalAreaChain;
        public static BossPattern ActionPattern(BossPattern pattern, int step) => pattern switch
        {
            BossPattern.Execution => step == 0 ? BossPattern.Overhead : BossPattern.Sweep,
            BossPattern.FrontalPair => BossPattern.Punch,
            BossPattern.RoyalWaveChain => step == 0 ? BossPattern.Sweep : step == 1 ? BossPattern.Stomp : BossPattern.DoubleSlam,
            BossPattern.RoyalAreaChain => step < 2 ? BossPattern.Punch : step == 2 ? BossPattern.DoubleSlam : BossPattern.Stomp,
            BossPattern.RuinSweep => step == 0 ? BossPattern.Sweep : BossPattern.RuinWave,
            BossPattern.RuinPairMagic => step == 0 ? BossPattern.Punch : BossPattern.Stomp,
            BossPattern.RuinFractureChain => step == 0 ? BossPattern.DoubleSlam : BossPattern.RuinFracture,
            BossPattern.RuinSectorPulse => BossPattern.Stomp,
            _ => pattern
        };
        public static BossPattern Sequence(BossVariant variant, int sequence, int phase, int difficulty)
        {
            if (variant == BossVariant.Executioner)
                return (sequence % 3) switch { 0 => BossPattern.Combo, 1 => BossPattern.Thrust, _ => BossPattern.Execution };
            if (phase >= 3) return sequence % 2 == 0 ? BossPattern.RoyalWaveChain : BossPattern.RoyalAreaChain;
            if (phase == 2 && sequence % 2 == 0) return BossPattern.RoyalWaveChain;
            return (sequence % 3) switch
            { 0 => BossPattern.Sweep, 1 => BossPattern.FrontalPair, _ => BossPattern.Stomp };
        }
        public static bool CoreOpen(BossState state, BossPattern pattern, int step, int count) =>
            IsRoyalChain(pattern) ? state == BossState.Recovery && step == count - 1 : GuardianRules.CoreOpen(state, pattern, step, count);

        public static int Strikes(BossPattern pattern) => pattern == BossPattern.RoyalAreaChain ? 4 :
            pattern == BossPattern.RoyalWaveChain ? 3 :
            pattern is BossPattern.FrontalPair or BossPattern.RuinSweep or BossPattern.RuinPairMagic or BossPattern.RuinFractureChain ? 2 : 1;
        public static bool ShouldTransition(float health, float maximum, int phase) => health > 0 &&
            (phase == 1 && health <= maximum * .55f || phase == 2 && health <= maximum * .20f);
        public static float Recovery(BossCombatDefinition data, BossPattern pattern, int step) =>
            step == 0 && (pattern == BossPattern.FrontalPair || pattern == BossPattern.RoyalAreaChain) ? 0 :
            step + 1 < Strikes(pattern) ? data.RoyalLinkRecovery :
            pattern == BossPattern.RoyalAreaChain ? 2.35f : pattern == BossPattern.RoyalWaveChain ? 2.20f : data.Attack(pattern, step).Timing.Recovery;
        public const float CorridorHalfWidth = 2.5f;
        public static bool InCollapse(UnityEngine.Vector3 point, UnityEngine.Vector3 origin, UnityEngine.Quaternion rotation, float radius)
        {
            var local = UnityEngine.Quaternion.Inverse(rotation) * (point - origin);
            return UnityEngine.Mathf.Abs(local.y) <= 2 && local.x * local.x + local.z * local.z <= radius * radius &&
                UnityEngine.Mathf.Abs(local.z) > CorridorHalfWidth;
        }
    }
}
