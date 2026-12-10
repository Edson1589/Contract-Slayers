using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        public const int AshVolumeCapacity = 50;
        internal const int AshPhaseColumnCapacity = AshVolumeCapacity;
        internal const int AshCutWaveCount = 10;
        internal const int AshTrailLaneCount = 3;
        internal const int AshTrailPatches = 4;
        internal const int AshBlastCapacity = 10;
        internal const int MinimumAshColumns = 40;
        private const int MinimumAshBlasts = 6;
        internal const float AshExtraBlastRadius = 2.65f;
        private const float AshCutStartDistance = 3.05f;
        private const float AshCutDepth = 1.05f;
        private static readonly float[] RushHeadings = { 0, -35, 35, -70, 70, -115, 115, 180 };
        [Networked, Capacity(AshTrailLaneCount * AshTrailPatches)] private NetworkArray<ElementalVolume> AshVolumes => default;
        [Networked, Capacity(AshVolumeCapacity - 1)] private NetworkArray<Vector3> AshColumnCenters => default;
        [Networked] public int AshVolumeCount { get; private set; }
        [Networked, Capacity(AshPhaseColumnCapacity)] private NetworkArray<Vector3> AshPhaseColumnCenters => default;
        [Networked] internal int AshPhaseColumnCount { get; private set; }
        [Networked] private int AshPhaseColumnWarningTick { get; set; }
        [Networked] private bool AshPhaseColumnsFromCast { get; set; }
        [Networked] private TickTimer AshPhaseColumnCooldown { get; set; }
        [Networked] public float AshHeat { get; private set; }
        [Networked] public bool AshRushParried { get; private set; }
        [Networked] public int AshHeavyImpactTick { get; private set; }
        private readonly Vector3[] plannedAshGroundPoints = new Vector3[AshVolumeCapacity];
        private readonly Vector3[] plannedAshLaneEnds = new Vector3[AshCutWaveCount];
        private int plannedAshGroundCount;
        private Vector3 plannedAshRushEnd;
        private Quaternion plannedAshRushFacing;
        private AshGuardianCombat Ash => definition.Ash;
        public float AshHeatFraction => IsAshGuardian ? Mathf.Clamp01(AshHeat / Mathf.Max(1, Ash.HeatLimit)) : 0;
        internal float AshPhaseIgnitionSeconds => definition.TransitionDuration * Ash.PhaseIgnitionFraction;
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

        internal ActionTiming AshPhaseColumnTiming => AshPhaseColumnsFromCast
            ? TimingFor(BossPattern.AshEruption)
            : Ash.Move(BossPattern.AshEruption).Attack.Timing;

        internal ElementalVolume AshPhaseColumn(int index, float radius, ActionTiming timing, float delta) =>
            PhaseColumnVolume(AshPhaseColumnCenters[index], radius, timing, AshPhaseColumnWarningTick, index, Phase, delta);

        private static ElementalVolume PhaseColumnVolume(Vector3 center, float radius, ActionTiming timing, int warningTick,
            int index, int phase, float delta)
        {
            int stagger = phase == 2 ? index * CombatRules.Ticks(.1f, delta) : index / 2 * CombatRules.Ticks(.28f, delta);
            int start = warningTick + CombatRules.Ticks(timing.Windup, delta) + stagger;
            return new ElementalVolume
            {
                Shape = ElementalShape.Column, Origin = center, Destination = center, Rotation = Quaternion.identity,
                Size = Vector2.one * radius * 2, StartTick = start, EndTick = start + CombatRules.Ticks(timing.Active, delta)
            };
        }

        private void ClearAshPhaseColumns()
        {
            AshPhaseColumnCount = 0;
            AshPhaseColumnsFromCast = false;
            AshPhaseColumnCooldown = TickTimer.None;
        }

        private void RestoreAshCombat()
        {
            AshVolumeCount = 0;
            AshHeat = 0;
            AshRushParried = false;
            AshHeavyImpactTick = 0;
        }

        private bool AshMoveHasEscape(AshGuardianMove move)
        {
            var physics = Runner.GetPhysicsScene();
            switch (move.Pattern)
            {
                case BossPattern.AshEruption:
                {
                    int wanted = AshGuardianCombat.BatchCount(TacticalRoll(187), MinimumAshColumns, AshVolumeCapacity);
                    plannedAshGroundCount = PlanAshGroundHazards(physics, BeastArena(), move.Attack.Range, wanted, AshSeed(193));
                    return plannedAshGroundCount == wanted;
                }
                case BossPattern.AshBlast:
                {
                    if (OpenAshRadialLanes(transform.position, move.Attack.Range + .85f) < 3) return false;
                    int wanted = AshGuardianCombat.BatchCount(TacticalRoll(191), MinimumAshBlasts, AshBlastCapacity) - 1;
                    plannedAshGroundCount = PlanAshGroundHazards(physics, BeastArena(), AshExtraBlastRadius, wanted, AshSeed(195),
                        move.Attack.Range + AshExtraBlastRadius + .8f);
                    return plannedAshGroundCount >= MinimumAshBlasts - 1;
                }
                case BossPattern.BurningRush:
                    return PlanAshRush(physics, BeastArena(), move, Target.transform.position);
                case BossPattern.AshCut:
                case BossPattern.BurningTrail:
                    return PlanAshLanes(physics, BeastArena(), move);
                case BossPattern.Overhead:
                    return HasAshTravelExit(move, transform.forward);
                default:
                    return true;
            }
        }

        private bool PlanAshRush(PhysicsScene physics, ExpeditionScene arena, AshGuardianMove move, Vector3 target)
        {
            if (arena == null) return false;
            var origin = transform.position;
            var offset = Vector3.ProjectOnPlane(target - origin, Vector3.up);
            var facing = offset.sqrMagnitude > .001f ? Quaternion.LookRotation(offset) : transform.rotation;
            float travel = Mathf.Clamp(offset.magnitude + .85f, 4, move.Travel);
            foreach (float angle in RushHeadings)
            {
                var rotation = facing * Quaternion.Euler(0, angle, 0);
                var direction = rotation * Vector3.forward;
                var end = ClipBossDestination(physics, origin + direction * travel, direction, out _);
                var side = rotation * Vector3.right * (move.Width * .5f + .8f);
                if ((end - origin).sqrMagnitude < 4 || !arena.IsInsideArena(end, .35f) ||
                    !TryArenaGround(physics, end, arena.BossSpawn.position.y, out _) ||
                    !HasAshLaneExit(physics, origin, end, side)) continue;
                plannedAshRushEnd = end;
                plannedAshRushFacing = rotation;
                return true;
            }
            return false;
        }

        private bool HasAshTravelExit(AshGuardianMove move, Vector3 direction)
        {
            var destination = ClipBossDestination(transform.position + direction * move.Travel);
            if ((destination - transform.position).sqrMagnitude < 4 || !TryArenaGround(destination, out _)) return false;
            var side = Vector3.Cross(Vector3.up, direction) * (move.Width * .5f + .8f);
            return HasAshLaneExit(Runner.GetPhysicsScene(), transform.position, destination, side);
        }

        private bool PlanAshLanes(PhysicsScene physics, ExpeditionScene arena, AshGuardianMove move)
        {
            if (arena == null) return false;
            bool radial = move.Pattern == BossPattern.AshCut;
            int lanes = radial ? AshCutWaveCount : AshTrailLaneCount;
            float floorHeight = arena.BossSpawn.position.y;
            var origin = transform.position;
            origin.y = floorHeight;
            bool escape = false;
            for (int lane = 0; lane < lanes; lane++)
            {
                var rotation = radial ? AshCutRotation(transform.rotation, lane) : AshTrailRotation(transform.rotation, lane);
                var direction = rotation * Vector3.forward;
                var start = radial ? origin + direction * AshCutStartDistance : origin;
                var end = ClipBossDestination(physics, origin + direction * move.Travel, direction, out _);
                end.y = floorHeight;
                if (Vector3.Dot(end - start, direction) < 2 || !arena.IsInsideArena(end, .35f) ||
                    !TryArenaGround(physics, end, floorHeight, out _)) return false;
                plannedAshLaneEnds[lane] = end;

                if (radial && !escape)
                {
                    // Between adjacent waves, leave room for a hunter outside both swept boxes.
                    const float halfSector = 180f / AshCutWaveCount;
                    float gapDistance = (move.Width * .5f + .55f) / Mathf.Sin(halfSector * Mathf.Deg2Rad);
                    var gap = origin + (rotation * Quaternion.Euler(0, halfSector, 0) * Vector3.forward) * gapDistance;
                    ashHitbox.transform.position = origin;
                    escape = arena.IsInsideArena(gap, .35f) && TryArenaGround(physics, gap, floorHeight, out var floor) &&
                        !ashHitbox.AreaHasCover(physics, floor + Vector3.up);
                }
                else if (!radial && lane != 0)
                {
                    float side = (lane == 1 ? -1 : 1) * (move.Width * .5f + .8f);
                    escape |= HasAshLaneSide(physics, origin, end, rotation * Vector3.right * side);
                }
            }
            return escape;
        }

        private static Quaternion AshCutRotation(Quaternion facing, int wave) =>
            facing * Quaternion.Euler(0, wave * (360f / AshCutWaveCount), 0);

        private static Quaternion AshTrailRotation(Quaternion facing, int lane) =>
            facing * Quaternion.Euler(0, lane == 1 ? -38 : lane == 2 ? 38 : 0, 0);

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

        private int AshSeed(int salt) => (int)(TacticalRoll(salt) * 16777216);

        private int PlanAshGroundHazards(PhysicsScene physics, ExpeditionScene arena, float radius, int wanted, int seed,
            float exclusionRadius = 0)
        {
            if (arena == null) return 0;
            const int side = 13;
            const float jitter = .015f;
            // Align the hex rows with the patio so the outer rows fit without closing the entry route.
            var inward = FlatDirection(arena.HunterSpawn.position, arena.Threshold.bounds.center);
            if (inward == Vector3.zero) return 0;
            var across = Vector3.Cross(Vector3.up, inward);
            float spacing = Mathf.Max(Ash.EruptionSpacing, radius * 2 + .88f);
            float rowSpacing = spacing * Mathf.Sqrt(3) * .5f;
            var random = new System.Random(seed);
            bool aroundBlast = exclusionRadius > 0;
            var rotation = Quaternion.LookRotation(inward) * Quaternion.Euler(0, aroundBlast ? 0 : 30, 0);
            // Wider blast discs fit around the central detonation when the rows start farther toward the entry.
            float rowOffset = aroundBlast ? 4f : 1.55f;
            var origin = arena.BossSpawn.position + across * Mathf.Lerp(-.65f, .65f, (float)random.NextDouble()) -
                inward * Mathf.Lerp(rowOffset - .25f, rowOffset + .25f, (float)random.NextDouble());
            System.Span<int> cells = stackalloc int[side * side];
            for (int i = 0; i < cells.Length; i++) cells[i] = i;

            int count = 0;
            var caster = transform.position;
            caster.y = origin.y;
            int minimumExits = aroundBlast ? 8 : 3;
            float exclusionSquared = exclusionRadius * exclusionRadius;
            for (int remaining = cells.Length; remaining > 0 && count < wanted; remaining--)
            {
                int pick = random.Next(remaining);
                int row = cells[pick] / side - side / 2;
                int column = cells[pick] % side - side / 2;
                cells[pick] = cells[remaining - 1];
                var cell = new Vector3((column + (row & 1) * .5f) * spacing, 0, row * rowSpacing);
                var point = origin + rotation * (cell + Offset(jitter));
                if ((point - caster).sqrMagnitude < exclusionSquared ||
                    !arena.IsInsideArena(point, radius + .5f) || !TryArenaGround(physics, point, origin.y, out var floor) ||
                    OpenAshRadialLanes(physics, floor, radius + .75f, origin.y) < minimumExits) continue;
                plannedAshGroundPoints[count++] = floor;
            }
            return count;

            Vector3 Offset(float range) => new Vector3((float)(random.NextDouble() * 2 - 1) * range, 0,
                (float)(random.NextDouble() * 2 - 1) * range);
        }

        private void PrepareAshStrike()
        {
            MotionOrigin = MotionDestination = GroundPosition(transform.position);
            MotionRotation = transform.rotation;
            AshVolumeCount = 0;
            ashHitbox.BeginStrike();
            var action = ActionPattern;
            var move = Ash.Move(action);
            if (move == null) return;
            int start = StartedTick + CombatRules.Ticks(AttackTiming.Windup, Runner.DeltaTime);
            int active = CombatRules.Ticks(AttackTiming.Active, Runner.DeltaTime);
            switch (action)
            {
                case BossPattern.BurningRush:
                    transform.rotation = MotionRotation = plannedAshRushFacing;
                    MotionDestination = GroundPosition(plannedAshRushEnd);
                    break;
                case BossPattern.AshCut:
                    for (int wave = 0; wave < AshCutWaveCount; wave++)
                    {
                        var rotation = AshCutRotation(MotionRotation, wave);
                        var from = MotionOrigin + rotation * Vector3.forward * AshCutStartDistance;
                        AddAshVolume(ElementalShape.Wave, from, plannedAshLaneEnds[wave],
                            new Vector2(move.Width, AshCutDepth), start, active, rotation);
                    }
                    break;
                case BossPattern.Overhead:
                    MotionDestination = GroundPosition(ClipBossDestination(MotionOrigin + transform.forward * move.Travel));
                    AddAshVolume(ElementalShape.Wave, MotionOrigin, MotionDestination, new Vector2(move.Width, .85f), start,
                        CombatRules.Ticks(Ash.DescentWave.Timing.Active, Runner.DeltaTime));
                    break;
                case BossPattern.AshBlast:
                    AddAshVolume(ElementalShape.Disc, MotionOrigin, MotionOrigin, Vector2.one * Attack.Range * 2, start, active);
                    for (int i = 0; i < plannedAshGroundCount; i++)
                    {
                        var center = plannedAshGroundPoints[i];
                        AddAshVolume(ElementalShape.Disc, center, center, Vector2.one * AshExtraBlastRadius * 2, start, active);
                    }
                    break;
                case BossPattern.AshEruption:
                    if (Phase == 2)
                    {
                        // Ambient columns and staggered casts share the field and its hit registry.
                        StartAshPhaseColumns(plannedAshGroundCount, true);
                        break;
                    }
                    var first = plannedAshGroundPoints[0];
                    AddAshVolume(ElementalShape.Column, first, first, Vector2.one * Attack.Range * 2, start, active);
                    for (int i = 1; i < plannedAshGroundCount; i++) AshColumnCenters.Set(i - 1, plannedAshGroundPoints[i]);
                    AshVolumeCount = plannedAshGroundCount;
                    break;
                case BossPattern.BurningTrail:
                    MotionDestination = plannedAshLaneEnds[0];
                    AddAshTrail(move, start, active);
                    break;
            }
        }

        private void AddAshTrail(AshGuardianMove move, int start, int active)
        {
            int warning = CombatRules.Ticks(Ash.TrailWarning, Runner.DeltaTime);
            int duration = CombatRules.Ticks(Ash.TrailDuration, Runner.DeltaTime);
            int spread = Mathf.Max(0, active - warning);
            for (int lane = 0; lane < AshTrailLaneCount; lane++)
            {
                var rotation = AshTrailRotation(MotionRotation, lane);
                var end = plannedAshLaneEnds[lane];
                var size = new Vector2(move.Width, Vector3.Distance(MotionOrigin, end) / AshTrailPatches);
                for (int patch = 0; patch < AshTrailPatches; patch++)
                {
                    var center = Vector3.Lerp(MotionOrigin, end, (patch + .5f) / AshTrailPatches);
                    int impact = start + warning + patch * spread / (AshTrailPatches - 1);
                    AddAshVolume(ElementalShape.Trail, center, center, size, impact, duration, rotation);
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
            int windup = CombatRules.Ticks(AttackTiming.Windup, Runner.DeltaTime);
            int active = CombatRules.Ticks(AttackTiming.Active, Runner.DeltaTime);
            return Mathf.Clamp01((float)(elapsed - windup + 1) / active);
        }

        private void ResolveAshCombat()
        {
            var action = ActionPattern;
            if (State == BossState.Attacking)
            {
                bool first = ElapsedTicks == CombatRules.Ticks(AttackTiming.Windup, Runner.DeltaTime);
                if (first)
                {
                    if (action != BossPattern.BurningRush || Step == 0)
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

        private float AshHazardRecovery()
        {
            if (ActionPattern is not (BossPattern.Overhead or BossPattern.BurningTrail)) return 0;
            float delta = Runner.DeltaTime;
            int active = CombatRules.Ticks(AttackTiming.Active, delta);
            int lastImpact = ActionPattern == BossPattern.Overhead ? CombatRules.Ticks(Ash.DescentWave.Timing.Active, delta) :
                Mathf.Max(CombatRules.Ticks(Ash.TrailWarning, delta), active) + CombatRules.Ticks(Ash.TrailDuration, delta);
            return Mathf.Max(0, lastImpact - active) * delta;
        }

        private bool BeginAshOverload()
        {
            if (AshHeat < Ash.HeatLimit || AshVolumeCount != 0 || AshPhaseColumnsFromCast && AshPhaseColumnCount > 0) return false;
            ClearAshPhaseColumns();
            Target = null;
            Enter(BossState.Overloaded);
            ScheduleArenaHazards();
            return true;
        }

        private void ResolveAshPhaseColumns()
        {
            var eruption = Ash.Move(BossPattern.AshEruption).Attack;
            int tick = Runner.Tick.Raw;
            float delta = Runner.DeltaTime;
            var timing = AshPhaseColumnTiming;
            if (AshPhaseColumnCount > 0 && tick >= AshPhaseColumn(AshPhaseColumnCount - 1, eruption.Range, timing, delta).EndTick)
            {
                AshPhaseColumnCount = 0;
                AshPhaseColumnsFromCast = false;
            }
            if (AshHeat < Ash.HeatLimit && AshPhaseColumnCount == 0 && ArenaHazardReady(AshPhaseColumnCooldown) && BeastArena() is { } arena)
            {
                int wanted = AshGuardianCombat.BatchCount(TacticalRoll(199), MinimumAshColumns, AshPhaseColumnCapacity);
                int count = PlanAshGroundHazards(Runner.GetPhysicsScene(), arena, eruption.Range, wanted, AshSeed(197));
                if (count == wanted) StartAshPhaseColumns(count, false);
                else AshPhaseColumnCooldown = NextArenaHazard(tick);
                timing = eruption.Timing;
            }

            for (int i = 0; i < AshPhaseColumnCount; i++)
                AshPhaseColumn(i, eruption.Range, timing, delta).Resolve(terrainHitbox, eruption, tick);
        }

        private void StartAshPhaseColumns(int count, bool fromCast)
        {
            AshPhaseColumnCount = count;
            AshPhaseColumnsFromCast = fromCast;
            AshPhaseColumnWarningTick = Runner.Tick.Raw;
            for (int i = 0; i < count; i++) AshPhaseColumnCenters.Set(i, plannedAshGroundPoints[i]);
            terrainHitbox.BeginStrike();
            float radius = Ash.Move(BossPattern.AshEruption).Attack.Range;
            AshPhaseColumnCooldown = NextArenaHazard(AshPhaseColumn(count - 1, radius, AshPhaseColumnTiming, Runner.DeltaTime).EndTick);
        }

    }
}
