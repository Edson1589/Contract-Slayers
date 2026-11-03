using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    public sealed class RewardReceipt
    {
        public string AttemptId;
        public string ContractId;
        public string RewardId;
        public int Coins;
        public int Iron;
        public int Fangs;
        public int Cores;
        public int Experience;
    }

    [Serializable]
    public sealed class PlayerProfile
    {
        public const int CurrentVersion = 1;
        public const string ImpulsoId = "impulso";
        public const string InitialContractId = "ash-guardian-normal";
        public int Version = CurrentVersion;
        public int Coins;
        public int Iron;
        public int Fangs;
        public int Cores;
        public int Experience;
        // shortcut: level/attributes are persisted but advancement starts with checklist T057-T058.
        public int Level = 1;
        public int HealthPoints;
        public int StaminaPoints;
        public int SpeedPoints;
        public int SwordRank;
        public int ShieldRank;
        public string EquippedAbility = ImpulsoId;
        public bool TutorialCompleted;
        public List<string> UnlockedAbilities = new List<string> { ImpulsoId };
        public List<string> Victories = new List<string>();
        public List<string> UnlockedContracts = new List<string> { InitialContractId };
        public List<string> LegendarySeals = new List<string>();
        public List<RewardReceipt> Rewards = new List<RewardReceipt>();

        public PlayerProfile Copy() => JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(this));

        public bool IsValid()
        {
            if (Version != CurrentVersion || Coins < 0 || Iron < 0 || Fangs < 0 || Cores < 0 || Experience < 0 ||
                Level < 1 || Level > 10 || HealthPoints < 0 || HealthPoints > 3 || StaminaPoints < 0 || StaminaPoints > 3 ||
                SpeedPoints < 0 || SpeedPoints > 3 || HealthPoints + StaminaPoints + SpeedPoints > Level - 1 ||
                SwordRank < 0 || SwordRank > 3 || ShieldRank < 0 || ShieldRank > 3 || Rewards == null ||
                !ValidIds(UnlockedAbilities) || !ValidIds(Victories) || !ValidIds(UnlockedContracts) || !ValidIds(LegendarySeals) ||
                !UnlockedAbilities.Contains(ImpulsoId) || !UnlockedContracts.Contains(InitialContractId) ||
                EquippedAbility == null || (EquippedAbility != "" && !UnlockedAbilities.Contains(EquippedAbility))) return false;
            var attempts = new HashSet<string>(StringComparer.Ordinal);
            var rewardIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var receipt in Rewards)
                if (receipt == null || string.IsNullOrWhiteSpace(receipt.AttemptId) || string.IsNullOrWhiteSpace(receipt.ContractId) ||
                    string.IsNullOrWhiteSpace(receipt.RewardId) || receipt.Coins < 0 || receipt.Iron < 0 || receipt.Fangs < 0 ||
                    receipt.Cores < 0 || receipt.Experience < 0 || !attempts.Add(receipt.AttemptId) || !rewardIds.Add(receipt.RewardId)) return false;
            return true;
        }

        private static bool ValidIds(List<string> values) => values != null &&
            values.All(id => !string.IsNullOrWhiteSpace(id)) && values.Distinct(StringComparer.Ordinal).Count() == values.Count;
    }

    public enum EquipmentSlot { Sword, Shield }

    public static class EquipmentRules
    {
        public const int FirstRankCoins = 150;
        public const int FirstRankIron = 2;
        public static float DamageMultiplier(int rank) => 1f + 0.08f * Mathf.Clamp(rank, 0, 3);
        public static float BlockCostMultiplier(int rank) => 1f - 0.05f * Mathf.Clamp(rank, 0, 3);
    }
}
