using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class CryptVfxRig : MonoBehaviour
    {
        [SerializeField] internal Mesh seal, crescent, lance, fracture, veil, wisp, eyes;
        [SerializeField] internal Mesh warningQuad;
        [SerializeField] internal Material energy, apparition, warning, ribbon;
        [SerializeField] internal Material boneSurface, crystalSurface;
        [SerializeField] internal ParticleSystem smoke, souls, sparks, bones, chips;
        [SerializeField] internal TrailRenderer trail;
        [SerializeField] internal Light accent;
        [SerializeField] internal AnimationClip echoSwipe, echoIdle;

        public bool IsConfigured => seal != null && crescent != null && lance != null && fracture != null &&
            veil != null && wisp != null && eyes != null && warningQuad != null && energy != null && apparition != null && warning != null &&
            ribbon != null && boneSurface != null && crystalSurface != null && smoke != null && souls != null && sparks != null && bones != null && chips != null &&
            trail != null && accent != null && echoSwipe != null && echoIdle != null;
    }
}
