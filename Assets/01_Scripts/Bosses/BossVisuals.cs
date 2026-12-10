using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossVisuals : MonoBehaviour
    {
        public const float AshWalkCycleMeters = 2.8f;
        public const float AshStrafeCycleMeters = 1.65f;

        [SerializeField] private BossController boss;
        [SerializeField] private Transform body;
        [SerializeField] private Transform weaponPivot;
        [SerializeField] private Renderer crest;
        [SerializeField] private LineRenderer attackLine;
        [SerializeField] private LineRenderer ashLine;
        [SerializeField] private Transform ashSurface;
        [SerializeField] private LineRenderer secondAshLine;
        [SerializeField] private Transform secondAshSurface;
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
        private AshGuardianAudio ashAudio;
        private CryptMarkers cryptEffects;
        private float hitStopUntil;
        private Vector3 ashWalkPosition;
        private float ashWalkPhase;
        private float lastAshWalkStep;

        private void Awake()
        {
            if (boss.IsAshGuardian)
            {
                TryGetComponent(out ashEffects);
                TryGetComponent(out ashAudio);
            }
            if (boss.IsExecutioner)
            {
                TryGetComponent(out cryptEffects);
                TryGetComponent(out cryptAudio);
                CacheCryptClips();
            }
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
            var timing = boss.AttackTiming;
            float preparation = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, timing.Windup));
            // Reach the raised pose early, then hold it until the delayed impact.
            if (boss.IsExecutioner && boss.ActionPattern == BossPattern.Overhead) preparation = Mathf.Clamp01(elapsed / .55f);
            float impact = Mathf.Clamp01((elapsed - timing.Windup) / Mathf.Max(0.01f, timing.Active));
            if (animator != null) Animate(state);
            else ApplyPose(state, boss.ActionPattern, boss.Step, preparation, impact, boss.Difficulty == 2 ? boss.StrikeCount : 0);
            Color color = state == BossState.Staggered ? Color.white : state == BossState.Recovery ? new Color(0.45f, 0.9f, 0.5f) :
                boss.Attack.Parryable ? Color.cyan : boss.Attack.Unblockable ? new Color(1, 0.3f, 0.1f) : new Color(1, 0.8f, 0.3f);
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", boss.Phase == 2 ? new Color(1, 0.3f, 0.08f) : new Color(0.9f, 0.65f, 0.2f));
            if (crest != null) crest.SetPropertyBlock(properties);
            if (weaponFlash != null)
            {
                properties.SetColor("_BaseColor", state == BossState.Preparation && boss.Attack.Parryable ?
                    Color.Lerp(Color.white, Color.cyan, Mathf.PingPong(elapsed * 8, 1)) : Color.white);
                weaponFlash.SetPropertyBlock(properties);
            }
            bool ashTelegraph = ashEffects != null && ashEffects.isActiveAndEnabled && ashEffects.IsConfigured && weaponFlash != null;
            bool cryptTelegraph = cryptEffects != null && cryptEffects.isActiveAndEnabled && cryptEffects.IsConfigured;
            attackLine.enabled = !ashTelegraph && !cryptTelegraph && boss.InSequence && state != BossState.Recovery && (!boss.IsAshGuardian ||
                boss.ActionPattern is BossPattern.Combo or BossPattern.Thrust or BossPattern.ChargedThrust or BossPattern.Overhead);
            if (boss.IsExecutioner)
            {
                float firstBeat = boss.CryptFeintBeat;
                bool feintBeat = boss.Pattern == BossPattern.CryptFeint && boss.Step == 0 && elapsed >= firstBeat && elapsed < firstBeat + .22f;
                if (boss.CryptCasting || boss.CryptVanished || boss.Pattern == BossPattern.CryptSentence || feintBeat)
                    attackLine.enabled = false;
            }
            if (attackLine.enabled) DrawAttack(boss.Attack, boss.ActionPattern, color);
            DrawAsh(!cryptTelegraph && boss.AshPresent, boss.AshVisuallyActive, boss.AshCenter, boss.AshRotation);
            if (lastAttempt != boss.Attempt) { audioSource.Stop(); lastTick = -1; lastCueStage = 0; lastAttempt = boss.Attempt; }
            bool dedicatedAudio = ashAudio != null && ashAudio.Ready;
            if (dedicatedAudio) ashAudio.Draw(boss, state, elapsed);
            else if (!(cryptTelegraph && cryptAudio != null && cryptAudio.Ready) &&
                AcceptCue(state, boss.StartedTick, ref lastTick, ref lastCueStage))
            {
                AudioClip sound = state == BossState.Preparation ? (boss.Attack.Parryable ? thrustCue :
                    boss.ActionPattern == BossPattern.Overhead ? heavyCue : normalCue) : state == BossState.Attacking ? impactCue :
                    state == BossState.Staggered || state == BossState.PhaseTransition || state == BossState.Dead ? breakCue : null;
                if (sound != null) audioSource.PlayOneShot(sound);
            }
            if (ashTelegraph) ashEffects.Draw(boss, state, weaponFlash, dedicatedAudio ? null : audioSource, dedicatedAudio ? ashAudio : null);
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
            if (state == BossState.Overloaded) return "Overload";
            if (state == BossState.Staggered) return "Stagger";
            if (state == BossState.PhaseTransition) return "Phase";
            if (state == BossState.Approach) return "Walk";
            if (state is not (BossState.Preparation or BossState.Attacking or BossState.Recovery)) return "Idle";
            if (pattern != BossPattern.Combo) return pattern.ToString();
            return legendaryTriple && step == 0 ? "TripleOpener" : "Slash" + (step + 1);
        }

        private void Animate(BossState state)
        {
            if (cryptClips != null)
            {
                AnimateCrypt(state);
                return;
            }
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            bool reset = lastAttempt != boss.Attempt || animationState == 0;
            if (reset)
            {
                previousHealth = boss.Health; hitTime = victoryTime = -10;
                animationState = blendFrom = 0; previousFacing = transform.rotation; readyTime = clock;
                ashWalkPhase = 0;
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
            if (state == BossState.Approach)
            {
                int strafe = boss.ApproachStrafe;
                string strafeState = strafe < 0 ? "CombatLeft" : "CombatRight";
                if (strafe != 0 && animator.HasState(0, Animator.StringToHash("Base Layer." + strafeState))) name = strafeState;
            }
            float elapsed = boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            float time = boss.InSequence ? BeastVisuals.AttackAnimationTime(boss.AttackTiming, boss.RecoverySeconds,
                boss.VisualElapsedTicks, boss.Runner.DeltaTime) : state == BossState.Dead ? Mathf.Clamp01(elapsed / 4) :
                state == BossState.Staggered ? Mathf.Clamp01(elapsed / boss.Definition.PostureBreakDuration) :
                state == BossState.Overloaded ? Mathf.Clamp01(elapsed / boss.Definition.Ash.OverloadDuration) :
                state == BossState.PhaseTransition ? Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration) :
                Mathf.Repeat(clock * (state == BossState.Approach ? boss.Definition.MoveSpeed * boss.PursuitMoveMultiplier / 1.2f : 1 / 3f), 1);
            if (boss.IsAshGuardian && state == BossState.Preparation)
            {
                // Reach the held pose early, then finish the release at the active tick.
                float raiseTime = boss.Pattern == BossPattern.Combo && boss.Step == 2 ? .15f :
                    boss.ActionPattern == BossPattern.ChargedThrust ? .48f : 0;
                if (raiseTime > 0)
                    time = .34f * Mathf.Clamp01(elapsed / raiseTime) + .06f * Mathf.InverseLerp(.34f, .4f, time);
            }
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
            bool ashLocomotion = boss.IsAshGuardian && (name is "Walk" or "CombatLeft" or "CombatRight");
            float previousStride = ashWalkPhase;
            float stride = 0;
            if (boss.IsAshGuardian)
            {
                var position = transform.position;
                var step = position - ashWalkPosition;
                ashWalkPosition = position;
                step.y = 0;
                float distance = reset ? 0 : step.magnitude;
                if (reset || !ashLocomotion || distance > .0005f) lastAshWalkStep = clock;
                if (ashLocomotion)
                {
                    // Match the stride authored into each in-place clip to the rendered displacement.
                    float cycleDistance = name == "Walk" ? AshWalkCycleMeters : AshStrafeCycleMeters;
                    stride = distance / cycleDistance;
                    ashWalkPhase = Mathf.Repeat(ashWalkPhase + stride, 1);
                    time = ashWalkPhase;
                    if (clock - lastAshWalkStep > .15f)
                    {
                        name = "Idle";
                        time = Mathf.Repeat(clock / 3, 1);
                    }
                }
            }
            int hash = Animator.StringToHash("Base Layer." + name);
            int tick = boss.InSequence || state is BossState.Staggered or BossState.Overloaded or BossState.PhaseTransition or BossState.Dead ? boss.StartedTick : 0;
            if (hash == animationState && tick == animationTick && Time.unscaledTime < hitStopUntil &&
                (state is BossState.Recovery or BossState.Overloaded or BossState.Staggered)) time = animationTime;
            SampleAnimation(hash, tick, clock, time, ashLocomotion ? .16f : .08f);
            if (stride > 0 && ashAudio != null) ashAudio.Footfall(boss, previousStride, stride);
        }

        private void SampleAnimation(int hash, int tick, float clock, float sample, float duration)
        {
            if (hash != animationState || tick != animationTick)
            {
                blendFrom = animationState; blendFromTime = animationTime; blendStarted = clock;
                animationState = hash; animationTick = tick;
            }
            animator.speed = 0;
            animator.applyRootMotion = false;
            float blend = Mathf.Clamp01((clock - blendStarted) / duration);
            if (blendFrom != 0 && blend < 1)
            {
                animator.Play(blendFrom, 0, blendFromTime);
                animator.Update(0);
                animator.CrossFade(animationState, duration, 0, sample, blend);
            }
            else animator.Play(animationState, 0, sample);
            animator.Update(0);
            animationTime = sample;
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
