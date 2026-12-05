using System;
using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        [SerializeField] private Sprite[] contractPortraits;
        private int lastAvailableContracts = -1;

        private void DrawContracts(TrialSession session, int selected)
        {
            var page = Page(ExpeditionScreen.Contracts);
            var profile = session.Progression.Profile;
            var postersRoot = Region(page, "Posters", 48, 154, 1712, 657);
            const float posterWidth = 325;
            int availableMask = 0;
            for (int boss = 1; boss <= CampaignRules.BossIds.Length; boss++)
            {
                int index = Array.FindIndex(session.Contracts, contract => contract != null && contract.BossNumber == boss && contract.DifficultyIndex == 0);
                var contract = index < 0 ? null : session.Contracts[index];
                bool open = contract != null && contract.IsAvailable && CampaignRules.Eligible(profile, contract.Id);
                int bit = 1 << (boss - 1);
                bool completed = profile.Seals.Contains(CampaignRules.BossIds[boss - 1]);
                bool current = index >= 0 && index == selected;
                if (open) availableMask |= bit;
                var card = Choice(postersRoot, "Poster" + (boss - 1), CampaignRules.BossNames[boss - 1], (boss - 1) * 346, 0,
                    posterWidth, 640, () => hud.BrowseContract(index), framed: false);
                card.interactable = index >= 0;
                var surface = (Image)card.targetGraphic;
                surface.sprite = parchment;
                var posterTints = ColorBlock.defaultColorBlock;
                posterTints.normalColor = open ? new Color(.99f, .92f, .79f) : new Color(.71f, .68f, .62f);
                posterTints.highlightedColor = posterTints.selectedColor = new Color(1f, .98f, .92f);
                posterTints.pressedColor = new Color(.80f, .68f, .56f);
                posterTints.disabledColor = posterTints.normalColor;
                posterTints.fadeDuration = .13f;
                card.colors = posterTints;
                var root = (RectTransform)card.transform;
                var trim = Artwork(root, "Border", 5, 5, posterWidth - 10, 630, posterBorder, current ? UiPalette.Blood : new Color(.38f, .23f, .12f, .82f));
                if (posterBorder != null) trim.type = Image.Type.Sliced;
                Artwork(root, "PortraitShade", 25, 26, 275, 328, forgedSteel, new Color(.33f, .29f, .25f));
                var portrait = contractPortraits != null && boss <= contractPortraits.Length ? contractPortraits[boss - 1] : null;
                Artwork(root, "Portrait", 25, 26, 275, 328, portrait != null ? portrait : portraits[boss],
                    open ? Color.white : new Color(.56f, .55f, .51f), true);
                Inscription(root, "Label", CampaignRules.BossNames[boss - 1], 17, 379, 291, 104, 29, UiPalette.ParchmentInk, true, TextAlignmentOptions.Center);
                Inscription(root, "Arena", contract?.ArenaDisplayName ?? "", 17, 485, 291, 56, 24, UiPalette.ParchmentInk,
                    alignment: TextAlignmentOptions.Center);
                string badge = completed ? "Completado" : open ? "Disponible" : "Bloqueado";
                Artwork(root, "Seal", 127, 531, 71, 66, completed ? guildCrest : open ? sealGlyph : journalPending,
                    completed ? Color.white : new Color(.55f, .18f, .18f), true);
                Inscription(root, "State", current ? badge + " · Seleccionado" : badge, 10, 594, 305, 29, 22, UiPalette.ParchmentInk,
                    alignment: TextAlignmentOptions.Center);
                if (root.TryGetComponent<UiControlFeedback>(out var feedback)) feedback.Cue = UiSound.Contract;
                if (lastAvailableContracts >= 0 && open && (lastAvailableContracts & bit) == 0)
                    UiSurfaceEffect.Attach(root, "NewContract").Play(Effect.Parchment, Gold);
            }
            lastAvailableContracts = availableMask;
            var proposalLine = Plaque(page, "ActiveContract", 48, 828, 1712, 115);
            Inscription(proposalLine, "Heading", session.ContractProposed ? "Propuesta · " + session.Contract.DisplayName : "Sin propuesta del gremio", 26, 21, 1280, 48, 31, Gold, true);
            Inscription(proposalLine, "Status", session.ContractProposed ?
                session.PartyReady ? "Todos listos para partir" : "Falta confirmar la preparación" : "Selecciona un cartel para consultar el objetivo y el pago.",
                26, 68, 1280, 32, 24, UiPalette.Muted);
            if (session.ContractProposed)
            {
                Choice(proposalLine, "Proposed", "Ver propuesta", 1369, 29, 315, 58, () =>
                {
                    int index = Array.IndexOf(session.Contracts, session.Contract);
                    if (index >= 0) hud.BrowseContract(index);
                }, true).gameObject.SetActive(true);
            }
            else proposalLine.Find("Proposed")?.gameObject.SetActive(false);
        }

        private void DrawContractDetails(TrialSession session, int index)
        {
            var page = Page(ExpeditionScreen.ContractDetails);
            var contract = session.Contracts.Length > 0 ? session.Contracts[Mathf.Clamp(index, 0, session.Contracts.Length - 1)] : session.Contract;
            if (contract == null || contract.Boss == null) return;
            int boss = contract.BossNumber;
            var stage = Plaque(page, "BossStage", 48, 129, 835, 742);
            PreviewModel(stage, "Boss", 27, 22, 781, 647, PortraitModel(boss), portraits[boss]);
            Inscription(stage, "Rotation", "Arrastra para girar", 20, 678, 795, 36, 25, UiPalette.Muted, alignment: TextAlignmentOptions.Center);
            var scroll = Plaque(page, "Contract", 907, 129, 853, 742, true);
            Color ink = UiPalette.ParchmentInk;
            Inscription(scroll, "Arena", contract.ArenaDisplayName, 36, 31, 776, 85, 41, ink, true);
            Inscription(scroll, "Boss", BossDescription(boss), 39, 121, 766, 122, 30, ink);
            Artwork(scroll, "Divider", 39, 251, 766, 1, null, new Color(.39f, .23f, .14f, .72f));
            Inscription(scroll, "Access", "ACCESO", 39, 278, 766, 36, 26, ink, true);
            bool allowed = contract.IsAvailable && CampaignRules.Eligible(session.Progression.Profile, contract.Id);
            Inscription(scroll, "Requirements", CampaignRules.Requirements(boss, 0) + "\n" + (allowed ? "Requisitos personales cumplidos" : "Bloqueado para tu perfil"),
                39, 328, 766, 101, 29, ink);
            Inscription(scroll, "PaymentTitle", "PAGO INDIVIDUAL", 39, 441, 766, 39, 26, ink, true);
            Artwork(scroll, "Material", 39, 496, 66, 64, materialIcons[boss - 1], Color.white, true);
            Inscription(scroll, "Payment", contract.ExpectedReward, 126, 493, 680, 95, 28, ink);
            string selection = session.ContractProposed ? "Propuesta actual · " + session.Contract.DisplayName : "Propuesta pendiente";
            Inscription(scroll, "Proposal", selection + (session.PartyReady ? "\nTodos listos para partir" : ""), 39, 608, 766, 102, 27, ink);
            MoveAction(2, 48, 908, 532, primary: !session.ContractProposed, icon: sealGlyph);
            MoveAction(3, 611, 908, 532, primary: session.ContractProposed && !session.PartyReady);
            MoveAction(4, 1174, 908, 586, primary: session.PartyReady, icon: equipmentIcons[0]);
        }
    }
}
