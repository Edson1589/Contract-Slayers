using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ContractSlayers;
using Fusion;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class CampaignChecks
    {
        [MenuItem("Contract Slayers/Validate Phase 8 (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Campaign checks must not enter Play Mode.");
            CheckLevelsAndAccess(); CheckAbilities(); CheckCatalog();
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase8Checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try { CheckTransactions(Path.Combine(directory, "hunter.json")); CheckMigration(Path.Combine(directory, "legacy.json")); }
            finally
            {
                Check(Path.GetDirectoryName(directory).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("ContractSlayersPhase8Checks-", StringComparison.Ordinal), "Unsafe fixture cleanup.");
                Directory.Delete(directory, true);
            }
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Checks must not create runners.");
            Debug.Log("Phase 8 edit-mode checks passed: XP boundaries, budgets, recipes, base formulas, personal unlocks/loadouts, migration, failed saves, ability deadlines/sequence boundaries and 15 configured contracts. No gameplay or personal saves used.");
        }
        private static void CheckLevelsAndAccess()
        {
            for (int level = 2; level <= 10; level++)
            {
                int xp = CampaignRules.ExperienceForLevel(level);
                Check(CampaignRules.LevelForExperience(xp - 1) == level - 1 && CampaignRules.LevelForExperience(xp) == level, "XP threshold " + level);
            }
            Check(CampaignRules.ExperienceForLevel(10) == 1800 && CampaignRules.LevelForExperience(int.MaxValue) == 10, "XP cap.");
            Check(CampaignRules.ValidPoints(1800, 3, 3, 3) && !CampaignRules.ValidPoints(1799, 3, 3, 3) &&
                !CampaignRules.ValidPoints(1800, 4, 0, 0) && !CampaignRules.ValidPoints(0, 1, 0, 0), "Attribute budget/caps.");
            Check(Mathf.Approximately(100 * CampaignRules.HealthMultiplier(3), 130) && Mathf.Approximately(100 * CampaignRules.StaminaMultiplier(3), 124) &&
                Mathf.Approximately(CampaignRules.SpeedMultiplier(3), 1.09f), "Base attribute formulas.");
            for (int boss = 1; boss <= 5; boss++)
            {
                int bit = 1 << (boss - 1);
                Check(CampaignRules.Eligible(boss, 0, boss == 1 ? 0 : bit >> 1, 0, 0), "Sequential normal access.");
                Check(!CampaignRules.Eligible(boss, 1, 0, 0, 0) && CampaignRules.Eligible(boss, 1, bit, 0, 0), "Same-boss normal required.");
                Check(!CampaignRules.Eligible(boss, 2, 31, 0, 31), "Same-boss difficult required.");
                Check(CampaignRules.Eligible(boss, 2, 31, bit, 15), "Legendary qualified fixture.");
                if (boss < 5) Check(!CampaignRules.Eligible(boss, 2, bit, bit, 0), "Repeated one boss cannot replace three distinct victories.");
                else for (int missing = 0; missing < 4; missing++) Check(!CampaignRules.Eligible(boss, 2, 31, 31, 15 & ~(1 << missing)), "Each earlier seal is required.");
            }
            var member = new RoomMember { ProfileReceived = true, CanSave = true, Ready = true, Experience = 1800, HealthPoints = 3, StaminaPoints = 3, SpeedPoints = 3,
                SwordRank = 3, ShieldRank = 3, NormalVictories = 7, DifficultVictories = 1, Ability = ActiveAbility.Desafio };
            Check(PrivateRoomRules.CanDepart(new[] { member }, true, 1, 2), "Qualified personal loadout accepted.");
            var unqualified = member; unqualified.DifficultVictories = 0;
            Check(!PrivateRoomRules.CanDepart(new[] { member, unqualified }, true, 1, 2), "One missing personal prerequisite blocks party.");
            member.SpeedPoints = 4; Check(!PrivateRoomRules.ValidLoadout(member), "Authority rejects attribute cap bypass.");
            member.SpeedPoints = 3; member.Experience = 0; Check(!PrivateRoomRules.ValidLoadout(member), "Authority rejects unearned points.");
            member.HealthPoints = member.StaminaPoints = member.SpeedPoints = 0; member.NormalVictories = 1; member.DifficultVictories = 0;
            Check(!PrivateRoomRules.ValidLoadout(member), "Authority rejects locked ability.");
            member.Ability = (ActiveAbility)99; Check(!PrivateRoomRules.ValidLoadout(member), "Authority rejects unknown ability.");
            Check(!CampaignRules.ValidProgress(5, 0, 0) && !CampaignRules.ValidProgress(1, 2, 0) &&
                !CampaignRules.ValidProgress(31, 31, 16), "Authority rejects skipped normals, unearned difficult wins and missing earlier seals.");
            Check(Mathf.Approximately(100 * EquipmentRules.DamageMultiplier(3), 124) && Mathf.Approximately(100 * EquipmentRules.BlockCostMultiplier(3) * .8f, 68), "Equipment and approved multiplicative Desafio.");
        }
        private static void CheckAbilities()
        {
            foreach (var selected in new[] { ActiveAbility.Aliento, ActiveAbility.Desafio })
            {
                var state = new ActiveAbilityState();
                Check(!state.TryActivate(selected, HunterAction.Heal, 100, .01f), "Committed action rejects ability.");
                Check(state.TryActivate(selected, HunterAction.Ready, 100, .01f), "Ready ability accepted.");
                int deadline = selected == ActiveAbility.Aliento ? 3100 : 3600;
                Check(state.ReadyTick == deadline && !state.TryActivate(selected, HunterAction.Ready, deadline - 1, .01f) &&
                    state.TryActivate(selected, HunterAction.Ready, deadline, .01f), "Cooldown boundary.");
                if (selected == ActiveAbility.Desafio) Check(state.IsActive(deadline + 499) && !state.IsActive(deadline + 500), "Solo Desafio expiry.");
            }
            var challenge = new ChallengeState(); var player = PlayerRef.FromIndex(0);
            challenge.Request(player);
            Check(challenge.Pending && challenge.ExpiresTick == 0, "Request waits for sequence boundary.");
            Check(challenge.AtBoundary(1000, .01f, true) && challenge.ExpiresTick == 1500 && !challenge.Pending, "Five seconds begin at next boundary.");
            Check(challenge.AtBoundary(1499, .01f, true) && !challenge.AtBoundary(1500, .01f, true), "Cooperative challenge expiry.");
            challenge.Request(player); Check(!challenge.AtBoundary(2000, .01f, false) && !challenge.Pending, "Lost hunter cancels challenge.");
        }
        private static void CheckCatalog()
        {
            var systems = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var catalog = systems.GetComponentInChildren<TrialSession>(true).Contracts;
            Check(catalog.Length == 15 && catalog.Select(c => c.Id).Distinct().Count() == 15, "Fifteen unique wired definitions.");
            foreach (var c in catalog)
            {
                Check(c.Id == CampaignRules.ContractId(c.BossNumber, c.DifficultyIndex), "Stable definition identity.");
                int materials = c.DifficultyIndex + 2;
                Check(c.ExpectedCoins == (c.DifficultyIndex == 0 ? 100 : c.DifficultyIndex == 1 ? 170 : 250) &&
                    c.ExpectedExperience == (c.DifficultyIndex == 0 ? 100 : c.DifficultyIndex == 1 ? 150 : 200) &&
                    c.ExpectedIron == (c.BossNumber == 1 || c.BossNumber == 4 ? materials : 0) &&
                    c.ExpectedFangs == (c.BossNumber == 2 ? materials : 0) && c.ExpectedCores == (c.BossNumber == 3 || c.BossNumber == 5 ? materials : 0), "Difficulty/material rewards.");
                Check(c.IsAvailable == (!c.IsAshGuardian || c.DifficultyIndex == 0), "Guardian's historical variants are inactive; other encounters await their campaign tasks.");
            }
            Check(Mathf.Approximately(100 * CampaignRules.BossHealthMultiplier(1) * CooperationRules.ParticipantScale(3), 324) &&
                Mathf.Approximately(100 * CampaignRules.BossDamageMultiplier(2), 135), "Difficulty before group health scaling; damage independent.");
        }
        private static void CheckTransactions(string path)
        {
            var store = new ProfileStore(path); var seed = store.Load();
            seed.Coins = 1900; seed.Iron = 4; seed.Fangs = 6; seed.Cores = 8; seed.Experience = 1800;
            seed.Victories.Add(CampaignRules.ContractId(1, 0)); seed.Victories.Add(CampaignRules.ContractId(2, 0)); seed.Victories.Add(CampaignRules.ContractId(3, 0));
            seed.Victories.Add(CampaignRules.ContractId(1, 1)); CampaignRules.Synchronize(seed);
            Check(store.TrySave(seed, out _), "Fixture initialized.");
            var p = new PlayerProgression(new ProfileStore(path));
            for (int rank = 1; rank <= 3; rank++)
                foreach (var slot in new[] { EquipmentSlot.Sword, EquipmentSlot.Shield }) Check(p.TryUpgrade(slot), "Sequential rank purchase.");
            Check(p.Profile.Coins == 0 && p.Profile.Iron == 0 && p.Profile.Fangs == 0 && p.Profile.Cores == 0 &&
                p.Profile.SwordRank == 3 && p.Profile.ShieldRank == 3, "Exact full equipment bill.");
            string before = JsonUtility.ToJson(p.Profile);
            Check(!p.TryUpgrade(EquipmentSlot.Sword) && !p.TryUpgrade(EquipmentSlot.Shield) && JsonUtility.ToJson(p.Profile) == before, "Rank cap is atomic.");
            Check(p.TryAssignPoints(3, 3, 3) && p.Profile.AvailablePoints == 0 && !p.TryAssignPoints(4, 0, 0), "Allocation limits.");
            Check(p.TryAssignPoints(0, 0, 0) && p.Profile.AvailablePoints == 9 && p.Profile.Coins == 0, "Free reassignment.");
            Check(p.TryEquipAbility(ActiveAbility.Aliento) && p.TryEquipAbility(ActiveAbility.Desafio), "Exactly one unlocked selection.");
            p = new PlayerProgression(new ProfileStore(path)); Check(p.Profile.EquippedAbility == "desafio" && p.Profile.Level == 10, "Selection and XP survive reload.");
            before = JsonUtility.ToJson(p.Profile);
            using (var locked = new FileStream(path + ".tmp", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                Check(!p.TryAssignPoints(1, 0, 0) && JsonUtility.ToJson(p.Profile) == before, "Failed save leaves allocation unchanged.");
            var reward = new RewardReceipt { AttemptId = "seal-check", ContractId = CampaignRules.ContractId(1, 2), RewardId = "seal-check", Coins = 250, Iron = 4, Experience = 200 };
            Check(p.TryReward(reward, out _) && p.TryReward(reward, out _) && p.Profile.LegendarySeals.Count == 1 && p.Profile.Coins == 250, "First seal and payout deduplicate together.");
            p = new PlayerProgression(new ProfileStore(path)); Check(p.TryReward(reward, out _) && p.Profile.LegendarySeals.Count == 1 && p.Profile.Coins == 250, "Deduplication survives reload.");
            var levels = new ProfileStore(path + ".levels"); var low = levels.Load(); low.Experience = 90;
            low.Victories.Add(CampaignRules.ContractId(1, 0)); low.Victories.Add(CampaignRules.ContractId(2, 0));
            low.Victories.Add(CampaignRules.ContractId(3, 0)); low.Victories.Add(CampaignRules.ContractId(1, 1)); CampaignRules.Synchronize(low);
            Check(levels.TrySave(low, out _), "Multiple-level fixture initialized.");
            var advancing = new PlayerProgression(new ProfileStore(path + ".levels"));
            Check(advancing.TryReward(reward, out _) && advancing.Profile.Experience == 290 && advancing.Profile.Level == 3 &&
                advancing.Profile.AvailablePoints == 2, "One payment may grant several levels and exactly their earned points.");
        }
        private static void CheckMigration(string path)
        {
            var legacy = new PlayerProfile { Version = 1, Experience = 1800, Level = 1, EquippedAbility = "", Coins = 67 };
            legacy.Victories.Add(PlayerProfile.InitialContractId);
            legacy.Rewards.Add(new RewardReceipt { AttemptId = "legacy", ContractId = PlayerProfile.InitialContractId, RewardId = "legacy", Coins = 100, Iron = 2, Experience = 100 });
            string payload = JsonUtility.ToJson(legacy), checksum;
            using (var sha = SHA256.Create()) checksum = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)));
            File.WriteAllText(path, JsonUtility.ToJson(new LegacyEnvelope { Version = 1, Payload = payload, Checksum = checksum }));
            string original = File.ReadAllText(path);
            var store = new ProfileStore(path); var profile = store.Load();
            Check(store.CanWrite && profile.Version == PlayerProfile.CurrentVersion && profile.Level == 10 && profile.AvailablePoints == 9 && profile.Coins == 67 &&
                profile.EquippedAbility == "impulso" && File.ReadAllText(path) == original, "V1 migration preserves resources and does not eagerly overwrite.");
            Check(store.TrySave(profile, out _) && new ProfileStore(path).Load().Version == PlayerProfile.CurrentVersion && File.ReadAllText(path + ".bak") == original, "Migration retains recoverable old snapshot.");
            var migrated = new PlayerProgression(new ProfileStore(path));
            Check(migrated.TryReward(legacy.Rewards[0], out _) && migrated.Profile.Coins == 67 && migrated.Profile.Rewards.Count == 1,
                "Migration retains payment identities without repaying historical victories.");
        }
        [Serializable] private sealed class LegacyEnvelope { public int Version; public string Payload; public string Checksum; }
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
