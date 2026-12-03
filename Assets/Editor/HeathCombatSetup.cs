using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class HeathCombatSetup
    {
        public const string SummonPath = "Assets/02_Prefabs/Bosses/HeathPackling.prefab";
        internal const string StonesPath = "Assets/05_Art/Environment/Arenas/HeathChargeStones.fbx";
        private const string Art = "Assets/05_Art/Characters/HeathFang/";
        private const string EnvironmentMaterials = "Assets/03_Materials/Environment/";
        private const string StoneGroup = "Heath Charge Stones";
        private static readonly (Vector3 Position, float Yaw)[] StonePlacements =
        {
            (new Vector3(-10.7f, 0, 2.8f), 24), (new Vector3(10.8f, 0, 9.8f), -31),
            (new Vector3(7.8f, 0, -9.1f), -18), (new Vector3(-11.6f, 0, -11.5f), 40)
        };

        [MenuItem("Contract Slayers/Configure Heath Combat (Edit Mode)")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Heath combat setup requires Edit Mode.");
            var data = Load<BossCombatDefinition>(BeastSetup.DataPath);
            if (SceneManager.GetSceneByPath(BeastSetup.ArenaPath).isDirty)
                throw new InvalidOperationException("Save changes to Heath before configuring its charge stones.");

            var thorns = Model("HeathGroundThorns");
            var roots = Model("HeathTrappingRoots");
            var quill = Model("HeathQuill");
            var summon = AssetDatabase.LoadAssetAtPath<GameObject>(SummonPath);
            if (summon == null) CreateSummon();
            HeathPacklingSetup.Apply();
            summon = Load<GameObject>(SummonPath);
            data.Heath.SummonPrefab = summon.GetComponent<NetworkObject>();
            data.Heath.ThornModel = thorns;
            data.Heath.RootModel = roots;
            data.Heath.QuillModel = quill;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            ConfigurePhaseRootHitbox();
            PlaceStones();
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            Debug.Log("Heath combat assets configured: three hazard models, animated summon prefab, and four charge stones.");
        }

        private static GameObject Model(string name)
        {
            string path = Art + "Combat/" + name + ".fbx";
            if (AssetImporter.GetAtPath(path) is ModelImporter importer && (importer.importAnimation ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None))
            {
                importer.importAnimation = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }
            return Load<GameObject>(path);
        }

        private static void CreateSummon()
        {
            var previous = SceneManager.GetActiveScene();
            var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(stage);
            try
            {
                var root = new GameObject("HeathPackling") { layer = 2 };
                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.direction = 2;
                capsule.center = new Vector3(0, .42f, .07f);
                capsule.radius = .34f;
                capsule.height = 1.55f;
                var body = root.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                root.AddComponent<NetworkObject>().IsSpawnable = true;
                root.AddComponent<NetworkTransform>();
                var hitbox = new SerializedObject(root.AddComponent<MeleeHitbox>());
                hitbox.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies;
                hitbox.ApplyModifiedPropertiesWithoutUndo();

                root.AddComponent<EncounterSummon>();
                var asset = PrefabUtility.SaveAsPrefabAsset(root, SummonPath);
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(asset);
                AssetDatabase.SetLabels(asset, new[] { "FusionPrefab" });
                AssetDatabase.SaveAssetIfDirty(asset.GetComponent<NetworkObject>());
            }
            finally
            {
                EditorSceneManager.CloseScene(stage, true);
                SceneManager.SetActiveScene(previous);
            }
        }

        private static void ConfigurePhaseRootHitbox()
        {
            var asset = Load<GameObject>(BeastSetup.PrefabPath);
            var existing = new SerializedObject(asset.GetComponent<BossController>()).FindProperty("beastPhaseHitbox");
            if (existing.objectReferenceValue is MeleeHitbox hitbox &&
                asset.GetComponent<NetworkObject>().NetworkedBehaviours.Contains(hitbox)) return;

            var prefab = PrefabUtility.LoadPrefabContents(BeastSetup.PrefabPath);
            try
            {
                var existingOrigin = prefab.transform.Find("PhaseRootDamageOrigin");
                var origin = existingOrigin ? existingOrigin.gameObject : new GameObject("PhaseRootDamageOrigin");
                origin.transform.SetParent(prefab.transform, false);
                if (!origin.TryGetComponent<MeleeHitbox>(out var source)) source = origin.AddComponent<MeleeHitbox>();
                var hitboxData = new SerializedObject(source);
                hitboxData.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies;
                hitboxData.ApplyModifiedPropertiesWithoutUndo();
                var combat = new SerializedObject(prefab.GetComponent<BossController>());
                combat.FindProperty("beastPhaseHitbox").objectReferenceValue = source;
                combat.ApplyModifiedPropertiesWithoutUndo();
                asset = PrefabUtility.SaveAsPrefabAsset(prefab, BeastSetup.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            new Fusion.Editor.NetworkObjectBakerEditTime().Bake(asset);
            AssetDatabase.SaveAssetIfDirty(asset.GetComponent<NetworkObject>());
        }

        private static void PlaceStones()
        {
            var importer = AssetImporter.GetAtPath(StonesPath) as ModelImporter ??
                throw new InvalidOperationException("Missing model: " + StonesPath);
            var remaps = importer.GetExternalObjectMap();
            bool reimport = !importer.bakeAxisConversion || importer.importAnimation;
            importer.bakeAxisConversion = true;
            importer.importAnimation = false;
            foreach (string name in new[] { "MAT_EnvAshBasalt", "MAT_EnvAshStone", "MAT_EnvLightAshlar", "MAT_EnvMoss" })
            {
                var material = Load<Material>(EnvironmentMaterials + name + ".mat");
                var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
                if (remaps.TryGetValue(key, out var current) && current == material) continue;
                importer.AddRemap(key, material);
                reimport = true;
            }
            if (reimport) importer.SaveAndReimport();
            var models = Load<GameObject>(StonesPath).GetComponentsInChildren<MeshFilter>();

            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(BeastSetup.ArenaPath);
            bool alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(BeastSetup.ArenaPath, OpenSceneMode.Additive);
            try
            {
                if (scene.isDirty) throw new InvalidOperationException("Save changes to Heath before configuring its charge stones.");
                var group = scene.GetRootGameObjects().FirstOrDefault(root => root.name == StoneGroup);
                if (group == null)
                {
                    group = new GameObject(StoneGroup);
                    SceneManager.MoveGameObjectToScene(group, scene);
                }
                for (int i = 0; i < StonePlacements.Length; i++)
                {
                    string name = "Charge Stone " + (i + 1);
                    var existingRock = group.transform.Find(name);
                    var rock = existingRock ? existingRock.gameObject : new GameObject(name);
                    rock.transform.SetParent(group.transform, false);
                    rock.transform.SetLocalPositionAndRotation(StonePlacements[i].Position, Quaternion.Euler(0, StonePlacements[i].Yaw, 0));
                    string variant = "HeathOutcrop" + (i + 1);
                    var source = models.Single(model => model.name == variant);
                    if (!rock.TryGetComponent<MeshCollider>(out var collision)) collision = rock.AddComponent<MeshCollider>();
                    collision.convex = true;
                    collision.sharedMesh = models.Single(model => model.name == "UCX_" + variant).sharedMesh;
                    if (rock.TryGetComponent<CapsuleCollider>(out var capsule)) UnityEngine.Object.DestroyImmediate(capsule);
                    if (!rock.TryGetComponent<HeathChargeObstacle>(out _)) rock.AddComponent<HeathChargeObstacle>();

                    var existingMesh = rock.transform.Find("Rock Mesh");
                    var mesh = existingMesh ? existingMesh.gameObject : new GameObject("Rock Mesh");
                    mesh.transform.SetParent(rock.transform, false);
                    mesh.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    mesh.transform.localScale = Vector3.one;
                    if (!mesh.TryGetComponent<MeshFilter>(out var filter)) filter = mesh.AddComponent<MeshFilter>();
                    if (!mesh.TryGetComponent<MeshRenderer>(out var renderer)) renderer = mesh.AddComponent<MeshRenderer>();
                    filter.sharedMesh = source.sharedMesh;
                    renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
                }
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true);
                SceneManager.SetActiveScene(previous);
            }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);
    }
}
