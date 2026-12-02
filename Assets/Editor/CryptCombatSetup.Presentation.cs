using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static partial class CryptCombatSetup
    {
        private static readonly string[] LegionModels = { "SkeletonSword", "SkeletonAxe" };
        private static readonly string[] LegionTakes = { "Idle", "Run", "SideLeft", "SideRight", "Form", "Hit", "Strike", "Fall", "Fade" };
        private const string Animations = "Assets/04_Animations/Bosses/CryptExecutioner/";

        [MenuItem("Contract Slayers/Setup/Crypt summons and ritual models (Edit Mode)")]
        public static void RefreshPresentation()
        {
            MonolithCombatSetup.RequireEditMode();
            var palette = Palette();
            var props = new[]
            {
                "CondemnedSoul", "NecromanticFocus", "NecromanticCircle", "BoneFragments",
                "SkeletonSwordWeapon", "SkeletonAxeWeapon"
            };
            foreach (string name in LegionModels.Concat(HandNames).Concat(props))
            {
                AssetDatabase.ImportAsset(Art + name + ".fbx", ImportAssetOptions.ForceSynchronousImport);
                var root = PrefabUtility.LoadPrefabContents(Prefabs + name + ".prefab");
                try
                {
                    foreach (var child in root.transform.Cast<Transform>().ToArray())
                        if (child.name == name || LegionModels.Contains(name) && child.name.StartsWith("MAT_Crypt_", StringComparison.Ordinal))
                            UnityEngine.Object.DestroyImmediate(child.gameObject);
                    AddModel(root, name, root.scene, palette);
                    Save(root);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            Debug.Log("Crypt summons and ritual models updated on the existing prefabs.");
        }

        private static AnimationClip[] ImportSupportClips(ModelImporter importer, string name)
        {
            string[] expected = LegionModels.Contains(name) ? LegionTakes : name switch
            {
                "CondemnedSoul" => new[] { "Bite" },
                "NecromanticFocus" => new[] { "Pulse" },
                _ => HandNames.Contains(name) ? new[] { "Grasp" } : Array.Empty<string>()
            };
            if (expected.Length == 0)
            {
                if (importer.importAnimation)
                {
                    importer.importAnimation = false;
                    importer.SaveAndReimport();
                }
                return Array.Empty<AnimationClip>();
            }

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.motionNodeName = "Root";
            importer.importAnimation = true;
            importer.importCameras = importer.importLights = false;
            importer.optimizeGameObjects = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            var takes = importer.defaultClipAnimations;
            if (takes.Length == 0)
            {
                importer.SaveAndReimport();
                takes = importer.defaultClipAnimations;
            }
            foreach (var take in takes)
            {
                take.name = take.takeName.Split('|').Last();
                take.lockRootHeightY = take.lockRootPositionXZ = take.lockRootRotation = true;
                take.keepOriginalOrientation = take.keepOriginalPositionY = take.keepOriginalPositionXZ = true;
                take.loopTime = take.name is "Idle" or "Run" or "SideLeft" or "SideRight" or "Bite" or "Pulse";
                // ModelImporterClipAnimation marker times are normalized.
                take.events = take.name == "Strike" ? new[]
                {
                    new AnimationEvent { functionName = CryptAnimations.ContactEvent, time = CryptSkeletonVisual.Contact },
                    new AnimationEvent { functionName = CryptAnimations.RecoveryEvent, time = CryptSkeletonVisual.Recovery }
                } : Array.Empty<AnimationEvent>();
            }
            if (takes.Length != expected.Length || expected.Any(key => !takes.Any(take => take.name == key)))
                throw new InvalidOperationException(name + " animation takes do not match: " + string.Join(", ", takes.Select(take => take.takeName)));
            importer.clipAnimations = takes;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(importer.assetPath).OfType<AnimationClip>()
                .Where(clip => expected.Contains(clip.name)).ToArray();
        }

        private static void BindSupportMotion(GameObject model, string name, AnimationClip[] clips)
        {
            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (!LegionModels.Contains(name))
            {
                animator.enabled = false;
                var prop = new SerializedObject(model.AddComponent<CryptPropVisual>());
                prop.FindProperty("clip").objectReferenceValue = clips.Single();
                prop.ApplyModifiedPropertiesWithoutUndo();
                return;
            }

            string path = Animations + name + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ??
                AnimatorController.CreateAnimatorControllerAtPath(path);
            var graph = controller.layers[0].stateMachine;
            for (int i = 0; i < LegionTakes.Length; i++)
            {
                string key = LegionTakes[i];
                var state = graph.states.FirstOrDefault(item => item.state.name == key).state ??
                    graph.AddState(key, new Vector3(330 + i % 3 * 185, 50 + i / 3 * 72));
                state.motion = clips.Single(clip => clip.name == key);
                if (key == "Idle") graph.defaultState = state;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            animator.runtimeAnimatorController = controller;
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(Art + name + ".fbx").OfType<Avatar>().Single();
            var nodes = model.GetComponentsInChildren<Transform>(true);
            var visual = new SerializedObject(model.AddComponent<CryptSkeletonVisual>());
            void Bind(string field, string target) => visual.FindProperty(field).objectReferenceValue =
                nodes.Single(node => node.name == target);
            Bind("tip", "StrikeTip");
            Bind("spirit", "SpiritAnchor");
            Bind("leftSole", "Left_Sole");
            Bind("rightSole", "Right_Sole");
            visual.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
