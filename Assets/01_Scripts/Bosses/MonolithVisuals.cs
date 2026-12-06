using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContractSlayers
{
    public sealed class MonolithVisuals : MonoBehaviour
    {
        public const string ContactEvent = "MonolithContact";
        public const string RecoveryEvent = "MonolithRecovery";
        public const string FootEvent = "MonolithFoot";
        public const string PhaseEvent = "MonolithPhase";
        public const string CollapseEvent = "MonolithCollapse";
        public const float Contact = .44f, Recovery = .64f, DeathDuration = 2.42f;
        public const float ForwardStride = .322f, StrafeStride = .241f;

        [SerializeField] private BossController boss;
        [SerializeField] private Animator animator;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip windupCue, waveCue, impactCue, breakCue;

        private readonly Dictionary<string, AnimationClip> clips = new(StringComparer.Ordinal);
        private AnimationEvent[] footEvents;
        private float contact, recovery;
        private int attempt = -1, stateHash, stateTick, outgoingHash, cueTick = -1, cueStage;
        private float pose, outgoingPose, blendStart, gait, previousHealth, hitAt, victoryAt;
        private Vector3 position;
        private float yaw;

        public int Footfall { get; private set; }
        public bool LeftFootfall { get; private set; }
        public float CollapseSeconds { get; private set; }
        public float PhaseSurge { get; private set; }

        private void Awake()
        {
            animator.applyRootMotion = false;
            animator.fireEvents = false;
            animator.speed = 0;
            foreach (var clip in animator.runtimeAnimatorController.animationClips) clips.Add(clip.name, clip);
            var death = clips["Death"];
            CollapseSeconds = death.length * EventTime(death, CollapseEvent, .69f);
            PhaseSurge = EventTime(clips["Phase"], PhaseEvent, .62f);
        }

        private void OnDisable()
        {
            attempt = -1;
            if (audioSource != null) audioSource.Stop();
        }

        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid) return;
            var state = boss.VisualState;
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            float delta = boss.Runner.DeltaTime;
            float elapsed = boss.VisualElapsedTicks * delta;
            Vector3 current = boss.transform.position;
            float facing = boss.transform.eulerAngles.y;
            if (attempt != boss.Attempt)
            {
                attempt = boss.Attempt;
                stateHash = outgoingHash = cueStage = 0;
                cueTick = -1;
                hitAt = victoryAt = float.NegativeInfinity;
                gait = 0;
                previousHealth = boss.Health;
                position = current;
                yaw = facing;
                audioSource.Stop();
            }

            if (boss.Health < previousHealth && state is (BossState.Idle or BossState.Approach)) hitAt = clock;
            previousHealth = boss.Health;
            Vector3 travel = current - position;
            travel.y = 0;
            float turn = Mathf.DeltaAngle(yaw, facing);
            position = current;
            yaw = facing;

            string name = ClipName(state, boss.Pattern, boss.Step, boss.LinkedFrom);
            bool locomotion = state == BossState.Approach;
            if (locomotion && boss.ApproachStrafe != 0) name = boss.ApproachStrafe < 0 ? "CombatLeft" : "CombatRight";
            if (state is (BossState.Idle or BossState.Approach) && !boss.InSequence)
            {
                if (boss.Result == AttemptPhase.Defeat)
                {
                    if (float.IsNegativeInfinity(victoryAt)) victoryAt = clock;
                    name = "Victory";
                    elapsed = clock - victoryAt;
                }
                else if (boss.Result == AttemptPhase.Preparation) name = "Ready";
                else if (clock - hitAt < clips["Flinch"].length) { name = "Flinch"; elapsed = clock - hitAt; }
                else if (!locomotion && Mathf.Abs(turn) > .45f) name = turn < 0 ? "TurnLeft" : "TurnRight";
            }

            int hash = Animator.StringToHash("Base Layer." + name);
            int timingTick = boss.InSequence || state is BossState.PhaseTransition or BossState.Staggered or BossState.Dead
                ? boss.StartedTick : 0;
            bool changed = hash != stateHash || timingTick != stateTick;
            var clip = clips[name];
            if (changed)
            {
                outgoingHash = stateHash;
                outgoingPose = pose;
                blendStart = clock;
                stateHash = hash;
                stateTick = timingTick;
                footEvents = Array.FindAll(clip.events, marker => marker.functionName == FootEvent);
                contact = EventTime(clip, ContactEvent, Contact);
                recovery = EventTime(clip, RecoveryEvent, Recovery);
                if (locomotion && footEvents.Length == 0) gait = 0;
            }

            float sample;
            if (boss.InSequence)
            {
                int contactLead = boss.ActionPattern == BossPattern.MonolithThrow ?
                    CombatRules.Ticks(boss.Definition.Monolith.ThrowFlight, delta) : 0;
                sample = AttackTime(boss.Attack.Timing, boss.RecoverySeconds, boss.VisualElapsedTicks, delta, contact, recovery, contactLead);
            }
            else if (locomotion && footEvents is { Length: > 0 })
            {
                float stride = (name == "Walk" ? ForwardStride : StrafeStride) * animator.transform.lossyScale.x;
                float distance = name == "Walk" ? Vector3.Dot(travel, transform.forward) : Mathf.Abs(Vector3.Dot(travel, transform.right));
                float next = gait + Mathf.Clamp(distance, 0, .24f) / stride;
                foreach (var marker in footEvents)
                {
                    float offset = marker.time / clip.length;
                    if (!CrossedFootContact(gait, next, offset)) continue;
                    RegisterFootfall(marker);
                }
                gait = next;
                sample = Mathf.Repeat(gait, 1);
            }
            else
            {
                sample = name switch
                {
                    "Idle" => Mathf.Repeat(clock / clip.length, 1),
                    "TurnLeft" or "TurnRight" => Mathf.Clamp01((clock - blendStart) / clip.length),
                    "Stagger" => Mathf.Clamp01(elapsed / boss.Definition.PostureBreakDuration),
                    "Phase" => Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration),
                    _ => Mathf.Clamp01(elapsed / clip.length)
                };
                if (!changed)
                    foreach (var marker in footEvents)
                        if (pose < marker.time / clip.length && sample >= marker.time / clip.length)
                            RegisterFootfall(marker);
            }

            float blend = Mathf.Clamp01((clock - blendStart) / .105f);
            if (outgoingHash != 0 && blend < 1)
            {
                animator.Play(outgoingHash, 0, outgoingPose);
                animator.Update(0);
                animator.CrossFade(stateHash, .105f, 0, sample, blend);
            }
            else animator.Play(stateHash, 0, sample);
            animator.Update(0);
            pose = sample;

            if (!BossVisuals.AcceptCue(state, boss.StartedTick, ref cueTick, ref cueStage)) return;
            var cue = state switch
            {
                BossState.Preparation when boss.ActionPattern == BossPattern.Stomp => waveCue,
                BossState.Preparation when boss.ActionPattern == BossPattern.DoubleSlam => breakCue,
                BossState.Preparation => windupCue,
                BossState.Attacking => impactCue,
                _ => breakCue
            };
            if (cue != null) audioSource.PlayOneShot(cue);
        }

        private void RegisterFootfall(AnimationEvent marker)
        {
            LeftFootfall = marker.intParameter == 0;
            Footfall++;
        }

        public static string ClipName(BossState state, BossPattern pattern, int step, BossPattern? linkedFrom = null)
        {
            if (state == BossState.Approach) return "Walk";
            if (state == BossState.Staggered) return "Stagger";
            if (state == BossState.PhaseTransition) return "Phase";
            if (state == BossState.Dead) return "Death";
            if (state is not (BossState.Preparation or BossState.Attacking or BossState.Recovery)) return "Idle";
            if (step > 0)
            {
                return pattern switch
                {
                    BossPattern.Stomp => "StompSecond",
                    BossPattern.DoubleSlam => "DoubleSlamSecond",
                    _ => pattern.ToString()
                };
            }
            if (linkedFrom == BossPattern.GraniteLine && pattern == BossPattern.Sweep) return "LinkedSweep";
            if (linkedFrom == BossPattern.SectorStomp && pattern == BossPattern.EarthFracture) return "LinkedFracture";
            return pattern.ToString();
        }

        public static float AttackTime(ActionTiming timing, float recoverySeconds, int elapsed, float delta, float hit, float release, int contactLead = 0)
        {
            int windup = CombatRules.Ticks(timing.Windup, delta);
            int active = CombatRules.Ticks(timing.Active, delta);
            int recovery = CombatRules.Ticks(recoverySeconds, delta);
            int contactTick = Mathf.Max(0, windup - contactLead);
            if (elapsed < contactTick) return Mathf.Lerp(0, hit, (float)elapsed / contactTick);
            if (elapsed < windup + active) return Mathf.Lerp(hit, release, (float)(elapsed - contactTick) / (windup + active - contactTick));
            return recovery > 0 ? Mathf.Lerp(release, 1, (float)(elapsed - windup - active) / recovery) : release;
        }

        public static bool CrossedFootContact(float previous, float next, float marker) =>
            Mathf.FloorToInt(previous - marker) < Mathf.FloorToInt(next - marker);

        public static float EventTime(AnimationClip clip, string name, float fallback)
        {
            foreach (var marker in clip.events)
                if (marker.functionName == name) return marker.time / clip.length;
            return fallback;
        }
    }
}
