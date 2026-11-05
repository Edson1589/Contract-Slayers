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
        public string GrantedSeal;
        public bool GrantedSupremeGuild;
    }

    [Serializable]
    public sealed class PlayerProfile
    {
        public const int CurrentVersion = 3;
        public const string ImpulsoId = "impulso";
        public const string InitialContractId = "ash-guardian-normal";
        public int Version = CurrentVersion;
        public int Coins;
        public int Iron;
        public int Fangs;
        public int Cores;
        public int Experience;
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
        public bool SupremeGuild;
        public List<RewardReceipt> Rewards = new List<RewardReceipt>();
        public int AvailablePoints => Level - 1 - HealthPoints - StaminaPoints - SpeedPoints;

        public PlayerProfile Copy() => JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(this));

        public bool IsValid()
        {
            if (Version != CurrentVersion || Coins < 0 || Iron < 0 || Fangs < 0 || Cores < 0 || Experience < 0 ||
                Level != CampaignRules.LevelForExperience(Experience) || !CampaignRules.ValidPoints(Experience, HealthPoints, StaminaPoints, SpeedPoints) ||
                SwordRank < 0 || SwordRank > 3 || ShieldRank < 0 || ShieldRank > 3 || Rewards == null ||
                !ValidIds(UnlockedAbilities) || !ValidIds(Victories) || !ValidIds(UnlockedContracts) || !ValidIds(LegendarySeals) ||
                !UnlockedAbilities.Contains(ImpulsoId) || !UnlockedContracts.Contains(InitialContractId) ||
                !UnlockedAbilities.Contains(EquippedAbility) || !UnlockedAbilities.All(id => id == "impulso" || id == "aliento" || id == "desafio") ||
                !CampaignRules.AbilityUnlocked(CampaignRules.Ability(EquippedAbility), CampaignRules.VictoryMask(this, 0)) ||
                !Victories.All(id => CampaignRules.TryContract(id, out _, out _)) ||
                !UnlockedContracts.All(id => CampaignRules.Eligible(this, id)) ||
                !LegendarySeals.All(id => CampaignRules.BossIds.Contains(id) && Victories.Contains(id + "-legendary")) ||
                SupremeGuild != (CampaignRules.SealMask(this) == 31) ||
                !CampaignRules.ValidProgress(CampaignRules.VictoryMask(this, 0), CampaignRules.VictoryMask(this, 1), CampaignRules.SealMask(this))) return false;
            var attempts = new HashSet<string>(StringComparer.Ordinal);
            var rewardIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var receipt in Rewards)
                if (receipt == null || string.IsNullOrWhiteSpace(receipt.AttemptId) || string.IsNullOrWhiteSpace(receipt.ContractId) ||
                    string.IsNullOrWhiteSpace(receipt.RewardId) || receipt.Coins < 0 || receipt.Iron < 0 || receipt.Fangs < 0 ||
                    receipt.Cores < 0 || receipt.Experience < 0 ||
                    !string.IsNullOrEmpty(receipt.GrantedSeal) && (!LegendarySeals.Contains(receipt.GrantedSeal) || receipt.ContractId != receipt.GrantedSeal + "-legendary") ||
                    receipt.GrantedSupremeGuild && !SupremeGuild || !attempts.Add(receipt.AttemptId) || !rewardIds.Add(receipt.RewardId)) return false;
            return true;
        }

        internal static bool ValidIds(List<string> values) => values != null &&
            values.All(id => !string.IsNullOrWhiteSpace(id)) && values.Distinct(StringComparer.Ordinal).Count() == values.Count;
    }

    public enum EquipmentSlot { Sword, Shield }

    public static class EquipmentRules
    {
        public const int FirstRankCoins = 150;
        public const int FirstRankIron = 2;
        public static float DamageMultiplier(int rank) => 1f + 0.08f * Mathf.Clamp(rank, 0, 3);
        public static float BlockCostMultiplier(int rank) => 1f - 0.05f * Mathf.Clamp(rank, 0, 3);
        public static int Coins(int nextRank) => nextRank == 1 ? 150 : nextRank == 2 ? 300 : nextRank == 3 ? 500 : 0;
        public static bool CanBuy(PlayerProfile profile, EquipmentSlot slot)
        {
            if (slot != EquipmentSlot.Sword && slot != EquipmentSlot.Shield) return false;
            int next = (slot == EquipmentSlot.Sword ? profile.SwordRank : profile.ShieldRank) + 1;
            return next <= 3 && profile.Coins >= Coins(next) && (next == 1 ? profile.Iron >= 2 : next == 2 ? profile.Fangs >= 3 : profile.Cores >= 4);
        }
    }
}
