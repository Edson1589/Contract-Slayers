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
            Apply();
        }

        private void LateUpdate() => Advance(Time.unscaledDeltaTime);

        public void Advance(float seconds)
        {
            if (group == null) return;
            progress = Mathf.MoveTowards(progress, visible ? 1 : 0, Mathf.Max(0, seconds) / 0.16f);
            Apply();
            if (!visible && progress <= 0) gameObject.SetActive(false);
        }

        private void Apply()
        {
            float eased = Mathf.SmoothStep(0, 1, progress);
            group.alpha = eased;
            transform.localScale = Vector3.one * Mathf.Lerp(0.985f, 1, eased);
        }
    }
}
