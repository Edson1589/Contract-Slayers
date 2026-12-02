using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class SovereignGuardianVisual : MonoBehaviour
    {
        public const float FormSeconds = .50f, ExitSeconds = .65f;
        public const float Contact = .48f, Recovery = .68f;
        public const float AdvanceStride = 1.48f, RetreatStride = 1.20f, SideStride = 1.24f;
        private const float HitSeconds = .31f, BlendSeconds = .10f;

        private static readonly int Form = Hash("Form"), Idle = Hash("Idle"), Advance = Hash("Advance"),
            Retreat = Hash("Retreat"), Left = Hash("Left"), Right = Hash("Right"), Strike = Hash("Strike"),
            Hit = Hash("Hit"), Fall = Hash("Fall"), Fade = Hash("Fade");

        [SerializeField] private Transform weapon, heart, leftSole, rightSole;
        private Animator animator;
        private Vector3 previousPosition;
        private bool tracking;
        private int animationState, outgoing, locomotion;
        private float pose, previousPose, blendStart, gait, lastMove;

        public bool IsConfigured => weapon != null && heart != null && leftSole != null && rightSole != null &&
            TryGetComponent<Animator>(out var rig) && rig.runtimeAnimatorController != null;
        internal Vector3 WeaponPoint => weapon.position;
        internal Vector3 HeartPoint => heart.position;

        private static int Hash(string state) => Animator.StringToHash("Base Layer." + state);

        private void Awake()
        {
            animator = GetComponent<Animator>();
            animator.applyRootMotion = animator.fireEvents = false;
            animator.speed = 0;
        }

        private void OnDisable()
        {
            tracking = false;
            animationState = outgoing = 0;
        }

        public static float StrikePose(ActionTiming timing, int elapsed, float delta) =>
            MonolithVisuals.AttackTime(timing, timing.Recovery, elapsed, delta, Contact, Recovery);

        internal Transform Draw(EncounterSummon actor, float age, float clock, float delta, float hitAge)
        {
            Vector3 position = actor.transform.position;
            if (!tracking)
            {
                tracking = true;
                previousPosition = position;
                gait = 0;
                lastMove = float.NegativeInfinity;
                locomotion = Advance;
            }
            Vector3 travel = Vector3.ProjectOnPlane(position - previousPosition, Vector3.up);
            previousPosition = position;

            if (actor.VisualStriking)
            {
                int elapsed = CombatRules.RenderElapsedTicks(actor.VisualStrikeTick, clock, delta);
                Sample(Strike, StrikePose(actor.VisualAttack.Timing, elapsed, delta), clock);
                return null;
            }
            if (age < FormSeconds)
            {
                Sample(Form, Mathf.Clamp01(age / FormSeconds), clock);
                return null;
            }

            float previousGait = gait;
            if (travel.sqrMagnitude is > .0000005f and < .49f)
            {
                float forward = Vector3.Dot(travel, actor.transform.forward);
                float side = Vector3.Dot(travel, actor.transform.right);
                bool lateral = Mathf.Abs(side) > Mathf.Abs(forward) * 1.15f;
                locomotion = lateral ? (side < 0 ? Left : Right) : forward < 0 ? Retreat : Advance;
                float stride = lateral ? SideStride : forward < 0 ? RetreatStride : AdvanceStride;
                gait += Mathf.Abs(lateral ? side : forward) / stride;
                lastMove = clock;
            }
            bool flinch = hitAge is >= 0 and < HitSeconds;
            if (clock - lastMove > .11f)
            {
                if (flinch) Sample(Hit, hitAge / HitSeconds, clock);
                else Sample(Idle, Mathf.Repeat(age / 2.5f, 1), clock);
                return null;
            }

            Sample(locomotion, Mathf.Repeat(gait, 1), clock);
            if (flinch)
                heart.parent.Rotate(actor.transform.right, -13f * Mathf.Sin(Mathf.PI * hitAge / HitSeconds), Space.World);
            if (MonolithVisuals.CrossedFootContact(previousGait, gait, 0)) return leftSole;
            return MonolithVisuals.CrossedFootContact(previousGait, gait, .5f) ? rightSole : null;
        }

        internal void DrawExit(bool broken, float age, float clock) =>
            Sample(broken ? Fall : Fade, Mathf.Clamp01(age / ExitSeconds), clock);

        // The authoritative transform is interpolated by Fusion. Only this art clone samples the clips.
        private void Sample(int state, float time, float clock)
        {
            if (animationState != state)
            {
                outgoing = animationState;
                previousPose = pose;
                animationState = state;
                blendStart = clock;
            }
            float blend = Mathf.Clamp01((clock - blendStart) / BlendSeconds);
            if (outgoing != 0 && blend < 1)
            {
                animator.Play(outgoing, 0, previousPose);
                animator.Update(0);
                animator.CrossFade(state, BlendSeconds, 0, time, blend);
            }
            else animator.Play(state, 0, time);
            animator.Update(0);
            pose = time;
        }
    }
}
