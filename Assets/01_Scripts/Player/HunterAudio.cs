using System;
using UnityEngine;
using UnityEngine.Audio;

namespace ContractSlayers
{
    public enum HunterSound
    {
        SwordReady, LightOne, LightTwo, LightThree, Heavy, FleshHit, MetalHit, StoneHit, ShieldImpact, PostureBreak,
        Dash, PerfectDodge, Parry, ParryFail, Hurt, Drink, Heal, Downed, Return, Technique, Guard, Land, StepStone,
        StepSoil, StepWood, StepGrass, StepMetal, Skid, Gear, Breath, DullImpact, Rescue, Release, Count
    }

    [DisallowMultipleComponent]
    public sealed class HunterAudio : MonoBehaviour
    {
        [SerializeField] private AudioMixerGroup effects, warnings;
        [SerializeField] private SoundVariations[] cues;

        private struct Voice
        {
            public AudioSource Source;
            public Vector3 Position;
            public double Until;
            public float Gain;
            public HunterSound Cue;
        }

        private const int WarningPriority = 26;
        private readonly Voice[] voices = new Voice[6];
        private readonly int[] lastTake = new int[(int)HunterSound.Count];
        private readonly System.Random random = new();

        private void Awake() => Array.Fill(lastTake, -1);

        internal bool Play(HunterSound cue, Vector3 point, bool local, float gain, int priority, float pitch = 1)
        {
            int index = (int)cue;
            if (!isActiveAndEnabled || cues == null || index >= cues.Length || cues[index] == null || effects == null) return false;
            float volume = EncounterAudio.SessionGain(false);
            if (volume <= 0) return true;
            var clip = cues[index].Pick(random, ref lastTake[index]);
            if (clip == null) return false;
            var camera = Camera.main;
            if (!local && camera != null && (camera.transform.position - point).sqrMagnitude > 30 * 30) return true;

            priority += local ? 0 : 28;
            double now = AudioSettings.dspTime;
            int slot = -1;
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i].Until <= now) { slot = i; break; }
                if (voices[i].Source.priority < priority) continue;
                if (slot < 0 || voices[i].Source.priority > voices[slot].Source.priority ||
                    (voices[i].Source.priority == voices[slot].Source.priority && voices[i].Until < voices[slot].Until))
                    slot = i;
            }
            if (slot < 0) return true;

            ref var voice = ref voices[slot];
            if (voice.Source == null)
            {
                var emitter = new GameObject("Hunter voice");
                emitter.transform.SetParent(transform, false);
                voice.Source = emitter.AddComponent<AudioSource>();
                voice.Source.playOnAwake = false;
                voice.Source.dopplerLevel = 0;
                voice.Source.rolloffMode = AudioRolloffMode.Linear;
                voice.Source.reverbZoneMix = .35f;
                voice.Source.minDistance = 3.5f;
                voice.Source.maxDistance = 30;
            }
            var source = voice.Source;
            source.Stop();
            source.clip = clip;
            source.priority = priority;
            source.spatialBlend = local ? .7f : 1;
            source.outputAudioMixerGroup = priority <= WarningPriority && warnings != null ? warnings : effects;
            source.pitch = pitch * Mathf.Lerp(.956f, 1.044f, (float)random.NextDouble());
            voice.Gain = gain * (local ? 1 : .68f) * Mathf.Lerp(.92f, 1.06f, (float)random.NextDouble());
            voice.Position = source.transform.position = point;
            voice.Cue = cue;
            voice.Until = now + clip.length / source.pitch;
            source.volume = voice.Gain * volume;
            source.Play();
            return true;
        }

        private void LateUpdate()
        {
            double now = AudioSettings.dspTime;
            float gain = EncounterAudio.SessionGain(false);
            foreach (var voice in voices)
            {
                if (voice.Until <= now) continue;
                voice.Source.transform.position = voice.Position;
                voice.Source.volume = voice.Gain * gain;
            }
        }

        internal void Stop(HunterSound? cue = null)
        {
            for (int i = 0; i < voices.Length; i++)
            {
                ref var voice = ref voices[i];
                if (voice.Source == null || (cue.HasValue && voice.Cue != cue.Value)) continue;
                voice.Source.Stop();
                voice.Until = 0;
            }
        }

        private void OnDisable() => Stop();

        internal static HunterSound Step(HunterVfxSurface surface) => surface switch
        {
            HunterVfxSurface.Grass => HunterSound.StepGrass,
            HunterVfxSurface.Wood => HunterSound.StepWood,
            HunterVfxSurface.Metal => HunterSound.StepMetal,
            HunterVfxSurface.Earth or HunterVfxSurface.Ash => HunterSound.StepSoil,
            _ => HunterSound.StepStone
        };

        internal static HunterSound Contact(HunterVfxSurface surface) => surface switch
        {
            HunterVfxSurface.Flesh => HunterSound.FleshHit,
            HunterVfxSurface.Wood => HunterSound.DullImpact,
            HunterVfxSurface.Stone or HunterVfxSurface.Earth or HunterVfxSurface.Ash => HunterSound.StoneHit,
            _ => HunterSound.MetalHit
        };
    }
}
