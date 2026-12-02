using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class SovereignVisualSetup
    {
        internal const string Art = "Assets/05_Art/Bosses/Boss_5/";
        internal const string Motion = Art + "RuinSovereignRig.fbx";
        internal const string Preview = "Assets/02_Prefabs/UI/Previews/RuinSovereignPreview.prefab";
        internal const string ModelName = "SovereignModel";
        internal const float Height = 4.8f;
        private const string Controller = "Assets/04_Animations/Bosses/RuinSovereign/RuinSovereign.controller";
        private const string MaterialPath = "Assets/03_Materials/Bosses/RuinSovereign/RuinSovereignBody.mat";
        private static readonly (string Field, string Bone)[] EmissionSockets =
        {
            ("coreAnchor", "CoreSocket"), ("crownAnchor", "CrownSocket"),
            ("leftPauldron", "PauldronSocket.L"), ("rightPauldron", "PauldronSocket.R"),
            ("leftFist", "FistSocket.L"), ("rightFist", "FistSocket.R"),
            ("leftFoot", "SoleSocket.L"), ("rightFoot", "SoleSocket.R")
        };

        [MenuItem("Contract Slayers/Setup/Ruin Sovereign model and animation (Edit Mode)")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit Mode is required.");
            var controller = ConfigureAnimation();
            var material = ConfigureMaterial();
            RemoveOldCrown();

            EditPrefab(MonolithVisualSetup.SovereignFamily, root =>
            {
                var model = MountModel(root, controller, material);
                foreach (var (_, name) in EmissionSockets)
                {
                    var bone = Bone(model.transform, name);
                    string socketName = name + "Emission";
                    if (bone.Find(socketName) != null) continue;
                    var mount = new GameObject(socketName).transform;
                    mount.SetParent(bone, false);
                    mount.rotation = root.transform.rotation;
                    mount.localScale = Vector3.one / Height;
                }
                var visual = root.GetComponent<SovereignVisuals>() ?? root.AddComponent<SovereignVisuals>();
                var legacy = root.GetComponent<GuardianVisuals>();
                if (legacy != null)
                {
                    var source = new SerializedObject(legacy);
                    foreach (var field in new[] { "audioSource", "windupCue", "waveCue", "impactCue", "breakCue" })
                        TrialSetup.Set(visual, field, source.FindProperty(field).objectReferenceValue);
                    UnityEngine.Object.DestroyImmediate(legacy);
                }
                var oldMarkers = root.GetComponent<MonolithMarkers>();
                if (oldMarkers != null) UnityEngine.Object.DestroyImmediate(oldMarkers);
                var boss = root.GetComponent<BossController>();
                TrialSetup.Set(visual, "boss", boss);
                TrialSetup.Set(visual, "animator", model.GetComponent<Animator>());
                var lockPoint = boss.LockPoint;
                lockPoint.SetParent(root.transform, false);
                lockPoint.localPosition = new Vector3(0, 2.65f, .36f);
                lockPoint.localRotation = Quaternion.identity;
                var oldBody = root.transform.Find("GuardianVisualRoot");
                if (oldBody != null) UnityEngine.Object.DestroyImmediate(oldBody.gameObject);
                root.transform.Find("AttackBoundary").GetComponent<LineRenderer>().enabled = false;
                root.transform.Find("InnerWaveFront").GetComponent<LineRenderer>().enabled = false;

                var serializedBoss = new SerializedObject(boss);
                var core = (BoxCollider)serializedBoss.FindProperty("monolithCore").objectReferenceValue;
                var socket = Bone(model.transform, "CoreSocket");
                // This volume stays on the simulation root. Authored exposure poses keep the core inside it.
                core.center = core.transform.InverseTransformPoint(socket.position);
            });

            EditPrefab(FinalBossSetup.SovereignPrefab, root =>
            {
                PrefabUtility.RemoveUnusedOverrides(new[] { root }, InteractionMode.AutomatedAction);
                BindIndicators(root);
            });
            EditPrefab(Preview, root =>
            {
                foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                    if (child.name != ModelName) UnityEngine.Object.DestroyImmediate(child.gameObject);
                var model = MountModel(root, controller, material);
                var preview = root.GetComponent<UiPreviewModel>();
                TrialSetup.Set(preview, "idleMotion", null);
                TrialSetup.Set(preview, "animator", model.GetComponent<Animator>());
                TrialSetup.Set(preview, "idle", controller.animationClips.Single(clip => clip.name == "Idle"));
            });
            UiIllustratedSetup.RenderPortrait(5, true);
            Debug.Log("Ruin Sovereign rig, Animator, core hurtbox and preview configured in Edit Mode.");
        }

        private static AnimatorController ConfigureAnimation()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Motion);
            Require(importer != null, "The authored Ruin Sovereign FBX must be imported.");
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = importer.importLights = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.optimizeGameObjects = false;
            var takes = importer.defaultClipAnimations;
            Require(takes.Length == 28, "The FBX must supply all 28 authored takes.");
            foreach (var take in takes)
            {
                int prefix = take.name.IndexOf("AN_", StringComparison.Ordinal);
                Require(prefix >= 0, "Unexpected Ruin Sovereign take: " + take.name);
                take.name = take.name.Substring(prefix + 3);
                take.loopTime = take.name is "Idle" or "Walk" or "CombatLeft" or "CombatRight";
                take.lockRootHeightY = take.lockRootPositionXZ = take.lockRootRotation = true;
                take.keepOriginalOrientation = take.keepOriginalPositionY = take.keepOriginalPositionXZ = true;
                // ModelImporter stores normalized event positions and resolves them to clip seconds on import.
                take.events = take.name switch
                {
                    "Walk" or "CombatLeft" or "CombatRight" => new[]
                    {
                        Marker(SovereignVisuals.FootEvent, 0, 0),
                        Marker(SovereignVisuals.FootEvent, .5f, 1)
                    },
                    "Idle" or "Ready" or "TurnLeft" or "TurnRight" or "Flinch" or "Stagger" or
                        "PhaseTwo" or "PhaseThree" or "Victory" or "Death" => Array.Empty<AnimationEvent>(),
                    _ => new[]
                    {
                        Marker(SovereignVisuals.ContactEvent, SovereignVisuals.Contact),
                        Marker(SovereignVisuals.RecoveryEvent, SovereignVisuals.Recovery)
                    }
                };
            }
            importer.clipAnimations = takes;
            importer.SaveAndReimport();

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (controller == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Controller));
                AssetDatabase.Refresh();
                controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            }
            var graph = controller.layers[0].stateMachine;
            int index = 0;
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(Motion).OfType<AnimationClip>().Where(clip => !clip.name.StartsWith("__")))
            {
                var state = graph.states.FirstOrDefault(entry => entry.state.name == clip.name).state;
                state ??= graph.AddState(clip.name, new Vector3(330 + index % 4 * 220, 60 + index / 4 * 68, 0));
                state.motion = clip;
                if (clip.name == "Idle") graph.defaultState = state;
                EditorUtility.SetDirty(state);
                index++;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        private static AnimationEvent Marker(string name, float normalizedTime, int side = 0) =>
            new() { functionName = name, time = normalizedTime, intParameter = side };

        private static Material ConfigureMaterial()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Boss_5.fbm/Boss_5_basecolor.jpg");
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "RuinSovereignEmission.png");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Require(texture != null && mask != null && shader != null, "The original atlas, emission mask and URP Lit shader are required.");
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mask));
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
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_EmissionMap", mask);
            material.SetColor("_EmissionColor", new Color(.85f, .055f, .018f));
            material.SetFloat("_Metallic", .11f);
            material.SetFloat("_Smoothness", .24f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static GameObject MountModel(GameObject root, AnimatorController controller, Material material)
        {
            var model = root.transform.Find(ModelName)?.gameObject;
            if (model == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(Motion);
                model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.scene);
                model.name = ModelName;
                model.transform.SetParent(root.transform, false);
            }
            model.transform.localScale = Vector3.one * Height;
            var animator = model.GetComponent<Animator>();
            Require(animator != null && animator.avatar != null && animator.avatar.isValid, "The Sovereign needs a valid Generic avatar.");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = animator.fireEvents = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            Require(skin != null && skin.sharedMesh.subMeshCount == 1, "The Sovereign needs one skinned copy of the original mesh.");
            skin.sharedMaterial = material;
            var space = skin.rootBone.worldToLocalMatrix * model.transform.localToWorldMatrix;
            var bounds = new Bounds(space.MultiplyPoint3x4(new Vector3(0, .43f, .03f)), Vector3.zero);
            for (int i = 0; i < 8; i++)
                bounds.Encapsulate(space.MultiplyPoint3x4(new Vector3(
                    (i & 1) == 0 ? -.64f : .64f,
                    (i & 2) == 0 ? -.16f : 1.02f,
                    (i & 4) == 0 ? -.64f : .70f)));
            skin.localBounds = bounds;
            return model;
        }

        internal static void BindIndicators(GameObject root)
        {
            var model = root.transform.Find(ModelName);
            Require(model != null, "Mount the final Ruin Sovereign model before wiring VFX.");
            var vfx = root.GetComponent<SovereignIndicators>();
            TrialSetup.Set(vfx, "visuals", root.GetComponent<SovereignVisuals>());
            TrialSetup.Set(vfx, "body", model);
            TrialSetup.Set(vfx, "modelSkin", model.GetComponentInChildren<SkinnedMeshRenderer>());
            foreach (var (field, bone) in EmissionSockets)
                TrialSetup.Set(vfx, field, Bone(model, bone).Find(bone + "Emission"));
        }

        internal static Transform Bone(Transform model, string name) =>
            model.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);

        private static void RemoveOldCrown()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.SovereignPrefab);
            if (prefab.transform.Find("GuardianVisualRoot/CrownStone0") == null) return;
            EditPrefab(FinalBossSetup.SovereignPrefab, root =>
            {
                foreach (Transform item in root.transform.Find("GuardianVisualRoot").Cast<Transform>().ToArray())
                    if (item.name.StartsWith("CrownStone", StringComparison.Ordinal)) UnityEngine.Object.DestroyImmediate(item.gameObject);
            });
        }

        private static void EditPrefab(string path, Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                Require(PrefabUtility.SaveAsPrefabAsset(root, path) != null, "Could not save " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        internal static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
