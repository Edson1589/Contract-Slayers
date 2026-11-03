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
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Beast checks must not enter Play Mode.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BeastSetup.DataPath);
            Check(data != null && data.Family == BossFamily.Quadruped && data.Boss != null, "Quadruped data is required.");
            CheckRules(data); CheckAssets(data); CheckArena();
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase9Checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try { CheckProgression(Path.Combine(directory, "hunter.json")); }
            finally
            {
                Check(Path.GetDirectoryName(directory).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("ContractSlayersPhase9Checks-", StringComparison.Ordinal), "Unsafe fixture cleanup path.");
                Directory.Delete(directory, true);
            }
            CampaignChecks.Run(); CooperationChecks.Run();
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Checks must not start a runner.");
            Debug.Log("Phase 9 edit-mode checks passed: committed charge/leap trajectories, warning windows, rear threat, phase/difficulty sequences, baked assets, arena context/scene registration, II rewards/Aliento/rank-two persistence and phase 4-8 regressions. No gameplay, latency, multiplayer, build or personal profile was used.");
        }

        private static void CheckRules(BossCombatDefinition data)
        {
            Check(data.Strikes(BossPattern.Charge, 1, 0) == 1 && data.Strikes(BossPattern.Charge, 2, 0) == 2 &&
                data.Strikes(BossPattern.Bite, 1, 0) == 2 && data.Strikes(BossPattern.Bite, 2, 1) == 3, "Normal and difficult sequence counts.");
            Check(Enumerable.Range(0, 6).All(i => data.Sequence(i, 1, 0) != BossPattern.Leap) &&
                Enumerable.Range(0, 6).Any(i => data.Sequence(i, 2, 0) == BossPattern.Leap), "Leap starts in phase two.");
            Check(data.Charge.Timing.Windup >= 1 && data.ChargeLinkRecovery >= .5f && data.Leap.Timing.Windup >= 1.4f &&
                data.LeapFlightSeconds < data.Leap.Timing.Windup && data.ChargeWidth >= data.BodyRadius * 2, "Readable and physically consistent telegraphs.");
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
                Check(difficultRecovery < normalRecovery && difficultRecovery >= 1.2f &&
                    BeastRules.TotalTicks(charge, difficultRecovery, delta) < BeastRules.TotalTicks(charge, normalRecovery, delta), "Difficult shortens recovery while keeping a punish window.");
            }
            var apex = BeastRules.MotionPosition(BossPattern.Leap, origin, destination, .5f, data.LeapHeight);
            Check(Mathf.Approximately(apex.y, data.LeapHeight) &&
                BeastRules.MotionPosition(BossPattern.Leap, origin, destination, 1, data.LeapHeight) == destination, "Leap height is authoritative and landing returns to ground exactly.");
            Check(BossRules.ShouldTransition(50, 100, 1) && !BossRules.ShouldTransition(50, 100, 2) && !BossRules.ShouldTransition(0, 100, 1), "One transition; lethal damage takes precedence.");
            var guardian = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            Check(guardian.Family == BossFamily.Humanoid && guardian.Strikes(BossPattern.Combo, 1, 0) == 2 && guardian.Strikes(BossPattern.Combo, 1, 1) == 3 &&
                guardian.Sequence(0, 1, 0) != guardian.Sequence(0, 1, 1) && guardian.Recovery(BossPattern.Overhead, 0, 2, 1) < guardian.Overhead.Timing.Recovery,
                "Guardian difficult changes sequences/recovery without changing its normal data.");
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
            Check(prefab.GetComponentsInChildren<MeleeHitbox>().Length == 2 && prefab.GetComponent<Rigidbody>().isKinematic &&
                !prefab.GetComponent<Rigidbody>().useGravity && prefab.GetComponentsInChildren<Animator>().All(a => !a.applyRootMotion), "Authority owns movement; hitboxes never add contact damage.");
            var visuals = new SerializedObject(prefab.GetComponent<BeastVisuals>());
            Check(visuals.FindProperty("legs").arraySize == 4, "Quadruped must have four poseable legs.");
            foreach (string field in new[] { "boss", "body", "jaw", "tail", "eyes", "warning", "direction", "cue", "audioSource", "chargeCue", "biteCue", "tailCue", "impactCue", "breakCue" })
                Check(visuals.FindProperty(field).objectReferenceValue != null, "Missing visual reference: " + field);
            Check(prefab.GetComponentsInChildren<MeshFilter>().All(f => f.sharedMesh != null && AssetDatabase.Contains(f.sharedMesh)), "Low-poly meshes must persist as assets.");
            for (int difficulty = 0; difficulty < 2; difficulty++)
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
            for (int i = 0; i < 6; i++) Check(progression.TryReward(Reward(1, "guardian-" + i), out _), "Guardian fixture payments.");
            Check(CampaignRules.Eligible(progression.Profile, CampaignRules.ContractId(2, 0)) &&
                !progression.Profile.UnlockedAbilities.Contains("aliento"), "I opens II without prematurely unlocking Aliento.");
            for (int i = 0; i < 3; i++) Check(progression.TryReward(Reward(2, "beast-" + i), out _), "II normal fixture payments.");
            Check(progression.Profile.Coins == 900 && progression.Profile.Iron == 12 && progression.Profile.Fangs == 6 && progression.Profile.Experience == 900 &&
                progression.Profile.UnlockedAbilities.Contains("aliento") && CampaignRules.Eligible(progression.Profile, CampaignRules.ContractId(2, 1)), "II pays its own material and unlocks ability/difficult.");
            foreach (var slot in new[] { EquipmentSlot.Sword, EquipmentSlot.Shield })
                Check(progression.TryUpgrade(slot) && progression.TryUpgrade(slot), "Separate sequential rank-two purchases.");
            Check(progression.Profile.Coins == 0 && progression.Profile.Fangs == 0 && progression.Profile.Iron == 8 &&
                progression.Profile.SwordRank == 2 && progression.Profile.ShieldRank == 2 && progression.TryEquipAbility(ActiveAbility.Aliento), "Rank-two costs and selection.");
            var reloaded = new PlayerProgression(new ProfileStore(path));
            Check(reloaded.TryReward(Reward(2, "beast-2"), out _) && reloaded.Profile.Coins == 0 && reloaded.Profile.Fangs == 0 &&
                reloaded.Profile.Rewards.Count == 9 && reloaded.Profile.SwordRank == 2 && reloaded.Profile.ShieldRank == 2 && reloaded.Profile.EquippedAbility == "aliento", "Reload cannot duplicate a payment or lose purchases/unlocks.");
            Check(Mathf.Approximately(45 * EquipmentRules.DamageMultiplier(2), 52.2f) &&
                Mathf.Approximately(35 * EquipmentRules.BlockCostMultiplier(2), 31.5f), "Rank-two benefits remain based on original values.");
        }
        private static RewardReceipt Reward(int boss, string attempt) => new RewardReceipt
        {
            AttemptId = attempt, ContractId = CampaignRules.ContractId(boss, 0), RewardId = "phase9:" + attempt,
            Coins = 100, Iron = boss == 1 ? 2 : 0, Fangs = boss == 2 ? 2 : 0, Experience = 100
        };
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
