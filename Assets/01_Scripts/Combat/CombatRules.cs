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

    public static class CombatRules
    {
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
        public static int TotalTicks(ActionTiming timing, float delta) => Ticks(timing.Windup, delta) + Ticks(timing.Active, delta) + Ticks(timing.Recovery, delta);
        public static ActionWindow Window(ActionTiming timing, int elapsed, float delta) => elapsed < Ticks(timing.Windup, delta) ?
            ActionWindow.Windup : elapsed < Ticks(timing.Windup, delta) + Ticks(timing.Active, delta) ? ActionWindow.Active : ActionWindow.Recovery;

        public static float RecoveryProgress(ActionTiming timing, int elapsed, float delta) => Mathf.Clamp01(
            (float)(elapsed - Ticks(timing.Windup, delta) - Ticks(timing.Active, delta)) / Mathf.Max(1, Ticks(timing.Recovery, delta)));

        public static bool CanChain(HunterAction action, ActionTiming timing, int elapsed, float delta, float from, float to) =>
            action >= HunterAction.Light1 && action < HunterAction.Light3 && Window(timing, elapsed, delta) == ActionWindow.Recovery &&
            RecoveryProgress(timing, elapsed, delta) >= from && RecoveryProgress(timing, elapsed, delta) <= to;

        public static HunterAction ComboFollowUp(HunterAction action, HunterAction queued, bool lightPressed, bool heavyPressed)
        {
            if (action == HunterAction.Light1) return lightPressed && !heavyPressed ? HunterAction.Light2 : queued;
            if (action != HunterAction.Light2) return queued;
            if (heavyPressed) return HunterAction.Heavy;
            return lightPressed ? HunterAction.Light3 : queued;
        }

        private static int DodgeCancelTick(ActionTiming timing, float delta) => Ticks(timing.Windup, delta) +
            Ticks(timing.Active, delta) + Mathf.CeilToInt(Ticks(timing.Recovery, delta) * timing.DodgeCancelFrom);

        public static bool CanDodgeCancel(HunterAction action, ActionTiming timing, int elapsed, float delta) =>
            IsAttack(action) && timing.AllowDodgeCancel && elapsed >= DodgeCancelTick(timing, delta);

        public static bool CanBufferDodge(HunterAction action, ActionTiming timing, int elapsed, float delta, float bufferSeconds)
        {
            if (!IsAttack(action) || !timing.AllowDodgeCancel) return false;
            int remaining = DodgeCancelTick(timing, delta) - elapsed;
            return remaining > 0 && remaining <= Mathf.FloorToInt(bufferSeconds / delta + 0.00001f);
        }

        public static bool TryStepDestination(PhysicsScene physics, Vector3 origin, Vector3 requested, float radius,
            float height, float clearance, LayerMask layers, Collider[] overlaps, RaycastHit[] hits, Collider self, bool returning, out Vector3 destination)
        {
            destination = origin;
            Vector3 offset = requested - origin;
            float distance = offset.magnitude;
            if (distance < .001f) return returning;

            // Lift the sweep off resting ground while keeping the controller's full radius.
            Vector3 bottom = Vector3.up * (radius + clearance);
            Vector3 top = Vector3.up * (height - radius + clearance);
            if (Occupied(origin))
                return false;

            Vector3 direction = offset / distance;
            int count = physics.CapsuleCast(origin + bottom, origin + top, radius, direction, hits,
                distance, layers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
                if (hits[i].collider != self) nearest = Mathf.Min(nearest, hits[i].distance);
            if (nearest <= distance)
            {
                if (returning || nearest <= clearance + .05f) return false;
                requested = origin + direction * (nearest - clearance);
            }

            // Casts can miss colliders overlapping the starting position.
            if (Occupied(requested))
                return false;
            destination = requested;
            return true;

            bool Occupied(Vector3 position)
            {
                int found = physics.OverlapCapsule(position + bottom, position + top, radius, overlaps, layers, QueryTriggerInteraction.Ignore);
                if (found == overlaps.Length) return true;
                for (int i = 0; i < found; i++)
                    if (overlaps[i] != self) return true;
                return false;
            }
        }

        public static bool InArc(Vector3 forward, Vector3 toSource, float arc)
        {
            if (arc >= 360f) return true;
            forward.y = toSource.y = 0;
            return toSource.sqrMagnitude > 0.0001f && Vector3.Dot(forward.normalized, toSource.normalized) >= Mathf.Cos(arc * 0.5f * Mathf.Deg2Rad);
        }

        public static bool CanReceive(bool authority, bool sameRunner, CombatTeam source, CombatTeam target, float health) =>
            authority && sameRunner && source != target && health > 0;

        public static HitResolution ResolveDefense(AttackDefinition attack, bool invulnerable, bool blocking, bool frontal,
            bool parryWindow, float stamina, float blockMultiplier, float parryPosture, float blockCostMultiplier = 1f, float mitigation = 0, bool bastion = false)
        {
            if (invulnerable) return new HitResolution(DamageOutcome.Evaded);
            float damage = attack.Damage * (1 - Mathf.Clamp(mitigation, 0, .12f));
            if (blocking && frontal && !attack.Unblockable)
            {
                if (parryWindow && attack.Parryable && !attack.IsArea)
                    return new HitResolution(DamageOutcome.Parried, postureContribution: parryPosture);
                if (bastion) return new HitResolution(DamageOutcome.Absorbed);
                float blockCost = attack.BlockCost * blockCostMultiplier;
                bool enough = stamina > blockCost;
                return new HitResolution(stamina <= blockCost ? DamageOutcome.GuardBroken : DamageOutcome.Blocked,
                    enough ? damage * blockMultiplier : damage, Mathf.Min(stamina, blockCost));
            }
            return bastion ? new HitResolution(DamageOutcome.Absorbed) :
                new HitResolution(DamageOutcome.Hit, damage, postureContribution: attack.PostureContribution);
        }
    }
}
