using System;
using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public enum ExpeditionScreen { None, Main, Pause, Contracts, Smith, Record, Training, Options, Result, Join, Room, Attributes, Conditions, Preparation }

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
        [SerializeField] private UnityEngine.UI.Toggle invert;
        [SerializeField] private TMP_Text interactionHint;
        [SerializeField] private TMP_Text practiceHint;
        [SerializeField] private GameObject[] gameplayHud;
        [SerializeField] private TMP_InputField roomCodeInput;
        private ExpeditionScreen screen;
        private ExpeditionScreen optionsReturn;
        private bool changing;
        private bool wasBusy;
        private bool wasReady;
        private int profileRevision = -1;
        private RewardReceipt shownReward;
        private int roomRevision = -1;
        private string shownStatus;
        private int contractIndex;
        private int treeNode;
        private int recordBoss = 1, selectedAbility;
        public int SmithVariant { get; private set; }
        public bool SmithAmulet { get => SmithVariant == 1; private set => SmithVariant = value ? 1 : 0; }
        public void BrowseSmithVariant()
        {
            if (screen != ExpeditionScreen.Smith || session.Busy) return;
            SmithVariant = (SmithVariant + 1) % 5;
            feedback?.Play(UiSound.Click);
            RenderScreen();
        }
        private bool confirmTreeReset;
        private int resultPage = 1;
        private int renderedActions;
        private TextOverflowModes defaultOverflow;
        private UiFeedback feedback;
        private UiUpgradeView presentation;
        private UnityEngine.UI.Toggle motionToggle;
        private UiSurfaceEffect interactionEffect, practiceEffect;
        private string previousInteraction, previousPractice;
        public ExpeditionScreen Screen => screen;
        public int SelectedTreeNode => treeNode;
        public int SelectedRecordBoss => recordBoss;
        public int SelectedTechnique => selectedAbility;
        public bool ConfirmingTreeReset => confirmTreeReset;

        private void Awake()
        {
            defaultOverflow = body.overflowMode;
            feedback = GetComponent<UiFeedback>();
            presentation = GetComponent<UiUpgradeView>();
            input.MenuChanged += OnMenuChanged;
            session.InteractionRequested += ShowService;
            horizontal.onValueChanged.AddListener(value => { session.Options.HorizontalSensitivity = value; ApplyOptions(); });
            vertical.onValueChanged.AddListener(value => { session.Options.VerticalSensitivity = value; ApplyOptions(); });
            master.onValueChanged.AddListener(value => { session.Options.MasterVolume = value; ApplyOptions(); });
            music.onValueChanged.AddListener(value => { session.Options.MusicVolume = value; ApplyOptions(); });
            effects.onValueChanged.AddListener(value => { session.Options.EffectsVolume = value; ApplyOptions(); });
            if (interfaceVolume != null) interfaceVolume.onValueChanged.AddListener(value =>
            { session.Options.InterfaceVolume = value; presentation?.RenderOptions(session.Options); feedback?.Play(UiSound.Click); });
            invert.onValueChanged.AddListener(value => { session.Options.InvertY = value; ApplyOptions(); });
            back.onClick.AddListener(() => Show(screen == ExpeditionScreen.Options ? optionsReturn : ExpeditionScreen.None));
            Show(ExpeditionScreen.Main);
        }

        private void ApplyOptions()
        {
            session.Options.Apply(cameraDriver);
            presentation?.RenderOptions(session.Options);
        }
        private void OnMenuChanged(bool open)
        {
            if (changing) return;
            if (IsFinished()) Show(ExpeditionScreen.Result);
            else if (!session.IsRunning) Show(ExpeditionScreen.Main);
            else Show(open ? ExpeditionScreen.Pause : ExpeditionScreen.None);
        }
        private bool IsFinished() => session.Boss != null && session.Boss.AttemptFinished ||
            !session.IsRunning && session.ConfirmedResult != null;

        public void ShowService(RefugeService service)
        {
            if (!session.IsRefuge || session.Busy || screen != ExpeditionScreen.None) return;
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
            if (value == ExpeditionScreen.Conditions) value = ExpeditionScreen.Contracts;
            if (screen != value)
            {
                resultPage = 1;
                var events = UnityEngine.EventSystems.EventSystem.current;
                var selected = events != null ? events.currentSelectedGameObject : null;
                if (selected != null && selected.transform.IsChildOf(panel.transform)) events.SetSelectedGameObject(null);
            }
            confirmTreeReset = false;
            screen = value;
            changing = true;
            input.ClearPending();
            input.SetMenuOpen(value != ExpeditionScreen.None);
            input.SetUiCapture(value != ExpeditionScreen.None || session.Busy);
            changing = false;
            RenderScreen();
        }

        private void OpenOptions() { optionsReturn = screen; Show(ExpeditionScreen.Options); }
        private void FocusMenu(UnityEngine.EventSystems.EventSystem events)
        {
            if (events == null || screen == ExpeditionScreen.None || session.Busy) return;
            var current = events.currentSelectedGameObject;
            if (current != null && current.activeInHierarchy && current.transform.IsChildOf(panel.transform) &&
                current.TryGetComponent<UnityEngine.UI.Selectable>(out var selected) && selected.IsInteractable()) return;
            UnityEngine.UI.Selectable first = screen == ExpeditionScreen.Options ? horizontal :
                screen == ExpeditionScreen.Join ? roomCodeInput : null;
            if (first == null)
                foreach (var action in actions)
                    if (action.gameObject.activeInHierarchy && action.IsInteractable()) { first = action; break; }
            if (first == null && back.gameObject.activeInHierarchy) first = back;
            events.SetSelectedGameObject(first != null ? first.gameObject : null);
        }
        public void BrowseTreeNode(int node)
        {
            if (screen != ExpeditionScreen.Attributes || session.Busy || node < 0 || node >= 20) return;
            treeNode = node;
            confirmTreeReset = false;
            feedback?.Play(UiSound.Click);
            RenderScreen();
        }
        public void BrowseRecordBoss(int boss)
        {
            if (screen != ExpeditionScreen.Record || session.Busy || boss < 1 || boss > 5) return;
            recordBoss = boss;
            feedback?.Play(UiSound.Click);
            RenderScreen();
        }
        public void BrowseTechnique(int technique)
        {
            if (screen != ExpeditionScreen.Record || session.Busy || technique < 0 || technique >= Enum.GetValues(typeof(ActiveAbility)).Length) return;
            selectedAbility = technique;
            feedback?.Play(UiSound.Click);
            RenderScreen();
        }
        public void BrowseContract(int index)
        {
            if (screen != ExpeditionScreen.Contracts || session.Busy || index < 0 || index >= session.Contracts.Length) return;
            contractIndex = index;
            feedback?.Play(UiSound.Contract);
            RenderScreen();
        }
        private void Action(int index, string label, Action callback, bool enabled = true, UiSound cue = UiSound.Click)
        {
            var button = actions[index];
            renderedActions |= 1 << index;
            button.gameObject.SetActive(true);
            button.GetComponentInChildren<TMP_Text>().text = label;
            button.interactable = enabled && !session.Busy;
            bool profileAction = cue == UiSound.Purchase || cue == UiSound.Confirm &&
                (screen == ExpeditionScreen.Record || screen == ExpeditionScreen.Attributes);
            var presentation = button.GetComponent<UiControlFeedback>();
            if (presentation != null)
            {
                presentation.Cue = profileAction ? UiSound.Click : cue;
                presentation.BlockedMessage = screen == ExpeditionScreen.Smith ?
                    (session.Progression.CanSave ? "Revisa rango máximo, propiedad, receta y recursos." : "GUARDADO NO DISPONIBLE · Revisa el estado del perfil.") :
                    "ACCIÓN BLOQUEADA · Revisa requisitos, preparación y estado de la sala.";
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
                }
            });
        }

        private void RenderScreen()
        {
            bool busy = session.Busy;
            Effect style = busy ? Effect.Steel : screen switch
            {
                ExpeditionScreen.Main => Effect.Embers,
                ExpeditionScreen.Contracts or ExpeditionScreen.Preparation => Effect.Parchment,
                ExpeditionScreen.Smith => Effect.Forge,
                ExpeditionScreen.Record => Effect.Ink,
                ExpeditionScreen.Attributes => Effect.Runes,
                ExpeditionScreen.Join or ExpeditionScreen.Room => Effect.Frost,
                ExpeditionScreen.Pause => Effect.Smoke,
                ExpeditionScreen.Training => Effect.Practice,
                ExpeditionScreen.Result => session.DisplayedResult == AttemptPhase.Victory ? Effect.Triumph : Effect.Ash,
                _ => Effect.Steel
            };
            if (panel.TryGetComponent<UiPanelMotion>(out var motion))
                motion.SetVisible(screen != ExpeditionScreen.None || busy, (int)screen + (busy ? 100 : 0), style,
                    style == Effect.Parchment || style == Effect.Ink ? UiSound.Contract : style == Effect.Forge ? UiSound.Click : UiSound.Open);
            else panel.SetActive(screen != ExpeditionScreen.None || busy);
            optionsPanel.SetActive(screen == ExpeditionScreen.Options && !busy);
            if (roomCodeInput != null) roomCodeInput.gameObject.SetActive(screen == ExpeditionScreen.Join && !busy);
            ((RectTransform)actions[0].transform.parent).anchoredPosition = new Vector2(-35, screen == ExpeditionScreen.Join ? -260 : -160);
            body.enableAutoSizing = true;
            body.overflowMode = screen == ExpeditionScreen.Result ? TextOverflowModes.Page : defaultOverflow;
            body.pageToDisplay = resultPage;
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
                    Action(1, "Crear sala privada", () => { session.CreatePrivateRoom(); feedback?.WatchConnection(); });
                    Action(2, "Unirse mediante código", () => Show(ExpeditionScreen.Join));
                    Action(3, "Opciones", OpenOptions);
                    Action(4, session.PendingVictory ? "Reintentar guardado pendiente" : "Salir",
                        session.PendingVictory ? session.RetryProfileSave : session.QuitApplication);
                    break;
                case ExpeditionScreen.Join:
                    title.text = "UNIRSE A SALA PRIVADA";
                    body.text = "Pide al anfitrión el código de seis caracteres.\nAmbos equipos deben usar la misma versión del juego y región.\n\n" + session.Status;
                    Action(0, "Conectar", () => { session.JoinPrivateRoom(roomCodeInput.text); feedback?.WatchConnection(); });
                    Action(1, "Volver al menú", () => Show(ExpeditionScreen.Main));
                    break;
                case ExpeditionScreen.Room:
                    title.text = "SALA PRIVADA";
                    body.text = session.RoomDescription() + "\n\n" + contract.DisplayName + "\n" + session.ConditionDescription + "\nPago individual: " + session.ExpectedReward +
                        "\n\n" + (session.PartyReady ? "TODOS LISTOS" : "El anfitrión propone y todos confirman.") + "\n\n" + session.Status;
                    Action(0, "Tablón de contratos", () => Show(ExpeditionScreen.Contracts), session.IsRefuge);
                    Action(1, "Confirmar preparación", session.ConfirmPreparation, session.IsRefuge && session.ContractProposed, UiSound.Confirm);
                    Action(2, "Iniciar expedición", session.BeginExpedition, session.IsHost && session.IsRefuge && session.PartyReady);
                    Action(3, "Continuar", () => Show(ExpeditionScreen.None));
                    Action(4, session.IsHost ? "Cerrar sala" : "Salir de la sala", session.StopSession);
                    break;
                case ExpeditionScreen.Pause:
                    title.text = "EXPEDICIÓN";
                    body.text = "La simulación continúa con el menú abierto.\n\nWASD: mover · Ratón: cámara · Central: fijar\nLMB: ligero · Shift+LMB: pesado\nEspacio: esquiva · RMB: bloqueo/parry\nQ: curación · E: habilidad equipada\nF: interactuar · Esc: cerrar\n\n" + session.Status;
                    Action(0, "Continuar", () => Show(ExpeditionScreen.None));
                    Action(1, "Opciones", OpenOptions);
                    if (session.IsRefuge)
                    {
                        Action(2, "Práctica inicial", () => Show(ExpeditionScreen.Training));
                        Action(3, "Restaurar cazador y entrenamiento", input.RequestReset);
                    }
                    else
                    {
                        Action(2, "Abandonar contrato", session.AbandonAttempt, session.IsHost && session.PaymentsSaved);
                        Action(3, "Reintentar desde la zona segura", session.RetryExpedition, session.CanResetAttempt);
                    }
                    if (session.IsOnline) Action(4, "Sala / participantes / salir", () => Show(ExpeditionScreen.Room));
                    break;
                case ExpeditionScreen.Contracts:
                    var viewed = session.Contracts.Length > 0 ? session.Contracts[contractIndex % session.Contracts.Length] : contract;
                    title.text = "TABLÓN DE CONTRATOS";
                    body.text = $"FICHA {contractIndex + 1}/{session.Contracts.Length} · {viewed.DisplayName}\nArena: {viewed.ArenaDisplayName}\nAcceso: {CampaignRules.Requirements(viewed.BossNumber, 0)}\n" +
                        (CampaignRules.Eligible(session.Progression.Profile, viewed.Id) ? "Requisitos personales cumplidos." : "BLOQUEADO: faltan requisitos personales.") +
                        (viewed.IsAvailable ? "\nEncuentro disponible." : "\nEncuentro pendiente de implementación.") +
                        (session.Progression.Profile.Seals.Contains(CampaignRules.BossIds[viewed.BossNumber - 1]) ? "\nCOMPLETADO · Repetible" : "") +
                        $"\nPAGO: {viewed.ExpectedReward}\n\nPROPUESTA: {contract.DisplayName}\n" +
                        session.ConditionDescription + "\nPago individual: " + session.ExpectedReward + "\n" +
                        (session.PartyReady ? "LISTOS PARA PARTIR" : "Falta confirmar preparación.") + "\n" +
                        (session.IsOnline ? session.RoomDescription(false) : Wallet(session.Progression.Profile));
                    Action(0, "Ficha anterior", () => contractIndex = (contractIndex + session.Contracts.Length - 1) % session.Contracts.Length, session.Contracts.Length > 0, UiSound.Contract);
                    Action(1, "Ficha siguiente", () => contractIndex = (contractIndex + 1) % session.Contracts.Length, session.Contracts.Length > 0, UiSound.Contract);
                    Action(2, "Proponer esta ficha", () => session.SelectContract(viewed.Id), session.IsHost && session.IsRefuge, UiSound.Contract);
                    Action(3, "Confirmar propuesta", session.ConfirmPreparation, session.ContractProposed && contract.IsAvailable && CampaignRules.Eligible(session.Progression.Profile, contract.Id), UiSound.Confirm);
                    Action(4, "Iniciar expedición", session.BeginExpedition, session.IsHost && session.PartyReady && contract.IsAvailable && session.Progression.CanSave);
                    break;
                case ExpeditionScreen.Smith:
                    title.text = "HERRERÍA";
                    body.text = SmithDescription(session.Progression.Profile) + "\n\n" + session.Progression.Message;
                    var firstSlot = EquipmentRules.SmithSlot(SmithVariant, 0);
                    var secondSlot = EquipmentRules.SmithSlot(SmithVariant, 1);
                    int nextSword = EquipmentRules.Rank(session.Progression.Profile, firstSlot) + 1, nextShield = EquipmentRules.Rank(session.Progression.Profile, secondSlot) + 1;
                    Action(0, $"Confirmar {EquipmentRules.SlotName(firstSlot)} R{nextSword}", () => session.BuyUpgrade(firstSlot, nextSword), CanBuy(session.Progression.Profile, firstSlot) && session.Progression.CanSave, UiSound.Purchase);
                    Action(1, $"Confirmar {EquipmentRules.SlotName(secondSlot)} R{nextShield}", () => session.BuyUpgrade(secondSlot, nextShield), CanBuy(session.Progression.Profile, secondSlot) && session.Progression.CanSave, UiSound.Purchase);
                    int recipeBoss = SmithVariant + 1;
                    bool variantOwned = EquipmentRules.PieceOwned(session.Progression.Profile, recipeBoss);
                    bool variantEquipped = EquipmentRules.PieceEquipped(session.Progression.Profile, recipeBoss);
                    Action(2, "Fabricar " + EquipmentRules.PieceNames[SmithVariant], () => session.CraftBossPiece(recipeBoss), !variantOwned && session.Progression.CanSave &&
                        session.Progression.Profile.Recipes.Contains(CampaignRules.BossIds[SmithVariant]) && session.Progression.Profile.Coins >= 140 && EquipmentRules.Material(session.Progression.Profile, recipeBoss) >= 2, UiSound.Purchase);
                    Action(3, variantEquipped ? "Equipar pieza del gremio" : "Equipar variante", () => session.EquipBossPiece(recipeBoss, !variantEquipped), session.Progression.CanSave && (variantEquipped || variantOwned), UiSound.Confirm);
                    Action(4, "Registro y árbol de PM", () => Show(ExpeditionScreen.Record));
                    break;
                case ExpeditionScreen.Record:
                    title.text = "REGISTRO DEL CAZADOR";
                    body.text = RecordDescription(session.Progression.Profile, recordBoss) + "\n\n" + session.Progression.Message;
                    Action(0, "Jefe anterior", () => recordBoss = (recordBoss + 3) % 5 + 1);
                    Action(1, "Jefe siguiente", () => recordBoss = recordBoss % 5 + 1);
                    Action(2, "Ver técnica: " + CampaignRules.AbilityName((ActiveAbility)selectedAbility), () => selectedAbility = (selectedAbility + 1) % Enum.GetValues(typeof(ActiveAbility)).Length);
                    var chosenAbility = (ActiveAbility)selectedAbility;
                    Action(3, "Equipar " + CampaignRules.AbilityName(chosenAbility), () => session.EquipAbility(chosenAbility), session.Progression.CanSave &&
                        session.Progression.Profile.UnlockedAbilities.Contains(CampaignRules.AbilityId(chosenAbility)) && session.Progression.Profile.EquippedAbility != CampaignRules.AbilityId(chosenAbility), UiSound.Confirm);
                    Action(4, "Árbol de Puntos de Mejora", () => Show(ExpeditionScreen.Attributes));
                    break;
                case ExpeditionScreen.Attributes:
                    title.text = "ÁRBOL DE PUNTOS DE MEJORA";
                    body.text = TreeDescription(session.Progression.Profile, treeNode) + "\n\n" + session.Progression.Message +
                        (confirmTreeReset ? "\n¿Confirmar reinicio completo gratuito?" : "");
                    Action(0, "Nodo anterior", () => { treeNode = (treeNode + 19) % 20; confirmTreeReset = false; });
                    Action(1, "Nodo siguiente", () => { treeNode = (treeNode + 1) % 20; confirmTreeReset = false; });
                    int selectedNode = treeNode, rankToBuy = session.Progression.Profile.Tree.Rank(treeNode) + 1;
                    var proposedTree = session.Progression.Profile.Tree; proposedTree.Set(treeNode, rankToBuy);
                    Action(2, $"Confirmar {UpgradeTreeRules.Ids[treeNode]} R{rankToBuy}", () => session.BuyNode(selectedNode, rankToBuy),
                        session.Progression.CanSave && rankToBuy <= UpgradeTreeRules.MaxRank(treeNode) && UpgradeTreeRules.Valid(proposedTree, session.Progression.Profile.CreditedPm), UiSound.Purchase);
                    Action(3, confirmTreeReset ? "Confirmar reinicio gratuito" : "Reasignar todos los PM", () =>
                    { if (confirmTreeReset) { session.ResetTree(); confirmTreeReset = false; } else confirmTreeReset = true; }, session.Progression.CanSave, UiSound.Click);
                    Action(4, "Volver al Registro", () => Show(ExpeditionScreen.Record));
                    break;
                case ExpeditionScreen.Preparation:
                    title.text = "MESA DE PREPARACIÓN";
                    body.text = "Ajusta tu equipo, tus Puntos de Mejora y tu técnica antes de confirmar la expedición.";
                    Action(0, "Equipo y herrería", () => Show(ExpeditionScreen.Smith));
                    Action(1, "Árbol de Puntos de Mejora", () => Show(ExpeditionScreen.Attributes));
                    Action(2, "Registro y técnicas", () => Show(ExpeditionScreen.Record));
                    Action(3, "Contratos y expedición", () => Show(ExpeditionScreen.Contracts));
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
                    invert.SetIsOnWithoutNotify(session.Options.InvertY);
                    ConfigureMotionToggle();
                    break;
                case ExpeditionScreen.Result:
                    bool victory = session.DisplayedResult == AttemptPhase.Victory;
                    title.text = victory ? "VICTORIA · CONTRATO COMPLETADO" : session.DisplayedResult == AttemptPhase.Defeat ? "DERROTA · CONTRATO FALLIDO" : "ABANDONO · CONTRATO CERRADO";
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
                    if (session.IsOnline) Action(3, session.IsHost ? "Cerrar sala" : "Salir de la sala", session.StopSession);
                    break;
            }
            if (session.UsingTestProfile) body.text = "PERFIL DE PRUEBA · DATOS AISLADOS\n" + body.text;
            if (screen != ExpeditionScreen.Result) HideUnusedActions();
            presentation?.RenderMenu(screen, session, contractIndex);
            if (screen == ExpeditionScreen.Result)
            {
                body.ForceMeshUpdate();
                int pages = Mathf.Max(1, body.textInfo.pageCount);
                resultPage = Mathf.Clamp(resultPage, 1, pages);
                body.pageToDisplay = resultPage;
                if (pages > 1) Action(4, $"Más resultados ({resultPage}/{pages})", () => resultPage = resultPage % pages + 1);
                HideUnusedActions();
            }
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
                motionToggle.onValueChanged.AddListener(UiFeedback.SetReducedMotion);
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
            bool ready = session.Hunter != null && session.Hunter.Object != null && session.Hunter.Object.IsValid;
            foreach (var element in gameplayHud) element.SetActive(ready);
            interactionHint.text = ready && session.IsRefuge && screen == ExpeditionScreen.None && session.CurrentInteraction != null ?
                "F · " + session.CurrentInteraction.DisplayName : "";
            practiceHint.text = ready && session.TutorialSavePending ? "Práctica completada · Guardado pendiente. Reintenta desde el registro del cazador." :
                ready && session.PracticeActive ? PracticeInstruction(session.PracticeStep) :
                ready && !session.IsRefuge && session.Boss != null && !session.Boss.EncounterEnabled ? "ZONA SEGURA · Cruza el arco para iniciar el contrato." : "";
            if (ready && session.IsOnline && !session.IsRefuge && session.Boss != null && session.Boss.EncounterEnabled && !IsFinished())
                practiceHint.text = session.Hunter.CooperationHint();
            string practiceKey = practiceHint.text;
            if (ready && session.Hunter.IsDowned) practiceKey = "Downed";
            else if (ready && session.Hunter.IsRescuing) practiceKey = "Rescuing";
            UpdateHintEffect(interactionHint, screen == ExpeditionScreen.None ? interactionHint.text : "", ref previousInteraction, ref interactionEffect);
            UpdateHintEffect(practiceHint, screen == ExpeditionScreen.None ? practiceKey : "", ref previousPractice, ref practiceEffect);
            if (wasBusy != session.Busy) { wasBusy = session.Busy; RenderScreen(); }
            input.SetUiCapture(screen != ExpeditionScreen.None || session.Busy);
            if (session.Busy) return;
            if (session.Progression != null && (profileRevision != session.Progression.Revision || shownReward != session.AppliedReward))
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
            else if (!session.IsRunning && screen != ExpeditionScreen.Main && screen != ExpeditionScreen.Options && screen != ExpeditionScreen.Join &&
                !(screen == ExpeditionScreen.Result && IsFinished())) Show(IsFinished() ? ExpeditionScreen.Result : ExpeditionScreen.Main);
            else if (ready && (screen == ExpeditionScreen.Main || screen == ExpeditionScreen.Join)) Show(session.IsOnline ? ExpeditionScreen.Room : ExpeditionScreen.None);
            if (ready && IsFinished() && screen != ExpeditionScreen.Result) Show(ExpeditionScreen.Result);
            else if (!IsFinished() && screen == ExpeditionScreen.Result) Show(ExpeditionScreen.None);
            if (ready && session.IsRefuge && !session.IsOnline && !session.PracticeOffered)
            { session.PracticeOffered = true; Show(ExpeditionScreen.Training); }
            if (ready != wasReady) { wasReady = ready; if (screen != ExpeditionScreen.None) RenderScreen(); }
        }

        private static void UpdateHintEffect(TMP_Text label, string key, ref string previous, ref UiSurfaceEffect effect)
        {
            if (previous == key) return;
            previous = key;
            if (string.IsNullOrEmpty(key)) { if (effect != null) effect.enabled = false; return; }
            if (effect == null) effect = UiSurfaceEffect.Attach(label.rectTransform, "PromptGlint");
            effect.Play(Effect.Shine, UiPalette.Gold);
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
            for (int i = branch * 5; i < branch * 5 + 5; i++)
                text += $"\n{(i == selected ? ">" : " ")} {UpgradeTreeRules.Ids[i]} {UpgradeTreeRules.Names[i]} R{profile.Tree.Rank(i)}/{UpgradeTreeRules.MaxRank(i)} · {UpgradeTreeRules.Cost(i)} PM/rango";
            return text + "\n\n" + UpgradeTreeRules.Effects[selected] + " por rango\nRequiere: " + UpgradeTreeRules.Requirement(selected);
        }
        public static string RecordDescription(PlayerProfile profile, int boss = 1) => Wallet(profile) +
            $"\n\nEquipada: {CampaignRules.AbilityName(CampaignRules.Ability(profile.EquippedAbility))} · E\nSellos: {profile.Seals.Count}/5 · {(profile.SupremeGuild ? "Gremio Supremo" : "Campaña en curso")}" + HuntDescription(profile, boss) +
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
        public static string RewardDescription(RewardReceipt receipt, string message, bool saved = true) => receipt == null ?
            "GUARDADO PENDIENTE\n" + message + "\nReintenta guardar antes de salir." :
            $"{(saved ? "RESULTADO GUARDADO" : "RESULTADO CONFIRMADO · GUARDADO PENDIENTE")} · {receipt.Seconds:0.0} s\n" + (receipt.Result == AttemptPhase.Victory ? receipt.Eligible ?
            $"+{receipt.Coins} monedas · +{receipt.GuildFragments} fragmento de gremio\n+2 {HuntResultRules.Materials[Array.IndexOf(CampaignRules.BossIds, receipt.BossId)]}" +
                (saved ? $" · +{receipt.GrantedPm} PM" : "\nPM y logros pendientes de acreditar.") :
            "VICTORIA SIN PARTICIPACIÓN · Sin pago ni desbloqueos.\n" + EligibilityDescription(receipt.EligibilityFailures, false) :
            receipt.Result == AttemptPhase.Defeat ? "DERROTA · Sin pago ni pérdida de recursos.\nObserva las preparaciones y castiga las recuperaciones." :
            "ABANDONO · Sin pago, victoria ni derrota.") +
            (string.IsNullOrEmpty(receipt.GrantedSeal) ? "" : "\nPrimera victoria: " + CampaignRules.SealNames[Array.IndexOf(CampaignRules.BossIds, receipt.GrantedSeal)]) +
            (string.IsNullOrEmpty(receipt.GrantedSeal) ? "" : "\nReceta y técnica desbloqueadas.") +
            (string.IsNullOrEmpty(receipt.GrantedAchievements) ? "" : "\nLogros: " + AchievementNames(receipt.GrantedAchievements)) +
            (receipt.GrantedSupremeGuild ? "\nTítulo obtenido: Gremio Supremo" : "") +
            (receipt.Result == AttemptPhase.Victory && receipt.Eligible && !receipt.FeatEligible ?
                "\nSin hazañas: " + EligibilityDescription(receipt.EligibilityFailures, true) : "") +
            (saved ? "" : "\n" + message + "\nReintenta guardar antes de salir.");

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
            .Replace("ten-victories", "Diez victorias").Replace("no-healing", "Sin curaciones").Replace("no-damage", "Sin recibir daño").Replace("perfect-guard", "Guardia perfecta").Replace("trajectory-hunter", "Cazador de trayectorias").Replace("between-waves", "Entre las ondas").Replace("crypt-step", "Paso de cripta").Replace("siege-end", "Fin del asedio").Replace(",", ", ");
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
            if (input != null) input.MenuChanged -= OnMenuChanged;
            if (session != null) session.InteractionRequested -= ShowService;
        }
    }
}
