using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class CryptPropVisual : MonoBehaviour
    {
        [SerializeField] private AnimationClip clip;

        public bool IsConfigured => clip != null && clip.length > 0;

        internal void Pose(float fraction)
        {
            if (clip != null) clip.SampleAnimation(gameObject, clip.length * Mathf.Clamp01(fraction));
        }

        internal void Loop(float age, float offset = 0)
        {
            if (clip != null) clip.SampleAnimation(gameObject, Mathf.Repeat(age + offset * clip.length, clip.length));
        }
    }
}
