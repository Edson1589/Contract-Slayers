using System;
using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class RefugeSoundscape : MonoBehaviour
    {
        [Serializable]
        private sealed class Emitter
        {
            public AudioSource Source;
            public SoundVariations Cues;
            public Vector2 Interval;
            [NonSerialized] public float BaseVolume;
            [NonSerialized] public float Fade;
            [NonSerialized] public float Next;
            [NonSerialized] public int Last = -1;
        }

        [SerializeField] private Emitter[] emitters = Array.Empty<Emitter>();
        private readonly System.Random variation = new();

        private void Awake()
        {
            foreach (var emitter in emitters)
            {
                emitter.BaseVolume = emitter.Source.volume;
                emitter.Source.volume = 0;
            }
        }

        private void Update()
        {
            var session = TrialSession.Active;
            var hunter = session != null ? session.Hunter : null;
            if (session == null || !session.IsRefuge || session.SceneContext.gameObject.scene != gameObject.scene ||
                hunter == null || hunter.Object == null || !hunter.Object.IsValid)
            {
                Stop();
                return;
            }
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            var listenerPosition = hunter.transform.position;
            foreach (var emitter in emitters)
            {
                var source = emitter.Source;
                float radius = source.maxDistance;
                float distance = (source.transform.position - listenerPosition).sqrMagnitude;
                bool audible = distance < radius * radius && session.Options.AmbienceVolume > 0;
                emitter.Fade = Mathf.MoveTowards(emitter.Fade, audible ? 1 : 0, dt * (audible ? .72f : 1.7f));
                source.volume = emitter.BaseVolume * emitter.Fade * session.Options.AmbienceVolume;
                if (!audible)
                {
                    if (emitter.Fade == 0 && source.isPlaying) source.Stop();
                    emitter.Next = 0;
                    continue;
                }
                if (source.loop)
                {
                    if (source.isPlaying || source.clip == null) continue;
                    source.time = (float)variation.NextDouble() * source.clip.length * .9f;
                    source.Play();
                    continue;
                }
                if (emitter.Next == 0) emitter.Next = now + NextInterval(emitter.Interval);
                if (now < emitter.Next || source.isPlaying) continue;
                emitter.Next = now + NextInterval(emitter.Interval);
                source.clip = emitter.Cues.Pick(variation, ref emitter.Last);
                source.pitch = Mathf.Lerp(.91f, 1.07f, (float)variation.NextDouble());
                if (source.clip != null) source.Play();
            }
        }

        private float NextInterval(Vector2 interval) => Mathf.Lerp(interval.x, interval.y, (float)variation.NextDouble());

        private void Stop()
        {
            foreach (var emitter in emitters)
            {
                if (emitter.Source.isPlaying) emitter.Source.Stop();
                emitter.Source.volume = emitter.Fade = emitter.Next = 0;
            }
        }

        private void OnDisable() => Stop();
    }
}
