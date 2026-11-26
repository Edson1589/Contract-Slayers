using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class UiArtDirectionSetup
    {
        private static Sprite Surface => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Icons/Surface.png");
        private static Sprite Frame => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Icons/Frame.png");

        [MenuItem("Contract Slayers/UI/Apply Unified Art Direction")]
        public static void Apply()
        {
            if (UiPresentationSetup.UsesGuildPresentation()) { UiPresentationSetup.BindArt(); return; }
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Art direction requires Edit Mode.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "Save open scenes before applying art direction.");
            UiIllustratedSetup.ApplyMenuSpacing();
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var canvas = root.GetComponentInChildren<Canvas>(true);
                string before = UiIllustratedSetup.OriginalReferences(canvas);
                int controls = canvas.GetComponentsInChildren<UnityEngine.UI.Selectable>(true).Length;
                Style(canvas);
                Require(before == UiIllustratedSetup.OriginalReferences(canvas), "Preserve original HUD bindings and events.");
                Require(controls == canvas.GetComponentsInChildren<UnityEngine.UI.Selectable>(true).Length, "Preserve every control.");
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            var active = SceneManager.GetActiveScene();
            var trial = SceneManager.GetSceneByPath(TrialSetup.ScenePath);
            bool loaded = trial.IsValid() && trial.isLoaded;
            if (!loaded) trial = EditorSceneManager.OpenScene(TrialSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (var canvas in trial.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Canvas>(true))) Style(canvas);
                EditorSceneManager.MarkSceneDirty(trial);
                Require(EditorSceneManager.SaveScene(trial), "Could not save trial presentation.");
            }
            finally
            {
                if (!loaded) EditorSceneManager.CloseScene(trial, true);
                SceneManager.SetActiveScene(active);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Unified UI art direction saved: shared UI and standalone trial UI. Controls, profiles and gameplay retained.");
        }

        private static void Style(Canvas canvas)
        {
            var root = canvas.transform;
            foreach (var text in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                text.raycastTarget = false;
                if (text.color.r > .75f && text.color.g > .7f && text.color.b > .6f) text.color = UiPalette.Paper;
                text.lineSpacing = Mathf.Max(2, text.lineSpacing);
            }
            foreach (var image in canvas.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                string path = AssetDatabase.GetAssetPath(image.sprite);
                bool poster = image.name == "Parchment" && image.transform.parent.name.StartsWith("Poster", StringComparison.Ordinal);
                if (path.EndsWith("/Parchment.png", StringComparison.Ordinal) && !poster)
                {
                    image.sprite = Surface;
                    if (image.type != UnityEngine.UI.Image.Type.Filled) image.type = UnityEngine.UI.Image.Type.Sliced;
                }
                if (path.EndsWith("/PosterFrame.png", StringComparison.Ordinal))
                { image.sprite = Frame; image.type = UnityEngine.UI.Image.Type.Sliced; }
                if (image.name == "ThemeFrame") image.color = new Color(.77f, .65f, .42f, .22f);
            }
            foreach (var button in canvas.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                if (!button.name.StartsWith("Poster", StringComparison.Ordinal) && !button.name.StartsWith("Journal", StringComparison.Ordinal))
                {
                    button.colors = UiPalette.ButtonColors(button.name == "Action0" || button.name == "Resume" || button.name == "Retry");
                    if (button.targetGraphic is UnityEngine.UI.Image image)
                    { image.sprite = Surface; image.type = UnityEngine.UI.Image.Type.Sliced; image.color = Color.white; }
                    var label = button.GetComponentInChildren<TMP_Text>(true);
                    if (label != null) label.color = UiPalette.Paper;
                    var frame = button.transform.Find("ThemeFrame");
                    if (frame != null) frame.GetComponent<UnityEngine.UI.Image>().color = new Color(.77f, .65f, .42f, .28f);
                    var glow = button.transform.Find("InteractionGlow");
                    if (glow != null)
                    {
                        var rect = (RectTransform)glow;
                        rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(0, 1);
                        rect.offsetMin = new Vector2(0, 8); rect.offsetMax = new Vector2(4, -8);
                        glow.GetComponent<UnityEngine.UI.Image>().sprite = null;
                    }
                }
                var navigation = button.navigation;
                navigation.mode = UnityEngine.UI.Navigation.Mode.Automatic;
                button.navigation = navigation;
            }
            var menu = root.Find("ExpeditionMenu");
            if (menu != null) StyleMenu(menu);
            StyleHud(root);
            var notification = root.Find("InterfaceNotification");
            if (notification != null)
            {
                notification.GetComponent<UnityEngine.UI.Image>().color = UiPalette.Ink;
                var frame = notification.Find("NoticeFrame");
                var rect = (RectTransform)frame;
                rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(0, 1);
                rect.offsetMin = Vector2.zero; rect.offsetMax = new Vector2(4, 0);
                frame.GetComponent<UnityEngine.UI.Image>().sprite = null;
                notification.SetAsLastSibling();
            }
        }

        private static void StyleMenu(Transform menu)
        {
            menu.GetComponent<UnityEngine.UI.Image>().color = UiPalette.Ink;
            menu.Find("InnerSurface").GetComponent<UnityEngine.UI.Image>().color = UiPalette.Ink;
            foreach (string name in new[] { "AshWatermark", "GuildCaption", "GuildFooter" }) menu.Find(name).gameObject.SetActive(false);
            var heading = menu.Find("Title").GetComponent<TMP_Text>();
            heading.color = UiPalette.Paper; heading.characterSpacing = 1; heading.lineSpacing = 0;
            heading.enableAutoSizing = true;
            Place(menu.Find("HeaderSeal"), 64, -42, 48, 58);
            menu.Find("HeaderSeal").GetComponent<UnityEngine.UI.Image>().color = UiPalette.Gold;
            menu.Find("GoldRule").GetComponent<UnityEngine.UI.Image>().color = new Color(.77f, .65f, .42f, .35f);
            var description = menu.Find("Description").GetComponent<TMP_Text>();
            description.color = UiPalette.Paper; description.lineSpacing = 6; description.paragraphSpacing = 10;
            foreach (var image in menu.Find("IllustratedGallery").GetComponentsInChildren<UnityEngine.UI.Image>(true).Where(x => x.name == "Plate"))
                image.color = UiPalette.Steel;
            var smith = menu.Find("SmithPanel");
            foreach (string name in new[] { "UpgradeHeading", "VariantHeading", "StatusCaption" })
                if (smith.Find(name) != null) smith.Find(name).gameObject.SetActive(false);
            foreach (var scroll in menu.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true))
            {
                scroll.scrollSensitivity = 40;
                if (scroll.verticalScrollbar != null && scroll.verticalScrollbar.targetGraphic is UnityEngine.UI.Image handle)
                { handle.sprite = null; handle.color = UiPalette.Gold; }
            }
            var options = menu.Find("Options");
            var data = new SerializedObject(menu.GetComponentInParent<UiUpgradeView>());
            var readouts = data.FindProperty("settingValues"); readouts.arraySize = 6;
            for (int i = 0; i < 6; i++)
            {
                var slider = options.Find(i < 5 ? "Slider" + i : "InterfaceVolume").GetComponent<UnityEngine.UI.Slider>();
                var handle = slider.handleRect.GetComponent<UnityEngine.UI.Image>();
                handle.sprite = Surface; handle.type = UnityEngine.UI.Image.Type.Sliced; handle.color = UiPalette.Paper;
                var colors = slider.colors; colors.highlightedColor = UiPalette.Gold; colors.selectedColor = UiPalette.Gold;
                slider.colors = colors;
                var value = Label(slider.transform, "Readout", 650, -34, 110, 24, 16);
                value.alignment = TextAlignmentOptions.TopRight;
                readouts.GetArrayElementAtIndex(i).objectReferenceValue = value;
                var line = Decoration(options, "SettingRule" + i, new Color(.77f, .65f, .42f, .12f));
                Place(line.transform, 16, -77 - i * 92, 1256, 1);
                line.transform.SetAsFirstSibling();
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void StyleHud(Transform root)
        {
            var hunter = root.Find("HunterCard");
            if (hunter == null) return;
            hunter.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            var edge = Decoration(hunter, "HunterEdge", UiPalette.Blood);
            Place(edge.transform, 0, -10, 3, 190);
            if (root.GetComponent<UiUpgradeView>() != null)
            {
                Label(hunter, "LifeLabel", 18, -10, 160, 26, 16).text = "VIDA";
                Label(hunter, "StaminaLabel", 18, -64, 160, 26, 15).text = "RESISTENCIA";
                foreach (string name in new[] { "HealthValue", "StaminaValue" })
                {
                    var value = hunter.Find(name).GetComponent<TMP_Text>();
                    value.alignment = TextAlignmentOptions.TopRight;
                    value.rectTransform.anchoredPosition = new Vector2(186, name == "HealthValue" ? -10 : -64);
                    value.rectTransform.sizeDelta = new Vector2(188, 26);
                }
            }
            var boss = root.Find("BossCard");
            boss.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            foreach (var slider in root.GetComponentsInChildren<UnityEngine.UI.Slider>(true))
            {
                if (slider.name == "HealthBar" || slider.name == "DummyHealth") slider.fillRect.GetComponent<UnityEngine.UI.Image>().color = new Color(.66f, .19f, .25f);
                else if (slider.name == "StaminaBar") slider.fillRect.GetComponent<UnityEngine.UI.Image>().color = new Color(.56f, .66f, .55f);
                else if (slider.name == "BossPosture") slider.fillRect.GetComponent<UnityEngine.UI.Image>().color = UiPalette.Gold;
            }
            var controls = root.Find("ControlsBand");
            if (controls != null) controls.GetComponent<UnityEngine.UI.Image>().color = new Color(.045f, .05f, .065f, .7f);
            var allies = root.Find("CooperativePanel");
            if (allies != null)
                for (int i = 0; i < 3; i++)
                {
                    var row = allies.Find("Ally" + i);
                    if (row == null) continue;
                    var health = row.Find("Health").GetComponent<UnityEngine.UI.Image>();
                    health.type = UnityEngine.UI.Image.Type.Filled; health.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                }
            foreach (string name in new[] { "InteractionHint", "PracticeHint" })
            {
                var hint = root.Find(name);
                if (hint != null) hint.GetComponent<TMP_Text>().color = UiPalette.Paper;
            }
        }

        private static UnityEngine.UI.Image Decoration(Transform parent, string name, Color color)
        {
            var child = parent.Find(name);
            if (child == null)
            {
                child = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)).transform;
                child.SetParent(parent, false); child.gameObject.layer = 5;
            }
            var image = child.GetComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Label(Transform parent, string name, float x, float y, float width, float height, float size)
        {
            var child = parent.Find(name);
            if (child == null)
            {
                child = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).transform;
                child.SetParent(parent, false); child.gameObject.layer = 5;
            }
            Place(child, x, y, width, height);
            var label = child.GetComponent<TMP_Text>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/07_UI/Fonts/Oswald SDF.asset");
            label.fontSize = size; label.color = UiPalette.Muted; label.raycastTarget = false;
            return label;
        }

        private static void Place(Transform target, float x, float y, float width, float height)
        {
            var rect = (RectTransform)target;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
        }

        private static void Require(bool value, string message)
        { if (!value) throw new InvalidOperationException(message); }
    }
}
