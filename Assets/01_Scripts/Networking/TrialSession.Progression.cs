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
        public bool UsingTestProfile { get; private set; }
        private RewardReceipt attemptReward;
        private string settlementObserved;
        private bool tutorialPending;
        private bool tutorialSaveAttempted;

        private void InitializeProgression()
        {
            if (!IsExpedition || !Application.isPlaying) return;
            string path = Path.Combine(Application.persistentDataPath, "Profiles", "hunter.json");
#if UNITY_EDITOR
            string fixture = UnityEditor.SessionState.GetString("ContractSlayers.Phase8FixturePath", "");
            UsingTestProfile = !string.IsNullOrEmpty(fixture);
            if (UsingTestProfile) path = fixture;
#endif
            Progression = new PlayerProgression(new ProfileStore(path));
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
            attemptReward = new RewardReceipt { AttemptId = attemptId, ContractId = Contract.Id, RewardId = Contract.Id + ":" + attemptId,
                Coins = EncounterConditionRules.Coins(Contract.ExpectedCoins, Contract.DifficultyIndex, Condition),
                Iron = Contract.ExpectedIron, Fangs = Contract.ExpectedFangs, Cores = Contract.ExpectedCores, Experience = Contract.ExpectedExperience };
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
            if (Progression.TryUpgrade(slot)) RefreshLoadout();
        }

        public void EquipAbility(ActiveAbility ability)
        {
            if (!IsRefuge || Busy || Progression == null) return;
            if (Progression.TryEquipAbility(ability)) RefreshLoadout();
        }

        public void AssignPoints(int health, int stamina, int speed)
        {
            if (!IsRefuge || Busy || Progression == null) return;
            if (Progression.TryAssignPoints(health, stamina, speed)) RefreshLoadout();
        }

        private void RefreshLoadout()
        {
            Preparation.ResetReady();
            if (IsOnline) SendLocalProfile();
            else if (Hunter != null) Hunter.ApplyProfileLoadout(Progression.Profile);
        }
    }
}
