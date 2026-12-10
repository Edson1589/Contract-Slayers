using DG.Tweening;
using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasGroup))]
    public sealed class UiPanelMotion : MonoBehaviour
    {
        private CanvasGroup group;
        private float progress = 1;
        private bool visible = true;
        private int contentKey = int.MinValue;
        private UiFeedback feedback;
        private UiSound closeSound = UiSound.Close;
        private Tween transition;
        private UiSurfaceEffect atmosphere;
        private Vector2 fitSize;

        internal void FitWithinParent(Vector2 size)
        {
            fitSize = size;
            if (group != null) Apply();
        }

        public void SetVisible(bool value, int key, UiSurfaceEffect.Style effect = UiSurfaceEffect.Style.Steel,
            UiSound openCue = UiSound.Open, UiSound closeCue = UiSound.Close)
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (feedback == null) feedback = GetComponentInParent<UiFeedback>();
            bool opening = value && (!visible || contentKey != key);
            bool closing = !value && visible;
            visible = value;
            contentKey = key;
            // Release UI interaction immediately; only the closing artwork remains briefly.
            group.interactable = group.blocksRaycasts = value;
            if (value) gameObject.SetActive(true);
            if (opening) progress = 0;
            if (opening)
            {
                if (effect != UiSurfaceEffect.Style.None)
                {
                    if (atmosphere == null) atmosphere = UiSurfaceEffect.Attach((RectTransform)transform, "PanelAtmosphere");
                    var surface = effect == UiSurfaceEffect.Style.Embers ? transform.Find("InnerSurface") : null;
                    if (surface != null) atmosphere.transform.SetSiblingIndex(surface.GetSiblingIndex() + 1);
                    else atmosphere.transform.SetAsLastSibling();
                    bool continuous = effect != UiSurfaceEffect.Style.Triumph && effect != UiSurfaceEffect.Style.Ash;
                    atmosphere.Play(effect, UiSurfaceEffect.Accent(effect), continuous);
                }
                else if (atmosphere != null) atmosphere.enabled = false;
                closeSound = closeCue;
                feedback?.Play(openCue);
            }
            else if (closing) feedback?.Play(closeSound);
            if (opening || closing)
            {
                transition?.Kill();
                transition = DOTween.To(() => progress, value => progress = value, visible ? 1 : 0, .16f)
                    .SetEase(Ease.OutCubic).SetUpdate(true).SetTarget(this).SetAutoKill(false).Pause();
            }
            Apply();
        }

        private void LateUpdate() => Advance(Time.unscaledDeltaTime);

        public void Advance(float seconds)
        {
            if (group == null) return;
            // Advance only this owned tween so editor previews never drive unrelated animations.
            if (transition != null) transition.Goto(transition.Elapsed() + Mathf.Max(0, seconds), false);
            Apply();
            if (!visible && progress <= 0) gameObject.SetActive(false);
        }

        private void Apply()
        {
            group.alpha = progress;
            float fit = 1;
            if (fitSize.x > 0 && transform.parent is RectTransform parent && parent.rect.width > 0 && parent.rect.height > 0)
                fit = Mathf.Clamp01(Mathf.Min((parent.rect.width - 24) / fitSize.x, (parent.rect.height - 24) / fitSize.y));
            transform.localScale = Vector3.one * (fit * (UiFeedback.ReducedMotion ? 1 : Mathf.Lerp(.992f, 1, progress)));
        }

        private void OnDisable()
        {
            transition?.Kill(); transition = null;
            visible = false; contentKey = int.MinValue; progress = 0;
            transform.localScale = Vector3.one;
        }
    }
}
