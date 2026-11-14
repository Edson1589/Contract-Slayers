using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class BeastChecks
    {
        [MenuItem("Contract Slayers/Validate Phase 9 (Edit Mode)")]
        [MenuItem("Contract Slayers/Validate v0.2 Phase 4A (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Beast checks must not enter Play Mode.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BeastSetup.DataPath);
            Check(data != null && data.Family == BossFamily.Quadruped && data.Boss != null, "Quadruped data is required.");
            CheckRules(data); CheckAssets(data); CheckArena();
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase9Checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try { CheckOptions(); CheckCatalog(); CheckProgression(Path.Combine(directory, "hunter.json")); CheckMigration(Path.Combine(directory, "v5.json")); }
            finally
            {
                Check(Path.GetDirectoryName(directory).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("ContractSlayersPhase9Checks-", StringComparison.Ordinal), "Unsafe fixture cleanup path.");
                Directory.Delete(directory, true);
            }
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Checks must not start a runner.");
            Debug.Log("Phase4A: PASS - five-contract access, retired variants, Heath stats/attack timing, committed trajectories, baked quadruped/arena assets, distinct-charge identity, repeat/deduplicated rewards, Zarpazo/Aliento/amulet, v5 migration and journal/reload. Edit Mode only; no gameplay, latency, peers, build or personal profile used.");
        }

        private static void CheckRules(BossCombatDefinition data)
        {
            Check(data.Strikes(BossPattern.Charge, 1, 0) == 1 && data.Strikes(BossPattern.Charge, 2, 0) == 2 &&
                data.Strikes(BossPattern.Bite, 1, 0) == 2 && data.Strikes(BossPattern.Bite, 2, 1) == 2, "One encounter: paired charges and double bites, independent of retired difficulty.");
            Check(Enumerable.Range(0, 6).All(i => data.Sequence(i, 1, 0) != BossPattern.Leap) &&
                Enumerable.Range(0, 6).Any(i => data.Sequence(i, 2, 0) == BossPattern.Leap), "Leap starts in phase two.");
            Check(data.Boss.MaxHealth == 2650 && data.Boss.MaxPosture == 165 && Mathf.Approximately(data.TransitionDuration, 1.2f), "v0.2 Heath base stats and transition.");
            Check(Mathf.Approximately(data.Charge.Timing.Windup, .78f) && Mathf.Approximately(data.ChargeLinkRecovery, .65f) && Mathf.Approximately(data.Leap.Timing.Windup, .90f) &&
                data.LeapFlightSeconds < data.Leap.Timing.Windup && data.ChargeWidth >= data.BodyRadius * 2, "Readable and physically consistent telegraphs.");
            Check(data.Charge.Damage == 30 && data.Bites[0].Damage == 15 && data.Bites[1].Damage == 19 && data.Tail.Damage == 23 && data.Leap.Damage == 33,
                "v0.2 charge/bite/tail/leap damage.");
            Check(Mathf.Approximately(data.Bites[0].Timing.Windup, .48f) && Mathf.Approximately(data.Bites[0].Timing.Active + data.Recovery(BossPattern.Bite, 0, 1, 0) + data.Bites[1].Timing.Windup, .40f) &&
                Mathf.Approximately(data.Bites[1].Timing.Recovery, .95f) && Mathf.Approximately(data.Tail.Timing.Windup, .66f) && Mathf.Approximately(data.Tail.Timing.Recovery, 1.10f) &&
                Mathf.Approximately(data.Leap.Timing.Recovery, 1.45f), "Bite follow-up and closing recoveries match v0.2.");
            Check(BeastRules.PatternAtRange(0, 1, 2, 2.6f) == BossPattern.Bite && BeastRules.PatternAtRange(0, 1, 8, 2.6f) == BossPattern.Charge &&
                BeastRules.PatternAtRange(2, 2, 8, 2.6f) == BossPattern.Leap, "Close bites, medium charge and independent phase-two leap.");
            Check(data.Charge.Unblockable && !data.Charge.Parryable && data.Leap.IsArea && data.Leap.Unblockable &&
                !data.Leap.Parryable && !data.Tail.IsArea && data.Tail.Arc <= 180, "Dodge and rear-sweep defense rules.");
            Check(BeastRules.InRear(Vector3.zero, Vector3.forward, Vector3.back * 3, data.Tail.Range) &&
                !BeastRules.InRear(Vector3.zero, Vector3.forward, Vector3.forward * 3, data.Tail.Range) &&
                !BeastRules.InRear(Vector3.zero, Vector3.forward, Vector3.back * 20, data.Tail.Range), "Rear threat uses the rear sector and range.");
            var origin = new Vector3(2, 0, 3); var target = new Vector3(2, 10, 30);
            var destination = BeastRules.Destination(origin, target, data.LeapDistance);
            Check(destination.y == origin.y && Mathf.Approximately(Vector3.Distance(origin, destination), data.LeapDistance), "Leap target snapshots retain the flat arena baseline and range cap.");
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                var charge = data.Charge.Timing; int active = CombatRules.Ticks(charge.Windup, delta);
                int end = active + CombatRules.Ticks(charge.Active, delta);
                Check(BeastRules.MotionProgress(BossPattern.Charge, charge, active - 1, delta, data.LeapFlightSeconds) == 0 &&
                    BeastRules.MotionProgress(BossPattern.Charge, charge, end, delta, data.LeapFlightSeconds) == 1, "Charge waits for its warning and reaches its committed endpoint.");
                for (int tick = active; tick <= end; tick++)
                {
                    float progress = BeastRules.MotionProgress(BossPattern.Charge, charge, tick, delta, data.LeapFlightSeconds);
                    var position = BeastRules.MotionPosition(BossPattern.Charge, origin, destination, progress, data.LeapHeight);
                    Check(Mathf.Approximately(position.x, origin.x) && Mathf.Approximately(position.y, origin.y) &&
                        position.z >= origin.z && position.z <= destination.z, "Charge cannot curve or overshoot the frozen line.");
                }
                int landing = CombatRules.Ticks(data.Leap.Timing.Windup, delta);
                Check(BeastRules.MotionProgress(BossPattern.Leap, data.Leap.Timing, landing, delta, data.LeapFlightSeconds) == 1 &&
                    CombatRules.Window(data.Leap.Timing, landing - 1, delta) == ActionWindow.Windup &&
                    CombatRules.Window(data.Leap.Timing, landing, delta) == ActionWindow.Active, "Landing damage begins only after the marked warning/flight.");
                float normalRecovery = data.Recovery(BossPattern.Charge, 1, 2, 0), difficultRecovery = data.Recovery(BossPattern.Charge, 1, 2, 1);
                Check(Mathf.Approximately(normalRecovery, 1.55f) && difficultRecovery == normalRecovery &&
                    Mathf.Approximately(data.Recovery(BossPattern.Charge, 0, 1, 0), 1.30f), "A full closing opening follows the pair; retired difficulty cannot shorten it.");
            }
            var apex = BeastRules.MotionPosition(BossPattern.Leap, origin, destination, .5f, data.LeapHeight);
            Check(Mathf.Approximately(apex.y, data.LeapHeight) &&
                BeastRules.MotionPosition(BossPattern.Leap, origin, destination, 1, data.LeapHeight) == destination, "Leap height is authoritative and landing returns to ground exactly.");
            Check(BossRules.ShouldTransition(50, 100, 1) && !BossRules.ShouldTransition(50, 100, 2) && !BossRules.ShouldTransition(0, 100, 1), "One transition; lethal damage takes precedence.");
            var guardian = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            Check(guardian.IsAshGuardian && guardian.Strikes(BossPattern.Combo, 1, 0) == 2 && guardian.Strikes(BossPattern.Combo, 1, 1) == 2 &&
                guardian.Sequence(0, 1, 0) == guardian.Sequence(0, 1, 1) && guardian.Recovery(BossPattern.Overhead, 0, 2, 1) == guardian.Overhead.Timing.Recovery,
                "The v0.2 Guardian has one encounter; other families retain their pending legacy variants.");
            foreach (var pattern in new[] { BossPattern.Charge, BossPattern.Bite, BossPattern.Tail, BossPattern.Leap })
                Check(!string.IsNullOrWhiteSpace(BeastVisuals.Cue(BossState.Preparation, pattern, 0, 2)), "Every attack has a non-color cue.");
        }

        private static void CheckAssets(BossCombatDefinition data)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeastSetup.PrefabPath);
            Check(prefab != null && prefab.GetComponents<BossController>().Length == 1 && prefab.GetComponent<BeastVisuals>() != null &&
                prefab.GetComponent<BossVisuals>() == null && prefab.GetComponent<NetworkTransform>() != null && prefab.GetComponent<SessionAudioVolume>() != null,
                "One shared boss controller with separate quadruped presentation and network pose.");
            var network = prefab.GetComponent<NetworkObject>();
            Check(prefab.GetComponentsInChildren<NetworkBehaviour>(true).All(b => network.NetworkedBehaviours.Contains(b)), "Network behaviours remain baked.");
            Check(prefab.GetComponentsInChildren<MeleeHitbox>().Length == 3 && prefab.GetComponent<Rigidbody>().isKinematic &&
                !prefab.GetComponent<Rigidbody>().useGravity && prefab.GetComponentsInChildren<Animator>().All(a => !a.applyRootMotion), "Authority owns movement; hitboxes never add contact damage.");
            var visuals = new SerializedObject(prefab.GetComponent<BeastVisuals>());
            Check(visuals.FindProperty("legs").arraySize == 4, "Quadruped must have four poseable legs.");
            foreach (string field in new[] { "boss", "body", "jaw", "tail", "eyes", "warning", "direction", "cue", "audioSource", "chargeCue", "biteCue", "tailCue", "impactCue", "breakCue" })
                Check(visuals.FindProperty(field).objectReferenceValue != null, "Missing visual reference: " + field);
            Check(prefab.GetComponentsInChildren<MeshFilter>().All(f => f.sharedMesh != null && AssetDatabase.Contains(f.sharedMesh)), "Low-poly meshes must persist as assets.");
            for (int difficulty = 0; difficulty < 1; difficulty++)
            {
                var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>("Assets/09_Data/Contracts/" + CampaignRules.ContractId(2, difficulty) + ".asset");
                Check(contract.IsAvailable && contract.EncounterPrefab == network && contract.Boss == data.Boss && contract.ArenaScenePath == BeastSetup.ArenaPath &&
                    contract.ExpectedIron == 0 && contract.ExpectedCores == 0 && contract.ExpectedFangs == difficulty + 2, "II contract must resolve the actual encounter and family material.");
            }
        }

        private static void CheckArena()
        {
            Check(EditorBuildSettings.scenes.Any(s => s.path == BeastSetup.ArenaPath && s.enabled && s.guid.ToString() == AssetDatabase.AssetPathToGUID(BeastSetup.ArenaPath)) &&
                SceneUtility.GetBuildIndexByScenePath(BeastSetup.ArenaPath) >= 0, "New arena must resolve by stable scene GUID and build index without generating a build.");
            var previous = SceneManager.GetActiveScene(); var loaded = SceneManager.GetSceneByPath(BeastSetup.ArenaPath);
            bool existing = loaded.IsValid() && loaded.isLoaded;
            var scene = existing ? loaded : EditorSceneManager.OpenScene(BeastSetup.ArenaPath, OpenSceneMode.Additive);
            try
            {
                var context = ExpeditionScene.RequireContext(scene);
                Check(!context.IsRefuge && context.BossSpawn != null && context.Threshold != null && context.Threshold.isTrigger &&
                    context.ArenaGate != null && !context.ArenaGate.enabled, "Safe-zone context and threshold gate.");
                Check(!context.IsAtThreshold(context.HunterSpawn.position) && !context.AreHuntersInsideArena(new[] { context.HunterSpawn.position }), "Spawn must remain safely outside the combat plane.");
                Check(context.AreHuntersInsideArena(Enumerable.Repeat(new Vector3(0, 0, -17), 4).ToArray()), "Four hunters can assemble beyond the threshold.");
                var roots = scene.GetRootGameObjects();
                Check(roots.SelectMany(r => r.GetComponentsInChildren<ProBuilderMesh>()).Count() >= 10 &&
                    roots.SelectMany(r => r.GetComponentsInChildren<Light>()).Any(l => l.type == LightType.Directional) &&
                    roots.SelectMany(r => r.GetComponentsInChildren<Camera>()).All(c => !c.enabled), "Editable blockout and lighting must retain the persistent gameplay camera owner.");
                var floor = roots.SelectMany(r => r.GetComponentsInChildren<Transform>()).Single(t => t.name == "ClearingFloor").GetComponent<BoxCollider>();
                Check(floor.bounds.size.x >= 40 && floor.bounds.size.z >= 50 && context.Threshold.bounds.size.x >= 40, "Clearing must retain wide charge and dodge corridors.");
                Check(!roots.SelectMany(r => r.GetComponentsInChildren<NetworkRunner>()).Any(), "Arena assets must not contain a runner.");
            }
            finally { if (!existing) EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(previous); }
        }

        private static void CheckProgression(string path)
        {
            var progression = new PlayerProgression(new ProfileStore(path));
            Check(!CampaignRules.Eligible(progression.Profile, CampaignRules.ContractId(2, 0)), "II starts locked.");
            Check(!progression.TryCraftHeathAmulet() && !progression.TryEquipAmulet(true) && !progression.TryEquipAbility(ActiveAbility.Zarpazo), "Fresh equipment and technique stay locked.");
            Check(progression.TrySkipTutorial(), "Introduction can be skipped.");
            Check(progression.TryReward(Reward(progression.Profile, 1), out _), "Guardian fixture payment.");
            Check(CampaignRules.Eligible(progression.Profile, CampaignRules.ContractId(2, 0)) &&
                !progression.Profile.UnlockedAbilities.Contains("aliento"), "I opens II without prematurely unlocking Aliento.");
            var metrics = new HuntMetrics { Evasions = 2 }; metrics.CounterCharge(2); metrics.CounterCharge(2);
            Check(metrics.ChargeCounterattacks == 1, "One charge cannot grant two counterattacks.");
            metrics.CounterCharge(3); metrics.CounterCharge(2);
            Check(metrics.ChargeCounterattacks == 2 && metrics.IsValid, "Different passes of one pair qualify; older/repeated identities do not.");
            var first = Reward(progression.Profile, 2); first.Metrics = metrics;
            Check(progression.TryReward(first, out var awarded), "Heath first win.");
            Check(progression.Profile.Coins == 270 && progression.Profile.Fangs == 2 && progression.Profile.Iron == 2 && progression.Profile.GuildFragments == 2 &&
                progression.Profile.CreditedPm == 4 && awarded.GrantedSeal == "heath-fang" && !progression.Profile.Achievements.Contains("heath-fang:trajectory-hunter"), "Base victory pays and unlocks, but does not grant an ineligible identity.");
            Check(progression.Profile.UnlockedAbilities.Contains("aliento") && progression.Profile.UnlockedAbilities.Contains("zarpazo-de-brezal") &&
                progression.Profile.Recipes.Contains("heath-fang") && !CampaignRules.Eligible(progression.Profile, CampaignRules.ContractId(2, 1)), "II unlocks both techniques and the recipe; retired contracts remain unavailable.");
            Check(progression.TryCraftHeathAmulet() && progression.TryCraftHeathAmulet() && progression.TryEquipAmulet(true) && progression.Profile.Coins == 130 && progression.Profile.Fangs == 0,
                "Amulet craft charges once and consumes only Heath material.");
            Check(progression.TryEquipAbility(ActiveAbility.Zarpazo) && PrivateRoomRules.Loadout(progression.Profile).HeathAmulet && PrivateRoomRules.ValidLoadout(PrivateRoomRules.Loadout(progression.Profile)), "Confirmed cooperative loadout contains amulet and Zarpazo.");
            var feat = Reward(progression.Profile, 2); feat.Metrics = metrics; feat.Metrics.Flasks = 1; feat.Metrics.LifeLost = 1; feat.FeatEligible = true;
            Check(progression.TryReward(feat, out var emblem) && emblem.GrantedPm == 0 && emblem.GrantedAchievements == "trajectory-hunter", "Identity awards an emblem without PM.");
            var repeat = Reward(progression.Profile, 2); repeat.Metrics = feat.Metrics; repeat.FeatEligible = true;
            Check(progression.TryReward(repeat, out var third) && third.GrantedPm == 1, "Third victory repeats full payment and only grants the unique milestone PM.");
            Check(progression.Profile.Coins == 430 && progression.Profile.Fangs == 4 && progression.Profile.GuildFragments == 4 && progression.Profile.CreditedPm == 5 &&
                progression.Profile.Achievements.Count(id => id == "heath-fang:trajectory-hunter") == 1 && progression.Profile.Experience == 0, "Repeat payout has no duplicate seal/emblem/XP.");
            var reloaded = new PlayerProgression(new ProfileStore(path));
            Check(reloaded.TryReward(repeat, out _) && reloaded.Profile.Coins == 430 && reloaded.Profile.Fangs == 4 && reloaded.Profile.Rewards.Count == 4 &&
                reloaded.Profile.HeathAmuletOwned && reloaded.Profile.HeathAmuletEquipped && reloaded.Profile.EquippedAbility == "zarpazo-de-brezal", "Journal/reload preserves options and rejects duplicate payment.");
            Check(reloaded.TryEquipAmulet(false) && reloaded.Profile.HeathAmuletOwned && reloaded.Profile.Coins == 430, "Guild insignia can be re-equipped free.");
        }

        private static void CheckOptions()
        {
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                var state = new ActiveAbilityState();
                Check(!state.TryActivate(ActiveAbility.Zarpazo, HunterAction.Ready, 100, delta) && state.ReadyTick == 0, "A dodge input alone cannot activate Zarpazo or spend cooldown.");
                Check(state.TryActivate(ActiveAbility.Zarpazo, HunterAction.Ready, 100, delta, recentEvasion: true) &&
                    state.ReadyTick == 100 + CombatRules.Ticks(24, delta) && state.ExpiresTick == 100 + CombatRules.Ticks(4, delta), "Zarpazo uses its own four-second window and 24-second cooldown.");
                Check(!state.TryActivate(ActiveAbility.Zarpazo, HunterAction.Ready, 101, delta, recentEvasion: true) && state.TryConsumeReplica(101) && !state.TryConsumeReplica(101), "The connecting-hit benefit and cooldown cannot repeat.");
                state = default;
                Check(!state.TryActivate(ActiveAbility.Aliento, HunterAction.Ready, 100, delta, missingStamina: false) && state.ReadyTick == 0 &&
                    state.TryActivate(ActiveAbility.Aliento, HunterAction.Ready, 100, delta, missingStamina: true) && state.ReadyTick == 100 + CombatRules.Ticks(30, delta), "Aliento rejects full stamina without spending cooldown.");
                state = default;
                Check(state.TryActivate(ActiveAbility.Zarpazo, HunterAction.Ready, 100, delta, recentEvasion: true) && !state.TryConsumeReplica(state.ExpiresTick), "An expired technique cannot boost a later hit.");
            }
            var tree = new TreeAllocation(); tree.Set(13, 1);
            Near(UpgradeTreeRules.DodgeCostMultiplier(default, true) * 22, 23.1f, "Amulet surcharge on base cost.");
            Near(UpgradeTreeRules.DodgeCostMultiplier(tree, true) * 22, 20.9f, "Amulet and M4 sum on the same base.");
            Near(UpgradeTreeRules.Damage(default, 0, HunterAction.Light1, true, false, false, false, true), 1.08f, "Amulet benefits the first evasion counterattack.");
            Near(UpgradeTreeRules.Damage(default, 0, HunterAction.Light1, true, false, true, false, true), 1, "Parry cannot trigger the amulet.");
            Near(UpgradeTreeRules.Damage(default, 0, HunterAction.Light1, false, false, false, false, true), 1, "Ordinary sword hit has no amulet bonus.");
            Near(UpgradeTreeRules.Damage(default, 0, HunterAction.Heavy, true, false, false, false, true, true), 1.26f, "Zarpazo stacks with the amulet.");
            Near(UpgradeTreeRules.Damage(default, 3, HunterAction.Heavy, true, false, false, false, true, true), 1.30f, "Combined damage respects the shared cap.");
            var forged = new RoomMember { HeathAmulet = true }; Check(!PrivateRoomRules.ValidLoadout(forged), "Invalid cooperative loadout stays rejected.");
        }

        private static void CheckCatalog()
        {
            var systems = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var entries = new SerializedObject(systems.GetComponentInChildren<TrialSession>(true)).FindProperty("contracts");
            Check(entries.arraySize == 5, "Five active contracts.");
            var profile = new PlayerProfile { TutorialSkipped = true }; CampaignRules.Synchronize(profile);
            Check(profile.UnlockedContracts.SequenceEqual(new[] { CampaignRules.ContractId(1, 0) }), "Introduction opens only Guardian.");
            profile.Seals.Add("ash-guardian"); CampaignRules.Synchronize(profile);
            Check(profile.UnlockedContracts.Count == 4 && !CampaignRules.Eligible(profile, CampaignRules.ContractId(5, 0)), "Guardian opens the three intermediate bosses in parallel.");
            for (int boss = 1; boss <= 5; boss++)
            {
                var contract = (ContractDefinition)entries.GetArrayElementAtIndex(boss - 1).objectReferenceValue;
                Check(contract.IsAvailable && contract.Id == CampaignRules.ContractId(boss, 0) && contract.ExpectedCoins == HuntResultRules.Coins[boss - 1] &&
                    contract.ExpectedGuildFragments == 1 && contract.ExpectedExperience == 0 && contract.DifficultyIndex == 0 && contract.Conditions == "Ninguna", "Unique catalog IDs, rewards and no active XP/conditions.");
                Check(!CampaignRules.Eligible(profile, CampaignRules.ContractId(boss, 1)) && !CampaignRules.Eligible(profile, CampaignRules.ContractId(boss, 2)), "Legacy variants cannot be selected.");
            }
            for (int mask = 0; mask < 16; mask++)
                Check(CampaignRules.Eligible(5, 0, mask, 0, mask) == (mask == 15), "Sovereign requires every prior seal.");
            var host = PrivateRoomRules.Loadout(profile); host.ProfileReceived = host.CanSave = host.Ready = true;
            var guest = PrivateRoomRules.Loadout(new PlayerProfile { TutorialSkipped = true }); guest.ProfileReceived = guest.CanSave = guest.Ready = true;
            Check(!PrivateRoomRules.CanDepart(new[] { host, guest }, true, 2), "Host seals cannot bypass a client's missing access.");
        }

        private static void CheckMigration(string path)
        {
            var old = new PlayerProfile { Version = 5, TutorialSkipped = true, Coins = 333, SwordRank = 2 };
            old.Seals.Add("ash-guardian"); old.Seals.Add("heath-fang"); CampaignRules.Synchronize(old);
            old.UnlockedAbilities.Remove("zarpazo-de-brezal");
            string payload = JsonUtility.ToJson(old).Replace("\"HeathAmuletOwned\":false,", "").Replace("\"HeathAmuletEquipped\":false,", "");
            string digest;
            using (var hash = System.Security.Cryptography.SHA256.Create()) digest = Convert.ToBase64String(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload)));
            File.WriteAllText(path, JsonUtility.ToJson(new LegacyEnvelope { Version = 5, Payload = payload, Checksum = digest }));
            var migrated = new PlayerProgression(new ProfileStore(path));
            Check(migrated.CanSave && migrated.Profile.Version == PlayerProfile.CurrentVersion && migrated.Profile.ProfileId == old.ProfileId &&
                migrated.Profile.Coins == 333 && migrated.Profile.SwordRank == 2 && migrated.Profile.UnlockedAbilities.Contains("zarpazo-de-brezal") &&
                !migrated.Profile.HeathAmuletOwned && !migrated.Profile.HeathAmuletEquipped, "v5 migration preserves identity/resources/ranks and adds earned technique access without granting equipment.");
            Check(new PlayerProgression(new ProfileStore(path)).Profile.Coins == 333, "Reload does not repeat migration payment.");
            string before = JsonUtility.ToJson(migrated.Profile);
            Check(!migrated.TryCraftHeathAmulet() && JsonUtility.ToJson(migrated.Profile) == before, "Missing exclusive material leaves every balance unchanged.");
        }
        [Serializable] private sealed class LegacyEnvelope { public int Version; public string Payload, Checksum; }
        private static RewardReceipt Reward(PlayerProfile profile, int boss) => HuntResultRules.Create(profile.ProfileId, Guid.NewGuid().ToString("N"), boss,
            AttemptPhase.Victory, new HuntMetrics(), 1, 90, true);
        private static void Near(float actual, float expected, string message) => Check(Mathf.Abs(actual - expected) < .001f, message);
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
