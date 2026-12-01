using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(MeleeHitbox))]
    public sealed partial class BossController : Combatant, IAfterTick
    {
        [SerializeField] private BossCombatDefinition definition;
        [SerializeField] private MeleeHitbox hitbox;
        [SerializeField] private MeleeHitbox ashHitbox;
        [SerializeField] private Transform lockPoint;
        [Networked] public BossState State { get; private set; }
        [Networked] public BossPattern Pattern { get; private set; }
        [Networked] public int Step { get; private set; }
        [Networked] public int Phase { get; private set; }
        [Networked] public float Posture { get; private set; }
        [Networked] public AttemptPhase Result { get; private set; }
        [Networked] public NetworkObject Target { get; private set; }
        [Networked] public int StartedTick { get; private set; }
        [Networked] public int Attempt { get; private set; }
        [Networked] public NetworkBool EncounterEnabled { get; private set; }
        [Networked] public NetworkString<_64> AttemptId { get; private set; }
        [Networked] private int SequenceNumber { get; set; }
        [Networked] private NetworkBool TransitionPending { get; set; }
        [Networked] private int TransitionAfterTick { get; set; }
        [Networked] public int AttemptStartedTick { get; private set; }
        [Networked] public int AttemptEndedTick { get; private set; }
        [Networked] private TickTimer Pause { get; set; }
        [Networked] private Vector3 SpawnPosition { get; set; }
        [Networked] private Quaternion SpawnRotation { get; set; }
        [Networked] public NetworkBool AshPresent { get; private set; }
        [Networked] public int AshStartedTick { get; private set; }
        [Networked] public Vector3 AshCenter { get; private set; }
        [Networked] public Quaternion AshRotation { get; private set; }
        [Networked] public int ParticipantCount { get; private set; }
        [Networked] public int Difficulty { get; private set; }
        [Networked, Capacity(4)] private NetworkDictionary<PlayerRef, RecentBossDamage> RecentDamage => default;
        public BossCombatDefinition Definition => definition;
        public Transform LockPoint => lockPoint;
        public override CombatTeam Team => CombatTeam.Enemies;
        public float ParticipantScale => CooperationRules.ParticipantScale(ParticipantCount);
        public bool IsAshGuardian => definition.IsAshGuardian;
        public bool AttemptFinished => Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat || Result == AttemptPhase.Abandoned;
        public int SequenceId => SequenceNumber;
        public float AttemptSeconds => Result == AttemptPhase.Preparation ? 0 :
            Mathf.Max(0, (AttemptFinished ? AttemptEndedTick : Runner.Tick.Raw) - AttemptStartedTick) * Runner.DeltaTime;
        public override float MaxHealth => CooperationRules.ScaledStat(definition.Boss.MaxHealth *
            (IsAshGuardian ? 1 : CampaignRules.BossHealthMultiplier(Difficulty)), ParticipantCount);
        public override float OutgoingDamageMultiplier => IsAshGuardian ? 1 : CampaignRules.BossDamageMultiplier(Difficulty);
        public float MaxPosture => CooperationRules.ScaledStat(definition.Boss.MaxPosture, ParticipantCount);
        public AttackDefinition Attack => definition.Attack(Pattern, Step);
        public BossPattern ActionPattern => definition.ActionPattern(Pattern, Step);
        public bool IsExecutioner => definition.Variant == BossVariant.Executioner;
        public bool IsSovereign => definition.Variant == BossVariant.Sovereign;
        public bool IsBeast => definition.Family == BossFamily.Quadruped;
        public bool IsPhase4B => definition.IsPhase4B;
        public bool IsAdapted => IsAshGuardian || IsBeast || IsPhase4B || IsSovereign;
        private bool NeedsPhaseTransition(float health) => IsSovereign ? LaterBossRules.ShouldTransition(health, MaxHealth, Phase) : BossRules.ShouldTransition(health, MaxHealth, Phase);
        public bool InFinalRecovery => AshOverload || State == BossState.BeastExhausted || State == BossState.Recovery && Step == StrikeCount - 1;
        public int StrikeCount => IsAshGuardian ? AshStrikeCount : IsBeast ? BeastStrikeCount :
            ActiveCondition == EncounterCondition.ContinuousStalking && Pattern == BossPattern.Charge ? 2 :
            definition.Strikes(Pattern, Phase, Difficulty);
        public float RecoverySeconds => IsAshGuardian || IsBeast ? definition.Recovery(Pattern, Step, Phase, 0, StrikeCount) :
            EncounterConditionRules.ChargeRecovery(ActiveCondition, Pattern, Step, StrikeCount,
            ActiveCondition == EncounterCondition.ContinuousStalking && Pattern == BossPattern.Charge && Step == 0 ? definition.ChargeLinkRecovery :
            definition.Recovery(Pattern, Step, Phase, Difficulty));
        public int ElapsedTicks => Runner.Tick.Raw - StartedTick;
        public bool InSequence => State == BossState.Preparation || State == BossState.Attacking || State == BossState.Recovery;
        public float AshElapsed => (Runner.Tick.Raw - AshStartedTick) * Runner.DeltaTime;
        public float AshWarningSeconds => IsExecutioner && Pattern == BossPattern.CryptFeint ?
            Mathf.Max(.1f, definition.AshWarning + Crypt.Feint.Timing.Windup - definition.Overhead.Timing.Windup) : definition.AshWarning;
        public bool AshActive => AshPresent && AshElapsed >= AshWarningSeconds;
        public Vector3 AshStripCenter(int strip) => AshCenter + (IsExecutioner ? AshRotation * Vector3.right * (strip == 0 ? -2.5f : 2.5f) : Vector3.zero);
        public int VisualElapsedTicks => CombatRules.RenderElapsedTicks(StartedTick,
            HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime, Runner.DeltaTime);
        public bool AshVisuallyActive => AshPresent && CombatRules.RenderElapsedTicks(AshStartedTick,
            HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime, Runner.DeltaTime) >= CombatRules.Ticks(AshWarningSeconds, Runner.DeltaTime);
        public BossState VisualState => !InSequence ? State : CombatRules.Window(Attack.Timing, VisualElapsedTicks, Runner.DeltaTime) switch
        { ActionWindow.Windup => BossState.Preparation, ActionWindow.Active => BossState.Attacking, _ => BossState.Recovery };

        public override void Spawned()
        {
            if (!HasStateAuthority) return;
            SpawnPosition = transform.position;
            SpawnRotation = transform.rotation;
            Restore();
        }

        public void Restore()
        {
            if (!HasStateAuthority) return;
            transform.SetPositionAndRotation(SpawnPosition, SpawnRotation);
            ParticipantCount = 1;
            Difficulty = 0; SelectedCondition = EncounterCondition.None;
            RecentDamage.Clear();
            Health = MaxHealth;
            Phase = 1;
            Posture = 0;
            SequenceNumber = 0;
            if (IsAshGuardian) RestoreAshCombat();
            if (IsBeast) RestoreBeast();
            if (IsMonolith) { ClearMonolithEncounter(); ResetMonolithCadence(); }
            if (IsExecutioner) ClearCryptEncounter();
            if (IsSovereign) ResetSovereignCadence();
            TransitionPending = false; TransitionAfterTick = 0;
            AttemptStartedTick = AttemptEndedTick = 0;
            Pattern = IsGuardian ? BossPattern.Punch : IsBeast ? BossPattern.Charge : BossPattern.Combo;
            Step = 0;
            Target = null;
            Result = AttemptPhase.Preparation;
            EncounterEnabled = true;
            AttemptId = "";
            Pause = TickTimer.None;
            Attempt++;
            CancelHazard();
            ClearCondition();
            ClearFeedback();
            hitbox.BeginStrike();
            Enter(BossState.Idle);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority && cryptBody != null) cryptBody.enabled = !CryptVanished;
            if (!HasStateAuthority || !EncounterEnabled || AttemptFinished) return;
            if (IsExecutioner && CryptVanished && !InSequence)
            {
                SetCryptVanished(false);
                if (CryptVanished) return;
            }
            if (TransitionPending)
            {
                if (Runner.Tick.Raw >= TransitionAfterTick) StartPhaseTransition();
                else return;
            }
            if (UpdateCondition()) return;
            if (IsMonolith)
            {
                ExpireMonolithArmor();
                if (monolithCore != null && monolithCore.enabled && !CoreExposed) monolithCore.enabled = false;
            }
            if (IsBeast) UpdateRearThreat();
            if (IsSovereign && monolithCore != null) monolithCore.enabled = CoreExposed;
            if (State == BossState.Staggered || State == BossState.PhaseTransition || State == BossState.Overloaded || State == BossState.BeastExhausted)
            {
                float duration = State == BossState.Staggered ? (IsBeast && BeastCollisionStunned ? Heath.CollisionStun : definition.PostureBreakDuration) :
                    State == BossState.BeastExhausted ? Heath.ExhaustionDuration :
                    State == BossState.Overloaded ? Ash.OverloadDuration : definition.TransitionDuration;
                if (ElapsedTicks >= CombatRules.Ticks(duration, Runner.DeltaTime))
                {
                    if (State == BossState.PhaseTransition && NeedsPhaseTransition(Health)) { StartPhaseTransition(); return; }
                    if (State != BossState.Overloaded && State != BossState.BeastExhausted &&
                        (!IsBeast || !BeastCollisionStunned || Posture >= MaxPosture)) Posture = 0;
                    if (State == BossState.Overloaded) AshHeat = 0;
                    if (IsBeast) BeastCollisionStunned = false;
                    Target = null;
                    Enter(BossState.Idle);
                    Pause = IsAshGuardian ? TickTimer.None : TickTimer.CreateFromSeconds(Runner, definition.PauseSeconds(Difficulty));
                }
                return;
            }
            if (InSequence)
            {
                if (!IsAshGuardian && !IsSovereign && !LivingTarget())
                {
                    if (IsExecutioner) CancelHazard();
                    CancelSequence();
                    return;
                }
                if (IsExecutioner && Pattern == BossPattern.CryptStep && !AdvanceCryptStep()) return;
                if (IsExecutioner && CryptCombat.DescendingChain(Pattern) && ActionPattern == BossPattern.Overhead && State == BossState.Preparation)
                {
                    var direction = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
                    if (direction.sqrMagnitude > .001f)
                    {
                        var previous = transform.rotation;
                        transform.rotation = Quaternion.RotateTowards(previous, Quaternion.LookRotation(direction), definition.TurnSpeed * Runner.DeltaTime);
                        if (!HasAshSideExits(Runner.GetPhysicsScene())) transform.rotation = previous;
                        if (AshPresent) PositionAsh();
                    }
                }
                if (ElapsedTicks >= BeastRules.TotalTicks(Attack.Timing, RecoverySeconds, Runner.DeltaTime))
                {
                    if (IsAshGuardian && Pattern == BossPattern.BurningRush && Step == 0 && StrikeCount == 2 && !CanLinkAshDescent())
                    {
                        AshStrikeCount = 1;
                        return;
                    }
                    if (Step + 1 < StrikeCount && (!IsAshGuardian || LivingTarget())) { Step++; BeginStrike(); }
                    else CancelSequence();
                    return;
                }
                var window = CombatRules.Window(Attack.Timing, ElapsedTicks, Runner.DeltaTime);
                if (IsMonolith && window == ActionWindow.Recovery && State != BossState.Recovery &&
                    MonolithCombat.Exposes(Pattern, Step, StrikeCount))
                {
                    CoreExposure = TickTimer.CreateFromSeconds(Runner, Mathf.Min(RecoverySeconds, Monolith.CoreExposureDuration));
                    if (monolithCore != null) monolithCore.enabled = true;
                }
                if (IsSovereign && window == ActionWindow.Recovery && State != BossState.Recovery)
                    OpenSovereignCore();
                State = window == ActionWindow.Windup ? BossState.Preparation : window == ActionWindow.Active ? BossState.Attacking : BossState.Recovery;
                if (IsBeast) AdvanceBeastMotion();
                if (IsAshGuardian) AdvanceAshMotion();
                return;
            }
            if (IsAshGuardian && BeginAshOverload()) return;
            if (!Pause.ExpiredOrNotRunning(Runner))
            {
                if (IsAshGuardian) AdvanceAshStrafe();
                return;
            }
            if (IsAshGuardian && AshStrafeDirection != 0) { AshStrafeDirection = 0; State = BossState.Idle; }
            if (IsExecutioner && AshPresent) return;
            if (IsAdapted) SelectTarget();
            if (!LivingTarget()) SelectTarget();
            if (!LivingTarget()) { State = BossState.Idle; return; }
            if (IsBeast) { ApproachBeastSequence(); return; }
            var offset = Target.transform.position - transform.position;
            offset.y = 0;
            float distance = offset.magnitude;
            if (distance > definition.DetectionRange) { Target = null; State = BossState.Idle; return; }
            if (Result == AttemptPhase.Preparation) AttemptStartedTick = Runner.Tick.Raw;
            Result = AttemptPhase.Combat;
            if (IsAshGuardian) { ApproachAshSequence(offset, distance); return; }
            if (offset.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), definition.TurnSpeed * Runner.DeltaTime);
            if (IsMonolith) { ApproachMonolith(offset, distance); return; }
            if (IsExecutioner) { ApproachCrypt(offset, distance); return; }
            if (IsSovereign) { ApproachSovereign(offset, distance); return; }
            var nextPattern = definition.Sequence(SequenceNumber, Phase, Difficulty);
            float stoppingDistance = definition.PreferredDistance;
            if (BossRules.NeedsApproach(distance, stoppingDistance))
            {
                State = BossState.Approach;
                float movement = Mathf.Min(definition.MoveSpeed * Runner.DeltaTime, distance - stoppingDistance);
                if (IsGuardian) transform.position = ClipBossDestination(transform.position + offset.normalized * movement);
                else Move(offset.normalized, movement);
                return;
            }
            if (Vector3.Angle(transform.forward, offset) > 8) return;
            BeginSequence(nextPattern);
        }

        private void BeginSequence(BossPattern pattern)
        {
            Pattern = pattern;
            SequenceNumber++;
            Step = 0;

            // Target stays committed; each new charge announces its own frozen direction.
            BeginStrike();
        }

        // Resolve after all hunters have submitted this tick's defense and KCC displacement.
        public void AfterTick()
        {
            if (!HasStateAuthority || !EncounterEnabled || AttemptFinished) return;
            if (!AnyLivingHunter()) { Finish(Health <= 0 ? AttemptPhase.Victory : AttemptPhase.Defeat); return; }
            ResolveTerrain();
            if (IsMonolith) ResolveMonolithHazards();
            if (IsExecutioner && Health > 0)
            {
                UpdateCryptEncounter();
                ResolveCryptHazards();
                ResolveCryptSummons();
            }
            if (IsBeast)
            {
                ResolveBeastHazards();
                ResolveBeastSummons();
            }
            if (IsSovereign && Health > 0 && !TransitionPending) ResolveSovereignEncounter();
            if (IsAshGuardian) ResolveAshCombat();
            else if (State == BossState.Attacking && (!IsSovereign || Health > 0 && !TransitionPending && Sovereign.Cast(ActionPattern) == null))
            {
                if (IsGuardian) ResolveGuardianAttack();
                else if (IsBeast) ResolveBeastAttack();
                else if (IsExecutioner) { if (Health > 0) ResolveCryptAttack(); }
                else hitbox.Resolve(Attack);
            }
            if (AshPresent)
            {
                ashHitbox.transform.SetPositionAndRotation(AshStripCenter(0), AshRotation);
                if (AshElapsed >= AshWarningSeconds + definition.AshDuration)
                {
                    if (IsExecutioner) ExpireAsh();
                    else CancelHazard();
                }
                else if (AshActive)
                {
                    ashHitbox.ResolveBox(definition.AshDamage, definition.AshSize);
                    if (IsExecutioner && AshPresent)
                    {
                        terrainHitbox.transform.SetPositionAndRotation(AshStripCenter(1), AshRotation);
                        terrainHitbox.ResolveBox(definition.AshDamage, definition.AshSize);
                    }
                }
            }
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.ExpireDowned();
            // Damage and downed expiry win over a rescue completing on the same tick.
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.ResolveRescue();
            var outcome = BossRules.Outcome(Health, AnyLivingHunter());
            if (outcome.HasValue) Finish(outcome.Value);
        }

        private bool AnyLivingHunter()
        {
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding) return true;
            return false;
        }

        private bool LivingTarget() => Target != null && Target.IsValid && Target.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding;
        public void ConfigureDifficulty(int difficulty)
        {
            if (!HasStateAuthority || Result != AttemptPhase.Preparation || difficulty < 0 || difficulty > 2) return;
            Difficulty = 0; Health = MaxHealth;
        }
        private void SelectTarget()
        {
            float highestScore = float.NegativeInfinity;
            var previous = Target;
            Target = null;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                {
                    float distance = Vector3.Distance(obj.transform.position, transform.position);
                    if (distance > definition.DetectionRange) continue;
                    float damage = RecentDamage.TryGet(player, out var recent) ? CooperationRules.RecentDamage(recent.Amount, recent.Tick,
                        Runner.Tick.Raw, CombatRules.Ticks(definition.RecentDamageMemory, Runner.DeltaTime)) : 0;
                    float score = CooperationRules.TargetScore(distance, definition.DetectionRange, damage, definition.Boss.MaxHealth, definition.RecentDamageWeight);
                    if (score > highestScore || score == highestScore && (obj == previous || Target != previous &&
                        (Target == null || player.RawEncoded < Target.InputAuthority.RawEncoded)))
                    { highestScore = score; Target = obj; }
                }
        }

        private void Move(Vector3 direction, float distance)
        {
            // shortcut: flat prototype arena uses swept movement; use NavMesh paths for obstacle-rich production arenas.
            if (Runner.GetPhysicsScene().CapsuleCast(transform.position + Vector3.up * 0.7f,
                transform.position + Vector3.up * 2.1f, 0.6f, direction, out var hit, distance + 0.08f, 5, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0, hit.distance - 0.08f);
            transform.position += direction * distance;
        }

        private void BeginStrike()
        {
            Enter(BossState.Preparation); hitbox.BeginStrike();
            if (IsAshGuardian) PrepareAshStrike();
            if (IsExecutioner) PrepareCryptStrike();
            if (IsBeast) PrepareBeastStrike();
            if (IsGuardian) PrepareGuardianStrike();
            if (IsSovereign) PrepareSovereignStrike();
        }
        private void Enter(BossState state) { State = state; StartedTick = Runner.Tick.Raw; }
        private void CancelSequence()
        {
            if (!IsAshGuardian) Target = null;
            else RepositionAsh();
            hitbox.BeginStrike();
            ClearBeastMotion(false);
            if (IsMonolith) ClearMonolithHazards();
            if (IsExecutioner) ClearCryptStrike(false);
            if (IsSovereign) CloseSovereignCore();
            Enter(BossState.Idle);
            float pause = IsAshGuardian ? Ash.NextSequencePause(Phase, StartedTick, SequenceNumber, Attempt) :
                IsBeast ? (Phase == 2 ? Heath.FuryPause : Heath.CalmPause) : IsMonolith ? Monolith.Pause :
                IsExecutioner ? Crypt.RecoveryBreather : IsSovereign ? (Phase == 3 ? Sovereign.LastPhasePause : Sovereign.CalmPause) :
                definition.PauseSeconds(Difficulty);
            Pause = TickTimer.CreateFromSeconds(Runner, pause);
        }

        protected override HitResolution ResolveHit(MeleeHitbox source, AttackDefinition attack, bool weakPoint)
        {
            if (!EncounterEnabled || AttemptFinished || State == BossState.PhaseTransition || IsExecutioner && CryptVanished)
                return new HitResolution(DamageOutcome.Rejected);
            bool coreHit = CoreExposed && (IsMonolith || IsSovereign ? weakPoint :
                GuardianRules.AtCore(source.transform.position, transform.position, transform.forward, definition.CoreArc, definition.CoreReach));
            float multiplier = AshOverload ? Ash.OverloadDamageMultiplier :
                State == BossState.Staggered ? definition.VulnerableDamageMultiplier :
                State == BossState.BeastExhausted ? Heath.ExhaustionDamageMultiplier :
                coreHit ? (IsMonolith ? Monolith.CoreDamageMultiplier : IsSovereign ? Sovereign.CoreDamage : definition.CoreDamageMultiplier) : 1;
            if (StoneArmored) multiplier *= Monolith.ArmoredDamageMultiplier;
            if (CryptWeakened) multiplier = Mathf.Max(multiplier, Crypt.WeakenDamage);
            if (IsSovereign) multiplier *= SovereignIncomingMultiplier();
            float damage = attack.Damage * multiplier * EncounterConditionRules.IncomingDamageMultiplier(Fury.Stage);
            var hunter = source.GetComponentInParent<HunterController>();
            float posture = CombatRules.RoundApplied((hunter != null ? hunter.SwordPosture(attack, InFinalRecovery) : attack.PostureContribution) *
                definition.HeavyPostureMultiplier * (AshOverload ? Ash.OverloadPostureMultiplier : 1) *
                (IsMonolith && coreHit ? Monolith.CorePostureMultiplier : 1) *
                (IsSovereign && coreHit ? Sovereign.CorePosture : 1) *
                (CryptWeakened ? Crypt.WeakenPosture : 1));
            if (IsAshGuardian || IsPhase4B || IsSovereign)
            {
                float remaining = Health - DamageFrom(source, attack, damage);
                posture = remaining <= 0 || NeedsPhaseTransition(remaining) ? 0 :
                    BossRules.EffectivePosture(Posture, posture, MaxPosture, State);
            }
            return new HitResolution(DamageOutcome.Hit, damage, postureContribution: posture, weakPoint: coreHit);
        }

        protected override void OnHitResolved(HitResolution result, MeleeHitbox source)
        {
            var attacker = source.GetComponentInParent<HunterController>();
            attacker?.RecordContribution(result.Damage, Health <= 0 || IsExhausted || NeedsPhaseTransition(Health) ? 0 :
                BossRules.EffectivePosture(Posture, result.PostureContribution, MaxPosture, State));
            if (result.Damage > 0 && (IsMonolith || IsSovereign ? result.WeakPoint : CoreExposed)) attacker?.RecordCoreHit();
            if (IsMonolith) AbradeMonolithArmor(result, attacker, source);
            if (result.Damage > 0 && IsExecutioner && CryptCombat.DescendingChain(Pattern) && Step == 1 && InFinalRecovery)
                attacker?.RecordCryptRecovery(SequenceId);
            if (result.Damage > 0 && IsSovereign && Phase == 3 && InFinalRecovery && LaterBossRules.IsRoyalChain(Pattern))
                attacker?.RecordRoyalRecovery(Pattern);
            if (result.Damage > 0 && attacker != null && attacker.Runner == Runner)
            {
                var player = attacker.Object.InputAuthority;
                if (Runner.TryGetPlayerObject(player, out var registered) && registered == attacker.Object)
                {
                    RecentDamage.TryGet(player, out var previous);
                    RecentDamage.Set(player, new RecentBossDamage { Tick = Runner.Tick.Raw, Amount = Mathf.Min(MaxHealth,
                        result.Damage + CooperationRules.RecentDamage(previous.Amount, previous.Tick, Runner.Tick.Raw,
                        CombatRules.Ticks(definition.RecentDamageMemory, Runner.DeltaTime))) });
                }
            }
            // Finish adapted encounters after this tick's impacts, preserving simultaneous life loss and victory priority.
            if (Health <= 0) { if (!IsAdapted) Finish(AttemptPhase.Victory); return; }
            QueueFuryThresholds();
            if (NeedsPhaseTransition(Health))
            {
                if (IsAdapted && State == BossState.Staggered)
                {
                    if (!TransitionPending)
                    {
                        TransitionAfterTick = attacker != null && CombatRules.IsAttack(attacker.Action) ?
                            BossRules.ImpactEndTick(attacker.Timing, attacker.ActionElapsedTicks, Runner.Tick.Raw, Runner.DeltaTime) : Runner.Tick.Raw;
                        TransitionPending = true;
                    }
                }
                else StartPhaseTransition();
                return;
            }
            if (result.Damage > 0)
            {
                if (IsExecutioner) RecordCryptCharge(result.PostureContribution);
                AddPosture(result.PostureContribution);
            }
        }

        public override void OnAttackResolved(HitResolution result)
        {
            if (HasStateAuthority && result.Outcome == DamageOutcome.Parried)
            {
                if (IsAshGuardian && ActionPattern == BossPattern.BurningRush)
                {
                    AshRushParried = true;
                    AshStrikeCount = 1;
                }
                AddPosture(result.PostureContribution * definition.ParryPostureMultiplier);
            }
        }

        private void AddPosture(float contribution)
        {
            if (Health <= 0 || IsExhausted || State == BossState.Staggered || State == BossState.PhaseTransition || State == BossState.Dead || AttemptFinished) return;
            Posture = BossRules.AddPosture(Posture, contribution, MaxPosture);
            if (Posture < MaxPosture) return;
            if (AshOverload) AshHeat = 0;
            hitbox.BeginStrike();
            CancelHazard();
            Enter(BossState.Staggered);
        }

        private void StartPhaseTransition()
        {
            Phase++; Posture = 0; TransitionPending = false; TransitionAfterTick = 0;
            if (IsMonolith) ClearMonolithEncounter();
            if (IsExecutioner) { ClearCryptEncounter(); CryptPactTick = Runner.Tick.Raw; }
            if (IsSovereign) { SequenceNumber = 0; ResetSovereignCadence(); SovereignPhaseTick = Runner.Tick.Raw; }
            if (IsAshGuardian) RestoreAshCombat();
            if (IsBeast)
            {
                BeastCollisionStunned = false;
                BeastBurst = 0;
                BeastFuryStartedTick = Runner.Tick.Raw;
                ClearBeastSlow();
            }
            CancelHazard(); hitbox.BeginStrike(); Target = null; Pause = TickTimer.None;
            Enter(BossState.PhaseTransition);
        }

        private void CreateAsh()
        {
            AshPresent = true;
            AshStartedTick = Runner.Tick.Raw;
            PositionAsh();
            ashHitbox.BeginStrike();
            if (IsExecutioner) terrainHitbox.BeginStrike();
        }

        private void PositionAsh()
        {
            AshRotation = transform.rotation;
            AshCenter = transform.position + transform.forward * (definition.AshSize.y * 0.5f + 0.8f);
            AshCenter = new Vector3(AshCenter.x, SpawnPosition.y, AshCenter.z);
            ashHitbox.transform.SetPositionAndRotation(AshStripCenter(0), AshRotation);
        }

        private bool HasAshSideExits(PhysicsScene physics)
        {
            ashHitbox.transform.SetPositionAndRotation(transform.position, transform.rotation);
            float side = Mathf.Max(definition.AshSize.x * .5f,
                Mathf.Tan(definition.Overhead.Arc * .5f * Mathf.Deg2Rad) * definition.Overhead.Range) + definition.BodyRadius;
            if (IsExecutioner) side += 2.5f;
            // Test both escape lanes before commitment; living hunters never count as terrain cover.
            for (int sample = 0; sample < 3; sample++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var point = transform.position + transform.forward * (.8f + definition.AshSize.y * sample * .5f) +
                        transform.right * (side * sign) + Vector3.up;
                    if (ashHitbox.AreaHasCover(physics, point)) return false;
                }
            return true;
        }
        public void PrepareEncounter()
        {
            if (!HasStateAuthority) return;
            EncounterEnabled = false;
            Target = null;
            if (IsMonolith) ClearMonolithEncounter();
            if (IsExecutioner) ClearCryptEncounter();
            if (IsSovereign) ClearRuinActors();
            CancelHazard();
            ClearCondition();
            Enter(BossState.Idle);
        }

        public bool BeginEncounter(string attemptId, int participants = 1)
        {
            if (!HasStateAuthority || EncounterEnabled || Result != AttemptPhase.Preparation || string.IsNullOrWhiteSpace(attemptId) || attemptId.Length > 64 || participants < 1 || participants > 4) return false;
            if (!EncounterConditionRules.Compatible(IsBeast ? 2 : IsExecutioner ? 4 : IsSovereign ? 5 : IsGuardian ? 3 : 1, Difficulty, SelectedCondition)) return false;
            ParticipantCount = participants;
            Health = MaxHealth; Posture = 0; RecentDamage.Clear();
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.BeginCooperativeAttempt();
            AttemptId = attemptId;
            AttemptStartedTick = Runner.Tick.Raw; AttemptEndedTick = 0;
            Result = AttemptPhase.Combat;
            EncounterEnabled = true;
            BeginCondition();
            return true;
        }
        public void AbandonEncounter()
        {
            if (HasStateAuthority && EncounterEnabled && !AttemptFinished && Result == AttemptPhase.Combat) Finish(AttemptPhase.Abandoned);
        }
        private void CancelHazard()
        {
            ExpireAsh();
            if (IsAshGuardian)
            {
                AshVolumeCount = 0;
                AshStrafeDirection = 0;
            }
            if (IsExecutioner)
            {
                ClearCryptStrike(true);
            }
            if (IsBeast) ClearBeastHazards();
            if (IsMonolith) ClearMonolithHazards();
            if (IsSovereign) ClearSovereignStrike();
            ClearBeastMotion();
        }
        private void ExpireAsh()
        {
            AshPresent = false; AshStartedTick = 0; ashHitbox.BeginStrike();
            if (IsExecutioner && terrainHitbox != null) terrainHitbox.BeginStrike();
        }
        private void Finish(AttemptPhase result)
        {
            if (AttemptFinished) return;
            Result = result;
            AttemptEndedTick = Runner.Tick.Raw;
            TransitionPending = false; TransitionAfterTick = 0; Target = null;
            if (result == AttemptPhase.Victory && TrialSession.Active != null && TrialSession.Active.Room != null)
                TrialSession.Active.Room.ConfirmVictory(AttemptId.ToString());
            if (IsMonolith) ClearMonolithEncounter();
            if (IsExecutioner) ClearCryptEncounter();
            if (IsSovereign) ClearRuinActors();
            CancelHazard();
            if (IsBeast)
            {
                ClearBeastSummons();
                ClearBeastSlow();
                BeastCollisionStunned = false;
            }
            hitbox.BeginStrike();
            Pause = TickTimer.None;
            ClearCondition();
            Enter(result == AttemptPhase.Victory ? BossState.Dead : BossState.Idle);
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.FinishAttempt(result);
            TrialSession.Active?.ConfirmAttemptResult(this);
        }
    }
}
