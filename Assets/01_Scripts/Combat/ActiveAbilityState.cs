using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public struct ActiveAbilityState : INetworkStruct
    {
        public int ReadyTick, ExpiresTick;
        private int bufferedUntilTick, nextHealTick, healsApplied, returnBlockedUntilTick;
        public Vector3 ReturnAnchor;
        internal int BrasaPulses => healsApplied;
        public const float ReturnStepDistance = 4;

        public bool TryActivateBuffered(bool pressed, ActiveAbility ability, HunterAction action, int tick, float deltaTime, TreeAllocation tree)
        {
            if (pressed && tick >= ReadyTick) bufferedUntilTick = tick + CombatRules.Ticks(.2f, deltaTime);
            return tick < bufferedUntilTick && TryActivate(ability, action, tick, deltaTime, tree);
        }
        public bool IsActive(int tick) => tick < ExpiresTick;
        public void ClearBufferedActivation() => bufferedUntilTick = 0;

        public bool TryActivate(ActiveAbility ability, HunterAction action, int tick, float deltaTime,
            TreeAllocation tree = default)
        {
            if (tick < ReadyTick || ability < ActiveAbility.Impulso || ability > ActiveAbility.Juramento ||
                (action != HunterAction.Ready && action != HunterAction.Block)) return false;
            ReadyTick = tick + CombatRules.Ticks(CampaignRules.AbilityCooldown(ability, tree), deltaTime);
            ExpiresTick = tick + CombatRules.Ticks(Duration(ability, tree), deltaTime);
            bufferedUntilTick = returnBlockedUntilTick = 0;
            healsApplied = 0;
            nextHealTick = ability == ActiveAbility.Replica ? tick + CombatRules.Ticks(1, deltaTime) : 0;
            return true;
        }
        public bool TryConsumeReturn(int tick)
        {
            if (!IsActive(tick)) return false;
            EndEffect();
            return true;
        }

        public bool IsReturnBlocked(int tick) => tick < returnBlockedUntilTick;
        public void ReportBlockedReturn(int tick, float deltaTime) =>
            returnBlockedUntilTick = tick + CombatRules.Ticks(.65f, deltaTime);

        public bool TryHeal(int tick, float deltaTime)
        {
            if (nextHealTick == 0 || tick < nextHealTick || tick > ExpiresTick) return false;
            healsApplied++;
            nextHealTick = healsApplied == 4 ? 0 : ExpiresTick - CombatRules.Ticks(4 - healsApplied - 1, deltaTime);
            return true;
        }

        public void EndEffect()
        {
            ExpiresTick = bufferedUntilTick = nextHealTick = healsApplied = returnBlockedUntilTick = 0;
            ReturnAnchor = default;
        }

        public static float Duration(ActiveAbility ability, TreeAllocation tree)
        {
            bool power = UpgradeTreeRules.HasTechniquePower(tree);
            return ability switch
            {
                ActiveAbility.Impulso or ActiveAbility.Juramento => 6,
                ActiveAbility.Aliento or ActiveAbility.Zarpazo => power ? 6 : 5,
                ActiveAbility.ReturnStep => power ? 5 : 4,
                ActiveAbility.Bastion => power ? 3.5f : 3,
                ActiveAbility.Replica => 4,
                _ => 0
            };
        }

        public static float ImpulsoDamage(TreeAllocation tree) => UpgradeTreeRules.HasTechniquePower(tree) ? 7 : 5;
        public static float BrasaHealing(TreeAllocation tree) => UpgradeTreeRules.HasTechniquePower(tree) ? 8 : 6;
        public static float JuramentoReach(TreeAllocation tree) => UpgradeTreeRules.HasTechniquePower(tree) ? 3 : 2;
        public const float ZarpazoSpeed = 2.5f;
        private static readonly AttackDefinition BaseCut = new AttackDefinition { Damage = 20, PostureContribution = 32 };
        private static readonly AttackDefinition PoweredCut = new AttackDefinition { Damage = 20, PostureContribution = 40 };
        public static AttackDefinition Cut(TreeAllocation tree) => UpgradeTreeRules.HasTechniquePower(tree) ? PoweredCut : BaseCut;
    }
}
