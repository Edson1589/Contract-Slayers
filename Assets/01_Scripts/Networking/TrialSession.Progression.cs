using System.IO;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class TrialSession
    {
        public PlayerProgression Progression { get; private set; }
        public RewardReceipt AppliedReward { get; private set; }
        public bool CanResetAttempt => IsOnline ? IsHost && Room != null && !Room.Travelling && PaymentsSaved && !PendingVictory :
            !IsExpedition || Boss == null || Boss.Result != AttemptPhase.Victory || AppliedReward != null;
        public bool PendingVictory => IsOnline ? !roomDisconnected && IsRunning && Room != null && Room.Object.IsValid &&
            Room.Members.TryGet(runner.LocalPlayer, out var member) && PrivateRoomRules.CanPay(member, Room.VictoryConfirmed) && AppliedReward == null :
            IsExpedition && Boss != null && Boss.Result == AttemptPhase.Victory && AppliedReward == null;
        public bool TutorialSavePending => tutorialPending;
        private RewardReceipt attemptReward;
        private string settlementObserved;
        private bool tutorialPending;
        private bool tutorialSaveAttempted;

        private void InitializeProgression()
        {
            if (!IsExpedition || !Application.isPlaying) return;
            Progression = new PlayerProgression(new ProfileStore(Path.Combine(Application.persistentDataPath, "Profiles", "hunter.json")));
            PracticeOffered = Progression.Profile.TutorialCompleted;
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
            if (IsOnline && PendingVictory && settlementObserved != Room.AttemptId.ToString())
            { settlementObserved = Room.AttemptId.ToString(); SettleVictory(); }
            if (!IsOnline && Boss != null && Boss.Object != null && Boss.Object.IsValid && Boss.HasStateAuthority &&
                Boss.Result == AttemptPhase.Victory && settlementObserved != Boss.AttemptId.ToString())
            {
                settlementObserved = Boss.AttemptId.ToString();
                SettleVictory();
            }
        }

        private void CaptureAttemptReward(string attemptId)
        {
            if (IsOnline) { AttemptNumber++; Status = "Contrato en combate"; }
            AppliedReward = null;
            settlementObserved = null;
            attemptReward = new RewardReceipt { AttemptId = attemptId, ContractId = contract.Id, RewardId = contract.Id + ":" + attemptId,
                Coins = contract.ExpectedCoins, Iron = contract.ExpectedIron, Experience = contract.ExpectedExperience };
        }

        private bool SettleVictory()
        {
            if (!PendingVictory) return true;
            string verifiedAttempt = IsOnline ? Room.AttemptId.ToString() : Boss.AttemptId.ToString();
            if (Progression == null || (!IsOnline && !Boss.HasStateAuthority) || attemptReward == null ||
                attemptReward.AttemptId != verifiedAttempt)
            { Status = "No se pudo verificar la identidad de la victoria. No se liquidó."; return false; }
            if (!Progression.TryReward(attemptReward, out var applied)) { Status = Progression.Message; return false; }
            AppliedReward = applied;
            if (IsOnline) Room.RPC_Saved(verifiedAttempt);
            Status = "Victoria y recompensa guardadas";
            return true;
        }

        public void RetryProfileSave()
        {
            if (Busy || Progression == null) return;
            if (tutorialPending) SaveTutorial();
            if (PendingVictory) SettleVictory();
        }

        private void SaveTutorial()
        {
            tutorialSaveAttempted = true;
            if (Progression.TryCompleteTutorial()) tutorialPending = false;
        }

        public void BuyFirstUpgrade(EquipmentSlot slot)
        {
            if (!IsRefuge || Busy || Progression == null) return;
            if (Progression.TryUpgrade(slot))
            { if (IsOnline) SendLocalProfile(); else Hunter.ApplyProfileLoadout(Progression.Profile); }
        }

        public void EquipImpulso(bool equip)
        {
            if (!IsRefuge || Busy || Progression == null) return;
            if (Progression.TryEquipImpulso(equip))
            { if (IsOnline) SendLocalProfile(); else Hunter.ApplyProfileLoadout(Progression.Profile); }
        }
    }
}
