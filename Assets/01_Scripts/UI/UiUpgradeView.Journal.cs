using System;
using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        [Serializable] public sealed class JournalChoice
        {
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.Image Frame, Icon, Lock;
            public TMP_Text Caption, State;
        }
        [Serializable] public sealed class TreeNodeView
        {
            public JournalChoice Choice;
            public TMP_Text Rank;
            public UnityEngine.UI.Image[] Pips;
        }
        [Serializable] public sealed class JournalAchievement
        {
            public UnityEngine.UI.Image Mark;
            public TMP_Text State;
        }

        [SerializeField] private GameObject recordPanel, treePanel;
        [SerializeField] private JournalChoice[] recordBosses, recordTechniques;
        [SerializeField] private TreeNodeView[] treeNodes;
        [SerializeField] private TMP_Text[] recordSummary, recordStats, recordTimes, recordMaterials, treeSummary, treeBranches;
        [SerializeField] private JournalAchievement[] recordAchievements;
        [SerializeField] private UnityEngine.UI.Image recordPortrait, recordSeal, techniqueIcon, treeDetailIcon;
        [SerializeField] private TMP_Text recordName, recordSealText, recordStatus, recordIdentity;
        [SerializeField] private TMP_Text techniqueName, techniqueDescription, techniqueState;
        [SerializeField] private TMP_Text treeDetailName, treeDetailBranch, treeDetailEffect, treeDetailRank, treeDetailRequirement, treeDetailState, treeStatus;
        [SerializeField] private Sprite journalCheck, journalPending;
        private static readonly Color JournalMuted = new Color(.64f, .69f, .71f);
        private static readonly Color JournalLocked = new Color(.25f, .29f, .31f);
        private static readonly string[] AchievementIds = { "first-victory", "three-victories", "ten-victories", "no-healing", "no-damage" };

        private void BindJournalControls()
        {
            if (treeNodes == null) return;
            for (int i = 0; i < treeNodes.Length; i++)
            {
                int node = i;
                treeNodes[i].Choice.Button.onClick.AddListener(() => hud.BrowseTreeNode(node));
            }
            for (int i = 0; i < recordBosses.Length; i++)
            {
                int boss = i + 1;
                recordBosses[i].Button.onClick.AddListener(() => hud.BrowseRecordBoss(boss));
            }
            for (int i = 0; i < recordTechniques.Length; i++)
            {
                int technique = i;
                recordTechniques[i].Button.onClick.AddListener(() => hud.BrowseTechnique(technique));
            }
        }

        public static string NodeAvailability(PlayerProfile profile, int node, bool canSave)
        {
            if (profile.Tree.Rank(node) >= UpgradeTreeRules.MaxRank(node)) return "COMPLETADO";
            if (!UpgradeTreeRules.Prerequisites(profile.Tree, node)) return "REQUIERE " + UpgradeTreeRules.Requirement(node);
            if (!canSave) return "GUARDADO BLOQUEADO";
            if (UpgradeTreeRules.Spent(profile.Tree) + UpgradeTreeRules.Cost(node) > UpgradeTreeRules.ActiveCap) return "LÍMITE ACTIVO ALCANZADO";
            if (profile.AvailablePoints < UpgradeTreeRules.Cost(node)) return "PM INSUFICIENTES";
            return "LISTO PARA MEJORAR";
        }

        private void RenderJournal(ExpeditionScreen screen, TrialSession session)
        {
            if (hud == null) hud = GetComponent<ExpeditionHud>();
            actionList.anchorMin = actionList.anchorMax = actionList.pivot = new Vector2(0, 1);
            actionList.anchoredPosition = new Vector2(40, -140);
            actionList.sizeDelta = new Vector2(1600, 890);
            if (screen == ExpeditionScreen.Attributes) RenderTree(session);
            else RenderRecord(session);
        }

        private string JournalStatus(TrialSession session)
        {
            string text = !session.Progression.CanSave ? "GUARDADO BLOQUEADO · " : "";
            if (session.UsingTestProfile) text += "PERFIL DE PRUEBA · ";
            return text + (string.IsNullOrEmpty(session.Progression.Message) ? "Tu progreso es personal. Los cambios confirmados se guardan en tu perfil." : session.Progression.Message);
        }

        private void JournalAction(int index, float x, float y, float width, string caption, Sprite icon)
        {
            var button = actionIcons[index].transform.parent.GetComponent<UnityEngine.UI.Button>();
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, 52);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.text = caption; label.font = description.font;
            label.fontSize = label.fontSizeMax = 22; label.fontSizeMin = 18;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = button.interactable ? description.color : JournalMuted;
            actionIcons[index].sprite = icon;
            actionIcons[index].color = button.interactable ? Gold : JournalLocked;
            button.colors = UiPalette.ButtonColors(index == 2);
        }

        private void RenderTree(TrialSession session)
        {
            var profile = session.Progression.Profile;
            int selected = hud.SelectedTreeNode, spent = UpgradeTreeRules.Spent(profile.Tree);
            treeSummary[0].text = profile.AvailablePoints.ToString();
            treeSummary[1].text = profile.CreditedPm.ToString();
            treeSummary[2].text = spent + " / " + UpgradeTreeRules.ActiveCap;
            for (int branch = 0; branch < 4; branch++)
            {
                int sum = 0;
                for (int i = branch * 5; i < branch * 5 + 5; i++) sum += profile.Tree.Rank(i) * UpgradeTreeRules.Cost(i);
                treeBranches[branch].text = sum + " / 12 PM";
            }
            for (int i = 0; i < treeNodes.Length; i++)
            {
                var node = treeNodes[i]; int rank = profile.Tree.Rank(i);
                bool open = UpgradeTreeRules.Prerequisites(profile.Tree, i), full = rank == UpgradeTreeRules.MaxRank(i);
                node.Choice.Frame.color = i == selected ? Gold : rank > 0 ? new Color(.40f, .52f, .45f) : JournalLocked;
                node.Choice.Icon.color = rank > 0 || i == selected ? Gold : open ? Paper : JournalMuted;
                node.Choice.Lock.gameObject.SetActive(!open);
                node.Choice.State.text = full ? "COMPLETO" : UpgradeTreeRules.Cost(i) + " PM / RANGO";
                node.Rank.text = "R" + rank + " / " + UpgradeTreeRules.MaxRank(i);
                for (int pip = 0; pip < node.Pips.Length; pip++) node.Pips[pip].color = pip < rank ? Gold : JournalLocked;
                node.Choice.Button.interactable = true; // Locked nodes remain inspectable; only confirmation spends PM.
            }
            var choice = treeNodes[selected].Choice;
            int next = profile.Tree.Rank(selected) + 1;
            bool maximum = next > UpgradeTreeRules.MaxRank(selected);
            treeDetailIcon.sprite = choice.Icon.sprite;
            if (viewedNode != selected)
            {
                viewedNode = selected;
                Flash(ref treeEffect, treeDetailIcon.rectTransform, Effect.Pulse, UiSurfaceEffect.Accent(Effect.Runes));
            }
            treeDetailBranch.text = UpgradeTreeRules.Branches[selected / 5].ToUpperInvariant() + "  /  " + UpgradeTreeRules.Ids[selected];
            treeDetailName.text = UpgradeTreeRules.Names[selected];
            treeDetailEffect.text = UpgradeTreeRules.Effects[selected] + "\n<color=#A5ADB5>por rango</color>";
            treeDetailRank.text = "RANGO ACTUAL  " + profile.Tree.Rank(selected) + " / " + UpgradeTreeRules.MaxRank(selected) +
                (maximum ? "\nMejora completa" : "\nSIGUIENTE RANGO  " + next + "  ·  " + UpgradeTreeRules.Cost(selected) + " PM");
            treeDetailRequirement.text = "REQUISITOS\n" + UpgradeTreeRules.Requirement(selected);
            treeDetailState.text = NodeAvailability(profile, selected, session.Progression.CanSave);
            treeDetailState.color = treeDetailState.text == "LISTO PARA MEJORAR" || maximum ? Gold : SmithWarning;
            treeStatus.text = hud.ConfirmingTreeReset ? "¿Reasignar todos los PM? Se devuelve la inversión completa. Confirma de nuevo para guardar." : JournalStatus(session);
            JournalAction(0, 1164, -590, 190, "Anterior", equipmentIcons[3]);
            JournalAction(1, 1366, -590, 190, "Siguiente", equipmentIcons[3]);
            JournalAction(2, 1164, -654, 392, maximum ? "Rango máximo" : "Mejorar a R" + next + " · " + UpgradeTreeRules.Cost(selected) + " PM", choice.Icon.sprite);
            JournalAction(3, 1164, -718, 392, hud.ConfirmingTreeReset ? "Confirmar reinicio gratuito" : "Reasignar PM · gratis", journalPending);
            JournalAction(4, 1140, -814, 440, "Volver al registro", experienceSymbol);
            actionIcons[3].transform.parent.GetComponent<UiControlFeedback>().BlockedMessage = treeStatus.text;
            actionIcons[2].transform.parent.GetComponent<UiControlFeedback>().BlockedMessage = treeDetailState.text;
        }

        private void RenderRecord(TrialSession session)
        {
            var profile = session.Progression.Profile;
            int boss = hud.SelectedRecordBoss - 1, technique = hud.SelectedTechnique;
            string id = CampaignRules.BossIds[boss];
            var hunt = profile.Hunts.Find(h => h.BossId == id) ?? new HuntRecord();
            recordSummary[0].text = profile.AvailablePoints + " <size=20>/ " + profile.CreditedPm + "</size>";
            recordSummary[1].text = profile.Seals.Count + " <size=20>/ 5</size>";
            recordSummary[2].text = profile.Coins.ToString(); recordSummary[3].text = profile.GuildFragments.ToString();
            recordPortrait.sprite = portraits[boss + 1];
            if (viewedBoss != boss)
            {
                viewedBoss = boss;
                Flash(ref recordEffect, recordPortrait.rectTransform, Effect.Shine, Paper);
            }
            recordName.text = CampaignRules.BossNames[boss];
            bool sealedBoss = profile.Seals.Contains(id);
            recordSeal.color = sealedBoss ? Gold : JournalLocked;
            recordSealText.text = sealedBoss ? CampaignRules.SealNames[boss] : "SELLO PENDIENTE";
            for (int i = 0; i < recordBosses.Length; i++)
            {
                var tab = recordBosses[i];
                tab.Frame.color = i == boss ? Gold : JournalLocked;
                tab.Lock.gameObject.SetActive(!CampaignRules.Eligible(profile, CampaignRules.ContractId(i + 1, 0)));
            }
            int[] stats = { hunt.Victories, hunt.Defeats, hunt.NoDamageWins, hunt.NoHealingWins };
            for (int i = 0; i < stats.Length; i++) recordStats[i].text = stats[i].ToString();
            for (int i = 0; i < AchievementIds.Length; i++)
            {
                bool earned = profile.Achievements.Contains(id + ":" + AchievementIds[i]);
                recordAchievements[i].Mark.sprite = earned ? journalCheck : journalPending;
                recordAchievements[i].Mark.color = earned ? Gold : JournalMuted;
                recordAchievements[i].State.text = earned ? "OBTENIDO" : i < 3 ? Mathf.Min(hunt.Victories, i == 0 ? 1 : i == 1 ? 3 : 10) + " / " + (i == 0 ? 1 : i == 1 ? 3 : 10) : "PENDIENTE";
                recordAchievements[i].State.color = earned ? Gold : JournalMuted;
            }
            string[] identityIds = { "perfect-guard", "trajectory-hunter", "between-waves", "crypt-step", "siege-end" };
            string[] identityNames = { "GUARDIA PERFECTA", "CAZADOR DE TRAYECTORIAS", "ENTRE LAS ONDAS", "PASO DE CRIPTA", "FIN DEL ASEDIO" };
            string[] identityHints = { "2 estocadas desviadas", "2 contraataques tras cargas distintas", "2 pulsos, misma secuencia, 2 esquivas", "Evadir descendente y golpear tras su barrido", "Golpear tras ambas cadenas de fase 3" };
            bool identity = profile.Achievements.Contains(id + ":" + identityIds[boss]);
            recordIdentity.text = identityNames[boss] + " · " + (identity ? "OBTENIDO" : "PENDIENTE") +
                "\n" + identityHints[boss] + " · victoria apta · 0 PM";
            for (int i = 0; i < 4; i++) recordTimes[i].text = hunt.BestSeconds[i] > 0 ?
                ((int)hunt.BestSeconds[i] / 60).ToString("00") + ":" + (hunt.BestSeconds[i] % 60).ToString("00.0") : "—";
            int[] materials = { profile.Iron, profile.Fangs, profile.Cores, profile.CryptSteel, profile.RuinShards };
            for (int i = 0; i < materials.Length; i++) recordMaterials[i].text = materials[i].ToString();
            for (int i = 0; i < recordTechniques.Length; i++)
            {
                var tab = recordTechniques[i]; string abilityId = CampaignRules.AbilityId((ActiveAbility)i);
                tab.Frame.color = i == technique ? Gold : JournalLocked;
                tab.Lock.gameObject.SetActive(!profile.UnlockedAbilities.Contains(abilityId));
                tab.State.text = profile.EquippedAbility == abilityId ? "EQUIPADA" : profile.UnlockedAbilities.Contains(abilityId) ? "DISPONIBLE" : "BLOQUEADA";
            }
            var ability = (ActiveAbility)technique;
            bool owned = profile.UnlockedAbilities.Contains(CampaignRules.AbilityId(ability));
            techniqueIcon.sprite = recordTechniques[technique].Icon.sprite;
            if (viewedTechnique != technique)
            {
                viewedTechnique = technique;
                Flash(ref techniqueEffect, techniqueIcon.rectTransform, Effect.Pulse, owned ? Gold : JournalMuted);
            }
            techniqueName.text = CampaignRules.AbilityName(ability);
            techniqueDescription.text = ability switch
            {
                ActiveAbility.Impulso => "Siguiente pesado conectado en 5 s: +20% daño.\nEnfriamiento base: 25 s.",
                ActiveAbility.Aliento => "Restaura hasta 30 de resistencia. Requiere resistencia por debajo del máximo.\nEnfriamiento base: 30 s.",
                ActiveAbility.Zarpazo => "Requiere evasión válida en los últimos 2 s. Siguiente golpe de espada en 4 s: +18% daño. Enfriamiento: 24 s.",
                ActiveAbility.Desafio => "Grupo: reserva la próxima secuencia dentro de 5 s. Solo: coste de bloqueo ×0,80 durante 5 s. Enfriamiento: 35 s.",
                ActiveAbility.Bastion => "+8 puntos de mitigación durante 5 s, hasta 12%. No permite bloquear imbloqueables. Enfriamiento: 35 s.",
                ActiveAbility.Corte => "El próximo pesado conectado en 5 s añade 18 de postura base. Enfriamiento: 32 s.",
                ActiveAbility.Juramento => "Primer golpe en recuperación final o ruptura durante 6 s: +15% daño y postura. Enfriamiento: 40 s.",
                _ => "Tras un parry válido, prepara una réplica.\nTu siguiente golpe añade daño de postura."
            };
            techniqueState.text = !owned ? "BLOQUEADA\nObtén el sello de " + (ability == ActiveAbility.Juramento ? "Ruina." : ability == ActiveAbility.Corte ? "Cripta." : ability == ActiveAbility.Aliento || ability == ActiveAbility.Zarpazo ? "Brezal." : ability == ActiveAbility.Desafio || ability == ActiveAbility.Bastion ? "Monolito." : "Ceniza.") :
                profile.EquippedAbility == CampaignRules.AbilityId(ability) ? "EQUIPADA · E\nUna técnica activa por cazador." : "DISPONIBLE\nPuedes equiparla en el refugio.";
            techniqueState.color = owned ? Gold : SmithWarning;
            recordStatus.text = JournalStatus(session) + (profile.SupremeGuild ? " · GREMIO SUPREMO" : "") +
                (profile.ArchivedIron + (long)profile.ArchivedCores > 0 ? $"\nArchivo antiguo: {profile.ArchivedIron} hierros · {profile.ArchivedCores} núcleos. Origen sin confirmar." : "");
            JournalAction(0, 16, -716, 132, "Anterior", equipmentIcons[3]);
            JournalAction(1, 160, -716, 132, "Siguiente", equipmentIcons[3]);
            JournalAction(2, 1132, -608, 424, "Técnica siguiente", recordTechniques[technique].Icon.sprite);
            JournalAction(3, 1132, -676, 424, profile.EquippedAbility == CampaignRules.AbilityId(ability) ? "Técnica equipada" : "Equipar técnica", recordTechniques[technique].Icon.sprite);
            JournalAction(4, 1108, -814, 472, "Árbol de Puntos de Mejora", experienceSymbol);
            actionIcons[3].transform.parent.GetComponent<UiControlFeedback>().BlockedMessage = session.Progression.CanSave ? techniqueState.text : "GUARDADO BLOQUEADO";
        }
    }
}
