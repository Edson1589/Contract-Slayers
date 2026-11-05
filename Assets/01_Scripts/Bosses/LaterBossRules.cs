namespace ContractSlayers
{
    public static class LaterBossRules
    {
        public static bool IsRoyalChain(BossPattern pattern) => pattern == BossPattern.RoyalWaveChain || pattern == BossPattern.RoyalAreaChain;
        public static BossPattern ActionPattern(BossPattern pattern, int step) => pattern switch
        {
            BossPattern.Execution => step == 0 ? BossPattern.Overhead : BossPattern.Sweep,
            BossPattern.FrontalPair => BossPattern.Punch,
            BossPattern.RoyalWaveChain => step == 1 ? BossPattern.DoubleSlam : BossPattern.Stomp,
            BossPattern.RoyalAreaChain => step == 1 ? BossPattern.Stomp : BossPattern.DoubleSlam,
            _ => pattern
        };
        public static BossPattern Sequence(BossVariant variant, int sequence, int phase, int difficulty)
        {
            if (variant == BossVariant.Executioner)
                return difficulty == 1 ? (sequence % 4) switch
                { 0 => BossPattern.Execution, 1 => BossPattern.Thrust, 2 => BossPattern.Combo, _ => BossPattern.Execution } :
                    (sequence % 3) switch { 0 => BossPattern.Combo, 1 => BossPattern.Thrust, _ => BossPattern.Execution };
            if (phase == 2) return (sequence + (difficulty == 1 ? 1 : 0)) % 2 == 0 ? BossPattern.RoyalWaveChain : BossPattern.RoyalAreaChain;
            return ((sequence + (difficulty == 1 ? 2 : 0)) % 3) switch
            { 0 => BossPattern.Sweep, 1 => BossPattern.FrontalPair, _ => BossPattern.Stomp };
        }
        public static bool CoreOpen(BossState state, BossPattern pattern, int step, int count) =>
            IsRoyalChain(pattern) ? state == BossState.Recovery && step == 2 : GuardianRules.CoreOpen(state, pattern, step, count);
    }
}
