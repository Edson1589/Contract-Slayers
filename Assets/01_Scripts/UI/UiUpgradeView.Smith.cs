using System;
using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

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
                var slot = EquipmentRules.SmithSlot(hud.SmithVariant, i);
                int limit = EquipmentRules.MaxRank(slot);
                int rank = EquipmentRules.Rank(profile, slot), next = rank + 1;
                bool maximum = rank >= EquipmentRules.MaxRank(slot);
                var card = smithCards[i];
                smithRanks[i].text = "RANGO " + rank + " / " + limit;
                var cardRoot = smith.transform.Find("Equipment" + i);
                cardRoot.Find("Name").GetComponent<TMP_Text>().text = EquipmentRules.SlotName(slot).ToUpperInvariant();
                string effect = slot switch { EquipmentSlot.Sword => "DAÑO BASE DE ESPADA", EquipmentSlot.Shield => "COSTE DE BLOQUEO",
                    EquipmentSlot.Gauntlets => "POSTURA DE PESADOS", EquipmentSlot.Armor => "MITIGACIÓN GENERAL", EquipmentSlot.Boots => "VELOCIDAD BASE", _ => "CURACIÓN · TRES CARGAS" };
                cardRoot.Find("Effect").GetComponent<TMP_Text>().text = effect;
                var icon = slot == EquipmentSlot.Flasks ? equipmentIcons[2] : slot == EquipmentSlot.Boots ? abilityIcons[(int)ActiveAbility.Aliento] : equipmentIcons[slot == EquipmentSlot.Shield || slot == EquipmentSlot.Armor ? 1 : 0];
                cardRoot.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite = icon; actionIcons[i].sprite = icon;
                float current = SmithBonus(slot, rank), upgraded = SmithBonus(slot, Mathf.Min(next, limit));
                string sign = slot == EquipmentSlot.Shield ? "−" : slot == EquipmentSlot.Flasks ? "" : "+";
                smithBonuses[i].text = (Mathf.Approximately(current, 0) ? "" : sign) + $"{current:0.#}%";
                card.Next.text = maximum ? "Has alcanzado el máximo de esta ranura." : "SIGUIENTE RANGO\n" + sign + $"{upgraded:0.#}% " + effect.ToLowerInvariant();
                card.CostCoins.text = maximum ? "COMPLETO" : EquipmentRules.Coins(next) + " MONEDAS";
                card.CostFragments.text = maximum ? "—" : next + (next == 1 ? " FRAGMENTO" : " FRAGMENTOS");
                card.CostCoins.color = maximum || profile.Coins >= EquipmentRules.Coins(next) ? Paper : SmithWarning;
                card.CostFragments.color = maximum || profile.GuildFragments >= next ? Paper : SmithWarning;
                card.Availability.text = SmithAvailability(profile, slot, session.Progression.CanSave);
                card.Availability.color = maximum || EquipmentRules.CanBuy(profile, slot) && session.Progression.CanSave ? Gold : SmithWarning;
                for (int pip = 0; pip < card.Ranks.Length; pip++) { card.Ranks[pip].gameObject.SetActive(pip < limit); card.Ranks[pip].color = pip < rank ? Gold : new Color(.25f, .28f, .31f); }
                SetSmithButton(i, maximum ? "RANGO MÁXIMO" : "Mejorar a rango " + next);
            }
            int variant = hud.SmithVariant, boss = variant + 1;
            bool amulet = variant == 1;
            bool owned = EquipmentRules.PieceOwned(profile, boss), equipped = EquipmentRules.PieceEquipped(profile, boss);
            int material = EquipmentRules.Material(profile, boss);
            string piece = EquipmentRules.PieceNames[variant];
            string[] categories = { "ESPADAS", "AMULETOS", "ESCUDOS", "GUANTELETES", "ARMADURAS" };
            string[] benefits = { "+6%", "+8%", "−8%", "+8%", "+4 pt" };
            string[] benefitHints = { "Primer golpe tras parry · 2 s", "Primer golpe tras evasión · 2 s", "Coste de bloqueo de ondas", "Postura pesada en recuperación final", "Mitigación ante áreas del jefe" };
            string[] tradeoffs = { "−2%", "+5%", "+4%", "−3%", "−2%" };
            string[] tradeoffHints = { "Otros golpes de espada", "Coste base de esquiva", "Bloqueo de otros impactos", "Postura pesada fuera de recuperación", "Velocidad base al andar y correr" };
            var pieceIcon = variant == 0 ? recordTechniques[(int)ActiveAbility.Replica].Icon.sprite : variant == 2 || variant == 4 ? equipmentIcons[1] : variant == 3 ? equipmentIcons[0] : materialIcons[1];
            var materialBadge = smith.transform.Find("Wallet/Resource3");
            materialBadge.Find("Caption").GetComponent<TMP_Text>().text = HuntResultRules.Materials[variant].ToUpperInvariant();
            materialBadge.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite = materialIcons[variant];
            smithWalletValues[3].text = material.ToString();
            bool recipe = profile.Recipes.Contains(CampaignRules.BossIds[variant]);
            smith.transform.Find("VariantHeading").GetComponent<TMP_Text>().text = "02  /  " + categories[variant];
            smithGuildFrame.transform.Find("Name").GetComponent<TMP_Text>().text = EquipmentRules.GuildNames[variant].ToUpperInvariant();
            smithAshFrame.transform.Find("Name").GetComponent<TMP_Text>().text = piece.ToUpperInvariant();
            smithAshFrame.transform.Find("Benefit/Value").GetComponent<TMP_Text>().text = benefits[variant];
            smithAshFrame.transform.Find("Benefit/Caption").GetComponent<TMP_Text>().text = benefitHints[variant];
            smithAshFrame.transform.Find("Tradeoff/Value").GetComponent<TMP_Text>().text = tradeoffs[variant];
            smithAshFrame.transform.Find("Tradeoff/Caption").GetComponent<TMP_Text>().text = tradeoffHints[variant];
            smithAshFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite = pieceIcon;
            smithAshFrame.transform.Find("IronIcon").GetComponent<UnityEngine.UI.Image>().sprite = materialIcons[variant];
            smithGuildFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite = amulet ? experienceSymbol : variant == 2 || variant == 4 ? equipmentIcons[1] : equipmentIcons[0];
            actionIcons[2].sprite = smithAshFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite;
            actionIcons[3].sprite = smithGuildFrame.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite;
            smithVariantNext.GetComponentInChildren<TMP_Text>(true).text = "Ver " + categories[(variant + 1) % 5].ToLowerInvariant();
            smithAshFrame.transform.Find("RecipeLock").gameObject.SetActive(!recipe);
            smithRecipeState.text = owned ? "FABRICADA" : recipe ? "RECETA DESBLOQUEADA" : "RECETA BLOQUEADA";
            smithRecipeState.color = recipe ? Gold : SmithWarning;
            smithGuildState.text = equipped ? "DISPONIBLE · CAMBIO GRATUITO" : "EQUIPADA";
            smithAshState.text = !owned ? "POR FABRICAR" : equipped ? "EQUIPADA" : "EN TU EQUIPO";
            smithGuildFrame.color = equipped ? new Color(.23f, .26f, .29f) : Gold;
            smithAshFrame.color = equipped ? Gold : new Color(.23f, .26f, .29f);
            if (viewedSmith != variant)
            {
                viewedSmith = variant;
                Flash(ref smithEffect, smithAshFrame.rectTransform, Effect.Shine, UiSurfaceEffect.Accent(Effect.Forge));
            }
            smithCraftCoins.text = owned ? "PAGO ÚNICO" : "140 MONEDAS";
            smithCraftIron.text = owned ? "YA FABRICADA" : "2 " + HuntResultRules.Materials[variant].ToUpperInvariant();
            smithCraftCoins.color = owned || profile.Coins >= 140 ? Paper : SmithWarning;
            smithCraftIron.color = owned || material >= 2 ? Paper : SmithWarning;
            smithRecipeHint.text = !recipe ? "Vence al " + CampaignRules.BossNames[variant] + " para obtener esta receta." : owned ?
                (amulet ? "Cambio de variante gratuito. Esta ranura no tiene rangos." : "Cambio de variante gratuito; el rango de la ranura se conserva.") :
                "Requiere 140 monedas y 2 " + HuntResultRules.Materials[variant] + ".";
            SetSmithButton(2, owned ? "YA FABRICADA" : !recipe ? "RECETA BLOQUEADA" : "Fabricar " + piece);
            SetSmithButton(3, equipped ? "Equipar pieza del gremio" : "Equipar " + piece);
            SetSmithButton(4, "Registro y árbol de PM");
            smithCharges.text = amulet ? "UNA VARIANTE POR RANURA · CAMBIO GRATUITO · EL AMULETO NO TIENE RANGOS" : "EL RANGO PERTENECE A LA RANURA · CAMBIAR DE PIEZA NO LO REINICIA";
            smithMessage.text = (session.Progression.CanSave ? "" : "GUARDADO BLOQUEADO · ") +
                (string.IsNullOrEmpty(session.Progression.Message) ? "Cada compra confirmada guarda tu progreso." : session.Progression.Message);
            if (session.UsingTestProfile) smithMessage.text = "PERFIL DE PRUEBA · " + smithMessage.text;
            for (int i = 0; i < actionIcons.Length; i++)
            {
                var feedback = actionIcons[i].transform.parent.GetComponent<UiControlFeedback>();
                if (feedback != null) feedback.BlockedMessage = !session.Progression.CanSave ? smithMessage.text :
                    i < 2 ? SmithAvailability(profile, EquipmentRules.SmithSlot(variant, i), true) : smithRecipeHint.text;
            }
        }


        private static float SmithBonus(EquipmentSlot slot, int rank) => slot switch
        { EquipmentSlot.Sword => (EquipmentRules.DamageMultiplier(rank) - 1) * 100,
            EquipmentSlot.Shield => (1 - EquipmentRules.BlockCostMultiplier(rank)) * 100,
            EquipmentSlot.Armor => UpgradeTreeRules.Mitigation(default, armor: rank) * 100,
            EquipmentSlot.Boots => (UpgradeTreeRules.Speed(default, rank, false) - 1) * 100,
            EquipmentSlot.Flasks => UpgradeTreeRules.FlaskFraction(rank) * 100, _ => rank * 3 };

        private void SetSmithButton(int index, string caption) => actionIcons[index].transform.parent.GetComponentInChildren<TMP_Text>().text = caption;
    }
}
