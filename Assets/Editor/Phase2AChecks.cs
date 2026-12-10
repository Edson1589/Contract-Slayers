using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Fusion;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class Phase2AChecks
    {
        [Serializable] private sealed class Envelope { public int Version; public string Payload, Checksum; }
        [Serializable] private sealed class LegacyProfile
        {
            public int Version, Coins = 67, Iron = 4, Fangs = 3, Cores = 2, Experience = 100, Level = 2;
            public int SwordRank = 2, ShieldRank = 1;
            public string EquippedAbility = "impulso";
            public string[] Victories = { "ash-guardian-normal", "ash-guardian-difficult", "ash-guardian-legendary", "heath-fang-normal" };
            public string[] LegendarySeals = { "ash-guardian" };
            public RewardReceipt[] Rewards = { new RewardReceipt { AttemptId = "legacy-guardian", ContractId = "ash-guardian-normal", RewardId = "legacy-payment", Coins = 100, Iron = 4 } };
        }

        [MenuItem("Contract Slayers/Validate v0.2 Phase 2A (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 2A requires Edit Mode.");
            var scene = SceneManager.GetActiveScene(); bool dirty = scene.isDirty;
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase2AChecks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                CheckCatalog();
                CheckVirtualProfiles(directory);
                CheckTutorialSaves(directory);
                CheckMetrics();
                CheckTransactions(Path.Combine(directory, "transactions.json"));
                CheckRecovery(Path.Combine(directory, "recovery.json"));
                CheckFailures(Path.Combine(directory, "failures.json"));
                for (int version = 1; version <= 3; version++) CheckMigration(Path.Combine(directory, "legacy" + version + ".json"), version);
                Check(SceneManager.GetActiveScene() == scene && scene.isDirty == dirty, "Checks must preserve the active scene.");
                Debug.Log("Phase2A: PASS - catalog, access, virtual player profile isolation, tutorial checkpoints and legacy choices, metrics, outcomes, exactly-once payment, journal restart, backup, failures, v1-v3 migration. No Play Mode, runner, build or personal profile used.");
            }
            finally
            {
                string absolute = Path.GetFullPath(directory);
                Check(Path.GetDirectoryName(absolute).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(absolute).StartsWith("ContractSlayersPhase2AChecks-", StringComparison.Ordinal), "Cleanup must stay inside this disposable fixture.");
                Directory.Delete(absolute, true);
            }
        }

        private static void CheckCatalog()
        {
            var contracts = AssetDatabase.FindAssets("t:ContractDefinition", new[] { "Assets/09_Data/Contracts" })
                .Select(g => AssetDatabase.LoadAssetAtPath<ContractDefinition>(AssetDatabase.GUIDToAssetPath(g))).Where(c => c.IsAvailable).ToArray();
            Check(contracts.Length == 5 && contracts.Select(c => c.BossNumber).Distinct().Count() == 5, "Exactly one active contract per boss.");
            foreach (var contract in contracts)
                Check(contract.DifficultyIndex == 0 && contract.ExpectedCoins == HuntResultRules.Coins[contract.BossNumber - 1] &&
                    contract.ExpectedExperience == 0 && contract.ExpectedGuildFragments == 1, "Catalog payments must match v0.2 without XP.");
            var guardian = contracts.Single(c => c.BossNumber == 1);
            Check(guardian.ExpectedIron == 2 && guardian.Id == PlayerProfile.InitialContractId, "Guardian retains its stable ID and pays two Hierros de ceniza.");
            var profile = new PlayerProfile();
            Check(profile.IsValid() && profile.UnlockedContracts.SequenceEqual(new[] { guardian.Id }) &&
                contracts.Where(c => CampaignRules.Eligible(profile, c.Id)).SequenceEqual(new[] { guardian }) &&
                guardian.Requirements == CampaignRules.Requirements(1, 0), "A fresh profile can accept only the Guardian, with matching contract text.");
            profile.Seals.Add(CampaignRules.BossIds[0]); CampaignRules.Synchronize(profile);
            Check(Enumerable.Range(1, 4).All(b => CampaignRules.Eligible(profile, CampaignRules.ContractId(b, 0))) &&
                !CampaignRules.Eligible(profile, CampaignRules.ContractId(5, 0)), "Guardian opens II/III/IV in parallel and remains repeatable.");
            for (int i = 1; i < 4; i++) profile.Seals.Add(CampaignRules.BossIds[i]); CampaignRules.Synchronize(profile);
            Check(CampaignRules.Eligible(profile, CampaignRules.ContractId(5, 0)), "All four earlier seals open V.");
            Check(!CampaignRules.Eligible(profile, CampaignRules.ContractId(1, 1)), "Legacy difficulty contracts are retired.");
            Check(Marshal.SizeOf(typeof(HuntResultMessage)) + 32 <= RpcAttribute.MaxPayloadSize, "Personal receipt must fit Fusion's 512-byte RPC budget.");
            Check(Marshal.SizeOf(typeof(RoomMember)) + 32 <= RpcAttribute.MaxPayloadSize, "Profile sync must also fit the RPC budget.");
            var member = PrivateRoomRules.Loadout(profile);
            Check(PrivateRoomRules.ValidLoadout(member) && PrivateRoomRules.Eligible(member, 5, 0), "Network loadouts must use the same campaign seal access.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var serialized = new SerializedObject(prefab.GetComponentInChildren<TrialSession>(true));
            Check(serialized.FindProperty("contracts").arraySize == 5, "The existing session prefab must reference five contracts.");
            Check(!prefab.GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t => t.text == "NIVEL" || t.text == "EXPERIENCIA"), "Visible wallet labels must no longer advertise levels/XP.");
        }

        private static void CheckMetrics()
        {
            var metrics = new HuntMetrics { Phases = 3 };
            metrics.Contribute(24, 0, 10, 1); metrics.Contribute(24, 0, 129, 2);
            Check(!HuntResultRules.Participated(metrics, 2, 2400, 160, 1f / 60), "Two contributions less than 2 seconds apart must fail.");
            metrics.LastContributionTick = 130;
            Check(HuntResultRules.Participated(metrics, 2, 2400, 160, 1f / 60) && metrics.PhaseContributions == 3, "Exact 2-second and 2-percent boundaries must pass.");
            metrics.Damage = 0; metrics.Posture = 8;
            Check(HuntResultRules.Participated(metrics, 2, 2400, 160, 1f / 60), "Five-percent posture boundary must pass.");
            metrics.Posture = 0; metrics.Rescues = 1;
            Check(HuntResultRules.Participated(metrics, 2, 2400, 160, 1f / 60), "A completed rescue can satisfy the base minimum.");
            Check(!HuntResultRules.Participated(default, 2, 2400, 160, 1f / 60) &&
                HuntResultRules.Participated(default, 1, 2400, 160, 1f / 60), "Idle group hunters fail; the active solo hunter qualifies.");
            metrics.LifeLost = float.NaN;
            Check(!metrics.IsValid, "Invalid floating-point metrics must be rejected.");
        }

        private static void CheckVirtualProfiles(string directory)
        {
            var resolver = typeof(TrialSession).GetMethod("ResolveProfilePath", BindingFlags.Static | BindingFlags.NonPublic);
            Check(resolver != null, "Use the same path resolver as the expedition.");
            string Resolve(string assets = null, string fixture = null) =>
                (string)resolver.Invoke(null, new object[] { directory, assets, fixture });

            string primary = Resolve();
            string cloneAssets = Path.Combine(directory, "Library", "VP", "mppm-player2", "Assets");
            string guestPath = Resolve(cloneAssets);
            string otherGuestPath = Resolve(Path.Combine(directory, "Library", "VP", "mppm-player3", "Assets"));
            string fixturePath = Path.Combine(directory, "fixture.json");
            Check(primary == Path.Combine(directory, "Profiles", "hunter.json") && Resolve(cloneAssets, fixturePath) == fixturePath,
                "The regular path and an explicitly selected profile must retain their original locations.");
            Check(guestPath != primary && guestPath != otherGuestPath && guestPath == Resolve(cloneAssets),
                "Each virtual editor must use its own stable save.");

            var host = new PlayerProgression(new ProfileStore(primary));
            Check(host.CanSave && new ProfileStore(primary).Load().ProfileId == host.Profile.ProfileId,
                "Loading the main path twice reproduces the duplicate identity reported by the room.");
            var guest = new PlayerProgression(new ProfileStore(guestPath));
            Check(guest.CanSave && guest.Profile.ProfileId != host.Profile.ProfileId,
                "A new virtual hunter must get a writable identity and independent campaign access.");
            Check(PrivateRoomRules.Eligible(PrivateRoomRules.Loadout(guest.Profile), 1, 0) &&
                new ProfileStore(guestPath).Load().ProfileId == guest.Profile.ProfileId,
                "The virtual hunter has immediate access to the first contract and retains the same identity on reload.");
        }

        private static RewardReceipt Receipt(PlayerProfile profile, AttemptPhase result = AttemptPhase.Victory, bool eligible = true, int boss = 1) =>
            HuntResultRules.Create(profile.ProfileId, Guid.NewGuid().ToString("N"), boss, result,
                new HuntMetrics { Damage = 100, LifeLost = 4, HealingReceived = 0, Flasks = 1, Phases = 3, ThrustParries = 2, Parries = 2 }, 1, 90, eligible);

        private static void CheckTransactions(string path)
        {
            var progression = new PlayerProgression(new ProfileStore(path));
            Check(progression.CanSave && CampaignRules.Eligible(progression.Profile, PlayerProfile.InitialContractId),
                "The first contract is available as soon as the profile loads.");
            var reward = Receipt(progression.Profile);
            Check(progression.TryReward(reward, out var saved) && saved.GrantedPm == 2 && saved.GrantedSeal == "ash-guardian", "First victory grants its seal and two PM together.");
            Check(progression.TryReward(reward, out _) && progression.TryReward(saved, out _), "Duplicate raw and saved receipts return the original result.");
            var reload = new PlayerProgression(new ProfileStore(path));
            Check(reload.CanSave && reload.Profile.Coins == 120 && reload.Profile.GuildFragments == 1 && reload.Profile.Iron == 2 &&
                reload.Profile.CreditedPm == 2 && reload.Profile.Hunts.Single().Victories == 1 && reload.Profile.Rewards.Single().Metrics.Flasks == 1,
                "Reload must retain one payment, personal metrics and one first-victory achievement.");
            Check(reload.TryReward(Receipt(reload.Profile), out saved) && saved.GrantedPm == 0 && string.IsNullOrEmpty(saved.GrantedSeal), "Repeat wins pay resources without repeating unique grants.");
            int coins = reload.Profile.Coins;
            Check(reload.TryReward(Receipt(reload.Profile, AttemptPhase.Victory, false), out _) && reload.Profile.Hunts.Single().Victories == 2,
                "Victory without participation grants no win or payment.");
            Check(reload.TryReward(Receipt(reload.Profile, AttemptPhase.Defeat), out _) && reload.Profile.Hunts.Single().Defeats == 1, "Participating defeat increments once.");
            Check(reload.TryReward(Receipt(reload.Profile, AttemptPhase.Defeat, false), out _) &&
                reload.TryReward(Receipt(reload.Profile, AttemptPhase.Abandoned, false), out _) && reload.Profile.Coins == coins && reload.Profile.Hunts.Single().Defeats == 1,
                "Ineligible defeat and abandonment grant no payment or counters.");
            var invalid = Receipt(reload.Profile); invalid.Coins++;
            Check(!reload.TryReward(invalid, out _), "A forged payment must be rejected.");
            invalid = Receipt(new PlayerProfile());
            Check(!reload.TryReward(invalid, out _), "Another profile's receipt must be rejected.");
            invalid = Receipt(reload.Profile); invalid.AttemptId = reward.AttemptId; invalid.RewardId = reward.RewardId; invalid.Seconds++;
            Check(!reload.TryReward(invalid, out _), "A conflicting receipt must not overwrite the original attempt.");
            for (int boss = 2; boss <= 5; boss++) Check(reload.TryReward(Receipt(reload.Profile, boss: boss), out _), "Other bosses retain personal rewards.");
            Check(reload.Profile.SupremeGuild && reload.Profile.CryptSteel == 2 && reload.Profile.RuinShards == 2 && reload.Profile.CreditedPm == 10,
                "Five campaign seals grant the title and keep Cripta/Ruina materials distinct.");
        }

        private static void CheckRecovery(string path)
        {
            var store = new ProfileStore(path); var profile = store.Load();
            var reward = Receipt(profile);
            Check(store.TryJournal(reward, profile.ProfileId, out _), "A confirmed receipt must journal before profile application.");
            var recovered = new PlayerProgression(new ProfileStore(path));
            Check(recovered.Profile.Coins == 120 && recovered.Profile.Hunts.Single().Victories == 1, "Restart after journaling must apply once.");
            Check(recovered.TryReward(Receipt(recovered.Profile), out _), "Second attempt must save.");
            File.WriteAllText(path, "truncated");
            recovered = new PlayerProgression(new ProfileStore(path));
            Check(recovered.CanSave && recovered.Profile.Coins == 240 && recovered.Profile.Rewards.Count == 2 &&
                recovered.Profile.Hunts.Single().Victories == 2, "Valid backup plus retained journals must recover both results without duplication.");
            var staged = Receipt(recovered.Profile);
            Check(new ProfileStore(path).Load().ProfileId == profile.ProfileId, "Recovery must retain the profile identity.");
            store = new ProfileStore(path); store.Load(); Check(store.TryJournal(staged, profile.ProfileId, out _), "Staged receipt must persist.");
            string journal = Path.Combine(store.JournalPath, staged.AttemptId + ".json"); File.Move(journal, journal + ".tmp");
            recovered = new PlayerProgression(new ProfileStore(path));
            Check(recovered.Profile.Coins == 360 && new PlayerProgression(new ProfileStore(path)).Profile.Coins == 360,
                "A fully flushed journal temporary must also recover exactly once.");
        }

        private static void CheckFailures(string path)
        {
            var store = new ProfileStore(path); var profile = store.Load();
            var progression = new PlayerProgression(new ProfileStore(path));
            var reward = Receipt(profile);
            Directory.CreateDirectory(store.TemporaryPath);
            Check(!progression.TryReward(reward, out _) && progression.Profile.Coins == 0 && progression.PendingReceipt != null && !progression.CanSave,
                "A failed profile replacement must preserve memory state and expose the pending receipt.");
            Check(File.Exists(Path.Combine(store.JournalPath, reward.AttemptId + ".json")), "Save failure must retain the confirmed journal.");
            Directory.Delete(store.TemporaryPath);
            Check(progression.RecoverPending() && progression.Profile.Coins == 120 && progression.Profile.Rewards.Count == 1,
                "Retry after storage failure must apply exactly once without a live room.");
            reward = Receipt(progression.Profile);
            Directory.CreateDirectory(store.TemporaryPath);
            Check(!progression.TryReward(reward, out _), "Second interrupted write must remain pending.");
            var conflicting = JsonUtility.FromJson<RewardReceipt>(JsonUtility.ToJson(reward)); conflicting.Seconds++;
            Check(!progression.TryReward(conflicting, out _) && progression.PendingReceipt.Seconds == reward.Seconds,
                "A conflicting delivery must preserve the original pending receipt in memory.");
            Directory.Delete(store.TemporaryPath);
            Check(progression.RecoverPending() && progression.Profile.Coins == 240, "Original pending receipt must remain recoverable after a conflict.");
            var invalidPath = path + ".invalid";
            File.WriteAllText(invalidPath, "truncated");
            var invalidStore = new ProfileStore(invalidPath); invalidStore.Load();
            Check(!invalidStore.CanWrite && File.ReadAllText(invalidPath) == "truncated", "Unrecoverable input must remain untouched and blocked.");
            string futurePath = path + ".future";
            WriteEnvelope(futurePath, PlayerProfile.CurrentVersion + 1, JsonUtility.ToJson(new PlayerProfile { Version = PlayerProfile.CurrentVersion + 1 }));
            var future = new ProfileStore(futurePath); future.Load(); Check(!future.CanWrite, "Future schema must not be overwritten.");
            string corruptJournalPath = path + ".journal";
            var journalStore = new ProfileStore(corruptJournalPath); var journalProfile = journalStore.Load();
            var journalReceipt = Receipt(journalProfile);
            Check(journalStore.TryJournal(journalReceipt, journalProfile.ProfileId, out _), "Corruption fixture must start with a valid journal.");
            string damaged = Path.Combine(journalStore.JournalPath, journalReceipt.AttemptId + ".json"); File.WriteAllText(damaged, "truncated");
            var blocked = new PlayerProgression(new ProfileStore(corruptJournalPath));
            Check(!blocked.CanSave && blocked.Profile.Coins == 0 && File.ReadAllText(damaged) == "truncated", "A corrupt journal must remain preserved and block new transactions.");
            string overflowPath = path + ".overflow";
            var overflowStore = new ProfileStore(overflowPath); var full = overflowStore.Load(); full.Coins = int.MaxValue;
            Check(overflowStore.TrySave(full, out _), "Overflow fixture must save its initial balance.");
            var overflow = new PlayerProgression(new ProfileStore(overflowPath));
            Check(!overflow.TryReward(Receipt(full), out _) && overflow.Profile.Coins == int.MaxValue && overflow.Profile.Rewards.Count == 0,
                "Overflow must preserve all balances and leave the receipt pending.");
        }

        private static void CheckMigration(string path, int version)
        {
            string payload = JsonUtility.ToJson(new LegacyProfile { Version = version });
            WriteEnvelope(path, version, payload); string original = File.ReadAllText(path);
            var progression = new PlayerProgression(new ProfileStore(path)); var profile = progression.Profile;
            Check(progression.CanSave && profile.Version == PlayerProfile.CurrentVersion && profile.MigrationVersion == PlayerProfile.CurrentVersion && profile.Coins == 67 && profile.Iron == 4 &&
                profile.Fangs == 3 && profile.Cores == 0 && profile.ArchivedCores == 2 && profile.SwordRank == 2 && profile.ShieldRank == 1 && profile.GuildFragments == 0,
                "Migration must preserve mapped resources and sword/shield ranks without retroactive payment.");
            Check(profile.Hunts.Count == 2 && profile.Hunts.All(h => h.Victories == 1) && profile.CreditedPm == 4 && profile.Seals.Count == 2 &&
                profile.Recipes.Count == 2 && TechniqueRules.Available.Count == 8, "Historical difficulties merge into one win and two PM per recognized boss.");
            Check(Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".legacy-*.json").Any(p => File.ReadAllText(p) == original), "Archive must preserve the exact old envelope.");
            var again = new PlayerProgression(new ProfileStore(path));
            Check(again.Profile.ProfileId == profile.ProfileId && again.Profile.CreditedPm == 4 && again.Profile.Coins == 67 && again.Profile.Rewards.Count == 0,
                "A second load must not repeat migration grants.");
            File.WriteAllText(path, "truncated");
            var recovered = new PlayerProgression(new ProfileStore(path));
            Check(recovered.CanSave && recovered.Profile.ProfileId == profile.ProfileId && recovered.Profile.CreditedPm == 4, "Migration must seed a valid backup.");
        }

        private static void CheckTutorialSaves(string directory)
        {
            string hostPath = Path.Combine(directory, "tutorial-host.json");
            string guestPath = Path.Combine(directory, "tutorial-guest.json");
            var host = new PlayerProgression(new ProfileStore(hostPath));
            var guest = new PlayerProgression(new ProfileStore(guestPath));
            var initialLoadout = PrivateRoomRules.Loadout(host.Profile);
            Check(host.Profile.TutorialStep == RefugeTutorialStep.Welcome && !host.Profile.TutorialResolved, "A fresh profile starts at welcome.");
            Check(host.TrySaveTutorial(RefugeTutorialStep.Record, out _) &&
                new ProfileStore(hostPath).Load().TutorialStep == RefugeTutorialStep.Record &&
                new ProfileStore(guestPath).Load().TutorialStep == RefugeTutorialStep.Welcome, "A checkpoint is durable and belongs to one profile.");
            Check(host.TrySaveTutorial(RefugeTutorialStep.Completed, out _) && guest.TrySaveTutorial(RefugeTutorialStep.Skipped, out _) &&
                new ProfileStore(hostPath).Load().TutorialResolved && new ProfileStore(guestPath).Load().TutorialStep == RefugeTutorialStep.Skipped,
                "Completed and skipped tours must survive a reload.");
            Check(host.TrySaveTutorial(RefugeTutorialStep.Movement, out _) && new ProfileStore(hostPath).Load().TutorialResolved &&
                host.Revision == 0 && guest.Revision == 0 && PrivateRoomRules.Loadout(host.Profile).Equals(initialLoadout) &&
                CampaignRules.Eligible(host.Profile, PlayerProfile.InitialContractId) && CampaignRules.Eligible(guest.Profile, PlayerProfile.InitialContractId),
                "Replay keeps automatic welcome suppressed without changing loadout, readiness revision or Guardian access.");

            foreach (bool completed in new[] { true, false })
            {
                string path = Path.Combine(directory, completed ? "legacy-tutorial-complete.json" : "legacy-tutorial-skip.json");
                var profile = new PlayerProfile { Version = 10, Coins = 17 };
                string flag = completed ? "TutorialCompleted" : "TutorialSkipped";
                string payload = JsonUtility.ToJson(profile).Replace($"\"{flag}\":false", $"\"{flag}\":true")
                    .Replace("\"TutorialStep\":0,", "").Replace("\"TutorialResolved\":false,", "");
                WriteEnvelope(path, 10, payload);
                var migrated = new ProfileStore(path).Load();
                Check(migrated.TutorialResolved && migrated.TutorialStep == (completed ? RefugeTutorialStep.Completed : RefugeTutorialStep.Skipped) &&
                    migrated.ProfileId == profile.ProfileId && migrated.Coins == 17, "Existing practice choices and player data must survive migration.");
            }
        }

        private static void WriteEnvelope(string path, int version, string payload)
        {
            string checksum;
            using (var hash = SHA256.Create()) checksum = Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(payload)));
            File.WriteAllText(path, JsonUtility.ToJson(new Envelope { Version = version, Payload = payload, Checksum = checksum }));
        }
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
