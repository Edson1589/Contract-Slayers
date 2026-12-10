using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class ProgressionChecks
    {
        [MenuItem("Contract Slayers/Validate Phase 5 (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 5 checks must not run in Play Mode.");
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase5Checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                CheckTransactions(Path.Combine(directory, "transactions.json"));
                CheckFailureAndRecovery(Path.Combine(directory, "recovery.json"));
                CheckEquipment();
                ValidateBuildConfiguration();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TrialSetup.PrefabPath);
                Check(prefab != null && prefab.GetComponent<HunterController>() != null, "The existing Hunter prefab must be retained.");
                var networkObject = prefab.GetComponent<NetworkObject>();
                Check(networkObject.NetworkedBehaviours.Contains(prefab.GetComponent<HunterController>()), "Hunter network behaviours must remain baked.");
                Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Edit-mode checks must not create a runner.");
            }
            finally
            {
                string parent = Path.GetDirectoryName(directory).TrimEnd(Path.DirectorySeparatorChar);
                Check(parent == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("ContractSlayersPhase5Checks-", StringComparison.Ordinal), "Unsafe fixture cleanup path.");
                Directory.Delete(directory, true);
            }
            Debug.Log("Phase 5 edit-mode checks passed: coherent payments/reload/deduplication, independent upgrades, failed writes, backup recovery, corrupt/future saves, tutorial/equipment selection, base-stat bonuses, passive loadouts and build configuration. No gameplay or personal saves were used.");
        }

        private static void CheckTransactions(string path)
        {
            var progression = new PlayerProgression(new ProfileStore(path));
            Check(progression.CanSave && progression.Profile.IsValid() && progression.Profile.EquippedTechnique == HunterTechnique.None,
                "A valid new profile starts with an empty technique slot.");
            string initialSave = File.ReadAllText(path);
            Check(!progression.TryUpgrade(EquipmentSlot.Sword) && File.ReadAllText(path) == initialSave,
                "Unaffordable purchases cannot change the saved profile.");
            foreach (var technique in TechniqueRules.Available)
                Check(progression.TryEquipTechnique(technique) && PrivateRoomRules.ValidLoadout(PrivateRoomRules.Loadout(progression.Profile)),
                    "Every technique can be equipped and confirmed without seals or PM.");
            Check(progression.TryEquipTechnique(HunterTechnique.PasoEspectral) && progression.TryCompleteTutorial(),
                "Technique choice and introduction completion persist.");
            var member = PrivateRoomRules.Loadout(progression.Profile);
            Check(member.Technique == HunterTechnique.PasoEspectral, "The wire snapshot carries the confirmed technique.");
            member.Technique = (HunterTechnique)99;
            Check(!PrivateRoomRules.ValidLoadout(member), "Authority rejects an unknown technique.");

            var first = Reward(progression.Profile);
            Check(progression.TryReward(first, out var receipt) && receipt.Coins == 120, "A normal victory pays its confirmed reward.");
            Check(File.Exists(path + ".bak"), "A saved profile retains a backup.");
            var reloaded = new PlayerProgression(new ProfileStore(path));
            Check(reloaded.Profile.EquippedAbility == "desafio" && reloaded.TryReward(first, out _) &&
                reloaded.Profile.Coins == 120 && reloaded.Profile.Rewards.Count == 1,
                "Reload preserves the legacy ID and duplicate completion pays once.");
            Check(reloaded.TryUpgrade(EquipmentSlot.Sword) && reloaded.Profile.Coins == 20 && reloaded.Profile.GuildFragments == 0 &&
                reloaded.Profile.SwordRank == 1 && reloaded.Profile.ShieldRank == 0, "Sword purchase spends only its slot resources.");
            string snapshot = JsonUtility.ToJson(reloaded.Profile);
            Check(reloaded.TryUpgrade(EquipmentSlot.Sword, 1) && !reloaded.TryUpgrade(EquipmentSlot.Shield) &&
                JsonUtility.ToJson(reloaded.Profile) == snapshot, "Repeated or unaffordable purchases leave balances and ranks unchanged.");
            Check(reloaded.TryReward(Reward(reloaded.Profile), out _) && reloaded.TryUpgrade(EquipmentSlot.Shield) &&
                reloaded.TryReward(Reward(reloaded.Profile), out _), "Separate victories fund the independent shield rank.");

            var final = new PlayerProgression(new ProfileStore(path));
            Check(final.Profile.TutorialCompleted && final.Profile.SwordRank == 1 && final.Profile.ShieldRank == 1 &&
                final.Profile.Coins == 160 && final.Profile.Iron == 6 && final.Profile.Experience == 0 &&
                final.Profile.Rewards.Count == 3 && final.Profile.Victories.Count == 1,
                "Three distinct attempts pay without duplicating contract unlocks or adding XP.");
            Check(final.TryEquipTechnique(HunterTechnique.None) &&
                new PlayerProgression(new ProfileStore(path)).Profile.EquippedTechnique == HunterTechnique.None,
                "Unequipping persists without selecting a fallback.");
            var invalid = Reward(final.Profile); invalid.Coins = -1;
            Check(!final.TryReward(invalid, out _), "Negative rewards must be rejected.");
            var conflict = HuntResultRules.Create(final.Profile.ProfileId, first.AttemptId, 2, AttemptPhase.Victory, default, 1, 120, true);
            Check(!final.TryReward(conflict, out _), "An attempt cannot be reassigned to another contract.");
            var rich = final.Profile.Copy(); rich.Coins = int.MaxValue;
            var storage = new ProfileStore(path); storage.Load();
            Check(storage.TrySave(rich, out _), "Overflow fixture must save.");
            var overflow = new PlayerProgression(new ProfileStore(path));
            Check(!overflow.TryReward(Reward(overflow.Profile), out _) && overflow.Profile.Rewards.Count == 3 &&
                overflow.Profile.Coins == int.MaxValue, "Overflow cannot partially apply a payment or ledger entry.");
        }

        private static void CheckFailureAndRecovery(string path)
        {
            var store = new ProfileStore(path);
            var seed = store.Load(); seed.Coins = 200; seed.Iron = 4; seed.GuildFragments = 1;
            Check(store.TrySave(seed, out _), "Save fixture must initialize.");
            var progression = new PlayerProgression(new ProfileStore(path));
            var reward = Reward(progression.Profile);
            string original = File.ReadAllText(path);
            using (var locked = new FileStream(path + ".tmp", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Check(!progression.TryUpgrade(EquipmentSlot.Sword) && progression.Profile.Coins == 200 && progression.Profile.SwordRank == 0,
                    "A failed save must not spend currency or grant a rank.");
                Check(!progression.TryEquipTechnique(HunterTechnique.BrasaVital) && progression.Profile.EquippedTechnique == HunterTechnique.None,
                    "A failed save cannot equip a technique.");
                Check(!progression.TryReward(reward, out _) && progression.Profile.Rewards.Count == 0,
                    "A failed save must not mark a reward processed.");
            }
            Check(File.ReadAllText(path) == original, "Failed writes must preserve the primary.");
            Check(new ProfileStore(path).Load().Coins == 200, "The interrupted write leaves the committed profile intact.");
            var afterRetry = new PlayerProgression(new ProfileStore(path));
            Check(afterRetry.Profile.Coins == 320 && afterRetry.TryReward(reward, out _) && afterRetry.Profile.Coins == 320,
                "The pending receipt recovers once and remains deduplicated.");
            File.WriteAllText(path, "{truncated");
            var recoveryStore = new ProfileStore(path);
            var recovered = recoveryStore.Load();
            Check(recoveryStore.CanWrite && recovered.Coins == 200 && recoveryStore.Notice.Length > 0, "Corrupt primary must recover its last valid backup with a notice.");
            string backup = File.ReadAllText(path + ".bak");
            recovered.TutorialCompleted = true;
            Check(recoveryStore.TrySave(recovered, out _) && File.ReadAllText(path + ".bak") == backup &&
                Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".corrupt-*").Length == 1,
                "Recovery must preserve both the valid backup and corrupt evidence.");
            string valid = File.ReadAllText(path);
            string stagedPath = path + ".staged";
            File.WriteAllText(stagedPath + ".tmp", valid);
            var staged = new ProfileStore(stagedPath); staged.Load();
            Check(!staged.CanWrite && !File.Exists(stagedPath), "A temporary-only candidate is unconfirmed; preserve it without granting its progress.");
            string futureVersion = "\"Version\":" + (PlayerProfile.CurrentVersion + 1);
            File.WriteAllText(path, valid.Replace("\"Version\":" + PlayerProfile.CurrentVersion, futureVersion));
            var future = new ProfileStore(path);
            future.Load();
            Check(!future.CanWrite && !future.TrySave(new PlayerProfile(), out _) && File.ReadAllText(path).Contains(futureVersion),
                "Future saves must block writes even when an older backup exists.");
            File.WriteAllText(path, "{}"); File.WriteAllText(path + ".bak", "{}");
            var corrupt = new ProfileStore(path); corrupt.Load();
            Check(!corrupt.CanWrite && !corrupt.TrySave(new PlayerProfile(), out _) && File.ReadAllText(path) == "{}",
                "Unrecoverable data must not be replaced with a blank profile.");
            var invalid = new PlayerProfile { Coins = -1 };
            Check(!invalid.IsValid(), "Negative profile balances must fail validation.");
            invalid = new PlayerProfile { SwordRank = 4 };
            Check(!invalid.IsValid(), "Out-of-range equipment must fail validation.");
        }

        private static void CheckEquipment()
        {
            var attack = new AttackDefinition { Damage = 20, BlockCost = 35, Parryable = false };
            var block = CombatRules.ResolveDefense(attack, false, true, true, false, 34, 0.2f, 30, EquipmentRules.BlockCostMultiplier(1));
            Check(block.Outcome == DamageOutcome.Blocked && Mathf.Approximately(block.StaminaCost, 33.25f) && Mathf.Approximately(block.Damage, 4),
                "Shield rank must reduce the actual guard cost and guard-break threshold, not health damage.");
            block = CombatRules.ResolveDefense(attack, false, true, true, false, 33.25f, 0.2f, 30, EquipmentRules.BlockCostMultiplier(1));
            Check(block.Outcome == DamageOutcome.GuardBroken, "Spending the last stamina must still cause guard break.");
            Check(attack.Damage == 20 && attack.BlockCost == 35, "Upgrades must not mutate shared attack definitions.");
        }

        public static void ValidateBuildConfiguration()
        {
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            Check(scenes.Length >= 3 && scenes[0] == TrialSession.MenuScenePath && scenes.Contains(TrialSession.RefugeScenePath) &&
                scenes.Contains(ExpeditionSetup.ArenaPath), "Build must start at MainMenu and include refuge and Guardian arena.");
            Check(EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneWindows64, "Select Windows x86_64 before the manual phase 5 build.");
        }

        [MenuItem("Contract Slayers/Build Phase 5 Windows Player (Manual)")]
        public static void BuildWindows()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Build must not change Play Mode.");
            Run();
            Directory.CreateDirectory("Builds/Phase5");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { TrialSession.MenuScenePath, TrialSession.RefugeScenePath, ExpeditionSetup.ArenaPath },
                locationPathName = "Builds/Phase5/ContractSlayers.exe", target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            Check(report.summary.result == BuildResult.Succeeded, "Phase 5 build failed; inspect the Console.");
            Debug.Log("Phase 5 Windows build prepared at Builds/Phase5/ContractSlayers.exe. It was not launched.");
        }

        private static RewardReceipt Reward(PlayerProfile profile) =>
            HuntResultRules.Create(profile.ProfileId, Guid.NewGuid().ToString("N"), 1, AttemptPhase.Victory, default, 1, 120, true);
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
