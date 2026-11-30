using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class AshGuardianAnimationSetup
    {
        public const string ModelPath = "Assets/05_Art/Bosses/Boss_1/AshGuardian_Rig.fbx";
        public const string ControllerPath = "Assets/04_Animations/Bosses/AshGuardian/AshGuardian.controller";
        private const string BodyTextures = "Assets/05_Art/Bosses/Boss_1/tripo_convert_168caf6b-7be0-4654-903b-8d67188af18e.fbm/";
        private const string SwordTextures = "Assets/05_Art/Weapons/Boss_1_Sword/tripo_convert_afcc6345-24f9-4e2b-bc94-85c8dbb93ec7.fbm/";
        internal static readonly string[] ClipNames = { "Idle", "Walk", "Run", "TurnLeft", "TurnRight", "CombatLeft", "CombatRight", "Backstep",
            "Slash1", "Slash2", "Slash3", "TripleOpener", "Thrust", "Overhead", "Hit", "Stagger", "Phase", "Fury", "Ready", "Victory", "Death" };
        private static bool Loops(string name) => name == "Idle" || name == "Fury" || name == "Walk" || name == "Run" ||
            name == "TurnLeft" || name == "TurnRight" || name == "CombatLeft" || name == "CombatRight" || name == "Backstep";

        [MenuItem("Contract Slayers/Animations/Configure Ash Guardian")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Animation setup is edit-mode only.");
            Require(File.Exists(ModelPath), "Export AshGuardian_Rig.fbx from Blender first.");
            Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
            AssetDatabase.Refresh();
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.optimizeGameObjects = false;
            importer.motionNodeName = "Root";
            var takes = importer.defaultClipAnimations.Where(c => c.takeName.Contains("AshGuardian_")).ToArray();
            foreach (var clip in takes)
            {
                clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf("AshGuardian_", StringComparison.Ordinal) + 12);
                clip.loopTime = Loops(clip.name);
                clip.loopPose = false;
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                clip.events = Array.Empty<AnimationEvent>();
            }
            Require(takes.Length == ClipNames.Length, "The export must contain all 21 takes.");
            importer.clipAnimations = takes;
            importer.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            Require(ClipNames.All(clips.ContainsKey), "An authored clip is missing.");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) ??
                AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            foreach (string name in ClipNames)
            {
                var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name);
                state.motion = clips[name];
                state.writeDefaultValues = true;
                // Fusion render-time sampling owns transitions; exit-time transitions would compete.
                foreach (var transition in state.transitions) state.RemoveTransition(transition);
                if (name == "Idle") machine.defaultState = state;
            }
            EditorUtility.SetDirty(controller);
            var bodyMaterial = Material("AshGuardian", BodyTextures, "Boss_1", "Assets/05_Art/Bosses/Boss_1/AshGuardian_MetallicSmoothness.png");
            var swordMaterial = Material("AshGuardianSword", SwordTextures, "Boss_1_Sword", "Assets/05_Art/Weapons/Boss_1_Sword/AshGuardianSword_MetallicSmoothness.png");
            var prefab = PrefabUtility.LoadPrefabContents(BossSetup.PrefabPath);
            try
            {
                var body = prefab.transform.Find("VisualRoot");
                Require(body != null, "Existing visual root is missing.");
                var old = body.Find("RiggedModel");
                if (old != null) Require(AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject)) == ModelPath,
                    "The existing RiggedModel belongs to another source asset.");
                foreach (var renderer in body.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                body.localPosition = Vector3.zero; body.localRotation = Quaternion.identity;
                var model = old != null ? old.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), body);
                model.name = "RiggedModel";
                model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
                foreach (var child in model.GetComponentsInChildren<Transform>()) child.gameObject.layer = 2;
                var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().First();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.enabled = true;
                    renderer.sharedMaterial = renderer.name.Contains("Sword") ? swordMaterial : bodyMaterial;
                    renderer.localBounds = new Bounds(renderer.transform.InverseTransformPoint(model.transform.TransformPoint(new Vector3(0, 2, 0))), new Vector3(12, 12, 12));
                }
                TrialSetup.Set(prefab.GetComponent<BossVisuals>(), "animator", animator);
                PrefabUtility.SaveAsPrefabAsset(prefab, BossSetup.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            PreserveExecutioner();
            AssetDatabase.SaveAssetIfDirty(controller);
            AssetDatabase.SaveAssetIfDirty(bodyMaterial); AssetDatabase.SaveAssetIfDirty(swordMaterial);
            Debug.Log("Ash Guardian: rig, 21 clips, original materials and encounter prefab configured. No Play Mode.");
        }

        private static void PreserveExecutioner()
        {
            // Boss IV shares Boss I's rig while retaining its axe and delayed combat presentation.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.ExecutionerPrefab) == null) return;
            var prefab = PrefabUtility.LoadPrefabContents(FinalBossSetup.ExecutionerPrefab);
            try
            {
                var body = prefab.transform.Find("VisualRoot");
                body.Find("RiggedModel").gameObject.SetActive(true);
                foreach (var renderer in body.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = false;
                TrialSetup.Set(prefab.GetComponent<BossVisuals>(), "animator", body.Find("RiggedModel").GetComponent<Animator>());
                PrefabUtility.RemoveUnusedOverrides(new[] { prefab }, InteractionMode.AutomatedAction);
                PrefabUtility.SaveAsPrefabAsset(prefab, FinalBossSetup.ExecutionerPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            Phase4BSetup.AdaptExecutionerRig();
        }

        private static Material Material(string name, string textures, string label, string packedPath)
        {
            var normal = (TextureImporter)AssetImporter.GetAtPath(textures + label + "_normal.PNG");
            if (normal.textureType != TextureImporterType.NormalMap) { normal.textureType = TextureImporterType.NormalMap; normal.SaveAndReimport(); }
            var packed = (TextureImporter)AssetImporter.GetAtPath(packedPath);
            Require(packed != null, "Packed source metallic/smoothness map is missing.");
            if (packed.sRGBTexture) { packed.sRGBTexture = false; packed.SaveAndReimport(); }
            string path = "Assets/03_Materials/Bosses/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/Bosses/HeathFang.mat"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textures + label + "_basecolor.JPEG"));
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textures + label + "_normal.PNG"));
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(packedPath));
            material.SetFloat("_Metallic", 1); material.SetFloat("_Smoothness", 1);
            material.EnableKeyword("_NORMALMAP"); material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        [MenuItem("Contract Slayers/Animations/Check Ash Guardian")]
        public static void Check()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Animation checks are edit-mode only.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.PrefabPath);
            var animator = prefab.GetComponentInChildren<Animator>();
            Require(animator != null && animator.avatar.isValid && !animator.applyRootMotion, "A valid avatar with no root motion is required.");
            Require(new SerializedObject(prefab.GetComponent<BossVisuals>()).FindProperty("animator").objectReferenceValue == animator, "Animator reference is missing.");
            Require(prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 2, "Body and rigid sword must both be skinned to the rig.");
            Require(prefab.transform.Find("VisualRoot").GetComponentsInChildren<MeshRenderer>().All(r => !r.enabled), "Prototype geometry remains visible.");
            Require(prefab.GetComponentsInChildren<Collider>(true).Length == 1, "Animation must not add colliders or touch damage.");
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(c => c.name);
            Require(ClipNames.All(clips.ContainsKey), "Every authored action needs a controller state.");
            foreach (var clip in clips.Values)
                Require(clip.length > 0 && clip.events.Length == 0 && clip.isLooping == Loops(clip.name), "Invalid clip settings: " + clip.name);
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            foreach (float delta in new[] { 1/30f, 1/60f, 1/120f })
                for (int difficulty = 0; difficulty <= 2; difficulty++)
                    for (int phase = 1; phase <= 2; phase++)
                        foreach (var pattern in new[] { BossPattern.Combo, BossPattern.Thrust, BossPattern.Overhead })
                            for (int count = 2; count <= 3; count++)
                                for (int step = 0; step < (pattern == BossPattern.Combo ? count : 1); step++)
                                {
                                    var timing = data.Attack(pattern, step).Timing;
                                    float recovery = data.Recovery(pattern, step, phase, difficulty, count);
                                    int windup = CombatRules.Ticks(timing.Windup, delta), active = CombatRules.Ticks(timing.Active, delta);
                                    Require(BeastVisuals.AttackAnimationTime(timing, recovery, windup-1, delta) < .4f &&
                                        Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup, delta), .4f) &&
                                        Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup+active, delta), .6f) &&
                                        Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup+active+CombatRules.Ticks(recovery,delta), delta), recovery == 0 ? .6f : 1), "Attack poses drift from tick windows.");
                                    Require(clips.ContainsKey(BossVisuals.AnimationName(BossState.Attacking, pattern, step, false)), "An encounter step has no animation.");
                                }
            Require(BossVisuals.AnimationName(BossState.Preparation, BossPattern.Combo, 0, true) !=
                BossVisuals.AnimationName(BossState.Preparation, BossPattern.Combo, 0, false), "Legendary two/three-strike windups must differ.");
            Require(BossVisuals.AnimationName(BossState.Dead, BossPattern.Combo, 0, true) == "Death" &&
                BossVisuals.AnimationName(BossState.PhaseTransition, BossPattern.Overhead, 0, false) == "Phase" &&
                BossVisuals.AnimationName(BossState.Staggered, BossPattern.Thrust, 0, false) == "Stagger", "Interrupting states must override the previous attack pose.");
            CheckPoses(animator, clips);
            var executioner = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.ExecutionerPrefab);
            if (executioner != null)
            {
                var inheritedRig = executioner.transform.Find("VisualRoot/RiggedModel");
                var axe = inheritedRig.GetComponentsInChildren<Renderer>().Single(renderer => renderer.name == "ExecutionAxeHead");
                Require(inheritedRig.gameObject.activeSelf && axe.enabled && axe.transform.parent.name == "SwordSocket" &&
                    new SerializedObject(executioner.GetComponent<BossVisuals>()).FindProperty("animator").objectReferenceValue ==
                    inheritedRig.GetComponent<Animator>() && executioner.GetComponent<AshGuardianEffects>() == null,
                    "Boss IV must retain the shared rig and its own armed presentation.");
            }
            Debug.Log("Ash Guardian checks passed: 21 clips, all attack steps/tick windows at 30/60/120 Hz, fixed root, finite skinning, sword grip and Boss IV compatibility. No gameplay or multiplayer.");
        }

        private static void CheckPoses(Animator original, Dictionary<string, AnimationClip> clips)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var model = UnityEngine.Object.Instantiate(original.gameObject);
            SceneManager.MoveGameObjectToScene(model, scene);
            model.GetComponent<Animator>().enabled = false;
            var baked = new Mesh();
            try
            {
                var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>();
                var sword = renderers.Single(r => r.name.Contains("Sword"));
                Require(sword.sharedMesh.boneWeights.All(w => Mathf.Approximately(w.weight0, 1) && w.weight1 == 0), "Sword weights must be rigid.");
                var root = model.GetComponentsInChildren<Transform>().Single(t => t.name == "Root");
                Vector3 rootPosition = root.localPosition;
                Quaternion rootRotation = root.localRotation;
                foreach (var clip in clips.Values)
                {
                    Vector3[] first = null;
                    float deformation = 0;
                    for (int sample = 0; sample <= 20; sample++)
                    {
                        clip.SampleAnimation(model, clip.length * sample/20f);
                        Require(root.localPosition == rootPosition && Quaternion.Angle(root.localRotation, rootRotation) < .01f, "Animation moves the simulation root: " + clip.name);
                        foreach (var renderer in renderers)
                        {
                            renderer.BakeMesh(baked, true);
                            var vertices = baked.vertices;
                            Require(vertices.All(v => HunterResourceRules.IsFinite(v.x) && HunterResourceRules.IsFinite(v.y) && HunterResourceRules.IsFinite(v.z)), "Nonfinite skinning: " + clip.name);
                            float floor = vertices.Min(v => renderer.transform.TransformPoint(v).y)-model.transform.position.y;
                            Require(floor > -.01f, "Floor penetration: " + clip.name + " " + floor);
                            Require(baked.bounds.size.magnitude < 10, "Exploded skinning: " + clip.name);
                            if (renderer == sword) continue;
                            if (first == null) first = vertices;
                            else for (int i=0; i<vertices.Length; i++) deformation += (vertices[i]-first[i]).sqrMagnitude;
                        }
                    }
                    Require(deformation > .00001f, "Clip does not deform the body: " + clip.name);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked); UnityEngine.Object.DestroyImmediate(model);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Require(bool value, string message)
        { if (!value) throw new InvalidOperationException(message); }
    }
}
