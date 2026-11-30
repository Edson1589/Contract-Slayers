using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class AshGuardianVfxRig : MonoBehaviour
    {
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private ParticleSystem flame;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private ParticleSystem fragments;
        [SerializeField] private TrailRenderer blade;
        [SerializeField] private Light reflectedLight;

        internal ParticleSystem Sparks => sparks;
        internal ParticleSystem Flame => flame;
        internal ParticleSystem Smoke => smoke;
        internal ParticleSystem Fragments => fragments;
        internal TrailRenderer Blade => blade;
        internal Light ReflectedLight => reflectedLight;

        internal void Clear()
        {
            sparks.Clear();
            flame.Clear();
            smoke.Clear();
            fragments.Clear();
            blade.emitting = false;
            blade.Clear();
            reflectedLight.enabled = false;
        }
    }
}
