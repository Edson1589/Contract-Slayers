using System;
using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(EncounterAudio))]
    public sealed class CryptAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip[] cues;
        [SerializeField] private AudioClip armorHit, postureBreak, parryTell, parryImpact, shieldImpact, soulFlight;

        public enum Cue
        {
            ArmoredStep, ArmorDrag, AxeCut, AxeThrust, AxeImpact, WaveRelease, Fissure, HeavyTell,
            StepVanish, StepArrival, LegionCall, BoneForm, BoneStep, SkeletonCut, BoneBreak,
            RitualTell, RitualBreak, EchoTell, EchoCut, SoulWail, SoulContact, HandsTell, HandRise,
            SentenceCharge, SentenceRelease, PactSurge, Collapse, Entry, Count
        }

        private struct Candidate
        {
            internal Vector3 Point;
            internal float Distance, Gain, Pitch;
            internal int Priority;
        }

        private readonly Candidate[] candidates = new Candidate[(int)Cue.Count];
        private readonly int[] nextCue = new int[(int)Cue.Count];
        private EncounterAudio output;
        private BossController boss;
        private AudioSource soulVoice;
        private int attempt = -1, tick, nextHit;
        private float delta, health, soulGain, soulDistance;
        private Vector3 listener, soulPoint;
        private bool canPlay, entered, fighting, transitioning;

        internal bool Ready => isActiveAndEnabled && output != null && output.Ready && cues?.Length == (int)Cue.Count;
        internal Vector3 Listener => listener;

        private void Awake()
        {
            output = GetComponent<EncounterAudio>();
            boss = GetComponent<BossController>();
        }

        internal void BeginFrame(BossState state, int renderTick, float tickSeconds, Vector3 origin)
        {
            canPlay = false;
            if (!Ready) { Suspend(); return; }
            if (boss.Attempt < attempt) return;
            if (boss.Attempt != attempt)
            {
                Suspend();
                attempt = boss.Attempt;
                tick = nextHit = int.MinValue;
                entered = fighting = transitioning = false;
                Array.Fill(nextCue, int.MinValue);
            }
            if (renderTick < tick) return;
            tick = renderTick;
            delta = tickSeconds;
            Array.Clear(candidates, 0, candidates.Length);
            soulDistance = float.PositiveInfinity;

            var hunter = TrialSession.Active?.Hunter;
            listener = hunter != null && hunter.Object != null && hunter.Object.IsValid && hunter.Runner == boss.Runner
                ? hunter.AimPoint : origin;

            bool combat = boss.EncounterEnabled && boss.Result == AttemptPhase.Combat;
            bool intro = boss.Stage == EncounterStage.Introduction;
            bool transition = state == BossState.PhaseTransition;
            if (fighting && !combat || combat && transition && !transitioning)
            {
                output.StopEffects();
                StopSoulVoice();
            }
            canPlay = combat || intro || boss.Result == AttemptPhase.Victory;
            if (!entered && (intro || combat))
            {
                if ((intro ? boss.PresentationAge : boss.AttemptSeconds) < .65f)
                    Play(Cue.Entry, origin, .83f, 35);
                entered = true;
            }
            if (fighting && combat && boss.Health < health && tick >= nextHit &&
                state is not (BossState.Staggered or BossState.PhaseTransition))
            {
                output.Play(armorHit, origin, .36f, 77, .88f);
                nextHit = tick + CombatRules.Ticks(.18f, delta);
            }
            fighting = combat;
            transitioning = transition;
            health = boss.Health;
        }

        internal static Cue Tell(BossPattern pattern, BossPattern action) => pattern switch
        {
            BossPattern.CryptLegion => Cue.LegionCall,
            BossPattern.CryptCircle => Cue.RitualTell,
            BossPattern.CryptEchoes => Cue.EchoTell,
            BossPattern.CryptSouls => Cue.SoulWail,
            BossPattern.CryptHands => Cue.HandsTell,
            BossPattern.CryptSentence => Cue.SentenceCharge,
            _ => action == BossPattern.Overhead ? Cue.HeavyTell : Cue.ArmorDrag
        };

        internal void Telegraph(BossPattern pattern, BossPattern action, bool parryable, Vector3 point)
        {
            if (!canPlay) return;
            if (parryable && action == BossPattern.Thrust)
            {
                output.Play(parryTell, point, .71f, EncounterAudio.WarningPriority, .86f);
                return;
            }
            var cue = Tell(pattern, action);
            bool warning = cue != Cue.ArmorDrag;
            Play(cue, point, warning ? .82f : .55f, warning ? EncounterAudio.WarningPriority : 55);
        }

        internal void Play(Cue cue, Vector3 point, float gain, int priority = 49, float pitch = 1)
        {
            if (canPlay) output.Play(cues[(int)cue], point, gain, priority, pitch);
        }

        internal void Footfall(Vector3 point, bool pivot)
        {
            if (boss.EncounterEnabled && boss.Result == AttemptPhase.Combat)
                Play(Cue.ArmoredStep, point, pivot ? .47f : .65f, 90, pivot ? 1.1f : 1);
        }

        internal void Stagger(Vector3 point, bool interrupted)
        {
            if (!canPlay) return;
            if (interrupted) Play(Cue.RitualBreak, point, .96f, 31, .83f);
            else output.Play(postureBreak, point, .86f, 33, .86f);
        }

        internal bool PlayHunterContact(DamageOutcome outcome, Vector3 point)
        {
            if (!Ready || boss.Result != AttemptPhase.Combat) return false;
            return outcome switch
            {
                DamageOutcome.Parried => output.Play(parryImpact, point, .98f, 26, .97f),
                DamageOutcome.Blocked => output.Play(shieldImpact, point, .70f, 37),
                DamageOutcome.GuardBroken => output.Play(shieldImpact, point, .91f, 31, .78f),
                DamageOutcome.Absorbed => output.Play(shieldImpact, point, .52f, 49, 1.1f),
                DamageOutcome.Hit => output.Play(armorHit, point, .45f, 60, 1.14f),
                _ => false
            };
        }

        internal void Queue(Cue cue, Vector3 point, float gain, int priority = 70, float pitch = 1, float range = 24)
        {
            int index = (int)cue;
            if (!canPlay || tick < nextCue[index]) return;
            float distance = (point - listener).sqrMagnitude;
            ref var current = ref candidates[index];
            if (distance > range * range || current.Gain > 0 && distance >= current.Distance) return;
            current = new Candidate { Point = point, Distance = distance, Gain = gain, Pitch = pitch, Priority = priority };
        }

        internal static float CueInterval(Cue cue) => cue switch
        {
            Cue.EchoTell or Cue.EchoCut => .19f,
            Cue.HandsTell or Cue.HandRise => .32f,
            Cue.SoulWail or Cue.SoulContact => .36f,
            Cue.BoneStep => .24f,
            Cue.SkeletonCut => .18f,
            _ => .23f
        };

        internal void FollowSoul(Vector3 point)
        {
            if (!canPlay) return;
            float distance = (point - listener).sqrMagnitude;
            if (distance >= Mathf.Min(soulDistance, 18 * 18)) return;
            soulDistance = distance;
            soulPoint = point;
        }

        internal void EndFrame()
        {
            if (!canPlay) return;
            for (int i = 0; i < candidates.Length; i++)
            {
                var candidate = candidates[i];
                if (candidate.Gain <= 0) continue;
                Play((Cue)i, candidate.Point, candidate.Gain, candidate.Priority, candidate.Pitch);
                nextCue[i] = tick + CombatRules.Ticks(CueInterval((Cue)i), delta);
            }

            // One moving voice represents the nearest live soul on each peer.
            bool active = fighting && !transitioning && !float.IsPositiveInfinity(soulDistance);
            if (soulVoice == null)
            {
                if (!active || soulFlight == null) return;
                soulVoice = output.CreateEffectLoop(soulFlight);
                soulVoice.minDistance = 2.5f;
                soulVoice.maxDistance = 18;
                soulVoice.priority = 122;
                soulVoice.rolloffMode = AudioRolloffMode.Linear;
            }
            soulGain = Mathf.MoveTowards(soulGain, active ? .21f : 0, Time.unscaledDeltaTime * 1.9f);
            soulVoice.volume = soulGain * EncounterAudio.SessionGain(false);
            if (active)
            {
                soulVoice.transform.position = soulPoint;
                if (!soulVoice.isPlaying) soulVoice.Play();
            }
            else if (soulGain <= 0 && soulVoice.isPlaying) soulVoice.Stop();
        }

        private void StopSoulVoice()
        {
            soulGain = 0;
            if (soulVoice != null) soulVoice.Stop();
        }

        internal void Suspend()
        {
            if (attempt >= 0 && output != null) output.StopEffects();
            canPlay = false;
            attempt = -1;
            StopSoulVoice();
        }

        private void OnDisable() => Suspend();
    }
}
