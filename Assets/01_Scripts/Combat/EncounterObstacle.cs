using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(Collider))]
    public sealed class EncounterObstacle : NetworkBehaviour
    {
        [SerializeField] private Collider solid;
        [SerializeField] private GameObject standing;
        [SerializeField] private GameObject debris;
        [Networked] private NetworkObject Owner { get; set; }
        [Networked] private TickTimer Lifetime { get; set; }
        [Networked] public NetworkBool Destroyed { get; private set; }
        public bool ProvidesCover => !Destroyed;
        internal int EndTick => Lifetime.TargetTick.GetValueOrDefault();
        internal Collider CoverCollider => solid;
        internal GameObject StandingVisual => standing;
        internal GameObject DebrisVisual => debris;
        internal static bool BlocksPath(Collider collider) =>
            collider.GetComponentInParent<Combatant>() == null ||
            collider.TryGetComponent<EncounterObstacle>(out var obstacle) && obstacle.solid == collider;

        public void Initialize(NetworkRunner runner, NetworkObject owner, float life)
        {
            Owner = owner;
            Lifetime = TickTimer.CreateFromSeconds(runner, life);
            Destroyed = false;
        }

        public override void Spawned() => ApplyState();
        public override void Render() => ApplyState();

        public override void FixedUpdateNetwork()
        {
            ApplyState();
            if (HasStateAuthority && (Owner == null || !Owner.IsValid || Lifetime.Expired(Runner))) Runner.Despawn(Object);
        }

        public void Break(float debrisLife)
        {
            if (!HasStateAuthority || Destroyed) return;
            Destroyed = true;
            Lifetime = TickTimer.CreateFromSeconds(Runner, debrisLife);
            ApplyState();
        }

        private void ApplyState()
        {
            bool intact = ProvidesCover;
            if (solid.enabled != intact) solid.enabled = intact;
            if (standing.activeSelf != intact) standing.SetActive(intact);
            if (debris.activeSelf == intact) debris.SetActive(!intact);
        }
    }
}
