using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private HunterTechnique lastTechniqueSelection, lastEquippedTechnique;
        private UiSurfaceEffect techniqueEffect;
        private static readonly Color BenefitColor = new Color(.57f, .85f, .66f);
        private static readonly Color PenaltyColor = new Color(1f, .62f, .57f);

        private Sprite TechniqueGlyph(HunterTechnique technique) => technique == HunterTechnique.None
            ? guildCrest : techniqueGlyphs[(int)technique - 1];

        private bool ApplyTechniqueIconShape(Image image)
        {
            bool round = image.sprite != null && techniqueGlyphs != null && Array.IndexOf(techniqueGlyphs, image.sprite) >= 0;
            if (!image.TryGetComponent<UiTechniqueIcon>(out var shape))
            {
                if (!round) return false;
                shape = image.gameObject.AddComponent<UiTechniqueIcon>();
            }
            shape.enabled = round;
            return round;
        }

        private Image TechniqueMedallion(Transform parent, string name, float x, float y, float size, HunterTechnique technique, Color rim)
        {
            Artwork(parent, name + "Frame", x, y, size, size, nodeMedallion, rim, true).gameObject.SetActive(true);
            float inset = size * .067f;
            var glyph = Artwork(parent, name, x + inset, y + inset, size - 2 * inset, size - 2 * inset,
                TechniqueGlyph(technique), Color.white, true);
            ApplyTechniqueIconShape(glyph);
            return glyph;
        }

        private void DrawTechniques(Transform leaf, TrialSession session)
        {
            var profile = session.Progression.Profile;
            var equipped = profile.EquippedTechnique;
            var selected = hud.SelectedTechnique;
            var list = Plaque(leaf, "Techniques", 0, 0, 738, 666);
            for (int i = 0; i < TechniqueRules.Available.Count; i++)
            {
                var technique = TechniqueRules.Available[i];
                string name = TechniqueRules.Name(technique);
                bool selectedCard = technique == selected, worn = technique == equipped;
                var entry = Choice(list, "Technique" + i, name, 16 + i % 2 * 357, 19 + i / 2 * 158, 348, 151,
                    () => hud.BrowseTechnique(technique), selectedCard);
                TechniqueMedallion(entry.transform, "Glyph", 10, 12, 127, technique, selectedCard ? Gold : new Color(.61f, .55f, .44f));
                Inscription(entry.transform, "Label", name, 146, 22, 190, 79, 25, selectedCard ? Gold : Paper, true,
                    TextAlignmentOptions.MidlineLeft);
                Inscription(entry.transform, "State", worn ? "Equipada" : "", 146, 106, 190, 28, 21, BenefitColor);
                Artwork(entry.transform, "EquippedMark", 146, 138, 32, 2, null, BenefitColor).gameObject.SetActive(worn);
            }

            var template = session.HunterTemplate;
            var definition = template.Definition.GetTechnique(selected);
            var currentDefinition = template.Definition.GetTechnique(equipped);
            var detail = Plaque(leaf, "Technique", 758, 0, 954, 666);
            var symbol = TechniqueMedallion(detail, "Symbol", 22, 22, 147, selected, Gold);
            Inscription(detail, "Name", TechniqueRules.Name(selected), 190, 28, 734, 55, 39, Gold, true);
            Inscription(detail, "Description", definition.Description, 190, 91, 729, 74, 26);
            if (lastTechniqueSelection != selected || lastEquippedTechnique != equipped)
            {
                Flash(ref techniqueEffect, symbol.rectTransform, lastEquippedTechnique != equipped ? Effect.Runes : Effect.Shine, Gold);
                lastTechniqueSelection = selected;
                lastEquippedTechnique = equipped;
            }

            DrawTechniqueEffects(Plaque(detail, "Benefits", 24, 183, 480, 152), "Beneficios", definition, profile.Tree, true);
            DrawTechniqueEffects(Plaque(detail, "Penalties", 519, 183, 411, 152), "Penalizaciones", definition, profile.Tree, false);
            bool power = profile.Tree.Rank(UpgradeTreeRules.TechniquePower) > 0;
            bool balance = profile.Tree.Rank(UpgradeTreeRules.TechniqueBalance) > 0;
            if (power || balance)
            {
                int node = power ? UpgradeTreeRules.TechniquePower : UpgradeTreeRules.TechniqueBalance;
                Inscription(detail, "Specialization", UpgradeTreeRules.Names[node] + " · " + UpgradeTreeRules.Effects[node],
                    25, 344, 899, 35, 22, Gold).gameObject.SetActive(true);
            }
            else detail.Find("Specialization")?.gameObject.SetActive(false);

            var current = new HunterStats(template.Definition, profile.Tree, equipped);
            var preview = new HunterStats(template.Definition, profile.Tree, selected);
            DrawTechniqueComparison(detail, profile, template, definition, currentDefinition, current, preview);

            MoveAction(2, 48, 894, 359, icon: guildCrest);
            MoveAction(3, 806, 894, 460, equipped == selected ? "Técnica equipada" : "Equipar técnica", true, TechniqueGlyph(selected));
        }

        private void DrawTechniqueEffects(Transform panel, string title, TechniqueDefinition definition, TreeAllocation tree, bool benefits)
        {
            float width = ((RectTransform)panel).rect.width - 30;
            Color color = benefits ? BenefitColor : PenaltyColor;
            Inscription(panel, "Heading", title, 15, 14, width, 32, 25, color, true);
            string lines = string.Join("\n", definition.Effects.Where(effect => effect.IsBenefit == benefits).Select(effect =>
                $"{(effect.Multiplier(tree) - 1) * 100:+0.##;−0.##;0} % {TechniqueStatName(effect.Stat, definition.LowHealthThreshold)}"));
            Inscription(panel, "Effects", lines, 15, 51, width, 88, 23, color);
        }

        private void DrawTechniqueComparison(Transform detail, PlayerProfile profile, HunterController template,
            TechniqueDefinition definition, TechniqueDefinition currentDefinition, HunterStats current, HunterStats preview)
        {
            var table = Plaque(detail, "Comparison", 24, 389, 906, 253);
            Inscription(table, "Heading", "ESTADÍSTICA", 15, 9, 440, 30, 22, Gold, true);
            Inscription(table, "Current", "Actual", 489, 9, 175, 30, 22, Gold, true, TextAlignmentOptions.Center);
            Inscription(table, "Result", "Con esta técnica", 693, 9, 197, 30, 22, Gold, true, TextAlignmentOptions.Center);
            var stats = (currentDefinition?.Effects ?? Array.Empty<TechniqueEffect>()).Concat(definition.Effects)
                .Select(effect => effect.Stat).Distinct().OrderBy(stat => stat).ToArray();
            for (int i = 0; i < 6; i++)
            {
                if (i >= stats.Length)
                {
                    table.Find("Stat" + i)?.gameObject.SetActive(false);
                    continue;
                }
                var stat = stats[i];
                var row = Region(table, "Stat" + i, 12, 42 + 33 * i, 881, 31);
                row.gameObject.SetActive(true);
                Artwork(row, "Ink", 0, 0, 881, 31, null, new Color(1, .85f, .63f, i % 2 == 0 ? .06f : .02f));
                float threshold = Mathf.Max(definition.LowHealthThreshold, currentDefinition?.LowHealthThreshold ?? 0);
                Inscription(row, "Label", TechniqueStatName(stat, threshold), 6, 1, 460, 29, 22, Paper);
                Inscription(row, "Before", TechniqueValue(stat, current, template, profile), 476, 1, 175, 29, 22, Paper,
                    alignment: TextAlignmentOptions.Center);
                Inscription(row, "After", TechniqueValue(stat, preview, template, profile), 680, 1, 197, 29, 22, Gold,
                    alignment: TextAlignmentOptions.Center);
            }
        }

        private static string TechniqueStatName(TechniqueStat stat, float threshold) => stat switch
        {
            TechniqueStat.Damage => "Daño ligero / pesado",
            TechniqueStat.LowHealthDamage => $"Daño total con menos del {threshold * 100:0.#} % de vida",
            TechniqueStat.Posture => "Daño de postura",
            TechniqueStat.Health => "Vida máxima",
            TechniqueStat.Stamina => "Resistencia máxima",
            TechniqueStat.MoveSpeed => "Velocidad de movimiento",
            TechniqueStat.AttackSpeed => "Velocidad de ataque",
            TechniqueStat.AttackCost => "Consumo al atacar",
            TechniqueStat.DamageTaken => "Daño recibido",
            TechniqueStat.BlockCost => "Consumo al bloquear",
            TechniqueStat.DodgeInvulnerability => "Invulnerabilidad de esquiva",
            TechniqueStat.DodgeCost => "Consumo al esquivar",
            TechniqueStat.StaminaRegeneration => "Regeneración de resistencia",
            _ => "Efectividad de curación"
        };

        private static string TechniqueValue(TechniqueStat stat, HunterStats stats, HunterController template, PlayerProfile profile)
        {
            var combat = template.Combat;
            var light = combat.LightAttacks[0];
            var heavy = combat.HeavyAttack;
            if (stat is TechniqueStat.Damage or TechniqueStat.LowHealthDamage)
            {
                float life = stat == TechniqueStat.LowHealthDamage ? 0 : 1;
                float lightDamage = light.Damage * stats.SwordDamage(profile.SwordRank, HunterAction.Light1,
                    false, profile.AshSwordEquipped, false, profile.HeathAmuletEquipped, life);
                float heavyDamage = heavy.Damage * stats.SwordDamage(profile.SwordRank, HunterAction.Heavy,
                    false, profile.AshSwordEquipped, false, profile.HeathAmuletEquipped, life);
                return $"{CombatRules.RoundApplied(lightDamage):0} / {CombatRules.RoundApplied(heavyDamage):0}";
            }
            return stat switch
            {
                TechniqueStat.Health => $"{stats.MaxHealth:0.#}",
                TechniqueStat.Stamina => $"{stats.MaxStamina:0.#}",
                TechniqueStat.Posture => $"{stats.SwordPosture(light.PostureContribution, false, false, false, 0):0.#} / " +
                    $"{stats.SwordPosture(heavy.PostureContribution, true, profile.CryptGauntletsEquipped, false, profile.GauntletsRank):0.#}",
                TechniqueStat.MoveSpeed => $"{template.Definition.WalkSpeed * stats.MoveSpeed(profile.BootsRank, profile.RuinArmorEquipped):0.##} m/s",
                TechniqueStat.AttackSpeed => $"{stats.AttackSpeed * 100:0.##} %",
                TechniqueStat.AttackCost => $"{stats.AttackCost(light.StaminaCost):0.##} / {stats.AttackCost(heavy.StaminaCost):0.##}",
                TechniqueStat.DamageTaken => $"{(1 - stats.Mitigation(profile.ArmorRank, false)) * 100:0.##} %",
                TechniqueStat.BlockCost => $"{stats.BlockCost(profile.ShieldRank, profile.MonolithShieldEquipped, false) * 100:0.##} %",
                TechniqueStat.DodgeInvulnerability => $"{stats.DodgeInvulnerability(combat):0.###} s",
                TechniqueStat.DodgeCost => $"{stats.DodgeCost(combat.DodgeCost, profile.HeathAmuletEquipped):0.##}",
                TechniqueStat.StaminaRegeneration => $"{stats.StaminaRegeneration:0.##}/s",
                _ => $"{stats.FlaskFraction(profile.FlaskRank) * 100:0.##} % / frasco"
            };
        }
    }
}
