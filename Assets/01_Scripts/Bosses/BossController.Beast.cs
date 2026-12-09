using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [Networked] public Vector3 MotionOrigin { get; private set; }
        [Networked] public Vector3 MotionDestination { get; private set; }
        [Networked] public Quaternion MotionRotation { get; private set; }
        [Networked] private NetworkObject RearHunter { get; set; }
        [Networked] private int RearStartedTick { get; set; }
        [Networked] private NetworkBool BeastLandingEvaded { get; set; }
        [Networked] private TickTimer BeastExhaustionCooldown { get; set; }
        [Networked] private int BeastOrbitSign { get; set; }
        [Networked] private TickTimer BeastCollisionCooldown { get; set; }
        [Networked] public NetworkBool BeastCollisionStunned { get; private set; }
        [Networked] public int BeastFuryStartedTick { get; private set; }
        [Networked] private NetworkBool BeastChargeWillCrash { get; set; }
        private readonly RaycastHit[] motionHits = new RaycastHit[32];
        private Vector3 plannedBeastDestination;
        private bool plannedChargeHitsStone;
        private HeathFangCombat Heath => definition.Heath;
        internal float BeastLeapFlight => Mathf.Min(Aggression.Accelerate(definition.LeapFlightSeconds, .42f),
            Mathf.Max(.01f, AttackTiming.Windup - .12f));

        private void RestoreBeast()
        {
            BeastLandingEvaded = false;
            BeastExhaustionCooldown = TickTimer.None;
            BeastOrbitSign = 1;
            BeastCollisionCooldown = TickTimer.None;
            BeastCollisionStunned = false;
            BeastFuryStartedTick = 0;
            ClearBeastSummons();
        }

        private void UpdateRearThreat()
        {
            if (State == BossState.PhaseTransition || State == BossState.Staggered) { RearHunter = null; return; }
            if (RearHunter != null && RearHunter.IsValid && RearHunter.TryGetComponent<HunterController>(out var previous) && previous.IsStanding &&
                BeastRules.InRear(transform.position, transform.forward, RearHunter.transform.position, definition.Tail.Range)) return;
            RearHunter = null;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding &&
                    BeastRules.InRear(transform.position, transform.forward, obj.transform.position, definition.Tail.Range))
                { RearHunter = obj; RearStartedTick = Runner.Tick.Raw; break; }
        }

        private void PrepareBeastStrike()
        {
            ashHitbox.BeginStrike();
            MotionOrigin = MotionDestination = transform.position;
            BeastChargeWillCrash = false;
            BeastLandingEvaded = false;
            if (ActionPattern is BossPattern.Charge or BossPattern.Leap)
            {
                MotionDestination = plannedBeastDestination;
                transform.rotation = Quaternion.LookRotation(FlatDirection(MotionOrigin, MotionDestination));
                BeastChargeWillCrash = ActionPattern == BossPattern.Charge && plannedChargeHitsStone &&
                    BeastRules.CanCrash(Vector3.Distance(MotionOrigin, MotionDestination), Heath.MinimumCollisionTravel,
                        BeastCollisionCooldown.ExpiredOrNotRunning(Runner));
            }
            else if (ActionPattern == BossPattern.SavageRend)
            {
                Vector3 offset = LivingTarget() ? Vector3.ProjectOnPlane(Target.transform.position - MotionOrigin, Vector3.up) : transform.forward;
                Vector3 direction = offset.sqrMagnitude > 0.001f ? offset.normalized : transform.forward;
                transform.rotation = Quaternion.LookRotation(direction);
                MotionDestination = ClipBossDestination(MotionOrigin + direction * Mathf.Min(Heath.RendAdvance, Mathf.Max(0, offset.magnitude - 1.3f)));
            }
            MotionRotation = transform.rotation;
            if (Pattern == BossPattern.Tail) RearHunter = null;
            PrepareBeastHazards();
        }

        private bool PlanBeastMotion(BossPattern move, Vector3 offset, bool linked)
        {
            if (BeastArena() is not { } arena) return false;
            var physics = Runner.GetPhysicsScene();
            return move == BossPattern.Charge ? PlanBeastCharge(physics, arena, offset, linked) :
                TryPlanBeastLeap(physics, arena, offset, out plannedBeastDestination);
        }

        private bool PlanBeastCharge(PhysicsScene physics, ExpeditionScene arena, Vector3 offset, bool linked)
        {
            var origin = transform.position;
            var forward = offset.sqrMagnitude > .001f ? offset.normalized : transform.forward;
            for (int lane = 0; lane < (linked ? 5 : 1); lane++)
            {
                float angle = (lane + 1) / 2 * (lane % 2 == 0 ? -28 : 28);
                var direction = Quaternion.Euler(0, angle, 0) * forward;
                var end = ClipBossDestination(physics, origin + direction * definition.ChargeDistance, direction, out var blocker);
                if (Vector3.Distance(origin, end) < Heath.MinimumCollisionTravel || !arena.IsInsideArena(end, definition.BodyRadius) ||
                    !TryArenaGround(physics, end, arena.BossSpawn.position.y, out _) ||
                    !HasAshLaneExit(physics, origin, end, Vector3.Cross(Vector3.up, direction) * (definition.ChargeWidth * .5f + .8f))) continue;
                plannedBeastDestination = end;
                plannedChargeHitsStone = blocker != null && blocker.GetComponent<HeathChargeObstacle>() != null;
                return true;
            }
            return false;
        }

        private bool TryPlanBeastLeap(PhysicsScene physics, ExpeditionScene arena, Vector3 offset, out Vector3 landing)
        {
            const float minimumTravel = 2.05f;
            var origin = transform.position;
            var forward = offset.sqrMagnitude > .001f ? offset.normalized : transform.forward;
            var aim = origin + Vector3.ClampMagnitude(offset, definition.LeapDistance);
            // Jump past a nearby hunter or to the side of cover while keeping the marked landing within reach.
            var direct = origin + forward * Mathf.Clamp(offset.magnitude, minimumTravel + .25f, definition.LeapDistance);
            if (TryLanding(direct, out landing)) return true;
            for (int lane = 0; lane < 8; lane++)
            {
                var direction = Quaternion.Euler(0, 45 * lane, 0) * forward;
                var candidate = BeastRules.Destination(origin, aim + direction * (minimumTravel + .25f), definition.LeapDistance);
                if (TryLanding(candidate, out landing)) return true;
            }
            return false;

            bool TryLanding(Vector3 candidate, out Vector3 ground)
            {
                ground = default;
                var facing = FlatDirection(origin, candidate);
                var end = ClipBossDestination(physics, candidate, facing, out _);
                float reach = definition.Leap.Range - .25f;
                return (end - origin).sqrMagnitude >= minimumTravel * minimumTravel &&
                    (end - aim).sqrMagnitude <= reach * reach && arena.IsInsideArena(end, definition.BodyRadius) &&
                    BeastFloor(physics, end, arena.BossSpawn.position.y, out ground) &&
                    OpenAshRadialLanes(physics, ground, definition.Leap.Range + .85f, arena.BossSpawn.position.y) >= 2;
            }
        }

        private Vector3 ClipBossDestination(Vector3 destination) =>
            ClipBossDestination(Runner.GetPhysicsScene(), destination, transform.forward, out _);

        private Vector3 ClipBossDestination(PhysicsScene physics, Vector3 destination, Vector3 facing, out Collider blocker)
        {
            blocker = null;
            Vector3 offset = destination - transform.position;
            if (offset.sqrMagnitude < 0.00001f) return transform.position;
            Vector3 center = transform.position + Vector3.up * (definition.BodyRadius + 0.15f);
            Vector3 axis = facing * definition.BodyHalfLength;
            int count = physics.CapsuleCast(center - axis, center + axis, definition.BodyRadius, offset.normalized,
                motionHits, offset.magnitude + 0.08f, 5, QueryTriggerInteraction.Ignore);
            // A saturated query must not silently miss a wall. Hunters are handled by active strikes, not movement damage.
            if (count == motionHits.Length) return transform.position;
            float distance = offset.magnitude;
            for (int i = 0; i < count; i++)
                if (EncounterObstacle.BlocksPath(motionHits[i].collider))
                {
                    float clipped = Mathf.Max(0, motionHits[i].distance - .08f);
                    if (clipped >= distance) continue;
                    distance = clipped;
                    blocker = motionHits[i].collider;
                }
            return transform.position + offset.normalized * distance;
        }

        private void AdvanceBeastMotion()
        {
            if (ActionPattern == BossPattern.PredatorStalk && State == BossState.Preparation && LivingTarget())
            {
                Vector3 offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
                if (offset.sqrMagnitude < .001f) offset = transform.forward;
                float retreat = ElapsedTicks < CombatRules.Ticks(AttackTiming.Windup * .4f, Runner.DeltaTime) &&
                    offset.magnitude < Heath.StalkRetreatDistance ? .95f : .15f;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset),
                    definition.TurnSpeed * Aggression.MoveMultiplier * Runner.DeltaTime);
                MoveWithDetour((Vector3.Cross(Vector3.up, offset.normalized) * BeastOrbitSign - offset.normalized * retreat).normalized,
                    Heath.StalkSpeed * Aggression.MoveMultiplier);
                return;
            }
            if (ActionPattern == BossPattern.SavageRend)
            {
                int movementTicks = CombatRules.Ticks(AttackTiming.Windup * .68f, Runner.DeltaTime);
                if (ElapsedTicks <= movementTicks)
                    transform.position = Vector3.Lerp(MotionOrigin, MotionDestination, (float)ElapsedTicks / Mathf.Max(1, movementTicks));
                return;
            }
            if (ActionPattern != BossPattern.Charge && ActionPattern != BossPattern.Leap) return;
            float progress = BeastRules.MotionProgress(ActionPattern, AttackTiming, ElapsedTicks, Runner.DeltaTime,
                ActionPattern == BossPattern.Leap ? BeastLeapFlight : 0);
            if (BeastChargeWillCrash)
                progress = Mathf.Clamp01(progress * definition.ChargeDistance / Vector3.Distance(MotionOrigin, MotionDestination));
            transform.position = BeastRules.MotionPosition(ActionPattern, MotionOrigin, MotionDestination, progress, definition.LeapHeight);
            if (ActionPattern != BossPattern.Charge || progress < 1) return;
            if (BeastChargeWillCrash)
            {
                BeastCollisionCooldown = TickTimer.CreateFromSeconds(Runner, Heath.CollisionCooldown);
                Posture = BossRules.AddPosture(Posture, Heath.CollisionPosture, MaxPosture);
                BeastCollisionStunned = true;
                hitbox.BeginStrike();
                ClearBeastHazards();
                ClearBeastPhaseRoots();
                ClearBeastMotion();
                EndCombo();
                Enter(BossState.Staggered);
                ScheduleArenaHazards();
            }
        }

        private void ResolveBeastAttack()
        {
            if (Pattern == BossPattern.PackCall)
            {
                if (ElapsedTicks == CombatRules.Ticks(AttackTiming.Windup, Runner.DeltaTime)) SpawnBeastSummons();
            }
            else if (ActionPattern == BossPattern.Charge)
            {
                ashHitbox.transform.SetPositionAndRotation(transform.position + transform.forward * 0.75f, transform.rotation);
                ashHitbox.ResolveBox(Attack, new Vector2(definition.ChargeWidth, 3));
            }
            else if (Pattern == BossPattern.Tail)
            {
                ashHitbox.transform.SetPositionAndRotation(transform.position, transform.rotation * Quaternion.Euler(0, 180, 0));
                ashHitbox.Resolve(Attack);
            }
            else if (ActionPattern == BossPattern.Leap) hitbox.ResolveDisc(Attack, Attack.Range);
            else if (Pattern is BossPattern.Bite or BossPattern.SavageRend) hitbox.Resolve(Attack);
        }

        internal void RecordBeastLandingEvade(NetworkObject hunter)
        {
            if (IsBeast && Pattern == BossPattern.PredatorStalk && ActionPattern == BossPattern.Leap && Target == hunter)
                BeastLandingEvaded = true;
        }

        private bool BeastNeedsExhaustion => Pattern == BossPattern.PredatorStalk &&
            BeastRules.ShouldExhaustAfterLanding(Step, BeastLandingEvaded || !hitbox.HasContact,
                BeastExhaustionCooldown.ExpiredOrNotRunning(Runner));

        private bool TryBeginBeastExhaustion()
        {
            if (!BeastNeedsExhaustion) return false;
            EndCombo();
            CancelHazard();
            Target = null;
            BeastExhaustionCooldown = TickTimer.CreateFromSeconds(Runner, Heath.ExhaustionCooldown);
            Enter(BossState.BeastExhausted);
            ScheduleArenaHazards();
            return true;
        }

        private float BeastLandingRecovery()
        {
            if (ActionPattern != BossPattern.Leap) return 0;
            float delta = Runner.DeltaTime;
            int impactEnd = StartedTick + CombatRules.Ticks(AttackTiming.Windup, delta) + CombatRules.Ticks(AttackTiming.Active, delta);
            float remainingHazards = Mathf.Max(0, BeastHazardEndTick - impactEnd) * delta;
            return remainingHazards + (Step + 1 == StrikeCount ? .18f : 0);
        }

        private void ClearBeastMotion(bool resetThreat = true)
        {
            if (IsBeast && ActionPattern == BossPattern.Leap && InSequence)
                transform.position = new Vector3(transform.position.x, MotionOrigin.y, transform.position.z);
            MotionOrigin = MotionDestination = transform.position;
            MotionRotation = transform.rotation;
            BeastChargeWillCrash = false;
            if (resetThreat) { RearHunter = null; RearStartedTick = 0; }
        }
    }
}
