using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private RectTransform encounterOverlay, encounterCard;
        private CanvasGroup encounterOpacity;
        private Image encounterVeil, encounterMedallion, encounterEmblem, encounterRuleLeft, encounterRuleRight;
        private RawImage encounterGradient;
        private TMP_Text encounterKicker, encounterTitle, encounterSubtitle;
        private UiSurfaceEffect encounterMotes;
        private Volume encounterVolume;
        private VolumeProfile encounterVolumeProfile;
        private ColorAdjustments encounterColor;
        private float encounterWidth;
        private int encounterBossIndex;
        private EncounterStage drawnEncounterStage;
        private ExpeditionScene observedRefuge;
        private float refugeArrivalStartedAt = -1;

        private void RenderEncounterPresentation(TrialSession session, bool ready, bool menuOpen)
        {
            var settings = session.PresentationSettings;
            var stage = session.ArenaStage;
            var refuge = session.IsRefuge ? session.SceneContext : null;
            bool showArrival = ready && !menuOpen && !session.CountingDown && !session.PracticeActive && !session.TechniquePractice.HasValue;
            float arrivalAge = RefugeArrivalAge(refuge, showArrival, Time.unscaledTime);
            if (ready && settings != null)
            {
                if (settings.Refuge is { } arrival && arrivalAge < arrival.Seconds)
                {
                    DrawEncounterCard(settings, EncounterStage.None, 0, arrivalAge, arrivalAge / arrival.Seconds);
                    return;
                }

                if (EncounterPresentationSettings.IsSequence(stage))
                {
                    DrawEncounterCard(settings, stage, session.Contract.BossNumber, session.Boss.PresentationAge, session.Boss.PresentationProgress);
                    return;
                }

                var hunter = session.Hunter;
                if (stage == EncounterStage.Combat && session.IsOnline && !hunter.IsStanding && hunter.Action == HunterAction.Dead)
                {
                    float age = hunter.VisualElapsedTickTime * hunter.Runner.DeltaTime;
                    float progress = age / Mathf.Max(.25f, settings.Fallen.Seconds);
                    if (progress < 1)
                    {
                        DrawEncounterCard(settings, stage, session.Contract.BossNumber, age, progress);
                        return;
                    }
                }
            }
            HideEncounterCard();
        }

        private float RefugeArrivalAge(ExpeditionScene refuge, bool visible, float now)
        {
            if (observedRefuge != refuge)
            {
                observedRefuge = refuge;
                refugeArrivalStartedAt = -1;
            }
            if (refuge == null || !visible) return float.PositiveInfinity;
            if (refugeArrivalStartedAt < 0) refugeArrivalStartedAt = now;
            return now - refugeArrivalStartedAt;
        }

        private void DrawEncounterCard(EncounterPresentationSettings settings, EncounterStage stage, int bossNumber, float age, float progress)
        {
            bool intro = stage == EncounterStage.Introduction;
            bool refuge = stage == EncounterStage.None;
            bool compact = stage == EncounterStage.Combat;
            var boss = refuge ? null : settings.Bosses[bossNumber - 1];
            var card = stage switch
            {
                EncounterStage.None => settings.Refuge,
                EncounterStage.Introduction => settings.Intro,
                EncounterStage.Victory => settings.Victory,
                EncounterStage.Defeat => settings.Defeat,
                _ => settings.Fallen
            };
            if (encounterOverlay == null) CreateEncounterCard();
            if (!encounterOverlay.gameObject.activeSelf)
            {
                encounterOverlay.gameObject.SetActive(true);
                encounterOverlay.SetAsLastSibling();
            }

            var accent = intro ? boss.Accent : card.Accent;
            float width = Mathf.Min(encounterOverlay.rect.width * .90f, compact ? 900 : 1380);
            if (drawnEncounterStage != stage || encounterBossIndex != bossNumber || !Mathf.Approximately(width, encounterWidth))
            {
                LayoutEncounterCard(width, intro || refuge, compact, accent);
                encounterEmblem.sprite = (intro ? boss.Emblem : card.Emblem) ?? guildCrest;
                encounterKicker.text = refuge ? "ZONA SEGURA" : intro ? card.Title : "";
                encounterTitle.text = intro ? boss.Boss : card.Title;
                encounterSubtitle.text = intro ? boss.Subtitle : stage == EncounterStage.Victory && string.IsNullOrEmpty(card.Subtitle)
                    ? boss.Boss : card.Subtitle;
                drawnEncounterStage = stage;
                encounterBossIndex = bossNumber;
                encounterWidth = width;
            }

            float opacity = Mathf.Clamp01(settings.Opacity.Evaluate(progress));
            float reveal = Mathf.InverseLerp(card.Reveal, 1, progress);
            encounterOpacity.alpha = Mathf.Clamp01(settings.Opacity.Evaluate(reveal));
            encounterCard.localScale = Vector3.one * (UiFeedback.ReducedMotion ? 1 : settings.Scale.Evaluate(reveal));
            encounterVeil.color = new Color(.035f, .027f, .033f, card.Darkness * opacity);
            encounterMotes.Sample(intro ? boss.Particles : card.Particles, new Color(accent.r, accent.g, accent.b, opacity * (compact ? .36f : .92f)), age);
            SetEncounterSaturation(card.Saturation, opacity);
        }

        private void CreateEncounterCard()
        {
            var canvas = bossCard.GetComponentInParent<Canvas>(true);
            encounterOverlay = Region(canvas.transform, "EncounterPresentation", 0, 0, 0, 0);
            Fill(encounterOverlay);
            var overlay = encounterOverlay.gameObject.AddComponent<CanvasGroup>();
            overlay.blocksRaycasts = false;
            overlay.interactable = false;
            encounterVeil = Artwork(encounterOverlay, "Veil", 0, 0, 0, 0, null, Color.clear);
            Fill(encounterVeil.rectTransform);
            encounterMotes = UiSurfaceEffect.Attach(encounterOverlay, "Motes");
            encounterCard = Region(encounterOverlay, "Inscription", 0, 0, 0, 0);
            encounterOpacity = encounterCard.gameObject.AddComponent<CanvasGroup>();
            encounterGradient = Region(encounterCard, "Gradient", 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
            encounterGradient.texture = encounterMotes.mainTexture;
            encounterGradient.raycastTarget = false;
            encounterMedallion = Artwork(encounterCard, "Medallion", 0, 0, 0, 0, nodeMedallion, Gold, true);
            encounterEmblem = Artwork(encounterCard, "Emblem", 0, 0, 0, 0, null, Paper, true);
            encounterRuleLeft = Artwork(encounterCard, "LeftRule", 0, 0, 0, 0, null, Gold);
            encounterRuleRight = Artwork(encounterCard, "RightRule", 0, 0, 0, 0, null, Gold);
            encounterKicker = Inscription(encounterCard, "Kicker", "", 0, 0, 0, 0, 30, Gold, true, TextAlignmentOptions.Center);
            encounterKicker.characterSpacing = 8;
            encounterTitle = Inscription(encounterCard, "Title", "", 0, 0, 0, 0, 82, Paper, true, TextAlignmentOptions.Center);
            encounterSubtitle = Inscription(encounterCard, "Subtitle", "", 0, 0, 0, 0, 34, Paper, false, TextAlignmentOptions.Center);
        }

        private void LayoutEncounterCard(float width, bool intro, bool compact, Color accent)
        {
            float height = compact ? 170 : 260;
            float badgeSize = compact ? 38 : 58;
            float center = width * .5f;
            encounterCard.anchorMin = encounterCard.anchorMax = new Vector2(.5f, compact ? .68f : .56f);
            encounterCard.pivot = new Vector2(.5f, .5f);
            encounterCard.anchoredPosition = Vector2.zero;
            encounterCard.sizeDelta = new Vector2(width, height);
            Position(encounterGradient.rectTransform, -.30f * width, -.51f * height, 1.60f * width, 2.02f * height);
            encounterGradient.color = new Color(.019f, .014f, .019f, compact ? .91f : .82f);
            Position(encounterMedallion.rectTransform, center - badgeSize * .5f, 0, badgeSize, badgeSize);
            float emblemSize = badgeSize * .54f;
            Position(encounterEmblem.rectTransform, center - emblemSize * .5f, (badgeSize - emblemSize) * .5f, emblemSize, emblemSize);
            Color trim = new Color(accent.r, accent.g, accent.b, .68f);
            encounterMedallion.color = trim;
            encounterEmblem.color = Color.Lerp(accent, Paper, .62f);
            float halfRule = width * .18f;
            Position(encounterRuleLeft.rectTransform, center - badgeSize * .7f - halfRule, badgeSize * .5f, halfRule, 1.5f);
            Position(encounterRuleRight.rectTransform, center + badgeSize * .7f, badgeSize * .5f, halfRule, 1.5f);
            encounterRuleLeft.color = encounterRuleRight.color = trim;
            encounterKicker.color = Color.Lerp(accent, Paper, .39f);
            Position(encounterKicker.rectTransform, 0, 62, width, 38);
            Position(encounterTitle.rectTransform, 0, intro ? 99 : badgeSize + 5, width, compact ? 66 : 100);
            StyleText(encounterTitle, true, compact ? 50 : 86, compact ? 31 : 48, Paper);
            Position(encounterSubtitle.rectTransform, 0, intro ? 199 : compact ? 108 : 164, width, compact ? 45 : 56);
            StyleText(encounterSubtitle, false, compact ? 26 : 34, 19, Paper);
        }

        private void SetEncounterSaturation(float saturation, float opacity)
        {
            if (encounterVolume == null)
            {
                if (saturation >= 0) return;
                var root = new GameObject("Encounter Desaturation", typeof(Volume));
                root.transform.SetParent(transform, false);
                encounterVolume = root.GetComponent<Volume>();
                encounterVolume.isGlobal = true;
                encounterVolume.priority = 100;
                encounterVolumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                encounterColor = encounterVolumeProfile.Add<ColorAdjustments>();
                encounterVolume.sharedProfile = encounterVolumeProfile;
            }
            encounterColor.saturation.Override(saturation);
            encounterVolume.weight = saturation < 0 ? opacity : 0;
        }

        private void HideEncounterCard()
        {
            if (encounterOverlay != null) encounterOverlay.gameObject.SetActive(false);
            if (encounterVolume != null) encounterVolume.weight = 0;
        }
    }
}
