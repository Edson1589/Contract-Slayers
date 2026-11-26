using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class UiSmithChecks
    {
        public enum Fixture { Locked, Ready, Owned, Equipped, Blocked }
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Contract Slayers/UI/Validate Smithy Presentation (Edit Mode)")]
        public static void Run()
        {
            if (UiPresentationSetup.UsesGuildPresentation()) { UiPresentationChecks.Run(ExpeditionScreen.Smith); return; }
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Smithy checks require Edit Mode.");
            var scene = SceneManager.GetActiveScene(); bool dirty = scene.isDirty;
            var profile = new PlayerProfile();
            Require(UiUpgradeView.SmithAvailability(profile, EquipmentSlot.Sword, true) == "Faltan 100 monedas y 1 fragmento", "Show exactly which resources are missing.");
            profile.Coins = 100;
            Require(UiUpgradeView.SmithAvailability(profile, EquipmentSlot.Sword, true) == "Faltan 1 fragmento", "Do not report resources already available.");
            profile.GuildFragments = 1;
            Require(UiUpgradeView.SmithAvailability(profile, EquipmentSlot.Sword, true).StartsWith("Recursos reunidos") &&
                UiUpgradeView.SmithAvailability(profile, EquipmentSlot.Sword, false).StartsWith("Guardado bloqueado"), "Available funds cannot bypass a blocked save.");
            foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(1024, 768), new Vector2(2560, 1080) })
                foreach (Fixture fixture in Enum.GetValues(typeof(Fixture)))
                    for (int variant = 0; variant < 5; variant++) Preview(fixture, size, variant: variant);
            Require(SceneManager.GetActiveScene() == scene && scene.isDirty == dirty, "Preview must preserve the user's scene.");
            Debug.Log("Smithy UI: PASS - five profile states at three resolutions, resource hints, original actions, ownership, rank/craft caps, save blocking, decoration and text bounds. No Play Mode, peers or personal profile used.");
        }

        public static void Preview(Fixture fixture, Vector2 resolution, string capturePath = null, bool amulet = false, int variant = 0)
        {
            if (amulet) variant = 1;
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Smithy preview requires Edit Mode.");
            var scene = EditorSceneManager.NewPreviewScene();
            string directory = Path.Combine(Path.GetTempPath(), "cs-smith-preview-" + Guid.NewGuid().ToString("N"));
            GameObject root = null;
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "hunter.json");
                if (fixture == Fixture.Blocked) File.WriteAllText(path, "unreadable fixture");
                var progression = new PlayerProgression(new ProfileStore(path));
                var profile = progression.Profile;
                if (fixture != Fixture.Locked && fixture != Fixture.Blocked)
                {
                    profile.TutorialSkipped = true; profile.Seals.Add(CampaignRules.BossIds[0]);
                    if (variant > 0) profile.Seals.Add(CampaignRules.BossIds[variant]);
                    CampaignRules.Synchronize(profile);
                    profile.RuinShards = 4; profile.Coins = 1000; profile.GuildFragments = 10; profile.Iron = profile.Fangs = profile.Cores = profile.CryptSteel = 4; profile.CreditedPm = 2;
                }
                if (fixture == Fixture.Owned || fixture == Fixture.Equipped)
                { profile.AshSwordOwned = true; profile.HeathAmuletOwned = variant == 1; profile.MonolithShieldOwned = variant == 2; profile.CryptGauntletsOwned = variant == 3; profile.RuinArmorOwned = variant == 4; profile.SwordRank = 2; profile.ShieldRank = 1; }
                if (fixture == Fixture.Equipped)
                {
                    profile.AshSwordEquipped = true; profile.SwordRank = profile.ShieldRank = 3;
                    profile.HeathAmuletEquipped = variant == 1; profile.MonolithShieldEquipped = variant == 2; profile.CryptGauntletsEquipped = variant == 3; profile.GauntletsRank = profile.ArmorRank = profile.BootsRank = 2; profile.FlaskRank = 1;
                    profile.Coins = profile.GuildFragments = profile.Iron = int.MaxValue;
                }
                string before = JsonUtility.ToJson(profile);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
                root = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                var session = root.GetComponentInChildren<TrialSession>(true);
                typeof(TrialSession).GetProperty("Progression").SetValue(session, progression);
                var canvas = root.GetComponentInChildren<Canvas>(true);
                var view = canvas.GetComponent<UiUpgradeView>(); var hud = canvas.GetComponent<ExpeditionHud>();
                typeof(ExpeditionHud).GetField("screen", Private).SetValue(hud, ExpeditionScreen.Smith);
                typeof(ExpeditionHud).GetField("presentation", Private).SetValue(hud, view);
                typeof(ExpeditionHud).GetProperty("SmithVariant").SetValue(hud, variant);
                foreach (Transform child in canvas.transform) child.gameObject.SetActive(child.name == "ExpeditionMenu");
                typeof(ExpeditionHud).GetMethod("RenderScreen", Private).Invoke(hud, null);
                var menu = canvas.transform.Find("ExpeditionMenu"); menu.GetComponent<UiPanelMotion>().Advance(1);
                var cameraObject = new GameObject("SmithPreviewCamera", typeof(Camera)); SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var previewCamera = cameraObject.GetComponent<Camera>(); previewCamera.enabled = false;
                previewCamera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                previewCamera.orthographic = true; previewCamera.nearClipPlane = .01f; previewCamera.farClipPlane = 1000;
                previewCamera.transform.position = new Vector3(0, 0, -100); previewCamera.clearFlags = CameraClearFlags.SolidColor;
                previewCamera.backgroundColor = new Color(.035f, .043f, .055f);
                canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = previewCamera;
                canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
                var canvasRect = (RectTransform)canvas.transform; float scale = Mathf.Min(resolution.x / 1920, resolution.y / 1080);
                canvasRect.sizeDelta = resolution / scale; canvasRect.position = Vector3.zero; canvasRect.rotation = Quaternion.identity; canvasRect.localScale = Vector3.one;
                previewCamera.orthographicSize = canvasRect.rect.height / 2; previewCamera.aspect = resolution.x / resolution.y;
                Canvas.ForceUpdateCanvases();
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)menu.Find("Actions"));
                foreach (var text in menu.GetComponentsInChildren<TMP_Text>())
                {
                    text.ForceMeshUpdate();
                    Require(!text.isTextOverflowing, fixture + " text overflows: " + text.name + " at " + resolution + " box " + text.rectTransform.rect.size + " preferred " + text.preferredWidth + "/" + text.preferredHeight);
                }
                var controls = (UnityEngine.UI.Button[])typeof(ExpeditionHud).GetField("actions", Private).GetValue(hud);
                Require(controls.Length == 5 && controls.All(b => b.gameObject.activeSelf), "Keep the five existing HUD actions.");
                Require(controls[0].interactable == (fixture == Fixture.Ready || fixture == Fixture.Owned) &&
                    controls[2].interactable == (fixture == Fixture.Ready) &&
                    controls[3].interactable == (fixture == Fixture.Owned || fixture == Fixture.Equipped), "Buttons must reflect resources, recipe, ownership and save availability.");
                var smith = menu.Find("SmithPanel");
                Require(smith.GetSiblingIndex() < menu.Find("Actions").GetSiblingIndex(), "Cards must render behind their action buttons.");
                Contains((RectTransform)smith.Find("Equipment0"), (RectTransform)controls[0].transform);
                Contains((RectTransform)smith.Find("Equipment1"), (RectTransform)controls[1].transform);
                Contains((RectTransform)smith.Find("Variants"), (RectTransform)controls[2].transform);
                Contains((RectTransform)smith.Find("Variants"), (RectTransform)controls[3].transform);
                var ash = (RectTransform)smith.Find("Variants/AshVariant");
                foreach (string name in new[] { "Name", "State", "RecipeState", "Benefit", "Tradeoff", "CostCoins", "CostIron" })
                    Inset(ash, (RectTransform)ash.Find(name), 16);
                foreach (string name in new[] { "Benefit", "Tradeoff" })
                {
                    var benefit = ash.Find(name);
                    Inset((RectTransform)benefit, (RectTransform)benefit.Find("Caption"), 10);
                    var value = (RectTransform)benefit.Find("Value"); var caption = (RectTransform)benefit.Find("Caption");
                    Require(-value.anchoredPosition.y + value.rect.height + 4 <= -caption.anchoredPosition.y, "Bonus value and explanation need separate vertical space.");
                }
                Contains(canvasRect, (RectTransform)menu);
                foreach (var graphic in smith.GetComponentsInChildren<UnityEngine.UI.Graphic>()) Require(!graphic.raycastTarget || graphic.GetComponent<UnityEngine.UI.Button>() != null, "Smithy decoration must not block controls: " + graphic.name);
                Require(before == JsonUtility.ToJson(progression.Profile), "Rendering cannot change balances, ownership or allocation.");
                if (capturePath != null) Capture(previewCamera, resolution, capturePath);
                // Returning to another menu must restore the shared action layout.
                view.RenderMenu(ExpeditionScreen.Pause, session, 0);
                Require(menu.Find("Actions").GetComponentsInChildren<UnityEngine.UI.LayoutElement>().All(e => !e.ignoreLayout), "Shared menu layout must be restored after the smithy.");
            }
            finally
            {
                UiArtDirectionChecks.ReleasePreview(root);
                EditorSceneManager.ClosePreviewScene(scene);
                string absolute = Path.GetFullPath(directory);
                Require(Path.GetDirectoryName(absolute).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(absolute).StartsWith("cs-smith-preview-", StringComparison.Ordinal), "Cleanup must remain inside this fixture.");
                Directory.Delete(absolute, true);
            }
        }

        internal static void Capture(Camera camera, Vector2 resolution, string path, bool transparent = false)
        {
            foreach (var canvas in camera.gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).Where(c => c.worldCamera == camera))
            { canvas.enabled = false; canvas.enabled = true; }
            Canvas.ForceUpdateCanvases();
            var target = RenderTexture.GetTemporary((int)resolution.x, (int)resolution.y, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D image = null;
            try
            {
                var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = target };
                Require(UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request), "Installed URP must support the preview request.");
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
                Canvas.ForceUpdateCanvases();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                image = new Texture2D(target.width, target.height, transparent ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
                if (transparent) Require(image.GetPixels32().Any(pixel => pixel.a == 0) && image.GetPixels32().Count(pixel => pixel.a > 0) > image.width * image.height / 100,
                    "Portrait must contain a readable silhouette and transparent surroundings.");
                else Require(image.GetPixels32().Where((_, i) => i % 41 == 0).Distinct().Count() > 40, "Capture must contain rendered UI, not only the clear color.");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; if (image != null) UnityEngine.Object.DestroyImmediate(image); RenderTexture.ReleaseTemporary(target); }
        }
        private static void Contains(RectTransform parent, RectTransform child)
        {
            var corners = new Vector3[4]; child.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                Vector2 point = parent.InverseTransformPoint(corner);
                Require(point.x >= parent.rect.xMin - .2f && point.x <= parent.rect.xMax + .2f && point.y >= parent.rect.yMin - .2f && point.y <= parent.rect.yMax + .2f,
                    child.name + " must fit inside " + parent.name);
            }
        }
        internal static void Inset(RectTransform parent, RectTransform child, float padding)
        {
            var corners = new Vector3[4]; child.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                Vector2 point = parent.InverseTransformPoint(corner);
                Require(point.x >= parent.rect.xMin + padding - .2f && point.x <= parent.rect.xMax - padding + .2f &&
                    point.y >= parent.rect.yMin + padding - .2f && point.y <= parent.rect.yMax - padding + .2f,
                    child.name + " needs " + padding + " px inset inside " + parent.name);
            }
        }
        private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
