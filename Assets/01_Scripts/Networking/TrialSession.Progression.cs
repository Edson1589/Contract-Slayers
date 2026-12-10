using System.IO;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class TrialSession
    {
        public PlayerProgression Progression { get; private set; }
        public RewardReceipt AppliedReward { get; private set; }
        public bool CanResetAttempt => !PendingVictory && !PresentingEncounter && (!IsExpedition || Boss == null || Boss.Result != AttemptPhase.Combat) &&
            (!IsOnline || IsHost && Room != null && !Room.Travelling && PaymentsSaved);
        public bool PendingVictory => ConfirmedResult != null && AppliedReward == null;
        public RewardReceipt ConfirmedResult { get; private set; }
        public AttemptPhase DisplayedResult => ConfirmedResult?.Result ?? Boss?.Result ?? AttemptPhase.Preparation;
        public string ResultDescription => ConfirmedResult == null ? "RESULTADO SIN COMPROBANTE\nEsperando confirmación personal de la autoridad." :
            ExpeditionHud.RewardDescription(AppliedReward ?? ConfirmedResult, Status, AppliedReward != null);
        public bool TutorialSavePending => tutorialPending;
        public bool UsingTestProfile { get; private set; }
        private RewardReceipt attemptReward;
        private string settlementObserved;
        private bool tutorialPending;
        private bool tutorialSaveAttempted;

        private void InitializeProgression()
        {
            if (!IsExpedition || !Application.isPlaying) return;
            string fixture = null;
            string virtualAssetsPath = null;
#if UNITY_EDITOR
            fixture = UnityEditor.SessionState.GetString("ContractSlayers.Phase8FixturePath", "");
            if (!Unity.Multiplayer.PlayMode.CurrentPlayer.IsMainEditor)
                virtualAssetsPath = Application.dataPath;
#endif
            UsingTestProfile = !string.IsNullOrEmpty(fixture) || virtualAssetsPath != null;
            string path = ResolveProfilePath(Application.persistentDataPath, virtualAssetsPath, fixture);
            Progression = new PlayerProgression(new ProfileStore(path));
            ConfirmedResult = Progression.PendingReceipt;
            PracticeOffered = Progression.Profile.TutorialCompleted || Progression.Profile.TutorialSkipped;
        }

        private static string ResolveProfilePath(string persistentPath, string virtualAssetsPath, string fixture)
        {
            if (!string.IsNullOrEmpty(fixture)) return fixture;
            string profiles = Path.Combine(persistentPath, "Profiles");
            // Virtual editors share the Windows persistent data path but have separate clone projects.
            if (virtualAssetsPath != null)
                profiles = Path.Combine(profiles, "VirtualPlayers", Directory.GetParent(virtualAssetsPath).Name);
            return Path.Combine(profiles, "hunter.json");
        }

        private void Update()
        {
            if (!IsExpedition || Progression == null) return;
            UpdateOnlineSession();
            // Persistence runs outside simulation ticks, never from prediction/resimulation callbacks.
            if (tutorialPending && !tutorialSaveAttempted) SaveTutorial();
            if (IsOnline && Room != null && Room.Object.IsValid && Room.AttemptId.ToString() != "" &&
                (attemptReward == null || attemptReward.AttemptId != Room.AttemptId.ToString()))
                CaptureAttemptReward(Room.AttemptId.ToString());
            if (Boss != null && Boss.Object != null && Boss.Object.IsValid && Boss.EncounterEnabled && !Boss.AttemptFinished && attemptReward != null)
            {
                attemptReward.Metrics = Hunter != null ? Hunter.Metrics : default;
                attemptReward.Seconds = Boss.AttemptSeconds;
                attemptReward.InitialGroupSize = Boss.ParticipantCount;
            }
            if (PendingVictory && settlementObserved != ConfirmedResult.AttemptId)
            { settlementObserved = ConfirmedResult.AttemptId; SettleVictory(); }
        }

        private void CaptureAttemptReward(string attemptId)
        {
            if (ConfirmedResult != null && ConfirmedResult.AttemptId == attemptId)
            { attemptReward = JsonUtility.FromJson<RewardReceipt>(JsonUtility.ToJson(ConfirmedResult)); return; }
            if (IsOnline) { AttemptNumber++; Status = "Contrato en combate"; }
            AppliedReward = null;
            ConfirmedResult = null;
            settlementObserved = null;
            attemptReward = HuntResultRules.Create(Progression.Profile.ProfileId, attemptId, Contract.BossNumber, AttemptPhase.Abandoned,
                default, Boss != null ? Boss.ParticipantCount : 1, 0, false);
        }

        internal void ConfirmAttemptResult(BossController boss)
        {
            if (!IsExpedition || Progression == null || boss != Boss || !boss.HasStateAuthority || !boss.AttemptFinished) return;
            foreach (var player in boss.Runner.ActivePlayers)
            {
                if (!boss.Runner.TryGetPlayerObject(player, out var obj) || !obj.TryGetComponent<HunterController>(out var hunter)) continue;
                string owner = Progression.Profile.ProfileId;
                if (IsOnline)
                {
                    if (Room == null || !Room.Members.TryGet(player, out var member) || !member.Participant) continue;
                    owner = member.ProfileId.ToString();
                }
                bool eligible = HuntResultRules.Participated(hunter.Metrics, boss.ParticipantCount, boss.MaxHealth, boss.MaxPosture, boss.Runner.DeltaTime);
                var receipt = HuntResultRules.Create(owner, boss.AttemptId.ToString(), Contract.BossNumber, boss.Result,
                    hunter.Metrics, boss.ParticipantCount, boss.AttemptSeconds, eligible);
                receipt.FeatEligible = boss.Result == AttemptPhase.Victory && eligible && HuntResultRules.QualifiedForFeats(hunter.Metrics,
                    boss.ParticipantCount, boss.MaxHealth, boss.MaxPosture, (1 << boss.Phase) - 1, hunter.IsStanding, true);
                receipt.EligibilityFailures = HuntResultRules.ParticipationFailures(hunter.Metrics, boss.ParticipantCount,
                    boss.MaxHealth, boss.MaxPosture, boss.Runner.DeltaTime) | HuntResultRules.FeatFailures(hunter.Metrics,
                    boss.ParticipantCount, boss.MaxHealth, boss.MaxPosture, (1 << boss.Phase) - 1, hunter.IsStanding, true);
                if (IsOnline) { Room.RecordResult(player, receipt); Room.RPC_Result(player, HuntResultMessage.From(receipt)); }
                else ReceiveResult(receipt);
            }
            if (IsOnline && Room != null) Room.ConfirmResult();
        }

        internal void ReceiveResult(RewardReceipt receipt)
        {
            if (Progression == null || !HuntResultRules.Valid(receipt, Progression.Profile.ProfileId)) return;
            if (IsOnline && Room != null && Room.Object.IsValid && receipt.AttemptId == Room.AttemptId.ToString() &&
                (attemptReward == null || attemptReward.AttemptId != receipt.AttemptId) &&
                (ConfirmedResult == null || Progression.FindReward(ConfirmedResult.AttemptId) != null)) CaptureAttemptReward(receipt.AttemptId);
            if (attemptReward != null && (receipt.AttemptId != attemptReward.AttemptId || receipt.ContractId != attemptReward.ContractId) ||
                ConfirmedResult != null) return;
            ConfirmedResult = receipt;
            AppliedReward = null;
            settlementObserved = null;
            LastAttemptResult = receipt.Result;
            Status = "Resultado confirmado · Guardado pendiente";
        }

        private void CaptureLocalAbandonment()
        {
            if (ConfirmedResult != null || attemptReward == null) return;
            attemptReward.Result = AttemptPhase.Abandoned; attemptReward.Eligible = false;
            ReceiveResult(attemptReward);
        }

        private bool SettleVictory()
        {
            if (!PendingVictory) return true;
            if (Progression == null || !Progression.TryReward(ConfirmedResult, out var applied)) { Status = Progression?.Message; return false; }
            AppliedReward = applied;
            if (IsOnline && IsRunning && !roomDisconnected && Room != null && Room.Object.IsValid) Room.RPC_Saved(ConfirmedResult.AttemptId);
            Status = "Resultado y progreso guardados";
            return true;
        }

        public void RetryProfileSave()
        {
            if (Busy || Progression == null) return;
            if (tutorialPending) SaveTutorial();
            if (PendingVictory) SettleVictory();
            if (Progression.RecoverPending()) return;
            if (Progression.PendingReceipt != null) { ConfirmedResult = Progression.PendingReceipt; AppliedReward = null; }
        }

        private void SaveTutorial()
        {
            tutorialSaveAttempted = true;
            if (Progression.TryCompleteTutorial()) tutorialPending = false;
            if (IsOnline && !tutorialPending) SendLocalProfile();
        }

        public void SkipIntroduction()
        {
            if (!IsRefuge || Busy || Progression == null) return;
            if (Progression.TrySkipTutorial()) { PracticeOffered = true; RefreshLoadout(); }
            else Status = Progression.Message;
        }

        public void AbandonAttempt()
        {
            if (Busy || !IsHost || Boss == null || !Boss.Object.IsValid) return;
            Boss.AbandonEncounter();
        }

        public void BuyFirstUpgrade(EquipmentSlot slot)
            => BuyUpgrade(slot, Progression == null ? 0 : EquipmentRules.Rank(Progression.Profile, slot) + 1);

        public void BuyUpgrade(EquipmentSlot slot, int requestedRank)
        {
            if (!IsRefuge || Busy || Progression == null || !Progression.CanSave) return;
            if (Progression.TryUpgrade(slot, requestedRank)) RefreshLoadout();
        }

        public void BuyNode(int node, int requestedRank)
        {
            if (IsRefuge && !Busy && Progression != null && Progression.TryBuyNode(node, requestedRank)) RefreshLoadout();
        }
        public void ResetTree()
        {
            if (IsRefuge && !Busy && Progression != null && Progression.TryResetTree()) RefreshLoadout();
        }
        public void CraftAshSword()
        {
            if (IsRefuge && !Busy && Progression != null && Progression.TryCraftAshSword()) RefreshLoadout();
        }
        public void EquipSword(bool ash)
        {
            if (IsRefuge && !Busy && Progression != null && Progression.TryEquipSword(ash)) RefreshLoadout();
        }
        public void CraftHeathAmulet()
        {
            if (IsRefuge && !Busy && Progression != null && Progression.TryCraftHeathAmulet()) RefreshLoadout();
        }
        public void EquipAmulet(bool heath)
        {
            if (IsRefuge && !Busy && Progression != null && Progression.TryEquipAmulet(heath)) RefreshLoadout();
        }

        public bool CanEquipTechnique => IsRefuge && !Busy && !CountingDown && Progression is { CanSave: true } &&
            !PracticeActive && !practiceRequested && (Emitter == null || Emitter.Mode == TrainingAttack.None);

        public void EquipTechnique(HunterTechnique technique)
        {
            if (CanEquipTechnique && Progression.TryEquipTechnique(technique)) RefreshLoadout();
        }

        public void CraftBossPiece(int boss)
        {
            if (IsRefuge && !Busy && Progression != null && Progression.TryCraftBossPiece(boss)) RefreshLoadout();
        }
        public void EquipBossPiece(int boss, bool special)
        {
            if (IsRefuge && !Busy && Progression != null && Progression.TryEquipBossPiece(boss, special)) RefreshLoadout();
        }

        private void RefreshLoadout()
        {
            Preparation.ResetReady();
            if (IsOnline) SendLocalProfile();
            else if (Hunter != null) Hunter.ApplyProfileLoadout(Progression.Profile);
        }
    }
}
