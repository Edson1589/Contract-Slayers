using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ContractSlayers
{
    // One camera services visible images in turn. Hidden pages release their model and render target.
    internal sealed class UiPreviewStage
    {
        private const float RefreshInterval = 1f / 36;
        private static readonly Vector3 Origin = new Vector3(0, -450, 0);
        private readonly Transform owner;
        private readonly List<UiPreviewImage> images = new();
        private readonly Dictionary<UiPreviewImage, Shot> shots = new();
        private Camera camera;
        private Light key, rim, fill;
        private int cursor;
        private float nextFrame;

        private sealed class Shot
        {
            internal GameObject Source, Pivot, Visual;
            internal UiPreviewModel Model;
            internal RenderTexture Target;
            internal Bounds Bounds;
            internal float LastFrame;
        }

        internal UiPreviewStage(Transform owner) => this.owner = owner;

        internal void Track(UiPreviewImage image)
        {
            if (images.Contains(image)) return;
            images.Add(image);
        }

        internal void Draw(float time, bool immediate = false)
        {
            for (int index = images.Count - 1; index >= 0; index--)
            {
                var image = images[index];
                if (image != null && image.isActiveAndEnabled && image.Source != null) continue;
                Forget(image);
                images.RemoveAt(index);
            }
            if (images.Count == 0 || !immediate && time < nextFrame) return;
            int layer = LayerMask.NameToLayer(UiPreviewImage.PreviewLayer);
            if (layer < 0) return;
            bool reduced = UiFeedback.ReducedMotion;
            int start = cursor;
            for (int offset = 0; offset < images.Count; offset++)
            {
                int index = (start + offset) % images.Count;
                var image = images[index];
                if (image == null || !image.isActiveAndEnabled || image.Source == null) continue;
                if (!shots.TryGetValue(image, out var shot) || shot.Source != image.Source)
                {
                    Forget(image);
                    if (camera == null) CreateRig(layer);
                    shot = CreateShot(image, layer, time);
                    shots[image] = shot;
                    image.Changed = true;
                }
                if (!image.Changed && (reduced || !image.Rotate && shot.Model == null)) continue;
                DrawShot(image, shot, time, reduced || immediate);
                cursor = (index + 1) % images.Count;
                nextFrame = time + RefreshInterval;
                if (!immediate) break;
            }
        }

        private void CreateRig(int layer)
        {
            var root = new GameObject("Guild UI preview studio") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(owner, false);
            root.transform.position = Origin;
            camera = root.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.cullingMask = 1 << layer;
            camera.useOcclusionCulling = false;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                camera.overrideSceneCullingMask = UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(owner.gameObject.scene);
#endif
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            key = AddLight(root.transform, camera.cullingMask, new Vector3(37, -32, 0), new Color(1, .81f, .61f), 1.75f);
            rim = AddLight(root.transform, camera.cullingMask, new Vector3(15, 138, 0), new Color(.50f, .72f, 1), 1.21f);
            fill = AddLight(root.transform, camera.cullingMask, new Vector3(17, 32, 0), new Color(.70f, .80f, 1), .53f);
        }

        private static Light AddLight(Transform parent, int mask, Vector3 angles, Color tint, float intensity)
        {
            var light = new GameObject("Preview light", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.rotation = Quaternion.Euler(angles);
            light.type = LightType.Directional;
            light.cullingMask = mask;
            light.color = tint;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        private Shot CreateShot(UiPreviewImage image, int layer, float time)
        {
            var shot = new Shot { Source = image.Source, LastFrame = time };
            shot.Pivot = new GameObject("Preview pivot");
            shot.Pivot.transform.SetParent(camera.transform.parent, true);
            shot.Pivot.transform.position = Origin;
            shot.Visual = Object.Instantiate(image.Source, shot.Pivot.transform);
            shot.Visual.transform.localRotation = image.Orientation * shot.Visual.transform.localRotation;
            foreach (var child in shot.Visual.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer;
            shot.Model = shot.Visual.GetComponent<UiPreviewModel>();
            shot.Model?.Equip(image.Gear);
            shot.Model?.Pose(0);
            if (image.Tint != Color.white) UiPreviewModel.Tint(shot.Visual.GetComponentsInChildren<Renderer>(), true, image.Tint);
            shot.Bounds = VisibleBounds(shot.Visual);
            shot.Visual.transform.position += Origin - shot.Bounds.center;
            var area = image.rectTransform.rect;
            float aspect = Mathf.Max(.2f, area.width / Mathf.Max(1, area.height));
            bool themed = image.LightAccent.HasValue;
            int height = Mathf.Clamp(Mathf.RoundToInt(area.height * .96f), 160, themed ? 704 : 512);
            shot.Target = new RenderTexture(Mathf.Clamp(Mathf.RoundToInt(height * aspect), 128, themed ? 960 : 768), height, 24, RenderTextureFormat.ARGB32)
            { name = image.name + " preview", filterMode = FilterMode.Bilinear };
            shot.Target.Create();
            shot.Pivot.SetActive(false);
            return shot;
        }

        private void DrawShot(UiPreviewImage image, Shot shot, float time, bool still)
        {
            shot.Pivot.SetActive(true);
            bool themed = image.LightAccent.HasValue;
            key.color = themed ? new Color(1, .91f, .80f) : new Color(1, .81f, .61f);
            rim.color = image.LightAccent ?? new Color(.50f, .72f, 1);
            key.enabled = rim.enabled = true;
            fill.enabled = themed;
            try
            {
                float elapsed = Mathf.Clamp(time - shot.LastFrame, 0, .1f);
                if (!still && image.Rotate) image.Angle = Mathf.Repeat(image.Angle + elapsed * 12f, 360);
                shot.Pivot.transform.rotation = Quaternion.Euler(0, image.Angle, 0);
                if (image.Changed)
                {
                    shot.Model?.Equip(image.Gear);
                    if (shot.Model == null) UiPreviewModel.Tint(shot.Visual.GetComponentsInChildren<Renderer>(), image.Tint != Color.white, image.Tint);
                }
                if (!still) shot.Model?.Pose(elapsed);
                shot.LastFrame = time;
                float horizontal = Mathf.Sqrt(shot.Bounds.extents.x * shot.Bounds.extents.x + shot.Bounds.extents.z * shot.Bounds.extents.z);
                float radius = Mathf.Max(.035f, shot.Bounds.extents.magnitude);
                camera.aspect = (float)shot.Target.width / shot.Target.height;
                camera.orthographicSize = themed
                    ? Mathf.Max(shot.Bounds.extents.y + horizontal * .09f, horizontal / camera.aspect) * 1.06f
                    : Mathf.Max(shot.Bounds.extents.y, horizontal * .91f / camera.aspect) * 1.16f;
                camera.nearClipPlane = .005f;
                camera.farClipPlane = radius * 10 + .1f;
                camera.transform.position = Origin + new Vector3(themed ? 0 : .08f, themed ? .09f : .17f, 1).normalized * radius * 4f;
                camera.transform.LookAt(Origin);
                if (GraphicsSettings.currentRenderPipeline != null)
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = shot.Target });
                else
                {
                    camera.targetTexture = shot.Target;
                    camera.Render();
                    camera.targetTexture = null;
                }
                image.texture = shot.Target;
                image.color = Color.white;
                if (image.Fallback != null) image.Fallback.enabled = false;
                image.Changed = false;
            }
            finally
            {
                key.enabled = rim.enabled = fill.enabled = false;
                shot.Pivot.SetActive(false);
            }
        }

        internal static Bounds VisibleBounds(GameObject visual)
        {
            var bounds = new Bounds(visual.transform.position, Vector3.zero);
            bool first = true;
            Mesh baked = null;
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (renderer is SkinnedMeshRenderer skin)
                {
                    baked ??= new Mesh();
                    skin.BakeMesh(baked, false);
                    baked.RecalculateBounds();
                    Bounds local = baked.bounds;
                    for (int index = 0; index < 8; index++)
                    {
                        var corner = local.center + Vector3.Scale(local.extents, new Vector3((index & 1) == 0 ? -1 : 1, (index & 2) == 0 ? -1 : 1, (index & 4) == 0 ? -1 : 1));
                        // The unscaled bake already includes the imported rig scale.
                        AddPoint(skin.transform.position + skin.transform.rotation * corner);
                    }
                    continue;
                }
                AddPoint(renderer.bounds.min);
                AddPoint(renderer.bounds.max);
            }
            Destroy(baked);
            return bounds;

            void AddPoint(Vector3 point)
            {
                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                else bounds.Encapsulate(point);
            }
        }

        private void Forget(UiPreviewImage image)
        {
            if (ReferenceEquals(image, null) || !shots.Remove(image, out var shot)) return;
            if (image != null)
            {
                image.texture = null;
                image.color = Color.clear;
                if (image.Fallback != null) image.Fallback.enabled = true;
            }
            shot.Model?.ReleasePose();
            shot.Target.Release();
            Destroy(shot.Target);
            Destroy(shot.Pivot);
        }

        internal void Release()
        {
            foreach (var image in images) Forget(image);
            images.Clear();
            if (camera != null) Destroy(camera.gameObject);
            camera = null;
        }

        internal static void Destroy(Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) Object.Destroy(asset);
            else Object.DestroyImmediate(asset);
        }
    }
}
