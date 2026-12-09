using UnityEngine;

namespace ContractSlayers
{
    public static class BeastRules
    {
        public const int MinimumCharges = 3;
        public const int MaximumCharges = 5;
        public const int MinimumLeaps = 2;
        public const int MaximumLeaps = 4;
        public const int ThornLanes = 9;

        public static int LandingRingCount(BossPattern pattern) => pattern == BossPattern.PredatorStalk ? 4 : 3;
        public static int LandingSpokeCount(BossPattern pattern) => pattern == BossPattern.PredatorStalk ? 8 : 6;
        public static HeathHazardKind LandingRingKind(BossPattern pattern, int ring) =>
            pattern == BossPattern.Leap && ring > 0 ? HeathHazardKind.Roots : HeathHazardKind.Thorns;

        public static int BatchCount(float roll, int minimum, int maximum) =>
            Mathf.Clamp(minimum + (int)(roll * (maximum - minimum + 1)), minimum, maximum);

        public static int ArenaHazardCount(float roll) =>
            BatchCount(roll, HeathFangCombat.MinimumArenaHazards, HeathFangCombat.HazardCapacity);

        public static int RecurringRootCount(int phase, float roll) =>
            phase == 1 ? HeathFangCombat.OpeningRootCount : ArenaHazardCount(roll);

        // Predator Stalk uses step zero for circling and step one for the first leap.
        public static bool ShouldExhaustAfterLanding(int step, bool missed, bool cooldownReady) =>
            step >= MinimumLeaps && missed && cooldownReady;

        public static bool PackBiteWindowOpen(int tick, int? reservedUntil, int bossDecisionTicks) =>
            !reservedUntil.HasValue || tick >= reservedUntil.Value + bossDecisionTicks;

        public static bool FitsPressure(int budget, int pressure, BossThreat active, BossMoveTuning move)
        {
            // A pursuing pack can coexist with a mobility sequence. Its committed bite still reserves the warning.
            if (move.Group == BossCooldownGroup.Mobility) active &= ~BossThreat.Summon;
            return BossTacticsRules.FitsPressure(budget, pressure, active, move);
        }

        public static int ArenaHazardDelay(int index, float delta, bool phaseRoots = false) =>
            phaseRoots ? index * CombatRules.Ticks(HeathFangCombat.PhaseRootInterval, delta) :
                index / 16 * CombatRules.Ticks(.24f, delta);

        public static float LandingRingRadius(HeathFangCombat heath, BossPattern pattern, int ring)
        {
            if (ring == 0) return heath.LandingThornRadius;
            if (pattern == BossPattern.PredatorStalk) return heath.LandingThornRadius + ring * (heath.ThornSpacing + .85f);
            const float gap = .65f;
            return heath.LandingThornRadius + heath.Thorns.Range + heath.Roots.Range + gap +
                (ring - 1) * (2 * heath.Roots.Range + gap);
        }

        public static float LandingRingDelay(HeathFangCombat heath, int ring) =>
            heath.LandingThornDelay + ring * .06f;

        public static Vector3 ThornLanePoint(HeathFangCombat heath, Vector3 origin, Vector3 forward, int lane, int index) =>
            origin + forward * (1.8f + index * heath.ThornSpacing) +
            Vector3.Cross(Vector3.up, forward) * (lane * (2 * heath.Thorns.Range + .8f));

        public static float Recovery(BossCombatDefinition data, BossPattern pattern, int step, int strikeCount)
        {
            if (pattern is BossPattern.Thorns or BossPattern.QuillRain or BossPattern.TrappingRoots) return data.Heath.Cast.Timing.Recovery;
            if (step + 1 < strikeCount)
            {
                if (pattern == BossPattern.Charge) return data.ChargeLinkRecovery;
                if (data.ActionPattern(pattern, step) == BossPattern.Leap) return data.Heath.LeapLinkRecovery;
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
