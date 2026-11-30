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
        private const string Art = "Assets/05_Art/Characters/HeathFang/";
        private const string StoneGroup = "Heath Charge Stones";
        private static readonly Vector3[] StonePositions =
        {
            new Vector3(-7.5f, 0, 1.5f), new Vector3(8, 0, 6.5f),
            new Vector3(5, 0, -8.5f), new Vector3(-9.5f, 0, -10)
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
            var packling = Model("HeathPackling");
            var bone = Load<Material>("Assets/03_Materials/MVP/MutedGold.mat");
            var bark = Load<Material>("Assets/03_Materials/Environment/MAT_EnvHeatherDark.mat");
            var summonMaterial = Load<Material>("Assets/03_Materials/Bosses/AshIron.mat");
            var signal = Load<Material>("Assets/03_Materials/Bosses/AshSignal.mat");
            var stone = Load<Material>("Assets/03_Materials/Environment/MAT_EnvAshStone.mat");
            var rockMesh = Load<Mesh>(Art + "LowPolyMass.asset");

            var summon = AssetDatabase.LoadAssetAtPath<GameObject>(SummonPath);
            if (summon == null) summon = CreateSummon(packling, summonMaterial, signal);
            data.Heath.SummonPrefab = summon.GetComponent<NetworkObject>();
            data.Heath.ThornModel = thorns;
            data.Heath.RootModel = roots;
            data.Heath.QuillModel = quill;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            var boss = PrefabUtility.LoadPrefabContents(BeastSetup.PrefabPath);
            try
            {
                var visuals = new SerializedObject(boss.GetComponent<BeastVisuals>());
                visuals.FindProperty("thornMaterial").objectReferenceValue = bone;
                visuals.FindProperty("rootMaterial").objectReferenceValue = bark;
                if (visuals.ApplyModifiedPropertiesWithoutUndo()) PrefabUtility.SaveAsPrefabAsset(boss, BeastSetup.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(boss); }
            PlaceStones(rockMesh, stone);
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            Debug.Log("Heath combat assets configured: four static models, baked summon prefab, and four charge stones.");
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

        private static GameObject CreateSummon(GameObject packling, Material material, Material signal)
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

                var model = (GameObject)PrefabUtility.InstantiatePrefab(packling, stage);
                model.transform.SetParent(root.transform, false);
                foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
                var indicator = new GameObject("Attack Arc");
                indicator.transform.SetParent(root.transform, false);
                var line = indicator.AddComponent<LineRenderer>();
                line.sharedMaterial = signal;
                line.useWorldSpace = true;
                line.positionCount = 19;
                line.widthMultiplier = .065f;
                line.startColor = line.endColor = new Color(1, .85f, .33f);
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.enabled = false;
                var settings = new SerializedObject(root.AddComponent<EncounterSummon>());
                settings.FindProperty("warning").objectReferenceValue = line;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var asset = PrefabUtility.SaveAsPrefabAsset(root, SummonPath);
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(asset);
                AssetDatabase.SetLabels(asset, new[] { "FusionPrefab" });
                AssetDatabase.SaveAssetIfDirty(asset.GetComponent<NetworkObject>());
                return asset;
            }
            finally
            {
                EditorSceneManager.CloseScene(stage, true);
                SceneManager.SetActiveScene(previous);
            }
        }

        private static void PlaceStones(Mesh rockMesh, Material material)
        {
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(BeastSetup.ArenaPath);
            bool alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(BeastSetup.ArenaPath, OpenSceneMode.Additive);
            try
            {
                if (scene.GetRootGameObjects().Any(root => root.name == StoneGroup)) return;
                var group = new GameObject(StoneGroup);
                SceneManager.MoveGameObjectToScene(group, scene);
                for (int i = 0; i < StonePositions.Length; i++)
                {
                    var rock = new GameObject("Charge Stone " + (i + 1));
                    rock.transform.SetParent(group.transform, false);
                    rock.transform.localPosition = StonePositions[i];
                    var capsule = rock.AddComponent<CapsuleCollider>();
                    capsule.radius = 1.19f;
                    capsule.height = 2.55f;
                    capsule.center = Vector3.up * 1.275f;
                    rock.AddComponent<HeathChargeObstacle>();
                    var mesh = new GameObject("Rock Mesh");
                    mesh.transform.SetParent(rock.transform, false);
                    mesh.transform.localPosition = Vector3.up * 1.12f;
                    mesh.transform.localRotation = Quaternion.Euler(0, 33 * i, 0);
                    mesh.transform.localScale = Vector3.Scale(new Vector3(2.75f, 2.35f, 2.75f),
                        new Vector3(1 / rockMesh.bounds.size.x, 1 / rockMesh.bounds.size.y, 1 / rockMesh.bounds.size.z));
                    mesh.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                    mesh.AddComponent<MeshRenderer>().sharedMaterial = material;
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
