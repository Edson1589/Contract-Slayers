using UnityEngine;

namespace ContractSlayers
{
    public sealed class MonolithVfxRig : MonoBehaviour
    {
        [SerializeField] internal Mesh shockFront, veins, beamSleeve, crystal, slate;
        [SerializeField] internal Material waveMaterial, veinMaterial, beamMaterial, crystalMaterial, stoneMaterial, fissureMaterial, refractionMaterial;
        [SerializeField] internal Mesh telegraphQuad;
        [SerializeField] internal Material telegraphMaterial;
        [SerializeField] internal ParticleSystem dust, chips, sparks;
        [SerializeField] internal TrailRenderer armTrail, projectileTrail;
        [SerializeField] internal Light coreLight;

        public bool IsConfigured => shockFront != null && veins != null && beamSleeve != null && crystal != null && slate != null &&
            waveMaterial != null && veinMaterial != null && beamMaterial != null && crystalMaterial != null &&
            stoneMaterial != null && fissureMaterial != null && refractionMaterial != null && telegraphQuad != null &&
            telegraphMaterial != null && dust != null && chips != null && sparks != null &&
            armTrail != null && projectileTrail != null && coreLight != null;

        internal void Clear()
        {
            dust.Clear();
            chips.Clear();
            sparks.Clear();
            ClearTrail(armTrail);
            ClearTrail(projectileTrail);
            coreLight.enabled = false;
        }

        internal static void ClearTrail(TrailRenderer trail)
        {
            trail.emitting = false;
            trail.Clear();
        }
    }
}
