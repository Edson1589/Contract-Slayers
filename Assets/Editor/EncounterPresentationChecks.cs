using System;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class EncounterPresentationChecks
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;

        [MenuItem("Contract Slayers/Validate encounter presentation (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Encounter checks require Edit Mode.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var session = prefab.GetComponentInChildren<TrialSession>(true);
            var settings = session.PresentationSettings;
            Require(settings != null && settings.Bosses.Length == 5 && settings.Bosses.All(boss => boss.Emblem != null &&
                !string.IsNullOrEmpty(boss.Boss) && !string.IsNullOrEmpty(boss.Subtitle)) &&
                settings.Bosses.Select(boss => boss.Particles).Distinct().Count() == 5, "Missing boss introduction content.");
            CheckClock();
            var contracts = new SerializedObject(session).FindProperty("contracts");
            var available = Enumerable.Range(0, contracts.arraySize)
                .Select(i => contracts.GetArrayElementAtIndex(i).objectReferenceValue as ContractDefinition)
                .Where(contract => contract != null && contract.IsAvailable).ToArray();
            Require(available.Select(contract => contract.BossNumber).OrderBy(number => number).SequenceEqual(new[] { 1, 2, 3, 4, 5 }),
                "Each boss needs one playable contract.");
            foreach (var contract in available) CheckArena(contract);
            CheckHud(prefab, settings);
            CheckHunterFall();
            Debug.Log("Encounter presentation: PASS — tick timing, movement-only entry, five arena gates and death clips, HUD bounds and URP saturation. Edit Mode only.");
        }

        private static void CheckClock()
        {
            var stage = typeof(EncounterPresentationSettings).GetMethod("Stage", Static);
            EncounterStage Stage(AttemptPhase result, bool running) => (EncounterStage)stage.Invoke(null, new object[] { result, running });
            Require(Stage(AttemptPhase.Preparation, false) == EncounterStage.Waiting &&
                Stage(AttemptPhase.Preparation, true) == EncounterStage.Introduction && Stage(AttemptPhase.Combat, false) == EncounterStage.Combat &&
                Stage(AttemptPhase.Victory, true) == EncounterStage.Victory && Stage(AttemptPhase.Defeat, true) == EncounterStage.Defeat &&
                Stage(AttemptPhase.Victory, false) == EncounterStage.Results && Stage(AttemptPhase.Defeat, false) == EncounterStage.Results &&
                Stage(AttemptPhase.Abandoned, false) == EncounterStage.Results, "Incorrect encounter stage.");
            Require(BossRules.Outcome(0, false) == AttemptPhase.Victory, "A simultaneous wipe and boss kill must yield victory.");
            var progress = typeof(EncounterPresentationSettings).GetMethod("Progress", Static);
            foreach (int rate in new[] { 30, 60, 120 })
            {
                const int start = 255;
                int end = start + 4 * rate;
                float At(float tick) => (float)progress.Invoke(null, new object[] { start, end, tick });
                Require(At(start - rate) == 0 && Mathf.Approximately(At(start + rate * 1.5f), .375f) && At(end + rate) == 1,
                    "Presentation must sample the shared elapsed time, including late snapshots.");
            }
            var input = new HunterNetworkInput { Move = Vector2.up, Sequence = 42, CameraYaw = 30 };
            foreach (HunterButton button in Enum.GetValues(typeof(HunterButton))) { input.Presses.Set(button, true); input.Buttons.Set(button, true); }
            var movement = (HunterNetworkInput)typeof(HunterNetworkInput).GetMethod("MovementOnly", Instance).Invoke(input, null);
            Require(movement.Move == input.Move && movement.CameraYaw == input.CameraYaw && movement.Sequence == input.Sequence, "Entry must retain movement and camera intent.");
            foreach (HunterButton button in Enum.GetValues(typeof(HunterButton)))
                Require(!movement.Presses.IsSet(button) && movement.Buttons.IsSet(button) == (button is HunterButton.Sprint or HunterButton.ActionsSuppressed),
                    "Entry leaked a combat command: " + button);
        }

        private static void CheckArena(ContractDefinition contract)
        {
            Require(SceneUtility.GetBuildIndexByScenePath(contract.ArenaScenePath) >= 0, "Arena is missing from the build: " + contract.ArenaScenePath);
            var scene = EditorSceneManager.OpenPreviewScene(contract.ArenaScenePath);
            try
            {
                var arena = ExpeditionScene.RequireContext(scene);
                Require(!arena.IsRefuge && arena.BossSpawn != null && arena.Threshold.isTrigger && !arena.ArenaGate.enabled && !arena.ArenaGate.isTrigger &&
                    !arena.AreHuntersInsideArena(new[] { arena.HunterSpawn.position }) &&
                    arena.AreHuntersInsideArena(Enumerable.Repeat(arena.Threshold.bounds.center, 4).ToArray()), "Invalid gate in " + scene.path);
                var animators = contract.EncounterPrefab.GetComponentsInChildren<Animator>(true);
                Require(animators.Any(animator => animator.runtimeAnimatorController is AnimatorController controller &&
                    controller.layers.Any(layer => layer.stateMachine.states.Any(state => state.state.name == "Death" && state.state.motion != null))),
                    "Missing boss death animation for " + contract.Boss.DisplayName);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void CheckHud(GameObject prefab, EncounterPresentationSettings settings)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var camera = root.GetComponentInChildren<UniversalAdditionalCameraData>(true);
                Require(camera != null && camera.renderPostProcessing && (camera.volumeLayerMask.value & 1) != 0, "The defeat volume needs the active camera's post-processing layer.");
                var canvas = root.GetComponentInChildren<Canvas>(true);
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
                var rect = (RectTransform)canvas.transform;
                var view = canvas.GetComponent<UiUpgradeView>();
                var draw = typeof(UiUpgradeView).GetMethod("DrawEncounterCard", Instance);
                foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(2520, 1080), new Vector2(1920, 1440) })
                {
                    rect.sizeDelta = size;
                    foreach (int boss in Enumerable.Range(1, 5)) CheckCard(EncounterStage.Introduction, boss);
                    CheckCard(EncounterStage.Combat, 1);
                    CheckCard(EncounterStage.Victory, 5);
                    CheckCard(EncounterStage.Defeat, 5);
                }
                var volume = view.transform.Find("Encounter Desaturation").GetComponent<Volume>();
                Require(volume.weight > 0 && volume.sharedProfile.TryGet<ColorAdjustments>(out var color) &&
                    color.saturation.overrideState && color.saturation.value < 0, "Defeat must apply actual URP desaturation.");
                typeof(UiUpgradeView).GetMethod("HideEncounterCard", Instance).Invoke(view, null);
                Require(volume.weight == 0, "Encounter volume leaked into the results screen.");

                void CheckCard(EncounterStage stage, int boss)
                {
                    draw.Invoke(view, new object[] { settings, stage, boss, 1.6f, .58f });
                    Canvas.ForceUpdateCanvases();
                    var overlay = canvas.transform.Find("EncounterPresentation");
                    Require(!overlay.GetComponent<CanvasGroup>().blocksRaycasts, "Encounter UI must allow underlying input.");
                    foreach (var label in overlay.GetComponentsInChildren<TMP_Text>())
                    {
                        label.ForceMeshUpdate();
                        Require(!label.isTextOverflowing, "Encounter text overflows: " + label.text);
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void CheckHunterFall()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefabs/Player/Hunter.prefab");
                var hunter = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var visual = hunter.GetComponent<HunterCombatVisuals>();
                var clip = (AnimationClip)new SerializedObject(visual).FindProperty("fallAnimation").objectReferenceValue;
                Require(clip != null && clip.length > .8f && AnimationUtility.GetCurveBindings(clip).All(binding => !string.IsNullOrEmpty(binding.path)),
                    "The fall must animate the rig while leaving the controller root in place.");
                var rig = hunter.GetComponentInChildren<Animator>();
                var head = rig.GetBoneTransform(HumanBodyBones.Head);
                float standing = head.position.y;
                clip.SampleAnimation(rig.gameObject, clip.length);
                Require(head.position.y < standing - .6f, "The fall was not sampled on the Hunter rig.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
