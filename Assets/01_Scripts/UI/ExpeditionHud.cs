using System;
using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public enum ExpeditionScreen { None, Main, Pause, Contracts, Smith, Record, Training, Options, Result }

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
        [SerializeField] private UnityEngine.UI.Toggle invert;
        [SerializeField] private TMP_Text interactionHint;
        [SerializeField] private TMP_Text practiceHint;
        [SerializeField] private GameObject[] gameplayHud;
        private ExpeditionScreen screen;
        private ExpeditionScreen optionsReturn;
        private bool changing;
        private bool wasBusy;
        private bool wasReady;
        private int profileRevision = -1;
        private RewardReceipt shownReward;
        public ExpeditionScreen Screen => screen;

        private void Awake()
        {
            input.MenuChanged += OnMenuChanged;
            session.InteractionRequested += ShowService;
            horizontal.onValueChanged.AddListener(value => { session.Options.HorizontalSensitivity = value; ApplyOptions(); });
            vertical.onValueChanged.AddListener(value => { session.Options.VerticalSensitivity = value; ApplyOptions(); });
            master.onValueChanged.AddListener(value => { session.Options.MasterVolume = value; ApplyOptions(); });
            music.onValueChanged.AddListener(value => { session.Options.MusicVolume = value; ApplyOptions(); });
            effects.onValueChanged.AddListener(value => { session.Options.EffectsVolume = value; ApplyOptions(); });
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
        private void Action(int index, string label, Action callback, bool enabled = true)
        {
            var button = actions[index];
            button.gameObject.SetActive(true);
            button.GetComponentInChildren<TMP_Text>().text = label;
            button.interactable = enabled && !session.Busy;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => { callback(); if (!session.Busy) RenderScreen(); });
        }

        private void RenderScreen()
        {
            panel.SetActive(screen != ExpeditionScreen.None || session.Busy);
            optionsPanel.SetActive(screen == ExpeditionScreen.Options && !session.Busy);
            body.gameObject.SetActive(screen != ExpeditionScreen.Options || session.Busy);
            foreach (var button in actions) { button.gameObject.SetActive(false); button.onClick.RemoveAllListeners(); }
            back.gameObject.SetActive(screen != ExpeditionScreen.Main && screen != ExpeditionScreen.Result && screen != ExpeditionScreen.None && !session.Busy);
            if (session.Busy) { title.text = "PREPARANDO EXPEDICIÓN"; body.text = session.Status; return; }
            var contract = session.Contract;
            switch (screen)
            {
                case ExpeditionScreen.Main:
                    title.text = "CONTRACT SLAYERS";
                    body.text = "GREMIO DE LOS CAZADORES\n\nPrepárate en el refugio. Estudia al Guardián de Ceniza.\nEsquiva, administra tu resistencia y aprovecha sus recuperaciones.\n\n" + session.Status;
                    if (session.Progression != null) body.text += "\n\n" + session.Progression.Message;
                    Action(0, "Jugar solo", session.StartSession);
                    Action(1, "Opciones", OpenOptions);
                    Action(2, "Salir", session.QuitApplication);
                    break;
                case ExpeditionScreen.Pause:
                    title.text = "EXPEDICIÓN";
                    body.text = "La simulación continúa con el menú abierto.\n\nWASD: mover · Ratón: cámara · Central: fijar\nLMB: ligero · Shift+LMB: pesado\nEspacio: esquiva · RMB: bloqueo/parry\nQ: curación · E: Impulso\nF: interactuar · Esc: cerrar\n\n" + session.Status;
                    Action(0, "Continuar", () => Show(ExpeditionScreen.None));
                    Action(1, "Opciones", OpenOptions);
                    if (session.IsRefuge)
                    {
                        Action(2, "Práctica inicial", () => Show(ExpeditionScreen.Training));
                        Action(3, "Restaurar cazador y entrenamiento", input.RequestReset);
                    }
                    else
                    {
                        Action(2, "Abandonar y volver al refugio", session.ReturnToRefuge);
                        Action(3, "Reintentar desde la zona segura", input.RequestReset, session.CanResetAttempt);
                    }
                    break;
                case ExpeditionScreen.Contracts:
                    title.text = "TABLÓN DE CONTRATOS";
                    body.text = contract.DisplayName + "\nDificultad: " + contract.Difficulty + " · " + contract.PhaseCount + " fases\nArena: " + contract.ArenaDisplayName +
                        "\nCondición: " + contract.Conditions + "\nAcceso: " + contract.Requirements + "\n\nPAGO PREVISTO\n" + contract.ExpectedReward +
                        "\nSe guarda una vez al vencer.\n\nEstado: " + (!contract.IsAvailable ? "No disponible" : session.Preparation.Ready ? "LISTO PARA PARTIR" :
                        session.Preparation.Selected == contract ? "Seleccionado · falta confirmar" : "Disponible desde el inicio");
                    body.text += "\n\n" + Wallet(session.Progression.Profile);
                    Action(0, "Seleccionar Guardián normal", () => { session.ProposeContract(); RenderScreen(); }, contract.IsAvailable);
                    Action(1, "Confirmar preparación", () => { session.ConfirmPreparation(); RenderScreen(); }, session.Preparation.Selected != null);
                    Action(2, "Iniciar expedición", session.BeginExpedition, session.Preparation.Ready && session.Progression.CanSave);
                    break;
                case ExpeditionScreen.Smith:
                    title.text = "HERRERÍA";
                    body.text = SmithDescription(session.Progression.Profile) + "\n\n" + session.Progression.Message;
                    Action(0, "Mejorar espada al rango 1", () => session.BuyFirstUpgrade(EquipmentSlot.Sword), CanBuy(session.Progression.Profile, EquipmentSlot.Sword) && session.Progression.CanSave);
                    Action(1, "Mejorar escudo al rango 1", () => session.BuyFirstUpgrade(EquipmentSlot.Shield), CanBuy(session.Progression.Profile, EquipmentSlot.Shield) && session.Progression.CanSave);
                    break;
                case ExpeditionScreen.Record:
                    title.text = "REGISTRO DEL CAZADOR";
                    body.text = RecordDescription(session.Progression.Profile) + "\n\n" + session.Progression.Message;
                    Action(0, "Equipar Impulso", () => session.EquipImpulso(true), session.Progression.CanSave && session.Progression.Profile.EquippedAbility != PlayerProfile.ImpulsoId);
                    Action(1, "Retirar habilidad", () => session.EquipImpulso(false), session.Progression.CanSave && session.Progression.Profile.EquippedAbility != "");
                    if (session.TutorialSavePending) Action(2, "Reintentar guardado de práctica", session.RetryProfileSave);
                    break;
                case ExpeditionScreen.Training:
                    title.text = "PRÁCTICA DEL CAZADOR";
                    body.text = "Práctica breve y opcional:\n1. Muévete con WASD y gira la cámara.\n2. Fija y libera el muñeco con el botón central.\n3. Acércate y golpea con LMB.\n4. Esquiva con Espacio.\n5. Cura una herida de práctica con Q.\n\nPuedes repetirla o salir cuando quieras.\nLos recursos y el muñeco se restauran al comenzar.\n\nGolpes de defensa: practica desde el círculo ante el emisor.";
                    Action(0, "Iniciar / repetir práctica", () => { Show(ExpeditionScreen.None); session.RequestPractice(); });
                    Action(1, "Practicar golpe normal", () => Emit(TrainingAttack.Normal));
                    Action(2, "Practicar estocada desviable", () => Emit(TrainingAttack.Parryable));
                    Action(3, "Practicar imbloqueable", () => Emit(TrainingAttack.Unblockable));
                    Action(4, session.PracticeActive ? "Terminar práctica" : "Continuar sin práctica", () => { session.StopPractice(); Show(ExpeditionScreen.None); });
                    break;
                case ExpeditionScreen.Options:
                    title.text = "OPCIONES";
                    horizontal.SetValueWithoutNotify(session.Options.HorizontalSensitivity);
                    vertical.SetValueWithoutNotify(session.Options.VerticalSensitivity);
                    master.SetValueWithoutNotify(session.Options.MasterVolume);
                    music.SetValueWithoutNotify(session.Options.MusicVolume);
                    effects.SetValueWithoutNotify(session.Options.EffectsVolume);
                    invert.SetIsOnWithoutNotify(session.Options.InvertY);
                    break;
                case ExpeditionScreen.Result:
                    bool victory = session.Boss.Result == AttemptPhase.Victory;
                    title.text = victory ? "VICTORIA · CONTRATO COMPLETADO" : "DERROTA · CONTRATO FALLIDO";
                    body.text = contract.DisplayName + "\n" + contract.ArenaDisplayName + "\n\n" +
                        (victory ? RewardDescription(session.AppliedReward, session.Status) :
                        "No hay pago ni pérdida de recursos.\nObserva las preparaciones y castiga las recuperaciones.") +
                        "\n\n" + Wallet(session.Progression.Profile) + "\n\nReintentar restaura ambos combatientes.\nEl nuevo intento comienza al cruzar el umbral.";
                    Action(0, "Reintentar contrato", input.RequestReset, session.CanResetAttempt);
                    Action(1, "Volver al refugio", session.ReturnToRefuge, !session.PendingVictory);
                    if (session.PendingVictory) Action(2, "Reintentar guardado del pago", session.RetryProfileSave);
                    break;
            }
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
                ready && session.IsRefuge && session.PracticeCompleted ? "Práctica completada · F junto al muñeco permite repetirla." :
                ready && !session.IsRefuge && session.Boss != null && !session.Boss.EncounterEnabled ? "ZONA SEGURA · Cruza el arco para iniciar el contrato." : "";
            if (wasBusy != session.Busy) { wasBusy = session.Busy; RenderScreen(); }
            input.SetUiCapture(screen != ExpeditionScreen.None || session.Busy);
            if (session.Busy) return;
            if (session.Progression != null && (profileRevision != session.Progression.Revision || shownReward != session.AppliedReward))
            {
                profileRevision = session.Progression.Revision;
                shownReward = session.AppliedReward;
                if (screen != ExpeditionScreen.None) RenderScreen();
            }
            if (!session.IsRunning && screen != ExpeditionScreen.Main && screen != ExpeditionScreen.Options) Show(ExpeditionScreen.Main);
            else if (ready && screen == ExpeditionScreen.Main) Show(ExpeditionScreen.None);
            if (ready && IsFinished() && screen != ExpeditionScreen.Result) Show(ExpeditionScreen.Result);
            else if (!IsFinished() && screen == ExpeditionScreen.Result) Show(ExpeditionScreen.None);
            if (ready && session.IsRefuge && !session.PracticeOffered)
            { session.PracticeOffered = true; Show(ExpeditionScreen.Training); }
            if (ready != wasReady) { wasReady = ready; if (screen != ExpeditionScreen.None) RenderScreen(); }
        }

        public static string Wallet(PlayerProfile profile) => $"Monedas: {profile.Coins} · XP: {profile.Experience}\nHierro: {profile.Iron} · Colmillos: {profile.Fangs} · Núcleos: {profile.Cores}";
        public static bool CanBuy(PlayerProfile profile, EquipmentSlot slot) =>
            (slot == EquipmentSlot.Sword ? profile.SwordRank : profile.ShieldRank) == 0 &&
            profile.Coins >= EquipmentRules.FirstRankCoins && profile.Iron >= EquipmentRules.FirstRankIron;
        public static string SmithDescription(PlayerProfile profile) => Wallet(profile) +
            $"\n\nEspada: rango {profile.SwordRank} · +{profile.SwordRank * 8}% daño base\nEscudo: rango {profile.ShieldRank} · −{profile.ShieldRank * 5}% coste de bloqueo\n\nCada mejora a rango 1 cuesta:\n150 monedas + 2 fragmentos de hierro.\n\nCompra y guardado en una sola operación.\nLos rangos 2 y 3 aún no están disponibles.";
        public static string RecordDescription(PlayerProfile profile) => Wallet(profile) +
            $"\n\nNivel: {profile.Level} · Avance aún no disponible\nVictorias distintas: {profile.Victories.Count} · Sellos: {profile.LegendarySeals.Count}\nPráctica: {(profile.TutorialCompleted ? "completada y guardada" : "disponible")}\n\nHabilidad: {(profile.EquippedAbility == PlayerProfile.ImpulsoId ? "Impulso" : "ninguna")}\nE: próximo pesado en 5 s causa +25% daño.\nSe consume al iniciar el pesado, aunque falle.\nEnfriamiento: 25 s. Sin coste de resistencia.\n\nAtributos y otras habilidades: no disponibles.";
        public static string RewardDescription(RewardReceipt receipt, string message) => receipt == null ?
            "PAGO SIN CONFIRMAR\n" + message + "\nReintenta guardar antes de salir." :
            $"PAGO APLICADO Y GUARDADO\n+{receipt.Coins} monedas · +{receipt.Iron} hierro\n+{receipt.Experience} XP\nVictoria registrada.";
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
