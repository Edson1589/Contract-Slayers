using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.Animations;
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
        private const string RetinueAnimation = "Assets/04_Animations/Bosses/RuinSovereign/";
        internal static readonly string[] RetinueModels =
        {
            "ThroneGuardianBlade", "ThroneGuardianStaff", "FractureCrystal", "CorruptionPillar",
            "RuinSword1", "RuinSword2", "RuinSword3", "CataclysmShard", "RuinBolt", "RuinVortex", "RuinArmorShard"
        };

        [MenuItem("Contract Slayers/Setup/Ruin Sovereign retinue art (Edit Mode)")]
        public static void ApplyRetinueArt()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Edit Mode is required.");
            var palette = CreatePalette();
            foreach (var name in RetinueModels)
            {
                string prefabPath = Prefabs + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    var previous = root.transform.Find(name);
                    var model = ImportModel(name, root.transform, palette);
                    model.transform.SetAsFirstSibling();
                    if (root.TryGetComponent<EncounterObstacle>(out var obstacle))
                        SetReferences(obstacle, ("standing", model));
                    if (previous != null) UnityEngine.Object.DestroyImmediate(previous.gameObject);
                    if (PrefabUtility.SaveAsPrefabAsset(root, prefabPath) == null)
                        throw new InvalidOperationException("Could not save art in " + prefabPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            Debug.Log("All eleven Ruin Sovereign retinue visuals are bound in Edit Mode.");
        }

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
                slots.arraySize = SovereignCombat.CastSlots;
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
                SetReferences(indicators, ("boss", owner));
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
            if (name == "FractureCrystal") ConfigureFractureLine(root);
            return SaveNetwork(root);
        }

        internal static void ConfigureFractureLine(GameObject root)
        {
            var collider = root.GetComponent<BoxCollider>();
            var size = SovereignCombat.FractureSize;
            collider.size = new Vector3(size.x, collider.size.y, size.y);
            var obstacle = root.GetComponent<EncounterObstacle>();
            var settings = new SerializedObject(obstacle);
            var model = (GameObject)settings.FindProperty("standing").objectReferenceValue;
            if (model.name == "Fracture line") return;

            var line = Child(root.transform, "Fracture line");
            var authoredRotation = model.transform.localRotation;
            for (int i = 0; i < SovereignCombat.FractureCrystals; i++)
            {
                var crystal = i == 0 ? model : UnityEngine.Object.Instantiate(model, line);
                crystal.name = "Crystal " + (i + 1);
                crystal.transform.SetParent(line, false);
                crystal.transform.SetLocalPositionAndRotation(
                    Vector3.forward * ((i - (SovereignCombat.FractureCrystals - 1) * .5f) * SovereignCombat.CrystalSpacing),
                    Quaternion.Euler(0, i % 2 == 0 ? 90 : -90, 0) * authoredRotation);
            }
            SetReferences(obstacle, ("standing", line.gameObject));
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
            settings.FindProperty("moveSpeed").floatValue = ranged ? 3.2f : 3.7f;
            settings.FindProperty("cooldown").floatValue = ranged ? 2.2f : 1.8f;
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
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, stage);
            model = ImportModel(name, root.transform, palette);
            return root;
        }

        private static GameObject ImportModel(string name, Transform parent, Dictionary<string, Material> palette)
        {
            var path = Art + name + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter ??
                throw new InvalidOperationException("Missing Blender FBX " + path);
            bool guardian = name.StartsWith("ThroneGuardian", StringComparison.Ordinal);
            var type = guardian ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (importer.importAnimation != guardian || importer.animationType != type || !importer.bakeAxisConversion)
            {
                importer.importAnimation = guardian;
                importer.animationType = type;
                importer.bakeAxisConversion = true;
                if (guardian)
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.animationCompression = ModelImporterAnimationCompression.Off;
                    importer.optimizeGameObjects = false;
                }
                importer.SaveAndReimport();
            }
            if (guardian) ConfigureTakes(importer);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), parent.gameObject.scene);
            model.name = name;
            model.transform.SetParent(parent, false);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(material =>
                    material != null && palette.TryGetValue(material.name, out var replacement) ? replacement : palette["RuinObsidian"]).ToArray();
            if (guardian)
            {
                // The guardian FBXs face Blender's -Y. Mount the imported rigs along the actor's +Z.
                model.transform.localRotation = Quaternion.Euler(0, 180, 0) * model.transform.localRotation;
                BindGuardian(model, path);
            }
            return model;
        }

        private static void ConfigureTakes(ModelImporter importer)
        {
            var takes = importer.defaultClipAnimations;
            if (takes.Length != 10) throw new InvalidOperationException("A throne guardian requires ten authored takes: " + importer.assetPath);
            foreach (var take in takes)
            {
                int start = take.name.LastIndexOf("GD_", StringComparison.Ordinal);
                if (start < 0) throw new InvalidOperationException("Unexpected guardian take " + take.name);
                take.name = take.name.Substring(start + 3);
                take.loopTime = take.name is "Idle" or "Advance" or "Retreat" or "Left" or "Right";
                take.lockRootHeightY = take.lockRootPositionXZ = take.lockRootRotation = true;
                take.keepOriginalOrientation = take.keepOriginalPositionY = take.keepOriginalPositionXZ = true;
                if (take.name == "Strike")
                    take.events = new[]
                    {
                        new AnimationEvent { functionName = "GuardianContact", time = SovereignGuardianVisual.Contact },
                        new AnimationEvent { functionName = "GuardianRecovery", time = SovereignGuardianVisual.Recovery }
                    };
            }
            importer.clipAnimations = takes;
            importer.SaveAndReimport();
        }

        private static void BindGuardian(GameObject model, string path)
        {
            string controllerPath = RetinueAnimation + model.name + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) ??
                AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var stateMachine = controller.layers[0].stateMachine;
            int index = 0;
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")))
            {
                var state = stateMachine.states.FirstOrDefault(entry => entry.state.name == clip.name).state;
                state ??= stateMachine.AddState(clip.name, new Vector3(300 + index % 3 * 208, 60 + index / 3 * 67, 0));
                state.motion = clip;
                if (clip.name == "Idle") stateMachine.defaultState = state;
                EditorUtility.SetDirty(state);
                index++;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            var animator = model.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isValid)
                throw new InvalidOperationException("Missing Generic guardian avatar: " + path);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = animator.fireEvents = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var visuals = model.AddComponent<SovereignGuardianVisual>();
            Transform Bone(string name) => SovereignVisualSetup.Bone(model.transform, name);
            SetReferences(visuals, ("weapon", Bone("WeaponSocket")), ("heart", Bone("HeartSocket")),
                ("leftSole", Bone("Sole.L")), ("rightSole", Bone("Sole.R")));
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
