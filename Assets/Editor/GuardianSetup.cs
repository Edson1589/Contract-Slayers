using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class GuardianSetup
    {
        public const string ArenaPath = "Assets/00_Scenes/Arenas/Ruins.unity";
        public const string PrefabPath = "Assets/02_Prefabs/Bosses/MonolithSentinel.prefab";
        public const string DataPath = "Assets/09_Data/Bosses/MonolithSentinelCombat.asset";
        public const string BossPath = "Assets/09_Data/Bosses/MonolithSentinel.asset";
        public const string RuinsPath = "Assets/02_Prefabs/Environment/ModularRuins.prefab";
        private const string ArtPath = "Assets/05_Art/Environment/ModularRuins";

        [MenuItem("Contract Slayers/Configure Phase 10 Monolith Encounter")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Monolith setup is edit-mode only.");
            Require(!SceneManager.GetSceneByPath(ArenaPath).isLoaded && !SceneManager.GetSceneByPath(ExpeditionSetup.ArenaPath).isLoaded,
                "Close the two ruins arenas before authoring their saved content.");
            var previous = SceneManager.GetActiveScene();
            Directory.CreateDirectory(ArtPath); Directory.CreateDirectory("Assets/02_Prefabs/Environment"); AssetDatabase.Refresh();
            var boss = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossPath);
            if (boss == null)
            {
                boss = ScriptableObject.CreateInstance<BossDefinition>(); boss.DisplayName = "Centinela del Monolito";
                boss.MaxHealth = 1250; boss.MaxPosture = 130; AssetDatabase.CreateAsset(boss, BossPath);
            }
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<BossCombatDefinition>(); data.Boss = boss; data.Family = BossFamily.Guardian;
                data.DetectionRange = 60; data.MoveSpeed = 2.1f; data.TurnSpeed = 115; data.PreferredDistance = 3.1f;
                data.BodyRadius = 1.15f; data.BodyHalfLength = 0; AssetDatabase.CreateAsset(data, DataPath);
            }
            var staging = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(staging);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(RuinsPath) == null) CreateRuinsBase();
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) CreateSentinel(data);
            }
            finally { EditorSceneManager.CloseScene(staging, true); SceneManager.SetActiveScene(previous); }
            CreateArena(); UpgradeAshArena();
            for (int difficulty = 0; difficulty < 2; difficulty++)
            {
                var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>("Assets/09_Data/Contracts/" + CampaignRules.ContractId(3, difficulty) + ".asset");
                Require(contract != null, "Phase 8 contract catalog is required.");
                contract.Boss = boss; contract.EncounterPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(PrefabPath);
                contract.ArenaScenePath = ArenaPath; contract.ArenaDisplayName = "Ruinas del Monolito"; EditorUtility.SetDirty(contract);
            }
            Require(EditorBuildSettings.scenes.Any(s => s.path == ArenaPath && s.enabled), "The existing ruins entry must be enabled.");
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable(); AssetDatabase.SaveAssets();
            Debug.Log("Phase 10 authored: shared modular ruins, Sentinel prefab and III Normal/Difficult. No runner, build or personal profile used.");
        }

        private static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/MVP/" + name + ".mat");
        private static Transform Child(string name, Transform parent, Vector3 position)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = position; return t;
        }
        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, string material, bool collision = true)
        {
            var shape = ShapeGenerator.GenerateCube(PivotLocation.Center, size); shape.name = name;
            shape.transform.SetParent(parent, false); shape.transform.localPosition = position;
            shape.GetComponent<Renderer>().sharedMaterial = Mat(material);
            if (collision) { if (shape.GetComponent<BoxCollider>() == null) shape.gameObject.AddComponent<BoxCollider>(); }
            else { foreach (var c in shape.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c); shape.gameObject.layer = 2; }
            // Persist meshes explicitly so closing the staging scene cannot discard prefab geometry.
            string path = ArtPath + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = UnityEngine.Object.Instantiate(shape.GetComponent<MeshFilter>().sharedMesh); mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
            }
            shape.GetComponent<MeshFilter>().sharedMesh = mesh;
            return shape.gameObject;
        }
        private static void CreateRuinsBase()
        {
            var root = new GameObject("ModularRuins").transform;
            try
            {
                foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
                    Box("Sector" + x + "_" + z, root, new Vector3(x * 8, -.5f, z * 8), new Vector3(16, 1, 16), "AshStone");
                Box("NorthBoundary", root, new Vector3(0, 1, 16), new Vector3(33, 2, 1), "DarkIron");
                Box("SouthBoundary", root, new Vector3(0, 1, -16), new Vector3(33, 2, 1), "DarkIron");
                Box("WestBoundary", root, new Vector3(-16, 1, 0), new Vector3(1, 2, 32), "DarkIron");
                Box("EastBoundary", root, new Vector3(16, 1, 0), new Vector3(1, 2, 32), "DarkIron");
                Box("SectorAxisX", root, new Vector3(0, .025f, 0), new Vector3(.12f, .025f, 29), "MutedGold", false);
                Box("SectorAxisZ", root, new Vector3(0, .025f, 0), new Vector3(29, .025f, .12f), "MutedGold", false);
                for (int i = 0; i < 4; i++)
                {
                    int side = i % 2 == 0 ? -1 : 1; float z = i < 2 ? -5 : 9;
                    Box("RuinedButtress" + i, root, new Vector3(side * 14.5f, .65f, z), new Vector3(1, 1.3f, 1.5f), "DarkIron");
                    for (int mark = 0; mark <= i; mark++)
                        Box("SectorRune" + i + "_" + mark, root, new Vector3(side * (12.4f + mark * .4f), .04f, z), new Vector3(.16f, .035f, .75f), "MutedGold", false);
                }
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, RuinsPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }
        private static Transform Part(string name, Transform parent, Vector3 position, Vector3 size, string material)
        {
            var t = Child(name, parent, position); t.localScale = size; t.gameObject.layer = 2;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/05_Art/Characters/HeathFang/LowPolyMass.asset");
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Mat(material); return t;
        }
        private static LineRenderer Line(string name, Transform root)
        {
            var line = Child(name, root, Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/Bosses/AshSignal.mat");
            line.useWorldSpace = true; line.widthMultiplier = .09f; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.enabled = false; return line;
        }
        private static TextMeshPro Label(Transform parent, string text, Vector3 position, float size)
        {
            var label = Child("StateCue", parent, position).gameObject.AddComponent<TextMeshPro>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            label.fontSize = size; label.alignment = TextAlignmentOptions.Center; label.rectTransform.sizeDelta = new Vector2(16, 1.5f); label.text = text; return label;
        }
        private static void Enemy(MeleeHitbox box)
        {
            var settings = new SerializedObject(box); settings.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies; settings.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void CreateSentinel(BossCombatDefinition data)
        {
            var root = new GameObject("MonolithSentinel") { layer = 2 };
            try
            {
                root.AddComponent<NetworkObject>(); root.AddComponent<NetworkTransform>();
                var capsule = root.AddComponent<CapsuleCollider>(); capsule.center = Vector3.up * 2.4f; capsule.height = 4.8f; capsule.radius = data.BodyRadius;
                var rigidbody = root.AddComponent<Rigidbody>(); rigidbody.isKinematic = true; rigidbody.useGravity = false;
                var body = Child("GuardianVisualRoot", root.transform, Vector3.zero);
                Part("Torso", body, new Vector3(0, 2.9f, 0), new Vector3(3.2f, 3.2f, 2.1f), "AshStone");
                Part("ShoulderMantle", body, new Vector3(0, 3.65f, 0), new Vector3(4.6f, 1.7f, 2.3f), "DarkIron");
                Part("Head", body, new Vector3(0, 4.5f, 0), new Vector3(1.3f, 1.4f, 1.4f), "AshStone");
                Part("Visor", body, new Vector3(0, 4.55f, .65f), new Vector3(.85f, .22f, .25f), "MutedGold");
                Part("Waist", body, new Vector3(0, 1.5f, 0), new Vector3(2.2f, 1.1f, 1.6f), "DarkIron");
                var arms = new Transform[2]; var legs = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    arms[i] = Child("ArmPivot" + i, body, new Vector3(side * 1.7f, 3.6f, 0));
                    Part("UpperArm", arms[i], new Vector3(0, -.6f, 0), new Vector3(1.2f, 1.8f, 1.3f), "AshStone");
                    Part("StoneFist", arms[i], new Vector3(0, -1.6f, .25f), new Vector3(1.6f, 1.6f, 1.8f), "DarkIron");
                    legs[i] = Child("LegPivot" + i, body, new Vector3(side * .65f, 1.5f, 0));
                    Part("Shin", legs[i], new Vector3(0, -.6f, 0), new Vector3(1.15f, 1.6f, 1.2f), "AshStone");
                    Part("Foot", legs[i], new Vector3(0, -1.3f, .25f), new Vector3(1.4f, .45f, 1.8f), "DarkIron");
                }
                var core = Part("Core", body, new Vector3(0, 2.55f, 1), new Vector3(1.2f, 1.35f, .35f), "MutedGold");
                var cover = Child("CoreCoverPivot", body, new Vector3(0, 2.55f, 1.2f));
                Part("CoreShutter", cover, Vector3.zero, new Vector3(1.4f, 1.5f, .3f), "DarkIron");
                var hitbox = root.AddComponent<MeleeHitbox>(); Enemy(hitbox);
                var secondary = Child("AreaDamageOrigin", root.transform, Vector3.zero).gameObject.AddComponent<MeleeHitbox>(); Enemy(secondary);
                var controller = root.AddComponent<BossController>();
                TrialSetup.Set(controller, "definition", data); TrialSetup.Set(controller, "hitbox", hitbox); TrialSetup.Set(controller, "ashHitbox", secondary);
                TrialSetup.Set(controller, "lockPoint", Child("LockPoint", body, new Vector3(0, 2.6f, .4f)));
                var visual = root.AddComponent<GuardianVisuals>(); TrialSetup.Set(visual, "boss", controller); TrialSetup.Set(visual, "body", body);
                TrialSetup.Set(visual, "leftArm", arms[0]); TrialSetup.Set(visual, "rightArm", arms[1]);
                TrialSetup.Set(visual, "leftLeg", legs[0]); TrialSetup.Set(visual, "rightLeg", legs[1]);
                TrialSetup.Set(visual, "core", core.GetComponent<Renderer>()); TrialSetup.Set(visual, "coreCover", cover);
                TrialSetup.Set(visual, "warning", Line("AttackBoundary", root.transform)); TrialSetup.Set(visual, "innerFront", Line("InnerWaveFront", root.transform));
                TrialSetup.Set(visual, "cue", Label(root.transform, "CENTINELA DEL MONOLITO", new Vector3(0, 5.7f, 0), 2.1f));
                var audio = root.AddComponent<AudioSource>(); audio.playOnAwake = false; audio.volume = .35f; audio.spatialBlend = .4f; audio.maxDistance = 50;
                TrialSetup.Set(visual, "audioSource", audio);
                foreach (var pair in new[] { new[] { "windupCue", "Thrust" }, new[] { "waveCue", "Overhead" }, new[] { "impactCue", "Impact" }, new[] { "breakCue", "Break" } })
                    TrialSetup.Set(visual, pair[0], AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/06_Audio/SFX/AshGuardian/" + pair[1] + ".wav"));
                root.AddComponent<SessionAudioVolume>(); root.GetComponent<NetworkObject>().IsSpawnable = true;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                // Fusion sort keys require a persistent GlobalObjectId, unavailable in the unsaved staging scene.
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(prefab);
                AssetDatabase.SetLabels(prefab, new[] { "FusionPrefab" });
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void CreateArena()
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene); var existing = scene.GetRootGameObjects();
                if (existing.Any(r => r.GetComponent<ExpeditionScene>() != null)) return;
                Require(existing.All(r => r.name == "Main Camera" || r.name == "Directional Light"), "Merge non-template ruins content explicitly.");
                foreach (var item in existing) UnityEngine.Object.DestroyImmediate(item);
                var geometry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RuinsPath), scene);
                geometry.transform.localScale = Vector3.one * 1.4f;
                var root = new GameObject("MonolithArenaContext").transform; var context = root.gameObject.AddComponent<ExpeditionScene>();
                context.HunterSpawn = Child("HunterSpawn", root, new Vector3(0, .15f, -19));
                context.BossSpawn = Child("MonolithSpawn", root, new Vector3(0, 0, 4)); context.BossSpawn.localRotation = Quaternion.Euler(0, 180, 0);
                context.Threshold = Child("EncounterThreshold", root, new Vector3(0, 1.5f, -14)).gameObject.AddComponent<BoxCollider>();
                context.Threshold.size = new Vector3(43.4f, 3, 1); context.Threshold.isTrigger = true;
                context.ArenaGate = Child("ArenaGate", root, new Vector3(0, 1.5f, -15.2f)).gameObject.AddComponent<BoxCollider>();
                context.ArenaGate.size = new Vector3(43.4f, 3, .3f); context.ArenaGate.enabled = false;
                Box("MonolithEntryStripe", root, new Vector3(0, .04f, -14), new Vector3(43, .04f, .25f), "MutedGold", false);
                foreach (int side in new[] { -1, 1 }) Box("MonolithEntryPost" + side, root, new Vector3(side * 6, 1.5f, -14), new Vector3(.5f, 3, .5f), "DarkIron");
                Label(root, "CENTINELA DEL MONOLITO\nCruza el umbral", new Vector3(0, 3.8f, -14), 3).transform.rotation = Quaternion.Euler(0, 180, 0);
                var light = Child("RuinsSun", root, Vector3.zero).gameObject.AddComponent<Light>(); light.type = LightType.Directional;
                light.intensity = 1.5f; light.color = new Color(.9f, .94f, 1); light.transform.rotation = Quaternion.Euler(55, -30, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.5f, .52f, .58f);
                var camera = Child("ArenaPreviewCamera", root, new Vector3(30, 34, -38)).gameObject.AddComponent<Camera>();
                camera.transform.LookAt(Vector3.zero); camera.enabled = false;
                Require(EditorSceneManager.SaveScene(scene), "Could not save the ruins arena.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(previous); }
        }
        private static void UpgradeAshArena()
        {
            var previous = SceneManager.GetActiveScene(); var scene = EditorSceneManager.OpenScene(ExpeditionSetup.ArenaPath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects(); if (roots.Any(r => r.name == "ModularRuins")) return;
                var old = roots.Single(r => r.name == "ArenaGeometry");
                Require(old.transform.Cast<Transform>().All(t => new[] { "ArenaFloor", "NorthBoundary", "SouthBoundary", "WestBoundary", "EastBoundary",
                    "BrokenPillarA", "BrokenPillarB", "LowObstacle", "WalkableRamp", "TargetPlinth" }.Contains(t.name)), "Preserve unfamiliar arena geometry.");
                UnityEngine.Object.DestroyImmediate(old);
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RuinsPath), scene);
                Require(EditorSceneManager.SaveScene(scene), "Could not save the Guardian ruins variant.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(previous); }
        }
        private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
