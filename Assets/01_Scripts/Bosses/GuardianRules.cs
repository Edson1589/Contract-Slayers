using UnityEngine;

namespace ContractSlayers
{
    public static class GuardianRules
    {
        public static BossPattern Pattern(int sequence, int phase, int difficulty)
        {
            if (phase == 2 && sequence % 4 == 3) return BossPattern.DoubleSlam;
            return ((sequence + (difficulty == 1 ? 2 : 0)) % 3) switch
            { 0 => BossPattern.Punch, 1 => BossPattern.Sweep, _ => BossPattern.Stomp };
        }

        public static float WaveRadius(BossCombatDefinition data, int elapsed, float delta)
        {
            int start = CombatRules.Ticks(data.Stomp.Timing.Windup, delta);
            int duration = CombatRules.Ticks(data.Stomp.Timing.Active, delta);
            // The first active tick sweeps the first segment; the last reaches the authored outer radius.
            return Mathf.Lerp(data.WaveStartRadius, data.Stomp.Range, Mathf.Clamp01((float)(elapsed - start + 1) / Mathf.Max(1, duration)));
        }

        public static bool InWave(Vector3 point, Vector3 center, float previous, float current, float thickness)
        {
            var offset = point - center;
            float radius = new Vector2(offset.x, offset.z).magnitude;
            return Mathf.Abs(offset.y) <= 2 && radius >= Mathf.Max(0, Mathf.Min(previous, current) - thickness * .5f) &&
                radius <= Mathf.Max(previous, current) + thickness * .5f;
        }

        public static Vector3 SlamCenter(Vector3 origin, Quaternion rotation, Vector2 offset, int step) =>
            origin + rotation * new Vector3((step == 0 ? -1 : 1) * offset.x, 0, offset.y);

        public static bool CoreOpen(BossState state, BossPattern pattern, int step, int count) =>
            state == BossState.Recovery && pattern == BossPattern.DoubleSlam && step == count - 1;

        public static bool AtCore(Vector3 source, Vector3 origin, Vector3 forward, float arc, float reach) =>
            Vector3.ProjectOnPlane(source - origin, Vector3.up).sqrMagnitude <= reach * reach && CombatRules.InArc(forward, source - origin, arc);
    }
}
