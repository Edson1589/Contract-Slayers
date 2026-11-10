using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class ConditionChecks
    {
        [MenuItem("Contract Slayers/Validate Phase 12 (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Condition checks are edit-mode only.");
            CheckSelection(); CheckFury(); CheckNoAid(); CheckTerrain(); CheckPrefabs();
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase12Checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try { CheckPayments(directory); }
            finally
            {
                Check(Path.GetDirectoryName(directory).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("ContractSlayersPhase12Checks-", StringComparison.Ordinal), "Unsafe fixture cleanup path.");
                Directory.Delete(directory, true);
            }
            FinalBossChecks.Run();
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Checks must not create peers or start a runner.");
            Debug.Log("Phase 12 edit-mode checks passed: selection/readiness, no-aid falls, fury boundaries, terrain routes/presentation, four isolated payment ledgers and phase 4-11 regressions. Gameplay and multiplayer acceptance remain pending.");
        }

        private static void CheckSelection()
        {
            for (int boss = 1; boss <= 5; boss++) for (int difficulty = 0; difficulty < 3; difficulty++)
            {
                for (int i = 0; i < 4; i++)
                    Check(EncounterConditionRules.Compatible(boss, difficulty, (EncounterCondition)i) ==
                        (boss == 1 ? difficulty == 0 && i == 0 : difficulty == 2 ? (EncounterCondition)i == EncounterConditionRules.Legendary(boss) : i == 0 || difficulty == 1), "Guardian is unique; remaining legacy encounters retain their conditions.");
                Check(EncounterConditionRules.Compatible(boss, difficulty, EncounterCondition.ContinuousStalking) == (boss == 2 && difficulty == 2), "Stalking is exclusive to legendary II.");
                Check(!EncounterConditionRules.Compatible(boss, difficulty, (EncounterCondition)99), "Unknown conditions are rejected.");
                if (difficulty == 2) Check(Contract(boss, difficulty).IsAvailable == (boss != 1), "Only Guardian's legacy encounters are retired in phase 1B.");
            }
            Check(!EncounterConditionRules.Compatible(0, 1, EncounterCondition.NoAid) && !EncounterConditionRules.Compatible(1, -1, EncounterCondition.None), "Invalid contract coordinates are rejected.");
            var preparation = new SoloPreparation(); preparation.Propose(Contract(2, 1));
            Check(preparation.Confirm() && preparation.Ready, "Base Difficult preparation can be confirmed.");
            Check(preparation.SelectCondition(EncounterCondition.NoAid) && !preparation.Ready && !preparation.TryStart(), "Changing a condition revokes departure readiness.");
            Check(preparation.Confirm() && preparation.SelectCondition(EncounterCondition.UnstableTerrain) && !preparation.Ready, "Every change clears readiness.");
            Check(!preparation.SelectCondition(EncounterCondition.ContinuousStalking) && preparation.Condition == EncounterCondition.UnstableTerrain, "Rejected selection preserves the proposal.");
            Check(preparation.Confirm() && preparation.TryStart() && !preparation.SelectCondition(EncounterCondition.None), "Starting freezes the selected condition.");
            preparation.ResetReady(); Check(preparation.Condition == EncounterCondition.UnstableTerrain && !preparation.Ready, "Retry readiness reset preserves selection.");
            preparation.Propose(Contract(2, 0));
            Check(preparation.Condition == EncounterCondition.None && !preparation.Ready && !preparation.SelectCondition(EncounterCondition.NoAid), "New Normal proposal clears the previous condition.");
            Check(EncounterConditionRules.ChargeRecovery(EncounterCondition.ContinuousStalking, BossPattern.Charge, 0, 2, .8f) == .4f &&
                EncounterConditionRules.ChargeRecovery(EncounterCondition.ContinuousStalking, BossPattern.Charge, 1, 2, 1.8f) == 1.8f &&
                EncounterConditionRules.ChargeRecovery(EncounterCondition.None, BossPattern.Charge, 0, 2, .8f) == .8f, "Stalking shortens only the link; pair recovery and unconditioned charges remain intact.");
        }

        private static void CheckFury()
        {
            foreach (int rate in new[] { 30, 60, 120 })
            {
                float delta = 1f / rate; var fury = new EncounterFury(); int start = 137;
                Check(fury.TryStart(start, delta) && !fury.TryStart(start + 1, delta), "Duplicate fury activation is rejected.");
                int end = start + CombatRules.Ticks(25, delta);
                Check(fury.UntilTick == end && !fury.Advance(end - 1, delta, 4) && fury.Stage == FuryStage.Active, "Fury stays active through the final pre-expiry tick.");
                Check(Mathf.Approximately(EncounterConditionRules.IncomingDamageMultiplier(fury.Stage) * 100, 20), "Fury absorbs 80 percent of incoming damage.");
                Check(fury.Advance(end, delta, 4) && fury.Stage == FuryStage.Exhausted && !fury.Advance(end, delta, 4), "Expiry starts exactly one exhaustion window.");
                Check(EncounterConditionRules.IncomingDamageMultiplier(fury.Stage) == 1 && !fury.TryStart(end, delta), "Exhaustion removes reduction without reactivation.");
                fury.Advance(end + CombatRules.Ticks(4, delta) - 1, delta, 4); Check(fury.Stage == FuryStage.Exhausted, "Exhaustion retains the counterattack window.");
                fury.Advance(end + CombatRules.Ticks(4, delta), delta, 4);
                Check(fury.Stage == FuryStage.Finished && !fury.TryStart(end + 1000, delta), "A threshold cannot activate fury again.");
                fury = default; Check(fury.TryStart(start, delta), "Retry clears the fury latch and timers.");
            }
        }

        private static void CheckNoAid()
        {
            for (int players = 1; players <= 4; players++)
            {
                var state = new HunterCooperation(); state.Fall(players, 100, 1f / 60, true);
                Check(state.Life == HunterLifeState.Spectating && state.DownedUntilTick == 0 && !state.TryRescue(101), "No-aid zero health goes directly to spectator without rescue.");
                state = default; state.Fall(players, 100, 1f / 60);
                Check(state.Life == (players == 1 ? HunterLifeState.Spectating : HunterLifeState.Downed), "Unconditioned solo and cooperative life rules remain intact.");
            }
        }

        private static void CheckTerrain()
        {
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            Check(EncounterConditionRules.ValidTerrainPattern(data.TerrainMasks) && !EncounterConditionRules.ValidTerrainPattern(new[] { 15, 1 }) &&
                !EncounterConditionRules.ValidTerrainPattern(new[] { 9, 9 }), "Patterns must cycle all sectors between danger and safety; all-danger is rejected.");
            foreach (int rate in new[] { 30, 60, 120 })
            {
                float dt = 1f / rate; int warning = CombatRules.Ticks(data.TerrainWarning, dt); int duration = CombatRules.Ticks(data.TerrainDuration, dt);
                Check(EncounterConditionRules.TerrainWindow(100 + warning - 1, 100, dt, data.TerrainWarning, data.TerrainDuration) == ActionWindow.Windup &&
                    EncounterConditionRules.TerrainWindow(100 + warning, 100, dt, data.TerrainWarning, data.TerrainDuration) == ActionWindow.Active &&
                    EncounterConditionRules.TerrainWindow(100 + warning + duration, 100, dt, data.TerrainWarning, data.TerrainDuration) == ActionWindow.Recovery, "Damage follows a full warning before the next pattern starts.");
            }
            foreach (int mask in data.TerrainMasks) for (int x = -14; x <= 14; x++) for (int z = -14; z <= 14; z++)
                if (Mathf.Abs(x) < 2 || Mathf.Abs(z) < 2)
                    for (int i = 0; i < 4; i++) if ((mask & (1 << i)) != 0)
                        Check(!BossRules.InsideAsh(new Vector3(x, 0, z), EncounterConditionRules.SectorCenter(i), Quaternion.identity, EncounterConditionRules.SectorSize), "The central cross remains outside every hazard.");
            foreach (string path in new[] { "Assets/00_Scenes/Arenas/TestArena.unity", BeastSetup.ArenaPath, GuardianSetup.ArenaPath, FinalBossSetup.CryptPath, FinalBossSetup.ThronePath })
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    Physics.SyncTransforms(); var physics = scene.GetPhysicsScene();
                    for (int i = 0; i < 4; i++)
                    {
                        var center = EncounterConditionRules.SectorCenter(i); center.y = .1f;
                        var escape = new Vector3(0, .1f, center.z);
                        Check(!physics.CapsuleCast(center + Vector3.up * .4f, center + Vector3.up * 1.4f, .35f,
                            (escape - center).normalized, out _, 8, 5, QueryTriggerInteraction.Ignore), "Each sector has a clear route into the safe central corridor: " + path);
                        Check(physics.Raycast(escape + Vector3.up * 2, Vector3.down, out _, 3, 5, QueryTriggerInteraction.Ignore), "Safe route has a supporting floor: " + path);
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        private static void CheckPrefabs()
        {
            foreach (string path in ConditionSetup.Prefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path); var boss = prefab.GetComponent<BossController>(); var network = prefab.GetComponent<NetworkObject>();
                Check(new SerializedObject(boss).FindProperty("terrainHitbox").objectReferenceValue == prefab.transform.Find("TerrainDamageOrigin").GetComponent<MeleeHitbox>() &&
                    prefab.GetComponentsInChildren<NetworkBehaviour>(true).All(b => network.NetworkedBehaviours.Contains(b)), "Independent terrain hitbox is wired and Fusion-baked.");
                var data = boss.Definition;
                Check(EncounterConditionRules.ValidTerrainPattern(data.TerrainMasks) && data.TerrainWarning >= 4 && data.TerrainDuration > 0 && data.FuryExhaustion > 0,
                    "All families have a valid pattern and an escape warning of at least four seconds.");
                var scene = EditorSceneManager.NewPreviewScene();
                try
                {
                    var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene); var visual = root.GetComponent<ConditionVisuals>();
                    root.transform.SetPositionAndRotation(new Vector3(3, 0, 5), Quaternion.Euler(0, 70, 0));
                    visual.Draw(9, false);
                    Check(root.transform.Find("ConditionSector0").GetComponent<LineRenderer>().positionCount == 8 &&
                        root.transform.Find("ConditionSector1").GetComponent<LineRenderer>().positionCount == 5 &&
                        root.transform.Find("SectorLabel0").GetComponent<TMP_Text>().text.Contains("SALIR"), "Warning uses crossed hazard shapes and a text cue; safe sectors remain distinguishable.");
                    var point = root.transform.Find("ConditionSector0").GetComponent<LineRenderer>().GetPosition(0);
                    visual.Draw(9, true); Check(root.transform.Find("SectorLabel0").GetComponent<TMP_Text>().text.Contains("PELIGRO") &&
                        root.transform.Find("ConditionSector0").GetComponent<LineRenderer>().GetPosition(0) == point, "Active danger retains exactly the warned position despite boss movement.");
                    foreach (var label in root.GetComponentsInChildren<TMP_Text>().Where(t => t.name.StartsWith("SectorLabel")))
                    { label.ForceMeshUpdate(true); Check(!label.isTextOverflowing, "Sector text must fit its floor label."); }
                    visual.Draw(0, false); Check(root.GetComponentsInChildren<LineRenderer>().Where(l => l.name.StartsWith("ConditionSector")).All(l => !l.enabled) &&
                        root.GetComponentsInChildren<TMP_Text>().Where(t => t.name.StartsWith("SectorLabel")).All(t => !t.enabled), "Cleanup hides every condition sector and label.");
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        private static void CheckPayments(string directory)
        {
            for (int player = 0; player < 4; player++)
            {
                string path = Path.Combine(directory, "peer-" + player + ".json"); var progression = new PlayerProgression(new ProfileStore(path));
                int coins = 0, iron = 0, fangs = 0, cores = 0, experience = 0;
                for (int difficulty = 0; difficulty < 2; difficulty++) for (int boss = 1; boss <= 5; boss++)
                {
                    var contract = Contract(boss, difficulty); var condition = difficulty == 0 ? EncounterCondition.None : (EncounterCondition)((boss + player) % 4);
                    int payout = EncounterConditionRules.Coins(contract.ExpectedCoins, difficulty, condition);
                    Check(payout == (difficulty == 0 ? 100 : condition == EncounterCondition.None ? 170 : 212), "Normal, base Difficult and conditioned Difficult have exact rewards.");
                    Check(CampaignRules.Eligible(progression.Profile, contract.Id), "Fixture follows actual prerequisites.");
                    var receipt = new RewardReceipt { AttemptId = "attempt-" + boss + "-" + difficulty, ContractId = contract.Id,
                        RewardId = contract.Id + ":attempt-" + boss + "-" + difficulty, Coins = payout, Iron = contract.ExpectedIron,
                        Fangs = contract.ExpectedFangs, Cores = contract.ExpectedCores, Experience = contract.ExpectedExperience };
                    coins += payout; iron += receipt.Iron; fangs += receipt.Fangs; cores += receipt.Cores; experience += receipt.Experience;
                    Check(progression.TryReward(receipt, out _) && progression.TryReward(receipt, out _), "Repeated completion commits only one payment.");
                    progression = new PlayerProgression(new ProfileStore(path));
                    Check(progression.TryReward(receipt, out _) && progression.Profile.Coins == coins && progression.Profile.Iron == iron && progression.Profile.Fangs == fangs &&
                        progression.Profile.Cores == cores && progression.Profile.Experience == experience && progression.Profile.LegendarySeals.Count == 0,
                        "Personal payment survives reload without multiplying materials, XP, coins or seals.");
                }
                Check(progression.Profile.Rewards.Count == 10, "Every isolated profile stores ten unique attempt receipts.");
            }
            Check(EncounterConditionRules.Coins(250, 2, EncounterCondition.ProlongedFury) == 250, "Legendary never receives the Difficult condition bonus.");
        }

        private static ContractDefinition Contract(int boss, int difficulty) => AssetDatabase.LoadAssetAtPath<ContractDefinition>(boss == 1 && difficulty == 0 ?
            ExpeditionSetup.ContractPath : "Assets/09_Data/Contracts/" + CampaignRules.ContractId(boss, difficulty) + ".asset");
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
