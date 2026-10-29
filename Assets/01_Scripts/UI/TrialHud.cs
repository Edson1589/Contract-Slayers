using TMPro;
using UnityEngine;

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

        private void Awake()
        {
            input.MenuChanged += ShowMenu;
            resumeButton.onClick.AddListener(() => input.SetMenuOpen(false));
            resetButton.onClick.AddListener(input.RequestReset);
            startButton.onClick.AddListener(session.StartSession);
            stopButton.onClick.AddListener(session.StopSession);
            invertToggle.SetIsOnWithoutNotify(hunterCamera.InvertY);
            invertToggle.onValueChanged.AddListener(value => hunterCamera.InvertY = value);
            sensitivitySlider.SetValueWithoutNotify(hunterCamera.Sensitivity);
            sensitivitySlider.onValueChanged.AddListener(value => hunterCamera.Sensitivity = value);
            ShowMenu(input.MenuOpen);
        }

        private void ShowMenu(bool open) => menu.SetActive(open);

        private void Update()
        {
            var hunter = session.Hunter;
            bool ready = hunter != null && hunter.Object != null && hunter.Object.IsValid;
            healthBar.value = ready ? hunter.Health / hunter.Definition.MaxHealth : 0f;
            staminaBar.value = ready ? hunter.Stamina / hunter.Definition.MaxStamina : 0f;
            healthText.text = ready ? $"VIDA  {hunter.Health:0} / {hunter.Definition.MaxHealth:0}" : "VIDA  —";
            staminaText.text = ready ? $"RESISTENCIA  {hunter.Stamina:0} / {hunter.Definition.MaxStamina:0}" : "RESISTENCIA  —";
            statusText.text = $"{session.Status} · Intento {session.AttemptNumber}";
            lockText.text = hunterCamera.IsLocked ? "OBJETIVO FIJADO" : "Botón central: fijar objetivo";
            resumeButton.interactable = ready;
            resetButton.interactable = ready && !session.Busy;
            startButton.interactable = !session.IsRunning && !session.Busy;
            stopButton.interactable = session.IsRunning && !session.Busy;
        }

        private void OnDestroy()
        {
            if (input != null) input.MenuChanged -= ShowMenu;
        }
    }
}
