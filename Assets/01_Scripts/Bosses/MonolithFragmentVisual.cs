using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class MonolithFragmentVisual : MonoBehaviour
    {
        public const float Stride = 1.12f;
        public const float FormSeconds = .70f;
        public const float ExitSeconds = .48f;
        public const float HitSeconds = .23f;

        [SerializeField] private Transform core, leftSole, rightSole, recoil;
        private Animator animator;
        private Quaternion recoilRest;
        private int state, previous;
        private float pose, previousPose, transitionStart;

        public bool IsConfigured => core != null && leftSole != null && rightSole != null && recoil != null &&
            TryGetComponent<Animator>(out var rig) && rig.runtimeAnimatorController != null;

        internal Vector3 CorePoint => core.position;
        internal Vector3 SolePoint(bool left) => (left ? leftSole : rightSole).position;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            animator.applyRootMotion = animator.fireEvents = false;
            animator.speed = 0;
            recoilRest = recoil.localRotation;
        }

        private void OnDisable() => state = previous = 0;

        internal void Draw(float age, float clock, float distanceCycles, bool moving, float hitAge, bool reduced)
        {
            if (age < FormSeconds) Sample("Form", age / FormSeconds, clock, true);
            else if (moving) Sample("Run", Mathf.Repeat(distanceCycles, 1), clock);
            else Sample("Idle", Mathf.Repeat((age - FormSeconds) / 1.64f, 1), clock);

            recoil.localRotation = recoilRest;
            if (hitAge is >= 0 and < HitSeconds)
            {
                float t = hitAge / HitSeconds;
                float bump = Mathf.Sin(Mathf.PI * t) * (1 - .53f * t);
                recoil.Rotate(transform.right, (reduced ? -9 : -19) * bump, Space.World);
            }
        }

        internal void DrawExit(bool shattered, float age, float clock) =>
            Sample(shattered ? "Shatter" : "Absorb", Mathf.Clamp01(age / ExitSeconds), clock, true);

        // The renderer samples fixed poses after Fusion interpolation, with root movement owned by the actor.
        private void Sample(string name, float normalized, float clock, bool immediate = false)
        {
            int hash = Animator.StringToHash("Base Layer." + name);
            if (state != hash)
            {
                previous = state;
                previousPose = pose;
                state = hash;
                transitionStart = clock;
            }
            float blend = Mathf.Clamp01((clock - transitionStart) / .085f);
            if (!immediate && previous != 0 && blend < 1)
            {
                animator.Play(previous, 0, previousPose);
                animator.Update(0);
                animator.CrossFade(state, .085f, 0, normalized, blend);
            }
            else animator.Play(state, 0, normalized);
            animator.Update(0);
            pose = normalized;
        }
    }
}
