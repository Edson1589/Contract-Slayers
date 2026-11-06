using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class ExpeditionSetup
    {
        public const string MenuPath = TrialSession.MenuScenePath;
        public const string RefugePath = TrialSession.RefugeScenePath;
        public const string ArenaPath = "Assets/00_Scenes/Arenas/AshGuardianArena.unity";
        public const string SystemsPath = "Assets/02_Prefabs/UI/ExpeditionSystems.prefab";
        public const string ContractPath = "Assets/09_Data/Contracts/AshGuardianNormal.asset";

        [MenuItem("Contract Slayers/Configure Phase 4 Expedition")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Expedition setup is edit-mode only.");
            Require(SceneManager.GetActiveScene().path == TrialSetup.ScenePath && !SceneManager.GetActiveScene().isDirty,
                "Open and save TestArena before the first expedition setup.");
            var source = SceneManager.GetActiveScene();
            var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>(ContractPath);
            if (contract == null)
            {
                contract = ScriptableObject.CreateInstance<ContractDefinition>();
                contract.Id = "ash-guardian-normal";
                contract.DisplayName = "Guardián de Ceniza — Normal";
                contract.Boss = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossSetup.BossPath);
                contract.EncounterPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(BossSetup.PrefabPath);
                contract.ArenaScenePath = ArenaPath;
                AssetDatabase.CreateAsset(contract, ContractPath);
            }
            ConfigureBossAudio();
            CreateArena();
            CreateRefuge();
            SceneManager.SetActiveScene(source);
            CreateMenu(source, contract);
            var paths = new[] { MenuPath, RefugePath, ArenaPath };
            var scenes = paths.Select(p => new EditorBuildSettingsScene(p, true))
                .Concat(EditorBuildSettings.scenes.Where(s => !paths.Contains(s.path)))
                .Select(s => new EditorBuildSettingsScene(s.path, s.enabled) { guid = new UnityEngine.GUID(AssetDatabase.AssetPathToGUID(s.path)) }).ToArray();
            EditorBuildSettings.scenes = Array.Empty<EditorBuildSettingsScene>();
            EditorBuildSettings.scenes = scenes;
            var buildSettings = Resources.FindObjectsOfTypeAll(typeof(EditorBuildSettings)).Single();
            var serialized = new SerializedObject(buildSettings);
            var entries = serialized.FindProperty("m_Scenes");
            for (int i = 0; i < entries.arraySize; i++)
                entries.GetArrayElementAtIndex(i).FindPropertyRelative("guid").guidValue = scenes[i].guid;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(buildSettings);
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            AssetDatabase.SaveAssets();
            Validate();
            EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
        }

        private static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/MVP/" + name + ".mat");
        private static Transform Anchor(string name, Transform parent, Vector3 position)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.position = position;
            return point;
        }
        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, string material, bool collision = true)
        {
            var mesh = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            mesh.name = name;
            mesh.transform.SetParent(parent, false);
            mesh.transform.position = position;
            mesh.GetComponent<Renderer>().sharedMaterial = Mat(material);
            if (collision && mesh.GetComponent<BoxCollider>() == null) mesh.gameObject.AddComponent<BoxCollider>();
            if (!collision)
            {
                foreach (var collider in mesh.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(collider);
                mesh.gameObject.layer = 2;
            }
            return mesh.gameObject;
        }
        private static void Label(string text, Transform parent, Vector3 position, float size = 3)
        {
            var label = Anchor("Label", parent, position).gameObject.AddComponent<TextMeshPro>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            label.fontSize = size;
            label.text = text;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(6, 1.5f);
            label.color = new Color(0.95f, 0.82f, 0.56f);
        }
        private static RefugeInteraction Station(string name, RefugeService service, Transform parent, Vector3 position)
        {
            var station = Anchor(name, parent, position).gameObject.AddComponent<RefugeInteraction>();
            station.Service = service;
            station.DisplayName = name;
            return station;
        }

        private static void CreateRefuge()
        {
            var scene = EditorSceneManager.OpenScene(RefugePath, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                if (scene.GetRootGameObjects().Any(o => o.GetComponent<ExpeditionScene>() != null)) return;
                foreach (var camera in scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Camera>(true))) camera.gameObject.SetActive(false);
                var light = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Light>()).First();
                light.intensity = 1.3f; light.color = new Color(1, 0.85f, 0.65f);
                light.transform.rotation = Quaternion.Euler(50, -25, 0);
                var root = new GameObject("GuildRefugeContent").transform;
                Box("StoneFloor", root, new Vector3(0, -0.5f, 0), new Vector3(24, 1, 24), "AshStone");
                Box("NorthWall", root, new Vector3(0, 1.8f, 12), new Vector3(25, 3.6f, 1), "DarkIron");
                Box("WestWall", root, new Vector3(-12, 1.8f, 0), new Vector3(1, 3.6f, 24), "DarkIron");
                Box("EastWall", root, new Vector3(12, 1.8f, 0), new Vector3(1, 3.6f, 24), "DarkIron");
                Box("SouthWall", root, new Vector3(0, 1.8f, -12), new Vector3(25, 3.6f, 1), "DarkIron");
                Box("GuildCarpet", root, new Vector3(0, 0.015f, -2), new Vector3(2.4f, 0.02f, 16), "PracticeLeather", false);
                var board = Station("Tablón de contratos", RefugeService.Contracts, root, new Vector3(-6, 0, 4));
                Box("Board", board.transform, new Vector3(-6, 1.7f, 4.8f), new Vector3(3.4f, 2.3f, 0.25f), "PracticeLeather");
                for (int i = -1; i <= 1; i++)
                    Box("ContractParchment", board.transform, new Vector3(-6 + i * 0.85f, 1.7f, 4.64f), new Vector3(0.65f, 1.3f, 0.03f), "MutedGold", false);
                Label("TABLÓN DE CONTRATOS", board.transform, new Vector3(-6, 3.25f, 4.4f));
                var smith = Station("Herrería", RefugeService.Smith, root, new Vector3(6, 0, 5));
                Box("Forge", smith.transform, new Vector3(6, 0.8f, 5.8f), new Vector3(3, 1.6f, 1.5f), "DarkIron");
                Box("Coals", smith.transform, new Vector3(6, 1.62f, 5.8f), new Vector3(2.4f, 0.05f, 1.1f), "PracticeTarget", false);
                Box("AnvilBase", smith.transform, new Vector3(8, 0.5f, 4.5f), new Vector3(0.7f, 1, 0.7f), "PracticeLeather");
                Box("Anvil", smith.transform, new Vector3(8, 1.15f, 4.5f), new Vector3(1.2f, 0.35f, 0.6f), "PracticeSteel");
                Label("HERRERÍA", smith.transform, new Vector3(6, 3, 5.4f));
                var record = Station("Registro del cazador", RefugeService.Record, root, new Vector3(-6, 0, -3));
                Box("RegistryDesk", record.transform, new Vector3(-6, 0.7f, -2.2f), new Vector3(2.4f, 1.4f, 1.3f), "PracticeLeather");
                Box("RegistryBook", record.transform, new Vector3(-6, 1.45f, -2.2f), new Vector3(1.2f, 0.12f, 0.8f), "MutedGold", false);
                Label("REGISTRO DEL CAZADOR", record.transform, new Vector3(-6, 2.9f, -2.2f));
                var training = Station("Entrenamiento", RefugeService.Training, root, new Vector3(6, 0, -1));
                Label("ENTRENAMIENTO", training.transform, new Vector3(6, 3.4f, 2));
                Box("DefensePad", root, new Vector3(10, 0.025f, -4.5f), new Vector3(1.7f, 0.035f, 1.7f), "MutedGold", false);
                Label("DEFENSA", root, new Vector3(10, 0.12f, -5.6f), 2);
                var context = root.gameObject.AddComponent<ExpeditionScene>();
                context.IsRefuge = true;
                context.HunterSpawn = Anchor("HunterSpawn", root, new Vector3(0, 0.15f, -8));
                context.DummySpawn = Anchor("DummySpawn", root, new Vector3(6, 0, 2));
                context.EmitterSpawn = Anchor("EmitterSpawn", root, new Vector3(10, 0, -1));
                context.EmitterSpawn.rotation = Quaternion.Euler(0, 180, 0);
                context.TrainingFocus = Anchor("TrainingFocus", root, new Vector3(6, 1.6f, 2));
                context.PracticeSpawn = Anchor("PracticeSpawn", root, new Vector3(6, 0.15f, -2));
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Could not save the refuge.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static void CreateArena()
        {
            if (!File.Exists(ArenaPath)) Require(AssetDatabase.CopyAsset(TrialSetup.ScenePath, ArenaPath), "Could not copy the prototype arena.");
            var scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                if (scene.GetRootGameObjects().Any(o => o.GetComponent<ExpeditionScene>() != null)) return;
                foreach (var obj in scene.GetRootGameObjects())
                    if (new[] { "TrialSystems", "TrialHUD", "Main Camera", "CameraPivot", "HunterCamera", "EventSystem", "StationaryTarget", "TrainingEmitterSpawn", "DefensePracticePad" }.Contains(obj.name))
                        UnityEngine.Object.DestroyImmediate(obj);
                var root = new GameObject("ExpeditionArenaContext").transform;
                var context = root.gameObject.AddComponent<ExpeditionScene>();
                context.HunterSpawn = scene.GetRootGameObjects().Single(o => o.name == "HunterSpawn").transform;
                context.HunterSpawn.position = new Vector3(0, 0.15f, -13);
                context.BossSpawn = scene.GetRootGameObjects().Single(o => o.name == "AshGuardianSpawn").transform;
                context.Threshold = Anchor("EncounterThreshold", root, new Vector3(0, 1.5f, -9)).gameObject.AddComponent<BoxCollider>();
                context.Threshold.size = new Vector3(30, 3, 1);
                context.Threshold.isTrigger = true;
                context.ArenaGate = Box("ArenaGate", root, new Vector3(0, 1.5f, -10.3f), new Vector3(30, 3, 0.3f), "DarkIron").GetComponent<BoxCollider>();
                context.ArenaGate.GetComponent<Renderer>().enabled = false;
                context.ArenaGate.enabled = false;
                Box("ThresholdMark", root, new Vector3(0, 0.04f, -9), new Vector3(29, 0.04f, 0.3f), "MutedGold", false);
                foreach (int side in new[] { -1, 1 }) Box("EntryPillar", root, new Vector3(side * 5, 1.9f, -9), new Vector3(0.7f, 3.8f, 0.7f), "DarkIron");
                Box("EntryArch", root, new Vector3(0, 3.8f, -9), new Vector3(10.7f, 0.4f, 0.7f), "MutedGold");
                Label("GUARDIÁN DE CENIZA\nCruza el umbral", root, new Vector3(0, 3.1f, -9.5f), 3);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Could not save the expedition arena.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static void ConfigureBossAudio()
        {
            var root = PrefabUtility.LoadPrefabContents(BossSetup.PrefabPath);
            try
            {
                if (root.GetComponent<SessionAudioVolume>() == null) root.AddComponent<SessionAudioVolume>();
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(root);
                PrefabUtility.SaveAsPrefabAsset(root, BossSetup.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void CreateMenu(Scene source, ContractDefinition contract)
        {
            if (File.Exists(MenuPath)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var root = new GameObject("ExpeditionSystems");
                var originals = source.GetRootGameObjects();
                GameObject Clone(string name)
                {
                    var clone = UnityEngine.Object.Instantiate(originals.Single(o => o.name == name), root.transform);
                    clone.name = name;
                    return clone;
                }
                var systems = Clone("TrialSystems");
                var mainCamera = Clone("Main Camera");
                var pivot = Clone("CameraPivot").transform;
                var cine = Clone("HunterCamera").GetComponent<CinemachineCamera>();
                var canvas = Clone("TrialHUD").transform;
                Clone("EventSystem");
                cine.Follow = pivot;
                var session = systems.GetComponent<TrialSession>();
                var input = systems.GetComponent<HunterInput>();
                var cameraDriver = systems.GetComponent<HunterCamera>();
                var anchor = Anchor("IdleAnchor", root.transform, new Vector3(0, 1, 0));
                foreach (string field in new[] { "spawnPoint", "trainingSpawn", "emitterSpawn", "bossSpawn" }) TrialSetup.Set(session, field, anchor);
                TrialSetup.Set(session, "contract", contract);
                TrialSetup.Set(session, "input", input);
                TrialSetup.Set(session, "hunterCamera", cameraDriver);
                var sessionFields = new SerializedObject(session);
                sessionFields.FindProperty("expeditionFlow").boolValue = true;
                sessionFields.ApplyModifiedPropertiesWithoutUndo();
                TrialSetup.Set(cameraDriver, "input", input);
                TrialSetup.Set(cameraDriver, "virtualCamera", cine);
                TrialSetup.Set(cameraDriver, "brain", mainCamera.GetComponent<CinemachineBrain>());
                TrialSetup.Set(cameraDriver, "pivot", pivot);
                TrialSetup.Set(cameraDriver, "lockTarget", anchor);
                var hud = canvas.GetComponent<TrialHud>();
                TrialSetup.Set(hud, "session", session);
                TrialSetup.Set(hud, "input", input);
                TrialSetup.Set(hud, "hunterCamera", cameraDriver);
                canvas.Find("TrialMenus").gameObject.SetActive(false);
                canvas.Find("EncounterResult").gameObject.SetActive(false);
                CreateMenuUi(canvas, session, input, cameraDriver);
                var music = Anchor("RefugeMusic", root.transform, Vector3.zero).gameObject.AddComponent<AudioSource>();
                music.clip = CreateMusic(); music.loop = true; music.playOnAwake = true; music.volume = 0.12f;
                music.gameObject.AddComponent<SessionAudioVolume>().IsMusic = true;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, SystemsPath);
                Require(prefab != null, "Could not save persistent expedition systems.");
                UnityEngine.Object.DestroyImmediate(root);
                PrefabUtility.InstantiatePrefab(prefab, scene);
                var light = new GameObject("MenuLight").AddComponent<Light>();
                light.type = LightType.Directional; light.intensity = 1;
                light.transform.rotation = Quaternion.Euler(50, -30, 0);
                var backdrop = new GameObject("MenuBackdrop").transform;
                Box("MenuFloor", backdrop, new Vector3(0, -0.5f, 0), new Vector3(25, 1, 25), "AshStone");
                foreach (int side in new[] { -1, 1 }) Box("RuinColumn", backdrop, new Vector3(side * 5, 2, 3), new Vector3(1, 4, 1), "DarkIron");
                Require(EditorSceneManager.SaveScene(scene, MenuPath), "Could not save the main menu.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static void CreateMenuUi(Transform canvas, TrialSession session, HunterInput input, HunterCamera camera)
        {
            var hud = canvas.gameObject.AddComponent<ExpeditionHud>();
            TrialSetup.Set(hud, "session", session); TrialSetup.Set(hud, "input", input); TrialSetup.Set(hud, "cameraDriver", camera);
            var panel = TrialSetup.Rect("ExpeditionMenu", canvas, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120, 780));
            panel.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0.035f, 0.045f, 0.06f, 0.98f);
            var border = TrialSetup.Rect("GoldRule", panel, new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(1030, 3));
            border.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0.7f, 0.5f, 0.22f);
            TrialSetup.Set(hud, "panel", panel.gameObject);
            TrialSetup.Set(hud, "title", TrialSetup.Text("Title", "CONTRACT SLAYERS", panel, new Vector2(0, 1), new Vector2(45, -25), new Vector2(1020, 50), 32));
            var body = TrialSetup.Text("Description", "GREMIO DE LOS CAZADORES\n\nPrepárate en el refugio y acepta un contrato.", panel,
                new Vector2(0, 1), new Vector2(45, -110), new Vector2(535, 565), 24);
            body.textWrappingMode = TextWrappingModes.Normal;
            TrialSetup.Set(hud, "body", body);
            var buttons = TrialSetup.Rect("Actions", panel, new Vector2(1, 1), new Vector2(-35, -110), new Vector2(450, 470));
            var list = buttons.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            list.spacing = 18; list.childControlWidth = true; list.childControlHeight = true;
            list.childForceExpandHeight = false; list.childForceExpandWidth = true;
            var actionButtons = new UnityEngine.UI.Button[5];
            for (int i = 0; i < actionButtons.Length; i++)
            {
                var button = TrialSetup.Button("Action" + i, i == 0 ? "Jugar solo" : i == 1 ? "Opciones" : i == 2 ? "Salir" : "", buttons, 0);
                button.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 64;
                var label = button.GetComponentInChildren<TMP_Text>();
                label.fontSize = 22;
                label.rectTransform.sizeDelta = new Vector2(430, 60);
                button.gameObject.SetActive(i < 3);
                actionButtons[i] = button;
            }
            var back = TrialSetup.Button("Close", "Cerrar / Esc", panel, -695);
            back.gameObject.SetActive(false);
            TrialSetup.Set(hud, "back", back);
            var options = TrialSetup.Rect("Options", panel, new Vector2(0, 1), new Vector2(45, -110), new Vector2(990, 540));
            var labels = new[] { "Sensibilidad horizontal", "Sensibilidad vertical", "Volumen general", "Música", "Efectos de sonido" };
            var names = new[] { "horizontal", "vertical", "master", "music", "effects" };
            for (int i = 0; i < names.Length; i++)
            {
                TrialSetup.Text("Label" + i, labels[i], options, new Vector2(0, 1), new Vector2(0, -i * 85), new Vector2(400, 38), 24);
                var slider = TrialSetup.Bar("Slider" + i, options, new Vector2(0, 1), new Vector2(420, -i * 85 - 4), new Vector2(540, 32), new Color(0.7f, 0.5f, 0.22f));
                slider.interactable = true; slider.minValue = i < 2 ? 0.01f : 0;
                slider.value = i < 2 ? 0.12f : 1;
                var handle = TrialSetup.Rect("Handle", slider.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 45));
                var handleImage = handle.gameObject.AddComponent<UnityEngine.UI.Image>();
                handleImage.color = new Color(0.95f, 0.85f, 0.6f);
                slider.handleRect = handle; slider.targetGraphic = handleImage;
                TrialSetup.Set(hud, names[i], slider);
            }
            var oldToggle = canvas.Find("TrialMenus/TrialMenu/InvertY");
            var invert = UnityEngine.Object.Instantiate(oldToggle.gameObject, options).GetComponent<UnityEngine.UI.Toggle>();
            invert.name = "InvertY"; invert.GetComponent<RectTransform>().anchoredPosition = new Vector2(470, -465);
            TrialSetup.Set(hud, "invert", invert);
            TrialSetup.Set(hud, "optionsPanel", options.gameObject); options.gameObject.SetActive(false);
            TrialSetup.Set(hud, "interactionHint", TrialSetup.Text("InteractionHint", "", canvas, new Vector2(0.5f, 0), new Vector2(0, 135), new Vector2(900, 45), 26));
            TrialSetup.Set(hud, "practiceHint", TrialSetup.Text("PracticeHint", "", canvas, new Vector2(0.5f, 0), new Vector2(0, 225), new Vector2(1100, 75), 24));
            var settings = new SerializedObject(hud);
            var actionArray = settings.FindProperty("actions"); actionArray.arraySize = actionButtons.Length;
            for (int i = 0; i < actionButtons.Length; i++) actionArray.GetArrayElementAtIndex(i).objectReferenceValue = actionButtons[i];
            var resources = canvas.Cast<Transform>().Where(t => !new[] { "TrialMenus", "EncounterResult", "ExpeditionMenu", "BossPosture", "BossCue" }.Contains(t.name)).Select(t => t.gameObject).ToArray();
            var resourceArray = settings.FindProperty("gameplayHud"); resourceArray.arraySize = resources.Length;
            for (int i = 0; i < resources.Length; i++) { resourceArray.GetArrayElementAtIndex(i).objectReferenceValue = resources[i]; resources[i].SetActive(false); }
            settings.ApplyModifiedPropertiesWithoutUndo();
            canvas.GetComponentsInChildren<UnityEngine.UI.Slider>(true).Single(t => t.name == "BossPosture").gameObject.SetActive(false);
            canvas.GetComponentsInChildren<TextMeshProUGUI>(true).Single(t => t.name == "BossCue").gameObject.SetActive(false);
        }

        private static AudioClip CreateMusic()
        {
            const string path = "Assets/06_Audio/Music/GuildAmbience.wav";
            if (!File.Exists(path))
            {
                const int rate = 22050, samples = rate * 8;
                using (var file = new BinaryWriter(File.Create(path)))
                {
                    file.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); file.Write(36 + samples * 2);
                    file.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); file.Write(16);
                    file.Write((short)1); file.Write((short)1); file.Write(rate); file.Write(rate * 2); file.Write((short)2); file.Write((short)16);
                    file.Write(System.Text.Encoding.ASCII.GetBytes("data")); file.Write(samples * 2);
                    for (int i = 0; i < samples; i++)
                    {
                        float t = i / (float)rate;
                        float envelope = Mathf.Sin(Mathf.PI * i / samples);
                        float wave = Mathf.Sin(2 * Mathf.PI * 55 * t) + 0.35f * Mathf.Sin(2 * Mathf.PI * 82.5f * t);
                        file.Write((short)(wave * envelope * 6500));
                    }
                }
            }
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        [MenuItem("Contract Slayers/Validate Phase 4 (Edit Mode)")]
        public static void Validate() => ExpeditionRuleChecks.Run();
        internal static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
