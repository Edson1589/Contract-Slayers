using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private RewardReceipt revealedReceipt;
        private AttemptPhase lastOutcome;

        private void DrawPreparation(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Preparation);
            var profile = session.Progression.Profile;
            var equipment = Plaque(page, "Equipment", 48, 134, 418, 761);
            Inscription(equipment, "Heading", "EQUIPO", 22, 19, 371, 47, 32, Gold, true);
            HunterSlots(equipment, profile, 20, 83, 376, 1);
            MoveAction(0, 68, 731, 376, primary: true, icon: equipmentIcons[0]);
            MoveAction(2, 68, 801, 376, icon: techniqueGlyphs[(int)CampaignRules.Ability(profile.EquippedAbility)]);
            var figure = Plaque(page, "Hunter", 488, 134, 706, 761);
            PreviewModel(figure, "Model", 24, 28, 658, 653, PortraitModel(0), portraits[0], PrivateRoomRules.Loadout(profile),
                rotation: false);
            Inscription(figure, "Gear", $"Frascos · {UpgradeTreeRules.FlaskFraction(profile.FlaskRank) * 100:0}% de vida por carga", 26, 690, 654, 53,
                27, Gold, alignment: TextAlignmentOptions.Center);
            var briefing = Plaque(page, "Briefing", 1216, 134, 544, 761);
            Inscription(briefing, "Attributes", "ATRIBUTOS", 23, 20, 496, 47, 32, Gold, true);
            Inscription(briefing, "Stats", HunterAttributes(session), 23, 72, 496, 122, 28);
            Inscription(briefing, "Pm", $"{profile.AvailablePoints} PM disponibles", 23, 188, 496, 46, 29, Gold);
            MoveAction(1, 1240, 377, 496, icon: experienceSymbol);
            Artwork(briefing, "Separator", 23, 319, 496, 1, null, new Color(.64f, .49f, .31f, .64f));
            Inscription(briefing, "ContractHeading", "CONTRATO", 23, 345, 496, 40, 30, Gold, true);
            Inscription(briefing, "SelectedContract", session.ContractProposed ? session.Contract.DisplayName : "Pendiente de propuesta",
                23, 394, 496, 72, 31);
            if (session.IsOnline)
            {
                Inscription(briefing, "Party", session.PartyReady ? "Todos listos" : "Preparación pendiente", 23, 471, 496, 47, 27,
                    session.PartyReady ? UiPalette.Verdigris : Gold);
                ScrollCopy(briefing, "Roster", session.RoomDescription(false), 23, 522, 496, 202, 23);
            }
            else
            {
                Inscription(briefing, "Party", session.PartyReady ? "Listo para partir" : "Confirma la preparación en el tablón", 23, 474, 496, 111, 28,
                    session.PartyReady ? UiPalette.Verdigris : UiPalette.Muted);
                briefing.Find("Roster")?.gameObject.SetActive(false);
            }
            MoveAction(3, 1216, 921, 544, primary: true);
            MoveAction(4, 48, 921, 418, icon: equipmentIcons[4]);
        }

        private void HunterSlots(Transform parent, PlayerProfile profile, float x, float y, float width, int columns)
        {
            string[] slots = { "Espada", "Escudo", "Amuleto", "Técnica activa" };
            var ability = CampaignRules.Ability(profile.EquippedAbility);
            string[] values =
            {
                (profile.AshSwordEquipped ? EquipmentRules.PieceNames[0] : EquipmentRules.GuildNames[0]) + $" · R{profile.SwordRank}",
                (profile.MonolithShieldEquipped ? EquipmentRules.PieceNames[2] : EquipmentRules.GuildNames[2]) + $" · R{profile.ShieldRank}",
                profile.HeathAmuletEquipped ? EquipmentRules.PieceNames[1] : EquipmentRules.GuildNames[1],
                CampaignRules.AbilityName(ability)
            };
            Sprite[] icons = { equipmentIcons[0], equipmentIcons[1], profile.HeathAmuletEquipped ? brezalAmulet : guildCrest, techniqueGlyphs[(int)ability] };
            float cell = (width - (columns - 1) * 13) / columns;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = Plaque(parent, "Slot" + i, x + i % columns * (cell + 13), y + i / columns * 117, cell, 105);
                Artwork(slot, "Icon", 11, 24, 52, 55, icons[i], Paper, true);
                Inscription(slot, "Kind", slots[i], 73, 11, cell - 82, 27, 20, Gold);
                Inscription(slot, "Gear", values[i], 73, 40, cell - 82, 55, 24);
            }
        }

        private static string HunterAttributes(TrialSession session)
        {
            var hunter = session.Hunter;
            string armor = $"Coraza R{session.Progression.Profile.ArmorRank} · Botas R{session.Progression.Profile.BootsRank} · Guanteletes R{session.Progression.Profile.GauntletsRank}";
            return hunter != null && hunter.Object != null && hunter.Object.IsValid ?
                $"Vida {hunter.MaxHealth:0} · Resistencia {hunter.MaxStamina:0} · Velocidad ×{hunter.MoveSpeedMultiplier:0.00}\n" + armor : armor;
        }

        private void DrawResult(TrialSession session, bool entering)
        {
            var page = Page(ExpeditionScreen.Result);
            bool victory = session.DisplayedResult == AttemptPhase.Victory;
            Color accent = victory ? Gold : UiPalette.Warning;
            int boss = Mathf.Clamp(session.Contract.BossNumber, 1, portraits.Length - 1);
            var effigy = Plaque(page, "Effigy", 48, 131, 680, 741);
            Artwork(effigy, "Boss", 20, 25, 640, 567, portraits[boss], victory ? Color.white : new Color(.62f, .61f, .63f), true);
            Artwork(effigy, "Seal", 45, 612, 68, 70, victory ? guildCrest : furySymbol, victory ? Color.white : UiPalette.Blood, true);
            Inscription(effigy, "BossName", session.Contract.Boss.DisplayName, 137, 612, 496, 86, 37, accent, true);
            var report = Plaque(page, "Receipt", 752, 131, 1008, 741);
            var confirmed = session.ConfirmedResult;
            var receipt = session.AppliedReward;
            bool paid = victory && receipt != null && receipt.Eligible;
            string time = confirmed == null ? "Esperando comprobante" : confirmed.Seconds.ToString("0.0") + " s";
            Inscription(report, "Time", time, 32, 24, 944, 61, 44, accent, true);
            Inscription(report, "Arena", session.Contract.ArenaDisplayName, 35, 87, 936, 41, 27, UiPalette.Muted);
            var payment = Region(report, "Payment", 28, 147, 952, 148);
            payment.gameObject.SetActive(paid);
            if (paid)
            {
                int material = receipt.Iron + receipt.Fangs + receipt.Cores + receipt.CryptSteel + receipt.RuinShards;
                Sprite[] icons = { equipmentIcons[4], materialIcons[boss - 1], guildFragmentGlyph, experienceSymbol };
                int[] quantities = { receipt.Coins, material, receipt.GuildFragments, receipt.GrantedPm };
                string[] names = { "Monedas", HuntResultRules.Materials[boss - 1], "Fragmentos del gremio", "Puntos de Mejora" };
                for (int i = 0; i < names.Length; i++)
                {
                    var card = Plaque(payment, "Reward" + i, i * 242, 0, 226, 143);
                    Artwork(card, "Mark", 13, 15, 55, 54, icons[i], Gold, true);
                    Inscription(card, "Amount", "+" + quantities[i], 83, 15, 124, 54, 35, Gold, true);
                    Inscription(card, "Label", names[i], 10, 78, 206, 57, 22, alignment: TextAlignmentOptions.Center);
                }
            }
            string text = confirmed != null && (!victory || paid)
                ? ExpeditionHud.RewardDescription(receipt ?? confirmed, session.Status, receipt != null, showTotals: false)
                : session.ResultDescription;
            if (session.IsOnline) text += "\n\n" + session.RoomDescription(false);
            if (session.UsingTestProfile) text = "PERFIL DE PRUEBA · DATOS AISLADOS\n" + text;
            float y = paid ? 323 : 147;
            var log = ScrollCopy(report, "Details", text, 35, y, 934, 697 - y, 27);
            if (entering) log.content.anchoredPosition = Vector2.zero;
            if (entering || lastOutcome != session.DisplayedResult || paid && receipt != revealedReceipt)
            {
                var style = victory ? Effect.Triumph : Effect.Ash;
                Flash(ref resultEffect, report, style, accent);
                if (paid) UiSurfaceEffect.Attach(payment, "RewardReveal").Play(Effect.Shine, Gold);
                lastOutcome = session.DisplayedResult;
                revealedReceipt = receipt;
            }
            for (int i = 0; i < 4; i++) MoveAction(i, 48 + i * 434, 921, 407, primary: i == 0);
        }

        private ScrollRect ScrollCopy(Transform parent, string name, string text, float x, float y, float width, float height, float size)
        {
            var area = Region(parent, name, x, y, width, height);
            area.gameObject.SetActive(true);
            var viewport = Region(area, "Viewport", 0, 0, width - 24, height);
            if (viewport.GetComponent<RectMask2D>() == null) viewport.gameObject.AddComponent<RectMask2D>();
            Artwork(viewport, "ScrollTarget", 0, 0, width - 24, height, null, Color.clear).raycastTarget = true;
            float scrollOffset = viewport.Find("Content") is RectTransform previous ? previous.anchoredPosition.y : 0;
            var content = Region(viewport, "Content", 0, 0, width - 24, height);
            if (!area.TryGetComponent<ScrollRect>(out var scroll))
            {
                scroll = area.gameObject.AddComponent<ScrollRect>();
                scroll.content = content;
                scroll.viewport = viewport;
                scroll.horizontal = false;
                scroll.scrollSensitivity = 49;
                var track = Artwork(area, "Scrollbar", width - 14, 0, 12, height, null, new Color(.14f, .13f, .14f));
                track.raycastTarget = true;
                var sliding = Region(track.transform, "SlidingArea", 0, 0, 12, height);
                Fill(sliding);
                var thumb = Artwork(sliding, "Handle", 0, 0, 12, height, null, Gold);
                Fill(thumb.rectTransform);
                var bar = track.gameObject.AddComponent<Scrollbar>();
                bar.targetGraphic = thumb;
                bar.handleRect = thumb.rectTransform;
                bar.direction = Scrollbar.Direction.BottomToTop;
                track.GetComponent<RectTransform>().anchorMin = track.GetComponent<RectTransform>().anchorMax = new Vector2(1, 1);
                track.rectTransform.anchoredPosition = new Vector2(-14, 0);
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                scroll.verticalScrollbar = bar;
            }
            var label = Inscription(content, "Text", text, 0, 0, width - 30, height, size);
            label.enableAutoSizing = false;
            label.overflowMode = TextOverflowModes.Overflow;
            float textHeight = label.GetPreferredValues(text, width - 30, 0).y + 12;
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(height, textHeight));
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(scrollOffset, 0, Mathf.Max(0, textHeight - height)));
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(height, textHeight));
            var barRect = (RectTransform)scroll.verticalScrollbar.transform;
            barRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            scroll.verticalScrollbar.gameObject.SetActive(textHeight > height);
            scroll.verticalScrollbar.size = Mathf.Clamp01(height / Mathf.Max(1, textHeight));
            return scroll;
        }
    }
}
