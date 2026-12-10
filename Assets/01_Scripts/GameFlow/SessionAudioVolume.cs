using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class SessionAudioVolume : MonoBehaviour
    {
        public bool IsMusic;
        public bool EncounterAmbience;
        [Range(0, .5f)] public float AmbiencePhaseBoost;
        private AudioSource source;
        private float baseVolume;
        private float refugeGain = 1;
        private float ambienceGain;
        private void Awake() { source = GetComponent<AudioSource>(); baseVolume = source.volume; }
        private void Update()
        {
            var session = TrialSession.Active;
            if (EncounterAmbience)
            {
                UpdateEncounterAmbience(session);
                return;
            }
            if (session == null || !session.IsExpedition)
            {
                if (refugeGain < 1) { refugeGain = 1; source.volume = baseVolume; }
                return;
            }
            if (!IsMusic)
            {
                bool ambience = source.outputAudioMixerGroup != null && source.outputAudioMixerGroup.name == "Ambience";
                source.volume = baseVolume * (ambience ? session.Options.AmbienceVolume : session.Options.EffectsVolume);
                return;
            }
            var boss = session.Boss;
            bool arenaScore = session.SceneContext is { IsRefuge: false } && boss != null &&
                boss.TryGetComponent<EncounterAudio>(out var score) && score.HasScore;
            refugeGain = Mathf.MoveTowards(refugeGain, arenaScore ? 0 : 1, Time.unscaledDeltaTime * 2);
            source.volume = baseVolume * session.Options.MusicVolume * refugeGain;
        }

        private void UpdateEncounterAmbience(TrialSession session)
        {
            bool inArena = session != null && session.IsExpedition && session.SceneContext != null &&
                session.SceneContext.gameObject.scene == gameObject.scene;
            var boss = inArena ? session.Boss : null;
            bool playing = inArena && (boss == null || boss.Object != null && boss.Object.IsValid && !boss.AttemptFinished);
            float target = playing ? 1 : 0;
            if (playing && boss != null && AmbiencePhaseBoost > 0)
                target += Mathf.Clamp(boss.Phase - 1, 0, 2) * AmbiencePhaseBoost;
            ambienceGain = Mathf.MoveTowards(ambienceGain, target, Time.unscaledDeltaTime * (playing ? 1.5f : 3.5f));
            source.volume = baseVolume * ambienceGain * (session != null ? session.Options.AmbienceVolume : 1);
            if (playing && !source.isPlaying) source.Play();
            else if (ambienceGain <= 0 && source.isPlaying) source.Stop();
        }
    }
}
