using UnityEngine;

namespace ContractSlayers
{
    public sealed class RefugeAmbience : MonoBehaviour
    {
        [SerializeField] private Light[] hearthLights = System.Array.Empty<Light>();
        [SerializeField] private Transform[] banners = System.Array.Empty<Transform>();
        private float[] restingIntensity;
        private Quaternion[] restingRotation;

        private void OnEnable()
        {
            restingIntensity = new float[hearthLights.Length];
            for (int i = 0; i < hearthLights.Length; i++)
                restingIntensity[i] = hearthLights[i].intensity;

            restingRotation = new Quaternion[banners.Length];
            for (int i = 0; i < banners.Length; i++)
                restingRotation[i] = banners[i].localRotation;
        }

        private void Update()
        {
            float time = Time.time;
            bool reduce = UiFeedback.ReducedMotion;
            for (int i = 0; i < hearthLights.Length; i++)
            {
                float variation = Mathf.Sin(time * 6.7f + i * 1.9f) * .085f + Mathf.Sin(time * 13.1f + i) * .056f;
                hearthLights[i].intensity = restingIntensity[i] * (reduce ? 1f : 1f + variation);
            }

            for (int i = 0; i < banners.Length; i++)
            {
                float sway = Mathf.Sin(time * 1.45f + i * 1.3f);
                banners[i].localRotation = restingRotation[i] * Quaternion.Euler(reduce ? 0f : 2.1f * sway, 0f, reduce ? 0f : .55f * sway);
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < hearthLights.Length; i++)
                if (hearthLights[i] != null) hearthLights[i].intensity = restingIntensity[i];
            for (int i = 0; i < banners.Length; i++)
                if (banners[i] != null) banners[i].localRotation = restingRotation[i];
        }
    }
}
