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
        private static readonly Color SmithWarning = new Color(.95f, .64f, .50f);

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

        private void RenderSmithCards(TrialSession session)
        {
            var profile = session.Progression.Profile;
            RenderWallet(smithWalletValues, profile);
            actionList.anchoredPosition = new Vector2(40, -126);
            actionList.sizeDelta = new Vector2(1600, 810);
            var positions = new[] { new Vector2(24, -586), new Vector2(414, -586), new Vector2(824, -586), new Vector2(1210, -586), new Vector2(1200, -720) };
            for (int i = 0; i < actionIcons.Length; i++)
            {
                var button = actionIcons[i].transform.parent.GetComponent<UnityEngine.UI.Button>();
                var rect = (RectTransform)button.transform;
                rect.anchoredPosition = positions[i]; rect.sizeDelta = new Vector2(i < 2 ? 322 : i == 4 ? 400 : 366, 60);
                actionIcons[i].sprite = i < 2 ? equipmentIcons[i] : i == 2 ? smithAshFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite : i == 3 ? equipmentIcons[0] : experienceSymbol;
                var colors = button.colors;
                colors.normalColor = i < 3 ? new Color(.44f, .20f, .23f) : new Color(.16f, .19f, .22f);
                button.colors = colors;
            }
            for (int i = 0; i < 2; i++)
            {
                var slot = (EquipmentSlot)i;
                int rank = EquipmentRules.Rank(profile, slot), next = rank + 1;
                bool maximum = rank >= EquipmentRules.MaxRank(slot);
                var card = smithCards[i];
                smithRanks[i].text = "RANGO " + rank + " / 3";
                float current = i == 0 ? (EquipmentRules.DamageMultiplier(rank) - 1) * 100 : (1 - EquipmentRules.BlockCostMultiplier(rank)) * 100;
                float upgraded = i == 0 ? (EquipmentRules.DamageMultiplier(Mathf.Min(next, 3)) - 1) * 100 : (1 - EquipmentRules.BlockCostMultiplier(Mathf.Min(next, 3))) * 100;
                smithBonuses[i].text = (i == 0 ? "+" : "−") + $"{current:0}%";
                card.Next.text = maximum ? "Has alcanzado el máximo de esta ranura." : "SIGUIENTE RANGO\n" + (i == 0 ? "+" : "−") + $"{upgraded:0}% " + (i == 0 ? "daño base" : "coste de bloqueo");
                card.CostCoins.text = maximum ? "COMPLETO" : EquipmentRules.Coins(next) + " MONEDAS";
                card.CostFragments.text = maximum ? "—" : next + (next == 1 ? " FRAGMENTO" : " FRAGMENTOS");
                card.CostCoins.color = maximum || profile.Coins >= EquipmentRules.Coins(next) ? Paper : SmithWarning;
                card.CostFragments.color = maximum || profile.GuildFragments >= next ? Paper : SmithWarning;
                card.Availability.text = SmithAvailability(profile, slot, session.Progression.CanSave);
                card.Availability.color = maximum || EquipmentRules.CanBuy(profile, slot) && session.Progression.CanSave ? Gold : SmithWarning;
                for (int pip = 0; pip < card.Ranks.Length; pip++) card.Ranks[pip].color = pip < rank ? Gold : new Color(.25f, .28f, .31f);
                SetSmithButton(i, maximum ? "RANGO MÁXIMO" : "Mejorar a rango " + next);
            }
            bool recipe = profile.Recipes.Contains(CampaignRules.BossIds[0]);
            smithAshFrame.transform.Find("RecipeLock").gameObject.SetActive(!recipe);
            smithRecipeState.text = profile.AshSwordOwned ? "FABRICADA" : recipe ? "RECETA DESBLOQUEADA" : "RECETA BLOQUEADA";
            smithRecipeState.color = recipe ? Gold : SmithWarning;
            smithGuildState.text = profile.AshSwordEquipped ? "DISPONIBLE · CAMBIO GRATUITO" : "EQUIPADA";
            smithAshState.text = !profile.AshSwordOwned ? "POR FABRICAR" : profile.AshSwordEquipped ? "EQUIPADA" : "EN TU EQUIPO";
            smithGuildFrame.color = profile.AshSwordEquipped ? new Color(.23f, .26f, .29f) : Gold;
            smithAshFrame.color = profile.AshSwordEquipped ? Gold : new Color(.23f, .26f, .29f);
            smithCraftCoins.text = profile.AshSwordOwned ? "PAGO ÚNICO" : "140 MONEDAS";
            smithCraftIron.text = profile.AshSwordOwned ? "YA FABRICADA" : "2 HIERROS DE CENIZA";
            smithCraftCoins.color = profile.AshSwordOwned || profile.Coins >= 140 ? Paper : SmithWarning;
            smithCraftIron.color = profile.AshSwordOwned || profile.Iron >= 2 ? Paper : SmithWarning;
            smithRecipeHint.text = !recipe ? "Vence al Guardián de Ceniza para obtener esta receta." : profile.AshSwordOwned ?
                "Puedes alternar ambas espadas gratis. El rango de la ranura se conserva." :
                profile.Coins < 140 || profile.Iron < 2 ? "Reúne 140 monedas y 2 Hierros de ceniza. La fabricación se paga una sola vez." : "Recursos reunidos. Fabrica la variante y luego equípala.";
            SetSmithButton(2, profile.AshSwordOwned ? "YA FABRICADA" : !recipe ? "RECETA BLOQUEADA" : "Fabricar espada");
            SetSmithButton(3, profile.AshSwordEquipped ? "Equipar espada del gremio" : "Equipar espada de ceniza");
            SetSmithButton(4, "Registro y árbol de PM");
            smithCharges.text = "EL RANGO PERTENECE A LA RANURA · CAMBIAR DE ESPADA NO LO REINICIA";
            smithMessage.text = (session.Progression.CanSave ? "" : "GUARDADO BLOQUEADO · ") +
                (string.IsNullOrEmpty(session.Progression.Message) ? "Cada compra confirmada guarda tu progreso." : session.Progression.Message);
            if (session.UsingTestProfile) smithMessage.text = "PERFIL DE PRUEBA · " + smithMessage.text;
            for (int i = 0; i < actionIcons.Length; i++)
            {
                var feedback = actionIcons[i].transform.parent.GetComponent<UiControlFeedback>();
                if (feedback != null) feedback.BlockedMessage = !session.Progression.CanSave ? smithMessage.text :
                    i < 2 ? SmithAvailability(profile, (EquipmentSlot)i, true) : smithRecipeHint.text;
            }
        }

        private void SetSmithButton(int index, string caption) => actionIcons[index].transform.parent.GetComponentInChildren<TMP_Text>().text = caption;
    }
}
