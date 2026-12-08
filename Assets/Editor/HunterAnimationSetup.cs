using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class HunterAnimationSetup
    {
        internal const string MotionPath = "Assets/04_Animations/Player/HunterActions.fbx";
        private const string AnimatorPath = "Assets/04_Animations/Player/HunterLocomotion.controller";
        private const string PrefabPath = "Assets/02_Prefabs/Player/Hunter.prefab";
        private const string FlaskPath = "Assets/05_Art/Characters/HunterFlask.fbx";

        [MenuItem("Contract Slayers/Content/Configure Hunter Animations")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Configure Hunter animations in Edit Mode.");

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var avatar = prefab.GetComponentInChildren<Animator>().avatar;
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorPath);
            var importer = AssetImporter.GetAtPath(MotionPath) as ModelImporter;
            if (importer == null || avatar == null)
                throw new InvalidOperationException("Import the Hunter action FBX and valid Hunter avatar first.");

            var poses = ((HunterPose[])Enum.GetValues(typeof(HunterPose))).Where(pose => pose != HunterPose.None).ToArray();
            var gaits = ((HunterGait[])Enum.GetValues(typeof(HunterGait))).Where(gait => gait != HunterGait.Forward).ToArray();
            var names = poses.Select(pose => pose.ToString()).Concat(gaits.Select(gait => gait.ToString())).ToArray();
            var takes = importer.defaultClipAnimations.ToDictionary(clip => clip.takeName.Split('|').Last());
            importer.animationType = ModelImporterAnimationType.Human;
            importer.globalScale = ((ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(avatar))).globalScale;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = avatar;
            importer.importAnimation = true;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.clipAnimations = names.Select(name =>
            {
                if (!takes.TryGetValue("Hunter_" + name, out var clip))
                    throw new InvalidOperationException("Missing FBX take Hunter_" + name);
                clip.name = "Hunter_" + name;
                clip.loopTime = IsLoop(name);
                clip.loopPose = clip.loopTime;
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                // Render samples the combat markers from Fusion ticks, so resampling cannot fire a gameplay event.
                clip.events = Array.Empty<AnimationEvent>();
                return clip;
            }).ToArray();
            importer.SaveAndReimport();

            var clips = AssetDatabase.LoadAllAssetsAtPath(MotionPath).OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                .ToDictionary(clip => clip.name);
            ConfigureGaits(controller, gaits, gait => clips["Hunter_" + gait]);
            ConfigurePoseLayer(controller, HunterController.UpperPoseLayer, poses.Where(HunterController.IsUpperPose), clips, true);
            ConfigurePoseLayer(controller, HunterController.FullPoseLayer, poses.Where(pose => !HunterController.IsUpperPose(pose)), clips, false);
            EditorUtility.SetDirty(controller);
            ConfigureEquipment();
            AssetDatabase.SaveAssets();
            Debug.Log($"Hunter Animator configured with {clips.Count} new clips.");
        }

        internal static bool IsLoop(string name) => name is nameof(HunterGait.Backward) or nameof(HunterGait.StrafeLeft) or
            nameof(HunterGait.StrafeRight) or nameof(HunterPose.GuardHold);

        private static void ConfigureGaits(AnimatorController controller, HunterGait[] gaits, Func<HunterGait, AnimationClip> clip)
        {
            var machine = controller.layers[0].stateMachine;
            EnsureParameter(controller, HunterController.GaitParameter, AnimatorControllerParameterType.Int);
            var idle = machine.states.Single(child => child.state.name == "Idle").state;
            var walk = machine.states.Single(child => child.state.name == "Walk").state;
            var run = machine.states.Single(child => child.state.name == "Run").state;
            for (int index = 0; index < gaits.Length; index++)
            {
                var gait = gaits[index];
                var state = State(machine, gait.ToString(), new Vector3(540, 85 + index * 75));
                state.motion = clip(gait);
                state.speedParameterActive = true;
                state.speedParameter = "PlaybackSpeed";
                state.writeDefaultValues = false;
                foreach (var transition in machine.anyStateTransitions.Where(transition => transition.destinationState == state))
                    machine.RemoveAnyStateTransition(transition);
                foreach (var transition in state.transitions)
                    state.RemoveTransition(transition);

                var enter = machine.AddAnyStateTransition(state);
                SetBlend(enter);
                enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.Equals, (int)gait, HunterController.GaitParameter);
                enter.AddCondition(AnimatorConditionMode.Greater, .12f, "Speed");
                enter.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting");

                var stop = state.AddTransition(idle);
                SetBlend(stop);
                stop.AddCondition(AnimatorConditionMode.Less, .12f, "Speed");
                var forward = state.AddTransition(walk);
                SetBlend(forward);
                forward.AddCondition(AnimatorConditionMode.Equals, 0, HunterController.GaitParameter);
                forward.AddCondition(AnimatorConditionMode.Greater, .12f, "Speed");
                forward.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting");
                var sprint = state.AddTransition(run);
                SetBlend(sprint);
                sprint.AddCondition(AnimatorConditionMode.If, 0, "Sprinting");
            }
        }

        private static void SetBlend(AnimatorStateTransition transition)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = .08f;
        }

        private static void ConfigurePoseLayer(AnimatorController controller, string layerName, System.Collections.Generic.IEnumerable<HunterPose> poses,
            System.Collections.Generic.IReadOnlyDictionary<string, AnimationClip> clips, bool upperBody)
        {
            var layers = controller.layers;
            int index = Array.FindIndex(layers, layer => layer.name == layerName);
            if (index < 0)
            {
                controller.AddLayer(layerName);
                layers = controller.layers;
                index = layers.Length - 1;
            }
            var layer = layers[index];
            layer.defaultWeight = 0;
            if (upperBody)
            {
                var mask = layer.avatarMask;
                if (mask == null)
                {
                    mask = new AvatarMask { name = "Hunter Upper Body" };
                    AssetDatabase.AddObjectToAsset(mask, controller);
                    layer.avatarMask = mask;
                }
                for (int part = 0; part < (int)AvatarMaskBodyPart.LastBodyPart; part++)
                {
                    var bodyPart = (AvatarMaskBodyPart)part;
                    mask.SetHumanoidBodyPartActive(bodyPart, bodyPart is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or
                        AvatarMaskBodyPart.LeftArm or AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers);
                }
                EditorUtility.SetDirty(mask);
            }
            layers[index] = layer;
            controller.layers = layers;
            var machine = layer.stateMachine;
            machine.defaultState = State(machine, nameof(HunterPose.None), new Vector3(240, 30));
            int order = 0;
            foreach (var pose in poses)
            {
                string name = pose.ToString();
                string clock = HunterController.PoseTimePrefix + name;
                EnsureParameter(controller, clock, AnimatorControllerParameterType.Float);
                var state = State(machine, name, new Vector3(240 + order % 4 * 200, 106 + order / 4 * 67));
                state.motion = clips["Hunter_" + name];
                state.timeParameter = clock;
                state.timeParameterActive = true;
                state.writeDefaultValues = false;
                order++;
            }
        }

        private static AnimatorState State(AnimatorStateMachine machine, string name, Vector3 position) =>
            machine.states.FirstOrDefault(child => child.state.name == name).state ?? machine.AddState(name, position);

        private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            if (!controller.parameters.Any(parameter => parameter.name == name)) controller.AddParameter(name, type);
        }

        private static void ConfigureEquipment()
        {
            var flaskAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FlaskPath);
            if (flaskAsset == null) throw new InvalidOperationException("The Hunter flask mesh is missing.");
            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var animator = prefab.GetComponentInChildren<Animator>();
                var visual = new SerializedObject(prefab.GetComponent<HunterCombatVisuals>());
                var wrist = (Transform)visual.FindProperty("flaskHand").objectReferenceValue;
                var spine = animator.GetBoneTransform(HumanBodyBones.Chest);
                var carry = spine.Find("Shield Rest");
                if (carry == null)
                {
                    carry = new GameObject("Shield Rest").transform;
                    carry.SetParent(spine, false);
                }
                float bodyHeight = animator.GetBoneTransform(HumanBodyBones.Head).position.y - prefab.transform.position.y;
                carry.SetPositionAndRotation(spine.position + prefab.transform.rotation * (new Vector3(-.09f, .01f, -.18f) * bodyHeight),
                    prefab.transform.rotation * Quaternion.Euler(6, 180, 8));
                var flask = wrist.Find("Hunter Flask")?.gameObject;
                if (flask == null)
                {
                    flask = (GameObject)PrefabUtility.InstantiatePrefab(flaskAsset, wrist);
                    flask.name = "Hunter Flask";
                }
                flask.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(68, 12, -12));
                flask.SetActive(false);
                visual.FindProperty("shieldCarry").objectReferenceValue = carry;
                visual.FindProperty("flask").objectReferenceValue = flask;
                visual.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }
    }
}
