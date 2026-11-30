using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        public const int AshVolumeCapacity = 5;
        [Networked, Capacity(AshVolumeCapacity)] private NetworkArray<ElementalVolume> AshVolumes => default;
        [Networked, Capacity(AshGuardianCombat.MoveCapacity)] private NetworkArray<int> AshReadyTicks => default;
        [Networked] public int AshVolumeCount { get; private set; }
        [Networked] public float AshHeat { get; private set; }
        [Networked] public bool AshRushParried { get; private set; }
        [Networked] private int AshStrikeCount { get; set; }
        [Networked] private BossPattern AshPrevious { get; set; }
        [Networked] private BossPattern AshLast { get; set; }
        [Networked] private TickTimer AshStrafe { get; set; }
        [Networked] public int AshStrafeDirection { get; private set; }
        [Networked] public int AshHeavyImpactTick { get; private set; }
        private AshGuardianCombat Ash => definition.Ash;
        public float AshHeatFraction => IsAshGuardian ? Mathf.Clamp01(AshHeat / Mathf.Max(1, Ash.HeatLimit)) : 0;
        public bool AshOverload => IsAshGuardian && State == BossState.Overloaded;
        public ElementalVolume AshVolume(int index) => AshVolumes[index];
        public int AshRenderTick => Mathf.FloorToInt((HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime) / Runner.DeltaTime + .00001f);

        private void RestoreAshCombat()
        {
            AshReadyTicks.Clear();
            AshVolumeCount = 0;
            AshHeat = 0;
            AshStrikeCount = 1;
            AshStrafeDirection = 0;
            AshStrafe = TickTimer.None;
            AshRushParried = false;
            AshHeavyImpactTick = 0;
        }

        private void ApproachAshSequence(Vector3 offset, float distance)
        {
            if (AshVolumeCount > 0) return;
            float angle = Vector3.Angle(transform.forward, offset);
            if (angle <= 22 && TryChooseAshMove(distance, angle)) return;
            if (angle > 22)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), definition.TurnSpeed * Runner.DeltaTime);
            if (!BossRules.NeedsApproach(distance, definition.PreferredDistance)) return;
            State = BossState.Approach;
            Move(offset.normalized, Mathf.Min(definition.MoveSpeed * Runner.DeltaTime, distance - definition.PreferredDistance));
        }

        private bool TryChooseAshMove(float distance, float angle)
        {
            var moves = Ash.Moves;
            int count = Mathf.Min(moves.Length, AshReadyTicks.Length);
            int tick = Runner.Tick.Raw;
            float roll = AshGuardianCombat.Roll(tick, SequenceNumber, Attempt);
            bool onFlank = angle >= 14 || AshHasFlankingHunter();
            Span<float> weights = stackalloc float[AshGuardianCombat.MoveCapacity];
            float total = 0;
            for (int i = 0; i < count; i++)
            {
                var move = moves[i];
                float weight = move.SelectionWeight(distance, Phase, ParticipantCount, onFlank, tick, AshReadyTicks[i],
                    SequenceNumber > 0 ? AshLast : (BossPattern)(-1), SequenceNumber > 1 ? AshPrevious : (BossPattern)(-1));
                if (weight > 0 && !AshMoveHasEscape(move)) weight = 0;
                weights[i] = weight;
                total += weight;
            }
            float ticket = roll * total;
            for (int i = 0; i < count; i++)
            {
                ticket -= weights[i];
                if (ticket >= 0) continue;
                var move = moves[i];
                AshGuardCommit(move, distance, angle, tick);
                AshReadyTicks.Set(i, tick + CombatRules.Ticks(move.Cooldown, Runner.DeltaTime));
                return true;
            }
            return false;
        }

        private bool AshHasFlankingHunter()
        {
            if (ParticipantCount <= 1) return false;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj != Target &&
                    obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                {
                    var offset = Vector3.ProjectOnPlane(obj.transform.position - transform.position, Vector3.up);
                    if (offset.sqrMagnitude <= 20 && Vector3.Dot(transform.forward, offset.normalized) < .45f) return true;
                }
            return false;
        }

        private void AshGuardCommit(AshGuardianMove move, float distance, float angle, int tick)
        {
            float roll = AshGuardianCombat.Roll(tick, SequenceNumber, Attempt + 17);
            AshStrikeCount = move.Pattern == BossPattern.Combo ? AshGuardianCombat.SlashCount(Phase, distance, angle,
                definition.Combo[0].Range, roll, Ash.SingleSlashChance, Ash.DelayedSlashChance) :
                move.Pattern == BossPattern.BurningRush && AshHeat + move.Heat < Ash.HeatLimit &&
                distance <= move.Travel + .8f && roll < Ash.RushLinkChance ? 2 : 1;
            AshPrevious = AshLast;
            AshLast = move.Pattern;
            AshRushParried = false;
            AshStrafeDirection = 0;
            var offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            if (offset.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(offset);
            BeginSequence(move.Pattern);
        }

        private bool AshMoveHasEscape(AshGuardianMove move)
        {
            var direction = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up).normalized;
            if (direction.sqrMagnitude < .001f) direction = transform.forward;
            if (move.Pattern == BossPattern.AshBlast) return OpenAshRadialLanes(transform.position, move.Attack.Range + .85f) >= 3;
            if (move.Pattern == BossPattern.AshEruption)
            {
                var center = GroundPosition(Target.transform.position);
                if (!CanPlaceAshColumn(center, move.Attack.Range)) return false;
                var right = Vector3.Cross(Vector3.up, direction);
                for (int i = 1; i < 7; i++)
                    if (CanPlaceAshColumn(AshColumn(center, right, move.Attack.Range, i), move.Attack.Range)) return true;
                return false;
            }
            return move.Travel <= 0 || HasAshTravelExit(move, direction);
        }

        private bool CanLinkAshDescent()
        {
            if (!LivingTarget()) return false;
            var direction = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            return direction.sqrMagnitude <= definition.Overhead.Range * definition.Overhead.Range &&
                Vector3.Angle(transform.forward, direction) <= 50 &&
                HasAshTravelExit(Ash.Move(BossPattern.Overhead), direction.sqrMagnitude > .001f ? direction.normalized : transform.forward);
        }

        private bool HasAshTravelExit(AshGuardianMove move, Vector3 direction)
        {
            var destination = ClipBossDestination(transform.position + direction * move.Travel);
            if ((destination - transform.position).sqrMagnitude < 4) return false;
            var side = Vector3.Cross(Vector3.up, direction) * (move.Width * .5f + .8f);
            return HasAshLaneExit(Runner.GetPhysicsScene(), transform.position, destination, side);
        }

        private bool HasAshLaneExit(PhysicsScene physics, Vector3 from, Vector3 to, Vector3 side)
        {
            bool right = true, left = true;
            for (int i = 0; i < 3; i++)
            {
                var point = Vector3.Lerp(from, to, .12f + i * .36f);
                ashHitbox.transform.position = point;
                right &= !ashHitbox.AreaHasCover(physics, point + side + Vector3.up);
                left &= !ashHitbox.AreaHasCover(physics, point - side + Vector3.up);
            }
            return right || left;
        }

        private int OpenAshRadialLanes(Vector3 point, float radius)
        {
            ashHitbox.transform.position = point;
            var physics = Runner.GetPhysicsScene();
            int open = 0;
            for (int i = 0; i < 8; i++)
                if (!ashHitbox.AreaHasCover(physics, point + Vector3.up + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * radius))
                    open++;
            return open;
        }

        private Vector3 GroundPosition(Vector3 point) => new Vector3(point.x, SpawnPosition.y, point.z);

        private Vector3 AshColumn(Vector3 center, Vector3 right, float radius, int index) => index == 0 ? center :
            center + Quaternion.Euler(0, index * 60, 0) * right * Mathf.Max(Ash.EruptionSpacing, radius * 2 + .8f);

        private bool CanPlaceAshColumn(Vector3 point, float radius)
        {
            ashHitbox.transform.position = transform.position;
            var physics = Runner.GetPhysicsScene();
            if (ashHitbox.AreaHasCover(physics, point + Vector3.up)) return false;
            if (!physics.Raycast(point + Vector3.up, Vector3.down, out _, 2, 5, QueryTriggerInteraction.Ignore)) return false;
            return OpenAshRadialLanes(point, radius + .75f) >= 3;
        }

        private void PrepareAshStrike()
        {
            if (Pattern == BossPattern.BurningRush && Step == 1)
            {
                var direction = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
                if (direction.sqrMagnitude > .001f && Vector3.Angle(transform.forward, direction) <= 50)
                    transform.rotation = Quaternion.LookRotation(direction);
            }
            MotionOrigin = MotionDestination = GroundPosition(transform.position);
            MotionRotation = transform.rotation;
            AshVolumeCount = 0;
            ashHitbox.BeginStrike();
            var action = ActionPattern;
            var move = Ash.Move(action);
            if (move == null) return;
            int start = StartedTick + CombatRules.Ticks(Attack.Timing.Windup, Runner.DeltaTime);
            int active = CombatRules.Ticks(Attack.Timing.Active, Runner.DeltaTime);
            if (move.Travel > 0)
            {
                float travel = move.Travel;
                if (action == BossPattern.BurningRush)
                    travel = Mathf.Clamp(Vector3.Distance(transform.position, Target.transform.position) - 1.05f, 0, move.Travel);
                MotionDestination = GroundPosition(ClipBossDestination(MotionOrigin + transform.forward * travel));
            }
            if (action == BossPattern.AshCut || action == BossPattern.Overhead)
            {
                float duration = action == BossPattern.Overhead ? Ash.DescentWave.Timing.Active : Attack.Timing.Active;
                AddAshVolume(ElementalShape.Wave, MotionOrigin, MotionDestination, new Vector2(move.Width, .85f), start,
                    CombatRules.Ticks(duration, Runner.DeltaTime));
            }
            else if (action == BossPattern.AshBlast)
                AddAshVolume(ElementalShape.Disc, MotionOrigin, MotionOrigin, Vector2.one * Attack.Range * 2, start, active);
            else if (action == BossPattern.AshEruption)
            {
                var center = GroundPosition(Target.transform.position);
                int columns = ParticipantCount > 1 ? 3 : 2;
                for (int i = 0; i < 7 && AshVolumeCount < columns; i++)
                {
                    var point = AshColumn(center, transform.right, Attack.Range, i);
                    if (!CanPlaceAshColumn(point, Attack.Range)) continue;
                    AddAshVolume(ElementalShape.Column, point, point, Vector2.one * Attack.Range * 2, start, active);
                }
            }
            else if (action == BossPattern.BurningTrail)
            {
                float length = Vector3.Distance(MotionOrigin, MotionDestination);
                for (int i = 0; i < 4; i++)
                {
                    var point = Vector3.Lerp(MotionOrigin, MotionDestination, (i + .5f) / 4);
                    int warning = CombatRules.Ticks(Ash.TrailWarning, Runner.DeltaTime);
                    AddAshVolume(ElementalShape.Trail, point, point, new Vector2(move.Width, length / 4),
                        start + Mathf.Max(warning, (i + 1) * active / 4), CombatRules.Ticks(Ash.TrailDuration, Runner.DeltaTime));
                }
            }
        }

        private void AddAshVolume(ElementalShape shape, Vector3 from, Vector3 to, Vector2 size, int start, int duration)
        {
            AshVolumes.Set(AshVolumeCount++, new ElementalVolume
            {
                Shape = shape, Origin = from, Destination = to, Rotation = MotionRotation, Size = size,
                StartTick = start, EndTick = start + duration
            });
        }

        private void AdvanceAshMotion()
        {
            if (State != BossState.Attacking || AshRushParried ||
                ActionPattern is not (BossPattern.BurningRush or BossPattern.BurningTrail)) return;
            transform.position = Vector3.Lerp(MotionOrigin, MotionDestination, AshTravelProgress(ElapsedTicks));
        }

        private float AshTravelProgress(int elapsed)
        {
            int windup = CombatRules.Ticks(Attack.Timing.Windup, Runner.DeltaTime);
            int active = CombatRules.Ticks(Attack.Timing.Active, Runner.DeltaTime);
            return Mathf.Clamp01((float)(elapsed - windup + 1) / active);
        }

        private void ResolveAshCombat()
        {
            var action = ActionPattern;
            if (State == BossState.Attacking)
            {
                bool first = ElapsedTicks == CombatRules.Ticks(Attack.Timing.Windup, Runner.DeltaTime);
                if (first)
                {
                    AshHeat = Mathf.Min(Ash.HeatLimit, AshHeat + (Ash.Move(action)?.Heat ?? 0));
                    if (action is BossPattern.AshBlast or BossPattern.AshEruption or BossPattern.Overhead)
                        AshHeavyImpactTick = Runner.Tick.Raw;
                }
                if (action == BossPattern.Overhead && first)
                {
                    ashHitbox.transform.SetPositionAndRotation(MotionOrigin, MotionRotation);
                    ashHitbox.Resolve(Attack);
                }
                else if (action == BossPattern.BurningRush && !AshRushParried)
                {
                    var from = Vector3.Lerp(MotionOrigin, MotionDestination, AshTravelProgress(ElapsedTicks - 1));
                    var to = transform.position;
                    ashHitbox.transform.SetPositionAndRotation((from + to) * .5f + transform.forward * .6f, MotionRotation);
                    ashHitbox.ResolveBox(Attack, new Vector2(Ash.Move(action).Width, Vector3.Distance(from, to) + 1.65f));
                }
                else if (action is BossPattern.Combo or BossPattern.Thrust or BossPattern.ChargedThrust) hitbox.Resolve(Attack);
            }
            bool remaining = false;
            for (int i = 0; i < AshVolumeCount; i++)
            {
                var volume = AshVolume(i);
                volume.Resolve(ashHitbox, action == BossPattern.Overhead ? Ash.DescentWave : Attack, Runner.Tick.Raw);
                remaining |= Runner.Tick.Raw < volume.EndTick;
            }
            if (!remaining) AshVolumeCount = 0;
        }

        private bool BeginAshOverload()
        {
            if (AshHeat < Ash.HeatLimit || AshVolumeCount != 0) return false;
            Target = null;
            AshStrafeDirection = 0;
            Enter(BossState.Overloaded);
            return true;
        }

        private void RepositionAsh()
        {
            if (!LivingTarget() || AshVolumeCount > 0 || AshHeat >= Ash.HeatLimit) return;
            AshStrafeDirection = AshGuardianCombat.Roll(Runner.Tick.Raw, SequenceNumber, Attempt + 31) < .5f ? -1 : 1;
            AshStrafe = TickTimer.CreateFromSeconds(Runner, Ash.StrafeDuration);
        }

        private void AdvanceAshStrafe()
        {
            if (AshStrafeDirection == 0) return;
            if (AshStrafe.ExpiredOrNotRunning(Runner) || !LivingTarget())
            {
                AshStrafeDirection = 0;
                State = BossState.Idle;
                return;
            }
            var radial = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up).normalized;
            if (radial.sqrMagnitude < .001f) return;
            State = BossState.Approach;
            Move(Vector3.Cross(Vector3.up, radial) * AshStrafeDirection, Ash.StrafeSpeed * Runner.DeltaTime);
        }
    }
}
