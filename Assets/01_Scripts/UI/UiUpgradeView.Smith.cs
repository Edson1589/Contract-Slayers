using System;
using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        [Serializable] public sealed class SmithUpgradeCard
        {
            public TMP_Text Next, CostCoins, CostFragments, Availability;
            public UnityEngine.UI.Image[] Ranks;
        }

        [SerializeField] private SmithUpgradeCard[] smithCards;
        [SerializeField] private TMP_Text smithRecipeState, smithGuildState, smithAshState, smithCraftCoins, smithCraftIron, smithRecipeHint;
        [SerializeField] private UnityEngine.UI.Image smithGuildFrame, smithAshFrame;
        [SerializeField] private UnityEngine.UI.Button smithVariantNext;

        public static string SmithAvailability(PlayerProfile profile, EquipmentSlot slot, bool canSave)
        {
            int next = EquipmentRules.Rank(profile, slot) + 1;
            if (next > EquipmentRules.MaxRank(slot)) return "Mejora completa · rango máximo";
            if (!canSave) return "Guardado bloqueado · revisa el aviso inferior";
            int coins = Mathf.Max(0, EquipmentRules.Coins(next) - profile.Coins);
            int fragments = Mathf.Max(0, next - profile.GuildFragments);
            if (coins == 0 && fragments == 0) return "Recursos reunidos · listo para mejorar";
            return "Faltan " + (coins > 0 ? coins + " monedas" : "") + (coins > 0 && fragments > 0 ? " y " : "") +
                (fragments > 0 ? fragments + (fragments == 1 ? " fragmento" : " fragmentos") : "");
        }



        private static float SmithBonus(EquipmentSlot slot, int rank) => slot switch
        { EquipmentSlot.Sword => (EquipmentRules.DamageMultiplier(rank) - 1) * 100,
            EquipmentSlot.Shield => (1 - EquipmentRules.BlockCostMultiplier(rank)) * 100,
            EquipmentSlot.Armor => UpgradeTreeRules.Mitigation(default, armor: rank) * 100,
            EquipmentSlot.Boots => (UpgradeTreeRules.Speed(default, rank, false) - 1) * 100,
            EquipmentSlot.Flasks => UpgradeTreeRules.FlaskFraction(rank) * 100, _ => rank * 3 };

    }
}
