using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using Fusion.Addons.SimpleKCC;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.ProBuilder;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class TrialSetup
    {
        public const string ScenePath = "Assets/00_Scenes/Arenas/TestArena.unity";
        public const string PrefabPath = "Assets/02_Prefabs/Player/Hunter.prefab";
        private const string ModelPath = "Assets/05_Art/Characters/Hunter.fbx";
        private const string InputPath = "Assets/10_Input/HunterControls.inputactions";
        private const string ControllerPath = "Assets/04_Animations/Player/HunterLocomotion.controller";
        private const string WalkClipPath = "Assets/04_Animations/Player/Hunter_Walk.fbx";
        private const string RunClipPath = "Assets/04_Animations/Player/Hunter_Run.fbx";
        private static TMP_FontAsset font;

        [MenuItem("Contract Slayers/Create First Playable Scene")]
        public static void Create()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Setup is edit-mode only.");
            Require(!File.Exists(ScenePath), "TestArena already exists. Edit it in place to preserve references.");
            Require(!SceneManager.GetActiveScene().isDirty, "Save the current scene before setup.");
            foreach (var folder in new[] { "Assets/09_Data/Hunters", "Assets/09_Data/Bosses", "Assets/09_Data/Contracts", "Assets/03_Materials/MVP" })
                Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var hunterData = CreateData<HunterDefinition>("Assets/09_Data/Hunters/DefaultHunter.asset");
            var bossData = CreateData<BossDefinition>("Assets/09_Data/Bosses/TrainingTarget.asset");
            var contract = CreateData<ContractDefinition>("Assets/09_Data/Contracts/HunterTrial.asset");
            contract.Boss = bossData;
            EditorUtility.SetDirty(contract);
            PrepareModel();
            var controller = CreateAnimator();
            CreateInput();
            var stone = Material("AshStone", new Color(0.22f, 0.25f, 0.3f));
            var wall = Material("DarkIron", new Color(0.105f, 0.13f, 0.17f));
            var marker = Material("MutedGold", new Color(0.65f, 0.43f, 0.16f));
            var hunterMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/MVP/Hunter.mat");
            Require(hunterMaterial != null, "Hunter material is missing.");
            var prefab = CreateHunter(hunterData, controller, hunterMaterial);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "TestArena";
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.46f, 0.55f);
            RenderSettings.fog = false;
            var light = new GameObject("Moonlight").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;
            light.color = new Color(0.78f, 0.86f, 1f);
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(48, -30, 0);
            RenderSettings.sun = light;
            var geometry = new GameObject("ArenaGeometry").transform;
            Box("ArenaFloor", new Vector3(0, -0.5f, 0), new Vector3(32, 1, 32), stone, geometry);
            Box("NorthBoundary", new Vector3(0, 1.5f, 16), new Vector3(33, 3, 1), wall, geometry);
            Box("SouthBoundary", new Vector3(0, 1.5f, -16), new Vector3(33, 3, 1), wall, geometry);
            Box("WestBoundary", new Vector3(-16, 1.5f, 0), new Vector3(1, 3, 32), wall, geometry);
            Box("EastBoundary", new Vector3(16, 1.5f, 0), new Vector3(1, 3, 32), wall, geometry);
            Box("BrokenPillarA", new Vector3(-5, 1.5f, 2), new Vector3(1.5f, 3, 1.5f), stone, geometry);
            Box("BrokenPillarB", new Vector3(6, 2, 5), new Vector3(2, 4, 2), stone, geometry);
            Box("LowObstacle", new Vector3(-6, 0.5f, -5), new Vector3(4, 1, 2), stone, geometry);
            var ramp = Box("WalkableRamp", new Vector3(9, 0.35f, -5), new Vector3(3, 0.4f, 6), stone, geometry);
            ramp.transform.rotation = Quaternion.Euler(-12, 0, 0);
            Box("TargetPlinth", new Vector3(0, 0.15f, 7), new Vector3(3, 0.3f, 3), marker, geometry);
            var dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            dummy.name = "StationaryTarget";
            dummy.layer = 2;
            dummy.transform.position = new Vector3(0, 1.7f, 7);
            dummy.transform.localScale = new Vector3(1.5f, 1.4f, 1.5f);
            dummy.GetComponent<Renderer>().sharedMaterial = marker;
            var lockPoint = new GameObject("LockPoint").transform;
            lockPoint.SetParent(dummy.transform, false);
            lockPoint.localPosition = new Vector3(0, 0.4f, 0);
            var spawn = new GameObject("HunterSpawn").transform;
            spawn.position = new Vector3(0, 0.15f, -8);

            var systems = new GameObject("TrialSystems");
            var input = systems.AddComponent<HunterInput>();
            Set(input, "actions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath));
            var session = systems.AddComponent<TrialSession>();
            var cameraDriver = systems.AddComponent<HunterCamera>();
            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 150f;
            camera.backgroundColor = new Color(0.06f, 0.08f, 0.12f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.gameObject.AddComponent<AudioListener>();
            var brain = camera.gameObject.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            var pivot = new GameObject("CameraPivot").transform;
            pivot.SetPositionAndRotation(spawn.position + Vector3.up * 1.4f, Quaternion.Euler(15, 0, 0));
            var virtualCamera = new GameObject("HunterCamera").AddComponent<CinemachineCamera>();
            virtualCamera.Follow = pivot;
            virtualCamera.Lens.FieldOfView = 55;
            var follow = virtualCamera.gameObject.AddComponent<CinemachineThirdPersonFollow>();
            follow.ShoulderOffset = new Vector3(0.45f, 0, 0);
            follow.VerticalArmLength = 0.2f;
            follow.CameraDistance = 4.5f;
            follow.Damping = new Vector3(0.08f, 0.12f, 0.12f);
            follow.AvoidObstacles = new CinemachineThirdPersonFollow.ObstacleSettings
            {
                Enabled = true, CollisionFilter = 1, IgnoreTag = "Player", CameraRadius = 0.25f,
                DampingIntoCollision = 0f, DampingFromCollision = 0.35f
            };
            camera.transform.SetPositionAndRotation(pivot.position - pivot.forward * 4.5f, pivot.rotation);
            Set(cameraDriver, "input", input);
            Set(cameraDriver, "virtualCamera", virtualCamera);
            Set(cameraDriver, "brain", brain);
            Set(cameraDriver, "pivot", pivot);
            Set(cameraDriver, "lockTarget", lockPoint);
            Set(session, "hunterPrefab", prefab);
            Set(session, "spawnPoint", spawn);
            Set(session, "contract", contract);
            Set(session, "input", input);
            Set(session, "hunterCamera", cameraDriver);
            CreateHud(session, input, cameraDriver);
            Require(EditorSceneManager.SaveScene(scene, ScenePath), "Could not save TestArena.");
            foreach (var path in new[] { "Assets/00_Scenes/Refuge/GuildRefuge.unity", "Assets/00_Scenes/Arenas/Ruins.unity", "Assets/00_Scenes/Arenas/Heath.unity" })
            {
                if (File.Exists(path)) continue;
                var placeholder = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(placeholder, path);
                EditorSceneManager.CloseScene(placeholder, true);
            }
            var buildScenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath && File.Exists(s.path)))
                .Concat(new[] { "Assets/00_Scenes/Refuge/GuildRefuge.unity", "Assets/00_Scenes/Arenas/Ruins.unity", "Assets/00_Scenes/Arenas/Heath.unity" }
                    .Where(p => !EditorBuildSettings.scenes.Any(s => s.path == p)).Select(p => new EditorBuildSettingsScene(p, true)))
                .Select(s => new EditorBuildSettingsScene(s.path, s.enabled)
                {
                    guid = new UnityEngine.GUID(AssetDatabase.AssetPathToGUID(s.path))
                })
                .ToArray();
            // Unity can retain an old GUID when replacing a missing scene at the same path.
            EditorBuildSettings.scenes = Array.Empty<EditorBuildSettingsScene>();
            EditorBuildSettings.scenes = buildScenes;
            var buildSettings = Resources.FindObjectsOfTypeAll(typeof(EditorBuildSettings)).Single();
            var serializedSettings = new SerializedObject(buildSettings);
            var entries = serializedSettings.FindProperty("m_Scenes");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("guid").guidValue = new UnityEngine.GUID(
                    AssetDatabase.AssetPathToGUID(entry.FindPropertyRelative("path").stringValue));
            }
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(buildSettings);
            AssetDatabase.SaveAssets();
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0, 1, 0), Quaternion.Euler(40, -25, 0), 24);
            CombatSetup.Apply();
        }

        private static T CreateData<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Material Material(string name, Color color)
        {
            string path = $"Assets/03_Materials/MVP/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            Require(shader != null, "URP Simple Lit shader is unavailable.");
            material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.12f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void PrepareModel()
        {
            foreach (var path in new[] { ModelPath, WalkClipPath, RunClipPath })
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                Require(importer != null, "Hunter FBX is missing: " + path);
                importer.animationType = ModelImporterAnimationType.Human;
                if (path == ModelPath) importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                else
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    importer.sourceAvatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().Single();
                }
                // The supplied Mixamo exports are 100 times smaller than Unity's meter scale.
                importer.globalScale = 100f;
                var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
                foreach (var clip in clips)
                {
                    clip.loopTime = true;
                    clip.loopPose = true;
                    clip.lockRootRotation = true;
                    clip.lockRootHeightY = true;
                    clip.lockRootPositionXZ = true;
                }
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        private static AnimationClip LoadClip(string path, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(c => c.name == name);

        private static AnimatorController CreateAnimator()
        {
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("PlaybackSpeed", AnimatorControllerParameterType.Float);
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle");
            idle.motion = LoadClip(ModelPath, "Hunter_Idle");
            var walk = machine.AddState("Walk");
            walk.motion = LoadClip(WalkClipPath, "Hunter_Walk");
            walk.speedParameter = "PlaybackSpeed";
            walk.speedParameterActive = true;
            var toWalk = idle.AddTransition(walk);
            toWalk.hasExitTime = false;
            toWalk.hasFixedDuration = true;
            toWalk.duration = 0.15f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            var toIdle = walk.AddTransition(idle);
            toIdle.hasExitTime = false;
            toIdle.hasFixedDuration = true;
            toIdle.duration = 0.15f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            machine.defaultState = idle;
            ConfigureRun(controller);
            return controller;
        }

        internal static void ConfigureRun(AnimatorController controller)
        {
            if (!controller.parameters.Any(p => p.name == "Sprinting"))
                controller.AddParameter("Sprinting", AnimatorControllerParameterType.Bool);
            var machine = controller.layers[0].stateMachine;
            var idle = machine.states.Single(s => s.state.name == "Idle").state;
            var walk = machine.states.Single(s => s.state.name == "Walk").state;
            var run = machine.states.FirstOrDefault(s => s.state.name == "Run").state ?? machine.AddState("Run", new Vector3(450, 65));
            idle.motion = LoadClip(ModelPath, "Hunter_Idle");
            walk.motion = LoadClip(WalkClipPath, "Hunter_Walk");
            run.motion = LoadClip(RunClipPath, "Hunter_Run");
            Require(run.motion != null, "Prepared Run clip is missing.");
            run.speedParameter = "PlaybackSpeed";
            run.speedParameterActive = true;
            var idleWalk = idle.transitions.Single(t => t.destinationState == walk);
            if (!idleWalk.conditions.Any(c => c.parameter == "Sprinting"))
                idleWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting");
            foreach (var pair in new[] { (idle, run), (walk, run), (run, walk), (run, idle) })
            {
                var transition = pair.Item1.transitions.FirstOrDefault(t => t.destinationState == pair.Item2) ?? pair.Item1.AddTransition(pair.Item2);
                transition.hasExitTime = false;
                transition.hasFixedDuration = true;
                transition.duration = 0.15f;
                transition.conditions = Array.Empty<AnimatorCondition>();
                transition.AddCondition(pair.Item2 == idle ? AnimatorConditionMode.Less : AnimatorConditionMode.Greater, 0.1f, "Speed");
                if (pair.Item2 != idle)
                    transition.AddCondition(pair.Item2 == run ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, "Sprinting");
            }
            EditorUtility.SetDirty(controller);
        }

        private static void CreateInput()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "HunterControls";
            var map = asset.AddActionMap("Gameplay");
            var move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            map.AddAction("Look", InputActionType.Value, "<Mouse>/delta", expectedControlLayout: "Vector2");
            map.AddAction("LockTarget", InputActionType.Button, "<Mouse>/middleButton");
            map.AddAction("LightAttack", InputActionType.Button, "<Mouse>/leftButton");
            map.AddAction("HeavyAttack", InputActionType.Button).AddCompositeBinding("ButtonWithOneModifier")
                .With("Modifier", "<Keyboard>/shift").With("Button", "<Mouse>/leftButton");
            map.AddAction("Dodge", InputActionType.Button, "<Keyboard>/space");
            map.AddAction("Sprint", InputActionType.Button, "<Keyboard>/shift");
            map.AddAction("Block", InputActionType.Button, "<Mouse>/rightButton");
            map.AddAction("Heal", InputActionType.Button, "<Keyboard>/q");
            map.AddAction("Ability", InputActionType.Button, "<Keyboard>/e");
            map.AddAction("Interact", InputActionType.Button, "<Keyboard>/f");
            asset.AddActionMap("UI").AddAction("Menu", InputActionType.Button, "<Keyboard>/escape");
            File.WriteAllText(InputPath, asset.ToJson());
            UnityEngine.Object.DestroyImmediate(asset);
            AssetDatabase.ImportAsset(InputPath);
        }

        private static NetworkObject CreateHunter(HunterDefinition definition, AnimatorController controller, Material material)
        {
            var root = new GameObject("Hunter") { tag = "Player", layer = 2 };
            try
            {
                var networkObject = root.AddComponent<NetworkObject>();
                var kcc = root.AddComponent<SimpleKCC>();
                var body = root.GetComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                kcc.Settings.Radius = 0.35f;
                kcc.Settings.Height = 1.8f;
                kcc.Settings.ColliderLayer = 2;
                kcc.Settings.CollisionLayerMask = 1 | (1 << 2);
                kcc.Settings.StepHeight = 0.3f;
                kcc.Settings.SnapDistance = 0.3f;
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
                visual.name = "HunterVisual";
                visual.transform.SetParent(root.transform, false);
                var renderer = visual.GetComponentInChildren<SkinnedMeshRenderer>();
                float scale = 1.75f / renderer.bounds.size.y;
                visual.transform.localScale = Vector3.one * scale;
                // The Mixamo root is at ground level; renderer bounds include padding below the soles.
                visual.transform.localPosition = Vector3.zero;
                foreach (var child in visual.GetComponentsInChildren<Transform>()) child.gameObject.layer = 2;
                renderer.sharedMaterial = material;
                var animator = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var hunter = root.AddComponent<HunterController>();
                Set(hunter, "definition", definition);
                Set(hunter, "kcc", kcc);
                Set(hunter, "animator", animator);
                networkObject.IsSpawnable = true;
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(root);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SetLabels(prefab, AssetDatabase.GetLabels(prefab).Concat(new[] { "FusionPrefab" }).Distinct().ToArray());
                return AssetDatabase.LoadAssetAtPath<NetworkObject>(PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static GameObject Box(string name, Vector3 position, Vector3 size, Material material, Transform parent)
        {
            var mesh = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            mesh.name = name;
            mesh.transform.SetParent(parent, false);
            mesh.transform.position = position;
            mesh.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (mesh.GetComponent<BoxCollider>() == null) mesh.gameObject.AddComponent<BoxCollider>();
            return mesh.gameObject;
        }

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

        internal static UnityEngine.UI.Slider Bar(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var rect = Rect(name, parent, anchor, position, size);
            var background = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            background.color = new Color(0.065f, 0.075f, 0.09f, 0.95f);
            background.raycastTarget = false;
            var slider = rect.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.interactable = false;
            slider.transition = UnityEngine.UI.Selectable.Transition.None;
            var fill = Rect("Fill", rect, Vector2.zero, Vector2.zero, Vector2.zero);
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(3, 3);
            fill.offsetMax = new Vector2(-3, -3);
            var image = fill.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            slider.fillRect = fill;
            slider.value = 1f;
            return slider;
        }

        internal static UnityEngine.UI.Button Button(string name, string text, Transform parent, float y)
        {
            var rect = Rect(name, parent, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(360, 48));
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(0.2f, 0.25f, 0.31f);
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            var label = Text("Label", text, rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(350, 44));
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }

        private static void CreateHud(TrialSession session, HunterInput input, HunterCamera camera)
        {
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            Require(font != null, "Import TMP essential resources before creating the HUD.");
            var canvas = new GameObject("TrialHUD", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvas.layer = 5;
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = canvas.AddComponent<TrialHud>();
            Set(hud, "session", session);
            Set(hud, "input", input);
            Set(hud, "hunterCamera", camera);
            var topLeft = new Vector2(0, 1);
            Set(hud, "healthBar", Bar("HealthBar", canvas.transform, topLeft, new Vector2(40, -40), new Vector2(420, 36), new Color(0.65f, 0.18f, 0.2f)));
            Set(hud, "staminaBar", Bar("StaminaBar", canvas.transform, topLeft, new Vector2(40, -90), new Vector2(420, 36), new Color(0.25f, 0.62f, 0.4f)));
            Set(hud, "healthText", Text("HealthValue", "VIDA  100 / 100", canvas.transform, topLeft, new Vector2(52, -43), new Vector2(400, 32)));
            Set(hud, "staminaText", Text("StaminaValue", "RESISTENCIA  100 / 100", canvas.transform, topLeft, new Vector2(52, -93), new Vector2(400, 32)));
            Set(hud, "statusText", Text("SessionStatus", "Sesión individual", canvas.transform, topLeft, new Vector2(40, -140), new Vector2(850, 70), 20));
            Set(hud, "lockText", Text("LockStatus", "Botón central: fijar objetivo", canvas.transform, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(420, 40)));
            Text("Controls", "WASD  Mover     Ratón  Cámara     Shift  Correr     Esc  Menú / Restaurar", canvas.transform,
                new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1100, 42), 22);
            var panel = Rect("TrialMenu", canvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 650));
            panel.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0.045f, 0.06f, 0.085f, 0.97f);
            Text("Title", "PRUEBA DEL CAZADOR", panel, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(440, 45), 28);
            Set(hud, "menu", panel.gameObject);
            Set(hud, "resumeButton", Button("Resume", "Continuar", panel, -90));
            Set(hud, "resetButton", Button("ResetHunter", "Restaurar recursos y posición", panel, -150));
            Set(hud, "stopButton", Button("StopSession", "Finalizar sesión", panel, -210));
            Set(hud, "startButton", Button("StartSession", "Iniciar nueva sesión", panel, -270));
            Text("SensitivityLabel", "Sensibilidad de cámara", panel, new Vector2(0.5f, 1), new Vector2(0, -340), new Vector2(360, 35));
            var sensitivity = Bar("Sensitivity", panel, new Vector2(0.5f, 1), new Vector2(0, -380), new Vector2(360, 24), new Color(0.65f, 0.48f, 0.24f));
            sensitivity.interactable = true;
            sensitivity.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            sensitivity.minValue = 0.03f;
            sensitivity.maxValue = 0.3f;
            sensitivity.value = 0.12f;
            Set(hud, "sensitivitySlider", sensitivity);
            var toggleRect = Rect("InvertY", panel, new Vector2(0.5f, 1), new Vector2(0, -435), new Vector2(360, 42));
            var toggle = toggleRect.gameObject.AddComponent<UnityEngine.UI.Toggle>();
            var box = Rect("Box", toggleRect, new Vector2(0, 0.5f), Vector2.zero, new Vector2(36, 36));
            toggle.targetGraphic = box.gameObject.AddComponent<UnityEngine.UI.Image>();
            toggle.targetGraphic.color = new Color(0.22f, 0.27f, 0.33f);
            var tick = Rect("Checkmark", box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24));
            toggle.graphic = tick.gameObject.AddComponent<UnityEngine.UI.Image>();
            toggle.graphic.color = new Color(0.8f, 0.63f, 0.3f);
            Text("Label", "Invertir eje vertical", toggleRect, new Vector2(0, 0.5f), new Vector2(48, 0), new Vector2(310, 40));
            Set(hud, "invertToggle", toggle);
            Text("Note", "La simulación sigue activa en el menú.\nLas acciones de combate aún no están implementadas.\nSin conexión online ni guardado.", panel,
                new Vector2(0.5f, 1), new Vector2(0, -505), new Vector2(440, 100), 18);
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        public static void Set(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            var field = serialized.FindProperty(property);
            Require(field != null, $"Missing serialized field {target.name}.{property}");
            field.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Contract Slayers/Validate First Playable (Edit Mode)")]
        public static void Validate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Validation is edit-mode only.");
            Require(SceneManager.GetActiveScene().path == ScenePath, "Open TestArena before validation.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Require(prefab != null && prefab.GetComponent<NetworkObject>() != null && prefab.GetComponent<SimpleKCC>() != null, "Hunter prefab is incomplete.");
            Require(prefab.GetComponent<NetworkObject>().NetworkedBehaviours.Contains(prefab.GetComponent<HunterController>()), "Hunter behaviour was not baked.");
            Require(AssetDatabase.GetLabels(prefab).Contains("FusionPrefab"), "Hunter lacks Fusion prefab registration.");
            Require(Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(PrefabPath, out _), "Hunter is missing from the Fusion prefab table.");
            Require(prefab.GetComponent<Rigidbody>().isKinematic && !prefab.GetComponent<Rigidbody>().useGravity, "KCC must own movement and gravity.");
            ValidateHunterVisual();
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                ValidateReferences(component);
            foreach (var component in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                ValidateReferences(component);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            foreach (var action in new[] { "Move", "Look", "LockTarget", "LightAttack", "HeavyAttack", "Dodge", "Sprint", "Block", "Heal", "Ability", "Interact" })
                Require(actions.FindAction("Gameplay/" + action, true).bindings.Count > 0, $"Missing input binding: {action}");
            Require(actions.FindAction("UI/Menu", true).bindings.Any(b => b.path == "<Keyboard>/escape"), "Missing separate menu action.");
            Require(UnityEngine.Object.FindObjectsByType<EventSystem>().Length == 1, "Expected one EventSystem.");
            Require(UnityEngine.Object.FindObjectsByType<AudioListener>().Length == 1, "Expected one AudioListener.");
            Require(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Validation must not start a runner.");
            Require(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == ScenePath), "TestArena is missing from build settings.");
            foreach (var scene in EditorBuildSettings.scenes)
            {
                Require(scene.guid.ToString() == AssetDatabase.AssetPathToGUID(scene.path), $"Stale build scene GUID: {scene.path}");
                Require(File.ReadAllText("ProjectSettings/EditorBuildSettings.asset").Contains(scene.guid.ToString()),
                    $"Build scene GUID is not saved on disk: {scene.path}");
            }
            CheckResourceRules();
            CheckBuildSceneResolution();
            Debug.Log("MVP edit-mode validation passed: references, prefab, animation loops, UI, build scene, resource arithmetic. Gameplay was not run.");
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

        private static void CheckBuildSceneResolution()
        {
            var previousScene = SceneManager.GetActiveScene();
            var testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(testScene);
                var manager = new GameObject("SceneResolutionCheck").AddComponent<TrialSceneManager>();
                var discovery = manager.LoadAddressableScenePathsAsync();
                Require(discovery.IsCompleted && !discovery.IsFaulted && !discovery.IsCanceled,
                    "Trial scene discovery must finish without an Addressables catalogue.");
                Require(manager.GetSceneRef(ScenePath).Equals(SceneRef.FromIndex(SceneUtility.GetBuildIndexByScenePath(ScenePath))),
                    "The trial must resolve its build-index scene.");
                Require(!manager.GetSceneRef("__MissingTrialScene__").IsValid, "Unknown scenes must remain invalid.");
            }
            finally
            {
                SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(testScene, true);
            }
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
            if (component is BossVisuals && path == "animator")
            {
                var definition = new SerializedObject(component.GetComponent<BossController>()).FindProperty("definition").objectReferenceValue as BossCombatDefinition;
                return definition != null && definition.Variant == BossVariant.Executioner;
            }
            if (component is BossController && path == "_Target") return true;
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
