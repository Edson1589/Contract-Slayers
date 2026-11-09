using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public sealed class BeastVisuals : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Transform body;
        [SerializeField] private Transform jaw;
        [SerializeField] private Transform tail;
        [SerializeField] private Transform[] legs;
        [SerializeField] private Renderer eyes;
        [SerializeField] private LineRenderer warning;
        [SerializeField] private LineRenderer direction;
        [SerializeField] private TMP_Text cue;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip chargeCue;
        [SerializeField] private AudioClip biteCue;
        [SerializeField] private AudioClip tailCue;
        [SerializeField] private AudioClip impactCue;
        [SerializeField] private AudioClip breakCue;
        [SerializeField] private Animator animator;
        private MaterialPropertyBlock properties;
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

        public static string Cue(BossState state, BossPattern pattern, int step, int strikes)
        {
            if (state == BossState.PhaseTransition) return "FASE II · DOBLE EMBESTIDA Y SALTO";
            if (state == BossState.Staggered) return "POSTURA ROTA · ¡CASTIGA!";
            if (state == BossState.Dead) return "COLMILLO DERROTADO";
            if (state == BossState.Recovery) return pattern == BossPattern.Charge && step + 1 < strikes ?
                "PAUSA · ¡OTRA EMBESTIDA!" : "RECUPERACIÓN · CONTRAATACA";
            if (state == BossState.Attacking) return pattern == BossPattern.Leap ? "¡ATERRIZAJE!" : "¡IMPACTO!";
            if (state != BossState.Preparation) return "";
            return pattern switch
            {
                BossPattern.Charge => $"[CARGA] EMBESTIDA {step + 1}/{strikes} · SAL DEL CORREDOR",
                BossPattern.Bite => $"[V] MORDISCO {step + 1}/{strikes} · ESQUIVA / BLOQUEA",
                BossPattern.Tail => "[COLA] BARRIDO · ¡SAL DE DETRÁS!",
                BossPattern.Leap => "[O] SALTO · ABANDONA EL CÍRCULO",
                _ => ""
            };
        }
        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid) return;
            var state = boss.VisualState;
            float elapsed = boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            float windup = Mathf.Clamp01(elapsed / boss.Attack.Timing.Windup);
            float impact = Mathf.Clamp01((elapsed - boss.Attack.Timing.Windup) / boss.Attack.Timing.Active);
            if (animator != null) Animate(state);
            else ApplyPose(state, boss.Pattern, windup, impact, elapsed);
            cue.text = boss.Cue;
            if (Camera.main != null) cue.transform.rotation = Camera.main.transform.rotation;
            DrawWarning(state, boss.Pattern, boss.MotionOrigin, boss.MotionDestination, boss.MotionRotation, boss.Step);
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", boss.Phase == 2 ? new Color(1, 0.28f, 0.1f) : new Color(1, 0.8f, 0.25f));
            eyes.SetPropertyBlock(properties);
            if (lastAttempt != boss.Attempt) { lastAttempt = boss.Attempt; lastTick = -1; audioSource.Stop(); }
            if (lastState != state || lastTick != boss.StartedTick)
            {
                var sound = state == BossState.Preparation ? (boss.Pattern == BossPattern.Charge || boss.Pattern == BossPattern.Leap ? chargeCue :
                    boss.Pattern == BossPattern.Tail ? tailCue : biteCue) : state == BossState.Attacking ? impactCue :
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
            if (state == BossState.PhaseTransition) return "Phase";
            if (state == BossState.Approach) return "Walk";
            if (state == BossState.Preparation || state == BossState.Attacking || state == BossState.Recovery)
                return pattern == BossPattern.Bite ? "Bite" + (step + 1) : pattern.ToString();
            return "Idle";
        }

        private void Animate(BossState state)
        {
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            bool reset = lastAttempt != boss.Attempt;
            if (reset) { previousHealth = boss.Health; hitTime = -10; animationState = 0; }
            if (boss.Health < previousHealth) hitTime = clock;
            previousHealth = boss.Health;
            string name = AnimationName(state, boss.Pattern, boss.Step);
            float elapsed = boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            float time = boss.InSequence ? AttackAnimationTime(boss.Attack.Timing, boss.RecoverySeconds,
                boss.VisualElapsedTicks, boss.Runner.DeltaTime) : state == BossState.Dead ? Mathf.Clamp01(elapsed / 3) :
                state == BossState.Staggered ? Mathf.Clamp01(elapsed / boss.Definition.PostureBreakDuration) :
                state == BossState.PhaseTransition ? Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration) :
                Mathf.Repeat(clock * (state == BossState.Approach ? boss.Definition.MoveSpeed / 1.7f : 1 / 3f), 1);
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

        // Cosmetic poses and preview methods never move the authoritative root or confirm damage.
        public void ApplyPose(BossState state, BossPattern pattern, float windup, float impact, float elapsed)
        {
            body.localPosition = new Vector3(0, state == BossState.Dead ? -0.4f : 0, 0);
            body.localRotation = state == BossState.Dead ? Quaternion.Euler(0, 0, 80) : state == BossState.Staggered ? Quaternion.Euler(15, 0, 0) :
                state == BossState.Preparation && pattern == BossPattern.Charge ? Quaternion.Euler(8 * windup, 0, 0) : Quaternion.identity;
            jaw.localRotation = Quaternion.Euler(pattern == BossPattern.Bite && state == BossState.Preparation ? 35 * windup :
                pattern == BossPattern.Bite && state == BossState.Attacking ? Mathf.Lerp(35, -5, impact) : 0, 0, 0);
            tail.localRotation = pattern == BossPattern.Tail && state == BossState.Preparation ? Quaternion.Euler(45 * windup, -65 * windup, 0) :
                pattern == BossPattern.Tail && state == BossState.Attacking ? Quaternion.Euler(20, Mathf.Lerp(-65, 100, impact), 0) : Quaternion.Euler(-10, 0, 0);
            for (int i = 0; i < legs.Length; i++)
                legs[i].localRotation = Quaternion.Euler(state == BossState.Attacking && pattern == BossPattern.Charge ?
                    Mathf.Sin(elapsed * 28 + i * Mathf.PI) * 32 : state == BossState.Approach ? Mathf.Sin(elapsed * 12 + i * Mathf.PI) * 20 :
                    state == BossState.Preparation && pattern == BossPattern.Leap ? -20 * windup : 0, 0, 0);
        }

        public void DrawWarning(BossState state, BossPattern pattern, Vector3 origin, Vector3 destination, Quaternion rotation, int step = 0)
        {
            bool visible = state == BossState.Preparation || state == BossState.Attacking;
            warning.enabled = visible; direction.enabled = visible && pattern == BossPattern.Charge;
            if (!visible) return;
            Color color = state == BossState.Attacking ? new Color(1, .25f, .08f) : new Color(1, .83f, .22f);
            warning.startColor = warning.endColor = direction.startColor = direction.endColor = color;
            properties ??= new MaterialPropertyBlock(); properties.SetColor("_BaseColor", color);
            warning.SetPropertyBlock(properties); direction.SetPropertyBlock(properties);
            if (pattern == BossPattern.Charge)
            {
                Vector3 fwd = rotation * Vector3.forward, right = rotation * Vector3.right * boss.Definition.ChargeWidth * .5f;
                Vector3 start = origin - fwd * .75f + Vector3.up * .08f, end = destination + fwd * 2.25f + Vector3.up * .08f;
                warning.positionCount = 5; warning.SetPositions(new[] { start - right, start + right, end + right, end - right, start - right });
                direction.positionCount = 5; direction.SetPositions(new[] { start, end, end - fwd * 1.2f - right * .6f, end, end - fwd * 1.2f + right * .6f });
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
