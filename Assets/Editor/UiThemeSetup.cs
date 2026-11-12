using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ContractSlayers;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace ContractSlayers.Editor
{
    public static class UiThemeSetup
    {
        private const string Art = "Assets/07_UI/Icons/";
        private const string FontPath = "Assets/07_UI/Fonts/Oswald SDF.asset";
        private static readonly Color Ink = UiPalette.Ink;
        private static readonly Color Steel = UiPalette.Steel;
        private static readonly Color Gold = UiPalette.Gold;
        private static readonly Color Paper = UiPalette.Paper;
        private static readonly Color Blood = UiPalette.Blood;
        private static TMP_FontAsset heading;

        [MenuItem("Contract Slayers/UI/Apply Dark Fantasy Theme")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "UI styling is edit-mode only.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "Save open scenes before styling UI.");
            CreateArt();
            CreateFont();
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                Style(root.GetComponentInChildren<Canvas>(true));
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var active = SceneManager.GetActiveScene();
            var trial = SceneManager.GetSceneByPath(TrialSetup.ScenePath);
            bool alreadyOpen = trial.IsValid() && trial.isLoaded;
            if (!alreadyOpen) trial = EditorSceneManager.OpenScene(TrialSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                Style(trial.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Canvas>(true)).Single());
                EditorSceneManager.MarkSceneDirty(trial);
                Require(EditorSceneManager.SaveScene(trial), "Could not save the trial UI.");
            }
            finally
            {
                if (!alreadyOpen) EditorSceneManager.CloseScene(trial, true);
                SceneManager.SetActiveScene(active);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Dark fantasy UI applied to the shared expedition prefab and TestArena. No gameplay or profile changes.");
        }

        private static void CreateFont()
        {
            heading = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (heading != null) return;
            // Keep the licensed source outside the vendor's Editor folder for player builds.
            AssetDatabase.CopyAsset("Assets/Photon/Fusion/Editor/EditorResources/Fonts/Oswald-Header.ttf", "Assets/07_UI/Fonts/Oswald.ttf");
            AssetDatabase.CopyAsset("Assets/Photon/Fusion/Editor/EditorResources/Fonts/OFL.txt", "Assets/07_UI/Fonts/Oswald-OFL.txt");
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/07_UI/Fonts/Oswald.ttf");
            heading = TMP_FontAsset.CreateFontAsset(source, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            heading.name = "Oswald SDF";
            var characters = new string(Enumerable.Range(32, 95).Select(x => (char)x).ToArray()) + "ÁÉÍÓÚÜÑáéíóúüñ¡¿·—−";
            Require(heading.TryAddCharacters(characters, out string missing), "Heading glyphs missing: " + missing);
            heading.atlasPopulationMode = AtlasPopulationMode.Static;
            heading.fallbackFontAssetTable = new List<TMP_FontAsset> { AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset") };
            AssetDatabase.CreateAsset(heading, FontPath);
            foreach (var texture in heading.atlasTextures) { texture.name = "Oswald Atlas"; AssetDatabase.AddObjectToAsset(texture, heading); }
            heading.material.name = "Oswald Material";
            AssetDatabase.AddObjectToAsset(heading.material, heading);
        }

        private static void Style(Canvas canvas)
        {
            var root = canvas.transform;
            var references = ReferenceSnapshot(root);
            var controls = root.GetComponentsInChildren<UnityEngine.UI.Selectable>(true);
            var events = controls.ToDictionary(x => x, ControlSnapshot);
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                text.color = Paper;
                text.raycastTarget = false;
                text.lineSpacing = 3;
                if (text.name == "Title" || text.name == "Result")
                { text.font = heading; text.characterSpacing = 2; text.color = Gold; }
            }
            foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true)) StyleButton(button);
            foreach (var slider in root.GetComponentsInChildren<UnityEngine.UI.Slider>(true)) StyleBar(slider);
            foreach (var toggle in root.GetComponentsInChildren<UnityEngine.UI.Toggle>(true))
            {
                ((UnityEngine.UI.Image)toggle.targetGraphic).color = Color.white;
                var tick = (UnityEngine.UI.Image)toggle.graphic;
                tick.sprite = Sprite("Check"); tick.color = Gold; tick.raycastTarget = false;
                toggle.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
                toggle.colors = Colors(false);
            }
            foreach (string path in new[] { "TrialMenus/TrialMenu", "TrialMenus/CombatTestMenu", "EncounterResult", "CooperativePanel", "ExpeditionMenu" })
            {
                var panel = root.Find(path);
                if (panel != null) Surface(panel.GetComponent<UnityEngine.UI.Image>(), Ink, true);
            }
            var menus = root.Find("TrialMenus");
            if (menus != null)
            {
                Place(menus, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1100, 700));
                Place(menus.Find("TrialMenu"), new Vector2(.5f, .5f), new Vector2(-280, 0), new Vector2(520, 650));
                Place(menus.Find("CombatTestMenu"), new Vector2(.5f, .5f), new Vector2(280, 0), new Vector2(520, 650));
            }
            StyleGameplay(root);
            var panelRoot = root.Find("ExpeditionMenu");
            if (panelRoot != null) { StyleMenu(panelRoot); panelRoot.SetAsLastSibling(); }
            var after = ReferenceSnapshot(root);
            foreach (var item in references)
                Require(after.TryGetValue(item.Key, out UnityEngine.Object current) && current == item.Value, "UI reference changed: " + item.Key);
            foreach (var item in events) Require(ControlSnapshot(item.Key) == item.Value, "Functional control changed: " + item.Key.name);
            if (root.GetComponent<UiFeedback>() != null) UiFeedbackSetup.Style(canvas);
            if (root.GetComponent<UiUpgradeView>() != null) UiIllustratedSetup.Style(canvas);
        }

        private static void StyleMenu(Transform panel)
        {
            Place(panel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1320, 840));
            Surface(panel.GetComponent<UnityEngine.UI.Image>(), Ink, true);
            Decor(panel, "AshWatermark", "Guild", new Vector2(0, .5f), new Vector2(85, -30), new Vector2(520, 520), new Color(Gold.r, Gold.g, Gold.b, .045f)).transform.SetAsFirstSibling();
            var veil = Decor(panel, "MenuVeil", "Surface", Vector2.zero, Vector2.zero, Vector2.zero, new Color(.015f, .018f, .025f, .92f));
            Stretch(veil.rectTransform, new Vector2(-2400, -1600), new Vector2(2400, 1600));
            veil.transform.SetAsFirstSibling();
            var surface = Decor(panel, "InnerSurface", "Surface", Vector2.zero, Vector2.zero, Vector2.zero, Ink);
            surface.type = UnityEngine.UI.Image.Type.Sliced;
            Stretch(surface.rectTransform, Vector2.zero, Vector2.zero); surface.transform.SetSiblingIndex(1);
            Decor(panel, "HeaderSeal", "Guild", new Vector2(0, 1), new Vector2(62, -20), new Vector2(68, 80), Gold);
            var kicker = Label(panel, "GuildCaption", "GREMIO DE LOS CAZADORES", new Vector2(0, 1), new Vector2(152, -23), new Vector2(1040, 24), 16);
            kicker.characterSpacing = 4; kicker.color = Gold;
            Place(panel.Find("Title"), new Vector2(0, 1), new Vector2(150, -48), new Vector2(1110, 56));
            panel.Find("Title").GetComponent<TMP_Text>().fontSize = 38;
            Place(panel.Find("GoldRule"), new Vector2(.5f, 1), new Vector2(0, -120), new Vector2(1192, 1));
            panel.Find("GoldRule").GetComponent<UnityEngine.UI.Image>().color = Gold;
            panel.Find("GoldRule").GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            var description = panel.Find("Description").GetComponent<TMP_Text>();
            Place(description.transform, new Vector2(0, 1), new Vector2(64, -160), new Vector2(650, 570));
            description.paragraphSpacing = 8; description.lineSpacing = 3;
            Place(panel.Find("Actions"), new Vector2(1, 1), new Vector2(-35, -160), new Vector2(450, 520));
            var layout = panel.Find("Actions").GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 14;
            foreach (var button in panel.Find("Actions").GetComponentsInChildren<UnityEngine.UI.Button>(true))
                button.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 74;
            Place(panel.Find("Close"), new Vector2(1, 0), new Vector2(-35, 28), new Vector2(450, 52));
            var footer = Label(panel, "GuildFooter", "ACERO   /   CENIZA   /   JURAMENTO", new Vector2(0, 0), new Vector2(64, 34), new Vector2(670, 28), 15);
            footer.color = Gold; footer.characterSpacing = 3;
            var options = panel.Find("Options");
            Place(options, new Vector2(0, 1), new Vector2(64, -165), new Vector2(1192, 560));
            for (int i = 0; i < 5; i++)
            {
                Place(options.Find("Label" + i), new Vector2(0, 1), new Vector2(12, -i * 90), new Vector2(450, 40));
                Place(options.Find("Slider" + i), new Vector2(0, 1), new Vector2(490, -i * 90 - 4), new Vector2(650, 32));
            }
            Place(options.Find("InvertY"), new Vector2(0, .5f), new Vector2(12, -225), new Vector2(500, 42));
            var code = panel.Find("RoomCode");
            if (code != null)
            {
                Place(code, new Vector2(1, 1), new Vector2(-35, -160), new Vector2(450, 70));
                Surface(code.GetComponent<UnityEngine.UI.Image>(), Steel, true);
                code.GetComponent<TMP_InputField>().caretColor = Gold;
            }
            if (panel.GetComponent<UiPanelMotion>() == null) panel.gameObject.AddComponent<UiPanelMotion>();
        }

        private static void StyleGameplay(Transform root)
        {
            var hunter = Card(root, "HunterCard", new Vector2(0, 1), new Vector2(32, -32), new Vector2(478, 340));
            hunter.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            Move(root, hunter, "HealthValue", new Vector2(54, -23), new Vector2(395, 28));
            Move(root, hunter, "HealthBar", new Vector2(24, -61), new Vector2(430, 28));
            Move(root, hunter, "StaminaValue", new Vector2(54, -108), new Vector2(395, 28));
            Move(root, hunter, "StaminaBar", new Vector2(24, -146), new Vector2(430, 18));
            Move(root, hunter, "CombatStatus", new Vector2(24, -194), new Vector2(430, 128));
            Decor(hunter, "HealthIcon", "Flask", new Vector2(0, 1), new Vector2(24, -23), new Vector2(22, 28), Gold);
            Decor(hunter, "StaminaIcon", "Sword", new Vector2(0, 1), new Vector2(24, -106), new Vector2(22, 28), Gold);
            var boss = Card(root, "BossCard", new Vector2(1, 1), new Vector2(-32, -32), new Vector2(590, 345));
            boss.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            Move(root, boss, "TrainingStatus", new Vector2(24, -20), new Vector2(542, 106));
            Move(root, boss, "DummyHealth", new Vector2(24, -137), new Vector2(542, 26));
            Move(root, boss, "BossPosture", new Vector2(24, -179), new Vector2(542, 12));
            Move(root, boss, "BossCue", new Vector2(24, -213), new Vector2(542, 112));
            var status = root.Find("SessionStatus");
            if (status != null) Place(status, new Vector2(0, 0), new Vector2(36, 116), new Vector2(720, 60));
            var locked = root.Find("LockStatus");
            if (locked != null) { locked.GetComponent<TMP_Text>().fontSize = 18; locked.GetComponent<TMP_Text>().color = Gold; }
            var controls = root.Find("Controls");
            if (controls != null)
            {
                var band = Card(root, "ControlsBand", new Vector2(.5f, 0), new Vector2(0, 16), new Vector2(1848, 76));
                controls.SetParent(band, false);
                Place(controls, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1800, 58));
                controls.GetComponent<TMP_Text>().fontSize = 18;
                controls.GetComponent<TMP_Text>().alignment = TextAlignmentOptions.Center;
                TrackGameplayRoot(root, band.gameObject);
            }
            var allies = root.Find("CooperativePanel");
            if (allies != null)
            {
                Place(allies, new Vector2(0, 1), new Vector2(32, -392), new Vector2(478, 340));
                Place(allies.Find("CooperativeStatus"), new Vector2(0, 1), new Vector2(22, -18), new Vector2(434, 304));
                allies.Find("CooperativeStatus").GetComponent<TMP_Text>().fontSize = 20;
            }
            TrackGameplayRoot(root, hunter.gameObject);
            TrackGameplayRoot(root, boss.gameObject);
            hunter.SetAsFirstSibling();
            boss.SetAsFirstSibling();
        }

        private static void TrackGameplayRoot(Transform canvas, GameObject item)
        {
            var hud = canvas.GetComponent<ExpeditionHud>();
            if (hud == null) return;
            var so = new SerializedObject(hud);
            var list = so.FindProperty("gameplayHud");
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) return;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
            so.ApplyModifiedPropertiesWithoutUndo();
            item.SetActive(false);
        }

        private static void StyleButton(UnityEngine.UI.Button button)
        {
            bool primary = button.name == "Action0" || button.name == "Resume" || button.name == "Retry";
            var image = button.GetComponent<UnityEngine.UI.Image>();
            Surface(image, Color.white, false);
            button.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
            button.colors = Colors(primary);
            Frame(button.transform);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.fontSize = 22; label.color = Paper;
            label.enableAutoSizing = true; label.fontSizeMin = 18; label.fontSizeMax = 22;
            Stretch(label.rectTransform, new Vector2(45, 5), new Vector2(-24, -5));
            label.alignment = TextAlignmentOptions.MidlineLeft;
            Decor(button.transform, "ActionGlyph", "Chevron", new Vector2(0, .5f), new Vector2(14, 0), new Vector2(18, 18), Gold);
        }

        private static void StyleBar(UnityEngine.UI.Slider slider)
        {
            Surface(slider.GetComponent<UnityEngine.UI.Image>(), Ink, true);
            bool health = slider.name == "HealthBar" || slider.name == "DummyHealth";
            var fill = slider.fillRect.GetComponent<UnityEngine.UI.Image>();
            fill.sprite = Sprite("Surface"); fill.type = UnityEngine.UI.Image.Type.Sliced;
            fill.color = health ? Hex("B44F59") : slider.name == "StaminaBar" ? Hex("99A8AD") : Gold;
            fill.raycastTarget = false;
            if (slider.handleRect != null)
            {
                slider.handleRect.GetComponent<UnityEngine.UI.Image>().color = Gold;
                slider.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
                slider.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
                var colors = UnityEngine.UI.ColorBlock.defaultColorBlock;
                colors.fadeDuration = .12f;
                slider.colors = colors;
            }
            if (slider.name != "HealthBar" && slider.name != "DummyHealth" && slider.name != "StaminaBar") return;
            var track = Child(slider.transform, "TrailTrack");
            Stretch(track, new Vector2(3, 3), new Vector2(-3, -3)); track.SetAsFirstSibling();
            var trail = Decor(track, "Trail", "Surface", Vector2.zero, Vector2.zero, Vector2.zero, health ? Gold : Steel);
            Stretch(trail.rectTransform, Vector2.zero, Vector2.zero);
            var feedback = slider.GetComponent<UiBarFeedback>() ?? slider.gameObject.AddComponent<UiBarFeedback>();
            TrialSetup.Set(feedback, "trail", trail.rectTransform);
            if (slider.name == "HealthBar")
            {
                var warning = Decor(slider.transform, "LowHealth", "Frame", Vector2.zero, Vector2.zero, Vector2.zero, new Color(1, .25f, .25f, 0));
                Stretch(warning.rectTransform, new Vector2(-3, -3), new Vector2(3, 3));
                warning.type = UnityEngine.UI.Image.Type.Sliced;
                TrialSetup.Set(feedback, "warning", warning);
            }
        }

        private static UnityEngine.UI.ColorBlock Colors(bool primary) => new UnityEngine.UI.ColorBlock
        {
            normalColor = primary ? Blood : Steel, highlightedColor = primary ? Hex("99505A") : Hex("46515B"),
            pressedColor = Hex("493B2C"), selectedColor = Hex("625239"), disabledColor = Hex("24262A"),
            colorMultiplier = 1, fadeDuration = .12f
        };

        private static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var card = Child(parent, name);
            Place(card, anchor, position, size);
            var image = card.GetComponent<UnityEngine.UI.Image>() ?? card.gameObject.AddComponent<UnityEngine.UI.Image>();
            Surface(image, new Color(Ink.r, Ink.g, Ink.b, .94f), true);
            image.raycastTarget = false;
            return card;
        }

        private static void Move(Transform root, Transform parent, string name, Vector2 position, Vector2 size)
        {
            var item = root.Find(name) ?? parent.Find(name);
            if (item == null) return;
            item.SetParent(parent, false);
            Place(item, new Vector2(0, 1), position, size);
        }

        private static void Surface(UnityEngine.UI.Image image, Color color, bool frame)
        {
            if (image == null) return;
            image.sprite = Sprite("Surface"); image.type = UnityEngine.UI.Image.Type.Sliced; image.color = color;
            if (frame) Frame(image.transform);
        }

        private static void Frame(Transform parent)
        {
            var image = Decor(parent, "ThemeFrame", "Frame", Vector2.zero, Vector2.zero, Vector2.zero, new Color(Gold.r, Gold.g, Gold.b, .55f));
            image.type = UnityEngine.UI.Image.Type.Sliced;
            Stretch(image.rectTransform, Vector2.zero, Vector2.zero);
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var item = parent.Find(name) as RectTransform;
            if (item != null) return item;
            item = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            item.gameObject.layer = 5; item.SetParent(parent, false);
            return item;
        }

        private static UnityEngine.UI.Image Decor(Transform parent, string name, string sprite, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var rect = Child(parent, name); Place(rect, anchor, position, size);
            var image = rect.GetComponent<UnityEngine.UI.Image>() ?? rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = Sprite(sprite); image.color = color; image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Label(Transform parent, string name, string content, Vector2 anchor, Vector2 position, Vector2 size, float points)
        {
            var rect = Child(parent, name); Place(rect, anchor, position, size);
            var text = rect.GetComponent<TextMeshProUGUI>() ?? rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = content; text.font = heading; text.fontSize = points; text.raycastTarget = false;
            return text;
        }

        private static void Place(Transform item, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)item;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor; rect.anchoredPosition = position; rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = min; rect.offsetMax = max; }

        private static Dictionary<string, UnityEngine.Object> ReferenceSnapshot(Transform root)
        {
            var result = new Dictionary<string, UnityEngine.Object>();
            foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!(component is TrialHud) && !(component is ExpeditionHud)) continue;
                var property = new SerializedObject(component).GetIterator();
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference)
                        result.Add(component.GetType().FullName + ":" + property.propertyPath, property.objectReferenceValue);
            }
            return result;
        }

        private static string ControlSnapshot(UnityEngine.UI.Selectable control)
        {
            var button = control as UnityEngine.UI.Button;
            if (button != null) return JsonUtility.ToJson(button.onClick) + control.interactable;
            var slider = control as UnityEngine.UI.Slider;
            if (slider != null) return JsonUtility.ToJson(slider.onValueChanged) + slider.minValue + ":" + slider.maxValue + ":" + slider.value + ":" + slider.wholeNumbers + ":" + slider.interactable;
            var toggle = control as UnityEngine.UI.Toggle;
            if (toggle != null) return JsonUtility.ToJson(toggle.onValueChanged) + toggle.isOn + ":" + toggle.interactable;
            var field = control as TMP_InputField;
            return field != null ? JsonUtility.ToJson(field.onValueChanged) + JsonUtility.ToJson(field.onEndEdit) + field.characterLimit + ":" + field.characterValidation + ":" + field.text : "";
        }

        private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");
        private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

        private static void CreateArt()
        {
            foreach (string name in new[] { "Surface", "Frame", "Guild", "Sword", "Flask", "Chevron", "Check" })
            {
                string path = Art + name + ".png";
                if (File.Exists(path)) continue;
                int size = name == "Guild" ? 512 : 96;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + .5f) / size, (y + .5f) / size);
                    float edge = Mathf.Min(p.x, 1 - p.x, p.y, 1 - p.y);
                    float cut = Mathf.Max(.065f - (p.x + p.y), .065f - (2 - p.x - p.y));
                    float alpha = 0;
                    if (name == "Surface") { alpha = cut > 0 ? 0 : 1; pixels[y * size + x] = new Color(1 - p.y * .13f, 1 - p.y * .13f, 1 - p.y * .13f, alpha); continue; }
                    if (name == "Frame") alpha = edge < .013f && cut <= 0 ? 1 : cut > -.016f && cut <= 0 ? 1 : 0;
                    if (name == "Chevron") alpha = Mathf.Abs(p.x - (.28f + .65f * Mathf.Min(p.y, 1 - p.y))) < .07f ? 1 : 0;
                    if (name == "Check") alpha = Mathf.Min(Line(p, new Vector2(.15f, .5f), new Vector2(.4f, .25f)), Line(p, new Vector2(.4f, .25f), new Vector2(.86f, .82f))) < .06f ? 1 : 0;
                    if (name == "Flask") alpha = ((p.x > .35f && p.x < .65f && p.y > .62f && p.y < .9f) || Vector2.Distance(p, new Vector2(.5f, .36f)) < .29f) ? 1 : 0;
                    if (name == "Sword") alpha = Sword(p) ? 1 : 0;
                    if (name == "Guild")
                    {
                        var q = p - new Vector2(.5f, .5f);
                        float radius = q.magnitude;
                        bool ring = Mathf.Abs(radius - .42f) < .004f || Mathf.Abs(radius - .385f) < .002f;
                        bool shield = Mathf.Abs(p.x - .5f) < .23f && p.y < .7f && p.y > .19f + Mathf.Abs(p.x - .5f) * 1.45f;
                        bool inner = Mathf.Abs(p.x - .5f) < .211f && p.y < .68f && p.y > .214f + Mathf.Abs(p.x - .5f) * 1.45f;
                        alpha = ring || (shield && !inner) || Sword(p) ? 1 : 0;
                    }
                    pixels[y * size + x] = new Color(1, 1, 1, alpha);
                }
                texture.SetPixels(pixels); texture.Apply(); File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100; importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                if (name == "Surface" || name == "Frame") importer.spriteBorder = new Vector4(10, 10, 10, 10);
                importer.SaveAndReimport();
            }
        }

        private static bool Sword(Vector2 p) => (p.y > .23f && p.y < .78f && Mathf.Abs(p.x - .5f) < .035f) ||
            (p.y >= .78f && p.y < .89f && Mathf.Abs(p.x - .5f) < (.89f - p.y) * .33f) ||
            (p.y > .2f && p.y < .25f && p.x > .32f && p.x < .68f) ||
            (p.y > .08f && p.y < .2f && Mathf.Abs(p.x - .5f) < .026f);
        private static float Line(Vector2 point, Vector2 a, Vector2 b) => Vector2.Distance(point, a + (b - a) * Mathf.Clamp01(Vector2.Dot(point - a, b - a) / (b - a).sqrMagnitude));
    }
}
