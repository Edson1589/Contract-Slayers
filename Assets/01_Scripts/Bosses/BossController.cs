using System.Collections.Generic;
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
        [Networked] private int PresentationStartedTick { get; set; }
        [Networked] private TickTimer PresentationTimer { get; set; }
        [Networked] private Vector3 SpawnPosition { get; set; }
        [Networked] private Quaternion SpawnRotation { get; set; }
        [Networked] public NetworkBool AshPresent { get; private set; }
        [Networked] public int AshStartedTick { get; private set; }
        [Networked] private int AshImpactTick { get; set; }
        [Networked] public Vector3 AshCenter { get; private set; }
        [Networked] public Quaternion AshRotation { get; private set; }
        [Networked] public int ParticipantCount { get; private set; }
        [Networked] public int Difficulty { get; private set; }
        [Networked, Capacity(4)] private NetworkDictionary<PlayerRef, RecentBossDamage> RecentDamage => default;
        private readonly Dictionary<(BossPattern, int, int), ActionTiming> strikeTimings = new();
        public BossCombatDefinition Definition => definition;
        public Transform LockPoint => lockPoint;
        public override CombatTeam Team => CombatTeam.Enemies;
        public float ParticipantScale => CooperationRules.ParticipantScale(ParticipantCount);
        public bool IsAshGuardian => definition.IsAshGuardian;
        public bool AttemptFinished => Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat || Result == AttemptPhase.Abandoned;
        internal bool CanBeginEncounter => !EncounterEnabled && Result == AttemptPhase.Preparation && !PresentationTimer.IsRunning;
        internal bool ArenaClosed => EncounterEnabled || PresentationTimer.IsRunning;
        private float PresentationRenderTick => (HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime) / Runner.DeltaTime;
        internal float PresentationProgress => PresentationTimer.TargetTick is int end
            ? EncounterPresentationSettings.Progress(PresentationStartedTick, end, PresentationRenderTick) : 1f;
        internal float PresentationAge => Mathf.Max(0, (PresentationRenderTick - PresentationStartedTick) * Runner.DeltaTime);
        internal EncounterStage Stage => EncounterPresentationSettings.Stage(Result,
            Result == AttemptPhase.Preparation ? PresentationTimer.IsRunning : PresentationProgress < 1);
        public int SequenceId => SequenceNumber;
        public float AttemptSeconds => Result == AttemptPhase.Preparation ? 0 :
            Mathf.Max(0, (AttemptFinished ? AttemptEndedTick : Runner.Tick.Raw) - AttemptStartedTick) * Runner.DeltaTime;
        public override float MaxHealth => CooperationRules.ScaledStat(definition.Boss.MaxHealth *
            (IsAshGuardian ? 1 : CampaignRules.BossHealthMultiplier(Difficulty)), ParticipantCount);
        public override float OutgoingDamageMultiplier => IsAshGuardian ? 1 : CampaignRules.BossDamageMultiplier(Difficulty);
        public float MaxPosture => CooperationRules.ScaledStat(definition.Boss.MaxPosture, ParticipantCount);
        public AttackDefinition Attack => definition.Attack(Pattern, Step);
        internal ActionTiming AttackTiming => TimingFor(Pattern, Step);
        internal ActionTiming TimingFor(BossPattern pattern, int step = 0)
        {
            var key = (pattern, step, Phase);
            if (!strikeTimings.TryGetValue(key, out var timing))
                strikeTimings.Add(key, timing = definition.StrikeTiming(pattern, step, Phase));
            return timing;
        }
        public BossPattern ActionPattern => definition.ActionPattern(Pattern, Step);
        public bool IsExecutioner => definition.Variant == BossVariant.Executioner;
        public bool IsSovereign => definition.Variant == BossVariant.Sovereign;
        public bool IsBeast => definition.Family == BossFamily.Quadruped;
        public bool IsPhase4B => definition.IsPhase4B;
        public bool IsAdapted => IsAshGuardian || IsBeast || IsPhase4B || IsSovereign;
        internal bool AttacksSuspended => SummonAttacksSuspended || State == BossState.BeastExhausted;
        internal bool SummonAttacksSuspended => !EncounterEnabled || AttemptFinished || Health <= 0 || TransitionPending ||
            BossRules.SuspendsSummonActions(State) ||
            IsSovereign && !RuinVulnerability.ExpiredOrNotRunning(Runner);
        private bool NeedsPhaseTransition(float health) => IsSovereign ? LaterBossRules.ShouldTransition(health, MaxHealth, Phase) : BossRules.ShouldTransition(health, MaxHealth, Phase);
        public bool InFinalRecovery => AshOverload || State == BossState.BeastExhausted || State == BossState.Recovery && Step == StrikeCount - 1;
        public int StrikeCount => PlannedStrikes;
        public float RecoverySeconds
        {
            get
            {
                float recovery = AshRushParried ? definition.Recovery(Pattern, Step, StrikeCount) :
                    definition.StrikeRecovery(Pattern, Step, StrikeCount, Phase);
                if (IsAshGuardian) recovery = Mathf.Max(recovery, AshHazardRecovery());
                if (IsBeast) recovery = Mathf.Max(recovery, BeastLandingRecovery());
                return EncounterConditionRules.ChargeRecovery(ActiveCondition, Pattern, Step, StrikeCount, recovery);
            }
        }
        public int ElapsedTicks => Runner.Tick.Raw - StartedTick;
        public bool InSequence => State == BossState.Preparation || State == BossState.Attacking || State == BossState.Recovery;
        public float AshElapsed => (Runner.Tick.Raw - AshStartedTick) * Runner.DeltaTime;
        public float AshWarningSeconds => (AshImpactTick - AshStartedTick) * Runner.DeltaTime;
        public bool AshActive => AshPresent && Runner.Tick.Raw >= AshImpactTick;
        internal Vector2 AshStripSize(int strip) => IsExecutioner ? new Vector2(definition.AshSize.x, CryptStripLengths[strip]) : definition.AshSize;
        public Vector3 AshStripCenter(int strip) => !IsExecutioner ? AshCenter : AshCenter + AshRotation *
            new Vector3(strip == 0 ? -CryptStripSeparation : CryptStripSeparation, 0, (CryptStripLengths[strip] - definition.AshSize.y) * .5f);
        public int VisualElapsedTicks => CombatRules.RenderElapsedTicks(StartedTick,
            HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime, Runner.DeltaTime);
        public bool AshVisuallyActive => AshPresent && CombatRules.RenderElapsedTicks(AshStartedTick,
            HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime, Runner.DeltaTime) >= AshImpactTick - AshStartedTick;
        public BossState VisualState => !InSequence ? State : CombatRules.Window(AttackTiming, VisualElapsedTicks, Runner.DeltaTime) switch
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
            if (IsMonolith) ClearMonolithEncounter();
            if (IsExecutioner) ClearCryptEncounter();
            if (IsSovereign)
            {
                ClearRuinActors();
                RoyalChainsUsed = 0;
                SovereignPhaseTick = SovereignProtectionBrokenTick = 0;
            }
            TransitionPending = false; TransitionAfterTick = 0;
            AttemptStartedTick = AttemptEndedTick = 0;
            PresentationStartedTick = 0;
            PresentationTimer = TickTimer.None;
            Pattern = IsGuardian ? BossPattern.Punch : IsBeast ? BossPattern.Charge : BossPattern.Combo;
            Step = 0;
            Target = null;
            Result = AttemptPhase.Preparation;
            EncounterEnabled = true;
            AttemptId = "";
            Attempt++;
            strikeTimings.Clear();
            ResetTactics();
            SummonAttackWindow = TickTimer.None;
            CancelHazard();
            ClearCondition();
            ClearFeedback();
            hitbox.BeginStrike();
            Enter(BossState.Idle);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority && cryptBody != null) cryptBody.enabled = !CryptVanished;
            if (!HasStateAuthority) return;
            if (!EncounterEnabled)
            {
                if (Result == AttemptPhase.Preparation && PresentationTimer.Expired(Runner)) ActivateEncounter();
                return;
            }
            if (AttemptFinished || Health <= 0) return;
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
            if (IsSovereign && !RuinVulnerability.ExpiredOrNotRunning(Runner)) return;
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
                    NextDecision = TickTimer.None;
                }
                return;
            }
            if (InSequence)
            {
                if (!IsAshGuardian && !IsSovereign && !(IsMonolith && ActionPattern == BossPattern.CoreBeam) && !LivingTarget())
                {
                    CancelHazard();
                    CancelSequence();
                    return;
                }
                if (IsExecutioner && Pattern == BossPattern.CryptStep && !AdvanceCryptStep()) return;
                var timing = AttackTiming;
                if (ElapsedTicks >= BeastRules.TotalTicks(timing, RecoverySeconds, Runner.DeltaTime))
                {
                    if (Step + 1 < StrikeCount)
                    {
                        if (ContinueNativeSequence()) { Step++; BeginStrike(); return; }
                        PlannedStrikes = Step + 1;
                        RememberNativeCombo();
                    }
                    if (ElapsedTicks >= BeastRules.TotalTicks(timing, RecoverySeconds, Runner.DeltaTime))
                    {
                        if (IsBeast && TryBeginBeastExhaustion()) return;
                        if (TryLinkSequence()) return;
                        CancelSequence();
                        if (!(IsExecutioner && CryptVanished) && !(IsAshGuardian && BeginAshOverload())) ApproachAndAttack();
                        return;
                    }
                }
                var window = CombatRules.Window(timing, ElapsedTicks, Runner.DeltaTime);
                if (window == ActionWindow.Recovery && State != BossState.Recovery && Step + 1 == StrikeCount)
                    RememberNativeCombo();
                if (IsMonolith && window == ActionWindow.Recovery && State != BossState.Recovery &&
                    MonolithCombat.Exposes(Pattern, Step, StrikeCount))
                {
                    CoreExposure = TickTimer.CreateFromSeconds(Runner, Mathf.Min(RecoverySeconds, Monolith.CoreExposureDuration));
                    if (monolithCore != null) monolithCore.enabled = true;
                }
                if (IsSovereign && window == ActionWindow.Recovery && State != BossState.Recovery)
                {
                    OpenSovereignCore();
                    if (Phase == 3 && Step == StrikeCount - 1 && LaterBossRules.IsRoyalChain(Pattern))
                        RoyalChainsUsed |= RoyalChainFlag(Pattern);
                }
                State = window == ActionWindow.Windup ? BossState.Preparation : window == ActionWindow.Active ? BossState.Attacking : BossState.Recovery;
                if (IsMonolith && State == BossState.Attacking && ActionPattern == BossPattern.CoreBeam) RotateMonolithBeam();
                if (State == BossState.Recovery && Step + 1 == StrikeCount && ActiveMoveIndex >= 0 &&
                    !definition.PreservesRecovery(Pattern, Step, StrikeCount) && !(IsBeast && BeastNeedsExhaustion))
                {
                    float fraction = Tactics.Moves[ActiveMoveIndex].LinkRecoveryFraction;
                    float linkRecovery = BossTacticsRules.LinkRecovery(RecoverySeconds, fraction, Aggression.LinkTimeMultiplier);
                    if (linkRecovery < RecoverySeconds &&
                        ElapsedTicks == BeastRules.TotalTicks(timing, linkRecovery, Runner.DeltaTime) && TryLinkSequence()) return;
                }
                if (IsBeast) AdvanceBeastMotion();
                if (IsAshGuardian) AdvanceAshMotion();
                return;
            }
            if (IsAshGuardian && BeginAshOverload()) return;
            ApproachAndAttack();
        }

        private bool TryLinkSequence() => State == BossState.Recovery && Step + 1 == StrikeCount &&
            !AshRushParried && !CoreExposed && TryStartTacticalMove(true);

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
            if (!HasStateAuthority || !EncounterEnabled || Result != AttemptPhase.Combat) return;
            if (!AnyLivingHunter()) { Finish(Health <= 0 ? AttemptPhase.Victory : AttemptPhase.Defeat); return; }
            if (!AttacksSuspended) ResolveEncounterAttacks();
            else if (IsBeast && !SummonAttacksSuspended) ResolveBeastSummons();
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.ExpireDowned();
            // Damage and downed expiry win over a rescue completing on the same tick.
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.ResolveRescue();
            var outcome = BossRules.Outcome(Health, AnyLivingHunter());
            if (outcome.HasValue) Finish(outcome.Value);
        }

        private void ResolveEncounterAttacks()
        {
            ResolveTerrain();
            if (IsMonolith) ResolveMonolithHazards();
            if (IsExecutioner && Health > 0)
            {
                UpdateCryptEncounter();
                ResolveCryptEchoes();
                ResolveCryptHazards();
                ResolveCryptHands();
                ResolveCryptSummons();
            }
            if (IsBeast)
            {
                ResolveBeastHazards();
                ResolveBeastPhaseRoots();
                ResolveBeastSummons();
            }
            if (IsSovereign && Health > 0 && !TransitionPending) ResolveSovereignEncounter();
            if (IsAshGuardian)
            {
                ResolveAshCombat();
                if (!AttacksSuspended) ResolveAshPhaseColumns();
            }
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
                    var size = AshStripSize(0);
                    if (size.y > .05f) ashHitbox.ResolveBox(definition.AshDamage, size);
                    if (IsExecutioner && AshPresent)
                    {
                        terrainHitbox.transform.SetPositionAndRotation(AshStripCenter(1), AshRotation);
                        size = AshStripSize(1);
                        if (size.y > .05f) terrainHitbox.ResolveBox(definition.AshDamage, size);
                    }
                }
            }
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
                    if (!hitbox.AreaHasCover(Runner.GetPhysicsScene(), hunter.AimPoint)) score += .18f;
                    if (score > highestScore || score == highestScore && (obj == previous || Target != previous &&
                        (Target == null || player.RawEncoded < Target.InputAuthority.RawEncoded)))
                    { highestScore = score; Target = obj; }
                }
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
            EndCombo();
            hitbox.BeginStrike();
            ClearBeastMotion(false);
            if (IsMonolith) ClearMonolithHazards();
            if (IsExecutioner) ClearCryptStrike(false);
            if (IsSovereign) CloseSovereignCore();
            Enter(BossState.Idle);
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
                    PlannedStrikes = Step + 1;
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
            EndCombo();
            hitbox.BeginStrike();
            CancelHazard();
            Enter(BossState.Staggered);
            ScheduleArenaHazards();
        }

        private void StartPhaseTransition()
        {
            Phase++; Posture = 0; TransitionPending = false; TransitionAfterTick = 0;
            EndCombo();
            SummonAttackWindow = TickTimer.None;
            if (IsMonolith) ClearMonolithEncounter();
            if (IsExecutioner) { ClearCryptEncounter(); CryptPactTick = Runner.Tick.Raw; }
            if (IsSovereign) { ClearRuinActors(); RoyalChainsUsed = 0; SovereignPhaseTick = Runner.Tick.Raw; }
            if (IsAshGuardian) RestoreAshCombat();
            if (IsBeast)
            {
                BeastCollisionStunned = false;
                BeastLandingEvaded = false;
                BeastFuryStartedTick = Runner.Tick.Raw;
                ClearBeastSummons();
                ClearBeastSlow();
            }
            CancelHazard(); hitbox.BeginStrike(); Target = null;
            ScheduleArenaHazards();
            Enter(BossState.PhaseTransition);
        }

        private void CreateAsh()
        {
            AshPresent = true;
            AshStartedTick = Runner.Tick.Raw;
            float warning = definition.AshWarning;
            if (IsExecutioner) warning += AttackTiming.Windup - definition.Overhead.Timing.Windup;
            AshImpactTick = AshStartedTick + CombatRules.Ticks(Mathf.Max(.1f, warning), Runner.DeltaTime);
            PositionAsh();
            ashHitbox.BeginStrike();
            if (IsExecutioner) terrainHitbox.BeginStrike();
        }

        private void PositionAsh()
        {
            AshRotation = transform.rotation;
            AshCenter = transform.position + transform.forward * (definition.AshSize.y * 0.5f + 0.8f);
            AshCenter = new Vector3(AshCenter.x, SpawnPosition.y, AshCenter.z);
            if (IsExecutioner) PrepareCryptStrips();
            ashHitbox.transform.SetPositionAndRotation(AshStripCenter(0), AshRotation);
        }

        private bool HasAshSideExits(PhysicsScene physics)
        {
            ashHitbox.transform.SetPositionAndRotation(transform.position, transform.rotation);
            float side = Mathf.Max(definition.AshSize.x * .5f,
                Mathf.Tan(definition.Overhead.Arc * .5f * Mathf.Deg2Rad) * definition.Overhead.Range) + definition.BodyRadius;
            if (IsExecutioner) side += CryptStripSeparation;
            float exitLength = IsExecutioner ? Mathf.Min(definition.AshSize.y, definition.Overhead.Range * 2) : definition.AshSize.y;
            // Test both escape lanes before commitment; living hunters never count as terrain cover.
            for (int sample = 0; sample < 3; sample++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var point = transform.position + transform.forward * (.8f + exitLength * sample * .5f) +
                        transform.right * (side * sign) + Vector3.up;
                    if (!TryArenaGround(point - Vector3.up, out var floor) || ashHitbox.AreaHasCover(physics, floor + Vector3.up)) return false;
                }
            return true;
        }
        public void PrepareEncounter()
        {
            if (!HasStateAuthority) return;
            EncounterEnabled = false;
            PresentationTimer = TickTimer.None;
            Target = null;
            EndCombo();
            SummonAttackWindow = TickTimer.None;
            if (IsBeast) { ClearBeastSummons(); ClearBeastSlow(); }
            if (IsMonolith) ClearMonolithEncounter();
            if (IsExecutioner) ClearCryptEncounter();
            if (IsSovereign) ClearRuinActors();
            CancelHazard();
            ClearCondition();
            Enter(BossState.Idle);
        }

        internal bool BeginEncounter(int participants)
        {
            if (!HasStateAuthority || !CanBeginEncounter || participants < 1 || participants > 4) return false;
            if (!EncounterConditionRules.Compatible(IsBeast ? 2 : IsExecutioner ? 4 : IsSovereign ? 5 : IsGuardian ? 3 : 1, Difficulty, SelectedCondition)) return false;
            ParticipantCount = participants;
            StartPresentation(TrialSession.Active?.PresentationSettings?.Intro.Seconds ?? EncounterPresentationSettings.DefaultIntroSeconds);
            return true;
        }

        private void StartPresentation(float seconds)
        {
            PresentationStartedTick = Runner.Tick.Raw;
            PresentationTimer = TickTimer.CreateFromTicks(Runner, CombatRules.Ticks(Mathf.Max(.25f, seconds), Runner.DeltaTime));
        }

        private void ActivateEncounter()
        {
            PresentationTimer = TickTimer.None;
            Health = MaxHealth; Posture = 0; RecentDamage.Clear();
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.BeginCooperativeAttempt();
            string attemptId = System.Guid.NewGuid().ToString("N");
            AttemptId = attemptId;
            foreach (char character in attemptId) DecisionSeed = unchecked(DecisionSeed * 31 + character);
            AttemptStartedTick = Runner.Tick.Raw; AttemptEndedTick = 0;
            Result = AttemptPhase.Combat;
            EncounterEnabled = true;
            ScheduleArenaHazards();
            BeginCondition();
            TrialSession.Active?.OnArenaCombatStarted(this);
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
                ClearAshPhaseColumns();
            }
            if (IsExecutioner)
            {
                ClearCryptStrike(true);
            }
            if (IsBeast) { ClearBeastHazards(); ClearBeastPhaseRoots(); }
            if (IsMonolith) { ClearMonolithHazards(); ClearMonolithColumns(); }
            if (IsSovereign) ClearSovereignStrike();
            ClearBeastMotion();
        }
        private void ExpireAsh()
        {
            AshPresent = false; AshStartedTick = AshImpactTick = 0; ashHitbox.BeginStrike();
            if (IsExecutioner && terrainHitbox != null) terrainHitbox.BeginStrike();
        }
        private void Finish(AttemptPhase result)
        {
            if (AttemptFinished) return;
            Result = result;
            AttemptEndedTick = Runner.Tick.Raw;
            var session = TrialSession.Active;
            if (session != null && session.IsExpedition && session.Boss == this)
            {
                var presentation = session.PresentationSettings;
                if (result == AttemptPhase.Victory) StartPresentation(presentation != null ? presentation.Victory.Seconds : EncounterPresentationSettings.DefaultVictorySeconds);
                else if (result == AttemptPhase.Defeat) StartPresentation(presentation != null ? presentation.Defeat.Seconds : EncounterPresentationSettings.DefaultDefeatSeconds);
            }
            TransitionPending = false; TransitionAfterTick = 0; Target = null;
            EndCombo();
            SummonAttackWindow = TickTimer.None;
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
            ClearCondition();
            Enter(result == AttemptPhase.Victory ? BossState.Dead : BossState.Idle);
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.FinishAttempt(result);
            TrialSession.Active?.ConfirmAttemptResult(this);
        }
    }
}
