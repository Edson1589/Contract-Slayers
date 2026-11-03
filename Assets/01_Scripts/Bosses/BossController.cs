using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(MeleeHitbox))]
    public sealed class BossController : Combatant, IAfterTick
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
        public BossCombatDefinition Definition => definition;
        public Transform LockPoint => lockPoint;
        public override CombatTeam Team => CombatTeam.Enemies;
        public override float MaxHealth => definition.Boss.MaxHealth;
        public AttackDefinition Attack => definition.Attack(Pattern, Step);
        public int ElapsedTicks => Runner.Tick.Raw - StartedTick;
        public bool InSequence => State == BossState.Preparation || State == BossState.Attacking || State == BossState.Recovery;
        public float AshElapsed => (Runner.Tick.Raw - AshStartedTick) * Runner.DeltaTime;
        public bool AshActive => AshPresent && AshElapsed >= definition.AshWarning;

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
            Health = MaxHealth;
            Phase = 1;
            Posture = 0;
            SequenceNumber = 0;
            Pattern = BossPattern.Combo;
            Step = 0;
            Target = null;
            Result = AttemptPhase.Preparation;
            EncounterEnabled = true;
            AttemptId = "";
            Pause = TickTimer.None;
            Attempt++;
            CancelHazard();
            ClearFeedback();
            hitbox.BeginStrike();
            Enter(BossState.Idle);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !EncounterEnabled || Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat) return;
            if (State == BossState.Staggered || State == BossState.PhaseTransition)
            {
                float duration = State == BossState.Staggered ? definition.PostureBreakDuration : definition.TransitionDuration;
                if (ElapsedTicks >= CombatRules.Ticks(duration, Runner.DeltaTime))
                {
                    Posture = 0;
                    Enter(BossState.Idle);
                    Pause = TickTimer.CreateFromSeconds(Runner, definition.SequencePause);
                }
                return;
            }
            if (InSequence)
            {
                if (!LivingTarget()) { CancelSequence(); return; }
                if (ElapsedTicks >= CombatRules.TotalTicks(Attack.Timing, Runner.DeltaTime))
                {
                    if (Step + 1 < BossCombatDefinition.StrikeCount(Pattern, Phase)) { Step++; BeginStrike(); }
                    else CancelSequence();
                    return;
                }
                var window = CombatRules.Window(Attack.Timing, ElapsedTicks, Runner.DeltaTime);
                State = window == ActionWindow.Windup ? BossState.Preparation : window == ActionWindow.Active ? BossState.Attacking : BossState.Recovery;
                return;
            }
            if (!Pause.ExpiredOrNotRunning(Runner)) return;
            SelectTarget();
            if (!LivingTarget()) { State = BossState.Idle; return; }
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
                Move(offset.normalized, Mathf.Min(definition.MoveSpeed * Runner.DeltaTime, distance - definition.PreferredDistance));
                return;
            }
            if (Vector3.Angle(transform.forward, offset) > 8) return;
            Pattern = (BossPattern)(SequenceNumber++ % 3);
            Step = 0;
            // Facing and target remain committed for the entire sequence, including delayed follow-ups.
            BeginStrike();
        }

        // Resolve after all hunters have submitted this tick's defense and KCC displacement.
        public void AfterTick()
        {
            if (!HasStateAuthority || !EncounterEnabled || Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat) return;
            if (!AnyLivingHunter()) { Finish(AttemptPhase.Defeat); return; }
            if (State == BossState.Attacking)
            {
                if (Phase == 2 && Pattern == BossPattern.Overhead && !AshCreated) CreateAsh();
                hitbox.Resolve(Attack);
            }
            if (AshPresent)
            {
                ashHitbox.transform.SetPositionAndRotation(AshCenter, AshRotation);
                if (AshElapsed >= definition.AshWarning + definition.AshDuration) CancelHazard();
                else if (AshActive) ashHitbox.ResolveBox(definition.AshDamage, definition.AshSize);
            }
            if (!AnyLivingHunter()) Finish(AttemptPhase.Defeat);
        }

        private bool AnyLivingHunter()
        {
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.Health > 0) return true;
            return false;
        }

        private bool LivingTarget() => Target != null && Target.IsValid && Target.TryGetComponent<HunterController>(out var hunter) && hunter.Health > 0;
        private void SelectTarget()
        {
            float closest = definition.DetectionRange * definition.DetectionRange;
            Target = null;
            // shortcut: nearest living hunter at sequence boundaries; recent-damage targeting belongs to T049.
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.Health > 0)
                {
                    float distance = (obj.transform.position - transform.position).sqrMagnitude;
                    if (distance <= closest) { closest = distance; Target = obj; }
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

        private void BeginStrike() { Enter(BossState.Preparation); AshCreated = false; hitbox.BeginStrike(); }
        private void Enter(BossState state) { State = state; StartedTick = Runner.Tick.Raw; }
        private void CancelSequence()
        {
            hitbox.BeginStrike();
            Enter(BossState.Idle);
            Pause = TickTimer.CreateFromSeconds(Runner, definition.SequencePause);
        }

        protected override HitResolution ResolveHit(MeleeHitbox source, AttackDefinition attack)
        {
            if (!EncounterEnabled || Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat || State == BossState.PhaseTransition)
                return new HitResolution(DamageOutcome.Rejected);
            return new HitResolution(DamageOutcome.Hit, attack.Damage * (State == BossState.Staggered ? definition.VulnerableDamageMultiplier : 1),
                postureContribution: attack.PostureContribution * definition.HeavyPostureMultiplier);
        }

        protected override void OnHitResolved(HitResolution result)
        {
            if (Health <= 0) { Finish(AttemptPhase.Victory); return; }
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
            if (State == BossState.Staggered || State == BossState.PhaseTransition || State == BossState.Dead || Result == AttemptPhase.Defeat) return;
            Posture = BossRules.AddPosture(Posture, contribution, definition.Boss.MaxPosture);
            if (Posture < definition.Boss.MaxPosture) return;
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
            Enter(BossState.Idle);
        }

        public bool BeginEncounter(string attemptId)
        {
            if (!HasStateAuthority || EncounterEnabled || Result != AttemptPhase.Preparation || string.IsNullOrWhiteSpace(attemptId)) return false;
            AttemptId = attemptId;
            EncounterEnabled = true;
            return true;
        }
        private void CancelHazard() { AshPresent = false; AshCreated = false; AshStartedTick = 0; ashHitbox.BeginStrike(); }
        private void Finish(AttemptPhase result)
        {
            if (Result == AttemptPhase.Victory || Result == AttemptPhase.Defeat) return;
            Result = result;
            if (result == AttemptPhase.Victory && TrialSession.Active != null && TrialSession.Active.Room != null)
                TrialSession.Active.Room.ConfirmVictory(AttemptId.ToString());
            CancelHazard();
            hitbox.BeginStrike();
            Pause = TickTimer.None;
            Enter(result == AttemptPhase.Victory ? BossState.Dead : BossState.Idle);
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter)) hunter.FinishAttempt(result);
        }
    }
}
