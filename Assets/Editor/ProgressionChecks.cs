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
                CheckImpulsoAndEquipment();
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
            Debug.Log("Phase 5 edit-mode checks passed: coherent payments/reload/deduplication, independent upgrades, failed writes, backup recovery, corrupt/future saves, tutorial/equipment selection, base-stat bonuses, Impulso timing and build configuration. No gameplay or personal saves were used.");
        }

        private static void CheckTransactions(string path)
        {
            var progression = new PlayerProgression(new ProfileStore(path));
            Check(progression.CanSave && progression.Profile.IsValid() && progression.Profile.Level == 1, "New profile defaults must be valid.");
            Check(!progression.TryUpgrade(EquipmentSlot.Sword) && !File.Exists(path), "Unaffordable purchases cannot write or deduct.");
            var first = Reward("attempt-1");
            Check(progression.TryReward(first, out var receipt) && receipt.Coins == 100, "A normal victory must pay its confirmed reward.");
            Check(File.Exists(path) && File.Exists(path + ".bak"), "A saved profile must retain a backup.");
            var reloaded = new PlayerProgression(new ProfileStore(path));
            Check(reloaded.TryReward(first, out _) && reloaded.Profile.Coins == 100 && reloaded.Profile.Rewards.Count == 1,
                "Duplicate completion after reload must not pay twice.");
            Check(reloaded.TryReward(Reward("attempt-2"), out _) && reloaded.TryUpgrade(EquipmentSlot.Sword), "Two victories must afford the first sword rank.");
            Check(reloaded.Profile.Coins == 50 && reloaded.Profile.Iron == 2 && reloaded.Profile.SwordRank == 1 && reloaded.Profile.ShieldRank == 0,
                "Sword purchase must deduct one recipe without upgrading the shield.");
            string snapshot = JsonUtility.ToJson(reloaded.Profile);
            Check(!reloaded.TryUpgrade(EquipmentSlot.Sword) && !reloaded.TryUpgrade(EquipmentSlot.Shield) &&
                JsonUtility.ToJson(reloaded.Profile) == snapshot, "Repeat or unaffordable purchases must leave all values unchanged.");
            Check(reloaded.TryReward(Reward("attempt-3"), out _) && reloaded.TryUpgrade(EquipmentSlot.Shield), "A third win must afford the separate shield rank.");
            Check(reloaded.Profile.Coins == 0 && reloaded.Profile.Iron == 2 && reloaded.Profile.Experience == 300 && reloaded.Profile.Level == 3,
                "Payment values and banked XP advancement must be exact.");
            Check(reloaded.TryCompleteTutorial() && !reloaded.TryEquipAbility(ActiveAbility.Aliento), "Tutorial saves; locked abilities remain unavailable.");
            var final = new PlayerProgression(new ProfileStore(path));
            Check(final.Profile.TutorialCompleted && final.Profile.SwordRank == 1 && final.Profile.ShieldRank == 1 && final.Profile.EquippedAbility == PlayerProfile.ImpulsoId,
                "Tutorial, equipment and ability choice must survive reload.");
            Check(final.TryEquipAbility(ActiveAbility.Impulso) && new PlayerProgression(new ProfileStore(path)).Profile.EquippedAbility == PlayerProfile.ImpulsoId,
                "Impulso selection must survive reload.");
            Check(final.Profile.Rewards.Count == 3 && final.Profile.Victories.Count == 1, "Distinct attempts pay independently; repeat contracts are one distinct victory.");
            var invalid = Reward("invalid"); invalid.Coins = -1;
            Check(!final.TryReward(invalid, out _), "Negative rewards must be rejected.");
            var conflict = Reward("attempt-1"); conflict.ContractId = "other-contract";
            Check(!final.TryReward(conflict, out _), "An attempt cannot be reassigned to another contract.");
            var rich = final.Profile.Copy(); rich.Coins = int.MaxValue;
            var storage = new ProfileStore(path); storage.Load();
            Check(storage.TrySave(rich, out _), "Overflow fixture must save.");
            var overflow = new PlayerProgression(new ProfileStore(path));
            Check(!overflow.TryReward(Reward("overflow"), out _) && overflow.Profile.Rewards.Count == 3 && overflow.Profile.Coins == int.MaxValue,
                "Overflow must not partially apply a payment or ledger entry.");
        }

        private static void CheckFailureAndRecovery(string path)
        {
            var store = new ProfileStore(path);
            var seed = store.Load(); seed.Coins = 200; seed.Iron = 4;
            Check(store.TrySave(seed, out _), "Save fixture must initialize.");
            var progression = new PlayerProgression(new ProfileStore(path));
            string original = File.ReadAllText(path);
            using (var locked = new FileStream(path + ".tmp", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Check(!progression.TryUpgrade(EquipmentSlot.Sword) && progression.Profile.Coins == 200 && progression.Profile.SwordRank == 0,
                    "A failed save must not spend currency or grant a rank.");
                Check(!progression.TryReward(Reward("retry-payment"), out _) && progression.Profile.Rewards.Count == 0,
                    "A failed save must not mark a reward processed.");
            }
            Check(File.ReadAllText(path) == original, "Failed writes must preserve the primary.");
            Check(new PlayerProgression(new ProfileStore(path)).Profile.Coins == 200,
                "An interrupted temporary write must not override a valid committed profile.");
            Check(progression.TryReward(Reward("retry-payment"), out _) && progression.Profile.Coins == 300,
                "Retry after a failed save must apply one complete payment.");
            var afterRetry = new PlayerProgression(new ProfileStore(path));
            Check(afterRetry.TryReward(Reward("retry-payment"), out _) && afterRetry.Profile.Coins == 300, "A saved retry must remain deduplicated.");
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

        private static void CheckImpulsoAndEquipment()
        {
            var ability = new ImpulsoState();
            Check(!ability.TryActivate(false, HunterAction.Ready, 100, 0.01f) &&
                !ability.TryActivate(true, HunterAction.Heal, 100, 0.01f) && !ability.TryActivate(true, HunterAction.Dead, 100, 0.01f),
                "Unequipped, healing or dead hunters cannot activate Impulso.");
            Check(ability.TryActivate(true, HunterAction.Ready, 100, 0.01f) && ability.ExpiresTick == 600 && ability.ReadyTick == 2600,
                "Impulso must use five- and twenty-five-second simulation deadlines.");
            ability.BeginStrike(HunterAction.Light1, 101);
            Check(ability.IsActive(101) && !ability.BoostedStrike, "A light attack must not spend or receive the heavy buff.");
            ability.BeginStrike(HunterAction.Heavy, 599);
            Check(ability.BoostedStrike && !ability.IsActive(599), "One accepted heavy consumes the buff before expiry.");
            ability.BeginStrike(HunterAction.Heavy, 600);
            Check(!ability.BoostedStrike && !ability.TryActivate(true, HunterAction.Ready, 2599, 0.01f), "Another heavy cannot reuse the buff or bypass cooldown.");
            Check(ability.TryActivate(true, HunterAction.Ready, 2600, 0.01f), "Ability becomes available at its cooldown boundary.");
            ability.BeginStrike(HunterAction.Heavy, 3100);
            Check(!ability.BoostedStrike, "A heavy exactly at the five-second expiry is not boosted.");
            Check(Mathf.Approximately(45f * EquipmentRules.DamageMultiplier(1), 48.6f) &&
                Mathf.Approximately(45f * EquipmentRules.DamageMultiplier(1) * 1.25f, 60.75f), "Sword and Impulso bonuses must use base damage without compounding reloads.");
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

        private static RewardReceipt Reward(string id) => new RewardReceipt
        { AttemptId = id, ContractId = PlayerProfile.InitialContractId, RewardId = PlayerProfile.InitialContractId + ":" + id, Coins = 100, Iron = 2, Experience = 100 };
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
