using System;
using UnityEngine;
using UnityEngine.Audio;

namespace ContractSlayers
{
    [DefaultExecutionOrder(50), DisallowMultipleComponent, RequireComponent(typeof(BossController))]
    public sealed class EncounterAudio : MonoBehaviour
    {
        [SerializeField] private AudioMixerGroup effects;
        [SerializeField] private AudioMixerGroup warnings;
        [SerializeField] private AudioMixerGroup music;
        [SerializeField] private AudioClip phaseOne, phaseTwo, phaseThree, victory, defeat;

        internal const int WarningPriority = 24;
        private const int VoiceCount = 10;
        internal enum Track { Silent, PhaseOne, PhaseTwo, PhaseThree, Victory, Defeat, Stopped }

        private struct Voice
        {
            internal AudioSource Source;
            internal Vector3 Point;
            internal ElementalVolume Travel;
            internal bool Attached;
            internal float Gain;
            internal double End;
        }

        private readonly Voice[] voices = new Voice[VoiceCount];
        private readonly AudioSource[] score = new AudioSource[2];
        private readonly float[] levels = new float[2];
        private readonly System.Random variation = new();
        private BossController boss;
        private MonolithVisuals monolith;
        private int attempt = -1;
        private int activeScore = -1;
        private Track track;
        private float duckUntil, duck = 1;
        private double scoreStarts;

        internal bool Ready => isActiveAndEnabled && effects != null && warnings != null && music != null;
        internal bool HasScore => Ready && phaseOne != null;

        private void Awake()
        {
            boss = GetComponent<BossController>();
            TryGetComponent(out monolith);
            if (effects == null || warnings == null || music == null) return;
            for (int i = 0; i < VoiceCount; i++) voices[i].Source = CreateSource("Encounter voice", effects, 1);
            for (int i = 0; i < score.Length; i++)
            {
                score[i] = CreateSource("Encounter score", music, 0);
                score[i].priority = 48;
            }
        }

        private AudioSource CreateSource(string label, AudioMixerGroup group, float spatialBlend)
        {
            var emitter = new GameObject(label);
            emitter.transform.SetParent(transform, false);
            var source = emitter.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = group;
            source.spatialBlend = spatialBlend;
            source.dopplerLevel = 0;
            source.minDistance = 4.5f;
            source.maxDistance = 42;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            return source;
        }

        internal AudioSource CreateEffectLoop(AudioClip clip)
        {
            var source = CreateSource("Encounter sustained effect", effects, 1);
            source.clip = clip;
            source.loop = true;
            source.priority = 68;
            source.volume = 0;
            return source;
        }

        internal bool Play(AudioClip clip, Vector3 point, float gain, int priority, float pitch = 1,
            bool attached = false, ElementalVolume travel = default)
        {
            if (clip == null || !Ready || voices[0].Source == null || !SyncAttempt()) return false;
            double now = AudioSettings.dspTime;
            int slot = -1;
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i].End <= now) { slot = i; break; }
                if (voices[i].Source.priority < priority) continue;
                if (slot < 0 || voices[i].Source.priority > voices[slot].Source.priority ||
                    voices[i].Source.priority == voices[slot].Source.priority && voices[i].End < voices[slot].End) slot = i;
            }
            if (slot < 0) return true;

            ref var voice = ref voices[slot];
            var source = voice.Source;
            voice.Point = point;
            voice.Attached = attached;
            voice.Travel = travel;
            voice.Gain = gain * Mathf.Lerp(.93f, 1.06f, (float)variation.NextDouble());
            source.Stop();
            source.clip = clip;
            source.pitch = pitch * Mathf.Lerp(.95f, 1.05f, (float)variation.NextDouble());
            source.volume = voice.Gain * SessionGain(false);
            source.priority = priority;
            source.outputAudioMixerGroup = priority <= WarningPriority ? warnings : effects;
            source.transform.position = point;
            voice.End = now + clip.length / source.pitch;
            source.Play();
            if (priority <= WarningPriority && source.volume > 0)
                duckUntil = Mathf.Max(duckUntil, Time.unscaledTime + Mathf.Min(.65f, clip.length));
            return true;
        }

        private void LateUpdate()
        {
            if (!Ready || score[0] == null || !SyncAttempt()) return;
            double now = AudioSettings.dspTime;
            float gain = SessionGain(false);
            foreach (var voice in voices)
            {
                if (voice.End <= now) continue;
                var position = voice.Point;
                if (voice.Attached) position = boss.transform.position;
                else if (voice.Travel.EndTick > voice.Travel.StartTick) position = voice.Travel.Position(boss.AshRenderTick);
                voice.Source.transform.position = position;
                voice.Source.volume = voice.Gain * gain;
            }

            float phaseCue = boss.IsAshGuardian ? boss.AshPhaseIgnitionSeconds :
                boss.IsBeast ? boss.Definition.TransitionDuration * HeathFangEffects.PhaseBurstFraction :
                monolith != null ? boss.Definition.TransitionDuration * monolith.PhaseSurge : 0;
            bool waitingForPhaseCue = boss.State == BossState.PhaseTransition &&
                boss.VisualElapsedTicks * boss.Runner.DeltaTime < phaseCue;
            if (boss.IsExecutioner && boss.CryptPactTick > 0)
            {
                float delta = boss.Runner.DeltaTime;
                float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
                waitingForPhaseCue = Mathf.FloorToInt(clock / delta) <
                    CryptAnimations.PactImpactTick(boss.CryptPactTick, boss.Definition.TransitionDuration, delta);
            }
            var next = SelectTrack(boss.Result, boss.Phase, waitingForPhaseCue);
            if (phaseThree != null)
            {
                float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
                float phaseAge = clock - boss.SovereignPhaseTick * boss.Runner.DeltaTime;
                bool building = phaseAge < SovereignAudio.TransitionBurstTime(boss.Phase, boss.Definition.TransitionDuration);
                bool dying = clock - boss.StartedTick * boss.Runner.DeltaTime < SovereignAudio.VictoryScoreTime;
                next = SelectSovereignTrack(boss.Result, boss.Phase, building, dying);
                if (boss.Result == AttemptPhase.Victory && dying && track < Track.Victory)
                    activeScore = -1;
            }
            if (next > track && (track < Track.Victory || next == Track.Stopped)) ChangeTrack(next);
            duck = Mathf.MoveTowards(duck, Time.unscaledTime < duckUntil && gain > 0 ? .61f : 1,
                Time.unscaledDeltaTime * (Time.unscaledTime < duckUntil ? 4.5f : 1.6f));
            float fade = track >= Track.Victory ? .42f : .9f;
            float volume = .72f * SessionGain(true) * duck;
            for (int i = 0; i < score.Length; i++)
            {
                if (phaseThree == null || now >= scoreStarts || activeScore < 0)
                    levels[i] = Mathf.MoveTowards(levels[i], i == activeScore ? 1 : 0, Time.unscaledDeltaTime / fade);
                score[i].volume = Mathf.Sqrt(levels[i]) * volume;
                if (i != activeScore && levels[i] == 0 && score[i].clip != null)
                {
                    score[i].Stop();
                    score[i].clip = null;
                }
            }
        }

        internal static Track SelectTrack(AttemptPhase phase, int bossPhase, bool waitingForIgnition) => phase switch
        {
            AttemptPhase.Combat => bossPhase >= 2 && !waitingForIgnition ? Track.PhaseTwo : Track.PhaseOne,
            AttemptPhase.Victory => Track.Victory,
            AttemptPhase.Defeat => Track.Defeat,
            AttemptPhase.Abandoned => Track.Stopped,
            _ => Track.Silent
        };

        internal static Track SelectSovereignTrack(AttemptPhase result, int phase, bool building, bool dying)
        {
            if (result == AttemptPhase.Victory && dying) return Track.Silent;
            if (result != AttemptPhase.Combat) return SelectTrack(result, phase, false);
            int audiblePhase = building ? phase - 1 : phase;
            return audiblePhase >= 3 ? Track.PhaseThree : audiblePhase == 2 ? Track.PhaseTwo : Track.PhaseOne;
        }

        private void ChangeTrack(Track next)
        {
            track = next;
            if (next == Track.Stopped) { activeScore = -1; return; }
            activeScore = activeScore == 0 ? 1 : activeScore == 1 ? 0 : levels[0] > levels[1] ? 1 : 0;
            var source = score[activeScore];
            levels[activeScore] = 0;
            source.Stop();
            source.clip = next switch
            {
                Track.PhaseOne => phaseOne,
                Track.PhaseTwo => phaseTwo,
                Track.PhaseThree => phaseThree,
                Track.Victory => victory,
                _ => defeat
            };
            source.loop = next is Track.PhaseOne or Track.PhaseTwo or Track.PhaseThree;
            source.volume = 0;
            scoreStarts = AudioSettings.dspTime + .1;
            if (source.clip != null) source.PlayScheduled(scoreStarts);
        }

        private bool SyncAttempt()
        {
            if (boss.Object == null || !boss.Object.IsValid)
            {
                if (attempt >= 0) ResetPlayback();
                return false;
            }
            if (boss.Attempt < attempt) return false;
            if (boss.Attempt == attempt) return true;
            ResetPlayback();
            attempt = boss.Attempt;
            return true;
        }

        private void OnDisable() => ResetPlayback();

        internal void StopEffects()
        {
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i].Source != null) voices[i].Source.Stop();
                voices[i].End = 0;
            }
            duckUntil = 0;
        }

        private void ResetPlayback()
        {
            StopEffects();
            foreach (var source in score)
            {
                if (source == null) continue;
                source.Stop();
                source.clip = null;
            }
            Array.Clear(levels, 0, levels.Length);
            attempt = activeScore = -1;
            track = Track.Silent;
            duck = 1;
            scoreStarts = 0;
        }

        internal static float SessionGain(bool isMusic)
        {
            var session = TrialSession.Active;
            if (session == null || !session.IsExpedition) return 1;
            return isMusic ? session.Options.MusicVolume : session.Options.EffectsVolume;
        }
    }
}
