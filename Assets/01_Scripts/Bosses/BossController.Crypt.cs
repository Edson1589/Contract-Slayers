using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [SerializeField] private CapsuleCollider cryptBody;
        [SerializeField] private MeleeHitbox[] cryptHitboxes;
        [Networked, Capacity(CryptCombat.HazardCapacity)] public NetworkArray<CryptHazard> CryptHazards => default;
        [Networked, Capacity(CryptCombat.SummonCapacity)] private NetworkArray<NetworkId> CryptSummons => default;
        [Networked, Capacity(CryptCombat.CircleCapacity)] private NetworkArray<CryptRitual> CryptRituals => default;
        [Networked] internal int CryptRitualCount { get; private set; }
        [Networked] private TickTimer CryptWeakenedUntil { get; set; }
        [Networked] private float CryptChargePosture { get; set; }
        [Networked] private NetworkBool CryptReleased { get; set; }
        [Networked] public Vector3 CryptDestination { get; private set; }
        [Networked] public Vector3 CryptFacing { get; private set; }
        [Networked] public NetworkBool CryptVanished { get; private set; }
        [Networked] public int CryptPactTick { get; private set; }
        [Networked] public int CryptFocusBreakTick { get; private set; }
        [Networked, Capacity(CryptCombat.LaneCount)] private NetworkArray<float> CryptLaneLengths => default;
        [Networked] private Vector2 CryptStripLengths { get; set; }
        [Networked] private float CryptStripWidth { get; set; }

        private const float CryptStripSeparation = 2.5f;
        private readonly Vector3[] cryptFormation = new Vector3[CryptCombat.SummonCapacity];
        private readonly CryptRitual[] plannedCryptRituals = new CryptRitual[CryptCombat.CircleCapacity];
        private readonly Collider[] cryptOverlaps = new Collider[24];
        private readonly RaycastHit[] arenaGroundHits = new RaycastHit[16];
        public CryptCombat Crypt => definition.Crypt;
        internal float CryptStepArrival => CryptCombat.StepArrival(Crypt.ArrivalWarning, AttackTiming.Windup);
        internal float CryptFeintBeat => TimingFor(BossPattern.Overhead).Windup;
        public bool CryptWeakened => IsExecutioner && !CryptWeakenedUntil.ExpiredOrNotRunning(Runner);
        public bool CryptCasting => Pattern is BossPattern.CryptLegion or BossPattern.CryptCircle or BossPattern.CryptEchoes
            or BossPattern.CryptHands or BossPattern.CryptSouls;
        internal CryptRitual CryptRitualAt(int slot) => CryptRituals[slot];
        internal EncounterSummon CryptSummonAt(int slot) =>
            Runner.TryFindObject(CryptSummons[slot], out var obj) ? obj.GetComponent<EncounterSummon>() : null;

        internal EncounterFocus CryptFocus(NetworkId id) =>
            id != default && Runner.TryFindObject(id, out var obj) && obj.IsValid &&
            obj.TryGetComponent<EncounterFocus>(out var focus) ? focus : null;

        private bool HasCryptFocus()
        {
            for (int i = 0; i < CryptRitualCount; i++)
                if (CryptFocus(CryptRituals[i].FocusId) is { Active: true }) return true;
            return false;
        }

        internal bool CryptSummonLinked(NetworkId id) => CryptFocus(id) is { Active: true };
        internal float CryptLaneLength(int lane) => CryptLaneLengths[lane];

        private bool PrepareCryptMove(BossPattern pattern)
        {
            if (pattern == BossPattern.CryptStep) return PrepareCryptStep(0);
            if (CryptCombat.DescendingChain(pattern))
            {
                Quaternion facing = CryptTargetFacing();
                if (!PlanCryptStrips(Runner.GetPhysicsScene(), BeastArena(), transform.position, facing, pattern, SpawnPosition.y,
                    out var footprint, out var lengths)) return false;
                transform.rotation = facing;
                CryptStripWidth = footprint.x;
                CryptStripLengths = lengths;
                return true;
            }
            if (pattern is BossPattern.CryptLegion or BossPattern.CryptCircle)
            {
                if (Crypt.Skeletons.Length == 0 || HasCryptFocus() || BeastArena() is not { } arena) return false;
                for (int i = 0; i < CryptSummons.Length; i++)
                    if (Runner.TryFindObject(CryptSummons[i], out _)) return false;
                var physics = Runner.GetPhysicsScene();
                int seed = (int)(TacticalRoll(421) * 16777216);
                if (pattern == BossPattern.CryptCircle)
                {
                    if (Crypt.Focus == null) return false;
                    int wanted = CryptCombat.BatchCount(TacticalRoll(427), CryptCombat.MinCircleFoci, CryptCombat.CircleCapacity);
                    int placed = PlanCryptRituals(physics, arena, wanted, seed);
                    if (placed < CryptCombat.MinCircleFoci) return false;
                    CryptRituals.Clear();
                    CryptRitualCount = placed;
                    for (int i = 0; i < placed; i++) CryptRituals.Set(i, plannedCryptRituals[i]);
                    return true;
                }
                for (int i = 0; i < 8; i++)
                {
                    if (!TryCryptPlacement(transform.position, 4.5f, 1 + i, out var destination) ||
                        FindCryptFormation(physics, arena, destination, CryptCombat.MinLegion, seed) < CryptCombat.MinLegion) continue;
                    CryptDestination = destination;
                    return true;
                }
                return false;
            }
            if (pattern == BossPattern.CryptHands)
            {
                // Aimed hands can use the end of the shared gap before an automatic batch takes the field.
                int lead = CombatRules.Ticks(Aggression.ArenaHazardDelay * .4f, Runner.DeltaTime);
                return CryptHandCount == 0 && Runner.Tick.Raw + lead >= CryptPhaseHandsReady.TargetTick.GetValueOrDefault() &&
                    PlanCryptHandBatch(Target.transform.position) >= CryptCombat.MinHands;
            }
            if (pattern == BossPattern.CryptEchoes)
                return TryCryptEchoPosition(Target.transform.position, 2, out _);
            if (pattern == BossPattern.CryptSouls)
                return PlanCryptSouls() == CryptCombat.SoulCount;
            if (pattern is BossPattern.CryptWave or BossPattern.CryptSentence)
                transform.rotation = CryptTargetFacing();
            return true;
        }

        private Quaternion CryptTargetFacing()
        {
            var facing = FlatDirection(transform.position, Target.transform.position);
            return facing != Vector3.zero ? Quaternion.LookRotation(facing) : transform.rotation;
        }

        private bool PrepareCryptStep(int step)
        {
            int side = Mathf.FloorToInt(TacticalRoll(415 + step * 17) * 8);
            var target = Target.transform.position;
            if (!TryCryptPlacement(target, Crypt.LandingDistance, side, out var destination, transform.position, 1.65f) &&
                !TryCryptPlacement(target, Crypt.LandingDistance + .65f, side, out destination, transform.position, 1.65f) &&
                !TryCryptPlacement(target, Crypt.LandingDistance + 1.05f, side, out destination, transform.position, 1.65f)) return false;
            CryptDestination = destination;
            CryptFacing = FlatDirection(destination, target);
            return true;
        }

        private static Vector3 FlatDirection(Vector3 from, Vector3 to) => Vector3.ProjectOnPlane(to - from, Vector3.up).normalized;

        private bool TryArenaGround(Vector3 position, out Vector3 ground) =>
            TryArenaGround(Runner.GetPhysicsScene(), position, SpawnPosition.y, out ground);

        private bool TryArenaGround(PhysicsScene physics, Vector3 position, float floorHeight, out Vector3 ground)
        {
            int count = physics.Raycast(position + Vector3.up * 1.1f, Vector3.down, arenaGroundHits, 2.3f, 5, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            ground = default;
            if (count == arenaGroundHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var result = arenaGroundHits[i];
                if (result.distance >= closest || result.normal.y < .7f ||
                    Mathf.Abs(result.point.y - floorHeight) > .42f ||
                    result.collider.GetComponentInParent<Combatant>() != null) continue;
                closest = result.distance;
                ground = result.point + Vector3.up * .025f;
            }
            return closest < float.PositiveInfinity;
        }

        private float CryptGroundReach(PhysicsScene physics, ExpeditionScene arena, Vector3 origin, Vector3 direction,
            float maximum, float floorHeight)
        {
            int hits = physics.Raycast(origin + Vector3.up * .65f, direction, arenaGroundHits, maximum, 1, QueryTriggerInteraction.Ignore);
            if (hits == arenaGroundHits.Length) return 0;
            float reach = maximum;
            for (int i = 0; i < hits; i++)
                if (EncounterObstacle.BlocksPath(arenaGroundHits[i].collider)) reach = Mathf.Min(reach, arenaGroundHits[i].distance - .15f);
            for (; reach > .05f; reach -= .5f)
            {
                var point = origin + direction * reach;
                if ((arena == null || arena.IsInsideArena(point, .15f)) && TryArenaGround(physics, point, floorHeight, out _)) return reach;
            }
            return 0;
        }

        private void PrepareCryptLanes()
        {
            var physics = Runner.GetPhysicsScene();
            var arena = BeastArena();
            for (int i = 0; i < CryptCombat.LaneCount; i++)
            {
                var direction = CryptCombat.LaneRotation(transform.rotation, i) * Vector3.forward;
                float maximum = Pattern == BossPattern.CryptSentence ? Crypt.Sentence.Range : Crypt.WaveReach(i, Attack.Range);
                CryptLaneLengths.Set(i, CryptGroundReach(physics, arena, transform.position, direction, maximum, SpawnPosition.y));
            }
        }

        private bool PlanCryptStrips(PhysicsScene physics, ExpeditionScene arena, Vector3 origin, Quaternion rotation,
            BossPattern pattern, float floor, out Vector2 footprint, out Vector2 lengths)
        {
            footprint = pattern == BossPattern.CryptFeint ? Crypt.FeintStrips : definition.AshSize;
            var forward = rotation * Vector3.forward;
            var right = rotation * Vector3.right;
            var first = new Vector3(origin.x, floor, origin.z) + forward * .8f;
            var side = right * CryptStripSeparation;
            lengths = new Vector2(
                CryptGroundReach(physics, arena, first - side, forward, footprint.y, floor),
                CryptGroundReach(physics, arena, first + side, forward, footprint.y, floor));

            // The middle corridor or one walkable lateral exit is enough. Cover can shorten either strip.
            float centerExit = definition.Attack(pattern, 0).Range + .55f;
            float sideExit = CryptStripSeparation + footprint.x * .5f + .55f;
            return CryptGroundReach(physics, arena, first, forward, centerExit, floor) >= centerExit ||
                CryptGroundReach(physics, arena, first, right, sideExit, floor) >= sideExit ||
                CryptGroundReach(physics, arena, first, -right, sideExit, floor) >= sideExit;
        }

        private bool CryptClear(Vector3 point)
        {
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) &&
                    !CryptCombat.HasSpace(point, obj.transform.position, 1.4f)) return false;
            return CryptSpaceClear(Runner.GetPhysicsScene(), point);
        }

        private bool CryptSpaceClear(PhysicsScene physics, Vector3 point) =>
            physics.OverlapCapsule(point + Vector3.up * .69f, point + Vector3.up * 2.07f, .65f,
                cryptOverlaps, 5, QueryTriggerInteraction.Ignore) == 0;

        private bool TryCryptPlacement(Vector3 center, float distance, int directionIndex, out Vector3 point,
            Vector3? avoid = null, float minimumSeparation = 0, Vector3? otherEcho = null)
        {
            var from = FlatDirection(center, transform.position);
            if (from == Vector3.zero) from = -transform.forward;
            for (int i = 0; i < 8; i++)
            {
                float angle = 45 * ((i + directionIndex) % 8);
                var candidate = center + Quaternion.Euler(0, angle, 0) * from * distance;
                if ((!avoid.HasValue || CryptCombat.HasSpace(candidate, avoid.Value, minimumSeparation)) &&
                    (!otherEcho.HasValue || CryptCombat.HasSpace(candidate, otherEcho.Value, 1.8f)) &&
                    TryCryptPosition(center, candidate, out point)) return true;
            }
            point = default;
            return false;
        }

        private bool TryCryptPosition(Vector3 center, Vector3 candidate, out Vector3 point)
        {
            return TryArenaGround(candidate, out point) && (BeastArena()?.IsInsideArena(point, .5f) ?? true) &&
                CryptClear(point) && CryptPathClear(Runner.GetPhysicsScene(), center, point);
        }

        internal bool TryCryptSkeletonGround(Vector3 position, out Vector3 ground) =>
            TryArenaGround(position, out ground) && (BeastArena()?.IsInsideArena(ground, .4f) ?? true);

        private bool CryptPathClear(PhysicsScene physics, Vector3 center, Vector3 point)
        {
            var path = point - center;
            int hits = physics.Raycast(center + Vector3.up * .8f, path.normalized, arenaGroundHits,
                path.magnitude, 5, QueryTriggerInteraction.Ignore);
            if (hits == arenaGroundHits.Length) return false;
            for (int i = 0; i < hits; i++)
                if (EncounterObstacle.BlocksPath(arenaGroundHits[i].collider)) return false;
            return true;
        }

        private void PrepareCryptStrike()
        {
            CryptChargePosture = 0;
            CryptReleased = false;
            if (Pattern == BossPattern.CryptStep) SetCryptVanished(true);
            if (Pattern == BossPattern.CryptRiposte && Step == 1)
            {
                var facing = FlatDirection(transform.position, Target.transform.position);
                if (facing != Vector3.zero) transform.rotation = Quaternion.LookRotation(facing);
            }
            if (CryptCombat.DescendingChain(Pattern) && Step == 0) CreateAsh();
            if (Pattern == BossPattern.CryptEchoes) PrepareCryptEchoes();
            if (Pattern == BossPattern.CryptReplay && Step == 1) PrepareCryptReplayEchoes();
            if (Pattern == BossPattern.CryptHands) BeginCryptHands(false);
            if (Pattern == BossPattern.CryptSouls) PrepareCryptSouls();
            if (Pattern is BossPattern.CryptWave or BossPattern.CryptSentence) PrepareCryptLanes();
            if (Pattern == BossPattern.CryptSentence) cryptHitboxes[CryptCombat.SentenceDamageSlot].BeginStrike();
        }

        private bool AdvanceCryptStep()
        {
            if (!CryptVanished || ElapsedTicks < CombatRules.Ticks(CryptStepArrival, Runner.DeltaTime)) return true;
            if (!TryArenaGround(CryptDestination, out var ground) || !CryptClear(ground))
            {
                CancelSequence();
                return false;
            }
            GetComponent<NetworkTransform>().Teleport(ground, Quaternion.LookRotation(CryptFacing));
            SetCryptVanished(false);
            return true;
        }

        private void SetCryptVanished(bool vanished)
        {
            if (!vanished && CryptVanished && !CryptClear(transform.position))
            {
                if (!TryCryptPlacement(transform.position, 1.65f, 3, out var retreat) &&
                    !TryCryptPlacement(transform.position, 3.3f, 3, out retreat) &&
                    !TryCryptPlacement(SpawnPosition, 2.65f, 0, out retreat) &&
                    !TryCryptPlacement(SpawnPosition, 5.3f, 0, out retreat)) return;
                GetComponent<NetworkTransform>().Teleport(retreat, transform.rotation);
            }
            CryptVanished = vanished;
            if (cryptBody != null) cryptBody.enabled = !vanished;
        }

        private void ResolveCryptAttack()
        {
            if (Pattern == BossPattern.CryptSentence) { ResolveCryptSentence(); return; }
            if (!CryptCasting) hitbox.Resolve(Attack);
            if (CryptReleased || State != BossState.Attacking || Health <= 0) return;
            CryptReleased = true;
            if (Pattern == BossPattern.CryptWave)
            {
                for (int i = 0; i < CryptCombat.LaneCount; i++)
                {
                    float length = CryptLaneLength(i);
                    float start = Crypt.WaveStart(Attack.Range, length);
                    float travel = length - start - Crypt.Wave.Range;
                    var direction = CryptCombat.LaneRotation(transform.rotation, i) * Vector3.forward;
                    if (travel > .05f && TryArenaGround(transform.position + direction * start, out var ground))
                        AddCryptHazard(CryptHazardKind.Wave, ground, direction, CryptCombat.WaveLaunchDelay, travel / Crypt.WaveSpeed);
                }
            }
            else if (Pattern == BossPattern.CryptCircle) SpawnCryptRituals();
            else if (Pattern == BossPattern.CryptLegion && BeastArena() is { } arena)
            {
                int desired = CryptCombat.BatchCount(TacticalRoll(421), CryptCombat.MinLegion,
                    Mathf.Clamp(Crypt.MaxSummons, CryptCombat.MinLegion, CryptCombat.SummonCapacity));
                int seed = (int)(TacticalRoll(431) * 16777216);
                int ready = FindCryptFormation(Runner.GetPhysicsScene(), arena, CryptDestination, desired, seed);
                if (ready >= CryptCombat.MinLegion)
                    for (int i = 0; i < ready; i++) SpawnCryptSkeleton(i, cryptFormation[i], default);
            }
        }

        private void ResolveCryptSentence()
        {
            var strike = cryptHitboxes[CryptCombat.SentenceDamageSlot];
            Vector3 origin = transform.position;
            var facing = transform.rotation;
            for (int i = 0; i < CryptCombat.LaneCount; i++)
            {
                float range = CryptLaneLength(i);
                if (range <= .05f) continue;
                var rotation = CryptCombat.LaneRotation(facing, i);
                var center = origin + rotation * Vector3.forward * (range * .5f);
                strike.transform.SetPositionAndRotation(center, rotation);
                strike.ResolveBeam(Crypt.Sentence, origin + Vector3.up, new Vector2(CryptCombat.SentenceWidth, range));
            }
        }

        private void RecordCryptCharge(float posture)
        {
            if (Pattern != BossPattern.CryptSentence || State != BossState.Preparation || posture <= 0) return;
            if (!CryptCombat.ShouldInterrupt(CryptChargePosture, posture, Crypt.SentencePosture) && Posture + posture < MaxPosture)
            {
                CryptChargePosture += posture;
                return;
            }
            CryptWeakenedUntil = TickTimer.CreateFromSeconds(Runner, Crypt.WeakenDuration);
            AddPosture(MaxPosture);
        }

        private bool TryCryptActorGround(PhysicsScene physics, ExpeditionScene arena, Vector3 position, out Vector3 ground) =>
            TryArenaGround(physics, position, arena.BossSpawn.position.y, out ground) &&
            arena.IsInsideArena(ground, .75f) && CryptSpaceClear(physics, ground);

        private int FindCryptFormation(PhysicsScene physics, ExpeditionScene arena, Vector3 center, int requested, int seed)
        {
            int count = 0;
            float angle = BossTacticsRules.Roll(seed, 0, 421) * 360;
            for (int i = 0; i < 24 && count < requested; i++)
            {
                float radius = i < 8 ? 2.25f : i < 16 ? 3.2f : 4.15f;
                var candidate = center + Quaternion.Euler(0, angle + (i * 3 % 8) * 45 + (i / 8) * 22.5f, 0) * Vector3.forward * radius;
                if (!TryCryptActorGround(physics, arena, candidate, out var point) || !CryptPathClear(physics, center, point)) continue;
                bool overlap = false;
                for (int j = 0; j < count; j++) overlap |= !CryptCombat.HasSpace(point, cryptFormation[j], 1.35f);
                if (!overlap) cryptFormation[count++] = point;
            }
            return count;
        }

        private int PlanCryptRituals(PhysicsScene physics, ExpeditionScene arena, int wanted, int seed)
        {
            int count = 0;
            var origin = arena.BossSpawn.position;
            for (int i = 0; i < 96 && count < wanted; i++)
            {
                float x = Mathf.Lerp(-20, 20, BossTacticsRules.Roll(seed, i, 449));
                float z = Mathf.Lerp(-18, 18, BossTacticsRules.Roll(seed, i, 451));
                var candidate = origin + new Vector3(x, 0, z);
                if (!TryCryptActorGround(physics, arena, candidate, out var point)) continue;
                bool overlap = false;
                for (int j = 0; j < count; j++)
                    overlap |= !CryptCombat.HasSpace(point, plannedCryptRituals[j].Center, Crypt.CircleRadius * 2);
                if (overlap || FindCryptFormation(physics, arena, point, 1, seed + i) == 0) continue;
                plannedCryptRituals[count++] = new CryptRitual { Center = point, Skeleton = cryptFormation[0] };
            }
            return count;
        }

        private void SpawnCryptRituals()
        {
            if (Crypt.Focus == null) return;
            for (int i = 0; i < CryptRitualCount; i++)
            {
                var ritual = CryptRituals[i];
                var source = Runner.Spawn(Crypt.Focus, ritual.Center, Quaternion.identity, null,
                    (runner, obj) => obj.GetComponent<EncounterFocus>().Initialize(runner, ParticipantCount, Crypt.CircleLifetime, Crypt.CircleRadius));
                ritual.FocusId = source.Id;
                CryptRituals.Set(i, ritual);
                var point = ritual.Skeleton;
                var physics = Runner.GetPhysicsScene();
                if (!CryptSpaceClear(physics, point) && BeastArena() is { } arena &&
                    FindCryptFormation(physics, arena, ritual.Center, 1, Runner.Tick.Raw + i) > 0)
                    point = cryptFormation[0];
                SpawnCryptSkeleton(i, point, source.Id);
            }
        }

        private void SpawnCryptSkeleton(int slot, Vector3 position, NetworkId focus)
        {
            var prefab = Crypt.Skeletons[slot % Crypt.Skeletons.Length];
            if (prefab == null) return;
            var direction = FlatDirection(position, Target.transform.position);
            var facing = direction != Vector3.zero ? Quaternion.LookRotation(direction) : transform.rotation;
            var summon = Runner.Spawn(prefab, position, facing, null,
                (runner, obj) => obj.GetComponent<EncounterSummon>().Initialize(runner, Object, slot, Crypt.SummonLifetime, CryptSkeletonVisual.FormSeconds, focus));
            CryptSummons.Set(slot, summon.Id);
        }

        private void UpdateCryptEncounter()
        {
            for (int i = 0; i < CryptRitualCount; i++)
            {
                var ritual = CryptRituals[i];
                if (ritual.FocusId == default) continue;
                var focus = CryptFocus(ritual.FocusId);
                if (focus != null && focus.Active) continue;
                if (focus != null && focus.Broken)
                {
                    CryptWeakenedUntil = TickTimer.CreateFromSeconds(Runner, Crypt.WeakenDuration);
                    ritual.BreakTick = CryptFocusBreakTick = Runner.Tick.Raw;
                    for (int slot = 0; slot < CryptSummons.Length; slot++)
                        if (CryptSummonAt(slot) is { } skeleton && skeleton.LinkedFocus == ritual.FocusId)
                        {
                            Runner.Despawn(skeleton.Object);
                            CryptSummons.Set(slot, default);
                        }
                }
                if (focus != null) Runner.Despawn(focus.Object);
                ritual.FocusId = default;
                CryptRituals.Set(i, ritual);
            }
        }

        private void ClearCryptEncounter()
        {
            CryptVanished = false;
            ClearCryptStrike(true);
            for (int i = 0; i < CryptRitualCount; i++)
                if (CryptFocus(CryptRituals[i].FocusId) is { } focus) Runner.Despawn(focus.Object);
            CryptRituals.Clear();
            CryptRitualCount = 0;
            for (int i = 0; i < CryptSummons.Length; i++)
            {
                if (Runner.TryFindObject(CryptSummons[i], out var summon)) Runner.Despawn(summon);
                CryptSummons.Set(i, default);
            }
            CryptWeakenedUntil = TickTimer.None;
            CryptPhaseHandsReady = TickTimer.None;
            CryptPactTick = CryptFocusBreakTick = 0;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter))
                    hunter.ClearMovementSlow();
        }

        private void ClearCryptStrike(bool clearHazards)
        {
            SetCryptVanished(false);
            CryptChargePosture = 0;
            CryptReleased = false;
            if (clearHazards)
            {
                CryptHandCount = 0;
                CryptEchoesRemaining = 0;
                CryptEchoTarget = null;
                for (int i = 0; i < CryptHazards.Length; i++) CryptHazards.Set(i, default);
            }
        }
    }
}
