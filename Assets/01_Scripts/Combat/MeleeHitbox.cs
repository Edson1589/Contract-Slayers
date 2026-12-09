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
        // shortcut: sweep translation up to 42 m/s, extend the motion sample for faster continuous enemies.
        private const float SwordTargetSpeedLimit = 42f;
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

        public void Resolve(AttackDefinition attack, float extraReach = 0, bool terrainCoverOnly = false)
        {
            ResolveTargets(attack, false, Vector2.zero, extraReach: extraReach, coverOrigin: terrainCoverOnly ? Origin : null);
        }

        internal void ResolveSword(AttackDefinition attack, Vector3 from, Vector3 to, Vector3 forward, float extraReach)
        {
            if (!HasStateAuthority) return;
            Physics.SyncTransforms();
            ResolveTargets(attack, false, Vector2.zero, extraReach: extraReach, swordFrom: from, swordTo: to, swordForward: forward);
        }

        internal Vector3 AssistDirection(Vector3 origin, Vector3 forward, float reach, float angle)
        {
            var physics = Runner.GetPhysicsScene();
            int count = physics.OverlapSphere(origin, reach, overlaps, collisionMask, QueryTriggerInteraction.Ignore);
            Vector3 bestDirection = forward;
            float bestDistance = reach * reach;
            for (int i = 0; i < count; i++)
            {
                var target = Opponent(overlaps[i]);
                if (target == null) continue;
                Vector3 sight = target.AimPoint - origin;
                float distance = (overlaps[i].ClosestPoint(origin) - origin).sqrMagnitude;
                if (distance >= bestDistance || !CombatRules.InArc(forward, sight, angle * 2) || BlockedSight(physics, origin, sight, target))
                    continue;
                bestDistance = distance;
                bestDirection = Vector3.ProjectOnPlane(sight, Vector3.up).normalized;
            }
            return bestDirection;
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
            // Only solid encounter geometry provides cover for ground areas and pack bites.
            for (int i = 0; i < count; i++)
                if (EncounterObstacle.BlocksPath(areaSightHits[i].collider)) return true;
            return false;
        }

        private void ResolveTargets(AttackDefinition attack, bool box, Vector2 size, bool ring = false,
            float previous = 0, float current = 0, float thickness = 0, bool collapse = false, float extraReach = 0,
            System.Action<HunterController> onHunterHit = null, float ringArc = 360, Vector3? coverOrigin = null,
            Vector3? swordFrom = null, Vector3 swordTo = default, Vector3 swordForward = default)
        {
            if (!HasStateAuthority || attack == null) return;
            var physics = Runner.GetPhysicsScene();
            int strike = StrikeId;
            var owner = GetComponentInParent<Combatant>();
            var hunter = owner as HunterController;
            HunterAction swing = swordFrom.HasValue && hunter != null ? hunter.Action : HunterAction.Ready;
            int swingTick = swordFrom.HasValue && hunter != null ? hunter.VisualActionStamp : -1;
            float reach = attack.Range + extraReach;
            float targetTravelLimit = SwordTargetSpeedLimit * Runner.DeltaTime;
            bool melee = !box && !ring && !collapse && !attack.IsArea;
            bool areaSight = ring || attack.IsArea || coverOrigin.HasValue;
            var triggers = melee && team == CombatTeam.Hunters ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
            int count = swordFrom is Vector3 swordStart
                ? physics.OverlapCapsule(swordStart, swordTo, reach + targetTravelLimit, overlaps, collisionMask, triggers)
                : box ? physics.OverlapBox(Origin, new Vector3(size.x * 0.5f, 1.8f, size.y * 0.5f), overlaps,
                transform.rotation, collisionMask, QueryTriggerInteraction.Ignore) :
                physics.OverlapSphere(Origin, ring ? Mathf.Max(previous, current) + thickness * .5f + 2 : reach,
                    overlaps, collisionMask, triggers);
            for (int i = 0; i < count; i++)
            {
                var target = Opponent(overlaps[i]);
                if (target == null) continue;
                var weakBox = melee ? target.ActiveWeakPoint : null;
                if (overlaps[i].isTrigger && overlaps[i] != weakBox) continue;
                bool alreadyHit = false;
                for (int j = 0; j < HitCount; j++) if (HitTargets[j] == target.Object.Id) alreadyHit = true;
                if (alreadyHit || HitCount >= HitTargets.Length) continue;
                Vector3 point = default;
                bool weakPoint;
                if (swordFrom is Vector3 start)
                {
                    if (!TrySwordSweep(physics, target, overlaps[i], weakBox, attack.Arc, reach, start, swordTo, swordForward,
                        targetTravelLimit, out point, out weakPoint)) continue;
                }
                else
                {
                    weakPoint = weakBox != null &&
                        TryWeakPoint(physics, weakBox, Origin, transform.forward, attack.Arc, reach, Vector3.zero, out point);
                    if (!weakPoint)
                    {
                        if (overlaps[i].isTrigger) continue;
                        point = overlaps[i].ClosestPoint(Origin);
                        Vector3 sight = target.AimPoint - Origin;
                        Vector3 position = target.transform.position;
                        bool inside = collapse ? LaterBossRules.InCollapse(position, transform.position, transform.rotation, attack.Range) :
                            ring ? GuardianRules.InWave(position, transform.position, previous, current, thickness) &&
                                (ringArc >= 360 || CombatRules.InArc(transform.forward, position - transform.position, ringArc)) :
                            box ? BossRules.InsideAsh(position, transform.position, transform.rotation, size) :
                            (point - Origin).sqrMagnitude <= reach * reach && CombatRules.InArc(transform.forward, sight, attack.IsArea ? 360 : attack.Arc);
                        if (!inside || (areaSight ? AreaHasCover(physics, coverOrigin ?? Origin, target.AimPoint) :
                            BlockedSight(physics, Origin, sight, target))) continue;
                    }
                }
                // Mark evades and parries too: staying inside one active swing cannot hit again later.
                HitTargets.Set(HitCount++, target.Object.Id);
                var bossTarget = target as BossController;
                bool couldBreakPosture = bossTarget != null && bossTarget.State != BossState.Staggered;
                var result = target.ReceiveHit(this, attack, weakPoint);
                if (target is HunterController affectedHunter)
                {
                    if (result.Outcome == DamageOutcome.Hit) onHunterHit?.Invoke(affectedHunter);
                    else if (attack.Damage > 0 && result.Outcome == DamageOutcome.Evaded) affectedHunter.ConfirmPerfectDodge(result.Outcome);
                }
                float postureBefore = owner is BossController sourceBoss ? sourceBoss.Posture : 0;
                if (result.Outcome == DamageOutcome.Parried && owner is BossController boss && boss.IsAdapted)
                    result = new HitResolution(result.Outcome, result.Damage, result.StaminaCost,
                        boss.Health <= 0 ? 0 : BossRules.EffectivePosture(boss.Posture, result.PostureContribution, boss.MaxPosture, boss.State));
                LastOutcome = result.Outcome;
                LastPostureContribution = result.PostureContribution;
                if (hunter != null && result.Damage > 0)
                {
                    hunter.RecordImpact(point, couldBreakPosture && bossTarget.State == BossState.Staggered, target,
                        bossTarget != null && (bossTarget.IsMonolith || bossTarget.IsSovereign) && result.WeakPoint, swing, swingTick);
                    if (bossTarget != null) hunter.RecordChargeCounterattack(bossTarget);
                    if (swordFrom.HasValue) hunter.ConfirmSwordHit(attack, strike, result.Damage);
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

        private Combatant Opponent(Collider collider)
        {
            if (collider == null) return null;
            var target = collider.GetComponentInParent<Combatant>();
            return target != null && target.Object != null && target.Object.IsValid && target.Runner == Runner &&
                target.Team != team && target.Health > 0 ? target : null;
        }

        private bool TrySwordSweep(PhysicsScene physics, Combatant target, Collider body, BoxCollider weakBox, float arc,
            float reach, Vector3 from, Vector3 to, Vector3 forward, float targetTravelLimit, out Vector3 point, out bool weakPoint)
        {
            Vector3 targetTravel = target.TravelThisTick(targetTravelLimit);
            // Test the current hurtbox first so a swept body contact cannot hide a visible weak point.
            if (TrySwordContact(physics, target, body, weakBox, arc, reach, to, forward, Vector3.zero, out point, out weakPoint))
                return true;
            Vector3 sourceTravel = to - from;
            if (sourceTravel.sqrMagnitude + targetTravel.sqrMagnitude < .000001f) return false;
            int steps = CombatRules.SwordSweepSteps(sourceTravel, targetTravel);
            for (int i = steps - 1; i >= 0; i--)
            {
                float remaining = (float)(steps - i) / steps;
                if (TrySwordContact(physics, target, body, weakBox, arc, reach, to - sourceTravel * remaining, forward,
                    -targetTravel * remaining, out point, out weakPoint)) return true;
            }
            return false;
        }

        private bool TrySwordContact(PhysicsScene physics, Combatant target, Collider body, BoxCollider weakBox, float arc,
            float reach, Vector3 origin, Vector3 forward, Vector3 targetOffset, out Vector3 point, out bool weakPoint)
        {
            point = default;
            weakPoint = weakBox != null && TryWeakPoint(physics, weakBox, origin, forward, arc, reach, targetOffset, out point);
            if (weakPoint) return true;
            if (body.isTrigger) return false;
            point = body.ClosestPoint(origin - targetOffset) + targetOffset;
            Vector3 sight = target.AimPoint + targetOffset - origin;
            return (point - origin).sqrMagnitude <= reach * reach && CombatRules.InArc(forward, sight, arc) &&
                !BlockedSight(physics, origin, sight, target);
        }

        private bool TryWeakPoint(PhysicsScene physics, BoxCollider box, Vector3 origin, Vector3 forward,
            float arc, float reach, Vector3 targetOffset, out Vector3 contact)
        {
            // Query the current collider in its own frame, then test cover at the contact's actual position.
            bool touches = CombatWeakPoint.Touches(box, origin - targetOffset, forward, arc, reach, out contact);
            contact += targetOffset;
            Vector3 offset = contact - origin;
            return touches && !physics.Raycast(origin, offset.normalized, Mathf.Max(0, offset.magnitude - .01f),
                collisionMask, QueryTriggerInteraction.Ignore);
        }

        private bool BlockedSight(PhysicsScene physics, Vector3 origin, Vector3 sight, Combatant target) =>
            physics.Raycast(origin, sight.normalized, out var obstacle, sight.magnitude, collisionMask, QueryTriggerInteraction.Ignore) &&
            obstacle.collider.GetComponentInParent<Combatant>() != target;
    }
}
