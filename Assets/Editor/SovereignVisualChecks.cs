using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using static ContractSlayers.Editor.SovereignVisualSetup;

namespace ContractSlayers.Editor
{
    public static class SovereignVisualChecks
    {
        [MenuItem("Contract Slayers/Validate Ruin Sovereign model and animations (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit Mode is required.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.SovereignPrefab);
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.SovereignData);
            CheckPrefab(prefab, data);
            var preview = AssetDatabase.LoadAssetAtPath<GameObject>(Preview);
            var view = new SerializedObject(preview.GetComponent<UiPreviewModel>());
            Require(preview.transform.childCount == 1 && preview.transform.GetChild(0).name == ModelName &&
                (view.FindProperty("animator").objectReferenceValue as Animator)?.avatar.isValid == true &&
                (view.FindProperty("idle").objectReferenceValue as AnimationClip)?.name == "Idle", "The preview uses the final rig and idle.");
            Debug.Log("Ruin Sovereign rig, 28 takes, Fusion strike timing, core alignment and gait verified in Edit Mode.");
        }

        internal static void CheckPrefab(GameObject prefab, BossCombatDefinition data)
        {
            var stage = EditorSceneManager.NewPreviewScene();
            var baked = new Mesh();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                Require(root.transform.Find("GuardianVisualRoot") == null && root.GetComponent<GuardianVisuals>() == null &&
                    root.GetComponent<SovereignVisuals>() != null, "The provisional body and procedural pose driver were replaced.");
                var model = root.transform.Find(ModelName);
                var animator = model.GetComponent<Animator>();
                var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
                var original = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Boss_5.fbx").GetComponentInChildren<MeshFilter>().sharedMesh;
                var texture = skin.sharedMaterial.GetTexture("_BaseMap");
                bool originalSkin = skin.sharedMesh.GetIndexCount(0) == original.GetIndexCount(0) &&
                    texture == AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Boss_5.fbm/Boss_5_basecolor.jpg");
                bool paintedSkin = skin.sharedMesh == AssetDatabase.LoadAssetAtPath<Mesh>("Assets/05_Art/Characters/Stylized/Meshes/RuinSovereign.asset") &&
                    texture == AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/05_Art/Characters/Stylized/Textures/T_RuinSovereign_Painted.jpg");
                Require(animator.avatar.isValid && !animator.avatar.isHuman && !animator.applyRootMotion &&
                    skin.bones.Length >= 28 && (originalSkin || paintedSkin) && skin.sharedMaterial.GetTexture("_EmissionMap") != null &&
                    model.GetComponentsInChildren<Collider>(true).Length == 0, "The authored skin uses the Generic rig with a separate simulation root.");
                Require(skin.bounds.size.y is > 4.8f and < 6.1f && skin.bounds.center.y is > 1.7f and < 2.5f,
                    "Skinned culling bounds use the encounter scale: " + skin.bounds);
                var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
                var controller = (AnimatorController)animator.runtimeAnimatorController;
                Require(clips.Count == 28 && controller.layers[0].stateMachine.states.Length == clips.Count &&
                    controller.layers[0].stateMachine.defaultState.name == "Idle", "All animation takes are mapped to Animator states.");

                foreach (var tactic in data.Tactics.Moves)
                {
                    for (int step = 0; step < LaterBossRules.Strikes(tactic.Pattern); step++)
                    {
                        string name = SovereignVisuals.ClipName(BossState.Attacking, tactic.Pattern, step, 3);
                        var clip = clips[name];
                        float contact = Mark(clip, SovereignVisuals.ContactEvent);
                        float recovery = Mark(clip, SovereignVisuals.RecoveryEvent);
                        Require(Mathf.Abs(contact - SovereignVisuals.Contact) < .01f &&
                            Mathf.Abs(recovery - SovereignVisuals.Recovery) < .01f, "Authored contact and recovery markers for " + name);
                        int count = data.Strikes(tactic.Pattern);
                        for (int phase = 1; phase <= data.Tactics.Phases.Length; phase++)
                        {
                            var timing = data.StrikeTiming(tactic.Pattern, step, phase);
                            float rest = data.StrikeRecovery(tactic.Pattern, step, count, phase);
                            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
                            {
                                int hit = CombatRules.Ticks(timing.Windup, delta);
                                int release = hit + CombatRules.Ticks(timing.Active, delta);
                                Require(MonolithVisuals.AttackTime(timing, rest, hit - 1, delta, contact, recovery) < contact &&
                                    Mathf.Approximately(MonolithVisuals.AttackTime(timing, rest, hit, delta, contact, recovery), contact) &&
                                    Mathf.Approximately(MonolithVisuals.AttackTime(timing, rest, release, delta, contact, recovery), recovery),
                                    $"Pose boundaries align with phase {phase} combat ticks for {name}.");
                            }
                        }
                    }
                }

                var owner = new SerializedObject(root.GetComponent<BossController>());
                var core = (BoxCollider)owner.FindProperty("monolithCore").objectReferenceValue;
                Require(core.transform.parent == root.transform && core.isTrigger && !core.enabled && root.GetComponent<CapsuleCollider>().height == Height,
                    "Body and localized hurtbox are simulation-owned.");
                var coreSocket = Bone(model, "CoreSocket");
                foreach (var name in new[] { "Collapse", "Pulse", "RuinVortex", "RuinFinale" })
                {
                    var clip = clips[name];
                    for (int i = 0; i <= 8; i++)
                    {
                        clip.SampleAnimation(model.gameObject, clip.length * Mathf.Lerp(SovereignVisuals.Recovery, .985f, i / 8f));
                        var point = core.transform.InverseTransformPoint(coreSocket.position) - core.center;
                        Require(Mathf.Abs(point.y) <= core.size.y * .5f && Mathf.Abs(point.z) <= core.size.z * .5f &&
                            Mathf.Abs(point.x) <= core.size.x * .5f, "The exposed chest sits inside its hurtbox: " + name + " " + point);
                    }
                }
                foreach (var name in new[] { "Walk", "CombatLeft", "CombatRight" })
                {
                    var clip = clips[name];
                    var feet = clip.events.Where(e => e.functionName == SovereignVisuals.FootEvent).ToArray();
                    Require(clip.isLooping && feet.Length == 2 && feet[0].intParameter != feet[1].intParameter,
                        "A looping gait has two alternating sole contacts.");
                    CheckPlantedFoot(clip, model, Bone(model, "SoleSocket.L"), .09f);
                    CheckPlantedFoot(clip, model, Bone(model, "SoleSocket.R"), .59f);
                }
                foreach (var clip in clips.Values)
                {
                    clip.SampleAnimation(model.gameObject, clip.length * (clip.name == "Death" ? .65f : .42f));
                    skin.BakeMesh(baked, false);
                    var origin = skin.transform.position;
                    var orientation = skin.transform.rotation;
                    var vertices = baked.vertices;
                    var floor = new Bounds(origin + orientation * vertices[0], Vector3.zero);
                    foreach (var vertex in vertices) floor.Encapsulate(origin + orientation * vertex);
                    Require(float.IsFinite(floor.size.sqrMagnitude) && floor.size.y is > 2f and < 5.4f && floor.min.y > -.018f &&
                        Mathf.Abs(model.localPosition.sqrMagnitude) < .000001f && Quaternion.Angle(model.localRotation, Quaternion.identity) < .01f &&
                        root.transform.position == Vector3.zero, "Grounded skinned pose with no root drift: " + clip.name + " " + floor);
                }
            }
            finally
            {
                Object.DestroyImmediate(baked);
                EditorSceneManager.ClosePreviewScene(stage);
            }
        }

        private static void CheckPlantedFoot(AnimationClip clip, Transform model, Transform sole, float start)
        {
            float direction = clip.name == "CombatLeft" ? -1 : 1;
            Vector3 axis = clip.name == "Walk" ? model.forward : model.right * direction;
            float cycleDistance = (clip.name == "Walk" ? SovereignVisuals.WalkStride : SovereignVisuals.StrafeStride) * Height;
            clip.SampleAnimation(model.gameObject, clip.length * start);
            Vector3 before = sole.position;
            clip.SampleAnimation(model.gameObject, clip.length * (start + .29f));
            Vector3 after = sole.position;
            float drift = Vector3.Dot(after - before, axis) + .29f * cycleDistance;
            Require(Mathf.Abs(drift) < .13f && Mathf.Abs(before.y - after.y) < .07f, "Planted sole drift for " + clip.name + ": " + drift);
        }

        private static float Mark(AnimationClip clip, string name) => clip.events.Single(e => e.functionName == name).time / clip.length;
    }
}
