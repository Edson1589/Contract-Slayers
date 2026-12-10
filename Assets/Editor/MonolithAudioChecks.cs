using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static ContractSlayers.Editor.MonolithAudioSetup;

namespace ContractSlayers.Editor
{
    public static class MonolithAudioChecks
    {
        [MenuItem("Contract Slayers/Audio/Validate Monolith Sentinel (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Monolith audio checks require Edit Mode.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPath);
            Require(prefab != null && prefab.TryGetComponent<EncounterAudio>(out _) &&
                prefab.TryGetComponent<MonolithAudio>(out _) && !prefab.TryGetComponent<AudioSource>(out _),
                "Expected one encounter audio system on the Sentinel.");
            var score = new SerializedObject(prefab.GetComponent<EncounterAudio>());
            Group(score, "effects", "Combat");
            Group(score, "warnings", "Telegraphs");
            Group(score, "music", "Music");
            var first = BoundClip(score, "phaseOne", ClipPath("Music", "PhaseOne"), AudioClipLoadType.Streaming, 2);
            var second = BoundClip(score, "phaseTwo", ClipPath("Music", "PhaseTwo"), AudioClipLoadType.Streaming, 2);
            Require(first != second && first.length > 19 && second.length > 45, "Expected two extended Sentinel score loops.");
            Require(PathOf(score, "victory") == VictoryPath && PathOf(score, "defeat") == DefeatPath,
                "Terminal tracks should reuse the encounter score assets.");

            var sentinel = prefab.GetComponent<MonolithAudio>();
            var effects = new SerializedObject(sentinel);
            foreach (string name in EffectsClips)
                BoundClip(effects, ClipField(name), ClipPath("SFX", name), AudioClipLoadType.DecompressOnLoad, 1);
            Require(PathOf(effects, "parryImpact").EndsWith("/ParryImpact.wav", StringComparison.Ordinal) &&
                PathOf(effects, "shieldImpact").EndsWith("/ShieldImpact.wav", StringComparison.Ordinal), "Defense cues are missing.");
            CheckTiming();
            CheckArena();
            Debug.Log("Monolith audio: PASS - score, 22 SFX, mixer routing, four emitters, render stamps and encounter loop lifetimes. Edit Mode only.");
        }

        private static void CheckTiming()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var tell = typeof(MonolithAudio).GetMethod("Telegraph", flags);
            Require(Tell(BossPattern.Punch, true) == "ParryTell" && Tell(BossPattern.Sweep, false) == "StoneMotion" &&
                Tell(BossPattern.CoreBeam, false) == "CoreCharge" && Tell(BossPattern.LivingFragments, false) == "CoreCharge" &&
                Tell(BossPattern.StoneArmor, false) == "StoneMotion", "Distinct attack tell families are missing.");
            foreach (var pattern in new[] { BossPattern.DoubleSlam, BossPattern.Stomp, BossPattern.SectorStomp,
                BossPattern.MonolithThrow, BossPattern.MonolithColumns, BossPattern.EarthFracture })
                Require(Tell(pattern, false) == "HeavyTell", "Missing ground warning for " + pattern);
            string Tell(BossPattern pattern, bool parryable) => tell.Invoke(null, new object[] { pattern, parryable }).ToString();

            var sustained = typeof(MonolithAudio).GetMethod("BeamIsActive", flags);
            Require(Beam(true, BossState.Attacking, BossPattern.CoreBeam) && !Beam(false, BossState.Attacking, BossPattern.CoreBeam) &&
                !Beam(true, BossState.Preparation, BossPattern.CoreBeam) && !Beam(true, BossState.Recovery, BossPattern.CoreBeam) &&
                !Beam(true, BossState.Attacking, BossPattern.MonolithColumns), "The beam loop must follow only its live attack window.");
            bool Beam(bool combat, BossState state, BossPattern pattern) =>
                (bool)sustained.Invoke(null, new object[] { combat, state, pattern });

            var track = typeof(EncounterAudio).GetMethod("SelectTrack", flags);
            Require(Track(AttemptPhase.Combat, 2, true) == "PhaseOne" && Track(AttemptPhase.Combat, 2, false) == "PhaseTwo" &&
                Track(AttemptPhase.Victory, 2, false) == "Victory" && Track(AttemptPhase.Defeat, 2, false) == "Defeat" &&
                Track(AttemptPhase.Abandoned, 2, false) == "Stopped", "Phase and result track selection must follow the encounter.");
            string Track(AttemptPhase phase, int number, bool waiting) =>
                track.Invoke(null, new object[] { phase, number, waiting }).ToString();

            int stamp = 0;
            Require(!MonolithMarkers.AcceptEvent(40, -.03f, .23f, ref stamp) &&
                MonolithMarkers.AcceptEvent(40, 0, .23f, ref stamp) &&
                !MonolithMarkers.AcceptEvent(40, .02f, .23f, ref stamp) &&
                !MonolithMarkers.AcceptEvent(39, .02f, .23f, ref stamp) &&
                !MonolithMarkers.AcceptEvent(41, .29f, .23f, ref stamp),
                "Cue stamps allowed a future, replayed or stale event.");
        }

        private static void CheckArena()
        {
            var scene = SceneManager.GetSceneByPath(ArenaPath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
            try
            {
                var audio = scene.GetRootGameObjects().SingleOrDefault(root => root.name == ArenaAudioName);
                Require(audio != null && audio.GetComponentsInChildren<AudioSource>().Length == 4, "Ruins ambient emitters are missing.");
                foreach (var emitter in audio.GetComponentsInChildren<AudioSource>())
                {
                    string clip = emitter.gameObject.name switch
                    {
                        "Sanctuary wind" => "SanctuaryWind",
                        "Obelisk resonance" => "ObeliskResonance",
                        _ => "Masonry"
                    };
                    var path = ClipPath("Ambience", clip);
                    Require(AssetDatabase.GetAssetPath(emitter.clip) == path && emitter.loop && !emitter.playOnAwake &&
                        emitter.outputAudioMixerGroup == BeastSetup.AudioGroup("Ambience") && emitter.priority >= 160 &&
                        emitter.spatialBlend == (clip == "SanctuaryWind" ? 0 : 1) && emitter.dopplerLevel == 0 &&
                        emitter.TryGetComponent<SessionAudioVolume>(out var volume) && volume.EncounterAmbience && !volume.IsMusic,
                        "Invalid ambience or encounter lifetime for " + emitter.name);
                    var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                    Require(importer.defaultSampleSettings.loadType == AudioClipLoadType.CompressedInMemory,
                        "Unexpected ambience import mode for " + emitter.name);
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static string PathOf(SerializedObject target, string field) =>
            AssetDatabase.GetAssetPath(target.FindProperty(field).objectReferenceValue);

        private static AudioClip BoundClip(SerializedObject target, string field, string path, AudioClipLoadType mode, int channels)
        {
            var clip = target.FindProperty(field).objectReferenceValue as AudioClip;
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            Require(clip != null && AssetDatabase.GetAssetPath(clip) == path && clip.channels == channels &&
                clip.frequency == 44100 && importer != null && importer.defaultSampleSettings.loadType == mode,
                "Incorrect clip or import settings at " + path);
            return clip;
        }

        private static void Group(SerializedObject score, string field, string bus) =>
            Require(score.FindProperty(field).objectReferenceValue == BeastSetup.AudioGroup(bus), "Wrong mixer route for " + field);
    }
}
