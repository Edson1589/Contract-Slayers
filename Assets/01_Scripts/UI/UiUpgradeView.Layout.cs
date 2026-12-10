using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        [SerializeField] private Sprite guildCrest, forgedSteel, blackLeather, parchment, posterBorder, nodeMedallion;
        [SerializeField] private Sprite sealGlyph, guildFragmentGlyph;
        [SerializeField] private Sprite[] techniqueGlyphs, nodeGlyphs;
        [SerializeField] private TMP_FontAsset displayFont, readingFont;
        private RectTransform screenContent;
        private Vector2 sheetSize;
        private ExpeditionScreen sheetScreen = (ExpeditionScreen)(-1);
        public bool HasGuildPresentation => guildCrest != null && techniqueGlyphs != null && techniqueGlyphs.Length > 0;

        private void LayoutSheet(ExpeditionScreen screen, bool busy)
        {
            if (screenContent == null)
            {
                screenContent = Region(menu, "ScreenContent", 0, 0, 0, 0);
                screenContent.SetSiblingIndex(menu.Find("Title").GetSiblingIndex());
                actionList.GetComponent<VerticalLayoutGroup>().enabled = false;
                Fill(actionList);
                var veil = menu.Find("MenuVeil").GetComponent<Image>();
                veil.raycastTarget = true;
            }

            var visible = busy ? ExpeditionScreen.None : screen;
            bool main = visible == ExpeditionScreen.Main;
            bool pause = visible == ExpeditionScreen.Pause;
            bool tutorial = visible is ExpeditionScreen.TutorialWelcome or ExpeditionScreen.TutorialComplete;
            sheetSize = visible switch
            {
                ExpeditionScreen.Main => new Vector2(1920, 1080),
                ExpeditionScreen.Pause => new Vector2(590, 920),
                ExpeditionScreen.Join => new Vector2(794, 650),
                ExpeditionScreen.Options => new Vector2(1344, 864),
                ExpeditionScreen.Help => new Vector2(1192, 800),
                ExpeditionScreen.TutorialWelcome => new Vector2(700, 367),
                ExpeditionScreen.TutorialComplete => new Vector2(790, 488),
                ExpeditionScreen.None => new Vector2(900, 380),
                _ => new Vector2(1808, 1016)
            };
            menu.anchorMin = menu.anchorMax = pause ? new Vector2(1, .5f) : new Vector2(.5f, .5f);
            menu.pivot = pause ? new Vector2(1, .5f) : new Vector2(.5f, .5f);
            menu.anchoredPosition = pause ? new Vector2(-54, 0) : Vector2.zero;
            menu.sizeDelta = sheetSize;
            if (menu.TryGetComponent<UiPanelMotion>(out var motion))
                motion.FitWithinParent(tutorial || visible is ExpeditionScreen.Contracts or ExpeditionScreen.ContractDetails or
                    ExpeditionScreen.Join or ExpeditionScreen.Room or ExpeditionScreen.Result or ExpeditionScreen.Help ? sheetSize : Vector2.zero);
            Fill(screenContent);

            var background = menu.Find("InnerSurface").GetComponent<Image>();
            var edge = menu.Find("ThemeFrame").GetComponent<Image>();
            var veilImage = menu.Find("MenuVeil").GetComponent<Image>();
            veilImage.color = new Color(.012f, .009f, .008f, main ? .10f : pause ? .30f : tutorial ? .44f : .78f);
            background.sprite = forgedSteel != null ? forgedSteel : background.sprite;
            background.type = Image.Type.Simple;
            background.color = main ? Color.clear : new Color(.32f, .32f, .34f, 1f);
            Fill(background.rectTransform);
            edge.color = main ? Color.clear : new Color(.77f, .60f, .31f, .55f);
            Fill(edge.rectTransform);
            if (menu.TryGetComponent<Image>(out var panel)) panel.color = Color.clear;

            if (sheetScreen != visible)
            {
                foreach (Transform pageRoot in screenContent) pageRoot.gameObject.SetActive(false);
                sheetScreen = visible;
            }
            var heading = menu.Find("Title").GetComponent<TMP_Text>();
            heading.gameObject.SetActive(!main);
            StyleText(heading, true, pause ? 46 : 44, pause ? 28 : 34, UiPalette.Paper);
            heading.alignment = TextAlignmentOptions.MidlineLeft;
            float headingWidth = sheetSize.x - (tutorial ? 94 : pause ? 112 : 315);
            Position(heading.rectTransform, 47, 21, headingWidth, 70);
            var close = (RectTransform)menu.Find("Close");
            Position(close, sheetSize.x - 221, pause ? sheetSize.y - 81 : 34, 176, 48);
            SkinButton(close.GetComponent<Button>(), false);
            close.GetComponentInChildren<TMP_Text>(true).text = hud.HasParentPage ? "Volver" : "Cerrar";
            var rule = (RectTransform)menu.Find("GoldRule");
            Position(rule, main ? 112 : 48, main ? 473 : 105, main ? 586 : sheetSize.x - 96, 1);
            description.gameObject.SetActive(false);
            description.font = readingFont != null ? readingFont : description.font;

            for (int i = 0; i < actionIcons.Length; i++)
            {
                var icon = actionIcons[i];
                var button = icon.transform.parent.GetComponent<Button>();
                Position((RectTransform)button.transform, sheetSize.x - 460, 138 + 69 * i, 408, 56);
                icon.sprite = equipmentIcons[3];
                ApplyTechniqueIconShape(icon);
                icon.color = button.interactable ? Gold : UiPalette.Muted;
                SkinButton(button, i == 0);
            }
        }

        private void SkinButton(Button button, bool primary)
        {
            button.colors = UiPalette.ButtonColors(primary);
            if (button.targetGraphic is Image fill && blackLeather != null)
            {
                fill.sprite = blackLeather;
                fill.type = Image.Type.Simple;
                fill.color = Color.white;
            }
            var label = button.GetComponentInChildren<TMP_Text>(true);
            StyleText(label, false, 24, 18, button.interactable ? Paper : UiPalette.Muted);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.Normal;
        }

        private RectTransform Page(ExpeditionScreen screen)
        {
            var root = Region(screenContent, screen.ToString(), 0, 0, sheetSize.x, sheetSize.y);
            root.gameObject.SetActive(true);
            return root;
        }

        private void MoveAction(int index, float x, float y, float width, string caption = null, bool primary = false, Sprite icon = null)
        {
            var button = actionIcons[index].transform.parent.GetComponent<Button>();
            Position((RectTransform)button.transform, x, y, width, 54);
            if (caption != null) button.GetComponentInChildren<TMP_Text>(true).text = caption;
            if (icon != null)
            {
                actionIcons[index].sprite = icon;
                if (ApplyTechniqueIconShape(actionIcons[index]) && button.interactable) actionIcons[index].color = Color.white;
            }
            SkinButton(button, primary);
        }

        private RectTransform Plaque(Transform parent, string name, float x, float y, float width, float height, bool paper = false)
        {
            var box = Region(parent, name, x, y, width, height);
            var fill = Artwork(box, "Surface", 0, 0, width, height, paper ? parchment : blackLeather,
                paper ? new Color(.89f, .80f, .67f) : new Color(.45f, .44f, .46f));
            fill.transform.SetAsFirstSibling();
            var trim = SetTrim(box, "Trim", width, height, new Color(.77f, .60f, .35f, .52f));
            trim.transform.SetSiblingIndex(1);
            return box;
        }

        private TMP_Text Inscription(Transform parent, string name, string value, float x, float y, float width, float height,
            float size = 25, Color? color = null, bool heading = false, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var rect = Region(parent, name, x, y, width, height);
            if (!rect.TryGetComponent<TextMeshProUGUI>(out var label)) label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            StyleText(label, heading, size, size * .78f, color ?? Paper);
            label.text = value;
            label.alignment = alignment;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        private void StyleText(TMP_Text text, bool heading, float max, float min, Color color)
        {
            var font = heading ? displayFont : readingFont;
            if (font != null && text.font != font) text.font = font;
            text.fontSize = max;
            text.fontSizeMax = max;
            text.fontSizeMin = min;
            text.enableAutoSizing = true;
            text.color = color;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
        }

        private Button Choice(Transform parent, string name, string caption, float x, float y, float width, float height, Action selected, bool current = false,
            bool framed = true)
        {
            var image = Artwork(parent, name, x, y, width, height, blackLeather, Color.white);
            var rect = image.rectTransform;
            if (!rect.TryGetComponent<Button>(out var button))
            {
                button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                image.raycastTarget = true;
                button.onClick.AddListener(() => selected());
                rect.gameObject.AddComponent<UiControlFeedback>();
            }
            button.colors = UiPalette.ButtonColors(current);
            if (framed)
            {
                SetTrim(rect, "ChoiceTrim", width, height, Gold * new Color(1, 1, 1, current ? .78f : .36f));
                Artwork(rect, "SelectionInlay", 5, 8, 2, height - 16, null, Gold).gameObject.SetActive(current);
            }
            Inscription(rect, "Label", caption, 10, 2, width - 20, height - 4, 23, current ? Gold : Paper, false, TextAlignmentOptions.Center);
            return button;
        }

        private Image SetTrim(Transform parent, string name, float width, float height, Color tint)
        {
            var trim = Artwork(parent, name, 1, 1, width - 2, height - 2, posterBorder, posterBorder != null ? tint : Color.clear);
            trim.raycastTarget = false;
            if (posterBorder != null) trim.type = Image.Type.Sliced;
            return trim;
        }

        private void Tabs(Transform parent, string[] labels, int selected, Action<int> onSelect, float x, float y, float width, string group = "Tabs")
        {
            var row = Region(parent, group, x, y, width, 53);
            float cell = (width - (labels.Length - 1) * 8) / labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                Choice(row, "Tab" + i, labels[i], i * (cell + 8), 0, cell, 52, () => onSelect(index), i == selected);
            }
        }

        private static Image Artwork(Transform parent, string name, float x, float y, float width, float height, Sprite sprite, Color tint, bool fit = false)
        {
            var rect = Region(parent, name, x, y, width, height);
            if (!rect.TryGetComponent<Image>(out var image))
            {
                image = rect.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
            }
            image.sprite = sprite;
            image.color = tint;
            image.preserveAspect = fit;
            return image;
        }

        private static RectTransform Region(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)parent.Find(name);
            if (rect == null)
            {
                rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                rect.gameObject.layer = parent.gameObject.layer;
                rect.SetParent(parent, false);
            }
            Position(rect, x, y, width, height);
            return rect;
        }

        private static void Position(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
