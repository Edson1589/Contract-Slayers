using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [SerializeField] private BoxCollider monolithCore;
        [Networked] public TickTimer CoreExposure { get; private set; }
        [Networked] private TemporaryArmor MonolithArmor { get; set; }
        [Networked] public int MonolithHazardCount { get; private set; }
        [Networked, Capacity(MonolithCombat.HazardCapacity)] public NetworkArray<MonolithHazard> MonolithHazards => default;
        [Networked] internal int MonolithColumnCount { get; private set; }
        [Networked] private int MonolithFirstColumnTick { get; set; }
        [Networked] private int MonolithColumnIntervalTicks { get; set; }
        [Networked] private TickTimer MonolithPhaseColumnsReady { get; set; }
        [Networked, Capacity(MonolithCombat.PillarCapacity)] private NetworkArray<Vector3> MonolithColumnCenters => default;
        [Networked, Capacity(MonolithCombat.PillarCapacity)] private NetworkArray<NetworkId> MonolithPillars => default;
        [Networked, Capacity(MonolithCombat.SummonCapacity)] private NetworkArray<NetworkId> MonolithSummons => default;
        [Networked] internal float MonolithBeamLength { get; private set; }

        private readonly Collider[] monolithOverlaps = new Collider[24];
        private readonly Vector3[] plannedMonolithThrows = new Vector3[MonolithCombat.RocksPerVolley];
        private readonly Vector3[] plannedMonolithColumns = new Vector3[MonolithCombat.PillarCapacity];
        private readonly Vector3[] occupiedMonolithColumns = new Vector3[MonolithCombat.PillarCapacity];
        private readonly float[] plannedMonolithFractures = new float[MonolithCombat.FractureDirections];
        public bool IsMonolith => definition.IsMonolith;
        public bool StoneArmored => IsMonolith && MonolithArmor.Active(Runner);
        public float StoneArmorIntegrity => MonolithArmor.Integrity;
        internal int StoneArmorEndTick => MonolithArmor.Expiry.TargetTick.GetValueOrDefault();
        public int StoneArmorBrokenTick => MonolithArmor.BreakTick;
        public Vector3 StoneArmorBreakPosition => MonolithArmor.BreakPoint;
        internal override BoxCollider ActiveWeakPoint => (IsMonolith || IsSovereign) && CoreExposed ? monolithCore : null;
        public Vector3 MonolithCoreCenter => monolithCore.transform.TransformPoint(monolithCore.center);
        internal bool MonolithCoreVisuallyExposed => VisualState == BossState.Recovery && CoreExposure.TargetTick is int end &&
            VisualElapsedTicks < end - StartedTick;
        private MonolithCombat Monolith => definition.Monolith;
        public float MonolithWaveArc => Pattern == BossPattern.SectorStomp ? Monolith.SectorArc : 360;

        public AttackDefinition MonolithHazardAttack(MonolithHazardKind kind) => kind switch
        {
            MonolithHazardKind.Impact => Monolith.Throw,
            MonolithHazardKind.Pillar => Monolith.Columns,
            MonolithHazardKind.Fracture => Monolith.Fracture,
            _ => Monolith.GraniteRock
        };

        private void PrepareMonolithStrike()
        {
            ClearMonolithHazards();
            int impact = Runner.Tick.Raw + CombatRules.Ticks(AttackTiming.Windup, Runner.DeltaTime);
            switch (ActionPattern)
            {
                case BossPattern.MonolithThrow:
                    var facingTarget = FlatDirection(MotionOrigin, Target.transform.position);
                    if (Step > 0 && facingTarget != Vector3.zero)
                        MotionRotation = transform.rotation = Quaternion.RotateTowards(MotionRotation, Quaternion.LookRotation(facingTarget), 22);
                    if (PlanMonolithThrow(Runner.GetPhysicsScene(), BeastArena(), Target.transform.position))
                        foreach (var destination in plannedMonolithThrows)
                            AddMonolithHazard(MonolithHazardKind.Impact, destination, Quaternion.identity, Monolith.Throw.Range * 2, 0, impact);
                    break;
                case BossPattern.MonolithColumns:
                    BeginMonolithColumns(PlanMonolithColumnBatch(BeastArena(), false), impact, 0);
                    break;
                case BossPattern.EarthFracture:
                    if (!PlanMonolithFractures(Runner.GetPhysicsScene(), BeastArena(), MotionOrigin, MotionRotation)) break;
                    for (int i = 0; i < MonolithCombat.FractureDirections; i++)
                    {
                        var facing = MonolithFractureFacing(MotionRotation, i);
                        float reach = plannedMonolithFractures[i];
                        Vector3 center = MotionOrigin + facing * Vector3.forward * ((reach + MonolithCombat.FractureStart) * .5f);
                        AddMonolithHazard(MonolithHazardKind.Fracture, center, facing, Monolith.FractureWidth,
                            reach - MonolithCombat.FractureStart, impact);
                    }
                    break;
                case BossPattern.Punch when Pattern == BossPattern.GraniteLine:
                    int first = impact + CombatRules.Ticks(Monolith.GraniteRock.Timing.Windup, Runner.DeltaTime);
                    for (int i = 0; i < Mathf.Clamp(Monolith.GraniteCount, 2, 4); i++)
                    {
                        Vector3 point = MotionOrigin + MotionRotation * Vector3.forward * (2.55f + i * Monolith.GraniteSpacing);
                        if (!BeastFloor(point, out var ground)) break;
                        AddMonolithHazard(MonolithHazardKind.Granite, ground, MotionRotation, Monolith.GraniteRock.Range * 2, 0,
                            first + CombatRules.Ticks(i * Monolith.GraniteInterval, Runner.DeltaTime));
                    }
                    break;
            }
        }

        private void AddMonolithHazard(MonolithHazardKind kind, Vector3 center, Quaternion rotation, float width, float length, int impact)
        {
            if (MonolithHazardCount >= MonolithHazards.Length) return;
            if (MonolithHazardCount == 0) terrainHitbox.BeginStrike();
            MonolithHazards.Set(MonolithHazardCount++, MonolithVolume(kind, center, rotation, width, length, impact, Runner.DeltaTime));
        }

        internal float MonolithHazardWarning(MonolithHazardKind kind) => kind switch
        {
            MonolithHazardKind.Impact => TimingFor(BossPattern.MonolithThrow).Windup,
            MonolithHazardKind.Pillar => TimingFor(BossPattern.MonolithColumns).Windup,
            MonolithHazardKind.Fracture => TimingFor(BossPattern.EarthFracture).Windup,
            _ => Monolith.GraniteRock.Timing.Windup
        };

        private MonolithHazard MonolithVolume(MonolithHazardKind kind, Vector3 center, Quaternion rotation,
            float width, float length, int impact, float delta) =>
            new()
            {
                Kind = kind,
                Volume = new ElementalVolume
                {
                    Origin = center, Destination = center, Rotation = rotation, Size = new Vector2(width, length),
                    Shape = length > 0 ? ElementalShape.Box : kind == MonolithHazardKind.Pillar ? ElementalShape.Column : ElementalShape.Disc,
                    StartTick = impact, EndTick = impact + CombatRules.Ticks(MonolithHazardAttack(kind).Timing.Active, delta)
                }
            };

        private bool MonolithGround(PhysicsScene physics, ExpeditionScene arena, Vector3 point, float margin, out Vector3 ground)
        {
            ground = default;
            return arena.IsInsideArena(point, margin) && BeastFloor(physics, point, arena.BossSpawn.position.y, out ground);
        }

        private bool PlanMonolithThrow(PhysicsScene physics, ExpeditionScene arena, Vector3 target)
        {
            if (arena == null) return false;
            // Keep one vertex on the hunter, shifting the whole triangle inward when the footprint hits a wall.
            Vector3 interior = arena.BossSpawn.position;
            Vector3 inward = Vector3.ProjectOnPlane(interior - target, Vector3.up);
            Quaternion facing = inward.sqrMagnitude > .01f ? Quaternion.LookRotation(inward) : arena.BossSpawn.rotation;
            float spacing = Monolith.Throw.Range * 2 + .85f;
            for (int offset = 0; offset <= 4; offset++)
            {
                Vector3 anchor = Vector3.Lerp(target, interior, offset * .25f);
                if (!MonolithGround(physics, arena, anchor, Monolith.Throw.Range, out plannedMonolithThrows[0])) continue;
                for (int side = 0; side < 6; side++)
                {
                    var heading = facing * Quaternion.Euler(0, side * 60, 0);
                    Vector3 left = anchor + heading * Quaternion.Euler(0, -30, 0) * Vector3.forward * spacing;
                    Vector3 right = anchor + heading * Quaternion.Euler(0, 30, 0) * Vector3.forward * spacing;
                    if (MonolithGround(physics, arena, left, Monolith.Throw.Range, out plannedMonolithThrows[1]) &&
                        MonolithGround(physics, arena, right, Monolith.Throw.Range, out plannedMonolithThrows[2])) return true;
                }
            }
            return false;
        }

        private static Quaternion MonolithFractureFacing(Quaternion facing, int index) =>
            facing * Quaternion.Euler(0, (index + .5f) * (360f / MonolithCombat.FractureDirections), 0);

        private bool PlanMonolithFractures(PhysicsScene physics, ExpeditionScene arena, Vector3 origin, Quaternion rotation)
        {
            if (arena == null) return false;
            float halfWidth = Monolith.FractureWidth * .5f;
            float maxReach = MonolithCombat.FractureStart + Monolith.Fracture.Range;
            for (int i = 0; i < MonolithCombat.FractureDirections; i++)
            {
                var facing = MonolithFractureFacing(rotation, i);
                Vector3 forward = facing * Vector3.forward;
                float reach = MonolithSolidDistance(physics, origin + Vector3.up * .65f, forward, maxReach);
                while (reach >= 3.5f && !MonolithGround(physics, arena, origin + forward * reach, halfWidth, out _))
                    reach -= .5f;
                if (reach < 3.5f) return false;
                plannedMonolithFractures[i] = reach;
            }
            return true;
        }

        private int PlanMonolithColumns(PhysicsScene physics, ExpeditionScene arena, Vector3 caster, Vector3 focus,
            int wanted, int seed, int occupied, bool aimed)
        {
            const int side = 11;
            const float jitter = .15f;
            float spacing = Monolith.PillarSpacing + .45f;
            float rowSpacing = spacing * Mathf.Sqrt(3) * .5f;
            var random = new System.Random(seed);
            var rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
            Vector3 origin = Vector3.Lerp(arena.BossSpawn.position, arena.Threshold.bounds.center, .2f) + Offset(spacing * .5f);
            if (aimed) origin = Vector3.Lerp(origin, focus, .22f);
            System.Span<int> cells = stackalloc int[side * side];
            for (int i = 0; i < cells.Length; i++) cells[i] = i;
            int count = 0;
            if (aimed) Place(focus);
            // The shuffled hex grid leaves connected gaps between obstacles, including during a phase batch.
            for (int remaining = cells.Length; remaining > 0 && count < wanted; remaining--)
            {
                int pick = random.Next(remaining);
                int row = cells[pick] / side - side / 2;
                int column = cells[pick] % side - side / 2;
                cells[pick] = cells[remaining - 1];
                var cell = new Vector3((column + (row & 1) * .5f) * spacing, 0, row * rowSpacing);
                Place(origin + rotation * (cell + Offset(jitter)));
            }
            return count;

            void Place(Vector3 point)
            {
                if (!MonolithPillarGround(physics, arena, caster, point, out var ground) ||
                    !HasColumnGap(ground, occupiedMonolithColumns, occupied) ||
                    !HasColumnGap(ground, plannedMonolithColumns, count)) return;
                plannedMonolithColumns[count++] = ground;
            }

            Vector3 Offset(float range) => new((float)(random.NextDouble() * 2 - 1) * range, 0,
                (float)(random.NextDouble() * 2 - 1) * range);
        }

        private bool HasColumnGap(Vector3 ground, Vector3[] columns, int count)
        {
            for (int i = 0; i < count; i++)
                if ((columns[i] - ground).sqrMagnitude < Monolith.PillarSpacing * Monolith.PillarSpacing) return false;
            return true;
        }

        private bool MonolithPillarGround(PhysicsScene physics, ExpeditionScene arena, Vector3 caster, Vector3 point, out Vector3 ground)
        {
            if (!MonolithGround(physics, arena, point, Monolith.Columns.Range + .5f, out ground) ||
                (ground - caster).sqrMagnitude < 16) return false;
            var clearance = new Vector3(Monolith.PillarClearance, 1.68f, Monolith.PillarClearance);
            int count = physics.OverlapBox(ground + Vector3.up * 1.92f, clearance, monolithOverlaps,
                Quaternion.identity, MonolithCombat.SolidLayers, QueryTriggerInteraction.Ignore);
            if (count == monolithOverlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (monolithOverlaps[i].GetComponentInParent<Combatant>() == null &&
                    monolithOverlaps[i].GetComponentInParent<EncounterObstacle>() == null) return false;
            return true;
        }

        internal bool TryPillar(int index, out EncounterObstacle pillar)
        {
            pillar = null;
            return Runner.TryFindObject(MonolithPillars[index], out var obj) && obj.IsValid && obj.TryGetComponent(out pillar);
        }

        private int PillarLimit => Mathf.Clamp(Monolith.MaxPillars, MonolithCombat.MinColumns, MonolithCombat.PillarCapacity);

        private int PlanMonolithColumnBatch(ExpeditionScene arena, bool phase)
        {
            if (arena == null || Monolith.Pillars == null || Monolith.Pillars.Length == 0) return 0;
            int occupied = 0, free = 0;
            for (int i = 0; i < PillarLimit; i++)
                if (!TryPillar(i, out var pillar)) free++;
                else if (pillar.ProvidesCover) occupiedMonolithColumns[occupied++] = pillar.transform.position;
            int tick = Runner.Tick.Raw;
            int wanted = MonolithCombat.BatchCount(BossTacticsRules.Roll(tick, 0, DecisionSeed + 211),
                MonolithCombat.MinColumns, PillarLimit);
            wanted = Mathf.Min(free, wanted);
            if (wanted < MonolithCombat.MinColumns) return 0;
            int seed = (int)(BossTacticsRules.Roll(tick, 0, DecisionSeed + 223) * 16777216);
            return PlanMonolithColumns(Runner.GetPhysicsScene(), arena, transform.position,
                phase ? arena.BossSpawn.position : Target.transform.position, wanted, seed, occupied, !phase);
        }

        private void BeginMonolithColumns(int count, int impact, int interval)
        {
            if (count < MonolithCombat.MinColumns) return;
            for (int i = 0; i < count; i++) MonolithColumnCenters.Set(i, plannedMonolithColumns[i]);
            MonolithFirstColumnTick = impact;
            MonolithColumnIntervalTicks = interval;
            MonolithColumnCount = count;
            terrainHitbox.BeginStrike();
        }

        internal MonolithHazard MonolithColumn(int index, float delta) =>
            MonolithVolume(MonolithHazardKind.Pillar, MonolithColumnCenters[index], Quaternion.identity,
                Monolith.Columns.Range * 2, 0, MonolithCombat.ColumnImpactTick(MonolithFirstColumnTick, index, MonolithColumnIntervalTicks), delta);

        private int MonolithColumnsEndTick(float delta) => MonolithCombat.ColumnImpactTick(
            MonolithFirstColumnTick, MonolithColumnCount - 1, MonolithColumnIntervalTicks) +
            CombatRules.Ticks(Monolith.Columns.Timing.Active, delta);

        private void ResolveMonolithColumns(int tick)
        {
            float delta = Runner.DeltaTime;
            if (MonolithColumnCount > 0 && tick >= MonolithColumnsEndTick(delta) + CombatRules.Ticks(MonolithCombat.ColumnVisualTail, delta))
                MonolithColumnCount = 0;
            if (MonolithColumnCount == 0 && ArenaHazardReady(MonolithPhaseColumnsReady))
            {
                BeginMonolithColumns(PlanMonolithColumnBatch(BeastArena(), true),
                    tick + CombatRules.Ticks(MonolithHazardWarning(MonolithHazardKind.Pillar), delta),
                    CombatRules.Ticks(MonolithCombat.PhaseColumnInterval, delta));
                int end = MonolithColumnCount == 0 ? tick : MonolithColumnsEndTick(delta);
                MonolithPhaseColumnsReady = NextArenaHazard(end);
            }
            if (tick < MonolithFirstColumnTick || MonolithColumnCount == 0 || tick >= MonolithColumnsEndTick(delta)) return;
            for (int i = 0; i < MonolithColumnCount; i++)
            {
                var volume = MonolithColumn(i, delta).Volume;
                volume.Resolve(terrainHitbox, Monolith.Columns, tick);
                if (volume.StartTick == tick) SpawnMonolithPillar(volume.Origin);
            }
        }

        private void SpawnMonolithPillar(Vector3 point)
        {
            var physics = Runner.GetPhysicsScene();
            var arena = BeastArena();
            if (arena == null || !MonolithPillarGround(physics, arena, transform.position, point, out var ground)) return;
            int count = physics.OverlapCapsule(ground + Vector3.up * 1.05f, ground + Vector3.up * 2.65f,
                1.05f, monolithOverlaps, MonolithCombat.SolidLayers, QueryTriggerInteraction.Ignore);
            if (count == monolithOverlaps.Length) return;
            for (int i = 0; i < count; i++)
                if (monolithOverlaps[i].GetComponentInParent<Combatant>() != null) return;
            for (int i = 0; i < PillarLimit; i++)
            {
                if (TryPillar(i, out _)) continue;
                var prefab = Monolith.Pillars[(SequenceNumber + i) % Monolith.Pillars.Length];
                Runner.TrySpawn(prefab, out var obj, ground, Quaternion.Euler(0, (SequenceNumber * 47 + i * 71) % 360, 0),
                    onBeforeSpawned: (runner, spawned) => spawned.GetComponent<EncounterObstacle>().Initialize(runner, Object, Monolith.PillarLifetime));
                if (obj != null) MonolithPillars.Set(i, obj.Id);
                return;
            }
        }

        private void BreakMonolithPillars()
        {
            for (int i = 0; i < MonolithPillars.Length; i++)
                if (TryPillar(i, out var pillar) && pillar.ProvidesCover)
                {
                    var offset = pillar.transform.position - MotionOrigin;
                    if (offset.sqrMagnitude <= Mathf.Pow(Attack.Range + .55f, 2) &&
                        MonolithCombat.InSector(MotionRotation * Vector3.forward, offset, Attack.Arc))
                        pillar.Break(Monolith.DebrisLifetime);
                }
        }

        private void ResolveMonolithHazards()
        {
            int tick = Runner.Tick.Raw;
            for (int i = 0; i < MonolithHazardCount; i++)
            {
                var hazard = MonolithHazards[i];
                hazard.Volume.Resolve(terrainHitbox, MonolithHazardAttack(hazard.Kind), tick);
            }
            ResolveMonolithColumns(tick);
        }

        private bool ResolveMonolithAttack()
        {
            bool first = ElapsedTicks == CombatRules.Ticks(AttackTiming.Windup, Runner.DeltaTime);
            switch (ActionPattern)
            {
                case BossPattern.CoreBeam: ResolveMonolithBeam(); return true;
                case BossPattern.MonolithThrow:
                case BossPattern.MonolithColumns:
                case BossPattern.EarthFracture: return true;
                case BossPattern.LivingFragments:
                    if (first) SpawnMonolithFragments();
                    return true;
                case BossPattern.StoneArmor:
                    if (first)
                    {
                        var armor = MonolithArmor;
                        armor.Raise(Runner, Monolith.ArmorResistance, Monolith.ArmorDuration);
                        MonolithArmor = armor;
                    }
                    return true;
                case BossPattern.Sweep:
                    if (first) BreakMonolithPillars();
                    return false;
                default: return false;
            }
        }

        private int MonolithBeamElapsed => ElapsedTicks - CombatRules.Ticks(AttackTiming.Windup, Runner.DeltaTime);
        private int MonolithBeamDuration => CombatRules.Ticks(AttackTiming.Active, Runner.DeltaTime);

        private void RotateMonolithBeam() =>
            transform.rotation = MonolithCombat.BeamRotation(MotionRotation, MonolithBeamElapsed, MonolithBeamDuration);

        private void ResolveMonolithBeam()
        {
            int elapsed = MonolithBeamElapsed;
            int active = MonolithBeamDuration;
            int samples = elapsed == 0 ? 1 : Monolith.BeamSamples(active);
            var physics = Runner.GetPhysicsScene();
            for (int i = 1; i <= samples; i++)
            {
                float sample = Mathf.Lerp(Mathf.Max(0, elapsed - 1), elapsed, (float)i / samples);
                var rotation = MonolithCombat.BeamRotation(MotionRotation, sample, active);
                Vector3 chest = MonolithCombat.BeamOrigin(MotionOrigin, rotation);
                Vector3 direction = MonolithCombat.BeamDirection(rotation);
                float length = MonolithSolidDistance(physics, chest, direction, Monolith.Beam.Range);
                if (i == samples) MonolithBeamLength = length;
                if (length < .1f) continue;
                float horizontal = Vector3.ProjectOnPlane(direction * length, Vector3.up).magnitude;
                Vector3 center = chest + rotation * Vector3.forward * (horizontal * .5f);
                center.y = MotionOrigin.y;
                ashHitbox.transform.SetPositionAndRotation(center, rotation);
                ashHitbox.ResolveBeam(Attack, chest, new Vector2(2 * Monolith.BeamHalfWidth, horizontal));
            }
        }

        private float MonolithSolidDistance(PhysicsScene physics, Vector3 origin, Vector3 direction, float length)
        {
            int count = physics.Raycast(origin, direction, motionHits, length, MonolithCombat.SolidLayers, QueryTriggerInteraction.Ignore);
            if (count == motionHits.Length) return 0;
            for (int i = 0; i < count; i++)
                if (EncounterObstacle.BlocksPath(motionHits[i].collider)) length = Mathf.Min(length, motionHits[i].distance);
            return length;
        }

        private int FreeFragmentSlots()
        {
            int count = 0;
            for (int i = 0; i < Mathf.Clamp(Monolith.MaxFragments, 1, MonolithSummons.Length); i++)
                if (!Runner.TryFindObject(MonolithSummons[i], out var obj) || !obj.IsValid) count++;
            return count;
        }

        private void SpawnMonolithFragments()
        {
            var arena = BeastArena();
            int slots = FreeFragmentSlots();
            if (Monolith.FragmentPrefab == null || arena == null || slots == 0) return;
            int limit = MonolithCombat.BatchCount(TacticalRoll(227), 1, slots);
            var physics = Runner.GetPhysicsScene();
            var facing = MotionRotation * Quaternion.Euler(0, TacticalRoll(229) * 360, 0);
            int spawned = 0;
            int slot = 0;
            for (int i = 0; i < 12 && spawned < limit; i++)
            {
                Vector3 direction = facing * Quaternion.Euler(0, i % 3 * 120 + i / 3 * 30, 0) * Vector3.forward;
                if (!MonolithGround(physics, arena, MotionOrigin + direction * Monolith.FragmentSpawnDistance, .95f, out var point) &&
                    !MonolithGround(physics, arena, MotionOrigin + direction * Monolith.FragmentMinSpawnDistance, .95f, out point)) continue;
                while (slot < MonolithSummons.Length && Runner.TryFindObject(MonolithSummons[slot], out var existing) && existing.IsValid) slot++;
                if (slot >= MonolithSummons.Length) return;
                int ordinal = slot;
                Runner.TrySpawn(Monolith.FragmentPrefab, out var obj, point, Quaternion.LookRotation(-direction),
                    onBeforeSpawned: (runner, summon) => summon.GetComponent<EncounterSummon>().Initialize(
                        runner, Object, ordinal, Monolith.FragmentLifetime, .7f));
                if (obj == null) return;
                MonolithSummons.Set(slot++, obj.Id);
                spawned++;
            }
        }

        internal bool TryMonolithFragment(int index, out EncounterSummon fragment)
        {
            fragment = null;
            return Runner.TryFindObject(MonolithSummons[index], out var obj) && obj.IsValid && obj.TryGetComponent(out fragment);
        }

        // Each boss uses these existing snapshot slots for its own summons.
        internal HeathSummonExit MonolithFragmentExit(int index) => BeastSummonExits[index];

        internal void RecordMonolithFragmentExit(NetworkId id, Vector3 position, bool disintegrates) =>
            RecordSummonExit(MonolithSummons, id, position, disintegrates);

        internal void ApplyMonolithFragment(NetworkId id, Vector3 position)
        {
            if (!HasStateAuthority || !IsMonolith || !EncounterEnabled || AttemptFinished || State == BossState.PhaseTransition) return;
            float previousHealth = Health;
            Health = Monolith.HealthAfterFragment(Health, MaxHealth);
            RecordMonolithFragmentExit(id, position, Health <= previousHealth);
        }

        private void AbradeMonolithArmor(HitResolution hit, HunterController hunter, MeleeHitbox source)
        {
            if (!StoneArmored || hit.Damage <= 0) return;
            float wear = hit.PostureContribution +
                (hunter != null && hunter.IsHeavySword(source) ? Monolith.HeavyArmorBonus : 0);
            var armor = MonolithArmor;
            armor.Wear(wear, Runner.Tick.Raw, transform.position);
            MonolithArmor = armor;
        }

        private void ExpireMonolithArmor()
        {
            var armor = MonolithArmor;
            if (armor.Expire(Runner)) MonolithArmor = armor;
        }

        private void ClearMonolithHazards()
        {
            MonolithHazardCount = 0;
            MonolithBeamLength = 0;
            CoreExposure = TickTimer.None;
            if (monolithCore != null) monolithCore.enabled = false;
        }

        private void ClearMonolithColumns()
        {
            MonolithColumnCount = 0;
            MonolithPhaseColumnsReady = TickTimer.None;
        }

        private void ClearMonolithEncounter()
        {
            MonolithArmor = default;
            CoreExposure = TickTimer.None;
            for (int i = 0; i < MonolithPillars.Length; i++)
            {
                if (Runner.TryFindObject(MonolithPillars[i], out var obj) && obj.IsValid) Runner.Despawn(obj);
                MonolithPillars.Set(i, default);
            }
            for (int i = 0; i < MonolithSummons.Length; i++)
            {
                if (Runner.TryFindObject(MonolithSummons[i], out var obj) && obj.IsValid) Runner.Despawn(obj);
                MonolithSummons.Set(i, default);
                BeastSummonExits.Set(i, default);
            }
        }
    }
}
