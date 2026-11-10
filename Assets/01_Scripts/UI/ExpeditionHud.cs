using System;
using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public enum ExpeditionScreen { None, Main, Pause, Contracts, Smith, Record, Training, Options, Result, Join, Room, Attributes, Conditions }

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
        private UiFeedback feedback;
        private UiUpgradeView presentation;
        public ExpeditionScreen Screen => screen;

        private void Awake()
        {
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
            { session.Options.InterfaceVolume = value; feedback?.Play(UiSound.Click); });
            invert.onValueChanged.AddListener(value => { session.Options.InvertY = value; ApplyOptions(); });
            back.onClick.AddListener(() => Show(screen == ExpeditionScreen.Options ? optionsReturn : ExpeditionScreen.None));
            Show(ExpeditionScreen.Main);
        }

        private void ApplyOptions() => session.Options.Apply(cameraDriver);
        private void OnMenuChanged(bool open)
        {
            if (changing) return;
            if (!session.IsRunning) Show(ExpeditionScreen.Main);
            else if (IsFinished()) Show(ExpeditionScreen.Result);
            else Show(open ? ExpeditionScreen.Pause : ExpeditionScreen.None);
        }
        private bool IsFinished() => session.Boss != null &&
            (session.Boss.Result == AttemptPhase.Victory || session.Boss.Result == AttemptPhase.Defeat);

        public void ShowService(RefugeService service)
        {
            if (!session.IsRefuge || session.Busy || screen != ExpeditionScreen.None) return;
            Show(service == RefugeService.Contracts ? ExpeditionScreen.Contracts : service == RefugeService.Smith ? ExpeditionScreen.Smith :
                service == RefugeService.Record ? ExpeditionScreen.Record : ExpeditionScreen.Training);
        }
        public void Show(ExpeditionScreen value)
        {
            screen = value;
            changing = true;
            input.ClearPending();
            input.SetMenuOpen(value != ExpeditionScreen.None);
            input.SetUiCapture(value != ExpeditionScreen.None || session.Busy);
            changing = false;
            RenderScreen();
        }

        private void OpenOptions() { optionsReturn = screen; Show(ExpeditionScreen.Options); }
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
                    ((index == 0 ? session.Progression.Profile.SwordRank : session.Progression.Profile.ShieldRank) >= 3 ? "RANGO MÁXIMO ADQUIRIDO" :
                    !enabled && session.Progression.CanSave ? "RECURSOS INSUFICIENTES · Revisa la receta del siguiente rango." : "GUARDADO NO DISPONIBLE · Revisa el estado del perfil.") :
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
                    presentation?.Pulse(!saved);
                }
            });
        }

        private void RenderScreen()
        {
            if (panel.TryGetComponent<UiPanelMotion>(out var motion))
                motion.SetVisible(screen != ExpeditionScreen.None || session.Busy, (int)screen);
            else panel.SetActive(screen != ExpeditionScreen.None || session.Busy);
            optionsPanel.SetActive(screen == ExpeditionScreen.Options && !session.Busy);
            if (roomCodeInput != null) roomCodeInput.gameObject.SetActive(screen == ExpeditionScreen.Join && !session.Busy);
            ((RectTransform)actions[0].transform.parent).anchoredPosition = new Vector2(-35, screen == ExpeditionScreen.Join ? -260 : -160);
            body.enableAutoSizing = true;
            body.fontSizeMax = screen == ExpeditionScreen.Room || screen == ExpeditionScreen.Contracts || screen == ExpeditionScreen.Conditions || screen == ExpeditionScreen.Record ? 22 : 24;
            body.fontSizeMin = 18;
            body.gameObject.SetActive(screen != ExpeditionScreen.Options || session.Busy);
            foreach (var button in actions) { button.gameObject.SetActive(false); button.onClick.RemoveAllListeners(); }
            back.gameObject.SetActive(screen != ExpeditionScreen.Main && screen != ExpeditionScreen.Result && screen != ExpeditionScreen.None && !session.Busy);
            if (session.Busy) { title.text = "PREPARANDO EXPEDICIÓN"; body.text = session.Status; presentation?.RenderMenu(screen, session, contractIndex); return; }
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
                    Action(4, "Salir", session.QuitApplication);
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
                        Action(2, "Abandonar y volver al refugio", session.ReturnToRefuge, session.IsHost && session.PaymentsSaved);
                        Action(3, "Reintentar desde la zona segura", session.RetryExpedition, session.CanResetAttempt);
                    }
                    if (session.IsOnline) Action(4, "Sala / participantes / salir", () => Show(ExpeditionScreen.Room));
                    break;
                case ExpeditionScreen.Contracts:
                    var viewed = session.Contracts.Length > 0 ? session.Contracts[contractIndex % session.Contracts.Length] : contract;
                    var viewedCondition = viewed.Id == contract.Id ? session.Condition :
                        viewed.DifficultyIndex == 2 ? EncounterConditionRules.Legendary(viewed.BossNumber) : EncounterCondition.None;
                    title.text = "TABLÓN DE CONTRATOS";
                    body.text = $"FICHA {contractIndex + 1}/{session.Contracts.Length} · {viewed.DisplayName}\nCondición: " +
                        (viewed.DifficultyIndex == 2 ? viewed.Conditions : EncounterConditionRules.Name(viewedCondition)) +
                        (viewed.DifficultyIndex == 2 ? "" : "\n" + EncounterConditionRules.Description(viewedCondition)) + $"\nAcceso: {viewed.Requirements}\n" +
                        (CampaignRules.Eligible(session.Progression.Profile, viewed.Id) ? "Requisitos personales cumplidos." : "BLOQUEADO: faltan requisitos personales.") +
                        (viewed.IsAvailable ? "\nEncuentro disponible." : "\nEncuentro pendiente de implementación.") +
                        $"\nVida ×{CampaignRules.BossHealthMultiplier(viewed.DifficultyIndex):0.00} · Daño ×{CampaignRules.BossDamageMultiplier(viewed.DifficultyIndex):0.00}\nPAGO: {viewed.RewardFor(viewedCondition)}\n\nPROPUESTA: {contract.DisplayName}\n" +
                        session.ConditionDescription + "\nPago individual: " + session.ExpectedReward + "\n" +
                        (session.PartyReady ? "LISTOS PARA PARTIR" : "Falta confirmar preparación.") + "\n" +
                        (session.IsOnline ? session.RoomDescription(false) : Wallet(session.Progression.Profile));
                    Action(0, "Ficha anterior", () => contractIndex = (contractIndex + session.Contracts.Length - 1) % session.Contracts.Length, session.Contracts.Length > 0, UiSound.Contract);
                    Action(1, "Ficha siguiente", () => contractIndex = (contractIndex + 1) % session.Contracts.Length, session.Contracts.Length > 0, UiSound.Contract);
                    Action(2, viewed.DifficultyIndex == 1 ? "Proponer / elegir condición" : "Proponer esta ficha", () =>
                    { session.SelectContract(viewed.Id); Show(viewed.DifficultyIndex == 1 ? ExpeditionScreen.Conditions : ExpeditionScreen.Contracts); }, session.IsHost && session.IsRefuge, UiSound.Contract);
                    Action(3, "Confirmar propuesta", session.ConfirmPreparation, session.ContractProposed && contract.IsAvailable && CampaignRules.Eligible(session.Progression.Profile, contract.Id), UiSound.Confirm);
                    Action(4, "Iniciar expedición", session.BeginExpedition, session.IsHost && session.PartyReady && contract.IsAvailable && session.Progression.CanSave);
                    break;
                case ExpeditionScreen.Conditions:
                    title.text = "CONDICIÓN DEL CONTRATO DIFÍCIL";
                    body.text = contract.DisplayName + "\n" + session.ConditionDescription + "\nPago individual: " + session.ExpectedReward +
                        "\n\nSolo una condición. Cambiarla borra todas las confirmaciones.\n\n" +
                        "Caza sin auxilio: sin curaciones ni rescates; cero vida: espectador.\n" +
                        "Furia prolongada: 25 s con daño recibido −80%; después agotamiento.\n" +
                        "Terreno inestable: sectores avisados; cruz central segura.";
                    for (int i = 0; i <= 3; i++)
                    {
                        var condition = (EncounterCondition)i;
                        Action(i, EncounterConditionRules.Name(condition), () => session.SelectCondition(condition),
                            session.IsHost && session.IsRefuge && contract.DifficultyIndex == 1, UiSound.Contract);
                    }
                    Action(4, "Volver al tablón", () => Show(ExpeditionScreen.Contracts));
                    break;
                case ExpeditionScreen.Smith:
                    title.text = "HERRERÍA";
                    body.text = SmithDescription(session.Progression.Profile) + "\n\n" + session.Progression.Message;
                    Action(0, "Mejorar espada · siguiente rango", () => session.BuyFirstUpgrade(EquipmentSlot.Sword), CanBuy(session.Progression.Profile, EquipmentSlot.Sword) && session.Progression.CanSave, UiSound.Purchase);
                    Action(1, "Mejorar escudo · siguiente rango", () => session.BuyFirstUpgrade(EquipmentSlot.Shield), CanBuy(session.Progression.Profile, EquipmentSlot.Shield) && session.Progression.CanSave, UiSound.Purchase);
                    break;
                case ExpeditionScreen.Record:
                    title.text = "REGISTRO DEL CAZADOR";
                    body.text = RecordDescription(session.Progression.Profile) + "\n\n" + session.Progression.Message;
                    for (int i = 0; i < 3; i++)
                    {
                        var ability = (ActiveAbility)i;
                        Action(i, "Equipar " + CampaignRules.AbilityName(ability), () => session.EquipAbility(ability), session.Progression.CanSave &&
                            session.Progression.Profile.UnlockedAbilities.Contains(CampaignRules.AbilityId(ability)) && session.Progression.Profile.EquippedAbility != CampaignRules.AbilityId(ability), UiSound.Confirm);
                    }
                    Action(3, "Asignar / reasignar atributos", () => Show(ExpeditionScreen.Attributes));
                    if (session.TutorialSavePending) Action(4, "Reintentar guardado de práctica", session.RetryProfileSave);
                    break;
                case ExpeditionScreen.Attributes:
                    var profile = session.Progression.Profile;
                    title.text = "ATRIBUTOS";
                    body.text = AttributeDescription(profile) + "\n\n" + session.Progression.Message;
                    Action(0, "+1 Vida", () => session.AssignPoints(profile.HealthPoints + 1, profile.StaminaPoints, profile.SpeedPoints), profile.AvailablePoints > 0 && profile.HealthPoints < 3 && session.Progression.CanSave, UiSound.Confirm);
                    Action(1, "+1 Resistencia", () => session.AssignPoints(profile.HealthPoints, profile.StaminaPoints + 1, profile.SpeedPoints), profile.AvailablePoints > 0 && profile.StaminaPoints < 3 && session.Progression.CanSave, UiSound.Confirm);
                    Action(2, "+1 Velocidad", () => session.AssignPoints(profile.HealthPoints, profile.StaminaPoints, profile.SpeedPoints + 1), profile.AvailablePoints > 0 && profile.SpeedPoints < 3 && session.Progression.CanSave, UiSound.Confirm);
                    Action(3, "Recuperar todos los puntos · gratis", () => session.AssignPoints(0, 0, 0), session.Progression.CanSave, UiSound.Confirm);
                    Action(4, "Volver al registro", () => Show(ExpeditionScreen.Record));
                    break;
                case ExpeditionScreen.Training:
                    title.text = "PRÁCTICA DEL CAZADOR";
                    body.text = "Práctica breve y opcional:\n1. Muévete con WASD y gira la cámara.\n2. Fija y libera el muñeco con el botón central.\n3. Acércate y golpea con LMB.\n4. Esquiva con Espacio.\n5. Cura una herida de práctica con Q.\n\nPuedes repetirla o salir cuando quieras.\nLos recursos y el muñeco se restauran al comenzar.\n\nGolpes de defensa: practica desde el círculo ante el emisor.";
                    if (session.IsOnline) body.text = "La práctica guiada y el emisor se realizan en Jugar solo.\nPuedes probar movimiento y ataques contra el muñeco en esta sala.\n\n" + session.RoomDescription();
                    Action(0, "Iniciar / repetir práctica", () => { Show(ExpeditionScreen.None); session.RequestPractice(); }, !session.IsOnline);
                    Action(1, "Practicar golpe normal", () => Emit(TrainingAttack.Normal), !session.IsOnline);
                    Action(2, "Practicar estocada desviable", () => Emit(TrainingAttack.Parryable), !session.IsOnline);
                    Action(3, "Practicar imbloqueable", () => Emit(TrainingAttack.Unblockable), !session.IsOnline);
                    Action(4, session.PracticeActive ? "Terminar práctica" : "Continuar sin práctica", () => { session.StopPractice(); Show(ExpeditionScreen.None); });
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
                    break;
                case ExpeditionScreen.Result:
                    bool victory = session.Boss.Result == AttemptPhase.Victory;
                    title.text = victory ? "VICTORIA · CONTRATO COMPLETADO" : "DERROTA · CONTRATO FALLIDO";
                    body.text = contract.DisplayName + "\n" + contract.ArenaDisplayName + "\n\n" +
                        (victory ? RewardDescription(session.AppliedReward, session.Status) :
                        "No hay pago ni pérdida de recursos.\nObserva las preparaciones y castiga las recuperaciones.") +
                        "\n\n" + Wallet(session.Progression.Profile) + "\n\nReintentar restaura ambos combatientes.\nEl nuevo intento comienza al cruzar el umbral.";
                    if (session.IsOnline) body.text += "\n" + (session.PaymentsSaved ? "Regreso coordinado por el anfitrión." : "Esperando guardado de pagos de los participantes.");
                    Action(0, "Reintentar contrato", session.RetryExpedition, session.CanResetAttempt);
                    Action(1, "Volver al refugio", session.ReturnToRefuge, session.IsHost && !session.PendingVictory && session.PaymentsSaved);
                    if (session.PendingVictory) Action(2, "Reintentar guardado del pago", session.RetryProfileSave);
                    if (session.IsOnline) Action(3, session.IsHost ? "Cerrar sala" : "Salir de la sala", session.StopSession);
                    break;
            }
            if (session.UsingTestProfile) body.text = "PERFIL DE PRUEBA · DATOS AISLADOS\n" + body.text;
            presentation?.RenderMenu(screen, session, contractIndex);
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
            if (!session.IsRunning && screen != ExpeditionScreen.Main && screen != ExpeditionScreen.Options && screen != ExpeditionScreen.Join) Show(ExpeditionScreen.Main);
            else if (ready && (screen == ExpeditionScreen.Main || screen == ExpeditionScreen.Join)) Show(session.IsOnline ? ExpeditionScreen.Room : ExpeditionScreen.None);
            if (ready && IsFinished() && screen != ExpeditionScreen.Result) Show(ExpeditionScreen.Result);
            else if (!IsFinished() && screen == ExpeditionScreen.Result) Show(ExpeditionScreen.None);
            if (ready && session.IsRefuge && !session.IsOnline && !session.PracticeOffered)
            { session.PracticeOffered = true; Show(ExpeditionScreen.Training); }
            if (ready != wasReady) { wasReady = ready; if (screen != ExpeditionScreen.None) RenderScreen(); }
        }

        public static string Wallet(PlayerProfile profile) => $"Monedas: {profile.Coins} · Nivel: {profile.Level} · XP: {profile.Experience}" +
            (profile.Level < 10 ? $"/{CampaignRules.ExperienceForLevel(profile.Level + 1)}" : " · MÁXIMO") +
            $"\nHierro: {profile.Iron} · Colmillos: {profile.Fangs} · Núcleos: {profile.Cores}";
        public static bool CanBuy(PlayerProfile profile, EquipmentSlot slot) => EquipmentRules.CanBuy(profile, slot);
        public static string SmithDescription(PlayerProfile profile) => Wallet(profile) +
            $"\n\nEspada: rango {profile.SwordRank}/3 · +{profile.SwordRank * 8}% daño base\nEscudo: rango {profile.ShieldRank}/3 · −{profile.ShieldRank * 5}% coste de bloqueo\n\nRECETAS POR OBJETO\nRango 1: 150 monedas + 2 hierros\nRango 2: 300 monedas + 3 colmillos\nRango 3: 500 monedas + 4 núcleos\n\nCompras secuenciales y guardadas.";
        public static string RecordDescription(PlayerProfile profile) => Wallet(profile) +
            $"\n\nPuntos libres: {profile.AvailablePoints} · Normales: {CampaignRules.CountBits(CampaignRules.VictoryMask(profile, 0))}/5\nHabilidad: {CampaignRules.AbilityName(CampaignRules.Ability(profile.EquippedAbility))} · E: activar\nPráctica: {(profile.TutorialCompleted ? "completada" : "disponible")}\n\n" + TrophyDescription(profile) +
            "\n\nImpulso: próximo pesado que impacte +20%, 5 s · CD 25 s\nAliento: +30 resistencia · CD 30 s · II Normal\nDesafío: atención / bloqueo −20%, 5 s\nCD 35 s · III Normal · Solo una habilidad equipada";
        public static string TrophyDescription(PlayerProfile profile)
        {
            string text = $"SELLOS {profile.LegendarySeals.Count}/5";
            for (int i = 0; i < 5; i++) text += "\n" + (profile.LegendarySeals.Contains(CampaignRules.BossIds[i]) ? "[X] " : "[ ] ") + CampaignRules.SealNames[i];
            return text + "\n" + (profile.SupremeGuild ? "TÍTULO: Gremio Supremo" : "Gremio Supremo: reúne los cinco sellos.");
        }
        public static string AttributeDescription(PlayerProfile profile) => Wallet(profile) +
            $"\n\nPuntos libres: {profile.AvailablePoints}\nVida: {profile.HealthPoints}/3 · +{profile.HealthPoints * 10}%\nResistencia: {profile.StaminaPoints}/3 · +{profile.StaminaPoints * 8}%\nVelocidad: {profile.SpeedPoints}/3 · +{profile.SpeedPoints * 3}%\n\nReasignación gratuita en el refugio.\nVelocidad no cambia ataques ni esquivas.";
        public static string RewardDescription(RewardReceipt receipt, string message) => receipt == null ?
            "PAGO SIN CONFIRMAR\n" + message + "\nReintenta guardar antes de salir." :
            $"PAGO APLICADO Y GUARDADO\n+{receipt.Coins} monedas\n+{receipt.Iron} hierro · +{receipt.Fangs} colmillos · +{receipt.Cores} núcleos\n+{receipt.Experience} XP\nVictoria registrada." +
            (string.IsNullOrEmpty(receipt.GrantedSeal) ? "" : "\nPrimera victoria: " + CampaignRules.SealNames[Array.IndexOf(CampaignRules.BossIds, receipt.GrantedSeal)]) +
            (receipt.GrantedSupremeGuild ? "\nTítulo obtenido: Gremio Supremo" : "");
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
