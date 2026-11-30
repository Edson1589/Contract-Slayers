using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    [DefaultExecutionOrder(-30)]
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

        internal HeathFangEffects Effects => effects;

        public static string Cue(BossState state, BossPattern pattern, int step, int strikes, bool collision = false)
        {
            if (state == BossState.PhaseTransition) return "FASE II · FURIA DEL BREZAL";
            if (state == BossState.Staggered) return collision ? "CHOQUE · ¡APROVECHA EL ATURDIMIENTO!" : "POSTURA ROTA · ¡CASTIGA!";
            if (state == BossState.BeastExhausted) return "AGOTADO · CONTRAATACA";
            if (state == BossState.Dead) return "COLMILLO DERROTADO";
            if (state == BossState.Recovery) return step + 1 >= strikes ? "RECUPERACIÓN · CONTRAATACA" : pattern switch
            {
                BossPattern.Charge => "¡OTRA EMBESTIDA!",
                BossPattern.Leap or BossPattern.PredatorStalk => "¡PREPÁRATE PARA EL SALTO!",
                BossPattern.SavageRend => step == 1 ? "¡GOLPE DE AMBAS PATAS!" : "¡OTRO ZARPAZO!",
                BossPattern.Bite => step == 1 ? "¡ZARPAZO!" : "¡SEGUNDO MORDISCO!",
                _ => ""
            };
            if (state == BossState.Attacking) return pattern switch
            {
                BossPattern.Leap => "¡ATERRIZAJE!",
                BossPattern.PackCall => "¡LA MANADA HA LLEGADO!",
                BossPattern.PredatorStalk => step == 0 ? "ACECHO DEPREDADOR" : "¡ATERRIZAJE!",
                BossPattern.Thorns or BossPattern.TrappingRoots or BossPattern.QuillRain => "¡SAL DE LAS ZONAS MARCADAS!",
                _ => "¡IMPACTO!"
            };
            if (state != BossState.Preparation) return "";
            return pattern switch
            {
                BossPattern.Charge => $"[CARGA] EMBESTIDA {step + 1}/{strikes} · SAL DEL CORREDOR",
                BossPattern.Bite => step == 2 ? "ZARPAZO · PARRY / BLOQUEA / ESQUIVA" : $"MORDISCO {step + 1}/{strikes} · BLOQUEA / ESQUIVA",
                BossPattern.Tail => "[COLA] BARRIDO · ¡SAL DE DETRÁS!",
                BossPattern.Leap => $"SALTO {step + 1}/{strikes} · SAL DEL CÍRCULO",
                BossPattern.Thorns => "ESPINAS DEL BREZAL · MUÉVETE DE LADO",
                BossPattern.PackCall => "LLAMADO DE LA MANADA",
                BossPattern.QuillRain => "LLUVIA DE PÚAS · SAL DE LOS CÍRCULOS",
                BossPattern.TrappingRoots => "RAÍCES ATRAPANTES · SAL DE LOS CÍRCULOS",
                BossPattern.PredatorStalk => step == 0 ? "ACECHO DEPREDADOR" : "SALTO DE ACECHO · SAL DEL CÍRCULO",
                BossPattern.SavageRend => step == 2 ? "DESGARRO SALVAJE · ¡ESQUIVA!" : $"DESGARRO {step + 1}/3 · PARRY / BLOQUEA / ESQUIVA",
                _ => ""
            };
        }
        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid)
            {
                if (hadObject)
                {
                    effects?.Stop();
                    warning.enabled = direction.enabled = false;
                    hadObject = false;
                }
                return;
            }
            hadObject = true;
            effects?.Bind(animator, tail);
            var state = boss.VisualState;
            float elapsed = boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            float windup = Mathf.Clamp01(elapsed / boss.Attack.Timing.Windup);
            float impact = Mathf.Clamp01((elapsed - boss.Attack.Timing.Windup) / boss.Attack.Timing.Active);
            if (animator != null) Animate(state);
            else ApplyPose(state, boss.Pattern, windup, impact, elapsed);
            cue.text = boss.Cue;
            if (Camera.main != null) cue.transform.rotation = Camera.main.transform.rotation;
            if (effects != null && effects.HasGroundTelegraphs)
                warning.enabled = direction.enabled = false;
            else
                DrawWarning(state, boss.Pattern, boss.MotionOrigin, boss.MotionDestination, boss.MotionRotation, boss.Step);
            effects?.Draw(boss, state);
            if (animator == null)
            {
                properties ??= new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", boss.Phase == 2 ? new Color(.64f, 1, .15f) : new Color(1, .8f, .25f));
                eyes.SetPropertyBlock(properties);
            }
            if (lastAttempt != boss.Attempt) { lastAttempt = boss.Attempt; lastTick = -1; audioSource.Stop(); }
            if (lastState != state || lastTick != boss.StartedTick)
            {
                bool legacyAttack = boss.Pattern is BossPattern.Charge or BossPattern.Leap or BossPattern.Tail or BossPattern.Bite;
                var sound = state == BossState.Preparation && legacyAttack ? (boss.Pattern == BossPattern.Charge || boss.Pattern == BossPattern.Leap ? chargeCue :
                    boss.Pattern == BossPattern.Tail ? tailCue : biteCue) : state == BossState.Attacking && legacyAttack ? impactCue :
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
            if (state == BossState.BeastExhausted) return "Idle";
            if (state == BossState.PhaseTransition) return "Phase";
            if (state == BossState.Approach) return "Walk";
            if (state == BossState.Preparation || state == BossState.Attacking || state == BossState.Recovery)
                return pattern switch
                {
                    BossPattern.Bite or BossPattern.SavageRend => "Bite" + (step + 1),
                    BossPattern.PredatorStalk => step == 0 ? "Walk" : "Leap",
                    BossPattern.Thorns or BossPattern.QuillRain or BossPattern.TrappingRoots or BossPattern.PackCall => "Idle",
                    _ => pattern.ToString()
                };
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
            bool locomotion = boss.InSequence && boss.ActionPattern == BossPattern.PredatorStalk;
            float time = locomotion ? Mathf.Repeat(elapsed * 2, 1) : boss.InSequence ? AttackAnimationTime(boss.Attack.Timing, boss.RecoverySeconds,
                boss.VisualElapsedTicks, boss.Runner.DeltaTime) : state == BossState.Dead ? Mathf.Clamp01(elapsed / 3) :
                state == BossState.Staggered ? Mathf.Clamp01(elapsed / (boss.BeastCollisionStunned ? boss.Definition.Heath.CollisionStun : boss.Definition.PostureBreakDuration)) :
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
