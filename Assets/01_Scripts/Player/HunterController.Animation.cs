using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum HunterPose
    {
        None, Light1, Light2, Light3, Heavy, DodgeForward, DodgeBackward, DodgeLeft, DodgeRight,
        Heal, GuardBreak, Stagger, Death, Downed, Rescue, Revive, Cut, Step, Airborne, Land,
        GuardEnter, GuardHold, GuardExit, BlockImpact, Parry, ParryDeflect, ParryMiss, Hit, Focus, Bastion
    }

    public enum HunterGait { Forward, Backward, StrafeLeft, StrafeRight }

    public sealed partial class HunterController
    {
        public const string FullPoseLayer = "Action";
        public const string UpperPoseLayer = "Upper Body";
        public const string PoseTimePrefix = "Time_";
        public const string GaitParameter = "Direction";
        public const float AttackContactPose = .42f;
        public const float AttackFollowThroughPose = .69f;
        public const float FlaskApplicationPose = .69f;
        public const float FlaskFollowThroughPose = .77f;
        public const float DodgeFollowThroughPose = .76f;

        [Networked] private int TechniquePoseTick { get; set; }
        [Networked] private int RevivePoseTick { get; set; }

        private readonly PoseLayer fullPose = new PoseLayer(FullPoseLayer);
        private readonly PoseLayer upperPose = new PoseLayer(UpperPoseLayer);
        private static readonly int GaitId = Animator.StringToHash(GaitParameter);
        private int renderedImpactSequence, renderedAttackTick = int.MinValue, downedActionTick = int.MinValue;
        private HunterAction renderedAttack;
        private float hitstopUntil, hitstopPose, airPeak, landedTime = float.NegativeInfinity;
        private bool wasGrounded = true;
        private Quaternion rigRestRotation;
        private Transform head;

        internal Vector3 HeadPosition => head != null ? head.position : transform.position + Vector3.up * (IsDowned ? .3f : 1.7f);

        public static bool IsUpperPose(HunterPose pose) => pose >= HunterPose.GuardEnter;

        public static HunterPose DodgePose(Vector3 localDirection)
        {
            if (Mathf.Abs(localDirection.x) > Mathf.Abs(localDirection.z))
                return localDirection.x < 0 ? HunterPose.DodgeLeft : HunterPose.DodgeRight;
            return localDirection.z > 0 ? HunterPose.DodgeForward : HunterPose.DodgeBackward;
        }

        public static float TimedPose(ActionTiming timing, float elapsedTicks, float tickDelta, float contact, float followThrough)
        {
            int windup = CombatRules.Ticks(timing.Windup, tickDelta);
            int active = CombatRules.Ticks(timing.Active, tickDelta);
            int recovery = CombatRules.Ticks(timing.Recovery, tickDelta);
            if (elapsedTicks < windup)
                return Mathf.Lerp(0, contact, elapsedTicks / windup);
            if (elapsedTicks < windup + active)
                return Mathf.Lerp(contact, followThrough, (elapsedTicks - windup) / active);
            return Mathf.Lerp(followThrough, 1f, (elapsedTicks - windup - active) / Mathf.Max(1, recovery));
        }

        private void InitializeAnimation()
        {
            animator.applyRootMotion = false;
            rigRestRotation = animator.transform.localRotation;
            head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            fullPose.Initialize(animator);
            upperPose.Initialize(animator);
            renderedImpactSequence = ImpactSequence;
            renderedAttackTick = downedActionTick = int.MinValue;
            hitstopUntil = 0;
            wasGrounded = true;
            airPeak = transform.position.y;
            landedTime = float.NegativeInfinity;
        }

        public override void Render()
        {
            var velocity = transform.InverseTransformDirection(kcc.RealVelocity);
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            bool planted = CombatRules.IsAttack(Action) || Action == HunterAction.Dodge && VisualWindow == ActionWindow.Active;
            bool sprinting = IsSprinting && speed > .1f;
            animator.SetFloat(SpeedId, planted ? 0 : speed, .05f, Time.deltaTime);
            animator.SetBool(SprintingId, sprinting);
            var gait = speed < .16f || planted || sprinting ? HunterGait.Forward :
                Mathf.Abs(velocity.x) > Mathf.Abs(velocity.z) * 1.1f ? velocity.x < 0 ? HunterGait.StrafeLeft : HunterGait.StrafeRight :
                velocity.z < 0 ? HunterGait.Backward : HunterGait.Forward;
            animator.SetInteger(GaitId, (int)gait);
            float strideSpeed = gait switch
            {
                HunterGait.Forward => sprinting ? definition.SprintAnimationSpeed : definition.WalkAnimationSpeed,
                HunterGait.Backward => .60f * animator.transform.lossyScale.y,
                _ => .49f * animator.transform.lossyScale.y
            };
            animator.SetFloat(PlaybackId, Mathf.Clamp(speed / strideSpeed, .3f, gait == HunterGait.Forward ? 2.5f : 3.5f));

            float elapsedTicks = VisualElapsedTickTime;
            float elapsed = elapsedTicks * Runner.DeltaTime;
            float now = Time.unscaledTime;
            UpdateGroundPose(now);
            var full = SelectFullPose(elapsed, elapsedTicks, now, speed, velocity.y);
            var upper = full.pose == HunterPose.None ? SelectUpperPose(elapsed) : default;
            float fullBlend = Action == HunterAction.Dodge ? .025f : combat.AttackBlendSeconds;
            fullPose.Apply(animator, full.pose, full.progress, fullBlend, full.pose == HunterPose.Death ? .12f : fullBlend);
            upperPose.Apply(animator, upper.pose, upper.progress, .055f, .055f);
            FaceForRescue(full.pose == HunterPose.Rescue);
        }

        private (HunterPose pose, float progress) SelectFullPose(float elapsed, float ticks, float now, float speed, float verticalSpeed)
        {
            if (Action == HunterAction.Dead)
            {
                if (IsDowned)
                {
                    downedActionTick = ActionStartedTick;
                    return (HunterPose.Downed, elapsed / 1.05f);
                }
                return (HunterPose.Death, downedActionTick == ActionStartedTick ? 1 : elapsed / 1.12f);
            }

            if (CombatRules.IsAttack(Action))
            {
                if (ActionStartedTick != renderedAttackTick) hitstopUntil = 0;
                renderedAttackTick = ActionStartedTick;
                renderedAttack = Action;
                float progress = TimedPose(Timing, ticks, Runner.DeltaTime, AttackContactPose, AttackFollowThroughPose);
                if (ImpactSequence > renderedImpactSequence && HasInputAuthority && !UiFeedback.ReducedMotion &&
                    ImpactActionTick == ActionStartedTick)
                {
                    hitstopPose = Mathf.Clamp(progress, AttackContactPose, AttackFollowThroughPose);
                    hitstopUntil = now + (Action == HunterAction.Heavy ? combat.HeavyHitstop : combat.LightHitstop);
                }
                renderedImpactSequence = ImpactSequence;
                return (AttackPose(Action), now < hitstopUntil ? hitstopPose : progress);
            }

            renderedImpactSequence = ImpactSequence;
            if (Action == HunterAction.Dodge)
                return (DodgePose(transform.InverseTransformDirection(DodgeDirection)), TimedPose(Timing, ticks, Runner.DeltaTime, 0, DodgeFollowThroughPose));
            if (Action == HunterAction.Heal)
                return (HunterPose.Heal, TimedPose(Timing, ticks, Runner.DeltaTime, FlaskApplicationPose, FlaskFollowThroughPose));
            if (Action == HunterAction.Staggered)
                return (LastOutcome == DamageOutcome.GuardBroken ? HunterPose.GuardBreak : HunterPose.Stagger,
                    ticks / Mathf.Max(1, RecoveryTicks));
            if (Action == HunterAction.TechniqueCut)
                return (HunterPose.Cut, AttackContactPose + (1 - AttackContactPose) * ticks / Mathf.Max(1, RecoveryTicks));

            float techniqueTime = PoseAge(TechniquePoseTick);
            if (Phase == AttemptPhase.Victory)
            {
                if (EquippedAbility == ActiveAbility.Corte && techniqueTime is >= 0 and < .25f)
                    return (HunterPose.Cut, AttackContactPose + (1 - AttackContactPose) * techniqueTime / .25f);
                if (ImpactActionTick == renderedAttackTick && combat.GetAttack(renderedAttack) is { } attack)
                {
                    float attackTicks = (VisualTime / Runner.DeltaTime) - renderedAttackTick;
                    if (attackTicks < CombatRules.TotalTicks(attack.Timing, Runner.DeltaTime))
                        return (AttackPose(renderedAttack), TimedPose(attack.Timing, attackTicks, Runner.DeltaTime, AttackContactPose, AttackFollowThroughPose));
                }
            }

            if (Action != HunterAction.Ready || Phase is AttemptPhase.Victory or AttemptPhase.Defeat or AttemptPhase.Abandoned)
                return default;
            if (IsRescuing) return (HunterPose.Rescue, PoseAge(RescueStartedTick) / CooperationRules.RescueSeconds);
            if (RevivePoseTick != 0 && RevivePoseTick == ActionStartedTick && speed < .35f && elapsed < .52f)
                return (HunterPose.Revive, elapsed / .52f);
            if (EquippedAbility == ActiveAbility.ReturnStep && techniqueTime is >= 0 and < .19f)
                return (HunterPose.Step, techniqueTime / .19f);
            if (!VisualGrounded && airPeak - transform.position.y > .12f && verticalSpeed < -.4f)
                return (HunterPose.Airborne, Mathf.Clamp01(-verticalSpeed * .11f));
            if (now - landedTime < .24f) return (HunterPose.Land, (now - landedTime) / .24f);
            return default;
        }

        private (HunterPose pose, float progress) SelectUpperPose(float elapsed)
        {
            if (!IsStanding || Phase is AttemptPhase.Victory or AttemptPhase.Defeat or AttemptPhase.Abandoned)
                return default;
            float feedbackAge = FeedbackTick == 0 ? float.PositiveInfinity :
                PoseAge(FeedbackTick - CombatRules.Ticks(FeedbackSeconds, Runner.DeltaTime));
            if (Action == HunterAction.Block)
            {
                if (LastOutcome == DamageOutcome.Parried && feedbackAge is >= 0 and < .23f)
                    return (HunterPose.ParryDeflect, feedbackAge / .23f);
                if (LastOutcome == DamageOutcome.Blocked && feedbackAge is >= 0 and < .22f)
                    return (HunterPose.BlockImpact, feedbackAge / .22f);
                float parrySeconds = CombatRules.Ticks(combat.ParryWindow, Runner.DeltaTime) * Runner.DeltaTime;
                if (ParryEligible && elapsed < parrySeconds) return (HunterPose.Parry, elapsed / parrySeconds);
                if (ParryEligible && elapsed < parrySeconds + .13f)
                    return (HunterPose.ParryMiss, (elapsed - parrySeconds) / .13f);
                return elapsed < .10f ? (HunterPose.GuardEnter, elapsed / .10f) :
                    (HunterPose.GuardHold, Mathf.Repeat(Mathf.Max(0, elapsed - .10f) / .80f, 1));
            }
            if (Action == HunterAction.BlockRecovery)
                return (HunterPose.GuardExit, VisualElapsedTickTime / Mathf.Max(1, RecoveryTicks));
            if (Action != HunterAction.Ready) return default;
            if (LastOutcome == DamageOutcome.Hit && feedbackAge is >= 0 and < .24f)
                return (HunterPose.Hit, feedbackAge / .24f);
            float techniqueAge = PoseAge(TechniquePoseTick);
            if (techniqueAge is >= 0 and < .40f && EquippedAbility is not (ActiveAbility.Corte or ActiveAbility.ReturnStep))
                return (EquippedAbility == ActiveAbility.Bastion ? HunterPose.Bastion : HunterPose.Focus, techniqueAge / .40f);
            return default;
        }

        private void UpdateGroundPose(float now)
        {
            float height = transform.position.y;
            bool grounded = VisualGrounded;
            if (!grounded) airPeak = Mathf.Max(height, airPeak);
            else
            {
                if (!wasGrounded && airPeak - height > .24f) landedTime = now;
                airPeak = height;
            }
            wasGrounded = grounded;
        }

        private void FaceForRescue(bool rescuing)
        {
            if (animator.transform == transform) return;
            Quaternion facing = rigRestRotation;
            if (rescuing && RescueTarget != null)
            {
                var offset = transform.InverseTransformDirection(RescueTarget.transform.position - transform.position);
                float yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
                facing = Quaternion.Euler(0, yaw, 0) * rigRestRotation;
            }
            animator.transform.localRotation = Quaternion.Slerp(animator.transform.localRotation, facing, Time.deltaTime * 14f);
        }

        private float PoseAge(int tick) => tick == 0 ? float.PositiveInfinity : VisualTime - tick * Runner.DeltaTime;

        private static HunterPose AttackPose(HunterAction action) => action switch
        {
            HunterAction.Light1 => HunterPose.Light1,
            HunterAction.Light2 => HunterPose.Light2,
            HunterAction.Light3 => HunterPose.Light3,
            _ => HunterPose.Heavy
        };

        private sealed class PoseLayer
        {
            private static readonly HunterPose[] Poses = (HunterPose[])System.Enum.GetValues(typeof(HunterPose));
            private static readonly int[] TimeIds = System.Array.ConvertAll(Poses,
                pose => Animator.StringToHash(PoseTimePrefix + pose));
            private readonly int[] stateIds;
            private readonly string name;
            private int index;
            private HunterPose current;
            private float weight;

            public PoseLayer(string name)
            {
                this.name = name;
                stateIds = System.Array.ConvertAll(Poses, pose => Animator.StringToHash(name + "." + pose));
            }

            public void Initialize(Animator target)
            {
                index = target.GetLayerIndex(name);
                current = HunterPose.None;
                weight = 0;
                if (index >= 0) target.SetLayerWeight(index, 0);
            }

            public void Apply(Animator target, HunterPose pose, float progress, float blend, float fade)
            {
                if (index < 0) return;
                if (pose != HunterPose.None)
                {
                    target.SetFloat(TimeIds[(int)pose], Mathf.Clamp01(progress));
                    if (pose != current)
                    {
                        if (weight <= .001f) target.Play(stateIds[(int)pose], index, 0);
                        else target.CrossFadeInFixedTime(stateIds[(int)pose], blend, index, 0);
                        current = pose;
                    }
                }
                weight = Mathf.MoveTowards(weight, pose == HunterPose.None ? 0 : 1, Time.deltaTime / Mathf.Max(.001f, fade));
                target.SetLayerWeight(index, weight);
                if (weight <= 0) current = HunterPose.None;
            }
        }
    }
}
