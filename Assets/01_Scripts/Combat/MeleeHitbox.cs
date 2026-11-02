using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed class MeleeHitbox : NetworkBehaviour
    {
        [SerializeField] private CombatTeam team;
        [SerializeField] private LayerMask collisionMask = 5;
        [Networked] public int StrikeId { get; private set; }
        [Networked] private int HitCount { get; set; }
        [Networked, Capacity(16)] private NetworkArray<NetworkId> HitTargets => default;
        [Networked] public DamageOutcome LastOutcome { get; private set; }
        [Networked] public float LastPostureContribution { get; private set; }
        // shortcut: fixed buffers cover the trial, increase them for encounters exceeding 64 colliders or 16 targets per strike.
        private readonly Collider[] overlaps = new Collider[64];
        public CombatTeam Team => team;
        public Vector3 Origin => transform.position + Vector3.up;

        public void BeginStrike()
        {
            if (!HasStateAuthority) return;
            StrikeId++;
            HitCount = 0;
            LastOutcome = DamageOutcome.Rejected;
            LastPostureContribution = 0;
        }

        public void Resolve(AttackDefinition attack)
        {
            ResolveTargets(attack, false, Vector2.zero);
        }

        public void ResolveBox(AttackDefinition attack, Vector2 size)
        {
            ResolveTargets(attack, true, size);
        }

        private void ResolveTargets(AttackDefinition attack, bool box, Vector2 size)
        {
            if (!HasStateAuthority || attack == null) return;
            var physics = Runner.GetPhysicsScene();
            int strike = StrikeId;
            int count = box ? physics.OverlapBox(Origin, new Vector3(size.x * 0.5f, 1.8f, size.y * 0.5f), overlaps,
                transform.rotation, collisionMask, QueryTriggerInteraction.Ignore) :
                physics.OverlapSphere(Origin, attack.Range, overlaps, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var target = overlaps[i].GetComponentInParent<Combatant>();
                if (target == null || !target.Object.IsValid || target.Runner != Runner || target.Team == team || target.Health <= 0) continue;
                bool alreadyHit = false;
                for (int j = 0; j < HitCount; j++) if (HitTargets[j] == target.Object.Id) alreadyHit = true;
                if (alreadyHit || HitCount >= HitTargets.Length) continue;
                Vector3 point = overlaps[i].ClosestPoint(Origin);
                if (box ? !BossRules.InsideAsh(target.transform.position, transform.position, transform.rotation, size) :
                    (point - Origin).sqrMagnitude > attack.Range * attack.Range ||
                    !CombatRules.InArc(transform.forward, target.AimPoint - Origin, attack.IsArea ? 360 : attack.Arc)) continue;
                Vector3 sight = target.AimPoint - Origin;
                if (physics.Raycast(Origin, sight.normalized, out var obstacle, sight.magnitude, collisionMask, QueryTriggerInteraction.Ignore) &&
                    obstacle.collider.GetComponentInParent<Combatant>() != target) continue;
                // Mark evades and parries too: staying inside one active swing cannot hit again later.
                HitTargets.Set(HitCount++, target.Object.Id);
                var result = target.ReceiveHit(this, attack);
                LastOutcome = result.Outcome;
                LastPostureContribution = result.PostureContribution;
                GetComponentInParent<Combatant>()?.OnAttackResolved(result);
                if (StrikeId != strike) return;
            }
        }
    }
}
