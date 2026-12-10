using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public enum ExpeditionScreen { None, Main, Pause, Contracts, Smith, Record, Training, Options, Result, Join, Room, Attributes, Conditions, Preparation, Help, Inventory, ContractDetails }

    public sealed class ExpeditionHud : MonoBehaviour
    {
        [SerializeField] private TrialSession session;
        [SerializeField] private HunterInput input;
        [SerializeField] private HunterCamera cameraDriver;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text body;
        [SerializeField] private UnityEngine.UI.Button[] actions;
        [SerializeField] private UnityEngine.UI.Button back;
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private UnityEngine.UI.Slider horizontal;
        [SerializeField] private UnityEngine.UI.Slider vertical;
        [SerializeField] private UnityEngine.UI.Slider master;
        [SerializeField] private UnityEngine.UI.Slider music;
        [SerializeField] private UnityEngine.UI.Slider effects;
        [SerializeField] private UnityEngine.UI.Slider interfaceVolume;
        [SerializeField] private UnityEngine.UI.Slider ambienceVolume;
        [SerializeField] private UnityEngine.UI.Toggle invert;
        [SerializeField] private TMP_Text interactionHint;
        [SerializeField] private TMP_Text practiceHint;
        [SerializeField] private GameObject[] gameplayHud;
        [SerializeField] private TMP_InputField roomCodeInput;
        private const string HunterNameKey = "ContractSlayers.Ui.HunterName";
        private TMP_InputField hunterNameInput;
        private bool creatingRoom;
        private ExpeditionScreen screen;
        private readonly Stack<ExpeditionScreen> menuHistory = new();
        private bool changing;
        private bool wasBusy;
        private bool wasReady;
        private int profileRevision = -1;
        private RewardReceipt shownReward;
        private int roomRevision = -1;
        private string shownStatus;
        private int contractIndex;
        private int treeNode;
        private int recordBoss = 1;
        private HunterTechnique selectedTechnique = HunterTechnique.Impulso;
        public int SmithVariant { get; private set; }
        public bool SmithAmulet { get => SmithVariant == 1; private set => SmithVariant = value ? 1 : 0; }
        public void BrowseSmithVariant()
        {
            if (screen != ExpeditionScreen.Smith || session.Busy) return;
            SmithVariant = (SmithVariant + 1) % 5;
            feedback?.Play(UiSound.ForgeSelect);
            RenderScreen();
        }
        private bool confirmTreeReset;
        private int renderedActions;
        private TextOverflowModes defaultOverflow;
        private UiFeedback feedback;
        private UiUpgradeView presentation;
        private float saveAudioAt = float.PositiveInfinity;
        private UnityEngine.UI.Toggle motionToggle;
        public ExpeditionScreen Screen => screen;
        public int SelectedTreeNode => treeNode;
        public int SelectedRecordBoss => recordBoss;
        public HunterTechnique SelectedTechnique => selectedTechnique;
        public bool ConfirmingTreeReset => confirmTreeReset;
        internal bool HasParentPage => menuHistory.Count > 0 || screen == ExpeditionScreen.Join;
        internal bool CreatingRoom => creatingRoom;
        internal bool ViewingProposal => screen == ExpeditionScreen.ContractDetails && session.ContractProposed &&
            contractIndex >= 0 && contractIndex < session.Contracts.Length && session.Contracts[contractIndex] == session.Contract;

        private void Awake()
        {
            defaultOverflow = body.overflowMode;
            feedback = GetComponent<UiFeedback>();
            presentation = GetComponent<UiUpgradeView>();
            input.MenuChanged += OnMenuChanged;
            session.InteractionRequested += ShowService;
            horizontal.onValueChanged.AddListener(value => { session.Options.HorizontalSensitivity = value; ApplyOptions(); });
            vertical.onValueChanged.AddListener(value => { session.Options.VerticalSensitivity = value; ApplyOptions(); });
            master.onValueChanged.AddListener(value => { session.Options.MasterVolume = value; ApplyAudioOptions(); });
            music.onValueChanged.AddListener(value => { session.Options.MusicVolume = value; ApplyAudioOptions(); });
            effects.onValueChanged.AddListener(value => { session.Options.EffectsVolume = value; ApplyAudioOptions(); });
            if (interfaceVolume != null) interfaceVolume.onValueChanged.AddListener(value =>
            { session.Options.InterfaceVolume = value; ApplyAudioOptions(); });
            if (ambienceVolume != null) ambienceVolume.onValueChanged.AddListener(value =>
            { session.Options.AmbienceVolume = value; ApplyAudioOptions(); });
            invert.onValueChanged.AddListener(value => { session.Options.InvertY = value; ApplyOptions(); feedback?.Play(UiSound.Setting); });
            roomCodeInput.characterLimit = 6;
            roomCodeInput.onValidateInput += (_, _, character) =>
            {
                char letter = char.ToUpperInvariant(character);
                return PrivateRoomRules.Alphabet.IndexOf(letter) >= 0 ? letter : '\0';
            };
            roomCodeInput.onValueChanged.AddListener(value =>
            {
                roomCodeInput.SetTextWithoutNotify(PrivateRoomRules.NormalizeCode(value));
                if (screen == ExpeditionScreen.Join && !session.Busy) RenderScreen();
            });
            back.onClick.AddListener(GoBack);
            Show(ExpeditionScreen.Main);
        }

        private void ApplyOptions()
        {
            session.Options.Apply(cameraDriver);
            presentation?.RenderOptions(session.Options);
        }

        private void ApplyAudioOptions()
        {
            ApplyOptions();
            session.Options.StoreAudio();
            saveAudioAt = Time.unscaledTime + .3f;
            feedback?.Play(UiSound.Setting);
        }

        private void SaveAudioOptions()
        {
            if (float.IsPositiveInfinity(saveAudioAt)) return;
            PlayerPrefs.Save();
            saveAudioAt = float.PositiveInfinity;
        }
        private void OnMenuChanged(bool open)
        {
            if (changing) return;
            if (session.CountingDown)
            {
                changing = true;
                input.SetMenuOpen(screen != ExpeditionScreen.None);
                changing = false;
                return;
            }
            if (session.PresentingEncounter)
            {
                if (open) Show(ExpeditionScreen.None);
                return;
            }
            if (IsFinished()) Show(ExpeditionScreen.Result);
            else if (!session.IsRunning) Show(ExpeditionScreen.Main);
            else Show(open ? ExpeditionScreen.Pause : ExpeditionScreen.None);
        }
        private bool IsFinished() => session.ArenaStage == EncounterStage.Results ||
            !session.IsRunning && session.ConfirmedResult != null;

        public void ShowService(RefugeService service)
        {
            if (!session.IsRefuge || session.Busy || session.CountingDown || screen != ExpeditionScreen.None) return;
            Show(service switch
            {
                RefugeService.Contracts => ExpeditionScreen.Contracts,
                RefugeService.Smith => ExpeditionScreen.Smith,
                RefugeService.Record => ExpeditionScreen.Record,
                RefugeService.Training => ExpeditionScreen.Training,
                RefugeService.Preparation => ExpeditionScreen.Preparation,
                _ => ExpeditionScreen.None
            });
        }
        public void Show(ExpeditionScreen value)
        {
            menuHistory.Clear();
            ShowScreen(value);
        }

        internal void OpenPage(ExpeditionScreen value)
        {
            if (screen == value || session.Busy) return;
            menuHistory.Push(screen);
            ShowScreen(value);
        }

        internal void GoBack()
        {
            ShowScreen(menuHistory.Count > 0 ? menuHistory.Pop() :
                screen == ExpeditionScreen.Join || !session.IsRunning ? ExpeditionScreen.Main : ExpeditionScreen.None);
        }

        private void ShowScreen(ExpeditionScreen value)
        {
            if (value == ExpeditionScreen.Conditions) value = ExpeditionScreen.Contracts;
            if (screen != value)
            {
                if (screen == ExpeditionScreen.Options) SaveAudioOptions();
                var events = UnityEngine.EventSystems.EventSystem.current;
                var selected = events != null ? events.currentSelectedGameObject : null;
                if (selected != null && selected.transform.IsChildOf(panel.transform)) events.SetSelectedGameObject(null);
            }
            confirmTreeReset = false;
            screen = value;
            changing = true;
            input.ClearPending();
            input.SetMenuOpen(value != ExpeditionScreen.None);
            input.SetUiCapture(value != ExpeditionScreen.None || session.Busy || session.CountingDown);
            changing = false;
            RenderScreen();
        }

        private void OpenOptions() => OpenPage(ExpeditionScreen.Options);
        internal void RefreshMenu() => RenderScreen();
        private void FocusMenu(UnityEngine.EventSystems.EventSystem events)
        {
            if (events == null || screen == ExpeditionScreen.None || session.Busy || session.CountingDown) return;
            var current = events.currentSelectedGameObject;
            if (current != null && current.activeInHierarchy && current.transform.IsChildOf(panel.transform) &&
                current.TryGetComponent<UnityEngine.UI.Selectable>(out var selected) && selected.IsInteractable()) return;
            UnityEngine.UI.Selectable first = presentation?.PreferredFocus(screen) ??
                (screen == ExpeditionScreen.Join ? creatingRoom ? hunterNameInput : roomCodeInput :
                    screen == ExpeditionScreen.Options && horizontal.gameObject.activeInHierarchy ? horizontal : null);
            if (first == null)
                foreach (var action in actions)
                    if (action.gameObject.activeInHierarchy && action.IsInteractable()) { first = action; break; }
            if (first == null && back.gameObject.activeInHierarchy) first = back;
            events.SetSelectedGameObject(first != null ? first.gameObject : null);
        }
        public void BrowseTreeNode(int node)
        {
            if (screen != ExpeditionScreen.Attributes || session.Busy || node < 0 || node >= UpgradeTreeRules.Ids.Length) return;
            treeNode = node;
            confirmTreeReset = false;
            feedback?.Play(UiSound.ForgeSelect);
            RenderScreen();
        }
        public void BrowseRecordBoss(int boss)
        {
            if (screen != ExpeditionScreen.Record || session.Busy || boss < 1 || boss > 5) return;
            recordBoss = boss;
            feedback?.Play(UiSound.Click);
            RenderScreen();
        }
        public void BrowseTechnique(HunterTechnique technique)
        {
            if (screen != ExpeditionScreen.Record || session.Busy || !TechniqueRules.Valid(technique) || technique == HunterTechnique.None) return;
            selectedTechnique = technique;
            feedback?.Play(UiSound.Click);
            RenderScreen();
        }
        public void BrowseContract(int index)
        {
            if (screen != ExpeditionScreen.Contracts || session.Busy || index < 0 || index >= session.Contracts.Length) return;
            contractIndex = index;
            OpenPage(ExpeditionScreen.ContractDetails);
        }

        internal void OpenProposedContract()
        {
            if (session.Busy || session.CountingDown || !session.IsRefuge || !session.ContractProposed) return;
            int index = Array.IndexOf(session.Contracts, session.Contract);
            if (index < 0) return;
            contractIndex = index;
            if (screen == ExpeditionScreen.ContractDetails) RenderScreen();
            else OpenPage(ExpeditionScreen.ContractDetails);
        }

        private void OpenRoomEntry(bool create)
        {
            creatingRoom = create;
            OpenPage(ExpeditionScreen.Join);
        }

        private void ShowHunterName(bool visible)
        {
            if (visible && hunterNameInput == null)
            {
                hunterNameInput = Instantiate(roomCodeInput, roomCodeInput.transform.parent);
                hunterNameInput.name = "HunterName";
                hunterNameInput.onValidateInput = null;
                hunterNameInput.onValueChanged = new TMP_InputField.OnChangeEvent();
                hunterNameInput.contentType = TMP_InputField.ContentType.Standard;
                hunterNameInput.characterLimit = PrivateRoomRules.HunterNameLimit;
                hunterNameInput.richText = false;
                hunterNameInput.SetTextWithoutNotify(PrivateRoomRules.NormalizeHunterName(PlayerPrefs.GetString(HunterNameKey)));
            }
            if (hunterNameInput != null) hunterNameInput.gameObject.SetActive(visible);
        }

        private void ConnectRoom(string code)
        {
            string name = PrivateRoomRules.NormalizeHunterName(hunterNameInput.text);
            PlayerPrefs.SetString(HunterNameKey, name);
            PlayerPrefs.Save();
            if (creatingRoom) session.CreatePrivateRoom(name);
            else session.JoinPrivateRoom(code, name);
            feedback?.WatchConnection();
        }

        private void ContractActions(ContractDefinition viewed)
        {
            if (!session.IsOnline)
            {
                Action(0, "Iniciar expedición", () => session.BeginExpedition(viewed.Id),
                    session.IsRefuge && session.CanAccessContract(viewed), UiSound.ContractSeal);
                return;
            }

            int revision = session.HasRoom ? session.Room.ProposalRevision : 0;
            if (!session.ContractProposed || viewed != session.Contract)
            {
                Action(0, "Proponer contrato", () => session.ProposeContract(viewed.Id, revision),
                    session.CanProposeContract, UiSound.Contract, session.LocalProfileBlocker);
                return;
            }

            if (session.LocalHunterReady)
            {
                Action(0, "Cancelar preparación", () => session.SetPreparation(false, viewed.Id, revision), true, UiSound.Cancel);
                if (session.IsHost && session.PartyReady && !session.CountingDown)
                    Action(1, "Iniciar expedición", () => session.BeginExpedition(viewed.Id, revision), session.HostCanDepart, UiSound.ContractSeal);
            }
            else if (session.CanAccessContract(viewed))
                Action(0, "Estoy listo", () => session.SetPreparation(true, viewed.Id, revision),
                    session.CanProposeContract, UiSound.Confirm, session.LocalProfileBlocker);
        }
        private void Action(int index, string label, Action callback, bool enabled = true, UiSound cue = UiSound.Click, string blockedMessage = null)
        {
            var button = actions[index];
            renderedActions |= 1 << index;
            button.gameObject.SetActive(true);
            button.GetComponentInChildren<TMP_Text>().text = label;
            button.interactable = enabled && !session.Busy;
            bool profileAction = (cue is UiSound.Purchase or UiSound.Unlock) || cue == UiSound.Confirm &&
                (screen == ExpeditionScreen.Record || screen == ExpeditionScreen.Attributes || screen == ExpeditionScreen.Smith);
            var presentation = button.GetComponent<UiControlFeedback>();
            if (presentation != null)
            {
                presentation.Cue = profileAction ? UiSound.Click : cue;
                presentation.BlockedMessage = blockedMessage ?? (screen == ExpeditionScreen.Smith ?
                    (session.Progression.CanSave ? "Revisa rango máximo, propiedad, receta y recursos." : "GUARDADO NO DISPONIBLE · Revisa el estado del perfil.") :
                    "ACCIÓN BLOQUEADA · Revisa requisitos, preparación y estado de la sala.");
            }
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                var previousProfile = session.Progression?.Profile;
                callback();
                if (!session.Busy) RenderScreen();
                if (profileAction && session.Progression != null)
                {
                    bool saved = previousProfile != session.Progression.Profile;
                    feedback?.Notify(saved ? cue : UiSound.Error, session.Progression.Message);
                    presentation?.Pulse(!saved, cue);
                    if (saved && screen == ExpeditionScreen.Smith) this.presentation?.PlayForgeAccent();
                }
            });
        }

        private void RenderScreen()
        {
            bool busy = session.Busy;
            Effect style = busy ? Effect.Steel : screen switch
            {
                ExpeditionScreen.Main => Effect.Embers,
                ExpeditionScreen.Contracts or ExpeditionScreen.ContractDetails or ExpeditionScreen.Preparation => Effect.Parchment,
                ExpeditionScreen.Smith => Effect.Forge,
                ExpeditionScreen.Record or ExpeditionScreen.Inventory => Effect.Ink,
                ExpeditionScreen.Attributes => Effect.Runes,
                ExpeditionScreen.Join or ExpeditionScreen.Room => Effect.Frost,
                ExpeditionScreen.Pause => Effect.Smoke,
                ExpeditionScreen.Training => Effect.Practice,
                ExpeditionScreen.Result => session.DisplayedResult == AttemptPhase.Victory ? Effect.Triumph : Effect.Ash,
                _ => Effect.Steel
            };
            if (panel.TryGetComponent<UiPanelMotion>(out var motion))
                motion.SetVisible(screen != ExpeditionScreen.None || busy, (int)screen + (busy ? 100 : 0), style, screen switch
                {
                    ExpeditionScreen.Contracts => UiSound.BoardOpen,
                    ExpeditionScreen.ContractDetails or ExpeditionScreen.Preparation or ExpeditionScreen.Record or ExpeditionScreen.Inventory => UiSound.Contract,
                    ExpeditionScreen.Smith => UiSound.ForgeOpen,
                    ExpeditionScreen.Result => UiSound.Result,
                    _ => UiSound.Open
                }, screen switch
                {
                    ExpeditionScreen.Smith => UiSound.ForgeClose,
                    ExpeditionScreen.Contracts or ExpeditionScreen.ContractDetails => UiSound.BoardClose,
                    _ => UiSound.Close
                });
            else panel.SetActive(screen != ExpeditionScreen.None || busy);
            optionsPanel.SetActive(screen == ExpeditionScreen.Options && !busy);
            if (roomCodeInput != null) roomCodeInput.gameObject.SetActive(screen == ExpeditionScreen.Join && !busy && !creatingRoom);
            ShowHunterName(screen == ExpeditionScreen.Join && !busy);
            body.enableAutoSizing = true;
            body.overflowMode = defaultOverflow;
            body.fontSizeMax = screen == ExpeditionScreen.Room || screen == ExpeditionScreen.Contracts || screen == ExpeditionScreen.Conditions || screen == ExpeditionScreen.Record ? 22 : 24;
            body.fontSizeMin = 18;
            body.gameObject.SetActive(screen != ExpeditionScreen.Options || session.Busy);
            renderedActions = 0;
            back.gameObject.SetActive(screen != ExpeditionScreen.Main && screen != ExpeditionScreen.Result && screen != ExpeditionScreen.None && !busy);
            if (busy)
            {
                HideUnusedActions();
                title.text = "PREPARANDO EXPEDICIÓN";
                body.text = session.Status;
                presentation?.RenderMenu(screen, session, contractIndex);
                return;
            }
            var contract = session.Contract;
            switch (screen)
            {
                case ExpeditionScreen.Main:
                    title.text = "CONTRACT SLAYERS";
                    body.text = "GREMIO DE LOS CAZADORES\n\nPrepárate en el refugio. Estudia al Guardián de Ceniza.\nEsquiva, administra tu resistencia y aprovecha sus recuperaciones.\n\n" + session.Status;
                    if (session.Progression != null) body.text += "\n\n" + session.Progression.Message;
                    Action(0, "Jugar solo", () => { session.StartSession(); feedback?.WatchConnection(); });
                    Action(1, "Crear sala privada", () => OpenRoomEntry(true));
                    Action(2, "Unirse mediante código", () => OpenRoomEntry(false));
                    Action(3, "Opciones", OpenOptions);
                    Action(4, session.PendingVictory ? "Reintentar guardado pendiente" : "Salir",
                        session.PendingVictory ? session.RetryProfileSave : session.QuitApplication,
                        true, session.PendingVictory ? UiSound.Confirm : UiSound.Cancel);
                    break;
                case ExpeditionScreen.Join:
                    title.text = creatingRoom ? "CREAR SALA PRIVADA" : "UNIRSE A SALA PRIVADA";
                    body.text = creatingRoom ? "Invita a tu equipo con el código de la sala." :
                        "Usa el código de seis caracteres del anfitrión. Ambos deben tener la misma versión y región.";
                    string code = PrivateRoomRules.NormalizeCode(roomCodeInput.text);
                    Action(0, creatingRoom ? "Crear sala" : "Conectar", () => ConnectRoom(code), creatingRoom || PrivateRoomRules.ValidCode(code));
                    break;
                case ExpeditionScreen.Room:
                    title.text = "SALA PRIVADA";
                    body.text = session.RoomDescription() + "\n\n" + contract.DisplayName + "\n" + session.ConditionDescription + "\nPago individual: " + session.ExpectedReward +
                        "\n\n" + (session.PartyReady ? "TODOS LISTOS" : "Abre el contrato para preparar la salida.") + "\n\n" + session.Status;
                    Action(0, "Tablón de contratos", () => OpenPage(ExpeditionScreen.Contracts), session.IsRefuge);
                    if (session.IsRefuge && session.ContractProposed)
                        Action(1, "Ver contrato", OpenProposedContract, true, UiSound.Contract);
                    Action(3, "Continuar", () => Show(ExpeditionScreen.None));
                    Action(4, session.IsHost ? "Cerrar sala" : "Salir de la sala", session.StopSession, true, UiSound.Cancel);
                    break;
                case ExpeditionScreen.Pause:
                    title.text = "EXPEDICIÓN";
                    body.text = "La simulación continúa con el menú abierto.";
                    Action(0, "Continuar", () => Show(ExpeditionScreen.None));
                    Action(1, "Opciones", OpenOptions);
                    if (session.IsRefuge)
                    {
                        Action(2, "Práctica inicial", () => OpenPage(ExpeditionScreen.Training));
                        Action(3, "Restaurar cazador y entrenamiento", input.RequestReset);
                    }
                    else
                    {
                        if (session.ArenaStage == EncounterStage.Waiting)
                            Action(2, "Volver al refugio", session.ReturnToRefuge, session.IsHost && session.PaymentsSaved);
                        else Action(2, "Abandonar contrato", session.AbandonAttempt, session.IsHost && session.PaymentsSaved);
                        Action(3, "Reintentar desde la zona segura", session.RetryExpedition, session.CanResetAttempt);
                    }
                    if (session.IsOnline) Action(4, "Sala y participantes", () => OpenPage(ExpeditionScreen.Room));
                    break;
                case ExpeditionScreen.Contracts:
                    title.text = "TABLÓN DE CONTRATOS";
                    break;
                case ExpeditionScreen.ContractDetails:
                    var viewed = session.Contracts.Length > 0 ? session.Contracts[contractIndex % session.Contracts.Length] : contract;
                    title.text = viewed.Boss.DisplayName;
                    ContractActions(viewed);
                    break;
                case ExpeditionScreen.Smith:
                    title.text = "HERRERÍA";
                    var item = presentation.SelectedSmithItem;
                    var profile = session.Progression.Profile;
                    int nextRank = EquipmentRules.Rank(profile, item.Slot) + 1;
                    int boss = item.Recipe;
                    if (EquipmentRules.MaxRank(item.Slot) > 0)
                        Action(0, nextRank > EquipmentRules.MaxRank(item.Slot) ? "Rango máximo" : $"Mejorar a rango {nextRank}",
                            () => session.BuyUpgrade(item.Slot, nextRank), CanBuy(profile, item.Slot) && session.Progression.CanSave, UiSound.Purchase);
                    if (boss > 0)
                    {
                        bool owned = EquipmentRules.PieceOwned(profile, boss);
                        bool equipped = EquipmentRules.PieceEquipped(profile, boss);
                        if (item.Variant)
                            Action(2, owned ? "Pieza fabricada" : "Fabricar", () => session.CraftBossPiece(boss), !owned && session.Progression.CanSave &&
                                profile.Recipes.Contains(CampaignRules.BossIds[boss - 1]) && profile.Coins >= 140 && EquipmentRules.Material(profile, boss) >= 2, UiSound.Purchase);
                        Action(3, item.Variant ? equipped ? "Variante equipada" : "Equipar variante" : "Equipar pieza del gremio",
                            () => session.EquipBossPiece(boss, item.Variant), session.Progression.CanSave && (item.Variant ? owned && !equipped : equipped), UiSound.Confirm);
                    }
                    Action(4, "Inventario de recursos", () => OpenPage(ExpeditionScreen.Inventory));
                    break;
                case ExpeditionScreen.Record:
                    title.text = "REGISTRO DEL CAZADOR";
                    if (presentation.TechniqueTab)
                    {
                        var equipped = session.Progression.Profile.EquippedTechnique;
                        Action(2, "Desequipar técnica", () => session.EquipTechnique(HunterTechnique.None),
                            session.CanEquipTechnique && equipped != HunterTechnique.None, UiSound.Confirm);
                        Action(3, "Equipar técnica", () => session.EquipTechnique(selectedTechnique),
                            session.CanEquipTechnique && equipped != selectedTechnique, UiSound.Confirm);
                    }
                    Action(4, "Árbol de Puntos de Mejora", () => OpenPage(ExpeditionScreen.Attributes));
                    break;
                case ExpeditionScreen.Attributes:
                    title.text = "ÁRBOL DE PUNTOS DE MEJORA";
                    body.text = TreeDescription(session.Progression.Profile, treeNode) + "\n\n" + session.Progression.Message +
                        (confirmTreeReset ? "\n¿Confirmar reinicio completo gratuito?" : "");
                    int selectedNode = treeNode, rankToBuy = session.Progression.Profile.Tree.Rank(treeNode) + 1;
                    var proposedTree = session.Progression.Profile.Tree;
                    int alternative = UpgradeTreeRules.TechniqueAlternative(treeNode);
                    if (alternative >= 0) proposedTree.Set(alternative, 0);
                    proposedTree.Set(treeNode, rankToBuy);
                    Action(2, $"Confirmar {UpgradeTreeRules.Ids[treeNode]} R{rankToBuy}", () => session.BuyNode(selectedNode, rankToBuy),
                        session.Progression.CanSave && rankToBuy <= UpgradeTreeRules.MaxRank(treeNode) && UpgradeTreeRules.Valid(proposedTree, session.Progression.Profile.CreditedPm), UiSound.Unlock);
                    Action(3, confirmTreeReset ? "Confirmar reinicio gratuito" : "Reasignar todos los PM", () =>
                    {
                        if (!confirmTreeReset) { confirmTreeReset = true; return; }
                        var before = session.Progression.Profile;
                        session.ResetTree();
                        confirmTreeReset = false;
                        feedback?.Notify(session.Progression.Profile != before ? UiSound.Reset : UiSound.Error, session.Progression.Message);
                    }, session.Progression.CanSave, UiSound.Click);
                    break;
                case ExpeditionScreen.Preparation:
                    title.text = "MESA DE PREPARACIÓN";
                    body.text = "Ajusta tu equipo, tus Puntos de Mejora y tu técnica antes de confirmar la expedición.";
                    Action(0, "Herrería", () => OpenPage(ExpeditionScreen.Smith));
                    Action(1, "Árbol de Puntos de Mejora", () => OpenPage(ExpeditionScreen.Attributes));
                    Action(2, "Técnicas", () => { presentation.OpenTechniques(); OpenPage(ExpeditionScreen.Record); });
                    Action(3, "Tablón de contratos", () => OpenPage(ExpeditionScreen.Contracts));
                    Action(4, "Inventario de recursos", () => OpenPage(ExpeditionScreen.Inventory));
                    break;
                case ExpeditionScreen.Help:
                    title.text = "CONTROLES DEL CAZADOR";
                    break;
                case ExpeditionScreen.Inventory:
                    title.text = "INVENTARIO DE RECURSOS";
                    break;
                case ExpeditionScreen.Training:
                    title.text = "PRÁCTICA DEL CAZADOR";
                    body.text = "Práctica breve y opcional:\n1. Muévete con WASD y gira la cámara.\n2. Fija y libera el muñeco con el botón central.\n3. Acércate y golpea con LMB.\n4. Esquiva con Espacio.\n5. Cura una herida de práctica con Q.\n\nPuedes repetirla o salir cuando quieras.\nLos recursos y el muñeco se restauran al comenzar.\n\nGolpes de defensa: practica desde el círculo ante el emisor.";
                    if (session.IsOnline) body.text = "La práctica guiada y el emisor se realizan en Jugar solo.\nPuedes probar movimiento y ataques contra el muñeco en esta sala.\n\n" + session.RoomDescription();
                    Action(0, "Iniciar / repetir práctica", () => { Show(ExpeditionScreen.None); session.RequestPractice(); }, !session.IsOnline);
                    Action(1, "Practicar golpe normal", () => Emit(TrainingAttack.Normal), !session.IsOnline);
                    Action(2, "Practicar estocada desviable", () => Emit(TrainingAttack.Parryable), !session.IsOnline);
                    Action(3, "Practicar imbloqueable", () => Emit(TrainingAttack.Unblockable), !session.IsOnline);
                    Action(4, session.PracticeActive ? "Terminar práctica" : "Omitir introducción / continuar", () =>
                    { session.StopPractice(); session.SkipIntroduction(); if (session.PracticeCompleted || session.Progression.Profile.TutorialSkipped) Show(ExpeditionScreen.None); });
                    break;
                case ExpeditionScreen.Options:
                    title.text = "OPCIONES";
                    horizontal.SetValueWithoutNotify(session.Options.HorizontalSensitivity);
                    vertical.SetValueWithoutNotify(session.Options.VerticalSensitivity);
                    master.SetValueWithoutNotify(session.Options.MasterVolume);
                    music.SetValueWithoutNotify(session.Options.MusicVolume);
                    effects.SetValueWithoutNotify(session.Options.EffectsVolume);
                    if (interfaceVolume != null) interfaceVolume.SetValueWithoutNotify(session.Options.InterfaceVolume);
                    if (ambienceVolume != null) ambienceVolume.SetValueWithoutNotify(session.Options.AmbienceVolume);
                    invert.SetIsOnWithoutNotify(session.Options.InvertY);
                    ConfigureMotionToggle();
                    break;
                case ExpeditionScreen.Result:
                    title.text = presentation != null ? contract.Boss.DisplayName : session.DisplayedResult switch
                    {
                        AttemptPhase.Victory => "VICTORIA · CONTRATO COMPLETADO",
                        AttemptPhase.Defeat => "DERROTA · CONTRATO FALLIDO",
                        _ => "ABANDONO · CONTRATO CERRADO"
                    };
                    body.text = contract.DisplayName + "\n" + contract.ArenaDisplayName + "\n\n" +
                        session.ResultDescription +
                        "\n\n" + Wallet(session.Progression.Profile) + "\n\nReintentar restaura ambos combatientes.\nEl nuevo intento comienza al cruzar el umbral.";
                    if (session.IsOnline) body.text += "\n\n" + session.RoomDescription(false);
                    if (session.IsRunning)
                    {
                        Action(0, "Reintentar contrato", session.RetryExpedition, session.CanResetAttempt);
                        Action(1, "Volver al refugio", session.ReturnToRefuge, session.IsHost && !session.PendingVictory && session.PaymentsSaved);
                    }
                    else Action(0, "Volver al inicio", () => Show(ExpeditionScreen.Main), !session.PendingVictory);
                    if (session.PendingVictory) Action(2, "Reintentar guardado del resultado", session.RetryProfileSave);
                    if (session.IsOnline) Action(3, session.IsHost ? "Cerrar sala" : "Salir de la sala", session.StopSession, true, UiSound.Cancel);
                    break;
            }
            if (session.UsingTestProfile) body.text = "PERFIL DE PRUEBA · DATOS AISLADOS\n" + body.text;
            HideUnusedActions();
            presentation?.RenderMenu(screen, session, contractIndex);
            FocusMenu(UnityEngine.EventSystems.EventSystem.current);
        }

        private void HideUnusedActions()
        {
            for (int i = 0; i < actions.Length; i++)
            {
                if ((renderedActions & (1 << i)) != 0) continue;
                actions[i].gameObject.SetActive(false);
                actions[i].onClick.RemoveAllListeners();
            }
        }

        private void ConfigureMotionToggle()
        {
            if (motionToggle == null)
            {
                motionToggle = Instantiate(invert, invert.transform.parent);
                motionToggle.name = "ReducedMotion";
                motionToggle.onValueChanged = new UnityEngine.UI.Toggle.ToggleEvent();
                motionToggle.onValueChanged.AddListener(value => { UiFeedback.SetReducedMotion(value); feedback?.Play(UiSound.Setting); });
                var rect = (RectTransform)motionToggle.transform;
                rect.anchorMin += Vector2.right * .42f;
                rect.anchorMax += Vector2.right * .42f;
                rect.Find("Label").GetComponent<TMP_Text>().text = "Reducir movimiento";
            }
            motionToggle.SetIsOnWithoutNotify(UiFeedback.ReducedMotion);
        }

        private void Emit(TrainingAttack attack) { Show(ExpeditionScreen.None); session.StopPractice(); input.RequestTestAttack(attack); }
        private void Update()
        {
            if (Time.unscaledTime >= saveAudioAt) SaveAudioOptions();
            bool ready = session.Hunter != null && session.Hunter.Object != null && session.Hunter.Object.IsValid;
            bool presenting = session.PresentingEncounter;
            if (presenting && screen != ExpeditionScreen.None) Show(ExpeditionScreen.None);
            foreach (var element in gameplayHud) element.SetActive(ready);
            RenderHudPrompts(ready && !presenting && !session.Busy && !session.CountingDown && screen == ExpeditionScreen.None);
            if (wasBusy != session.Busy) { wasBusy = session.Busy; RenderScreen(); }
            input.SetUiCapture(screen != ExpeditionScreen.None || session.Busy || session.CountingDown);
            if (session.Busy)
            {
                presentation?.RenderContractActivity(session);
                return;
            }
            if (!presenting && session.Progression != null && (profileRevision != session.Progression.Revision || shownReward != session.AppliedReward))
            {
                profileRevision = session.Progression.Revision;
                shownReward = session.AppliedReward;
                if (shownReward != null) feedback?.ShowReward(shownReward);
                if (screen != ExpeditionScreen.None) RenderScreen();
            }
            int revision = session.Room != null && session.Room.Object.IsValid ? session.Room.Revision : -1;
            if (roomRevision != revision || shownStatus != session.Status)
            { roomRevision = revision; shownStatus = session.Status; if (screen != ExpeditionScreen.None) RenderScreen(); }
            if (!session.IsRunning && session.PendingVictory && screen != ExpeditionScreen.Result) Show(ExpeditionScreen.Result);
            else if (!session.IsRunning && screen != ExpeditionScreen.Main && screen != ExpeditionScreen.Options && screen != ExpeditionScreen.Join && screen != ExpeditionScreen.Help &&
                !(screen == ExpeditionScreen.Result && IsFinished())) Show(IsFinished() ? ExpeditionScreen.Result : ExpeditionScreen.Main);
            else if (ready && (screen == ExpeditionScreen.Main || screen == ExpeditionScreen.Join)) Show(session.IsOnline ? ExpeditionScreen.Room : ExpeditionScreen.None);
            if (ready && IsFinished() && screen != ExpeditionScreen.Result) Show(ExpeditionScreen.Result);
            else if (!IsFinished() && screen == ExpeditionScreen.Result) Show(ExpeditionScreen.None);
            if (ready && session.IsRefuge && !session.IsOnline && !session.PracticeOffered)
            { session.PracticeOffered = true; Show(ExpeditionScreen.Training); }
            if (ready != wasReady) { wasReady = ready; if (screen != ExpeditionScreen.None) RenderScreen(); }
            presentation?.RenderContractActivity(session);
            if (presentation != null && presentation.ProposalNoticeVisible && Keyboard.current?.f6Key.wasPressedThisFrame == true)
                OpenProposedContract();
        }

        internal void CancelCountdownPreparation()
        {
            if (session.CountingDown && session.LocalHunterReady)
                session.SetPreparation(false, session.Contract.Id, session.Room.ProposalRevision);
        }

        private void RenderHudPrompts(bool visible)
        {
            var station = visible && session.IsRefuge ? session.CurrentInteraction : null;
            presentation?.RenderInteractionPrompt(interactionHint, station != null ? station.DisplayName : null, station != null ? station.Service : default);
            string hint = null, state = null;
            Color accent = UiPalette.Gold;
            if (visible && session.IsOnline && session.ArenaStage == EncounterStage.Combat)
            {
                var hunter = session.Hunter;
                hint = hunter.CooperationHint();
                state = hunter.IsDowned ? "Downed" : hunter.IsRescuing ? "Rescuing" : hunter.IsSpectating ? "Spectating" : "Cooperation";
                accent = hunter.IsDowned ? UiPalette.Warning : UiPalette.SteelBlue;
            }
            else if (visible && session.TutorialSavePending)
            {
                state = "SavePending";
                hint = "Práctica completada · Guardado pendiente. Reintenta desde el registro del cazador.";
                accent = UiPalette.Warning;
            }
            else if (visible && session.PracticeActive)
            {
                hint = state = PracticeInstruction(session.PracticeStep);
            }
            else if (visible && session.ArenaStage == EncounterStage.Waiting && session.PresentationSettings is { } presentation)
            {
                state = "SafeZone";
                hint = presentation.EntryHint;
                if (session.IsOnline && session.Room != null && session.Room.Object.IsValid)
                {
                    int participants = session.Room.Members.Count;
                    hint = $"{presentation.PartyEntryHint} · {Mathf.Min(session.Room.ArenaReadyCount, participants)}/{participants} {presentation.ReadyLabel}";
                }
            }
            presentation?.RenderFieldPrompt(practiceHint, hint, state, accent);
        }

        public static string Wallet(PlayerProfile profile) => $"Monedas: {profile.Coins} · Fragmentos de gremio: {profile.GuildFragments} · PM: {profile.AvailablePoints}/{profile.CreditedPm}" +
            $"\nHierros de ceniza: {profile.Iron} · Colmillos: {profile.Fangs} · Núcleos: {profile.Cores}\nAceros de cripta: {profile.CryptSteel} · Esquirlas de la ruina: {profile.RuinShards}";
        public static bool CanBuy(PlayerProfile profile, EquipmentSlot slot) => EquipmentRules.CanBuy(profile, slot);
        public static string SmithDescription(PlayerProfile profile) => Wallet(profile) +
            $"\n\nEspada R{profile.SwordRank}/3: +{profile.SwordRank * 4}% daño · Escudo R{profile.ShieldRank}/3: −{profile.ShieldRank * 5}% bloqueo" +
            $"\nCoraza R{profile.ArmorRank}/2 · Botas R{profile.BootsRank}/2 · Guanteletes R{profile.GauntletsRank}/2" +
            $"\nFrascos R{profile.FlaskRank}/1: {UpgradeTreeRules.FlaskFraction(profile.FlaskRank) * 100:0}% de vida · 3 cargas · Amuleto sin rangos" +
            "\n\nR1: 100 monedas + 1 fragmento\nR2: 220 monedas + 2 fragmentos\nR3: 360 monedas + 3 fragmentos" +
            "\nEspada de ceniza: receta + 140 monedas + 2 Hierros. +6% primer golpe tras parry (2 s), −2% otros golpes. Conserva rango." +
            "\nAmuleto del brezal: receta + 140 monedas + 2 Colmillos. +8% primer golpe tras evasión (2 s), +5% coste base de esquiva." +
            "\nEscudo monolítico: −8% bloqueo de ondas, +4% otros impactos. Guanteletes de cripta: +8% postura pesada en recuperación final, −3% fuera." +
            "\nArmadura de la ruina: +4 puntos de mitigación ante áreas del jefe, −2% velocidad base. Cada receta: 140 monedas y 2 materiales exclusivos.";
        public static string TreeDescription(PlayerProfile profile, int selected)
        {
            int branch = selected / 5;
            string text = $"PM ganados: {profile.CreditedPm} · Disponibles: {profile.AvailablePoints}\nInversión activa: {UpgradeTreeRules.Spent(profile.Tree)}/30 · Reinicio gratuito\n\n" + UpgradeTreeRules.Branches[branch];
            for (int i = branch * 5; i < Math.Min(branch * 5 + 5, UpgradeTreeRules.Ids.Length); i++)
                text += $"\n{(i == selected ? ">" : " ")} {UpgradeTreeRules.Ids[i]} {UpgradeTreeRules.Names[i]} R{profile.Tree.Rank(i)}/{UpgradeTreeRules.MaxRank(i)} · {UpgradeTreeRules.Cost(i)} PM/rango";
            return text + "\n\n" + UpgradeTreeRules.Effects[selected] + (branch == 3 ? "\nElige una mejora de técnica. Cambiarla es gratis." : " por rango\nRequiere: " + UpgradeTreeRules.Requirement(selected));
        }
        public static string RecordDescription(PlayerProfile profile, int boss = 1) => Wallet(profile) +
            $"\n\nEquipada: {TechniqueRules.Name(profile.EquippedTechnique)}\nSellos: {profile.Seals.Count}/5 · {(profile.SupremeGuild ? "Gremio Supremo" : "Campaña en curso")}" + HuntDescription(profile, boss) +
            (profile.ArchivedIron + (long)profile.ArchivedCores > 0 ? $"\nMateriales antiguos conservados en archivo: {profile.ArchivedIron} hierros · {profile.ArchivedCores} núcleos. Origen sin confirmar." : "");
        private static string HuntDescription(PlayerProfile profile, int boss)
        {
            var hunt = profile.Hunts.Find(h => h.BossId == CampaignRules.BossIds[boss - 1]) ?? new HuntRecord { BossId = CampaignRules.BossIds[boss - 1] };
            string text = "\n\n" + CampaignRules.BossNames[boss - 1] + $": {hunt.Victories} victorias · {hunt.Defeats} derrotas";
            text += $"\nSin daño: {hunt.NoDamageWins} · Sin curaciones: {hunt.NoHealingWins}";
            string[] ids = { "first-victory", "three-victories", "ten-victories", "no-healing", "no-damage" };
            string[] labels = { "Primera victoria (2 PM)", "Tres victorias (1 PM)", "Diez victorias (1 PM)", "Sin curaciones (1 PM)", "Sin recibir daño (1 PM)" };
            for (int i = 0; i < ids.Length; i++) text += "\n" + (profile.Achievements.Contains(hunt.BossId + ":" + ids[i]) ? "[X] " : "[ ] ") + labels[i];
            if (hunt.BossId == CampaignRules.BossIds[0]) text += "\n" + (profile.Achievements.Contains(hunt.BossId + ":perfect-guard") ? "[X] " : "[ ] ") + "Guardia perfecta: 2 estocadas desviadas, victoria apta. Emblema, 0 PM.";
            if (hunt.BossId == CampaignRules.BossIds[1]) text += "\n" + (profile.Achievements.Contains(hunt.BossId + ":trajectory-hunter") ? "[X] " : "[ ] ") + "Cazador de trayectorias: 2 contraataques tras embestidas distintas, victoria apta. Emblema, 0 PM.";
            text += "\nHazañas: victoria apta, sin derribos. Sin curaciones: ni frascos ni vida recibida; sin daño: cero vida perdida.";
            for (int size = 0; size < 4; size++) if (hunt.BestSeconds[size] > 0) text += $"\nRécord {size + 1} cazador(es): {hunt.BestSeconds[size]:0.0} s";
            return text;
        }
        public static string TrophyDescription(PlayerProfile profile)
        {
            string text = $"SELLOS {profile.Seals.Count}/5";
            for (int i = 0; i < 5; i++) text += "\n" + (profile.Seals.Contains(CampaignRules.BossIds[i]) ? "[X] " : "[ ] ") + CampaignRules.SealNames[i];
            return text + "\n" + (profile.SupremeGuild ? "TÍTULO: Gremio Supremo" : "Gremio Supremo: reúne los cinco sellos.");
        }
        public static string RewardDescription(RewardReceipt receipt, string message, bool saved = true, bool showTotals = true)
        {
            if (receipt == null) return "GUARDADO PENDIENTE\n" + message + "\nReintenta guardar antes de salir.";
            string text = saved ? "RESULTADO GUARDADO" : "RESULTADO CONFIRMADO · GUARDADO PENDIENTE";
            if (showTotals) text += $" · {receipt.Seconds:0.0} s";
            if (receipt.Result != AttemptPhase.Victory) text += receipt.Result == AttemptPhase.Defeat ?
                "\nDERROTA · Sin pago ni pérdida de recursos.\nObserva las preparaciones y castiga las recuperaciones." :
                "\nABANDONO · Sin pago, victoria ni derrota.";
            return text + RewardDetails(receipt, message, saved, showTotals);
        }

        internal static string RewardDetails(RewardReceipt receipt, string message, bool saved, bool showTotals)
        {
            string text = "";
            if (receipt.Result == AttemptPhase.Victory)
            {
                if (!receipt.Eligible) text += "\nVICTORIA SIN PARTICIPACIÓN · Sin pago ni desbloqueos.\n" + EligibilityDescription(receipt.EligibilityFailures, false);
                else
                {
                    if (showTotals)
                    {
                        int material = receipt.Iron + receipt.Fangs + receipt.Cores + receipt.CryptSteel + receipt.RuinShards;
                        text += $"\n+{receipt.Coins} monedas · +{receipt.GuildFragments} fragmento de gremio\n+{material} {HuntResultRules.Materials[Array.IndexOf(CampaignRules.BossIds, receipt.BossId)]}";
                        if (saved) text += $" · +{receipt.GrantedPm} PM";
                    }
                    if (!saved) text += "\nPM y logros pendientes de acreditar.";
                }
            }
            if (!string.IsNullOrEmpty(receipt.GrantedSeal))
                text += "\nPrimera victoria: " + CampaignRules.SealNames[Array.IndexOf(CampaignRules.BossIds, receipt.GrantedSeal)] + "\nReceta y técnica desbloqueadas.";
            if (!string.IsNullOrEmpty(receipt.GrantedAchievements)) text += "\nLogros: " + AchievementNames(receipt.GrantedAchievements);
            if (receipt.GrantedSupremeGuild) text += "\nTítulo obtenido: Gremio Supremo";
            if (receipt.Result == AttemptPhase.Victory && receipt.Eligible && !receipt.FeatEligible)
                text += "\nSin hazañas: " + EligibilityDescription(receipt.EligibilityFailures, true);
            if (!saved) text += "\n" + message + "\nReintenta guardar antes de salir.";
            return text;
        }

        public static string EligibilityDescription(HuntEligibilityFailure failures, bool feats)
        {
            string text = "";
            if (!feats)
            {
                if ((failures & HuntEligibilityFailure.ContributionWindow) != 0) text += "Faltan dos aportes separados por al menos 2 s. ";
                if ((failures & HuntEligibilityFailure.BaseMinimum) != 0) text += "Falta daño 2%, postura 5% o un rescate completo. ";
            }
            else
            {
                if ((failures & HuntEligibilityFailure.Presence) != 0) text += "Falta presencia desde el inicio. ";
                if ((failures & HuntEligibilityFailure.Falls) != 0) text += "Hubo derribos. ";
                if ((failures & HuntEligibilityFailure.Standing) != 0) text += "No terminó en pie. ";
                if ((failures & HuntEligibilityFailure.PhaseContribution) != 0) text += "Falta aporte en cada fase. ";
                if ((failures & HuntEligibilityFailure.FeatMinimum) != 0) text += "Falta daño 2% o postura 5%; rescatar no sustituye este mínimo. ";
            }
            return text.Length > 0 ? text.TrimEnd() : feats ? "No cumple presencia, cero derribos y aportes requeridos." :
                "Se requieren dos aportes separados por 2 s y daño 2%, postura 5% o un rescate.";
        }

        public static string MemberResultDescription(RoomMember member, AttemptPhase result) =>
            (result == AttemptPhase.Victory ? member.RewardEligible ? "Pago personal completo" :
                "Sin pago · " + EligibilityDescription(member.EligibilityFailures, false) :
                result == AttemptPhase.Defeat ? "Derrota · Sin pago" : "Abandono · Sin pago ni contadores") +
            (result == AttemptPhase.Victory && member.RewardEligible && !member.FeatEligible ?
                " · Sin hazañas: " + EligibilityDescription(member.EligibilityFailures, true) : "") +
            (member.Saved ? " · GUARDADO" : " · GUARDADO PENDIENTE");
        public static string AchievementNames(string ids) => ids.Replace("first-victory", "Primera victoria").Replace("three-victories", "Tres victorias")
            .Replace("ten-victories", "Diez victorias").Replace("no-healing", "Sin curaciones").Replace("no-damage", "Sin recibir daño").Replace("perfect-guard", "Guardia perfecta").Replace("trajectory-hunter", "Cazador de trayectorias").Replace("between-waves", "Entre las ondas").Replace("crypt-step", "Paso de cripta").Replace("siege-end", "Fin del asedio")
            .Replace(HuntMasteryRules.FastTimeId, "Marca rápida").Replace(",", ", ");

        internal static string HuntRankName(HuntRank rank) => rank switch
        {
            HuntRank.Apprentice => "Aprendiz",
            HuntRank.Hunter => "Cazador",
            HuntRank.Veteran => "Veterano",
            HuntRank.Master => "Maestro",
            _ => "Bloqueado"
        };
        public static string PracticeInstruction(PracticeStep step) => step switch
        {
            PracticeStep.Movement => "1/5 · WASD: muévete al menos 1,5 m. Ratón: gira la cámara.",
            PracticeStep.TargetLock => "2/5 · Botón central: fija el muñeco y vuelve a pulsar para liberarlo.",
            PracticeStep.LightHit => "3/5 · Acércate al muñeco y confirma un impacto ligero con LMB.",
            PracticeStep.Dodge => "4/5 · Espacio: esquiva. Su breve invulnerabilidad evita ataques.",
            PracticeStep.Heal => "5/5 · Herida de práctica: Q consume una carga y recupera vida.",
            _ => "Práctica completada. Puedes aceptar el contrato o seguir entrenando."
        };
        private void OnDestroy()
        {
            SaveAudioOptions();
            if (input != null) input.MenuChanged -= OnMenuChanged;
            if (session != null) session.InteractionRequested -= ShowService;
        }
    }
}
