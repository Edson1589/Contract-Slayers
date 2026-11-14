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
            if (hud == null) hud = GetComponent<ExpeditionHud>();
            var profile = session.Progression.Profile;
            RenderWallet(smithWalletValues, profile);
            actionList.anchoredPosition = new Vector2(40, -140);
            actionList.sizeDelta = new Vector2(1600, 890);
            var positions = new[] { new Vector2(24, -654), new Vector2(414, -654), new Vector2(824, -654), new Vector2(1210, -654), new Vector2(1200, -816) };
            for (int i = 0; i < actionIcons.Length; i++)
            {
                var button = actionIcons[i].transform.parent.GetComponent<UnityEngine.UI.Button>();
                var rect = (RectTransform)button.transform;
                rect.anchoredPosition = positions[i]; rect.sizeDelta = new Vector2(i < 2 ? 322 : i == 4 ? 400 : 366, 52);
                actionIcons[i].sprite = i < 2 ? equipmentIcons[i] : i == 2 ? smithAshFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite : i == 3 ? equipmentIcons[0] : experienceSymbol;
                button.colors = UiPalette.ButtonColors(i < 3);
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
            bool amulet = hud.SmithAmulet;
            var materialBadge = smith.transform.Find("Wallet/Resource3");
            materialBadge.Find("Caption").GetComponent<TMP_Text>().text = amulet ? "COLMILLOS ENDURECIDOS" : "HIERROS DE CENIZA";
            materialBadge.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite = materialIcons[amulet ? 1 : 0];
            smithWalletValues[3].text = (amulet ? profile.Fangs : profile.Iron).ToString();
            bool owned = amulet ? profile.HeathAmuletOwned : profile.AshSwordOwned;
            bool equipped = amulet ? profile.HeathAmuletEquipped : profile.AshSwordEquipped;
            int material = amulet ? profile.Fangs : profile.Iron;
            string piece = amulet ? "amuleto" : "espada";
            bool recipe = profile.Recipes.Contains(CampaignRules.BossIds[amulet ? 1 : 0]);
            smith.transform.Find("VariantHeading").GetComponent<TMP_Text>().text = amulet ? "02  /  AMULETOS" : "02  /  ESPADAS";
            smithGuildFrame.transform.Find("Name").GetComponent<TMP_Text>().text = amulet ? "INSIGNIA DEL GREMIO" : "ESPADA DEL GREMIO";
            smithAshFrame.transform.Find("Name").GetComponent<TMP_Text>().text = amulet ? "AMULETO DEL BREZAL" : "ESPADA DE CENIZA";
            smithAshFrame.transform.Find("Benefit/Value").GetComponent<TMP_Text>().text = amulet ? "+8%" : "+6%";
            smithAshFrame.transform.Find("Benefit/Caption").GetComponent<TMP_Text>().text = amulet ? "Primer golpe tras evasión · 2 s" : "Primer golpe tras parry · 2 s";
            smithAshFrame.transform.Find("Tradeoff/Value").GetComponent<TMP_Text>().text = amulet ? "+5%" : "−2%";
            smithAshFrame.transform.Find("Tradeoff/Caption").GetComponent<TMP_Text>().text = amulet ? "Coste base de esquiva" : "Otros golpes de espada";
            smithAshFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite = amulet ? materialIcons[1] : recordTechniques[(int)ActiveAbility.Replica].Icon.sprite;
            smithAshFrame.transform.Find("IronIcon").GetComponent<UnityEngine.UI.Image>().sprite = materialIcons[amulet ? 1 : 0];
            smithGuildFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite = amulet ? experienceSymbol : equipmentIcons[0];
            actionIcons[2].sprite = smithAshFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite;
            actionIcons[3].sprite = smithGuildFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite;
            smithVariantNext.GetComponentInChildren<TMP_Text>(true).text = amulet ? "Ver espadas" : "Ver amuletos";
            smithAshFrame.transform.Find("RecipeLock").gameObject.SetActive(!recipe);
            smithRecipeState.text = owned ? "FABRICADA" : recipe ? "RECETA DESBLOQUEADA" : "RECETA BLOQUEADA";
            smithRecipeState.color = recipe ? Gold : SmithWarning;
            smithGuildState.text = equipped ? "DISPONIBLE · CAMBIO GRATUITO" : "EQUIPADA";
            smithAshState.text = !owned ? "POR FABRICAR" : equipped ? "EQUIPADA" : "EN TU EQUIPO";
            smithGuildFrame.color = equipped ? new Color(.23f, .26f, .29f) : Gold;
            smithAshFrame.color = equipped ? Gold : new Color(.23f, .26f, .29f);
            smithCraftCoins.text = owned ? "PAGO ÚNICO" : "140 MONEDAS";
            smithCraftIron.text = owned ? "YA FABRICADA" : amulet ? "2 COLMILLOS ENDURECIDOS" : "2 HIERROS DE CENIZA";
            smithCraftCoins.color = owned || profile.Coins >= 140 ? Paper : SmithWarning;
            smithCraftIron.color = owned || material >= 2 ? Paper : SmithWarning;
            smithRecipeHint.text = !recipe ? "Vence al " + (amulet ? "Colmillo del Brezal" : "Guardián de Ceniza") + " para obtener esta receta." : owned ?
                (amulet ? "Cambio de variante gratuito. Esta ranura no tiene rangos." : "Cambio de variante gratuito; el rango de la ranura se conserva.") :
                "Requiere 140 monedas y 2 " + (amulet ? "Colmillos endurecidos." : "Hierros de ceniza.");
            SetSmithButton(2, owned ? "YA FABRICADA" : !recipe ? "RECETA BLOQUEADA" : "Fabricar " + piece);
            SetSmithButton(3, equipped ? "Equipar pieza del gremio" : "Equipar " + piece + (amulet ? " del brezal" : " de ceniza"));
            SetSmithButton(4, "Registro y árbol de PM");
            smithCharges.text = amulet ? "UNA VARIANTE POR RANURA · CAMBIO GRATUITO · EL AMULETO NO TIENE RANGOS" : "EL RANGO PERTENECE A LA RANURA · CAMBIAR DE ESPADA NO LO REINICIA";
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
