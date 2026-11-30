using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [Networked] public Vector3 MotionOrigin { get; private set; }
        [Networked] public Vector3 MotionDestination { get; private set; }
        [Networked] public Quaternion MotionRotation { get; private set; }
        [Networked] private NetworkObject RearHunter { get; set; }
        [Networked] private int RearStartedTick { get; set; }
        [Networked] private int BeastStrikeCount { get; set; }
        [Networked] private int BeastPrevious { get; set; }
        [Networked] private int BeastOlder { get; set; }
        [Networked] private int BeastBurst { get; set; }
        [Networked] private int BeastOrbitSign { get; set; }
        [Networked] private TickTimer BeastCollisionCooldown { get; set; }
        [Networked] public NetworkBool BeastCollisionStunned { get; private set; }
        [Networked] public int BeastFuryStartedTick { get; private set; }
        [Networked] private NetworkBool BeastChargeWillCrash { get; set; }
        [Networked, Capacity(HeathFangCombat.MoveCapacity)] private NetworkArray<TickTimer> BeastCooldowns => default;
        private readonly RaycastHit[] motionHits = new RaycastHit[32];
        private readonly float[] beastWeights = new float[HeathFangCombat.MoveCapacity];
        private HeathFangCombat Heath => definition.Heath;

        private void RestoreBeast()
        {
            BeastStrikeCount = 1;
            BeastPrevious = BeastOlder = BeastBurst = 0;
            BeastOrbitSign = 1;
            BeastCollisionCooldown = TickTimer.None;
            BeastCollisionStunned = false;
            BeastFuryStartedTick = 0;
            for (int i = 0; i < BeastCooldowns.Length; i++) BeastCooldowns.Set(i, TickTimer.None);
            ClearBeastSummons();
        }

        private void UpdateRearThreat()
        {
            if (State == BossState.PhaseTransition || State == BossState.Staggered) { RearHunter = null; return; }
            if (RearHunter != null && RearHunter.IsValid && RearHunter.TryGetComponent<HunterController>(out var previous) && previous.IsStanding &&
                BeastRules.InRear(transform.position, transform.forward, RearHunter.transform.position, definition.Tail.Range)) return;
            RearHunter = null;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding &&
                    BeastRules.InRear(transform.position, transform.forward, obj.transform.position, definition.Tail.Range))
                { RearHunter = obj; RearStartedTick = Runner.Tick.Raw; break; }
        }

        private void ApproachBeastSequence()
        {
            Result = AttemptPhase.Combat;
            var offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            float distance = offset.magnitude;
            if (distance > definition.DetectionRange) { Target = null; State = BossState.Idle; return; }
            if (BeastHazardCount > 0) return;
            if (BeastBurst >= Heath.SequencesBeforeExhaustion)
            {
                BeastBurst = 0;
                Target = null;
                Enter(BossState.BeastExhausted);
                return;
            }
            int tail = FindBeastMove(BossPattern.Tail);
            if (tail >= 0 && BeastCooldowns[tail].ExpiredOrNotRunning(Runner) && RearHunter != null && RearHunter.IsValid &&
                Runner.Tick.Raw - RearStartedTick >= CombatRules.Ticks(definition.RearThreatSeconds, Runner.DeltaTime))
            {
                Target = RearHunter;
                StartBeastSequence(tail);
                return;
            }
            if (offset.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), definition.TurnSpeed * Runner.DeltaTime);
            if (Vector3.Angle(transform.forward, offset) <= 12)
            {
                int move = ChooseBeastMove(distance);
                if (move >= 0) { StartBeastSequence(move); return; }
            }

            State = BossState.Approach;
            Vector3 direction = distance > definition.PreferredDistance ? offset.normalized :
                Vector3.Cross(Vector3.up, offset.normalized) * BeastOrbitSign;
            float speed = definition.MoveSpeed * (Phase == 2 ? Heath.FuryMoveMultiplier : 1);
            MoveBeast(direction, speed);
        }

        private int FindBeastMove(BossPattern pattern)
        {
            for (int i = 0; i < Mathf.Min(Heath.Moves.Length, BeastCooldowns.Length); i++)
                if (Heath.Moves[i].Pattern == pattern) return i;
            return -1;
        }

        private int ChooseBeastMove(float distance)
        {
            int standing = 0;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                    standing++;

            float total = 0;
            int count = Mathf.Min(Heath.Moves.Length, BeastCooldowns.Length);
            for (int i = 0; i < count; i++)
            {
                var move = Heath.Moves[i];
                beastWeights[i] = BeastCooldowns[i].ExpiredOrNotRunning(Runner) && move.Pattern != BossPattern.Tail &&
                    (move.Pattern != BossPattern.PackCall || OpenBeastSummonSlots() >= 2) ?
                    BeastRules.Weight(move, Phase, distance, standing, (BossPattern)(BeastPrevious - 1), (BossPattern)(BeastOlder - 1)) : 0;
                total += beastWeights[i];
            }
            if (total <= 0) return -1;
            float roll = BeastRoll(0) * total;
            for (int i = 0; i < count; i++)
            {
                roll -= beastWeights[i];
                if (roll < 0) return i;
            }
            return -1;
        }

        private float BeastRoll(int salt)
        {
            unchecked
            {
                uint hash = (uint)(Runner.Tick.Raw * 374761393 + SequenceId * 668265263 + Attempt * 1442695041 + salt);
                hash = (hash ^ (hash >> 13)) * 1274126177;
                return ((hash ^ (hash >> 16)) & 0xffff) / 65536f;
            }
        }

        private void StartBeastSequence(int index)
        {
            var move = Heath.Moves[index];
            BeastCooldowns.Set(index, TickTimer.CreateFromSeconds(Runner, move.Cooldown));
            BeastOlder = BeastPrevious;
            BeastPrevious = (int)move.Pattern + 1;
            BeastStrikeCount = BeastRules.SequenceLength(Heath, move.Pattern, Phase, BeastRoll(7919));
            BeastOrbitSign = BeastRoll(3821) < .5f ? -1 : 1;
            if (Phase == 2) BeastBurst++;
            BeginSequence(move.Pattern);
        }

        private void MoveBeast(Vector3 direction, float speed)
        {
            if (direction.sqrMagnitude < .001f) return;
            float stride = speed * Runner.DeltaTime;
            Vector3 origin = transform.position;
            Vector3 destination = ClipBossDestination(origin + direction * stride);
            if ((destination - origin).sqrMagnitude < stride * stride * .25f)
            {
                Vector3 side = Vector3.Cross(Vector3.up, direction) * BeastOrbitSign;
                destination = ClipBossDestination(origin + (side + direction * .15f).normalized * stride);
                if ((destination - origin).sqrMagnitude < stride * stride * .04f)
                    destination = ClipBossDestination(origin - side * stride);
                if ((destination - origin).sqrMagnitude < stride * stride * .04f)
                    destination = ClipBossDestination(origin - direction * stride);
            }
            transform.position = destination;
        }

        private void PrepareBeastStrike()
        {
            // Only the second scrape can select a different hunter. Every pass locks its line before damage.
            if (Pattern == BossPattern.Charge && Step == 1)
            {
                var previous = Target;
                SelectTarget();
                if (!LivingTarget()) Target = previous;
            }
            ashHitbox.BeginStrike();
            MotionOrigin = MotionDestination = transform.position;
            BeastChargeWillCrash = false;
            if (ActionPattern == BossPattern.Charge || ActionPattern == BossPattern.Leap || ActionPattern == BossPattern.SavageRend)
            {
                Vector3 offset = LivingTarget() ? Vector3.ProjectOnPlane(Target.transform.position - MotionOrigin, Vector3.up) : transform.forward;
                Vector3 direction = offset.sqrMagnitude > 0.001f ? offset.normalized : transform.forward;
                transform.rotation = Quaternion.LookRotation(direction);
                if (ActionPattern == BossPattern.Charge)
                {
                    MotionDestination = ClipBossDestination(MotionOrigin + direction * definition.ChargeDistance, out var blocker);
                    BeastChargeWillCrash = blocker != null && blocker.GetComponent<HeathChargeObstacle>() != null &&
                        BeastRules.CanCrash(Vector3.Distance(MotionOrigin, MotionDestination), Heath.MinimumCollisionTravel,
                            BeastCollisionCooldown.ExpiredOrNotRunning(Runner));
                }
                else if (ActionPattern == BossPattern.Leap)
                    MotionDestination = ClipBossDestination(BeastRules.Destination(MotionOrigin, MotionOrigin + offset, definition.LeapDistance));
                else
                    MotionDestination = ClipBossDestination(MotionOrigin + direction * Mathf.Min(Heath.RendAdvance, Mathf.Max(0, offset.magnitude - 1.3f)));
            }
            MotionRotation = transform.rotation;
            if (Pattern == BossPattern.Tail) RearHunter = null;
            PrepareBeastHazards();
        }

        private Vector3 ClipBossDestination(Vector3 destination) => ClipBossDestination(destination, out _);

        private Vector3 ClipBossDestination(Vector3 destination, out Collider blocker)
        {
            blocker = null;
            Vector3 offset = destination - transform.position;
            if (offset.sqrMagnitude < 0.00001f) return transform.position;
            Vector3 center = transform.position + Vector3.up * (definition.BodyRadius + 0.15f);
            Vector3 axis = transform.forward * definition.BodyHalfLength;
            int count = Runner.GetPhysicsScene().CapsuleCast(center - axis, center + axis, definition.BodyRadius, offset.normalized,
                motionHits, offset.magnitude + 0.08f, 5, QueryTriggerInteraction.Ignore);
            // A saturated query must not silently miss a wall. Hunters are handled by active strikes, not movement damage.
            if (count == motionHits.Length) return transform.position;
            float distance = offset.magnitude;
            for (int i = 0; i < count; i++)
                if (motionHits[i].collider.GetComponentInParent<Combatant>() == null)
                {
                    float clipped = Mathf.Max(0, motionHits[i].distance - .08f);
                    if (clipped >= distance) continue;
                    distance = clipped;
                    blocker = motionHits[i].collider;
                }
            return transform.position + offset.normalized * distance;
        }

        private void AdvanceBeastMotion()
        {
            if (ActionPattern == BossPattern.PredatorStalk && State == BossState.Preparation && LivingTarget())
            {
                Vector3 offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
                if (offset.sqrMagnitude < .001f) offset = transform.forward;
                float retreat = ElapsedTicks < CombatRules.Ticks(Attack.Timing.Windup * .4f, Runner.DeltaTime) &&
                    offset.magnitude < Heath.StalkRetreatDistance ? .95f : .15f;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), definition.TurnSpeed * Runner.DeltaTime);
                MoveBeast((Vector3.Cross(Vector3.up, offset.normalized) * BeastOrbitSign - offset.normalized * retreat).normalized, Heath.StalkSpeed);
                return;
            }
            if (ActionPattern == BossPattern.SavageRend)
            {
                int movementTicks = CombatRules.Ticks(Attack.Timing.Windup * .68f, Runner.DeltaTime);
                if (ElapsedTicks <= movementTicks)
                    transform.position = Vector3.Lerp(MotionOrigin, MotionDestination, (float)ElapsedTicks / Mathf.Max(1, movementTicks));
                return;
            }
            if (ActionPattern != BossPattern.Charge && ActionPattern != BossPattern.Leap) return;
            float progress = BeastRules.MotionProgress(ActionPattern, Attack.Timing, ElapsedTicks, Runner.DeltaTime, definition.LeapFlightSeconds);
            if (BeastChargeWillCrash)
                progress = Mathf.Clamp01(progress * definition.ChargeDistance / Vector3.Distance(MotionOrigin, MotionDestination));
            transform.position = BeastRules.MotionPosition(ActionPattern, MotionOrigin, MotionDestination, progress, definition.LeapHeight);
            if (ActionPattern != BossPattern.Charge || progress < 1) return;
            if (BeastChargeWillCrash)
            {
                BeastCollisionCooldown = TickTimer.CreateFromSeconds(Runner, Heath.CollisionCooldown);
                Posture = BossRules.AddPosture(Posture, Heath.CollisionPosture, MaxPosture);
                BeastCollisionStunned = true;
                BeastBurst = 0;
                hitbox.BeginStrike();
                ClearBeastHazards();
                ClearBeastMotion();
                Enter(BossState.Staggered);
            }
        }

        private void ResolveBeastAttack()
        {
            if (Pattern == BossPattern.PackCall)
            {
                if (ElapsedTicks == CombatRules.Ticks(Attack.Timing.Windup, Runner.DeltaTime)) SpawnBeastSummons();
            }
            else if (ActionPattern == BossPattern.Charge)
            {
                ashHitbox.transform.SetPositionAndRotation(transform.position + transform.forward * 0.75f, transform.rotation);
                ashHitbox.ResolveBox(Attack, new Vector2(definition.ChargeWidth, 3));
            }
            else if (Pattern == BossPattern.Tail)
            {
                ashHitbox.transform.SetPositionAndRotation(transform.position, transform.rotation * Quaternion.Euler(0, 180, 0));
                ashHitbox.Resolve(Attack);
            }
            else if (ActionPattern == BossPattern.Leap) hitbox.ResolveDisc(Attack, Attack.Range);
            else if (Pattern is BossPattern.Bite or BossPattern.SavageRend) hitbox.Resolve(Attack);
        }

        private void ClearBeastMotion(bool resetThreat = true)
        {
            if (IsBeast && ActionPattern == BossPattern.Leap && InSequence)
                transform.position = new Vector3(transform.position.x, MotionOrigin.y, transform.position.z);
            MotionOrigin = MotionDestination = transform.position;
            MotionRotation = transform.rotation;
            BeastChargeWillCrash = false;
            if (resetThreat) { RearHunter = null; RearStartedTick = 0; }
        }
    }
}
