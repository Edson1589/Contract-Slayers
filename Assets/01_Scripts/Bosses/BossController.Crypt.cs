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
        [Networked] private TickTimer CryptWeakenedUntil { get; set; }
        [Networked] private NetworkId CryptFocusId { get; set; }
        [Networked] private float CryptChargePosture { get; set; }
        [Networked] private NetworkBool CryptReleased { get; set; }
        [Networked] public Vector3 CryptDestination { get; private set; }
        [Networked] public Vector3 CryptFacing { get; private set; }
        [Networked] public NetworkBool CryptVanished { get; private set; }
        [Networked] public int CryptPactTick { get; private set; }
        [Networked] public int CryptFocusBreakTick { get; private set; }
        [Networked] public Vector3 CryptBrokenFocusPosition { get; private set; }
        [Networked] private TickTimer CryptDebrisUntil { get; set; }
        [Networked, Capacity(CryptCombat.LaneCount)] private NetworkArray<float> CryptLaneLengths => default;
        [Networked] private Vector2 CryptStripLengths { get; set; }

        private const float CryptStripSeparation = 2.5f;
        private readonly Vector3[] cryptFormation = new Vector3[CryptCombat.SummonCapacity];
        private readonly Collider[] cryptOverlaps = new Collider[24];
        private readonly RaycastHit[] arenaGroundHits = new RaycastHit[16];
        public CryptCombat Crypt => definition.Crypt;
        internal float CryptStepArrival => Mathf.Min(Crypt.StepReappearTime, Mathf.Max(.1f, AttackTiming.Windup - .28f));
        internal float CryptFeintBeat => TimingFor(BossPattern.Overhead).Windup;
        public bool CryptWeakened => IsExecutioner && !CryptWeakenedUntil.ExpiredOrNotRunning(Runner);
        public bool CryptDebrisVisible => !CryptDebrisUntil.ExpiredOrNotRunning(Runner);
        public bool CryptCasting => Pattern is BossPattern.CryptLegion or BossPattern.CryptCircle or BossPattern.CryptEchoes
            or BossPattern.CryptHands or BossPattern.CryptSouls;
        internal EncounterFocus CryptVisualFocus =>
            Runner.TryFindObject(CryptFocusId, out var obj) ? obj.GetComponent<EncounterFocus>() : null;
        internal EncounterSummon CryptVisualSummon(int slot) =>
            Runner.TryFindObject(CryptSummons[slot], out var obj) ? obj.GetComponent<EncounterSummon>() : null;

        internal bool CryptSummonLinked(NetworkId focus) =>
            focus != default && focus == CryptFocusId && Runner.TryFindObject(focus, out var obj) &&
            obj.TryGetComponent<EncounterFocus>(out var source) && source.Active;
        internal float CryptLaneLength(int lane) => CryptLaneLengths[lane];

        private bool PrepareCryptMove(BossPattern pattern)
        {
            if (pattern == BossPattern.CryptStep) return PrepareCryptStep(0);
            if (pattern is BossPattern.CryptLegion or BossPattern.CryptCircle)
            {
                if (Crypt.Skeletons.Length == 0 || pattern == BossPattern.CryptCircle && Crypt.Focus == null ||
                    CryptFocusId != default) return false;
                for (int i = 0; i < CryptSummons.Length; i++)
                    if (Runner.TryFindObject(CryptSummons[i], out _)) return false;
                int minimum = pattern == BossPattern.CryptCircle ? 2 : CryptCombat.MinLegion;
                int attempts = pattern == BossPattern.CryptCircle ? 1 : 8;
                for (int i = 0; i < attempts; i++)
                {
                    if (!TryCryptPlacement(transform.position, 4.5f, 1 + i, out var destination) ||
                        FindCryptFormation(destination, minimum) < minimum) continue;
                    CryptDestination = destination;
                    return true;
                }
                return false;
            }
            if (pattern == BossPattern.CryptHands)
                return CryptHandCount == 0 && PlanCryptHandBatch(Target.transform.position) >= CryptCombat.MinHands;
            if (pattern == BossPattern.CryptEchoes)
                return TryCryptEchoPosition(Target.transform.position, 2, out _);
            if (pattern == BossPattern.CryptSouls)
                return PlanCryptSouls() >= CryptCombat.MinSouls;
            if (pattern is BossPattern.CryptWave or BossPattern.CryptSentence)
            {
                var facing = FlatDirection(transform.position, Target.transform.position);
                if (facing != Vector3.zero) transform.rotation = Quaternion.LookRotation(facing);
            }
            return true;
        }

        private bool PrepareCryptStep(int step)
        {
            int side = Mathf.FloorToInt(TacticalRoll(415 + step * 17) * 8);
            var target = Target.transform.position;
            if (!TryCryptPlacement(target, Crypt.LandingDistance, side, out var destination, transform.position, 1.65f) &&
                !TryCryptPlacement(target, Crypt.LandingDistance + .65f, side, out destination, transform.position, 1.65f)) return false;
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

        private void PrepareCryptStrips()
        {
            var physics = Runner.GetPhysicsScene();
            var arena = BeastArena();
            var forward = AshRotation * Vector3.forward;
            var first = AshCenter - forward * (definition.AshSize.y * .5f);
            var side = AshRotation * Vector3.right * CryptStripSeparation;
            CryptStripLengths = new Vector2(
                CryptGroundReach(physics, arena, first - side, forward, definition.AshSize.y, SpawnPosition.y),
                CryptGroundReach(physics, arena, first + side, forward, definition.AshSize.y, SpawnPosition.y));
        }

        private bool CryptClear(Vector3 point)
        {
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) &&
                    !CryptCombat.HasSpace(point, obj.transform.position, 1.4f)) return false;
            return Runner.GetPhysicsScene().OverlapCapsule(point + Vector3.up * .69f, point + Vector3.up * 2.07f, .65f,
                cryptOverlaps, 5, QueryTriggerInteraction.Ignore) == 0;
        }

        private bool TryCryptPlacement(Vector3 center, float distance, int directionIndex, out Vector3 point,
            Vector3? avoid = null, float minimumSeparation = 0)
        {
            var from = FlatDirection(center, transform.position);
            if (from == Vector3.zero) from = -transform.forward;
            for (int i = 0; i < 8; i++)
            {
                float angle = 45 * ((i + directionIndex) % 8);
                var candidate = center + Quaternion.Euler(0, angle, 0) * from * distance;
                if ((!avoid.HasValue || CryptCombat.HasSpace(candidate, avoid.Value, minimumSeparation)) &&
                    TryCryptPosition(center, candidate, out point)) return true;
            }
            point = default;
            return false;
        }

        private bool TryCryptPosition(Vector3 center, Vector3 candidate, out Vector3 point)
        {
            return TryArenaGround(candidate, out point) && CryptClear(point) && CryptPathClear(Runner.GetPhysicsScene(), center, point);
        }

        private bool CryptPathClear(PhysicsScene physics, Vector3 center, Vector3 point)
        {
            var path = point - center;
            int hits = physics.Raycast(center + Vector3.up * .8f, path.normalized, arenaGroundHits,
                path.magnitude, 5, QueryTriggerInteraction.Ignore);
            if (hits == arenaGroundHits.Length) return false;
            for (int i = 0; i < hits; i++)
                if (arenaGroundHits[i].collider.GetComponentInParent<Combatant>() == null) return false;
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
            if (Pattern == BossPattern.CryptReplay && Step == 1) PrepareCryptReplayEcho();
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
                float start = Crypt.WaveStart(Attack.Range);
                for (int i = 0; i < CryptCombat.LaneCount; i++)
                {
                    float travel = CryptLaneLength(i) - start - Crypt.Wave.Range;
                    var direction = CryptCombat.LaneRotation(transform.rotation, i) * Vector3.forward;
                    if (travel > .05f && TryArenaGround(transform.position + direction * start, out var ground))
                        AddCryptHazard(CryptHazardKind.Wave, ground, direction, CryptCombat.WaveLaunchDelay, travel / Crypt.WaveSpeed);
                }
            }
            else if (Pattern == BossPattern.CryptCircle && Crypt.Focus != null &&
                TryArenaGround(CryptDestination, out var ground) && CryptClear(ground) && FindCryptFormation(ground, 2) >= 2)
            {
                var source = Runner.Spawn(Crypt.Focus, ground, Quaternion.identity, null,
                    (runner, obj) => obj.GetComponent<EncounterFocus>().Initialize(runner, ParticipantCount, Crypt.CircleLifetime, Crypt.CircleRadius));
                CryptFocusId = source.Id;
                SpawnCryptLegion(source.Id, 2);
            }
            else if (Pattern == BossPattern.CryptLegion)
            {
                int desired = CryptCombat.BatchCount(TacticalRoll(421), CryptCombat.MinLegion,
                    Mathf.Clamp(Crypt.MaxSummons, CryptCombat.MinLegion, CryptCombat.SummonCapacity));
                int ready = FindCryptFormation(CryptDestination, desired);
                if (ready >= CryptCombat.MinLegion) SpawnCryptLegion(default, ready);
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

        private int FindCryptFormation(Vector3 center, int requested)
        {
            int count = 0;
            int limit = Mathf.Min(requested, Mathf.Clamp(Crypt.MaxSummons, 2, CryptCombat.SummonCapacity));
            int attempts = limit > 2 ? 16 : 8;
            for (int i = 0; i < attempts && count < limit; i++)
            {
                if (!TryCryptPlacement(center, i < 8 ? 2.25f : 3.2f, i * 3, out var point)) continue;
                bool overlap = false;
                for (int j = 0; j < count; j++) overlap |= !CryptCombat.HasSpace(point, cryptFormation[j], 1.35f);
                if (!overlap) cryptFormation[count++] = point;
            }
            return count;
        }

        private void SpawnCryptLegion(NetworkId focus, int count)
        {
            if (Crypt.Skeletons.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                if (Runner.TryFindObject(CryptSummons[i], out _)) continue;
                var prefab = Crypt.Skeletons[i % Crypt.Skeletons.Length];
                if (prefab == null) continue;
                var position = cryptFormation[i];
                var summon = Runner.Spawn(prefab, position, Quaternion.LookRotation(FlatDirection(position, CryptDestination)), null,
                    (runner, obj) => obj.GetComponent<EncounterSummon>().Initialize(runner, Object, i, Crypt.SummonLifetime, 1.7f + .4f * i, focus));
                CryptSummons.Set(i, summon.Id);
            }
        }

        private void UpdateCryptEncounter()
        {
            if (CryptFocusId == default) return;
            if (!Runner.TryFindObject(CryptFocusId, out var obj)) { ClearCryptFocus(false); return; }
            var focus = obj.GetComponent<EncounterFocus>();
            if (!focus.Active)
            {
                if (focus.Broken)
                {
                    CryptWeakenedUntil = TickTimer.CreateFromSeconds(Runner, Crypt.WeakenDuration);
                    CryptBrokenFocusPosition = obj.transform.position;
                    CryptFocusBreakTick = Runner.Tick.Raw;
                    CryptDebrisUntil = TickTimer.CreateFromSeconds(Runner, Crypt.CircleHoldout);
                }
                ClearCryptFocus(focus.Broken);
            }
        }

        private void ClearCryptFocus(bool removeLinked)
        {
            if (removeLinked)
                for (int i = 0; i < CryptSummons.Length; i++)
                    if (Runner.TryFindObject(CryptSummons[i], out var summon) && summon.GetComponent<EncounterSummon>().LinkedFocus == CryptFocusId)
                    { Runner.Despawn(summon); CryptSummons.Set(i, default); }
            if (Runner.TryFindObject(CryptFocusId, out var focus)) Runner.Despawn(focus);
            CryptFocusId = default;
        }

        private void ClearCryptEncounter()
        {
            CryptVanished = false;
            ClearCryptStrike(true);
            ClearCryptFocus(false);
            for (int i = 0; i < CryptSummons.Length; i++)
            {
                if (Runner.TryFindObject(CryptSummons[i], out var summon)) Runner.Despawn(summon);
                CryptSummons.Set(i, default);
            }
            CryptWeakenedUntil = CryptDebrisUntil = TickTimer.None;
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
