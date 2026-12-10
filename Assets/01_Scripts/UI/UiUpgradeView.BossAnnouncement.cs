using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private enum BossAnnouncement { None, Phase, Posture, Collision, Overload, Core }

        private const float AnnouncementDuration = 2.4f;
        private const float AnnouncementMaxWidth = 464;
        private const float AnnouncementHeight = 52;
        private BossController announcementBoss;
        private int announcementAttempt, seenPhase, seenStateTick, seenOpeningTick;
        private BossAnnouncement currentAnnouncement;
        private float announcementStartedAt;
        private CanvasGroup announcementGroup;
        private Image announcementGlyph, announcementRule;
        private TMP_Text announcementTitle;
        private UiSurfaceEffect announcementGlint;

        private void RenderBossAnnouncement(BossController boss, bool visible)
        {
            if (boss == null || boss.Result != AttemptPhase.Combat)
            {
                announcementBoss = null;
                HideBossAnnouncement();
                return;
            }

            var state = boss.State;
            int phase = boss.Phase;
            if (announcementBoss != boss || announcementAttempt != boss.Attempt)
            {
                announcementBoss = boss;
                announcementAttempt = boss.Attempt;
                ResetBossAnnouncement(state == BossState.PhaseTransition ? phase - 1 : phase);
            }

            bool coreExposed = state == BossState.Recovery && (boss.IsMonolith ? boss.MonolithCoreVisuallyExposed :
                boss.IsSovereign && boss.CoreVisuallyExposed);
            AdvanceBossAnnouncement(boss.Definition, phase, boss.StartedTick, state, boss.BeastCollisionStunned,
                coreExposed, visible, Time.unscaledTime);
        }

        private void ResetBossAnnouncement(int phase)
        {
            seenPhase = phase;
            seenStateTick = seenOpeningTick = int.MinValue;
            HideBossAnnouncement();
        }

        private void AdvanceBossAnnouncement(BossCombatDefinition definition, int phase, int stateTick, BossState state,
            bool collision, bool coreExposed, bool visible, float now)
        {
            var next = BossAnnouncement.None;
            if (phase >= seenPhase && stateTick >= seenStateTick)
            {
                seenStateTick = stateTick;
                var opening = state switch
                {
                    BossState.Staggered => collision ? BossAnnouncement.Collision : BossAnnouncement.Posture,
                    BossState.Overloaded => BossAnnouncement.Overload,
                    BossState.Recovery when coreExposed => BossAnnouncement.Core,
                    _ => BossAnnouncement.None
                };
                if (opening != BossAnnouncement.None && stateTick > seenOpeningTick)
                {
                    seenOpeningTick = stateTick;
                    next = opening;
                }
                if (phase > seenPhase)
                {
                    seenPhase = phase;
                    next = BossAnnouncement.Phase;
                }
                if (currentAnnouncement != BossAnnouncement.Phase && currentAnnouncement != opening) HideBossAnnouncement();
            }

            // Consume updates while the menu hides the HUD so they cannot replay on return.
            if (!visible) { HideBossAnnouncement(); return; }
            if (next != BossAnnouncement.None) ShowBossAnnouncement(definition, phase, next, now);
            if (currentAnnouncement == BossAnnouncement.None) return;

            float age = now - announcementStartedAt;
            if (age >= AnnouncementDuration) { HideBossAnnouncement(); return; }
            announcementGroup.alpha = UiFeedback.ReducedMotion ? 1 :
                Mathf.Clamp01(Mathf.Min(age / .14f, (AnnouncementDuration - age) / .28f));
        }

        private void ShowBossAnnouncement(BossCombatDefinition definition, int phase, BossAnnouncement announcement, float now)
        {
            GetComponent<UiFeedback>()?.Play(UiSound.Notice);
            if (announcementGroup == null)
            {
                var plaque = Plaque(bossCard.transform, "BossAnnouncement", 0, 0, AnnouncementMaxWidth, AnnouncementHeight);
                plaque.anchorMin = plaque.anchorMax = plaque.pivot = new Vector2(.5f, 1);
                plaque.anchoredPosition = new Vector2(0, -111);
                plaque.Find("Surface").GetComponent<Image>().color = new Color(.31f, .29f, .3f, .98f);
                announcementGroup = plaque.gameObject.AddComponent<CanvasGroup>();
                announcementGroup.interactable = announcementGroup.blocksRaycasts = false;
                Artwork(plaque, "Medallion", 14, 7, 38, 38, nodeMedallion, Gold * .67f, true);
                announcementGlyph = Artwork(plaque, "Glyph", 21, 14, 24, 24, null, Paper, true);
                announcementRule = Artwork(plaque, "Inlay", 60, 11, 1, 30, null, Gold);
                announcementTitle = Inscription(plaque, "Title", "", 74, 3, AnnouncementMaxWidth - 94, 46, 27, Paper, true,
                    TextAlignmentOptions.MidlineLeft);
                announcementTitle.textWrappingMode = TextWrappingModes.NoWrap;
                announcementGlint = UiSurfaceEffect.Attach(plaque, "Glint");
                announcementGlint.transform.SetSiblingIndex(2);
            }

            var (caption, glyph, accent) = announcement switch
            {
                BossAnnouncement.Phase => (PhaseAnnouncement(definition, phase), phaseTwo, Gold),
                BossAnnouncement.Posture => ("Postura rota", postureSymbol, UiPalette.SteelBlue),
                BossAnnouncement.Collision => ("Aturdido por el choque", postureSymbol, UiPalette.Copper),
                BossAnnouncement.Overload => ("Sobrecarga de ceniza", furySymbol, UiPalette.Warning),
                _ => ("Núcleo expuesto", materialIcons[2], UiPalette.Verdigris)
            };
            float width = Mathf.Clamp(Mathf.Ceil(announcementTitle.GetPreferredValues(caption).x) + 94, 244, AnnouncementMaxWidth);
            announcementTitle.text = caption;
            announcementGlyph.sprite = glyph;
            announcementGlyph.color = accent;
            announcementRule.color = accent;
            var rect = (RectTransform)announcementGroup.transform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            Position((RectTransform)rect.Find("Surface"), 0, 0, width, AnnouncementHeight);
            Position(announcementTitle.rectTransform, 74, 3, width - 94, 46);
            SetTrim(rect, "Trim", width, AnnouncementHeight, accent * new Color(1, 1, 1, .58f));
            announcementGroup.gameObject.SetActive(true);
            if (UiFeedback.ReducedMotion) announcementGlint.enabled = false;
            else announcementGlint.Play(Effect.Shine, accent);
            currentAnnouncement = announcement;
            announcementStartedAt = now;
        }

        private static string PhaseAnnouncement(BossCombatDefinition definition, int phase) => phase == 3 ? "Comienza la fase III" :
            definition.Family switch
            {
                BossFamily.Quadruped => "Fase II · Furia del brezal",
                BossFamily.Guardian when definition.IsMonolith => "Fase II · Núcleo inestable",
                BossFamily.Humanoid when definition.IsAshGuardian => "Fase II · Despertar de las llamas",
                _ => "Comienza la fase II"
            };

        private void HideBossAnnouncement()
        {
            currentAnnouncement = BossAnnouncement.None;
            if (announcementGroup != null && announcementGroup.gameObject.activeSelf) announcementGroup.gameObject.SetActive(false);
        }
    }
}
