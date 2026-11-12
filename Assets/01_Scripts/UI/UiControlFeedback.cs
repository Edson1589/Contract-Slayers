using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(UnityEngine.UI.Selectable))]
    public sealed class UiControlFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler, ISubmitHandler
    {
        [SerializeField] private UnityEngine.UI.Image glow;
        [SerializeField] private UiBurstGraphic burst;
        [SerializeField] private UiSound cue = UiSound.Click;
        private UnityEngine.UI.Selectable control;
        private UiFeedback feedback;
        private bool hovered;
        private bool selected;
        private bool pressed;
        private float flash;
        private Color tint;
        private Tween scaleTween;
        private Vector3 targetScale = Vector3.one;
        public UiSound Cue { get => cue; set => cue = value; }
        public string BlockedMessage { get; set; } = "ACCIÓN BLOQUEADA · Revisa requisitos y estado de la sala.";

        private void OnEnable()
        {
            control = GetComponent<UnityEngine.UI.Selectable>();
            feedback = GetComponentInParent<UiFeedback>();
            hovered = selected = pressed = false;
            flash = 0; tint = UiFeedback.Gold;
            targetScale = transform.localScale = Vector3.one;
            if (glow != null) glow.color = Color.clear;
        }

        public void OnPointerEnter(PointerEventData data) { hovered = true; feedback?.Play(UiSound.Hover); }
        public void OnPointerExit(PointerEventData data) { hovered = false; pressed = false; }
        public void OnSelect(BaseEventData data) { selected = true; feedback?.Play(UiSound.Hover); }
        public void OnDeselect(BaseEventData data) { selected = pressed = false; }
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            if (control == null) control = GetComponent<UnityEngine.UI.Selectable>();
            if (feedback == null) feedback = GetComponentInParent<UiFeedback>();
            pressed = control.IsInteractable();
            Pulse(!pressed);
            if (pressed) feedback?.Play(cue);
            else feedback?.Notify(UiSound.Locked, BlockedMessage);
        }
        public void OnPointerUp(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) pressed = false; }
        public void OnSubmit(BaseEventData data)
        {
            // The original submit may already have spent resources and disabled this button.
            if (flash <= 0) Pulse(false);
            feedback?.Play(cue);
        }

        public void Pulse(bool error)
        {
            tint = error ? UiFeedback.Red : UiFeedback.Gold;
            flash = .3f;
            burst?.Emit(tint);
        }

        private void LateUpdate() => Advance(Time.unscaledDeltaTime);

        public void Advance(float seconds)
        {
            flash = Mathf.Max(0, flash - Mathf.Max(0, seconds));
            bool enabled = control != null && control.IsInteractable();
            var target = Vector3.one * (pressed && enabled && control is UnityEngine.UI.Button ? .98f : 1);
            if (target != targetScale)
            {
                scaleTween?.Kill(); targetScale = target;
                scaleTween = transform.DOScale(target, .1f).SetEase(Ease.OutCubic).SetUpdate(true).SetTarget(this).SetAutoKill(false).Pause();
            }
            if (scaleTween != null) scaleTween.Goto(scaleTween.Elapsed() + Mathf.Max(0, seconds), false);
            if (glow == null) return;
            var color = tint;
            color.a = flash > 0 ? flash / .3f * .25f : enabled && (hovered || selected) ?
                (glow.rectTransform.rect.width <= 6 ? .9f : .12f) : 0;
            var next = Color.Lerp(glow.color, color, Mathf.Clamp01(seconds * 22));
            if ((Vector4)(next - glow.color) != Vector4.zero) glow.color = next;
        }

        private void OnDisable()
        {
            scaleTween?.Kill(); scaleTween = null;
            targetScale = transform.localScale = Vector3.one;
            pressed = hovered = selected = false;
        }
    }
}
