using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class FinalBossChecks
    {
        [MenuItem("Contract Slayers/Validate Phase 11 (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Final boss checks must not enter Play Mode.");
            var executioner = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.ExecutionerData);
            var sovereign = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.SovereignData);
            Check(executioner != null && sovereign != null, "Both encounter definitions are required.");
            CheckRules(executioner, sovereign); CheckPrefab(false, executioner); CheckPrefab(true, sovereign);
            CheckArena(FinalBossSetup.CryptPath); CheckArena(FinalBossSetup.ThronePath);
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase11Checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try { CheckRoute(Path.Combine(directory, "hunter.json"), Path.Combine(directory, "peer.json")); }
            finally
            {
                Check(Path.GetDirectoryName(directory).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("ContractSlayersPhase11Checks-", StringComparison.Ordinal), "Unsafe fixture cleanup path.");
                Directory.Delete(directory, true);
            }
            GuardianChecks.Run();
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Checks must not start a runner.");
            Debug.Log("Phase 11 edit-mode checks passed: distinct humanoid/guardian variants, delayed follow-up, three-action royal chains/core, four wired contracts, two ruins scenes, independent fresh-profile I-V unlock/payment/reload route and five Difficult variants; phase 4-10 regressions. Gameplay, builds, multiplayer and latency NOT RUN. No personal save used.");
        }
        private static void CheckRules(BossCombatDefinition e, BossCombatDefinition s)
        {
            var ash = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            var monolith = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(GuardianSetup.DataPath);
            Check(e.Family == ash.Family && e.Variant == BossVariant.Executioner && s.Family == monolith.Family && s.Variant == BossVariant.Sovereign &&
                ash.Variant == BossVariant.Standard && monolith.Variant == BossVariant.Standard, "Reuse both families without changing their earlier identities.");
            Check(e.Thrust.Parryable && !e.Thrust.IsArea && e.Overhead.Unblockable && e.Overhead.Timing.Windup >= ash.Overhead.Timing.Windup + .5f &&
                e.Strikes(BossPattern.Combo, 1, 0) == 1 && ash.Strikes(BossPattern.Combo, 1, 0) == 2, "IV has distinct slash/held descent decisions and a parryable thrust.");
            Check(e.Strikes(BossPattern.Execution, 1, 0) == 1 && e.Strikes(BossPattern.Execution, 2, 0) == 2 &&
                e.Attack(BossPattern.Execution, 0) == e.Overhead && e.Attack(BossPattern.Execution, 1) == e.Sweep && e.Sweep.Arc > 180,
                "Phase-two descent links to a separately warned wide sweep.");
            Check(e.AshWarning >= .9f && e.AshSize.x < 3 && e.AshSize.y < 12 && e.AshDamage.IsArea && e.AshDamage.Unblockable &&
                !BossRules.InsideAsh(new Vector3(4, 0, 4), new Vector3(0, 0, 4), Quaternion.identity, e.AshSize), "Marked strips leave a lateral exit.");
            Check(e.Sequence(0, 1, 0) != e.Sequence(0, 1, 1) && e.Recovery(BossPattern.Execution, 1, 2, 1) < e.Recovery(BossPattern.Execution, 1, 2, 0) &&
                e.Recovery(BossPattern.Execution, 1, 2, 1) >= 1.8f, "IV Difficult changes order/recovery while keeping a final opening.");
            Check(s.Strikes(BossPattern.FrontalPair, 1, 0) == 2 && s.Attack(BossPattern.FrontalPair, 0) == s.Punch &&
                s.Attack(BossPattern.FrontalPair, 1) == s.SecondPunch && s.Strikes(BossPattern.Stomp, 1, 0) == 1 &&
                s.Sweep.Timing.Windup > monolith.Sweep.Timing.Windup && s.Stomp.Timing.Windup > monolith.Stomp.Timing.Windup,
                "V uses a heavy sweep, two distinct frontal strikes and a slower single wave.");
            foreach (var chain in new[] { BossPattern.RoyalWaveChain, BossPattern.RoyalAreaChain })
            {
                Check(s.Strikes(chain, 2, 0) == 3 && s.Strikes(chain, 2, 1) == 3, "Each royal sequence has exactly three actions at both difficulties.");
                for (int step = 0; step < 3; step++)
                {
                    bool wave = chain == BossPattern.RoyalWaveChain ? step != 1 : step == 1;
                    Check(s.ActionPattern(chain, step) == (wave ? BossPattern.Stomp : BossPattern.DoubleSlam) &&
                        s.Attack(chain, step) == (wave ? s.Stomp : s.DoubleSlam), "Royal wave/area order must match the actual attack definition.");
                    Check(!LaterBossRules.CoreOpen(BossState.Preparation, chain, step, 3) &&
                        !LaterBossRules.CoreOpen(BossState.Attacking, chain, step, 3) &&
                        LaterBossRules.CoreOpen(BossState.Recovery, chain, step, 3) == (step == 2), "Only final royal recovery opens the core.");
                }
                for (int difficulty = 0; difficulty < 2; difficulty++)
                    Check(s.Recovery(chain, 2, 2, difficulty) > monolith.Recovery(BossPattern.DoubleSlam, 1, 2, difficulty) &&
                        s.Recovery(chain, 0, 2, difficulty) >= .65f, "Royal core lasts longer; linked actions keep an announced pause.");
            }
            Check(s.Sequence(0, 2, 0) != s.Sequence(0, 2, 1) && s.Sequence(0, 2, 0) != s.Sequence(1, 2, 0), "Royal chain variants are deterministic and Difficult changes their order.");
            var combat = AssetDatabase.LoadAssetAtPath<CombatDefinition>(CombatSetup.DataPath);
            Check(combat.DodgeCost * 3 <= 100 && !s.Stomp.Unblockable && !s.Stomp.Parryable && s.DoubleSlam.Unblockable,
                "Three base dodges are affordable without an ability; waves also remain blockable.");
            foreach (var d in new[] { e, s }) for (int phase = 1; phase <= 2; phase++) for (int difficulty = 0; difficulty < 2; difficulty++) for (int sequence = 0; sequence < 12; sequence++)
            {
                var pattern = d.Sequence(sequence, phase, difficulty); int count = d.Strikes(pattern, phase, difficulty);
                Check(count >= 1 && count <= 3 && (d != s || phase == 1 || LaterBossRules.IsRoyalChain(pattern)), "Every phase-two royal selection is a complete fixed chain.");
                for (int step = 0; step < count; step++)
                {
                    var attack = d.Attack(pattern, step);
                    Check(attack.Damage > 0 && attack.Range > 0 && attack.Timing.Windup > 0 && attack.Timing.Active > 0 && d.Recovery(pattern, step, phase, difficulty) > 0,
                        "Every configured action has valid damage, range and complete timing.");
                }
            }
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                int last = CombatRules.Ticks(s.Stomp.Timing.Windup, delta) + CombatRules.Ticks(s.Stomp.Timing.Active, delta) - 1;
                Check(Mathf.Approximately(GuardianRules.WaveRadius(s, last, delta), s.Stomp.Range), "V reuses the authoritative wave endpoint at every checked tick rate.");
            }
            Check(BossRules.ShouldTransition(50, 100, 1) && !BossRules.ShouldTransition(50, 100, 2) && !BossRules.ShouldTransition(0, 100, 1), "Both variants retain one transition and lethal precedence.");
            Check(BossVisuals.ExecutionerCue(BossState.Preparation, BossPattern.Execution, 0, 2).Contains("DEMORADO") &&
                BossVisuals.ExecutionerCue(BossState.Recovery, BossPattern.Execution, 0, 2).Contains("NO TERMINÓ") &&
                GuardianVisuals.SovereignCue(BossState.Recovery, BossPattern.RoyalWaveChain, 2).Contains("NÚCLEO REAL"), "Critical responses have explicit non-color cues.");
        }
        private static void CheckPrefab(bool royal, BossCombatDefinition data)
        {
            string path = royal ? FinalBossSetup.SovereignPrefab : FinalBossSetup.ExecutionerPrefab;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Check(prefab != null && PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Variant && prefab.GetComponents<BossController>().Length == 1,
                "Each identity must be a real prefab variant with one shared boss controller.");
            var controller = new SerializedObject(prefab.GetComponent<BossController>());
            Check(controller.FindProperty("definition").objectReferenceValue == data && prefab.GetComponent<NetworkTransform>() != null &&
                prefab.GetComponent<Rigidbody>().isKinematic && !prefab.GetComponent<Rigidbody>().useGravity, "Variant definition and authoritative root ownership.");
            var obj = prefab.GetComponent<NetworkObject>();
            Check(prefab.GetComponentsInChildren<NetworkBehaviour>(true).All(b => obj.NetworkedBehaviours.Contains(b)) &&
                Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(path, out var id) && id.IsValid &&
                prefab.GetComponentsInChildren<MeleeHitbox>().Length == 3, "Variant is baked and registered with independent attack, area and terrain hitboxes.");
            Check(prefab.GetComponentsInChildren<MeshFilter>(true).All(f => f.sharedMesh != null) && prefab.GetComponent<SessionAudioVolume>() != null &&
                prefab.GetComponentsInChildren<Animator>().All(a => !a.applyRootMotion), "Persistent placeholder geometry/audio; no root-motion owner.");
            Check(royal ? prefab.GetComponent<GuardianVisuals>() != null && prefab.GetComponent<BossVisuals>() == null :
                prefab.GetComponent<BossVisuals>() != null && prefab.GetComponent<GuardianVisuals>() == null, "Reuse the corresponding family presentation.");
            if (!royal)
            {
                var original = AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.PrefabPath);
                Check(new SerializedObject(prefab.GetComponent<BossVisuals>()).FindProperty("heavyCue").objectReferenceValue !=
                    new SerializedObject(original.GetComponent<BossVisuals>()).FindProperty("heavyCue").objectReferenceValue &&
                    prefab.GetComponent<AudioSource>().pitch != original.GetComponent<AudioSource>().pitch, "Delayed descent has a distinct assigned sound and pitch.");
            }
            CheckTelegraph(prefab, royal, data);
            int boss = royal ? 5 : 4;
            for (int difficulty = 0; difficulty < 2; difficulty++)
            {
                var c = Contract(boss, difficulty);
                Check(c.IsAvailable && c.Boss == data.Boss && c.EncounterPrefab == obj && c.ArenaScenePath == (royal ? FinalBossSetup.ThronePath : FinalBossSetup.CryptPath) &&
                    c.ExpectedIron == (royal ? 0 : difficulty + 2) && c.ExpectedCores == (royal ? difficulty + 2 : 0) && c.ExpectedFangs == 0,
                    "IV/V contracts resolve their own identity, scene and material.");
            }
        }
        private static void CheckTelegraph(GameObject prefab, bool royal, BossCombatDefinition data)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                if (royal)
                {
                    var visual = root.GetComponent<GuardianVisuals>();
                    visual.DrawWarning(BossState.Preparation, BossPattern.FrontalPair, Vector3.zero, Vector3.zero, Quaternion.identity, 0, 1f / 60, 1);
                    var line = root.transform.Find("AttackBoundary").GetComponent<LineRenderer>();
                    Check(Mathf.Approximately(Vector3.ProjectOnPlane(line.GetPosition(17), Vector3.up).magnitude, data.SecondPunch.Range),
                        "Second frontal strike warning must use its own range, not the first strike's.");
                    visual.DrawWarning(BossState.Attacking, BossPattern.RoyalWaveChain, Vector3.zero, Vector3.zero, Quaternion.identity, 150, 1f / 60, 0);
                    Check(root.transform.Find("InnerWaveFront").GetComponent<LineRenderer>().enabled, "Royal chain wave must retain both edges of its visible front.");
                    visual.ApplyPose(BossState.Recovery, BossPattern.Stomp, 2, 1, 1, true, 0);
                    Check(root.transform.Find("GuardianVisualRoot/CoreCoverPivot").localScale.x < .5f, "Final wave recovery must visibly open the royal core.");
                }
                else
                {
                    var visual = root.GetComponent<BossVisuals>(); visual.DrawAttack(data.Sweep, BossPattern.Sweep, Color.yellow);
                    var line = root.transform.Find("AttackWarning").GetComponent<LineRenderer>();
                    Check(line.enabled && line.positionCount == 19 && Mathf.Approximately(line.GetPosition(9).z, data.Sweep.Range),
                        "Execution follow-up uses a wide sector instead of a reversed narrow wedge.");
                    visual.DrawAsh(true, false, Vector3.forward * 5.3f, Quaternion.identity);
                    Check(root.transform.Find("AshWarning").GetComponent<LineRenderer>().enabled && !root.transform.Find("AshSurface").gameObject.activeSelf,
                        "Strip warning must appear before its active surface.");
                }
                Check(root.transform.position == Vector3.zero && root.transform.rotation == Quaternion.identity, "Visual previews never move the network root.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        private static void CheckArena(string path)
        {
            Check(EditorBuildSettings.scenes.Any(s => s.path == path && s.enabled && s.guid.ToString() == AssetDatabase.AssetPathToGUID(path)) &&
                SceneUtility.GetBuildIndexByScenePath(path) >= 0, "Final arena must resolve from the registered stable scene GUID.");
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var context = ExpeditionScene.RequireContext(scene); var roots = scene.GetRootGameObjects();
                var geometry = roots.Single(r => r.name == "ModularRuins");
                Check(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(geometry) == GuardianSetup.RuinsPath &&
                    !context.IsRefuge && !context.IsAtThreshold(context.HunterSpawn.position) && !context.ArenaGate.enabled && context.Threshold.isTrigger &&
                    context.AreHuntersInsideArena(Enumerable.Repeat(context.BossSpawn.position, 4).ToArray()), "Both variants preserve shared geometry and safe party assembly.");
                Check(roots.SelectMany(r => r.GetComponentsInChildren<Camera>()).All(c => !c.enabled) &&
                    roots.SelectMany(r => r.GetComponentsInChildren<Light>()).Any(l => l.type == LightType.Directional) &&
                    !roots.SelectMany(r => r.GetComponentsInChildren<NetworkRunner>()).Any(), "Session owns the active camera and runner.");
                Check(context.transform.Cast<Transform>().Where(t => t.name.StartsWith("Sarcophagus") || t.name.StartsWith("PerimeterMonolith"))
                    .All(t => Mathf.Abs(t.position.x) >= 18 && t.GetComponent<BoxCollider>() != null), "Decoration leaves central dodge routes clear.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        private static void CheckRoute(string path, string peerPath)
        {
            var hunter = new PlayerProgression(new ProfileStore(path)); var peer = new PlayerProgression(new ProfileStore(peerPath));
            for (int boss = 1; boss <= 5; boss++)
            {
                var normal = Contract(boss, 0);
                Check(normal.IsAvailable && CampaignRules.Eligible(hunter.Profile, normal.Id) && !CampaignRules.Eligible(hunter.Profile, Contract(boss, 1).Id),
                    "Fresh sequential route opens Normal before its own Difficult.");
                if (boss < 5) Check(!CampaignRules.Eligible(hunter.Profile, Contract(boss + 1, 0).Id), "Next Normal remains locked until this victory.");
                var reward = Reward(normal, "normal-" + boss);
                Check(hunter.TryReward(reward, out _) && CampaignRules.Eligible(hunter.Profile, Contract(boss, 1).Id), "Normal victory opens its Difficult.");
                var hostMember = Member(hunter.Profile); var peerMember = Member(peer.Profile);
                Check(!PrivateRoomRules.CanDepart(new[] { hostMember, peerMember }, true, boss, 1), "One missing personal victory blocks party Difficult departure.");
                Check(peer.TryReward(reward, out _) && PrivateRoomRules.CanDepart(new[] { hostMember, Member(peer.Profile) }, true, boss, 1),
                    "Independent peer victory satisfies its own prerequisite without requiring a specialist ability.");
                hunter = new PlayerProgression(new ProfileStore(path)); peer = new PlayerProgression(new ProfileStore(peerPath));
                string snapshot = JsonUtility.ToJson(hunter.Profile);
                Check(hunter.TryReward(reward, out _) && JsonUtility.ToJson(hunter.Profile) == snapshot && hunter.Profile.Rewards.Count == boss,
                    "Every Normal payment deduplicates across reload.");
            }
            Check(hunter.Profile.Coins == 500 && hunter.Profile.Iron == 4 && hunter.Profile.Fangs == 2 && hunter.Profile.Cores == 4 && hunter.Profile.Experience == 500 &&
                CampaignRules.VictoryMask(hunter.Profile, 0) == 31 && hunter.Profile.LegendarySeals.Count == 0 && hunter.Profile.UnlockedAbilities.Count == 3,
                "Five Normal victories pay all families and unlock abilities without granting a legendary seal/title.");
            for (int boss = 1; boss <= 5; boss++)
            {
                var c = Contract(boss, 1); Check(c.IsAvailable && CampaignRules.Eligible(hunter.Profile, c.Id), "All five Difficult contracts are available after the Normal route.");
                var receipt = Reward(c, "difficult-" + boss);
                Check(hunter.TryReward(receipt, out _) && hunter.TryReward(receipt, out _), "Each Difficult payout is unique.");
                Check(Contract(boss, 2).IsAvailable, "Phase 13 configures the Legendary encounters without granting their victories.");
            }
            hunter = new PlayerProgression(new ProfileStore(path));
            Check(hunter.Profile.Coins == 1350 && hunter.Profile.Iron == 10 && hunter.Profile.Fangs == 5 && hunter.Profile.Cores == 10 && hunter.Profile.Experience == 1250 &&
                CampaignRules.VictoryMask(hunter.Profile, 1) == 31 && hunter.Profile.Rewards.Count == 10 && peer.Profile.Coins == 500 && peer.Profile.Rewards.Count == 5,
                "All ten configured payouts persist; host progress never overwrites an independent peer.");
        }
        private static RoomMember Member(PlayerProfile p)
        {
            var member = PrivateRoomRules.Loadout(p); member.ProfileReceived = true; member.CanSave = true; member.Ready = true; return member;
        }
        private static ContractDefinition Contract(int boss, int difficulty) => AssetDatabase.LoadAssetAtPath<ContractDefinition>(boss == 1 && difficulty == 0 ?
            ExpeditionSetup.ContractPath : "Assets/09_Data/Contracts/" + CampaignRules.ContractId(boss, difficulty) + ".asset");
        private static RewardReceipt Reward(ContractDefinition c, string attempt) => new RewardReceipt
        { AttemptId = attempt, ContractId = c.Id, RewardId = "phase11:" + attempt, Coins = c.ExpectedCoins, Iron = c.ExpectedIron,
            Fangs = c.ExpectedFangs, Cores = c.ExpectedCores, Experience = c.ExpectedExperience };
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
