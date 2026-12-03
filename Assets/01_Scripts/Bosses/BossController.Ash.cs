using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        public const int AshVolumeCapacity = 45;
        internal const int AshCutWaveCount = 3;
        internal const int AshPhaseColumnCapacity = 50;
        private const float AshPhaseColumnStagger = .28f;
        private const float AshPhaseColumnPause = 0.1f;
        private const int MinimumAshColumns = 30;
        private static readonly int[] EruptionSectors = { 0, 3, 1, 4, 2, 5 };
        [Networked, Capacity(5)] private NetworkArray<ElementalVolume> AshVolumes => default;
        [Networked, Capacity(AshVolumeCapacity - 1)] private NetworkArray<Vector3> AshColumnCenters => default;
        [Networked] public int AshVolumeCount { get; private set; }
        [Networked, Capacity(AshPhaseColumnCapacity)] private NetworkArray<Vector3> AshPhaseColumnCenters => default;
        [Networked] internal int AshPhaseColumnCount { get; private set; }
        [Networked] private int AshPhaseColumnWarningTick { get; set; }
        [Networked] private TickTimer AshPhaseColumnCooldown { get; set; }
        [Networked] public float AshHeat { get; private set; }
        [Networked] public bool AshRushParried { get; private set; }
        [Networked] private TickTimer AshStrafe { get; set; }
        [Networked] public int AshStrafeDirection { get; private set; }
        [Networked] public int AshHeavyImpactTick { get; private set; }
        private readonly Vector3[] plannedAshColumns = new Vector3[AshVolumeCapacity];
        private int plannedAshColumnCount;
        private AshGuardianCombat Ash => definition.Ash;
        public float AshHeatFraction => IsAshGuardian ? Mathf.Clamp01(AshHeat / Mathf.Max(1, Ash.HeatLimit)) : 0;
        public bool AshOverload => IsAshGuardian && State == BossState.Overloaded;
        public ElementalVolume AshVolume(int index)
        {
            var volume = AshVolumes[0];
            if (index == 0) return volume;
            if (volume.Shape != ElementalShape.Column) return AshVolumes[index];
            // All columns share the first volume's size and timing.
            volume.Origin = volume.Destination = AshColumnCenters[index - 1];
            return volume;
        }
        public float AshRenderTime => HasStateAuthority ? Runner.LocalRenderTime : Runner.RemoteRenderTime;
        public int AshRenderTick => Mathf.FloorToInt(AshRenderTime / Runner.DeltaTime + .00001f);

        internal ElementalVolume AshPhaseColumn(int index, AttackDefinition eruption, float delta) =>
            PhaseColumnVolume(AshPhaseColumnCenters[index], eruption, AshPhaseColumnWarningTick, index, delta);

        private static ElementalVolume PhaseColumnVolume(Vector3 center, AttackDefinition eruption, int warningTick, int index, float delta)
        {
            int start = warningTick + CombatRules.Ticks(eruption.Timing.Windup, delta) +
                index / 2 * CombatRules.Ticks(AshPhaseColumnStagger, delta);
            return new ElementalVolume
            {
                Shape = ElementalShape.Column, Origin = center, Destination = center, Rotation = Quaternion.identity,
                Size = Vector2.one * eruption.Range * 2, StartTick = start, EndTick = start + CombatRules.Ticks(eruption.Timing.Active, delta)
            };
        }

        private void ClearAshPhaseColumns()
        {
            AshPhaseColumnCount = 0;
            AshPhaseColumnCooldown = TickTimer.None;
        }

        private void RestoreAshCombat()
        {
            AshVolumeCount = 0;
            AshHeat = 0;
            AshStrafeDirection = 0;
            AshStrafe = TickTimer.None;
            AshRushParried = false;
            AshHeavyImpactTick = 0;
        }

        private bool AshMoveHasEscape(AshGuardianMove move)
        {
            if (move.Pattern == BossPattern.AshBlast) return OpenAshRadialLanes(transform.position, move.Attack.Range + .85f) >= 3;
            if (move.Pattern == BossPattern.AshEruption)
            {
                int wanted = MinimumAshColumns + (int)(TacticalRoll(187) * (AshVolumeCapacity - MinimumAshColumns + 1));
                // PrepareAshStrike consumes this plan on the same simulation tick.
                plannedAshColumnCount = PlanAshColumns(Runner.GetPhysicsScene(), SpawnPosition, transform.position,
                    Target.transform.position, move.Attack.Range, wanted, TacticalRoll(193) * 360);
                return plannedAshColumnCount >= MinimumAshColumns;
            }
            if (move.Pattern == BossPattern.AshCut) return HasAshCutExit(move);
            var direction = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up).normalized;
            if (direction.sqrMagnitude < .001f) direction = transform.forward;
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
            if ((destination - transform.position).sqrMagnitude < 4 || !TryArenaGround(destination, out _)) return false;
            var side = Vector3.Cross(Vector3.up, direction) * (move.Width * .5f + .8f);
            return HasAshLaneExit(Runner.GetPhysicsScene(), transform.position, destination, side);
        }

        private bool HasAshCutExit(AshGuardianMove move)
        {
            var physics = Runner.GetPhysicsScene();
            var origin = GroundPosition(transform.position);
            bool openSide = false;
            for (int wave = 0; wave < AshCutWaveCount; wave++)
            {
                var rotation = AshCutRotation(transform.rotation, wave);
                var destination = AshCutDestination(origin, rotation, move.Travel);
                if ((destination - origin).sqrMagnitude < (wave == 0 ? 4 : 1) || !TryArenaGround(destination, out _)) return false;
                if (wave == 0) continue;
                float side = (wave == 1 ? -1 : 1) * (move.Width * .5f + .8f);
                openSide |= HasAshLaneSide(physics, origin, destination, rotation * Vector3.right * side);
            }
            return openSide;
        }

        private static Quaternion AshCutRotation(Quaternion facing, int wave) =>
            facing * Quaternion.Euler(0, wave switch { 1 => -45, 2 => 45, _ => 0 }, 0);

        private Vector3 AshCutDestination(Vector3 origin, Quaternion rotation, float travel) =>
            GroundPosition(ClipBossDestination(origin + rotation * Vector3.forward * travel));

        private bool HasAshLaneExit(PhysicsScene physics, Vector3 from, Vector3 to, Vector3 side) =>
            HasAshLaneSide(physics, from, to, side) || HasAshLaneSide(physics, from, to, -side);

        private bool HasAshLaneSide(PhysicsScene physics, Vector3 from, Vector3 to, Vector3 side)
        {
            for (int i = 0; i < 3; i++)
            {
                var point = Vector3.Lerp(from, to, .12f + i * .36f);
                ashHitbox.transform.position = point;
                if (!TryArenaGround(physics, point + side, from.y, out var floor) || ashHitbox.AreaHasCover(physics, floor + Vector3.up))
                    return false;
            }
            return true;
        }

        private int OpenAshRadialLanes(Vector3 point, float radius) =>
            OpenAshRadialLanes(Runner.GetPhysicsScene(), point, radius, SpawnPosition.y);

        private int OpenAshRadialLanes(PhysicsScene physics, Vector3 point, float radius, float floorHeight)
        {
            ashHitbox.transform.position = point;
            int open = 0;
            for (int i = 0; i < 8; i++)
            {
                var exit = point + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * radius;
                if (TryArenaGround(physics, exit, floorHeight, out var floor) && !ashHitbox.AreaHasCover(physics, floor + Vector3.up)) open++;
            }
            return open;
        }

        private Vector3 GroundPosition(Vector3 point) => new Vector3(point.x, SpawnPosition.y, point.z);

        private int PlanAshColumns(PhysicsScene physics, Vector3 arenaCenter, Vector3 caster, Vector3 target,
            float radius, int wanted, float heading)
        {
            float separation = radius * 2 + .8f;
            float spacing = Mathf.Max(Ash.EruptionSpacing, separation + .05f);
            int count = 0;
            Place(target);
            // Visit opposite sectors and alternate radii before filling the intervening arcs.
            for (int offset = 0; offset < 3 && count < wanted; offset++)
                foreach (int sector in EruptionSectors)
                    for (int ring = 3; ring > offset && count < wanted; ring--)
                    {
                        float angle = heading + sector * 60 + offset * (60f / ring);
                        Place(arenaCenter + Quaternion.Euler(0, angle, 0) * Vector3.forward * (ring * spacing));
                    }
            if (count < wanted) Place(arenaCenter);
            return count;

            void Place(Vector3 point)
            {
                point.y = arenaCenter.y;
                for (int i = 0; i < count; i++)
                    if (Vector3.ProjectOnPlane(point - plannedAshColumns[i], Vector3.up).sqrMagnitude < separation * separation)
                        return;
                if (!TryArenaGround(physics, point, arenaCenter.y, out var floor)) return;
                ashHitbox.transform.position = caster;
                if (ashHitbox.AreaHasCover(physics, floor + Vector3.up) ||
                    OpenAshRadialLanes(physics, floor, radius + .75f, arenaCenter.y) < 3) return;
                plannedAshColumns[count++] = floor;
            }
        }

        private int PlanAshPhaseColumns(PhysicsScene physics, ExpeditionScene arena, float radius, int seed)
        {
            const int side = 9;
            const float jitter = .15f;
            // Randomize and shuffle a staggered grid while keeping escape gaps between every pair of columns.
            float spacing = radius * 2 + 1.25f;
            float rowSpacing = spacing * Mathf.Sqrt(3) * .5f;
            var random = new System.Random(seed);
            var rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
            var origin = arena.BossSpawn.position + Offset(spacing * .5f);
            System.Span<int> cells = stackalloc int[side * side];
            for (int i = 0; i < cells.Length; i++) cells[i] = i;

            int count = 0;
            for (int remaining = cells.Length; remaining > 0 && count < AshPhaseColumnCapacity; remaining--)
            {
                int pick = random.Next(remaining);
                int row = cells[pick] / side - side / 2;
                int column = cells[pick] % side - side / 2;
                cells[pick] = cells[remaining - 1];
                var cell = new Vector3((column + (row & 1) * .5f) * spacing, 0, row * rowSpacing);
                var point = origin + rotation * (cell + Offset(jitter));
                if (!arena.IsInsideArena(point, radius + .5f) || !TryArenaGround(physics, point, origin.y, out var floor) ||
                    OpenAshRadialLanes(physics, floor, radius + .75f, origin.y) < 3) continue;
                plannedAshColumns[count++] = floor;
            }
            return count;

            Vector3 Offset(float range) => new Vector3((float)(random.NextDouble() * 2 - 1) * range, 0,
                (float)(random.NextDouble() * 2 - 1) * range);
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
            if (action == BossPattern.AshCut)
            {
                for (int wave = 0; wave < AshCutWaveCount; wave++)
                {
                    var rotation = AshCutRotation(MotionRotation, wave);
                    var destination = wave == 0 ? MotionDestination : AshCutDestination(MotionOrigin, rotation, move.Travel);
                    AddAshVolume(ElementalShape.Wave, MotionOrigin, destination, new Vector2(move.Width, .85f), start, active, rotation);
                }
            }
            else if (action == BossPattern.Overhead)
            {
                AddAshVolume(ElementalShape.Wave, MotionOrigin, MotionDestination, new Vector2(move.Width, .85f), start,
                    CombatRules.Ticks(Ash.DescentWave.Timing.Active, Runner.DeltaTime));
            }
            else if (action == BossPattern.AshBlast)
                AddAshVolume(ElementalShape.Disc, MotionOrigin, MotionOrigin, Vector2.one * Attack.Range * 2, start, active);
            else if (action == BossPattern.AshEruption)
            {
                var first = plannedAshColumns[0];
                AddAshVolume(ElementalShape.Column, first, first, Vector2.one * Attack.Range * 2, start, active);
                for (int i = 1; i < plannedAshColumnCount; i++) AshColumnCenters.Set(i - 1, plannedAshColumns[i]);
                AshVolumeCount = plannedAshColumnCount;
                plannedAshColumnCount = 0;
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

        private void AddAshVolume(ElementalShape shape, Vector3 from, Vector3 to, Vector2 size, int start, int duration,
            Quaternion? rotation = null)
        {
            AshVolumes.Set(AshVolumeCount++, new ElementalVolume
            {
                Shape = shape, Origin = from, Destination = to, Rotation = rotation ?? MotionRotation, Size = size,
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
            ClearAshPhaseColumns();
            Target = null;
            AshStrafeDirection = 0;
            Enter(BossState.Overloaded);
            return true;
        }

        private void ResolveAshPhaseColumns()
        {
            var eruption = Ash.Move(BossPattern.AshEruption).Attack;
            int tick = Runner.Tick.Raw;
            float delta = Runner.DeltaTime;
            if (AshPhaseColumnCooldown.ExpiredOrNotRunning(Runner) &&
                (ActionPattern != BossPattern.AshEruption || AshVolumeCount == 0))
            {
                var session = TrialSession.Active;
                if (session == null || session.Boss != this || session.SceneContext == null) return;
                int seed = (int)(TacticalRoll(197) * 16777216);
                AshPhaseColumnCount = PlanAshPhaseColumns(Runner.GetPhysicsScene(), session.SceneContext, eruption.Range, seed);
                AshPhaseColumnWarningTick = tick;
                for (int i = 0; i < AshPhaseColumnCount; i++) AshPhaseColumnCenters.Set(i, plannedAshColumns[i]);
                terrainHitbox.BeginStrike();
                int end = AshPhaseColumnCount > 0 ? AshPhaseColumn(AshPhaseColumnCount - 1, eruption, delta).EndTick : tick;
                AshPhaseColumnCooldown = TickTimer.CreateFromTicks(Runner, end - tick + CombatRules.Ticks(AshPhaseColumnPause, delta));
            }

            for (int i = 0; i < AshPhaseColumnCount; i++)
                AshPhaseColumn(i, eruption, delta).Resolve(terrainHitbox, eruption, tick);
        }

        private void RepositionAsh()
        {
            if (!LivingTarget() || AshVolumeCount > 0 || AshHeat >= Ash.HeatLimit) return;
            AshStrafeDirection = TacticalRoll(31) < .5f ? -1 : 1;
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
            MoveWithDetour(Vector3.Cross(Vector3.up, radial) * AshStrafeDirection, Ash.StrafeSpeed * Aggression.MoveMultiplier);
        }
    }
}
