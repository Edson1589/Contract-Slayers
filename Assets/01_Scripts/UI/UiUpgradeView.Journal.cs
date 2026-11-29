using System;
using TMPro;
using UnityEngine;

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
        private static readonly string[] AchievementIds = { "first-victory", "three-victories", "ten-victories", "no-healing", "no-damage" };


        public static string NodeAvailability(PlayerProfile profile, int node, bool canSave)
        {
            if (profile.Tree.Rank(node) >= UpgradeTreeRules.MaxRank(node)) return "COMPLETADO";
            if (!UpgradeTreeRules.Prerequisites(profile.Tree, node)) return "REQUIERE " + UpgradeTreeRules.Requirement(node);
            if (!canSave) return "GUARDADO BLOQUEADO";
            int alternative = UpgradeTreeRules.TechniqueAlternative(node);
            if (alternative >= 0 && profile.Tree.Rank(alternative) > 0) return "CAMBIO GRATUITO DISPONIBLE";
            if (UpgradeTreeRules.Spent(profile.Tree) + UpgradeTreeRules.Cost(node) > UpgradeTreeRules.ActiveCap) return "LÍMITE ACTIVO ALCANZADO";
            if (profile.AvailablePoints < UpgradeTreeRules.Cost(node)) return "PM INSUFICIENTES";
            return "LISTO PARA MEJORAR";
        }


        private string JournalStatus(TrialSession session)
        {
            string text = !session.Progression.CanSave ? "GUARDADO BLOQUEADO · " : "";
            if (session.UsingTestProfile) text += "PERFIL DE PRUEBA · ";
            return text + (string.IsNullOrEmpty(session.Progression.Message) ? "Tu progreso es personal. Los cambios confirmados se guardan en tu perfil." : session.Progression.Message);
        }

    }
}
