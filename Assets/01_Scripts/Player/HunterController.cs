using Fusion;
using Fusion.Addons.SimpleKCC;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(NetworkObject), typeof(SimpleKCC), typeof(MeleeHitbox))]
    public sealed partial class HunterController : Combatant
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
        [Networked] public int ImpactSequence { get; private set; }
        [Networked] public HunterImpact Impact { get; private set; }
        [Networked] public Vector3 ImpactPoint { get; private set; }
        internal HunterImpact ImpactKind => (HunterImpact)((int)Impact & 3);
        internal bool ImpactWasWeakPoint => (Impact & HunterImpact.WeakPoint) != 0;
        internal HunterVfxSurface ImpactSurface => (HunterVfxSurface)((int)Impact >> 3);
        [Networked] private int ActionStartedTick { get; set; }
        [Networked] private int RecoveryTicks { get; set; }
        [Networked] private HunterAction QueuedAttack { get; set; }
        [Networked] private NetworkBool DodgeQueued { get; set; }
        [Networked] private NetworkBool HealApplied { get; set; }
        [Networked] private NetworkBool ParryEligible { get; set; }
        [Networked] private Vector3 DodgeDirection { get; set; }
        [Networked] private TickTimer RegenerationTimer { get; set; }
        [Networked] private NetworkBool SprintExhausted { get; set; }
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
        internal float VisualMovementSlowRemaining => MovementSlowTimer.TargetTick is int tick ?
            Mathf.Max(0, tick * Runner.DeltaTime - VisualTime) : 0;
        public ActionWindow VisualWindow => Timing != null ? CombatRules.Window(Timing, VisualElapsedTicks, Runner.DeltaTime) : Window;
        public bool IsVisuallyParrying => Action == HunterAction.Block && ParryEligible && VisualElapsedTicks < CombatRules.Ticks(combat.ParryWindow, Runner.DeltaTime);
        public ActionTiming Timing => combat.GetAttack(Action)?.Timing ?? (Action == HunterAction.Dodge ? combat.Dodge : Action == HunterAction.Heal ? combat.Heal : null);
        public ActionWindow Window => Timing != null ? CombatRules.Window(Timing, ActionElapsedTicks, Runner.DeltaTime) :
            Action == HunterAction.Block ? ActionWindow.Active : Action is HunterAction.Staggered or HunterAction.BlockRecovery or HunterAction.TechniqueCut ? ActionWindow.Recovery : ActionWindow.None;
        public bool IsInvulnerable => Action == HunterAction.Dodge && Window == ActionWindow.Active;
        public bool IsParrying => Action == HunterAction.Block && ParryEligible && ActionElapsedTicks < CombatRules.Ticks(combat.ParryWindow, Runner.DeltaTime);
        public bool ComboWindowOpen => CombatRules.IsLight(Action) && CombatRules.CanChain(Action, Timing, ActionElapsedTicks,
            Runner.DeltaTime, combat.ComboWindowFrom, combat.ComboWindowTo);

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
            if (IsRescuing && RescueHeld) { kcc.Move(EncounterPullVelocity); return; }
            Vector3 movementOrigin = kcc.Position;
            bool techniqueHandledAction = UpdateTechnique(input, direction);
            bool stepped = techniqueHandledAction && EquippedAbility == ActiveAbility.ReturnStep;
            if (!techniqueHandledAction) UpdateAction(input, direction);
            if (CombatRules.IsAttack(Action) && Window == ActionWindow.Active)
                hitbox.Resolve(combat.GetAttack(Action), JuramentoSwing ? ActiveAbilityState.JuramentoReach(Tree) : 0);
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

            bool sprintHeld = input.Buttons.IsSet(HunterButton.Sprint);
            if (!sprintHeld || UnlimitedStamina) SprintExhausted = false;
            IsSprinting = false;
            if (!stepped && Action == HunterAction.Ready && sprintHeld && move.sqrMagnitude > 0.01f && !SprintExhausted)
            {
                if (TrySpendStamina(definition.SprintCostPerSecond * Runner.DeltaTime)) IsSprinting = true;
                else SprintExhausted = true;
            }
            if (!IsSprinting && RegenerationTimer.ExpiredOrNotRunning(Runner))
                Stamina = HunterResourceRules.Regenerate(Stamina, MaxStamina,
                    definition.StaminaRegeneration * (1 + .06f * Tree.Rank(12)) * (Action == HunterAction.Block ? 0.5f : 1f), Runner.DeltaTime);
            var velocity = Vector3.zero;
            if (Action == HunterAction.Dodge && Window == ActionWindow.Active) velocity = DodgeDirection * combat.DodgeSpeed;
            else if (Action == HunterAction.Light1 && Window == ActionWindow.Windup)
                velocity = kcc.TransformDirection * (combat.FirstLightStepDistance / (CombatRules.Ticks(Timing.Windup, Runner.DeltaTime) * Runner.DeltaTime));
            else if (!stepped && (Action == HunterAction.Ready || Action == HunterAction.Block))
            {
                float speed = (IsSprinting ? definition.SprintSpeed : definition.WalkSpeed) * MoveSpeedMultiplier;
                if (TechniqueActive(ActiveAbility.Zarpazo)) speed += ActiveAbilityState.ZarpazoSpeed;
                velocity = direction * speed * (Action == HunterAction.Block ? combat.BlockMoveMultiplier : 1f);
                if (!MovementSlowTimer.ExpiredOrNotRunning(Runner)) velocity *= MovementSlowMultiplier;
                if (Action == HunterAction.Block) Face(Quaternion.Euler(0, input.CameraYaw, 0) * Vector3.forward, false);
                else if (direction.sqrMagnitude > 0.001f) Face(direction, false);
            }
            kcc.Move(velocity + (!stepped && Action != HunterAction.Dodge ? EncounterPullVelocity : Vector3.zero));
            // Resolve test hits after this tick's defensive intent and KCC displacement.
            if (Runner.GameMode == GameMode.Single && trial != null) trial.ResolveTrainingTick();
            if (Runner.GameMode == GameMode.Single && trial != null) trial.ResolveExpeditionTick(input, movementOrigin);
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

        private void UpdateAction(HunterNetworkInput input, Vector3 direction)
        {
            if (Action == HunterAction.Dead) return;
            if (Action is HunterAction.Staggered or HunterAction.BlockRecovery or HunterAction.TechniqueCut)
            {
                if (ActionElapsedTicks >= RecoveryTicks) Enter(HunterAction.Ready);
                return;
            }
            var timing = Timing;
            float delta = Runner.DeltaTime;
            int elapsed = ActionElapsedTicks;
            bool finished = timing != null && elapsed >= CombatRules.TotalTicks(timing, delta);
            bool dodge = input.Presses.IsSet(HunterButton.Dodge);
            if (dodge && timing != null && CombatRules.CanBufferDodge(Action, timing, elapsed, delta, combat.DodgeBufferSeconds))
                DodgeQueued = true;
            if ((dodge || DodgeQueued) && (Action == HunterAction.Ready || Action == HunterAction.Block || finished ||
                (timing != null && CombatRules.CanDodgeCancel(Action, timing, elapsed, delta))))
            {
                DodgeQueued = false;
                if (TrySpendStamina(combat.DodgeCost * UpgradeTreeRules.DodgeCostMultiplier(Tree, HeathAmulet)))
                {
                    DodgeDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : -kcc.TransformDirection;
                    Enter(HunterAction.Dodge);
                    return;
                }
            }
            if (ComboWindowOpen)
                QueuedAttack = CombatRules.ComboFollowUp(Action, QueuedAttack,
                    input.Presses.IsSet(HunterButton.LightAttack), input.Presses.IsSet(HunterButton.HeavyAttack));
            if (finished)
            {
                var next = QueuedAttack;
                Enter(HunterAction.Ready);
                if (next != HunterAction.Ready) BeginAttack(next, direction, input.CameraYaw);
                return;
            }
            if (Action == HunterAction.Block)
            {
                if (input.Presses.IsSet(HunterButton.Block)) BeginBlock(input);
                if (!input.Buttons.IsSet(HunterButton.Block) && !IsParrying) Recover(HunterAction.BlockRecovery, combat.BlockReleaseRecovery);
                return;
            }
            if (Action != HunterAction.Ready) return;
            if (input.Presses.IsSet(HunterButton.HeavyAttack)) BeginAttack(HunterAction.Heavy, direction, input.CameraYaw);
            else if (input.Presses.IsSet(HunterButton.Heal) && HealingCharges > 0 && !HealthRestorationBlocked)
            {
                HealApplied = false;
                Enter(HunterAction.Heal);
            }
            else if (input.Presses.IsSet(HunterButton.LightAttack)) BeginAttack(HunterAction.Light1, direction, input.CameraYaw);
            else if (input.Buttons.IsSet(HunterButton.Block) || input.Presses.IsSet(HunterButton.Block)) BeginBlock(input);
        }

        private void BeginBlock(HunterNetworkInput input)
        {
            Enter(HunterAction.Block);
            ParryEligible = input.Presses.IsSet(HunterButton.Block) && TrySpendStamina(combat.ParryCost);
            Face(Quaternion.Euler(0, input.CameraYaw, 0) * Vector3.forward, true);
        }

        private void BeginAttack(HunterAction action, Vector3 direction, float cameraYaw)
        {
            if (!TrySpendStamina(combat.GetAttack(action).StaminaCost)) return;
            Enter(action);
            hitbox.BeginStrike();
            Face(direction.sqrMagnitude > 0.001f ? direction : Quaternion.Euler(0, cameraYaw, 0) * Vector3.forward, true);
        }

        private void Enter(HunterAction action)
        {
            Action = action;
            ActionStartedTick = Runner.Tick.Raw;
            QueuedAttack = HunterAction.Ready;
            DodgeQueued = false;
            ParryEligible = false;
            IsSprinting = false;
        }

        private void Recover(HunterAction action, float seconds)
        {
            Enter(action);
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

        protected override HitResolution ResolveHit(MeleeHitbox source, AttackDefinition attack, bool weakPoint)
        {
            if (!IsStanding || Phase == AttemptPhase.Victory || Phase == AttemptPhase.Defeat || Phase == AttemptPhase.Abandoned)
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

        internal void RecordImpact(Vector3 point, bool brokePosture, Combatant target, bool weakPoint = false)
        {
            ImpactPoint = point;
            var kind = brokePosture ? HunterImpact.PostureBreak : Action switch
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
            SprintExhausted = false;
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
            Enter(Health <= 0 ? HunterAction.Dead : HunterAction.Ready);
            HealApplied = false;
            hitbox.BeginStrike();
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
            animator.SetFloat(SpeedId, speed, 0.12f, Time.deltaTime);
            animator.SetBool(SprintingId, IsSprinting && speed > 0.1f);
            animator.SetFloat(PlaybackId, Mathf.Clamp(speed /
                (IsSprinting ? definition.SprintSpeed : definition.WalkAnimationSpeed), 0.3f, 2.5f));
        }
    }
}
