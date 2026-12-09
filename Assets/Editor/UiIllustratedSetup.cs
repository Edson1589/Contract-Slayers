using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ContractSlayers;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class UiIllustratedSetup
    {
        public const string Art = "Assets/07_UI/Upgrade/";

        [MenuItem("Contract Slayers/UI/Apply Menu Spacing")]
        public static void ApplyMenuSpacing()
        {
            if (UiPresentationSetup.UsesGuildPresentation()) { UiPresentationSetup.BindArt(); return; }
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Menu spacing requires Edit Mode.");
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var canvas = root.GetComponentInChildren<Canvas>(true);
                string before = OriginalReferences(canvas);
                var view = canvas.GetComponent<UiUpgradeView>();
                SetObjects(view, "materialIcons", new[] { Sprite("Iron"), Sprite("Fang"), Sprite("Core"), Sprite("CryptSteel"), Sprite("RuinShard") });
                SetObjects(view, "abilityIcons", new[] { Sprite("Might"), Sprite("Breath"), Sprite("Challenge"), Sprite("AshSword"), Sprite("Fang"), Sprite("Shield"), Sprite("Sword"), Sprite("Crown") });
                BuildGallery(canvas.transform.Find("ExpeditionMenu"), view);
                var board = canvas.transform.Find("ExpeditionMenu/HuntBoard");
                ((RectTransform)board).sizeDelta = new Vector2(1572, 868);
                BuildResourceStrips(board, view);
                SpaceOptions(canvas.transform.Find("ExpeditionMenu"));
                UiSmithSetup.Build(view);
                UiJournalSetup.Build(view);
                Require(before == OriginalReferences(canvas), "Spacing must preserve original controls and HUD bindings.");
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        private static readonly Color Gold = UiPalette.Gold, Paper = Hex("D6C39A"), Ink = UiPalette.Ink, Blood = UiPalette.Blood;
        private static readonly string[] PortraitNames = { "Hunter", "AshGuardian", "HeathFang", "MonolithSentinel", "CryptExecutioner", "RuinSovereign" };
        private static readonly string[] ResourceIconNames = { "Coin", "Experience", "Level", "Iron", "Fang", "Core", "Sword", "Shield", "Flask", "Might", "Breath", "Challenge" };
        private static TMP_FontAsset Heading => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/07_UI/Fonts/Oswald SDF.asset");
        private static TMP_FontAsset Body => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

        [MenuItem("Contract Slayers/UI/Apply Illustrated Upgrade")]
        public static void Apply()
        {
            if (UiPresentationSetup.UsesGuildPresentation()) { UiPresentationSetup.BindArt(); return; }
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode only.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                Require(!UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty, "Save open scenes before upgrading UI.");
            CreateArt();
            CreateResourceArt();
            CreateSmithArt();
            CreateJournalArt();
            for (int i = 0; i < PortraitNames.Length; i++) RenderPortrait(i);
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var canvas = root.GetComponentInChildren<Canvas>(true);
                var snapshot = OriginalReferences(canvas);
                Style(canvas);
                Require(snapshot == OriginalReferences(canvas), "Original HUD references or control events changed.");
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Illustrated UI upgrade saved: shared prefab, portraits and presentation assets. No gameplay, profiles or scenes changed.");
        }

        public static void Style(Canvas canvas)
        {
            if (canvas.GetComponent<UiUpgradeView>() is UiUpgradeView themed && themed.HasGuildPresentation) return;
            var root = canvas.transform;
            var view = canvas.GetComponent<UiUpgradeView>() ?? canvas.gameObject.AddComponent<UiUpgradeView>();
            var menu = root.Find("ExpeditionMenu");
            var title = (RectTransform)menu.Find("Title"); title.sizeDelta = new Vector2(title.sizeDelta.x, 68);
            Set(view, "menu", menu); Set(view, "actionList", menu.Find("Actions"));
            Set(view, "description", menu.Find("Description").GetComponent<TMP_Text>());
            SetObjects(view, "portraits", PortraitNames.Select(n => Sprite(n + "Portrait")).ToArray());
            SetObjects(view, "materialIcons", new[] { Sprite("Iron"), Sprite("Fang"), Sprite("Core"), Sprite("CryptSteel"), Sprite("RuinShard") });
            SetObjects(view, "abilityIcons", new[] { Sprite("Might"), Sprite("Breath"), Sprite("Challenge"), Sprite("AshSword"), Sprite("Fang"), Sprite("Shield"), Sprite("Sword"), Sprite("Crown") });
            SetObjects(view, "equipmentIcons", new[] { Sprite("Sword"), Sprite("Shield"), Sprite("Flask"), Sprite("Chevron"), Sprite("Coin") });
            Set(view, "experienceSymbol", Sprite("Experience"));
            SetObjects(view, "actionIcons", menu.Find("Actions").GetComponentsInChildren<UnityEngine.UI.Button>(true).Select(b => b.transform.Find("ActionGlyph").GetComponent<UnityEngine.UI.Image>()).ToArray());
            foreach (string name in new[] { "phaseOne", "phaseTwo", "furySymbol", "postureSymbol", "terrainSymbol" })
                Set(view, name, Sprite(name == "phaseOne" ? "Rank" : name == "phaseTwo" ? "Crown" : name == "furySymbol" ? "Flame" : name == "postureSymbol" ? "Shield" : "Terrain"));
            BuildBoard(menu, view);
            BuildGallery(menu, view);
            BuildSmith(menu, view);
            UiSmithSetup.Build(view);
            UiJournalSetup.Build(view);
            StyleHud(root, view);
            SpaceOptions(menu);
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true)) label.raycastTarget = false;
        }

        private static void BuildBoard(Transform menu, UiUpgradeView view)
        {
            var board = Rect(menu, "HuntBoard", 54, -145, 1572, 868);
            Set(view, "board", board.gameObject);
            var page = Text(board, "Archive", "ARCHIVO DE CAZA", 0, 0, 1050, 30, 18, Gold, true);
            Set(view, "page", page);
            var so = new SerializedObject(view); var posters = so.FindProperty("posters"); posters.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                var card = Rect(board, "Poster" + i, i * 348, -44, 328, 470);
                var background = Image(card, "Parchment", "Parchment", 0, 0, 328, 470, Paper);
                background.raycastTarget = true;
                var button = card.GetComponent<UnityEngine.UI.Button>() ?? card.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic = background; button.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
                var colors = UnityEngine.UI.ColorBlock.defaultColorBlock; colors.highlightedColor = Hex("FFF2D6"); colors.selectedColor = Hex("EAD5A3"); colors.pressedColor = Hex("BCAA81"); colors.fadeDuration = .1f; button.colors = colors;
                var poster = posters.GetArrayElementAtIndex(i);
                Assign(poster, "Button", button);
                Assign(poster, "Portrait", Image(card, "Portrait", "AshGuardianPortrait", 14, -58, 300, 234, Color.white));
                Assign(poster, "Name", Text(card, "BossName", "GUARDIÁN DE CENIZA", 18, -304, 292, 68, 28, Ink, true));
                Assign(poster, "Difficulty", Text(card, "Difficulty", "NORMAL", 22, -17, 250, 28, 19, Blood, true));
                Assign(poster, "Frame", Image(card, "SelectionFrame", "PosterFrame", 0, 0, 328, 470, Gold));
                Assign(poster, "Seal", Image(card, "RedSeal", "Seal", 266, -270, 52, 52, Blood));
                Assign(poster, "Lock", Image(card, "Lock", "Lock", 266, -12, 35, 35, Ink));
                Assign(poster, "Requirement", Text(card, "Requirement", "", 18, -378, 292, 44, 17, Ink));
                Image(card, "Coin", "Coin", 18, -433, 24, 24, Blood);
                Assign(poster, "Coins", Text(card, "CoinValue", "100", 46, -433, 58, 25, 18, Ink, true));
                Assign(poster, "Material", Image(card, "Material", "Iron", 112, -433, 24, 24, Blood));
                Assign(poster, "Materials", Text(card, "MaterialValue", "2", 140, -433, 35, 25, 18, Ink, true));
                Image(card, "Experience", "Experience", 188, -433, 24, 24, Blood);
                Assign(poster, "Experience", Text(card, "ExperienceValue", "100", 216, -433, 80, 25, 18, Ink, true));
                var feedback = card.GetComponent<UiControlFeedback>() ?? card.gameObject.AddComponent<UiControlFeedback>();
                Set(feedback, "glow", Image(card, "HoverGlow", "Parchment", 3, -3, 322, 464, Color.clear));
                feedback.Cue = UiSound.Click;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            var detail = Rect(board, "Dossier", 1068, 0, 450, 200);
            var portrait = Image(detail, "Portrait", "AshGuardianPortrait", 0, 0, 450, 250, Color.white); portrait.preserveAspect = true;
            Set(view, "detailPortrait", portrait);
            Set(view, "detailName", Text(detail, "Name", "", 0, -260, 450, 48, 27, Gold, true));
            Set(view, "detailText", Text(detail, "Details", "", 180, -68, 264, 152, 17, Hex("E9E1D1")));
            // Full dossier sits above the original action column; warnings retain their own space below posters.
            var detailText = detail.Find("Details").GetComponent<TMP_Text>();
            Place(detailText.rectTransform, 0, -312, 450, 180);
            ScrollText(detail, "DossierScroll", detailText, 0, -312, 450, 180);
            var preparation = Text(board, "Preparation", "", 0, -600, 1050, 90, 18, Hex("E9E1D1"));
            Set(view, "proposal", preparation);
            ScrollText(board, "PreparationScroll", preparation, 0, -600, 1050, 90);
            BuildResourceStrips(board, view);
            // Keep the five original action buttons and all existing handlers.
            var actions = (RectTransform)menu.Find("Actions"); actions.sizeDelta = new Vector2(450, 370);
            actions.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = 10;
            foreach (var button in actions.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                button.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 62;
            board.gameObject.SetActive(false);
        }

        private static void BuildResourceStrips(Transform board, UiUpgradeView view)
        {
            var payment = Rect(board, "PaymentStrip", 0, -710, 1050, 60);
            Text(payment, "Caption", "PAGO INDIVIDUAL", 0, -12, 200, 32, 18, Gold, true);
            var paymentText = new List<TMP_Text>();
            for (int i = 0; i < 3; i++)
            {
                var icon = Image(payment, "Icon" + i, i == 0 ? "Coin" : i == 1 ? "Iron" : "GuildFragment", 204 + i * 280, -14, 32, 32, Gold);
                if (i == 1) Set(view, "paymentMaterial", icon);
                paymentText.Add(Text(payment, "Value" + i, "", 246 + i * 280, -12, 220, 36, 20, Hex("E9E1D1"), true));
            }
            SetObjects(view, "paymentValues", paymentText.ToArray());
            var wallet = Rect(board, "WalletStrip", 0, -782, 1572, 76);
            SetObjects(view, "walletValues", BuildWallet(wallet, 8, 1572));
        }

        private static TMP_Text[] BuildWallet(Transform wallet, int columns, float width)
        {
            var captions = new[] { "MONEDAS", "FRAGMENTOS", "PM", "HIERRO", "COLMILLOS", "NÚCLEOS", "ACERO", "ESQUIRLAS" };
            var icons = new[] { "Coin", "GuildFragment", "Experience", "Iron", "Fang", "Core", "CryptSteel", "RuinShard" };
            var values = new List<TMP_Text>();
            float step = (width + 10) / columns, cellWidth = step - 10;
            for (int i = 0; i < (columns == 8 ? 8 : 6); i++)
            {
                var badge = Rect(wallet, "Resource" + i, i % columns * step, -(i / columns) * 84, cellWidth, 72);
                Image(badge, "Plate", "Parchment", 0, 0, cellWidth, 72, Hex("272A2D"));
                Image(badge, "Icon", icons[i], 10, -22, 30, 30, Gold);
                Text(badge, "Caption", captions[i], 48, -8, cellWidth - 64, 22, 12, Gold, true);
                var value = Text(badge, "Value", "0", 48, -34, cellWidth - 64, 26, 18, Hex("E9E1D1"));
                value.fontSizeMin = 14; values.Add(value);
            }
            return values.ToArray();
        }

        private static void BuildSmith(Transform menu, UiUpgradeView view)
        {
            var smith = Rect(menu, "SmithPanel", 64, -150, 650, 610);
            Set(view, "smith", smith.gameObject);
            Text(smith, "ResourceHeading", "TUS RECURSOS", 0, 0, 650, 28, 18, Gold, true);
            var wallet = Rect(smith, "Wallet", 0, -36, 650, 124);
            SetObjects(view, "smithWalletValues", BuildWallet(wallet, 3, 650));
            var ranks = new List<TMP_Text>(); var bonuses = new List<TMP_Text>();
            for (int i = 0; i < 2; i++)
            {
                var equipment = Rect(smith, "Equipment" + i, i * 330, -178, 320, 88);
                Image(equipment, "Plate", "Parchment", 0, 0, 320, 88, Hex("302C27"));
                Image(equipment, "Icon", i == 0 ? "Sword" : "Shield", 14, -22, 44, 44, Gold);
                ranks.Add(Text(equipment, "Rank", "", 74, -12, 232, 30, 21, Gold, true));
                bonuses.Add(Text(equipment, "Bonus", "", 74, -48, 232, 28, 17, Hex("E9E1D1")));
            }
            SetObjects(view, "smithRanks", ranks.ToArray()); SetObjects(view, "smithBonuses", bonuses.ToArray());
            Text(smith, "RecipeHeading", "COSTE POR RANGO · SEGÚN RANURA", 0, -286, 480, 28, 18, Gold, true);
            Image(smith, "Flask", "Flask", 528, -283, 24, 30, Gold);
            Set(view, "smithCharges", Text(smith, "Charges", "", 564, -288, 86, 26, 16, Paper, true));
            string[] numerals = { "I", "II", "III" };
            for (int i = 0; i < 3; i++)
            {
                var recipe = Rect(smith, "Recipe" + i, 0, -326 - i * 64, 650, 56);
                Image(recipe, "Plate", "Parchment", 0, 0, 650, 56, Hex(i % 2 == 0 ? "272A2D" : "222529"));
                Image(recipe, "RankIcon", "Level", 14, -14, 28, 28, Gold);
                Text(recipe, "Rank", "RANGO " + numerals[i], 56, -12, 122, 32, 20, Gold, true);
                Image(recipe, "CoinIcon", "Coin", 200, -14, 28, 28, Gold);
                Text(recipe, "Coins", EquipmentRules.Coins(i + 1) + " MONEDAS", 240, -14, 140, 28, 18, Paper, true);
                Image(recipe, "MaterialIcon", "Flask", 398, -14, 28, 28, Gold);
                Text(recipe, "Materials", (i + 1) + (i == 0 ? " FRAGMENTO" : " FRAGMENTOS"), 438, -14, 198, 28, 18, Paper, true);
            }
            var message = Text(smith, "Message", "", 0, -534, 650, 76, 18, Hex("E9E1D1"));
            Set(view, "smithMessage", message);
            ScrollText(smith, "MessageScroll", message, 0, -534, 650, 76);
            smith.gameObject.SetActive(false);
        }

        private static void BuildGallery(Transform menu, UiUpgradeView view)
        {
            var gallery = Rect(menu, "IllustratedGallery", 64, -150, 800, 270);
            Set(view, "gallery", gallery.gameObject);
            Image(gallery, "Plate", "Parchment", 0, 0, 800, 270, Hex("222529")).transform.SetAsFirstSibling();
            Set(view, "galleryPortrait", Image(gallery, "Portrait", "HunterPortrait", 534, -12, 246, 246, Color.white));
            var art = gallery.Find("Portrait").GetComponent<UnityEngine.UI.Image>(); art.preserveAspect = true;
            Image(gallery, "GuildMark", "Seal", 24, -24, 130, 130, new Color(Gold.r, Gold.g, Gold.b, .2f));
            Set(view, "resultSeal", Image(gallery, "ResultSeal", "Crown", 47, -47, 84, 84, Gold));
            Set(view, "galleryCaption", Text(gallery, "Caption", "CINCO SELLOS.\nUN JURAMENTO.", 24, -174, 488, 78, 25, Gold, true));
            var rewards = Rect(gallery, "RewardCards", 0, -286, 800, 112);
            Set(view, "rewards", rewards.gameObject);
            var values = new List<TMP_Text>();
            var icons = new List<UnityEngine.UI.Image>();
            for (int i = 0; i < 3; i++)
            {
                var tile = Rect(rewards, "Reward" + i, i * 274, 0, 252, 112);
                Image(tile, "Plate", "Parchment", 0, 0, 252, 112, Hex("302C27"));
                icons.Add(Image(tile, "Icon", i == 0 ? "Coin" : i == 1 ? "Iron" : "GuildFragment", 16, -38, 36, 36, Gold));
                values.Add(Text(tile, "Value", "", 68, -20, 164, 72, 22, Hex("E9E1D1"), true));
            }
            SetObjects(view, "rewardValues", values.ToArray());
            SetObjects(view, "rewardIcons", icons.ToArray());
            gallery.gameObject.SetActive(false);
        }

        private static void SpaceOptions(Transform menu)
        {
            var options = Rect(menu, "Options", 64, -180, 1312, 640);
            for (int i = 0; i < 6; i++)
            {
                var label = (RectTransform)options.Find(i < 5 ? "Label" + i : "InterfaceVolumeLabel");
                Place(label, 16, -12 - i * 92, 460, 42);
                var slider = options.Find(i < 5 ? "Slider" + i : "InterfaceVolume").GetComponent<UnityEngine.UI.Slider>();
                Place((RectTransform)slider.transform, 512, -16 - i * 92, 760, 30);
                var handle = slider.handleRect;
                // Slider drives vertical stretch, so 14 extra pixels plus the 30 px track yield a 44 px handle.
                handle.anchorMin = new Vector2(handle.anchorMin.x, 0); handle.anchorMax = new Vector2(handle.anchorMax.x, 1);
                handle.pivot = Vector2.one * .5f; handle.anchoredPosition = Vector2.zero; handle.sizeDelta = new Vector2(18, 14);
            }
            Place((RectTransform)options.Find("InvertY"), 16, -560, 500, 44);
        }

        private static void StyleHud(Transform root, UiUpgradeView view)
        {
            var hunter = root.Find("HunterCard"); var boss = root.Find("BossCard");
            Place((RectTransform)hunter, new Vector2(0, 1), new Vector2(36, -30), new Vector2(392, 210));
            hunter.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            Hide(hunter, "ThemeFrame"); Hide(hunter, "HealthIcon"); Hide(hunter, "StaminaIcon");
            Place((RectTransform)hunter.Find("HealthValue"), 18, -10, 340, 26);
            hunter.Find("HealthValue").GetComponent<TMP_Text>().fontSize = 18;
            Place((RectTransform)hunter.Find("HealthBar"), 18, -40, 356, 14);
            Place((RectTransform)hunter.Find("StaminaValue"), 18, -64, 340, 22);
            hunter.Find("StaminaValue").GetComponent<TMP_Text>().fontSize = 18;
            Place((RectTransform)hunter.Find("StaminaBar"), 18, -92, 356, 8);
            Place((RectTransform)hunter.Find("CombatStatus"), 18, -182, 356, 40);
            var extras = Rect(hunter, "ResourceIcons", 18, -115, 356, 62);
            Set(view, "combatExtras", extras.gameObject);
            var flasks = new List<UnityEngine.UI.Image>();
            for (int i = 0; i < 3; i++) flasks.Add(Image(extras, "Flask" + i, "Flask", i * 28, -12, 22, 30, Gold));
            Text(extras, "HealKey", "Q", 32, -45, 42, 22, 15, Gold, true);
            SetObjects(view, "flasks", flasks.ToArray());
            Set(view, "abilityIcon", Image(extras, "Ability", "Might", 106, 0, 44, 44, Gold));
            var ring = Image(extras, "Cooldown", "Ring", 100, 6, 56, 56, Blood);
            ring.type = UnityEngine.UI.Image.Type.Filled; ring.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360; ring.fillOrigin = 2; ring.fillClockwise = true;
            Set(view, "cooldown", ring);
            Set(view, "abilityText", Text(extras, "AbilityLabel", "IMPULSO · E", 170, -10, 186, 48, 18, Hex("E9E1D1")));
            Place((RectTransform)boss, new Vector2(.5f, 1), new Vector2(0, -28), new Vector2(750, 172));
            boss.GetComponent<UnityEngine.UI.Image>().color = Color.clear; Hide(boss, "ThemeFrame");
            Place((RectTransform)boss.Find("TrainingStatus"), 64, -2, 622, 44);
            var bossName = boss.Find("TrainingStatus").GetComponent<TMP_Text>(); bossName.font = Heading; bossName.fontSize = 27; bossName.alignment = TextAlignmentOptions.Center;
            Place((RectTransform)boss.Find("DummyHealth"), 20, -52, 710, 14);
            var posture = boss.Find("BossPosture").GetComponent<UnityEngine.UI.Slider>();
            Place((RectTransform)posture.transform, 20, -77, 710, 5);
            posture.fillRect.offsetMin = new Vector2(3, 1);
            posture.fillRect.offsetMax = new Vector2(-3, -1);
            Place((RectTransform)boss.Find("BossCue"), 64, -108, 622, 56);
            var cue = boss.Find("BossCue").GetComponent<TMP_Text>(); cue.alignment = TextAlignmentOptions.Center;
            var symbols = Rect(boss, "StateSymbols", 0, 0, 750, 172);
            Set(view, "phaseIcon", Image(symbols, "PhaseIcon", "Rank", 20, -8, 28, 28, Gold));
            Set(view, "phaseText", Text(symbols, "Phase", "FASE I", 20, -88, 100, 24, 15, Gold, true));
            Set(view, "conditionIcon", Image(symbols, "ConditionIcon", "Flame", 700, -108, 26, 26, Gold));
            var condition = Text(symbols, "Condition", "", 20, -174, 710, 60, 18, Hex("E9E1D1")); condition.alignment = TextAlignmentOptions.Center;
            Set(view, "conditionText", condition);
            foreach (var pair in new[] { new[] { "healthValue", "HunterCard/HealthValue" }, new[] { "staminaValue", "HunterCard/StaminaValue" },
                new[] { "combatStatus", "HunterCard/CombatStatus" }, new[] { "bossName", "BossCard/TrainingStatus" }, new[] { "bossCue", "BossCard/BossCue" },
                new[] { "sessionStatus", "SessionStatus" }, new[] { "lockStatus", "LockStatus" }, new[] { "allyText", "CooperativePanel/CooperativeStatus" } })
                Set(view, pair[0], root.Find(pair[1]).GetComponent<TMP_Text>());
            Set(view, "hunterCard", hunter.gameObject); Set(view, "bossCard", boss.gameObject); Set(view, "controlsBand", root.Find("ControlsBand").gameObject);
            var coop = root.Find("CooperativePanel");
            Place((RectTransform)coop, new Vector2(0, 1), new Vector2(36, -270), new Vector2(340, 230));
            coop.GetComponent<UnityEngine.UI.Image>().color = Color.clear; Hide(coop, "ThemeFrame");
            var so = new SerializedObject(view); var rows = so.FindProperty("allies"); rows.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                var row = Rect(coop, "Ally" + i, 0, -i * 78, 340, 68);
                Hide(row, "Plate");
                var data = rows.GetArrayElementAtIndex(i); Assign(data, "Root", row.gameObject);
                var name = Text(row, "Name", "", 12, -6, 310, 22, 16, Gold, true);
                name.fontSizeMin = 13;
                name.overflowMode = TextOverflowModes.Ellipsis;
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.richText = false;
                Assign(data, "Name", name);
                Image(row, "HealthTrack", "Parchment", 12, -33, 310, 4, Ink);
                var health = Image(row, "Health", "Parchment", 12, -33, 310, 4, Hex("B44F59"));
                health.type = UnityEngine.UI.Image.Type.Filled; health.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                Assign(data, "Health", health); Assign(data, "State", Text(row, "State", "", 12, -43, 310, 23, 15, Hex("E9E1D1")));
                row.gameObject.SetActive(false);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Place((RectTransform)root.Find("SessionStatus"), new Vector2(0, 0), new Vector2(36, 112), new Vector2(700, 28));
            Place((RectTransform)root.Find("ControlsBand"), new Vector2(.5f, 0), new Vector2(0, 12), new Vector2(1420, 58));
            Place((RectTransform)root.Find("ControlsBand/Controls"), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1380, 48));
            var controls = root.Find("ControlsBand/Controls").GetComponent<TMP_Text>();
            controls.text = "WASD · MOVER     RATÓN · CÁMARA     F · INTERACTUAR     ESC · MENÚ"; controls.fontSize = 17;
        }

        [MenuItem("Contract Slayers/UI/Refresh Boss Portraits")]
        public static void RefreshBossPortraits()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Portrait rendering requires Edit Mode.");
            for (int index = 1; index < PortraitNames.Length; index++) RenderPortrait(index, true);
            UiPresentationSetup.ModifyView(BindContractPortraits);
        }

        private static void BindContractPortraits(UiUpgradeView view)
        {
            var portraits = PortraitNames.Skip(1).Select(name => Sprite(name + "ContractPortrait")).ToArray();
            Require(portraits.All(portrait => portrait != null), "Every boss needs a contract portrait.");
            SetObjects(view, "contractPortraits", portraits);
        }

        private static readonly Dictionary<string, (Vector3 Offset, float Height, float Yaw)> BossPortraitFraming = new()
        {
            ["AshGuardian"] = (new Vector3(-.02f, -.20f, .14f), 1.37f, 16f),
            ["HeathFang"] = (new Vector3(.02f, .13f, .22f), 1.65f, -21f),
            ["MonolithSentinel"] = (new Vector3(0, .20f, .08f), 2.42f, 10f),
            ["CryptExecutioner"] = (new Vector3(0, -.18f, .15f), 1.37f, -15f),
            ["RuinSovereign"] = (new Vector3(0, .09f, .18f), 2.27f, 12f)
        };

        public static void RenderPortrait(int index, bool overwrite = false)
        {
            string name = PortraitNames[index], output = Art + name + "Portrait.png";
            string contractOutput = Art + name + "ContractPortrait.png";
            bool isBoss = BossPortraitFraming.TryGetValue(name, out var frame);
            bool renderFull = overwrite || !File.Exists(output);
            bool renderContract = isBoss && (overwrite || !File.Exists(contractOutput));
            if (!renderFull && !renderContract) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefabs/" + (index == 0 ? "Player/" : "Bosses/") + name + ".prefab");
            var preview = new PreviewRenderUtility();
            var bakedMeshes = new List<Mesh>();
            var renderers = new List<MeshRenderer>();
            var heldWeapons = new List<MeshRenderer>();
            try
            {
                var model = preview.InstantiatePrefabInScene(prefab);
                foreach (var component in model.GetComponentsInChildren<Behaviour>(true)) component.enabled = false;
                foreach (var animator in model.GetComponentsInChildren<Animator>(true))
                {
                    var clips = animator.runtimeAnimatorController?.animationClips;
                    var idle = clips?.FirstOrDefault(clip => clip.name.Equals("Idle", StringComparison.OrdinalIgnoreCase))
                        ?? clips?.FirstOrDefault(clip => clip.name.Contains("Idle", StringComparison.OrdinalIgnoreCase));
                    if (idle != null) idle.SampleAnimation(animator.gameObject, isBoss ? idle.length * .23f : 0);
                }
                foreach (var original in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (!original.enabled || !original.gameObject.activeInHierarchy) continue;
                    MeshRenderer renderer;
                    if (original is SkinnedMeshRenderer skin)
                    {
                        var baked = new Mesh();
                        bakedMeshes.Add(baked);
                        // The baked vertices already reflect the rig scale.
                        skin.BakeMesh(baked, false);
                        baked.RecalculateBounds();
                        var meshObject = new GameObject("Portrait " + skin.name, typeof(MeshFilter), typeof(MeshRenderer));
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(meshObject, model.scene);
                        meshObject.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                        meshObject.transform.SetParent(model.transform, true);
                        meshObject.layer = skin.gameObject.layer;
                        meshObject.GetComponent<MeshFilter>().sharedMesh = baked;
                        renderer = meshObject.GetComponent<MeshRenderer>();
                        renderer.sharedMaterials = skin.sharedMaterials;
                        skin.enabled = false;
                    }
                    else if (original is MeshRenderer meshRenderer && original.TryGetComponent<MeshFilter>(out var filter)
                        && filter.sharedMesh != null && original.GetComponent<TMP_Text>() == null
                        && original.name is not ("AshSurface" or "StateCue") && !original.name.StartsWith("SectorLabel", StringComparison.Ordinal))
                        renderer = meshRenderer;
                    else
                    {
                        original.enabled = false;
                        continue;
                    }
                    renderers.Add(renderer);
                    if (original.name is "AshGuardianSword" or "ExecutionerAxe") heldWeapons.Add(renderer);
                }
                Require(renderers.Count > 0, "Portrait has no mesh: " + name);
                preview.ambientColor = isBoss ? new Color(.37f, .40f, .46f) : new Color(.42f, .44f, .5f);
                var cameraObject = new GameObject("PortraitCamera", typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, model.scene);
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.nearClipPlane = .02f;
                camera.farClipPlane = 100f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.overrideSceneCullingMask = UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(model.scene);
                for (int light = 0; light < 2; light++)
                {
                    var lightObject = new GameObject("PortraitLight" + light, typeof(Light));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lightObject, model.scene);
                    var source = lightObject.GetComponent<Light>();
                    source.type = LightType.Directional;
                    if (isBoss)
                    {
                        source.intensity = light == 0 ? 1.08f : .72f;
                        source.color = light == 0 ? new Color(.91f, .95f, 1f) : new Color(1f, .76f, .56f);
                        source.transform.rotation = Quaternion.LookRotation(light == 0
                            ? new Vector3(.58f, -.52f, -.85f) : new Vector3(-.78f, -.50f, .29f));
                    }
                    else
                    {
                        source.intensity = light == 0 ? 1.8f : 1.2f;
                        source.color = light == 0 ? new Color(.85f, .9f, 1) : new Color(1, .72f, .43f);
                        source.transform.rotation = light == 0 ? Quaternion.Euler(35, 150, 0) : Quaternion.Euler(320, 30, 0);
                    }
                }
                Vector3 toCamera = isBoss ? Quaternion.Euler(6, frame.Yaw, 0) * Vector3.forward : new Vector3(.65f, .25f, 2f).normalized;
                Quaternion rotation = Quaternion.LookRotation(-toCamera, Vector3.up);
                var bounds = PortraitBounds(renderers, Quaternion.Inverse(rotation));
                if (renderFull)
                {
                    var resolution = isBoss ? new Vector2(864, 768) : new Vector2(768, 768);
                    camera.aspect = resolution.x / resolution.y;
                    camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x / camera.aspect) * (isBoss ? 1.09f : 1.24f);
                    camera.transform.SetPositionAndRotation(rotation * bounds.center + toCamera * 10, rotation);
                    UiSmithChecks.Capture(camera, resolution, output, true);
                }
                if (renderContract)
                {
                    foreach (var weapon in heldWeapons) weapon.enabled = false;
                    var head = model.GetComponentsInChildren<Transform>().FirstOrDefault(bone => bone.name == "Head");
                    Vector3 focus = head != null
                        ? head.position + frame.Offset
                        : rotation * new Vector3(bounds.center.x, bounds.max.y - frame.Height * .42f, bounds.center.z);
                    var resolution = new Vector2(644, 768);
                    camera.aspect = resolution.x / resolution.y;
                    camera.orthographicSize = frame.Height * .5f;
                    camera.transform.SetPositionAndRotation(focus + toCamera * 10, rotation);
                    UiSmithChecks.Capture(camera, resolution, contractOutput, true);
                }
            }
            finally
            {
                preview.Cleanup();
                foreach (var mesh in bakedMeshes) UnityEngine.Object.DestroyImmediate(mesh);
            }
            if (renderFull) Import(output, false);
            if (renderContract) Import(contractOutput, false);
        }

        private static Bounds PortraitBounds(List<MeshRenderer> renderers, Quaternion view)
        {
            var projection = Matrix4x4.Rotate(view);
            Bounds result = default;
            for (int i = 0; i < renderers.Count; i++)
            {
                var filter = renderers[i].GetComponent<MeshFilter>();
                var mesh = filter.sharedMesh;
                Vector3[] points;
                if (mesh.isReadable) points = mesh.vertices;
                else
                {
                    var box = mesh.bounds;
                    points = new Vector3[8];
                    for (int corner = 0; corner < points.Length; corner++)
                        points[corner] = new Vector3(
                            (corner & 1) == 0 ? box.min.x : box.max.x,
                            (corner & 2) == 0 ? box.min.y : box.max.y,
                            (corner & 4) == 0 ? box.min.z : box.max.z);
                }
                var part = GeometryUtility.CalculateBounds(points, projection * filter.transform.localToWorldMatrix);
                if (i == 0) result = part;
                else result.Encapsulate(part);
            }
            return result;
        }

        private static void CreateArt()
        {
            if (!AssetDatabase.IsValidFolder(Art.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/07_UI", "Upgrade");
            foreach (string name in new[] { "Parchment", "PosterFrame", "Seal", "Lock", "Rank", "Crown", "Flame", "Terrain", "Ring" })
            {
                string path = Art + name + ".png"; if (File.Exists(path)) continue;
                int size = name == "Parchment" || name == "PosterFrame" ? 256 : 96;
                var image = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + .5f) / size, (y + .5f) / size); var q = p - Vector2.one * .5f;
                    float r = q.magnitude, edge = Mathf.Min(p.x, 1-p.x, p.y, 1-p.y);
                    float noise = Mathf.PerlinNoise(p.x * 45, p.y * 45), a = 0, value = 1;
                    if (name == "Parchment") { a = edge > .009f + noise * .012f ? 1 : 0; value = .84f + noise * .12f - .15f * Mathf.Exp(-edge * 22); }
                    if (name == "PosterFrame") a = edge > .026f && edge < .035f || edge > .048f && edge < .052f ? 1 : 0;
                    if (name == "Seal") { float radius = .39f + .025f * Mathf.Sin(Mathf.Atan2(q.y, q.x) * 14); a = r < radius || Mathf.Abs(q.x) < .13f && p.y < .25f ? 1 : 0; value = .75f + noise * .25f; }
                    if (name == "Ring") a = Mathf.Abs(r - .43f) < .034f ? 1 : 0;
                    if (name == "Lock") a = p.x > .2f && p.x < .8f && p.y > .16f && p.y < .55f || Mathf.Abs(r - .23f) < .05f && p.y > .48f ? 1 : 0;
                    if (name == "Rank") a = Mathf.Abs(q.x) + Mathf.Abs(q.y) < .38f && Mathf.Abs(q.x) + Mathf.Abs(q.y) > .27f ? 1 : 0;
                    if (name == "Crown") a = p.y > .22f && p.y < .65f && Mathf.Abs(q.x) < .33f && (p.y < .35f || Mathf.Abs(q.x) > .25f || Mathf.Abs(q.x) < .045f) ? 1 : 0;
                    if (name == "Flame") a = Mathf.Abs(p.x - (.5f + .08f * Mathf.Sin(p.y * 8))) < .3f * (1-p.y) && p.y > .13f && p.y < .89f ? 1 : 0;
                    if (name == "Terrain") a = Mathf.Abs(q.x) > .09f && Mathf.Abs(q.y) > .09f && Mathf.Abs(q.x) < .34f && Mathf.Abs(q.y) < .34f ? 1 : 0;
                    pixels[y * size + x] = new Color(value, value, value, a);
                }
                image.SetPixels(pixels); image.Apply(); File.WriteAllBytes(path, image.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(image);
                Import(path, name == "Parchment" || name == "PosterFrame");
            }
        }

        public static void CreateSmithArt() => CreateResourceArt(new[] { "GuildFragment", "AshSword" });
        public static void CreateJournalArt() => CreateResourceArt(new[] { "CryptSteel", "RuinShard" });

        private static void CreateResourceArt(IEnumerable<string> names = null)
        {
            const int size = 128;
            foreach (string name in names ?? ResourceIconNames)
            {
                var paths = ResourcePaths(name);
                var image = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + .5f) / size, (y + .5f) / size);
                    float distance = 1;
                    foreach (var path in paths) for (int i = 1; i < path.Length; i++)
                    {
                        var edge = path[i] - path[i - 1];
                        var closest = path[i - 1] + edge * Mathf.Clamp01(Vector2.Dot(p - path[i - 1], edge) / edge.sqrMagnitude);
                        distance = Mathf.Min(distance, Vector2.Distance(p, closest));
                    }
                    float alpha = Mathf.Clamp01((.027f + .5f / size - distance) * size);
                    float metal = .72f + .28f * p.y;
                    pixels[y * size + x] = new Color(metal, metal, metal, alpha);
                }
                image.SetPixels(pixels); image.Apply();
                byte[] bytes = image.EncodeToPNG(); UnityEngine.Object.DestroyImmediate(image);
                string output = Art + name + ".png";
                if (File.Exists(output) && File.ReadAllBytes(output).SequenceEqual(bytes)) continue;
                File.WriteAllBytes(output, bytes); Import(output, false);
            }
        }

        private static Vector2[][] ResourcePaths(string name)
        {
            switch (name)
            {
                case "CryptSteel": return new[] { Trace(24, 17, 24, 72, 37, 87, 50, 72, 50, 17, 24, 17),
                    Trace(56, 17, 56, 61, 69, 76, 82, 61, 82, 17, 56, 17), Trace(31, 32, 43, 32), Trace(63, 32, 75, 32) };
                case "RuinShard": return new[] { Trace(46, 91, 69, 69, 58, 48, 69, 19, 38, 11, 20, 44, 35, 57, 46, 91),
                    Trace(46, 91, 44, 58, 58, 48, 38, 11), Trace(35, 57, 44, 58), Trace(77, 53, 90, 39, 79, 25, 72, 39, 77, 53) };
                case "GuildFragment": return new[] { Trace(48, 90, 66, 69, 51, 44, 33, 66, 48, 90),
                    Trace(22, 56, 39, 37, 29, 13, 12, 31, 22, 56), Trace(72, 57, 88, 37, 76, 13, 59, 32, 72, 57) };
                case "AshSword": return ResourcePaths("Sword").Concat(new[] { Trace(24, 48, 14, 60, 22, 80, 28, 65, 24, 48),
                    Trace(77, 50, 71, 65, 79, 85, 87, 67, 77, 50) }).ToArray();
                case "Coin": return new[] { Ellipse(44, 48, 31, 34), Ellipse(44, 48, 21, 24),
                    Trace(72, 78, 82, 67, 87, 49, 82, 27, 71, 17), Trace(44, 62, 54, 48, 44, 34, 34, 48, 44, 62) };
                case "Experience": return new[] { Trace(49, 21, 18, 28, 18, 69, 38, 65), Trace(51, 21, 82, 28, 82, 69, 62, 65),
                    Trace(24, 36, 41, 32), Trace(59, 32, 76, 36), Trace(50, 24, 50, 54),
                    Trace(50, 88, 56, 76, 69, 70, 56, 64, 50, 52, 44, 64, 31, 70, 44, 76, 50, 88) };
                case "Level": return new[] { Trace(22, 76, 50, 88, 78, 76, 74, 42, 65, 25, 50, 13, 35, 25, 26, 42, 22, 76),
                    Trace(36, 55, 50, 65, 64, 55), Trace(36, 40, 50, 50, 64, 40) };
                case "Iron": return new[] { Trace(14, 44, 33, 70, 71, 70, 86, 44, 69, 26, 31, 26, 14, 44),
                    Trace(14, 44, 86, 44), Trace(33, 70, 40, 44, 31, 26), Trace(71, 70, 63, 44, 69, 26) };
                case "Fang": return new[] { Trace(26, 81, 52, 86, 75, 69, 72, 48, 59, 29, 32, 12, 40, 35, 40, 54, 26, 81),
                    Trace(34, 72, 62, 68, 59, 48, 48, 32) };
                case "Core": return new[] { Trace(50, 89, 78, 70, 84, 43, 65, 16, 36, 16, 16, 43, 22, 70, 50, 89),
                    Trace(22, 70, 50, 60, 78, 70), Trace(16, 43, 42, 39, 36, 16), Trace(84, 43, 58, 39, 65, 16),
                    Trace(50, 89, 42, 39, 50, 25, 58, 39, 50, 89) };
                case "Sword":
                case "Might":
                    var sword = new[] { Trace(50, 91, 60, 75, 58, 37, 42, 37, 40, 75, 50, 91), Trace(50, 79, 50, 41),
                        Trace(27, 31, 34, 37, 66, 37, 73, 31), Trace(44, 31, 44, 15, 56, 15, 56, 31), Trace(42, 10, 58, 10) };
                    return name == "Sword" ? sword : sword.Concat(new[] { Trace(24, 72, 15, 80), Trace(76, 72, 85, 80), Trace(22, 54, 10, 54), Trace(78, 54, 90, 54) }).ToArray();
                case "Shield":
                case "Challenge":
                    var shield = new[] { Trace(18, 79, 50, 88, 82, 79, 77, 43, 65, 25, 50, 13, 35, 25, 23, 43, 18, 79),
                        Trace(29, 70, 50, 76, 71, 70, 67, 45, 50, 28, 33, 45, 29, 70), Ellipse(50, 51, 9, 10) };
                    return name == "Shield" ? shield : shield.Concat(new[] { Trace(38, 92, 50, 96, 62, 92), Trace(10, 63, 4, 70), Trace(90, 63, 96, 70) }).ToArray();
                case "Flask": return new[] { Trace(38, 88, 62, 88, 62, 77, 57, 77, 57, 64, 74, 44, 78, 27, 66, 13, 34, 13, 22, 27, 26, 44, 43, 64, 43, 77, 38, 77, 38, 88),
                    Trace(43, 77, 57, 77), Trace(29, 37, 71, 37), Trace(33, 27, 38, 21) };
                case "Breath": return new[] { Trace(14, 66, 52, 66, 63, 73, 63, 84, 54, 89, 45, 84),
                    Trace(12, 49, 77, 49, 87, 56, 87, 67, 78, 73), Trace(22, 32, 54, 32, 65, 25, 65, 17, 56, 11, 47, 17) };
                default: throw new InvalidOperationException("Unknown UI resource icon: " + name);
            }
        }

        private static Vector2[] Trace(params float[] coordinates)
        {
            var points = new Vector2[coordinates.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(coordinates[i * 2], coordinates[i * 2 + 1]) / 100;
            return points;
        }

        private static Vector2[] Ellipse(float x, float y, float width, float height)
        {
            var points = new Vector2[33];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * Mathf.PI * 2 / 32;
                points[i] = new Vector2(x + Mathf.Cos(angle) * width, y + Mathf.Sin(angle) * height) / 100;
            }
            return points;
        }

        private static void Import(string path, bool sliced)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path); importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp; importer.textureCompression = TextureImporterCompression.CompressedHQ;
            if (ResourceIconNames.Contains(Path.GetFileNameWithoutExtension(path)) || path.EndsWith("GuildFragment.png") || path.EndsWith("AshSword.png") ||
                path.EndsWith("CryptSteel.png") || path.EndsWith("RuinShard.png")) importer.textureCompression = TextureImporterCompression.Uncompressed;
            if (sliced) importer.spriteBorder = new Vector4(20, 20, 20, 20);
            importer.SaveAndReimport();
        }

        public static string OriginalReferences(Canvas canvas)
        {
            var result = new List<string>();
            foreach (var component in canvas.GetComponents<MonoBehaviour>().Where(c => c is TrialHud || c is ExpeditionHud))
            {
                var property = new SerializedObject(component).GetIterator();
                while (property.NextVisible(true)) if (property.propertyType == SerializedPropertyType.ObjectReference)
                    result.Add(component.GetType().Name + property.propertyPath + ":" + (property.objectReferenceValue != null ? property.objectReferenceValue.GetEntityId().ToString() : "null"));
            }
            foreach (var control in canvas.GetComponentsInChildren<UnityEngine.UI.Selectable>(true).Where(c => !c.name.StartsWith("Poster") && !c.name.StartsWith("Journal") && !(c is UnityEngine.UI.Scrollbar)))
            {
                var button = control as UnityEngine.UI.Button; var slider = control as UnityEngine.UI.Slider; var toggle = control as UnityEngine.UI.Toggle;
                result.Add(control.name + (button != null ? JsonUtility.ToJson(button.onClick) : slider != null ? JsonUtility.ToJson(slider.onValueChanged) + slider.minValue + ":" + slider.maxValue : toggle != null ? JsonUtility.ToJson(toggle.onValueChanged) : ""));
            }
            return string.Join("\n", result);
        }

        [MenuItem("Contract Slayers/UI/Validate Illustrated Upgrade (Edit Mode)")]
        public static void Check()
        {
            if (UiPresentationSetup.UsesGuildPresentation()) { UiPresentationChecks.Run(); return; }
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode only.");
            Require(UiUpgradeView.CooldownFraction(ActiveAbility.Impulso, 25) == 1 && UiUpgradeView.CooldownFraction(ActiveAbility.Aliento, 15) == .5f &&
                UiUpgradeView.CooldownFraction(ActiveAbility.ReturnStep, 0) == 0 && UiUpgradeView.CooldownFraction(ActiveAbility.Impulso, -1) == 0,
                "Radial cooldown must use the equipped ability and clamp to its range.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var view = prefab.GetComponentInChildren<UiUpgradeView>(true);
            var field = new SerializedObject(view).GetIterator();
            while (field.NextVisible(true)) if (field.propertyType == SerializedPropertyType.ObjectReference)
                Require(field.objectReferenceValue != null, "Missing illustrated UI binding: " + field.propertyPath);
            foreach (var image in prefab.GetComponentsInChildren<UnityEngine.UI.Image>(true).Where(x => AssetDatabase.GetAssetPath(x.sprite).StartsWith(Art)))
                Require(!image.raycastTarget || image.name == "Parchment" && image.transform.parent.name.StartsWith("Poster") ||
                    image.TryGetComponent<UnityEngine.UI.Selectable>(out var selectable) && selectable.targetGraphic == image ||
                    image.GetComponent<UnityEngine.UI.Mask>() != null || image.GetComponentInParent<UnityEngine.UI.Scrollbar>(true) != null, "Decoration captures input: " + image.name);
            Require(view.GetComponent<Canvas>().GetComponent<UnityEngine.UI.GraphicRaycaster>() != null, "Keep the UI raycaster.");
            for (int i = 0; i < PortraitNames.Length; i++) Require(Sprite(PortraitNames[i] + "Portrait") != null, "Missing real prefab portrait.");
            var uniqueIcons = new HashSet<string>();
            foreach (string name in ResourceIconNames)
            {
                Require(Sprite(name) != null, "Missing resource icon: " + name);
                Require(uniqueIcons.Add(Convert.ToBase64String(File.ReadAllBytes(Art + name + ".png"))), "Resource icons must have distinct silhouettes: " + name);
            }
            Require(!Fusion.NetworkRunner.Instances.Any(), "UI checks must never start a network runner.");
            UiThemeChecks.Run();
            foreach (var resolution in new[] { new Vector2(1920, 1080), new Vector2(1024, 768), new Vector2(2560, 1080) })
            {
                Preview(ExpeditionScreen.Main, 0, resolution);
                Preview(ExpeditionScreen.Smith, 0, resolution, resolution.x == 2560, resolution.x == 1024 ? 1 : resolution.x == 2560 ? 3 : 0);
            }
            Preview(ExpeditionScreen.Contracts, 0, new Vector2(1920, 1080));
            Preview(ExpeditionScreen.Contracts, 4, new Vector2(1024, 768));
            Preview(ExpeditionScreen.Contracts, 4, new Vector2(2560, 1080), true);
            Preview(ExpeditionScreen.Record, 0, new Vector2(1920, 1080));
            foreach (var resolution in new[] { new Vector2(1920, 1080), new Vector2(1024, 768), new Vector2(2560, 1080) })
                foreach (var screen in new[] { ExpeditionScreen.Pause, ExpeditionScreen.Join, ExpeditionScreen.Room, ExpeditionScreen.Training, ExpeditionScreen.Options, ExpeditionScreen.Result })
                    Preview(screen, 0, resolution);
            Require(!Fusion.NetworkRunner.Instances.Any(), "No peers may be created by preview checks.");
            Debug.Log("Illustrated UI checks passed: bindings, input-safe art, cooldown boundaries, original UI regression and isolated layout fixtures at three resolutions. No gameplay or personal profiles used.");
        }

        public static void Preview(ExpeditionScreen screen, int contractIndex, Vector2 resolution, bool largeWallet = false, int equipmentRank = 0,
            AttemptPhase result = AttemptPhase.Victory, bool pendingSave = false, bool progressionFixture = false, string capturePath = null)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit-mode preview only.");
            var preview = new PreviewRenderUtility();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            string fixture = Path.Combine(Path.GetTempPath(), "cs-ui-preview-" + Guid.NewGuid().ToString("N"));
            GameObject root = null;
            try
            {
                root = preview.InstantiatePrefabInScene(source);
                foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                var session = root.GetComponentInChildren<TrialSession>(true);
                // Initial identity persistence is confined to this disposable preview fixture.
                var progression = new PlayerProgression(new ProfileStore(Path.Combine(fixture, "hunter.json")));
                progression.Profile.Coins = largeWallet ? int.MaxValue : 500;
                progression.Profile.GuildFragments = largeWallet ? int.MaxValue : 8;
                progression.Profile.CreditedPm = 10;
                progression.Profile.Iron = largeWallet ? int.MaxValue : 12;
                progression.Profile.Fangs = 7; progression.Profile.Cores = 3;
                progression.Profile.SwordRank = equipmentRank; progression.Profile.ShieldRank = equipmentRank;
                if (progressionFixture && screen != ExpeditionScreen.Result)
                {
                    progression.Profile.TutorialSkipped = true;
                    progression.Profile.CreditedPm = 30;
                    foreach (string boss in CampaignRules.BossIds)
                    {
                        progression.Profile.Seals.Add(boss);
                        progression.Profile.Hunts.Add(new HuntRecord { BossId = boss, Victories = 10, Defeats = 2, NoDamageWins = 2, NoHealingWins = 3,
                            BestSeconds = new[] { 90f, 100f, 110f, 120f } });
                    }
                    progression.Profile.Achievements.Add("ash-guardian:perfect-guard");
                    progression.Profile.EquippedAbility = "replica-de-ceniza";
                    CampaignRules.Synchronize(progression.Profile);
                }
                if (screen == ExpeditionScreen.Result)
                {
                    var contract = session.Contracts.ElementAtOrDefault(contractIndex) ?? session.Contract;
                    typeof(TrialSession).GetField("contract", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .SetValue(session, contract);
                    var receipt = HuntResultRules.Create(progression.Profile.ProfileId, Guid.NewGuid().ToString("N"),
                        contract.BossNumber, result, default, 1, 90, true);
                    if (progressionFixture && result == AttemptPhase.Victory)
                    {
                        receipt.Metrics = new HuntMetrics { Damage = 100, Phases = 3, PhaseContributions = 3, Parries = 2, ThrustParries = 2 };
                        receipt.FeatEligible = true;
                    }
                    typeof(TrialSession).GetProperty("ConfirmedResult").SetValue(session, receipt);
                    typeof(TrialSession).GetProperty("Status").SetValue(session, "Resultado confirmado · Guardado pendiente");
                    if (!pendingSave)
                    {
                        Require(progression.TryReward(receipt, out var applied), "Preview result fixture must save.");
                        typeof(TrialSession).GetProperty("AppliedReward").SetValue(session, applied);
                    }
                }
                string profileBefore = JsonUtility.ToJson(progression.Profile);
                string contractBefore = session.Contract.Id;
                typeof(TrialSession).GetProperty("Progression").SetValue(session, progression);
                var canvas = root.GetComponentInChildren<Canvas>(true);
                var view = canvas.GetComponent<UiUpgradeView>(); var hud = canvas.GetComponent<ExpeditionHud>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(ExpeditionHud).GetField("screen", flags).SetValue(hud, screen);
                typeof(ExpeditionHud).GetField("contractIndex", flags).SetValue(hud, contractIndex);
                typeof(ExpeditionHud).GetField("presentation", flags).SetValue(hud, view);
                foreach (Transform child in canvas.transform) child.gameObject.SetActive(child.name == "ExpeditionMenu");
                typeof(ExpeditionHud).GetMethod("RenderScreen", flags).Invoke(hud, null);
                var menu = canvas.transform.Find("ExpeditionMenu"); menu.GetComponent<UiPanelMotion>().Advance(1);
                Require(menu.GetComponentsInChildren<UiSurfaceEffect>(true).All(effect => !effect.raycastTarget) &&
                    menu.Find("PanelAtmosphere") != null, "Menu VFX must use one non-interactive atmosphere layer.");
                canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = preview.camera;
                canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
                var rect = (RectTransform)canvas.transform;
                float scale = Mathf.Min(resolution.x / 1920, resolution.y / 1080);
                rect.sizeDelta = resolution / scale; rect.position = Vector3.zero; rect.rotation = Quaternion.identity; rect.localScale = Vector3.one;
                foreach (var text in canvas.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases();
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)menu.Find("Actions"));
                foreach (var fitter in menu.GetComponentsInChildren<UnityEngine.UI.ContentSizeFitter>())
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)fitter.transform);
                Canvas.ForceUpdateCanvases();
                if (view.HasGuildPresentation)
                {
                    Require(menu.Find("ScreenContent/" + screen) != null, "The redesigned page must render.");
                    var studio = typeof(UiUpgradeView).GetField("previewStage", flags).GetValue(view);
                    if (studio != null)
                        studio.GetType().GetMethod("Draw", flags).Invoke(studio, new object[] { 8f, true });
                }
                else if (screen == ExpeditionScreen.Contracts)
                {
                    hud.BrowseContract(contractIndex);
                    Require(session.Contract.Id == contractBefore && profileBefore == JsonUtility.ToJson(progression.Profile), "Browsing must not propose a contract or change a profile.");
                    CheckBoardRegions((RectTransform)menu);
                    var values = new SerializedObject(view).FindProperty("walletValues");
                    Require(((TMP_Text)values.GetArrayElementAtIndex(0).objectReferenceValue).text == progression.Profile.Coins.ToString(), "Wallet must show the current balance, not expected payment.");
                }
                if (!view.HasGuildPresentation && screen == ExpeditionScreen.Main)
                {
                    CheckRegions((RectTransform)menu.Find("IllustratedGallery"), new[] { "Portrait", "Caption" });
                    CheckRegions((RectTransform)menu, new[] { "Title", "Description", "Actions", "IllustratedGallery" });
                }
                if (!view.HasGuildPresentation && screen == ExpeditionScreen.Options)
                {
                    var options = (RectTransform)menu.Find("Options");
                    foreach (var slider in options.GetComponentsInChildren<UnityEngine.UI.Slider>())
                    {
                        UiSmithChecks.Inset(options, (RectTransform)slider.transform, 16);
                        Require(slider.handleRect.rect.height == 44, "Options handles must not stretch between rows.");
                    }
                    CheckRegions(options, new[] { "Slider0", "Slider1", "Slider2", "Slider3", "Slider4", "InterfaceVolume", "InvertY", "ReducedMotion" });
                    UiSmithChecks.Inset(options, (RectTransform)options.Find("ReducedMotion"), 16);
                }
                if (!view.HasGuildPresentation && screen == ExpeditionScreen.Smith)
                {
                    Require(!menu.Find("Description").gameObject.activeSelf && !menu.Find("IllustratedGallery").gameObject.activeSelf, "Smith must use its dedicated resource and recipe panels.");
                    CheckRegions((RectTransform)menu.Find("SmithPanel"), new[] { "Wallet", "Equipment0", "Equipment1", "Variants", "StatusPlate" });
                    var data = new SerializedObject(view);
                    Require(((TMP_Text)data.FindProperty("smithWalletValues").GetArrayElementAtIndex(0).objectReferenceValue).text == progression.Profile.Coins.ToString(), "Smith wallet must show the live balance.");
                    Require(((TMP_Text)data.FindProperty("smithRanks").GetArrayElementAtIndex(0).objectReferenceValue).text.Contains(equipmentRank + " / 3"), "Smith must show the current equipment rank.");
                    Require(profileBefore == JsonUtility.ToJson(progression.Profile), "Rendering smith must never purchase or mutate a profile.");
                }
                var corners = new Vector3[4]; ((RectTransform)menu).GetWorldCorners(corners);
                foreach (var corner in corners) Require(rect.rect.Contains(rect.InverseTransformPoint(corner)), "Menu exceeds logical canvas at " + resolution);
                foreach (var text in menu.GetComponentsInChildren<TMP_Text>().Where(t => t.text.Length > 0 && t.name != "GuildFooter"))
                {
                    text.ForceMeshUpdate();
                    Require(!text.isTextOverflowing, screen + " text exceeds its box: " + text.name + " " + text.rectTransform.rect.size + " preferred " + text.preferredWidth + "/" + text.preferredHeight + " margin " + text.margin);
                }
                if (capturePath != null)
                {
                    var cameraObject = new GameObject("MenuSpacingPreviewCamera", typeof(Camera));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, canvas.gameObject.scene);
                    var captureCamera = cameraObject.GetComponent<Camera>(); captureCamera.enabled = false;
                    captureCamera.orthographic = true; captureCamera.orthographicSize = rect.rect.height / 2;
                    captureCamera.transform.position = new Vector3(0, 0, -100);
                    captureCamera.nearClipPlane = .01f; captureCamera.farClipPlane = 1000;
                    captureCamera.aspect = resolution.x / resolution.y;
                    captureCamera.overrideSceneCullingMask = UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(canvas.gameObject.scene);
                    captureCamera.clearFlags = CameraClearFlags.SolidColor; captureCamera.backgroundColor = new Color(.035f, .043f, .055f);
                    canvas.worldCamera = captureCamera;
                    foreach (var effect in menu.GetComponentsInChildren<UiSurfaceEffect>()) effect.Advance(.26f);
                    foreach (var graphic in menu.GetComponentsInChildren<UnityEngine.UI.Graphic>()) graphic.SetAllDirty();
                    Canvas.ForceUpdateCanvases();
                    UiSmithChecks.Capture(captureCamera, resolution, capturePath);
                }
            }
            finally
            {
                if (root != null && root.GetComponentInChildren<UiUpgradeView>(true) is UiUpgradeView view)
                    typeof(UiUpgradeView).GetMethod("ReleasePreviews", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
                UiArtDirectionChecks.ReleasePreview(root);
                preview.Cleanup();
                string absolute = Path.GetFullPath(fixture);
                Require(Path.GetDirectoryName(absolute).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(absolute).StartsWith("cs-ui-preview-", StringComparison.Ordinal), "Preview cleanup must stay inside its fixture.");
                if (Directory.Exists(absolute)) Directory.Delete(absolute, true);
            }
        }

        private static void CheckRegions(RectTransform parent, string[] names)
        {
            var bounds = new List<UnityEngine.Rect>();
            foreach (string name in names)
            {
                var region = (RectTransform)parent.Find(name); var corners = new Vector3[4]; region.GetWorldCorners(corners);
                if (!region.gameObject.activeInHierarchy) continue;
                var min = (Vector2)parent.InverseTransformPoint(corners[0]); var max = (Vector2)parent.InverseTransformPoint(corners[2]);
                var rect = UnityEngine.Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                Require(min.x >= parent.rect.xMin - .1f && min.y >= parent.rect.yMin - .1f &&
                    max.x <= parent.rect.xMax + .1f && max.y <= parent.rect.yMax + .1f, "UI region exceeds its panel: " + name);
                foreach (var previous in bounds) Require(!rect.Overlaps(previous), "UI regions must not overlap in " + parent.name + ": " + name);
                bounds.Add(rect);
            }
        }

        private static void CheckBoardRegions(RectTransform menu)
        {
            Require(!menu.Find("GuildFooter").gameObject.activeSelf, "The decorative footer must not compete with board resources.");
            var board = menu.Find("HuntBoard");
            var regions = new[] { (RectTransform)board.Find("PreparationScroll"), (RectTransform)board.Find("PaymentStrip"), (RectTransform)board.Find("WalletStrip") };
            var bounds = new List<Rect>();
            foreach (var region in regions)
            {
                var corners = new Vector3[4]; region.GetWorldCorners(corners);
                var min = (Vector2)menu.InverseTransformPoint(corners[0]); var max = (Vector2)menu.InverseTransformPoint(corners[2]);
                var rect = UnityEngine.Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                Require(menu.rect.Contains(min) && menu.rect.Contains(max), "Board region exceeds the menu: " + region.name);
                foreach (var previous in bounds) Require(!rect.Overlaps(previous), "Board preparation, payment and wallet must never overlap.");
                bounds.Add(rect);
            }
        }

        private static void Set(UnityEngine.Object target, string name, UnityEngine.Object value) => TrialSetup.Set(target, name, value);
        private static void ScrollText(Transform parent, string name, TMP_Text text, float x, float y, float width, float height)
        {
            var root = Rect(parent, name, x, y, width, height);
            var viewport = Rect(root, "Viewport", 0, 0, width - 20, height);
            // Mask and Image share the viewport so the stencil clips long translated/room descriptions.
            var viewportImage = viewport.GetComponent<UnityEngine.UI.Image>() ?? viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
            viewportImage.sprite = null; viewportImage.color = Color.white; viewportImage.raycastTarget = true;
            var mask = viewport.GetComponent<UnityEngine.UI.Mask>() ?? viewport.gameObject.AddComponent<UnityEngine.UI.Mask>(); mask.showMaskGraphic = false;
            var content = Rect(viewport, "Content", 0, 0, width - 20, height);
            var layout = content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>() ?? content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            var fitter = content.GetComponent<UnityEngine.UI.ContentSizeFitter>() ?? content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            text.transform.SetParent(content, false); text.enableAutoSizing = false;
            var track = Rect(root, "ScrollTrack", width - 12, 0, 10, height);
            var handle = Image(track, "Handle", "Parchment", 0, 0, 10, 42, Gold);
            handle.rectTransform.anchorMin = Vector2.zero; handle.rectTransform.anchorMax = Vector2.one;
            handle.rectTransform.pivot = Vector2.one * .5f; handle.rectTransform.sizeDelta = handle.rectTransform.anchoredPosition = Vector2.zero;
            var scrollbar = track.GetComponent<UnityEngine.UI.Scrollbar>() ?? track.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();
            scrollbar.handleRect = handle.rectTransform; scrollbar.targetGraphic = handle; scrollbar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
            handle.raycastTarget = true;
            if (track.GetComponent<UiControlFeedback>() == null) track.gameObject.AddComponent<UiControlFeedback>().Cue = UiSound.Hover;
            var scroll = root.GetComponent<UnityEngine.UI.ScrollRect>() ?? root.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 24;
            scroll.verticalScrollbar = scrollbar; scroll.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.AutoHide;
        }
        private static void SetObjects(UnityEngine.Object target, string name, UnityEngine.Object[] values)
        {
            var so = new SerializedObject(target); var field = so.FindProperty(name); field.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) { Require(values[i] != null, "Missing UI resource: " + name); field.GetArrayElementAtIndex(i).objectReferenceValue = values[i]; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Assign(SerializedProperty parent, string field, UnityEngine.Object value) => parent.FindPropertyRelative(field).objectReferenceValue = value;
        private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>((name == "Chevron" ? "Assets/07_UI/Icons/" : Art) + name + ".png");
        private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = parent.Find(name) as RectTransform;
            if (rect == null) { rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.gameObject.layer = 5; }
            Place(rect, x, y, width, height); return rect;
        }
        private static void Place(RectTransform rect, float x, float y, float width, float height) => Place(rect, new Vector2(0, 1), new Vector2(x, y), new Vector2(width, height));
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        { rect.anchorMin = rect.anchorMax = rect.pivot = anchor; rect.anchoredPosition = position; rect.sizeDelta = size; }
        private static UnityEngine.UI.Image Image(Transform parent, string name, string sprite, float x, float y, float width, float height, Color color)
        {
            var rect = Rect(parent, name, x, y, width, height); var image = rect.GetComponent<UnityEngine.UI.Image>() ?? rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = Sprite(sprite); image.color = color; image.raycastTarget = false;
            image.type = sprite == "Parchment" || sprite == "PosterFrame" ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            return image;
        }
        private static TMP_Text Text(Transform parent, string name, string content, float x, float y, float width, float height, float size, Color color, bool heading = false)
        {
            var text = parent.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t.name == name);
            var rect = text != null ? text.rectTransform : Rect(parent, name, x, y, width, height);
            rect.SetParent(parent, false); Place(rect, x, y, width, Mathf.Max(height, size * (heading ? 1.55f : 1.35f)));
            if (text == null) text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = content; text.font = heading ? Heading : Body; text.fontSize = text.fontSizeMax = size; text.fontSizeMin = size - 1; text.enableAutoSizing = true;
            text.color = color; text.raycastTarget = false; text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }
        private static void Hide(Transform parent, string name) { var child = parent.Find(name); if (child != null) child.gameObject.SetActive(false); }
        private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
