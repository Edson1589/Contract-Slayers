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
        [Networked, Capacity(HeathFangCombat.HazardCapacity * 2)]
        private NetworkArray<HeathHazardPoint> BeastHazardPoints => default;
        [Networked] private NetworkBool BeastLeapHazards { get; set; }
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
            BeastLeapHazards = ActionPattern == BossPattern.Leap;
            if (BeastLeapHazards)
            {
                int landing = tick + CombatRules.Ticks(AttackTiming.Windup, delta);
                int rings = BeastRules.LandingRingCount(Pattern);
                int spokes = BeastRules.LandingSpokeCount(Pattern);
                for (int ring = 0; ring < rings; ring++)
                {
                    var kind = BeastRules.LandingRingKind(Pattern, ring);
                    float radius = BeastRules.LandingRingRadius(Heath, Pattern, ring);
                    int impact = landing + CombatRules.Ticks(BeastRules.LandingRingDelay(Heath, ring), delta);
                    for (int i = 0; i < spokes; i++)
                        PlaceHazard(kind, MotionDestination + Quaternion.Euler(0, i * (360f / spokes), 0) * forward * radius, impact);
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
                    PlaceHazard(HeathHazardKind.Thorns, center - flank, impact);
                    PlaceHazard(HeathHazardKind.Thorns, center + flank, impact);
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
                for (int line = 0; line < BeastRules.ThornLanes; line++)
                {
                    int lane = (line + 1) / 2 * (line % 2 == 0 ? -1 : 1);
                    for (int i = 0; i < Heath.ThornCount && BeastHazardCount < HeathFangCombat.HazardCapacity; i++)
                    {
                        int delay = CombatRules.Ticks(i * Heath.ThornInterval, delta);
                        if (!PlaceHazard(HeathHazardKind.Thorns,
                            BeastRules.ThornLanePoint(Heath, MotionOrigin, forward, lane, i), first + delay)) break;
                    }
                }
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

            bool PlaceHazard(HeathHazardKind kind, Vector3 point, int impact)
            {
                if (!BeastHazardGround(physics, arena, point, Heath.HazardAttack(kind).Range, out var ground)) return false;
                AddBeastHazard(kind, ground, impact, delta);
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
            const int side = 15;
            const float jitter = .055f;
            float spacing = radius * 2 + .82f;
            float rowSpacing = spacing * Mathf.Sqrt(3) * .5f;
            var random = new System.Random(seed);
            var entrance = Vector3.ProjectOnPlane(arena.Threshold.bounds.center - arena.BossSpawn.position, Vector3.up);
            Span<int> cells = stackalloc int[side * side];
            Span<Vector3> layout = stackalloc Vector3[HeathFangCombat.HazardCapacity];
            int best = 0;

            // Retry sparse orientations around the rocks and keep one grid so the gaps remain connected.
            for (int attempt = 0; attempt < 5 && best < wanted; attempt++)
            {
                var rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
                var origin = arena.BossSpawn.position + entrance * .18f + Offset(spacing * .5f);
                for (int i = 0; i < cells.Length; i++) cells[i] = i;

                int count = 0;
                for (int remaining = cells.Length; remaining > 0 && count < wanted; remaining--)
                {
                    int pick = random.Next(remaining);
                    int row = cells[pick] / side - side / 2;
                    int column = cells[pick] % side - side / 2;
                    cells[pick] = cells[remaining - 1];
                    var cell = new Vector3((column + (row & 1) * .5f) * spacing, 0, row * rowSpacing);
                    if (BeastHazardGround(physics, arena, origin + rotation * (cell + Offset(jitter)), radius + .35f, out var ground))
                        layout[count++] = ground;
                }
                if (count <= best) continue;
                layout[..count].CopyTo(plannedBeastCenters);
                best = count;
            }
            return best >= Mathf.Min(wanted, HeathFangCombat.MinimumArenaHazards) ? best : 0;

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
            var kind = point.Kind;
            bool landingRing = index < HeathFangCombat.HazardCapacity && BeastLeapHazards;
            return new HeathHazard
            {
                Kind = kind, Center = point.Center, ImpactTick = point.ImpactTick, Launch = BeastQuillLaunch,
                WarningTick = kind == HeathHazardKind.Thorns || landingRing ? BeastHazardStartTick :
                    point.ImpactTick - CombatRules.Ticks(TimingFor(
                        kind == HeathHazardKind.Quill ? BossPattern.QuillRain : BossPattern.TrappingRoots).Windup, delta),
                LaunchTick = kind == HeathHazardKind.Quill ? point.ImpactTick - CombatRules.Ticks(Heath.QuillFlight, delta) : 0
            };
        }

        private void AddBeastHazard(HeathHazardKind kind, Vector3 ground, int impact, float delta)
        {
            BeastHazardPoints.Set(BeastHazardCount++, new HeathHazardPoint { Kind = kind, Center = ground, ImpactTick = impact });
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
            if (now < BeastHazardEndTick)
            {
                ResolveBeastHazardPoints(0, BeastHazardCount, terrainHitbox, now);
                return;
            }
            float fade = Mathf.Max(Heath.Thorns.Timing.Recovery, Mathf.Max(Heath.Roots.Timing.Recovery, Heath.Quill.Timing.Recovery));
            if (now >= BeastHazardEndTick + CombatRules.Ticks(fade, Runner.DeltaTime)) BeastHazardCount = 0;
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
                int wanted = BeastRules.RecurringRootCount(Phase, TacticalRoll(183));
                BeastPhaseRootCount = PlanBeastArenaHazards(Runner.GetPhysicsScene(), arena, attack.Range,
                    wanted, (int)(TacticalRoll(181) * 16777216));
                int first = now + CombatRules.Ticks(TimingFor(BossPattern.TrappingRoots).Windup, delta);
                int impact = now;
                for (int i = 0; i < BeastPhaseRootCount; i++)
                {
                    impact = first + BeastRules.ArenaHazardDelay(i, delta, phaseRoots: true);
                    BeastHazardPoints.Set(offset + i, new HeathHazardPoint {
                        Kind = HeathHazardKind.Roots, Center = plannedBeastCenters[i], ImpactTick = impact
                    });
                }
                beastPhaseHitbox.BeginStrike();
                BeastPhaseRootCooldown = NextArenaHazard(impact + active);
            }

            ResolveBeastHazardPoints(offset, BeastPhaseRootCount, beastPhaseHitbox, now);
        }

        private void ResolveBeastHazardPoints(int offset, int count, MeleeHitbox source, int now)
        {
            float delta = Runner.DeltaTime;
            for (int i = offset; i < offset + count; i++)
            {
                var point = BeastHazardPoints[i];
                var attack = Heath.HazardAttack(point.Kind);
                if (now < point.ImpactTick || now >= point.ImpactTick + CombatRules.Ticks(attack.Timing.Active, delta)) continue;
                source.transform.SetPositionAndRotation(point.Center, Quaternion.identity);
                source.ResolveDisc(attack, attack.Range, point.Kind == HeathHazardKind.Roots ? applyBeastRoots ??= ApplyBeastRoots : null);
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
            BeastLeapHazards = false;
            terrainHitbox.BeginStrike();
        }

        private void ClearBeastPhaseRoots()
        {
            BeastPhaseRootCount = 0;
            BeastPhaseRootCooldown = TickTimer.None;
        }

        private int BeastSummonLimit => Mathf.Clamp(Heath.MaxSummons, HeathFangCombat.MinimumPackSize, BeastSummons.Length);

        private int OpenBeastSummonSlots()
        {
            if (Heath.SummonPrefab == null) return 0;
            int free = 0;
            for (int i = 0; i < BeastSummonLimit; i++)
                if (!Runner.TryFindObject(BeastSummons[i], out var summon) || !summon.IsValid) free++;
            return free;
        }

        private void SpawnBeastSummons()
        {
            int free = OpenBeastSummonSlots();
            if (free < HeathFangCombat.MinimumPackSize || BeastArena() is not { } arena) return;
            var physics = Runner.GetPhysicsScene();
            Span<Vector3> points = stackalloc Vector3[HeathFangCombat.SummonCapacity];
            int wanted = BeastRules.BatchCount(TacticalRoll(193), HeathFangCombat.MinimumPackSize, free);
            while (wanted >= HeathFangCombat.MinimumPackSize && !PlanBeastPack(physics, arena, points[..wanted])) wanted--;
            if (wanted < HeathFangCombat.MinimumPackSize) return;

            Span<int> spawned = stackalloc int[HeathFangCombat.SummonCapacity];
            int count = 0;
            for (int i = 0; i < BeastSummonLimit; i++)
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
                if (count == wanted) return;
            }
        }

        private bool CanCallPack()
        {
            Span<Vector3> points = stackalloc Vector3[HeathFangCombat.MinimumPackSize];
            return OpenBeastSummonSlots() >= points.Length && BeastArena() is { } arena &&
                PlanBeastPack(Runner.GetPhysicsScene(), arena, points);
        }

        private bool PlanBeastPack(PhysicsScene physics, ExpeditionScene arena, Span<Vector3> points)
        {
            float separation = 360f / points.Length;
            for (int step = 0; step < 6; step++)
            {
                float heading = separation * (0.5f + step / 6f);
                int i = 0;
                for (; i < points.Length; i++)
                {
                    Vector3 offset = Quaternion.Euler(0, heading + i * separation, 0) * transform.forward * 2.4f;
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

        internal EncounterSummon BeastSummonAt(int index) =>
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
            bool biteWindowOpen = CanReserveSummonAttack(false);
            EncounterSummon next = null;
            for (int i = 0; i < BeastSummons.Length; i++)
            {
                if (BeastSummonAt(i) is not { } summon) continue;
                summon.ResolveEncounterTick();
                if (biteWindowOpen && (next == null || summon.BiteTurnOrder.CompareTo(next.BiteTurnOrder) < 0) &&
                    summon.ReadyForBeastBite()) next = summon;
            }
            if (next != null && ReserveSummonAttack(next.VisualAttack.Timing)) next.BeginStrike();
        }
    }
}
