using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class SessionAudioVolume : MonoBehaviour
    {
        public bool IsMusic;
        private AudioSource source;
        private float baseVolume;
        private float refugeGain = 1;
        private void Awake() { source = GetComponent<AudioSource>(); baseVolume = source.volume; }
        private void Update()
        {
            var session = TrialSession.Active;
            if (session == null || !session.IsExpedition)
            {
                if (refugeGain < 1) { refugeGain = 1; source.volume = baseVolume; }
                return;
            }
            if (!IsMusic)
            {
                source.volume = baseVolume * session.Options.EffectsVolume;
                return;
            }
            var boss = session.Boss;
            bool arenaScore = session.SceneContext is { IsRefuge: false } && boss != null &&
                boss.TryGetComponent<EncounterAudio>(out var score) && score.HasScore;
            refugeGain = Mathf.MoveTowards(refugeGain, arenaScore ? 0 : 1, Time.unscaledDeltaTime * 2);
            source.volume = baseVolume * session.Options.MusicVolume * refugeGain;
        }
    }
}
