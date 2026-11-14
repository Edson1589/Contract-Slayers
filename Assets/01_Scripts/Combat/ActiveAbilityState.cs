using Fusion;

namespace ContractSlayers
{
    public struct ActiveAbilityState : INetworkStruct
    {
        public int ReadyTick;
        public int ExpiresTick;
        public bool IsActive(int tick) => tick < ExpiresTick;
        public bool TryConsumeReplica(int tick)
        {
            if (!IsActive(tick)) return false;
            ExpiresTick = 0;
            return true;
        }
        public bool TryActivate(ActiveAbility ability, HunterAction action, int tick, float deltaTime,
            TreeAllocation tree = default, bool recentParry = false, bool missingStamina = true, bool recentEvasion = false)
        {
            if (action != HunterAction.Ready || tick < ReadyTick || ability < ActiveAbility.Aliento || ability > ActiveAbility.Zarpazo ||
                ability == ActiveAbility.Replica && !recentParry || ability == ActiveAbility.Zarpazo && !recentEvasion || ability == ActiveAbility.Aliento && !missingStamina) return false;
            ReadyTick = tick + CombatRules.Ticks(CampaignRules.AbilityCooldown(ability) * UpgradeTreeRules.Cooldown(tree), deltaTime);
            ExpiresTick = ability == ActiveAbility.Replica || ability == ActiveAbility.Zarpazo ? tick + CombatRules.Ticks(4 + UpgradeTreeRules.UsageExtension(tree), deltaTime) :
                ability == ActiveAbility.Desafio ? tick + CombatRules.Ticks(5, deltaTime) : 0;
            return true;
        }
    }

    public struct ChallengeState : INetworkStruct
    {
        public PlayerRef Player;
        public NetworkBool Pending;
        public int ExpiresTick;
        public float UsageExtension;
        public void Request(PlayerRef player, float usageExtension = 0) { Player = player; Pending = true; UsageExtension = usageExtension; }
        public bool AtBoundary(int tick, float deltaTime, bool valid)
        {
            if (!valid) { this = default; return false; }
            if (Pending) { Pending = false; ExpiresTick = tick + CombatRules.Ticks(5 + UsageExtension, deltaTime); }
            return tick < ExpiresTick;
        }
    }
}
