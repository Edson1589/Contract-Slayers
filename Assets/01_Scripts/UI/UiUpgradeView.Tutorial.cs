using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private static readonly (string Binding, string Action)[] MovementControls =
        {
            ("Move", "Moverse"),
            ("Look", "Girar la cámara"),
            ("Sprint", "Mantener para correr"),
            ("Dodge", "Dash / esquivar"),
            ("Interact", "Interactuar")
        };
        private static readonly (string Binding, string Action)[] CombatControls =
        {
            ("LightAttack", "Ataque ligero · encadena golpes"),
            ("HeavyAttack", "Ataque pesado"),
            ("Block", "Bloqueo / parry"),
            ("Dodge", "Esquiva / esquiva perfecta"),
            ("Heal", "Beber un frasco de curación"),
            ("LockTarget", "Fijar o soltar el objetivo")
        };

        private UiPanelMotion guideMotion;
        private UiSurfaceEffect guideGlint;
        private bool guideVisible, guideVisited;
        private RefugeTutorialStep guideStep;
        private RefugeInteraction guideStation, tutorialTarget;
        private TMP_Text tutorialSign;
        private Color signColor;
        private RectTransform tutorialMarker, tutorialBadge, tutorialDirection;
        private Image tutorialGlyph, tutorialChevron;

        private void DrawTutorialPage(bool complete)
        {
            var page = Page(complete ? ExpeditionScreen.TutorialComplete : ExpeditionScreen.TutorialWelcome);
            if (!complete)
            {
                Artwork(page, "Guild", 40, 136, 114, 114, guildCrest, Color.white, true);
                Inscription(page, "Welcome", "La guarida es el punto de reunión del gremio. Aquí preparas tu equipo y eliges qué monstruo cazar.",
                    176, 136, 476, 80, 28);
                Inscription(page, "Duration", "Controles y recorrido breve · 1–2 min", 176, 224, 476, 36, 23, Gold);
                MoveAction(0, 40, 282, 310, primary: true, icon: guildCrest);
                MoveAction(1, 368, 282, 292);
                return;
            }

            Artwork(page, "Guild", 40, 130, 82, 82, guildCrest, Color.white, true);
            Inscription(page, "Complete", "Ya conoces la guarida. El tablón muestra cada jefe, sus requisitos y las recompensas personales.",
                140, 130, 606, 80, 29);
            var solo = Plaque(page, "Solo", 40, 224, 294, 149);
            var party = Plaque(page, "Party", 348, 224, 402, 149);
            Inscription(solo, "Title", "En solitario", 16, 12, 260, 34, 25, Gold, true);
            Inscription(solo, "Hint", "Abre un contrato disponible y elige «Iniciar expedición».",
                16, 53, 260, 80, 25);
            Inscription(party, "Title", "En grupo", 16, 12, 366, 34, 25, Gold, true);
            Inscription(party, "Hint", "Cualquiera puede proponer. Cada cazador confirma «Estoy listo» y el anfitrión inicia cuando todos estén preparados.",
                16, 50, 366, 87, 24);
            MoveAction(0, 40, 396, 344, primary: true, icon: sealGlyph);
            MoveAction(1, 406, 396, 344);
        }

        private void DrawControlRows(RectTransform panel, (string Binding, string Action)[] controls, float width, float top, float rowHeight, float inset)
        {
            float keyWidth = width * .37f;
            for (int i = 0; i < controls.Length; i++)
            {
                var (binding, action) = controls[i];
                float y = top + i * rowHeight;
                DrawKeycap(panel, "Key" + i, hud.Controls.BindingLabel(binding), inset, y + 3, keyWidth, rowHeight - 7, 24);
                Inscription(panel, "Action" + i, action, inset + keyWidth + 13, y, width - keyWidth - 13, rowHeight,
                    25, Paper, alignment: TextAlignmentOptions.MidlineLeft);
            }
        }

        private string CombatHint() =>
            $"Mantén la guardia para bloquear. Pulsa o esquiva justo antes del golpe.\nCuida la resistencia. Rescata con {hud.Controls.BindingLabel("Interact")} junto al aliado caído, sin moverte.";

        private bool TutorialShowsControls => guideVisible && RefugeTutorial.IsControls(guideStep);

        internal void RenderTutorialHud(RefugeTutorialStep step, RefugeInteraction station, bool visited = false)
        {
            SetTutorialTarget(visited ? null : station);
            if (guideVisible && guideStep == step && guideStation == station && guideVisited == visited) return;
            guideVisible = true;
            guideStep = step;
            guideStation = station;
            guideVisited = visited;

            bool controls = RefugeTutorial.IsControls(step);
            bool combat = step == RefugeTutorialStep.Combat;
            const float width = 476;
            float height = controls ? (combat ? 442 : 312) : 218;
            var guide = Plaque(transform, "RefugeTutorial", 0, 0, width, height);
            guide.anchorMin = guide.anchorMax = guide.pivot = new Vector2(0, 1);
            guide.anchoredPosition = new Vector2(36, -250);
            if (guideMotion == null) guideMotion = guide.gameObject.AddComponent<UiPanelMotion>();
            var group = guide.GetComponent<CanvasGroup>();

            Artwork(guide, "Medallion", 15, 12, 47, 47, nodeMedallion, Gold, true);
            Artwork(guide, "Glyph", 25, 22, 27, 27, station != null ? RefugeServiceGlyph(station.Service) :
                combat ? equipmentIcons[0] : guildCrest, Paper, true);
            string title = controls ? (combat ? "Combate" : "Controles básicos") : station != null ? station.DisplayName : "Recorre la guarida";
            Inscription(guide, "Title", title, 74, 11, 311, 49, 30, Paper, true, TextAlignmentOptions.MidlineLeft);
            int count = (int)RefugeTutorialStep.Contracts;
            Inscription(guide, "Progress", $"{(int)step}/{count}", 394, 15, 62, 42, 25, Gold, alignment: TextAlignmentOptions.Center);
            const float segmentWidth = (width - 39 - 5 * 5) / 6;
            for (int i = 0; i < count; i++)
                Artwork(guide, "Step" + i, 18 + i * (segmentWidth + 5), 67, segmentWidth, 2, null,
                    i < (int)step ? Gold : new Color(.36f, .32f, .26f));

            var bindings = Region(guide, "Bindings", 0, 0, width, height);
            var stationText = Region(guide, "StationText", 0, 0, width, height);
            bindings.gameObject.SetActive(controls);
            stationText.gameObject.SetActive(!controls);
            if (controls)
            {
                var rows = combat ? CombatControls : MovementControls;
                const float rowHeight = 37;
                DrawControlRows(bindings, rows, 436, 79, rowHeight, 20);
                if (bindings.Find("Key5") is Transform extraKey) extraKey.gameObject.SetActive(combat);
                if (bindings.Find("Action5") is Transform extraAction) extraAction.gameObject.SetActive(combat);
                Inscription(bindings, "Timing", CombatHint(), 20, 304, 436, 91, 22, UiPalette.Muted).gameObject.SetActive(combat);
                float footer = height - 43;
                DrawKeycap(bindings, "ContinueKey", hud.Controls.BindingLabel("TutorialContinue"), 20, footer, 68, 26, 19);
                Inscription(bindings, "Continue", "Continuar", 98, footer - 1, 111, 28, 22, Gold, alignment: TextAlignmentOptions.MidlineLeft);
                DrawKeycap(bindings, "MenuKey", hud.Controls.BindingLabel("Menu"), 216, footer, 49, 26, 19);
                Inscription(bindings, "Skip", "Omitir desde pausa", 275, footer - 1, 181, 28, 22, Gold, alignment: TextAlignmentOptions.MidlineLeft);
            }
            else
            {
                string detail = step switch
                {
                    RefugeTutorialStep.Preparation => "Invierte PM de logros para desbloquear mejoras o reasigna los puntos gratis. Aquí también puedes elegir técnica y revisar tus recursos.",
                    RefugeTutorialStep.Record => "Consulta victorias, derrotas, mejores tiempos, logros, hazañas y sellos de campaña.",
                    RefugeTutorialStep.Smith => "Fabrica y equipa variantes con recetas y materiales, incluido el amuleto. Mejora armas, escudos, armaduras y frascos.",
                    _ => "Elige un jefe y revisa sus recompensas. El Guardián de Ceniza está disponible desde el inicio. Tus sellos abren los demás contratos."
                };
                Inscription(stationText, "Detail", detail, 20, 85, 436, 96, 26);
                Inscription(stationText, "Hint", visited ? "Estación visitada" : "Acércate al marcador dorado",
                    20, 177, 436, 28, 22, visited ? UiPalette.Verdigris : Gold);
            }

            guideMotion.SetVisible(true, (int)step * 2 + (visited ? 1 : 0), Effect.None, UiSound.Count, UiSound.Count);
            group.interactable = group.blocksRaycasts = false;
            Flash(ref guideGlint, guide, Effect.Shine, new Color(Gold.r, Gold.g, Gold.b, .35f));
        }

        internal void HideTutorialHud()
        {
            SetTutorialTarget(null);
            if (!guideVisible) return;
            guideVisible = false;
            guideMotion.SetVisible(false, 0, Effect.None);
        }

        private void SetTutorialTarget(RefugeInteraction station)
        {
            if (ReferenceEquals(tutorialTarget, station)) return;
            if (tutorialSign != null) tutorialSign.color = signColor;
            tutorialTarget = station;
            tutorialSign = station != null ? station.GetComponentInChildren<TMP_Text>() : null;
            if (tutorialSign != null)
            {
                signColor = tutorialSign.color;
                tutorialSign.color = new Color(1f, .82f, .44f, signColor.a);
            }
            if (tutorialMarker != null) tutorialMarker.gameObject.SetActive(false);
        }

        internal void RenderTutorialMarker(Camera camera)
        {
            if (tutorialTarget == null || camera == null)
            {
                if (tutorialMarker != null) tutorialMarker.gameObject.SetActive(false);
                return;
            }

            if (tutorialMarker == null)
            {
                tutorialMarker = Region(transform, "TutorialMarker", 0, 0, 78, 84);
                tutorialMarker.anchorMin = tutorialMarker.anchorMax = tutorialMarker.pivot = new Vector2(.5f, .5f);
                tutorialMarker.SetAsFirstSibling();
                tutorialBadge = Region(tutorialMarker, "Target", 0, 0, 78, 84);
                var motes = UiSurfaceEffect.Attach(tutorialBadge, "GoldMotes");
                motes.Play(Effect.Embers, new Color(Gold.r, Gold.g, Gold.b, .55f), continuous: true);
                Artwork(tutorialBadge, "Medallion", 9, 4, 60, 60, nodeMedallion, Gold, true);
                tutorialGlyph = Artwork(tutorialBadge, "Service", 23, 18, 32, 32, null, Paper, true);
                var pointer = Artwork(tutorialBadge, "Pointer", 0, 0, 24, 19, equipmentIcons[3], Gold, true).rectTransform;
                pointer.anchorMin = pointer.anchorMax = pointer.pivot = new Vector2(.5f, .5f);
                pointer.anchoredPosition = new Vector2(0, -28);
                pointer.localRotation = Quaternion.Euler(0, 0, -90);

                tutorialDirection = Region(tutorialMarker, "Direction", 7, 10, 64, 64);
                Artwork(tutorialDirection, "Medallion", 0, 0, 64, 64, nodeMedallion, Gold, true);
                tutorialChevron = Artwork(tutorialDirection, "Arrow", 15, 15, 34, 34, equipmentIcons[3], Paper, true);
                var arrow = tutorialChevron.rectTransform;
                arrow.anchorMin = arrow.anchorMax = arrow.pivot = new Vector2(.5f, .5f);
                arrow.anchoredPosition = Vector2.zero;
            }

            Vector3 position = tutorialSign != null ? tutorialSign.transform.position + Vector3.up * .62f :
                tutorialTarget.transform.position + Vector3.up * 1.8f;
            Vector3 viewport = camera.WorldToViewportPoint(position);
            float side = Vector3.Dot(position - camera.transform.position, camera.transform.right);
            var point = TutorialMarkerPosition(viewport, camera.nearClipPlane, side, ((RectTransform)transform).rect.size,
                out bool atEdge, out float degrees);
            tutorialMarker.anchoredPosition = point + Vector2.up *
                (!atEdge && !UiFeedback.ReducedMotion ? 4 * Mathf.Sin(Time.unscaledTime * 3) : 0);
            tutorialMarker.gameObject.SetActive(true);
            tutorialDirection.gameObject.SetActive(atEdge);
            tutorialBadge.gameObject.SetActive(!atEdge);
            if (atEdge) tutorialChevron.rectTransform.localRotation = Quaternion.Euler(0, 0, degrees);
            else tutorialGlyph.sprite = RefugeServiceGlyph(tutorialTarget.Service);
        }

        internal static Vector2 TutorialMarkerPosition(Vector3 viewport, float nearClip, float side, Vector2 size,
            out bool atEdge, out float degrees)
        {
            var bounds = Vector2.Max(size * .5f - new Vector2(64, 96), Vector2.one);
            var offset = new Vector2((viewport.x - .5f) * size.x, (viewport.y - .5f) * size.y);
            if (viewport.z <= nearClip) offset = new Vector2(side < 0 ? -bounds.x : bounds.x, 0);
            float ratio = Mathf.Max(Mathf.Abs(offset.x) / bounds.x, Mathf.Abs(offset.y) / bounds.y);
            atEdge = viewport.z <= nearClip || ratio > 1;
            degrees = atEdge ? Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg : 0;
            return offset / Mathf.Max(1, ratio);
        }
    }
}
