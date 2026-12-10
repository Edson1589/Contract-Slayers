using System;
using System.Linq;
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
        private string lastRosterContract;
        private int lastReadyCount;
        private UiSurfaceEffect rosterPulse;
        private Color lastStageAccent;

        private Sprite ContractPortrait(int boss) =>
            contractPortraits != null && boss <= contractPortraits.Length && contractPortraits[boss - 1] != null
                ? contractPortraits[boss - 1] : portraits[boss];

        private static EncounterPresentationSettings.Introduction ContractTheme(TrialSession session, int boss) =>
            session.PresentationSettings?.Bosses is { } themes && boss > 0 && boss <= themes.Length ? themes[boss - 1] : null;

        private static string ReadySummary(PrivateRoomState room) => $"{room.ReadyCount}/{room.Members.Count} cazadores listos";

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
                Artwork(root, "Portrait", 25, 26, 275, 328, ContractPortrait(boss),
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
            Inscription(proposalLine, "Heading", session.ContractProposed ? session.Contract.Boss.DisplayName :
                session.IsOnline ? "Sin propuesta activa" : "Selecciona un contrato", 26, 21, 1280, 48, 31, Gold, true);
            Inscription(proposalLine, "Status", session.ContractProposed ?
                $"Propuesto por {session.Room.ProposerName} · {ReadySummary(session.Room)}" :
                session.IsOnline ? "Abre un cartel para consultar los requisitos o proponerlo al equipo." :
                "Abre un cartel para consultar los requisitos y partir.",
                26, 68, 1280, 32, 24, UiPalette.Muted);
            if (session.ContractProposed)
            {
                Choice(proposalLine, "Proposed", "Ver contrato", 1369, 29, 315, 58, hud.OpenProposedContract, true).gameObject.SetActive(true);
            }
            else proposalLine.Find("Proposed")?.gameObject.SetActive(false);
        }

        private void DrawContractDetails(TrialSession session, int index)
        {
            var page = Page(ExpeditionScreen.ContractDetails);
            var contract = session.Contracts.Length > 0 ? session.Contracts[Mathf.Clamp(index, 0, session.Contracts.Length - 1)] : session.Contract;
            if (contract == null || contract.Boss == null) return;
            int boss = contract.BossNumber;
            var theme = ContractTheme(session, boss);
            var accent = theme?.Accent ?? Gold;
            DrawContractStage(page, contract, theme, accent);

            var dossier = Plaque(page, "Dossier", 874, 128, 886, 245);
            Inscription(dossier, "Description", BossDescription(boss), 27, 21, 832, 76, 29);
            Artwork(dossier, "Rule", 27, 101, 832, 1, null, new Color(accent.r, accent.g, accent.b, .48f));
            Inscription(dossier, "Access", "Requisitos de acceso", 27, 115, 832, 34, 26, Gold, true);
            Inscription(dossier, "Requirements", CampaignRules.Requirements(boss, contract.DifficultyIndex), 27, 153, 832, 34, 25);
            var profile = session.Progression.Profile;
            bool eligible = session.CanAccessContract(contract);
            string personal = eligible ? "Cumples los requisitos" : session.Progression.CanSave ?
                "Te falta · " + CampaignRules.MissingRequirements(boss, contract.DifficultyIndex, CampaignRules.SealMask(profile)) :
                "Tu perfil no está disponible para guardar";
            Inscription(dossier, "PersonalAccess", personal, 27, 189, 832, 46, 23, eligible ? UiPalette.Verdigris : UiPalette.Warning);

            var payout = Plaque(page, "Rewards", 874, 389, 886, 147);
            Inscription(payout, "Heading", "Recompensa individual", 27, 13, 830, 34, 26, Gold, true);
            int material = contract.ExpectedIron + contract.ExpectedFangs + contract.ExpectedCores + contract.ExpectedCryptSteel + contract.ExpectedRuinShards;
            ContractReward(payout, 0, equipmentIcons[4], contract.ExpectedCoins, "Monedas");
            ContractReward(payout, 1, guildFragmentGlyph, contract.ExpectedGuildFragments, "Fragmentos del gremio");
            ContractReward(payout, 2, materialIcons[boss - 1], material, HuntResultRules.Materials[boss - 1]);

            bool active = session.ContractProposed && session.Contract == contract;
            bool localReady = active && session.LocalHunterReady;
            if (session.IsOnline)
            {
                page.Find("SealReward")?.gameObject.SetActive(false);
                DrawContractRoster(page, session, contract, active);
            }
            else
            {
                page.Find("ReadyCheck")?.gameObject.SetActive(false);
                var seals = Plaque(page, "SealReward", 874, 552, 886, 158);
                seals.gameObject.SetActive(true);
                bool earned = profile.Seals.Contains(CampaignRules.BossIds[boss - 1]);
                Artwork(seals, "Seal", 29, 32, 92, 92, sealGlyph, earned ? UiPalette.Verdigris : accent, true);
                Inscription(seals, "Heading", earned ? "Sello obtenido" : "Primera victoria válida", 144, 28, 700, 42, 28, Gold, true);
                Inscription(seals, "SealName", CampaignRules.SealNames[boss - 1], 144, 73, 700, 47, 32);
            }

            bool canStart = localReady && session.IsHost && session.PartyReady && !session.CountingDown;
            string actionStatus = !session.IsOnline ? "" : localReady
                ? session.PartyReady ? session.IsHost ? "" : "Esperando al anfitrión" : "Esperando al equipo"
                : session.LocalProfileBlocker ?? "";
            Inscription(page, "DepartureStatus", actionStatus, localReady ? 1180 : 874, 941, localReady ? 572 : 500, 48, 27, UiPalette.Muted,
                alignment: localReady ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft);
            MoveAction(0, localReady ? 874 : 1393, 933, localReady ? 310 : 367, primary: !localReady,
                icon: localReady ? journalPending : session.IsOnline ? sealGlyph : equipmentIcons[0]);
            MoveAction(1, 1393, 933, 367, primary: canStart, icon: equipmentIcons[0]);
        }

        private void DrawContractStage(RectTransform page, ContractDefinition contract, EncounterPresentationSettings.Introduction theme, Color accent)
        {
            int boss = contract.BossNumber;
            var stage = Plaque(page, "BossStage", 48, 128, 802, 859);
            var aura = DrawBossBackdrop(stage, boss, 675, accent);
            if (!aura.enabled || !lastStageAccent.Equals(accent))
                aura.Play(theme?.Particles ?? Effect.Embers, new Color(accent.r, accent.g, accent.b, .44f), continuous: true);
            lastStageAccent = accent;
            PreviewModel(stage, "Boss", 21, 20, 760, 663, PortraitModel(boss), portraits[boss], rotation: false, lightAccent: accent);
            Artwork(stage, "Rim", 28, 705, 746, 1, null, new Color(accent.r, accent.g, accent.b, .65f));
            Inscription(stage, "Arena", contract.ArenaDisplayName, 30, 727, 742, 61, 36, Paper, true, TextAlignmentOptions.Center);
            Inscription(stage, "Rotation", "Arrastra para girar", 30, 796, 742, 35, 23, UiPalette.Muted, alignment: TextAlignmentOptions.Center);
        }

        private UiSurfaceEffect DrawBossBackdrop(RectTransform stage, int boss, float height, Color accent)
        {
            float width = stage.rect.width - 30;
            var window = Region(stage, "Backdrop", 15, 15, width, height);
            if (!window.TryGetComponent<RectMask2D>(out _)) window.gameObject.AddComponent<RectMask2D>();
            Artwork(window, "Stone", 0, 0, width, height, forgedSteel, Color.Lerp(new Color(.15f, .13f, .15f), accent, .22f));
            var portrait = boss > 0 ? ContractPortrait(boss) : null;
            if (portrait != null)
            {
                float cover = Mathf.Max(width / portrait.rect.width, height / portrait.rect.height);
                var size = portrait.rect.size * cover;
                Artwork(window, "Illustration", (width - size.x) / 2, (height - size.y) / 2, size.x, size.y, portrait,
                    new Color(accent.r * .41f, accent.g * .41f, accent.b * .41f, .38f)).gameObject.SetActive(true);
            }
            else window.Find("Illustration")?.gameObject.SetActive(false);
            var aura = UiSurfaceEffect.Attach(window, "Atmosphere");
            var glowRect = Region(window, "Glow", -36, -18, width + 72, height + 37);
            if (!glowRect.TryGetComponent<RawImage>(out var glow))
            {
                glow = glowRect.gameObject.AddComponent<RawImage>();
                glow.texture = aura.mainTexture;
                glow.raycastTarget = false;
            }
            glow.color = new Color(accent.r, accent.g, accent.b, .24f);
            aura.transform.SetAsLastSibling();
            return aura;
        }

        private void ContractReward(RectTransform parent, int slot, Sprite icon, int quantity, string label)
        {
            var tile = Plaque(parent, "Reward" + slot, 22 + slot * 283, 52, 273, 77);
            Artwork(tile, "Icon", 12, 12, 51, 51, icon, Gold, true);
            Inscription(tile, "Amount", "+" + quantity, 75, 7, 182, 33, 28, Gold, true);
            Inscription(tile, "Label", label, 75, 42, 186, 30, 23);
        }

        private void DrawContractRoster(RectTransform page, TrialSession session, ContractDefinition contract, bool active)
        {
            var roster = Plaque(page, "ReadyCheck", 874, 552, 886, 361);
            roster.gameObject.SetActive(true);
            var room = session.Room;
            Inscription(roster, "Heading", "Equipo de caza", 24, 16, 456, 39, 28, Gold, true);
            Inscription(roster, "Count", active ? ReadySummary(room) : "", 475, 16, 385, 39, 25, active && session.PartyReady ? UiPalette.Verdigris : Paper,
                alignment: TextAlignmentOptions.TopRight);
            string proposal = active ? "Propuesto por " + room.ProposerName :
                session.ContractProposed ? "Propuesta activa · " + session.Contract.Boss.DisplayName : "Sin propuesta activa";
            Inscription(roster, "Proposer", proposal, 24, 56, 837, 32, 23, UiPalette.Muted);
            var members = session.HasRoom ? room.Members.OrderBy(p => p.Key != room.HostPlayer).ThenBy(p => p.Key.PlayerId).ToArray() : null;
            for (int i = 0; i < PrivateRoomRules.Capacity; i++)
            {
                var row = Region(roster, "Hunter" + i, 23, 90 + i * 65, 840, 62);
                bool occupied = members != null && i < members.Length;
                row.gameObject.SetActive(occupied);
                if (!occupied) continue;
                var player = members[i].Key;
                var member = members[i].Value;
                string blocker = PrivateRoomRules.AccessBlocker(member, contract, room.SceneGeneration);
                bool syncing = !member.ProfileReceived || member.SceneGeneration != room.SceneGeneration;
                bool ready = active && member.Ready && blocker == null;
                bool host = player == room.HostPlayer;
                string role = host ? "Anfitrión" : "Cazador";
                if (player == room.Runner.LocalPlayer) role += " · Tú";
                if (active && player == room.ProposedBy) role += " · Propuso";
                DrawContractMember(row, room.MemberName(player), role, host, ready, syncing, blocker);
            }
            int currentCount = active ? room.ReadyCount : 0;
            if (active && lastRosterContract == contract.Id && currentCount != lastReadyCount)
                Flash(ref rosterPulse, roster, Effect.Shine, currentCount > lastReadyCount ? UiPalette.Verdigris : Gold);
            lastReadyCount = currentCount;
            lastRosterContract = active ? contract.Id : null;
        }

        private void DrawContractMember(RectTransform row, string name, string role, bool host, bool ready, bool syncing, string blocker)
        {
            bool blocked = blocker != null && !syncing;
            Color status = ready ? UiPalette.Verdigris : blocked ? UiPalette.Warning : Gold;
            Artwork(row, "Surface", 0, 0, 840, 62, null, new Color(.055f, .044f, .052f, .78f)).transform.SetAsFirstSibling();
            Artwork(row, "StateInlay", 0, 0, 3, 62, null, status);
            Artwork(row, "Marker", 15, 17, 28, 28, ready ? sealGlyph : blocked ? furySymbol : journalPending, status, true);
            Inscription(row, "Name", name, 51, 7, 279, 27, 23);
            Inscription(row, "Role", role, 51, 35, 278, 21, 18, host ? Gold : UiPalette.Muted);
            Inscription(row, "State", syncing ? "Sincronizando" : ready ? "Listo" : blocked ? "Requisitos pendientes" : "Pendiente",
                342, blocked ? 4 : 17, 483, 24, 22, status);
            Inscription(row, "Missing", blocked ? blocker : "", 342, 25, 483, 37, 19, Paper);
        }
    }
}
