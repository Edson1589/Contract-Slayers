using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static ContractSlayers.Editor.CryptAudioSetup;

namespace ContractSlayers.Editor
{
    public static class CryptAudioChecks
    {
        private const BindingFlags InternalStatic = BindingFlags.Static | BindingFlags.NonPublic;

        [MenuItem("Contract Slayers/Audio/Validate Crypt Executioner (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Crypt audio validation requires Edit Mode.");
            CheckPrefab();
            CheckCueTiming();
            CheckArena();
            Debug.Log("Crypt audio: PASS - boss and mixer bindings, 35 imports, animation markers, cue timing and four arena emitters. Edit Mode only.");
        }

        private static void CheckPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.ExecutionerPrefab);
            Require(prefab != null && prefab.GetComponents<EncounterAudio>().Length == 1 &&
                prefab.GetComponents<CryptAudio>().Length == 1, "The Executioner needs exactly one encounter audio player and cue component.");
            Require(prefab.GetComponent<AshGuardianAudio>() == null, "An inherited Guardian component intercepts Crypt contacts.");
            var score = new SerializedObject(prefab.GetComponent<EncounterAudio>());
            Require(Reference(score, "effects") == BeastSetup.AudioGroup("Combat") &&
                Reference(score, "warnings") == BeastSetup.AudioGroup("Telegraphs") &&
                Reference(score, "music") == BeastSetup.AudioGroup("Music"), "Incorrect Executioner mixer routing.");
            CheckClip(Reference(score, "phaseOne"), ClipPath("Music", "PhaseOne"), AudioClipLoadType.Streaming, 2, 30);
            CheckClip(Reference(score, "phaseTwo"), ClipPath("Music", "PhaseTwo"), AudioClipLoadType.Streaming, 2, 16);
            Require(AssetDatabase.GetAssetPath(Reference(score, "victory")) == SharedResults + "Victory.wav" &&
                AssetDatabase.GetAssetPath(Reference(score, "defeat")) == SharedResults + "Defeat.wav", "Shared result scores are missing.");

            var audio = new SerializedObject(prefab.GetComponent<CryptAudio>());
            var cues = audio.FindProperty("cues");
            Require(cues.arraySize == (int)CryptAudio.Cue.Count, "Incomplete Crypt cue bank.");
            for (int i = 0; i < cues.arraySize; i++)
                CheckClip(cues.GetArrayElementAtIndex(i).objectReferenceValue, ClipPath("SFX", CueNames[i]),
                    AudioClipLoadType.DecompressOnLoad, 1, .2f);
            CheckClip(Reference(audio, "soulFlight"), ClipPath("SFX", "SoulFlight"), AudioClipLoadType.CompressedInMemory, 1, 1.5f);
            foreach (var field in new[] { "armorHit", "postureBreak", "parryTell", "parryImpact", "shieldImpact" })
                Require(AssetDatabase.GetAssetPath(Reference(audio, field)).StartsWith(SharedEffects), "Missing shared impact cue: " + field);

            var animator = prefab.GetComponentInChildren<Animator>(true);
            Require(animator != null && animator.runtimeAnimatorController != null, "Missing Executioner animation.");
            var rig = animator.GetComponentsInChildren<Transform>(true);
            Require(rig.Any(node => node.name == "Left_Foot") && rig.Any(node => node.name == "Right_Foot"), "Missing Executioner foot anchors.");
            foreach (var name in new[] { "Walk", "CombatLeft", "CombatRight", "TurnLeft", "TurnRight" })
            {
                var clip = animator.runtimeAnimatorController.animationClips.Single(item => item.name == name);
                int count = clip.events.Count(item => item.functionName == CryptAnimations.FootEvent);
                Require(count == (CryptAnimations.Loops(name) ? 2 : 1), "Missing foot contacts in " + name);
            }
        }

        private static void CheckCueTiming()
        {
            var timing = typeof(CryptAnimations).GetMethod("PactImpactTick", InternalStatic);
            var track = typeof(EncounterAudio).GetMethod("SelectTrack", InternalStatic);
            var interval = typeof(CryptAudio).GetMethod("CueInterval", InternalStatic);
            var stamp = typeof(CryptMarkers).GetMethod("AcceptCue", InternalStatic);
            Require(timing != null && track != null && interval != null && stamp != null, "Missing Crypt cue integrators.");
            foreach (int rate in new[] { 30, 60, 120 })
            {
                float delta = 1f / rate;
                int peak = (int)timing.Invoke(null, new object[] { 100, 1.2f, delta });
                Require(peak == 100 + Mathf.CeilToInt(1.2f * CryptAnimations.PactPeak / delta), "Pact cue missed the phase surge tick.");
            }
            Require(Track(AttemptPhase.Combat, 2, true) == "PhaseOne" && Track(AttemptPhase.Combat, 2, false) == "PhaseTwo" &&
                Track(AttemptPhase.Victory, 2, false) == "Victory" && Track(AttemptPhase.Defeat, 2, false) == "Defeat" &&
                Track(AttemptPhase.Abandoned, 2, false) == "Stopped", "Crypt phase or result score selection is incorrect.");
            Require(Interval(CryptAudio.Cue.EchoTell) < .28f && Interval(CryptAudio.Cue.HandRise) >= .3f &&
                Interval(CryptAudio.Cue.SoulContact) >= .3f, "Swarm cues exceeded their intended play rates.");
            int last = 0;
            Require(!Accept(40, -.01f) && Accept(40, 0) && !Accept(40, .01f) && !Accept(39, .01f) && !Accept(41, .35f),
                "Crypt audio allowed future, repeated or stale cues.");

            string Track(AttemptPhase result, int phase, bool waiting) =>
                track.Invoke(null, new object[] { result, phase, waiting }).ToString();
            float Interval(CryptAudio.Cue cue) => (float)interval.Invoke(null, new object[] { cue });
            bool Accept(int tick, float age)
            {
                object[] args = { tick, age, .23f, last };
                bool accepted = (bool)stamp.Invoke(null, args);
                last = (int)args[3];
                return accepted;
            }
        }

        private static void CheckArena()
        {
            var scene = SceneManager.GetSceneByPath(ArenaPath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
            try
            {
                var root = scene.GetRootGameObjects().SingleOrDefault(item => item.name == ArenaAudioName);
                Require(root != null && root.GetComponentsInChildren<AudioSource>().Length == 4, "Missing Crypt arena emitters.");
                foreach (var (label, clip, spatial) in new[]
                {
                    ("Crypt draft", "CryptDraft", false), ("Hanging chains", "CryptChains", true),
                    ("Stone seep", "CryptSeep", true), ("Reliquary bell", "CryptBell", true)
                })
                {
                    var emitter = root.transform.Find(label);
                    Require(emitter != null && emitter.TryGetComponent<AudioSource>(out _), "Missing Crypt emitter: " + label);
                    var source = emitter.GetComponent<AudioSource>();
                    Require(source.outputAudioMixerGroup == BeastSetup.AudioGroup("Ambience") &&
                        source.loop && !source.playOnAwake && source.spatialBlend == (spatial ? 1 : 0) &&
                        source.dopplerLevel == 0 && source.priority >= 160 && source.maxDistance > source.minDistance &&
                        emitter.TryGetComponent<SessionAudioVolume>(out var gain) && gain.EncounterAmbience && !gain.IsMusic,
                        "Invalid lifetime or spatial mix: " + label);
                    CheckClip(source.clip, ClipPath("Ambience", clip), AudioClipLoadType.CompressedInMemory, spatial ? 1 : 2, 5);
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static Object Reference(SerializedObject target, string field) => target.FindProperty(field).objectReferenceValue;

        private static void CheckClip(Object reference, string path, AudioClipLoadType load, int channels, float seconds)
        {
            var clip = reference as AudioClip;
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            Require(clip != null && AssetDatabase.GetAssetPath(clip) == path && clip.frequency == 48000 && clip.channels == channels &&
                clip.length >= seconds && importer != null && importer.defaultSampleSettings.loadType == load,
                "Incorrect Crypt clip or import mode at " + path);
        }
    }
}
