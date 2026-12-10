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
        public const string ModelPath = "Assets/05_Art/Bosses/Boss_2_V2/HeathFang_V2.fbx";
        public const string ControllerPath = "Assets/04_Animations/Bosses/HeathFang/HeathFang.controller";
        private const string PreviewPath = "Assets/02_Prefabs/UI/Previews/HeathFangPreview.prefab";
        private const string MaterialPath = "Assets/03_Materials/Bosses/HeathFang.mat";
        private const string TexturePath = "Assets/05_Art/Bosses/Boss_2_V2/Boss_2_V2.fbm/Boss_2_V2_basecolor.jpg";
        internal const string PaintedMeshPath = "Assets/05_Art/Characters/Stylized/Meshes/HeathFang.asset";
        private const string PaintedTexturePath = "Assets/05_Art/Characters/Stylized/Textures/T_HeathFang_Painted.jpg";
        private const string TakePrefix = "HeathFangV2_";
        internal static readonly string[] ClipNames =
        {
            "Idle", "FuryIdle", "Exhausted", "Walk", "Stalk", "StalkLeft", "StalkRight", "Charge",
            "Bite1", "Bite2", "Bite3", "Rend1", "Rend2", "Rend3", "Tail", "Leap",
            "Thorns", "QuillRain", "TrappingRoots", "PackCall", "Hit", "Stagger", "Crash", "Phase", "Death"
        };
        private static readonly (string Socket, string Bone)[] Sockets =
        {
            ("FX_Mantle", "Chest"), ("FX_Haunch", "Pelvis"), ("FX_Muzzle", "Jaw"),
            ("FX_EyeL", "Head"), ("FX_EyeR", "Head"), ("FX_TailTip", "Tail4"),
            ("FX_PawL", "ForeLPaw"), ("FX_PawR", "ForeRPaw")
        };

        private static bool Loops(string clip) => clip is "Idle" or "FuryIdle" or "Exhausted" or "Walk" or "StalkLeft" or "StalkRight";

        [MenuItem("Contract Slayers/Animations/Configure Colmillo")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Colmillo animation setup is edit-mode only.");
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            Require(importer != null, "Export HeathFang_V2.fbx from the editable Blender rig first.");
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.optimizeGameObjects = false;
            importer.motionNodeName = "Root";
            var takes = importer.defaultClipAnimations.Where(c => c.takeName.Contains(TakePrefix)).ToArray();
            foreach (var clip in takes)
            {
                clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf(TakePrefix, StringComparison.Ordinal) + TakePrefix.Length);
                clip.loopTime = Loops(clip.name);
                clip.loopPose = false;
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                // Simulation owns hits, warnings and sound. No authoritative AnimationEvents.
                clip.events = Array.Empty<AnimationEvent>();
            }
            Require(takes.Length == ClipNames.Length && ClipNames.All(name => takes.Any(clip => clip.name == name)),
                "The Blender export must contain all 25 named takes.");
            importer.clipAnimations = takes;
            importer.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            Require(ClipNames.All(clips.ContainsKey), "An authored clip is missing.");
            Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) ??
                AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            foreach (var child in machine.states)
                if (!ClipNames.Contains(child.state.name)) machine.RemoveState(child.state);
            foreach (string name in ClipNames)
            {
                var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name);
                state.motion = clips[name];
                state.writeDefaultValues = true;
                // BeastVisuals samples and crossfades from Fusion render time; exit timers would compete.
                foreach (var transition in state.transitions) state.RemoveTransition(transition);
                if (name == "Idle") machine.defaultState = state;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            var material = ConfigureMaterial();
            var prefab = PrefabUtility.LoadPrefabContents(BeastSetup.PrefabPath);
            try
            {
                var body = prefab.transform.Find("VisualRoot");
                Require(body != null, "The existing visual root is missing.");
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                var old = body.Find("RiggedModel");
                var model = old != null && PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) == source ? old.gameObject : null;
                var lockPoint = (Transform)new SerializedObject(prefab.GetComponent<BossController>())
                    .FindProperty("lockPoint").objectReferenceValue;
                Require(lockPoint != null, "The encounter needs the existing camera lock point.");
                lockPoint.SetParent(body, true);
                foreach (Transform child in body.Cast<Transform>().ToArray())
                    if (child != lockPoint && child.gameObject != model) UnityEngine.Object.DestroyImmediate(child.gameObject);
                body.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                lockPoint.localPosition = new Vector3(0, 1.64f, .41f);
                if (!model) model = (GameObject)PrefabUtility.InstantiatePrefab(source, body);
                model.name = "RiggedModel";
                model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                model.transform.localScale = Vector3.one;
                var rig = model.GetComponentsInChildren<Transform>(true);
                foreach (var child in rig) child.gameObject.layer = prefab.layer;
                foreach (var pair in Sockets)
                    Require(rig.Count(t => t.name == pair.Socket && t.parent.name == pair.Bone) == 1,
                        "Missing anatomical attachment: " + pair.Socket);
                var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().First();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.sharedMaterial = material;
                    var bounds = new Bounds(renderer.transform.InverseTransformPoint(model.transform.TransformPoint(new Vector3(0, 1.25f, 0))), Vector3.zero);
                    for (int corner = 0; corner < 8; corner++)
                        bounds.Encapsulate(renderer.transform.InverseTransformPoint(model.transform.TransformPoint(new Vector3(
                            (corner & 1) == 0 ? -3.5f : 3.5f, (corner & 2) == 0 ? -.25f : 3.6f, (corner & 4) == 0 ? -3.65f : 3.65f))));
                    renderer.localBounds = bounds;
                }
                TrialSetup.Set(prefab.GetComponent<BeastVisuals>(), "animator", animator);
                PrefabUtility.SaveAsPrefabAsset(prefab, BeastSetup.PrefabPath, out bool saved);
                Require(saved, "Could not save the Heath encounter prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssetIfDirty(controller);
            AssetDatabase.SaveAssetIfDirty(material);
            UiPresentationSetup.BakeHeathPreview();
            Debug.Log("Colmillo: Generic rig, 25 clips, anatomy sockets, encounter and contract preview configured.");
        }

        private static Material ConfigureMaterial()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            Require(texture != null, "The original V2 base color is missing.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", null);
            material.SetTexture("_MetallicGlossMap", null);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_Smoothness", .28f);
            material.DisableKeyword("_NORMALMAP");
            material.DisableKeyword("_METALLICSPECGLOSSMAP");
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
            var body = prefab.transform.Find("VisualRoot");
            var skin = body.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            Require(body.childCount == 2 && body.GetComponentsInChildren<MeshRenderer>(true).Length == 0 &&
                IsAuthoredSurface(skin) && skin.sharedMesh.GetIndexCount(0) == 19464 * 3,
                "The encounter must use a single authored skinned V2 surface on its rig.");
            var rig = animator.GetComponentsInChildren<Transform>(true);
            foreach (var pair in Sockets)
                Require(rig.Count(socket => socket.name == pair.Socket && socket.parent.name == pair.Bone) == 1,
                    "Invalid VFX socket: " + pair.Socket);
            Vector3 muzzle = animator.transform.InverseTransformPoint(rig.Single(t => t.name == "FX_Muzzle").position);
            Vector3 tail = animator.transform.InverseTransformPoint(rig.Single(t => t.name == "FX_TailTip").position);
            Require(muzzle.z > 1.8f && tail.z < -1.8f && muzzle.y is > 1.3f and < 1.8f,
                "The new model must face Unity +Z at the authored encounter scale.");
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(c => c.name);
            Require(clips.Count == ClipNames.Length && ClipNames.All(clips.ContainsKey), "Every state needs its authored clip.");
            foreach (var clip in clips.Values)
            {
                Require(clip.length > 0 && clip.events.Length == 0 && AssetDatabase.GetAssetPath(clip) == ModelPath,
                    "Each clip must come from the new rig and leave impact dispatch to render ticks: " + clip.name);
                Require(clip.isLooping == Loops(clip.name), "Incorrect loop: " + clip.name);
            }
            var preview = AssetDatabase.LoadAssetAtPath<GameObject>(PreviewPath);
            var binding = new SerializedObject(preview.GetComponent<UiPreviewModel>());
            Require(binding.FindProperty("idle").objectReferenceValue == clips["Idle"] &&
                binding.FindProperty("animator").objectReferenceValue == preview.GetComponentInChildren<Animator>() &&
                IsAuthoredSurface(preview.GetComponentInChildren<SkinnedMeshRenderer>()) &&
                preview.GetComponentsInChildren<Collider>().Length == 0, "Preview must use the new model and cosmetic idle.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BeastSetup.DataPath);
            var capsule = prefab.GetComponent<CapsuleCollider>();
            Require(capsule.direction == 2 && Mathf.Approximately(capsule.radius, data.BodyRadius) &&
                Mathf.Approximately(capsule.height, 2 * (data.BodyHalfLength + data.BodyRadius)) &&
                body.GetComponentsInChildren<Collider>(true).Length == 0,
                "The physical body and strike origins must stay on the simulation root.");
            var patterns = new[]
            {
                BossPattern.Charge, BossPattern.Bite, BossPattern.Tail, BossPattern.Leap, BossPattern.Thorns,
                BossPattern.QuillRain, BossPattern.TrappingRoots, BossPattern.PackCall, BossPattern.PredatorStalk, BossPattern.SavageRend
            };
            foreach (float delta in new[] { 1 / 30f, 1 / 60f, 1 / 120f })
                foreach (var pattern in patterns)
                    for (int strikeCount = data.VariableStrikes(pattern) ? 1 : data.Strikes(pattern);
                        strikeCount <= data.Strikes(pattern); strikeCount++)
                        for (int step = 0; step < strikeCount; step++)
                        {
                            var timing = data.Attack(pattern, step).Timing;
                            float recovery = BeastRules.Recovery(data, pattern, step, strikeCount);
                            int windup = CombatRules.Ticks(timing.Windup, delta), active = CombatRules.Ticks(timing.Active, delta);
                            int recoveryTicks = CombatRules.Ticks(recovery, delta);
                            Require(BeastVisuals.AttackAnimationTime(timing, recovery, windup - 1, delta) < .4f &&
                                Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup, delta), .4f) &&
                                Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery, windup + active, delta), .6f) &&
                                Mathf.Approximately(BeastVisuals.AttackAnimationTime(timing, recovery,
                                    windup + active + recoveryTicks, delta), recoveryTicks > 0 ? 1 : .6f),
                                "Attack sections drift from tick windows.");
                            Require(clips.ContainsKey(BeastVisuals.AnimationName(BossState.Attacking, pattern, step)), "Missing encounter animation.");
                            if (data.ActionPattern(pattern, step) == BossPattern.Leap)
                            {
                                int launch = CombatRules.Ticks(Mathf.Max(0, timing.Windup - data.LeapFlightSeconds), delta);
                                float SampleLeap(int tick) => BeastVisuals.LeapAnimationTime(timing, recovery, tick, delta, data.LeapFlightSeconds);
                                Require(Mathf.Approximately(SampleLeap(launch), .16f) && Mathf.Approximately(SampleLeap(windup), .4f) &&
                                    SampleLeap(launch - 1) < .16f && SampleLeap(windup - 1) < .4f,
                                    "Leap takeoff and landing poses must match the simulated motion.");
                            }
                        }
            CheckPoses(animator, clips);
            Debug.Log("Colmillo animation checks passed: 25 clips, preview, collision envelope, bone sockets, " +
                "all attack steps at 30/60/120 Hz, sampled skinning and stride contact.");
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
                        Require(floor > -.055f && floor < .55f, "Unexpected floor penetration or floating pose: " + clip.name + " " + floor);
                        var bounds = new Bounds(renderer.transform.TransformPoint(vertices[0]), Vector3.zero);
                        foreach (var vertex in vertices) bounds.Encapsulate(renderer.transform.TransformPoint(vertex));
                        Require(bounds.size.magnitude < 12, "Exploded skinning bounds: " + clip.name);
                        if (firstPose == null) firstPose = vertices.ToArray();
                        else for (int i = 0; i < vertices.Count; i++) deformation += (vertices[i] - firstPose[i]).sqrMagnitude;
                    }
                    Require(deformation > .000001f, "The imported clip does not deform the mesh: " + clip.name);
                    if (clip.isLooping)
                        Require(vertices.Select((vertex, index) => (vertex - firstPose[index]).sqrMagnitude).Max() < .00001f,
                            "A movement loop must close on the same skinned pose: " + clip.name);
                }
                var bones = model.GetComponentsInChildren<Transform>();
                var mouth = bones.Single(t => t.name == "FX_Muzzle");
                clips["Idle"].SampleAnimation(model, 0);
                Require(Vector3.Dot(mouth.forward, model.transform.forward) > .95f, "The muzzle emitter must face the hunter at rest.");
                clips["PackCall"].SampleAnimation(model, clips["PackCall"].length * .4f);
                Vector3 howl = model.transform.InverseTransformDirection(mouth.forward);
                Require(howl.y > .22f && howl.z > .45f, "The Pack Call effect must follow the rising muzzle: " + howl);
                var paw = bones.Single(t => t.name == "FX_PawL");
                foreach (string name in new[] { "Walk", "StalkLeft", "StalkRight" })
                {
                    var clip = clips[name];
                    clip.SampleAnimation(model, clip.length * .10f);
                    Vector3 start = paw.position;
                    clip.SampleAnimation(model, clip.length * .48f);
                    Vector3 travel = model.transform.InverseTransformVector(paw.position - start);
                    float along = name == "Walk" ? -travel.z : name == "StalkLeft" ? travel.x : -travel.x;
                    float stride = name == "Walk" ? 1.90f : 1.12f;
                    Require(Mathf.Abs(along - .38f * stride) < .095f && Mathf.Abs(travel.y) < .055f,
                        "A planted paw should travel opposite the simulated stride: " + name + " " + travel);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
                UnityEngine.Object.DestroyImmediate(model);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static bool IsAuthoredSurface(SkinnedMeshRenderer skin)
        {
            string mesh = AssetDatabase.GetAssetPath(skin.sharedMesh);
            string texture = AssetDatabase.GetAssetPath(skin.sharedMaterial.GetTexture("_BaseMap"));
            return mesh == ModelPath && texture == TexturePath || mesh == PaintedMeshPath && texture == PaintedTexturePath;
        }

        private static void Require(bool value, string message)
        { if (!value) throw new InvalidOperationException(message); }
    }
}
