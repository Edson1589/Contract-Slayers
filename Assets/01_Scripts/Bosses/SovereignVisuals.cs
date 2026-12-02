using System.Collections.Generic;
using UnityEngine;

namespace ContractSlayers
{
    public sealed class SovereignVisuals : MonoBehaviour
    {
        public const string ContactEvent = "SovereignContact";
        public const string RecoveryEvent = "SovereignRecovery";
        public const string FootEvent = "SovereignFoot";
        public const float Contact = .42f, Recovery = .72f, DeathDuration = 2.12f;
        public const float WalkStride = .376f, StrafeStride = .262f;

        [SerializeField] private BossController boss;
        [SerializeField] private Animator animator;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip windupCue, waveCue, impactCue, breakCue;

        private readonly Dictionary<string, AnimationClip> clips = new();
        private AnimationEvent[] feet;
        private int attempt = -1, poseHash, poseTick, outgoingHash, cueTick, cueStage;
        private float poseTime, outgoingTime, blendStart, contact, recovery, gait, health, hitAt, victoryAt, yaw;
        private Vector3 position;

        internal int Footfall { get; private set; }
        internal bool LeftFootfall { get; private set; }

        private void Awake()
        {
            animator.speed = 0;
            animator.applyRootMotion = animator.fireEvents = false;
            foreach (var clip in animator.runtimeAnimatorController.animationClips) clips.Add(clip.name, clip);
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
            Vector3 current = transform.position;
            float facing = transform.eulerAngles.y;
            if (attempt != boss.Attempt)
            {
                attempt = boss.Attempt;
                poseHash = outgoingHash = cueStage = 0;
                cueTick = int.MinValue;
                gait = 0;
                hitAt = victoryAt = float.NegativeInfinity;
                health = boss.Health;
                position = current;
                yaw = facing;
                audioSource.Stop();
            }

            if (boss.Health < health && state is BossState.Idle or BossState.Approach) hitAt = clock;
            health = boss.Health;
            Vector3 travel = Vector3.ProjectOnPlane(current - position, Vector3.up);
            float turn = Mathf.DeltaAngle(yaw, facing);
            position = current;
            yaw = facing;

            string name = ClipName(state, boss.Pattern, boss.Step, boss.Phase, boss.ApproachStrafe);
            if (state is BossState.Idle or BossState.Approach)
            {
                if (boss.Result == AttemptPhase.Defeat)
                {
                    if (float.IsNegativeInfinity(victoryAt)) victoryAt = clock;
                    name = "Victory";
                    elapsed = clock - victoryAt;
                }
                else if (!boss.EncounterEnabled) name = "Ready";
                else if (clock - hitAt < clips["Flinch"].length) { name = "Flinch"; elapsed = clock - hitAt; }
                else if (state == BossState.Idle && Mathf.Abs(turn) > .45f) name = turn < 0 ? "TurnLeft" : "TurnRight";
            }

            var clip = clips[name];
            int hash = Animator.StringToHash("Base Layer." + name);
            int tick = boss.InSequence || state is BossState.Staggered or BossState.PhaseTransition or BossState.Dead ? boss.StartedTick : 0;
            if (hash != poseHash || tick != poseTick)
            {
                outgoingHash = poseHash;
                outgoingTime = poseTime;
                blendStart = clock;
                poseHash = hash;
                poseTick = tick;
                feet = System.Array.FindAll(clip.events, marker => marker.functionName == FootEvent);
                contact = MonolithVisuals.EventTime(clip, ContactEvent, Contact);
                recovery = MonolithVisuals.EventTime(clip, RecoveryEvent, Recovery);
            }

            float sample;
            if (boss.InSequence)
                sample = MonolithVisuals.AttackTime(boss.Attack.Timing, boss.RecoverySeconds, boss.VisualElapsedTicks, delta, contact, recovery);
            else if (feet.Length > 0)
            {
                float stride = (name == "Walk" ? WalkStride : StrafeStride) * animator.transform.lossyScale.x;
                float distance = name == "Walk" ? Vector3.Dot(travel, transform.forward) : Mathf.Abs(Vector3.Dot(travel, transform.right));
                float next = gait + (travel.sqrMagnitude < 1.44f ? Mathf.Clamp(distance, 0, .36f) / stride : 0);
                foreach (var marker in feet)
                {
                    if (!MonolithVisuals.CrossedFootContact(gait, next, marker.time / clip.length)) continue;
                    Footfall++;
                    LeftFootfall = marker.intParameter == 0;
                }
                gait = next;
                sample = Mathf.Repeat(gait, 1);
            }
            else sample = name switch
            {
                "Idle" => Mathf.Repeat(clock / clip.length, 1),
                "TurnLeft" or "TurnRight" => Mathf.Clamp01((clock - blendStart) / clip.length),
                "Stagger" => Mathf.Clamp01(elapsed / boss.Definition.PostureBreakDuration),
                "PhaseTwo" or "PhaseThree" => Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration),
                "Death" => Mathf.Clamp01(elapsed / DeathDuration),
                _ => Mathf.Clamp01(elapsed / clip.length)
            };

            float duration = boss.InSequence ? Mathf.Clamp(boss.Attack.Timing.Windup * .28f, .035f, .11f) : .12f;
            float blend = Mathf.Clamp01((clock - blendStart) / duration);
            if (outgoingHash != 0 && blend < 1)
            {
                animator.Play(outgoingHash, 0, outgoingTime);
                animator.Update(0);
                animator.CrossFade(poseHash, duration, 0, sample, Mathf.SmoothStep(0, 1, blend));
            }
            else animator.Play(poseHash, 0, sample);
            animator.Update(0);
            poseTime = sample;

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

        public static string ClipName(BossState state, BossPattern pattern, int step, int phase, int strafe = 0)
        {
            if (state == BossState.Approach) return strafe < 0 ? "CombatLeft" : strafe > 0 ? "CombatRight" : "Walk";
            if (state == BossState.Staggered) return "Stagger";
            if (state == BossState.PhaseTransition) return phase == 3 ? "PhaseThree" : "PhaseTwo";
            if (state == BossState.Dead) return "Death";
            if (state is not (BossState.Preparation or BossState.Attacking or BossState.Recovery)) return "Idle";

            return LaterBossRules.ActionPattern(pattern, step) switch
            {
                BossPattern.Punch => step == 0 ? "ImpactFirst" : "ImpactSecond",
                BossPattern.Stomp when pattern == BossPattern.RuinSectorPulse || pattern == BossPattern.RuinPairMagic => "PulseSector",
                BossPattern.Stomp => "Pulse",
                BossPattern.DoubleSlam => "Collapse",
                BossPattern.RuinFracture when pattern == BossPattern.RuinFractureChain => "FractureFollowUp",
                var action => action.ToString()
            };
        }
    }
}
