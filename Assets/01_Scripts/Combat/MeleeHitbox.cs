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
        // shortcut: fixed buffers cover the trial; increase them beyond 64 overlap colliders, 32 sight hits or 16 targets per strike.
        private readonly Collider[] overlaps = new Collider[64];
        private readonly RaycastHit[] areaSightHits = new RaycastHit[32];
        public CombatTeam Team => team;
        public Vector3 Origin => transform.position + Vector3.up;
        internal bool HasContact => HitCount > 0;

        public void BeginStrike()
        {
            if (!HasStateAuthority) return;
            StrikeId++;
            HitCount = 0;
            LastOutcome = DamageOutcome.Rejected;
            LastPostureContribution = 0;
        }

        public void Resolve(AttackDefinition attack, float extraReach = 0)
        {
            ResolveTargets(attack, false, Vector2.zero, extraReach: extraReach);
        }

        public void ResolveBox(AttackDefinition attack, Vector2 size)
        {
            ResolveTargets(attack, true, size);
        }

        public void ResolveDisc(AttackDefinition attack, float radius, System.Action<HunterController> onHunterHit = null)
        {
            if (!HunterResourceRules.IsFinite(radius) || radius <= 0) return;
            ResolveTargets(attack, false, Vector2.zero, true, thickness: radius * 2, onHunterHit: onHunterHit);
        }

        public void ResolveRing(AttackDefinition attack, float previous, float current, float thickness, float arc = 360)
        {
            if (!HunterResourceRules.IsFinite(previous) || !HunterResourceRules.IsFinite(current) ||
                !HunterResourceRules.IsFinite(thickness) || previous < 0 || current < 0 || thickness <= 0) return;
            ResolveTargets(attack, false, Vector2.zero, true, previous, current, thickness, ringArc: arc);
        }

        public void ResolveCollapse(AttackDefinition attack) => ResolveTargets(attack, false, Vector2.zero, collapse: true);
        public void ResolveBeam(AttackDefinition attack, Vector3 origin, Vector2 size) =>
            ResolveTargets(attack, true, size, coverOrigin: origin);

        public bool AreaHasCover(PhysicsScene physics, Vector3 destination) => AreaHasCover(physics, Origin, destination);

        private bool AreaHasCover(PhysicsScene physics, Vector3 origin, Vector3 destination)
        {
            var sight = destination - origin;
            int count = physics.Raycast(origin, sight.normalized, areaSightHits, sight.magnitude, collisionMask, QueryTriggerInteraction.Ignore);
            if (count == areaSightHits.Length) return true;
            // Hunters and the boss cannot shield other hunters from a ground area.
            for (int i = 0; i < count; i++)
                if (EncounterObstacle.BlocksPath(areaSightHits[i].collider)) return true;
            return false;
        }

        private void ResolveTargets(AttackDefinition attack, bool box, Vector2 size, bool ring = false,
            float previous = 0, float current = 0, float thickness = 0, bool collapse = false, float extraReach = 0,
            System.Action<HunterController> onHunterHit = null, float ringArc = 360, Vector3? coverOrigin = null)
        {
            if (!HasStateAuthority || attack == null) return;
            var physics = Runner.GetPhysicsScene();
            int strike = StrikeId;
            float reach = attack.Range + extraReach;
            bool melee = !box && !ring && !collapse && !attack.IsArea;
            bool areaSight = ring || attack.IsArea || coverOrigin.HasValue;
            var triggers = melee && team == CombatTeam.Hunters ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
            int count = box ? physics.OverlapBox(Origin, new Vector3(size.x * 0.5f, 1.8f, size.y * 0.5f), overlaps,
                transform.rotation, collisionMask, QueryTriggerInteraction.Ignore) :
                physics.OverlapSphere(Origin, ring ? Mathf.Max(previous, current) + thickness * .5f + 2 : reach,
                    overlaps, collisionMask, triggers);
            for (int i = 0; i < count; i++)
            {
                var target = overlaps[i].GetComponentInParent<Combatant>();
                if (target == null || target.Object == null || !target.Object.IsValid || target.Runner != Runner || target.Team == team || target.Health <= 0) continue;
                var weakBox = melee ? target.ActiveWeakPoint : null;
                if (overlaps[i].isTrigger && overlaps[i] != weakBox) continue;
                bool alreadyHit = false;
                for (int j = 0; j < HitCount; j++) if (HitTargets[j] == target.Object.Id) alreadyHit = true;
                if (alreadyHit || HitCount >= HitTargets.Length) continue;
                Vector3 point = overlaps[i].ClosestPoint(Origin);
                bool weakPoint = false;
                if (weakBox != null && CombatWeakPoint.Touches(weakBox, Origin, transform.forward, attack.Arc, reach, out var weakContact) &&
                    !Occluded(physics, weakContact))
                {
                    point = weakContact;
                    weakPoint = true;
                }
                else
                {
                    if (overlaps[i].isTrigger) continue;
                    Vector3 sight = target.AimPoint - Origin;
                    Vector3 position = target.transform.position;
                    bool inside = collapse ? LaterBossRules.InCollapse(position, transform.position, transform.rotation, attack.Range) :
                        ring ? GuardianRules.InWave(position, transform.position, previous, current, thickness) &&
                            (ringArc >= 360 || CombatRules.InArc(transform.forward, position - transform.position, ringArc)) :
                        box ? BossRules.InsideAsh(position, transform.position, transform.rotation, size) :
                        (point - Origin).sqrMagnitude <= reach * reach && CombatRules.InArc(transform.forward, sight, attack.IsArea ? 360 : attack.Arc);
                    if (!inside) continue;
                    if (areaSight ? AreaHasCover(physics, coverOrigin ?? Origin, target.AimPoint) :
                        physics.Raycast(Origin, sight.normalized, out var obstacle, sight.magnitude, collisionMask, QueryTriggerInteraction.Ignore) &&
                        obstacle.collider.GetComponentInParent<Combatant>() != target) continue;
                }
                // Mark evades and parries too: staying inside one active swing cannot hit again later.
                HitTargets.Set(HitCount++, target.Object.Id);
                var owner = GetComponentInParent<Combatant>();
                var bossTarget = target as BossController;
                bool couldBreakPosture = bossTarget != null && bossTarget.State != BossState.Staggered;
                var result = target.ReceiveHit(this, attack, weakPoint);
                if (result.Outcome == DamageOutcome.Hit && target is HunterController affectedHunter) onHunterHit?.Invoke(affectedHunter);
                float postureBefore = owner is BossController sourceBoss ? sourceBoss.Posture : 0;
                if (result.Outcome == DamageOutcome.Parried && owner is BossController boss && boss.IsAdapted)
                    result = new HitResolution(result.Outcome, result.Damage, result.StaminaCost,
                        boss.Health <= 0 ? 0 : BossRules.EffectivePosture(boss.Posture, result.PostureContribution, boss.MaxPosture, boss.State));
                LastOutcome = result.Outcome;
                LastPostureContribution = result.PostureContribution;
                if (owner is HunterController hunter && result.Damage > 0)
                {
                    hunter.RecordImpact(point, couldBreakPosture && bossTarget.State == BossState.Staggered, target,
                        bossTarget != null && (bossTarget.IsMonolith || bossTarget.IsSovereign) && result.WeakPoint);
                    if (bossTarget != null) hunter.RecordChargeCounterattack(bossTarget);
                }
                bool parryCouldBreak = result.Outcome == DamageOutcome.Parried && owner is BossController parriedBoss &&
                    parriedBoss.State != BossState.Staggered;
                owner?.OnAttackResolved(result);
                if (owner is BossController attackingBoss && target is HunterController defendingHunter)
                {
                    if (attackingBoss.IsBeast && result.Outcome == DamageOutcome.Evaded && attack == attackingBoss.Attack)
                        attackingBoss.RecordBeastLandingEvade(defendingHunter.Object);
                    defendingHunter.RecordDefense(result.Outcome, attackingBoss, Mathf.Max(0, attackingBoss.Posture - postureBefore), attack);
                    if (parryCouldBreak && attackingBoss.State == BossState.Staggered)
                        defendingHunter.RecordImpact(attackingBoss.AimPoint, true, attackingBoss);
                }
                if (StrikeId != strike || owner is BossController rush && rush.AshRushParried &&
                    result.Outcome == DamageOutcome.Parried) return;
            }
        }

        private bool Occluded(PhysicsScene physics, Vector3 point)
        {
            Vector3 offset = point - Origin;
            return physics.Raycast(Origin, offset.normalized, Mathf.Max(0, offset.magnitude - .01f), collisionMask, QueryTriggerInteraction.Ignore);
        }
    }
}
