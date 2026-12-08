using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public abstract class Combatant : NetworkBehaviour, IBeforeTick
    {
        protected const float FeedbackSeconds = .65f;
        [Networked] public float Health { get; protected set; }
        [Networked] public DamageOutcome LastOutcome { get; private set; }
        [Networked] private TickTimer FeedbackTimer { get; set; }
        public abstract CombatTeam Team { get; }
        public abstract float MaxHealth { get; }
        public virtual float OutgoingDamageMultiplier => 1f;
        public virtual float ResolveOutgoingDamage(AttackDefinition attack, float damage) => damage * OutgoingDamageMultiplier;
        public Vector3 AimPoint => transform.position + Vector3.up;
        public bool HasFeedback => !FeedbackTimer.ExpiredOrNotRunning(Runner);
        public int FeedbackTick => FeedbackTimer.TargetTick ?? 0;
        internal virtual BoxCollider ActiveWeakPoint => null;
        private Vector3 tickStartPosition;
        private int positionTick = int.MinValue;

        void IBeforeTick.BeforeTick()
        {
            if (!HasStateAuthority || Team != CombatTeam.Enemies) return;
            tickStartPosition = transform.position;
            positionTick = Runner.Tick.Raw;
        }

        internal Vector3 TravelThisTick(float maximum)
        {
            if (positionTick != Runner.Tick.Raw) return Vector3.zero;
            var travel = transform.position - tickStartPosition;
            // Teleports do not sweep a hurtbox through the arena.
            return travel.sqrMagnitude <= maximum * maximum ? travel : Vector3.zero;
        }

        public HitResolution ReceiveHit(MeleeHitbox source, AttackDefinition attack, bool weakPoint = false)
        {
            if (source == null || attack == null || !CombatRules.CanReceive(HasStateAuthority && source.HasStateAuthority,
                source.Runner == Runner, source.Team, Team, Health) || !HunterResourceRules.IsFinite(attack.Damage) ||
                !HunterResourceRules.IsFinite(attack.BlockCost) || attack.Damage < 0 || attack.BlockCost < 0)
                return new HitResolution(DamageOutcome.Rejected);
            var resolved = ResolveHit(source, attack, weakPoint);
            float damage = DamageFrom(source, attack, resolved.Damage);
            if (!HunterResourceRules.IsFinite(damage) || damage < 0) return new HitResolution(DamageOutcome.Rejected);
            var result = new HitResolution(resolved.Outcome, Mathf.Min(Health, damage),
                resolved.StaminaCost, resolved.PostureContribution, resolved.WeakPoint);
            Health = Mathf.Clamp(Health - result.Damage, 0, MaxHealth);
            LastOutcome = result.Outcome;
            FeedbackTimer = TickTimer.CreateFromSeconds(Runner, FeedbackSeconds);
            OnHitResolved(result, source);
            return result;
        }

        protected static float DamageFrom(MeleeHitbox source, AttackDefinition attack, float damage) =>
            CombatRules.RoundApplied(source.GetComponentInParent<Combatant>()?.ResolveOutgoingDamage(attack, damage) ?? damage);

        protected virtual HitResolution ResolveHit(MeleeHitbox source, AttackDefinition attack, bool weakPoint) =>
            new HitResolution(DamageOutcome.Hit, attack.Damage, postureContribution: attack.PostureContribution);
        protected virtual void OnHitResolved(HitResolution result, MeleeHitbox source) { }
        public virtual void OnAttackResolved(HitResolution result) { }
        protected void ClearFeedback() { LastOutcome = DamageOutcome.Rejected; FeedbackTimer = TickTimer.None; }
    }
}
