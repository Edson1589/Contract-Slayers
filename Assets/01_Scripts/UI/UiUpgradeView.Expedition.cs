using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private RewardReceipt revealedReceipt;
        private (int Boss, AttemptPhase Outcome) lastResult;

        private void DrawPreparation(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Preparation);
            var profile = session.Progression.Profile;
            var equipment = Plaque(page, "Equipment", 48, 134, 418, 761);
            Inscription(equipment, "Heading", "EQUIPO", 22, 19, 371, 47, 32, Gold, true);
            HunterSlots(equipment, profile, 20, 83, 376, 1);
            MoveAction(0, 68, 731, 376, primary: true, icon: equipmentIcons[0]);
            MoveAction(2, 68, 801, 376, icon: TechniqueGlyph(profile.EquippedTechnique));
            var figure = Plaque(page, "Hunter", 488, 134, 706, 761);
            PreviewModel(figure, "Model", 24, 28, 658, 653, PortraitModel(0), portraits[0], PrivateRoomRules.Loadout(profile),
                rotation: false);
            Inscription(figure, "Gear", $"Frascos · {new HunterStats(session.HunterTemplate.Definition, profile.Tree, profile.EquippedTechnique).FlaskFraction(profile.FlaskRank) * 100:0}% de vida por carga", 26, 690, 654, 53,
                27, Gold, alignment: TextAlignmentOptions.Center);
            var briefing = Plaque(page, "Briefing", 1216, 134, 544, 761);
            Inscription(briefing, "Attributes", "ATRIBUTOS", 23, 20, 496, 47, 32, Gold, true);
            Inscription(briefing, "Stats", HunterAttributes(session), 23, 72, 496, 122, 28);
            Inscription(briefing, "Pm", $"{profile.AvailablePoints} PM disponibles", 23, 188, 496, 46, 29, Gold);
            MoveAction(1, 1240, 377, 496, icon: experienceSymbol);
            Artwork(briefing, "Separator", 23, 319, 496, 1, null, new Color(.64f, .49f, .31f, .64f));
            Inscription(briefing, "ContractHeading", "CONTRATO", 23, 345, 496, 40, 30, Gold, true);
            Inscription(briefing, "SelectedContract", session.ContractProposed ? session.Contract.DisplayName :
                session.IsOnline ? "Pendiente de propuesta" : "Tablón del gremio",
                23, 394, 496, 72, 31);
            if (session.IsOnline)
            {
                Inscription(briefing, "Party", session.PartyReady ? "Todos listos" : "Preparación pendiente", 23, 471, 496, 47, 27,
                    session.PartyReady ? UiPalette.Verdigris : Gold);
                ScrollCopy(briefing, "Roster", session.RoomDescription(false), 23, 522, 496, 202, 23);
            }
            else
            {
                Inscription(briefing, "Party", "Abre un contrato disponible para iniciar la expedición.", 23, 474, 496, 111, 28,
                    UiPalette.Muted);
                briefing.Find("Roster")?.gameObject.SetActive(false);
            }
            MoveAction(3, 1216, 921, 544, primary: true);
            MoveAction(4, 48, 921, 418, icon: equipmentIcons[4]);
        }

        private void HunterSlots(Transform parent, PlayerProfile profile, float x, float y, float width, int columns)
        {
            string[] slots = { "Espada", "Escudo", "Amuleto", "Técnica" };
            var technique = profile.EquippedTechnique;
            string[] values =
            {
                (profile.AshSwordEquipped ? EquipmentRules.PieceNames[0] : EquipmentRules.GuildNames[0]) + $" · R{profile.SwordRank}",
                (profile.MonolithShieldEquipped ? EquipmentRules.PieceNames[2] : EquipmentRules.GuildNames[2]) + $" · R{profile.ShieldRank}",
                profile.HeathAmuletEquipped ? EquipmentRules.PieceNames[1] : EquipmentRules.GuildNames[1],
                TechniqueRules.Name(technique)
            };
            Sprite[] icons = { equipmentIcons[0], equipmentIcons[1], profile.HeathAmuletEquipped ? brezalAmulet : guildCrest, TechniqueGlyph(technique) };
            float cell = (width - (columns - 1) * 13) / columns;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = Plaque(parent, "Slot" + i, x + i % columns * (cell + 13), y + i / columns * 117, cell, 105);
                if (i == 3 && technique != HunterTechnique.None)
                    TechniqueMedallion(slot, "Icon", 9, 25, 57, technique, Gold);
                else
                {
                    slot.Find("IconFrame")?.gameObject.SetActive(false);
                    var icon = Artwork(slot, "Icon", 11, 24, 52, 55, icons[i], Paper, true);
                    ApplyTechniqueIconShape(icon);
                }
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
            const float reportWidth = 886, panelHeight = 768;
            var page = Page(ExpeditionScreen.Result);
            var outcome = session.DisplayedResult;
            bool victory = outcome == AttemptPhase.Victory;
            bool defeat = outcome == AttemptPhase.Defeat;
            bool hasEncounterResult = victory || defeat;
            Color accent = victory ? Gold : defeat ? UiPalette.Warning : UiPalette.Muted;
            int boss = session.Contract.BossNumber;
            var result = (boss, outcome);
            bool resultChanged = entering || lastResult != result;
            var theme = ContractTheme(session, boss);
            Color bossAccent = theme?.Accent ?? accent;
            Color stageAccent = Color.Lerp(bossAccent, defeat ? UiPalette.Blood : accent, defeat ? .62f : .22f);
            var effigy = Plaque(page, "Effigy", 48, 128, 802, panelHeight);
            var atmosphere = DrawBossBackdrop(effigy, boss, 630, stageAccent);
            if (resultChanged)
            {
                var motes = new Color(bossAccent.r, bossAccent.g, bossAccent.b, victory ? .58f : .46f);
                atmosphere.Play(hasEncounterResult ? theme?.Particles ?? Effect.Embers : Effect.Steel,
                    hasEncounterResult ? motes : accent, continuous: hasEncounterResult);
            }
            PreviewModel(effigy, "Boss", 21, 20, 760, 620, hasEncounterResult ? PortraitModel(boss) : null, portraits[boss],
                rotation: false, interactive: false, lightAccent: stageAccent);
            Artwork(effigy, "Rim", 28, 661, 746, 1, null, new Color(stageAccent.r, stageAccent.g, stageAccent.b, .72f));
            Inscription(effigy, "Arena", session.Contract.ArenaDisplayName, 30, 677, 742, 66, 37, Paper, true, TextAlignmentOptions.Center);

            var confirmed = session.ConfirmedResult;
            var receipt = session.AppliedReward;
            bool saved = receipt != null;
            bool paid = victory && saved && receipt.Eligible;
            var report = Region(page, "Receipt", 874, 128, reportWidth, panelHeight);
            DrawVerdict(report, reportWidth, outcome, session.PresentationSettings, confirmed, saved, accent);

            var hint = Plaque(report, "RetryHint", 0, 278, reportWidth, 112);
            hint.gameObject.SetActive(defeat);
            if (defeat)
            {
                Artwork(hint, "EmblemRim", 24, 20, 72, 72, nodeMedallion, stageAccent, true);
                Artwork(hint, "Emblem", 36, 32, 48, 48, theme?.Emblem ?? equipmentIcons[0], Color.Lerp(stageAccent, Paper, .48f), true);
                Inscription(hint, "Advice", BossBriefing(boss).Hint, 118, 22, 738, 68, 30, Paper,
                    alignment: TextAlignmentOptions.MidlineLeft);
            }

            var payment = Region(report, "Payment", 0, 278, reportWidth, 130);
            payment.gameObject.SetActive(paid);
            if (paid)
            {
                int material = receipt.Iron + receipt.Fangs + receipt.Cores + receipt.CryptSteel + receipt.RuinShards;
                Sprite[] icons = { equipmentIcons[4], materialIcons[boss - 1], guildFragmentGlyph, experienceSymbol };
                int[] quantities = { receipt.Coins, material, receipt.GuildFragments, receipt.GrantedPm };
                string[] names = { "Monedas", HuntResultRules.Materials[boss - 1], "Fragmentos del gremio", "Puntos de Mejora" };
                for (int i = 0; i < names.Length; i++)
                {
                    var card = Plaque(payment, "Reward" + i, i * 224, 0, 214, 130);
                    Artwork(card, "Mark", 20, 18, 49, 49, icons[i], Gold, true);
                    Inscription(card, "Amount", "+" + quantities[i], 82, 16, 114, 53, 36, Gold, true);
                    Inscription(card, "Label", names[i], 12, 74, 190, 42, 23, alignment: TextAlignmentOptions.Center);
                }
            }

            string text = confirmed == null ? "" : ExpeditionHud.RewardDetails(receipt ?? confirmed, session.Status, saved,
                showTotals: victory && !saved).TrimStart('\n');
            if (session.IsOnline) text = string.IsNullOrEmpty(text) ? session.RoomDescription(false) : text + "\n\n" + session.RoomDescription(false);
            if (session.UsingTestProfile) text = "PERFIL DE PRUEBA · DATOS AISLADOS\n" + text;
            if (text.Length > 0)
            {
                float y = paid ? 429 : defeat ? 410 : 278;
                var log = ScrollCopy(report, "Details", text, 22, y, reportWidth - 34, panelHeight - y - 14, 28);
                if (resultChanged) log.content.anchoredPosition = Vector2.zero;
            }
            else report.Find("Details")?.gameObject.SetActive(false);

            if (paid && (resultChanged || receipt != revealedReceipt))
                UiSurfaceEffect.Attach(payment, "RewardReveal").Play(Effect.Shine, Gold);
            lastResult = result;
            revealedReceipt = receipt;

            Artwork(page, "FooterRule", 48, 913, 1712, 1, null, new Color(accent.r, accent.g, accent.b, .37f));
            float actionRight = 1760;
            for (int i = 3; i >= 0; i--)
            {
                if (!actionIcons[i].transform.parent.gameObject.activeSelf) continue;
                MoveAction(i, actionRight - 407, 931, 407, primary: i == (session.PendingVictory ? 2 : 0));
                actionRight -= 434;
            }
        }

        private void DrawVerdict(RectTransform report, float width, AttemptPhase outcome, EncounterPresentationSettings settings,
            RewardReceipt confirmed, bool saved, Color accent)
        {
            const float height = 256;
            var plaque = Plaque(report, "Verdict", 0, 0, width, height);
            bool victory = outcome == AttemptPhase.Victory;
            bool defeat = outcome == AttemptPhase.Defeat;
            Color metal = Color.Lerp(UiPalette.Steel, victory ? Gold : defeat ? UiPalette.Blood : UiPalette.SteelBlue, .34f);
            Color trim = new Color(accent.r, accent.g, accent.b, .58f);
            Artwork(plaque, "Surface", 0, 0, width, height, forgedSteel, metal);
            SetTrim(plaque, "Trim", width, height, trim);
            Artwork(plaque, "SealRim", width - 194, 18, 154, 154, nodeMedallion, trim, true);
            var seal = victory ? guildCrest : defeat ? settings?.Defeat?.Emblem ?? equipmentIcons[0] : journalPending;
            Artwork(plaque, "Seal", width - 168, 40, 102, 104, seal, victory ? Color.white : accent, true);
            string title = outcome switch
            {
                AttemptPhase.Victory => "VICTORIA",
                AttemptPhase.Defeat => "DERROTA",
                AttemptPhase.Abandoned => "ABANDONO",
                _ => "RESULTADO"
            };
            string consequence = defeat ? "Sin pago ni pérdida de recursos." : outcome == AttemptPhase.Abandoned ? "Sin pago, victoria ni derrota." : "";
            Inscription(plaque, "Outcome", title, 29, consequence.Length == 0 ? 43 : 24, 620, 104, 80, accent, true, TextAlignmentOptions.MidlineLeft);
            Inscription(plaque, "Consequence", consequence, 34, 125, 596, 41, 30);
            Artwork(plaque, "Rim", 32, 182, width - 64, 1, null, trim);
            string state = confirmed == null ? "Esperando comprobante" : saved ? "Resultado guardado" : "Guardado pendiente";
            Inscription(plaque, "SaveState", state, 34, 196, 435, 44, 28, saved ? Paper : UiPalette.Warning,
                alignment: TextAlignmentOptions.MidlineLeft);
            Inscription(plaque, "TimeLabel", confirmed == null ? "" : "Tiempo de cacería", 495, 196, 175, 44, 25, UiPalette.Muted,
                alignment: TextAlignmentOptions.MidlineRight);
            Inscription(plaque, "Time", confirmed == null ? "" : $"{confirmed.Seconds:0.0} s", 690, 192, 164, 51, 39, Paper, true,
                TextAlignmentOptions.MidlineRight);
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
