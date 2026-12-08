using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [SerializeField] private MeleeHitbox beastPhaseHitbox;
        private readonly Collider[] heathFloorOverlaps = new Collider[1];
        private readonly Vector3[] plannedBeastCenters = new Vector3[HeathFangCombat.HazardCapacity];
        private Action<HunterController> applyBeastRoots;
        [Networked] public int BeastHazardCount { get; private set; }
        [Networked, Capacity(HeathFangCombat.HazardCapacity + HeathFangCombat.PhaseRootCount)]
        private NetworkArray<HeathHazardPoint> BeastHazardPoints => default;
        [Networked] private HeathHazardKind BeastCastKind { get; set; }
        [Networked] private int BeastHazardStartTick { get; set; }
        [Networked] private int BeastHazardEndTick { get; set; }
        [Networked] private Vector3 BeastQuillLaunch { get; set; }
        [Networked] internal int BeastPhaseRootCount { get; private set; }
        [Networked] private TickTimer BeastPhaseRootCooldown { get; set; }
        [Networked, Capacity(HeathFangCombat.SummonCapacity)] private NetworkArray<NetworkId> BeastSummons => default;
        [Networked, Capacity(HeathFangCombat.SummonCapacity)] public NetworkArray<HeathSummonExit> BeastSummonExits => default;

        private void PrepareBeastHazards()
        {
            if (!CreatesBeastHazards(ActionPattern) || HasLiveBeastHazards()) return;
            var arena = BeastArena();
            if (arena == null) return;

            ClearBeastHazards();
            int tick = Runner.Tick.Raw;
            float delta = Runner.DeltaTime;
            var physics = Runner.GetPhysicsScene();
            Vector3 forward = MotionRotation * Vector3.forward;
            BeastHazardStartTick = tick;
            if (ActionPattern == BossPattern.Leap)
            {
                int landing = tick + CombatRules.Ticks(AttackTiming.Windup, delta);
                int rings = BeastRules.LandingRingCount(Pattern);
                for (int ring = 0; ring < rings; ring++)
                {
                    float radius = BeastRules.LandingRingRadius(Heath, ring);
                    int impact = landing + CombatRules.Ticks(BeastRules.LandingRingDelay(Heath, ring), delta);
                    for (int i = 0; i < BeastRules.LandingThornsPerRing; i++)
                        PlaceThorn(MotionDestination + Quaternion.Euler(0, i * (360f / BeastRules.LandingThornsPerRing), 0) *
                            forward * radius, impact);
                }
            }
            else if (ActionPattern == BossPattern.Charge)
            {
                float travel = Vector3.Distance(MotionOrigin, MotionDestination);
                float motionLength = BeastChargeWillCrash ? definition.ChargeDistance : travel;
                Vector3 flank = MotionRotation * Vector3.right * (definition.ChargeWidth * .5f + Heath.Thorns.Range + .9f);
                int start = tick + CombatRules.Ticks(AttackTiming.Windup, delta);
                int active = CombatRules.Ticks(AttackTiming.Active, delta);
                for (float distance = 1.2f; distance <= travel && BeastHazardCount <= HeathFangCombat.HazardCapacity - 2;
                    distance += Heath.ThornSpacing)
                {
                    int impact = start + Mathf.CeilToInt(active * distance / motionLength);
                    var center = MotionOrigin + forward * distance;
                    PlaceThorn(center - flank, impact);
                    PlaceThorn(center + flank, impact);
                }
            }
            else if (Pattern == BossPattern.Thorns)
            {
                if (LivingTarget())
                {
                    var heading = Vector3.ProjectOnPlane(Target.transform.position - MotionOrigin, Vector3.up);
                    if (heading.sqrMagnitude > .001f) forward = heading.normalized;
                }
                int first = tick + CombatRules.Ticks(AttackTiming.Windup, delta);
                ThornLine(forward, 1.8f, Heath.ThornCount, first);
                for (int spoke = 1; spoke < 7; spoke++)
                    ThornLine(Quaternion.Euler(0, spoke * (360f / 7), 0) * forward, 3.5f, 2, first);
            }
            else
            {
                var kind = Pattern == BossPattern.QuillRain ? HeathHazardKind.Quill : HeathHazardKind.Roots;
                var attack = Heath.HazardAttack(kind);
                int count = PlanBeastArenaHazards(physics, arena, attack.Range, BeastRules.ArenaHazardCount(TacticalRoll(173)),
                    (int)(TacticalRoll(179) * 16777216));
                if (count < HeathFangCombat.MinimumArenaHazards) return;
                if (kind == HeathHazardKind.Quill) BeastQuillLaunch = MotionOrigin + Vector3.up * 1.65f;
                int first = tick + CombatRules.Ticks(AttackTiming.Windup, delta);
                for (int i = 0; i < count; i++)
                    AddBeastHazard(kind, plannedBeastCenters[i], first + BeastRules.ArenaHazardDelay(i, delta), delta);
            }

            void ThornLine(Vector3 direction, float distance, int count, int first)
            {
                for (int i = 0; i < count && BeastHazardCount < HeathFangCombat.HazardCapacity; i++)
                {
                    int delay = i == 0 ? 0 : CombatRules.Ticks(i * Heath.ThornInterval, delta);
                    if (!PlaceThorn(MotionOrigin + direction * (distance + i * Heath.ThornSpacing), first + delay)) break;
                }
            }

            bool PlaceThorn(Vector3 point, int impact)
            {
                if (!BeastHazardGround(physics, arena, point, Heath.Thorns.Range, out var ground)) return false;
                AddBeastHazard(HeathHazardKind.Thorns, ground, impact, delta);
                return true;
            }
        }

        private ExpeditionScene BeastArena()
        {
            var session = TrialSession.Active;
            return session != null && session.Boss == this ? session.SceneContext : null;
        }

        private int PlanBeastArenaHazards(PhysicsScene physics, ExpeditionScene arena, float radius, int wanted, int seed)
        {
            const int side = 13;
            const float jitter = .1f;
            float spacing = radius * 2 + .95f;
            float rowSpacing = spacing * Mathf.Sqrt(3) * .5f;
            var random = new System.Random(seed);
            var rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
            var entrance = Vector3.ProjectOnPlane(arena.Threshold.bounds.center - arena.BossSpawn.position, Vector3.up);
            var origin = arena.BossSpawn.position + entrance * .18f + Offset(spacing * .5f);
            Span<int> cells = stackalloc int[side * side];
            for (int i = 0; i < cells.Length; i++) cells[i] = i;

            // Shuffle a staggered grid so each wave leaves connected gaps between danger zones.
            int count = 0;
            for (int remaining = cells.Length; remaining > 0 && count < wanted; remaining--)
            {
                int pick = random.Next(remaining);
                int row = cells[pick] / side - side / 2;
                int column = cells[pick] % side - side / 2;
                cells[pick] = cells[remaining - 1];
                var cell = new Vector3((column + (row & 1) * .5f) * spacing, 0, row * rowSpacing);
                if (BeastHazardGround(physics, arena, origin + rotation * (cell + Offset(jitter)), radius + .35f, out var ground))
                    plannedBeastCenters[count++] = ground;
            }
            return count;

            Vector3 Offset(float range) => new Vector3((float)(random.NextDouble() * 2 - 1) * range, 0,
                (float)(random.NextDouble() * 2 - 1) * range);
        }

        private bool BeastHazardGround(PhysicsScene physics, ExpeditionScene arena, Vector3 point, float radius, out Vector3 ground)
        {
            ground = default;
            if (!arena.IsInsideArena(point, radius + .15f) ||
                !BeastFloor(physics, point, arena.BossSpawn.position.y, out ground)) return false;
            // Check the footprint at ground level while ignoring combatants on the Ignore Raycast layer.
            Vector3 basePoint = ground + Vector3.up * (radius + .06f);
            return physics.OverlapCapsule(basePoint, basePoint + Vector3.up * .65f, radius, heathFloorOverlaps,
                1, QueryTriggerInteraction.Ignore) == 0;
        }

        private static bool CreatesBeastHazards(BossPattern move) => move is BossPattern.Leap or BossPattern.Charge or
            BossPattern.Thorns or BossPattern.QuillRain or BossPattern.TrappingRoots;

        private bool HasLiveBeastHazards() => BeastHazardCount > 0 && Runner.Tick.Raw < BeastHazardEndTick;

        private bool HasLiveBeastPhaseRoots() => BeastPhaseRootCount > 0 &&
            Runner.Tick.Raw < BeastHazardPoints[HeathFangCombat.HazardCapacity + BeastPhaseRootCount - 1].ImpactTick +
                CombatRules.Ticks(Heath.Roots.Timing.Active, Runner.DeltaTime);

        internal HeathHazard BeastHazardAt(int index, float delta)
        {
            var point = BeastHazardPoints[index];
            var kind = index < HeathFangCombat.HazardCapacity ? BeastCastKind : HeathHazardKind.Roots;
            return new HeathHazard
            {
                Kind = kind, Center = point.Center, ImpactTick = point.ImpactTick, Launch = BeastQuillLaunch,
                WarningTick = kind == HeathHazardKind.Thorns ? BeastHazardStartTick :
                    point.ImpactTick - CombatRules.Ticks(TimingFor(
                        kind == HeathHazardKind.Quill ? BossPattern.QuillRain : BossPattern.TrappingRoots).Windup, delta),
                LaunchTick = kind == HeathHazardKind.Quill ? point.ImpactTick - CombatRules.Ticks(Heath.QuillFlight, delta) : 0
            };
        }

        private void AddBeastHazard(HeathHazardKind kind, Vector3 ground, int impact, float delta)
        {
            BeastCastKind = kind;
            BeastHazardPoints.Set(BeastHazardCount++, new HeathHazardPoint { Center = ground, ImpactTick = impact });
            BeastHazardEndTick = Mathf.Max(BeastHazardEndTick, impact + CombatRules.Ticks(Heath.HazardAttack(kind).Timing.Active, delta));
        }

        private bool BeastFloor(Vector3 position, out Vector3 grounded) =>
            BeastFloor(Runner.GetPhysicsScene(), position, SpawnPosition.y, out grounded);

        private bool BeastFloor(PhysicsScene physics, Vector3 position, float height, out Vector3 grounded)
        {
            grounded = default;
            Vector3 baseline = new Vector3(position.x, height, position.z);
            int count = physics.Raycast(baseline + Vector3.up * 2.5f, Vector3.down, motionHits, 3.25f, 5, QueryTriggerInteraction.Ignore);
            if (count == motionHits.Length) return false;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = motionHits[i];
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<Combatant>() != null) continue;
                nearest = hit.distance;
                grounded = hit.point;
            }
            return Mathf.Abs(grounded.y - height) < .3f && nearest < float.PositiveInfinity &&
                physics.OverlapSphere(grounded + Vector3.up * .55f, .28f, heathFloorOverlaps, 1, QueryTriggerInteraction.Ignore) == 0;
        }

        private void ResolveBeastHazards()
        {
            if (BeastHazardCount == 0) return;
            int now = Runner.Tick.Raw;
            var attack = Heath.HazardAttack(BeastCastKind);
            if (now >= BeastHazardEndTick + CombatRules.Ticks(attack.Timing.Recovery, Runner.DeltaTime))
            {
                BeastHazardCount = 0;
                return;
            }
            ResolveBeastHazardPoints(0, BeastHazardCount, BeastCastKind, terrainHitbox, now);
        }

        private void ResolveBeastPhaseRoots()
        {
            int now = Runner.Tick.Raw;
            float delta = Runner.DeltaTime;
            var attack = Heath.Roots;
            const int offset = HeathFangCombat.HazardCapacity;
            int active = CombatRules.Ticks(attack.Timing.Active, delta);
            int visible = active + CombatRules.Ticks(attack.Timing.Recovery, delta);
            if (BeastPhaseRootCount > 0 && now >= BeastHazardPoints[offset + BeastPhaseRootCount - 1].ImpactTick + visible)
                BeastPhaseRootCount = 0;

            if (BeastPhaseRootCount == 0 && ArenaHazardReady(BeastPhaseRootCooldown) && BeastArena() is { } arena)
            {
                BeastPhaseRootCount = PlanBeastArenaHazards(Runner.GetPhysicsScene(), arena, attack.Range,
                    HeathFangCombat.PhaseRootCount, (int)(TacticalRoll(181) * 16777216));
                int first = now + CombatRules.Ticks(TimingFor(BossPattern.TrappingRoots).Windup, delta);
                int impact = now;
                for (int i = 0; i < BeastPhaseRootCount; i++)
                {
                    impact = first + BeastRules.ArenaHazardDelay(i, delta, phaseRoots: true);
                    BeastHazardPoints.Set(offset + i, new HeathHazardPoint { Center = plannedBeastCenters[i], ImpactTick = impact });
                }
                beastPhaseHitbox.BeginStrike();
                BeastPhaseRootCooldown = NextArenaHazard(impact + active);
            }

            ResolveBeastHazardPoints(offset, BeastPhaseRootCount, HeathHazardKind.Roots, beastPhaseHitbox, now);
        }

        private void ResolveBeastHazardPoints(int offset, int count, HeathHazardKind kind, MeleeHitbox source, int now)
        {
            var attack = Heath.HazardAttack(kind);
            int active = CombatRules.Ticks(attack.Timing.Active, Runner.DeltaTime);
            for (int i = offset; i < offset + count; i++)
            {
                var point = BeastHazardPoints[i];
                if (now < point.ImpactTick || now >= point.ImpactTick + active) continue;
                source.transform.SetPositionAndRotation(point.Center, Quaternion.identity);
                source.ResolveDisc(attack, attack.Range, kind == HeathHazardKind.Roots ? applyBeastRoots ??= ApplyBeastRoots : null);
            }
        }

        private void ApplyBeastRoots(HunterController hunter) => hunter.ApplyMovementSlow(Heath.RootMoveMultiplier, Heath.RootDuration);
        private void ClearBeastSlow()
        {
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter))
                    hunter.ClearMovementSlow();
        }
        private void ClearBeastHazards()
        {
            BeastHazardCount = 0;
            BeastHazardEndTick = 0;
            terrainHitbox.BeginStrike();
        }

        private void ClearBeastPhaseRoots()
        {
            BeastPhaseRootCount = 0;
            BeastPhaseRootCooldown = TickTimer.None;
        }

        private int OpenBeastSummonSlots()
        {
            if (Heath.SummonPrefab == null) return 0;
            int free = 0;
            for (int i = 0; i < Mathf.Clamp(Heath.MaxSummons, HeathFangCombat.PackSize, BeastSummons.Length); i++)
                if (!Runner.TryFindObject(BeastSummons[i], out var summon) || !summon.IsValid) free++;
            return free;
        }

        private void SpawnBeastSummons()
        {
            Span<Vector3> points = stackalloc Vector3[HeathFangCombat.PackSize];
            if (!TryBeastPack(points)) return;
            Span<int> spawned = stackalloc int[HeathFangCombat.PackSize];
            int count = 0;
            for (int i = 0; i < Mathf.Clamp(Heath.MaxSummons, HeathFangCombat.PackSize, BeastSummons.Length); i++)
            {
                if (Runner.TryFindObject(BeastSummons[i], out var existing) && existing.IsValid) continue;
                int ordinal = count;
                Runner.TrySpawn(Heath.SummonPrefab, out var obj, points[ordinal], transform.rotation,
                    onBeforeSpawned: (runner, summon) => summon.GetComponent<EncounterSummon>().Initialize(
                        runner, Object, ordinal, Heath.SummonLifetime, Heath.SummonFirstAttackDelay + ordinal * .45f));
                if (obj == null)
                {
                    for (int j = 0; j < count; j++)
                    {
                        int slot = spawned[j];
                        if (Runner.TryFindObject(BeastSummons[slot], out var summon)) Runner.Despawn(summon);
                        BeastSummons.Set(slot, default);
                    }
                    return;
                }
                BeastSummons.Set(i, obj.Id);
                spawned[count++] = i;
                if (count == points.Length) return;
            }
        }

        private bool CanCallPack()
        {
            Span<Vector3> points = stackalloc Vector3[HeathFangCombat.PackSize];
            return TryBeastPack(points);
        }

        private bool TryBeastPack(Span<Vector3> points)
        {
            if (OpenBeastSummonSlots() < points.Length || BeastArena() is not { } arena) return false;
            var physics = Runner.GetPhysicsScene();
            for (int heading = 0; heading < 120; heading += 30)
            {
                int i = 0;
                for (; i < points.Length; i++)
                {
                    Vector3 offset = Quaternion.Euler(0, heading + 60 + i * 120, 0) * transform.forward * 2.4f;
                    if (!BeastHazardGround(physics, arena, transform.position + offset, .45f, out points[i])) break;
                }
                if (i == points.Length) return true;
            }
            return false;
        }

        private void ClearBeastSummons()
        {
            for (int i = 0; i < BeastSummons.Length; i++)
            {
                if (Runner.TryFindObject(BeastSummons[i], out var obj) && obj.IsValid) Runner.Despawn(obj);
                BeastSummons.Set(i, default);
                BeastSummonExits.Set(i, default);
            }
        }

        internal void RecordBeastSummonExit(NetworkId id, Vector3 position, bool killed) =>
            RecordSummonExit(BeastSummons, id, position, killed);

        internal EncounterSummon BeastVisualSummon(int index) =>
            Runner.TryFindObject(BeastSummons[index], out var obj) && obj.IsValid ? obj.GetComponent<EncounterSummon>() : null;

        private void RecordSummonExit(NetworkArray<NetworkId> summons, NetworkId id, Vector3 position, bool killed)
        {
            if (!HasStateAuthority || !EncounterEnabled || AttemptFinished) return;
            for (int i = 0; i < summons.Length; i++)
            {
                if (summons[i] != id) continue;
                // Keep the presentation event on the boss after the summon leaves Fusion.
                BeastSummonExits.Set(i, new HeathSummonExit { Position = position, Tick = Runner.Tick.Raw, Killed = killed });
                return;
            }
        }

        private void ResolveBeastSummons()
        {
            for (int i = 0; i < BeastSummons.Length; i++)
                if (Runner.TryFindObject(BeastSummons[i], out var obj) && obj.IsValid && obj.TryGetComponent<EncounterSummon>(out var summon))
                    summon.ResolveEncounterTick();
        }
    }
}
