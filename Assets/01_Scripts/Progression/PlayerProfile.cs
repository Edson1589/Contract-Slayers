using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    public sealed class RewardReceipt
    {
        public string OwnerId;
        public string BossId;
        public AttemptPhase Result;
        public HuntMetrics Metrics;
        public int InitialGroupSize;
        public float Seconds;
        public bool Eligible;
        public bool FeatEligible;
        public HuntEligibilityFailure EligibilityFailures;
        public string GrantedAchievements;
        public long ConfirmedAt;
        public int GuildFragments, CryptSteel, RuinShards, GrantedPm;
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
        public const int CurrentVersion = 11;
        public const string InitialContractId = "ash-guardian-normal";
        public int Version = CurrentVersion;
        public string ProfileId = Guid.NewGuid().ToString("N");
        public int MigrationVersion;
        public RefugeTutorialStep TutorialStep;
        public bool TutorialResolved;
        [SerializeField] private bool TutorialCompleted, TutorialSkipped;
        public int GuildFragments, CryptSteel, RuinShards, CreditedPm;
        public int ArchivedIron, ArchivedCores;
        public List<string> Seals = new List<string>();
        public List<string> Recipes = new List<string>();
        public List<string> Achievements = new List<string>();
        public List<HuntRecord> Hunts = new List<HuntRecord>();
        public TreeAllocation Tree;
        public bool AshSwordOwned, AshSwordEquipped;
        public bool HeathAmuletOwned, HeathAmuletEquipped;
        public bool MonolithShieldOwned, MonolithShieldEquipped;
        public bool CryptGauntletsOwned, CryptGauntletsEquipped;
        public bool RuinArmorOwned, RuinArmorEquipped;
        public int ArmorRank, BootsRank, FlaskRank;
        public int GauntletsRank;
        // Legacy fields remain serialized for migration; XP and allocations no longer drive gameplay.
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
        // Keep the serialized key for existing saves. The empty ID represents an unequipped technique.
        public string EquippedAbility = "";
        public HunterTechnique EquippedTechnique => TechniqueRules.FromId(EquippedAbility);
        public List<string> Victories = new List<string>();
        public List<string> UnlockedContracts = new List<string> { InitialContractId };
        public List<string> LegendarySeals = new List<string>();
        public bool SupremeGuild;
        public List<RewardReceipt> Rewards = new List<RewardReceipt>();
        public int AvailablePoints => CreditedPm - UpgradeTreeRules.Spent(Tree);

        public PlayerProfile Copy() => JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(this));

        public bool IsValid()
        {
            if (Version != CurrentVersion || !Guid.TryParseExact(ProfileId, "N", out _) || Coins < 0 || Iron < 0 || Fangs < 0 || Cores < 0 ||
                GuildFragments < 0 || CryptSteel < 0 || RuinShards < 0 || ArchivedIron < 0 || ArchivedCores < 0 || CreditedPm < 0 ||
                !UpgradeTreeRules.Valid(Tree, CreditedPm) || AshSwordEquipped && !AshSwordOwned ||
                AshSwordOwned && (Recipes == null || !Recipes.Contains(CampaignRules.BossIds[0])) ||
                HeathAmuletEquipped && !HeathAmuletOwned || HeathAmuletOwned && (Recipes == null || !Recipes.Contains(CampaignRules.BossIds[1])) ||
                MonolithShieldEquipped && !MonolithShieldOwned || MonolithShieldOwned && (Recipes == null || !Recipes.Contains(CampaignRules.BossIds[2])) ||
                CryptGauntletsEquipped && !CryptGauntletsOwned || CryptGauntletsOwned && (Recipes == null || !Recipes.Contains(CampaignRules.BossIds[3])) ||
                RuinArmorEquipped && !RuinArmorOwned || RuinArmorOwned && (Recipes == null || !Recipes.Contains(CampaignRules.BossIds[4])) ||
                ArmorRank < 0 || ArmorRank > 2 || BootsRank < 0 || BootsRank > 2 || FlaskRank < 0 || FlaskRank > 1 ||
                GauntletsRank < 0 || GauntletsRank > 2 ||
                SwordRank < 0 || SwordRank > 3 || ShieldRank < 0 || ShieldRank > 3 || Rewards == null ||
                !ValidIds(Victories) || !ValidIds(UnlockedContracts) || !ValidIds(LegendarySeals) ||
                !ValidIds(Seals) || !ValidIds(Recipes) || !ValidIds(Achievements) || Hunts == null ||
                !Seals.All(id => CampaignRules.BossIds.Contains(id)) || !TechniqueRules.ValidId(EquippedAbility) ||
                !Victories.All(id => CampaignRules.TryContract(id, out _, out int difficulty) && difficulty == 0) ||
                !UnlockedContracts.All(id => CampaignRules.Eligible(this, id)) ||
                SupremeGuild != (CampaignRules.SealMask(this) == 31)) return false;
            if (Hunts.Any(h => h == null || !CampaignRules.BossIds.Contains(h.BossId) || h.Victories < 0 || h.Defeats < 0 ||
                h.NoDamageWins < 0 || h.NoHealingWins < 0 || h.NoDamageWins > h.Victories || h.NoHealingWins > h.Victories ||
                h.BestSeconds == null || h.BestSeconds.Length != 4 || h.BestSeconds.Any(t => !HunterResourceRules.IsFinite(t) || t < 0)) ||
                Hunts.Select(h => h.BossId).Distinct().Count() != Hunts.Count) return false;
            var attempts = new HashSet<string>(StringComparer.Ordinal);
            foreach (var receipt in Rewards)
                if (!HuntResultRules.Valid(receipt, ProfileId) || !attempts.Add(receipt.AttemptId) ||
                    receipt.GrantedPm < 0 || receipt.GrantedPm > 6 || receipt.GrantedSupremeGuild && !SupremeGuild ||
                    !string.IsNullOrEmpty(receipt.GrantedSeal) && !Seals.Contains(receipt.GrantedSeal)) return false;
            return true;
        }

        internal static PlayerProfile Migrate(PlayerProfile legacy)
        {
            // Keep the player's choice from the retired refuge practice.
            if (legacy.TutorialCompleted || legacy.TutorialSkipped)
            {
                legacy.TutorialStep = legacy.TutorialCompleted ? RefugeTutorialStep.Completed : RefugeTutorialStep.Skipped;
                legacy.TutorialResolved = true;
                legacy.TutorialCompleted = legacy.TutorialSkipped = false;
            }
            if (legacy.Version >= 4 && legacy.Version <= 10)
            {
                if (legacy.Version <= 9)
                {
                    int legacyNodeCount = legacy.Version == 9 ? UpgradeTreeRules.Ids.Length : 20;
                    if (legacy.Tree.Bits >> (legacyNodeCount * 2) != 0 || !TechniqueRules.ValidId(legacy.EquippedAbility)) return null;
                    // Old technique allocations had different effects; clearing them refunds their PM without modifying other branches.
                    legacy.Tree.Bits &= (1UL << (UpgradeTreeRules.TechniqueBalance * 2)) - 1;
                }
                legacy.Version = CurrentVersion;
                if (!legacy.IsValid()) return null;
                legacy.MigrationVersion = CurrentVersion;
                CampaignRules.Synchronize(legacy);
                return legacy.IsValid() ? legacy : null;
            }
            if (legacy.Version < 1 || legacy.Version > 3 || legacy.Coins < 0 || legacy.Iron < 0 || legacy.Fangs < 0 || legacy.Cores < 0 ||
                legacy.Experience < 0 || legacy.Level < 1 || legacy.Level > 10 || legacy.SwordRank < 0 || legacy.SwordRank > 3 ||
                legacy.ShieldRank < 0 || legacy.ShieldRank > 3 || !ValidIds(legacy.Victories) ||
                !legacy.Victories.All(id => CampaignRules.TryContract(id, out _, out _)) || !ValidIds(legacy.LegendarySeals) ||
                !legacy.LegendarySeals.All(CampaignRules.BossIds.Contains) || legacy.Rewards == null ||
                legacy.Rewards.Any(r => r == null || string.IsNullOrWhiteSpace(r.AttemptId) || string.IsNullOrWhiteSpace(r.RewardId) || !CampaignRules.TryContract(r.ContractId, out _, out _) ||
                    r.Coins < 0 || r.Iron < 0 || r.Fangs < 0 || r.Cores < 0 || r.Experience < 0)) return null;
            if (legacy.Rewards.Select(r => r.AttemptId).Distinct().Count() != legacy.Rewards.Count ||
                legacy.Rewards.Select(r => r.RewardId).Distinct().Count() != legacy.Rewards.Count) return null;
            bool ironMapped = legacy.Rewards.Where(r => r.Iron > 0).All(r => r.ContractId.StartsWith("ash-guardian-", StringComparison.Ordinal)) &&
                legacy.Rewards.Sum(r => (long)r.Iron) >= legacy.Iron;
            bool coresMapped = legacy.Rewards.Where(r => r.Cores > 0).All(r => r.ContractId.StartsWith("monolith-sentinel-", StringComparison.Ordinal)) &&
                legacy.Rewards.Sum(r => (long)r.Cores) >= legacy.Cores;
            var result = new PlayerProfile { Coins = legacy.Coins, Iron = ironMapped ? legacy.Iron : 0, Fangs = legacy.Fangs, Cores = coresMapped ? legacy.Cores : 0,
                ArchivedIron = ironMapped ? 0 : legacy.Iron, ArchivedCores = coresMapped ? 0 : legacy.Cores,
                SwordRank = legacy.SwordRank, ShieldRank = legacy.ShieldRank,
                TutorialStep = legacy.TutorialStep, TutorialResolved = legacy.TutorialResolved,
                MigrationVersion = CurrentVersion };
            foreach (string id in legacy.Victories)
            {
                CampaignRules.TryContract(id, out int boss, out _);
                string bossId = CampaignRules.BossIds[boss - 1];
                if (result.Seals.Contains(bossId)) continue;
                result.Seals.Add(bossId);
                result.Hunts.Add(new HuntRecord { BossId = bossId, Victories = 1 });
                result.Achievements.Add(bossId + ":first-victory"); result.CreditedPm += 2;
            }
            CampaignRules.Synchronize(result);
            if (TechniqueRules.ValidId(legacy.EquippedAbility)) result.EquippedAbility = legacy.EquippedAbility;
            return result.IsValid() ? result : null;
        }

        internal static bool ValidIds(List<string> values) => values != null &&
            values.All(id => !string.IsNullOrWhiteSpace(id)) && values.Distinct(StringComparer.Ordinal).Count() == values.Count;
    }

    public enum EquipmentSlot { Sword, Shield, Gauntlets, Armor, Boots, Amulet, Flasks }

    public static class EquipmentRules
    {
        public const int FirstRankCoins = 100;
        public const int FirstRankIron = 0;
        public static float DamageMultiplier(int rank) => 1f + 0.04f * Mathf.Clamp(rank, 0, 3);
        public static float BlockCostMultiplier(int rank) => 1f - 0.05f * Mathf.Clamp(rank, 0, 3);
        public static int Coins(int nextRank) => nextRank == 1 ? 100 : nextRank == 2 ? 220 : nextRank == 3 ? 360 : 0;
        public static int Rank(PlayerProfile p, EquipmentSlot slot) => slot switch
        { EquipmentSlot.Sword => p.SwordRank, EquipmentSlot.Shield => p.ShieldRank, EquipmentSlot.Gauntlets => p.GauntletsRank,
            EquipmentSlot.Armor => p.ArmorRank, EquipmentSlot.Boots => p.BootsRank, EquipmentSlot.Flasks => p.FlaskRank, _ => 0 };
        public static int MaxRank(EquipmentSlot slot) => slot == EquipmentSlot.Sword || slot == EquipmentSlot.Shield ? 3 :
            slot == EquipmentSlot.Gauntlets || slot == EquipmentSlot.Armor || slot == EquipmentSlot.Boots ? 2 : slot == EquipmentSlot.Flasks ? 1 : 0;
        public static readonly string[] PieceNames = { "Espada de ceniza", "Amuleto del brezal", "Escudo monolítico", "Guanteletes de cripta", "Armadura de la ruina" };
        public static readonly string[] GuildNames = { "Espada del gremio", "Insignia del gremio", "Escudo del gremio", "Guantes del gremio", "Coraza del gremio" };
        public static EquipmentSlot SmithSlot(int page, int card) => card == 0 ? (page == 1 ? EquipmentSlot.Flasks : EquipmentSlot.Sword) : page switch
        { 1 => EquipmentSlot.Boots, 3 => EquipmentSlot.Gauntlets, 4 => EquipmentSlot.Armor, _ => EquipmentSlot.Shield };
        public static string SlotName(EquipmentSlot slot) => slot switch
        { EquipmentSlot.Sword => "Espada", EquipmentSlot.Shield => "Escudo", EquipmentSlot.Gauntlets => "Guanteletes",
            EquipmentSlot.Armor => "Coraza", EquipmentSlot.Boots => "Botas", EquipmentSlot.Flasks => "Frascos", _ => "Amuleto" };
        public static bool PieceOwned(PlayerProfile p, int boss) => boss switch
        { 1 => p.AshSwordOwned, 2 => p.HeathAmuletOwned, 3 => p.MonolithShieldOwned, 4 => p.CryptGauntletsOwned, 5 => p.RuinArmorOwned, _ => false };
        public static bool PieceEquipped(PlayerProfile p, int boss) => boss switch
        { 1 => p.AshSwordEquipped, 2 => p.HeathAmuletEquipped, 3 => p.MonolithShieldEquipped, 4 => p.CryptGauntletsEquipped, 5 => p.RuinArmorEquipped, _ => false };
        public static int Material(PlayerProfile p, int boss) => boss switch
        { 1 => p.Iron, 2 => p.Fangs, 3 => p.Cores, 4 => p.CryptSteel, 5 => p.RuinShards, _ => 0 };
        public static void SetRank(PlayerProfile p, EquipmentSlot slot, int rank)
        {
            switch (slot)
            {
                case EquipmentSlot.Sword: p.SwordRank = rank; break;
                case EquipmentSlot.Shield: p.ShieldRank = rank; break;
                case EquipmentSlot.Gauntlets: p.GauntletsRank = rank; break;
                case EquipmentSlot.Armor: p.ArmorRank = rank; break;
                case EquipmentSlot.Boots: p.BootsRank = rank; break;
                case EquipmentSlot.Flasks: p.FlaskRank = rank; break;
            }
        }
        public static bool CanBuy(PlayerProfile profile, EquipmentSlot slot)
        {
            if (!Enum.IsDefined(typeof(EquipmentSlot), slot)) return false;
            int next = Rank(profile, slot) + 1;
            return next <= MaxRank(slot) && profile.Coins >= Coins(next) && profile.GuildFragments >= next;
        }
    }
}
