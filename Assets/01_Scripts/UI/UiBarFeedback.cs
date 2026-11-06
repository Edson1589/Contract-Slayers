using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(UnityEngine.UI.Slider))]
    public sealed class UiBarFeedback : MonoBehaviour
    {
        [SerializeField] private RectTransform trail;
        [SerializeField] private UnityEngine.UI.Image warning;
        [SerializeField] private UnityEngine.UI.Image changeFlash;
        [SerializeField] private UiSound lossCue = UiSound.Damage;
        private UnityEngine.UI.Slider source;
        private float shown;
        private float hold;
        private float previous;
        private float pulse;
        private UiFeedback feedback;

        private void OnEnable()
        {
            source = GetComponent<UnityEngine.UI.Slider>();
            feedback = GetComponentInParent<UiFeedback>();
            shown = previous = source.normalizedValue;
            hold = 0;
            Draw(0);
        }

        private void LateUpdate() => Advance(Time.unscaledDeltaTime, Time.unscaledTime);

        public void Advance(float seconds, float time)
        {
            if (source == null) source = GetComponent<UnityEngine.UI.Slider>();
            float value = source.normalizedValue;
            if (value < previous)
            {
                hold = 0.3f;
                pulse = .3f;
                float loss = previous - value;
                if ((lossCue == UiSound.Damage && loss > .005f) ||
                    (lossCue == UiSound.Stamina && (loss >= .12f || previous > .2f && value <= .2f))) feedback?.Play(lossCue);
            }
            previous = value;
            pulse = Mathf.Max(0, pulse - Mathf.Max(0, seconds));
            hold = Mathf.Max(0, hold - Mathf.Max(0, seconds));
            if (value >= shown) shown = value;
            else if (hold <= 0) shown = Mathf.MoveTowards(shown, value, Mathf.Max(0, seconds) * 0.65f);
            Draw(time);
        }

        private void Draw(float time)
        {
            if (trail != null) trail.anchorMax = new Vector2(shown, 1);
            if (changeFlash != null)
            {
                var color = changeFlash.color;
                color.a = .24f * Mathf.Clamp01(pulse / .3f);
                if (changeFlash.color != color) changeFlash.color = color;
            }
            if (warning != null)
            {
                var color = warning.color;
                color.a = source.normalizedValue > 0 && source.normalizedValue <= 0.25f ?
                    0.35f + 0.2f * Mathf.Sin(time * 4) : 0;
                warning.color = color;
            }
        }
    }
}
