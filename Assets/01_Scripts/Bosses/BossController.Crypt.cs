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

        private readonly Vector3[] cryptFormation = new Vector3[CryptCombat.SummonCapacity];
        private readonly Collider[] cryptOverlaps = new Collider[24];
        private readonly RaycastHit[] arenaGroundHits = new RaycastHit[16];
        public CryptCombat Crypt => definition.Crypt;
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

        private bool PrepareCryptMove(BossPattern pattern)
        {
            if (pattern == BossPattern.CryptStep)
            {
                int side = Mathf.FloorToInt(TacticalRoll(415) * 8);
                if (!TryCryptPlacement(Target.transform.position, Crypt.LandingDistance, side, out var destination)) return false;
                CryptDestination = destination;
                CryptFacing = FlatDirection(destination, Target.transform.position);
            }
            if (pattern is BossPattern.CryptLegion or BossPattern.CryptCircle)
            {
                if (Crypt.Skeletons.Length == 0 || pattern == BossPattern.CryptCircle && Crypt.Focus == null ||
                    CryptFocusId != default) return false;
                for (int i = 0; i < CryptSummons.Length; i++)
                    if (Runner.TryFindObject(CryptSummons[i], out _)) return false;
                var center = transform.position;
                if (!TryCryptPlacement(center, 4.5f, 1, out var destination) || FindCryptFormation(destination, 2) < 2) return false;
                CryptDestination = destination;
            }
            if (pattern == BossPattern.CryptHands && !TryArenaGround(Target.transform.position, out _)) return false;
            if (pattern == BossPattern.CryptEchoes && !FindCryptEchoes(false)) return false;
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
            var physics = Runner.GetPhysicsScene();
            for (int i = 0; i < 8; i++)
            {
                float angle = 45 * ((i + directionIndex) % 8);
                var candidate = center + Quaternion.Euler(0, angle, 0) * from * distance;
                if (avoid.HasValue && !CryptCombat.HasSpace(candidate, avoid.Value, minimumSeparation) ||
                    !TryArenaGround(candidate, out point) || !CryptClear(point)) continue;
                var path = point - center;
                int hits = physics.Raycast(center + Vector3.up * .8f, path.normalized, arenaGroundHits,
                    path.magnitude, 5, QueryTriggerInteraction.Ignore);
                bool blocked = hits == arenaGroundHits.Length;
                for (int j = 0; j < hits && !blocked; j++)
                    blocked = arenaGroundHits[j].collider.GetComponentInParent<Combatant>() == null;
                if (!blocked) return true;
            }
            point = default;
            return false;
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
            if (Pattern == BossPattern.CryptEchoes) PrepareCryptEchoes(false);
            if (Pattern == BossPattern.CryptReplay && Step == 1) PrepareCryptEchoes(true);
            if (Pattern == BossPattern.CryptHands) PrepareCryptHands();
            if (Pattern == BossPattern.CryptSouls) PrepareCryptSouls();
        }

        private bool AdvanceCryptStep()
        {
            if (!CryptVanished || ElapsedTicks < CombatRules.Ticks(Crypt.StepReappearTime, Runner.DeltaTime)) return true;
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
                    !TryCryptPlacement(SpawnPosition, 2.65f, 0, out retreat)) return;
                GetComponent<NetworkTransform>().Teleport(retreat, transform.rotation);
            }
            CryptVanished = vanished;
            if (cryptBody != null) cryptBody.enabled = !vanished;
        }

        private void ResolveCryptAttack()
        {
            if (!CryptCasting) hitbox.Resolve(Attack);
            if (CryptReleased || State != BossState.Attacking || Health <= 0) return;
            CryptReleased = true;
            if (Pattern == BossPattern.CryptWave)
            {
                Vector3 from = transform.position + transform.forward * (Attack.Range + Crypt.Wave.Range);
                if (!hitbox.AreaHasCover(Runner.GetPhysicsScene(), from + Vector3.up))
                    AddCryptHazard(CryptHazardKind.Wave, from, transform.forward, .35f, Crypt.WaveLifetime);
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
                int desired = ParticipantCount >= 3 ? 3 : 2;
                int ready = FindCryptFormation(CryptDestination, desired);
                if (ready >= 2) SpawnCryptLegion(default, ready);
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
            for (int i = 0; i < 8 && count < limit; i++)
            {
                if (!TryCryptPlacement(center, 2.25f, i * 3, out var point)) continue;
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
                for (int i = 0; i < CryptHazards.Length; i++) CryptHazards.Set(i, default);
        }
    }
}
