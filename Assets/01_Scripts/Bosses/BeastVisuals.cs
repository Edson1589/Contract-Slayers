using UnityEngine;

namespace ContractSlayers
{
    [DefaultExecutionOrder(-30)]
    public sealed class BeastVisuals : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private LineRenderer warning;
        [SerializeField] private LineRenderer direction;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip chargeCue;
        [SerializeField] private AudioClip biteCue;
        [SerializeField] private AudioClip tailCue;
        [SerializeField] private AudioClip impactCue;
        [SerializeField] private AudioClip breakCue;
        [SerializeField] private Animator animator;
        [SerializeField] private HeathFangEffects effects;
        private MaterialPropertyBlock properties;
        private bool hadObject;
        private BossState lastState;
        private int lastTick = -1;
        private int lastAttempt;
        private float previousHealth;
        private float hitTime = -10;
        private int animationState;
        private int animationTick;
        private int blendFrom;
        private float animationTime;
        private float blendFromTime;
        private float blendStarted;
        private Vector3 lastPosition;
        private float gaitDistance;
        private bool sampledPosition;
        private bool stalkLeft;

        internal HeathFangEffects Effects => effects;

        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid)
            {
                if (hadObject)
                {
                    effects?.Stop();
                    warning.enabled = direction.enabled = false;
                    hadObject = false;
                    sampledPosition = false;
                }
                return;
            }
            hadObject = true;
            effects?.Bind(animator);
            var state = boss.VisualState;
            if (animator != null) Animate(state);
            if (effects != null && effects.HasGroundTelegraphs)
                warning.enabled = direction.enabled = false;
            else
                DrawWarning(state, boss.Pattern, boss.MotionOrigin, boss.MotionDestination, boss.MotionRotation, boss.Step);
            effects?.Draw(boss, state);
            if (lastAttempt != boss.Attempt) { lastAttempt = boss.Attempt; lastTick = -1; audioSource.Stop(); }
            if (lastState != state || lastTick != boss.StartedTick)
            {
                var action = boss.ActionPattern;
                bool legacyAttack = action is BossPattern.Charge or BossPattern.Leap or BossPattern.Tail or BossPattern.Bite;
                var sound = state == BossState.Preparation && legacyAttack ? (action == BossPattern.Charge || action == BossPattern.Leap ? chargeCue :
                    action == BossPattern.Tail ? tailCue : biteCue) : state == BossState.Attacking && legacyAttack ? impactCue :
                    state == BossState.PhaseTransition || state == BossState.Staggered || state == BossState.Dead ? breakCue : null;
                if (sound != null) audioSource.PlayOneShot(sound);
                lastState = state; lastTick = boss.StartedTick;
            }
        }

        // These authored clip sections are retimed to the actual tick windows, including linked recoveries.
        public static float AttackAnimationTime(ActionTiming timing, float recovery, int ticks, float delta)
        {
            int windup = CombatRules.Ticks(timing.Windup, delta), active = CombatRules.Ticks(timing.Active, delta);
            if (ticks < windup) return .4f * Mathf.Clamp01((float)ticks / windup);
            if (ticks < windup + active) return .4f + .2f * (ticks - windup) / active;
            return .6f + .4f * Mathf.Clamp01((float)(ticks - windup - active) / Mathf.Max(1, CombatRules.Ticks(recovery, delta)));
        }

        public static string AnimationName(BossState state, BossPattern pattern, int step)
        {
            if (state == BossState.Dead) return "Death";
            if (state == BossState.Staggered) return "Stagger";
            if (state == BossState.BeastExhausted) return "Exhausted";
            if (state == BossState.PhaseTransition) return "Phase";
            if (state == BossState.Approach) return "Walk";
            if (state == BossState.Preparation || state == BossState.Attacking || state == BossState.Recovery)
                return pattern switch
                {
                    BossPattern.Bite => "Bite" + (step + 1),
                    BossPattern.SavageRend => "Rend" + (step + 1),
                    BossPattern.PredatorStalk => step == 0 ? "Stalk" : "Leap",
                    _ => pattern.ToString()
                };
            return "Idle";
        }

        public static float LeapAnimationTime(ActionTiming timing, float recovery, int ticks, float delta, float flightSeconds)
        {
            int launch = CombatRules.Ticks(Mathf.Max(0, timing.Windup - flightSeconds), delta);
            int landing = CombatRules.Ticks(timing.Windup, delta);
            if (ticks >= landing) return AttackAnimationTime(timing, recovery, ticks, delta);
            if (ticks < launch) return .16f * Mathf.Clamp01((float)ticks / launch);
            return Mathf.Lerp(.16f, .4f, BeastRules.MotionProgress(BossPattern.Leap, timing, ticks, delta, flightSeconds));
        }

        private void Animate(BossState state)
        {
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            bool reset = lastAttempt != boss.Attempt;
            Vector3 movement = Vector3.ProjectOnPlane(transform.position - lastPosition, Vector3.up);
            lastPosition = transform.position;
            if (reset || !sampledPosition || movement.sqrMagnitude > 9)
            {
                previousHealth = boss.Health;
                hitTime = -10;
                animationState = 0;
                gaitDistance = 0;
                sampledPosition = true;
                movement = Vector3.zero;
            }
            if (boss.Health < previousHealth) hitTime = clock;
            previousHealth = boss.Health;
            string name = AnimationName(state, boss.Pattern, boss.Step);
            float delta = boss.Runner.DeltaTime;
            int ticks = boss.VisualElapsedTicks;
            float elapsed = ticks * delta;
            bool circling = name == "Stalk" && state == BossState.Preparation;
            float time;
            if (state == BossState.Approach || circling)
            {
                // Stride lengths match the planted-paw travel authored in Blender.
                float side = Vector3.Dot(movement, transform.right);
                if (circling && Mathf.Abs(side) > .002f) stalkLeft = side < 0;
                if (circling) name = stalkLeft ? "StalkLeft" : "StalkRight";
                gaitDistance += circling ? Mathf.Abs(side) / 1.12f : movement.magnitude / 1.90f;
                gaitDistance = time = Mathf.Repeat(gaitDistance, 1);
            }
            else if (boss.InSequence)
            {
                time = boss.ActionPattern == BossPattern.Leap ?
                    LeapAnimationTime(boss.Attack.Timing, boss.RecoverySeconds, ticks, delta, boss.Definition.LeapFlightSeconds) :
                    AttackAnimationTime(boss.Attack.Timing, boss.RecoverySeconds, ticks, delta);
            }
            else
            {
                if (state == BossState.Staggered && boss.BeastCollisionStunned) name = "Crash";
                if (state == BossState.Idle && boss.Phase == 2) name = "FuryIdle";
                time = name switch
                {
                    "Death" => Mathf.Clamp01(elapsed / 3),
                    "Crash" => Mathf.Clamp01(elapsed / boss.Definition.Heath.CollisionStun),
                    "Stagger" => Mathf.Clamp01(elapsed / boss.Definition.PostureBreakDuration),
                    "Phase" => Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration),
                    "Exhausted" => Mathf.Repeat(elapsed / 1.5f, 1),
                    "FuryIdle" => Mathf.Repeat(clock / 2.2f, 1),
                    _ => Mathf.Repeat(clock / 3, 1)
                };
            }
            // A flinch may not hide a committed attack's warning or active pose.
            if ((state == BossState.Idle || state == BossState.Approach || state == BossState.Recovery) && clock - hitTime < .6f)
            { name = "Hit"; time = Mathf.Clamp01((clock - hitTime) / .6f); }
            int hash = Animator.StringToHash("Base Layer." + name);
            int tick = boss.InSequence ? boss.StartedTick : 0;
            if (hash != animationState || tick != animationTick)
            {
                blendFrom = animationState; blendFromTime = animationTime; blendStarted = clock;
                animationState = hash; animationTick = tick;
            }
            animator.speed = 0;
            animator.applyRootMotion = false;
            float blend = Mathf.Clamp01((clock - blendStarted) / .08f);
            // Explicit render-time sampling keeps peers aligned and survives late observation or skipped frames.
            if (blendFrom != 0 && blend < 1)
            {
                animator.Play(blendFrom, 0, blendFromTime);
                animator.Update(0);
                animator.CrossFade(animationState, .08f, 0, time, blend);
            }
            else animator.Play(animationState, 0, time);
            animator.Update(0);
            animationTime = time;
        }

        public void DrawWarning(BossState state, BossPattern pattern, Vector3 origin, Vector3 destination, Quaternion rotation, int step = 0)
        {
            bool visible = state == BossState.Preparation || state == BossState.Attacking;
            pattern = boss.Definition.ActionPattern(pattern, step);
            visible &= pattern is BossPattern.Charge or BossPattern.Leap or BossPattern.Bite or BossPattern.Tail or BossPattern.SavageRend;
            warning.enabled = visible; direction.enabled = visible && pattern == BossPattern.Charge;
            if (!visible) return;
            float windup = boss.Runner != null ?
                Mathf.Clamp01(boss.VisualElapsedTicks * boss.Runner.DeltaTime / Mathf.Max(.01f, boss.Attack.Timing.Windup)) : 0;
            Color color = state == BossState.Attacking ? new Color(1, .25f, .08f) :
                Color.Lerp(new Color(1, .73f, .17f), new Color(1, .93f, .54f), windup);
            warning.startColor = warning.endColor = direction.startColor = direction.endColor = color;
            properties ??= new MaterialPropertyBlock(); properties.SetColor("_BaseColor", color);
            warning.SetPropertyBlock(properties); direction.SetPropertyBlock(properties);
            if (pattern == BossPattern.Charge)
            {
                Vector3 fwd = rotation * Vector3.forward, right = rotation * Vector3.right * boss.Definition.ChargeWidth * .5f;
                Vector3 start = origin - fwd * .75f + Vector3.up * .08f, end = destination + fwd * 2.25f + Vector3.up * .08f;
                warning.positionCount = 5;
                warning.SetPosition(0, start - right);
                warning.SetPosition(1, start + right);
                warning.SetPosition(2, end + right);
                warning.SetPosition(3, end - right);
                warning.SetPosition(4, start - right);
                direction.positionCount = 5;
                direction.SetPosition(0, start);
                direction.SetPosition(1, end);
                direction.SetPosition(2, end - fwd * 1.2f - right * .6f);
                direction.SetPosition(3, end);
                direction.SetPosition(4, end - fwd * 1.2f + right * .6f);
            }
            else
            {
                bool leap = pattern == BossPattern.Leap;
                var attack = boss.Definition.Attack(pattern, step);
                float arc = leap ? 360 : attack.Arc;
                Vector3 center = leap ? destination : transform.position;
                Quaternion facing = pattern == BossPattern.Tail ? rotation * Quaternion.Euler(0, 180, 0) : rotation;
                warning.positionCount = leap ? 33 : 35;
                if (!leap) warning.SetPosition(0, center + Vector3.up * .08f);
                for (int i = 0; i <= 32; i++) warning.SetPosition(i + (leap ? 0 : 1), center + facing * Quaternion.Euler(0, -arc * .5f + arc * i / 32, 0) *
                    Vector3.forward * attack.Range + Vector3.up * .08f);
                if (!leap) warning.SetPosition(34, center + Vector3.up * .08f);
            }
        }
    }
}
