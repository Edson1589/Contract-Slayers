using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using Fusion.Addons.SimpleKCC;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class TrialSetup
    {
        public const string PrefabPath = "Assets/02_Prefabs/Player/Hunter.prefab";
        private const string ModelPath = "Assets/05_Art/Characters/Hunter.fbx";
        private const string InputPath = "Assets/10_Input/HunterControls.inputactions";
        private const string WalkClipPath = "Assets/04_Animations/Player/Hunter_Walk.fbx";
        private const string RunClipPath = "Assets/04_Animations/Player/Hunter_Run.fbx";
        private static TMP_FontAsset font;

        private static AnimationClip LoadClip(string path, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(c => c.name == name);

        internal static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        internal static TextMeshProUGUI Text(string name, string text, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, float fontSize = 22)
        {
            font ??= AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var label = Rect(name, parent, anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.color = new Color(0.94f, 0.94f, 0.88f);
            label.raycastTarget = false;
            return label;
        }

        public static void Set(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            var field = serialized.FindProperty(property);
            Require(field != null, $"Missing serialized field {target.name}.{property}");
            field.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Contract Slayers/Validate Hunter and Campaign Scenes (Edit Mode)")]
        public static void Validate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Validation is edit-mode only.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Require(prefab != null && prefab.GetComponent<NetworkObject>() != null && prefab.GetComponent<SimpleKCC>() != null, "Hunter prefab is incomplete.");
            Require(prefab.GetComponent<NetworkObject>().NetworkedBehaviours.Contains(prefab.GetComponent<HunterController>()), "Hunter behaviour was not baked.");
            Require(AssetDatabase.GetLabels(prefab).Contains("FusionPrefab"), "Hunter lacks Fusion prefab registration.");
            Require(Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(PrefabPath, out _), "Hunter is missing from the Fusion prefab table.");
            Require(prefab.GetComponent<Rigidbody>().isKinematic && !prefab.GetComponent<Rigidbody>().useGravity, "KCC must own movement and gravity.");
            ValidateHunterVisual();
            foreach (var component in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                ValidateReferences(component);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            foreach (var action in new[] { "Move", "Look", "LockTarget", "LightAttack", "HeavyAttack", "Dodge", "Sprint", "Block", "Heal", "Ability", "Interact" })
                Require(actions.FindAction("Gameplay/" + action, true).bindings.Count > 0, $"Missing input binding: {action}");
            Require(actions.FindAction("UI/Menu", true).bindings.Any(b => b.path == "<Keyboard>/escape"), "Missing separate menu action.");
            Require(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Validation must not start a runner.");
            CheckResourceRules();
            ValidateCampaignScenes();
            Debug.Log("Hunter edit-mode checks passed: references, prefab, animation, input and resource rules.");
        }

        public static void ValidateHunterVisual()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Validation is edit-mode only.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var animator = prefab.GetComponentInChildren<Animator>();
            Require(animator != null && animator.avatar != null && animator.avatar.isValid && animator.isHuman &&
                !animator.applyRootMotion, "Hunter needs a valid Humanoid avatar with root motion disabled.");
            Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(animator.gameObject) == ModelPath,
                "Hunter prefab must use the current Hunter model.");
            var controller = (AnimatorController)animator.runtimeAnimatorController;
            Require(controller.animationClips.Select(c => c.name).Distinct().OrderBy(n => n).SequenceEqual(
                new[] { "Hunter_Idle", "Hunter_Run", "Hunter_Walk" }), "Expected the three Mixamo locomotion clips.");
            var states = controller.layers[0].stateMachine.states.Select(s => s.state).ToArray();
            foreach (var entry in new[] { ("Idle", ModelPath), ("Walk", WalkClipPath), ("Run", RunClipPath) })
            {
                var state = states.Single(s => s.name == entry.Item1);
                Require(state.motion == LoadClip(entry.Item2, "Hunter_" + entry.Item1), "Wrong motion in " + state.name);
                Require(entry.Item1 == "Idle" || (state.speedParameterActive && state.speedParameter == "PlaybackSpeed"),
                    "Movement playback must follow actual KCC speed.");
                var clip = (AnimationClip)state.motion;
                Require(clip.isLooping && clip.isHumanMotion, clip.name + " must be a looping Humanoid clip.");
                var importer = (ModelImporter)AssetImporter.GetAtPath(entry.Item2);
                Require(entry.Item1 == "Idle" || (importer.avatarSetup == ModelImporterAvatarSetup.CopyFromOther &&
                    importer.sourceAvatar == animator.avatar), "Movement clips must share Hunter's avatar and ground reference.");
                var settings = importer.clipAnimations.Single(c => c.name == clip.name);
                Require(settings.lockRootRotation && settings.lockRootHeightY && settings.lockRootPositionXZ,
                    clip.name + " must stay in place over the KCC root.");
            }
            var run = states.Single(s => s.name == "Run");
            Require(states.Where(s => s != run).All(s => s.transitions.Any(t => t.destinationState == run &&
                !t.hasExitTime && t.conditions.Any(c => c.parameter == "Sprinting" && c.mode == AnimatorConditionMode.If))),
                "Idle and Walk must enter Run only while sprinting.");
            Require(run.transitions.Any(t => t.destinationState.name == "Idle") &&
                run.transitions.Any(t => t.destinationState.name == "Walk" &&
                t.conditions.Any(c => c.parameter == "Sprinting" && c.mode == AnimatorConditionMode.IfNot)), "Run exits are missing.");
            CheckAnimationPlayback(animator);
        }

        private static void CheckAnimationPlayback(Animator original)
        {
            float prefabRootHeight = original.transform.root.position.y;
            var scene = EditorSceneManager.NewPreviewScene();
            var visual = UnityEngine.Object.Instantiate(original.gameObject);
            SceneManager.MoveGameObjectToScene(visual, scene);
            var animator = visual.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            var graph = PlayableGraph.Create("Hunter Animation Check");
            var mesh = new Mesh();
            try
            {
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playback = AnimatorControllerPlayable.Create(graph, original.runtimeAnimatorController);
                AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(playback);
                graph.Play();
                var rootPosition = visual.transform.position;
                var renderer = visual.GetComponentInChildren<SkinnedMeshRenderer>();
                foreach (var state in new[] { "Idle", "Walk", "Run" })
                {
                    playback.SetFloat("Speed", state == "Idle" ? 0 : 3);
                    playback.SetFloat("PlaybackSpeed", 1);
                    playback.SetBool("Sprinting", state == "Run");
                    playback.Play("Base Layer." + state, 0, 0);
                    graph.Evaluate(0);
                    var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    var footPosition = foot.position;
                    var hipsPosition = hips.position;
                    graph.Evaluate(0.25f);
                    Require(playback.GetCurrentAnimatorClipInfo(0).Any(c => c.clip.name == "Hunter_" + state && c.weight > 0.99f),
                        "Unexpected clip during " + state);
                    Require(state == "Idle" || (foot.position - footPosition).sqrMagnitude > 0.000001f,
                        state + " must animate Hunter's foot.");
                    var offset = hips.position - hipsPosition;
                    Require(new Vector2(offset.x, offset.z).magnitude < 0.25f, state + " drifts away from the collider.");
                    Require((visual.transform.position - rootPosition).sqrMagnitude < 0.000001f, "Animation must not displace the root.");
                    float lowestSole = float.PositiveInfinity;
                    float highestSole = float.NegativeInfinity;
                    for (int sample = 0; sample < 30; sample++)
                    {
                        playback.Play("Base Layer." + state, 0, sample / 30f);
                        graph.Evaluate(0);
                        renderer.BakeMesh(mesh);
                        float sole = mesh.vertices.Min(v => renderer.transform.TransformPoint(v).y) - prefabRootHeight;
                        lowestSole = Mathf.Min(lowestSole, sole);
                        highestSole = Mathf.Max(highestSole, sole);
                    }
                    Require(Mathf.Abs(lowestSole) < 0.02f, state + " must contact the ground within 2 cm.");
                    Require(state != "Idle" || highestSole < 0.02f, "Idle must not hover above the ground.");
                }
            }
            finally
            {
                graph.Destroy();
                UnityEngine.Object.DestroyImmediate(mesh);
                UnityEngine.Object.DestroyImmediate(visual);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [MenuItem("Contract Slayers/Validate Campaign Scene Routing (Edit Mode)")]
        public static void ValidateCampaignScenes()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !NetworkRunner.Instances.Any(), "Campaign routing checks require Edit Mode without peers.");
            var settings = EditorBuildSettings.scenes;
            var savedSettings = File.ReadAllText("ProjectSettings/EditorBuildSettings.asset");
            foreach (var scene in settings)
            {
                Require(scene.guid.ToString() == AssetDatabase.AssetPathToGUID(scene.path), $"Stale build scene GUID: {scene.path}");
                Require(savedSettings.Contains(scene.guid.ToString()), $"Build scene GUID is not saved on disk: {scene.path}");
            }
            var systems = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            Require(systems != null, "The persistent expedition prefab is missing.");
            var session = systems.GetComponentInChildren<TrialSession>(true);
            Require(session != null && session.IsExpedition && session.Contracts.Length == 5 &&
                session.Contracts.All(contract => contract != null && contract.IsAvailable), "The expedition must have five active contracts.");
            var arenas = session.Contracts.Select(contract => contract.ArenaScenePath).Distinct().ToArray();
            Require(arenas.Length == 5, "Active contracts must route to five different arenas.");

            var routes = new[] { TrialSession.MenuScenePath, TrialSession.RefugeScenePath }.Concat(arenas).ToArray();
            var paths = settings.Where(entry => entry.enabled).Select(entry => entry.path).ToArray();
            Require(paths.FirstOrDefault() == TrialSession.MenuScenePath, "MainMenu must be the first enabled scene.");
            Require(routes.All(path => paths.Count(entry => entry == path) == 1), "Each campaign route must be enabled exactly once.");

            var previousScene = SceneManager.GetActiveScene();
            var testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(testScene);
                var manager = new GameObject("SceneResolutionCheck").AddComponent<TrialSceneManager>();
                var discovery = manager.LoadAddressableScenePathsAsync();
                Require(discovery.IsCompleted && !discovery.IsFaulted && !discovery.IsCanceled,
                    "Trial scene discovery must finish without an Addressables catalogue.");
                foreach (string path in routes)
                {
                    int index = SceneUtility.GetBuildIndexByScenePath(path);
                    Require(index >= 0 && manager.GetSceneRef(path).Equals(SceneRef.FromIndex(index)),
                        "Fusion must resolve the configured build scene: " + path);
                }
                Require(!manager.GetSceneRef("__MissingCampaignScene__").IsValid, "Unknown scenes must remain invalid.");
            }
            finally
            {
                SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(testScene, true);
            }
            Debug.Log("Campaign scene routing passed: menu, refuge and five contract arenas resolve by build index in Fusion.");
        }

        private static void ValidateReferences(MonoBehaviour component)
        {
            Require(component != null, "Missing script.");
            if (component.GetType().Namespace != "ContractSlayers") return;
            var serialized = new SerializedObject(component);
            var field = serialized.GetIterator();
            while (field.NextVisible(true))
            {
                if (IsOptionalReference(component, field.propertyPath)) continue;
                if (field.propertyType == SerializedPropertyType.ObjectReference)
                    Require(field.objectReferenceValue != null, $"Missing reference: {component.GetType().Name}.{field.propertyPath}");
            }
        }

        internal static bool IsOptionalReference(MonoBehaviour component, string path)
        {
            if (component is BossVisuals && path == "weaponFlash")
            {
                var definition = new SerializedObject(component.GetComponent<BossController>()).FindProperty("definition").objectReferenceValue as BossCombatDefinition;
                return definition != null && !definition.IsAshGuardian;
            }
            if (component is BossVisuals && path == "crest")
            {
                var definition = new SerializedObject(component.GetComponent<BossController>()).FindProperty("definition").objectReferenceValue as BossCombatDefinition;
                return definition != null && (definition.IsAshGuardian || definition.Variant == BossVariant.Executioner);
            }
            if (component is BossVisuals && (path == "secondAshLine" || path == "secondAshSurface"))
            {
                var definition = component.GetComponent<BossController>().Definition;
                return definition != null && definition.Variant != BossVariant.Executioner;
            }
            if (component is BossController boss)
                return path switch
                {
                    "_Target" => true,
                    "cryptBody" => !boss.IsExecutioner,
                    "monolithCore" => !boss.IsMonolith && !boss.IsSovereign,
                    _ => false
                };
            if (component is HunterController && (path == "_Rescuer" || path == "_RescueTarget")) return true;
            if (component is TrialSession session && path == "privateRoomPrefab") return !session.IsExpedition;
            if (component is TrialHud && (path == "cooperativeText" || path == "cooperativePanel"))
            {
                var owner = new SerializedObject(component).FindProperty("session").objectReferenceValue as TrialSession;
                return owner != null && !owner.IsExpedition;
            }
            return false;
        }

        private static void CheckResourceRules()
        {
            float stamina = 10f;
            Require(!HunterResourceRules.TrySpend(ref stamina, 11f) && stamina == 10f, "Overspend must leave stamina unchanged.");
            Require(!HunterResourceRules.TrySpend(ref stamina, -1f) && stamina == 10f, "Negative cost must be rejected.");
            Require(!HunterResourceRules.TrySpend(ref stamina, float.NaN), "NaN cost must be rejected.");
            Require(HunterResourceRules.TrySpend(ref stamina, 10f) && stamina == 0f, "Exact spend must reach zero.");
            Require(HunterResourceRules.Regenerate(99f, 100f, 25f, 1f) == 100f, "Regeneration must clamp to maximum.");
            Require(HunterResourceRules.Regenerate(0f, 100f, 25f, 0.04f) == 1f, "Regeneration must follow tick time.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
