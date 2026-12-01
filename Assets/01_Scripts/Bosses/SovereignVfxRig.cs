using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers
{
    public sealed class SovereignVfxRig : MonoBehaviour
    {
        [SerializeField] internal Mesh ground, seal, fissure, helix, crescent, waveFront, spire, lens, aegis;
        [SerializeField] internal Material groundMaterial, energy, mineral, apparition, ribbon, refraction;
        [SerializeField] internal ParticleSystem sparks, chips, dust;
        [SerializeField] internal Light keyLight;
        [SerializeField] internal Volume bloom;

        internal bool Ready => ground != null && seal != null && fissure != null && helix != null && crescent != null &&
            waveFront != null && spire != null && lens != null && aegis != null && groundMaterial != null && energy != null &&
            mineral != null && apparition != null && ribbon != null && refraction != null && sparks != null && chips != null &&
            dust != null && keyLight != null && bloom != null && bloom.sharedProfile != null;
    }
}
