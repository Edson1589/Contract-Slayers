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
                Require(data.FindProperty("materialIcons").arraySize == 5 && data.FindProperty("breathSymbol").objectReferenceValue != null &&
                    data.FindProperty("ashSwordSymbol").objectReferenceValue != null &&
                    (view.HasGuildPresentation ? data.FindProperty("techniqueGlyphs").arraySize == 8 && data.FindProperty("nodeGlyphs").arraySize == 20 :
                        data.FindProperty("walletValues").arraySize == 8), "Materials, techniques and improvement nodes require distinct bindings.");
                for (int i = 0; i < 3; i++)
                {
                    var row = canvas.transform.Find("CooperativePanel/Ally" + i);
                    var background = row.Find("Plate");
                    Require(background == null || !background.gameObject.activeSelf, "Ally rows must remain transparent.");
                    var name = row.Find("Name").GetComponent<TMP_Text>();
                    Require(!name.richText && name.textWrappingMode == TextWrappingModes.NoWrap &&
                        name.overflowMode == TextOverflowModes.Ellipsis && !name.raycastTarget,
                        "Room names must fit on one line without taking input.");
                    var health = row.Find("Health").GetComponent<Image>();
                    Require(health.type == Image.Type.Filled && health.fillMethod == Image.FillMethod.Horizontal,
                        "Ally life must render the actual fraction, including downed/spectator zero life.");
                }
                CheckHudPrompts(canvas.transform, view);
                CheckBossAnnouncements(canvas.transform, view);
                CheckDownedInput(root.GetComponentInChildren<HunterInput>(true));
                CheckHunterNames(canvas, view, root.GetComponentInChildren<Camera>(true));
            }
            finally { ReleasePreview(root); EditorSceneManager.ClosePreviewScene(preview); }
            Require(DG.Tweening.DOTween.TotalActiveTweens() == tweens, "Fixtures must release their owned tweens.");
            Require(SceneManager.GetActiveScene() == active && active.isDirty == dirty, "Checks must preserve the user's open scene.");
            Require(!Fusion.NetworkRunner.Instances.Any(), "Checks must not create peers.");
            Debug.Log("Unified UI checks: PASS - focus, settings, resource bindings, HUD prompts, boss announcements, downed controls and ally names. No Play Mode or peers.");
        }

        private static void CheckDownedInput(HunterInput input)
        {
            var data = new SerializedObject(input);
            var actions = UnityEngine.Object.Instantiate(
                (UnityEngine.InputSystem.InputActionAsset)data.FindProperty("actions").objectReferenceValue);
            try
            {
                var map = actions.FindActionMap("Gameplay", true);
                var inputType = typeof(HunterInput);
                inputType.GetField("gameplay", Private).SetValue(input, map);
                var pending = new Fusion.NetworkButtons();
                pending.Set(HunterButton.LightAttack, true);
                inputType.GetField("presses", Private).SetValue(input, pending);
                var update = inputType.GetMethod("UpdateGameplay", Private);
                input.CombatBlocked = true;
                update.Invoke(input, new object[] { true });
                Require(map.FindAction("Look", true).enabled, "A downed hunter must keep the camera look action enabled.");
                Require(!((Fusion.NetworkButtons)inputType.GetField("presses", Private).GetValue(input)).IsSet(HunterButton.LightAttack),
                    "Falling must discard buffered combat input.");
                var command = input.Consume(45);
                Require(command.Buttons.IsSet(HunterButton.ActionsSuppressed) && command.Move == Vector2.zero,
                    "A downed hunter must send suppressed movement and combat intent.");
                update.Invoke(input, new object[] { false });
                Require(!map.FindAction("Look", true).enabled, "UI capture must still take priority over camera look.");
            }
            finally { actions.Disable(); UnityEngine.Object.DestroyImmediate(actions); }
        }

        private static void CheckHunterNames(Canvas canvas, UiUpgradeView view, Camera camera)
        {
            canvas.renderMode = RenderMode.WorldSpace;
            var layout = (RectTransform)canvas.transform;
            layout.sizeDelta = new Vector2(1920, 1080);
            var draw = typeof(UiUpgradeView).GetMethod("TryDrawHunterName", Private);
            bool Draw(int slot, string name, Vector3 viewport) => (bool)draw.Invoke(view,
                new object[] { slot, name, camera.ViewportToWorldPoint(viewport), camera });
            var names = new[] { "Ágata del Brezal", "Ruiz de la Ceniza", "Rocío del Monolito", "Guardián de la Cripta" };
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    Require(Draw(i, names[i], new Vector3(.3f + i * .13f, .55f, 6)), "Visible hunters need a projected name.");
                    var label = layout.Find("HunterName" + i).GetComponent<TMP_Text>();
                    label.ForceMeshUpdate();
                    Require(label.text == names[i] && !label.raycastTarget && !label.isTextOverflowing && label.outlineWidth > 0,
                        "Projected room names must remain readable and noninteractive.");
                }
                Require(!Draw(0, names[0], new Vector3(1.1f, .5f, 6)) && !Draw(0, names[0], new Vector3(.5f, .5f, -6)),
                    "A hunter outside the camera view must not get a screen label.");
            }
            finally
            {
                UnityEngine.Rendering.CoreUtils.Destroy((Material)typeof(UiUpgradeView).GetField("hunterNameMaterial", Private).GetValue(view));
            }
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

        private static void CheckBossAnnouncements(Transform canvas, UiUpgradeView view)
        {
            var card = canvas.Find("BossCard");
            card.gameObject.SetActive(true);
            var reset = typeof(UiUpgradeView).GetMethod("ResetBossAnnouncement", Private);
            var advance = typeof(UiUpgradeView).GetMethod("AdvanceBossAnnouncement", Private);
            BossCombatDefinition definition = null;
            void Sample(int phase, int tick, BossState state, float time, bool visible = true, bool collision = false, bool core = false) =>
                advance.Invoke(view, new object[] { definition, phase, tick, state, collision, core, visible, time });

            reset.Invoke(view, new object[] { 1 });
            Sample(1, 10, BossState.Preparation, 0);
            Sample(1, 10, BossState.Attacking, .5f);
            Sample(1, 10, BossState.Recovery, 1);
            Require(card.Find("BossAnnouncement") == null, "Ordinary attacks and recoveries must not create an announcement.");

            foreach (var (path, title) in new[]
            {
                (BossSetup.DataPath, "Fase II · Despertar de las llamas"), (BeastSetup.DataPath, "Fase II · Furia del brezal"),
                (GuardianSetup.DataPath, "Fase II · Núcleo inestable"), (FinalBossSetup.ExecutionerData, "Comienza la fase II"),
                (FinalBossSetup.SovereignData, "Comienza la fase II")
            })
            {
                definition = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(path);
                reset.Invoke(view, new object[] { 1 });
                Sample(2, 100, BossState.PhaseTransition, 1);
                Sample(2, 125, BossState.Idle, 2.3f);
                var phase = card.Find("BossAnnouncement");
                Require(phase.gameObject.activeSelf && phase.Find("Title").GetComponent<TMP_Text>().text == title &&
                    phase.GetComponent<CanvasGroup>().alpha == 1, "Each phase change must remain readable after the transition animation.");
            }

            var plaque = card.Find("BossAnnouncement");
            var caption = plaque.Find("Title").GetComponent<TMP_Text>();
            var glyph = plaque.Find("Glyph").GetComponent<Image>();
            var crown = glyph.sprite;
            Sample(3, 200, BossState.PhaseTransition, 3);
            Require(caption.text == "Comienza la fase III", "The Sovereign must announce phase three.");
            float phaseWidth = ((RectTransform)plaque).rect.width;
            Sample(3, 240, BossState.Staggered, 4);
            Require(caption.text == "Postura rota" && glyph.sprite != crown, "A new opening must replace the phase announcement with its own glyph.");
            Require(((RectTransform)plaque).rect.width < phaseWidth, "A shorter announcement must use less space.");
            Sample(2, 100, BossState.PhaseTransition, 4.2f);
            Require(caption.text == "Postura rota", "A regressive observation must not replace a current announcement.");
            Sample(3, 240, BossState.Staggered, 6.5f);
            Sample(3, 240, BossState.Staggered, 7);
            Require(!plaque.gameObject.activeSelf, "The same opening must expire without replaying on consecutive frames.");
            Sample(3, 300, BossState.Staggered, 8, visible: false);
            Sample(3, 300, BossState.Staggered, 8.2f);
            Require(!plaque.gameObject.activeSelf, "Reopening the HUD must not replay an opening observed behind a menu.");

            reset.Invoke(view, new object[] { 1 });
            Sample(1, 50, BossState.Staggered, 9, collision: true);
            Require(plaque.gameObject.activeSelf && caption.text == "Aturdido por el choque", "A wall collision must be distinguished from a posture break.");
            Sample(1, 70, BossState.Overloaded, 10);
            Require(caption.text == "Sobrecarga de ceniza", "Overload must be announced as a special opening.");
            Sample(1, 90, BossState.Recovery, 11, core: true);
            Require(caption.text == "Núcleo expuesto", "An exposed core must replace the previous announcement.");
            Sample(1, 90, BossState.Recovery, 11.5f);
            Require(!plaque.gameObject.activeSelf, "The opening must disappear when the core closes.");
            var group = plaque.GetComponent<CanvasGroup>();
            Require(card.Find("BossAnnouncement") == plaque && glyph.sprite != null && !group.blocksRaycasts && !group.interactable &&
                plaque.GetComponentsInChildren<Graphic>(true).All(graphic => !graphic.raycastTarget),
                "The same announcement surface must be reused without intercepting input.");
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
                hunter.Find("StaminaValue").GetComponent<TMP_Text>().text = "42 / 121";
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
                boss.Find("BossPosture").gameObject.SetActive(true); boss.Find("BossCue").gameObject.SetActive(false);
                boss.Find("TrainingStatus").GetComponent<TMP_Text>().text = "GUARDIÁN DE CENIZA";
                boss.Find("StateSymbols/Phase").GetComponent<TMP_Text>().text = "FASE II";
                boss.Find("DummyHealth").GetComponent<UnityEngine.UI.Slider>().value = .6f;
                boss.Find("BossPosture").GetComponent<UnityEngine.UI.Slider>().value = .55f;
                var view = canvas.GetComponent<UiUpgradeView>();
                var coop = canvas.transform.Find("CooperativePanel"); coop.Find("CooperativeStatus").gameObject.SetActive(false);
                for (int i = 0; i < 3; i++)
                {
                    var ally = coop.Find("Ally" + i); ally.gameObject.SetActive(true);
                    ally.Find("Name").GetComponent<TMP_Text>().text = new[] { "Ágata del Brezal", "Ruiz de la Ceniza", "Rocío del Monolito" }[i];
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
                    var guardian = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
                    typeof(UiUpgradeView).GetMethod("ResetBossAnnouncement", Private).Invoke(view, new object[] { 1 });
                    var advance = typeof(UiUpgradeView).GetMethod("AdvanceBossAnnouncement", Private);
                    advance.Invoke(view, new object[] { guardian, 2, 100, BossState.PhaseTransition, false, false, true, 1f });
                    advance.Invoke(view, new object[] { guardian, 2, 100, BossState.PhaseTransition, false, false, true, 1.3f });
                    boss.Find("BossAnnouncement/Glint").GetComponent<UiSurfaceEffect>().Advance(.25f);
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
                if (!refuge)
                {
                    var corners = new Vector3[4];
                    ((RectTransform)boss.Find("BossAnnouncement")).GetWorldCorners(corners);
                    var announcement = new Rect(corners[0], corners[2] - corners[0]);
                    ((RectTransform)boss.Find("BossPosture")).GetWorldCorners(corners);
                    Require(rect.rect.Contains(announcement.min) && rect.rect.Contains(announcement.max) && announcement.yMax < corners[0].y,
                        "The announcement must stay inside the canvas and below the posture bar.");
                }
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
