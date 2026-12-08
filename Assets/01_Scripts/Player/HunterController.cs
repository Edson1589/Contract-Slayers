using Fusion;
using Fusion.Addons.SimpleKCC;
using UnityEngine;

namespace ContractSlayers
{
    [DefaultExecutionOrder(-10)] // Resolve sword contact before the boss settles this tick's outcome.
    [RequireComponent(typeof(NetworkObject), typeof(SimpleKCC), typeof(MeleeHitbox))]
    public sealed partial class HunterController : Combatant, IAfterTick
    {
        [SerializeField] private HunterDefinition definition;
        [SerializeField] private CombatDefinition combat;
        [SerializeField] private SimpleKCC kcc;
        [SerializeField] private Animator animator;
        [SerializeField] private MeleeHitbox hitbox;
        [Networked] public float Stamina { get; private set; }
        [Networked] public NetworkBool IsSprinting { get; private set; }
        [Networked] public AttemptPhase Phase { get; private set; }
        [Networked] public HunterAction Action { get; private set; }
        [Networked] public int HealingCharges { get; private set; }
        [Networked] public int FlaskUses { get; private set; }
        [Networked] public int ParrySequence { get; private set; }
        [Networked] public int PerfectDodgeSequence { get; private set; }
        [Networked] public int ImpactSequence { get; private set; }
        [Networked] public int ImpactActionTick { get; private set; }
        [Networked] public HunterImpact Impact { get; private set; }
        [Networked] public Vector3 ImpactPoint { get; private set; }
        internal HunterImpact ImpactKind => (HunterImpact)((int)Impact & 3);
        internal bool ImpactWasWeakPoint => (Impact & HunterImpact.WeakPoint) != 0;
        internal HunterVfxSurface ImpactSurface => (HunterVfxSurface)((int)Impact >> 3);
        [Networked] private int ActionStartedTick { get; set; }
        [Networked] private int RecoveryTicks { get; set; }
        [Networked] private HunterAction BufferedAction { get; set; }
        [Networked] private int BufferExpiresTick { get; set; }
        [Networked] private Vector3 BufferedDodgeDirection { get; set; }
        [Networked] private int RefundedStrike { get; set; }
        [Networked] private NetworkBool PerfectDodgeRewarded { get; set; }
        [Networked] private NetworkBool HealApplied { get; set; }
        [Networked] private NetworkBool ParryEligible { get; set; }
        [Networked] private Vector3 DodgeDirection { get; set; }
        [Networked] private TickTimer RegenerationTimer { get; set; }
        [Networked] private Vector3 LocomotionVelocity { get; set; }
        [Networked] private Vector3 SpawnPosition { get; set; }
        [Networked] private float SpawnYaw { get; set; }
        [Networked] public int SwordRank { get; private set; }
        [Networked] public int ShieldRank { get; private set; }
        [Networked] public int TechniqueSequence { get; private set; }
        [Networked] public ActiveAbility EquippedAbility { get; private set; }
        [Networked] public ActiveAbilityState AbilityState { get; private set; }
        [Networked] public int HealthPoints { get; private set; }
        [Networked] public int StaminaPoints { get; private set; }
        [Networked] public int SpeedPoints { get; private set; }
        [Networked] private int LastInputSequence { get; set; }
        [Networked] private TickTimer MovementSlowTimer { get; set; }
        internal bool EncounterSlowed => !MovementSlowTimer.ExpiredOrNotRunning(Runner);
        [Networked] private float MovementSlowMultiplier { get; set; }
        private TrialSession trial;
        private int swordTick = int.MinValue;
        private Vector3 swordTickOrigin;
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int PlaybackId = Animator.StringToHash("PlaybackSpeed");
        private static readonly int SprintingId = Animator.StringToHash("Sprinting");
        public HunterDefinition Definition => definition;
        public CombatDefinition Combat => combat;
        public MeleeHitbox Hitbox => hitbox;
        public override CombatTeam Team => CombatTeam.Hunters;
        public override float MaxHealth => definition.MaxHealth * (1 + Mathf.Min(.12f, .06f * Tree.Rank(5)));
        public float MaxStamina => UpgradeTreeRules.MaxStamina(definition.MaxStamina, Tree);
        public float PlanarSpeed => new Vector2(kcc.RealVelocity.x, kcc.RealVelocity.z).magnitude;
        public float MoveSpeedMultiplier => UpgradeTreeRules.Speed(Tree, BootsRank, RuinArmor);
        public float AbilityCooldownSeconds => Mathf.Max(0, AbilityState.ReadyTick - Runner.Tick.Raw) * Runner.DeltaTime;
        public float AbilityActiveSeconds => Mathf.Max(0, AbilityState.ExpiresTick - Runner.Tick.Raw) * Runner.DeltaTime;
        public bool JuramentoSwing => CombatRules.IsAttack(Action) && TechniqueActive(ActiveAbility.Juramento);
        public int ActionElapsedTicks => Runner.Tick.Raw - ActionStartedTick;
        internal int VisualActionStamp => ActionStartedTick;
        internal bool VisualGrounded => kcc.IsGrounded;
        internal Vector3 VisualDodgeDirection => DodgeDirection;
        internal string VisualArena => trial != null && trial.SceneContext != null ? trial.SceneContext.gameObject.scene.name : gameObject.scene.name;
        private float VisualTime => HasStateAuthority || HasInputAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime;
        public int VisualElapsedTicks => CombatRules.RenderElapsedTicks(ActionStartedTick, VisualTime, Runner.DeltaTime);
        internal float VisualElapsedTickTime => Mathf.Max(0, VisualTime / Runner.DeltaTime - ActionStartedTick);
        internal float VisualMovementSlowRemaining => MovementSlowTimer.TargetTick is int tick ?
            Mathf.Max(0, tick * Runner.DeltaTime - VisualTime) : 0;
        public ActionWindow VisualWindow => Timing != null ? CombatRules.Window(Timing, VisualElapsedTicks, Runner.DeltaTime) : Window;
        public bool IsVisuallyParrying => Action == HunterAction.Block && ParryEligible && VisualElapsedTicks < CombatRules.Ticks(combat.ParryWindow, Runner.DeltaTime);
        public ActionTiming Timing => combat.GetAttack(Action)?.Timing ?? (Action == HunterAction.Dodge ? combat.Dodge : Action == HunterAction.Heal ? combat.Heal : null);
        public ActionWindow Window => Timing != null ? CombatRules.Window(Timing, ActionElapsedTicks, Runner.DeltaTime) :
            Action == HunterAction.Block ? ActionWindow.Active : Action is HunterAction.Staggered or HunterAction.BlockRecovery or HunterAction.TechniqueCut ? ActionWindow.Recovery : ActionWindow.None;
        public bool IsInvulnerable => Action == HunterAction.Dodge && Window == ActionWindow.Active;
        public bool IsParrying => Action == HunterAction.Block && ParryEligible && ActionElapsedTicks < CombatRules.Ticks(combat.ParryWindow, Runner.DeltaTime);
        public bool ComboWindowOpen => CombatRules.IsLight(Action) &&
            CombatRules.TotalTicks(Timing, Runner.DeltaTime) - ActionElapsedTicks <= CombatRules.Ticks(combat.InputBufferSeconds, Runner.DeltaTime);

        public override void Spawned()
        {
            animator.applyRootMotion = false;
            trial = FindAnyObjectByType<TrialSession>();
            if (HasStateAuthority)
            {
                EquippedAbility = ActiveAbility.Impulso;
                SpawnPosition = transform.position;
                SpawnYaw = transform.eulerAngles.y;
                ResetHunter();
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (Recording) { var metrics = Metrics; metrics.Phases |= 1 << (trial.Boss.Phase - 1); Metrics = metrics; }
            // The owner predicts rollback-backed actions; only State Authority resolves hitboxes and final damage.
            if (!HasStateAuthority && !HasInputAuthority) return;
            swordTick = int.MinValue;
            if (!GetInput(out HunterNetworkInput input)) input = default;
            if (!PrivateRoomRules.FreshInput(input.Sequence, LastInputSequence)) { input.Presses = default; input.TestAttack = TrainingAttack.None; }
            else LastInputSequence = input.Sequence;
            if (input.Presses.IsSet(HunterButton.Reset))
            {
                if (Runner.GameMode != GameMode.Single && (trial == null || !trial.IsRefuge)) { kcc.Move(Vector3.zero); return; }
                if (trial != null && !trial.CanResetAttempt && !(Runner.GameMode != GameMode.Single && trial.IsRefuge)) { kcc.Move(Vector3.zero); return; }
                ResetHunter();
                if (Runner.GameMode == GameMode.Single && trial != null) trial.RestoreTraining();
                kcc.Move(Vector3.zero);
                return;
            }
            if (Phase == AttemptPhase.Victory || Phase == AttemptPhase.Defeat || Phase == AttemptPhase.Abandoned)
            {
                kcc.Move(Vector3.zero);
                return;
            }
            if (!IsStanding) { kcc.Move(Vector3.zero); return; }
            if (WaitingForArenaCombat) input = input.MovementOnly();
            ApplyTechniqueHealing();
            if (input.TestAttack != TrainingAttack.None && Runner.GameMode == GameMode.Single && trial != null)
                trial.EmitTestAttack(input.TestAttack);
            if (!HunterResourceRules.IsFinite(input.CameraYaw) ||
                !HunterResourceRules.IsFinite(input.Move.x) || !HunterResourceRules.IsFinite(input.Move.y)) input = default;
            var move = Vector2.ClampMagnitude(input.Move, 1f);
            var direction = Quaternion.Euler(0f, input.CameraYaw, 0f) * new Vector3(move.x, 0f, move.y);
            RescueHeld = input.Buttons.IsSet(HunterButton.Interact) && move.sqrMagnitude < 0.01f && Action == HunterAction.Ready &&
                !input.Presses.IsSet(HunterButton.LightAttack) && !input.Presses.IsSet(HunterButton.HeavyAttack) &&
                !input.Presses.IsSet(HunterButton.Dodge) && !input.Presses.IsSet(HunterButton.Heal) &&
                !input.Presses.IsSet(HunterButton.Ability) && !input.Buttons.IsSet(HunterButton.Block);
            if (!input.Buttons.IsSet(HunterButton.Interact)) RescueReleaseRequired = false;
            if (IsRescuing && RescueHeld) { LocomotionVelocity = Vector3.zero; kcc.Move(EncounterPullVelocity); return; }
            Vector3 movementOrigin = kcc.Position;
            CaptureAction(input, direction);
            HunterAction previousAction = Action;
            var timing = Timing;
            bool finished = timing != null
                ? ActionElapsedTicks >= CombatRules.TotalTicks(timing, Runner.DeltaTime)
                : (Action is HunterAction.Staggered or HunterAction.BlockRecovery or HunterAction.TechniqueCut) && ActionElapsedTicks >= RecoveryTicks;
            if (finished) Enter(HunterAction.Ready, keepBuffer: true);

            bool dashed = TryStartDodge();
            bool techniqueHandledAction = !dashed && BufferedAction != HunterAction.Dodge && UpdateTechnique(input, direction);
            bool stepped = techniqueHandledAction && EquippedAbility == ActiveAbility.ReturnStep;
            if (!dashed && !techniqueHandledAction) UpdateAction(input, direction, previousAction);
            if (Action == HunterAction.Heal && Window == ActionWindow.Active && !HealApplied && !HealthRestorationBlocked)
            {
                float health = Health;
                int charges = HealingCharges;
                if (CombatRules.TryApplyFlask(ref health, ref charges, MaxHealth, UpgradeTreeRules.FlaskFraction(FlaskRank)))
                {
                    RecordHealing(health - Health, true);
                    Health = health;
                    HealingCharges = charges;
                    // The recovery cue waits for confirmation, while health and charges still predict.
                    if (HasStateAuthority) FlaskUses++;
                    HealApplied = true;
                }
            }

            IsSprinting = !stepped && Action == HunterAction.Ready && input.Buttons.IsSet(HunterButton.Sprint) &&
                move.sqrMagnitude > .01f && (IsSprinting || UnlimitedStamina || Stamina >= definition.SprintStartStamina) &&
                TrySpendStamina(definition.SprintCostPerSecond * Runner.DeltaTime);
            if (!IsSprinting && RegenerationTimer.ExpiredOrNotRunning(Runner))
                Stamina = HunterResourceRules.Regenerate(Stamina, MaxStamina,
                    definition.StaminaRegeneration * (1 + .06f * Tree.Rank(12)) * (Action == HunterAction.Block ? 0.5f : 1f), Runner.DeltaTime);

            var velocity = MoveVelocity(direction, input.CameraYaw, stepped);
            if (HasStateAuthority && CombatRules.IsAttack(Action) && Window == ActionWindow.Active)
            {
                swordTick = Runner.Tick.Raw;
                swordTickOrigin = movementOrigin + Vector3.up;
            }
            kcc.Move(velocity + (!stepped && Action != HunterAction.Dodge ? EncounterPullVelocity : Vector3.zero));
            if (trial == null || trial.Boss == null) ResolveSwordTick();
            // Resolve test hits after this tick's defensive intent and KCC displacement.
            if (Runner.GameMode == GameMode.Single && trial != null) trial.ResolveTrainingTick();
            if (Runner.GameMode == GameMode.Single && trial != null) trial.ResolveExpeditionTick(input);
        }

        void IAfterTick.AfterTick() => ResolveSwordTick();

        private void ResolveSwordTick()
        {
            if (!HasStateAuthority || swordTick != Runner.Tick.Raw || !CombatRules.IsAttack(Action)) return;
            swordTick = int.MinValue;
            hitbox.ResolveSword(combat.GetAttack(Action), swordTickOrigin, kcc.Position + Vector3.up, kcc.TransformDirection,
                JuramentoSwing ? ActiveAbilityState.JuramentoReach(Tree) : 0);
        }

        private Vector3 MoveVelocity(Vector3 direction, float cameraYaw, bool stepped)
        {
            var attack = combat.GetAttack(Action);
            var window = Window;
            bool dashing = Action == HunterAction.Dodge && window == ActionWindow.Active;
            if (stepped || dashing || (attack == null && Action is not (HunterAction.Ready or HunterAction.Block or HunterAction.Dodge)))
            {
                LocomotionVelocity = Vector3.zero;
                return dashing ? DodgeDirection * combat.DodgeSpeed : Vector3.zero;
            }

            float delta = Runner.DeltaTime;
            float speed = (IsSprinting ? definition.SprintSpeed : definition.WalkSpeed) * MoveSpeedMultiplier;
            if (TechniqueActive(ActiveAbility.Zarpazo)) speed += ActiveAbilityState.ZarpazoSpeed;
            if (EncounterSlowed) speed *= MovementSlowMultiplier;
            if (attack != null)
            {
                speed *= combat.AttackMoveMultiplier * (window == ActionWindow.Active ? .5f : 1f);
                if (window == ActionWindow.Windup) AimWindup(attack, direction, delta);
            }
            else if (Action == HunterAction.Block)
            {
                speed *= combat.BlockMoveMultiplier;
                Face(Quaternion.Euler(0, cameraYaw, 0) * Vector3.forward, false);
            }
            else if (direction.sqrMagnitude > .001f) Face(direction, false);

            Vector3 desired = direction * speed;
            Vector3 previous = LocomotionVelocity;
            if (attack != null || Action == HunterAction.Block || EncounterSlowed)
                previous = Vector3.ClampMagnitude(previous, speed);
            bool slowing = previous.sqrMagnitude > .000001f &&
                (Vector3.Dot(previous, desired) <= 0 || desired.sqrMagnitude < previous.sqrMagnitude);
            float rate = slowing ? definition.MoveDeceleration : definition.MoveAcceleration;
            LocomotionVelocity = Vector3.MoveTowards(previous, desired, rate * delta);
            if (Action == HunterAction.Light1 && window == ActionWindow.Windup)
                return LocomotionVelocity + kcc.TransformDirection * (combat.FirstLightStepDistance / (CombatRules.Ticks(attack.Timing.Windup, delta) * delta));
            return LocomotionVelocity;
        }

        private void AimWindup(AttackDefinition attack, Vector3 direction, float delta)
        {
            Vector3 forward = kcc.TransformDirection;
            if (direction.sqrMagnitude > .001f)
                forward = Vector3.RotateTowards(forward, direction.normalized, combat.AttackTurnSpeed * delta * Mathf.Deg2Rad, 0);
            if (combat.AttackAssistAngle > 0 && combat.AttackAssistTurnSpeed > 0)
            {
                Vector3 assisted = hitbox.AssistDirection(kcc.Position + Vector3.up, forward, attack.Range + combat.AttackAssistReach, combat.AttackAssistAngle);
                forward = Vector3.RotateTowards(forward, assisted, combat.AttackAssistTurnSpeed * delta * Mathf.Deg2Rad, 0);
            }
            Face(forward, true);
        }

        internal void ApplyMovementSlow(float multiplier, float seconds)
        {
            if (!HasStateAuthority || !IsStanding) return;
            MovementSlowMultiplier = Mathf.Clamp(multiplier, .25f, 1);
            MovementSlowTimer = TickTimer.CreateFromSeconds(Runner, Mathf.Max(.1f, seconds));
        }

        internal void ClearMovementSlow()
        {
            if (HasStateAuthority) MovementSlowTimer = TickTimer.None;
        }

        private void CaptureAction(HunterNetworkInput input, Vector3 direction)
        {
            if (input.Buttons.IsSet(HunterButton.ActionsSuppressed))
            {
                BufferedAction = HunterAction.Ready;
                return;
            }

            var presses = input.Presses;
            var requested = presses.IsSet(HunterButton.Dodge) ? HunterAction.Dodge :
                presses.IsSet(HunterButton.HeavyAttack) ? HunterAction.Heavy :
                presses.IsSet(HunterButton.Heal) && HealingCharges > 0 && !HealthRestorationBlocked ? HunterAction.Heal :
                presses.IsSet(HunterButton.LightAttack) ? HunterAction.Light1 :
                presses.IsSet(HunterButton.Block) ? HunterAction.Block : HunterAction.Ready;
            int tick = Runner.Tick.Raw;
            BufferedAction = CombatRules.BufferedAction(BufferedAction, BufferExpiresTick, requested, tick);
            if (requested == HunterAction.Ready || BufferedAction != requested) return;
            BufferExpiresTick = tick + CombatRules.Ticks(combat.InputBufferSeconds, Runner.DeltaTime);
            if (requested == HunterAction.Dodge)
                BufferedDodgeDirection = direction.sqrMagnitude > .001f ? direction.normalized : -kcc.TransformDirection;
        }

        private bool TryStartDodge()
        {
            if (BufferedAction != HunterAction.Dodge || !CombatRules.CanStartDodge(Action)) return false;
            BufferedAction = HunterAction.Ready;
            if (!TrySpendStamina(combat.DodgeCost * UpgradeTreeRules.DodgeCostMultiplier(Tree, HeathAmulet))) return false;
            if (CombatRules.IsAttack(Action)) hitbox.BeginStrike();
            DodgeDirection = BufferedDodgeDirection;
            PerfectDodgeRewarded = false;
            Enter(HunterAction.Dodge);
            return true;
        }

        private void UpdateAction(HunterNetworkInput input, Vector3 direction, HunterAction previousAction)
        {
            bool guardHeld = input.Buttons.IsSet(HunterButton.Block);
            if (Action == HunterAction.Block)
            {
                if (BufferedAction == HunterAction.Block) BeginBlock(input.CameraYaw, true);
                if (!guardHeld && !IsParrying) Recover(HunterAction.BlockRecovery, combat.BlockReleaseRecovery, keepBuffer: true);
                return;
            }
            if (Action != HunterAction.Ready) return;

            var requested = BufferedAction;
            BufferedAction = HunterAction.Ready;
            if (CombatRules.IsAttack(requested)) BeginAttack(CombatRules.ComboFollowUp(previousAction, requested), direction, input.CameraYaw);
            else if (requested == HunterAction.Heal && HealingCharges > 0 && !HealthRestorationBlocked)
            {
                HealApplied = false;
                Enter(HunterAction.Heal);
            }
            else if (guardHeld || requested == HunterAction.Block) BeginBlock(input.CameraYaw, requested == HunterAction.Block);
        }

        private void BeginBlock(float cameraYaw, bool pressed)
        {
            Enter(HunterAction.Block);
            ParryEligible = pressed && TrySpendStamina(combat.ParryCost);
            Face(Quaternion.Euler(0, cameraYaw, 0) * Vector3.forward, true);
        }

        private void BeginAttack(HunterAction action, Vector3 direction, float cameraYaw)
        {
            if (!TrySpendStamina(combat.GetAttack(action).StaminaCost)) return;
            Enter(action);
            hitbox.BeginStrike();
            Face(direction.sqrMagnitude > 0.001f ? direction : Quaternion.Euler(0, cameraYaw, 0) * Vector3.forward, true);
        }

        private void Enter(HunterAction action, bool keepBuffer = false)
        {
            Action = action;
            ActionStartedTick = Runner.Tick.Raw;
            if (!keepBuffer) BufferedAction = HunterAction.Ready;
            ParryEligible = false;
            IsSprinting = false;
        }

        private void Recover(HunterAction action, float seconds, bool keepBuffer = false)
        {
            Enter(action, keepBuffer);
            RecoveryTicks = CombatRules.Ticks(seconds, Runner.DeltaTime);
        }

        private void Face(Vector3 direction, bool immediate)
        {
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            kcc.SetLookRotation(0, immediate ? yaw : Mathf.MoveTowardsAngle(kcc.GetLookRotation().y, yaw, definition.TurnSpeed * Runner.DeltaTime));
        }

        private bool TrySpendStamina(float cost)
        {
            if (UnlimitedStamina) return true;
            float remaining = Stamina;
            if (!HunterResourceRules.TrySpend(ref remaining, cost)) return false;
            Stamina = remaining;
            if (cost > 0) RegenerationTimer = TickTimer.CreateFromSeconds(Runner, definition.RegenerationDelay);
            return true;
        }

        private bool WaitingForArenaCombat => Phase == AttemptPhase.Preparation && trial != null && trial.SceneContext is { IsRefuge: false };

        protected override HitResolution ResolveHit(MeleeHitbox source, AttackDefinition attack, bool weakPoint)
        {
            if (!IsStanding || WaitingForArenaCombat || Phase == AttemptPhase.Victory || Phase == AttemptPhase.Defeat || Phase == AttemptPhase.Abandoned)
                return new HitResolution(DamageOutcome.Rejected);
            return CombatRules.ResolveDefense(attack, IsInvulnerable, Action == HunterAction.Block,
                CombatRules.InArc(kcc.TransformDirection, source.Origin - AimPoint, combat.BlockArc),
                IsParrying, UnlimitedStamina ? float.MaxValue : Stamina, combat.BlockDamageMultiplier,
                CombatRules.RoundApplied(combat.ParryPostureContribution * (1 + Mathf.Min(.35f, .12f * Tree.Rank(9)))),
                UpgradeTreeRules.Block(Tree, ShieldRank, MonolithShield,
                    source.GetComponentInParent<BossController>() is BossController boss && boss.ActionPattern == BossPattern.Stomp && !attack.Unblockable),
                UpgradeTreeRules.Mitigation(Tree, ArmorRank, RuinArmor && attack.IsArea && source.GetComponentInParent<BossController>() != null),
                TechniqueActive(ActiveAbility.Bastion));
        }

        internal bool IsHeavySword(MeleeHitbox source) => source == hitbox && Action == HunterAction.Heavy;

        public override void OnAttackResolved(HitResolution result)
        {
            if (!HasStateAuthority || result.Damage <= 0 || !CombatRules.IsAttack(Action)) return;
            ReactiveUntilTick = 0;
            ReactiveCharge = 0;
        }

        internal void ConfirmSwordHit(AttackDefinition attack, int strike, float damage)
        {
            if (!HasStateAuthority || !CombatRules.CanRefundStrike(strike, RefundedStrike, damage)) return;
            RefundedStrike = strike;
            Stamina = HunterResourceRules.Regenerate(Stamina, MaxStamina, attack.StaminaOnHit, 1);
        }

        internal void ConfirmPerfectDodge(DamageOutcome outcome)
        {
            if (!HasStateAuthority || Action != HunterAction.Dodge) return;
            int perfectTicks = CombatRules.Ticks(Mathf.Min(combat.PerfectDodgeWindow, combat.Dodge.Active), Runner.DeltaTime);
            if (!CombatRules.IsPerfectDodge(outcome, PerfectDodgeRewarded, ActionElapsedTicks, perfectTicks)) return;
            PerfectDodgeRewarded = true;
            Stamina = HunterResourceRules.Regenerate(Stamina, MaxStamina, MaxStamina * combat.PerfectDodgeStaminaFraction, 1);
            PerfectDodgeSequence++;
        }

        internal void RecordImpact(Vector3 point, bool brokePosture, Combatant target, bool weakPoint = false,
            HunterAction swing = HunterAction.Ready, int swingTick = -1)
        {
            ImpactPoint = point;
            ImpactActionTick = swingTick;
            var kind = brokePosture ? HunterImpact.PostureBreak : swing switch
            {
                HunterAction.Heavy => HunterImpact.Heavy,
                HunterAction.Light3 => HunterImpact.Finisher,
                _ => HunterImpact.Light
            };
            var surface = target switch
            {
                BossController boss when boss.IsBeast => HunterVfxSurface.Flesh,
                BossController boss when boss.IsMonolith || boss.IsSovereign => weakPoint ? HunterVfxSurface.Spectral : HunterVfxSurface.Stone,
                EncounterSummon summon => summon.ImpactSurface,
                TrainingDummy => HunterVfxSurface.Wood,
                _ => HunterVfxSurface.Metal
            };
            // Keep the existing replicated impact field and reserve its lower three bits for kind and weak point.
            Impact = kind | (weakPoint ? HunterImpact.WeakPoint : 0) | (HunterImpact)((int)surface << 3);
            ImpactSequence++;
        }

        protected override void OnHitResolved(HitResolution result, MeleeHitbox source)
        {
            if (Recording)
            {
                var metrics = Metrics; metrics.LifeLost += result.Damage;
                if (Health <= 0 && Cooperation.Life == HunterLifeState.Standing) metrics.Falls++;
                Metrics = metrics;
            }
            if (result.Damage > 0) { RescueReleaseRequired = true; CancelRescue(); }
            if (result.StaminaCost > 0) TrySpendStamina(result.StaminaCost);
            AcceptDefenseUpgrade(result.Outcome);
            if (result.Outcome == DamageOutcome.Parried)
            {
                ParryEligible = false;
                // Keep the cue sequence across attempt resets to prevent replayed presentation.
                ParrySequence++;
            }
            if (Health <= 0)
            {
                ClearMovementSlow();
                var state = Cooperation;
                state.Fall(trial != null && trial.Boss != null ? trial.Boss.ParticipantCount : 1, Runner.Tick.Raw, Runner.DeltaTime, HealthRestorationBlocked);
                Cooperation = state;
                ReleaseRescuer();
                var technique = AbilityState;
                technique.EndEffect();
                AbilityState = technique;
                Enter(HunterAction.Dead);
                kcc.ResetVelocity();
            }
            else if (result.Outcome == DamageOutcome.GuardBroken) Recover(HunterAction.Staggered, combat.GuardBreakDuration - .20f * Tree.Rank(8));
            else if (result.Damage > 0 && Action == HunterAction.Heal) Recover(HunterAction.Staggered, combat.HealInterruptRecovery);
        }

        private void ResetHunter()
        {
            ClearMovementSlow();
            ResetResources();
            kcc.SetPosition(SpawnPosition);
            kcc.SetLookRotation(0f, SpawnYaw);
            kcc.ResetVelocity();
        }

        private void ResetResources()
        {
            CancelRescue(); ReleaseRescuer();
            Cooperation = default; RescueHeld = false; RescueReleaseRequired = false;
            Phase = AttemptPhase.Preparation;
            Health = MaxHealth;
            Stamina = MaxStamina;
            HealingCharges = combat.HealingCharges;
            if (HasStateAuthority) FlaskUses = 0;
            Enter(HunterAction.Ready);
            HealApplied = false;
            ClearFeedback();
            RecoveryTicks = 0;
            DodgeDirection = Vector3.zero;
            hitbox.BeginStrike();
            LocomotionVelocity = Vector3.zero;
            RegenerationTimer = TickTimer.None;
            AbilityState = default;
            ReactiveUntilTick = ReactiveCharge = NextEvasionRestoreTick = 0;
            ReactiveParry = false;
        }

        public void FinishAttempt(AttemptPhase result)
        {
            if (!HasStateAuthority) return;
            CancelRescue(); ReleaseRescuer();
            var state = Cooperation; state.EndAttempt(); Cooperation = state;
            Phase = result;
            AbilityState = default;
            if (Health > 0 || Action != HunterAction.Dead) Enter(Health <= 0 ? HunterAction.Dead : HunterAction.Ready);
            HealApplied = false;
            hitbox.BeginStrike();
            LocomotionVelocity = Vector3.zero;
            kcc.ResetVelocity();
        }

        internal void ApplyProfileLoadout(PlayerProfile profile)
        {
            if (!HasStateAuthority || profile == null) return;
            ApplyNetworkLoadout(PrivateRoomRules.Loadout(profile));
        }

        internal void ApplyNetworkLoadout(RoomMember member)
        {
            if (!HasStateAuthority || !PrivateRoomRules.ValidLoadout(member) || Phase == AttemptPhase.Combat) return;
            SwordRank = member.SwordRank;
            ShieldRank = member.ShieldRank;
            Tree = member.Tree; AshSword = member.AshSword; HeathAmulet = member.HeathAmulet;
            MonolithShield = member.MonolithShield; CryptGauntlets = member.CryptGauntlets; GauntletsRank = member.GauntletsRank;
            ArmorRank = member.ArmorRank; BootsRank = member.BootsRank; FlaskRank = member.FlaskRank; RuinArmor = member.RuinArmor;
            HealthPoints = member.HealthPoints; StaminaPoints = member.StaminaPoints; SpeedPoints = member.SpeedPoints;
            EquippedAbility = member.Ability;
            AbilityState = default;
            Health = Mathf.Min(Health, MaxHealth); Stamina = Mathf.Min(Stamina, MaxStamina);
        }

        public void PlaceForPractice(Transform point)
        {
            if (point != null) PlaceForPractice(point.position, point.eulerAngles.y);
        }

        internal void PlaceForPractice(Vector3 position, float yaw)
        {
            if (!HasStateAuthority || trial == null || !trial.IsRefuge) return;
            kcc.SetPosition(position);
            kcc.SetLookRotation(0, yaw);
            kcc.ResetVelocity();
            LocomotionVelocity = Vector3.zero;
        }

        internal void PrepareTechniquePractice(ActiveAbility ability)
        {
            if (!HasStateAuthority || trial == null || !trial.IsRefuge) return;
            EquippedAbility = ability;
            AbilityState = default;
            if (ability == ActiveAbility.Replica) Health = MaxHealth * .6f;
            if (ability == ActiveAbility.Aliento) Stamina = 0;
        }

        public void PreparePracticeHealing()
        {
            if (HasStateAuthority && trial != null && trial.IsRefuge && trial.PracticeActive)
                Health = Mathf.Min(Health, MaxHealth * 0.6f);
        }

        public override void Render()
        {
            float speed = PlanarSpeed;
            bool planted = CombatRules.IsAttack(Action) || (Action == HunterAction.Dodge && VisualWindow == ActionWindow.Active);
            animator.SetFloat(SpeedId, planted ? 0 : speed, .05f, Time.deltaTime);
            animator.SetBool(SprintingId, IsSprinting && speed > 0.1f);
            animator.SetFloat(PlaybackId, Mathf.Clamp(speed /
                (IsSprinting ? definition.SprintAnimationSpeed : definition.WalkAnimationSpeed), 0.3f, 2.5f));
        }
    }
}
