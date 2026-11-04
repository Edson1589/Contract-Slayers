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
    public static class GuardianChecks
    {
        [MenuItem("Contract Slayers/Validate Phase 10 (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Guardian checks must not enter Play Mode.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(GuardianSetup.DataPath);
            Check(data != null && data.Family == BossFamily.Guardian && data.Boss != null, "Heavy guardian data is required.");
            CheckRules(data); CheckAreaCover(); CheckAssets(data); CheckArena(GuardianSetup.ArenaPath, false); CheckArena(ExpeditionSetup.ArenaPath, true);
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase10Checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try { CheckProgression(Path.Combine(directory, "hunter.json")); }
            finally
            {
                Check(Path.GetDirectoryName(directory).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("ContractSlayersPhase10Checks-", StringComparison.Ordinal), "Unsafe fixture cleanup path.");
                Directory.Delete(directory, true);
            }
            BeastChecks.Run();
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Checks must not start a runner.");
            Debug.Log("Phase 10 edit-mode checks passed: moving annulus, pulse/defense windows, one phase transition, alternating slam/core, difficulty, baked assets/shared ruins, III rewards/Desafio, earned full-equipment bill and reload; phase 4-9 regressions. Gameplay, latency, multiplayer and builds NOT RUN. No personal profile used.");
        }

        private static void CheckRules(BossCombatDefinition d)
        {
            Check(d.Strikes(BossPattern.Stomp, 1, 0) == 1 && d.Strikes(BossPattern.Stomp, 2, 0) == 2 &&
                d.Strikes(BossPattern.DoubleSlam, 2, 1) == 2, "Phase two has two distinct pulses and paired impacts.");
            Check(Enumerable.Range(0, 12).All(i => d.Sequence(i, 1, 0) != BossPattern.DoubleSlam) &&
                Enumerable.Range(0, 12).Any(i => d.Sequence(i, 2, 0) == BossPattern.DoubleSlam) &&
                d.Sequence(0, 1, 0) != d.Sequence(0, 1, 1), "Slam starts in phase two; difficult changes order.");
            Check(d.Punch.Timing.Windup >= 1.4f && d.Sweep.Arc > 180 && d.Stomp.Timing.Windup >= 1.4f &&
                d.PulseLinkRecovery >= .5f && !d.Stomp.Unblockable && !d.Stomp.Parryable && d.Stomp.IsArea && d.Stomp.BlockCost >= 55,
                "Readable warnings and costly, non-parryable wave blocks.");
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                int start = CombatRules.Ticks(d.Stomp.Timing.Windup, delta), active = CombatRules.Ticks(d.Stomp.Timing.Active, delta);
                float previous = d.WaveStartRadius;
                Check(CombatRules.Window(d.Stomp.Timing, start - 1, delta) == ActionWindow.Windup &&
                    Mathf.Approximately(GuardianRules.WaveRadius(d, start - 1, delta), previous), "Wave cannot hit during warning.");
                int contacts = 0;
                for (int tick = start; tick < start + active; tick++)
                {
                    float current = GuardianRules.WaveRadius(d, tick, delta);
                    Check(current >= previous && current <= d.Stomp.Range, "Front expands monotonically without overshooting.");
                    Check(GuardianRules.InWave(Vector3.forward * current, Vector3.zero, previous, current, d.WaveThickness) &&
                        !GuardianRules.InWave(Vector3.zero, Vector3.zero, previous, current, d.WaveThickness) &&
                        !GuardianRules.InWave(Vector3.forward * (current + 2), Vector3.zero, previous, current, d.WaveThickness) &&
                        !GuardianRules.InWave(Vector3.up * 4 + Vector3.forward * current, Vector3.zero, previous, current, d.WaveThickness), "Only the swept ground front hits.");
                    if (GuardianRules.InWave(Vector3.forward * 8, Vector3.zero, previous, current, d.WaveThickness)) contacts++;
                    previous = current;
                }
                Check(Mathf.Approximately(previous, d.Stomp.Range) && contacts > 0 && contacts * delta < .25f,
                    "A stationary crossing is shorter than the existing dodge window at each checked tick rate.");
                int next = BeastRules.TotalTicks(d.Stomp.Timing, d.Recovery(BossPattern.Stomp, 0, 2, 1), delta);
                Check(next - start - active >= CombatRules.Ticks(.48f, delta) && d.Stomp.Timing.Windup >= 1.4f,
                    "Second pulse retains a safe gap and a new warning on difficult.");
            }
            var attack = d.Stomp;
            var evade = CombatRules.ResolveDefense(attack, true, false, true, false, 100, .2f, 30);
            var block = CombatRules.ResolveDefense(attack, false, true, true, true, 100, .2f, 30);
            var broken = CombatRules.ResolveDefense(attack, false, true, true, true, 10, .2f, 30);
            var shield = CombatRules.ResolveDefense(attack, false, true, true, true, 100, .2f, 30, EquipmentRules.BlockCostMultiplier(3) * .8f);
            Check(evade.Outcome == DamageOutcome.Evaded && evade.Damage == 0 && block.Outcome == DamageOutcome.Blocked &&
                block.StaminaCost == 60 && broken.Outcome == DamageOutcome.GuardBroken && broken.StaminaCost == 10 &&
                Mathf.Approximately(shield.StaminaCost, 40.8f), "Wave uses existing dodge/block/guard-break and multiplicative solo Desafio.");
            Check(BossRules.ShouldTransition(50, 100, 1) && !BossRules.ShouldTransition(50, 100, 2) && !BossRules.ShouldTransition(0, 100, 1), "One transition, lethal precedence.");
            Check(!GuardianRules.CoreOpen(BossState.Preparation, BossPattern.DoubleSlam, 1, 2) &&
                !GuardianRules.CoreOpen(BossState.Attacking, BossPattern.DoubleSlam, 1, 2) &&
                !GuardianRules.CoreOpen(BossState.Recovery, BossPattern.DoubleSlam, 0, 2) &&
                GuardianRules.CoreOpen(BossState.Recovery, BossPattern.DoubleSlam, 1, 2) &&
                !GuardianRules.CoreOpen(BossState.Dead, BossPattern.DoubleSlam, 1, 2), "Core opens only after the entire slam sequence.");
            Check(GuardianRules.AtCore(Vector3.forward * 3, Vector3.zero, Vector3.forward, d.CoreArc, d.CoreReach) &&
                !GuardianRules.AtCore(Vector3.back * 3, Vector3.zero, Vector3.forward, d.CoreArc, d.CoreReach) &&
                !GuardianRules.AtCore(Vector3.forward * 10, Vector3.zero, Vector3.forward, d.CoreArc, d.CoreReach), "Core damage requires close frontal counterattack.");
            var left = GuardianRules.SlamCenter(Vector3.zero, Quaternion.identity, d.SlamOffset, 0);
            var right = GuardianRules.SlamCenter(Vector3.zero, Quaternion.identity, d.SlamOffset, 1);
            Check(left.x < 0 && right.x > 0 && Mathf.Approximately(left.z, right.z) && Vector3.Distance(left, right) > 2 * d.DoubleSlam.Range,
                "Alternating impact zones leave distinct safe sides.");
            Check(d.Recovery(BossPattern.DoubleSlam, 1, 2, 1) >= 2.4f &&
                d.Recovery(BossPattern.DoubleSlam, 1, 2, 1) < d.Recovery(BossPattern.DoubleSlam, 1, 2, 0), "Difficult retains a core punish window.");
        }

        private static void CheckAssets(BossCombatDefinition data)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuardianSetup.PrefabPath); var obj = prefab.GetComponent<NetworkObject>();
            Check(prefab.GetComponents<BossController>().Length == 1 && prefab.GetComponent<GuardianVisuals>() != null &&
                prefab.GetComponent<NetworkTransform>() != null && prefab.GetComponentsInChildren<MeleeHitbox>().Length == 2 &&
                prefab.GetComponent<Rigidbody>().isKinematic && prefab.GetComponent<SessionAudioVolume>() != null,
                "One existing authoritative controller, two deduplicated hitboxes and separate guardian visuals.");
            Check(prefab.GetComponentsInChildren<NetworkBehaviour>(true).All(b => obj.NetworkedBehaviours.Contains(b)) &&
                prefab.GetComponentsInChildren<MeshFilter>().All(f => f.sharedMesh != null && AssetDatabase.Contains(f.sharedMesh)), "Baked network components and persistent meshes.");
            Check(Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(GuardianSetup.PrefabPath, out var prefabId) && prefabId.IsValid,
                "Sentinel prefab must resolve in the installed Fusion prefab table.");
            var visual = new SerializedObject(prefab.GetComponent<GuardianVisuals>());
            foreach (string field in new[] { "boss", "body", "leftArm", "rightArm", "leftLeg", "rightLeg", "coreCover", "core", "warning", "innerFront", "cue", "audioSource", "windupCue", "waveCue", "impactCue", "breakCue" })
                Check(visual.FindProperty(field).objectReferenceValue != null, "Missing guardian visual reference: " + field);
            for (int difficulty = 0; difficulty < 2; difficulty++)
            {
                var c = AssetDatabase.LoadAssetAtPath<ContractDefinition>("Assets/09_Data/Contracts/" + CampaignRules.ContractId(3, difficulty) + ".asset");
                Check(c.IsAvailable && c.Boss == data.Boss && c.EncounterPrefab == obj && c.ArenaScenePath == GuardianSetup.ArenaPath &&
                    c.ExpectedCores == difficulty + 2 && c.ExpectedIron == 0 && c.ExpectedFangs == 0, "III contracts resolve the actual encounter and stone rewards.");
            }
        }
        private static void CheckAreaCover()
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Check(!scene.GetPhysicsScene().Equals(Physics.defaultPhysicsScene), "Physics fixture must remain isolated from open scenes.");
                var origin = new GameObject("AreaOrigin"); SceneManager.MoveGameObjectToScene(origin, scene);
                var hitbox = origin.AddComponent<MeleeHitbox>();
                var actor = new GameObject("InterveningActor"); SceneManager.MoveGameObjectToScene(actor, scene);
                actor.transform.position = new Vector3(0, 1, 3); actor.AddComponent<TrainingDummy>(); actor.AddComponent<BoxCollider>();
                var wall = new GameObject("EnvironmentCover"); SceneManager.MoveGameObjectToScene(wall, scene);
                wall.transform.position = new Vector3(0, 1, 6); var collider = wall.AddComponent<BoxCollider>(); collider.enabled = false;
                Physics.SyncTransforms(); var physics = scene.GetPhysicsScene(); var destination = new Vector3(0, 1, 10);
                Check(!hitbox.AreaHasCover(physics, destination), "An intervening combatant cannot shield another hunter from an area.");
                collider.enabled = true; Physics.SyncTransforms();
                Check(hitbox.AreaHasCover(physics, destination), "Environment geometry still blocks area damage.");
                collider.isTrigger = true; Physics.SyncTransforms();
                Check(!hitbox.AreaHasCover(physics, destination), "Non-solid threshold triggers cannot block a wave.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); SceneManager.SetActiveScene(previous); }
        }
        private static void CheckArena(string path, bool ash)
        {
            Check(EditorBuildSettings.scenes.Any(s => s.path == path && s.enabled && s.guid.ToString() == AssetDatabase.AssetPathToGUID(path)) &&
                SceneUtility.GetBuildIndexByScenePath(path) >= 0, "Scene-list entry and stable GUID must resolve without a build.");
            var previous = SceneManager.GetActiveScene(); var loaded = SceneManager.GetSceneByPath(path); bool existing = loaded.IsValid() && loaded.isLoaded;
            var scene = existing ? loaded : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var context = ExpeditionScene.RequireContext(scene); var roots = scene.GetRootGameObjects(); var geometry = roots.Single(r => r.name == "ModularRuins");
                Check(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(geometry) == GuardianSetup.RuinsPath &&
                    geometry.GetComponentsInChildren<ProBuilderMesh>().Length >= 14, "Both arenas must reuse editable modular ruins.");
                Check(!context.IsRefuge && context.BossSpawn != null && context.Threshold.isTrigger && !context.ArenaGate.enabled &&
                    !context.IsAtThreshold(context.HunterSpawn.position) && !context.AreHuntersInsideArena(new[] { context.HunterSpawn.position }) &&
                    context.AreHuntersInsideArena(Enumerable.Repeat(context.BossSpawn.position, 4).ToArray()), "Safe entrance and one-to-four-player assembly.");
                Check(context.HunterSpawn.position.z < context.ArenaGate.transform.position.z && context.ArenaGate.transform.position.z < context.Threshold.transform.position.z,
                    "Gate preserves safe entry order.");
                if (ash) Check(context.HunterSpawn.position == new Vector3(0, .15f, -13) && context.Threshold.transform.position.z == -9 &&
                    context.BossSpawn.position == new Vector3(0, 0, 4), "Guardian access, threshold and spawn are preserved.");
                Check(roots.SelectMany(r => r.GetComponentsInChildren<Light>()).Any(l => l.type == LightType.Directional) &&
                    roots.SelectMany(r => r.GetComponentsInChildren<Camera>()).All(c => !c.enabled) &&
                    !roots.SelectMany(r => r.GetComponentsInChildren<NetworkRunner>()).Any(), "Lighting present; gameplay camera/runner remain session-owned.");
            }
            finally { if (!existing) EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(previous); }
        }

        private static void CheckProgression(string path)
        {
            var p = new PlayerProgression(new ProfileStore(path));
            Check(!CampaignRules.Eligible(p.Profile, CampaignRules.ContractId(3, 0)), "III starts locked.");
            Check(p.TryReward(Reward(1, 0, "first-I"), out _), "Earn I Normal.");
            Check(!CampaignRules.Eligible(p.Profile, CampaignRules.ContractId(3, 0)), "I alone does not unlock III.");
            Check(p.TryReward(Reward(2, 0, "first-II"), out _) && CampaignRules.Eligible(p.Profile, CampaignRules.ContractId(3, 0)) &&
                !p.Profile.UnlockedAbilities.Contains("desafio"), "II unlocks III without prematurely granting Desafio.");
            var receipt = Reward(3, 0, "first-III");
            Check(p.TryReward(receipt, out _) && p.Profile.Coins == 300 && p.Profile.Cores == 2 && p.Profile.Experience == 300 &&
                p.Profile.UnlockedAbilities.Contains("desafio") && CampaignRules.Eligible(p.Profile, CampaignRules.ContractId(3, 1)), "III pays 100/2 cores/100 XP and unlocks Desafio/Difficult.");
            p = new PlayerProgression(new ProfileStore(path));
            Check(p.TryReward(receipt, out _) && p.Profile.Coins == 300 && p.Profile.Cores == 2 && p.Profile.Rewards.Count == 3, "III payment remains unique after reload.");
            // Earn every recipe resource from synthetic authoritative receipts, without granting a wallet directly.
            Check(p.TryReward(Reward(1, 0, "iron-2"), out _) && p.TryReward(Reward(2, 1, "fangs-3"), out _) &&
                p.TryReward(Reward(2, 0, "fangs-2"), out _) && p.TryReward(Reward(3, 1, "cores-3a"), out _) &&
                p.TryReward(Reward(3, 1, "cores-3b"), out _), "All three materials can come from available encounters.");
            for (int i = 0; i < 9; i++) Check(p.TryReward(Reward(1, 0, "coins-" + i), out _), "Repeatable coin income.");
            int coins = p.Profile.Coins, iron = p.Profile.Iron, fangs = p.Profile.Fangs, cores = p.Profile.Cores;
            Check(coins >= 1900 && iron >= 4 && fangs >= 6 && cores == 8, "Earned fixture covers the whole bill.");
            for (int rank = 1; rank <= 3; rank++) foreach (var slot in new[] { EquipmentSlot.Sword, EquipmentSlot.Shield })
                Check(p.TryUpgrade(slot), "Buy each sequential rank once.");
            Check(coins - p.Profile.Coins == 1900 && iron - p.Profile.Iron == 4 && fangs - p.Profile.Fangs == 6 && cores - p.Profile.Cores == 8,
                "Exact total: 1900 coins, 4 iron, 6 fangs, 8 cores.");
            string before = JsonUtility.ToJson(p.Profile);
            Check(!p.TryUpgrade(EquipmentSlot.Sword) && !p.TryUpgrade(EquipmentSlot.Shield) && JsonUtility.ToJson(p.Profile) == before, "Duplicate/capped purchases do not deduct or add ranks.");
            foreach (var ability in new[] { ActiveAbility.Impulso, ActiveAbility.Aliento, ActiveAbility.Desafio })
            {
                Check(p.TryEquipAbility(ability), "Equip unlocked ability."); p = new PlayerProgression(new ProfileStore(path));
                Check(p.Profile.EquippedAbility == CampaignRules.AbilityId(ability) && p.Profile.SwordRank == 3 && p.Profile.ShieldRank == 3 &&
                    Mathf.Approximately(45 * EquipmentRules.DamageMultiplier(p.Profile.SwordRank), 55.8f) &&
                    Mathf.Approximately(35 * EquipmentRules.BlockCostMultiplier(p.Profile.ShieldRank), 29.75f), "Reload preserves each ability, all ranks and base-derived bonuses.");
            }
            before = JsonUtility.ToJson(p.Profile);
            var peer = new PlayerProgression(new ProfileStore(path + ".peer"));
            Check(peer.TryReward(Reward(1, 0, "peer-I"), out _) && peer.TryReward(Reward(2, 0, "peer-II"), out _) &&
                peer.TryReward(receipt, out _) && peer.TryReward(receipt, out _) && peer.Profile.Coins == 300 && peer.Profile.Cores == 2 &&
                peer.Profile.SwordRank == 0 && JsonUtility.ToJson(p.Profile) == before, "Same completion pays each isolated participant once without copying another loadout.");
            var poor = new PlayerProgression(new ProfileStore(path + ".poor")); before = JsonUtility.ToJson(poor.Profile);
            Check(!poor.TryUpgrade(EquipmentSlot.Sword) && JsonUtility.ToJson(poor.Profile) == before, "Unaffordable purchase leaves all balances intact.");
        }
        private static RewardReceipt Reward(int boss, int difficulty, string attempt)
        {
            var c = AssetDatabase.LoadAssetAtPath<ContractDefinition>(boss == 1 && difficulty == 0 ? ExpeditionSetup.ContractPath :
                "Assets/09_Data/Contracts/" + CampaignRules.ContractId(boss, difficulty) + ".asset");
            return new RewardReceipt { AttemptId = attempt, ContractId = c.Id, RewardId = "phase10:" + attempt,
                Coins = c.ExpectedCoins, Iron = c.ExpectedIron, Fangs = c.ExpectedFangs, Cores = c.ExpectedCores, Experience = c.ExpectedExperience };
        }
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
