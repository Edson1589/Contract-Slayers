using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.Animations;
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
        private const string Fragment = "MonolithFragmentGolem";
        private const string FragmentController = "Assets/04_Animations/Bosses/MonolithSentinel/MonolithFragment.controller";
        private static readonly string[] Models = { "ThrownMonolith", "MonolithRisingRock", "MonolithFracture", "MonolithArmor", "MonolithDebris" };
        private static readonly string[] CombatModels = Models.Concat(new[] { Fragment, "MonolithPillar1", "MonolithPillar2", "MonolithPillar3" }).ToArray();

        [MenuItem("Contract Slayers/Setup/Refresh Monolith prop and fragment art (Edit Mode)")]
        public static void RefreshVisuals()
        {
            RequireEditMode();
            var colors = Palette();
            foreach (string name in CombatModels)
            {
                var imported = ImportModel(name);
                string path = Prefabs + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var model = root.transform.Cast<Transform>().Single(child =>
                        PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) == imported).gameObject;
                    ApplyPalette(model, colors);
                    if (name == Fragment) BindFragment(root, model);
                    Save(root, name);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            Debug.Log("Monolith prop and fragment art linked to the existing fight prefabs.");
        }

        [MenuItem("Contract Slayers/Setup/Monolith combat assets (Edit Mode)")]
        public static void Apply()
        {
            RequireEditMode();
            var data = Load<BossCombatDefinition>(GuardianSetup.DataPath);
            var palette = Palette();
            if (!AssetDatabase.IsValidFolder(Prefabs.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/02_Prefabs/Bosses", "MonolithCombat");
            var imported = CombatModels.ToDictionary(name => name, ImportModel);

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
                data.Monolith.FragmentPrefab = MakeGolem(imported[Fragment], stage, palette);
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
                weak.isTrigger = true;
                weak.enabled = false;
                SetReferences(boss, ("monolithCore", weak));

                var markers = bossRoot.GetComponent<MonolithMarkers>() ?? bossRoot.AddComponent<MonolithMarkers>();
                SetReferences(markers, ("boss", boss), ("signal", Load<Material>(Vfx + "MonolithBoundary.mat")),
                    ("projectilePrefab", props[0]), ("granitePrefab", props[1]), ("fracturePrefab", props[2]),
                    ("armorPrefab", props[3]), ("debrisPrefab", props[4]),
                    ("rigPrefab", Load<GameObject>(Vfx + "MonolithVfx.prefab").GetComponent<MonolithVfxRig>()));
                MonolithVisualSetup.Bind(bossRoot, markers, weak);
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
            var root = InStage(Fragment, stage);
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
            summon.FindProperty("maxHealth").floatValue = 38;
            summon.FindProperty("moveSpeed").floatValue = 2.3f;
            summon.ApplyModifiedPropertiesWithoutUndo();
            BindFragment(root, visual);
            return SaveNetwork(root, root.name);
        }

        private static Material[] Palette()
        {
            const string path = Art + "MonolithCyan.mat";
            var crystal = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (crystal == null)
            {
                crystal = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                crystal.SetColor("_BaseColor", new Color(.075f, .76f, .85f));
                crystal.SetColor("_EmissionColor", new Color(.055f, 1.02f, 1.25f));
                crystal.SetFloat("_Smoothness", .42f);
                AssetDatabase.CreateAsset(crystal, path);
            }
            crystal.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            MaterialEditor.FixupEmissiveFlag(crystal);
            crystal.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(crystal);
            AssetDatabase.SaveAssetIfDirty(crystal);
            return new[]
            {
                Load<Material>("Assets/05_Art/Bosses/Presentation/MAT_UI_SentinelStone.mat"),
                Load<Material>("Assets/05_Art/Bosses/Presentation/MAT_UI_SentinelSlate.mat"),
                Load<Material>("Assets/03_Materials/MVP/MutedGold.mat"),
                crystal
            };
        }

        private static GameObject ImportModel(string name)
        {
            var path = Art + name + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter ??
                throw new InvalidOperationException("Missing Blender FBX: " + path);
            if (name == Fragment)
            {
                importer.importAnimation = true;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.optimizeGameObjects = false;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                var clips = importer.defaultClipAnimations;
                if (clips.Length == 0)
                {
                    importer.SaveAndReimport();
                    clips = importer.defaultClipAnimations;
                }
                if (clips.Length != 5 || clips.Any(clip => !clip.name.StartsWith("Fragment_", StringComparison.Ordinal)))
                    throw new InvalidOperationException("The fragment rig must supply its five named takes.");
                foreach (var clip in clips)
                {
                    clip.name = clip.name.Substring("Fragment_".Length);
                    clip.loopTime = clip.name is "Idle" or "Run";
                    clip.lockRootPositionXZ = clip.lockRootHeightY = clip.lockRootRotation = true;
                    clip.keepOriginalPositionXZ = clip.keepOriginalPositionY = clip.keepOriginalOrientation = true;
                }
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(FragmentController);
                if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(FragmentController);
                var graph = controller.layers[0].stateMachine;
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .Where(take => !take.name.StartsWith("__", StringComparison.Ordinal)))
                {
                    var state = graph.states.FirstOrDefault(entry => entry.state.name == clip.name).state;
                    if (state == null) state = graph.AddState(clip.name, new Vector3(300, 45 + 65 * graph.states.Length, 0));
                    state.motion = clip;
                    if (clip.name == "Idle") graph.defaultState = state;
                    EditorUtility.SetDirty(state);
                }
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssetIfDirty(controller);
            }
            else if (importer.importAnimation || importer.animationType != ModelImporterAnimationType.None)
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
            ApplyPalette(instance, palette);
            return instance;
        }

        private static void ApplyPalette(GameObject model, Material[] palette)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var sourceRenderer = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
                var materials = sourceRenderer != null ? sourceRenderer.sharedMaterials : renderer.sharedMaterials;
                renderer.sharedMaterials = materials.Select(material =>
                {
                    string name = material != null ? material.name : "";
                    return name.IndexOf("cyan", StringComparison.OrdinalIgnoreCase) >= 0 ? palette[3] :
                        name.IndexOf("bronze", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("mineral", StringComparison.OrdinalIgnoreCase) >= 0 ? palette[2] :
                        name.IndexOf("slate", StringComparison.OrdinalIgnoreCase) >= 0 ? palette[1] : palette[0];
                }).ToArray();
            }
        }

        private static void BindFragment(GameObject root, GameObject model)
        {
            // The old static FBX stored its axis correction on the prefab instance.
            var source = PrefabUtility.GetCorrespondingObjectFromSource(model).transform;
            model.transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            model.transform.localScale = source.localScale;
            var animator = model.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isValid)
                throw new InvalidOperationException("The fragment requires a valid Generic avatar.");
            animator.runtimeAnimatorController = Load<AnimatorController>(FragmentController);
            animator.applyRootMotion = animator.fireEvents = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.localBounds = new Bounds(new Vector3(0, .59f, 0), new Vector3(2f, 1.6f, 1.6f));
            if (!model.TryGetComponent<MonolithFragmentVisual>(out var visual)) visual = model.AddComponent<MonolithFragmentVisual>();
            Transform Bone(string name) => model.GetComponentsInChildren<Transform>().Single(bone => bone.name == name);
            SetReferences(visual, ("core", Bone("CoreSocket")), ("recoil", Bone("Recoil")),
                ("leftSole", Bone("Sole.L")), ("rightSole", Bone("Sole.R")));
            SetReferences(root.GetComponent<EncounterSummon>(), ("visualBody", skin));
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

        internal static void SetReferences(UnityEngine.Object target, params (string Name, UnityEngine.Object Value)[] fields)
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
