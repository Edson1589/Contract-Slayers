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
        public const string ModelPath = "Assets/05_Art/Bosses/Boss_1_V2/Boss_1_V2.fbx";
        public const string ControllerPath = "Assets/04_Animations/Bosses/AshGuardian/AshGuardian.controller";
        private const string PreviewPath = "Assets/02_Prefabs/UI/Previews/AshGuardianPreview.prefab";
        private const string BladeFirePath = "Assets/08_VFX/AshGuardian/AshSwordFire.prefab";
        private const string BodyColor = "Assets/05_Art/Bosses/Boss_1_V2/Boss_1_V2.fbm/Boss_1_V2_basecolor.jpg";
        private static readonly string[] ClipNames = { "Idle", "Fury", "Walk", "TurnLeft", "TurnRight", "CombatLeft", "CombatRight",
            "Slash1", "Slash2", "Slash3", "TripleOpener", "Thrust", "ChargedThrust", "Overhead", "AshCut", "AshEruption",
            "BurningRush", "AshBlast", "BurningTrail", "Hit", "Stagger", "Overload", "Phase", "Ready", "Victory", "Death" };
        private static bool Loops(string name) => name is "Idle" or "Fury" or "Walk" or "TurnLeft" or "TurnRight" or "CombatLeft" or "CombatRight";

        [MenuItem("Contract Slayers/Animations/Configure Ash Guardian")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Animation setup is edit-mode only.");
            Require(File.Exists(ModelPath), "Export the new Guardian rig from Blender first.");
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
            importer.isReadable = true;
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
            Require(new HashSet<string>(takes.Select(take => take.name)).SetEquals(ClipNames), "The export must contain every authored take.");
            importer.clipAnimations = takes;
            importer.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            Require(ClipNames.All(clips.ContainsKey), "An authored clip is missing.");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) ??
                AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            foreach (var state in machine.states.Where(state => !clips.ContainsKey(state.state.name)))
                machine.RemoveState(state.state);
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
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().Single();
            Require(model != null && avatar.isValid && model.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 2,
                "The exported rig must contain the original body and rigid sword.");
            var bodyMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/Bosses/AshGuardian.mat");
            var swordMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/Bosses/AshGuardianSword.mat");
            var firePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BladeFirePath);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(BodyColor);
            Require(bodyMaterial != null && swordMaterial != null && firePrefab != null && albedo != null,
                "The original body color, sword materials and blade flame must be available.");
            bodyMaterial.SetTexture("_BaseMap", albedo);
            bodyMaterial.SetTexture("_MainTex", albedo);
            bodyMaterial.SetTexture("_BumpMap", null);
            bodyMaterial.SetTexture("_MetallicGlossMap", null);
            bodyMaterial.DisableKeyword("_NORMALMAP");
            bodyMaterial.DisableKeyword("_METALLICSPECGLOSSMAP");
            bodyMaterial.SetFloat("_Metallic", .26f);
            bodyMaterial.SetFloat("_Smoothness", .33f);
            EditorUtility.SetDirty(bodyMaterial);

            foreach (string path in new[] { BossSetup.PrefabPath, PreviewPath })
                BindVisuals(path, model, controller, avatar, clips["Idle"], bodyMaterial, swordMaterial, firePrefab);
            AssetDatabase.SaveAssetIfDirty(controller);
            AssetDatabase.SaveAssetIfDirty(bodyMaterial);
            Debug.Log($"Ash Guardian: {clips.Count} new clips, both prefabs and sword effects configured in Edit Mode.");
        }

        private static void BindVisuals(string path, GameObject asset, AnimatorController controller, Avatar avatar,
            AnimationClip idle, Material bodyMaterial, Material swordMaterial, GameObject firePrefab)
        {
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var body = prefab.transform.Find("VisualRoot");
                Require(body != null, "Existing visual root is missing.");
                var existing = body.Find("RiggedModel");
                var model = existing != null && PrefabUtility.GetCorrespondingObjectFromSource(existing.gameObject) == asset
                    ? existing.gameObject : null;
                foreach (var child in body.Cast<Transform>().ToArray())
                    if (child.gameObject != model) UnityEngine.Object.DestroyImmediate(child.gameObject);
                if (model == null) model = (GameObject)PrefabUtility.InstantiatePrefab(asset, body);
                model.name = "RiggedModel";
                body.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                body.localScale = Vector3.one;
                model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                model.transform.localScale = Vector3.one;
                foreach (var child in model.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 2;
                var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var sword = model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "AshGuardianSword");
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.sharedMaterial = renderer == sword ? swordMaterial : bodyMaterial;
                    Vector3 center = renderer.transform.InverseTransformPoint(model.transform.TransformPoint(Vector3.up * 1.9f));
                    renderer.localBounds = new Bounds(center, Vector3.one * (6f / renderer.transform.lossyScale.x));
                }
                if (prefab.TryGetComponent(out BossVisuals visuals))
                {
                    var socket = sword.bones.Single(bone => bone.name == "SwordSocket");
                    var heel = socket.Find("BladeHeel");
                    var tip = socket.Find("BladeTip");
                    Require(heel != null && tip != null, "The sword socket needs both authored blade endpoints.");
                    var flame = FitBladeFire(firePrefab, socket, heel, tip);
                    TrialSetup.Set(visuals, "weaponPivot", socket);
                    TrialSetup.Set(visuals, "crest", null);
                    TrialSetup.Set(visuals, "animator", animator);
                    TrialSetup.Set(visuals, "weaponFlash", sword);
                    var effects = prefab.GetComponent<AshGuardianEffects>();
                    TrialSetup.Set(effects, "bladeFire", flame);
                    TrialSetup.Set(effects, "bladeHeel", heel);
                    TrialSetup.Set(effects, "bladeTip", tip);
                }
                else
                {
                    var preview = prefab.GetComponent<UiPreviewModel>();
                    TrialSetup.Set(preview, "animator", animator);
                    TrialSetup.Set(preview, "idle", idle);
                }
                PrefabUtility.SaveAsPrefabAsset(prefab, path, out bool saved);
                Require(saved, "Could not save " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        private static MeshRenderer FitBladeFire(GameObject source, Transform socket, Transform heel, Transform tip)
        {
            var fire = socket.Find(source.name) ?? ((GameObject)PrefabUtility.InstantiatePrefab(source, socket)).transform;
            Vector3 start = heel.localPosition;
            Vector3 length = tip.localPosition - start;
            Vector3 axis = length.normalized;
            Vector3 normal = Vector3.ProjectOnPlane(Vector3.forward, axis);
            if (normal.sqrMagnitude < .001f) normal = Vector3.ProjectOnPlane(Vector3.right, axis);
            Quaternion rotation = Quaternion.LookRotation(-axis, normal);
            Bounds mesh = fire.GetComponent<MeshFilter>().sharedMesh.bounds;
            float scale = length.magnitude * 1.10f / mesh.size.z;
            fire.localScale = new Vector3(scale * .88f, scale * .88f, scale);
            Vector3 origin = new Vector3(mesh.center.x, mesh.center.y, mesh.max.z);
            fire.SetLocalPositionAndRotation(start - length * .035f - rotation * Vector3.Scale(origin, fire.localScale), rotation);
            fire.gameObject.layer = socket.gameObject.layer;
            var renderer = fire.GetComponent<MeshRenderer>();
            renderer.enabled = false;
            return renderer;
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
            Require(prefab.transform.Find("VisualRoot").childCount == 1, "Prototype geometry remains in the visual root.");
            Require(prefab.GetComponentsInChildren<Collider>(true).Length == 1, "Animation must not add colliders or touch damage.");
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(c => c.name);
            Require(new HashSet<string>(clips.Keys).SetEquals(ClipNames) &&
                clips.Values.All(c => AssetDatabase.GetAssetPath(c) == ModelPath), "Every state must use a take from the new rig.");
            foreach (var clip in clips.Values)
                Require(clip.length > 0 && clip.events.Length == 0 && clip.isLooping == Loops(clip.name), "Invalid clip settings: " + clip.name);
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            foreach (float delta in new[] { 1/30f, 1/60f, 1/120f })
                foreach (var move in data.Ash.Moves)
                {
                    var pattern = move.Pattern;
                    for (int count = 1; count <= data.Strikes(pattern); count++)
                        for (int step = 0; step < count; step++)
                        {
                            var timing = data.Attack(pattern, step).Timing;
                            float recovery = data.Recovery(pattern, step, count);
                            int windup = CombatRules.Ticks(timing.Windup, delta), active = CombatRules.Ticks(timing.Active, delta);
                            Require(BeastVisuals.AttackAnimationTime(timing, recovery, windup-1, delta) < .4f &&
                                Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup, delta), .4f) &&
                                Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup+active, delta), .6f) &&
                                Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup+active+CombatRules.Ticks(recovery,delta), delta), recovery == 0 ? .6f : 1), "Attack poses drift from tick windows.");
                            string name = BossVisuals.AnimationName(BossState.Attacking, data.ActionPattern(pattern, step), step, false);
                            Require(clips.ContainsKey(name), "An encounter step has no animation: " + name);
                        }
                }
            Require(BossVisuals.AnimationName(BossState.Preparation, BossPattern.Combo, 0, true) !=
                BossVisuals.AnimationName(BossState.Preparation, BossPattern.Combo, 0, false), "Legendary two/three-strike windups must differ.");
            Require(BossVisuals.AnimationName(BossState.Dead, BossPattern.Combo, 0, true) == "Death" &&
                BossVisuals.AnimationName(BossState.PhaseTransition, BossPattern.Overhead, 0, false) == "Phase" &&
                BossVisuals.AnimationName(BossState.Staggered, BossPattern.Thrust, 0, false) == "Stagger" &&
                BossVisuals.AnimationName(BossState.Overloaded, BossPattern.Thrust, 0, false) == "Overload",
                "Interrupting states must override the previous attack pose.");
            CheckPoses(animator, clips, data.Ash.PhaseIgnitionFraction);
            var preview = AssetDatabase.LoadAssetAtPath<GameObject>(PreviewPath);
            var previewBinding = new SerializedObject(preview.GetComponent<UiPreviewModel>());
            Require(previewBinding.FindProperty("idle").objectReferenceValue == clips["Idle"] &&
                previewBinding.FindProperty("animator").objectReferenceValue == preview.GetComponentInChildren<Animator>() &&
                preview.transform.Find("VisualRoot").childCount == 1, "The contract preview must use the new rig and idle.");
            var executioner = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.ExecutionerPrefab);
            if (executioner != null)
            {
                var crypt = executioner.GetComponentsInChildren<Animator>(true);
                Require(crypt.Length == 1 &&
                    AssetDatabase.GetAssetPath(crypt[0].runtimeAnimatorController) == CryptAnimationSetup.Controller &&
                    executioner.GetComponent<AshGuardianEffects>() == null,
                    "Boss IV must retain its dedicated animation and effects.");
            }
            Debug.Log($"Ash Guardian checks passed: {clips.Count} clips, every attack at 30/60/120 Hz, fixed root, grounded skinning, blade contacts and preview.");
        }

        private static void CheckPoses(Animator original, Dictionary<string, AnimationClip> clips, float ignition)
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
                var tip = model.GetComponentsInChildren<Transform>().Single(t => t.name == "BladeTip");
                Vector3 rootPosition = root.localPosition;
                Quaternion rootRotation = root.localRotation;
                foreach (var clip in clips.Values)
                {
                    Vector3[] first = null;
                    float deformation = 0;
                    for (int sample = 0; sample <= 20; sample++)
                    {
                        clip.SampleAnimation(model, clip.length * sample/20f);
                        Require(Vector3.Distance(root.localPosition, rootPosition) < .001f && Quaternion.Angle(root.localRotation, rootRotation) < .05f,
                            "Animation moves the simulation root: " + clip.name);
                        foreach (var renderer in renderers)
                        {
                            renderer.BakeMesh(baked);
                            var vertices = baked.vertices;
                            Require(vertices.All(v => HunterResourceRules.IsFinite(v.x) && HunterResourceRules.IsFinite(v.y) && HunterResourceRules.IsFinite(v.z)), "Nonfinite skinning: " + clip.name);
                            float floor = vertices.Min(v => renderer.transform.TransformPoint(v).y)-model.transform.position.y;
                            Require(floor > -.024f, "Floor penetration: " + clip.name + " " + floor);
                            Require(Vector3.Scale(baked.bounds.size, renderer.transform.lossyScale).magnitude < 7, "Exploded skinning: " + clip.name);
                            if (renderer == sword) continue;
                            if (first == null) first = vertices;
                            else for (int i=0; i<vertices.Length; i++) deformation += (vertices[i]-first[i]).sqrMagnitude;
                        }
                    }
                    Require(deformation > .00001f, "Clip does not deform the body: " + clip.name);
                }
                CheckWalk(model, clips["Walk"], Vector3.forward * BossVisuals.AshWalkCycleMeters);
                CheckWalk(model, clips["CombatLeft"], new Vector3(-1, 0, .075f).normalized * BossVisuals.AshStrafeCycleMeters);
                CheckWalk(model, clips["CombatRight"], new Vector3(1, 0, .075f).normalized * BossVisuals.AshStrafeCycleMeters);
                foreach (var (name, time) in new[] { ("Phase", ignition), ("Overhead", .4f), ("AshEruption", .4f),
                             ("BurningTrail", .4f), ("BurningTrail", .5f), ("BurningTrail", .6f) })
                {
                    clips[name].SampleAnimation(model, clips[name].length * time);
                    Require(tip.position.y - model.transform.position.y < .16f, "The fire contact is above the floor: " + name);
                }
                clips["Thrust"].SampleAnimation(model, clips["Thrust"].length * .4f);
                Require(Vector3.Dot(model.transform.forward, tip.position - model.transform.position) > 1.8f,
                    "The thrust must reach into the forward telegraph.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked); UnityEngine.Object.DestroyImmediate(model);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void CheckWalk(GameObject model, AnimationClip walk, Vector3 cycleTravel)
        {
            var bones = model.GetComponentsInChildren<Transform>();
            Vector3 travel = model.transform.TransformDirection(cycleTravel);
            foreach (var (bone, contactStart) in new[] { ("Left_Foot", .18f), ("Right_Foot", .68f) })
            {
                var foot = bones.Single(t => t.name == bone);
                walk.SampleAnimation(model, 0);
                Vector3 firstPosition = foot.position;
                Quaternion firstRotation = foot.rotation;
                walk.SampleAnimation(model, walk.length * .9995f);
                Require(Vector3.Distance(firstPosition, foot.position) < .01f && Quaternion.Angle(firstRotation, foot.rotation) < .6f,
                    walk.name + " jumps at the loop seam on " + bone);

                walk.SampleAnimation(model, walk.length * contactStart);
                Vector3 contact = foot.position;
                for (int i = 1; i <= 8; i++)
                {
                    float phase = i * .0325f;
                    walk.SampleAnimation(model, walk.length * (contactStart + phase));
                    Vector3 planted = foot.position + travel * phase;
                    Require(Vector3.Distance(planted, contact) < .035f, walk.name + " slides during flat contact on " + bone);
                }
            }

            var hips = bones.Single(t => t.name == "Hips");
            walk.SampleAnimation(model, 0);
            Quaternion contactRotation = hips.localRotation;
            float left = float.PositiveInfinity, right = float.NegativeInfinity;
            for (int i = 0; i <= 24; i++)
            {
                walk.SampleAnimation(model, walk.length * i / 24f);
                float lateral = model.transform.InverseTransformPoint(hips.position).x;
                left = Mathf.Min(left, lateral);
                right = Mathf.Max(right, lateral);
                Require(Quaternion.Angle(contactRotation, hips.localRotation) < 10, walk.name + " twists the hips too far.");
            }
            Require(right - left < .09f, walk.name + " shifts the hips too far sideways.");
        }

        private static void Require(bool value, string message)
        { if (!value) throw new InvalidOperationException(message); }
    }
}
