using Fusion;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ContractSlayers
{
    public sealed class HunterInput : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        private InputActionAsset instance;
        private InputActionMap gameplay;
        private InputAction tutorialContinue;
        private NetworkButtons presses;
        private bool uiCapture;
        private bool waitForRelease;
        private bool resetRequested;
        private int sequence;
        public bool MenuOpen { get; private set; }
        public bool CombatBlocked { get; set; }
        public bool GameplayEnabled => Application.isFocused && !MenuOpen && !uiCapture && !waitForRelease && !TextInputSelected();
        public Vector2 Look => GameplayEnabled ? gameplay.FindAction("Look").ReadValue<Vector2>() : Vector2.zero;
        public bool LockPressed => GameplayEnabled && gameplay.FindAction("LockTarget").WasPressedThisFrame();
        internal bool TutorialContinuePressed => GameplayEnabled && tutorialContinue.WasPressedThisFrame();
        public event System.Action<bool> MenuChanged;

        private void Awake()
        {
            instance = Instantiate(actions);
            gameplay = instance.FindActionMap("Gameplay", true);
            tutorialContinue = instance.FindAction("UI/TutorialContinue", true);
            instance.FindActionMap("UI", true).Enable();
        }

        internal string BindingLabel(string actionName)
        {
            var asset = instance != null ? instance : actions;
            var action = asset != null ? asset.FindAction(actionName) : null;
            return action == null ? "Sin asignar" : action.GetBindingDisplayString()
                .Replace("Delta", "Ratón").Replace("Shift", "Mayús").Replace("Barra Espaciadora", "Espacio")
                .Replace("Space", "Espacio").Replace("LMB", "Clic izq.").Replace("RMB", "Clic der.")
                .Replace("MMB", "Clic central").Replace("Entrar", "Enter").Replace("+", " + ");
        }

        private void Update()
        {
            if (waitForRelease && !(Keyboard.current != null && Keyboard.current.anyKey.isPressed) &&
                !(Mouse.current != null && (Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed || Mouse.current.middleButton.isPressed)))
                waitForRelease = false;
            if (instance.FindAction("UI/Menu").WasPressedThisFrame())
                SetMenuOpen(!MenuOpen);
            bool enabled = GameplayEnabled;
            UpdateGameplay(enabled);
            Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !enabled;
        }

        private void UpdateGameplay(bool enabled)
        {
            // Keep look input available while a fall suppresses combat intent.
            if (enabled) gameplay.Enable();
            else gameplay.Disable();
            if (enabled && !CombatBlocked)
            {
                Capture("Dodge", HunterButton.Dodge);
                Capture("Block", HunterButton.Block);
                Capture("Heal", HunterButton.Heal);
                Capture("Interact", HunterButton.Interact);
                if (gameplay.FindAction("LightAttack").WasPressedThisFrame())
                    presses.Set(gameplay.FindAction("Sprint").IsPressed() ? HunterButton.HeavyAttack : HunterButton.LightAttack, true);
            }
            else presses = default;
        }

        private void Capture(string name, HunterButton button)
        {
            if (gameplay.FindAction(name).WasPressedThisFrame()) presses.Set(button, true);
        }

        public void SetUiCapture(bool captured)
        {
            if (uiCapture && !captured) waitForRelease = true;
            uiCapture = captured;
            if (captured) presses = default;
        }

        public void SetMenuOpen(bool open)
        {
            if (MenuOpen == open) return;
            if (!open) waitForRelease = true;
            MenuOpen = open;
            presses = default;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            MenuChanged?.Invoke(open);
        }

        public void RequestReset() => resetRequested = true;
        public void ClearPending() { presses = default; resetRequested = false; }

        public HunterNetworkInput Consume(float cameraYaw)
        {
            var input = new HunterNetworkInput { CameraYaw = cameraYaw, Sequence = unchecked(++sequence) };
            // The developer reset remains available from the menu; gameplay intent does not.
            if (GameplayEnabled && !CombatBlocked)
            {
                input.Move = Vector2.ClampMagnitude(gameplay.FindAction("Move").ReadValue<Vector2>(), 1f);
                input.Buttons.Set(HunterButton.Sprint, gameplay.FindAction("Sprint").IsPressed());
                input.Buttons.Set(HunterButton.Block, gameplay.FindAction("Block").IsPressed());
                input.Buttons.Set(HunterButton.Interact, gameplay.FindAction("Interact").IsPressed());
                input.Buttons.Set(HunterButton.LightAttack, gameplay.FindAction("LightAttack").IsPressed() && !input.Buttons.IsSet(HunterButton.Sprint));
                input.Buttons.Set(HunterButton.HeavyAttack, gameplay.FindAction("HeavyAttack").IsPressed());
                input.Presses = presses;
            }
            else input.Buttons.Set(HunterButton.ActionsSuppressed, true);
            input.Presses.Set(HunterButton.Reset, resetRequested);
            resetRequested = false;
            presses = default;
            return input;
        }

        private static bool TextInputSelected()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && (selected.GetComponent<TMPro.TMP_InputField>() != null ||
                selected.GetComponent<UnityEngine.UI.InputField>() != null);
        }

        private void OnDestroy()
        {
            if (instance != null) { instance.Disable(); Destroy(instance); }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
