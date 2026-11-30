using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(Collider))]
    public sealed class EncounterFocus : Combatant
    {
        [SerializeField, Min(1)] private float maxHealth = 95;
        [SerializeField] private Transform circle;
        [Networked] private float Scale { get; set; }
        [Networked] private float Radius { get; set; }
        [Networked] private TickTimer Lifetime { get; set; }
        public override CombatTeam Team => CombatTeam.Enemies;
        public override float MaxHealth => maxHealth * Scale;
        public bool Active => Health > 0 && !Lifetime.ExpiredOrNotRunning(Runner);
        public bool Broken => Health <= 0;
        internal float VisualRadius => Radius;

        public void Initialize(NetworkRunner runner, int participants, float duration, float radius)
        {
            Scale = Mathf.Lerp(1, CooperationRules.ParticipantScale(participants), .65f);
            Health = MaxHealth;
            Radius = radius;
            Lifetime = TickTimer.CreateFromSeconds(runner, duration);
        }

        public override void Render()
        {
            if (circle != null) circle.localScale = new Vector3(Radius, 1, Radius);
        }
    }
}
