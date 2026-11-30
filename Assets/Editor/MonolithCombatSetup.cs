using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class MonolithCombatSetup
    {
        private const string Art = "Assets/05_Art/Characters/MonolithSentinel/Combat/";
        private const string Prefabs = "Assets/02_Prefabs/Bosses/MonolithCombat/";
        private const string Vfx = "Assets/08_VFX/MonolithSentinel/";
        private static readonly string[] Models = { "ThrownMonolith", "MonolithRisingRock", "MonolithFracture", "MonolithArmor", "MonolithDebris" };

        [MenuItem("Contract Slayers/Setup/Monolith combat assets (Edit Mode)")]
        public static void Apply()
        {
            RequireEditMode();
            var data = Load<BossCombatDefinition>(GuardianSetup.DataPath);
            var stone = Load<Material>("Assets/05_Art/Bosses/Presentation/MAT_UI_SentinelStone.mat");
            var slate = Load<Material>("Assets/05_Art/Bosses/Presentation/MAT_UI_SentinelSlate.mat");
            var mineral = Load<Material>("Assets/03_Materials/MVP/MutedGold.mat");
            var palette = new[] { stone, slate, mineral };
            if (!AssetDatabase.IsValidFolder(Prefabs.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/02_Prefabs/Bosses", "MonolithCombat");
            string[] names = Models.Concat(new[] { "MonolithFragmentGolem", "MonolithPillar1", "MonolithPillar2", "MonolithPillar3" }).ToArray();
            var imported = names.ToDictionary(name => name, ImportModel);

            var stage = EditorSceneManager.NewPreviewScene();
            var props = new GameObject[Models.Length];
            try
            {
                for (int i = 0; i < Models.Length; i++)
                {
                    string name = Models[i];
                    var root = InStage(name, stage);
                    AddModel(imported[name], root.transform, stage, palette);
                    props[i] = Save(root, name);
                }
                data.Monolith.Pillars = Enumerable.Range(1, 3)
                    .Select(index => MakePillar(index, imported, props[4], stage, palette)).ToArray();
                data.Monolith.FragmentPrefab = MakeGolem(imported["MonolithFragmentGolem"], stage, palette);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }

            var bossRoot = PrefabUtility.LoadPrefabContents(GuardianSetup.PrefabPath);
            try
            {
                var boss = bossRoot.GetComponent<BossController>();
                var core = bossRoot.transform.Find("Core Hurtbox");
                if (core == null)
                {
                    var node = InStage("Core Hurtbox", bossRoot.scene);
                    node.layer = 2;
                    node.transform.SetParent(bossRoot.transform, false);
                    node.AddComponent<BoxCollider>();
                    core = node.transform;
                }
                var weak = core.GetComponent<BoxCollider>();
                weak.center = new Vector3(0, 2.31f, 1.48f);
                weak.size = new Vector3(.82f, .93f, .76f);
                weak.isTrigger = true;
                weak.enabled = false;
                SetReferences(boss, ("monolithCore", weak));

                var markers = bossRoot.GetComponent<MonolithMarkers>() ?? bossRoot.AddComponent<MonolithMarkers>();
                var guardian = new SerializedObject(bossRoot.GetComponent<GuardianVisuals>());
                Transform Anchor(string field) => (Transform)guardian.FindProperty(field).objectReferenceValue;
                Transform Piece(string field, string name) =>
                    Anchor(field).GetComponentsInChildren<Transform>(true).Single(piece => piece.name == name);
                SetReferences(markers, ("boss", boss), ("signal", Load<Material>(Vfx + "MonolithBoundary.mat")),
                    ("projectilePrefab", props[0]), ("granitePrefab", props[1]), ("fracturePrefab", props[2]),
                    ("armorPrefab", props[3]), ("debrisPrefab", props[4]),
                    ("rigPrefab", Load<GameObject>(Vfx + "MonolithVfx.prefab").GetComponent<MonolithVfxRig>()),
                    ("body", Anchor("body")), ("coreAnchor", ((Renderer)guardian.FindProperty("core").objectReferenceValue).transform),
                    ("leftFist", Piece("leftArm", "StoneFist")), ("rightFist", Piece("rightArm", "StoneFist")),
                    ("leftFoot", Piece("leftLeg", "Foot")), ("rightFoot", Piece("rightLeg", "Foot")));
                if (PrefabUtility.SaveAsPrefabAsset(bossRoot, GuardianSetup.PrefabPath) == null)
                    throw new InvalidOperationException("Could not save the Monolith boss prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(bossRoot); }

            // The tell on the granite fist supports parry. Terrain follow-ups use their own defense flags.
            data.Punch.Parryable = true;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            Debug.Log("Monolith combat assets linked: nine imported models, three network pillars, returning golem and chest hurtbox.");
        }

        private static NetworkObject MakePillar(int index, System.Collections.Generic.Dictionary<string, GameObject> models,
            GameObject debris, Scene stage, Material[] palette)
        {
            string name = "MonolithPillar" + index;
            var root = InStage(name, stage);
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.32f, 3.36f + .12f * (index - 1), 1.24f);
            collider.center = new Vector3(.08f, collider.size.y * .5f, .01f);
            var standing = AddModel(models[name], root.transform, stage, palette);
            var remains = (GameObject)PrefabUtility.InstantiatePrefab(debris, stage);
            remains.name = "Broken Stone";
            remains.transform.SetParent(root.transform, false);
            remains.SetActive(false);
            AddNetworkObject(root);
            SetReferences(root.AddComponent<EncounterObstacle>(), ("solid", collider), ("standing", standing), ("debris", remains));
            return SaveNetwork(root, name);
        }

        private static NetworkObject MakeGolem(GameObject model, Scene stage, Material[] palette)
        {
            var root = InStage("MonolithFragmentGolem", stage);
            root.layer = 2;
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = .39f;
            capsule.height = 1.2f;
            capsule.center = Vector3.up * .6f;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var visual = AddModel(model, root.transform, stage, palette);
            AddNetworkObject(root);
            var hitbox = new SerializedObject(root.AddComponent<MeleeHitbox>());
            hitbox.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies;
            hitbox.ApplyModifiedPropertiesWithoutUndo();
            var summon = new SerializedObject(root.AddComponent<EncounterSummon>());
            summon.FindProperty("returnsToOwner").boolValue = true;
            summon.FindProperty("visualBody").objectReferenceValue = visual.GetComponentInChildren<MeshRenderer>();
            summon.FindProperty("maxHealth").floatValue = 38;
            summon.FindProperty("moveSpeed").floatValue = 2.3f;
            summon.ApplyModifiedPropertiesWithoutUndo();
            return SaveNetwork(root, root.name);
        }

        private static GameObject ImportModel(string name)
        {
            var path = Art + name + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter ??
                throw new InvalidOperationException("Missing Blender FBX: " + path);
            if (importer.importAnimation || importer.animationType != ModelImporterAnimationType.None)
            {
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.SaveAndReimport();
            }
            return Load<GameObject>(path);
        }

        private static GameObject AddModel(GameObject model, Transform parent, Scene stage, Material[] palette)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, stage);
            instance.transform.SetParent(parent, false);
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(source =>
                    source != null && source.name.IndexOf("mineral", StringComparison.OrdinalIgnoreCase) >= 0 ? palette[2] :
                    source != null && source.name.IndexOf("slate", StringComparison.OrdinalIgnoreCase) >= 0 ? palette[1] : palette[0]).ToArray();
            return instance;
        }

        private static void AddNetworkObject(GameObject root)
        {
            root.AddComponent<NetworkObject>().IsSpawnable = true;
            root.AddComponent<NetworkTransform>();
        }

        private static NetworkObject SaveNetwork(GameObject root, string name)
        {
            var asset = Save(root, name);
            new Fusion.Editor.NetworkObjectBakerEditTime().Bake(asset);
            AssetDatabase.SetLabels(asset, new[] { "FusionPrefab" });
            var obj = asset.GetComponent<NetworkObject>();
            AssetDatabase.SaveAssetIfDirty(obj);
            return obj;
        }

        private static GameObject Save(GameObject root, string name) =>
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + name + ".prefab") ??
            throw new InvalidOperationException("Could not save prefab: " + name);

        private static GameObject InStage(string name, Scene stage)
        {
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, stage);
            return root;
        }

        private static void SetReferences(UnityEngine.Object target, params (string Name, UnityEngine.Object Value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach (var field in fields) serialized.FindProperty(field.Name).objectReferenceValue = field.Value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);

        internal static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || NetworkRunner.Instances.Any())
                throw new InvalidOperationException("Monolith combat authoring requires Edit Mode with no runners.");
        }
    }
}
