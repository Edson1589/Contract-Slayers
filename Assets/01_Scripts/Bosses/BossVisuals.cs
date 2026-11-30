using UnityEngine;
using TMPro;

namespace ContractSlayers
{
    public sealed class BossVisuals : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Transform body;
        [SerializeField] private Transform weaponPivot;
        [SerializeField] private Renderer crest;
        [SerializeField] private LineRenderer attackLine;
        [SerializeField] private LineRenderer ashLine;
        [SerializeField] private Transform ashSurface;
        [SerializeField] private LineRenderer secondAshLine;
        [SerializeField] private Transform secondAshSurface;
        [SerializeField] private TMP_Text cue;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip normalCue;
        [SerializeField] private AudioClip thrustCue;
        [SerializeField] private AudioClip heavyCue;
        [SerializeField] private AudioClip impactCue;
        [SerializeField] private AudioClip breakCue;
        [SerializeField] private Animator animator;
        [SerializeField] private Renderer weaponFlash;
        private MaterialPropertyBlock properties;
        private int lastCueStage;
        private int lastTick = -1;
        private int lastAttempt;
        private float previousHealth;
        private float hitTime = -10;
        private float victoryTime = -10;
        private float readyTime;
        private int animationState;
        private int animationTick;
        private int blendFrom;
        private float animationTime;
        private float blendFromTime;
        private float blendStarted;
        private Quaternion previousFacing;
        private AshGuardianEffects ashEffects;
        private float hitStopUntil;

        private void Awake()
        {
            if (boss.IsAshGuardian) TryGetComponent(out ashEffects);
        }

        public static string Cue(BossState state, BossPattern pattern, int step, int phase, int strikeCount = 0)
        {
            if (state == BossState.Staggered) return "POSTURA ROTA · ¡CASTIGA!";
            if (state == BossState.PhaseTransition) return "FASE II · DESPERTAR DE LAS LLAMAS";
            if (state == BossState.Overloaded) return "SOBRECARGA DE CENIZA · CASTIGA LA POSTURA";
            if (state == BossState.Dead) return "GUARDIÁN DERROTADO";
            if (state == BossState.Recovery) return pattern == BossPattern.BurningRush && step + 1 < strikeCount ?
                "SIGUE EL DESCENDENTE · BUSCA UN FLANCO" : step + 1 < strikeCount ?
                "NO TERMINÓ · ESPERA EL SIGUIENTE TAJO" : "RECUPERACIÓN · CONTRAATACA";
            if (state == BossState.Attacking) return pattern is BossPattern.AshCut or BossPattern.AshEruption or BossPattern.BurningTrail ?
                "FUEGO ACTIVO · SAL DE LA ZONA" : "¡IMPACTO!";
            if (state != BossState.Preparation) return "";
            return pattern switch
            {
                BossPattern.Thrust => "[P] ESTOCADA · PARRY / PASO LATERAL",
                BossPattern.ChargedThrust => "[P] ESTOCADA CARGADA · ESPERA EL IMPACTO",
                BossPattern.Overhead => "[X] DESCENDENTE · IMBLOQUEABLE · ESQUIVA AL FLANCO",
                BossPattern.AshCut => "CORTE DE CENIZA · SAL DE LA TRAYECTORIA",
                BossPattern.AshEruption => "ERUPCIÓN DE CENIZA · SAL DE LOS CÍRCULOS",
                BossPattern.BurningRush => "[P] EMBESTIDA ARDIENTE · PARRY / PASO LATERAL",
                BossPattern.AshBlast => "[X] EXPLOSIÓN DE CENIZA · ALÉJATE",
                BossPattern.BurningTrail => "SENDERO ARDIENTE · CRUZA ANTES DE QUE ARDA",
                _ when step == 2 => "[!] CODO ALTO · REMATE TARDÍO · ESPERA...",
                _ => $"TAJOS {step + 1}/{(strikeCount > 0 ? strikeCount : phase == 1 ? 2 : 3)} · BLOQUEA / ESQUIVA"
            };
        }

        public static string ExecutionerCue(BossState state, BossPattern pattern, int step, int count)
        {
            if (state == BossState.PhaseTransition) return "FASE II · DESCENDENTE, BARRIDO Y FRANJAS";
            if (state == BossState.Dead) return "VERDUGO DERROTADO";
            if (state == BossState.Staggered) return "POSTURA ROTA · ¡CASTIGA!";
            if (state == BossState.Recovery) return step + 1 < count ? "NO TERMINÓ · PREPARA EL SIGUIENTE GOLPE" : "COMBO TERMINADO · CONTRAATACA";
            if (state == BossState.Attacking) return "¡IMPACTO!";
            if (state != BossState.Preparation) return "";
            return pattern == BossPattern.Execution ? (step == 0 ? "[X] DESCENDENTE DEMORADO · ESPERA..." : "[—] BARRIDO TRAS DESCENDENTE · REPOSICIÓNATE") :
                pattern == BossPattern.Thrust ? "[P] ESTOCADA · PARRY / PASO LATERAL" : $"TAJO {step + 1}/{count} · ESQUIVA / BLOQUEA";
        }

        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid)
            {
                ashEffects?.Suspend();
                return;
            }
            var state = boss.VisualState;
            float elapsed = boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            var timing = boss.Attack.Timing;
            float preparation = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, timing.Windup));
            // Reach the raised pose early, then hold it until the delayed impact.
            if (boss.IsExecutioner && boss.ActionPattern == BossPattern.Overhead) preparation = Mathf.Clamp01(elapsed / .55f);
            float impact = Mathf.Clamp01((elapsed - timing.Windup) / Mathf.Max(0.01f, timing.Active));
            if (animator != null) Animate(state);
            else ApplyPose(state, boss.ActionPattern, boss.Step, preparation, impact, boss.Difficulty == 2 ? boss.StrikeCount : 0);
            cue.text = boss.Cue;
            if (Camera.main != null) cue.transform.rotation = Camera.main.transform.rotation;
            Color color = state == BossState.Staggered ? Color.white : state == BossState.Recovery ? new Color(0.45f, 0.9f, 0.5f) :
                boss.Attack.Parryable ? Color.cyan : boss.Attack.Unblockable ? new Color(1, 0.3f, 0.1f) : new Color(1, 0.8f, 0.3f);
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", boss.Phase == 2 ? new Color(1, 0.3f, 0.08f) : new Color(0.9f, 0.65f, 0.2f));
            crest.SetPropertyBlock(properties);
            if (weaponFlash != null)
            {
                properties.SetColor("_BaseColor", state == BossState.Preparation && boss.Attack.Parryable ?
                    Color.Lerp(Color.white, Color.cyan, Mathf.PingPong(elapsed * 8, 1)) : Color.white);
                weaponFlash.SetPropertyBlock(properties);
            }
            bool ashTelegraph = ashEffects != null && ashEffects.isActiveAndEnabled && ashEffects.IsConfigured && weaponFlash != null;
            attackLine.enabled = !ashTelegraph && boss.InSequence && state != BossState.Recovery && (!boss.IsAshGuardian ||
                boss.ActionPattern is BossPattern.Combo or BossPattern.Thrust or BossPattern.ChargedThrust or BossPattern.Overhead);
            if (attackLine.enabled) DrawAttack(boss.Attack, boss.ActionPattern, color);
            DrawAsh(boss.AshPresent, boss.AshVisuallyActive, boss.AshCenter, boss.AshRotation);
            if (lastAttempt != boss.Attempt) { audioSource.Stop(); lastTick = -1; lastCueStage = 0; lastAttempt = boss.Attempt; }
            if (AcceptCue(state, boss.StartedTick, ref lastTick, ref lastCueStage))
            {
                AudioClip sound = state == BossState.Preparation ? (boss.Attack.Parryable ? thrustCue :
                    boss.ActionPattern == BossPattern.Overhead ? heavyCue : normalCue) : state == BossState.Attacking ? impactCue :
                    state == BossState.Staggered || state == BossState.PhaseTransition || state == BossState.Dead ? breakCue : null;
                if (sound != null) audioSource.PlayOneShot(sound);
            }
            if (ashTelegraph) ashEffects.Draw(boss, state, weaponFlash, audioSource);
        }

        public static bool AcceptCue(BossState state, int tick, ref int lastTick, ref int lastStage)
        {
            int stage = state == BossState.Preparation ? 1 : state == BossState.Attacking ? 2 :
                state == BossState.Staggered || state == BossState.PhaseTransition || state == BossState.Dead ? 3 : 0;
            if (stage == 0 || tick < lastTick || tick == lastTick && stage <= lastStage) return false;
            lastTick = tick; lastStage = stage;
            return true;
        }

        public static string AnimationName(BossState state, BossPattern pattern, int step, bool legendaryTriple)
        {
            if (state == BossState.Dead) return "Death";
            if (state is BossState.Staggered or BossState.Overloaded) return "Stagger";
            if (state == BossState.PhaseTransition) return "Phase";
            if (state == BossState.Approach) return "Walk";
            if (state == BossState.Preparation || state == BossState.Attacking || state == BossState.Recovery)
                return pattern switch
                {
                    BossPattern.Combo => legendaryTriple && step == 0 ? "TripleOpener" : "Slash" + (step + 1),
                    BossPattern.ChargedThrust or BossPattern.BurningRush => "Thrust",
                    BossPattern.AshCut => "Slash2",
                    BossPattern.AshEruption or BossPattern.AshBlast or BossPattern.BurningTrail => "Overhead",
                    _ => pattern.ToString()
                };
            return "Idle";
        }

        public static float AshPoseTime(BossPattern action, float time)
        {
            bool drag = action == BossPattern.BurningTrail;
            if (!drag && action is not (BossPattern.Overhead or BossPattern.AshEruption or BossPattern.AshBlast)) return time;
            // Sample the existing low-blade poses at contact and hold them through the drag.
            float contact = drag ? .69f : .64f;
            float lift = drag ? .69f : .74f;
            if (time <= .4f) return Mathf.Lerp(0, contact, time / .4f);
            if (time <= .6f) return Mathf.Lerp(contact, lift, (time - .4f) / .2f);
            return Mathf.Lerp(lift, 1, (time - .6f) / .4f);
        }

        private void Animate(BossState state)
        {
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            bool reset = lastAttempt != boss.Attempt || animationState == 0;
            if (reset)
            {
                previousHealth = boss.Health; hitTime = victoryTime = -10;
                animationState = blendFrom = 0; previousFacing = transform.rotation; readyTime = clock;
            }
            if (boss.Health < previousHealth)
            {
                hitTime = clock;
                if (boss.IsAshGuardian && !UiFeedback.ReducedMotion &&
                    (state is BossState.Staggered or BossState.Overloaded || state == BossState.Recovery && boss.InFinalRecovery))
                    hitStopUntil = Time.unscaledTime + .047f;
            }
            previousHealth = boss.Health;
            string name = AnimationName(state, boss.ActionPattern, boss.Step, boss.Difficulty == 2 && boss.StrikeCount == 3);
            if (boss.IsExecutioner && boss.ActionPattern == BossPattern.Sweep && boss.InSequence) name = "Slash2";
            if (boss.IsAshGuardian && state == BossState.Approach && boss.AshStrafeDirection != 0)
                name = boss.AshStrafeDirection < 0 ? "CombatLeft" : "CombatRight";
            float elapsed = boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            float time = boss.InSequence ? BeastVisuals.AttackAnimationTime(boss.Attack.Timing, boss.RecoverySeconds,
                boss.VisualElapsedTicks, boss.Runner.DeltaTime) : state == BossState.Dead ? Mathf.Clamp01(elapsed / 4) :
                state == BossState.Staggered ? Mathf.Clamp01(elapsed / boss.Definition.PostureBreakDuration) :
                state == BossState.Overloaded ? Mathf.Min(.78f, elapsed / boss.Definition.Ash.OverloadDuration * 1.4f) :
                state == BossState.PhaseTransition ? Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration) :
                Mathf.Repeat(clock * (state == BossState.Approach ? boss.Definition.MoveSpeed / 1.2f : 1 / 3f), 1);
            if (boss.IsAshGuardian && boss.InSequence) time = AshPoseTime(boss.ActionPattern, time);
            if (boss.IsAshGuardian && boss.Pattern == BossPattern.Combo && boss.Step == 2 && state == BossState.Preparation)
                time = .4f * Mathf.Clamp01(elapsed / .15f);
            if (boss.IsAshGuardian && boss.ActionPattern == BossPattern.ChargedThrust && state == BossState.Preparation)
                time = .38f * Mathf.Clamp01(elapsed / .48f);
            if (boss.IsExecutioner && boss.ActionPattern == BossPattern.Overhead && state == BossState.Preparation)
                time = .4f * Mathf.Clamp01(elapsed / .55f);
            float turn = Mathf.DeltaAngle(previousFacing.eulerAngles.y, transform.eulerAngles.y);
            previousFacing = transform.rotation;
            // Only free states can flinch or celebrate; never hide a committed strike or its warning.
            if (state == BossState.Idle || state == BossState.Approach)
            {
                if (boss.Result == AttemptPhase.Defeat)
                {
                    if (victoryTime < 0) victoryTime = clock;
                    name = "Victory"; time = Mathf.Clamp01((clock - victoryTime) / 3);
                }
                else if (!boss.EncounterEnabled) { name = "Ready"; time = Mathf.Clamp01((clock - readyTime) / 2); }
                else if (boss.IsExhausted) { name = "Stagger"; time = Mathf.Clamp01(elapsed / boss.Definition.FuryExhaustion); }
                else if (clock - hitTime < .6f) { name = "Hit"; time = Mathf.Clamp01((clock - hitTime) / .6f); }
                else if (boss.IsFurious && state == BossState.Idle) { name = "Fury"; time = Mathf.Repeat(clock / 3, 1); }
                else if (state == BossState.Idle && Mathf.Abs(turn) > .05f)
                { name = turn > 0 ? "TurnRight" : "TurnLeft"; time = Mathf.Repeat(clock / 1.2f, 1); }
            }
            int hash = Animator.StringToHash("Base Layer." + name);
            int tick = boss.InSequence || state is BossState.Staggered or BossState.Overloaded or BossState.PhaseTransition or BossState.Dead ? boss.StartedTick : 0;
            if (hash == animationState && tick == animationTick && Time.unscaledTime < hitStopUntil &&
                (state is BossState.Recovery or BossState.Overloaded or BossState.Staggered)) time = animationTime;
            if (hash != animationState || tick != animationTick)
            {
                blendFrom = animationState; blendFromTime = animationTime; blendStarted = clock;
                animationState = hash; animationTick = tick;
            }
            animator.speed = 0;
            animator.applyRootMotion = false;
            float blend = Mathf.Clamp01((clock - blendStarted) / .08f);
            // Reuse the beast's render-time sampling pattern for skipped frames and remote observers.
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

        // Cosmetic pose preview is also used in edit mode; it never writes the network root or resolves damage.
        public void ApplyPose(BossState state, BossPattern pattern, int step, float preparation, float impact, int strikeCount = 0)
        {
            body.localPosition = state == BossState.Dead ? new Vector3(0, -0.65f, 0) : Vector3.zero;
            body.localRotation = state == BossState.Dead ? Quaternion.Euler(65, 0, 0) :
                state == BossState.Staggered ? Quaternion.Euler(25, 0, 0) :
                state == BossState.PhaseTransition ? Quaternion.Euler(-18, 0, 0) : Quaternion.identity;
            var rest = new Vector3(20, 0, -15);
            if (state == BossState.Preparation || state == BossState.Attacking || state == BossState.Recovery)
            {
                var windup = pattern == BossPattern.Overhead ? new Vector3(-25, 0, 15) :
                    pattern == BossPattern.Combo && step == 0 && strikeCount == 3 ? new Vector3(-35, -100, -35) :
                    pattern == BossPattern.Thrust ? new Vector3(65, 0, -5) : new Vector3(0, step == 1 ? 100 : -100, -65);
                var end = pattern == BossPattern.Overhead ? new Vector3(110, 0, 0) :
                    pattern == BossPattern.Thrust ? new Vector3(95, 0, 0) : new Vector3(0, step == 1 ? -100 : 100, -65);
                rest = state == BossState.Preparation ? Vector3.Lerp(rest, windup, preparation) :
                    state == BossState.Attacking ? Vector3.Lerp(windup, end, impact) : Vector3.Lerp(end, rest, 0.7f);
            }
            weaponPivot.localRotation = Quaternion.Euler(rest);
        }

        public void DrawAttack(AttackDefinition attack, BossPattern action, Color color)
        {
            attackLine.enabled = true;
            float range = attack.Range;
            if (action == BossPattern.Combo || action == BossPattern.Sweep)
            {
                attackLine.positionCount = 19;
                attackLine.SetPosition(0, Vector3.up * 0.06f);
                for (int i = 0; i <= 16; i++)
                    attackLine.SetPosition(i + 1, Quaternion.Euler(0, -attack.Arc * 0.5f + attack.Arc * i / 16, 0) * Vector3.forward * range + Vector3.up * 0.06f);
                attackLine.SetPosition(18, Vector3.up * 0.06f);
            }
            else
            {
                float halfWidth = Mathf.Tan(attack.Arc * 0.5f * Mathf.Deg2Rad) * range;
                attackLine.positionCount = 5;
                attackLine.SetPositions(new[] { new Vector3(0, 0.06f, 0), new Vector3(-halfWidth, 0.06f, range),
                    new Vector3(0, 0.06f, range + 0.25f), new Vector3(halfWidth, 0.06f, range), new Vector3(0, 0.06f, 0) });
            }
            attackLine.startColor = attackLine.endColor = color;
            properties ??= new MaterialPropertyBlock(); properties.SetColor("_BaseColor", color);
            attackLine.SetPropertyBlock(properties);
        }

        public void DrawAsh(bool present, bool active, Vector3 position, Quaternion rotation)
        {
            var offset = boss.IsExecutioner ? rotation * Vector3.right * 2.5f : Vector3.zero;
            DrawStrip(ashLine, ashSurface, present, active, position - offset, rotation);
            if (secondAshLine != null && secondAshSurface != null)
                DrawStrip(secondAshLine, secondAshSurface, present && boss.IsExecutioner, active && boss.IsExecutioner, position + offset, rotation);
        }

        private void DrawStrip(LineRenderer line, Transform surface, bool present, bool active, Vector3 position, Quaternion rotation)
        {
            line.enabled = present;
            surface.gameObject.SetActive(active);
            if (!present) return;
            var size = boss.Definition.AshSize;
            var center = position + Vector3.up * 0.04f;
            surface.SetPositionAndRotation(center, rotation);
            surface.localScale = new Vector3(size.x, 0.015f, size.y);
            line.positionCount = 5;
            var corners = new[] { new Vector3(-size.x, 0, -size.y), new Vector3(-size.x, 0, size.y),
                new Vector3(size.x, 0, size.y), new Vector3(size.x, 0, -size.y), new Vector3(-size.x, 0, -size.y) };
            for (int i = 0; i < corners.Length; i++) line.SetPosition(i, center + rotation * (corners[i] * 0.5f));
            properties ??= new MaterialPropertyBlock(); properties.SetColor("_BaseColor", active ? new Color(1, 0.25f, 0.08f) : new Color(1, 0.8f, 0.3f));
            line.SetPropertyBlock(properties);
        }
    }
}
