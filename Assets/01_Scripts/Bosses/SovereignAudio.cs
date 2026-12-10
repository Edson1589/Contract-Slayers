using System;
using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(EncounterAudio))]
    public sealed class SovereignAudio : MonoBehaviour
    {
        public enum Cue
        {
            ArenaEntry, Title, Awakening, ArmoredStep, ArmorMotion, Breath,
            BladeTell, HeavyTell, PulseTell, CollapseTell, Sweep, HeavyStrike, Shockwave, CollapseImpact,
            ArsenalTell, BladeRelease, BladeContact, WaveRelease, RainTell, MeteorFall, MeteorImpact,
            FractureTell, CrystalRise, CrystalBreak, GuardianCall, GuardianSpawn, GuardianStep,
            GuardianTell, GuardianBlade, GuardianBoltTell, GuardianBolt, BoltImpact, GuardianDeath, GuardianFade,
            PillarTell, PillarRise, PillarBreak, VortexTell, VortexDetonate, FinaleCast, FinaleTell, FinaleImpact,
            PhaseTwoCharge, PhaseTwoBurst, PhaseThreeCharge, PhaseThreeBurst,
            CoreOpen, CoreHit, ArmorHit, PostureBreak, Parry, Death, Dissipate, Seal, Campaign, Return, Count
        }

        internal const float DeathReleaseTime = 1.14f;
        internal const float VictoryScoreTime = DeathReleaseTime + .21f;

        [SerializeField] private SoundVariations[] cues;
        [SerializeField] private AudioClip shieldImpact, vortexLoop, pillarLoop;

        private struct Candidate
        {
            internal Vector3 Point;
            internal float Distance, Gain, Pitch;
            internal int Priority;
        }

        private struct LoopVoice
        {
            internal AudioSource Source;
            internal Vector3 Point;
            internal float Distance, Level;
        }

        private readonly Candidate[] candidates = new Candidate[(int)Cue.Count];
        private readonly int[] nextCue = new int[(int)Cue.Count];
        private readonly int[] lastTake = new int[(int)Cue.Count];
        private readonly System.Random random = new();
        private EncounterAudio output;
        private LoopVoice vortex, pillar;
        private int attempt = -1, tick, nextBreath;
        private float delta;
        private Vector3 listener;
        private bool frameValid, canPlay, entered, awakened, fighting, transitioning;

        internal bool Ready => isActiveAndEnabled && output != null && output.Ready && cues?.Length == (int)Cue.Count;

        private void Awake()
        {
            output = GetComponent<EncounterAudio>();
            Array.Fill(lastTake, -1);
        }

        internal static float TransitionBurstTime(int phase, float duration) => duration * (phase == 3 ? .61f : .49f);

        internal static Cue AttackTell(BossPattern action) => action switch
        {
            BossPattern.Sweep or BossPattern.RuinWave => Cue.BladeTell,
            BossPattern.Stomp => Cue.PulseTell,
            BossPattern.DoubleSlam => Cue.CollapseTell,
            BossPattern.RuinArsenal => Cue.ArsenalTell,
            BossPattern.RuinRain => Cue.RainTell,
            BossPattern.RuinFracture => Cue.FractureTell,
            BossPattern.RuinGuardians => Cue.GuardianCall,
            BossPattern.RuinPillars => Cue.PillarTell,
            BossPattern.RuinVortex => Cue.VortexTell,
            BossPattern.RuinFinale => Cue.FinaleCast,
            _ => Cue.HeavyTell
        };

        internal static float Interval(Cue cue) => cue switch
        {
            Cue.MeteorFall or Cue.MeteorImpact or Cue.CrystalRise => .19f,
            Cue.BladeRelease or Cue.BladeContact => .13f,
            Cue.GuardianStep => .25f,
            Cue.VortexDetonate => .25f,
            Cue.ArmorHit => .12f,
            _ => .16f
        };

        internal void BeginFrame(BossController boss, int renderTick, float tickSeconds, Vector3 origin)
        {
            frameValid = false;
            if (!Ready || boss.Attempt < attempt) return;
            if (boss.Attempt != attempt)
            {
                Suspend();
                attempt = boss.Attempt;
                tick = int.MinValue;
                nextBreath = renderTick + CombatRules.Ticks(5.5f, tickSeconds);
                entered = awakened = fighting = transitioning = false;
                Array.Fill(nextCue, int.MinValue);
            }
            if (renderTick < tick) return;
            frameValid = true;
            tick = renderTick;
            delta = tickSeconds;
            Array.Clear(candidates, 0, candidates.Length);
            vortex.Distance = pillar.Distance = float.PositiveInfinity;

            var hunter = TrialSession.Active?.Hunter;
            listener = hunter != null && hunter.Object != null && hunter.Object.IsValid && hunter.Runner == boss.Runner
                ? hunter.AimPoint : origin;
            bool combat = boss.EncounterEnabled && boss.Result == AttemptPhase.Combat;
            bool transition = boss.VisualState == BossState.PhaseTransition;
            if (fighting && !combat || combat && transition && !transitioning)
            {
                output.StopEffects();
                StopLoops();
            }
            fighting = combat;
            transitioning = transition;
            canPlay = boss.Result == AttemptPhase.Preparation || combat || boss.Result == AttemptPhase.Victory;
            if (!entered)
            {
                entered = true;
                if (boss.Result == AttemptPhase.Preparation) Play(Cue.ArenaEntry, listener, .54f, 39);
            }
            if (combat && !awakened)
            {
                awakened = true;
                if (boss.AttemptSeconds < .5f) Play(Cue.Awakening, origin, .82f, 40);
            }
            if (combat && !transition && boss.VisualState is (BossState.Idle or BossState.Approach) && tick >= nextBreath)
            {
                Play(Cue.Breath, origin + Vector3.up * 2.35f, .29f, 107);
                nextBreath = tick + CombatRules.Ticks(6.8f + 3 * (float)random.NextDouble(), delta);
            }
        }

        internal AudioClip Clip(Cue cue) => Ready && cues[(int)cue]?.Clips is { Length: > 0 } takes ? takes[0] : null;

        internal void Play(Cue cue, Vector3 point, float gain, int priority = 48, float pitch = 1)
        {
            if (!frameValid || !canPlay) return;
            int i = (int)cue;
            output.Play(cues[i]?.Pick(random, ref lastTake[i]), point, gain, priority, pitch);
        }

        internal bool PlayHunterContact(DamageOutcome outcome, Vector3 point)
        {
            if (!Ready || !fighting) return false;
            return outcome switch
            {
                DamageOutcome.Parried => output.Play(Clip(Cue.Parry), point, .91f, 27),
                DamageOutcome.Blocked => output.Play(shieldImpact, point, .68f, 39, .93f),
                DamageOutcome.GuardBroken => output.Play(shieldImpact, point, .84f, 30, .78f),
                DamageOutcome.Hit => output.Play(Clip(Cue.ArmorHit), point, .46f, 57, 1.04f),
                _ => false
            };
        }

        internal void Queue(Cue cue, Vector3 point, float gain, int priority, float range, float pitch = 1)
        {
            int i = (int)cue;
            if (!frameValid || !canPlay || tick < nextCue[i]) return;
            float distance = (point - listener).sqrMagnitude;
            ref var current = ref candidates[i];
            if (distance > range * range || current.Gain > 0 && distance >= current.Distance) return;
            current = new Candidate { Point = point, Distance = distance, Gain = gain, Pitch = pitch, Priority = priority };
        }

        internal void FollowVortex(Vector3 point) => Follow(ref vortex, point, 16);
        internal void FollowPillar(Vector3 point) => Follow(ref pillar, point, 13);

        private void Follow(ref LoopVoice voice, Vector3 point, float range)
        {
            if (!frameValid || !fighting || transitioning) return;
            float distance = (point - listener).sqrMagnitude;
            if (distance >= Mathf.Min(voice.Distance, range * range)) return;
            voice.Distance = distance;
            voice.Point = point;
        }

        internal void EndFrame()
        {
            if (!frameValid) return;
            for (int i = 0; i < candidates.Length; i++)
            {
                var candidate = candidates[i];
                if (candidate.Gain <= 0) continue;
                Play((Cue)i, candidate.Point, candidate.Gain, candidate.Priority, candidate.Pitch);
                nextCue[i] = tick + CombatRules.Ticks(Interval((Cue)i), delta);
            }
            UpdateLoop(ref vortex, vortexLoop, .33f, 16);
            UpdateLoop(ref pillar, pillarLoop, .22f, 13);
        }

        private void UpdateLoop(ref LoopVoice voice, AudioClip clip, float gain, float range)
        {
            bool active = fighting && !transitioning && voice.Distance < float.PositiveInfinity;
            if (voice.Source == null)
            {
                if (!active || clip == null) return;
                voice.Source = output.CreateEffectLoop(clip);
                voice.Source.priority = 112;
                voice.Source.rolloffMode = AudioRolloffMode.Linear;
                voice.Source.minDistance = 2.5f;
                voice.Source.maxDistance = range;
            }
            voice.Level = Mathf.MoveTowards(voice.Level, active ? gain : 0, Time.unscaledDeltaTime * (active ? 1.8f : 4.5f));
            voice.Source.volume = voice.Level * EncounterAudio.SessionGain(false);
            if (active)
            {
                voice.Source.transform.position = voice.Point;
                if (!voice.Source.isPlaying) voice.Source.Play();
            }
            else if (voice.Level <= 0 && voice.Source.isPlaying) voice.Source.Stop();
        }

        private void StopLoops()
        {
            vortex.Level = pillar.Level = 0;
            if (vortex.Source != null) vortex.Source.Stop();
            if (pillar.Source != null) pillar.Source.Stop();
        }

        internal void Suspend()
        {
            if (attempt >= 0 && output != null) output.StopEffects();
            frameValid = canPlay = fighting = false;
            attempt = -1;
            StopLoops();
        }

        private void OnDisable() => Suspend();
    }
}
