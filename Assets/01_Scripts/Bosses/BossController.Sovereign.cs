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
        [Networked, Capacity(SovereignCombat.MoveCapacity + 1)] private NetworkArray<TickTimer> RuinCooldowns => default;
        [Networked, Capacity(SovereignCombat.ObstacleCapacity)] private NetworkArray<NetworkId> RuinWalls => default;
        [Networked, Capacity(3)] private NetworkArray<NetworkId> RuinPillars => default;
        [Networked, Capacity(2)] private NetworkArray<NetworkId> RuinGuardians => default;
        [Networked] private BossPattern LastRuinMove { get; set; }
        [Networked] private BossPattern PreviousRuinMove { get; set; }
        [Networked] private int RoyalChainsUsed { get; set; }
        [Networked] private TickTimer RuinUltimateLock { get; set; }
        [Networked] private TickTimer RuinGuardianLock { get; set; }
        [Networked] private TickTimer RuinProtectionEnd { get; set; }
        [Networked] private TickTimer RuinVulnerability { get; set; }
        private readonly float[] ruinWeights = new float[SovereignCombat.MoveCapacity + 1];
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

        private void ApproachSovereign(Vector3 offset, float distance)
        {
            if (ruinHitboxes == null || ruinHitboxes.Length != SovereignCombat.HazardCapacity)
            {
                if (distance <= definition.PreferredDistance && Vector3.Angle(transform.forward, offset) <= 8)
                    BeginSequence(definition.Sequence(SequenceNumber, Phase, Difficulty));
                else ApproachSovereignTarget(offset, distance);
                return;
            }
            if (Vector3.Angle(transform.forward, offset) <= 8 && ChooseSovereignMove(distance, out var move, out int index))
            {
                PreviousRuinMove = LastRuinMove;
                LastRuinMove = move.Pattern;
                RuinCooldowns.Set(index, TickTimer.CreateFromSeconds(Runner, move.Cooldown));
                if (Phase == 3)
                {
                    if (move.Pattern == BossPattern.RoyalWaveChain) RoyalChainsUsed |= 1;
                    if (move.Pattern == BossPattern.RoyalAreaChain) RoyalChainsUsed |= 2;
                }
                if (SovereignCombat.Ultimate(move.Pattern))
                {
                    var timing = Sovereign.Cast(move.Pattern).Timing;
                    RuinUltimateLock = TickTimer.CreateFromSeconds(Runner,
                        timing.Windup + timing.Active + timing.Recovery + Sovereign.UltimateBreather);
                }
                BeginSequence(move.Pattern);
                return;
            }
            ApproachSovereignTarget(offset, distance);
        }

        private void ApproachSovereignTarget(Vector3 offset, float distance)
        {
            if (distance <= definition.PreferredDistance) { State = BossState.Idle; return; }
            Vector3 origin = transform.position;
            Vector3 forward = offset.normalized;
            float stride = Mathf.Min(definition.MoveSpeed * Runner.DeltaTime, distance - definition.PreferredDistance);
            if ((ClipBossDestination(origin + forward * 1.8f) - origin).sqrMagnitude < 1.2f)
            {
                Vector3 left = Quaternion.Euler(0, -62, 0) * forward;
                Vector3 right = Quaternion.Euler(0, 62, 0) * forward;
                forward = (ClipBossDestination(origin + left * 2) - origin).sqrMagnitude >=
                    (ClipBossDestination(origin + right * 2) - origin).sqrMagnitude ? left : right;
            }
            State = BossState.Approach;
            transform.position = ClipBossDestination(origin + forward * stride);
        }

        private SovereignMove RuinMove(int index) => index == SovereignCombat.MoveCapacity ? Sovereign.Finale :
            index < Sovereign.Moves.Length ? Sovereign.Moves[index] : null;

        private bool ChooseSovereignMove(float distance, out SovereignMove chosen, out int index)
        {
            chosen = null;
            index = -1;
            bool secondary = AnyRuinActor(RuinGuardians) || AnyRuinActor(RuinWalls) || ActiveRuinPillarCount() > 0;
            bool guardianBusy = !RuinGuardianLock.ExpiredOrNotRunning(Runner);
            bool occupied = secondary || HasRuinHazards() || guardianBusy;
            float total = 0;
            for (int i = 0; i < ruinWeights.Length; i++)
            {
                ruinWeights[i] = 0;
                var move = RuinMove(i);
                if (move == null || move.Phase > Phase || move.Reach < distance || !RuinCooldowns[i].ExpiredOrNotRunning(Runner) ||
                    occupied && !SovereignCombat.AllowsSecondary(move.Pattern) ||
                    guardianBusy && !SovereignCombat.AllowsGuardianAttack(move.Pattern) ||
                    SovereignCombat.Ultimate(move.Pattern) && !RuinUltimateLock.ExpiredOrNotRunning(Runner)) continue;
                if (move.Pattern == BossPattern.RuinVortex && !CanCastRuinVortex(Target.transform.position)) continue;
                if (move.Pattern is BossPattern.RuinGuardians or BossPattern.RuinPillars &&
                    (Sovereign.BladeGuardian == null || Sovereign.StaffGuardian == null || Sovereign.PillarPrefab == null)) continue;

                float weight = move.Weight * (SequenceNumber > 0 && move.Pattern == LastRuinMove ? .10f :
                    SequenceNumber > 1 && move.Pattern == PreviousRuinMove ? .48f : 1);
                if (Phase == 1 && SequenceNumber < 2)
                    weight *= move.Pattern is BossPattern.Sweep or BossPattern.FrontalPair ? 5 : .22f;
                if (ParticipantCount > 1 && move.Pattern is BossPattern.RuinRain or BossPattern.RuinArsenal) weight *= 1.3f;
                // Both legacy recovery opportunities remain reachable in every final phase.
                if (Phase == 3 && !occupied && ((move.Pattern == BossPattern.RoyalWaveChain && (RoyalChainsUsed & 1) == 0 && SequenceNumber == 0) ||
                    (move.Pattern == BossPattern.RoyalAreaChain && (RoyalChainsUsed & 2) == 0 && SequenceNumber >= 2)))
                { chosen = move; index = i; return true; }
                ruinWeights[i] = weight;
                total += weight;
            }
            if (total <= 0) return false;
            uint hash = unchecked((uint)Runner.Tick.Raw * 747796405u + (uint)Attempt * 2891336453u + (uint)SequenceNumber * 277803737u);
            hash ^= hash >> 16;
            float roll = (hash & 0xFFFF) / 65536f * total;
            for (int i = 0; i < ruinWeights.Length; i++)
            {
                if (ruinWeights[i] <= 0) continue;
                chosen = RuinMove(i);
                index = i;
                roll -= ruinWeights[i];
                if (roll < 0) break;
            }
            return chosen != null;
        }

        private bool HasRuinHazards()
        {
            for (int i = 0; i < RuinHazards.Length; i++)
                if (RuinHazards[i].Kind != RuinHazardKind.None) return true;
            return false;
        }

        private bool AnyRuinActor(NetworkArray<NetworkId> actors)
        {
            for (int i = 0; i < actors.Length; i++)
                if (Runner.TryFindObject(actors[i], out var obj) && obj.IsValid) return true;
            return false;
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

        private void ResetSovereignCadence()
        {
            ClearRuinActors();
            for (int i = 0; i < RuinCooldowns.Length; i++) RuinCooldowns.Set(i, TickTimer.None);
            PreviousRuinMove = LastRuinMove = BossPattern.Combo;
            RoyalChainsUsed = 0;
            RuinUltimateLock = RuinGuardianLock = RuinVulnerability = TickTimer.None;
            if (Phase == 1) SovereignPhaseTick = SovereignProtectionBrokenTick = 0;
        }

        private void ClearRuinActors()
        {
            DespawnRuinActors(RuinWalls);
            DespawnRuinActors(RuinPillars);
            DespawnRuinActors(RuinGuardians);
            RuinProtectionEnd = RuinVulnerability = RuinGuardianLock = TickTimer.None;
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
