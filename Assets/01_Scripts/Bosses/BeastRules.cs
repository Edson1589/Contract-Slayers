using UnityEngine;

namespace ContractSlayers
{
    public static class BeastRules
    {
        public static BossPattern Pattern(int sequence, int phase, int difficulty)
        {
            if (phase == 2 && sequence % 3 == 2) return BossPattern.Leap;
            return sequence % 2 == 0 ? BossPattern.Charge : BossPattern.Bite;
        }
        public static BossPattern PatternAtRange(int sequence, int phase, float distance, float biteRange) =>
            phase == 2 && sequence % 3 == 2 ? BossPattern.Leap : distance <= biteRange ? BossPattern.Bite : BossPattern.Charge;
        public static float Recovery(BossCombatDefinition data, BossPattern pattern, int step, int phase) =>
            pattern == BossPattern.Bite && step == 0 ? 0 :
            pattern == BossPattern.Charge ? (phase == 2 && step == 0 ? data.ChargeLinkRecovery : phase == 2 ? 1.55f : 1.30f) :
            data.Attack(pattern, step).Timing.Recovery;
        public static bool InRear(Vector3 position, Vector3 forward, Vector3 hunter, float range)
        {
            Vector3 offset = Vector3.ProjectOnPlane(hunter - position, Vector3.up);
            return offset.sqrMagnitude > 0.01f && offset.sqrMagnitude <= range * range && Vector3.Dot(forward, offset.normalized) < -0.45f;
        }
        public static Vector3 Destination(Vector3 origin, Vector3 target, float distance)
        {
            Vector3 offset = Vector3.ProjectOnPlane(target - origin, Vector3.up);
            return origin + Vector3.ClampMagnitude(offset, distance);
        }
        public static float MotionProgress(BossPattern pattern, ActionTiming timing, int elapsed, float delta, float flight)
        {
            int start = CombatRules.Ticks(pattern == BossPattern.Charge ? timing.Windup : Mathf.Max(0, timing.Windup - flight), delta);
            int end = CombatRules.Ticks(timing.Windup, delta) + (pattern == BossPattern.Charge ? CombatRules.Ticks(timing.Active, delta) : 0);
            return Mathf.Clamp01((float)(elapsed - start) / Mathf.Max(1, end - start));
        }
        public static int TotalTicks(ActionTiming timing, float recovery, float delta) =>
            CombatRules.Ticks(timing.Windup, delta) + CombatRules.Ticks(timing.Active, delta) + CombatRules.Ticks(recovery, delta);
        public static Vector3 MotionPosition(BossPattern pattern, Vector3 origin, Vector3 destination, float progress, float height) =>
            Vector3.Lerp(origin, destination, progress) + Vector3.up *
            (pattern == BossPattern.Leap && progress > 0 && progress < 1 ? Mathf.Sin(progress * Mathf.PI) * height : 0);
    }
}
