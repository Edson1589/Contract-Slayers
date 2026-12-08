using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class PrivateRoomState : NetworkBehaviour
    {
        [Networked, Capacity(4)] public NetworkDictionary<PlayerRef, RoomMember> Members => default;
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
                ContractId = PlayerProfile.InitialContractId;
                foreach (var player in Runner.ActivePlayers) AddMember(player);
            }
        }

        public void AddMember(PlayerRef player)
        {
            if (!HasStateAuthority || Members.ContainsKey(player) || Members.Count >= PrivateRoomRules.Capacity) return;
            Members.Add(player, new RoomMember { ProfileRevision = -1, SceneGeneration = -1 });
            ClearReady();
        }
        public void RemoveMember(PlayerRef player)
        {
            if (!HasStateAuthority) return;
            Members.Remove(player);
            if (InRefuge) ClearReady();
            Revision++;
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
            // Reject confirmations sent before any roster, contract or loadout change.
            ProposalRevision++;
            Revision++;
        }
        public void Propose(string id)
        {
            if (!HasStateAuthority || !InRefuge || Travelling || session == null || session.FindContract(id) == null) return;
            ContractId = id;
            var contract = session.FindContract(id);
            Condition = EncounterCondition.None;
            Proposed = true;
            ClearReady();
        }

        public bool SelectCondition(EncounterCondition condition)
        {
            if (condition != EncounterCondition.None) return false;
            if (!HasStateAuthority || !InRefuge || Travelling || !Proposed || session == null || !session.Contract.IsAvailable ||
                !EncounterConditionRules.Compatible(session.Contract.BossNumber, session.Contract.DifficultyIndex, condition)) return false;
            if (Condition != condition) { Condition = condition; ClearReady(); }
            return true;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Profile(RoomMember loadout, bool canSave, int revision, RpcInfo info = default)
        {
            if (!InRefuge || Travelling || !Members.TryGet(info.Source, out var member) ||
                !PrivateRoomRules.ValidLoadout(loadout) || revision < member.ProfileRevision) return;
            if (member.ProfileReceived && revision == member.ProfileRevision) return;
            foreach (var pair in Members)
                if (pair.Key != info.Source && pair.Value.ProfileReceived && pair.Value.ProfileId == loadout.ProfileId) return;
            // Only copy progression values; RPC payloads cannot grant readiness, payment or participation.
            loadout.ProfileReceived = true; loadout.CanSave = canSave; loadout.ProfileRevision = revision;
            loadout.SceneGeneration = member.SceneGeneration;
            member = loadout;
            member.Ready = false; member.Participant = false; member.RewardEligible = false; member.Saved = false;
            member.FeatEligible = false; member.EligibilityFailures = HuntEligibilityFailure.None;
            Members.Set(info.Source, member);
            ClearReady();
            if (Runner.TryGetPlayerObject(info.Source, out var obj) && obj.TryGetComponent<HunterController>(out var hunter))
                hunter.ApplyNetworkLoadout(member);
            Revision++;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Ready(int revision, int proposalRevision, string contractId, RpcInfo info = default)
        {
            if (!InRefuge || Travelling || !Proposed || !Members.TryGet(info.Source, out var member) ||
                !PrivateRoomRules.CanConfirm(member, revision, proposalRevision, ProposalRevision) ||
                contractId != ContractId.ToString() || session == null || !EncounterConditionRules.Compatible(session.Contract.BossNumber, session.Contract.DifficultyIndex, Condition) ||
                !PrivateRoomRules.Eligible(member, session.Contract.BossNumber, session.Contract.DifficultyIndex) || !session.Contract.IsAvailable) return;
            member.Ready = true; Members.Set(info.Source, member); Revision++;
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
                var values = new List<RoomMember>();
                foreach (var pair in Members)
                {
                    if (pair.Value.SceneGeneration != SceneGeneration || !Runner.TryGetPlayerObject(pair.Key, out var obj) || !obj.IsValid) return false;
                    values.Add(pair.Value);
                }
                return session != null && session.Contract.IsAvailable && EncounterConditionRules.Compatible(session.Contract.BossNumber, session.Contract.DifficultyIndex, Condition) &&
                    PrivateRoomRules.CanDepart(values, Proposed, session.Contract.BossNumber, session.Contract.DifficultyIndex);
            }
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
            if (!HasStateAuthority || Travelling || !AllPaymentsSaved || (!refuge && InRefuge && !AllReady)) return false;
            foreach (var player in Players())
            {
                var member = Members[player];
                member.Participant = !refuge;
                member.RewardEligible = false; member.Saved = false; member.Ready = false; member.SceneGeneration = -1;
                member.FeatEligible = false; member.EligibilityFailures = HuntEligibilityFailure.None;
                Members.Set(player, member);
            }
            Travelling = true; InRefuge = false; SceneGeneration++;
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
            if (!HasStateAuthority || InRefuge || Travelling || session == null || session.SceneContext == null) return;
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
