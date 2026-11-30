using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        public bool IsGuardian => definition.Family == BossFamily.Guardian;
        public bool CoreExposed => IsMonolith ? State == BossState.Recovery && !CoreExposure.ExpiredOrNotRunning(Runner) :
            IsGuardian && LaterBossRules.CoreOpen(State, Pattern, Step, StrikeCount);
        public bool CoreVisuallyExposed => IsGuardian && LaterBossRules.CoreOpen(VisualState, Pattern, Step, StrikeCount);

        private void PrepareGuardianStrike()
        {
            MotionOrigin = transform.position;
            MotionRotation = transform.rotation;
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
                ashHitbox.ResolveRing(Attack, GuardianRules.WaveRadius(definition, ElapsedTicks - 1, Runner.DeltaTime, Step),
                    GuardianRules.WaveRadius(definition, ElapsedTicks, Runner.DeltaTime, Step), definition.WaveThickness,
                    IsMonolith ? MonolithWaveArc : 360);
            }
            else if (ActionPattern == BossPattern.DoubleSlam)
            {
                ashHitbox.transform.SetPositionAndRotation(MotionDestination, MotionRotation);
                if (!IsSovereign) ashHitbox.Resolve(Attack);
                else if (ElapsedTicks == CombatRules.Ticks(Attack.Timing.Windup, Runner.DeltaTime)) ashHitbox.ResolveCollapse(Attack);
            }
            else hitbox.Resolve(Attack);
        }
    }
}
