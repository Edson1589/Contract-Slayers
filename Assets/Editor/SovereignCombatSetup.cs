using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class SovereignCombatSetup
    {
        internal const string Art = "Assets/05_Art/Bosses/RuinSovereign/";
        internal const string Prefabs = "Assets/02_Prefabs/Bosses/RuinSovereign/";
        private const string Materials = "Assets/03_Materials/Bosses/RuinSovereign/";

        [MenuItem("Contract Slayers/Setup Ruin Sovereign combat")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Edit Mode is required.");
            Directory.CreateDirectory(Prefabs);
            Directory.CreateDirectory(Materials);
            AssetDatabase.Refresh();
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.SovereignData);
            var palette = CreatePalette();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.SovereignPrefab);
            var warningMaterial = source.transform.Find("AttackBoundary").GetComponent<LineRenderer>().sharedMaterial;
            Scene stage = EditorSceneManager.NewPreviewScene();
            try
            {
                var config = data.Sovereign;
                config.SwordModels = Enumerable.Range(1, 3).Select(i => MakeProp("RuinSword" + i, stage, palette)).ToArray();
                config.MeteorModel = MakeProp("CataclysmShard", stage, palette);
                config.BoltModel = MakeProp("RuinBolt", stage, palette);
                config.VortexModel = MakeProp("RuinVortex", stage, palette);
                config.ArmorShard = MakeProp("RuinArmorShard", stage, palette);
                config.FracturePrefab = MakeCrystal("FractureCrystal", stage, palette, 52, new Vector3(1.72f, 2.35f, 1.25f));
                config.PillarPrefab = MakeCrystal("CorruptionPillar", stage, palette, 74, new Vector3(1.45f, 2.55f, 1.36f));
                config.BladeGuardian = MakeGuardian("ThroneGuardianBlade", stage, palette, warningMaterial, false);
                config.StaffGuardian = MakeGuardian("ThroneGuardianStaff", stage, palette, warningMaterial, true);
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssetIfDirty(data);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }

            var root = PrefabUtility.LoadPrefabContents(FinalBossSetup.SovereignPrefab);
            try
            {
                var owner = root.GetComponent<BossController>();
                var volumes = root.transform.Find("Ruin attack volumes") ?? Child(root.transform, "Ruin attack volumes");
                var settings = new SerializedObject(owner);
                var slots = settings.FindProperty("ruinHitboxes");
                slots.arraySize = SovereignCombat.HazardCapacity;
                for (int i = 0; i < slots.arraySize; i++)
                {
                    string name = "Volume " + i;
                    var child = volumes.Find(name) ?? Child(volumes, name);
                    var hitbox = child.GetComponent<MeleeHitbox>() ?? child.gameObject.AddComponent<MeleeHitbox>();
                    EnemyHitbox(hitbox);
                    slots.GetArrayElementAtIndex(i).objectReferenceValue = hitbox;
                }
                settings.ApplyModifiedPropertiesWithoutUndo();
                var indicators = root.GetComponent<SovereignIndicators>() ?? root.AddComponent<SovereignIndicators>();
                SetReferences(indicators, ("boss", owner), ("boundaryMaterial", warningMaterial));
                PrefabUtility.SaveAsPrefabAsset(root, FinalBossSetup.SovereignPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Bake(AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.SovereignPrefab));
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            AssetDatabase.SaveAssets();
            Debug.Log("Ruin Sovereign combat configured in Edit Mode.");
        }

        private static Dictionary<string, Material> CreatePalette()
        {
            var colors = new (string Name, Color Color, float Metal, float Smooth)[]
            {
                ("RuinObsidian", new(.075f,.057f,.069f), .68f, .58f),
                ("RuinForgedEdge", new(.33f,.27f,.28f), .70f, .6f),
                ("RuinBasalt", new(.105f,.075f,.087f), .10f, .22f),
                ("RuinTarnishedGold", new(.42f,.22f,.09f), .65f, .53f),
                ("RuinGarnet", new(.39f,.023f,.061f), .24f, .7f),
                ("RuinRubyEdge", new(.83f,.11f,.19f), .20f, .72f),
                ("RuinCloth", new(.15f,.022f,.045f), 0, .22f)
            };
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var materials = new Dictionary<string, Material>();
            foreach (var entry in colors)
            {
                string path = Materials + "MAT_" + entry.Name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    material.SetColor("_BaseColor", entry.Color);
                    material.SetFloat("_Metallic", entry.Metal);
                    material.SetFloat("_Smoothness", entry.Smooth);
                    AssetDatabase.CreateAsset(material, path);
                }
                materials.Add(entry.Name, material);
            }
            return materials;
        }

        private static GameObject MakeProp(string name, Scene stage, Dictionary<string, Material> palette)
        {
            var root = NewRoot(name, stage, palette, out _);
            return Save(root);
        }

        private static NetworkObject MakeCrystal(string name, Scene stage, Dictionary<string, Material> palette,
            float health, Vector3 size)
        {
            var root = NewRoot(name, stage, palette, out var model);
            AddNetwork(root);
            var box = root.AddComponent<BoxCollider>();
            box.size = size;
            box.center = Vector3.up * size.y * .5f;
            var obstacle = root.AddComponent<EncounterObstacle>();
            var focus = root.AddComponent<EncounterFocus>();
            var settings = new SerializedObject(focus);
            settings.FindProperty("maxHealth").floatValue = health;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var debris = Child(root.transform, "Cleared").gameObject;
            debris.SetActive(false);
            SetReferences(obstacle, ("solid", box), ("standing", model), ("debris", debris));
            return SaveNetwork(root);
        }

        private static NetworkObject MakeGuardian(string name, Scene stage, Dictionary<string, Material> palette,
            Material warningMaterial, bool ranged)
        {
            var root = NewRoot(name, stage, palette, out _);
            root.layer = 2;
            AddNetwork(root);
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.up * 1.03f;
            capsule.radius = ranged ? .34f : .42f;
            capsule.height = 2.08f;
            var summon = root.AddComponent<EncounterSummon>();
            EnemyHitbox(root.GetComponent<MeleeHitbox>());
            var settings = new SerializedObject(summon);
            settings.FindProperty("maxHealth").floatValue = ranged ? 74 : 105;
            settings.FindProperty("incomingDamageMultiplier").floatValue = ranged ? 1 : .88f;
            settings.FindProperty("moveSpeed").floatValue = ranged ? 2.75f : 3.15f;
            settings.FindProperty("cooldown").floatValue = ranged ? 3 : 2.35f;
            settings.FindProperty("rangedSpacing").floatValue = ranged ? 5.2f : 0;
            var attack = settings.FindProperty("attack");
            attack.FindPropertyRelative("Range").floatValue = ranged ? 10 : 2.05f;
            attack.FindPropertyRelative("Damage").floatValue = ranged ? 12 : 16;
            attack.FindPropertyRelative("Parryable").boolValue = !ranged;
            attack.FindPropertyRelative("IsArea").boolValue = ranged;
            attack.FindPropertyRelative("Timing").FindPropertyRelative("Windup").floatValue = ranged ? .94f : .82f;
            if (!ranged)
            {
                var line = Child(root.transform, "Strike warning").gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial = warningMaterial;
                line.widthMultiplier = .065f;
                line.positionCount = 19;
                line.startColor = line.endColor = new Color(1, .71f, .32f);
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.enabled = false;
                settings.FindProperty("warning").objectReferenceValue = line;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            return SaveNetwork(root);
        }

        private static GameObject NewRoot(string name, Scene stage, Dictionary<string, Material> palette, out GameObject model)
        {
            var path = Art + name + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter ??
                throw new InvalidOperationException("Missing Blender FBX " + path);
            if (importer.importAnimation || importer.animationType != ModelImporterAnimationType.None || !importer.bakeAxisConversion)
            {
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.bakeAxisConversion = true;
                importer.SaveAndReimport();
            }
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, stage);
            model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), stage);
            model.transform.SetParent(root.transform, false);
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(material =>
                    material != null && palette.TryGetValue(material.name, out var replacement) ? replacement : palette["RuinObsidian"]).ToArray();
            return root;
        }

        private static Transform Child(Transform root, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(root, false);
            return child;
        }

        private static void SetReferences(UnityEngine.Object component, params (string Property, UnityEngine.Object Value)[] references)
        {
            var settings = new SerializedObject(component);
            foreach (var entry in references) settings.FindProperty(entry.Property).objectReferenceValue = entry.Value;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnemyHitbox(MeleeHitbox hitbox)
        {
            var settings = new SerializedObject(hitbox);
            settings.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddNetwork(GameObject root)
        {
            root.AddComponent<NetworkObject>().IsSpawnable = true;
            root.AddComponent<NetworkTransform>();
        }

        private static GameObject Save(GameObject root) =>
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + root.name + ".prefab") ??
            throw new InvalidOperationException("Could not save " + root.name);

        private static NetworkObject SaveNetwork(GameObject root)
        {
            var asset = Save(root);
            Bake(asset);
            AssetDatabase.SetLabels(asset, new[] { "FusionPrefab" });
            return asset.GetComponent<NetworkObject>();
        }

        private static void Bake(GameObject asset)
        {
            new Fusion.Editor.NetworkObjectBakerEditTime().Bake(asset);
            AssetDatabase.SaveAssetIfDirty(asset.GetComponent<NetworkObject>());
        }
    }
}
