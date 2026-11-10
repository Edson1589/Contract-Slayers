using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class AshGuardianChecks
    {
        [MenuItem("Contract Slayers/Validate v0.2 Phase 1B (Edit Mode)")]
        public static void ValidatePhase1B()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 1B checks require edit mode.");
            var currentScene = SceneManager.GetActiveScene();
            bool dirty = currentScene.isDirty;
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>(ExpeditionSetup.ContractPath);
            Check(data != null && data.IsAshGuardian && data.Boss.MaxHealth == 2400 && data.Boss.MaxPosture == 160,
                "Guardian must reuse its unique humanoid definition with 2400 health / 160 posture.");
            Check(contract.IsAvailable && contract.Id == PlayerProfile.InitialContractId && contract.Boss == data.Boss &&
                contract.ArenaScenePath == ExpeditionSetup.ArenaPath && contract.DisplayName == "Guardián de Ceniza",
                "Preserve the initial stable contract ID, linked boss and patio.");
            var contracts = AssetDatabase.FindAssets("t:ContractDefinition", new[] { "Assets/09_Data/Contracts" })
                .Select(g => AssetDatabase.LoadAssetAtPath<ContractDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            Check(contracts.Count(c => c.BossNumber == 1 && c.IsAvailable) == 1, "Only one Guardian contract can be active.");
            foreach (var old in contracts.Where(c => c.BossNumber == 1 && c.DifficultyIndex > 0))
                Check(!old.IsAvailable, "Historical Guardian difficulties must be unavailable.");
            foreach (EncounterCondition condition in Enum.GetValues(typeof(EncounterCondition)))
                for (int difficulty = 0; difficulty < 3; difficulty++)
                    Check(EncounterConditionRules.Compatible(1, difficulty, condition) ==
                        (difficulty == 0 && condition == EncounterCondition.None), "Guardian must reject legacy conditions and difficulties.");
            Check(EncounterConditionRules.Compatible(2, 2, EncounterCondition.ContinuousStalking) &&
                EncounterConditionRules.Compatible(5, 2, EncounterCondition.ProlongedFury), "Other bosses retain compatibility until their campaign tasks.");
            var preparation = new SoloPreparation();
            preparation.Propose(contract);
            Check(!preparation.TryStart() && !preparation.SelectCondition(EncounterCondition.NoAid) &&
                preparation.Confirm() && preparation.TryStart() && !preparation.TryStart(), "One confirmed proposal starts once, without a condition.");
            CheckAttacks(data);
            CheckResolution(data);
            CheckAssets(data, contract);
            CheckLateralCover();
            CheckArena(contract.ArenaScenePath, data);
            BossRuleChecks.Run(data, AssetDatabase.LoadAssetAtPath<CombatDefinition>(CombatSetup.DataPath));
            Check(SceneManager.GetActiveScene() == currentScene && currentScene.isDirty == dirty &&
                UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None).Length == 0,
                "Checks must preserve the open scene and never start a runner.");
            Debug.Log("v0.2 T013-T017 edit-mode checks passed: unique Guardian, attack timelines at 30/60/120 Hz, defense, phase/posture priority, delayed combo, strip exits, cue deduplication, assets and safe threshold. T018 gameplay/learning and multiplayer NOT RUN.");
        }

        private static void CheckAttacks(BossCombatDefinition data)
        {
            Check(data.TransitionDuration == 1.2f && data.PostureBreakDuration == 3 && data.AshDuration == 2 && data.AshDamage.Damage == 12,
                "Transition, break and active strip durations/damage must match v0.2.");
            Check(data.Combo.Select(a => a.Damage).SequenceEqual(new[] { 18f, 20f, 26f }) &&
                data.Combo.All(a => !a.Parryable && !a.Unblockable && a.BlockCost == 30), "Slashes are distinct blockable impacts.");
            Check(data.Combo[0].Timing.Windup == .60f && data.Thrust.Damage == 24 && data.Thrust.Timing.Windup == .72f &&
                data.Thrust.Timing.Recovery == 1.05f && data.Thrust.Parryable && !data.Thrust.Unblockable &&
                data.Overhead.Damage == 34 && data.Overhead.Timing.Windup == .95f && data.Overhead.Timing.Recovery == 1.65f &&
                data.Overhead.Unblockable && !data.Overhead.Parryable, "Opening attacks must match GDD damage, defense and windows.");
            Check(data.Combo[1].Timing.Recovery == .90f && data.Combo[2].Timing.Recovery == 1.35f &&
                Mathf.Approximately(data.Combo[0].Timing.Active + data.Combo[1].Timing.Windup, .45f) &&
                Mathf.Approximately(data.Combo[1].Timing.Active + data.Combo[2].Timing.Windup, .82f), "Follow-ups are measured from the prior impact, without an extra link recovery.");
            for (int combo = 1; combo <= 8; combo++)
            {
                Check(data.Strikes(BossPattern.Combo, 1, 0, combo) == 2 &&
                    data.Strikes(BossPattern.Combo, 2, 0, combo) == (combo % 2 == 1 ? 2 : 3), "Phase two alternates short and delayed closures per combo.");
                foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
                {
                    int count = data.Strikes(BossPattern.Combo, 2, 0, combo);
                    for (int step = 0; step < count; step++)
                    {
                        var timing = data.Combo[step].Timing;
                        float recovery = data.Recovery(BossPattern.Combo, step, 2, 0, count);
                        int start = CombatRules.Ticks(timing.Windup, delta);
                        Check(CombatRules.Window(timing, start - 1, delta) == ActionWindow.Windup &&
                            CombatRules.Window(timing, start, delta) == ActionWindow.Active, "No damage before the cue ends.");
                        Check(step + 1 < count ? recovery == 0 : recovery >= .9f, "Only the announced closing strike opens a punish window.");
                        if (step == 0) continue;
                        float gap = (CombatRules.Ticks(data.Combo[step - 1].Timing.Active, delta) + start) * delta;
                        float intended = step == 1 ? .45f : .82f;
                        Check(gap >= intended - .0001f && gap <= intended + delta * 2, "Linked impact delay exceeds independent tick rounding.");
                    }
                }
            }
            Check(BossRules.AshPattern(0, 2, data.PreferredDistance) == BossPattern.Combo &&
                BossRules.AshPattern(0, 4, data.PreferredDistance) == BossPattern.Thrust &&
                BossRules.AshPattern(1, 4, data.PreferredDistance) == BossPattern.Overhead, "Range must influence attack selection.");
            Check(BossVisuals.Cue(BossState.Preparation, BossPattern.Combo, 2, 2, 3).Contains("CODO ALTO") &&
                !BossVisuals.Cue(BossState.Recovery, BossPattern.Combo, 1, 2, 3).Contains("CONTRAATACA") &&
                BossVisuals.Cue(BossState.Recovery, BossPattern.Combo, 1, 2, 2).Contains("CONTRAATACA"), "Short and extended closures must have different cues.");
            int tick = -1, stage = 0;
            Check(BossVisuals.AcceptCue(BossState.Preparation, 100, ref tick, ref stage) &&
                !BossVisuals.AcceptCue(BossState.Preparation, 100, ref tick, ref stage) &&
                BossVisuals.AcceptCue(BossState.Attacking, 100, ref tick, ref stage) &&
                !BossVisuals.AcceptCue(BossState.Preparation, 100, ref tick, ref stage) &&
                !BossVisuals.AcceptCue(BossState.Preparation, 90, ref tick, ref stage) &&
                BossVisuals.AcceptCue(BossState.PhaseTransition, 110, ref tick, ref stage), "Repeated/rewound observations must not replay cues.");
        }

        private static void CheckResolution(BossCombatDefinition data)
        {
            Check(BossRules.Outcome(0, false) == AttemptPhase.Victory && BossRules.Outcome(1, false) == AttemptPhase.Defeat &&
                !BossRules.Outcome(1, true).HasValue, "Same-step mutual defeat must award victory.");
            Check(BossRules.ShouldTransition(1200, 2400, 1) && !BossRules.ShouldTransition(0, 2400, 1) &&
                !BossRules.ShouldTransition(1200, 2400, 2), "Death precedes a one-time 50% transition.");
            Check(BossRules.EffectivePosture(150, 35, 160, BossState.Attacking) == 10 &&
                BossRules.EffectivePosture(100, 35, 160, BossState.Staggered) == 0 &&
                BossRules.EffectivePosture(0, 35, 160, BossState.PhaseTransition) == 0 &&
                BossRules.EffectivePosture(0, float.NaN, 160, BossState.Idle) == 0, "Posture credit must exclude overflow, exposure and transition.");
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                var timing = data.Combo[0].Timing;
                int active = CombatRules.Ticks(timing.Windup, delta);
                Check(BossRules.ImpactEndTick(timing, active, 100, delta) == 100 + CombatRules.Ticks(timing.Active, delta) &&
                    BossRules.ImpactEndTick(timing, active + CombatRules.Ticks(timing.Active, delta), 100, delta) == 100,
                    "A threshold crossed during exposure must wait only for the crossing active window to finish.");
            }
        }

        private static void CheckAssets(BossCombatDefinition data, ContractDefinition contract)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.PrefabPath);
            var boss = root.GetComponent<BossController>();
            Check(new SerializedObject(boss).FindProperty("definition").objectReferenceValue == data &&
                contract.EncounterPrefab.gameObject == root, "All consumers must use the same encounter data and prefab.");
            var network = root.GetComponent<NetworkObject>();
            Check(root.GetComponentsInChildren<NetworkBehaviour>(true).All(b => network.NetworkedBehaviours.Contains(b)), "Existing network behaviours must remain baked.");
            var visual = new SerializedObject(root.GetComponent<BossVisuals>());
            foreach (string name in new[] { "weaponFlash", "attackLine", "ashLine", "ashSurface", "cue", "normalCue", "thrustCue", "heavyCue", "impactCue", "breakCue" })
                Check(visual.FindProperty(name).objectReferenceValue != null, "Missing presentation binding: " + name);
            var animator = visual.FindProperty("animator").objectReferenceValue as Animator;
            Check(animator != null && !animator.applyRootMotion && new[] { "Slash1", "Slash2", "Slash3", "Thrust", "Overhead", "Stagger", "Phase", "Death" }
                .All(n => animator.runtimeAnimatorController.animationClips.Any(c => c.name == n)), "Reuse complete animations without a second movement owner.");
            Check(root.GetComponent<CapsuleCollider>() != null && !root.GetComponent<CapsuleCollider>().isTrigger &&
                root.GetComponent<Rigidbody>().isKinematic, "Boss contact retains collision without rigidbody locomotion.");
        }

        private static void CheckArena(string path, BossCombatDefinition data)
        {
            Check(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path), "Patio must remain in the existing scene list.");
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(path);
            bool existing = scene.IsValid() && scene.isLoaded;
            if (!existing) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var context = ExpeditionScene.RequireContext(scene);
                Check(context.BossSpawn != null && context.Threshold.isTrigger && !context.ArenaGate.enabled &&
                    !context.IsAtThreshold(context.HunterSpawn.position) && context.IsAtThreshold(context.Threshold.bounds.center - Vector3.up), "Spawn must be safe, with a separate encounter threshold.");
                var center = context.BossSpawn.position + context.BossSpawn.forward * (data.AshSize.y * .5f + .8f);
                foreach (int sign in new[] { -1, 1 })
                {
                    var side = center + context.BossSpawn.right * (sign * (data.AshSize.x * .5f + .5f));
                    Check(!BossRules.InsideAsh(side, center, context.BossSpawn.rotation, data.AshSize), "Both sides must lie outside the damaging strip.");
                }
            }
            finally
            {
                if (!existing) EditorSceneManager.CloseScene(scene, true);
                SceneManager.SetActiveScene(previous);
            }
        }

        private static void CheckLateralCover()
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.PrefabPath));
                SceneManager.MoveGameObjectToScene(root, scene);
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var wall = new GameObject("BlockedRightExit");
                SceneManager.MoveGameObjectToScene(wall, scene);
                wall.transform.position = new Vector3(2, 1, 3.8f);
                var collider = wall.AddComponent<BoxCollider>(); collider.size = new Vector3(.2f, 2, 12);
                var method = typeof(BossController).GetMethod("HasAshSideExits", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Physics.SyncTransforms();
                Check(!(bool)method.Invoke(root.GetComponent<BossController>(), new object[] { scene.GetPhysicsScene() }), "Reject overhead when terrain closes one lateral exit.");
                collider.enabled = false; Physics.SyncTransforms();
                Check((bool)method.Invoke(root.GetComponent<BossController>(), new object[] { scene.GetPhysicsScene() }), "Open ground permits overhead with both exit lanes.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); SceneManager.SetActiveScene(previous); }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
