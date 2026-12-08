using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterController
    {
        [Networked] public TreeAllocation Tree { get; private set; }
        [Networked] public NetworkBool AshSword { get; private set; }
        [Networked] public NetworkBool HeathAmulet { get; private set; }
        [Networked] public NetworkBool MonolithShield { get; private set; }
        [Networked] public NetworkBool CryptGauntlets { get; private set; }
        [Networked] public int GauntletsRank { get; private set; }
        [Networked] public int ArmorRank { get; private set; }
        [Networked] public int BootsRank { get; private set; }
        [Networked] public int FlaskRank { get; private set; }
        [Networked] public NetworkBool RuinArmor { get; private set; }
        [Networked] private int ReactiveCharge { get; set; }
        [Networked] private int ReactiveUntilTick { get; set; }
        [Networked] private NetworkBool ReactiveParry { get; set; }
        [Networked] private int NextEvasionRestoreTick { get; set; }

        private readonly Collider[] stepOverlaps = new Collider[16];
        private readonly RaycastHit[] stepHits = new RaycastHit[16];

        public bool ReturnStepOpen => TechniqueActive(ActiveAbility.ReturnStep);
        public bool ReturnStepBlocked => EquippedAbility == ActiveAbility.ReturnStep && AbilityState.IsReturnBlocked(Runner.Tick.Raw);
        public Vector3 ReturnStepAnchor => AbilityState.ReturnAnchor;

        private bool ReactiveHit => Runner.Tick.Raw < ReactiveUntilTick;
        public float TechniqueCooldown => CampaignRules.AbilityCooldown(EquippedAbility, Tree);
        public bool UnlimitedStamina => TechniqueActive(ActiveAbility.Aliento);
        private bool TechniqueActive(ActiveAbility ability) => EquippedAbility == ability && AbilityState.IsActive(Runner.Tick.Raw);
        public float SwordPosture(AttackDefinition attack, bool finalRecovery) =>
            UpgradeTreeRules.Posture(Tree, attack.PostureContribution, attack == combat.HeavyAttack,
                CryptGauntlets, finalRecovery, GauntletsRank);

        public override float ResolveOutgoingDamage(AttackDefinition attack, float damage)
        {
            if (EquippedAbility == ActiveAbility.Corte && attack == ActiveAbilityState.Cut(Tree)) return damage;
            float multiplier = UpgradeTreeRules.Damage(Tree, SwordRank, Action, ReactiveHit,
                AshSword, ReactiveHit && ReactiveParry, HeathAmulet);
            return damage * multiplier + (damage > 0 && TechniqueActive(ActiveAbility.Impulso) ? ActiveAbilityState.ImpulsoDamage(Tree) : 0);
        }

        private bool UpdateTechnique(HunterNetworkInput input, Vector3 direction)
        {
            int tick = Runner.Tick.Raw;
            var state = AbilityState;
            if (input.Buttons.IsSet(HunterButton.ActionsSuppressed))
            {
                state.ClearBufferedActivation();
                AbilityState = state;
                return false;
            }
            bool pressed = input.Presses.IsSet(HunterButton.Ability);
            if (ReturnStepOpen)
                return pressed && TryMoveReturnStep(ref state, state.ReturnAnchor, returning: true);

            bool activated = state.TryActivateBuffered(pressed, EquippedAbility, Action, tick, Runner.DeltaTime, Tree);
            if (activated && EquippedAbility == ActiveAbility.ReturnStep)
            {
                Vector3 forward = direction.sqrMagnitude > .001f ? direction.normalized : kcc.TransformDirection;
                return TryMoveReturnStep(ref state, kcc.Position + forward * ActiveAbilityState.ReturnStepDistance, returning: false);
            }
            AbilityState = state;
            if (!activated) return false;
            TechniqueSequence++;
            TechniquePoseTick = tick;
            if (HasStateAuthority && EquippedAbility == ActiveAbility.Bastion && trial != null && trial.TechniquePractice == EquippedAbility)
                trial.EmitTestAttack(TrainingAttack.Unblockable);
            if (EquippedAbility != ActiveAbility.Corte) return false;
            Face(direction.sqrMagnitude > .001f ? direction : Quaternion.Euler(0, input.CameraYaw, 0) * Vector3.forward, true);
            hitbox.BeginStrike();
            hitbox.Resolve(ActiveAbilityState.Cut(Tree));
            if (Phase != AttemptPhase.Victory && Phase != AttemptPhase.Defeat) Recover(HunterAction.TechniqueCut, .25f);
            return true;
        }

        private bool TryMoveReturnStep(ref ActiveAbilityState state, Vector3 requested, bool returning)
        {
            Vector3 origin = kcc.Position;
            var settings = kcc.Settings;
            if (!CombatRules.TryStepDestination(Runner.GetPhysicsScene(), origin, requested, settings.Radius, settings.Height,
                settings.Extent, settings.CollisionLayerMask, stepOverlaps, stepHits, kcc.Collider, returning, out var destination))
            {
                if (!returning)
                {
                    state.ReadyTick = AbilityState.ReadyTick;
                    state.EndEffect();
                }
                state.ReportBlockedReturn(Runner.Tick.Raw, Runner.DeltaTime);
                AbilityState = state;
                return false;
            }

            if (returning) state.TryConsumeReturn(Runner.Tick.Raw);
            else state.ReturnAnchor = origin;
            AbilityState = state;
            TechniqueSequence++;
            TechniquePoseTick = Runner.Tick.Raw;
            if (Action != HunterAction.Staggered) Enter(HunterAction.Ready);
            kcc.SetPosition(destination);
            kcc.ResetVelocity();
            return true;
        }

        private void ApplyTechniqueHealing()
        {
            if (!HasStateAuthority || EquippedAbility != ActiveAbility.Replica) return;
            var state = AbilityState;
            if (!state.TryHeal(Runner.Tick.Raw, Runner.DeltaTime)) return;
            AbilityState = state;
            if (HealthRestorationBlocked) return;
            float restored = Mathf.Clamp(MaxHealth - Health, 0, ActiveAbilityState.BrasaHealing(Tree));
            Health += restored;
            RecordHealing(restored);
        }

        private void AcceptDefenseUpgrade(DamageOutcome outcome)
        {
            if (outcome != DamageOutcome.Parried && outcome != DamageOutcome.Evaded) return;
            ReactiveUntilTick = Runner.Tick.Raw + CombatRules.Ticks(2, Runner.DeltaTime);
            ReactiveParry = outcome == DamageOutcome.Parried;
            ReactiveCharge = 0;
            if (!ReactiveParry && Tree.Rank(14) > 0 && Runner.Tick.Raw >= NextEvasionRestoreTick)
            {
                Stamina = Mathf.Min(MaxStamina, Stamina + 6);
                NextEvasionRestoreTick = Runner.Tick.Raw + CombatRules.Ticks(4, Runner.DeltaTime);
            }
        }
    }
}
