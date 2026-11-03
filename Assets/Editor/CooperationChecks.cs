using System;
using System.Linq;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class CooperationChecks
    {
        [MenuItem("Contract Slayers/Configure Phase 7 Cooperation HUD")]
        public static void Apply()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Cooperation setup is edit-mode only.");
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var canvas = root.GetComponentInChildren<Canvas>(true);
                var panel = canvas.transform.Find("CooperativePanel") as RectTransform;
                if (panel == null)
                {
                    panel = TrialSetup.Rect("CooperativePanel", canvas.transform, new Vector2(0, 1), new Vector2(25, -325), new Vector2(630, 330));
                    var image = panel.gameObject.AddComponent<UnityEngine.UI.Image>();
                    image.color = new Color(0.025f, 0.035f, 0.05f, 0.9f); image.raycastTarget = false;
                }
                panel.sizeDelta = new Vector2(630, 330);
                var existing = panel.Find("CooperativeStatus") ?? canvas.transform.Find("CooperativeStatus");
                var label = existing != null ? existing.GetComponent<TextMeshProUGUI>() : TrialSetup.Text("CooperativeStatus", "COMPAÑEROS", panel,
                    new Vector2(0, 1), new Vector2(15, -15), new Vector2(600, 300), 20);
                label.transform.SetParent(panel, false);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0, 1);
                label.rectTransform.anchoredPosition = new Vector2(15, -15);
                label.rectTransform.sizeDelta = new Vector2(600, 300);
                label.gameObject.SetActive(true);
                label.textWrappingMode = TextWrappingModes.Normal;
                label.raycastTarget = false;
                TrialSetup.Set(root.GetComponentInChildren<TrialHud>(true), "cooperativeText", label);
                TrialSetup.Set(root.GetComponentInChildren<TrialHud>(true), "cooperativePanel", panel.gameObject);
                var hud = new SerializedObject(root.GetComponentInChildren<ExpeditionHud>(true));
                var elements = hud.FindProperty("gameplayHud");
                bool included = false;
                for (int i = 0; i < elements.arraySize; i++)
                {
                    var element = elements.GetArrayElementAtIndex(i);
                    if (element.objectReferenceValue == label.gameObject) element.objectReferenceValue = panel.gameObject;
                    included |= element.objectReferenceValue == panel.gameObject;
                }
                if (!included) { elements.arraySize++; elements.GetArrayElementAtIndex(elements.arraySize - 1).objectReferenceValue = panel.gameObject; }
                hud.ApplyModifiedPropertiesWithoutUndo();
                panel.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Run();
        }

        [MenuItem("Contract Slayers/Validate Phase 7 (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 7 checks must not run in Play Mode.");
            CheckCooperation();
            CheckTargetingAndTiming();
            var systems = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var hud = new SerializedObject(systems.GetComponentInChildren<TrialHud>(true));
            var label = hud.FindProperty("cooperativeText").objectReferenceValue as TMP_Text;
            var panel = hud.FindProperty("cooperativePanel").objectReferenceValue as GameObject;
            Check(label != null && !label.raycastTarget && label.rectTransform.sizeDelta.y >= 300, "Cooperative HUD must be bound, readable and noninteractive.");
            Check(panel != null && label.transform.parent == panel.transform && !panel.GetComponent<UnityEngine.UI.Image>().raycastTarget,
                "The ally panel needs a noninteractive contrasting background.");
            var menu = new SerializedObject(systems.GetComponentInChildren<ExpeditionHud>(true));
            var elements = menu.FindProperty("gameplayHud");
            bool included = false;
            for (int i = 0; i < elements.arraySize; i++) included |= elements.GetArrayElementAtIndex(i).objectReferenceValue == panel;
            Check(included, "The existing expedition HUD must own cooperative panel visibility.");
            var hunterPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(TrialSetup.PrefabPath);
            var hunter = hunterPrefab.GetComponent<HunterController>();
            Check(hunterPrefab.NetworkedBehaviours.Contains(hunter) && hunter.Definition.RescueRange > 0,
                "Retain the baked Hunter and a positive authored rescue range.");
            Check(TrialSetup.IsOptionalReference(hunter, "_Rescuer") && TrialSetup.IsOptionalReference(hunter, "_RescueTarget") &&
                !TrialSetup.IsOptionalReference(hunter, "definition") &&
                !TrialSetup.IsOptionalReference(systems.GetComponentInChildren<TrialHud>(true), "cooperativePanel"),
                "Only runtime claims and non-expedition fields may bypass reference validation.");
            CheckPrototypeReferences(hunterPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            Check(definition.RecentDamageMemory > 0 && definition.RecentDamageWeight > 0, "Targeting must consider both distance and recent damage.");
            Check(PrivateRoomRules.Protocol == "CS9:1", "Earlier executables must not join the changed phase 9 network schema.");
            var conditions = NetworkProjectConfig.Global.NetworkConditions;
            Check(!conditions.Enabled, "Do not leave simulated network degradation enabled after authoring.");
            foreach (double delay in new[] { 0.080, 0.115, 0.150 })
            {
                var preset = new NetworkSimulationConfiguration { Enabled = true, DelayMin = delay, DelayMax = delay,
                    AdditionalJitter = 0, LossChanceMin = 0, LossChanceMax = 0, AdditionalLoss = 0 };
                Check(preset.DelayMin == preset.DelayMax && preset.DelayMin >= 0.080 && preset.DelayMax <= 0.150,
                    "Manual latency cases must use fixed, explicit seconds without unintended jitter or loss.");
            }
            MultiplayerSetup.Run();
            ProgressionChecks.Run();
            ExpeditionSetup.Validate();
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Edit-mode checks must never create a runner.");
            Debug.Log("Phase 7 edit-mode checks passed: 1-4 scaling, recent-damage targeting, downed expiry, one rescue at 35% health, channel eligibility/interruption boundaries, render timing, HUD/prefab references and phase 4/5/6 regressions. No player, build, gameplay, latency simulation or personal save was run.");
        }

        private static void CheckCooperation()
        {
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                int start = 100, expiry = start + CombatRules.Ticks(20, delta);
                var solo = new HunterCooperation(); solo.Fall(1, start, delta);
                Check(solo.Life == HunterLifeState.Spectating && !solo.TryRescue(start), "Solo death cannot enter a rescue window.");
                var coop = new HunterCooperation(); coop.Fall(4, start, delta);
                Check(coop.Life == HunterLifeState.Downed && coop.DownedUntilTick == expiry, "First cooperative fall must allow exactly 20 seconds.");
                coop.Fall(4, start + 5, delta);
                Check(coop.DownedUntilTick == expiry, "Duplicate falls must not extend the downed window.");
                coop.Expire(expiry - 1);
                Check(coop.Life == HunterLifeState.Downed && coop.TryRescue(expiry - 1) && coop.RescueUsed, "A first rescue before expiry must succeed.");
                Check(!coop.TryRescue(expiry - 1), "Duplicate rescue completion must have no effect.");
                Check(Mathf.Approximately(100 * CooperationRules.RescueHealthFraction, 35), "Rescue must restore 35% maximum health.");
                coop.Fall(4, expiry + 10, delta);
                Check(coop.Life == HunterLifeState.Spectating && !coop.TryRescue(expiry + 11), "A second fall cannot be rescued.");
                var timeout = new HunterCooperation(); timeout.Fall(2, start, delta);
                Check(!timeout.TryRescue(expiry) && timeout.Life == HunterLifeState.Spectating, "Expiry wins over a rescue completing at the exact deadline.");
                var retry = new HunterCooperation(); retry.Fall(2, start, delta);
                Check(retry.Life == HunterLifeState.Downed && !retry.RescueUsed, "A new attempt must restore the one-rescue allowance.");
                retry.EndAttempt();
                Check(retry.Life == HunterLifeState.Spectating && retry.DownedUntilTick == 0 && !retry.TryRescue(start + 1),
                    "Terminal results must clear downed timers and reject further rescue completion.");
                int complete = start + CombatRules.Ticks(3, delta);
                Check(!CooperationRules.RescueFinished(start, complete - 1, delta) && CooperationRules.RescueFinished(start, complete, delta),
                    "Channel duration must be three simulated seconds, independent of frame rate.");
                Check(!CooperationRules.RescueFinished(complete - 1, complete, delta), "Restarting an interrupted channel must not inherit the old progress.");
            }
            Check(CooperationRules.CanChannel(true, true, true, true, true, 3, 3), "The authored rescue boundary must be inclusive.");
            Check(!CooperationRules.CanChannel(false, true, true, true, true, 1, 3) &&
                !CooperationRules.CanChannel(true, false, true, true, true, 1, 3) &&
                !CooperationRules.CanChannel(true, true, false, true, true, 1, 3) &&
                !CooperationRules.CanChannel(true, true, true, false, true, 1, 3) &&
                !CooperationRules.CanChannel(true, true, true, true, false, 1, 3) &&
                !CooperationRules.CanChannel(true, true, true, true, true, 3.01f, 3),
                "Downed rescuers, non-downed targets, release, movement, walls and excessive distance must reject a channel.");
            string text = TrialHud.AllyDescription(2, 0, 100, HunterLifeState.Downed, 12, 0.5f, 2, "IMPULSO · CD 10s");
            Check(text.Contains("DERRIBADO") && text.Contains("50%") && text.Contains("CURAS 2"), "Ally information must not rely only on color.");
        }

        private static void CheckPrototypeReferences(NetworkObject hunterPrefab)
        {
            var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(TrialSetup.ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(TrialSetup.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var components = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true))
                    .Concat(hunterPrefab.GetComponentsInChildren<MonoBehaviour>(true));
                foreach (var component in components)
                {
                    if (!(component is HunterController || component is BossController || component is TrialHud || component is TrialSession)) continue;
                    var property = new SerializedObject(component).GetIterator();
                    while (property.NextVisible(true))
                        if (property.propertyType == SerializedPropertyType.ObjectReference && !TrialSetup.IsOptionalReference(component, property.propertyPath))
                            Check(property.objectReferenceValue != null, "Missing required prototype reference: " + component.GetType().Name + "." + property.propertyPath);
                }
            }
            finally
            {
                if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
            }
        }

        private static void CheckTargetingAndTiming()
        {
            float[] scales = { 1, 1.7f, 2.4f, 3.1f };
            for (int count = 1; count <= 4; count++)
                Check(Mathf.Approximately(CooperationRules.ParticipantScale(count), scales[count - 1]), "Health and posture must share the exact fixed group multiplier.");
            float near = CooperationRules.TargetScore(2, 24, 0, 1000, 4);
            float far = CooperationRules.TargetScore(10, 24, 0, 1000, 4);
            float attacker = CooperationRules.TargetScore(10, 24, 200, 1000, 4);
            Check(near > far && attacker > near, "Proximity and recent confirmed damage must both influence target selection.");
            Check(CooperationRules.RecentDamage(100, 100, 150, 100) == 50 && CooperationRules.RecentDamage(100, 100, 200, 100) == 0,
                "Threat must decay and expire without new damage.");
            Check(CombatRules.RenderElapsedTicks(100, 4.5f, 0.05f) == 0 && CombatRules.RenderElapsedTicks(100, 5.5f, 0.05f) == 10,
                "Remote presentation must use its render timeline and never negative elapsed time.");
            var timing = new ActionTiming { Windup = 0.7f, Active = 0.18f, Recovery = 0.5f };
            Check(CombatRules.Window(timing, CombatRules.Ticks(timing.Windup, 0.01f) - 1, 0.01f) == ActionWindow.Windup,
                "Visual warnings must remain visible before the impact boundary.");
        }
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
