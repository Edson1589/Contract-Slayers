using System;
using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private static readonly Color[] BranchColors = { UiPalette.Copper, UiPalette.SteelBlue, UiPalette.Verdigris, UiPalette.Violet };
        private int selectedTreeRank = -1;

        private void DrawTree(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Attributes);
            var profile = session.Progression.Profile;
            int selected = hud.SelectedTreeNode;
            var map = Plaque(page, "Map", 48, 138, 1127, 785);
            var links = Region(map, "Connections", 0, 0, 1127, 785);
            var centers = new Vector2[UpgradeTreeRules.Ids.Length];
            for (int branch = 0; branch < BranchColors.Length; branch++)
            {
                int start = branch * 5;
                float y = 91 + branch * 188;
                Color color = BranchColors[branch];
                var seal = Artwork(map, "BranchSeal" + branch, 37, y - 40, 68, 68, guildCrest, color, true);
                seal.rectTransform.SetSiblingIndex(3);
                Inscription(map, "Branch" + branch, UpgradeTreeRules.Branches[branch], 119, y - 38, 205, 76, 26, color, true, TextAlignmentOptions.MidlineLeft);
                if (start == UpgradeTreeRules.TechniqueRhythm)
                {
                    centers[start] = new Vector2(548, y - 12);
                    centers[start + 1] = new Vector2(842, y - 12);
                    Inscription(map, "TechniqueChoice", "Elige una mejora · 2 PM · Cambio gratuito", 389, y + 56, 613, 31, 22,
                        UiPalette.Muted, alignment: TextAlignmentOptions.Center);
                    continue;
                }
                bool firstOnTop = UpgradeTreeRules.Requirement(start + 2).StartsWith(UpgradeTreeRules.Ids[start] + " ", StringComparison.Ordinal);
                centers[start] = new Vector2(394, y - 44);
                centers[start + 1] = new Vector2(394, y + 44);
                centers[start + 2] = new Vector2(680, y + (firstOnTop ? -44 : 44));
                centers[start + 3] = new Vector2(680, y + (firstOnTop ? 44 : -44));
                centers[start + 4] = new Vector2(984, y);
                Connection(links, "Entry" + branch + "A", new Vector2(314, y), centers[start], color * .64f, false);
                Connection(links, "Entry" + branch + "B", new Vector2(314, y), centers[start + 1], color * .64f, false);
                if (branch < BranchColors.Length - 1)
                    Artwork(map, "BranchDivider" + branch, 35, y + 92, 1057, 1, null, new Color(.42f, .38f, .32f, .58f));
            }
            for (int node = 0; node < centers.Length; node++)
            {
                Color branch = BranchColors[node / 5];
                string requirement = UpgradeTreeRules.Requirement(node);
                for (int parent = node / 5 * 5; parent < node; parent++)
                {
                    if (!requirement.Contains(UpgradeTreeRules.Ids[parent] + " ", StringComparison.Ordinal)) continue;
                    bool powered = UpgradeTreeRules.Prerequisites(profile.Tree, node);
                    Connection(links, "Link" + parent + "To" + node, centers[parent], centers[node],
                        powered ? branch : new Color(branch.r * .39f, branch.g * .39f, branch.b * .39f, .76f), powered);
                }
                int captured = node;
                int rank = profile.Tree.Rank(node);
                bool accessible = UpgradeTreeRules.Prerequisites(profile.Tree, node);
                bool complete = rank == UpgradeTreeRules.MaxRank(node);
                Vector2 center = centers[node];
                var button = Choice(map, "Node" + node, $"{rank}/{UpgradeTreeRules.MaxRank(node)}", center.x - 33, center.y - 34, 66, 68,
                    () => hud.BrowseTreeNode(captured), node == selected, framed: false);
                var fill = (Image)button.targetGraphic;
                fill.sprite = nodeMedallion;
                var colors = ColorBlock.defaultColorBlock;
                colors.normalColor = node == selected ? Gold : complete || rank > 0 ? branch : accessible ? Color.Lerp(branch, Paper, .24f) : UiPalette.Muted * .58f;
                colors.highlightedColor = colors.selectedColor = Paper;
                colors.pressedColor = branch;
                button.colors = colors;
                Sprite icon = accessible ? nodeGlyphs[node] : journalPending;
                Artwork(button.transform, "Glyph", 18, 11, 30, 31, icon, accessible ? Paper : UiPalette.Muted, true);
                Inscription(button.transform, "Label", $"{rank}/{UpgradeTreeRules.MaxRank(node)}", 6, 41, 54, 20, 16, Paper, alignment: TextAlignmentOptions.Center);
                Inscription(map, "Caption" + node, UpgradeTreeRules.Names[node], center.x - 96, center.y + 33, 192, 25, 20,
                    node == selected ? Gold : branch, alignment: TextAlignmentOptions.Center);
            }
            var detail = Plaque(page, "Node", 1198, 138, 562, 785);
            var iconPlate = Artwork(detail, "DetailIcon", 216, 33, 130, 128, nodeMedallion, BranchColors[selected / 5], true);
            Artwork(detail, "Glyph", 250, 60, 62, 62, nodeGlyphs[selected], Paper, true);
            int currentRank = profile.Tree.Rank(selected), maxRank = UpgradeTreeRules.MaxRank(selected);
            if (selected != viewedNode || currentRank != selectedTreeRank)
            {
                Flash(ref treeEffect, iconPlate.rectTransform, currentRank > selectedTreeRank && selected == viewedNode ? Effect.Runes : Effect.Pulse,
                    BranchColors[selected / 5]);
                viewedNode = selected;
                selectedTreeRank = currentRank;
            }
            Inscription(detail, "Name", UpgradeTreeRules.Names[selected], 27, 174, 507, 67, 35, Gold, true, TextAlignmentOptions.Center);
            int alternative = UpgradeTreeRules.TechniqueAlternative(selected);
            bool technique = alternative >= 0;
            bool switching = technique && profile.Tree.Rank(alternative) > 0;
            string effect = UpgradeTreeRules.Effects[selected] + (technique ? "" : " por rango");
            if (selected == UpgradeTreeRules.TechniquePower)
            {
                var preview = default(TreeAllocation);
                preview.Set(UpgradeTreeRules.TechniquePower, 1);
                effect = TechniqueEffect(CampaignRules.Ability(profile.EquippedAbility), preview);
            }
            Inscription(detail, "Effect", effect, 28, 246, 506, 79, 28, alignment: TextAlignmentOptions.Center);
            Inscription(detail, "Requirement", technique ? "Alternativa · " + UpgradeTreeRules.Names[alternative] :
                "Requisitos · " + UpgradeTreeRules.Requirement(selected), 28, 328, 506, 49, 26, UiPalette.Muted);
            Inscription(detail, "Rank", technique ? "2 PM · Reasignación gratuita" : $"Rango {currentRank} / {maxRank}  ·  {UpgradeTreeRules.Cost(selected)} PM por rango", 28, 380, 506, 47, 26);
            string available = NodeAvailability(profile, selected, session.Progression.CanSave);
            Inscription(detail, "State", available, 29, 434, 505, 61, 25,
                currentRank >= maxRank || available == "LISTO PARA MEJORAR" || available == "CAMBIO GRATUITO DISPONIBLE" ? UiPalette.Verdigris : UiPalette.Warning);
            MoveAction(2, 1226, 642, 506, technique ? (currentRank > 0 ? "Mejora activa" : switching ? "Cambiar a " + UpgradeTreeRules.Names[selected] : "Activar mejora · 2 PM") :
                currentRank == maxRank ? "Rango máximo" : $"Mejorar a rango {currentRank + 1}", true, nodeGlyphs[selected]);
            MoveAction(3, 1226, 713, 506, hud.ConfirmingTreeReset ? "Confirmar reasignación" : "Reasignar PM gratis", icon: experienceSymbol);
            Inscription(detail, "Budget", $"{profile.AvailablePoints} PM disponibles\n{UpgradeTreeRules.Spent(profile.Tree)} / {UpgradeTreeRules.ActiveCap} PM invertidos",
                28, 665, 503, 91, 28, Gold);
            Inscription(page, "Status", hud.ConfirmingTreeReset ? "Se devolverán todos los PM invertidos. Confirma para guardar."
                : JournalStatus(session), 49, 943, 1711, 48, 25, hud.ConfirmingTreeReset ? UiPalette.Warning : UiPalette.Muted);
        }

        private static void Connection(Transform parent, string name, Vector2 a, Vector2 b, Color color, bool powered)
        {
            Vector2 delta = b - a;
            var line = Artwork(parent, name, a.x, a.y, delta.magnitude, powered ? 5 : 2.5f, null, color);
            line.rectTransform.pivot = new Vector2(0, .5f);
            line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-delta.y, delta.x) * Mathf.Rad2Deg);
        }
    }
}
