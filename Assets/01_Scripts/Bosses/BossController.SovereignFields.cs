using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [Networked] internal RuinField RuinCastRain { get; private set; }
        [Networked] internal RuinField RuinPhaseRain { get; private set; }
        [Networked] internal RuinField RuinFractures { get; private set; }
        [Networked, Capacity(SovereignCombat.MeteorCapacity * 2)] private NetworkArray<Vector3> RuinRainSites => default;
        [Networked, Capacity(SovereignCombat.ObstacleCapacity)] private NetworkArray<Vector3> RuinFractureSites => default;
        [Networked] private Quaternion RuinFractureFacing { get; set; }
        [Networked] private TickTimer RuinNextPhaseRain { get; set; }
        [Networked] private TickTimer RuinNextPhaseFractures { get; set; }
        private readonly Vector3[] plannedRuinSites = new Vector3[SovereignCombat.MeteorCapacity];

        internal int RuinFieldWarning(RuinHazardKind kind, float delta) => CombatRules.Ticks(
            TimingFor(kind == RuinHazardKind.Fracture ? BossPattern.RuinFracture : BossPattern.RuinRain).Windup, delta);

        internal int RuinFieldActive(RuinHazardKind kind, float delta) => CombatRules.Ticks(
            kind == RuinHazardKind.Fracture ? Sovereign.Fracture.Timing.Active : .18f, delta);

        internal RuinHazard RuinFieldHazard(RuinField field, RuinHazardKind kind, int index, bool phase, float delta)
        {
            bool fracture = kind == RuinHazardKind.Fracture;
            int impact = field.Impact(index, CombatRules.Ticks(SovereignCombat.FieldInterval, delta));
            Vector3 point = fracture ? RuinFractureSites[index] :
                RuinRainSites[index + (phase ? SovereignCombat.MeteorCapacity : 0)];
            return new RuinHazard
            {
                Kind = kind, WarningTick = impact - RuinFieldWarning(kind, delta), Variant = index,
                Volume = new ElementalVolume
                {
                    Origin = point, Destination = point, Rotation = fracture ? RuinFractureFacing : Quaternion.identity,
                    Size = fracture ? SovereignCombat.FractureSize : new Vector2(Sovereign.Rain.Range, 0),
                    Shape = fracture ? ElementalShape.Box : ElementalShape.Disc,
                    StartTick = impact, EndTick = impact + RuinFieldActive(kind, delta)
                }
            };
        }

        private RuinField QueueRuinField(RuinHazardKind kind, int firstImpact, bool phase = false)
        {
            var arena = BeastArena();
            bool fracture = kind == RuinHazardKind.Fracture;
            int minimum = fracture ? 15 : SovereignCombat.MinMeteors;
            int capacity = fracture ? SovereignCombat.ObstacleCapacity : SovereignCombat.MeteorCapacity;
            int seed = RuinSeed(firstImpact, fracture ? 581 : phase ? 613 : 647);
            int wanted = new System.Random(seed).Next(minimum, capacity + 1);
            int count = PlanRuinSites(Runner.GetPhysicsScene(), arena, kind, wanted, seed, transform.position, out var facing);
            if (count < minimum) return default;

            var slots = fracture ? RuinFractureSites : RuinRainSites;
            int offset = phase && !fracture ? SovereignCombat.MeteorCapacity : 0;
            for (int i = 0; i < count; i++) slots.Set(offset + i, plannedRuinSites[i]);
            if (fracture) RuinFractureFacing = facing;
            return new RuinField { Count = count, FirstImpact = firstImpact };
        }

        private int RuinSeed(int tick, int salt) => unchecked(tick * 397 ^ DecisionSeed ^ salt);

        private int PlanRuinSites(PhysicsScene physics, ExpeditionScene arena, RuinHazardKind kind, int wanted, int seed,
            Vector3 caster, out Quaternion facing)
        {
            facing = Quaternion.identity;
            if (arena == null) return 0;
            bool fracture = kind == RuinHazardKind.Fracture;
            bool vortex = kind == RuinHazardKind.Vortex;
            float diameter = vortex ? Sovereign.Vortex.Range : Sovereign.Rain.Range;
            var random = new System.Random(seed);
            facing = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
            var shape = fracture ? SovereignCombat.FractureSize : Vector2.one * diameter;
            float across = fracture ? shape.x + 2.25f : vortex ? Sovereign.PullRadius + 1.4f : diameter + .9f;
            float along = fracture ? shape.y + 2.25f : across * .866f;
            var center = Vector3.Lerp(arena.BossSpawn.position, arena.Threshold.bounds.center, .15f) + Jitter(.72f);
            center.y = arena.BossSpawn.position.y;
            int columns = fracture ? 17 : 19;
            int rows = fracture || vortex ? 7 : 19;
            Span<int> cells = stackalloc int[columns * rows];
            for (int i = 0; i < cells.Length; i++) cells[i] = i;

            // The shuffled grid leaves connected gaps. Parallel crystal lines keep the gaps open at each end.
            int count = 0;
            for (int left = cells.Length; left > 0 && count < wanted; left--)
            {
                int pick = random.Next(left);
                int row = cells[pick] / columns - rows / 2;
                int column = cells[pick] % columns - columns / 2;
                cells[pick] = cells[left - 1];
                float stagger = fracture ? 0 : (row & 1) * .5f;
                var cell = new Vector3((column + stagger) * across, 0, row * along) + Jitter(.16f);
                var point = center + facing * cell;
                if (fracture && InsideRuinWall(caster, point, facing, 1.65f)) continue;
                if (RuinFieldFloor(physics, arena, point, facing, shape, kind, out var ground))
                    plannedRuinSites[count++] = ground;
            }
            return count;

            Vector3 Jitter(float size) => new((float)(random.NextDouble() * 2 - 1) * size, 0,
                (float)(random.NextDouble() * 2 - 1) * size);
        }

        private bool RuinFieldFloor(PhysicsScene physics, ExpeditionScene arena, Vector3 point, Quaternion facing,
            Vector2 shape, RuinHazardKind kind, out Vector3 ground)
        {
            ground = default;
            float height = arena.BossSpawn.position.y;
            if (!TryArenaGround(physics, point, height, out ground)) return false;
            var half = shape * .5f + Vector2.one * (kind == RuinHazardKind.Fracture ? .82f : .24f);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var corner = point + facing * new Vector3(half.x * x, 0, half.y * z);
                    if (!arena.IsInsideArena(corner) || !TryArenaGround(physics, corner, height, out _)) return false;
                }
            // Rain can land beside intact crystals. The damage resolver still checks cover.
            return RuinGroundIsClear(physics, ground, facing, kind == RuinHazardKind.Meteor ? Vector2.one * .23f : half);
        }

        private bool RuinGroundIsClear(PhysicsScene physics, Vector3 ground, Quaternion facing, Vector2 half) =>
            physics.OverlapBox(ground + Vector3.up * 1.21f, new Vector3(half.x, 1.05f, half.y), cryptOverlaps,
                facing, 1, QueryTriggerInteraction.Ignore) == 0;

        private static bool InsideRuinWall(Vector3 position, Vector3 center, Quaternion facing, float clearance)
        {
            var local = Quaternion.Inverse(facing) * (position - center);
            var half = SovereignCombat.FractureSize * .5f;
            return Mathf.Abs(local.x) < half.x + clearance && Mathf.Abs(local.z) < half.y + clearance;
        }

        private bool RuinWallIsClear(ElementalVolume volume)
        {
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var hunter) &&
                    InsideRuinWall(hunter.transform.position, volume.Origin, volume.Rotation, .55f)) return false;
            return !InsideRuinWall(transform.position, volume.Origin, volume.Rotation, 1.45f) &&
                RuinGroundIsClear(Runner.GetPhysicsScene(), volume.Origin, volume.Rotation, volume.Size * .5f);
        }

        private bool HasRuinWallField()
        {
            if (RuinFractures.Count > 0) return true;
            foreach (var id in RuinWalls)
                if (Runner.TryFindObject(id, out _)) return true;
            return false;
        }

        private bool CanQueueRuinFractures() => Sovereign.FracturePrefab != null && BeastArena() != null && !HasRuinWallField();

        private void ResolveRuinFields(int tick)
        {
            int interval = RuinTicks(SovereignCombat.FieldInterval);
            float delta = Runner.DeltaTime;
            bool castingFracture = InSequence && (Pattern is BossPattern.RuinFracture or BossPattern.RuinFractureChain);
            bool rainReady = RuinPhaseRain.Count == 0 && ArenaHazardReady(RuinNextPhaseRain);
            bool fracturesReady = !castingFracture && ArenaHazardReady(RuinNextPhaseFractures) && CanQueueRuinFractures();
            if (fracturesReady && (!rainReady || RuinNextPhaseFractures.TargetTick.GetValueOrDefault() < RuinNextPhaseRain.TargetTick.GetValueOrDefault()))
            {
                RuinFractures = QueueRuinField(RuinHazardKind.Fracture, tick + RuinFieldWarning(RuinHazardKind.Fracture, delta), true);
                int last = RuinFractures.Count == 0 ? tick : RuinFractures.LastImpact(interval) + RuinTicks(Sovereign.FractureLifetime);
                RuinNextPhaseFractures = NextArenaHazard(last + RuinTicks(2));
                if (RuinFractures.Count > 0 && RuinNextPhaseRain.TargetTick.GetValueOrDefault() < last)
                    RuinNextPhaseRain = NextArenaHazard(last);
            }
            else if (rainReady)
            {
                RuinPhaseRain = QueueRuinField(RuinHazardKind.Meteor, tick + RuinFieldWarning(RuinHazardKind.Meteor, delta), true);
                int last = RuinPhaseRain.Count == 0 ? tick : RuinPhaseRain.LastImpact(interval) + RuinFieldActive(RuinHazardKind.Meteor, delta);
                RuinNextPhaseRain = NextArenaHazard(last + RuinTicks(2));
                if (RuinPhaseRain.Count > 0 && RuinNextPhaseFractures.TargetTick.GetValueOrDefault() < last)
                    RuinNextPhaseFractures = NextArenaHazard(last);
            }

            bool rainStrike = false;
            RuinCastRain = ResolveField(RuinCastRain, RuinHazardKind.Meteor, false);
            RuinPhaseRain = ResolveField(RuinPhaseRain, RuinHazardKind.Meteor, true);
            RuinFractures = ResolveField(RuinFractures, RuinHazardKind.Fracture, false);

            RuinField ResolveField(RuinField field, RuinHazardKind kind, bool phase)
            {
                if (field.Count == 0 || tick < field.FirstImpact) return field;
                if (tick >= field.LastImpact(interval) + RuinFieldActive(kind, Runner.DeltaTime)) return default;
                int elapsed = tick - field.FirstImpact;
                int index = elapsed / interval;
                if (index >= field.Count || elapsed % interval != 0) return field;
                var volume = RuinFieldHazard(field, kind, index, phase, Runner.DeltaTime).Volume;
                bool fracture = kind == RuinHazardKind.Fracture;
                if (fracture || !rainStrike) terrainHitbox.BeginStrike();
                if (!fracture) rainStrike = true;
                volume.Resolve(terrainHitbox, fracture ? Sovereign.Fracture : Sovereign.Rain, tick);
                if (fracture) SpawnRuinCrystal(RuinWalls, Sovereign.FracturePrefab, volume, Sovereign.FractureLifetime);
                return field;
            }
        }

    }
}
