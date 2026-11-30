using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class AshGuardianFlame : MonoBehaviour
    {
        [SerializeField] private Renderer heatVeil;
        private static readonly int Fade = Shader.PropertyToID("_Fade");
        private static readonly int PhaseSeed = Shader.PropertyToID("_PhaseSeed");
        private Renderer[] layers;
        private MaterialPropertyBlock properties;

        internal void Draw(Vector3 center, Quaternion rotation, Vector3 scale, float fade, float seed, bool heat)
        {
            layers ??= GetComponentsInChildren<Renderer>(true);
            properties ??= new MaterialPropertyBlock();
            transform.SetPositionAndRotation(center, rotation);
            transform.localScale = scale;
            properties.SetFloat(Fade, fade);
            properties.SetFloat(PhaseSeed, seed);
            foreach (var layer in layers) layer.SetPropertyBlock(properties);
            heatVeil.enabled = heat;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        internal void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
