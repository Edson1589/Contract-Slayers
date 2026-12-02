using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class CryptAnimationSetup
    {
        internal const string Art = "Assets/05_Art/Bosses/Boss_4/";
        internal const string AxeArt = "Assets/05_Art/Weapons/Boss_4_Axe/";
        internal const string Model = Art + "CryptExecutionerRig.fbx";
        internal const string ModelName = "ExecutionerModel";
        internal const string Controller = "Assets/04_Animations/Bosses/CryptExecutioner/CryptExecutioner.controller";
        internal const float Height = 2.85f;

        [MenuItem("Contract Slayers/Animations/Configure Crypt Executioner")]
        public static void Apply()
        {
            MonolithCombatSetup.RequireEditMode();
            var controller = ConfigureController();
            var armor = Material("ExecutionerArmor", Art + "Boss_4.fbm/Boss_4_basecolor.jpg", Art, .17f, .37f);
            var axe = Material("ExecutionerAxe", AxeArt + "Boss_4_Axe.fbm/Boss_4_Axe_basecolor.jpg", AxeArt, .29f, .43f);
            var root = PrefabUtility.LoadPrefabContents(FinalBossSetup.ExecutionerPrefab);
            try
            {
                var body = root.transform.Find("VisualRoot");
                foreach (var child in body.Cast<Transform>().ToArray())
                {
                    if (child.name == ModelName) continue;
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
                var model = body.Find(ModelName)?.gameObject ??
                    (GameObject)PrefabUtility.InstantiatePrefab(CryptCombatSetup.Load<GameObject>(Model), body);
                model.name = ModelName;
                model.transform.SetSiblingIndex(0);
                model.transform.SetLocalPositionAndRotation(Vector3.up * .025f, Quaternion.identity);
                model.transform.localScale = Vector3.one * Height;
                foreach (var child in model.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = body.gameObject.layer;

                var animator = model.GetComponent<Animator>();
                if (animator == null) animator = model.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().Single();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                model.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial = armor;
                model.GetComponentInChildren<MeshRenderer>().sharedMaterial = axe;
                var visual = root.GetComponent<BossVisuals>();
                var settings = new SerializedObject(visual);
                settings.FindProperty("animator").objectReferenceValue = animator;
                settings.FindProperty("weaponPivot").objectReferenceValue =
                    animator.GetComponentsInChildren<Transform>().Single(node => node.name == "AxeSocket");
                settings.FindProperty("weaponFlash").objectReferenceValue = null;
                settings.FindProperty("crest").objectReferenceValue = null;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var rig = CryptCombatSetup.Load<GameObject>(CryptVfxSetup.PrefabPath).GetComponent<CryptVfxRig>();
                CryptVfxSetup.BindBoss(root, animator, rig);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            CryptVfxSetup.BindEchoClips(controller.animationClips);
            CryptCombatSetup.RebuildEcho();
            UiPresentationSetup.BakeCryptPreview();
            UiIllustratedSetup.RenderPortrait(4, true);
            Debug.Log("Crypt Executioner model, axe, 31 clips, echo, VFX sockets and registry preview configured in Edit Mode.");
        }

        private static AnimatorController ConfigureController()
        {
            AssetDatabase.ImportAsset(Model, ImportAssetOptions.ForceSynchronousImport);
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.motionNodeName = "ExecutionerRig";
            importer.importAnimation = true;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.optimizeGameObjects = false;
            var takes = importer.defaultClipAnimations;
            if (takes.Length != 31 || takes.Any(clip => !clip.takeName.StartsWith("ExecutionerRig|", StringComparison.Ordinal)))
                throw new InvalidOperationException("The Executioner FBX must contain all 31 authored takes.");
            foreach (var clip in takes)
            {
                clip.name = clip.takeName.Substring("ExecutionerRig|".Length);
                clip.loopTime = CryptAnimations.Loops(clip.name);
                clip.loopPose = false;
                clip.lockRootHeightY = clip.lockRootPositionXZ = clip.lockRootRotation = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                clip.events = Events(clip.name);
            }
            importer.clipAnimations = takes;
            importer.SaveAndReimport();

            var folder = System.IO.Path.GetDirectoryName(Controller).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/04_Animations/Bosses", "CryptExecutioner");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller) ??
                AnimatorController.CreateAnimatorControllerAtPath(Controller);
            var graph = controller.layers[0].stateMachine;
            int index = 0;
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>()
                         .Where(clip => !clip.name.StartsWith("__", StringComparison.Ordinal)))
            {
                var state = graph.states.FirstOrDefault(entry => entry.state.name == clip.name).state ??
                    graph.AddState(clip.name, new Vector3(330 + index % 5 * 200, 60 + index / 5 * 64));
                state.motion = clip;
                state.writeDefaultValues = true;
                // Presentation samples transitions from the current Fusion tick.
                foreach (var transition in state.transitions) state.RemoveTransition(transition);
                if (clip.name == "Idle") graph.defaultState = state;
                EditorUtility.SetDirty(state);
                index++;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        private static AnimationEvent[] Events(string name)
        {
            var markers = CryptAnimations.Markers(name);
            var events = new List<AnimationEvent>(2);
            // The FBX importer expects normalized marker times and converts them to clip seconds.
            void Add(string function, float fraction, int side = 0) =>
                events.Add(new AnimationEvent { functionName = function, time = fraction, intParameter = side });
            if (markers.Contact > 0)
            {
                Add(CryptAnimations.ContactEvent, markers.Contact);
                Add(CryptAnimations.RecoveryEvent, markers.Recovery);
            }
            else if (name is "Walk" or "CombatLeft" or "CombatRight")
            {
                Add(CryptAnimations.FootEvent, 0);
                Add(CryptAnimations.FootEvent, .5f, 1);
            }
            else if (name is "TurnLeft" or "TurnRight") Add(CryptAnimations.FootEvent, .69f, name == "TurnLeft" ? 0 : 1);
            else if (name == "Pact") Add(CryptAnimations.PactEvent, CryptAnimations.PactPeak);
            else if (name == "Death") Add(CryptAnimations.CollapseEvent, CryptAnimations.Collapse);
            return events.ToArray();
        }

        private static Material Material(string name, string texturePath, string emissionFolder, float metallic, float smoothness)
        {
            const string folder = "Assets/03_Materials/Bosses/";
            var path = folder + name + ".mat";
            var baseColor = CryptCombatSetup.Load<Texture2D>(texturePath);
            var emissionPath = emissionFolder + name + "_Emission.png";
            AssetDatabase.ImportAsset(emissionPath, ImportAssetOptions.ForceSynchronousImport);
            var texture = (TextureImporter)AssetImporter.GetAtPath(emissionPath);
            if (texture.sRGBTexture)
            {
                texture.sRGBTexture = false;
                texture.SaveAndReimport();
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", baseColor);
            material.SetTexture("_EmissionMap", CryptCombatSetup.Load<Texture2D>(emissionPath));
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_EmissionColor", new Color(.86f, .075f, 2.2f));
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }
    }
}
