using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class SessionAudioVolume : MonoBehaviour
    {
        public bool IsMusic;
        private AudioSource source;
        private float baseVolume;
        private void Awake() { source = GetComponent<AudioSource>(); baseVolume = source.volume; }
        private void Update()
        {
            var session = TrialSession.Active;
            if (session != null && session.IsExpedition)
                source.volume = baseVolume * (IsMusic ? session.Options.MusicVolume : session.Options.EffectsVolume);
        }
    }
}
