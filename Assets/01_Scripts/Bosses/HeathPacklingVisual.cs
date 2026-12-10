using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class HeathPacklingVisual : MonoBehaviour
    {
        public const float FormSeconds = .32f;
        public const float FallSeconds = .63f;
        public const float FadeSeconds = .46f;
        public const float TrotStride = 1.05f;
        public const float SideStride = .64f;
        private const float BlendSeconds = .065f;
        private const float HitSeconds = .25f;

        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Trot = Animator.StringToHash("Base Layer.Trot");
        private static readonly int SideLeft = Animator.StringToHash("Base Layer.SideLeft");
        private static readonly int SideRight = Animator.StringToHash("Base Layer.SideRight");
        private static readonly int Form = Animator.StringToHash("Base Layer.Form");
        private static readonly int Bite = Animator.StringToHash("Base Layer.Bite");
        private static readonly int Hit = Animator.StringToHash("Base Layer.Hit");
        private static readonly int Fall = Animator.StringToHash("Base Layer.Fall");
        private static readonly int Fade = Animator.StringToHash("Base Layer.Fade");

        [SerializeField] private SkinnedMeshRenderer skin;
        [SerializeField] private Transform muzzle;
        private Animator animator;
        private Vector3 previousPosition;
        private float gait, lastMove, blendStarted, outgoingPhase;
        private int locomotion, outgoing;
        private bool hasPosition;

        public bool IsConfigured => skin != null && muzzle != null && TryGetComponent(out Animator rig) &&
            rig.runtimeAnimatorController != null;
        internal Renderer Skin => skin;
        internal Transform Muzzle => muzzle;
        internal int Pose { get; private set; }
        internal float Phase { get; private set; }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            animator.applyRootMotion = animator.fireEvents = false;
            animator.speed = 0;
        }

        private void OnDisable() => ResetPose();

        internal void ResetPose()
        {
            hasPosition = false;
            Pose = outgoing = 0;
            Phase = 0;
        }

        internal bool Draw(EncounterSummon actor, float clock, float age, int elapsed, float delta)
        {
            Vector3 position = actor.transform.position;
            if (!hasPosition)
            {
                hasPosition = true;
                previousPosition = position;
                lastMove = float.NegativeInfinity;
                gait = 0;
                locomotion = Trot;
            }
            Vector3 travel = position - previousPosition;
            previousPosition = position;
            travel.y = 0;
            if (actor.VisualStriking)
            {
                var timing = actor.VisualAttack.Timing;
                Sample(Bite, BeastVisuals.AttackAnimationTime(timing, timing.Recovery, elapsed, delta), clock);
                return false;
            }
            if (age < FormSeconds)
            {
                Sample(Form, Mathf.Clamp01(age / FormSeconds), clock);
                return false;
            }
            bool footfall = false;
            if (travel.sqrMagnitude is > .0000005f and < .49f)
            {
                float forward = Vector3.Dot(travel, actor.transform.forward);
                float side = Vector3.Dot(travel, actor.transform.right);
                bool lateral = Mathf.Abs(side) > Mathf.Abs(forward) * 1.2f;
                locomotion = lateral ? (side < 0 ? SideLeft : SideRight) : Trot;
                float stride = lateral ? Mathf.Abs(side) / SideStride : forward / TrotStride;
                footfall = HeathFangAudio.GaitContact(gait, stride) != 0;
                gait = Mathf.Repeat(gait + stride, 1);
                lastMove = clock;
            }
            bool moving = clock - lastMove < .09f;
            float hitAge = actor.FeedbackTick > 0 ?
                clock - (actor.FeedbackTick - CombatRules.Ticks(.65f, delta)) * delta : float.PositiveInfinity;
            if (hitAge >= 0 && hitAge < (moving ? .10f : HitSeconds))
                Sample(Hit, hitAge / HitSeconds, clock);
            else if (moving) Sample(locomotion, gait, clock);
            else Sample(Idle, Mathf.Repeat(age / 2.13f, 1), clock);
            return footfall && Pose == locomotion;
        }

        internal void DrawExit(bool killed, float age, float clock, int previousPose, float previousPhase)
        {
            if (Pose == 0 && previousPose != 0) Sample(previousPose, previousPhase, clock);
            Sample(killed ? Fall : Fade, Mathf.Clamp01(age / (killed ? FallSeconds : FadeSeconds)), clock);
        }

        private void Sample(int pose, float phase, float clock)
        {
            if (Pose != pose)
            {
                outgoing = Pose;
                outgoingPhase = Phase;
                Pose = pose;
                blendStarted = clock;
            }
            float blend = Mathf.Clamp01((clock - blendStarted) / BlendSeconds);
            if (outgoing != 0 && blend < 1)
            {
                animator.Play(outgoing, 0, outgoingPhase);
                animator.Update(0);
                animator.CrossFade(pose, BlendSeconds, 0, phase, blend);
            }
            else animator.Play(pose, 0, phase);
            animator.Update(0);
            Phase = phase;
        }
    }
}
