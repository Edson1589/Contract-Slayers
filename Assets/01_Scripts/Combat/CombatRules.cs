using UnityEngine;

namespace ContractSlayers
{
    public readonly struct HitResolution
    {
        public readonly DamageOutcome Outcome;
        public readonly float Damage;
        public readonly float StaminaCost;
        public readonly float PostureContribution;
        public readonly bool WeakPoint;
        public HitResolution(DamageOutcome outcome, float damage = 0, float staminaCost = 0, float postureContribution = 0, bool weakPoint = false)
        { Outcome = outcome; Damage = damage; StaminaCost = staminaCost; PostureContribution = postureContribution; WeakPoint = weakPoint; }
    }

    public readonly struct ActionTicks
    {
        public readonly int Windup, Active, Recovery;
        public int ImpactEnd => Windup + Active;
        public int Total => ImpactEnd + Recovery;

        public ActionTicks(ActionTiming timing, float delta, float speed = 1f, int extraRecovery = 0)
        {
            Windup = CombatRules.Ticks(timing.Windup / speed, delta);
            Active = CombatRules.Ticks(timing.Active / speed, delta);
            Recovery = CombatRules.Ticks(timing.Recovery / speed, delta) + extraRecovery;
        }

        public ActionWindow Window(int elapsed) => elapsed < Windup ? ActionWindow.Windup :
            elapsed < ImpactEnd ? ActionWindow.Active : ActionWindow.Recovery;
    }

    public static class CombatRules
    {
        public const float MaxMitigation = .40f;
        public static bool IsLight(HunterAction action) => action >= HunterAction.Light1 && action <= HunterAction.Light3;
        public static bool IsAttack(HunterAction action) => IsLight(action) || action == HunterAction.Heavy;
        public static float RoundApplied(float value) => Mathf.Floor(value + 0.5f);
        public static bool TryApplyFlask(ref float health, ref int charges, float maximum, float fraction)
        {
            if (charges <= 0 || !HunterResourceRules.IsFinite(health) || !HunterResourceRules.IsFinite(maximum) ||
                !HunterResourceRules.IsFinite(fraction) || health <= 0 || maximum <= 0 || fraction < 0 || fraction > 1) return false;
            charges--;
            health = Mathf.Min(maximum, health + RoundApplied(maximum * fraction));
            return true;
        }
        public static int RenderElapsedTicks(int startedTick, float renderTime, float delta) =>
            Mathf.Max(0, Mathf.FloorToInt(renderTime / delta + 0.00001f) - startedTick);
        public static int Ticks(float seconds, float delta) => Mathf.Max(0, Mathf.CeilToInt(seconds / delta - 0.00001f));
        public static int TotalTicks(ActionTiming timing, float delta) => new ActionTicks(timing, delta).Total;
        public static ActionWindow Window(ActionTiming timing, int elapsed, float delta) => new ActionTicks(timing, delta).Window(elapsed);

        public static float RecoveryProgress(ActionTiming timing, int elapsed, float delta) => Mathf.Clamp01(
            (float)(elapsed - Ticks(timing.Windup, delta) - Ticks(timing.Active, delta)) / Mathf.Max(1, Ticks(timing.Recovery, delta)));

        public static HunterAction BufferedAction(HunterAction queued, int expiresTick, HunterAction pressed, int tick)
        {
            if (tick > expiresTick) queued = HunterAction.Ready;
            return pressed == HunterAction.Ready || queued == HunterAction.Dodge ? queued : pressed;
        }

        public static HunterAction ComboFollowUp(HunterAction previous, HunterAction requested) =>
            requested != HunterAction.Light1 ? requested : previous switch
            {
                HunterAction.Light1 => HunterAction.Light2,
                HunterAction.Light2 => HunterAction.Light3,
                _ => HunterAction.Light1
            };

        public static bool RegeneratesStamina(HunterAction action) => !IsAttack(action) && action != HunterAction.Dodge;

        public static bool CanStartDodge(HunterAction action) => IsAttack(action) || action is HunterAction.Ready or HunterAction.Block;

        public static bool IsPerfectDodge(DamageOutcome outcome, bool rewarded, int elapsed, int perfectTicks) =>
            outcome == DamageOutcome.Evaded && !rewarded && elapsed >= 0 && elapsed < perfectTicks;

        public static bool CanRefundStrike(int strike, int refundedStrike, float damage) => strike != refundedStrike && damage > 0;

        public static int SwordSweepSteps(Vector3 sourceTravel, Vector3 targetTravel) =>
            Mathf.Clamp(Mathf.CeilToInt((sourceTravel.magnitude + targetTravel.magnitude) / .12f), 1, 16);

        public static bool InArc(Vector3 forward, Vector3 toSource, float arc)
        {
            if (arc >= 360f) return true;
            forward.y = toSource.y = 0;
            return toSource.sqrMagnitude > 0.0001f && Vector3.Dot(forward.normalized, toSource.normalized) >= Mathf.Cos(arc * 0.5f * Mathf.Deg2Rad);
        }

        public static bool CanReceive(bool authority, bool sameRunner, CombatTeam source, CombatTeam target, float health) =>
            authority && sameRunner && source != target && health > 0;

        public static HitResolution ResolveDefense(AttackDefinition attack, bool invulnerable, bool blocking, bool frontal,
            bool parryWindow, float stamina, float blockMultiplier, float parryPosture, float blockCostMultiplier = 1f, float mitigation = 0)
        {
            if (invulnerable) return new HitResolution(DamageOutcome.Evaded);
            float damage = attack.Damage * (1 - Mathf.Clamp(mitigation, 0, MaxMitigation));
            if (blocking && frontal && !attack.Unblockable)
            {
                if (parryWindow && attack.Parryable && !attack.IsArea)
                    return new HitResolution(DamageOutcome.Parried, postureContribution: parryPosture);
                float blockCost = attack.BlockCost * blockCostMultiplier;
                bool enough = stamina > blockCost;
                return new HitResolution(stamina <= blockCost ? DamageOutcome.GuardBroken : DamageOutcome.Blocked,
                    enough ? damage * blockMultiplier : damage, Mathf.Min(stamina, blockCost));
            }
            return new HitResolution(DamageOutcome.Hit, damage, postureContribution: attack.PostureContribution);
        }
    }
}
