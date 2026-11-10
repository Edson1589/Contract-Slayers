using Fusion;

namespace ContractSlayers
{
    public struct ImpulsoState : INetworkStruct
    {
        public int ReadyTick;
        public int ExpiresTick;
        public NetworkBool BoostedStrike;
        public bool IsActive(int tick) => ExpiresTick > tick;
        public bool TryActivate(bool equipped, HunterAction action, int tick, float deltaTime, TreeAllocation tree = default)
        {
            if (!equipped || action != HunterAction.Ready || tick < ReadyTick) return false;
            ExpiresTick = tick + CombatRules.Ticks(5f + UpgradeTreeRules.UsageExtension(tree), deltaTime);
            ReadyTick = tick + CombatRules.Ticks(25f * UpgradeTreeRules.Cooldown(tree), deltaTime);
            return true;
        }

        public bool CanBoost(HunterAction action, int tick) => action == HunterAction.Heavy && (BoostedStrike || IsActive(tick));
        public void BeginStrike() => BoostedStrike = false;

        public void ConfirmHit(HunterAction action, int tick)
        {
            if (!CanBoost(action, tick)) return;
            BoostedStrike = true;
            ExpiresTick = 0;
        }
    }
}
