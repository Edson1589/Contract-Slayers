using System;
using TMPro;
using System.Collections.Generic;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private static readonly string[] RecordTabs = { "Perfil", "Archivo de caza", "Hazañas", "Técnicas" };
        private static readonly string[] RecognitionNames = { "Sello", "Placa", "Emblema", "Trofeo", "Insignia" };
        private static readonly string[] IdentityCriteria =
        {
            "Desvía dos estocadas en una victoria apta.",
            "Contraataca después de dos embestidas distintas en una victoria apta.",
            "Esquiva los dos pulsos de una misma secuencia en una victoria apta.",
            "Esquiva el descendente y golpea tras su barrido en una victoria apta.",
            "Golpea tras ambas cadenas de la fase 3 en una victoria apta."
        };
        private int journalTab;
        private int seenSeals;
        private int archivePortrait = -1;
        private readonly HashSet<string> seenFeats = new();
        internal bool TechniqueTab => journalTab == 3;
        internal void OpenTechniques() => journalTab = 3;

        private void DrawRecord(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Record);
            Tabs(page, RecordTabs, journalTab, tab => { journalTab = tab; hud.RefreshMenu(); }, 48, 130, 1712);
            for (int i = 0; i < RecordTabs.Length; i++)
            {
                var existing = page.Find("Leaf" + i);
                if (existing != null) existing.gameObject.SetActive(i == journalTab);
            }
            var leaf = Region(page, "Leaf" + journalTab, 48, 206, 1712, 666);
            var profile = session.Progression.Profile;
            switch (journalTab)
            {
                case 0:
                    DrawProfile(leaf, session);
                    break;
                case 1:
                case 2:
                    DrawHunt(leaf, session, journalTab == 2);
                    break;
                default:
                    DrawTechniques(leaf, session);
                    break;
            }
            MoveAction(4, 1292, TechniqueTab ? 894 : 904, 468, icon: experienceSymbol);
            Inscription(page, "Status", JournalStatus(session), 48, TechniqueTab ? 958 : 911, TechniqueTab ? 1712 : 1210,
                TechniqueTab ? 39 : 68, 24, session.Progression.CanSave ? UiPalette.Muted : UiPalette.Warning);
        }

        private void DrawProfile(Transform leaf, TrialSession session)
        {
            var profile = session.Progression.Profile;
            var figure = Plaque(leaf, "Hunter", 0, 0, 650, 666);
            PreviewModel(figure, "Loadout", 30, 32, 590, 545, PortraitModel(0), portraits[0], PrivateRoomRules.Loadout(profile), rotation: false);
            Inscription(figure, "Title", profile.SupremeGuild ? "GREMIO SUPREMO" : "CAZADOR DEL GREMIO", 18, 589, 614, 48, 33, Gold, true,
                TextAlignmentOptions.Center);
            var parchmentPage = Plaque(leaf, "Profile", 672, 0, 1040, 666);
            Inscription(parchmentPage, "Equipment", "EQUIPO ACTUAL", 28, 22, 980, 48, 31, Gold, true);
            HunterSlots(parchmentPage, profile, 26, 74, 988, 4);
            string attrs = HunterAttributes(session);
            Inscription(parchmentPage, "Progress", $"{profile.AvailablePoints} PM disponibles  ·  {profile.CreditedPm} obtenidos  ·  {profile.Seals.Count}/5 sellos",
                28, 248, 978, 54, 28);
            Inscription(parchmentPage, "Attributes", attrs, 28, 305, 978, 54, 27, UiPalette.Muted);
            Artwork(parchmentPage, "Separator", 29, 373, 982, 1, null, new Color(.78f, .62f, .39f, .50f));
            Inscription(parchmentPage, "Seals", "SELLOS DE CAMPAÑA", 27, 392, 986, 54, 32, Gold, true);
            for (int i = 0; i < 5; i++)
            {
                float x = 23 + i * 200;
                bool earned = profile.Seals.Contains(CampaignRules.BossIds[i]);
                var medallion = Artwork(parchmentPage, "Medallion" + i, x + 39, 456, 116, 112, nodeMedallion, earned ? Gold : UiPalette.SteelBlue * .56f, true);
                int bit = 1 << i;
                if (earned && (seenSeals & bit) == 0)
                {
                    seenSeals |= bit;
                    UiSurfaceEffect.Attach(medallion.rectTransform, "SealReveal").Play(Effect.Shine, Gold);
                }
                Artwork(parchmentPage, "Symbol" + i, x + 72, 485, 49, 55, materialIcons[i], earned ? Paper : UiPalette.Muted * .47f, true);
                Inscription(parchmentPage, "SealName" + i, CampaignRules.SealNames[i] + (earned ? "\nObtenido" : "\nPendiente"),
                    x, 572, 194, 74, 22, earned ? Gold : UiPalette.Muted, alignment: TextAlignmentOptions.Center);
            }
        }

        private void DrawHunt(Transform leaf, TrialSession session, bool feats)
        {
            var profile = session.Progression.Profile;
            int boss = hud.SelectedRecordBoss - 1;
            string id = CampaignRules.BossIds[boss];
            var hunt = profile.Hunts.Find(entry => entry.BossId == id) ?? new HuntRecord();
            var navigation = Plaque(leaf, "Targets", 0, 0, 375, 666);
            for (int i = 0; i < CampaignRules.BossNames.Length; i++)
            {
                int index = i;
                bool open = CampaignRules.Eligible(profile, CampaignRules.ContractId(i + 1, 0));
                var target = Choice(navigation, "Boss" + i, CampaignRules.BossNames[i], 15, 17 + i * 122, 345, 106,
                    () => hud.BrowseRecordBoss(index + 1), boss == i);
                Artwork(target.transform, "Seal", 13, 22, 55, 56, open ? materialIcons[i] : journalPending, open ? Gold : UiPalette.Muted, true);
                Inscription(target.transform, "Label", CampaignRules.BossNames[i], 80, 8, 248, 88, 27, Paper, alignment: TextAlignmentOptions.MidlineLeft);
            }

            var detail = Plaque(leaf, "Chronicle", 395, 0, 1317, 666, true);
            bool unlocked = CampaignRules.Eligible(profile, CampaignRules.ContractId(boss + 1, 0));
            var theme = ContractTheme(session, boss + 1);
            var accent = unlocked ? theme?.Accent ?? Gold : UiPalette.Muted;
            var emblem = theme?.Emblem ?? materialIcons[boss];
            Color ink = UiPalette.ParchmentInk;
            Artwork(detail, "Header", 19, 15, 1279, 66, null, new Color(.32f, .22f, .14f, .10f));
            Artwork(detail, "HeaderRule", 23, 82, 1271, 1, null, new Color(.42f, .29f, .15f, .64f));
            Artwork(detail, "BossMedallion", 30, 20, 56, 56, nodeMedallion, Gold, true);
            Artwork(detail, "BossEmblem", 43, 33, 30, 30, unlocked ? emblem : journalPending, Paper, true);
            Inscription(detail, "Boss", CampaignRules.BossNames[boss], 101, 17, 925, 62, 40, ink, true, TextAlignmentOptions.MidlineLeft);
            if (feats) DrawHuntFeats(detail, profile, hunt, boss, emblem);
            else DrawHuntArchive(detail, profile, hunt, boss, unlocked, theme, accent, emblem);
        }

        private void DrawHuntArchive(RectTransform detail, PlayerProfile profile, HuntRecord hunt, int boss, bool unlocked,
            EncounterPresentationSettings.Introduction theme, Color accent, Sprite emblem)
        {
            const float leftWidth = 583, right = 625, rightWidth = 668;
            int number = boss + 1;
            int portrait = unlocked ? number : 0;
            string id = CampaignRules.BossIds[boss];
            var ink = UiPalette.ParchmentInk;
            var rank = HuntMasteryRules.Rank(profile, number);
            var merits = HuntMasteryRules.Merits(profile, number);
            var stage = Plaque(detail, "Stage", 23, 97, leftWidth, 402);
            var aura = DrawBossBackdrop(stage, portrait, 321, accent);
            if (archivePortrait != portrait || !aura.enabled)
                aura.Play(unlocked ? theme?.Particles ?? Effect.Embers : Effect.Steel,
                    Color.Lerp(Color.clear, accent, .38f), continuous: true);
            archivePortrait = portrait;
            PreviewModel(stage, "Effigy", 16, 13, leftWidth - 32, 326, unlocked ? PortraitModel(number) : null,
                unlocked ? portraits[number] : null, interactive: unlocked);
            Artwork(stage, "LockedCrest", 198, 75, 185, 185, guildCrest, new Color(.60f, .54f, .47f, .80f), true).gameObject.SetActive(!unlocked);
            Artwork(stage, "StageRule", 30, 351, leftWidth - 60, 1, null, Color.Lerp(Color.clear, accent, .68f));
            Inscription(stage, "Rotate", unlocked ? "Arrastra para girar" : "Entrada sellada", 26, 356, leftWidth - 52, 35, 23,
                Paper, alignment: TextAlignmentOptions.Center);
            DrawHuntRecognitions(Plaque(detail, "Recognitions", 23, 511, leftWidth, 131), profile.Seals.Contains(id), rank, merits, emblem);

            var briefing = RecordCard(detail, "Briefing", right, 97, rightWidth, 64);
            Artwork(briefing, "Accent", 0, 0, 3, 64, null, new Color(.53f, .33f, .17f));
            Inscription(briefing, "State", unlocked ? BossDescription(number) : CampaignRules.Requirements(number, 0),
                15, 6, rightWidth - 29, 51, 25, ink, alignment: TextAlignmentOptions.MidlineLeft);

            var rankCard = RecordCard(detail, "RankCard", right, 171, rightWidth, 87);
            Artwork(rankCard, "Badge", 11, 12, 62, 62, nodeMedallion, Gold, true);
            Artwork(rankCard, "Glyph", 25, 26, 34, 34, unlocked ? (rank >= HuntRank.Veteran ? phaseTwo : phaseOne) : journalPending, Paper, true);
            Inscription(rankCard, "Rank", ExpeditionHud.HuntRankName(rank), 86, 8, 394, 39, 34, ink, true);
            string goal = rank switch
            {
                HuntRank.Apprentice => "Cazador con la primera victoria válida.",
                HuntRank.Hunter => $"Veterano con {HuntMasteryRules.VeteranVictories} victorias y {HuntMasteryRules.VeteranMerits} mérito.",
                HuntRank.Veteran => $"Maestro con {HuntMasteryRules.MasterVictories} victorias y {HuntMasteryRules.MasterMerits} méritos.",
                _ => ""
            };
            Inscription(rankCard, "RankGoal", goal, 86, 49, 414, 29, 23, ink);
            int meritCount = CampaignRules.CountBits((int)merits);
            Inscription(rankCard, "Merits", $"{meritCount}/4 méritos", 509, 12, 147, 28, 23, ink, alignment: TextAlignmentOptions.Center);
            RecordPips(rankCard, 517, 50, 132, 4, meritCount);

            string[] stats = { "Victorias", "Derrotas", "Sin daño", "Sin curaciones" };
            int[] counts = { hunt.Victories, hunt.Defeats, hunt.NoDamageWins, hunt.NoHealingWins };
            Sprite[] statIcons = { equipmentIcons[0], furySymbol, equipmentIcons[1], equipmentIcons[2] };
            const float statWidth = (rightWidth - 27) / 4;
            for (int i = 0; i < stats.Length; i++)
            {
                var tile = RecordCard(detail, "Stat" + i, right + i * (statWidth + 9), 269, statWidth, 78);
                Artwork(tile, "Glyph", 14, 13, 29, 29, statIcons[i], new Color(.46f, .31f, .17f), true);
                Inscription(tile, "Amount", counts[i].ToString(), 52, 5, statWidth - 63, 46, 35, ink, true);
                Inscription(tile, "Label", stats[i], 14, 50, statWidth - 27, 24, 22, ink);
            }

            var pm = RecordCard(detail, "Points", right, 357, rightWidth, 49);
            int earnedPm = HuntResultRules.EarnedPm(profile, id);
            Artwork(pm, "Glyph", 13, 11, 28, 28, experienceSymbol, ink, true);
            Inscription(pm, "EarnedPm", $"PM obtenidos  {earnedPm}/6", 55, 8, 339, 34, 25, ink, alignment: TextAlignmentOptions.MidlineLeft);
            RecordPips(pm, 416, 20, 230, 6, earnedPm);
            DrawHuntTimes(RecordCard(detail, "Times", right, 416, rightWidth, 113), hunt);

            var payment = RecordCard(detail, "Payment", right, 540, rightWidth, 108);
            Inscription(payment, "Heading", "Por victoria válida", 13, 8, rightWidth - 26, 30, 24, ink, true);
            DrawHuntPayment(payment, "Coins", 13, 169, equipmentIcons[4], HuntResultRules.Coins[boss], "Monedas");
            DrawHuntPayment(payment, "Fragments", 191, 166, guildFragmentGlyph, 1, "Fragmento");
            DrawHuntPayment(payment, "Material", 366, 289, materialIcons[boss], 2, HuntResultRules.Materials[boss]);
        }

        private void DrawHuntRecognitions(RectTransform panel, bool sealedBoss, HuntRank rank, HuntMerit merits, Sprite emblem)
        {
            bool[] earned = { sealedBoss, rank >= HuntRank.Hunter, (merits & HuntMerit.Identity) != 0, rank >= HuntRank.Veteran, rank == HuntRank.Master };
            Sprite[] symbols = { sealGlyph, experienceSymbol, emblem, phaseTwo, guildCrest };
            for (int i = 0; i < earned.Length; i++)
            {
                float x = 12 + 112 * i;
                Color rim = earned[i] ? Gold : new Color(.48f, .44f, .37f);
                Artwork(panel, "Medallion" + i, x + 21, 14, 69, 69, nodeMedallion, rim, true);
                Artwork(panel, "RecognitionGlyph" + i, x + 36, 29, 39, 39, symbols[i], earned[i] ? Paper : UiPalette.Muted * .62f, true);
                Artwork(panel, "RecognitionMark" + i, x + 77, 68, 19, 19, earned[i] ? journalCheck : journalPending, rim, true);
                Inscription(panel, "Recognition" + i, RecognitionNames[i], x, 91, 110, 30, 23, earned[i] ? Paper : UiPalette.Muted,
                    alignment: TextAlignmentOptions.Center);
            }
        }

        private void DrawHuntTimes(RectTransform panel, HuntRecord hunt)
        {
            var ink = UiPalette.ParchmentInk;
            Inscription(panel, "Heading", "Marcas por grupo inicial", 13, 6, 638, 30, 24, ink, true);
            for (int size = 0; size < 4; size++)
            {
                double time = Math.Round(hunt.BestSeconds[size], 1, MidpointRounding.AwayFromZero);
                string mark = hunt.BestSeconds[size] <= 0 ? "—" : $"{Math.Floor(time / 60):00}:{time % 60:00.0}";
                string party = size == 0 ? "1 cazador" : $"{size + 1} cazadores";
                var tile = RecordCard(panel, "Time" + size, 13 + size * 162, 41, 154, 61);
                Inscription(tile, "Group", party, 4, 3, 146, 24, 21, ink, alignment: TextAlignmentOptions.Center);
                Inscription(tile, "Time", mark, 4, 27, 146, 31, 28, ink, true, TextAlignmentOptions.Center);
            }
        }

        private void DrawHuntPayment(RectTransform panel, string name, float x, float width, Sprite symbol, int amount, string label)
        {
            var tile = RecordCard(panel, name, x, 42, width, 57);
            var ink = UiPalette.ParchmentInk;
            Artwork(tile, "Glyph", 8, 12, 34, 34, symbol, new Color(.45f, .30f, .15f), true);
            Inscription(tile, "Amount", $"+{amount}", 48, 1, width - 55, 31, 25, ink, true);
            Inscription(tile, "Label", label, 48, 32, width - 54, 24, 21, ink);
        }

        private void DrawHuntFeats(RectTransform detail, PlayerProfile profile, HuntRecord hunt, int boss, Sprite emblem)
        {
            string id = CampaignRules.BossIds[boss];
            var ink = UiPalette.ParchmentInk;
            var earnedInk = new Color(.27f, .43f, .31f);
            var pendingInk = new Color(.56f, .44f, .29f);
            int limit = HuntMasteryRules.FastTimeLimit(boss + 1);
            string[] criteria =
            {
                "Completa la primera victoria válida.",
                "Completa tres victorias válidas.",
                "Completa diez victorias válidas.",
                "No bebas frascos ni recibas curación.",
                "Termina sin perder vida.",
                IdentityCriteria[boss],
                $"Vence en {limit / 60}:{limit % 60:00} o menos con cualquier tamaño inicial."
            };
            Sprite[] glyphs = { sealGlyph, equipmentIcons[0], experienceSymbol, equipmentIcons[2], equipmentIcons[1], emblem, breathSymbol };
            int totalEarned = 0;
            for (int i = 0; i < criteria.Length; i++)
            {
                string achievement = i switch
                {
                    5 => HuntMasteryRules.IdentityId(boss + 1),
                    6 => HuntMasteryRules.FastTimeId,
                    _ => HuntResultRules.PmAchievementIds[i]
                };
                bool earned = HuntResultRules.HasAchievement(profile, id, achievement);
                if (earned) totalEarned++;
                var row = RecordCard(detail, "FeatRow" + i, 23, 95 + i * 71, 1271, 65);
                Artwork(row, "Accent", 0, 0, 3, 65, null, earned ? earnedInk : pendingInk);
                Artwork(row, "Medallion", 17, 6, 54, 54, nodeMedallion, earned ? Gold : pendingInk, true);
                var glyph = Artwork(row, "FeatGlyph", 30, 19, 28, 28, glyphs[i], earned ? Paper : UiPalette.Muted, true);
                if (earned && seenFeats.Add(id + ":" + achievement)) UiSurfaceEffect.Attach(glyph.rectTransform, "FeatReveal").Play(Effect.Ink, Gold);
                string reward = i switch
                {
                    5 => "Mérito y emblema",
                    6 => "Mérito",
                    3 or 4 => $"{HuntResultRules.AchievementPm(achievement)} PM y mérito",
                    _ => $"{HuntResultRules.AchievementPm(achievement)} PM"
                };
                Inscription(row, "Feat", ExpeditionHud.AchievementNames(achievement), 84, 4, 650, 33, 27, ink, true);
                Inscription(row, "Criterion", criteria[i], 84, 36, 812, 27, 23, ink);
                if (i < 3)
                {
                    int goal = i == 0 ? 1 : i == 1 ? 3 : 10;
                    int current = Mathf.Min(hunt.Victories, goal);
                    Inscription(row, "Progress", $"{current}/{goal}", 742, 10, 190, 29, 23, ink, alignment: TextAlignmentOptions.Center);
                    Artwork(row, "ProgressTrack", 760, 46, 154, 4, null, new Color(.28f, .21f, .15f, .24f));
                    Artwork(row, "ProgressFill", 760, 46, 154f * current / goal, 4, null, earned ? earnedInk : pendingInk);
                }
                Artwork(row, "RewardPlate", 951, 7, 304, 51, blackLeather, new Color(.63f, .56f, .48f));
                Artwork(row, "Mark", 966, 19, 25, 25, earned ? journalCheck : journalPending, earned ? UiPalette.Verdigris : UiPalette.Muted, true);
                Inscription(row, "Status", earned ? "Obtenido" : "Pendiente", 1006, 8, 230, 23, 21, earned ? UiPalette.Verdigris : UiPalette.Muted);
                Inscription(row, "Reward", reward, 1006, 30, 230, 26, 23, Paper);
            }
            Inscription(detail, "FeatTotal", $"{totalEarned}/{criteria.Length} obtenidas", 1061, 18, 225, 32, 25, ink, alignment: TextAlignmentOptions.Center);
            RecordPips(detail, 1075, 59, 197, criteria.Length, totalEarned);
            var note = RecordCard(detail, "Rules", 23, 602, 1271, 42);
            Artwork(note, "Seal", 11, 8, 26, 26, sealGlyph, ink, true);
            Inscription(note, "Note", "Los méritos requieren participación apta y terminar en pie sin derribos.", 48, 7, 1204, 30, 24, ink);
        }

        private static RectTransform RecordCard(Transform parent, string name, float x, float y, float width, float height)
        {
            var card = Region(parent, name, x, y, width, height);
            Artwork(card, "Paper", 0, 0, width, height, null, new Color(.32f, .22f, .13f, .105f));
            Artwork(card, "Rule", 0, 0, width, 1, null, new Color(.44f, .31f, .18f, .39f));
            return card;
        }

        private static void RecordPips(Transform parent, float x, float y, float width, int total, int filled)
        {
            const float gap = 5;
            float segment = (width - (total - 1) * gap) / total;
            for (int i = 0; i < total; i++)
                Artwork(parent, "Pip" + i, x + i * (segment + gap), y, segment, 6, null,
                    i < filled ? new Color(.52f, .34f, .16f) : new Color(.29f, .21f, .14f, .23f));
        }

    }
}
