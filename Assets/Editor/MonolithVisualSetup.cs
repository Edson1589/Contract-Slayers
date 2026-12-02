using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class MonolithVisualSetup
    {
        public const string Motion = "Assets/04_Animations/Bosses/MonolithSentinel/SentinelMotion.fbx";
        public const string Controller = "Assets/04_Animations/Bosses/MonolithSentinel/MonolithSentinel.controller";
        public const string Preview = "Assets/02_Prefabs/UI/Previews/MonolithSentinelPreview.prefab";
        public const string SovereignFamily = "Assets/02_Prefabs/Bosses/RuinSovereign/SovereignFamily.prefab";
        private const string Art = "Assets/05_Art/Bosses/Boss_3/";
        private const string MaterialPath = Art + "SentinelStone.mat";
        private const float HeightScale = 4.42f;

        [MenuItem("Contract Slayers/Setup/Monolith model and animation (Edit Mode)")]
        public static void Apply()
        {
            MonolithCombatSetup.RequireEditMode();
            ConfigureClips();
            ConfigureMaterial();
            Require(!AssetDatabase.GetDependencies(FinalBossSetup.SovereignPrefab, true).Contains(GuardianSetup.PrefabPath),
                "The Sovereign must use its separate prefab base before replacing the Monolith model.");

            var root = PrefabUtility.LoadPrefabContents(GuardianSetup.PrefabPath);
            try
            {
                Bind(root, root.GetComponent<MonolithMarkers>(), root.transform.Find("Core Hurtbox").GetComponent<BoxCollider>());
                Save(root, GuardianSetup.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            BindPreview();
            UiIllustratedSetup.RenderPortrait(3, true);
        }

        private static void ConfigureClips()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Motion);
            Require(importer != null, "The authored Sentinel FBX must be imported.");
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = importer.importLights = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.optimizeGameObjects = false;
            importer.isReadable = false;
            var takes = importer.defaultClipAnimations;
            Require(takes.Length == 28 && takes.All(clip => clip.name.StartsWith("Sentinel_", StringComparison.Ordinal)),
                "The FBX must supply all 28 authored takes.");
            foreach (var clip in takes)
            {
                clip.name = clip.name.Substring("Sentinel_".Length);
                clip.loopTime = clip.name is "Idle" or "Walk" or "CombatLeft" or "CombatRight";
                clip.lockRootHeightY = clip.lockRootPositionXZ = clip.lockRootRotation = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                float duration = (clip.lastFrame - clip.firstFrame) / 60f;
                var events = new List<AnimationEvent>();
                switch (clip.name)
                {
                    case "Walk": case "CombatLeft": case "CombatRight":
                        events.Add(Marker(MonolithVisuals.FootEvent, 0, "Left sole", 0));
                        events.Add(Marker(MonolithVisuals.FootEvent, duration * .5f, "Right sole", 1));
                        break;
                    case "TurnLeft": case "TurnRight":
                        events.Add(Marker(MonolithVisuals.FootEvent, duration * .62f, "Turning plant", clip.name == "TurnLeft" ? 0 : 1));
                        break;
                    case "Death":
                        events.Add(Marker(MonolithVisuals.CollapseEvent, duration * .69f, "Stone collapse"));
                        break;
                    case "Phase":
                        events.Add(Marker(MonolithVisuals.PhaseEvent, duration * .62f, "Core surge"));
                        break;
                    case "Idle": case "Ready": case "Flinch": case "Stagger": case "Victory":
                        break;
                    default:
                        events.Add(Marker(MonolithVisuals.ContactEvent, duration * MonolithVisuals.Contact, clip.name));
                        events.Add(Marker(MonolithVisuals.RecoveryEvent, duration * MonolithVisuals.Recovery, "Recovery"));
                        break;
                }
                clip.events = events.ToArray();
            }
            importer.clipAnimations = takes;
            importer.SaveAndReimport();

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            var graph = controller.layers[0].stateMachine;
            int index = 0;
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(Motion).OfType<AnimationClip>().Where(clip => !clip.name.StartsWith("__")))
            {
                var state = graph.states.FirstOrDefault(entry => entry.state.name == clip.name).state;
                if (state == null) state = graph.AddState(clip.name, new Vector3(330 + index % 4 * 205, 60 + index / 4 * 70, 0));
                state.motion = clip;
                if (clip.name == "Idle") graph.defaultState = state;
                EditorUtility.SetDirty(state);
                index++;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
        }

        private static AnimationEvent Marker(string method, float time, string label, int side = 0) =>
            new() { functionName = method, time = time, stringParameter = label, intParameter = side };

        private static void ConfigureMaterial()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Boss_3.fbm/Boss_3_basecolor.jpg");
            var emission = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "SentinelEmission.png");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Require(atlas != null && emission != null && shader != null, "The original atlas, cyan mask and URP Lit shader are required.");
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(emission));
            if (importer.sRGBTexture)
            {
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.SetTexture("_BaseMap", atlas);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_EmissionMap", emission);
            material.SetColor("_EmissionColor", new Color(.083f, .72f, .91f));
            material.SetFloat("_Metallic", .08f);
            material.SetFloat("_Smoothness", .23f);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            MaterialEditor.FixupEmissiveFlag(material);
            material.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }

        internal static void Bind(GameObject root, MonolithMarkers markers, BoxCollider weak)
        {
            var model = root.transform.Find("SentinelMotion");
            if (model == null) model = AddModel(root).transform;
            var animator = model.GetComponent<Animator>();
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var boss = root.GetComponent<BossController>();
            var visual = root.GetComponent<MonolithVisuals>();
            if (visual == null) visual = root.AddComponent<MonolithVisuals>();
            var old = root.GetComponent<GuardianVisuals>();
            if (old != null)
            {
                var original = new SerializedObject(old);
                foreach (string field in new[] { "audioSource", "windupCue", "waveCue", "impactCue", "breakCue" })
                    TrialSetup.Set(visual, field, original.FindProperty(field).objectReferenceValue);
                UnityEngine.Object.DestroyImmediate(old);
            }
            MonolithCombatSetup.SetReferences(visual, ("boss", boss), ("animator", animator));

            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
            Transform Bone(string name) => model.GetComponentsInChildren<Transform>().Single(t => t.name == name);
            var fist = Bone("FistSocket.R");
            var mountBone = Bone("ChestSocket");
            var coreBone = Bone("CoreSocket");
            // Capture release and recovery in the same imported rig the animator samples.
            var toss = clips["MonolithThrow"];
            toss.SampleAnimation(model.gameObject, toss.length * MonolithVisuals.EventTime(toss, MonolithVisuals.ContactEvent, MonolithVisuals.Contact));
            var release = root.transform.InverseTransformPoint(fist.position);
            clips["DoubleSlamSecond"].SampleAnimation(model.gameObject, clips["DoubleSlamSecond"].length * .80f);
            var exposedCore = root.transform.InverseTransformPoint(coreBone.position);
            clips["Idle"].SampleAnimation(model.gameObject, 0);
            var core = Mount(coreBone, "Crystal aim", root.transform.rotation);
            var chest = Mount(mountBone, "Armor mount", root.transform.rotation);
            MonolithCombatSetup.SetReferences(markers, ("body", model), ("coreAnchor", core), ("chestMount", chest),
                ("leftFist", Bone("FistSocket.L")), ("rightFist", fist), ("leftFoot", Bone("SoleSocket.L")),
                ("rightFoot", Bone("SoleSocket.R")), ("visual", visual), ("stone", skin));
            var effects = new SerializedObject(markers);
            effects.FindProperty("projectileReleaseOffset").vector3Value = release;
            effects.ApplyModifiedPropertiesWithoutUndo();

            var capsule = root.GetComponent<CapsuleCollider>();
            capsule.height = 4.28f;
            capsule.center = Vector3.up * (capsule.height * .5f);
            weak.center = new Vector3(0, exposedCore.y, exposedCore.z);
            weak.size = new Vector3(.96f, .95f, .94f);
            var look = boss.LockPoint;
            look.SetParent(root.transform, false);
            look.localPosition = new Vector3(0, 2.55f, .37f);
            var legacyRig = root.transform.Find("GuardianVisualRoot");
            if (legacyRig != null) UnityEngine.Object.DestroyImmediate(legacyRig.gameObject);
        }

        private static Transform Mount(Transform bone, string name, Quaternion facing)
        {
            var socket = bone.Find(name);
            if (socket == null)
            {
                socket = new GameObject(name).transform;
                socket.SetParent(bone, false);
            }
            socket.SetPositionAndRotation(bone.position, facing);
            socket.localScale = Vector3.one / HeightScale;
            return socket;
        }

        private static GameObject AddModel(GameObject root)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Motion);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Require(asset != null && controller != null && material != null, "Run the Monolith model and animation setup first.");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.scene);
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * HeightScale;
            var animator = model.GetComponent<Animator>();
            Require(animator != null && animator.avatar != null && animator.avatar.isValid, "The Sentinel needs a valid Generic avatar.");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = animator.fireEvents = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.sharedMaterial = material;
            skin.localBounds = new Bounds(new Vector3(0, .43f, .07f), new Vector3(1.4f, 1.13f, 1.25f));
            return model;
        }

        private static void BindPreview()
        {
            var root = PrefabUtility.LoadPrefabContents(Preview);
            try
            {
                foreach (var item in root.transform.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(item.gameObject);
                var model = AddModel(root);
                var animator = model.GetComponent<Animator>();
                var idle = animator.runtimeAnimatorController.animationClips.Single(clip => clip.name == "Idle");
                MonolithCombatSetup.SetReferences(root.GetComponent<UiPreviewModel>(), ("animator", animator), ("idle", idle), ("idleMotion", null));
                Save(root, Preview);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Save(GameObject root, string path) =>
            Require(PrefabUtility.SaveAsPrefabAsset(root, path) != null, "Could not save " + path);

        private static void Require(bool pass, string message)
        {
            if (!pass) throw new InvalidOperationException(message);
        }
    }
}
