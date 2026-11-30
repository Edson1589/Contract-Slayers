using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class BeastAnimationSetup
    {
        public const string ModelPath = "Assets/05_Art/Bosses/Boss_2/HeathFang_Rig.fbx";
        public const string ControllerPath = "Assets/04_Animations/Bosses/HeathFang/HeathFang.controller";
        private const string MaterialPath = "Assets/03_Materials/Bosses/HeathFang.mat";
        private const string TexturePath = "Assets/05_Art/Bosses/Boss_2/tripo_convert_04e7d531-35a7-4807-a68d-d33d645591ab.fbm/";
        private const string PackedPath = "Assets/05_Art/Bosses/Boss_2/HeathFang_MetallicSmoothness.png";
        internal static readonly string[] ClipNames =
            { "Idle", "Walk", "Charge", "Bite1", "Bite2", "Bite3", "Tail", "Leap", "Hit", "Stagger", "Phase", "Death" };

        [MenuItem("Contract Slayers/Animations/Configure Colmillo")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Colmillo animation setup is edit-mode only.");
            Require(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) != null, "Export HeathFang_Rig.fbx from Blender first.");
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
            var takes = importer.defaultClipAnimations.Where(c => c.takeName.Contains("HeathFang_")).ToArray();
            foreach (var clip in takes)
            {
                clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf("HeathFang_", StringComparison.Ordinal) + 10);
                clip.loopTime = clip.name == "Idle" || clip.name == "Walk";
                clip.loopPose = false;
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                // Simulation owns hits, warnings and sound. No authoritative AnimationEvents.
                clip.events = Array.Empty<AnimationEvent>();
            }
            Require(takes.Length == ClipNames.Length, "The Blender export must contain all twelve takes.");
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
                // BeastVisuals samples and crossfades from Fusion render time; exit timers would compete.
                foreach (var transition in state.transitions) state.RemoveTransition(transition);
                if (name == "Idle") machine.defaultState = state;
            }
            EditorUtility.SetDirty(controller);
            var material = ConfigureMaterial();
            var prefab = PrefabUtility.LoadPrefabContents(BeastSetup.PrefabPath);
            try
            {
                var body = prefab.transform.Find("VisualRoot");
                Require(body != null, "The existing visual root is missing.");
                var oldModel = body.Find("RiggedModel");
                if (oldModel != null) UnityEngine.Object.DestroyImmediate(oldModel.gameObject);
                foreach (var renderer in body.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                body.localPosition = Vector3.zero;
                body.localRotation = Quaternion.identity;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), body);
                model.name = "RiggedModel";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                foreach (var child in model.GetComponentsInChildren<Transform>()) child.gameObject.layer = 2;
                var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().First();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.sharedMaterial = material;
                    var bounds = new Bounds(renderer.transform.InverseTransformPoint(model.transform.TransformPoint(new Vector3(0, 1.5f, 0))), Vector3.zero);
                    for (int corner = 0; corner < 8; corner++)
                        bounds.Encapsulate(renderer.transform.InverseTransformPoint(model.transform.TransformPoint(new Vector3(
                            (corner & 1) == 0 ? -4 : 4, (corner & 2) == 0 ? -2.5f : 5.5f, (corner & 4) == 0 ? -4 : 4))));
                    renderer.localBounds = bounds;
                }
                TrialSetup.Set(prefab.GetComponent<BeastVisuals>(), "animator", animator);
                PrefabUtility.SaveAsPrefabAsset(prefab, BeastSetup.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssetIfDirty(controller);
            AssetDatabase.SaveAssetIfDirty(material);
            Debug.Log("Colmillo: Generic rig, twelve clips, render-time crossfades and existing encounter prefab configured. No Play Mode.");
        }

        private static Material ConfigureMaterial()
        {
            var normal = (TextureImporter)AssetImporter.GetAtPath(TexturePath + "Boss_02_normal.PNG");
            if (normal.textureType != TextureImporterType.NormalMap)
            { normal.textureType = TextureImporterType.NormalMap; normal.SaveAndReimport(); }
            var packed = (TextureImporter)AssetImporter.GetAtPath(PackedPath);
            Require(packed != null, "Export the packed metallic/smoothness map from Blender first.");
            if (packed.sRGBTexture) { packed.sRGBTexture = false; packed.SaveAndReimport(); }
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "Boss_02_basecolor.JPEG"));
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "Boss_02_normal.PNG"));
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PackedPath));
            material.SetFloat("_Metallic", 1);
            material.SetFloat("_Smoothness", 1);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        [MenuItem("Contract Slayers/Animations/Check Colmillo")]
        public static void Check()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Animation checks are edit-mode only.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeastSetup.PrefabPath);
            var animator = prefab.GetComponentInChildren<Animator>();
            Require(animator != null && animator.avatar.isValid && !animator.isHuman && !animator.applyRootMotion,
                "Colmillo must use a valid Generic avatar with no root motion.");
            Require(new SerializedObject(prefab.GetComponent<BeastVisuals>()).FindProperty("animator").objectReferenceValue == animator,
                "BeastVisuals must drive the actual prefab Animator.");
            Require(prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 1 &&
                prefab.transform.Find("VisualRoot").GetComponentsInChildren<MeshRenderer>().All(r => !r.enabled), "Only the authored model should be visible.");
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(c => c.name);
            Require(ClipNames.All(clips.ContainsKey), "Every state needs its authored clip.");
            foreach (var clip in clips.Values)
            {
                Require(clip.length > 0 && clip.events.Length == 0, "Invalid clip or gameplay animation event: " + clip.name);
                Require(clip.isLooping == (clip.name == "Idle" || clip.name == "Walk"), "Incorrect loop: " + clip.name);
            }
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BeastSetup.DataPath);
            foreach (float delta in new[] { 1 / 30f, 1 / 60f, 1 / 120f })
                for (int difficulty = 0; difficulty <= 2; difficulty++)
                    for (int phase = 1; phase <= 2; phase++)
                        foreach (var pattern in new[] { BossPattern.Charge, BossPattern.Bite, BossPattern.Tail, BossPattern.Leap })
                            for (int step = 0; step < (difficulty == 2 && pattern == BossPattern.Charge ? 2 : data.Strikes(pattern, phase, difficulty)); step++)
                            {
                                var timing = data.Attack(pattern, step).Timing;
                                float recovery = data.Recovery(pattern, step, phase, difficulty);
                                if (difficulty == 2 && pattern == BossPattern.Charge)
                                    recovery = EncounterConditionRules.ChargeRecovery(EncounterCondition.ContinuousStalking, pattern, step, 2,
                                        step == 0 ? data.ChargeLinkRecovery : recovery);
                                int windup = CombatRules.Ticks(timing.Windup, delta), active = CombatRules.Ticks(timing.Active, delta);
                                int recoveryTicks = CombatRules.Ticks(recovery, delta);
                                Require(BeastVisuals.AttackAnimationTime(timing, recovery, windup - 1, delta) < .4f &&
                                    Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup, delta), .4f) &&
                                    Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup + active, delta), .6f) &&
                                    Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery,
                                        windup + active + recoveryTicks, delta), recoveryTicks > 0 ? 1 : .6f),
                                    "Attack sections drift from tick windows.");
                                Require(clips.ContainsKey(BeastVisuals.AnimationName(BossState.Attacking, pattern, step)), "Missing difficulty/phase animation.");
                            }
            CheckPoses(animator, clips);
            Debug.Log("Colmillo animation checks passed: clips/references, tick windows at 30/60/120 Hz, all difficulty steps, sampled skinning and fixed root. No gameplay or multiplayer executed.");
        }

        private static void CheckPoses(Animator original, System.Collections.Generic.Dictionary<string, AnimationClip> clips)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var model = UnityEngine.Object.Instantiate(original.gameObject);
            SceneManager.MoveGameObjectToScene(model, scene);
            model.GetComponent<Animator>().enabled = false;
            var mesh = new Mesh();
            try
            {
                Vector3 position = model.transform.position;
                Quaternion rotation = model.transform.rotation;
                var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
                var vertices = new System.Collections.Generic.List<Vector3>();
                foreach (var clip in clips.Values)
                {
                    Vector3[] firstPose = null;
                    float deformation = 0;
                    for (int sample = 0; sample <= 20; sample++)
                    {
                        clip.SampleAnimation(model, clip.length * sample / 20f);
                        renderer.BakeMesh(mesh, true);
                        mesh.GetVertices(vertices);
                        Require(vertices.All(v => HunterResourceRules.IsFinite(v.x) && HunterResourceRules.IsFinite(v.y) &&
                            HunterResourceRules.IsFinite(v.z)), "Nonfinite deformation: " + clip.name);
                        Require(model.transform.position == position && Quaternion.Angle(model.transform.rotation, rotation) < .001f,
                            "A clip displaced the model root: " + clip.name);
                        float floor = vertices.Min(v => renderer.transform.TransformPoint(v).y) - position.y;
                        Require(floor > -.07f && floor < 1, "Unexpected floor penetration or floating pose: " + clip.name + " " + floor);
                        var bounds = new Bounds(renderer.transform.TransformPoint(vertices[0]), Vector3.zero);
                        foreach (var vertex in vertices) bounds.Encapsulate(renderer.transform.TransformPoint(vertex));
                        Require(bounds.size.magnitude < 12, "Exploded skinning bounds: " + clip.name);
                        if (firstPose == null) firstPose = vertices.ToArray();
                        else for (int i = 0; i < vertices.Count; i++) deformation += (vertices[i] - firstPose[i]).sqrMagnitude;
                    }
                    Require(deformation > .000001f, "The imported clip does not deform the mesh: " + clip.name);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
                UnityEngine.Object.DestroyImmediate(model);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Require(bool value, string message)
        { if (!value) throw new InvalidOperationException(message); }
    }
}
