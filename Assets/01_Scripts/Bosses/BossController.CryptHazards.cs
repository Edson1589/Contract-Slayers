using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [Networked, Capacity(CryptCombat.HandCapacity)] private NetworkArray<Vector3> CryptHandCenters => default;
        [Networked] internal int CryptHandCount { get; private set; }
        [Networked] private int CryptFirstHandRelease { get; set; }
        [Networked] private int CryptHandIntervalTicks { get; set; }
        [Networked] private TickTimer CryptPhaseHandsReady { get; set; }
        [Networked] private NetworkObject CryptEchoTarget { get; set; }
        [Networked] private int CryptEchoesRemaining { get; set; }
        [Networked] private int CryptEchoNextTick { get; set; }
        [Networked] private int CryptEchoDeadline { get; set; }
        [Networked] private int CryptEchoDirection { get; set; }

        private readonly PlayerRef[] cryptSoulTargets = new PlayerRef[4];
        private readonly Vector3[] plannedCryptHands = new Vector3[CryptCombat.HandCapacity];
        private readonly Vector3[] plannedCryptSouls = new Vector3[CryptCombat.HazardCapacity];
        private int plannedCryptHandCount, plannedCryptSoulCount;

        internal Vector3 CryptHandCenter(int index) => CryptHandCenters[index];
        internal float CryptHandWarning => Mathf.Max(TimingFor(BossPattern.CryptHands).Windup,
            Aggression.Accelerate(Crypt.Hands.Timing.Windup, .8f));
        internal float CryptSoulWarning => Aggression.Accelerate(Crypt.Soul.Timing.Windup, .72f);
        internal int CryptHandRelease(int index) => CryptCombat.HandReleaseTick(CryptFirstHandRelease, index, CryptHandIntervalTicks);
        private int CryptHandsActiveEnd(float delta) => CryptHandRelease(CryptHandCount - 1) + CombatRules.Ticks(Crypt.Hands.Timing.Active, delta);

        private bool AddCryptHazard(CryptHazardKind kind, Vector3 position, Vector3 direction,
            float delay, float life, PlayerRef target = default)
        {
            int tick = Runner.Tick.Raw;
            for (int i = 0; i < CryptHazards.Length; i++)
            {
                var previous = CryptHazards[i];
                if (previous.Kind != CryptHazardKind.None && tick < previous.EndTick) continue;
                int release = tick + CombatRules.Ticks(delay, Runner.DeltaTime);
                CryptHazards.Set(i, new CryptHazard
                {
                    Kind = kind, Position = position, Direction = direction, Target = target,
                    ReleaseTick = release, EndTick = release + CombatRules.Ticks(life, Runner.DeltaTime)
                });
                cryptHitboxes[i].BeginStrike();
                return true;
            }
            return false;
        }

        private bool TryCryptEchoPosition(Vector3 hunter, int sector, out Vector3 point, Vector3? otherEcho = null) =>
            TryCryptPlacement(hunter, 3.15f, sector, out point, transform.position, 2.35f, otherEcho) ||
            TryCryptPlacement(hunter, 2.35f, sector, out point, transform.position, 1.65f, otherEcho) ||
            TryCryptPlacement(hunter, 1.95f, sector, out point, transform.position, 1.65f, otherEcho);

        private void PrepareCryptEchoes()
        {
            CryptEchoTarget = Target;
            CryptEchoesRemaining = CryptCombat.BatchCount(TacticalRoll(423), CryptCombat.MinEchoes, CryptCombat.MaxEchoes);
            CryptEchoDirection = (int)(TacticalRoll(439) * 8);
            CryptEchoNextTick = Runner.Tick.Raw + CombatRules.Ticks(AttackTiming.Windup, Runner.DeltaTime);
            CryptEchoDeadline = CryptEchoNextTick + CombatRules.Ticks(Crypt.EchoInterval, Runner.DeltaTime) * CryptEchoesRemaining +
                CombatRules.Ticks(1f, Runner.DeltaTime);
        }

        private void ResolveCryptEchoes()
        {
            int tick = Runner.Tick.Raw;
            if (CryptEchoesRemaining == 0 || tick < CryptEchoNextTick) return;
            var target = CryptEchoTarget;
            if (tick >= CryptEchoDeadline || target == null || !target.IsValid ||
                !target.TryGetComponent<HunterController>(out var hunter) || !hunter.IsStanding)
            {
                CryptEchoesRemaining = 0;
                CryptEchoTarget = null;
                return;
            }

            // Each arrival commits to the hunter's position on its warning tick.
            var center = hunter.transform.position;
            bool queued = TryCryptEchoPosition(center, CryptEchoDirection, out var point) &&
                AddCryptHazard(CryptHazardKind.Echo, point, FlatDirection(point, center), Crypt.EchoWarning,
                    Crypt.Echo.Timing.Active + Crypt.Echo.Timing.Recovery);
            CryptEchoDirection = CryptCombat.EchoSector(CryptEchoDirection, 1);
            CryptEchoNextTick = tick + CombatRules.Ticks(queued ? Crypt.EchoInterval : .12f, Runner.DeltaTime);
            if (queued && --CryptEchoesRemaining == 0) CryptEchoTarget = null;
        }

        private void PrepareCryptReplayEchoes()
        {
            var center = Target.transform.position;
            float warning = CryptCombat.ReplayEchoWarning;
            float delay = AttackTiming.Windup + AttackTiming.Active + warning;
            if (AshPresent) delay = Mathf.Max(delay, AshWarningSeconds + definition.AshDuration - AshElapsed + warning);
            float life = Crypt.Echo.Timing.Active + Crypt.Echo.Timing.Recovery;
            if (!TryCryptEchoPosition(center, 2, out var first)) return;
            AddCryptHazard(CryptHazardKind.ReplayEcho, first, FlatDirection(first, center), delay, life);
            if (TryCryptEchoPosition(center, 6, out var second, first))
                AddCryptHazard(CryptHazardKind.ReplayEcho, second, FlatDirection(second, center), delay + CryptCombat.ReplayEchoSpacing, life);
        }

        private int PlanCryptHandBatch(Vector3? focus = null)
        {
            if (BeastArena() is not { } arena) return 0;
            int count = CryptCombat.BatchCount(TacticalRoll(443), CryptCombat.MinHands, CryptCombat.HandCapacity);
            int seed = (int)(TacticalRoll(449) * 16777216);
            return plannedCryptHandCount = PlanCryptHands(Runner.GetPhysicsScene(), arena, count, seed, focus);
        }

        private int PlanCryptHands(PhysicsScene physics, ExpeditionScene arena, int wanted, int seed, Vector3? focus)
        {
            const int side = 15;
            float radius = Crypt.HandRadius;
            float spacing = radius * 2 + .65f;
            float rowSpacing = spacing * Mathf.Sqrt(3) * .5f;
            var random = new System.Random(seed);
            var rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
            var spawn = arena.BossSpawn.position;
            var entrance = Vector3.ProjectOnPlane(arena.Threshold.bounds.center - spawn, Vector3.up);
            var origin = spawn + entrance * .15f + Offset(spacing * .5f);
            System.Span<int> cells = stackalloc int[side * side];
            for (int i = 0; i < cells.Length; i++) cells[i] = i;

            int count = 0;
            if (focus.HasValue) Place(focus.Value);
            // Shuffling the hex grid varies arrival order while preserving gaps between hands.
            for (int remaining = cells.Length; remaining > 0 && count < wanted; remaining--)
            {
                int pick = random.Next(remaining);
                int row = cells[pick] / side - side / 2;
                int column = cells[pick] % side - side / 2;
                cells[pick] = cells[remaining - 1];
                var cell = new Vector3((column + (row & 1) * .5f) * spacing, 0, row * rowSpacing);
                Place(origin + rotation * (cell + Offset(.1f)));
            }
            return count;

            void Place(Vector3 point)
            {
                if (!arena.IsInsideArena(point, radius + .3f) || !TryArenaGround(physics, point, spawn.y, out var ground)) return;
                for (int i = 0; i < count; i++)
                    if (!CryptCombat.HasSpace(ground, plannedCryptHands[i], radius * 2 + .35f)) return;

                var bottom = ground + Vector3.up * (radius + .07f);
                int overlaps = physics.OverlapCapsule(bottom, bottom + Vector3.up * .55f, radius,
                    cryptOverlaps, 1, QueryTriggerInteraction.Ignore);
                if (overlaps == cryptOverlaps.Length) return;
                for (int i = 0; i < overlaps; i++)
                    if (EncounterObstacle.BlocksPath(cryptOverlaps[i])) return;
                plannedCryptHands[count++] = ground;
            }

            Vector3 Offset(float range) => new((float)(random.NextDouble() * 2 - 1) * range, 0,
                (float)(random.NextDouble() * 2 - 1) * range);
        }

        private void BeginCryptHands(bool environmental)
        {
            for (int i = 0; i < plannedCryptHandCount; i++) CryptHandCenters.Set(i, plannedCryptHands[i]);
            CryptHandCount = plannedCryptHandCount;
            float delta = Runner.DeltaTime;
            CryptFirstHandRelease = Runner.Tick.Raw + CombatRules.Ticks(CryptHandWarning, delta);
            CryptHandIntervalTicks = CombatRules.Ticks(CryptCombat.HandInterval(environmental, Phase), delta);
            // Leave room for other casts after either kind of hand wave.
            CryptPhaseHandsReady = NextArenaHazard(CryptHandsActiveEnd(delta));
            cryptHitboxes[CryptCombat.HandsDamageSlot].BeginStrike();
        }

        private void ResolveCryptHands()
        {
            int tick = Runner.Tick.Raw;
            float delta = Runner.DeltaTime;
            if (CryptHandCount > 0 && tick >= CryptHandsActiveEnd(delta) + CombatRules.Ticks(CryptCombat.HandTail, delta))
                CryptHandCount = 0;
            if (CryptHandCount == 0 && ArenaHazardReady(CryptPhaseHandsReady))
            {
                if (PlanCryptHandBatch() >= CryptCombat.MinHands) BeginCryptHands(true);
                else CryptPhaseHandsReady = TickTimer.CreateFromSeconds(Runner, .65f);
            }

            int active = CombatRules.Ticks(Crypt.Hands.Timing.Active, delta);
            var strike = cryptHitboxes[CryptCombat.HandsDamageSlot];
            for (int i = 0; i < CryptHandCount; i++)
            {
                int age = tick - CryptHandRelease(i);
                if (age < 0) break;
                if (age >= active) continue;
                strike.transform.SetPositionAndRotation(CryptHandCenter(i), Quaternion.identity);
                strike.ResolveDisc(Crypt.Hands, Crypt.HandRadius, applyCryptSlow ??= SlowCryptHunter);
            }
        }

        private int PlanCryptSouls()
        {
            if (BeastArena() is not { } arena) return 0;
            var direction = FlatDirection(transform.position, Target.transform.position);
            if (direction == Vector3.zero) direction = transform.forward;
            int seed = (int)(TacticalRoll(557) * 16777216);
            return plannedCryptSoulCount = PlanCryptSoulOrigins(Runner.GetPhysicsScene(), arena, transform.position, direction, CryptCombat.SoulCount, seed);
        }

        private int PlanCryptSoulOrigins(PhysicsScene physics, ExpeditionScene arena, Vector3 origin, Vector3 facing, int wanted, int seed)
        {
            float floor = arena.BossSpawn.position.y;
            int placed = 0;
            // Sample wider and narrower rings so the full cast can fit beside cover.
            System.ReadOnlySpan<float> scales = stackalloc float[] { 1f, 1.20f, .82f, 1.42f, .68f, 1.55f };
            for (int pass = 0; pass < scales.Length && placed < wanted; pass++)
            {
                for (int i = 0; i < wanted && placed < wanted; i++)
                {
                    var candidate = origin + CryptCombat.SoulSpawnOffset(facing, i, wanted, seed + pass * 613) * scales[pass];
                    if (!arena.IsInsideArena(candidate, .3f) || !TryArenaGround(physics, candidate, floor, out var point)) continue;
                    bool separated = true;
                    for (int j = 0; j < placed && separated; j++)
                        separated = CryptCombat.HasSpace(point, plannedCryptSouls[j], .86f);
                    if (separated && CryptPathClear(physics, origin, point)) plannedCryptSouls[placed++] = point;
                }
            }
            return placed;
        }

        private void PrepareCryptSouls()
        {
            float delay = Mathf.Max(AttackTiming.Windup, CryptSoulWarning);
            int targetCount = 1;
            cryptSoulTargets[0] = Target.InputAuthority;
            foreach (var player in Runner.ActivePlayers)
                if (targetCount < cryptSoulTargets.Length && player != Target.InputAuthority &&
                    Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) &&
                    hunter.IsStanding && Vector3.Distance(obj.transform.position, transform.position) <= 13)
                    cryptSoulTargets[targetCount++] = player;
            for (int i = 0; i < plannedCryptSoulCount; i++)
            {
                var position = plannedCryptSouls[i];
                var outward = FlatDirection(transform.position, position);
                var target = cryptSoulTargets[i % targetCount];
                var aim = Runner.TryGetPlayerObject(target, out var obj) ? FlatDirection(position, obj.transform.position) : outward;
                float windup = delay + i * Crypt.SoulSpacing;
                int release = Runner.Tick.Raw + CombatRules.Ticks(windup, Runner.DeltaTime);
                var heading = CryptCombat.SoulLaunch(aim != Vector3.zero ? aim : outward, release, i);
                AddCryptHazard(CryptHazardKind.Soul, position, heading, windup, Crypt.SoulLifetime, target);
            }
        }

        private void ResolveCryptHazards()
        {
            var physics = Runner.GetPhysicsScene();
            float delta = Runner.DeltaTime;
            for (int i = 0; i < CryptHazards.Length; i++)
            {
                var hazard = CryptHazards[i];
                if (hazard.Kind == CryptHazardKind.None || Runner.Tick.Raw < hazard.ReleaseTick) continue;
                if (Runner.Tick.Raw >= hazard.EndTick) { CryptHazards.Set(i, default); continue; }
                var strike = cryptHitboxes[i];
                int age = Runner.Tick.Raw - hazard.ReleaseTick;
                float seconds = age * delta;
                var position = hazard.Kind == CryptHazardKind.Wave ? Crypt.WavePosition(hazard.Position, hazard.Direction, seconds) : hazard.Position;
                strike.transform.SetPositionAndRotation(position, Quaternion.LookRotation(hazard.Direction));
                if (hazard.Kind is CryptHazardKind.Echo or CryptHazardKind.ReplayEcho)
                {
                    if (age < CombatRules.Ticks(Crypt.Echo.Timing.Active, delta)) strike.Resolve(Crypt.Echo);
                    continue;
                }
                bool soul = hazard.Kind == CryptHazardKind.Soul;
                if (soul && Runner.TryGetPlayerObject(hazard.Target, out var obj) &&
                    obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                {
                    var toward = Vector3.ProjectOnPlane(obj.transform.position - position, Vector3.up);
                    hazard.Direction = Crypt.SteerSoul(hazard.Direction, toward, seconds, hazard.ReleaseTick, i, delta);
                }
                var attack = soul ? Crypt.Soul : Crypt.Wave;
                var next = position + hazard.Direction * ((soul ? Crypt.SoulSpeed : Crypt.WaveSpeed) * delta);
                if (!TryArenaGround(next, out var ground) ||
                    strike.AreaHasCover(physics, ground + hazard.Direction * .28f + Vector3.up))
                {
                    CryptHazards.Set(i, default);
                    continue;
                }
                strike.ResolveDisc(attack, attack.Range);
                if (soul)
                {
                    hazard.Position = ground;
                    CryptHazards.Set(i, strike.LastOutcome != DamageOutcome.Rejected ? default : hazard);
                }
            }
        }

        private System.Action<HunterController> applyCryptSlow;
        private void SlowCryptHunter(HunterController hunter) => hunter.ApplyMovementSlow(Crypt.SlowSpeedMultiplier, Crypt.SlowDuration);

        private void ResolveCryptSummons()
        {
            for (int i = 0; i < CryptSummons.Length; i++) CryptSummonAt(i)?.ResolveEncounterTick();
        }

        internal bool TryReserveCryptSkeletonStrike(EncounterSummon requester)
        {
            if (!HasStateAuthority || SummonAttacksSuspended || !SummonAttackWindow.ExpiredOrNotRunning(Runner))
                return false;
            for (int i = 0; i < CryptSummons.Length; i++)
            {
                if (CryptSummonAt(i) is { } other && other.StrikeTurnOrder.CompareTo(requester.StrikeTurnOrder) < 0 &&
                    other.ReadyForCryptStrike()) return false;
            }
            return ReserveSummonAttack(requester.VisualAttack.Timing);
        }
    }
}
