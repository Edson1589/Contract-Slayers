using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [SerializeField] private MeleeHitbox[] ruinHitboxes;
        [Networked] public int SovereignPhaseTick { get; private set; }
        [Networked] public int SovereignProtectionBrokenTick { get; private set; }
        [Networked, Capacity(SovereignCombat.HazardCapacity)] public NetworkArray<RuinHazard> RuinHazards => default;
        [Networked, Capacity(SovereignCombat.ObstacleCapacity)] private NetworkArray<NetworkId> RuinWalls => default;
        [Networked, Capacity(3)] private NetworkArray<NetworkId> RuinPillars => default;
        [Networked, Capacity(2)] private NetworkArray<NetworkId> RuinGuardians => default;
        [Networked] private int RoyalChainsUsed { get; set; }
        [Networked] private TickTimer RuinProtectionEnd { get; set; }
        [Networked] private TickTimer RuinVulnerability { get; set; }
        private readonly Vector3[] ruinTargets = new Vector3[4];

        internal SovereignCombat Sovereign => definition.Sovereign;
        internal Vector3 SovereignArenaCenter => SpawnPosition;

        internal NetworkObject SovereignVisualActor(RuinHazardKind kind, int slot)
        {
            var id = kind switch
            {
                RuinHazardKind.Fracture => RuinWalls[slot],
                RuinHazardKind.Pillar => RuinPillars[slot],
                RuinHazardKind.Guardian => RuinGuardians[slot],
                _ => default
            };
            return Runner.TryFindObject(id, out var actor) && actor != null && actor.IsValid ? actor : null;
        }

        internal float SovereignPulseArc(BossPattern pattern, int step) =>
            pattern == BossPattern.RuinSectorPulse || pattern == BossPattern.RuinPairMagic && step == 1 ? Sovereign.SectorArc : 360;

        private bool CanPrepareRuinMove(BossPattern move)
        {
            if (Sovereign.Cast(definition.ActionPattern(move, 0)) != null &&
                (ruinHitboxes == null || ruinHitboxes.Length != SovereignCombat.HazardCapacity)) return false;
            var forward = transform.forward;
            return move switch
            {
                BossPattern.RuinVortex => CanCastRuinVortex(Target.transform.position),
                BossPattern.RuinFinale => HasRuinFinaleExits(),
                BossPattern.RuinFracture => Sovereign.FracturePrefab != null &&
                    RuinWallHasExit(Target.transform.position + forward * 2.25f, transform.right, forward),
                BossPattern.RuinFractureChain => Sovereign.FracturePrefab != null &&
                    RuinWallHasExit(transform.position + forward * 5.1f, transform.right, forward),
                BossPattern.RuinGuardians => Sovereign.BladeGuardian != null && Sovereign.StaffGuardian != null,
                BossPattern.RuinPillars => Sovereign.PillarPrefab != null,
                _ => true
            };
        }

        private bool HasRuinFinaleExits()
        {
            float radius = Sovereign.KingdomEnd.Range;
            float halfArc = Sovereign.SectorArc * .5f;
            foreach (var player in Runner.ActivePlayers)
            {
                if (!Runner.TryGetPlayerObject(player, out var obj) ||
                    !obj.TryGetComponent<HunterController>(out var hunter) || !hunter.IsStanding) continue;
                var origin = obj.transform.position;
                var offset = Vector3.ProjectOnPlane(origin - SpawnPosition, Vector3.up);
                if (offset.magnitude > radius || Vector3.Angle(transform.forward, offset) > halfArc) continue;
                ashHitbox.transform.position = origin;
                if (FinaleExit(SpawnPosition + offset.normalized * (radius + .9f))) continue;
                var rightExit = SpawnPosition + Quaternion.Euler(0, halfArc + 9, 0) * transform.forward * Mathf.Max(2, offset.magnitude);
                var leftExit = SpawnPosition + Quaternion.Euler(0, -halfArc - 9, 0) * transform.forward * Mathf.Max(2, offset.magnitude);
                if (!FinaleExit(rightExit) && !FinaleExit(leftExit)) return false;

                bool FinaleExit(Vector3 point) => (point - origin).sqrMagnitude <= 64 && TryArenaGround(point, out var floor) &&
                    !ashHitbox.AreaHasCover(Runner.GetPhysicsScene(), floor + Vector3.up);
            }
            return true;
        }

        private int ActiveRuinPillarCount()
        {
            if (RuinProtectionEnd.ExpiredOrNotRunning(Runner)) return 0;
            int count = 0;
            for (int i = 0; i < RuinPillars.Length; i++)
                if (Runner.TryFindObject(RuinPillars[i], out var obj) && obj.TryGetComponent<EncounterFocus>(out var focus) && focus.Active) count++;
            return count;
        }

        private float SovereignIncomingMultiplier() => Sovereign.Protection(ActiveRuinPillarCount()) *
            (RuinVulnerability.ExpiredOrNotRunning(Runner) ? 1 : Sovereign.BrokenProtectionDamage);

        private void OpenSovereignCore()
        {
            if (monolithCore == null || Step + 1 < StrikeCount ||
                !(SovereignCombat.Ultimate(ActionPattern) || LaterBossRules.IsRoyalChain(Pattern) || ActionPattern == BossPattern.DoubleSlam)) return;
            CoreExposure = TickTimer.CreateFromSeconds(Runner, Mathf.Min(Sovereign.CoreDuration, RecoverySeconds));
            monolithCore.enabled = true;
        }

        private void CloseSovereignCore()
        {
            CoreExposure = TickTimer.None;
            if (monolithCore != null) monolithCore.enabled = false;
        }

        private void ClearRuinActors()
        {
            DespawnRuinActors(RuinWalls);
            DespawnRuinActors(RuinPillars);
            DespawnRuinActors(RuinGuardians);
            RuinProtectionEnd = RuinVulnerability = TickTimer.None;
        }

        private void DespawnRuinActors(NetworkArray<NetworkId> actors)
        {
            for (int i = 0; i < actors.Length; i++)
            {
                if (Runner.TryFindObject(actors[i], out var obj) && obj.IsValid) Runner.Despawn(obj);
                actors.Set(i, default);
            }
        }

        private void ClearSovereignStrike()
        {
            CloseSovereignCore();
            for (int i = 0; i < RuinHazards.Length; i++) RuinHazards.Set(i, default);
            ClearRuinPull();
        }

        private void ClearRuinPull()
        {
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter))
                    hunter.ApplyEncounterPull(Vector3.zero);
        }
    }
}
