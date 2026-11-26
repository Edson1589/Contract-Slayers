using System;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ContractSlayers.Editor
{
    public static class UiArtDirectionChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static void ReleasePreview(GameObject root)
        {
            if (root == null) return;
            // Runtime OnDisable is not dispatched for ordinary MonoBehaviours in isolated edit-mode fixtures.
            foreach (var owner in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (owner != null) DG.Tweening.DOTween.Kill(owner, false);
        }

        [MenuItem("Contract Slayers/UI/Validate Unified Art Direction (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Checks require Edit Mode.");
            var active = SceneManager.GetActiveScene(); bool dirty = active.isDirty;
            int tweens = DG.Tweening.DOTween.TotalActiveTweens();
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath), preview);
                var canvas = root.GetComponentInChildren<Canvas>(true);
                var hud = canvas.GetComponent<ExpeditionHud>();
                var view = canvas.GetComponent<UiUpgradeView>();
                var menu = canvas.transform.Find("ExpeditionMenu"); menu.gameObject.SetActive(true);
                menu.GetComponent<UiPanelMotion>().SetVisible(true, 1); menu.GetComponent<UiPanelMotion>().Advance(1);
                var events = root.GetComponentInChildren<EventSystem>(true);
                var buttons = (UnityEngine.UI.Button[])typeof(ExpeditionHud).GetField("actions", Private).GetValue(hud);
                foreach (var button in buttons) { button.gameObject.SetActive(true); button.interactable = true; }
                buttons[0].interactable = false;
                typeof(ExpeditionHud).GetField("screen", Private).SetValue(hud, ExpeditionScreen.Main);
                var focus = typeof(ExpeditionHud).GetMethod("FocusMenu", Private);
                events.SetSelectedGameObject(null); focus.Invoke(hud, new object[] { events });
                Require(events.currentSelectedGameObject == buttons[1].gameObject, "Initial focus must skip disabled actions.");
                events.SetSelectedGameObject(buttons[3].gameObject); focus.Invoke(hud, new object[] { events });
                Require(events.currentSelectedGameObject == buttons[3].gameObject, "Rendering must preserve a valid selection.");
                buttons[3].gameObject.SetActive(false); focus.Invoke(hud, new object[] { events });
                Require(events.currentSelectedGameObject == buttons[1].gameObject, "Hidden selections must recover to an available action.");
                typeof(ExpeditionHud).GetField("screen", Private).SetValue(hud, ExpeditionScreen.Options);
                menu.Find("Options").gameObject.SetActive(true);
                events.SetSelectedGameObject(null); focus.Invoke(hud, new object[] { events });
                Require(events.currentSelectedGameObject == menu.Find("Options/Slider0").gameObject, "Options must focus sensitivity, not a hidden action.");
                var options = new ExpeditionOptions { HorizontalSensitivity = .01f, VerticalSensitivity = 1, MasterVolume = 0,
                    MusicVolume = .5f, EffectsVolume = 1, InterfaceVolume = .25f };
                view.RenderOptions(options);
                var data = new SerializedObject(view); var values = data.FindProperty("settingValues");
                var expected = new[] { .01f.ToString("0.00"), 1f.ToString("0.00"), "0%", "50%", "100%", "25%" };
                for (int i = 0; i < expected.Length; i++)
                    Require(((TMP_Text)values.GetArrayElementAtIndex(i).objectReferenceValue).text == expected[i], "Setting readout must match the actual option.");
                Require(data.FindProperty("materialIcons").arraySize == 5 && data.FindProperty("abilityIcons").arraySize == 8 &&
                    (view.HasGuildPresentation ? data.FindProperty("techniqueGlyphs").arraySize == 8 && data.FindProperty("nodeGlyphs").arraySize == 20 :
                        data.FindProperty("walletValues").arraySize == 8), "Materials, techniques and improvement nodes require distinct bindings.");
                for (int i = 0; i < 3; i++)
                {
                    var health = canvas.transform.Find("CooperativePanel/Ally" + i + "/Health").GetComponent<UnityEngine.UI.Image>();
                    Require(health.type == UnityEngine.UI.Image.Type.Filled && health.fillMethod == UnityEngine.UI.Image.FillMethod.Horizontal,
                        "Ally life must render the actual fraction, including downed/spectator zero life.");
                }
                CheckHudPrompts(canvas.transform, view);
            }
            finally { ReleasePreview(root); EditorSceneManager.ClosePreviewScene(preview); }
            Require(DG.Tweening.DOTween.TotalActiveTweens() == tweens, "Fixtures must release their owned tweens.");
            Require(SceneManager.GetActiveScene() == active && active.isDirty == dirty, "Checks must preserve the user's open scene.");
            Require(!Fusion.NetworkRunner.Instances.Any(), "Checks must not create peers.");
            Debug.Log("Unified UI checks: PASS - focus, settings, resource bindings, station and field prompts, unchanged editor scene. No Play Mode or peers.");
        }

        private static void CheckHudPrompts(Transform canvas, UiUpgradeView view)
        {
            var station = canvas.Find("InteractionHint").GetComponent<TMP_Text>();
            var field = canvas.Find("PracticeHint").GetComponent<TMP_Text>();
            view.RenderInteractionPrompt(station, "Tablón de contratos", RefugeService.Contracts);
            var plaque = station.transform.Find("InteractionPrompt");
            var title = plaque.Find("Title").GetComponent<TMP_Text>();
            var glyph = plaque.Find("StationGlyph").GetComponent<Image>();
            var contractIcon = glyph.sprite;
            Require(plaque.gameObject.activeSelf && title.text == "Tablón de contratos" &&
                plaque.Find("Keycap/Key").GetComponent<TMP_Text>().text == "F", "Station prompts must have a separate keycap and action label.");
            view.RenderInteractionPrompt(station, "Herrería", RefugeService.Smith);
            Require(glyph.sprite != null && glyph.sprite != contractIcon && title.text == "Herrería", "Changing stations must update the label and emblem.");
            view.RenderFieldPrompt(field, "DERRIBADO · 18s", "Downed", UiPalette.Warning);
            var notice = field.transform.Find("FieldPrompt");
            view.RenderFieldPrompt(field, "DERRIBADO · 17s", "Downed", UiPalette.Warning);
            Require(notice.gameObject.activeSelf && notice.Find("Title").GetComponent<TMP_Text>().text == "DERRIBADO · 17s" &&
                notice.Find("Accent").GetComponent<Image>().color == UiPalette.Warning, "Warning prompts must update their countdown and carry the warning accent.");
            Require(plaque.GetComponentsInChildren<Graphic>(true).Concat(notice.GetComponentsInChildren<Graphic>(true)).All(graphic => !graphic.raycastTarget),
                "Prompt decorations must never consume pointer input.");
            view.RenderFieldPrompt(field, null, null, UiPalette.Gold);
            view.RenderInteractionPrompt(station, null, default);
            Require(!plaque.gameObject.activeSelf && !notice.gameObject.activeSelf, "Empty prompts must hide their full surface.");
            view.RenderInteractionPrompt(station, "Mesa de preparación", RefugeService.Preparation);
            Require(plaque.gameObject.activeSelf && station.transform.Find("InteractionPrompt") == plaque && title.text == "Mesa de preparación",
                "Reopening a prompt must reuse the same plaque.");
            view.RenderRefugeControls(true);
            var controls = canvas.Find("ControlsBand/Bindings");
            Require(controls.GetComponentsInChildren<TMP_Text>().Length == 8 &&
                controls.GetComponentsInChildren<Graphic>().All(graphic => !graphic.raycastTarget), "The refuge band must render four passive control pairs.");
        }

        public static void PreviewHud(Vector2 resolution, string path, bool refuge = false)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "HUD preview requires Edit Mode.");
            var active = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            RawImage backdrop = null;
            try
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath), scene);
                foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                var canvas = root.GetComponentInChildren<Canvas>(true);
                var hudData = new SerializedObject(canvas.GetComponent<ExpeditionHud>()).FindProperty("gameplayHud");
                for (int i = 0; i < hudData.arraySize; i++) ((GameObject)hudData.GetArrayElementAtIndex(i).objectReferenceValue).SetActive(true);
                foreach (Transform child in canvas.transform)
                    child.gameObject.SetActive(new[] { "HunterCard", "BossCard", "CooperativePanel", "InteractionHint" }.Contains(child.name));
                var hunter = canvas.transform.Find("HunterCard");
                hunter.Find("HealthValue").GetComponent<TMP_Text>().text = "68 / 100";
                hunter.Find("StaminaValue").GetComponent<TMP_Text>().text = "42 / 100";
                hunter.Find("CombatStatus").GetComponent<TMP_Text>().text = "";
                var healthBar = hunter.Find("HealthBar").GetComponent<UnityEngine.UI.Slider>();
                var healthFeedback = healthBar.GetComponent<UiBarFeedback>();
                healthBar.value = .88f;
                healthFeedback.Advance(.02f, 1);
                healthBar.value = .68f;
                healthFeedback.Advance(.05f, 1.2f);
                var impact = healthBar.GetComponentInChildren<UiSurfaceEffect>();
                Require(impact != null && !impact.raycastTarget, "HUD damage must draw a local, non-interactive accent at the bar.");
                impact.Advance(.10f);
                hunter.Find("StaminaBar").GetComponent<UnityEngine.UI.Slider>().value = .42f;
                var boss = canvas.transform.Find("BossCard");
                boss.Find("BossPosture").gameObject.SetActive(true); boss.Find("BossCue").gameObject.SetActive(true);
                boss.Find("TrainingStatus").GetComponent<TMP_Text>().text = "GUARDIÁN DE CENIZA";
                boss.Find("BossCue").GetComponent<TMP_Text>().text = "[O] IMPACTO · SAL DE LA FRANJA";
                boss.Find("DummyHealth").GetComponent<UnityEngine.UI.Slider>().value = .6f;
                boss.Find("BossPosture").GetComponent<UnityEngine.UI.Slider>().value = .55f;
                var view = canvas.GetComponent<UiUpgradeView>();
                var coop = canvas.transform.Find("CooperativePanel"); coop.Find("CooperativeStatus").gameObject.SetActive(false);
                for (int i = 0; i < 3; i++)
                {
                    var ally = coop.Find("Ally" + i); ally.gameObject.SetActive(true);
                    ally.Find("Name").GetComponent<TMP_Text>().text = "CAZADOR " + (i + 2);
                    ally.Find("State").GetComponent<TMP_Text>().text = i == 1 ? "DERRIBADO 18s · AUXILIO 40%" : i == 2 ? "ESPECTADOR" : "EN PIE";
                    ally.Find("Health").GetComponent<UnityEngine.UI.Image>().fillAmount = i == 0 ? .8f : 0;
                }
                var field = canvas.transform.Find("PracticeHint").GetComponent<TMP_Text>();
                if (refuge)
                {
                    boss.gameObject.SetActive(false);
                    coop.gameObject.SetActive(false);
                    view.RenderRefugeControls(true);
                    view.RenderInteractionPrompt(canvas.transform.Find("InteractionHint").GetComponent<TMP_Text>(), "Tablón de contratos", RefugeService.Contracts);
                    view.RenderFieldPrompt(field, "Práctica completada · Guardado pendiente. Reintenta desde el registro del cazador.", "SavePending", UiPalette.Warning);
                    backdrop = UiPresentationChecks.PreviewRefuge(active, canvas, resolution);
                }
                else
                {
                    view.RenderFieldPrompt(field, "DERRIBADO · 18s · Espera el auxilio de un aliado.", "Downed", UiPalette.Warning);
                }
                var cameraObject = new GameObject("HudPreviewCamera", typeof(Camera)); SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var capture = cameraObject.GetComponent<Camera>(); capture.enabled = false;
                capture.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                capture.orthographic = true; capture.nearClipPlane = .01f; capture.farClipPlane = 1000;
                capture.transform.position = new Vector3(0, 0, -100);
                capture.clearFlags = CameraClearFlags.SolidColor; capture.backgroundColor = new Color(.11f, .12f, .14f);
                canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = capture;
                canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
                var rect = (RectTransform)canvas.transform; float scale = Mathf.Min(resolution.x / 1920, resolution.y / 1080);
                rect.sizeDelta = resolution / scale; rect.position = Vector3.zero; rect.rotation = Quaternion.identity; rect.localScale = Vector3.one;
                capture.orthographicSize = rect.rect.height / 2; capture.aspect = resolution.x / resolution.y;
                Canvas.ForceUpdateCanvases();
                foreach (var text in canvas.GetComponentsInChildren<TMP_Text>())
                { text.ForceMeshUpdate(); Require(!text.isTextOverflowing, "HUD text overflows: " + text.name); }
                UiSmithChecks.Capture(capture, resolution, path);
            }
            finally
            {
                if (backdrop != null) RenderTexture.ReleaseTemporary((RenderTexture)backdrop.texture);
                ReleasePreview(root);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
