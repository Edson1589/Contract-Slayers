using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private RectTransform interactionPlaque, fieldPlaque;
        private TMP_Text stationTitle, fieldTitle;
        private Image stationGlyph;
        private UiSurfaceEffect interactionGlint, fieldGlint;
        private RefugeService lastService;
        private string fieldState;
        private bool styledRefugeControls;

        public void RenderInteractionPrompt(TMP_Text label, string caption, RefugeService service)
        {
            if (string.IsNullOrEmpty(caption))
            {
                if (interactionPlaque != null) interactionPlaque.gameObject.SetActive(false);
                return;
            }
            if (interactionPlaque != null && interactionPlaque.gameObject.activeSelf && lastService == service && stationTitle.text == caption) return;

            if (interactionPlaque == null)
            {
                interactionPlaque = PromptPlaque(label, "InteractionPrompt", 454, 72);
                DrawKeycap(interactionPlaque, "Keycap", "F", 397, 15, 43, 42, 27);
                Artwork(interactionPlaque, "StationMedallion", 12, 11, 50, 50, nodeMedallion, Gold, true);
                stationGlyph = Artwork(interactionPlaque, "StationGlyph", 22, 21, 30, 30, null, Paper, true);
                Artwork(interactionPlaque, "Separator", 73, 16, 1, 40, null, Gold * new Color(1, 1, 1, .5f));
                stationTitle = Inscription(interactionPlaque, "Title", "", 85, 7, 303, 58, 27, Paper, true, TextAlignmentOptions.MidlineLeft);
            }
            stationGlyph.sprite = RefugeServiceGlyph(service);
            stationTitle.text = caption;
            interactionPlaque.gameObject.SetActive(true);
            lastService = service;
            Flash(ref interactionGlint, interactionPlaque, Effect.Shine, Gold);
        }

        private Sprite RefugeServiceGlyph(RefugeService service) => service switch
        {
            RefugeService.Contracts => sealGlyph,
            RefugeService.Smith => equipmentIcons[0],
            RefugeService.Record => experienceSymbol,
            _ => guildCrest
        };

        public void RenderFieldPrompt(TMP_Text label, string caption, string state, Color accent)
        {
            if (string.IsNullOrEmpty(caption))
            {
                if (fieldPlaque != null) fieldPlaque.gameObject.SetActive(false);
                return;
            }

            if (fieldPlaque == null)
            {
                fieldPlaque = PromptPlaque(label, "FieldPrompt", 720, 70);
                fieldTitle = Inscription(fieldPlaque, "Title", "", 80, 11, 618, 48, 22, Paper, false, TextAlignmentOptions.MidlineLeft);
                Artwork(fieldPlaque, "Emblem", 20, 11, 48, 48, guildCrest, Color.white, true);
            }
            if (!fieldPlaque.gameObject.activeSelf || fieldState != state || fieldGlint == null)
            {
                SetTrim(fieldPlaque, "Trim", 720, 70, accent * new Color(1, 1, 1, .55f));
                Artwork(fieldPlaque, "Accent", 13, 17, 2, 36, null, accent);
                fieldPlaque.gameObject.SetActive(true);
                fieldState = state;
                Flash(ref fieldGlint, fieldPlaque, Effect.Shine, accent);
            }
            if (fieldTitle.text != caption) fieldTitle.text = caption;
        }

        public void RenderRefugeControls(bool visible)
        {
            controlsBand.SetActive(visible);
            if (!visible || styledRefugeControls) return;

            controlsBand.GetComponent<Image>().color = Color.clear;
            var frame = controlsBand.transform.Find("ThemeFrame");
            if (frame != null) frame.gameObject.SetActive(false);
            var label = controlsBand.transform.Find("Controls").GetComponent<TMP_Text>();
            var band = Plaque(controlsBand.transform, "Bindings", 0, 0, 744, 54);
            band.anchorMin = band.anchorMax = band.pivot = new Vector2(.5f, 0);
            band.anchoredPosition = Vector2.zero;
            label.gameObject.SetActive(false);
            var bindings = new (string Key, string Action, int KeyWidth, int Width)[]
            {
                ("WASD", "Mover", 59, 170), ("Ratón", "Cámara", 59, 190), ("F", "Interactuar", 31, 201), ("Esc", "Menú", 43, 149)
            };
            int x = 17;
            for (int i = 0; i < bindings.Length; i++)
            {
                var binding = bindings[i];
                DrawKeycap(band, "Keycap" + i, binding.Key, x, 12, binding.KeyWidth, 30, 18);
                Inscription(band, "Action" + i, binding.Action, x + binding.KeyWidth + 9, 8, binding.Width - binding.KeyWidth - 22, 38,
                    21, Paper, false, TextAlignmentOptions.MidlineLeft);
                if (i < bindings.Length - 1)
                    Artwork(band, "Divider" + i, x + binding.Width - 12, 15, 1, 24, null, Gold * new Color(1, 1, 1, .35f));
                x += binding.Width;
            }
            styledRefugeControls = true;
        }

        private void DrawKeycap(RectTransform parent, string name, string key, float x, float y, float width, float height, float size)
        {
            var cap = Artwork(parent, name, x, y, width, height, forgedSteel, new Color(.90f, .75f, .51f));
            Artwork(cap.rectTransform, "Face", 2, 2, width - 4, height - 6, null, new Color(.12f, .105f, .092f, .94f));
            Inscription(cap.rectTransform, "Key", key, 2, 1, width - 4, height - 5, size, Paper, false, TextAlignmentOptions.Center);
        }

        private RectTransform PromptPlaque(TMP_Text label, string name, float width, float height)
        {
            var plaque = Plaque(label.rectTransform, name, 0, 0, width, height);
            plaque.anchorMin = plaque.anchorMax = plaque.pivot = new Vector2(.5f, 0);
            plaque.anchoredPosition = Vector2.zero;
            var backing = plaque.Find("Surface").GetComponent<Image>();
            backing.color = new Color(.29f, .27f, .28f, .96f);
            label.text = "";
            label.raycastTarget = false;
            label.gameObject.SetActive(true);
            return plaque;
        }
    }
}
