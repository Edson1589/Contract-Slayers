using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        public bool IsGuardian => definition.Family == BossFamily.Guardian;
        public bool CoreExposed => IsMonolith ? State == BossState.Recovery && !CoreExposure.ExpiredOrNotRunning(Runner) :
            IsSovereign ? State == BossState.Recovery && !CoreExposure.ExpiredOrNotRunning(Runner) :
            IsGuardian && LaterBossRules.CoreOpen(State, Pattern, Step, StrikeCount);
        public bool CoreVisuallyExposed => IsSovereign ? MonolithCoreVisuallyExposed :
            IsGuardian && LaterBossRules.CoreOpen(VisualState, Pattern, Step, StrikeCount);

        private void PrepareGuardianStrike()
        {
            if (IsMonolith && Step > 0 && Pattern is (BossPattern.Punch or BossPattern.Sweep or BossPattern.MonolithThrow))
            {
                var direction = FlatDirection(transform.position, Target.transform.position);
                if (direction != Vector3.zero)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 22);
            }
            MotionOrigin = transform.position;
            MotionRotation = transform.rotation;
            if (IsSovereign && ActionPattern == BossPattern.DoubleSlam && LivingTarget())
            {
                // Bias the two sectors toward the committed hunter while keeping the fracture line beyond the corridor.
                float lead = Mathf.Clamp(Vector3.Distance(MotionOrigin, Target.transform.position) - 3.2f, 0, 1.1f);
                if (lead > .05f && TryArenaGround(MotionOrigin + transform.forward * lead, out var center))
                    MotionOrigin = center;
            }
            MotionDestination = ActionPattern == BossPattern.DoubleSlam && !IsSovereign ? GuardianRules.SlamCenter(MotionOrigin, MotionRotation, definition.SlamOffset, Step) : MotionOrigin;
            ashHitbox.transform.SetPositionAndRotation(MotionDestination, MotionRotation);
            ashHitbox.BeginStrike();
            if (IsMonolith) PrepareMonolithStrike();
        }

        private void ResolveGuardianAttack()
        {
            if (IsMonolith && ResolveMonolithAttack()) return;
            if (ActionPattern == BossPattern.Stomp)
            {
                ashHitbox.transform.SetPositionAndRotation(MotionOrigin, MotionRotation);
                ashHitbox.ResolveRing(Attack, GuardianRules.WaveRadius(definition, ElapsedTicks - 1, Runner.DeltaTime, Step, AttackTiming),
                    GuardianRules.WaveRadius(definition, ElapsedTicks, Runner.DeltaTime, Step, AttackTiming), definition.WaveThickness,
                    IsMonolith ? MonolithWaveArc : IsSovereign ? SovereignPulseArc(Pattern, Step) : 360);
            }
            else if (ActionPattern == BossPattern.DoubleSlam)
            {
                ashHitbox.transform.SetPositionAndRotation(MotionDestination, MotionRotation);
                if (!IsSovereign) ashHitbox.Resolve(Attack);
                else if (ElapsedTicks == CombatRules.Ticks(AttackTiming.Windup, Runner.DeltaTime)) ashHitbox.ResolveCollapse(Attack);
            }
            else hitbox.Resolve(Attack);
        }
    }
}
