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
        [Networked] private TickTimer Pause { get; set; }
        [Networked] private Vector3 SpawnPosition { get; set; }
        [Networked] private Quaternion SpawnRotation { get; set; }
        [Networked] public NetworkBool AshPresent { get; private set; }
        [Networked] public int AshStartedTick { get; private set; }
        [Networked] public Vector3 AshCenter { get; private set; }
        [Networked] public Quaternion AshRotation { get; private set; }
        [Networked] private NetworkBool AshCreated { get; set; }
        [Networked] public int ParticipantCount { get; private set; }
        [Networked] public int Difficulty { get; private set; }
        [Networked] public ChallengeState Challenge { get; private set; }
        [Networked, Capacity(4)] private NetworkDictionary<PlayerRef, RecentBossDamage> RecentDamage => default;
        public BossCombatDefinition Definition => definition;
        public Transform LockPoint => lockPoint;
        public override CombatTeam Team => CombatTeam.Enemies;
        public float ParticipantScale => CooperationRules.ParticipantScale(ParticipantCount);
        public override float MaxHealth => definition.Boss.MaxHealth * CampaignRules.BossHealthMultiplier(Difficulty) * ParticipantScale;
        public override float OutgoingDamageMultiplier => CampaignRules.BossDamageMultiplier(Difficulty);
        public float MaxPosture => definition.Boss.MaxPosture * ParticipantScale;
        public AttackDefinition Attack => Difficulty == 2 && !IsBeast && !IsGuardian && !IsExecutioner &&
            Pattern == BossPattern.Combo && StrikeCount == 3 && Step == 0 ? definition.LegendaryTripleOpener : definition.Attack(Pattern, Step);
        public BossPattern ActionPattern => definition.ActionPattern(Pattern, Step);
        public bool IsExecutioner => definition.Variant == BossVariant.Executioner;
        public bool IsSovereign => definition.Variant == BossVariant.Sovereign;
        public bool IsBeast => definition.Family == BossFamily.Quadruped;
        public int StrikeCount => ActiveCondition == EncounterCondition.ContinuousStalking && Pattern == BossPattern.Charge ? 2 :
            Difficulty == 2 && !IsBeast && !IsGuardian && !IsExecutioner && Pattern == BossPattern.Combo ?
                BossRules.LegendaryComboStrikes(SequenceNumber - 1) : definition.Strikes(Pattern, Phase, Difficulty);
        public float RecoverySeconds => EncounterConditionRules.ChargeRecovery(ActiveCondition, Pattern, Step, StrikeCount,
            ActiveCondition == EncounterCondition.ContinuousStalking && Pattern == BossPattern.Charge && Step == 0 ? definition.ChargeLinkRecovery :
            definition.Recovery(Pattern, Step, Phase, Difficulty));
        public string Cue => IsExecutioner ? BossVisuals.ExecutionerCue(VisualState, Pattern, Step, StrikeCount) :
            IsSovereign ? GuardianVisuals.SovereignCue(VisualState, Pattern, Step) :
            IsGuardian ? GuardianVisuals.Cue(VisualState, Pattern, Step, StrikeCount) :
            IsBeast ? BeastVisuals.Cue(VisualState, Pattern, Step, StrikeCount) :
            BossVisuals.Cue(VisualState, Pattern, Step, Phase, StrikeCount);
        public int ElapsedTicks => Runner.Tick.Raw - StartedTick;
        public bool InSequence => State == BossState.Preparation || State == BossState.Attacking || State == BossState.Recovery;
        public float AshElapsed => (Runner.Tick.Raw - AshStartedTick) * Runner.DeltaTime;
        public bool AshActive => AshPresent && AshElapsed >= definition.AshWarning;
        public int VisualElapsedTicks => CombatRules.RenderElapsedTicks(StartedTick,
            HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime, Runner.DeltaTime);
        public bool AshVisuallyActive => AshPresent && CombatRules.RenderElapsedTicks(AshStartedTick,
            HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime, Runner.DeltaTime) >= CombatRules.Ticks(definition.AshWarning, Runner.DeltaTime);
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
            RecentDamage.Clear();
            Challenge = default;
            Health = MaxHealth;
            Phase = 1;
            Posture = 0;
            SequenceNumber = 0;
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
            if (!HasStateAuthority || !EncounterEnabled || Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat) return;
            if (UpdateCondition()) return;
            if (IsBeast) UpdateRearThreat();
            if (State == BossState.Staggered || State == BossState.PhaseTransition)
            {
                float duration = State == BossState.Staggered ? definition.PostureBreakDuration : definition.TransitionDuration;
                if (ElapsedTicks >= CombatRules.Ticks(duration, Runner.DeltaTime))
                {
                    Posture = 0;
                    Target = null;
                    Enter(BossState.Idle);
                    Pause = TickTimer.CreateFromSeconds(Runner, definition.PauseSeconds(Difficulty));
                }
                return;
            }
            if (InSequence)
            {
                if (!LivingTarget()) { CancelSequence(); return; }
                if (ElapsedTicks >= BeastRules.TotalTicks(Attack.Timing, RecoverySeconds, Runner.DeltaTime))
                {
                    if (Step + 1 < StrikeCount) { Step++; BeginStrike(); }
                    else CancelSequence();
                    return;
                }
                var window = CombatRules.Window(Attack.Timing, ElapsedTicks, Runner.DeltaTime);
                State = window == ActionWindow.Windup ? BossState.Preparation : window == ActionWindow.Active ? BossState.Attacking : BossState.Recovery;
                if (IsBeast) AdvanceBeastMotion();
                return;
            }
            if (!Pause.ExpiredOrNotRunning(Runner)) return;
            ApplyChallengeAtBoundary();
            if (!LivingTarget()) SelectTarget();
            if (!LivingTarget()) { State = BossState.Idle; return; }
            if (IsBeast) { ApproachBeastSequence(); return; }
            var offset = Target.transform.position - transform.position;
            offset.y = 0;
            float distance = offset.magnitude;
            if (distance > definition.DetectionRange) { Target = null; State = BossState.Idle; return; }
            Result = AttemptPhase.Combat;
            if (offset.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), definition.TurnSpeed * Runner.DeltaTime);
            if (BossRules.NeedsApproach(distance, definition.PreferredDistance))
            {
                State = BossState.Approach;
                float movement = Mathf.Min(definition.MoveSpeed * Runner.DeltaTime, distance - definition.PreferredDistance);
                if (IsGuardian) transform.position = ClipBossDestination(transform.position + offset.normalized * movement);
                else Move(offset.normalized, movement);
                return;
            }
            if (Vector3.Angle(transform.forward, offset) > 8) return;
            BeginSequence(definition.Sequence(SequenceNumber, Phase, Difficulty));
        }

        private void BeginSequence(BossPattern pattern)
        {
            Pattern = pattern;
            SequenceNumber++;
            Step = 0;
            if (Challenge.Pending)
            {
                var challenge = Challenge;
                challenge.AtBoundary(Runner.Tick.Raw, Runner.DeltaTime, LivingTarget() && Target.InputAuthority == challenge.Player);
                Challenge = challenge;
            }
            // Target stays committed; each new charge announces its own frozen direction.
            BeginStrike();
        }

        // Resolve after all hunters have submitted this tick's defense and KCC displacement.
        public void AfterTick()
        {
            if (!HasStateAuthority || !EncounterEnabled || Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat) return;
            if (!AnyLivingHunter()) { Finish(AttemptPhase.Defeat); return; }
            ResolveTerrain();
            if (State == BossState.Attacking)
            {
                if (IsGuardian) ResolveGuardianAttack();
                else if (IsBeast) ResolveBeastAttack();
                else
                {
                    if (Phase == 2 && (Pattern == BossPattern.Overhead || Pattern == BossPattern.Execution && Step == 0) && !AshCreated) CreateAsh();
                    hitbox.Resolve(Attack);
                }
            }
            if (AshPresent)
            {
                ashHitbox.transform.SetPositionAndRotation(AshCenter, AshRotation);
                if (AshElapsed >= definition.AshWarning + definition.AshDuration) CancelHazard();
                else if (AshActive) ashHitbox.ResolveBox(definition.AshDamage, definition.AshSize);
            }
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.ExpireDowned();
            // Damage and downed expiry win over a rescue completing on the same tick.
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.ResolveRescue();
            if (!AnyLivingHunter()) Finish(AttemptPhase.Defeat);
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
            Difficulty = difficulty; Health = MaxHealth;
        }
        public void RequestChallenge(HunterController hunter)
        {
            if (!HasStateAuthority || !EncounterEnabled || ParticipantCount <= 1 || Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat || hunter == null ||
                hunter.Runner != Runner || !hunter.IsStanding || hunter.EquippedAbility != ActiveAbility.Desafio ||
                Vector3.Distance(hunter.transform.position, transform.position) > definition.DetectionRange ||
                !Runner.TryGetPlayerObject(hunter.Object.InputAuthority, out var registered) || registered != hunter.Object) return;
            var challenge = Challenge; challenge.Request(hunter.Object.InputAuthority); Challenge = challenge;
        }
        private void ApplyChallengeAtBoundary()
        {
            if (Challenge.Player == PlayerRef.None) return;
            bool valid = Runner.TryGetPlayerObject(Challenge.Player, out var obj) && obj.IsValid &&
                obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding &&
                Vector3.Distance(obj.transform.position, transform.position) <= definition.DetectionRange;
            var challenge = Challenge;
            // Approach may choose the queued hunter; its five seconds start only when the new sequence begins.
            bool active = valid && (challenge.Pending || challenge.AtBoundary(Runner.Tick.Raw, Runner.DeltaTime, true));
            if (!valid) challenge = default;
            Challenge = challenge;
            if (active) Target = obj;
        }
        private void SelectTarget()
        {
            float highestScore = float.NegativeInfinity;
            Target = null;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                {
                    float distance = Vector3.Distance(obj.transform.position, transform.position);
                    if (distance > definition.DetectionRange) continue;
                    float damage = RecentDamage.TryGet(player, out var recent) ? CooperationRules.RecentDamage(recent.Amount, recent.Tick,
                        Runner.Tick.Raw, CombatRules.Ticks(definition.RecentDamageMemory, Runner.DeltaTime)) : 0;
                    float score = CooperationRules.TargetScore(distance, definition.DetectionRange, damage, definition.Boss.MaxHealth, definition.RecentDamageWeight);
                    if (score > highestScore || score == highestScore && (Target == null || player.RawEncoded < Target.InputAuthority.RawEncoded))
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
            Enter(BossState.Preparation); AshCreated = false; hitbox.BeginStrike();
            if (IsBeast) PrepareBeastStrike();
            if (IsGuardian) PrepareGuardianStrike();
        }
        private void Enter(BossState state) { State = state; StartedTick = Runner.Tick.Raw; }
        private void CancelSequence()
        {
            Target = null;
            hitbox.BeginStrike();
            ClearBeastMotion(false);
            Enter(BossState.Idle);
            Pause = TickTimer.CreateFromSeconds(Runner, definition.PauseSeconds(Difficulty));
        }

        protected override HitResolution ResolveHit(MeleeHitbox source, AttackDefinition attack)
        {
            if (!EncounterEnabled || Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat || State == BossState.PhaseTransition)
                return new HitResolution(DamageOutcome.Rejected);
            float multiplier = State == BossState.Staggered ? definition.VulnerableDamageMultiplier :
                CoreExposed && GuardianRules.AtCore(source.transform.position, transform.position, transform.forward, definition.CoreArc, definition.CoreReach) ?
                definition.CoreDamageMultiplier : 1;
            return new HitResolution(DamageOutcome.Hit, attack.Damage * multiplier * EncounterConditionRules.IncomingDamageMultiplier(Fury.Stage),
                postureContribution: attack.PostureContribution * definition.HeavyPostureMultiplier);
        }

        protected override void OnHitResolved(HitResolution result, MeleeHitbox source)
        {
            var attacker = source.GetComponentInParent<HunterController>();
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
            if (Health <= 0) { Finish(AttemptPhase.Victory); return; }
            QueueFuryThresholds();
            if (BossRules.ShouldTransition(Health, MaxHealth, Phase))
            {
                Phase = 2;
                Posture = 0;
                CancelHazard();
                hitbox.BeginStrike();
                Enter(BossState.PhaseTransition);
                return;
            }
            if (result.Damage > 0) AddPosture(result.PostureContribution);
        }

        public override void OnAttackResolved(HitResolution result)
        {
            if (HasStateAuthority && result.Outcome == DamageOutcome.Parried)
                AddPosture(result.PostureContribution * definition.ParryPostureMultiplier);
        }

        private void AddPosture(float contribution)
        {
            if (IsExhausted || State == BossState.Staggered || State == BossState.PhaseTransition || State == BossState.Dead || Result == AttemptPhase.Defeat) return;
            Posture = BossRules.AddPosture(Posture, contribution, MaxPosture);
            if (Posture < MaxPosture) return;
            hitbox.BeginStrike();
            CancelHazard();
            Enter(BossState.Staggered);
        }

        private void CreateAsh()
        {
            AshCreated = true;
            AshPresent = true;
            AshStartedTick = Runner.Tick.Raw;
            AshRotation = transform.rotation;
            AshCenter = transform.position + transform.forward * (definition.AshSize.y * 0.5f + 0.8f);
            AshCenter = new Vector3(AshCenter.x, SpawnPosition.y, AshCenter.z);
            ashHitbox.transform.SetPositionAndRotation(AshCenter, AshRotation);
            ashHitbox.BeginStrike();
        }
        public void PrepareEncounter()
        {
            if (!HasStateAuthority) return;
            EncounterEnabled = false;
            Target = null;
            CancelHazard();
            ClearCondition();
            Enter(BossState.Idle);
        }

        public bool BeginEncounter(string attemptId, int participants = 1)
        {
            if (!HasStateAuthority || EncounterEnabled || Result != AttemptPhase.Preparation || string.IsNullOrWhiteSpace(attemptId) || participants < 1 || participants > 4) return false;
            if (!EncounterConditionRules.Compatible(IsBeast ? 2 : IsExecutioner ? 4 : IsSovereign ? 5 : IsGuardian ? 3 : 1, Difficulty, SelectedCondition)) return false;
            ParticipantCount = participants;
            Health = MaxHealth; Posture = 0; RecentDamage.Clear();
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.BeginCooperativeAttempt();
            AttemptId = attemptId;
            EncounterEnabled = true;
            BeginCondition();
            return true;
        }
        private void CancelHazard()
        {
            AshPresent = false; AshCreated = false; AshStartedTick = 0; ashHitbox.BeginStrike();
            ClearBeastMotion();
        }
        private void Finish(AttemptPhase result)
        {
            if (Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat) return;
            Result = result;
            if (result == AttemptPhase.Victory && TrialSession.Active != null && TrialSession.Active.Room != null)
                TrialSession.Active.Room.ConfirmVictory(AttemptId.ToString());
            CancelHazard();
            hitbox.BeginStrike();
            Pause = TickTimer.None;
            ClearCondition();
            Challenge = default;
            Enter(result == AttemptPhase.Victory ? BossState.Dead : BossState.Idle);
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.FinishAttempt(result);
        }
    }
}
