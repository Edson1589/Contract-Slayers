using TMPro;
using System.Collections.Generic;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private static readonly string[] RecordTabs = { "Perfil", "Archivo de caza", "Hazañas", "Técnicas" };
        private static readonly string[] FeatNames = { "Primera victoria", "Tres victorias", "Diez victorias", "Sin curaciones", "Sin recibir daño" };
        private static readonly string[] MasteryIds = { "perfect-guard", "trajectory-hunter", "between-waves", "crypt-step", "siege-end" };
        private static readonly string[] MasteryNames = { "Guardia perfecta", "Cazador de trayectorias", "Entre las ondas", "Paso de cripta", "Fin del asedio" };
        private static readonly string[] MasteryCriteria =
        {
            "Desvía dos estocadas en una victoria apta.",
            "Contraataca después de dos embestidas distintas en una victoria apta.",
            "Esquiva los dos pulsos de una misma secuencia en una victoria apta.",
            "Esquiva el descendente y golpea tras su barrido en una victoria apta.",
            "Golpea tras ambas cadenas de la fase 3 en una victoria apta."
        };
        private int journalTab;
        private int seenSeals;
        private readonly HashSet<string> seenFeats = new();
        private UiSurfaceEffect techniqueDemo;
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
                    DrawHunt(leaf, profile, journalTab == 2);
                    break;
                default:
                    DrawTechniques(leaf, profile);
                    break;
            }
            MoveAction(4, 1292, 904, 468, icon: experienceSymbol);
            Inscription(page, "Status", JournalStatus(session), 48, 911, 1210, 68, 24, session.Progression.CanSave ? UiPalette.Muted : UiPalette.Warning);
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

        private void DrawHunt(Transform leaf, PlayerProfile profile, bool feats)
        {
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
            Color ink = UiPalette.ParchmentInk;
            Inscription(detail, "Boss", CampaignRules.BossNames[boss], 28, 20, 1259, 69, 39, ink, true);
            if (!feats)
            {
                if (unlocked) PreviewModel(detail, "Effigy", 24, 98, 620, 510, PortraitModel(boss + 1), portraits[boss + 1]);
                else
                {
                    detail.Find("Effigy")?.gameObject.SetActive(false);
                    detail.Find("EffigyPortrait")?.gameObject.SetActive(false);
                }
                Artwork(detail, "LockedCrest", 171, 210, 289, 265, guildCrest, new Color(.45f, .38f, .32f, .8f), true).gameObject.SetActive(!unlocked);
                Inscription(detail, "State", unlocked ? BossDescription(boss + 1) : CampaignRules.Requirements(boss + 1, 0), 674, 105, 600, 122, 29, ink);
                Inscription(detail, "Tallies", $"Victorias  {hunt.Victories}    ·    Derrotas  {hunt.Defeats}\nSin daño  {hunt.NoDamageWins}    ·    Sin curaciones  {hunt.NoHealingWins}",
                    674, 241, 600, 104, 29, ink);
                Inscription(detail, "BestTimes", "MARCAS POR GRUPO INICIAL", 674, 362, 600, 46, 26, ink, true);
                for (int size = 0; size < 4; size++)
                {
                    string time = hunt.BestSeconds[size] <= 0 ? "—" : $"{(int)hunt.BestSeconds[size] / 60:00}:{hunt.BestSeconds[size] % 60:00.0}";
                    Inscription(detail, "Time" + size, (size == 0 ? "1 cazador" : $"{size + 1} cazadores") + "      " + time,
                        674, 418 + size * 46, 579, 36, 28, ink);
                }
                Inscription(detail, "Rotate", unlocked ? "Arrastra para girar" : "Entrada sellada", 36, 612, 596, 35, 22, ink,
                    alignment: TextAlignmentOptions.Center);
                return;
            }

            string[] criteria =
            {
                "Completa la primera victoria apta.",
                $"Completa tres victorias aptas · {Mathf.Min(hunt.Victories, 3)} / 3.",
                $"Completa diez victorias aptas · {Mathf.Min(hunt.Victories, 10)} / 10.",
                "No bebas frascos ni recibas curación.",
                "Termina sin perder vida.",
                MasteryCriteria[boss]
            };
            for (int i = 0; i < criteria.Length; i++)
            {
                bool mastery = i == criteria.Length - 1;
                string feat = id + ":" + (mastery ? MasteryIds[boss] : AchievementIds[i]);
                bool earned = profile.Achievements.Contains(feat);
                float y = 98 + i * 80;
                var seal = Artwork(detail, "Mark" + i, 30, y + 3, 54, 55, earned ? journalCheck : journalPending, ink, true);
                if (earned && seenFeats.Add(feat)) UiSurfaceEffect.Attach(seal.rectTransform, "FeatReveal").Play(Effect.Ink, Gold);
                string reward = mastery ? "Emblema de maestría" : i == 0 ? "2 PM" : "1 PM";
                Inscription(detail, "Feat" + i, mastery ? MasteryNames[boss] : FeatNames[i], 101, y, 649, 37, 27, ink, true);
                Inscription(detail, "Criterion" + i, criteria[i], 101, y + 38, 899, 34, 23, ink);
                Inscription(detail, "Reward" + i, (earned ? "Obtenido" : "Pendiente") + " · " + reward, 891, y, 390, 42, 24, ink,
                    alignment: TextAlignmentOptions.TopRight);
            }
            Inscription(detail, "Note", "Las hazañas requieren participación apta y terminar en pie sin derribos.", 30, 599, 1250, 43, 24, ink);
        }

        private void DrawTechniques(Transform leaf, PlayerProfile profile)
        {
            int selected = hud.SelectedTechnique;
            var list = Plaque(leaf, "Techniques", 0, 0, 738, 666);
            for (int i = 0; i < techniqueGlyphs.Length; i++)
            {
                var ability = (ActiveAbility)i;
                string name = CampaignRules.AbilityName(ability);
                string id = CampaignRules.AbilityId(ability);
                bool unlocked = profile.UnlockedAbilities.Contains(id);
                bool equipped = profile.EquippedAbility == id;
                int index = i;
                var entry = Choice(list, "Technique" + i, name, 14 + i % 2 * 357, 16 + i / 2 * 156, 353, 146,
                    () => hud.BrowseTechnique(index), i == selected);
                Artwork(entry.transform, "Glyph", 14, 33, 73, 79, techniqueGlyphs[i], unlocked ? Gold : UiPalette.Muted, true);
                Inscription(entry.transform, "Label", name, 100, 18, 237, 70, 26);
                Inscription(entry.transform, "State", equipped ? "Equipada" : unlocked ? "Disponible" : "Bloqueada", 100, 95, 237, 36, 23,
                    equipped ? UiPalette.Verdigris : unlocked ? Gold : UiPalette.Muted);
            }
            var current = (ActiveAbility)selected;
            bool known = profile.UnlockedAbilities.Contains(CampaignRules.AbilityId(current));
            var detail = Plaque(leaf, "Technique", 758, 0, 954, 666);
            var symbol = Artwork(detail, "Symbol", 350, 49, 254, 226, techniqueGlyphs[selected], known ? Gold : UiPalette.Muted, true);
            Inscription(detail, "Name", CampaignRules.AbilityName(current), 31, 296, 892, 64, 40, Gold, true, TextAlignmentOptions.Center);
            Inscription(detail, "Effect", TechniqueEffect(current) + $"\nEnfriamiento base · {CampaignRules.AbilityCooldown(current):0} s",
                61, 365, 832, 118, 29, Paper, alignment: TextAlignmentOptions.Center);
            bool equippedNow = profile.EquippedAbility == CampaignRules.AbilityId(current);
            Inscription(detail, "State", known ? equippedNow ? "Equipada · E" : "Disponible en el refugio" : TechniqueRequirement(current),
                61, 500, 832, 52, 27, known ? UiPalette.Verdigris : UiPalette.Warning, alignment: TextAlignmentOptions.Center);
            if (!known) detail.Find("Demonstrate")?.gameObject.SetActive(false);
            else
            {
                var demo = Choice(detail, "Demonstrate", "Demostración", 42, 584, 302, 54, () =>
                {
                    var ability = (ActiveAbility)hud.SelectedTechnique;
                    var style = ability is ActiveAbility.Bastion or ActiveAbility.Desafio ? Effect.Frost :
                        ability is ActiveAbility.Aliento or ActiveAbility.Juramento ? Effect.Runes : Effect.Forge;
                    Flash(ref techniqueDemo, symbol.rectTransform, style, UiSurfaceEffect.Accent(style));
                });
                demo.gameObject.SetActive(true);
            }
            MoveAction(3, 1198, 790, 534, equippedNow ? "Técnica equipada" : "Equipar técnica", true, techniqueGlyphs[selected]);
        }

        private static string TechniqueEffect(ActiveAbility ability) => ability switch
        {
            ActiveAbility.Impulso => "El siguiente pesado conectado en 5 s inflige +20% de daño.",
            ActiveAbility.Aliento => "Restaura hasta 30 de resistencia. Requiere resistencia por debajo del máximo.",
            ActiveAbility.Zarpazo => "Tras una evasión válida en los últimos 2 s, potencia un golpe de espada en 4 s con +18% de daño.",
            ActiveAbility.Desafio => "En grupo, reserva la próxima secuencia durante 5 s. En solitario, reduce el coste de bloqueo un 20% durante 5 s.",
            ActiveAbility.Bastion => "+8 puntos de mitigación durante 5 s, hasta 12%. Los ataques imbloqueables mantienen su efecto.",
            ActiveAbility.Corte => "El próximo pesado conectado en 5 s añade 18 de postura base.",
            ActiveAbility.Juramento => "El primer golpe en recuperación final o ruptura durante 6 s inflige +15% de daño y postura.",
            _ => "Tras un parry válido, prepara una réplica. El siguiente golpe añade 16 de postura base."
        };

        private static string TechniqueRequirement(ActiveAbility ability) => "Bloqueada · Requiere " + CampaignRules.SealNames[ability switch
        {
            ActiveAbility.Juramento => 4, ActiveAbility.Corte => 3, ActiveAbility.Bastion or ActiveAbility.Desafio => 2,
            ActiveAbility.Aliento or ActiveAbility.Zarpazo => 1, _ => 0
        }];
    }
}
