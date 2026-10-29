using Fusion;

namespace ContractSlayers
{
    public sealed class TrainingDummy : Combatant
    {
        [UnityEngine.SerializeField] private CombatDefinition definition;
        [UnityEngine.SerializeField] private UnityEngine.Renderer body;
        private UnityEngine.MaterialPropertyBlock properties;
        public override CombatTeam Team => CombatTeam.Enemies;
        public override float MaxHealth => definition.DummyHealth;
        public override void Spawned() { if (HasStateAuthority) Restore(); }
        public void Restore() { if (HasStateAuthority) { Health = MaxHealth; ClearFeedback(); } }
        public override void Render()
        {
            properties ??= new UnityEngine.MaterialPropertyBlock();
            properties.SetColor("_BaseColor", Health <= 0 ? UnityEngine.Color.gray : HasFeedback ? UnityEngine.Color.white : new UnityEngine.Color(0.7f, 0.45f, 0.15f));
            body.SetPropertyBlock(properties);
        }
    }
}
