using UnityEngine;

namespace ContractSlayers
{
    public static class BeastRules
    {
        public const int LandingRings = 4;
        public const int LandingThornsPerRing = 6;

        public static int LandingRingCount(BossPattern pattern) => pattern == BossPattern.PredatorStalk ? LandingRings : 1;

        public static int ArenaHazardCount(float roll) => Mathf.Clamp(
            HeathFangCombat.MinimumArenaHazards + (int)(roll * (HeathFangCombat.HazardCapacity - HeathFangCombat.MinimumArenaHazards + 1)),
            HeathFangCombat.MinimumArenaHazards, HeathFangCombat.HazardCapacity);

        public static int ArenaHazardDelay(int index, float delta, bool phaseRoots = false) =>
            phaseRoots ? index * CombatRules.Ticks(HeathFangCombat.PhaseRootInterval, delta) :
                index / 13 * CombatRules.Ticks(.24f, delta);

        public static float LandingRingRadius(HeathFangCombat heath, int ring) =>
            heath.LandingThornRadius + ring * (heath.ThornSpacing + .85f);

        public static float LandingRingDelay(HeathFangCombat heath, int ring) =>
            heath.LandingThornDelay + ring * .06f;

        public static float Recovery(BossCombatDefinition data, BossPattern pattern, int step, int strikeCount)
        {
            if (pattern is BossPattern.Thorns or BossPattern.QuillRain or BossPattern.TrappingRoots) return data.Heath.Cast.Timing.Recovery;
            if (step + 1 < strikeCount)
            {
                if (pattern == BossPattern.Charge) return data.ChargeLinkRecovery;
                if (pattern == BossPattern.Leap) return data.Heath.LeapLinkRecovery;
                if (pattern == BossPattern.Bite && step == 1) return data.Heath.BiteLinkRecovery;
            }
            return data.Attack(pattern, step).Timing.Recovery;
        }

        public static bool CanCrash(float distance, float minimum, bool cooldownReady) => cooldownReady && distance >= minimum;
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
