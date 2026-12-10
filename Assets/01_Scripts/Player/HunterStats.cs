using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContractSlayers
{
    public enum HunterTechnique { None, Impulso, Aliento, BrasaVital, Zarpazo, Bastion, PasoEspectral, Corte, Juramento }

    public static class TechniqueRules
    {
        // The two renamed techniques keep their original save IDs.
        private static readonly string[] Ids = { "", "impulso", "aliento", "replica-de-ceniza", "zarpazo-de-brezal",
            "bastion-del-monolito", "desafio", "corte-de-la-cripta", "juramento-de-la-ruina" };
        private static readonly string[] Names = { "Sin técnica", "Impulso", "Aliento", "Brasa Vital", "Zarpazo del Brezal",
            "Bastión del Monolito", "Paso Espectral", "Corte de la Cripta", "Juramento de la Ruina" };
        public static IReadOnlyList<HunterTechnique> Available { get; } = Array.AsReadOnly(new[]
        {
            HunterTechnique.Impulso, HunterTechnique.Aliento, HunterTechnique.BrasaVital, HunterTechnique.Zarpazo,
            HunterTechnique.Bastion, HunterTechnique.PasoEspectral, HunterTechnique.Corte, HunterTechnique.Juramento
        });

        public static bool Valid(HunterTechnique technique) => (uint)technique < Ids.Length;
        public static bool ValidId(string id) => Array.IndexOf(Ids, id) >= 0;
        public static string Id(HunterTechnique technique) => Valid(technique) ? Ids[(int)technique] : null;
        public static string Name(HunterTechnique technique) => Names[Valid(technique) ? (int)technique : 0];
        public static HunterTechnique FromId(string id) => (HunterTechnique)Math.Max(0, Array.IndexOf(Ids, id));
    }

    public enum TechniqueStat
    {
        Damage, LowHealthDamage, Posture, Health, Stamina, MoveSpeed, AttackSpeed, AttackCost,
        DamageTaken, BlockCost, DodgeInvulnerability, DodgeCost, StaminaRegeneration, Healing
    }

    [Serializable]
    public struct TechniqueEffect
    {
        public TechniqueStat Stat;
        [Range(-1, 1)] public float Delta;

        public bool IsBenefit => (Delta < 0) == (Stat is TechniqueStat.AttackCost or TechniqueStat.BlockCost or
            TechniqueStat.DodgeCost or TechniqueStat.DamageTaken);

        public float Multiplier(TreeAllocation tree)
        {
            float scale = IsBenefit
                ? 1 + UpgradeTreeRules.TechniqueAdjustment * tree.Rank(UpgradeTreeRules.TechniquePower)
                : 1 - UpgradeTreeRules.TechniqueAdjustment * tree.Rank(UpgradeTreeRules.TechniqueBalance);
            float maximum = Stat is TechniqueStat.Health or TechniqueStat.Stamina ? 2.25f :
                Stat is TechniqueStat.DodgeInvulnerability or TechniqueStat.AttackSpeed ? 1.35f : 1.65f;
            return Mathf.Clamp(1 + Delta * scale, .50f, maximum);
        }
    }

    [Serializable]
    public sealed class TechniqueDefinition
    {
        public HunterTechnique Technique;
        [TextArea] public string Description;
        [Range(0, 1)] public float LowHealthThreshold;
        public TechniqueEffect[] Effects = Array.Empty<TechniqueEffect>();

        public float Multiplier(TechniqueStat stat, TreeAllocation tree)
        {
            foreach (var effect in Effects)
                if (effect.Stat == stat) return effect.Multiplier(tree);
            return 1;
        }
    }

    public readonly struct HunterStats
    {
        private readonly HunterDefinition definition;
        private readonly TreeAllocation tree;
        private readonly TechniqueDefinition technique;

        public HunterStats(HunterDefinition definition, TreeAllocation tree, HunterTechnique technique)
        {
            this.definition = definition;
            this.tree = tree;
            this.technique = definition.GetTechnique(technique);
        }

        public float Modifier(TechniqueStat stat) => technique?.Multiplier(stat, tree) ?? 1;
        public float MaxHealth => definition.MaxHealth * (1 + Mathf.Min(.12f, .06f * tree.Rank(5))) * Modifier(TechniqueStat.Health);
        public float MaxStamina => UpgradeTreeRules.MaxStamina(definition.MaxStamina, tree) * Modifier(TechniqueStat.Stamina);
        public float StaminaRegeneration => definition.StaminaRegeneration * (1 + .06f * tree.Rank(12)) * Modifier(TechniqueStat.StaminaRegeneration);
        public float MoveSpeed(int boots, bool ruin) => UpgradeTreeRules.Speed(tree, boots, ruin) * Modifier(TechniqueStat.MoveSpeed);
        public float AttackSpeed => Modifier(TechniqueStat.AttackSpeed);

        public float SwordDamage(int sword, HunterAction action, bool reactive, bool ash, bool parry, bool heath, float healthFraction)
        {
            float techniqueDamage = technique != null && healthFraction < technique.LowHealthThreshold
                ? Modifier(TechniqueStat.LowHealthDamage) : Modifier(TechniqueStat.Damage);
            return UpgradeTreeRules.Damage(tree, sword, action, reactive, ash, parry, heath) * techniqueDamage;
        }

        public float SwordPosture(float basis, bool heavy, bool crypt, bool finalRecovery, int gauntlets) =>
            UpgradeTreeRules.Posture(tree, basis, heavy, crypt, finalRecovery, gauntlets) * Modifier(TechniqueStat.Posture);

        public float ParryPosture(float basis) => basis * (1 + Mathf.Min(.35f, .12f * tree.Rank(9))) * Modifier(TechniqueStat.Posture);

        public float BlockCost(int shield, bool monolith, bool wave) =>
            UpgradeTreeRules.Block(tree, shield, monolith, wave) * Modifier(TechniqueStat.BlockCost);

        public float Mitigation(int armor, bool ruinArea) => Mathf.Clamp(1 -
            (1 - UpgradeTreeRules.Mitigation(tree, armor, ruinArea)) * Modifier(TechniqueStat.DamageTaken), 0, CombatRules.MaxMitigation);

        public float AttackCost(float basis) => basis * Modifier(TechniqueStat.AttackCost);
        public float DodgeCost(float basis, bool heath) =>
            basis * UpgradeTreeRules.DodgeCostMultiplier(tree, heath) * Modifier(TechniqueStat.DodgeCost);
        public float DodgeInvulnerability(CombatDefinition combat) => combat.Dodge.Active * Modifier(TechniqueStat.DodgeInvulnerability);
        public int DodgeInvulnerabilityEnd(CombatDefinition combat, float delta) =>
            CombatRules.Ticks(combat.Dodge.Windup, delta) + CombatRules.Ticks(DodgeInvulnerability(combat), delta);

        public ActionTicks DodgeTiming(CombatDefinition combat, float delta)
        {
            var authored = new ActionTicks(combat.Dodge, delta);
            // Keep the original dash distance and leave the full vulnerable recovery after the extended window.
            int extension = Mathf.Max(0, DodgeInvulnerabilityEnd(combat, delta) - authored.ImpactEnd);
            return new ActionTicks(combat.Dodge, delta, extraRecovery: extension);
        }
        public float FlaskFraction(int rank) => UpgradeTreeRules.FlaskFraction(rank) * Modifier(TechniqueStat.Healing);

        public static float ActionRefund(float paid, float restored, float requested) =>
            Mathf.Clamp(requested, 0, Mathf.Max(0, paid * .8f - restored));
    }
}
