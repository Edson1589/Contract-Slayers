using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class ExpeditionScore : MonoBehaviour
    {
        [SerializeField] private TrialSession session;
        [SerializeField] private ExpeditionHud hud;
        [SerializeField] private AudioClip menu, refuge, unscoredArena, departure, homecoming, milestone;

        internal enum Location { Menu, Refuge, Arena, Transit }
        private readonly AudioSource[] players = new AudioSource[2];
        private readonly float[] fades = new float[2];
        private AudioSource accent;
        private AudioClip sovereignHomecoming;
        private int active = -1;
        private Location location, lastDestination;
        private float shade = 1, accentGain;
        private bool transitionAccent;

        private void Awake()
        {
            players[0] = GetComponent<AudioSource>();
            players[1] = CreateVoice(52);
            accent = CreateVoice(41);
            players[0].playOnAwake = false;
            players[0].Stop();
            players[0].clip = null;
        }

        private AudioSource CreateVoice(int priority)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = players[0].outputAudioMixerGroup;
            source.bypassReverbZones = true;
            source.spatialBlend = 0;
            source.priority = priority;
            return source;
        }

        private void Update()
        {
            if (session == null) return;
            var scene = session.SceneContext;
            var boss = session.Boss;
            var next = SelectLocation(session.IsRunning, session.Busy, scene != null, scene != null && scene.IsRefuge, lastDestination);
            if (next == Location.Arena && boss != null && boss.Object != null && boss.Object.IsValid)
                sovereignHomecoming = boss.Result == AttemptPhase.Victory && boss.TryGetComponent<SovereignAudio>(out var sovereign)
                    ? sovereign.Clip(SovereignAudio.Cue.Return) : null;
            if (next != location)
            {
                if (location == Location.Refuge && session.IsRunning && (next is Location.Transit or Location.Arena))
                    PlayAccent(departure, .67f, true);
                if (next == Location.Refuge && lastDestination == Location.Arena)
                {
                    PlayAccent(sovereignHomecoming != null ? sovereignHomecoming : homecoming, .62f, true);
                    sovereignHomecoming = null;
                }
                if (next == Location.Menu)
                {
                    accent.Stop();
                    sovereignHomecoming = null;
                }
                if (next != Location.Transit) lastDestination = next;
                location = next;
            }

            var target = location switch
            {
                Location.Menu => menu,
                Location.Refuge => refuge,
                Location.Arena when boss != null && (!boss.TryGetComponent<EncounterAudio>(out var encounter) || !encounter.HasScore)
                    => unscoredArena,
                _ => null
            };
            if (target != (active < 0 ? null : players[active].clip)) SelectTrack(target);

            float dt = Time.unscaledDeltaTime;
            bool enteringCombat = session.ArenaStage is EncounterStage.Introduction or EncounterStage.Combat;
            if (transitionAccent && enteringCombat) accentGain = Mathf.MoveTowards(accentGain, 0, dt * 2.5f);
            accent.volume = accentGain * session.Options.MusicVolume;
            if (accentGain <= 0 && accent.isPlaying) accent.Stop();
            float roomTone = hud != null && location == Location.Refuge ? hud.Screen switch
            {
                ExpeditionScreen.Smith => .79f,
                ExpeditionScreen.Contracts or ExpeditionScreen.ContractDetails => .88f,
                _ => 1
            } : 1;
            if (accent.isPlaying) roomTone *= .72f;
            shade = Mathf.MoveTowards(shade, roomTone, dt * .9f);

            for (int i = 0; i < players.Length; i++)
            {
                fades[i] = Mathf.MoveTowards(fades[i], i == active ? 1 : 0, dt / 1.4f);
                float level = players[i].clip == unscoredArena ? .12f : .70f;
                players[i].volume = Mathf.Sqrt(fades[i]) * level * session.Options.MusicVolume * shade;
                if (i != active && fades[i] == 0 && players[i].clip != null)
                {
                    players[i].Stop();
                    players[i].clip = null;
                }
            }
        }

        private void SelectTrack(AudioClip clip)
        {
            if (clip == null) { active = -1; return; }
            int slot = players[0].clip == clip ? 0 : players[1].clip == clip ? 1 :
                active == 0 ? 1 : active == 1 ? 0 : fades[0] > fades[1] ? 1 : 0;
            active = slot;
            var source = players[slot];
            if (source.clip == clip && source.isPlaying) return;
            source.Stop();
            source.clip = clip;
            source.loop = true;
            source.volume = fades[slot] = 0;
            source.PlayScheduled(AudioSettings.dspTime + .065);
        }

        private void PlayAccent(AudioClip clip, float gain, bool transition)
        {
            if (clip == null || accent == null) return;
            accent.Stop();
            accent.clip = clip;
            accentGain = gain;
            transitionAccent = transition;
            accent.volume = gain * session.Options.MusicVolume;
            accent.Play();
        }

        internal void PlayMilestone() => PlayAccent(milestone, .57f, false);

        private void OnDisable()
        {
            foreach (var source in players)
            {
                if (source == null) continue;
                source.Stop();
                source.clip = null;
            }
            if (accent != null) accent.Stop();
            fades[0] = fades[1] = 0;
            active = -1;
            accentGain = 0;
            sovereignHomecoming = null;
            location = lastDestination = Location.Menu;
            shade = 1;
        }

        internal static Location SelectLocation(bool running, bool busy, bool inScene, bool refugeScene, Location last)
        {
            if (!running && !busy) return Location.Menu;
            if (inScene) return refugeScene ? Location.Refuge : Location.Arena;
            return last == Location.Menu ? Location.Menu : Location.Transit;
        }
    }
}
