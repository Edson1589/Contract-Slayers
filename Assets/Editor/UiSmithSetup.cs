using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class UiSmithSetup
    {
        private static readonly Color Gold = UiPalette.Gold, Paper = UiPalette.Paper, Muted = UiPalette.Muted;
        private static TMP_FontAsset Heading => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/07_UI/Fonts/Oswald SDF.asset");
        private static TMP_FontAsset Body => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

        [MenuItem("Contract Slayers/UI/Apply Smithy Presentation")]
        public static void Apply()
        {
            if (UiPresentationSetup.UsesGuildPresentation()) { UiPresentationSetup.BindArt(); return; }
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Smithy setup requires Edit Mode.");
            UiIllustratedSetup.CreateSmithArt();
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var canvas = root.GetComponentInChildren<Canvas>(true);
                string before = UiIllustratedSetup.OriginalReferences(canvas);
                Build(canvas.GetComponent<UiUpgradeView>());
                Require(before == UiIllustratedSetup.OriginalReferences(canvas), "Smithy styling must preserve HUD bindings and control events.");
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log("Smithy presentation applied to ExpeditionSystems only; original HUD references and events preserved.");
        }

        public static void Build(UiUpgradeView view)
        {
            var data = new SerializedObject(view);
            var smith = ((GameObject)data.FindProperty("smith").objectReferenceValue).transform;
            var actions = (RectTransform)data.FindProperty("actionList").objectReferenceValue;
            if (smith.GetSiblingIndex() > actions.GetSiblingIndex()) smith.SetSiblingIndex(actions.GetSiblingIndex());
            Place((RectTransform)smith, 40, -140, 1600, 890);
            foreach (string name in new[] { "ResourceHeading", "RecipeHeading", "Flask", "Recipe0", "Recipe1", "Recipe2" }) smith.Find(name).gameObject.SetActive(false);
            var wallet = smith.Find("Wallet"); Place((RectTransform)wallet, 0, 0, 1600, 96);
            int[] resources = { 0, 1, 3, 2 };
            string[] captions = { "MONEDAS", "FRAGMENTOS DE GREMIO", "HIERROS DE CENIZA", "PM GANADOS" };
            string[] icons = { "Coin", "GuildFragment", "Iron", "Might" };
            for (int i = 0; i < 6; i++) wallet.Find("Resource" + i).gameObject.SetActive(resources.Contains(i));
            for (int i = 0; i < resources.Length; i++)
            {
                var badge = wallet.Find("Resource" + resources[i]); Place((RectTransform)badge, i * 405, 0, 385, 96);
                Image(badge, "Plate", "Parchment", 0, 0, 385, 96, Hex("252B30"));
                Image(badge, "Icon", icons[i], 18, -22, 50, 50, Gold);
                Text(badge, "Caption", captions[i], 84, -16, 282, 24, 15, Muted, true);
                var value = badge.Find("Value").GetComponent<TMP_Text>(); Style(value, badge, 84, -43, 282, 39, 28, Paper, true);
            }
            Text(smith, "UpgradeHeading", "01  /  MEJORAS DE RANURA", 0, -122, 760, 32, 21, Gold, true);
            Text(smith, "VariantHeading", "02  /  VARIANTES DE ESPADA", 800, -122, 800, 32, 21, Gold, true);
            var cards = data.FindProperty("smithCards"); cards.arraySize = 2;
            for (int i = 0; i < 2; i++)
            {
                float x = i * 390;
                var card = smith.Find("Equipment" + i); Place((RectTransform)card, x, -166, 370, 556);
                Image(card, "Plate", "Parchment", 0, 0, 370, 556, Hex("22282D"));
                Image(card, "TopRule", null, 0, 0, 370, 3, Gold);
                Image(card, "Icon", i == 0 ? "Sword" : "Shield", 24, -24, 64, 64, Gold);
                Text(card, "Name", i == 0 ? "ESPADA" : "ESCUDO", 110, -24, 236, 39, 25, Paper, true);
                Style((TMP_Text)data.FindProperty("smithRanks").GetArrayElementAtIndex(i).objectReferenceValue, card, 110, -72, 236, 30, 19, Gold, true);
                Style((TMP_Text)data.FindProperty("smithBonuses").GetArrayElementAtIndex(i).objectReferenceValue, card, 24, -112, 190, 66, 38, Paper, true);
                Text(card, "Effect", i == 0 ? "DAÑO BASE DE ESPADA" : "COSTE DE BLOQUEO", 24, -190, 322, 28, 16, Muted, true);
                var entry = cards.GetArrayElementAtIndex(i);
                Assign(entry, "Next", Text(card, "Next", "", 24, -236, 322, 64, 20, Paper));
                var pips = entry.FindPropertyRelative("Ranks"); pips.arraySize = 3;
                for (int pip = 0; pip < 3; pip++) pips.GetArrayElementAtIndex(pip).objectReferenceValue = Image(card, "RankPip" + pip, null, 226 + pip * 40, -134, 28, 8, Gold);
                Image(card, "CoinIcon", "Coin", 24, -320, 26, 26, Gold);
                Assign(entry, "CostCoins", Text(card, "CostCoins", "", 62, -320, 284, 30, 19, Paper, true));
                Image(card, "FragmentIcon", "GuildFragment", 24, -360, 26, 26, Gold);
                Assign(entry, "CostFragments", Text(card, "CostFragments", "", 62, -360, 284, 30, 19, Paper, true));
                Assign(entry, "Availability", Text(card, "Availability", "", 24, -406, 322, 64, 17, Gold));
            }
            var variants = Rect(smith, "Variants", 800, -166, 800, 556);
            Image(variants, "Plate", "Parchment", 0, 0, 800, 556, Hex("22282D"));
            var guild = Image(variants, "GuildVariant", "PosterFrame", 24, -20, 752, 96, Gold);
            Image(guild.transform, "Icon", "Sword", 20, -20, 56, 56, Paper);
            Text(guild.transform, "Name", "ESPADA DEL GREMIO", 96, -14, 632, 36, 23, Paper, true);
            Set(data, "smithGuildState", Text(guild.transform, "State", "", 96, -58, 632, 26, 16, Gold, true));
            Set(data, "smithGuildFrame", guild);
            var ash = Image(variants, "AshVariant", "PosterFrame", 24, -132, 752, 280, Gold);
            Image(ash.transform, "Icon", "AshSword", 20, -20, 72, 72, Gold);
            Text(ash.transform, "Name", "ESPADA DE CENIZA", 112, -20, 596, 44, 28, Paper, true);
            Set(data, "smithAshState", Text(ash.transform, "State", "", 112, -72, 290, 30, 16, Gold, true));
            Set(data, "smithRecipeState", Text(ash.transform, "RecipeState", "", 430, -72, 266, 30, 15, Gold, true));
            Image(ash.transform, "RecipeLock", "Lock", 706, -76, 22, 22, Gold);
            Set(data, "smithAshFrame", ash);
            Benefit(ash.transform, "Benefit", "+6%", "Primer golpe tras parry · 2 s", 24, -116, Hex("273630"));
            Benefit(ash.transform, "Tradeoff", "−2%", "Otros golpes de espada", 388, -116, Hex("3A292C"));
            Image(ash.transform, "CoinIcon", "Coin", 24, -232, 26, 26, Gold);
            Set(data, "smithCraftCoins", Text(ash.transform, "CostCoins", "", 62, -232, 260, 30, 19, Paper, true));
            Image(ash.transform, "IronIcon", "Iron", 388, -232, 26, 26, Gold);
            Set(data, "smithCraftIron", Text(ash.transform, "CostIron", "", 426, -232, 302, 30, 18, Paper, true));
            Set(data, "smithRecipeHint", Text(variants, "RecipeHint", "", 24, -424, 752, 48, 16, Muted));
            var charges = (TMP_Text)data.FindProperty("smithCharges").objectReferenceValue;
            Style(charges, smith, 0, -740, 1600, 26, 15, Muted, true);
            var message = (TMP_Text)data.FindProperty("smithMessage").objectReferenceValue;
            Style(message, smith, 24, -826, 1092, 44, 19, Paper);
            smith.Find("MessageScroll").gameObject.SetActive(false);
            Image(smith, "StatusPlate", "Parchment", 0, -816, 1140, 64, Hex("252B30")).transform.SetAsFirstSibling();
            Text(smith, "StatusCaption", "FORJA Y EQUIPO  /  GUARDADO INDIVIDUAL", 24, -784, 1100, 24, 15, Gold, true);
            var hud = view.GetComponent<ExpeditionHud>(); var hudData = new SerializedObject(hud);
            for (int i = 0; i < 5; i++)
            {
                var button = (UnityEngine.UI.Button)hudData.FindProperty("actions").GetArrayElementAtIndex(i).objectReferenceValue;
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.font = Body; label.fontSize = label.fontSizeMax = 22; label.fontSizeMin = 18;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            ConfigureHeathOption(view);
        }

        public static void ConfigureHeathOption(UiUpgradeView view)
        {
            if (view.HasGuildPresentation) return;
            var data = new SerializedObject(view);
            var smith = ((GameObject)data.FindProperty("smith").objectReferenceValue).transform;
            Text(smith, "VariantHeading", "02  /  ESPADAS", 800, -122, 410, 32, 21, Gold, true);
            var image = Image(smith, "VariantNext", "Parchment", 1230, -116, 370, 42, Gold);
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Icons/Surface.png"); image.color = Color.white;
            image.raycastTarget = true;
            var button = image.GetComponent<UnityEngine.UI.Button>() ?? image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image; button.colors = UiPalette.ButtonColors(false);
            Text(image.transform, "Caption", "Ver amuletos", 12, -4, 346, 32, 20, Paper, true).alignment = TextAlignmentOptions.Center;
            UiFeedbackSetup.StyleControl(button);
            Set(data, "smithVariantNext", button);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Benefit(Transform parent, string name, string value, string caption, float x, float y, Color color)
        {
            var box = Image(parent, name, "Parchment", x, y, 340, 92, color);
            Text(box.transform, "Value", value, 16, -6, 308, 46, 29, Paper, true);
            Text(box.transform, "Caption", caption, 16, -56, 308, 26, 17, Paper);
        }
        private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = parent.Find(name) as RectTransform;
            if (rect == null) { rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.gameObject.layer = 5; }
            Place(rect, x, y, width, height); return rect;
        }
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        { rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height); }
        private static UnityEngine.UI.Image Image(Transform parent, string name, string sprite, float x, float y, float width, float height, Color color)
        {
            var rect = Rect(parent, name, x, y, width, height);
            var image = rect.GetComponent<UnityEngine.UI.Image>() ?? rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite == null ? null : AssetDatabase.LoadAssetAtPath<Sprite>(UiIllustratedSetup.Art + sprite + ".png");
            image.type = sprite == "Parchment" || sprite == "PosterFrame" ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.color = color; image.raycastTarget = false; return image;
        }
        private static TMP_Text Text(Transform parent, string name, string caption, float x, float y, float width, float height, float size, Color color, bool heading = false)
        {
            var rect = Rect(parent, name, x, y, width, height);
            var text = rect.GetComponent<TextMeshProUGUI>() ?? rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = caption; Style(text, parent, x, y, width, height, size, color, heading); return text;
        }
        private static void Style(TMP_Text text, Transform parent, float x, float y, float width, float height, float size, Color color, bool heading = false)
        {
            text.transform.SetParent(parent, false); Place(text.rectTransform, x, y, width, Mathf.Max(height, size * (heading ? 1.55f : 1.35f)));
            var fitter = text.GetComponent<UnityEngine.UI.LayoutElement>(); if (fitter != null) fitter.ignoreLayout = true;
            text.font = heading ? Heading : Body; text.fontSize = text.fontSizeMax = size; text.fontSizeMin = size - 2;
            text.enableAutoSizing = true; text.color = color; text.raycastTarget = false; text.overflowMode = TextOverflowModes.Truncate;
        }
        private static void Set(SerializedObject data, string field, UnityEngine.Object value) => data.FindProperty(field).objectReferenceValue = value;
        private static void Assign(SerializedProperty entry, string field, UnityEngine.Object value) => entry.FindPropertyRelative(field).objectReferenceValue = value;
        private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
