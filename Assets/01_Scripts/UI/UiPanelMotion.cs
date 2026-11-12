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
        private Tween transition;

        public void SetVisible(bool value, int key)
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
            if (opening) feedback?.Play(UiSound.Open);
            else if (closing) feedback?.Play(UiSound.Close);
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
            transform.localScale = Vector3.one * Mathf.Lerp(0.992f, 1, progress);
        }

        private void OnDisable()
        {
            transition?.Kill(); transition = null;
            visible = false; contentKey = int.MinValue; progress = 0;
            transform.localScale = Vector3.one;
        }
    }
}
