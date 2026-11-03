using Fusion;

namespace ContractSlayers
{
    public struct ImpulsoState : INetworkStruct
    {
        public int ReadyTick;
        public int ExpiresTick;
        public NetworkBool BoostedStrike;
        public bool IsActive(int tick) => ExpiresTick > tick;
        public bool TryActivate(bool equipped, HunterAction action, int tick, float deltaTime)
        {
            if (!equipped || action != HunterAction.Ready || tick < ReadyTick) return false;
            ExpiresTick = tick + CombatRules.Ticks(5f, deltaTime);
            ReadyTick = tick + CombatRules.Ticks(25f, deltaTime);
            return true;
        }

        public void BeginStrike(HunterAction action, int tick)
        {
            BoostedStrike = action == HunterAction.Heavy && IsActive(tick);
            if (BoostedStrike) ExpiresTick = 0;
        }
    }
}
