using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public abstract class Combatant : NetworkBehaviour
    {
        [Networked] public float Health { get; protected set; }
        [Networked] public DamageOutcome LastOutcome { get; private set; }
        [Networked] private TickTimer FeedbackTimer { get; set; }
        public abstract CombatTeam Team { get; }
        public abstract float MaxHealth { get; }
        public virtual float OutgoingDamageMultiplier => 1f;
        public virtual float DamageMultiplierAgainst(Combatant target) => OutgoingDamageMultiplier;
        public Vector3 AimPoint => transform.position + Vector3.up;
        public bool HasFeedback => !FeedbackTimer.ExpiredOrNotRunning(Runner);

        public HitResolution ReceiveHit(MeleeHitbox source, AttackDefinition attack)
        {
            if (source == null || attack == null || !CombatRules.CanReceive(HasStateAuthority && source.HasStateAuthority,
                source.Runner == Runner, source.Team, Team, Health) || !HunterResourceRules.IsFinite(attack.Damage) ||
                !HunterResourceRules.IsFinite(attack.BlockCost) || attack.Damage < 0 || attack.BlockCost < 0)
                return new HitResolution(DamageOutcome.Rejected);
            float multiplier = source.GetComponentInParent<Combatant>()?.DamageMultiplierAgainst(this) ?? 1f;
            if (!HunterResourceRules.IsFinite(multiplier) || multiplier < 0) return new HitResolution(DamageOutcome.Rejected);
            var resolved = ResolveHit(source, attack);
            var result = new HitResolution(resolved.Outcome, Mathf.Min(Health, CombatRules.RoundApplied(resolved.Damage * multiplier)),
                resolved.StaminaCost, resolved.PostureContribution);
            Health = Mathf.Clamp(Health - result.Damage, 0, MaxHealth);
            LastOutcome = result.Outcome;
            FeedbackTimer = TickTimer.CreateFromSeconds(Runner, 0.65f);
            OnHitResolved(result, source);
            return result;
        }

        protected virtual HitResolution ResolveHit(MeleeHitbox source, AttackDefinition attack) =>
            new HitResolution(DamageOutcome.Hit, attack.Damage, postureContribution: attack.PostureContribution);
        protected virtual void OnHitResolved(HitResolution result, MeleeHitbox source) { }
        public virtual void OnAttackResolved(HitResolution result) { }
        protected void ClearFeedback() { LastOutcome = DamageOutcome.Rejected; FeedbackTimer = TickTimer.None; }
    }
}
