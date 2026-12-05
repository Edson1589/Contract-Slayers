using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace ContractSlayers.Editor
{
    public static class UiPresentationChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly ExpeditionScreen[] Screens =
        {
            ExpeditionScreen.Main, ExpeditionScreen.Join, ExpeditionScreen.Room, ExpeditionScreen.Pause, ExpeditionScreen.Help,
            ExpeditionScreen.Options, ExpeditionScreen.Contracts, ExpeditionScreen.ContractDetails, ExpeditionScreen.Training,
            ExpeditionScreen.Smith, ExpeditionScreen.Inventory, ExpeditionScreen.Record, ExpeditionScreen.Attributes,
            ExpeditionScreen.Preparation, ExpeditionScreen.Result
        };

        [MenuItem("Contract Slayers/UI/Validate Guild Presentation (Edit Mode)")]
        public static void Run() => Review(Screens, null);
        internal static void Run(ExpeditionScreen screen) => Review(new[] { screen }, null);

        public static void Capture(string[] names)
        {
            if (names == null || names.Length == 0) throw new ArgumentException("Provide at least one screen name.");
            Review(Array.ConvertAll(names, Enum.Parse<ExpeditionScreen>), "Temp/GuildPresentation");
        }

        private static void Review(ExpeditionScreen[] screens, string captures)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "UI verification requires Edit Mode.");
            var active = SceneManager.GetActiveScene();
            bool sceneDirty = active.isDirty;
            var preview = new PreviewRenderUtility();
            GameObject root = null;
            UiUpgradeView view = null;
            string save = Path.GetFullPath("Temp/guild-ui-" + Guid.NewGuid().ToString("N") + ".json");
            var problems = new HashSet<string>();
            int rounds = 0;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
                root = preview.InstantiatePrefabInScene(prefab);
                foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                var session = root.GetComponentInChildren<TrialSession>(true);
                var progression = new PlayerProgression(new ProfileStore(save));
                Set(session, "Progression", progression);
                progression.Profile.TutorialSkipped = true;
                progression.Profile.Coins = 650;
                progression.Profile.GuildFragments = 8;
                progression.Profile.CreditedPm = 10;
                var saved = HuntResultRules.Create(progression.Profile.ProfileId, Guid.NewGuid().ToString("N"), 1,
                    AttemptPhase.Victory, default, 1, 93.6f, true);
                saved.FeatEligible = true;
                Require(progression.TryReward(saved, out var applied), "Disposable result must save.");
                Set(session, "ConfirmedResult", saved);
                Set(session, "AppliedReward", applied);
                var canvas = root.GetComponentInChildren<Canvas>(true);
                view = canvas.GetComponent<UiUpgradeView>();
                var hud = canvas.GetComponent<ExpeditionHud>();
                Field(hud, "presentation", view);
                var menu = (RectTransform)canvas.transform.Find("ExpeditionMenu");
                var expectedContracts = session.Contracts.Where(c => c != null && c.IsAvailable).ToArray();
                Require(expectedContracts.Length == 5, "Five authored campaign contracts are required.");
                var strings = new SerializedObject(view);
                Require(((TMP_FontAsset)strings.FindProperty("displayFont").objectReferenceValue).HasCharacters("ÁÉÍÓÚÑ", out uint[] _, tryAddCharacter: true),
                    "Cinzel must include Spanish capitals.");
                Require(((TMP_FontAsset)strings.FindProperty("readingFont").objectReferenceValue).HasCharacters("Fracción, cañón y técnica", out uint[] _, tryAddCharacter: true),
                    "Alegreya Sans must include Spanish lowercase text.");
                foreach (Transform child in canvas.transform) child.gameObject.SetActive(child == menu);
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.GetComponent<CanvasScaler>().enabled = false;
                var rect = (RectTransform)canvas.transform;
                rect.position = Vector3.zero;
                rect.rotation = Quaternion.identity;
                rect.localScale = Vector3.one;
                var cameraObject = new GameObject("Guild UI capture", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, canvas.gameObject.scene);
                var captureCamera = cameraObject.GetComponent<Camera>();
                captureCamera.enabled = false;
                captureCamera.orthographic = true;
                captureCamera.transform.position = new Vector3(0, 0, -100);
                captureCamera.nearClipPlane = .01f;
                captureCamera.farClipPlane = 1000;
                captureCamera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(canvas.gameObject.scene);
                captureCamera.clearFlags = CameraClearFlags.SolidColor;
                captureCamera.backgroundColor = new Color(.036f, .041f, .055f);
                canvas.worldCamera = captureCamera;
                string before = JsonUtility.ToJson(progression.Profile);

                Vector2[] resolutions = captures != null ? new[] { new Vector2(1440, 810) } :
                    new[] { new Vector2(1920, 1080), new Vector2(1024, 768), new Vector2(2560, 1080) };
                foreach (var resolution in resolutions)
                {
                    float scale = Mathf.Min(resolution.x / 1920f, resolution.y / 1080f);
                    rect.sizeDelta = resolution / scale;
                    captureCamera.orthographicSize = rect.rect.height / 2;
                    captureCamera.aspect = resolution.x / resolution.y;
                    foreach (var screen in screens)
                    {
                        int tabs = screen is ExpeditionScreen.Options or ExpeditionScreen.Record ? 4 : screen == ExpeditionScreen.Smith ? 3 : 1;
                        for (int tab = 0; tab < tabs; tab++)
                        {
                            Field(hud, "screen", screen);
                            Field(view, "settingsTab", screen == ExpeditionScreen.Options ? tab : 0);
                            Field(view, "journalTab", screen == ExpeditionScreen.Record ? tab : 0);
                            if (screen == ExpeditionScreen.Record && tab == 3)
                                Field(hud, "selectedAbility", (int)ActiveAbility.ReturnStep);
                            Field(view, "smithCategory", screen == ExpeditionScreen.Smith ? tab : 0);
                            Field(view, "smithSelection", screen == ExpeditionScreen.Smith ? 1 : 0);
                            Field(hud, "recordBoss", screen == ExpeditionScreen.Record && tab == 1 ? 2 : 1);
                            Call(hud, "RenderScreen");
                            menu.GetComponent<UiPanelMotion>().Advance(1);
                            Canvas.ForceUpdateCanvases();
                            var sheet = menu.Find("ScreenContent/" + screen);
                            if (sheet == null || !sheet.gameObject.activeInHierarchy) problems.Add(screen + " has no visible page.");
                            string label = screen + (tabs > 1 ? "-" + tab : "");
                            Inspect(menu, rect, label, problems);
                            if (screen == ExpeditionScreen.Contracts)
                            {
                                var posters = sheet.Find("Posters");
                                Require(posters.GetComponentsInChildren<Button>().Length == expectedContracts.Length, "All five contracts must have individual posters.");
                                var busts = strings.FindProperty("contractPortraits");
                                Require(busts.arraySize == expectedContracts.Length, "Every contract must have separate portrait art.");
                                for (int boss = 0; boss < busts.arraySize; boss++)
                                {
                                    var portrait = posters.Find("Poster" + boss + "/Portrait")?.GetComponent<Image>();
                                    var expected = (Sprite)busts.GetArrayElementAtIndex(boss).objectReferenceValue;
                                    Require(expected != null && portrait != null && portrait.sprite == expected,
                                        "Contract poster must display its authored bust: " + (boss + 1));
                                }
                                string selectedContract = session.Contract.Id;
                                hud.BrowseContract(2);
                                Require(hud.Screen == ExpeditionScreen.ContractDetails && session.Contract.Id == selectedContract,
                                    "Browsing a poster must open details without changing the proposal.");
                                Field(hud, "contractIndex", 0);
                                if (captures != null) { Field(hud, "screen", screen); Call(hud, "RenderScreen"); menu.GetComponent<UiPanelMotion>().Advance(1); }
                            }
                            if (screen == ExpeditionScreen.Result)
                            {
                                var resultPortrait = sheet.Find("Effigy/Boss")?.GetComponent<Image>();
                                var expected = (Sprite)strings.FindProperty("portraits").GetArrayElementAtIndex(session.Contract.BossNumber).objectReferenceValue;
                                Require(expected != null && resultPortrait != null && resultPortrait.sprite == expected,
                                    "Result must display the full portrait of its contract boss.");
                            }
                            if (screen == ExpeditionScreen.Attributes)
                                Require(sheet.Find("Map").GetComponentsInChildren<Button>().Length == UpgradeTreeRules.Ids.Length, "The skill tree must show all current choices.");
                            if (captures != null)
                            {
                                var renderer = view.GetType().GetField("previewStage", Fields)?.GetValue(view);
                                if (renderer != null) Call(renderer, "Draw", 8f, true);
                                foreach (var effect in menu.GetComponentsInChildren<UiSurfaceEffect>()) effect.Advance(.34f);
                                var backdrop = screen == ExpeditionScreen.Main ? PreviewRefuge(active, canvas, resolution) : null;
                                try { UiSmithChecks.Capture(captureCamera, resolution, Path.Combine(captures, label + ".png")); }
                                finally
                                {
                                    if (backdrop != null)
                                    {
                                        RenderTexture.ReleaseTemporary((RenderTexture)backdrop.texture);
                                        UnityEngine.Object.DestroyImmediate(backdrop.gameObject);
                                    }
                                }
                                foreach (var image in sheet.GetComponentsInChildren<UiPreviewImage>())
                                    Require(HasSilhouette(image.texture as RenderTexture), label + " has an empty preview: " + image.name);
                            }
                            rounds++;
                        }
                    }
                }
                Require(before == JsonUtility.ToJson(progression.Profile), "Drawing UI or browsing a contract changed the fixture profile.");
                Require(active == SceneManager.GetActiveScene() && sceneDirty == active.isDirty, "UI verification changed the editing scene.");
            }
            finally
            {
                if (view != null) Call(view, "ReleasePreviews");
                UiArtDirectionChecks.ReleasePreview(root);
                preview.Cleanup();
                foreach (string path in new[] { save, save + ".bak", save + ".tmp" })
                    if (File.Exists(path)) File.Delete(path);
            }
            Require(problems.Count == 0, string.Join("\n", problems));
            Debug.Log($"Guild presentation verified in Edit Mode. {rounds} screen and tab layouts. " +
                (captures != null ? "Captures: " + captures : "Three aspect ratios."));
        }

        internal static RawImage PreviewRefuge(Scene active, Canvas canvas, Vector2 resolution)
        {
            var stage = active.GetRootGameObjects().FirstOrDefault(root => root.name == "RefugeTitleStage");
            if (stage == null) return null;
            var camera = stage.GetComponentInChildren<Camera>(true);
            var target = RenderTexture.GetTemporary((int)resolution.x, (int)resolution.y, 24);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var picture = new GameObject("Refuge background", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                picture.transform.SetParent(canvas.transform, false);
                picture.transform.SetAsFirstSibling();
                picture.rectTransform.anchorMin = Vector2.zero;
                picture.rectTransform.anchorMax = Vector2.one;
                picture.rectTransform.offsetMin = picture.rectTransform.offsetMax = Vector2.zero;
                picture.texture = target;
                picture.raycastTarget = false;
                return picture;
            }
            catch
            {
                RenderTexture.ReleaseTemporary(target);
                throw;
            }
        }

        private static bool HasSilhouette(RenderTexture target)
        {
            if (target == null || !target.IsCreated()) return false;
            var previous = RenderTexture.active;
            var copy = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                var pixels = copy.GetPixels32();
                int visible = 0;
                for (int i = 0; i < pixels.Length; i += 13)
                    if (pixels[i].a > 12) visible++;
                return visible > pixels.Length / 1300 && visible < pixels.Length / 14;
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        private static void Inspect(RectTransform menu, RectTransform canvas, string page, HashSet<string> problems)
        {
            var bounds = canvas.rect;
            bounds.xMin -= 2; bounds.xMax += 2; bounds.yMin -= 2; bounds.yMax += 2;
            var corners = new Vector3[4];
            var controls = menu.GetComponentsInChildren<Selectable>();
            var boxes = new Rect[controls.Length];
            for (int i = 0; i < controls.Length; i++)
            {
                ((RectTransform)controls[i].transform).GetWorldCorners(corners);
                var min = canvas.InverseTransformPoint(corners[0]);
                var max = canvas.InverseTransformPoint(corners[2]);
                boxes[i] = Rect.MinMaxRect(min.x + 2, min.y + 2, max.x - 2, max.y - 2);
                if (!bounds.Contains(min) || !bounds.Contains(max)) problems.Add(page + " control outside canvas: " + controls[i].name);
                for (int j = 0; j < i; j++)
                    if (boxes[i].Overlaps(boxes[j])) problems.Add(page + " controls overlap: " + controls[i].name + " / " + controls[j].name);
            }
            foreach (var text in menu.GetComponentsInChildren<TMP_Text>())
            {
                if (string.IsNullOrEmpty(text.text) || text.overflowMode == TextOverflowModes.Overflow) continue;
                text.ForceMeshUpdate();
                if (text.isTextOverflowing) problems.Add(page + " text truncated: " + text.name + " · " + text.text);
            }
        }

        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Fields).Invoke(target, args);
        private static void Field(object target, string name, object value) => target.GetType().GetField(name, Fields).SetValue(target, value);
        private static void Set(object target, string name, object value) => target.GetType().GetProperty(name).SetValue(target, value);
        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}
