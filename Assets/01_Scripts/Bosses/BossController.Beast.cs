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
        private readonly RaycastHit[] motionHits = new RaycastHit[32];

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
            bool challenge = Challenge.Pending || Runner.Tick.Raw < Challenge.ExpiresTick;
            if (!challenge && RearHunter != null && RearHunter.IsValid &&
                Runner.Tick.Raw - RearStartedTick >= CombatRules.Ticks(definition.RearThreatSeconds, Runner.DeltaTime))
            {
                Target = RearHunter;
                BeginSequence(BossPattern.Tail);
                return;
            }
            var offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            if (offset.magnitude > definition.DetectionRange) { Target = null; State = BossState.Idle; return; }
            var pattern = BeastRules.PatternAtRange(SequenceNumber, Phase, offset.magnitude, definition.PreferredDistance);
            float range = pattern == BossPattern.Charge ? definition.ChargeDistance : pattern == BossPattern.Leap ? definition.LeapDistance : definition.PreferredDistance;
            if (offset.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), definition.TurnSpeed * Runner.DeltaTime);
            if (BossRules.NeedsApproach(offset.magnitude, range))
            {
                State = BossState.Approach;
                transform.position = ClipBossDestination(transform.position + offset.normalized * Mathf.Min(definition.MoveSpeed * Runner.DeltaTime, offset.magnitude - range));
                return;
            }
            if (Vector3.Angle(transform.forward, offset) <= 8) BeginSequence(pattern);
        }

        private void PrepareBeastStrike()
        {
            // Retarget only before the second scrape; the replicated destination then stays committed.
            if (Pattern == BossPattern.Charge && Step == 1) SelectTarget();
            ashHitbox.BeginStrike();
            MotionOrigin = MotionDestination = transform.position;
            if (Pattern == BossPattern.Charge || Pattern == BossPattern.Leap)
            {
                Vector3 offset = LivingTarget() ? Vector3.ProjectOnPlane(Target.transform.position - MotionOrigin, Vector3.up) : transform.forward;
                Vector3 direction = offset.sqrMagnitude > 0.001f ? offset.normalized : transform.forward;
                transform.rotation = Quaternion.LookRotation(direction);
                Vector3 requested = Pattern == BossPattern.Charge ? MotionOrigin + direction * definition.ChargeDistance :
                    BeastRules.Destination(MotionOrigin, Target.transform.position, definition.LeapDistance);
                MotionDestination = ClipBossDestination(requested);
            }
            MotionRotation = transform.rotation;
            if (Pattern == BossPattern.Tail) RearHunter = null;
        }

        private Vector3 ClipBossDestination(Vector3 destination)
        {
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
                    distance = Mathf.Min(distance, Mathf.Max(0, motionHits[i].distance - 0.08f));
            return transform.position + offset.normalized * distance;
        }

        private void AdvanceBeastMotion()
        {
            if (Pattern != BossPattern.Charge && Pattern != BossPattern.Leap) return;
            float progress = BeastRules.MotionProgress(Pattern, Attack.Timing, ElapsedTicks, Runner.DeltaTime, definition.LeapFlightSeconds);
            transform.position = BeastRules.MotionPosition(Pattern, MotionOrigin, MotionDestination, progress, definition.LeapHeight);
        }

        private void ResolveBeastAttack()
        {
            if (Pattern == BossPattern.Charge)
            {
                ashHitbox.transform.SetPositionAndRotation(transform.position + transform.forward * 0.75f, transform.rotation);
                ashHitbox.ResolveBox(Attack, new Vector2(definition.ChargeWidth, 3));
            }
            else if (Pattern == BossPattern.Tail)
            {
                ashHitbox.transform.SetPositionAndRotation(transform.position, transform.rotation * Quaternion.Euler(0, 180, 0));
                ashHitbox.Resolve(Attack);
            }
            else hitbox.Resolve(Attack);
        }

        private void ClearBeastMotion(bool resetThreat = true)
        {
            if (IsBeast && Pattern == BossPattern.Leap && InSequence)
                transform.position = new Vector3(transform.position.x, MotionOrigin.y, transform.position.z);
            MotionOrigin = MotionDestination = transform.position;
            MotionRotation = transform.rotation;
            if (resetThreat) { RearHunter = null; RearStartedTick = 0; }
        }
    }
}
