using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static partial class UiPresentationSetup
    {
        [MenuItem("Contract Slayers/UI/Stage the Refuge Title Scene")]
        public static void StageTitleScene()
        {
            RequireEditMode();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/00_Scenes/MainMenu/MainMenu.unity" || scene.isDirty)
                throw new InvalidOperationException("Open a saved MainMenu scene before staging the Refuge.");
            var gameplay = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Unity.Cinemachine.CinemachineBrain>(true))
                .Select(brain => brain.GetComponent<Camera>()).FirstOrDefault(c => c != null);
            if (gameplay == null) throw new InvalidOperationException("The expedition camera is missing.");
            var hunterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "HunterPreview.prefab");
            var hallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefabs/Environment/GuildRefugeEnvironment.prefab");
            if (hunterPrefab == null || hallPrefab == null) throw new InvalidOperationException("The Refuge or Hunter visual is missing.");

            var previous = scene.GetRootGameObjects().FirstOrDefault(r => r.name == "RefugeTitleStage");
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
            var stage = new GameObject("RefugeTitleStage");
            var hall = (GameObject)PrefabUtility.InstantiatePrefab(hallPrefab, scene);
            hall.transform.SetParent(stage.transform, false);
            foreach (var collider in hall.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var old in scene.GetRootGameObjects().Where(r => r.name is "MenuBackdrop" or "MenuLight")) old.SetActive(false);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(hunterPrefab, scene);
            model.transform.SetParent(stage.transform, false);
            model.transform.SetPositionAndRotation(new Vector3(1.55f, .045f, -5.85f), Quaternion.Euler(0, 216, 0));
            var camera = new GameObject("CinematicCamera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(stage.transform, false);
            camera.transform.SetPositionAndRotation(new Vector3(.04f, 1.18f, -9.22f), Quaternion.Euler(-.1f, 1, 0));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.025f, .025f, .034f);
            camera.fieldOfView = 43f;
            camera.nearClipPlane = .08f;
            camera.farClipPlane = 68;
            camera.allowHDR = true;
            camera.enabled = false;
            camera.cullingMask &= ~(1 << LayerMask.NameToLayer(UiPreviewImage.PreviewLayer));
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;

            FilmLight(stage.transform, "Chandelier key", new Vector3(-.35f, 3.8f, -8.7f),
                new Vector3(2.0f, 1.02f, -5.8f), new Color(1f, .72f, .43f), 9.1f, 15f, 77f, true);
            FilmLight(stage.transform, "Steel rim", new Vector3(4.9f, 2.7f, -3.3f),
                new Vector3(1f, 1.25f, -6.15f), new Color(.49f, .67f, 1f), 5.6f, 13f, 81f, false);
            FilmLight(stage.transform, "Hearth bounce", new Vector3(6.9f, 2.2f, 4.1f),
                new Vector3(0, 1.6f, 7.9f), new Color(1f, .37f, .16f), 8.3f, 19f, 95f, false);
            FilmLight(stage.transform, "Hall fill", new Vector3(-1.5f, 5f, 2),
                new Vector3(4, .8f, 4), new Color(.78f, .80f, .9f), 4.5f, 23f, 103f, false);
            FilmGrade(stage.transform);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.28f, .31f, .40f);
            RenderSettings.ambientEquatorColor = new Color(.18f, .13f, .12f);
            RenderSettings.ambientGroundColor = new Color(.085f, .068f, .061f);
            var presentation = new SerializedObject(stage.AddComponent<UiTitleStage>());
            Set(presentation, "gameplayCamera", gameplay);
            Set(presentation, "cinematicCamera", camera);
            Set(presentation, "hunter", model.GetComponent<UiPreviewModel>());
            presentation.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Refuge title stage.");
            AssetDatabase.SaveAssets();
        }

        private static void FilmGrade(Transform stage)
        {
            string path = Art + "RefugeCinematic.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                var focus = profile.Add<DepthOfField>(false);
                focus.mode.Override(DepthOfFieldMode.Gaussian);
                focus.gaussianStart.Override(5.8f);
                focus.gaussianEnd.Override(24f);
                focus.gaussianMaxRadius.Override(.72f);
                var bloom = profile.Add<Bloom>(false);
                bloom.threshold.Override(1.24f);
                bloom.intensity.Override(.31f);
                var vignette = profile.Add<Vignette>(false);
                vignette.intensity.Override(.22f);
                foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
                EditorUtility.SetDirty(profile);
            }
            var volume = new GameObject("CinematicGrade", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(stage, false);
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        private static void FilmLight(Transform stage, string name, Vector3 position, Vector3 target, Color color, float energy, float range, float angle, bool shadows)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(stage, false);
            light.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = energy;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .51f;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }
    }
}
