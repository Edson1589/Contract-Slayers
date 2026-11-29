using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    public sealed class TrialHud : MonoBehaviour
    {
        [SerializeField] private TrialSession session;
        [SerializeField] private HunterInput input;
        [SerializeField] private HunterCamera hunterCamera;
        [SerializeField] private UnityEngine.UI.Slider healthBar;
        [SerializeField] private UnityEngine.UI.Slider staminaBar;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private TMP_Text staminaText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text lockText;
        [SerializeField] private GameObject menu;
        [SerializeField] private UnityEngine.UI.Button resumeButton;
        [SerializeField] private UnityEngine.UI.Button resetButton;
        [SerializeField] private UnityEngine.UI.Button startButton;
        [SerializeField] private UnityEngine.UI.Button stopButton;
        [SerializeField] private UnityEngine.UI.Toggle invertToggle;
        [SerializeField] private UnityEngine.UI.Slider sensitivitySlider;
        [SerializeField] private TMP_Text combatText;
        [SerializeField] private TMP_Text trainingText;
        [SerializeField] private UnityEngine.UI.Slider dummyHealthBar;
        [SerializeField] private UnityEngine.UI.Button normalAttackButton;
        [SerializeField] private UnityEngine.UI.Button parryableAttackButton;
        [SerializeField] private UnityEngine.UI.Button unblockableAttackButton;
        [SerializeField] private UnityEngine.UI.Button areaAttackButton;
        [SerializeField] private UnityEngine.UI.Slider bossPostureBar;
        [SerializeField] private TMP_Text bossCueText;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private UnityEngine.UI.Button retryButton;
        [SerializeField] private TMP_Text cooperativeText;
        [SerializeField] private GameObject cooperativePanel;
        private UiUpgradeView presentation;
        private UiSurfaceEffect phaseEffect;
        private BossController observedBoss;
        private int previousPhase;

        private void Awake()
        {
            presentation = GetComponent<UiUpgradeView>();
            if (bossCueText != null) { bossCueText.enableAutoSizing = true; bossCueText.fontSizeMin = 16; bossCueText.fontSizeMax = 21; }
            if (session.IsExpedition) return;
            input.MenuChanged += ShowMenu;
            resumeButton.onClick.AddListener(() => input.SetMenuOpen(false));
            resetButton.onClick.AddListener(input.RequestReset);
            retryButton.onClick.AddListener(input.RequestReset);
            startButton.onClick.AddListener(session.StartSession);
            stopButton.onClick.AddListener(session.StopSession);
            normalAttackButton.onClick.AddListener(() => input.RequestTestAttack(TrainingAttack.Normal));
            parryableAttackButton.onClick.AddListener(() => input.RequestTestAttack(TrainingAttack.Parryable));
            unblockableAttackButton.onClick.AddListener(() => input.RequestTestAttack(TrainingAttack.Unblockable));
            areaAttackButton.onClick.AddListener(() => input.RequestTestAttack(TrainingAttack.Area));
            invertToggle.SetIsOnWithoutNotify(hunterCamera.InvertY);
            invertToggle.onValueChanged.AddListener(value => hunterCamera.InvertY = value);
            sensitivitySlider.SetValueWithoutNotify(hunterCamera.Sensitivity);
            sensitivitySlider.onValueChanged.AddListener(value => { hunterCamera.Sensitivity = value; hunterCamera.VerticalSensitivity = value; });
            ShowMenu(input.MenuOpen);
        }

        private void ShowMenu(bool open) => SetPanel(menu, open, Effect.Practice);

        private static void SetPanel(GameObject panel, bool open, Effect effect)
        {
            if (panel.TryGetComponent<UiPanelMotion>(out var motion)) motion.SetVisible(open, (int)effect, effect);
            else panel.SetActive(open);
        }

        private void Update()
        {
            var hunter = session.Hunter;
            bool ready = hunter != null && hunter.Object != null && hunter.Object.IsValid;
            var boss = session.Boss;
            bool bossReady = boss != null && boss.Object != null && boss.Object.IsValid;
            bool finished = bossReady && (boss.Result == AttemptPhase.Victory || boss.Result == AttemptPhase.Defeat);
            SetPanel(resultPanel, finished && !session.IsExpedition,
                finished && boss.Result == AttemptPhase.Victory ? Effect.Triumph : Effect.Ash);
            resultText.text = finished && boss.Result == AttemptPhase.Victory ? "VICTORIA\nGuardián de Ceniza derrotado" :
                "DERROTA\nObserva la preparación. Castiga la recuperación.";
            retryButton.interactable = ready && !session.Busy;
            if (!session.IsExpedition)
            {
                input.SetUiCapture(finished);
                ShowMenu(input.MenuOpen && !finished);
            }
            healthBar.value = ready ? hunter.Health / hunter.MaxHealth : 0f;
            staminaBar.value = ready ? (hunter.UnlimitedStamina ? 1f : hunter.Stamina / hunter.MaxStamina) : 0f;
            healthText.text = ready ? $"VIDA  {hunter.Health:0} / {hunter.MaxHealth:0}" : "VIDA  —";
            staminaText.text = ready ? (hunter.UnlimitedStamina ? "RESISTENCIA  ∞" : $"RESISTENCIA  {hunter.Stamina:0} / {hunter.MaxStamina:0}") : "RESISTENCIA  —";
            statusText.text = (session.UsingTestProfile ? "PERFIL DE PRUEBA · " : "") + $"{session.Status} · Intento {session.AttemptNumber}";
            lockText.text = hunterCamera.IsLocked ? "OBJETIVO FIJADO" : "Botón central: fijar objetivo";
            if (ready && hunter.IsSpectating)
                lockText.text = hunterCamera.SpectatedHunter != null ? "ESPECTADOR · Cazador " + hunterCamera.SpectatedHunter.Object.InputAuthority.PlayerId : "ESPECTADOR";
            resumeButton.interactable = ready;
            resetButton.interactable = ready && !session.Busy;
            startButton.interactable = !session.IsRunning && !session.Busy;
            stopButton.interactable = session.IsRunning && !session.Busy;
            normalAttackButton.interactable = parryableAttackButton.interactable = unblockableAttackButton.interactable =
                areaAttackButton.interactable = ready && session.Emitter != null && session.Emitter.Mode == TrainingAttack.None;
            combatText.text = ready ? $"CURAS  {hunter.HealingCharges}/{hunter.Combat.HealingCharges}\n{ActionName(hunter.Action)} · {WindowName(hunter.Window)}" +
                (hunter.ComboWindowOpen ? hunter.Action == HunterAction.Light2 ? " · CLIC O SHIFT + CLIC" : " · ENCADENAR" : "") +
                (hunter.IsInvulnerable ? " · INVULNERABLE" : hunter.IsParrying ? " · PARRY" : "") +
                $"\n{(hunter.HasFeedback ? OutcomeName(hunter.LastOutcome) : OutcomeName(hunter.Hitbox.LastOutcome))}" +
                (session.IsExpedition ? "\n" + AbilityStatus(hunter) : "") : "CURAS  —";
            if (ready && !hunter.IsStanding) combatText.text = $"CURAS  {hunter.HealingCharges}/{hunter.Combat.HealingCharges}\n" +
                (hunter.IsDowned ? $"DERRIBADO · {hunter.DownedSeconds:0.0} s" : "ESPECTADOR · Sin acciones de combate") + "\n" + AbilityStatus(hunter);
            if (cooperativeText != null && cooperativePanel != null)
            {
                cooperativePanel.SetActive(ready && session.IsOnline && !session.IsRefuge && bossReady && boss.ParticipantCount > 1);
                if (cooperativePanel.activeSelf)
                {
                    string allies = "COMPAÑEROS\n";
                    foreach (var player in hunter.Runner.ActivePlayers)
                        if (hunter.Runner.TryGetPlayerObject(player, out var obj) && obj != hunter.Object && obj.TryGetComponent<HunterController>(out var ally))
                        {
                            float progress = ally.Rescuer != null && ally.Rescuer.IsValid ? ally.Rescuer.GetComponent<HunterController>().RescueProgress : 0;
                            allies += AllyDescription(player.PlayerId, ally.Health, ally.MaxHealth, ally.Cooperation.Life, ally.DownedSeconds,
                                progress, ally.HealingCharges, AbilityStatus(ally)) + "\n\n";
                        }
                    cooperativeText.text = allies.TrimEnd();
                }
            }
            var dummy = session.Dummy;
            bool targetReady = dummy != null && dummy.Object != null && dummy.Object.IsValid;
            dummyHealthBar.value = targetReady ? dummy.Health / dummy.MaxHealth : 0;
            var emitter = session.Emitter;
            trainingText.text = (targetReady ? $"MUÑECO  {dummy.Health:0}/{dummy.MaxHealth:0}" : "MUÑECO  —") +
                (emitter != null && emitter.Object.IsValid && emitter.Mode != TrainingAttack.None ?
                $"\nEMISOR: {TrainingName(emitter.Mode)}\n{WindowName(emitter.Window)} · {emitter.SecondsUntilImpact:0.00} s al impacto" : "\nEsc: solicitar golpe de prueba");
            if (session.TechniquePractice.HasValue && targetReady && (emitter == null || emitter.Mode == TrainingAttack.None))
                trainingText.text = $"MUÑECO  {dummy.Health:0}/{dummy.MaxHealth:0}\n{dummy.LastDamage:0} daño · {dummy.LastPosture:0} postura";
            bossPostureBar.gameObject.SetActive(session.IsBossTrial);
            bossCueText.gameObject.SetActive(session.IsBossTrial);
            if (session.IsBossTrial)
            {
                dummyHealthBar.value = bossReady ? boss.Health / boss.MaxHealth : 0;
                bossPostureBar.value = bossReady ? boss.Posture / boss.MaxPosture : 0;
                trainingText.text = bossReady ? $"{boss.Definition.Boss.DisplayName}\nVIDA {boss.Health:0}/{boss.MaxHealth:0} · FASE {boss.Phase}\nPOSTURA {boss.Posture:0}/{boss.MaxPosture:0} · GRUPO {boss.ParticipantCount}" : "GUARDIÁN DE CENIZA";
                bossCueText.text = bossReady ? boss.Cue + (boss.ConditionCue != "" ? "\n" + boss.ConditionCue : "") +
                    (boss.AshPresent ? (boss.AshVisuallyActive ? "\nCENIZA ACTIVA · SAL DE LA FRANJA" : "\n¡CENIZA! · ABANDONA LA FRANJA") : "") +
                    (boss.Target != null && boss.Target.IsValid ? "\nOBJETIVO: Cazador " + boss.Target.InputAuthority.PlayerId : "") : "";
                if (bossReady) statusText.text = (session.UsingTestProfile ? "PERFIL DE PRUEBA · " : "") +
                    (session.IsOnline ? "Sala " + session.RoomCode : "Individual") + $" · Intento {session.AttemptNumber}\nEncuentro único";
                if (!session.IsExpedition && bossReady)
                {
                    if (observedBoss == boss && previousPhase != boss.Phase)
                    {
                        if (phaseEffect == null) phaseEffect = UiSurfaceEffect.Attach(bossCueText.rectTransform, "PhaseGlint");
                        phaseEffect.Play(Effect.Shine, UiPalette.Gold);
                    }
                    observedBoss = boss;
                    previousPhase = boss.Phase;
                }
                else observedBoss = null;
            }
        }

        private void LateUpdate() => presentation?.RenderCombat(session);

        private static string ActionName(HunterAction action) => action switch
        {
            HunterAction.Ready => "Disponible", HunterAction.Light1 => "Ligero 1/3", HunterAction.Light2 => "Ligero 2/3",
            HunterAction.Light3 => "Ligero 3/3", HunterAction.Heavy => "Pesado", HunterAction.Dodge => "Esquiva",
            HunterAction.Block => "Bloqueo", HunterAction.Heal => "Curación", HunterAction.Staggered => "Vulnerable",
            HunterAction.TechniqueCut => "Corte de la Cripta", HunterAction.Dead => "Sin vida · Esc para restaurar", _ => "Soltando defensa"
        };
        public static string AllyDescription(int player, float health, float maximum, HunterLifeState life, float downedSeconds,
            float rescueProgress, int charges, string ability) => $"Cazador {player} · VIDA {health:0}/{maximum:0}\n" +
            (life == HunterLifeState.Downed ? $"DERRIBADO {downedSeconds:0.0}s · RESCATE {rescueProgress * 100:0}%" :
            life == HunterLifeState.Spectating ? "ESPECTADOR" : "EN PIE") + $" · CURAS {charges}\n" + ability;
        public static string ReturnStepPrompt(HunterController hunter)
        {
            if (hunter.ReturnStepBlocked) return "PASO BLOQUEADO";
            return hunter.ReturnStepOpen ? $"E VOLVER · {Mathf.CeilToInt(hunter.AbilityActiveSeconds)} s" : null;
        }

        private static string AbilityStatus(HunterController hunter) => CampaignRules.AbilityName(hunter.EquippedAbility) +
            (ReturnStepPrompt(hunter) is string prompt ? " · " + prompt :
                hunter.AbilityActiveSeconds > 0 ? $" · ACTIVO {hunter.AbilityActiveSeconds:0.0}s" : "") +
            (hunter.AbilityCooldownSeconds > 0 ? $" · CD {hunter.AbilityCooldownSeconds:0.0}s" : " · E: LISTO");
        private static string WindowName(ActionWindow window) => window switch
        { ActionWindow.Windup => "Preparación", ActionWindow.Active => "ACTIVA", ActionWindow.Recovery => "Recuperación", _ => "" };
        private static string OutcomeName(DamageOutcome outcome) => outcome switch
        {
            DamageOutcome.Hit => "Impacto confirmado", DamageOutcome.Blocked => "Bloqueado", DamageOutcome.Parried => "¡PARRY!",
            DamageOutcome.Absorbed => "Bastión · Vida intacta", DamageOutcome.Evaded => "Evitado", DamageOutcome.GuardBroken => "Guardia rota", _ => ""
        };
        private static string TrainingName(TrainingAttack attack) => attack switch
        { TrainingAttack.Normal => "Normal", TrainingAttack.Parryable => "Parryable", TrainingAttack.Unblockable => "IMBLOQUEABLE", _ => "ÁREA" };

        private void OnDestroy()
        {
            if (input != null && !session.IsExpedition) input.SetUiCapture(false);
            if (input != null) input.MenuChanged -= ShowMenu;
        }
    }
}
