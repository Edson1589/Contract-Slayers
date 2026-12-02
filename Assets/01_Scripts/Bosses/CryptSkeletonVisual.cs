using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class CryptSkeletonVisual : MonoBehaviour
    {
        public const float FormSeconds = .66f;
        public const float ExitSeconds = .56f;
        public const float AdvanceStride = 1.68f;
        public const float SideStride = .90f;
        public const float Contact = .50f;
        public const float Recovery = .70f;
        private const float HitSeconds = .30f;
        private const float BlendSeconds = .09f;

        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Run = Animator.StringToHash("Base Layer.Run");
        private static readonly int SideLeft = Animator.StringToHash("Base Layer.SideLeft");
        private static readonly int SideRight = Animator.StringToHash("Base Layer.SideRight");
        private static readonly int Form = Animator.StringToHash("Base Layer.Form");
        private static readonly int Strike = Animator.StringToHash("Base Layer.Strike");
        private static readonly int Hit = Animator.StringToHash("Base Layer.Hit");
        private static readonly int Fall = Animator.StringToHash("Base Layer.Fall");
        private static readonly int Fade = Animator.StringToHash("Base Layer.Fade");

        [SerializeField] private Transform tip, spirit, leftSole, rightSole;
        private Animator animator;
        private Vector3 previousPosition;
        private float gait, lastMove, hitAt, blendStarted, outgoingPhase;
        private int locomotion, outgoing, lastFeedback;
        private bool hasPosition;

        public bool IsConfigured => tip != null && spirit != null && leftSole != null && rightSole != null &&
            TryGetComponent<Animator>(out var rig) && rig.runtimeAnimatorController != null;
        internal RuntimeAnimatorController Controller => (animator != null ? animator : GetComponent<Animator>()).runtimeAnimatorController;
        internal Vector3 WeaponPoint => tip.position;
        internal Vector3 SpiritPoint => spirit.position;
        internal int State { get; private set; }
        internal float Phase { get; private set; }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            animator.applyRootMotion = animator.fireEvents = false;
            animator.speed = 0;
        }

        private void OnDisable()
        {
            hasPosition = false;
            State = outgoing = lastFeedback = 0;
        }

        public static float StrikePose(ActionTiming timing, int elapsed, float delta) =>
            MonolithVisuals.AttackTime(timing, timing.Recovery, elapsed, delta, Contact, Recovery);

        internal Transform Draw(EncounterSummon actor, float age, float clock, float delta)
        {
            Vector3 position = actor.transform.position;
            if (!hasPosition)
            {
                hasPosition = true;
                previousPosition = position;
                lastMove = hitAt = float.NegativeInfinity;
                gait = 0;
                locomotion = Run;
            }
            Vector3 travel = position - previousPosition;
            previousPosition = position;
            travel.y = 0;
            int feedback = actor.FeedbackTick;
            if (feedback > lastFeedback)
            {
                lastFeedback = feedback;
                hitAt = feedback * delta - .65f;
            }
            if (age < FormSeconds)
            {
                Sample(Form, Mathf.Clamp01(age / FormSeconds), clock);
                return null;
            }
            if (actor.VisualStriking)
            {
                int elapsed = CombatRules.RenderElapsedTicks(actor.VisualStrikeTick, clock, delta);
                Sample(Strike, StrikePose(actor.VisualAttack.Timing, elapsed, delta), clock);
                return null;
            }
            float previousGait = gait;
            if (travel.sqrMagnitude is > .0000005f and < .49f)
            {
                float forward = Vector3.Dot(travel, actor.transform.forward);
                float side = Vector3.Dot(travel, actor.transform.right);
                bool lateral = Mathf.Abs(side) > Mathf.Abs(forward) * 1.2f;
                locomotion = lateral ? (side < 0 ? SideLeft : SideRight) : Run;
                gait += (lateral ? Mathf.Abs(side) / SideStride : forward / AdvanceStride) / transform.lossyScale.x;
                lastMove = clock;
            }
            float hitAge = clock - hitAt;
            bool hit = hitAge is >= 0 and < HitSeconds;
            if (clock - lastMove >= .11f)
            {
                if (hit) Sample(Hit, hitAge / HitSeconds, clock);
                else Sample(Idle, Mathf.Repeat((age - FormSeconds) / 2.25f, 1), clock);
                return null;
            }
            Sample(locomotion, Mathf.Repeat(gait, 1), clock);
            if (hit) spirit.parent.Rotate(actor.transform.right, -15f * Mathf.Sin(Mathf.PI * hitAge / HitSeconds), Space.World);
            if (MonolithVisuals.CrossedFootContact(previousGait, gait, 0)) return leftSole;
            return MonolithVisuals.CrossedFootContact(previousGait, gait, .5f) ? rightSole : null;
        }

        internal void DrawExit(bool broken, float age, float clock, int lastState, float lastPhase)
        {
            if (State == 0 && lastState != 0) Sample(lastState, lastPhase, clock);
            Sample(broken ? Fall : Fade, Mathf.Clamp01(age / ExitSeconds), clock);
        }

        private void Sample(int state, float phase, float clock)
        {
            if (State != state)
            {
                outgoing = State;
                outgoingPhase = Phase;
                State = state;
                blendStarted = clock;
            }
            float blend = Mathf.Clamp01((clock - blendStarted) / BlendSeconds);
            if (outgoing != 0 && blend < 1)
            {
                animator.Play(outgoing, 0, outgoingPhase);
                animator.Update(0);
                animator.CrossFade(state, BlendSeconds, 0, phase, blend);
            }
            else animator.Play(state, 0, phase);
            animator.Update(0);
            Phase = phase;
        }
    }
}
