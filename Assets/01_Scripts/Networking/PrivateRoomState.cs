using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class PrivateRoomState : NetworkBehaviour
    {
        [Networked, Capacity(4)] public NetworkDictionary<PlayerRef, RoomMember> Members => default;
        [Networked, Capacity(4)] public NetworkDictionary<PlayerRef, NetworkString<_32>> HunterNames => default;
        [Networked] public NetworkBool Proposed { get; private set; }
        [Networked] public NetworkBool InRefuge { get; private set; }
        [Networked] public NetworkBool Travelling { get; private set; }
        [Networked] public NetworkBool VictoryConfirmed { get; private set; }
        [Networked] public NetworkBool ResultConfirmed { get; private set; }
        [Networked] public int ArenaReadyCount { get; private set; }
        [Networked] public NetworkString<_64> AttemptId { get; private set; }
        [Networked] public int SceneGeneration { get; private set; }
        [Networked] public int Revision { get; private set; }
        [Networked] public NetworkString<_64> ContractId { get; private set; }
        [Networked] public int ProposalRevision { get; private set; }
        [Networked] public int ProposalNumber { get; private set; }
        [Networked] public PlayerRef HostPlayer { get; private set; }
        [Networked] public PlayerRef ProposedBy { get; private set; }
        [Networked] public NetworkString<_32> ProposerName { get; private set; }
        [Networked] public TickTimer DepartureCountdown { get; private set; }
        [Networked] public EncounterCondition Condition { get; private set; }
        private TrialSession session;

        public override void Spawned()
        {
            Runner.MakeDontDestroyOnLoad(gameObject);
            session = TrialSession.Active;
            if (session != null) session.AttachRoom(this);
            if (HasStateAuthority)
            {
                InRefuge = true;
                HostPlayer = Runner.LocalPlayer;
                ContractId = PlayerProfile.InitialContractId;
                foreach (var player in Runner.ActivePlayers) AddMember(player);
            }
        }

        public void AddMember(PlayerRef player)
        {
            if (!HasStateAuthority || Members.ContainsKey(player) || Members.Count >= PrivateRoomRules.Capacity) return;
            if (player == Runner.LocalPlayer) HostPlayer = player;
            Members.Add(player, new RoomMember { ProfileRevision = -1, SceneGeneration = -1 });
            ClearReady();
        }
        public void RemoveMember(PlayerRef player)
        {
            if (!HasStateAuthority || !Members.ContainsKey(player)) return;
            Members.Remove(player);
            HunterNames.Remove(player);
            if (ProposedBy == player) ProposedBy = PlayerRef.None;
            if (InRefuge) ClearReady();
            else Revision++;
        }
        private List<PlayerRef> Players()
        {
            var players = new List<PlayerRef>();
            foreach (var pair in Members) players.Add(pair.Key);
            return players;
        }
        private void ClearReady()
        {
            foreach (var player in Players()) Members.Set(player, PrivateRoomRules.ClearReady(Members[player]));
            CancelCountdown();
            // Reject intents sent before any roster, contract or loadout change.
            ProposalRevision++;
            Revision++;
        }

        public string MemberName(PlayerRef player) =>
            HunterNames.TryGet(player, out var alias) && alias.Length > 0 ? alias.ToString() : $"Cazador {player.PlayerId}";

        internal bool ProfileInUse(PlayerRef player, NetworkString<_64> profileId)
        {
            foreach (var pair in Members)
                if (pair.Key != player && pair.Value.ProfileReceived && pair.Value.ProfileId == profileId) return true;
            return false;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_HunterName(string alias, RpcInfo info = default)
        {
            if (!InRefuge || Travelling || !Members.ContainsKey(info.Source) || HunterNames.ContainsKey(info.Source)) return;
            HunterNames.Add(info.Source, PrivateRoomRules.NormalizeHunterName(alias));
            Revision++;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Propose(string id, int profileRevision, int proposalRevision, RpcInfo info = default)
        {
            if (!InRefuge || Travelling || DepartureCountdown.IsRunning ||
                !Members.TryGet(info.Source, out var member) || member.SceneGeneration != SceneGeneration || !HunterNames.ContainsKey(info.Source) ||
                !PrivateRoomRules.CanConfirm(member, profileRevision, proposalRevision, ProposalRevision) ||
                !PrivateRoomRules.CanReplaceProposal(Proposed, ContractId.ToString(), id, proposalRevision, ProposalRevision)) return;
            var contract = session?.FindContract(id);
            if (contract == null) return;
            Condition = EncounterCondition.None;
            ContractId = contract.Id;
            ProposedBy = info.Source;
            ProposerName = MemberName(info.Source);
            Proposed = true;
            ProposalNumber++;
            ClearReady();
            member.Ready = PrivateRoomRules.Eligible(member, contract.BossNumber, contract.DifficultyIndex);
            Members.Set(info.Source, member);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Profile(RoomMember loadout, bool canSave, int revision, RpcInfo info = default)
        {
            if (!InRefuge || Travelling || !Members.TryGet(info.Source, out var member) ||
                !PrivateRoomRules.ValidLoadout(loadout) || revision < member.ProfileRevision) return;
            if (member.ProfileReceived && revision == member.ProfileRevision)
            {
                if (member.CanSave == canSave) return;
                member.CanSave = canSave;
                Members.Set(info.Source, member);
                ClearReady();
                return;
            }
            if (ProfileInUse(info.Source, loadout.ProfileId)) return;
            bool firstLoadout = !member.ProfileReceived;
            // Only copy progression values; RPC payloads cannot grant readiness, payment or participation.
            loadout.ProfileReceived = true; loadout.CanSave = canSave; loadout.ProfileRevision = revision;
            loadout.SceneGeneration = member.SceneGeneration;
            member = loadout;
            member.Ready = false; member.Participant = false; member.RewardEligible = false; member.Saved = false;
            member.FeatEligible = false; member.EligibilityFailures = HuntEligibilityFailure.None;
            Members.Set(info.Source, member);
            ClearReady();
            if (Runner.TryGetPlayerObject(info.Source, out var obj) && obj.TryGetComponent<HunterController>(out var hunter))
                hunter.ApplyNetworkLoadout(member, initializeResources: firstLoadout);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer, TickAligned = false)]
        public void RPC_SetReady(bool ready, int profileRevision, int proposalRevision, string contractId, RpcInfo info = default)
        {
            if (!InRefuge || Travelling || !Proposed || proposalRevision != ProposalRevision ||
                contractId != ContractId.ToString() || !Members.TryGet(info.Source, out var member) || member.Ready == ready) return;
            if (ready && (DepartureCountdown.IsRunning || member.SceneGeneration != SceneGeneration ||
                !PrivateRoomRules.CanConfirm(member, profileRevision, proposalRevision, ProposalRevision) ||
                session == null || !session.Contract.IsAvailable ||
                !PrivateRoomRules.Eligible(member, session.Contract.BossNumber, session.Contract.DifficultyIndex))) return;
            member.Ready = ready;
            Members.Set(info.Source, member);
            if (!ready) CancelCountdown();
            Revision++;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_SceneReady(int generation, RpcInfo info = default)
        {
            if (generation != SceneGeneration || !Members.TryGet(info.Source, out var member)) return;
            member.SceneGeneration = generation; Members.Set(info.Source, member); Revision++;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Saved(string attemptId, RpcInfo info = default)
        {
            if (!Members.TryGet(info.Source, out var member) || !ResultConfirmed || !member.Participant ||
                attemptId != AttemptId.ToString()) return;
            member.Saved = true; Members.Set(info.Source, member); Revision++;
        }

        public bool AllReady
        {
            get
            {
                if (!Proposed || session == null || !session.Contract.IsAvailable) return false;
                if (HasStateAuthority)
                {
                    int connected = 0;
                    foreach (var player in Runner.ActivePlayers)
                    {
                        if (!Members.ContainsKey(player)) return false;
                        connected++;
                    }
                    if (connected != Members.Count) return false;
                }
                var contract = session.Contract;
                foreach (var pair in Members)
                {
                    if (pair.Value.SceneGeneration != SceneGeneration ||
                        !PrivateRoomRules.ReadyFor(pair.Value, contract.BossNumber, contract.DifficultyIndex) ||
                        HasStateAuthority && (!Runner.TryGetPlayerObject(pair.Key, out var obj) || !obj.IsValid)) return false;
                }
                return Members.Count > 0 && EncounterConditionRules.Compatible(contract.BossNumber, contract.DifficultyIndex, Condition);
            }
        }
        public int ReadyCount
        {
            get
            {
                int count = 0;
                foreach (var pair in Members) if (pair.Value.Ready) count++;
                return count;
            }
        }

        internal bool TryStartCountdown(int proposalRevision)
        {
            if (!HasStateAuthority || !InRefuge || Travelling || DepartureCountdown.IsRunning ||
                proposalRevision != ProposalRevision || session == null || !session.HostCanDepart || !AllReady || !AllPaymentsSaved) return false;
            DepartureCountdown = TickTimer.CreateFromSeconds(Runner, PrivateRoomRules.DepartureSeconds);
            Revision++;
            return true;
        }

        private void CancelCountdown()
        {
            if (!DepartureCountdown.IsRunning) return;
            DepartureCountdown = TickTimer.None;
            Revision++;
        }
        public bool AllPaymentsSaved
        {
            get
            {
                foreach (var pair in Members)
                    if (ResultConfirmed && pair.Value.Participant && !pair.Value.Saved) return false;
                return true;
            }
        }
        public bool StartTravel(bool refuge)
        {
            if (!HasStateAuthority || Travelling || !AllPaymentsSaved ||
                (!refuge && InRefuge && (!DepartureCountdown.Expired(Runner) || !AllReady))) return false;
            foreach (var player in Players())
            {
                var member = Members[player];
                member.Participant = !refuge;
                member.RewardEligible = false; member.Saved = false; member.Ready = false; member.SceneGeneration = -1;
                member.FeatEligible = false; member.EligibilityFailures = HuntEligibilityFailure.None;
                Members.Set(player, member);
            }
            Travelling = true; InRefuge = false; SceneGeneration++;
            DepartureCountdown = TickTimer.None;
            VictoryConfirmed = false; ResultConfirmed = false; AttemptId = ""; ArenaReadyCount = 0; Revision++;
            Runner.SessionInfo.IsOpen = false;
            return true;
        }
        public void CompleteTravel(bool refuge)
        {
            if (!HasStateAuthority) return;
            InRefuge = refuge; Travelling = false; Revision++;
            Runner.SessionInfo.IsOpen = refuge;
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || Travelling || session == null) return;
            if (InRefuge)
            {
                if (!DepartureCountdown.IsRunning) return;
                if (!session.HostCanDepart || !AllReady || !AllPaymentsSaved) CancelCountdown();
                else if (DepartureCountdown.Expired(Runner)) StartTravel(false);
                return;
            }
            if (session.SceneContext == null) return;
            var boss = session.Boss;
            if (boss == null || !boss.Object.IsValid || !boss.CanBeginEncounter) return;
            int participants = 0, inside = 0;
            foreach (var pair in Members)
            {
                if (!pair.Value.Participant) continue;
                participants++;
                if (pair.Value.SceneGeneration == SceneGeneration && Runner.TryGetPlayerObject(pair.Key, out var obj) && obj.IsValid &&
                    session.SceneContext.IsInsideArena(obj.transform.position)) inside++;
            }
            ArenaReadyCount = inside;
            if (inside > 0 && inside == participants) session.BeginArenaPresentation(participants);
        }

        internal void BeginAttempt(string attemptId)
        {
            if (!HasStateAuthority) return;
            AttemptId = attemptId;
            Revision++;
        }

        public void ConfirmVictory(string attemptId)
        {
            if (!HasStateAuthority || VictoryConfirmed || string.IsNullOrEmpty(attemptId) || attemptId != AttemptId.ToString()) return;
            foreach (var player in Players())
            {
                var member = Members[player];
                member.RewardEligible = member.Participant && Runner.TryGetPlayerObject(player, out var obj) &&
                    obj.TryGetComponent<HunterController>(out var hunter) && HuntResultRules.Participated(hunter.Metrics,
                        session.Boss.ParticipantCount, session.Boss.MaxHealth, session.Boss.MaxPosture, Runner.DeltaTime);
                Members.Set(player, member);
            }
            VictoryConfirmed = true; Revision++;
        }

        internal void ConfirmResult() { if (HasStateAuthority) { ResultConfirmed = true; Revision++; } }

        internal void RecordResult(PlayerRef player, RewardReceipt receipt)
        {
            if (!HasStateAuthority || !Members.TryGet(player, out var member) || !member.Participant ||
                receipt.AttemptId != AttemptId.ToString() || receipt.OwnerId != member.ProfileId.ToString()) return;
            member.RewardEligible = receipt.Result == AttemptPhase.Victory && receipt.Eligible;
            member.FeatEligible = receipt.FeatEligible;
            member.EligibilityFailures = receipt.EligibilityFailures;
            Members.Set(player, member);
            Revision++;
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_Result([RpcTarget] PlayerRef player, HuntResultMessage message)
        {
            if (session == null || player != Runner.LocalPlayer) return;
            session.ReceiveResult(message.Receipt());
        }
    }
}
