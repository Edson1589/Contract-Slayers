using System;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class UiJournalSetup
    {
        private static readonly Color Gold = UiPalette.Gold, Paper = UiPalette.Paper, Muted = UiPalette.Muted, Steel = UiPalette.Steel;
        private static TMP_FontAsset Heading => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/07_UI/Fonts/Oswald SDF.asset");
        private static TMP_FontAsset Body => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        internal static readonly string[] NodeIcons = { "Sword", "Might", "Shield", "Sword", "AshSword", "Shield", "Challenge", "Shield", "Breath", "Challenge", "Flask", "Breath", "Breath", "Fang", "Breath", "Experience", "Might", "Flask", "Ring", "Experience" };
        internal static readonly string[] TechniqueIcons = { "Might", "Breath", "Challenge", "AshSword", "Fang", "Shield", "Sword", "Crown" };

        [MenuItem("Contract Slayers/UI/Apply Hunter Journal Presentation")]
        public static void Apply()
        {
            if (UiPresentationSetup.UsesGuildPresentation()) { UiPresentationSetup.BindArt(); return; }
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Journal styling requires Edit Mode.");
            UiIllustratedSetup.CreateJournalArt();
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var canvas = root.GetComponentInChildren<Canvas>(true);
                string before = UiIllustratedSetup.OriginalReferences(canvas);
                Build(canvas.GetComponent<UiUpgradeView>());
                Require(before == UiIllustratedSetup.OriginalReferences(canvas), "Preserve original HUD bindings and events.");
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log("Hunter journal presentation applied to ExpeditionSystems only. Profile, purchases and original controls preserved.");
        }

        public static void Build(UiUpgradeView view)
        {
            var data = new SerializedObject(view);
            var menu = ((RectTransform)data.FindProperty("menu").objectReferenceValue).transform;
            var record = Rect(menu, "RecordPanel", 40, -140, 1600, 890);
            var tree = Rect(menu, "TreePanel", 40, -140, 1600, 890);
            var actions = (RectTransform)data.FindProperty("actionList").objectReferenceValue;
            if (record.GetSiblingIndex() > actions.GetSiblingIndex()) record.SetSiblingIndex(actions.GetSiblingIndex());
            if (tree.GetSiblingIndex() > actions.GetSiblingIndex()) tree.SetSiblingIndex(actions.GetSiblingIndex());
            Set(data, "recordPanel", record.gameObject); Set(data, "treePanel", tree.gameObject);
            Set(data, "journalCheck", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Icons/Check.png"));
            Set(data, "journalPending", Sprite("Ring"));
            BuildRecord(record, data);
            BuildTree(tree, data);
            record.gameObject.SetActive(false); tree.gameObject.SetActive(false);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildTree(Transform root, SerializedObject data)
        {
            var summary = data.FindProperty("treeSummary"); summary.arraySize = 3;
            string[] labels = { "PM DISPONIBLES", "PM GANADOS", "INVERSIÓN ACTIVA" };
            for (int i = 0; i < 3; i++) summary.GetArrayElementAtIndex(i).objectReferenceValue = Badge(root, "Budget" + i, labels[i], "Experience", i * 378, 0, 360);
            var nodes = data.FindProperty("treeNodes"); nodes.arraySize = UpgradeTreeRules.Ids.Length;
            var branches = data.FindProperty("treeBranches"); branches.arraySize = 4;
            string[] names = { "OFENSIVA", "DEFENSA", "MOVILIDAD Y\nRESISTENCIA", "HABILIDADES\nESPECIALES" };
            string[] icons = { "Might", "Shield", "Breath", "Experience" };
            Color[] accents = { Hex("C49A70"), Hex("86A6AB"), Hex("99AE86"), Hex("B1A0BF") };
            for (int branch = 0; branch < 4; branch++)
            {
                var column = Plate(root, "Branch" + branch, branch * 282, -120, 270, 646);
                Image(column, "TopRule", null, 0, 0, 270, 2, accents[branch]);
                Image(column, "BranchIcon", icons[branch], 14, -18, 38, 38, accents[branch]);
                Text(column, "Name", names[branch], 64, -8, 194, 64, 21, Paper, true);
                branches.GetArrayElementAtIndex(branch).objectReferenceValue = Text(column, "Spent", "", 64, -72, 190, 26, 17, accents[branch]);
                bool mobility = branch == 2;
                int[] xs = { 10, 136, mobility ? 10 : 136, mobility ? 136 : 10, 73 };
                int[] ys = { -104, -104, -284, -284, -464 };
                if (branch < 3)
                for (int side = 0; side < 2; side++)
                {
                    Line(column, "EntryLink" + side, new Vector2(72 + side * 126, -264), new Vector2(72 + side * 126, -284), accents[branch] * new Color(1, 1, 1, .4f));
                    Line(column, "JoinLink" + side, new Vector2(72 + side * 126, -444), new Vector2(135, -456), accents[branch] * new Color(1, 1, 1, .4f));
                }
                if (branch < 3) Line(column, "FinalLink", new Vector2(135, -456), new Vector2(135, -464), accents[branch]);
                for (int local = 0; local < 5 && branch * 5 + local < UpgradeTreeRules.Ids.Length; local++)
                {
                    int index = branch * 5 + local;
                    var entry = nodes.GetArrayElementAtIndex(index);
                    var card = Choice(column, "JournalNode" + index, NodeIcons[index], xs[local], ys[local], 124, 160, entry.FindPropertyRelative("Choice"));
                    Image(card, "Icon", NodeIcons[index], 12, -10, 32, 32, Gold);
                    Text(card, "Id", UpgradeTreeRules.Ids[index], 70, -12, 34, 28, 20, accents[branch], true);
                    string[] captions = { "Filo diestro", "Golpe\ndecisivo", "Quebraguardias", "Remate de\noficio", "Réplica\nafilada", "Fortaleza", "Temple", "Guardia\nfirme", "Reponerse", "Desvío\nfirme", "Fondo", "Paso ligero", "Respiración", "Paso\nmedido", "Vuelta al\nritmo", "Ritmo", "Potencia" };
                    var name = Text(card, "Caption", captions[index], 12, -44, 100, 42, 18, Paper);
                    name.textWrappingMode = TextWrappingModes.NoWrap; name.fontSizeMin = 13;
                    Assign(entry.FindPropertyRelative("Choice"), "State", Text(card, "State", "", 12, -122, 100, 22, 13, Muted, true));
                    Assign(entry, "Rank", Text(card, "Rank", "", 12, -92, 80, 22, 14, Gold, true));
                    var pips = entry.FindPropertyRelative("Pips"); pips.arraySize = UpgradeTreeRules.MaxRank(index);
                    for (int pip = 0; pip < pips.arraySize; pip++) pips.GetArrayElementAtIndex(pip).objectReferenceValue = Image(card, "Pip" + pip, null, 12 + pip * 18, -116, 12, 3, Gold);
                    Image(card, "Lock", "Lock", 98, -96, 14, 14, Muted);
                }
            }
            var detail = Plate(root, "NodeDetail", 1140, -120, 440, 672);
            Image(detail, "TopRule", null, 0, 0, 440, 2, Gold);
            Text(detail, "Heading", "MEJORA SELECCIONADA", 24, -20, 392, 30, 20, Muted, true);
            Set(data, "treeDetailIcon", Image(detail, "Icon", "Sword", 24, -76, 64, 64, Gold));
            Set(data, "treeDetailBranch", Text(detail, "Branch", "", 104, -76, 312, 46, 17, Gold, true));
            Set(data, "treeDetailName", Text(detail, "Name", "", 24, -160, 392, 58, 34, Paper, true));
            Set(data, "treeDetailEffect", Text(detail, "Effect", "", 24, -238, 392, 88, 25, Paper));
            Set(data, "treeDetailRank", Text(detail, "Rank", "", 24, -342, 392, 60, 19, Gold));
            Set(data, "treeDetailState", Text(detail, "State", "", 24, -416, 392, 32, 16, Gold, true));
            var requirements = Plate(root, "Requirements", 1140, 0, 440, 96);
            Set(data, "treeDetailRequirement", Text(requirements, "Requirement", "", 16, -10, 408, 58, 19, Muted));
            Text(root, "TreeLegend", "SELECCIONA UN NODO PARA VER SU EFECTO  ·  DORADO: SELECCIÓN  ·  CANDADO: REQUISITO PENDIENTE", 0, -778, 1116, 24, 14, Muted, true);
            Status(root, data, "treeStatus", 1116);
        }

        private static void BuildRecord(Transform root, SerializedObject data)
        {
            var summary = data.FindProperty("recordSummary"); summary.arraySize = 4;
            string[] labels = { "PM DISPONIBLES / GANADOS", "SELLOS DE CAMPAÑA", "MONEDAS", "FRAGMENTOS DE GREMIO" };
            string[] icons = { "Experience", "Seal", "Coin", "GuildFragment" };
            for (int i = 0; i < 4; i++) summary.GetArrayElementAtIndex(i).objectReferenceValue = Badge(root, "Summary" + i, labels[i], icons[i], i * 404, 0, 384);
            var dossier = Plate(root, "BossDossier", 0, -120, 308, 660);
            Text(dossier, "Heading", "ARCHIVO DE CAZA", 16, -14, 276, 30, 20, Gold, true);
            Set(data, "recordPortrait", Image(dossier, "Portrait", "AshGuardianPortrait", 16, -56, 276, 276, Color.white));
            Image(dossier, "PortraitFrame", "PosterFrame", 16, -56, 276, 276, Gold);
            Set(data, "recordName", Text(dossier, "Name", "", 16, -346, 276, 70, 24, Paper, true));
            Set(data, "recordSeal", Image(dossier, "Seal", "Seal", 16, -424, 40, 40, Gold));
            Set(data, "recordSealText", Text(dossier, "SealText", "", 66, -426, 226, 48, 18, Gold, true));
            Text(dossier, "BrowseCaption", "CONTRATOS  /  I — V", 16, -484, 276, 28, 16, Muted, true);
            var bosses = data.FindProperty("recordBosses"); bosses.arraySize = 5;
            string[] portraits = { "AshGuardianPortrait", "HeathFangPortrait", "MonolithSentinelPortrait", "CryptExecutionerPortrait", "RuinSovereignPortrait" };
            for (int i = 0; i < 5; i++)
            {
                var choice = Choice(dossier, "JournalBoss" + i, portraits[i], 16 + i * 56, -528, 52, 56, bosses.GetArrayElementAtIndex(i));
                Text(choice, "Caption", new[] { "I", "II", "III", "IV", "V" }[i], 8, -10, 36, 32, 20, Paper, true).alignment = TextAlignmentOptions.Center;
                Image(choice, "Lock", "Lock", 36, -38, 12, 12, Muted);
                choice.Find("Icon").gameObject.SetActive(false);
            }
            var ledger = Plate(root, "HuntLedger", 332, -120, 752, 660);
            Text(ledger, "Heading", "HAZAÑAS Y RECOMPENSAS", 20, -14, 712, 30, 22, Gold, true);
            var stats = data.FindProperty("recordStats"); stats.arraySize = 4;
            string[] statLabels = { "VICTORIAS", "DERROTAS", "SIN DAÑO", "SIN CURACIONES" };
            for (int i = 0; i < 4; i++)
            {
                var stat = Rect(ledger, "Stat" + i, 20 + i * 180, -58, 172, 76);
                Image(stat, "Rule", null, 0, -74, 160, 1, Hex("3D474A"));
                stats.GetArrayElementAtIndex(i).objectReferenceValue = Text(stat, "Value", "", 0, 0, 160, 44, 28, Paper, true);
                Text(stat, "Caption", statLabels[i], 0, -47, 172, 26, 15, Muted, true);
            }
            var achievements = data.FindProperty("recordAchievements"); achievements.arraySize = 5;
            string[] titles = { "Primera victoria", "Tres victorias", "Diez victorias", "Sin curaciones", "Sin recibir daño" };
            string[] hints = { "Completa tu primera caza válida.", "Acumula tres victorias válidas.", "Acumula diez victorias válidas.", "Victoria apta, sin frascos ni vida recibida.", "Victoria apta, sin perder vida, incluido bloqueo." };
            for (int i = 0; i < 5; i++)
            {
                var row = Rect(ledger, "Achievement" + i, 20, -136 - i * 66, 712, 64);
                if (i % 2 == 0) Image(row, "Tint", null, 0, 0, 712, 64, Hex("293236"));
                var entry = achievements.GetArrayElementAtIndex(i);
                Assign(entry, "Mark", Image(row, "Mark", "Ring", 10, -20, 24, 24, Gold));
                Text(row, "Name", titles[i], 46, -8, 388, 28, 20, Paper);
                Text(row, "Criteria", hints[i], 46, -38, 500, 20, 14, Muted);
                Assign(entry, "State", Text(row, "State", "", 520, -20, 102, 26, 15, Gold, true));
                Text(row, "Reward", i == 0 ? "+2 PM" : "+1 PM", 630, -18, 72, 30, 18, Gold, true);
            }
            Image(ledger, "IdentityIcon", "Crown", 24, -486, 30, 30, Gold);
            Set(data, "recordIdentity", Text(ledger, "Identity", "", 66, -480, 666, 44, 16, Muted));
            Text(ledger, "TimesHeading", "MEJOR TIEMPO  /  TAMAÑO INICIAL DEL GRUPO", 20, -536, 712, 26, 16, Gold, true);
            var times = data.FindProperty("recordTimes"); times.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var time = Rect(ledger, "Time" + i, 20 + i * 180, -574, 172, 70);
                Text(time, "Size", i == 0 ? "SOLO" : (i + 1) + " CAZADORES", 0, 0, 172, 24, 15, Muted, true);
                times.GetArrayElementAtIndex(i).objectReferenceValue = Text(time, "Value", "", 0, -28, 172, 40, 24, Paper, true);
            }
            var techniques = Plate(root, "TechniqueDossier", 1108, -120, 472, 660);
            Text(techniques, "Heading", "TÉCNICA ACTIVA", 24, -14, 424, 30, 22, Gold, true);
            ConfigureTechniqueChoices(techniques, data);
            Set(data, "techniqueIcon", Image(techniques, "SelectedIcon", "Might", 24, -286, 54, 54, Gold));
            Set(data, "techniqueName", Text(techniques, "Name", "", 94, -286, 354, 54, 32, Paper, true));
            Set(data, "techniqueDescription", Text(techniques, "Description", "", 24, -350, 424, 80, 21, Paper));
            Set(data, "techniqueState", Text(techniques, "State", "", 24, -434, 424, 44, 18, Gold));
            var materials = data.FindProperty("recordMaterials"); materials.arraySize = 5;
            string[] materialIcons = { "Iron", "Fang", "Core", "CryptSteel", "RuinShard" };
            string[] materialLabels = { "HIERROS", "COLMILLOS", "NÚCLEOS", "ACEROS", "ESQUIRLAS" };
            for (int i = 0; i < 5; i++)
            {
                var badge = Rect(root, "Material" + i, 16 + i * 214, -800, 202, 32);
                Image(badge, "Icon", materialIcons[i], 0, -1, 28, 28, Gold);
                Text(badge, "Caption", materialLabels[i], 34, -2, 110, 26, 14, Muted, true);
                materials.GetArrayElementAtIndex(i).objectReferenceValue = Text(badge, "Value", "", 148, -2, 54, 28, 18, Paper, true);
            }
            Status(root, data, "recordStatus", 1084);
            var status = ((TMP_Text)data.FindProperty("recordStatus").objectReferenceValue).rectTransform;
            Place(status, 16, -838, 1052, 40);
            Place((RectTransform)root.Find("StatusPlate"), 0, -792, 1084, 96);
        }

        public static void ConfigureHeathTechnique(UiUpgradeView view)
        {
            if (view.HasGuildPresentation) return;
            var data = new SerializedObject(view);
            var root = ((GameObject)data.FindProperty("recordPanel").objectReferenceValue).transform.Find("TechniqueDossier");
            ConfigureTechniqueChoices(root, data);
            Place((RectTransform)root.Find("SelectedIcon"), 24, -286, 54, 54);
            Place((RectTransform)root.Find("Name"), 94, -286, 354, 54);
            Place((RectTransform)root.Find("Description"), 24, -350, 424, 80);
            Place((RectTransform)root.Find("State"), 24, -434, 424, 44);
            data.FindProperty("abilityIcons").arraySize = 8;
            data.FindProperty("abilityIcons").GetArrayElementAtIndex(4).objectReferenceValue = Sprite("Fang");
            data.FindProperty("abilityIcons").GetArrayElementAtIndex(5).objectReferenceValue = Sprite("Shield");
            data.FindProperty("abilityIcons").GetArrayElementAtIndex(6).objectReferenceValue = Sprite("Sword");
            data.FindProperty("abilityIcons").GetArrayElementAtIndex(7).objectReferenceValue = Sprite("Crown");
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureTechniqueChoices(Transform techniques, SerializedObject data)
        {
            var choices = data.FindProperty("recordTechniques"); choices.arraySize = 8;
            var glyphs = TechniqueIcons;
            for (int i = 0; i < 8; i++)
            {
                var choice = Choice(techniques, "JournalTechnique" + i, glyphs[i], 24 + i % 4 * 106, -58 - i / 4 * 114, 80, 106, choices.GetArrayElementAtIndex(i));
                choice.GetComponent<UnityEngine.UI.Image>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Icons/Surface.png");
                choice.Find("Frame").GetComponent<UnityEngine.UI.Image>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Icons/Frame.png");
                Image(choice, "Icon", glyphs[i], 22, -10, 36, 36, Gold);
                Text(choice, "Caption", i == 2 ? "Retorno" : i == 3 ? "Brasa" : i == 4 ? "Zarpazo" : i == 5 ? "Bastión" : i == 6 ? "Corte" : i == 7 ? "Juramento" : CampaignRules.AbilityName((ActiveAbility)i), 6, -52, 68, 22, 13, Paper, true).alignment = TextAlignmentOptions.Center;
                Text(choice, "State", "", 8, -78, 64, 20, 10, Muted, true).alignment = TextAlignmentOptions.Center;
                Image(choice, "Lock", "Lock", 60, -8, 14, 14, Muted);
            }
        }

        private static void Status(Transform root, SerializedObject data, string field, float width)
        {
            Image(root, "StatusPlate", "Parchment", 0, -814, width, 68, Hex("1B2326")).transform.SetAsFirstSibling();
            Set(data, field, Text(root, "Status", "", 16, -826, width - 32, 44, 17, Paper));
        }
        private static TMP_Text Badge(Transform root, string name, string caption, string icon, float x, float y, float width)
        {
            var badge = Plate(root, name, x, y, width, 96);
            Image(badge, "Icon", icon, 16, -18, 42, 42, Gold);
            Text(badge, "Caption", caption, 76, -10, width - 92, 24, 15, Muted, true);
            return Text(badge, "Value", "", 76, -36, width - 92, 48, 30, Paper, true);
        }
        private static RectTransform Choice(Transform root, string name, string icon, float x, float y, float width, float height, SerializedProperty entry)
        {
            var rect = Plate(root, name, x, y, width, height);
            var frame = Image(rect, "Frame", "PosterFrame", 0, 0, width, height, Gold);
            var button = rect.GetComponent<UnityEngine.UI.Button>() ?? rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            var surface = rect.GetComponent<UnityEngine.UI.Image>(); surface.raycastTarget = true; button.targetGraphic = surface;
            var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = Hex("D9C9A3"); colors.selectedColor = Hex("D9C9A3"); colors.pressedColor = Hex("9F8A60"); button.colors = colors;
            Assign(entry, "Button", button); Assign(entry, "Frame", frame);
            Assign(entry, "Icon", Image(rect, "Icon", icon, 8, -8, 32, 32, Gold));
            Assign(entry, "Lock", Image(rect, "Lock", "Lock", width - 22, -8, 14, 14, Muted));
            Assign(entry, "Caption", Text(rect, "Caption", "", 8, -42, width - 16, 30, 18, Paper));
            Assign(entry, "State", Text(rect, "State", "", 4, -height + 22, width - 8, 22, 12, Muted, true));
            var feedback = rect.GetComponent<UiControlFeedback>() ?? rect.gameObject.AddComponent<UiControlFeedback>();
            var glow = Image(rect, "InteractionGlow", null, 2, -2, width - 4, height - 4, Color.clear);
            var sparkRect = Rect(rect, "InteractionSparks", 12, -height / 2, 64, 48);
            var burst = sparkRect.GetComponent<UiBurstGraphic>() ?? sparkRect.gameObject.AddComponent<UiBurstGraphic>(); burst.raycastTarget = false;
            TrialSetup.Set(feedback, "glow", glow); TrialSetup.Set(feedback, "burst", burst);
            return rect;
        }
        private static RectTransform Plate(Transform parent, string name, float x, float y, float width, float height)
            => Image(parent, name, "Parchment", x, y, width, height, Steel).rectTransform;
        private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = parent.Find(name) as RectTransform;
            if (rect == null) { rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.gameObject.layer = 5; }
            Place(rect, x, y, width, height); return rect;
        }
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        { rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height); }
        private static UnityEngine.UI.Image Image(Transform parent, string name, string sprite, float x, float y, float width, float height, Color color)
        {
            var rect = Rect(parent, name, x, y, width, height);
            var image = rect.GetComponent<UnityEngine.UI.Image>() ?? rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite == null ? null : Sprite(sprite);
            image.type = sprite == "Parchment" || sprite == "PosterFrame" ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.color = color; image.raycastTarget = false; return image;
        }
        private static TMP_Text Text(Transform parent, string name, string caption, float x, float y, float width, float height, float size, Color color, bool heading = false)
        {
            var rect = Rect(parent, name, x, y, width, Mathf.Max(height, size * (heading ? 1.6f : 1.4f)));
            var text = rect.GetComponent<TextMeshProUGUI>() ?? rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = caption; text.font = heading ? Heading : Body; text.fontSize = text.fontSizeMax = size; text.fontSizeMin = size - 2;
            text.enableAutoSizing = true; text.color = color; text.raycastTarget = false; text.overflowMode = TextOverflowModes.Truncate;
            return text;
        }
        private static void Line(Transform parent, string name, Vector2 from, Vector2 to, Color color)
        {
            var line = Image(parent, name, null, from.x, from.y, Vector2.Distance(from, to), 2, color).rectTransform;
            line.pivot = new Vector2(0, .5f); line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        }
        private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(UiIllustratedSetup.Art + name + ".png");
        private static void Set(SerializedObject data, string field, UnityEngine.Object value) => data.FindProperty(field).objectReferenceValue = value;
        private static void Assign(SerializedProperty entry, string field, UnityEngine.Object value) => entry.FindPropertyRelative(field).objectReferenceValue = value;
        private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
