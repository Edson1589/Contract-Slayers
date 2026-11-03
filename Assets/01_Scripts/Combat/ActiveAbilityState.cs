using Fusion;

namespace ContractSlayers
{
    public struct ActiveAbilityState : INetworkStruct
    {
        public int ReadyTick;
        public int ExpiresTick;
        public bool IsActive(int tick) => tick < ExpiresTick;
        public bool TryActivate(ActiveAbility ability, HunterAction action, int tick, float deltaTime)
        {
            if (action != HunterAction.Ready || tick < ReadyTick || ability < ActiveAbility.Aliento || ability > ActiveAbility.Desafio) return false;
            ReadyTick = tick + CombatRules.Ticks(ability == ActiveAbility.Aliento ? 30 : 35, deltaTime);
            ExpiresTick = ability == ActiveAbility.Desafio ? tick + CombatRules.Ticks(5, deltaTime) : 0;
            return true;
        }
    }

    public struct ChallengeState : INetworkStruct
    {
        public PlayerRef Player;
        public NetworkBool Pending;
        public int ExpiresTick;
        public void Request(PlayerRef player) { Player = player; Pending = true; }
        public bool AtBoundary(int tick, float deltaTime, bool valid)
        {
            if (!valid) { this = default; return false; }
            if (Pending) { Pending = false; ExpiresTick = tick + CombatRules.Ticks(5, deltaTime); }
            return tick < ExpiresTick;
        }
    }
}
