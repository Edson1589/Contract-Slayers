using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(MeleeHitbox))]
    public sealed class EncounterSummon : Combatant
    {
        [SerializeField, Min(1)] private float maxHealth = 43;
        [SerializeField, Min(.1f)] private float moveSpeed = 4.1f;
        [SerializeField, Min(.1f)] private float cooldown = 1.9f;
        [SerializeField, Min(.1f)] private float turnSpeed = 320;
        [SerializeField] private AttackDefinition attack = new AttackDefinition
        {
            Damage = 11, Range = 1.55f, Arc = 105, BlockCost = 17, Parryable = false,
            Timing = new ActionTiming { Windup = .62f, Active = .16f, Recovery = .5f }
        };
        [SerializeField] private LineRenderer warning;
        [SerializeField] private Renderer visualBody;
        [SerializeField] private HeathPacklingVisual packlingVisual;
        [SerializeField] private MeshRenderer packlingWarning;
        [SerializeField] private bool returnsToOwner;
        [SerializeField, Min(0)] private float rangedSpacing;
        [SerializeField, Range(.1f, 1f)] private float incomingDamageMultiplier = 1;
        [Networked] private NetworkObject Owner { get; set; }
        [Networked] internal NetworkId LinkedFocus { get; private set; }
        [Networked] private NetworkObject Target { get; set; }
        [Networked] private TickTimer Lifetime { get; set; }
        [Networked] private TickTimer Cooldown { get; set; }
        [Networked] internal int Ordinal { get; private set; }
        [Networked] private int CreatedTick { get; set; }
        [Networked] private int AttackTick { get; set; }
        [Networked] private NetworkBool Striking { get; set; }
        private readonly RaycastHit[] casts = new RaycastHit[16];
        private MeleeHitbox hitbox;
        private BeastVisuals ownerVisuals;
        private int lastVisualSpawn, lastVisualStrike, lastVisualTell, lastVisualFoot;
        private MaterialPropertyBlock packlingTelegraphProperties;
        public override CombatTeam Team => CombatTeam.Enemies;
        public override float MaxHealth => maxHealth;
        internal int VisualStartTick => CreatedTick;
        internal Renderer VisualBody => visualBody;
        internal AttackDefinition VisualAttack => attack;
        internal LineRenderer VisualWarning => warning;
        internal int VisualStrikeTick => AttackTick;
        internal bool VisualStriking => Striking;
        internal (int ReadyTick, int Ordinal) StrikeTurnOrder => (Cooldown.TargetTick.GetValueOrDefault(), Ordinal);
        internal HeathPacklingVisual PacklingVisual => packlingVisual;
        internal float VisualRemaining(float clock) => Lifetime.TargetTick is int tick ? tick * Runner.DeltaTime - clock : 0;

        private BossController OwnerBoss => Owner != null && Owner.IsValid && Owner.TryGetComponent<BossController>(out var boss) ? boss : null;
        internal HunterVfxSurface ImpactSurface => OwnerBoss is { } boss
            ? boss.IsBeast ? HunterVfxSurface.Flesh : boss.IsMonolith ? HunterVfxSurface.Stone : HunterVfxSurface.Spectral
            : HunterVfxSurface.Metal;
        private bool CircleBuff(BossController boss) => boss != null && boss.IsExecutioner && boss.CryptSummonLinked(LinkedFocus);
        public override float OutgoingDamageMultiplier
        {
            get
            {
                var boss = OwnerBoss;
                return CircleBuff(boss) ? boss.Crypt.LinkedDamage : 1;
            }
        }

        protected override HitResolution ResolveHit(MeleeHitbox source, AttackDefinition attack, bool weakPoint)
        {
            var boss = OwnerBoss;
            return new HitResolution(DamageOutcome.Hit, attack.Damage *
                (CircleBuff(boss) ? boss.Crypt.LinkedIncomingDamage : incomingDamageMultiplier),
                postureContribution: attack.PostureContribution);
        }

        public void Initialize(NetworkRunner runner, NetworkObject owner, int ordinal, float lifetime, float attackDelay,
            NetworkId linkedFocus = default)
        {
            Owner = owner; Ordinal = ordinal; LinkedFocus = linkedFocus;
            CreatedTick = runner.Tick.Raw;
            Lifetime = TickTimer.CreateFromSeconds(runner, lifetime);
            Cooldown = TickTimer.CreateFromSeconds(runner, attackDelay);
            Health = MaxHealth;
        }

        public override void Spawned()
        {
            hitbox = GetComponent<MeleeHitbox>();
            ownerVisuals = null;
            lastVisualSpawn = lastVisualStrike = lastVisualTell = lastVisualFoot = int.MinValue;
            if (packlingVisual != null) packlingVisual.ResetPose();
            if (packlingWarning != null)
            {
                packlingTelegraphProperties ??= new MaterialPropertyBlock();
                packlingWarning.enabled = false;
            }
        }

        // The owning encounter calls this after hunter movement and defense for the tick.
        public void ResolveEncounterTick()
        {
            if (!HasStateAuthority || Health <= 0 || !Striking ||
                !TryGetTarget(Target, out _)) return;
            if (rangedSpacing == 0 && CombatRules.Window(attack.Timing, Runner.Tick.Raw - AttackTick, Runner.DeltaTime) == ActionWindow.Active)
                hitbox.Resolve(attack, terrainCoverOnly: OwnerBoss is { IsBeast: true } or { IsExecutioner: true });
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority) return;
            var owner = OwnerBoss;
            if (Health <= 0 || Lifetime.ExpiredOrNotRunning(Runner) || Owner == null || !Owner.IsValid)
            {
                if (owner != null)
                {
                    if (!returnsToOwner && owner.IsBeast) owner.RecordBeastSummonExit(Object.Id, transform.position, Health <= 0);
                    else if (returnsToOwner && owner.IsMonolith) owner.RecordMonolithFragmentExit(Object.Id, transform.position, true);
                }
                Runner.Despawn(Object);
                return;
            }
            if (returnsToOwner)
            {
                ReturnToOwner();
                return;
            }
            if (owner != null && owner.SummonAttacksSuspended)
            {
                if (Striking)
                {
                    Striking = false;
                    Cooldown = TickTimer.CreateFromSeconds(Runner, cooldown);
                }
                return;
            }
            if (Striking)
            {
                if (!TryGetTarget(Target, out _) ||
                    Runner.Tick.Raw - AttackTick >= CombatRules.TotalTicks(attack.Timing, Runner.DeltaTime))
                {
                    Striking = false;
                    Cooldown = TickTimer.CreateFromSeconds(Runner, cooldown);
                }
                return;
            }

            Target = SelectTarget();
            if (Target == null) return;
            Vector3 offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            float distance = offset.magnitude;
            if (owner is { IsExecutioner: true })
            {
                AdvanceCryptSkeleton(owner, offset, distance);
                return;
            }
            bool beastPackling = owner != null && owner.IsBeast;
            if (beastPackling && distance <= .01f)
            {
                CircleTarget(transform.forward);
                return;
            }
            if (distance < .001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), turnSpeed * Runner.DeltaTime);
            bool sovereign = owner != null && owner.IsSovereign;
            bool retreat = rangedSpacing > 0 && distance < rangedSpacing;
            bool inRange = InStrikeRange(distance, beastPackling);
            bool lineClear = inRange && HasClearStrike(Target);
            if (inRange && (lineClear || !sovereign))
            {
                if (beastPackling)
                {
                    if (!lineClear) CircleTarget(offset / distance);
                    return;
                }
                if (Cooldown.ExpiredOrNotRunning(Runner) && FacesStrike(offset, beastPackling: false) &&
                    lineClear && (owner == null || (sovereign && rangedSpacing > 0 ?
                        owner.QueueRuinGuardianBolt(this, offset / distance) :
                        owner.ReserveSummonAttack(attack.Timing, sovereign ? this : null))))
                    BeginStrike();
                else if (sovereign) CircleTarget(offset / distance);
                return;
            }
            Vector3 forward = offset / distance * (retreat ? -1 : 1);
            float stride = Mathf.Min(moveSpeed * Runner.DeltaTime,
                retreat ? rangedSpacing - distance : sovereign && !lineClear ? distance : distance - attack.Range * .8f);
            float direct = ClearTravel(forward, stride);
            bool clearApproach = direct >= stride * .5f;
            if (sovereign)
            {
                float lookAhead = sovereign && (retreat || inRange) ? .95f : Mathf.Min(distance - attack.Range * .8f, 1.45f);
                clearApproach = ClearTravel(forward, lookAhead) >= lookAhead * .75f;
            }
            if (clearApproach) transform.position += forward * direct;
            else
            {
                Vector3 side = Vector3.Cross(Vector3.up, forward) * (Ordinal % 2 == 0 ? 1 : -1);
                Vector3 detour = (side + forward * .2f).normalized;
                float available = ClearTravel(detour, stride);
                if (available < stride * .25f) { detour = -side; available = ClearTravel(detour, stride); }
                transform.position += detour * available;
            }
        }

        private void AdvanceCryptSkeleton(BossController boss, Vector3 offset, float distance)
        {
            float delta = Runner.DeltaTime;
            float age = (Runner.Tick.Raw - CreatedTick) * delta;
            if (age < CryptSkeletonVisual.FormSeconds) return;
            Vector3 toward = distance > .001f ? offset / distance : transform.forward;
            if (CanReachCryptTarget())
            {
                var facing = Quaternion.LookRotation(toward);
                if (Cooldown.ExpiredOrNotRunning(Runner) && boss.TryReserveCryptSkeletonStrike(this))
                {
                    transform.rotation = facing;
                    BeginStrike();
                }
                else transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * delta);
                return;
            }
            var side = Vector3.Cross(Vector3.up, toward) * (Ordinal % 2 == 0 ? 1 : -1);
            var heading = CryptCombat.SkeletonHeading(toward, distance, attack.Range, age, CreatedTick, Ordinal);
            float speed = moveSpeed * (CircleBuff(boss) ? boss.Crypt.LinkedSpeed : boss.Crypt.LegionSpeed);
            float stride = speed * delta;
            if (ClearTravel(heading, .9f) < .62f)
            {
                var detour = (side + toward * .3f).normalized;
                var alternate = (-side + toward * .3f).normalized;
                heading = ClearTravel(detour, .9f) >= ClearTravel(alternate, .9f) ? detour : alternate;
            }
            var destination = transform.position + heading * ClearTravel(heading, stride);
            if (boss.TryCryptSkeletonGround(destination, out var ground))
                transform.position = ground;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading), turnSpeed * delta);
        }

        internal bool ReadyForCryptStrike() => Health > 0 && !Striking && !Lifetime.ExpiredOrNotRunning(Runner) &&
            Cooldown.ExpiredOrNotRunning(Runner) && TryGetTarget(Target, out _) && CanReachCryptTarget();

        private bool CanReachCryptTarget() => CryptCombat.SkeletonInReach(transform.position, Target.transform.position, attack.Range) &&
            HasClearStrike(Target);

        private bool InStrikeRange(float distance, bool beastPackling = false) =>
            distance >= rangedSpacing && distance <= attack.Range * (beastPackling ? .94f : .86f);

        private bool FacesStrike(Vector3 offset, bool beastPackling) =>
            CombatRules.InArc(transform.forward, offset, beastPackling ? attack.Arc : 40);

        private bool HasClearStrike(NetworkObject target) =>
            !hitbox.AreaHasCover(Runner.GetPhysicsScene(), target.transform.position + Vector3.up);

        internal bool ReadyForBeastBite()
        {
            if (Health <= 0 || Striking || Lifetime.ExpiredOrNotRunning(Runner) ||
                !Cooldown.ExpiredOrNotRunning(Runner) || !TryGetTarget(Target, out _)) return false;
            var offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            return InStrikeRange(offset.magnitude, beastPackling: true) && FacesStrike(offset, beastPackling: true) &&
                HasClearStrike(Target);
        }

        internal void BeginStrike()
        {
            Striking = true;
            AttackTick = Runner.Tick.Raw;
            hitbox.BeginStrike();
        }

        internal bool HasEarlierRuinGuardianTurn(EncounterSummon requester)
        {
            if (Health <= 0 || Striking || !Cooldown.ExpiredOrNotRunning(Runner) || !TryGetTarget(Target, out _)) return false;
            if (!SovereignCombat.EarlierGuardianTurn(Cooldown.TargetTick.GetValueOrDefault(), Ordinal,
                    requester.Cooldown.TargetTick.GetValueOrDefault(), requester.Ordinal)) return false;

            var offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            return offset.sqrMagnitude > .000001f && InStrikeRange(offset.magnitude) &&
                FacesStrike(offset, beastPackling: false) && HasClearStrike(Target);
        }

        private void CircleTarget(Vector3 toward)
        {
            var side = Vector3.Cross(Vector3.up, toward) * (Ordinal % 2 == 0 ? 1 : -1);
            float stride = moveSpeed * .55f * Runner.DeltaTime;
            float travel = ClearTravel(side, stride);
            if (travel < stride * .25f)
            {
                side = -side;
                travel = ClearTravel(side, stride);
            }
            transform.position += side * travel;
        }

        private float ClearTravel(Vector3 direction, float stride)
        {
            int count = Runner.GetPhysicsScene().SphereCast(transform.position + Vector3.up * .42f, .34f, direction,
                casts, stride + .06f, 5, QueryTriggerInteraction.Ignore);
            if (count == casts.Length) return 0;
            for (int i = 0; i < count; i++)
                if (EncounterObstacle.BlocksPath(casts[i].collider))
                    stride = Mathf.Min(stride, Mathf.Max(0, casts[i].distance - .06f));
            return stride;
        }

        private void ReturnToOwner()
        {
            var boss = Owner.GetComponent<BossController>();
            if (!boss.EncounterEnabled || boss.AttemptFinished)
            {
                Runner.Despawn(Object);
                return;
            }
            Vector3 offset = Vector3.ProjectOnPlane(boss.transform.position - transform.position, Vector3.up);
            float distance = offset.magnitude;
            if (distance <= 1.55f)
            {
                if (!hitbox.AreaHasCover(Runner.GetPhysicsScene(), boss.AimPoint))
                {
                    boss.ApplyMonolithFragment(Object.Id, transform.position);
                    Runner.Despawn(Object);
                }
                return;
            }
            if (!Cooldown.ExpiredOrNotRunning(Runner)) return;

            Vector3 forward = offset / distance;
            float stride = Mathf.Min(moveSpeed * Runner.DeltaTime, distance - 1.5f);
            Vector3 direction = forward;
            float lookAhead = Mathf.Min(distance, 1.4f);
            // shortcut: local detours fit Ruins; use pathfinding if future arenas add concave routes.
            if (ClearTravel(forward, lookAhead) < lookAhead * .8f)
            {
                int sign = Ordinal % 2 == 0 ? 1 : -1;
                Vector3 side = Vector3.Cross(Vector3.up, forward) * sign;
                direction = (side + forward * .26f).normalized;
                if (ClearTravel(direction, stride) < stride * .4f) direction = (-side + forward * .26f).normalized;
            }
            transform.position += direction * ClearTravel(direction, stride);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Runner.DeltaTime);
        }

        private NetworkObject SelectTarget()
        {
            NetworkObject closest = null, assigned = null;
            float best = float.PositiveInfinity;
            int assignedRank = int.MaxValue;
            int index = 0, standing = 0;
            foreach (var player in Runner.ActivePlayers)
            {
                if (!Runner.TryGetPlayerObject(player, out var obj) || !TryGetTarget(obj, out _)) continue;
                if (index++ == Ordinal) assigned = obj;
                standing++;
                float distance = (obj.transform.position - transform.position).sqrMagnitude;
                if (distance > best || distance == best && player.RawEncoded >= assignedRank) continue;
                closest = obj; best = distance; assignedRank = player.RawEncoded;
            }
            // Split pressure while the assigned hunter stays reasonably close to the pack.
            return standing > 1 && assigned != null && (assigned.transform.position - transform.position).sqrMagnitude <=
                (Mathf.Sqrt(best) + 5) * (Mathf.Sqrt(best) + 5) ? assigned : closest;
        }

        private static bool TryGetTarget(NetworkObject obj, out HunterController hunter)
        {
            hunter = null;
            return obj != null && obj.IsValid && obj.TryGetComponent(out hunter) && hunter.IsStanding;
        }

        public override void Render()
        {
            if (returnsToOwner || rangedSpacing > 0) return;
            float clock = HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime;
            float delta = Runner.DeltaTime;
            int elapsed = CombatRules.RenderElapsedTicks(AttackTick, clock, delta);
            var window = CombatRules.Window(attack.Timing, elapsed, delta);
            if (packlingVisual != null)
            {
                RenderPackling(clock, elapsed, delta, window);
                return;
            }
            if (warning == null) return;
            warning.enabled = Striking && window == ActionWindow.Windup;
            if (!warning.enabled) return;
            Vector3 center = transform.position + Vector3.up * .06f;
            warning.SetPosition(0, center);
            for (int i = 0; i <= 16; i++)
                warning.SetPosition(i + 1, center + transform.rotation * Quaternion.Euler(0, attack.Arc * (i / 16f - .5f), 0) *
                    Vector3.forward * attack.Range);
            warning.SetPosition(18, center);
        }

        private void RenderPackling(float clock, int elapsed, float delta, ActionWindow window)
        {
            float age = clock - CreatedTick * delta;
            float remaining = VisualRemaining(clock);
            bool stepped = packlingVisual.Draw(this, clock, age, elapsed, delta);
            var boss = OwnerBoss;
            bool present = boss == null || boss.EncounterEnabled && !boss.AttemptFinished;
            bool striking = present && Striking && Health > 0 && remaining > 0;
            HeathFangEffects.DrawPacklingTelegraph(packlingWarning, packlingTelegraphProperties, transform.position,
                transform.rotation, attack, striking, elapsed, delta);
            if (boss != null && ownerVisuals == null) boss.TryGetComponent(out ownerVisuals);
            var effect = ownerVisuals != null ? ownerVisuals.Effects : null;
            if (effect == null || boss == null || !present || remaining <= 0) return;
            var audio = ownerVisuals.Sound is { Ready: true } sound ? sound : null;
            effect.DrawPackling(packlingVisual.Skin, age, remaining, striking && window == ActionWindow.Windup, clock + Ordinal);
            if (age >= 0 && age < .48f && HeathFangEffects.AcceptStamp(CreatedTick, ref lastVisualSpawn))
            {
                effect.PlayPacklingArrival(transform.position);
                if (age <= HeathFangAudio.CueTolerance) audio?.PacklingArrival(transform.position);
            }
            if (striking && window == ActionWindow.Windup && elapsed * delta <= HeathFangAudio.CueTolerance &&
                HeathFangEffects.AcceptStamp(AttackTick, ref lastVisualTell))
                audio?.PacklingTell(packlingVisual.Muzzle.position);
            if (striking && window == ActionWindow.Active && HeathFangEffects.AcceptStamp(AttackTick, ref lastVisualStrike))
            {
                effect.PlayPacklingStrike(packlingVisual.Muzzle, attack.Range);
                int activeAt = CombatRules.Ticks(attack.Timing.Windup, delta);
                if ((elapsed - activeAt) * delta <= HeathFangAudio.CueTolerance)
                    audio?.PacklingStrike(packlingVisual.Muzzle.position);
            }
            if (stepped && audio != null && HeathFangEffects.AcceptStamp(Mathf.FloorToInt(clock / delta), ref lastVisualFoot))
                audio.PacklingStep(transform.position);
        }
    }
}
