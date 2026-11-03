using UnityEngine;

namespace ContractSlayers
{
    public enum BossState { Idle, Approach, Preparation, Attacking, Recovery, Staggered, PhaseTransition, Dead }
    public enum BossPattern { Combo, Thrust, Overhead }

    [CreateAssetMenu(menuName = "Contract Slayers/Boss Combat Definition")]
    public sealed class BossCombatDefinition : ScriptableObject
    {
        public BossDefinition Boss;
        [Min(1)] public float DetectionRange = 24;
        [Min(0.1f)] public float MoveSpeed = 2.6f;
        [Min(1)] public float TurnSpeed = 180;
        [Min(0.5f)] public float PreferredDistance = 2.3f;
        [Min(0)] public float SequencePause = 0.75f;
        [Min(0.1f)] public float RecentDamageMemory = 8f;
        [Min(0)] public float RecentDamageWeight = 4f;
        [Min(0.1f)] public float TransitionDuration = 2.5f;
        [Min(0.1f)] public float PostureBreakDuration = 3;
        [Min(0)] public float HeavyPostureMultiplier = 1;
        [Min(0)] public float ParryPostureMultiplier = 1;
        [Min(1)] public float VulnerableDamageMultiplier = 1.25f;
        public AttackDefinition[] Combo =
        {
            Strike(18, 3.3f, 120, 0.7f, 0.18f, 0.35f),
            Strike(20, 3.3f, 120, 0.5f, 0.18f, 1.15f),
            Strike(24, 3.5f, 130, 1.05f, 0.2f, 1.5f)
        };
        public AttackDefinition Thrust = Strike(26, 4.2f, 30, 0.9f, 0.18f, 1.35f, true);
        public AttackDefinition Overhead = Strike(36, 4.5f, 38, 1.5f, 0.22f, 2.4f, false, true);
        [Min(0.1f)] public float AshWarning = 0.85f;
        [Min(0.1f)] public float AshDuration = 3;
        public Vector2 AshSize = new Vector2(1.5f, 6);
        public AttackDefinition AshDamage = new AttackDefinition
        { Damage = 18, StaminaCost = 0, PostureContribution = 0, Parryable = false, Unblockable = true, IsArea = true };

        public AttackDefinition Attack(BossPattern pattern, int step) => pattern == BossPattern.Combo ? Combo[step] :
            pattern == BossPattern.Thrust ? Thrust : Overhead;
        public static int StrikeCount(BossPattern pattern, int phase) => pattern == BossPattern.Combo ? (phase == 1 ? 2 : 3) : 1;
        private static AttackDefinition Strike(float damage, float range, float arc, float windup, float active,
            float recovery, bool parryable = false, bool unblockable = false) => new AttackDefinition
        {
            Damage = damage, Range = range, Arc = arc, StaminaCost = 0, BlockCost = 28,
            PostureContribution = 0, Parryable = parryable, Unblockable = unblockable,
            Timing = new ActionTiming { Windup = windup, Active = active, Recovery = recovery, AllowDodgeCancel = false }
        };
    }

    public static class BossRules
    {
        // Allow one centimeter at arrival instead of requesting movements smaller than float position precision.
        public static bool NeedsApproach(float distance, float stoppingDistance) => distance > stoppingDistance + 0.01f;
        // Lethal damage wins over phase change; phase change wins over a simultaneous posture break.
        public static bool ShouldTransition(float health, float maximum, int phase) => health > 0 && health <= maximum * 0.5f && phase == 1;
        public static float AddPosture(float current, float contribution, float maximum) =>
            HunterResourceRules.IsFinite(contribution) && contribution > 0 ? Mathf.Min(maximum, current + contribution) : current;
        public static bool InsideAsh(Vector3 point, Vector3 center, Quaternion rotation, Vector2 size)
        {
            var local = Quaternion.Inverse(rotation) * (point - center);
            return Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.z) <= size.y * 0.5f && Mathf.Abs(local.y) <= 2;
        }
    }
}
