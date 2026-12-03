using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class HeathPacklingSetup
    {
        private const string ModelPath = "Assets/05_Art/Characters/HeathFang/Combat/HeathPackling.fbx";
        private const string ControllerPath = "Assets/04_Animations/Bosses/HeathFang/HeathPackling.controller";
        private const string CoatPath = "Assets/05_Art/Bosses/Boss_2_V2/Boss_2_V2.fbm/Boss_2_V2_basecolor.jpg";
        private const string Art = "Assets/08_VFX/HeathFang/";
        private const string Prefix = "HeathPackling_";
        private static readonly string[] Names = { "Idle", "Trot", "SideLeft", "SideRight", "Form", "Bite", "Hit", "Fall", "Fade" };
        private static bool Loop(string name) => name is "Idle" or "Trot" or "SideLeft" or "SideRight";

        [MenuItem("Contract Slayers/Animations/Configure Heath Packlings")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Packling setup requires Edit Mode.");
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            Require(importer != null, "Export the Heath packling from Blender first.");
            if (!importer.importAnimation || importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = true;
                importer.SaveAndReimport();
            }
            var takes = importer.defaultClipAnimations.Where(clip => clip.takeName.Contains(Prefix)).ToArray();
            foreach (var take in takes)
            {
                take.name = take.takeName.Substring(take.takeName.LastIndexOf(Prefix, StringComparison.Ordinal) + Prefix.Length);
                take.loopTime = Loop(take.name);
                take.lockRootRotation = take.lockRootHeightY = take.lockRootPositionXZ = true;
                take.keepOriginalOrientation = take.keepOriginalPositionY = take.keepOriginalPositionXZ = true;
                take.events = Array.Empty<AnimationEvent>();
            }
            Require(takes.Length == Names.Length && Names.All(name => takes.Any(t => t.name == name)), "Expected all nine authored packling takes.");
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.motionNodeName = "Root";
            importer.optimizeGameObjects = false;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.clipAnimations = takes;
            importer.SaveAndReimport();

            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(clip => Names.Contains(clip.name)).ToDictionary(clip => clip.name);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            foreach (var child in machine.states)
                if (!Names.Contains(child.state.name)) machine.RemoveState(child.state);
            for (int i = 0; i < Names.Length; i++)
            {
                string name = Names[i];
                var state = machine.states.Select(child => child.state).FirstOrDefault(s => s.name == name) ??
                    machine.AddState(name, new Vector3(250 + 175 * (i % 3), 95 + 65 * (i / 3), 0));
                state.motion = clips[name];
                foreach (var transition in state.transitions) state.RemoveTransition(transition);
                if (name == "Idle") machine.defaultState = state;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            var material = Load<Material>(Art + "HeathPacklingBark.mat");
            material.SetTexture("_BaseMap", Load<Texture2D>(CoatPath));
            material.SetFloat("_Coat", 1);
            EditorUtility.SetDirty(material);

            var prefab = PrefabUtility.LoadPrefabContents(HeathCombatSetup.SummonPath);
            try
            {
                var summon = prefab.GetComponent<EncounterSummon>();
                var settings = new SerializedObject(summon);
                var oldWarning = settings.FindProperty("warning").objectReferenceValue as LineRenderer;
                if (oldWarning != null) UnityEngine.Object.DestroyImmediate(oldWarning.gameObject);
                var oldModel = prefab.transform.Find("HeathPackling");
                if (oldModel != null) UnityEngine.Object.DestroyImmediate(oldModel.gameObject);
                var source = Load<GameObject>(ModelPath);
                var existing = prefab.transform.Find("PacklingRig");
                var model = existing != null ? existing.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(source, prefab.transform);
                model.name = "PacklingRig";
                model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                model.transform.localScale = Vector3.one;
                foreach (var child in model.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = prefab.layer;
                if (!model.TryGetComponent(out Animator animator)) animator = model.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().Single();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = animator.fireEvents = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                skin.sharedMaterial = material;
                skin.shadowCastingMode = ShadowCastingMode.On;
                if (!model.TryGetComponent(out HeathPacklingVisual visual)) visual = model.AddComponent<HeathPacklingVisual>();
                TrialSetup.Set(visual, "skin", skin);
                TrialSetup.Set(visual, "muzzle", model.GetComponentsInChildren<Transform>(true).Single(t => t.name == "BiteSocket"));

                var markerTransform = prefab.transform.Find("Bite Telegraph");
                GameObject marker;
                if (markerTransform == null)
                {
                    marker = new GameObject("Bite Telegraph") { layer = prefab.layer };
                    marker.transform.SetParent(prefab.transform, false);
                }
                else marker = markerTransform.gameObject;
                if (!marker.TryGetComponent(out MeshFilter filter)) filter = marker.AddComponent<MeshFilter>();
                filter.sharedMesh = Load<Mesh>(Art + "HeathTelegraphQuad.asset");
                if (!marker.TryGetComponent(out MeshRenderer renderer)) renderer = marker.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Load<Material>(Art + "HeathTelegraph.mat");
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = renderer.enabled = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                TrialSetup.Set(summon, "warning", null);
                TrialSetup.Set(summon, "visualBody", skin);
                TrialSetup.Set(summon, "packlingVisual", visual);
                TrialSetup.Set(summon, "packlingWarning", renderer);
                PrefabUtility.SaveAsPrefabAsset(prefab, HeathCombatSetup.SummonPath, out bool saved);
                Require(saved, "Could not save the packling prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssetIfDirty(controller);
            AssetDatabase.SaveAssetIfDirty(material);
            Debug.Log("Heath packlings configured with nine Generic clips, textured skin and shared bite telegraph.");
        }

        [MenuItem("Contract Slayers/Animations/Check Heath Packlings")]
        public static void Check()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Packling checks require Edit Mode.");
            var prefab = Load<GameObject>(HeathCombatSetup.SummonPath);
            var rig = prefab.GetComponentInChildren<HeathPacklingVisual>();
            var animator = rig.GetComponent<Animator>();
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            Require(rig.IsConfigured && animator.avatar.isValid && !animator.isHuman && !animator.applyRootMotion &&
                prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length == 1 &&
                prefab.GetComponentsInChildren<MeshRenderer>(true).Length == 1 &&
                rig.GetComponentsInChildren<Collider>(true).Length == 0 && rig.GetComponentsInChildren<Fusion.NetworkBehaviour>(true).Length == 0,
                "The visible rig must be an independent cosmetic child.");
            Require(skin.sharedMesh.HasVertexAttribute(VertexAttribute.Color) && skin.sharedMesh.GetIndexCount(0) / 3 < 9700 &&
                AssetDatabase.GetAssetPath(skin.sharedMaterial.GetTexture("_BaseMap")) == CoatPath &&
                Mathf.Approximately(skin.sharedMaterial.GetFloat("_Coat"), 1) && !ShaderUtil.ShaderHasError(skin.sharedMaterial.shader),
                "The final mesh must keep its vertex masks, coat, shader and triangle budget.");
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
            Require(clips.Count == Names.Length && Names.All(name => clips.TryGetValue(name, out var clip) &&
                clip.isLooping == Loop(name) && clip.length > 0 && clip.events.Length == 0 && AssetDatabase.GetAssetPath(clip) == ModelPath),
                "Every state needs its authored in-place clip.");

            var scene = EditorSceneManager.NewPreviewScene();
            var clone = UnityEngine.Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(clone, scene);
            var baked = new Mesh();
            try
            {
                var model = clone.GetComponentInChildren<Animator>();
                model.enabled = false;
                var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
                foreach (var clip in clips.Values)
                {
                    for (int i = 0; i <= 20; i++)
                    {
                        clip.SampleAnimation(model.gameObject, clip.length * i / 20);
                        renderer.BakeMesh(baked, true);
                        float ground = baked.vertices.Min(v => renderer.transform.TransformPoint(v).y);
                        Require(ground is > -.034f and < .055f && model.transform.position == Vector3.zero &&
                            Quaternion.Angle(model.transform.rotation, Quaternion.identity) < .001f,
                            $"Floor contact or root drift in {clip.name}: {ground:F3} m.");
                    }
                }
                var paw = model.GetComponentsInChildren<Transform>().Single(t => t.name == "PawContactL");
                foreach (string name in new[] { "Trot", "SideLeft", "SideRight" })
                {
                    var clip = clips[name];
                    clip.SampleAnimation(model.gameObject, clip.length * .08f);
                    Vector3 start = paw.position;
                    clip.SampleAnimation(model.gameObject, clip.length * .36f);
                    Vector3 travel = paw.position - start;
                    float distance = name == "Trot" ? -travel.z : name == "SideLeft" ? travel.x : -travel.x;
                    float stride = name == "Trot" ? HeathPacklingVisual.TrotStride : HeathPacklingVisual.SideStride;
                    Require(Mathf.Abs(distance - .28f * stride) < .055f && Mathf.Abs(travel.y) < .028f,
                        "Planted paw drifts during " + name + ": " + travel);
                }
                var mouth = model.GetComponentsInChildren<Transform>().Single(t => t.name == "BiteSocket");
                clips["Bite"].SampleAnimation(model.gameObject, clips["Bite"].length * .4f);
                Require(mouth.forward.z > .70f && mouth.position.z > .60f, "Muzzle must reach forward at contact.");
                CheckTelegraph(clone);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
                EditorSceneManager.ClosePreviewScene(scene);
            }
            Debug.Log("Heath packlings passed Edit Mode: nine clips, planted paw travel, mouth contact, cosmetic exit rig and strike sector at 30/60/120 Hz.");
        }

        private static void CheckTelegraph(GameObject clone)
        {
            var actor = new SerializedObject(clone.GetComponent<EncounterSummon>());
            var marker = actor.FindProperty("packlingWarning").objectReferenceValue as MeshRenderer;
            var attack = actor.FindProperty("attack").boxedValue as AttackDefinition;
            Require(marker != null && attack != null && actor.FindProperty("warning").objectReferenceValue == null &&
                marker.sharedMaterial == Load<Material>(Art + "HeathTelegraph.mat") &&
                marker.GetComponent<MeshFilter>().sharedMesh == Load<Mesh>(Art + "HeathTelegraphQuad.asset"),
                "The packling must use the shared Heath ground shader and quad.");
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var sample = typeof(HeathFangEffects).GetMethod("DrawPacklingTelegraph", flags);
            var paint = new MaterialPropertyBlock();
            var properties = new MaterialPropertyBlock();
            foreach (float delta in new[] { 1 / 30f, 1 / 60f, 1 / 120f })
            {
                int impact = CombatRules.Ticks(attack.Timing.Windup, delta);
                int release = impact + CombatRules.Ticks(attack.Timing.Active, delta);
                void Draw(bool striking, int tick) => sample.Invoke(null,
                    new object[] { marker, paint, new Vector3(1, 0, 2), Quaternion.Euler(0, 35, 0), attack, striking, tick, delta });
                Draw(true, impact - 1);
                marker.GetPropertyBlock(properties);
                var footprint = properties.GetVector("_TelegraphSize");
                Require(marker.enabled && properties.GetFloat("_TelegraphActive") == 0 &&
                    Mathf.Approximately(footprint.x, attack.Range) && Mathf.Approximately(footprint.y, attack.Range) &&
                    Mathf.Approximately(footprint.z, Mathf.Sin(attack.Arc * .5f * Mathf.Deg2Rad)) &&
                    Mathf.Approximately(footprint.w, Mathf.Cos(attack.Arc * .5f * Mathf.Deg2Rad)) &&
                    properties.GetFloat("_TelegraphMark") == 4, "Warning sector must match the authoritative range and arc.");
                Draw(true, impact);
                marker.GetPropertyBlock(properties);
                Require(marker.enabled && properties.GetFloat("_TelegraphActive") == 1 &&
                    Mathf.Approximately(BeastVisuals.AttackAnimationTime(attack.Timing, attack.Timing.Recovery, impact, delta), .4f),
                    "The bite pose and impact indicator must start on the same tick.");
                Draw(true, release - 1);
                Require(marker.enabled, "Hide the indicator after the last active tick.");
                Draw(true, release);
                Require(!marker.enabled, "Strike recovery must clear the indicator.");
                Draw(true, impact - 1);
                Draw(false, impact - 1);
                Require(!marker.enabled, "A canceled strike must clear the indicator.");
            }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
