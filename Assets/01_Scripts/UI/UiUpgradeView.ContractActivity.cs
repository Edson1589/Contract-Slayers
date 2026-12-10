using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private PrivateRoomState observedProposalRoom;
        private int observedProposal;
        private bool proposalDismissed;
        private bool wasCountingDown;
        private UiPanelMotion proposalMotion, countdownMotion;
        private RectTransform countdownCard;
        private UiSurfaceEffect countdownMotes;
        private TMP_Text countdownNumber;
        private Image countdownProgress;
        private Button countdownCancel;
        private int countdownBoss;
        private float countdownWidth;

        internal bool ProposalNoticeVisible { get; private set; }

        internal void RenderContractActivity(TrialSession session)
        {
            var room = session.HasRoom ? session.Room : null;
            if (room != observedProposalRoom)
            {
                observedProposalRoom = room;
                observedProposal = 0;
                proposalDismissed = true;
            }

            bool counting = session.CountingDown;
            bool inRefuge = session.IsRefuge && !session.Busy;
            bool newProposal = inRefuge && session.ContractProposed && room.ProposalNumber != observedProposal;
            if (newProposal)
            {
                observedProposal = room.ProposalNumber;
                proposalDismissed = room.ProposedBy == room.Runner.LocalPlayer;
                GetComponent<UiFeedback>()?.Play(proposalDismissed ? UiSound.ContractSeal : UiSound.ContractReceived);
            }
            if (counting || hud.ViewingProposal) proposalDismissed = true;
            bool wasVisible = ProposalNoticeVisible;
            ProposalNoticeVisible = inRefuge && session.ContractProposed && !proposalDismissed;
            if (ProposalNoticeVisible)
            {
                if (!wasVisible || newProposal) DrawProposalNotice(session, room.ProposerName.ToString());
                ((RectTransform)proposalMotion.transform).anchoredPosition = new Vector2(-34, hud.Screen == ExpeditionScreen.None ? -29 : -113);
            }
            else if (!ProposalNoticeVisible && wasVisible) proposalMotion?.SetVisible(false, 0, Effect.None);

            if (counting)
            {
                var contract = session.Contract;
                DrawDepartureCountdown(contract, ContractTheme(session, contract.BossNumber), session.CountdownRemaining, session.LocalHunterReady);
            }
            else
            {
                countdownMotion?.SetVisible(false, 0, Effect.None);
                if (wasCountingDown && inRefuge)
                {
                    GetComponent<UiFeedback>()?.Notify(UiSound.Cancel, "Salida cancelada. Revisa la preparación del equipo.");
                    hud.RefreshMenu();
                }
            }
            wasCountingDown = counting;
        }

        private void DrawProposalNotice(TrialSession session, string proposer)
        {
            var contract = session.Contract;
            var theme = ContractTheme(session, contract.BossNumber);
            var accent = theme?.Accent ?? Gold;
            var card = Plaque(menu.parent, "ContractNotice", 0, 0, 481, 175);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.one;
            card.anchoredPosition = new Vector2(-34, -29);
            SetTrim(card, "Trim", 481, 175, accent);
            Artwork(card, "Portrait", 14, 15, 111, 145, ContractPortrait(contract.BossNumber), Color.white, true);
            Inscription(card, "Boss", contract.Boss.DisplayName, 138, 14, 328, 44, 26, Paper, true);
            Inscription(card, "Proposer", "Propuesto por " + proposer, 138, 62, 328, 37, 22, UiPalette.Muted);
            Choice(card, "Open", "Ver contrato", 137, 110, 205, 47, hud.OpenProposedContract, true);
            Inscription(card, "Shortcut", "F6", 294, 120, 41, 26, 18, UiPalette.Muted, alignment: TextAlignmentOptions.Center);
            Choice(card, "Close", "Cerrar", 352, 110, 111, 47, DismissProposal);
            if (proposalMotion == null) proposalMotion = card.gameObject.AddComponent<UiPanelMotion>();
            proposalMotion.SetVisible(true, observedProposal, Effect.None, UiSound.Count);
            card.SetAsLastSibling();
        }

        private void DismissProposal()
        {
            proposalDismissed = true;
            ProposalNoticeVisible = false;
            proposalMotion?.SetVisible(false, 0, Effect.None);
            hud.RefreshMenu();
        }

        private void DrawDepartureCountdown(ContractDefinition contract, EncounterPresentationSettings.Introduction theme, float seconds, bool canCancel)
        {
            var accent = theme?.Accent ?? Gold;
            if (countdownMotion == null)
            {
                var overlay = Region(menu.parent, "DepartureCountdown", 0, 0, 0, 0);
                Fill(overlay);
                var veil = Artwork(overlay, "Veil", 0, 0, 0, 0, null, new Color(.025f, .018f, .025f, .86f));
                Fill(veil.rectTransform);
                veil.raycastTarget = true;
                countdownMotes = UiSurfaceEffect.Attach(overlay, "Motes");
                countdownMotion = overlay.gameObject.AddComponent<UiPanelMotion>();
            }

            var root = (RectTransform)countdownMotion.transform;
            float width = Mathf.Min(804, root.rect.width * .91f);
            if (countdownCard == null || countdownBoss != contract.BossNumber || !Mathf.Approximately(width, countdownWidth))
            {
                countdownBoss = contract.BossNumber;
                countdownWidth = width;
                countdownCard = Plaque(root, "Contract", 0, 0, width, 468);
                countdownCard.anchorMin = countdownCard.anchorMax = countdownCard.pivot = Vector2.one * .5f;
                countdownCard.anchoredPosition = Vector2.zero;
                SetTrim(countdownCard, "Trim", width, 468, accent);
                Artwork(countdownCard, "Mark", (width - 62) / 2, 23, 62, 62, theme?.Emblem ?? sealGlyph, accent, true);
                Inscription(countdownCard, "Heading", "Contrato aceptado", 22, 93, width - 44, 48, 31, accent, true, TextAlignmentOptions.Center);
                Inscription(countdownCard, "Boss", contract.Boss.DisplayName, 22, 146, width - 44, 63, 44, Paper, true, TextAlignmentOptions.Center);
                countdownNumber = Inscription(countdownCard, "Seconds", "", 24, 222, width - 48, 116, 90, Paper, true, TextAlignmentOptions.Center);
                Artwork(countdownCard, "Track", 49, 355, width - 98, 3, null, new Color(accent.r, accent.g, accent.b, .21f));
                countdownProgress = Artwork(countdownCard, "Progress", 49, 355, width - 98, 3, null, accent);
                countdownCancel = Choice(countdownCard, "Cancel", "Cancelar preparación", (width - 320) / 2, 385, 320, 54, hud.CancelCountdownPreparation);
                countdownCancel.navigation = new Navigation { mode = Navigation.Mode.None };
            }

            float fraction = Mathf.Clamp01(seconds / PrivateRoomRules.DepartureSeconds);
            countdownNumber.SetText("{0:0}", Mathf.Clamp(Mathf.CeilToInt(seconds), 1, (int)PrivateRoomRules.DepartureSeconds));
            countdownProgress.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, (width - 98) * fraction);
            var particles = new Color(accent.r, accent.g, accent.b, .87f);
            countdownMotes.Sample(theme?.Particles ?? Effect.Embers, particles, PrivateRoomRules.DepartureSeconds - seconds);
            countdownCancel.interactable = canCancel;
            countdownMotion.SetVisible(true, countdownBoss, Effect.None, UiSound.Count, UiSound.Count);
            root.SetAsLastSibling();
            var events = EventSystem.current;
            if (events != null && countdownCancel.interactable && events.currentSelectedGameObject != countdownCancel.gameObject)
                events.SetSelectedGameObject(countdownCancel.gameObject);
        }
    }
}
