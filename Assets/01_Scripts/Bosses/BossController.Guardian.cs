using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        public bool IsGuardian => definition.Family == BossFamily.Guardian;
        public bool CoreExposed => IsGuardian && GuardianRules.CoreOpen(State, Pattern, Step, StrikeCount);
        public bool CoreVisuallyExposed => IsGuardian && GuardianRules.CoreOpen(VisualState, Pattern, Step, StrikeCount);

        private void PrepareGuardianStrike()
        {
            MotionOrigin = transform.position;
            MotionRotation = transform.rotation;
            MotionDestination = Pattern == BossPattern.DoubleSlam ? GuardianRules.SlamCenter(MotionOrigin, MotionRotation, definition.SlamOffset, Step) : MotionOrigin;
            ashHitbox.transform.SetPositionAndRotation(MotionDestination, MotionRotation);
            ashHitbox.BeginStrike();
        }

        private void ResolveGuardianAttack()
        {
            if (Pattern == BossPattern.Stomp)
            {
                ashHitbox.transform.SetPositionAndRotation(MotionOrigin, MotionRotation);
                ashHitbox.ResolveRing(Attack, GuardianRules.WaveRadius(definition, ElapsedTicks - 1, Runner.DeltaTime),
                    GuardianRules.WaveRadius(definition, ElapsedTicks, Runner.DeltaTime), definition.WaveThickness);
            }
            else if (Pattern == BossPattern.DoubleSlam)
            {
                ashHitbox.transform.SetPositionAndRotation(MotionDestination, MotionRotation);
                ashHitbox.Resolve(Attack);
            }
            else hitbox.Resolve(Attack);
        }
    }
}
