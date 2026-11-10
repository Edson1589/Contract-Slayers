using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterController
    {
        [Networked] public TreeAllocation Tree { get; private set; }
        [Networked] public NetworkBool AshSword { get; private set; }
        [Networked] private int LastParryTick { get; set; }
        [Networked] private NetworkBool HasRecentParry { get; set; }
        [Networked] private int ReactiveUntilTick { get; set; }
        [Networked] private NetworkBool ReactiveParry { get; set; }
        [Networked] private int NextEvasionRestoreTick { get; set; }

        private bool ReactiveHit => Runner.Tick.Raw < ReactiveUntilTick;
        private bool ReplicaHit => EquippedAbility == ActiveAbility.Replica && AbilityState.IsActive(Runner.Tick.Raw);
        public float TechniqueBaseCooldown => EquippedAbility == ActiveAbility.Impulso ? 25 : EquippedAbility == ActiveAbility.Replica ? 26 : EquippedAbility == ActiveAbility.Aliento ? 30 : 35;
        public float TechniqueCooldown => TechniqueBaseCooldown * UpgradeTreeRules.Cooldown(Tree);
        public float SwordPosture(float basis) => UpgradeTreeRules.Posture(Tree, basis, Action == HunterAction.Heavy, ReplicaHit);

        private void ActivateTechnique()
        {
            if (EquippedAbility == ActiveAbility.Impulso)
            {
                var state = Impulso;
                if (!state.TryActivate(ImpulsoEquipped, Action, Runner.Tick.Raw, Runner.DeltaTime, Tree)) return;
                Impulso = state;
            }
            else
            {
                var state = AbilityState;
                if (!state.TryActivate(EquippedAbility, Action, Runner.Tick.Raw, Runner.DeltaTime, Tree,
                    HasRecentParry && Runner.Tick.Raw - LastParryTick <= CombatRules.Ticks(2, Runner.DeltaTime), Stamina < MaxStamina)) return;
                AbilityState = state;
                if (EquippedAbility == ActiveAbility.Aliento) Stamina = Mathf.Min(MaxStamina, Stamina + 30 * UpgradeTreeRules.Magnitude(Tree));
                else if (EquippedAbility == ActiveAbility.Desafio && HasStateAuthority && trial != null && trial.Boss != null && trial.Boss.ParticipantCount > 1)
                    trial.Boss.RequestChallenge(this);
            }
            Stamina = Mathf.Min(MaxStamina, Stamina + 3 * Tree.Rank(17));
        }

        private void AcceptDefenseUpgrade(DamageOutcome outcome)
        {
            if (outcome != DamageOutcome.Parried && outcome != DamageOutcome.Evaded) return;
            ReactiveUntilTick = Runner.Tick.Raw + CombatRules.Ticks(2, Runner.DeltaTime);
            ReactiveParry = outcome == DamageOutcome.Parried;
            if (ReactiveParry) { LastParryTick = Runner.Tick.Raw; HasRecentParry = true; }
            else if (Tree.Rank(14) > 0 && Runner.Tick.Raw >= NextEvasionRestoreTick)
            {
                Stamina = Mathf.Min(MaxStamina, Stamina + 6);
                NextEvasionRestoreTick = Runner.Tick.Raw + CombatRules.Ticks(4, Runner.DeltaTime);
            }
        }
    }
}
