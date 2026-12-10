using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        private static readonly string[] SettingsTabs = { "Gráficos", "Audio", "Controles", "Accesibilidad" };
        private int settingsTab;
        private UiSurfaceEffect titleSmoke, roomReady;
        private bool wasPartyReady;

        public Selectable PreferredFocus(ExpeditionScreen screen)
        {
            if (screenContent == null) return null;
            string path = screen switch
            {
                ExpeditionScreen.Options => "Options/Tabs/Tab" + settingsTab,
                ExpeditionScreen.Contracts => "Contracts/Posters/Poster0",
                ExpeditionScreen.Record => "Record/Tabs/Tab" + journalTab,
                ExpeditionScreen.Smith => "Smith/Tabs/Tab" + smithCategory,
                ExpeditionScreen.Attributes => "Attributes/Map/Node" + hud.SelectedTreeNode,
                ExpeditionScreen.Inventory => "Inventory/Resources/Resource" + selectedResource,
                _ => null
            };
            return path == null ? null : screenContent.Find(path)?.GetComponent<Selectable>();
        }

        private void DrawTitle(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Main);
            var shade = Artwork(page, "LeatherBacking", -18, -24, 808, 1130, blackLeather, new Color(.135f, .116f, .119f, .98f));
            shade.transform.SetAsFirstSibling();
            var mist = Region(page, "Mist", 790, 356, 1130, 724);
            if (titleSmoke == null) titleSmoke = UiSurfaceEffect.Attach(mist, "HallSmoke");
            if (!titleSmoke.enabled) titleSmoke.Play(UiSurfaceEffect.Style.Smoke, new Color(.56f, .49f, .43f, .42f), true);
            Artwork(page, "GoldEdge", 788, 0, 1, 1080, null, new Color(.60f, .43f, .24f, .55f));
            Artwork(page, "GuildCrest", 313, 55, 166, 169, guildCrest, Color.white, true);
            Inscription(page, "WordmarkUpper", "CONTRACT", 105, 220, 578, 104, 79, Gold, true, TextAlignmentOptions.Center);
            Inscription(page, "WordmarkLower", "SLAYERS", 88, 304, 612, 145, 118, Paper, true, TextAlignmentOptions.Center);
            Artwork(page, "WordmarkSeal", 385, 460, 20, 20, nodeMedallion, Gold);
            for (int i = 0; i < 5; i++)
                MoveAction(i, 111, 509 + i * 73, 566, primary: i == 0, icon: i < 3 ? equipmentIcons[0] : equipmentIcons[3]);
            Choice(page, "Help", "Controles", 111, 916, 188, 52, () => hud.OpenPage(ExpeditionScreen.Help));
            string status = session.Progression?.Message;
            if (session.Status != "Sin sesión") status = session.Status + (string.IsNullOrEmpty(status) ? "" : "\n" + status);
            Inscription(page, "Status", status ?? "", 111, 981, 606, 72, 22, UiPalette.Muted);
        }

        private void DrawJoin(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Join);
            bool creating = hud.CreatingRoom;
            Artwork(page, "GuildCrest", 46, 153, 154, 163, guildCrest, Color.white, true);
            Inscription(page, "Instructions", description.text, 228, 136, 513, 98, 28);
            Inscription(page, "NameLabel", "Nombre visible en la sala", 228, 244, 513, 36, 24, Gold);
            StyleRoomField(menu.Find("HunterName").GetComponent<TMP_InputField>(), 286, 64, "Nombre de cazador (opcional)", false);
            var code = menu.Find("RoomCode").GetComponent<TMP_InputField>();
            bool valid = PrivateRoomRules.ValidCode(code.text);
            Inscription(page, "CodeLabel", "Código del anfitrión", 228, 376, 513, 35, 24, Gold).gameObject.SetActive(!creating);
            if (!creating) StyleRoomField(code, 417, 65, "Código de sala", true);
            Inscription(page, "CodeState", valid ? "Código listo" : $"{code.text.Length} / 6 caracteres", 228, 490, 513, 32, 22,
                valid ? UiPalette.Verdigris : UiPalette.Muted).gameObject.SetActive(!creating);
            Inscription(page, "Status", session.Status == "Sin sesión" ? "" : session.Status, 49, 533, 345, 84, 23, UiPalette.Warning);
            MoveAction(0, 431, creating ? 397 : 541, 310, primary: true);
        }

        private void StyleRoomField(TMP_InputField input, float y, float height, string hint, bool code)
        {
            Position((RectTransform)input.transform, 228, y, 513, height);
            StyleText(input.textComponent, code, code ? 39 : 29, 24, Paper);
            input.textComponent.characterSpacing = code ? 12 : 0;
            input.textComponent.alignment = TextAlignmentOptions.Center;
            if (input.placeholder is TMP_Text placeholder)
            {
                StyleText(placeholder, false, 25, 20, UiPalette.Muted);
                placeholder.text = hint;
                placeholder.alignment = TextAlignmentOptions.Center;
            }
            if (input.targetGraphic is Image field)
            {
                field.sprite = blackLeather;
                field.type = Image.Type.Simple;
                field.color = new Color(.42f, .40f, .42f);
            }
            SetTrim(input.transform, "ThemeFrame", 513, height, code && PrivateRoomRules.ValidCode(input.text) ? UiPalette.Verdigris : Gold);
        }

        private void DrawRoom(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Room);
            var status = Plaque(page, "Proposal", 48, 129, 1712, 108);
            string contract = session.ContractProposed ? session.Contract.DisplayName : "Pendiente de propuesta";
            Inscription(status, "Contract", contract, 26, 18, 827, 58, 36, Gold, true);
            Inscription(status, "Readiness", session.ContractProposed ?
                $"{session.Room.ReadyCount}/{session.Room.Members.Count} cazadores listos · {session.Room.ProposerName}" :
                "Cualquier cazador puede proponer un contrato", 26, 69, 1090, 28, 22, UiPalette.Muted);
            Inscription(status, "Code", "CÓDIGO  " + session.RoomCode, 1172, 23, 506, 59, 38, Paper, true, TextAlignmentOptions.Center);
            if (session.PartyReady && !wasPartyReady) Flash(ref roomReady, status, UiSurfaceEffect.Style.Frost, UiPalette.Verdigris);
            wasPartyReady = session.PartyReady;
            var room = session.Room;
            var roster = session.HasRoom ? room.Members.OrderBy(p => p.Key != room.HostPlayer).ThenBy(p => p.Key.PlayerId).ToArray() : null;
            int count = roster?.Length ?? 0;
            for (int slot = 0; slot < PrivateRoomRules.Capacity; slot++)
            {
                var card = Plaque(page, "Hunter" + slot, 48 + slot * 433, 258, 413, 558);
                bool occupied = slot < count;
                if (!occupied)
                {
                    card.Find("Model")?.gameObject.SetActive(false);
                    card.Find("ModelPortrait")?.gameObject.SetActive(false);
                    Inscription(card, "Name", "Lugar disponible", 24, 22, 365, 57, 30, UiPalette.Muted, true, TextAlignmentOptions.Center);
                    Inscription(card, "Role", "", 23, 61, 367, 27, 20);
                    Artwork(card, "EmptyCrest", 97, 165, 219, 222, guildCrest, new Color(.55f, .51f, .46f, .29f), true).enabled = true;
                    Inscription(card, "Gear", "", 24, 453, 365, 38);
                    Inscription(card, "State", count == 0 && slot == 0 ? "Sincronizando sala…" : "", 24, 493, 365, 42, 25, UiPalette.Muted,
                        alignment: TextAlignmentOptions.Center);
                    continue;
                }
                if (card.Find("EmptyCrest") is Transform empty) empty.GetComponent<Image>().enabled = false;
                var (player, member) = (roster[slot].Key, roster[slot].Value);
                bool local = player == room.Runner.LocalPlayer;
                bool host = player == room.HostPlayer;
                Inscription(card, "Name", room.MemberName(player) + (local ? " · Tú" : ""), 18, 19, 377, 44, 30, Paper, true, TextAlignmentOptions.Center);
                Inscription(card, "Role", host ? "ANFITRIÓN" : "CAZADOR DE LA SALA", 23, 61, 367, 27, 20, host ? Gold : UiPalette.Muted,
                    alignment: TextAlignmentOptions.Center);
                PreviewModel(card, "Model", 22, 97, 369, 353, member.ProfileReceived ? PortraitModel(0) : null,
                    member.ProfileReceived ? portraits[0] : null, member, rotation: false, interactive: false);
                Inscription(card, "Gear", member.ProfileReceived ?
                    $"{TechniqueRules.Name(member.Technique)}  ·  Espada R{member.SwordRank}  ·  Escudo R{member.ShieldRank}" : "",
                    20, 452, 373, 38, 25, Gold, alignment: TextAlignmentOptions.Center);
                string blocker = PrivateRoomRules.AccessBlocker(member, session.Contract, room.SceneGeneration);
                bool ready = session.ContractProposed && blocker == null && member.Ready;
                string state = !session.ContractProposed ? "Sin propuesta" : blocker ?? (ready ? "Listo" : "Pendiente");
                Inscription(card, "State", state, 24, 493, 365, 42, 27, ready ? UiPalette.Verdigris : UiPalette.Warning,
                    alignment: TextAlignmentOptions.Center);
            }
            MoveAction(0, 48, 873, 391);
            MoveAction(1, 485, 873, 391, primary: true);
            MoveAction(3, 932, 873, 391);
            MoveAction(4, 1369, 873, 391);
            Inscription(page, "Status", session.Status, 48, 945, 1712, 43, 24, UiPalette.Muted);
        }

        private void DrawPause(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Pause);
            Artwork(page, "Crest", 413, 27, 120, 72, guildCrest, Color.white, true);
            Inscription(page, "LiveStatus", description.text, 48, 140, 486, 83, 27, UiPalette.Muted);
            for (int i = 0; i < 5; i++) MoveAction(i, 48, 242 + i * 68, 494, primary: i == 0);
            Choice(page, "Help", "Controles", 48, 609, 494, 52, () => hud.OpenPage(ExpeditionScreen.Help));
            Inscription(page, "Status", session.Status, 48, 701, 494, 112, 24, UiPalette.Muted);
        }

        private void DrawOptions(ExpeditionOptions options)
        {
            var page = Page(ExpeditionScreen.Options);
            Tabs(page, SettingsTabs, settingsTab, value => { settingsTab = value; hud.RefreshMenu(); }, 47, 132, 1250);
            var panel = (RectTransform)menu.Find("Options");
            Position(panel, 49, 215, 1246, 598);
            foreach (Transform setting in panel) setting.gameObject.SetActive(false);
            var graphics = Plaque(page, "Graphics", 47, 216, 1250, 540);
            graphics.gameObject.SetActive(settingsTab == 0);
            var accessibility = Plaque(page, "Accessibility", 47, 216, 1250, 540);
            accessibility.gameObject.SetActive(settingsTab == 3);
            if (settingsTab == 0)
            {
                Inscription(graphics, "Heading", "Calidad de renderizado", 36, 36, 1140, 54, 37, Gold, true);
                Inscription(graphics, "Description", "Ajusta el detalle, las sombras y los efectos según el rendimiento de tu equipo.", 36, 104, 1100, 95, 30);
                Tabs(graphics, QualitySettings.names, QualitySettings.GetQualityLevel(),
                    index =>
                    {
                        QualitySettings.SetQualityLevel(index, true);
                        GetComponent<UiFeedback>()?.Play(UiSound.Setting);
                        hud.RefreshMenu();
                    }, 39, 226, 1148, "QualityPresets");
            }
            if (settingsTab == 3)
            {
                Inscription(accessibility, "Heading", "Movimiento de la interfaz", 36, 35, 1140, 58, 35, Gold, true);
                Inscription(accessibility, "Description", "Reduce las transiciones, las partículas y la rotación automática. Puedes seguir girando los modelos con el ratón.", 36, 113, 1110, 100, 30);
                ShowToggle(panel, "ReducedMotion", 38, 244);
            }
            if (settingsTab == 1 || settingsTab == 2)
            {
                bool audio = settingsTab == 1;
                int first = audio ? 2 : 0, last = audio ? Mathf.Min(7, settingValues.Length) : 2;
                string[] names = { "Sensibilidad horizontal", "Sensibilidad vertical", "Volumen maestro", "Música", "Efectos", "Interfaz", "Ambiente" };
                for (int i = first; i < last; i++)
                {
                    float y = 28 + (i - first) * (audio ? 101 : 120);
                    var label = panel.Find(i == 6 ? "AmbienceVolumeLabel" : i == 5 ? "InterfaceVolumeLabel" : "Label" + i).GetComponent<TMP_Text>();
                    label.gameObject.SetActive(true);
                    Position(label.rectTransform, 39, y, 460, 65);
                    StyleText(label, false, 32, 23, Paper);
                    label.text = names[i];
                    var slider = panel.Find(i == 6 ? "AmbienceVolume" : i == 5 ? "InterfaceVolume" : "Slider" + i).GetComponent<Slider>();
                    slider.gameObject.SetActive(true);
                    Position((RectTransform)slider.transform, 520, y + 12, 556, 36);
                    var readout = settingValues[i];
                    Position(readout.rectTransform, 582, -11, 126, 54);
                    StyleText(readout, false, 28, 22, Gold);
                    Artwork(panel, "Underline" + i, 39, y + 82, 1150, 1, null, new Color(.4f, .36f, .27f, .75f)).gameObject.SetActive(true);
                }
                if (!audio) ShowToggle(panel, "InvertY", 39, 291);
            }
            RenderOptions(options);
        }

        private void ShowToggle(Transform panel, string name, float x, float y)
        {
            var control = (RectTransform)panel.Find(name);
            if (control == null) return;
            control.gameObject.SetActive(true);
            Position(control, x, y, 676, 58);
            StyleText(control.Find("Label").GetComponent<TMP_Text>(), false, 30, 24, Paper);
        }

        private void DrawHelp()
        {
            var page = Page(ExpeditionScreen.Help);
            var movement = Plaque(page, "Movement", 46, 136, 530, 599);
            var combat = Plaque(page, "Combat", 596, 136, 550, 599);
            Inscription(movement, "Heading", "MOVIMIENTO", 29, 29, 462, 58, 34, Gold, true);
            Inscription(combat, "Heading", "COMBATE", 29, 29, 462, 58, 34, Gold, true);
            ControlRows(movement, new[] { "WASD", "Ratón", "Botón central", "Espacio", "F", "Esc" },
                new[] { "Moverse", "Girar la cámara", "Fijar objetivo", "Esquivar", "Interactuar", "Abrir menú" });
            ControlRows(combat, new[] { "Clic izquierdo", "Mayús + clic izq.", "Clic derecho", "Q" },
                new[] { "Ataque ligero", "Ataque pesado", "Guardia / parry", "Beber un frasco" });
        }

        private void ControlRows(RectTransform panel, string[] keys, string[] actions)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                float y = 111 + i * 75;
                var key = Plaque(panel, "Key" + i, 29, y, 205, 53);
                Inscription(key, "Binding", keys[i], 6, 0, 193, 53, 24, Gold, alignment: TextAlignmentOptions.Center);
                Inscription(panel, "Action" + i, actions[i], 258, y, 241, 53, 27, alignment: TextAlignmentOptions.MidlineLeft);
            }
        }

        private void DrawTraining(TrialSession session)
        {
            var page = Page(ExpeditionScreen.Training);
            var report = Plaque(page, "PracticeGuide", 48, 138, 883, 650);
            Inscription(report, "Guide", description.text, 36, 29, 809, 591, 30);
            for (int i = 0; i < 5; i++) MoveAction(i, 958, 167 + i * 93, 434, primary: i == 0);
        }
    }
}
