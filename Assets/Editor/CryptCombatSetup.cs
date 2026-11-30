using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class CryptCombatSetup
    {
        internal const string Art = "Assets/05_Art/Characters/CryptExecutioner/Combat/";
        internal const string Prefabs = "Assets/02_Prefabs/Bosses/CryptCombat/";
        private const string Materials = "Assets/03_Materials/CryptCombat/";
        private static readonly string[] HandNames = { "GraspingHand1", "GraspingHand2", "GraspingHand3" };

        [MenuItem("Contract Slayers/Setup/Crypt echo model (Edit Mode)")]
        public static void RebuildEcho()
        {
            MonolithCombatSetup.RequireEditMode();
            var stage = EditorSceneManager.NewPreviewScene();
            try { MakeEcho(Load<Material>(Materials + "MAT_Crypt_Echo.mat"), stage); }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        [MenuItem("Contract Slayers/Setup/Crypt combat assets (Edit Mode)")]
        public static void Apply()
        {
            MonolithCombatSetup.RequireEditMode();
            AddFolder("Assets/02_Prefabs/Bosses", "CryptCombat");
            AddFolder("Assets/03_Materials", "CryptCombat");
            var palette = Palette();
            var data = Load<BossCombatDefinition>(FinalBossSetup.ExecutionerData);
            var stage = EditorSceneManager.NewPreviewScene();
            var root = PrefabUtility.LoadPrefabContents(FinalBossSetup.ExecutionerPrefab);
            try
            {
                var boss = root.GetComponent<BossController>();
                var source = new SerializedObject(root.GetComponent<BossVisuals>());
                var animator = (Animator)source.FindProperty("animator").objectReferenceValue;
                var attackLine = (LineRenderer)source.FindProperty("attackLine").objectReferenceValue;
                if (animator == null || attackLine == null) throw new InvalidOperationException("Crypt needs its existing model and warning material.");
                var body = animator.GetComponentsInChildren<Renderer>(false)
                    .Where(renderer => renderer is SkinnedMeshRenderer or MeshRenderer).ToArray();
                if (body.Length == 0) throw new InvalidOperationException("Crypt model has no live renderers.");
                var warning = attackLine.sharedMaterial;
                var echo = MakeEcho(palette["Echo"], stage);
                var soul = MakeProp("CondemnedSoul", stage, palette);
                var hands = HandNames.Select(name => MakeProp(name, stage, palette)).ToArray();
                var debris = MakeProp("BoneFragments", stage, palette);
                var circle = MakeProp("NecromanticCircle", stage, palette);
                MakeProp("SkeletonSwordWeapon", stage, palette);
                MakeProp("SkeletonAxeWeapon", stage, palette);
                data.Crypt.Skeletons = new[]
                {
                    MakeSkeleton("SkeletonSword", stage, palette, warning, 46, 3.35f, 11),
                    MakeSkeleton("SkeletonAxe", stage, palette, warning, 54, 3.05f, 13)
                };
                data.Crypt.Focus = MakeFocus(stage, palette, circle);
                EditorUtility.SetDirty(data);

                var hitboxes = new MeleeHitbox[CryptCombat.HazardCapacity];
                for (int i = 0; i < hitboxes.Length; i++)
                {
                    string name = "Crypt damage " + (i + 1);
                    var node = root.transform.Find(name)?.gameObject;
                    if (node == null) node = Child(root.transform, name);
                    hitboxes[i] = node.GetComponent<MeleeHitbox>() ?? node.AddComponent<MeleeHitbox>();
                    EnemyHitbox(hitboxes[i]);
                }
                var bossProperties = new SerializedObject(boss);
                bossProperties.FindProperty("cryptBody").objectReferenceValue = root.GetComponent<CapsuleCollider>();
                SetArray(bossProperties, "cryptHitboxes", hitboxes);
                bossProperties.ApplyModifiedPropertiesWithoutUndo();

                var markers = root.GetComponent<CryptMarkers>() ?? root.AddComponent<CryptMarkers>();
                var properties = new SerializedObject(markers);
                properties.FindProperty("boss").objectReferenceValue = boss;
                properties.FindProperty("warningMaterial").objectReferenceValue = warning;
                properties.FindProperty("echo").objectReferenceValue = echo;
                properties.FindProperty("soul").objectReferenceValue = soul;
                properties.FindProperty("debris").objectReferenceValue = debris;
                SetArray(properties, "body", body);
                SetArray(properties, "hands", hands);
                properties.ApplyModifiedPropertiesWithoutUndo();

                var asset = PrefabUtility.SaveAsPrefabAsset(root, FinalBossSetup.ExecutionerPrefab);
                if (asset == null) throw new InvalidOperationException("Could not save the Crypt boss prefab.");
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(asset);
                EditorUtility.SetDirty(asset.GetComponent<NetworkObject>());
                AssetDatabase.SaveAssetIfDirty(asset.GetComponent<NetworkObject>());
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
                EditorSceneManager.ClosePreviewScene(stage);
            }
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            AssetDatabase.SaveAssetIfDirty(data);
            Debug.Log("Crypt combat assets configured in Edit Mode.");
        }

        private static Dictionary<string, Material> Palette()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader missing.");
            var colors = new (string Name, Color Color, float Metal)[]
            {
                ("Bone", new Color(.65f,.54f,.40f), 0), ("Ivory", new Color(.83f,.75f,.55f), 0),
                ("Iron", new Color(.24f,.27f,.32f), .5f), ("Patina", new Color(.45f,.28f,.16f), .35f),
                ("Slate", new Color(.24f,.22f,.30f), 0), ("Bronze", new Color(.62f,.46f,.22f), .45f),
                ("Soul", new Color(.30f,.83f,.69f), 0), ("Amethyst", new Color(.61f,.32f,.79f), .22f),
                ("Socket", new Color(.14f,.09f,.15f), 0), ("Echo", new Color(.23f,.74f,.83f), .16f)
            };
            var palette = new Dictionary<string, Material>();
            foreach (var entry in colors)
            {
                string path = Materials + "MAT_Crypt_" + entry.Name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    material.SetColor("_BaseColor", entry.Color);
                    material.SetFloat("_Metallic", entry.Metal);
                    material.SetFloat("_Smoothness", .28f);
                    AssetDatabase.CreateAsset(material, path);
                }
                palette.Add(entry.Name, material);
            }
            return palette;
        }

        private static GameObject MakeProp(string name, Scene stage, Dictionary<string, Material> palette)
        {
            var root = InStage(name, stage);
            AddModel(root, name, stage, palette);
            return Save(root);
        }

        private static NetworkObject MakeSkeleton(string name, Scene stage, Dictionary<string, Material> palette,
            Material warning, float health, float speed, float damage)
        {
            var root = InStage(name, stage);
            AddNetwork(root);
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.up * .86f; capsule.radius = .32f; capsule.height = 1.72f;
            var model = AddModel(root, name, stage, palette);
            CombineSkeleton(root, model);
            var summon = root.AddComponent<EncounterSummon>();
            EnemyHitbox(root.GetComponent<MeleeHitbox>());
            var marker = Child(root.transform, "Strike warning").AddComponent<LineRenderer>();
            marker.sharedMaterial = warning;
            marker.useWorldSpace = true;
            marker.widthMultiplier = .055f;
            marker.startColor = marker.endColor = new Color(1, .61f, .32f);
            marker.positionCount = 19;
            marker.shadowCastingMode = ShadowCastingMode.Off;
            marker.enabled = false;
            var properties = new SerializedObject(summon);
            properties.FindProperty("maxHealth").floatValue = health;
            properties.FindProperty("moveSpeed").floatValue = speed;
            properties.FindProperty("warning").objectReferenceValue = marker;
            var attack = properties.FindProperty("attack");
            attack.FindPropertyRelative("Damage").floatValue = damage;
            attack.FindPropertyRelative("Timing").FindPropertyRelative("Windup").floatValue = .82f;
            properties.ApplyModifiedPropertiesWithoutUndo();
            return SaveNetwork(root);
        }

        private static void CombineSkeleton(GameObject root, GameObject model)
        {
            var batches = new Dictionary<Material, List<CombineInstance>>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < filter.sharedMesh.subMeshCount; i++)
                {
                    var material = materials[i];
                    if (!batches.TryGetValue(material, out var batch))
                        batches.Add(material, batch = new List<CombineInstance>());
                    batch.Add(new CombineInstance
                    {
                        mesh = filter.sharedMesh, subMeshIndex = i,
                        transform = root.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix
                    });
                }
            }
            foreach (var entry in batches)
            {
                var node = Child(root.transform, entry.Key.name);
                var mesh = new Mesh { name = root.name + "_" + entry.Key.name };
                mesh.CombineMeshes(entry.Value.ToArray(), true, true);
                node.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh);
                node.AddComponent<MeshRenderer>().sharedMaterial = entry.Key;
            }
            UnityEngine.Object.DestroyImmediate(model);
        }

        private static NetworkObject MakeFocus(Scene stage, Dictionary<string, Material> palette, GameObject circle)
        {
            var root = InStage("NecromanticFocus", stage);
            AddNetwork(root);
            var box = root.AddComponent<BoxCollider>();
            box.center = Vector3.up * .76f; box.size = new Vector3(1.24f, 1.48f, 1.24f);
            var focus = root.AddComponent<EncounterFocus>();
            AddModel(root, root.name, stage, palette);
            var ring = (GameObject)PrefabUtility.InstantiatePrefab(circle, stage);
            ring.transform.SetParent(root.transform, false);
            var properties = new SerializedObject(focus);
            properties.FindProperty("circle").objectReferenceValue = ring.transform;
            properties.ApplyModifiedPropertiesWithoutUndo();
            return SaveNetwork(root);
        }

        private static GameObject MakeEcho(Material material, Scene stage)
        {
            var root = InStage("ExecutionerEcho", stage);
            var original = Load<GameObject>(FinalBossSetup.ExecutionerPrefab);
            var visuals = new SerializedObject(original.GetComponent<BossVisuals>());
            var source = (Animator)visuals.FindProperty("animator").objectReferenceValue;
            var rig = UnityEngine.Object.Instantiate(source.gameObject, root.transform, false);
            rig.name = source.name;
            var local = original.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
            rig.transform.SetLocalPositionAndRotation(local.GetPosition(), local.rotation);
            rig.transform.localScale = local.lossyScale;

            var animator = rig.GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            animator.Rebind();
            animator.Play("Base Layer.Slash2", 0, .34f);
            animator.Update(0);
            // Keep the posed bones and original skinning so armor and weapon stay aligned.
            UnityEngine.Object.DestroyImmediate(animator);
            foreach (var renderer in rig.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            return Save(root);
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            string path = Prefabs + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            return existing;
        }

        private static GameObject AddModel(GameObject root, string name, Scene stage, Dictionary<string, Material> palette)
        {
            string path = Art + name + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException("Missing Crypt FBX: " + path);
            if (importer.importAnimation)
            {
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), stage);
            instance.transform.SetParent(root.transform, false);
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(material =>
                {
                    string key = material.name.Replace("MAT_Crypt_", "");
                    return palette[key];
                }).ToArray();
            return instance;
        }

        private static void EnemyHitbox(MeleeHitbox hitbox)
        {
            var properties = new SerializedObject(hitbox);
            properties.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies;
            properties.FindProperty("collisionMask").intValue = 5;
            properties.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddNetwork(GameObject root)
        {
            root.AddComponent<NetworkObject>().IsSpawnable = true;
            root.AddComponent<NetworkTransform>();
        }

        private static NetworkObject SaveNetwork(GameObject root)
        {
            var asset = Save(root);
            new Fusion.Editor.NetworkObjectBakerEditTime().Bake(asset);
            AssetDatabase.SetLabels(asset, new[] { "FusionPrefab" });
            var network = asset.GetComponent<NetworkObject>();
            EditorUtility.SetDirty(network);
            AssetDatabase.SaveAssetIfDirty(network);
            return network;
        }

        private static GameObject Save(GameObject root) =>
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + root.name + ".prefab") ??
            throw new InvalidOperationException("Could not save Crypt prefab: " + root.name);

        private static void AddFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static GameObject Child(Transform parent, string name)
        {
            var node = InStage(name, parent.gameObject.scene);
            node.transform.SetParent(parent, false);
            return node;
        }

        private static GameObject InStage(string name, Scene stage)
        {
            var node = new GameObject(name);
            SceneManager.MoveGameObjectToScene(node, stage);
            return node;
        }

        private static void SetArray(SerializedObject properties, string key, UnityEngine.Object[] values)
        {
            var array = properties.FindProperty(key);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        internal static T Load<T>(string path) where T : UnityEngine.Object => MonolithCombatSetup.Load<T>(path);
    }
}
