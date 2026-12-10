using Fusion;

namespace ContractSlayers
{
    public sealed class TrainingDummy : Combatant
    {
        [UnityEngine.SerializeField] private CombatDefinition definition;
        [UnityEngine.SerializeField] private UnityEngine.Renderer body;
        private UnityEngine.MaterialPropertyBlock properties;
        [Networked] public float LastDamage { get; private set; }
        [Networked] public float LastPosture { get; private set; }
        public override CombatTeam Team => CombatTeam.Enemies;
        public override float MaxHealth => definition.DummyHealth;
        public override void Spawned() { if (HasStateAuthority) Restore(); }
        public void Restore() { if (HasStateAuthority) { Health = MaxHealth; LastDamage = LastPosture = 0; ClearFeedback(); } }
        protected override HitResolution ResolveHit(MeleeHitbox source, AttackDefinition attack, bool weakPoint)
        {
            var hunter = source.GetComponentInParent<HunterController>();
            float posture = hunter != null ? hunter.SwordPosture(attack, false) : attack.PostureContribution;
            return new HitResolution(DamageOutcome.Hit, attack.Damage, postureContribution: CombatRules.RoundApplied(posture));
        }

        protected override void OnHitResolved(HitResolution result, MeleeHitbox source)
        {
            LastDamage = result.Damage;
            LastPosture = result.PostureContribution;
        }
        public override void Render()
        {
            properties ??= new UnityEngine.MaterialPropertyBlock();
            properties.SetColor("_BaseColor", Health <= 0 ? UnityEngine.Color.gray : HasFeedback ? UnityEngine.Color.white : new UnityEngine.Color(0.7f, 0.45f, 0.15f));
            body.SetPropertyBlock(properties);
        }
    }
}
