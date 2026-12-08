using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ContractSlayers.Editor
{
    public static class HunterAnimationChecks
    {
        private const string PrefabPath = "Assets/02_Prefabs/Player/Hunter.prefab";

        [MenuItem("Contract Slayers/Validate Hunter Animations (Edit Mode)")]
        public static void Run()
        {
            TrialSetup.ValidateHunterVisual();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var hunter = prefab.GetComponent<HunterController>();
            var animator = prefab.GetComponentInChildren<Animator>();
            var controller = (AnimatorController)animator.runtimeAnimatorController;
            var importer = (ModelImporter)AssetImporter.GetAtPath(HunterAnimationSetup.MotionPath);
            Require(importer.avatarSetup == ModelImporterAvatarSetup.CopyFromOther && importer.sourceAvatar == animator.avatar,
                "The new clips must use the original Hunter avatar.");

            foreach (HunterPose pose in Enum.GetValues(typeof(HunterPose)))
            {
                if (pose == HunterPose.None) continue;
                string layer = HunterController.IsUpperPose(pose) ? HunterController.UpperPoseLayer : HunterController.FullPoseLayer;
                var state = controller.layers.Single(item => item.name == layer).stateMachine.states.Single(item => item.state.name == pose.ToString()).state;
                Require(state.motion is AnimationClip { isHumanMotion: true } clip && clip.length > .07f &&
                    state.timeParameterActive && state.timeParameter == HunterController.PoseTimePrefix + pose,
                    "Missing Humanoid clip or tick clock for " + pose);
            }
            var upper = controller.layers.Single(item => item.name == HunterController.UpperPoseLayer).avatarMask;
            Require(upper.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm) &&
                !upper.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Root) && !upper.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg) &&
                !upper.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg), "Upper-body poses must preserve locomotion and the root.");
            foreach (var clip in importer.clipAnimations)
            {
                string name = clip.name.Substring("Hunter_".Length);
                Require(clip.lockRootRotation && clip.lockRootHeightY && clip.lockRootPositionXZ && clip.events.Length == 0 &&
                    clip.loopTime == HunterAnimationSetup.IsLoop(name), "Incorrect clip import: " + clip.name);
            }

            ValidateTiming(hunter.Combat);
            ValidateEquipment(prefab, animator);
            ValidatePlayback(prefab, controller);
            ValidateDeath();
            Debug.Log($"Hunter animation: PASS ({importer.clipAnimations.Length} new Humanoid clips, directional gait, tick poses, sockets and fall).");
        }

        private static void ValidateTiming(CombatDefinition combat)
        {
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                foreach (var attack in combat.LightAttacks.Append(combat.HeavyAttack))
                    CheckPhase(attack.Timing, delta, HunterController.AttackContactPose, HunterController.AttackFollowThroughPose);
                CheckPhase(combat.Heal, delta, HunterController.FlaskApplicationPose, HunterController.FlaskFollowThroughPose);
                CheckPhase(combat.Dodge, delta, 0, HunterController.DodgeFollowThroughPose);
            }
            Require(HunterController.DodgePose(Vector3.forward) == HunterPose.DodgeForward &&
                HunterController.DodgePose(Vector3.back) == HunterPose.DodgeBackward &&
                HunterController.DodgePose(Vector3.left) == HunterPose.DodgeLeft &&
                HunterController.DodgePose(Vector3.right) == HunterPose.DodgeRight,
                "Dash animation must match direction without changing the KCC heading.");
        }

        private static void CheckPhase(ActionTiming timing, float delta, float contact, float followThrough)
        {
            int start = CombatRules.Ticks(timing.Windup, delta);
            int end = start + CombatRules.Ticks(timing.Active, delta);
            Require(Mathf.Approximately(HunterController.TimedPose(timing, start, delta, contact, followThrough), contact) &&
                Mathf.Approximately(HunterController.TimedPose(timing, end, delta, contact, followThrough), followThrough) &&
                Mathf.Approximately(HunterController.TimedPose(timing, CombatRules.TotalTicks(timing, delta), delta, contact, followThrough), 1),
                "The contact pose must line up with the simulation phase edges.");
        }

        private static void ValidateEquipment(GameObject prefab, Animator animator)
        {
            var visual = new SerializedObject(prefab.GetComponent<HunterCombatVisuals>());
            var sword = (Transform)visual.FindProperty("swordPivot").objectReferenceValue;
            var shield = (Transform)visual.FindProperty("shieldPivot").objectReferenceValue;
            var carry = (Transform)visual.FindProperty("shieldCarry").objectReferenceValue;
            var hand = (Transform)visual.FindProperty("flaskHand").objectReferenceValue;
            var flask = (GameObject)visual.FindProperty("flask").objectReferenceValue;
            Require(sword.parent == animator.GetBoneTransform(HumanBodyBones.RightHand) &&
                shield.parent == animator.GetBoneTransform(HumanBodyBones.LeftHand) && hand.parent == shield.parent &&
                carry.parent == animator.GetBoneTransform(HumanBodyBones.Chest) && flask.transform.parent == hand &&
                !flask.activeSelf, "Hunter equipment socket or resting state is incorrect.");
        }

        private static void ValidatePlayback(GameObject prefab, RuntimeAnimatorController asset)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var graph = PlayableGraph.Create("Hunter Action Preview");
            var mesh = new Mesh();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var animator = instance.GetComponentInChildren<Animator>();
                var renderer = animator.GetComponentInChildren<SkinnedMeshRenderer>();
                Vector3 root = animator.transform.position;
                var playback = AnimatorControllerPlayable.Create(graph, asset);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "Hunter", animator);
                output.SetSourcePlayable(playback);
                graph.Play();

                float floor = instance.transform.position.y;
                foreach (var gait in new[] { HunterGait.StrafeLeft, HunterGait.StrafeRight, HunterGait.Backward })
                {
                    playback.SetInteger(HunterController.GaitParameter, (int)gait);
                    playback.SetFloat("Speed", 2);
                    playback.SetFloat("PlaybackSpeed", 1);
                    playback.Play("Base Layer.Walk", 0, 0);
                    for (int frame = 0; frame < 10; frame++) graph.Evaluate(.025f);
                    Require(playback.GetCurrentAnimatorClipInfo(0).Any(item => item.clip.name == "Hunter_" + gait),
                        "Directional transition failed: " + gait);
                    float lowest = float.PositiveInfinity, highest = float.NegativeInfinity;
                    for (int frame = 0; frame < 23; frame++)
                    {
                        playback.Play("Base Layer." + gait, 0, frame / 23f);
                        graph.Evaluate(0);
                        renderer.BakeMesh(mesh);
                        float sole = mesh.vertices.Min(v => renderer.transform.TransformPoint(v).y) - floor;
                        lowest = Mathf.Min(lowest, sole);
                        highest = Mathf.Max(highest, sole);
                    }
                    Require(lowest > -.055f && highest < .06f, $"{gait} floor clearance {lowest:F3} to {highest:F3} m.");
                }

                int actionLayer = playback.GetLayerIndex(HunterController.FullPoseLayer);
                playback.SetLayerWeight(actionLayer, 1);
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                playback.Play(HunterController.FullPoseLayer + "." + HunterPose.Heavy, actionLayer, 0);
                playback.SetFloat(HunterController.PoseTimePrefix + HunterPose.Heavy, .27f);
                graph.Evaluate(0);
                Vector3 windup = hand.position;
                playback.SetFloat(HunterController.PoseTimePrefix + HunterPose.Heavy, HunterController.AttackFollowThroughPose);
                graph.Evaluate(0);
                Require(Vector3.Distance(windup, hand.position) > .12f, "Heavy poses do not advance with animation time.");
                playback.CrossFadeInFixedTime(HunterController.FullPoseLayer + "." + HunterPose.DodgeRight, .025f, actionLayer, 0);
                for (int frame = 0; frame < 4; frame++) graph.Evaluate(.017f);
                Require(playback.GetCurrentAnimatorClipInfo(actionLayer).Any(item => item.clip.name == "Hunter_DodgeRight") &&
                    Vector3.Distance(root, animator.transform.position) < .001f, "Dash must replace a swing without moving the root.");
            }
            finally
            {
                graph.Destroy();
                UnityEngine.Object.DestroyImmediate(mesh);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        internal static void ValidateDeath()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var graph = PlayableGraph.Create("Hunter Defeat Preview");
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var animator = instance.GetComponentInChildren<Animator>();
                var clip = animator.runtimeAnimatorController.animationClips.Single(item => item.name == "Hunter_Death");
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                float floor = instance.transform.position.y;
                float standing = head.position.y - floor;
                Vector3 root = animator.transform.position;
                var player = AnimationClipPlayable.Create(graph, clip);
                player.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(graph, "Fall", animator).SetSourcePlayable(player);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                graph.Play();
                player.SetTime(clip.length);
                graph.Evaluate(0);
                Require(clip.length > .8f && head.position.y - floor < standing * .45f &&
                    Vector3.Distance(root, animator.transform.position) < .001f, "Death must reach the ground without moving the controller.");
            }
            finally { graph.Destroy(); EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
