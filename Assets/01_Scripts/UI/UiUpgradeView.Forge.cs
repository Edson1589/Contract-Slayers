using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        internal readonly struct SmithItem
        {
            internal readonly EquipmentSlot Slot;
            internal readonly int Recipe;
            internal readonly bool Variant;
            internal SmithItem(EquipmentSlot slot, int recipe = 0, bool variant = false) { Slot = slot; Recipe = recipe; Variant = variant; }
            internal string Name => Variant ? EquipmentRules.PieceNames[Recipe - 1] : Recipe > 0 ? EquipmentRules.GuildNames[Recipe - 1] : EquipmentRules.SlotName(Slot);
        }

        private static readonly SmithItem[][] SmithCatalog =
        {
            new SmithItem[] { new(EquipmentSlot.Sword, 1), new(EquipmentSlot.Sword, 1, true), new(EquipmentSlot.Gauntlets, 4), new(EquipmentSlot.Gauntlets, 4, true) },
            new SmithItem[] { new(EquipmentSlot.Shield, 3), new(EquipmentSlot.Shield, 3, true), new(EquipmentSlot.Armor, 5), new(EquipmentSlot.Armor, 5, true), new(EquipmentSlot.Boots) },
            new SmithItem[] { new(EquipmentSlot.Amulet, 2), new(EquipmentSlot.Amulet, 2, true), new(EquipmentSlot.Flasks) }
        };
        private static readonly string[] SmithTabs = { "Espadas", "Escudos", "Amuletos" };
        private static readonly string[] Benefits =
        {
            "+6% al primer golpe tras un parry, en 2 s.",
            "+8% al primer golpe tras una evasión válida, en 2 s.",
            "−8% al coste de bloqueo de las ondas.",
            "+8% de postura pesada en recuperación final.",
            "+4 puntos de mitigación contra áreas del jefe."
        };
        private static readonly string[] Drawbacks =
        {
            "−2% de daño en los demás golpes de espada.",
            "+5% al coste base de esquiva.",
            "+4% al coste de bloqueo de los demás impactos.",
            "−3% de postura pesada fuera de la recuperación final.",
            "−2% de velocidad base al caminar y correr."
        };
        private int smithCategory, smithSelection;
        private UiSurfaceEffect forgeAccent;
        internal SmithItem SelectedSmithItem => SmithCatalog[smithCategory][smithSelection];

        private void DrawSmith(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Smith);
            var profile = session.Progression.Profile;
            var item = SelectedSmithItem;
            int boss = item.Recipe;
            var catalog = SmithCatalog[smithCategory];
            Tabs(page, SmithTabs, smithCategory, category =>
            {
                if (smithCategory == category) return;
                GetComponent<UiFeedback>()?.Play(UiSound.ForgeSelect);
                smithCategory = category;
                smithSelection = 0;
                hud.RefreshMenu();
            }, 48, 132, 1712);
            var list = Plaque(page, "Catalog", 48, 207, 445, 680);
            for (int i = 0; i < 5; i++)
            {
                var old = list.Find("Item" + i);
                if (i >= catalog.Length) { old?.gameObject.SetActive(false); continue; }
                var product = catalog[i];
                int index = i;
                var choice = Choice(list, "Item" + i, product.Name, 15, 17 + i * 113, 415, 101,
                    () => { smithSelection = index; hud.RefreshMenu(); }, smithSelection == i);
                choice.GetComponent<UiControlFeedback>().Cue = UiSound.ForgeSelect;
                choice.gameObject.SetActive(true);
                Artwork(choice.transform, "Icon", 14, 16, 59, 61, SmithIcon(product), Paper, true);
                Inscription(choice.transform, "Label", product.Name, 86, 13, 306, 42, 25, Paper);
                bool equipped = product.Recipe == 0 || EquipmentRules.PieceEquipped(profile, product.Recipe) == product.Variant;
                bool owned = !product.Variant || EquipmentRules.PieceOwned(profile, product.Recipe);
                bool formula = product.Variant && profile.Recipes.Contains(CampaignRules.BossIds[product.Recipe - 1]);
                string state = equipped ? "Equipado" : owned ? "Fabricado" : formula ? "Receta descubierta" : "Bloqueado";
                Inscription(choice.transform, "State", state, 86, 58, 304, 27, 20, equipped ? UiPalette.Verdigris : owned || formula ? Gold : UiPalette.Muted);
            }
            Artwork(list, "ForgeSeal", 166, 587, 112, 78, guildCrest, new Color(1, 1, 1, .48f), true);
            var stage = Plaque(page, "Forge", 511, 207, 658, 680);
            var gear = PrivateRoomRules.Loadout(profile);
            GameObject model = item.Slot switch
            {
                EquipmentSlot.Sword => EquipmentModel(0),
                EquipmentSlot.Shield => EquipmentModel(1),
                EquipmentSlot.Amulet => EquipmentModel(item.Variant ? 2 : 3),
                EquipmentSlot.Flasks => null,
                _ => PortraitModel(0)
            };
            if (item.Slot == EquipmentSlot.Armor) gear.RuinArmor = item.Variant;
            if (item.Slot == EquipmentSlot.Gauntlets) gear.CryptGauntlets = item.Variant;
            Color tint = item.Variant && item.Slot == EquipmentSlot.Sword ? new Color(1f, .56f, .35f) :
                item.Variant && item.Slot == EquipmentSlot.Shield ? new Color(.62f, .84f, 1f) : Color.white;
            var orientation = item.Slot switch
            {
                EquipmentSlot.Sword => Quaternion.Euler(-90, 0, -12),
                EquipmentSlot.Amulet => Quaternion.Euler(90, 0, 0),
                _ => Quaternion.identity
            };
            PreviewModel(stage, "Equipment", 38, 43, 582, 523, model, SmithIcon(item), gear, tint, orientation: orientation);
            Inscription(stage, "Inspect", model != null ? "Arrastra para girar" : "", 22, 592, 614, 43, 26, UiPalette.Muted,
                alignment: TextAlignmentOptions.Center);
            var report = Plaque(page, "Comparison", 1187, 207, 573, 680);
            Inscription(report, "Name", item.Name, 23, 19, 525, 86, 36, Gold, true);
            int limit = EquipmentRules.MaxRank(item.Slot);
            int rank = EquipmentRules.Rank(profile, item.Slot);
            if (limit > 0)
            {
                Inscription(report, "Rank", $"Rango {rank} / {limit} · {RankEffect(item.Slot, rank)}", 24, 109, 523, 48, 26);
                Inscription(report, "RankCost", rank >= limit ? "Mejora completa" :
                    $"Rango {rank + 1} · {RankEffect(item.Slot, rank + 1)}\n{EquipmentRules.Coins(rank + 1)} monedas · {rank + 1} fragmento(s) de gremio",
                    24, 164, 523, 80, 24, rank >= limit ? Gold : UiPalette.Verdigris);
                MoveAction(0, 1211, 459, 524, primary: !item.Variant, icon: SmithIcon(item));
            }
            else
            {
                Inscription(report, "Rank", "Ranura de amuleto", 24, 109, 523, 48, 26);
                Inscription(report, "RankCost", item.Variant ? "Conserva su efecto al equiparlo." : "Insignia de inicio del gremio.", 24, 164, 523, 74, 24, UiPalette.Muted);
            }
            bool recipeKnown = item.Variant && profile.Recipes.Contains(CampaignRules.BossIds[boss - 1]);
            bool ownedVariant = item.Variant && EquipmentRules.PieceOwned(profile, boss);
            Inscription(report, "Benefit", item.Variant ? Benefits[boss - 1] : RankRole(item.Slot), 24, 322, 523, 54, 25,
                item.Variant ? UiPalette.Verdigris : Paper);
            Inscription(report, "Tradeoff", item.Variant ? "A cambio · " + Drawbacks[boss - 1] : "", 24, 376, 523, 58, 25, UiPalette.Warning);
            Inscription(report, "Recipe", !item.Variant ? "" : ownedVariant ? "Forja completada" :
                (recipeKnown ? "140 monedas + 2 " + HuntResultRules.Materials[boss - 1].ToLowerInvariant() :
                    "Desbloqueo · " + CampaignRules.SealNames[boss - 1]) + $"\nEn reserva: {profile.Coins} monedas · {EquipmentRules.Material(profile, boss)} materiales",
                24, 442, 523, 77, 23, recipeKnown || ownedVariant ? Gold : UiPalette.Warning);
            if (item.Variant) MoveAction(2, 1211, 731, 524, primary: !ownedVariant, icon: materialIcons[boss - 1]);
            if (boss > 0) MoveAction(3, 1211, 801, 524, primary: ownedVariant, icon: SmithIcon(item));
            MoveAction(4, 48, 910, 445, icon: equipmentIcons[4]);
            Inscription(page, "SaveStatus", !session.Progression.CanSave ? "Guardado bloqueado · " + session.Progression.Message : session.Progression.Message,
                511, 916, 1249, 75, 25, session.Progression.CanSave ? UiPalette.Muted : UiPalette.Warning);
        }

        private Sprite SmithIcon(SmithItem item) => item.Slot switch
        {
            EquipmentSlot.Sword => item.Variant ? ashSwordSymbol : equipmentIcons[0],
            EquipmentSlot.Shield => equipmentIcons[1],
            EquipmentSlot.Amulet => item.Variant ? brezalAmulet : guildCrest,
            EquipmentSlot.Flasks => equipmentIcons[2],
            EquipmentSlot.Boots => breathSymbol,
            EquipmentSlot.Armor => item.Variant ? materialIcons[4] : equipmentIcons[1],
            _ => item.Variant ? materialIcons[3] : equipmentIcons[0]
        };

        private static string RankRole(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Sword => "Daño base de los golpes de espada.",
            EquipmentSlot.Shield => "Coste de resistencia al bloquear.",
            EquipmentSlot.Gauntlets => "Postura infligida por ataques pesados.",
            EquipmentSlot.Armor => "Mitigación general de daño.",
            EquipmentSlot.Boots => "Velocidad base al caminar y correr.",
            EquipmentSlot.Flasks => "Tres cargas por intento.",
            _ => ""
        };

        private static string RankEffect(EquipmentSlot slot, int rank)
        {
            float value = SmithBonus(slot, rank);
            string prefix = value <= 0 || slot == EquipmentSlot.Flasks ? "" : slot == EquipmentSlot.Shield ? "−" : "+";
            return prefix + $"{value:0.#}%" + (slot == EquipmentSlot.Flasks ? " de vida por frasco" : "");
        }

        internal void PlayForgeAccent()
        {
            if (screenContent?.Find("Smith/Forge") is RectTransform surface)
                Flash(ref forgeAccent, surface, Effect.Forge, UiPalette.Copper);
        }

        private int selectedResource;

        private void DrawInventory(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Inventory);
            var profile = session.Progression.Profile;
            var list = Plaque(page, "Resources", 48, 134, 784, 793);
            string[] names = { "Monedas", "Fragmentos de gremio", HuntResultRules.Materials[0], HuntResultRules.Materials[1],
                HuntResultRules.Materials[2], HuntResultRules.Materials[3], HuntResultRules.Materials[4], "Hierros archivados", "Núcleos archivados" };
            int[] quantities = { profile.Coins, profile.GuildFragments, profile.Iron, profile.Fangs, profile.Cores, profile.CryptSteel,
                profile.RuinShards, profile.ArchivedIron, profile.ArchivedCores };
            Sprite[] icons = { equipmentIcons[4], guildFragmentGlyph, materialIcons[0], materialIcons[1], materialIcons[2], materialIcons[3],
                materialIcons[4], materialIcons[0], materialIcons[2] };
            for (int i = 0; i < quantities.Length; i++)
            {
                int index = i;
                var entry = Choice(list, "Resource" + i, names[i], 17, 15 + i * 85, 750, 74,
                    () => { selectedResource = index; hud.RefreshMenu(); }, selectedResource == i);
                Artwork(entry.transform, "Icon", 17, 10, 66, 54, icons[i], Color.white, true);
                Inscription(entry.transform, "Label", names[i], 97, 7, 461, 60, 29, Paper, alignment: TextAlignmentOptions.MidlineLeft);
                Inscription(entry.transform, "Amount", quantities[i].ToString(), 561, 7, 164, 60, 29, Gold, alignment: TextAlignmentOptions.MidlineRight);
            }
            var detail = Plaque(page, "Material", 856, 134, 904, 793, true);
            Color ink = UiPalette.ParchmentInk;
            Artwork(detail, "Artifact", 292, 55, 320, 270, icons[selectedResource], Color.white, true);
            Inscription(detail, "Name", names[selectedResource], 39, 353, 826, 81, 43, ink, true, TextAlignmentOptions.Center);
            Inscription(detail, "Stock", "En reserva · " + quantities[selectedResource], 39, 438, 826, 58, 30, ink, alignment: TextAlignmentOptions.Center);
            string origin = selectedResource < 2 ? "Pago individual por cacerías aptas." : selectedResource < 7 ?
                CampaignRules.BossNames[selectedResource - 2] : "Material conservado de un perfil anterior. Procedencia sin confirmar.";
            string use = selectedResource switch
            {
                0 => "Paga mejoras de rango y fabricación de variantes en la herrería.",
                1 => "Se entrega junto con las monedas al confirmar una mejora de rango.",
                < 7 => "Se usa para fabricar " + EquipmentRules.PieceNames[selectedResource - 2].ToLowerInvariant() + ".",
                _ => "El archivo conserva la cantidad histórica."
            };
            Inscription(detail, "Origin", "PROCEDENCIA\n" + origin, 58, 539, 788, 104, 28, ink);
            Inscription(detail, "Use", "USO\n" + use, 58, 661, 788, 101, 28, ink);
        }
    }
}
