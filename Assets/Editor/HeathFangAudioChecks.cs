using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace ContractSlayers.Editor
{
    public static class HeathFangAudioChecks
    {
        [MenuItem("Contract Slayers/Audio/Check Heath Fang (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Heath audio checks require Edit Mode.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeastSetup.PrefabPath);
            var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>("Assets/09_Data/Contracts/heath-fang-normal.asset");
            Require(prefab != null && contract != null && contract.EncounterPrefab.gameObject == prefab &&
                contract.ArenaScenePath == BeastSetup.ArenaPath, "The normal contract must spawn the configured boss in Heath.");

            var encounter = prefab.GetComponent<EncounterAudio>();
            var beast = prefab.GetComponent<HeathFangAudio>();
            Require(encounter != null && beast != null && encounter.enabled && beast.enabled &&
                prefab.GetComponent<AudioSource>() == null && prefab.GetComponent<SessionAudioVolume>() == null,
                "Use one pooled output for Heath, without the legacy source.");
            Require(Reference<AudioMixerGroup>(encounter, "effects") == BeastSetup.AudioGroup("Combat") &&
                Reference<AudioMixerGroup>(encounter, "warnings") == BeastSetup.AudioGroup("Telegraphs") &&
                Reference<AudioMixerGroup>(encounter, "music") == BeastSetup.AudioGroup("Music"), "Incorrect Heath mixer routing.");

            foreach (string name in BeastSetup.EffectsClips)
            {
                var clip = Reference<AudioClip>(beast, char.ToLowerInvariant(name[0]) + name.Substring(1));
                CheckClip(clip, $"SFX/HeathFang/{name}.wav", 1, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.PCM);
            }
            foreach (string field in new[] { "phaseOne", "phaseTwo" })
            {
                var clip = Reference<AudioClip>(encounter, field);
                CheckClip(clip, $"Music/HeathFang/{char.ToUpperInvariant(field[0])}{field.Substring(1)}.wav",
                    2, AudioClipLoadType.Streaming, AudioCompressionFormat.Vorbis);
                Require(clip.length > 30, "Each phase needs a full musical loop.");
            }
            Require(Reference<AudioClip>(encounter, "victory") == Shared("Music/AshGuardian/Victory.wav") &&
                Reference<AudioClip>(encounter, "defeat") == Shared("Music/AshGuardian/Defeat.wav") &&
                Reference<AudioClip>(beast, "parryImpact") == Shared("SFX/AshGuardian/Encounter/ParryImpact.wav") &&
                Reference<AudioClip>(beast, "shieldImpact") == Shared("SFX/AshGuardian/Encounter/ShieldImpact.wav"),
                "Result and metal contact cues must reuse the existing encounter audio.");

            CheckCueTiming(beast);
            CheckArena();
            Debug.Log("Heath Fang audio checks passed: contact and hazard timing, 28 new clips, shared cues and arena emitters.");
        }

        private static void CheckCueTiming(HeathFangAudio beast)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var gait = typeof(HeathFangAudio).GetMethod("GaitContact", flags);
            int Paw(float from, float distance) => (int)gait.Invoke(null, new object[] { from, distance });
            Require(Paw(.03f, .05f) == -1 && Paw(.52f, .06f) == 1 && Paw(.98f, .11f) == -1 &&
                Paw(.07f, .02f) == 0 && Paw(.03f, .45f) == 0, "Only crossed planted-paw markers can sound.");

            var hazard = typeof(HeathFangAudio).GetMethod("CanPlayHazard", flags);
            bool Cue(int previous, int next) => (bool)hazard.Invoke(null, new object[] { previous, next, 1f / 60, .31f });
            Require(Cue(int.MinValue, 120) && !Cue(120, 119) && !Cue(120, 120) && !Cue(120, 137) && Cue(120, 139),
                "Hazard audio must ignore rewinds, duplicate ticks, and dense consecutive impacts.");

            var attack = typeof(HeathFangAudio).GetMethod("AttackClip", BindingFlags.NonPublic | BindingFlags.Instance);
            AudioClip Strike(BossPattern pattern, int step = 0) => (AudioClip)attack.Invoke(beast, new object[] { pattern, step });
            Require(Strike(BossPattern.Bite).name == "Bite" && Strike(BossPattern.Bite, 2).name == "Claw" &&
                Strike(BossPattern.SavageRend, 2).name == "Claw" && Strike(BossPattern.Charge).name == "Charge" &&
                Strike(BossPattern.Leap).name == "Landing" && Strike(BossPattern.Tail).name == "Tail" &&
                Strike(BossPattern.PackCall).name == "Howl" && Strike(BossPattern.Thorns).name == "Cast" &&
                Strike(BossPattern.TrappingRoots).name == "Cast" && Strike(BossPattern.QuillRain) == null &&
                Strike(BossPattern.PredatorStalk) == null,
                "Primary attack releases must match the visual strike. Quill flight and stalking have their own timing.");

            var select = typeof(EncounterAudio).GetMethod("SelectTrack", flags);
            string Track(AttemptPhase phase, int bossPhase, bool beforeCue) =>
                select.Invoke(null, new object[] { phase, bossPhase, beforeCue }).ToString();
            Require(Track(AttemptPhase.Combat, 1, false) == "PhaseOne" && Track(AttemptPhase.Combat, 2, true) == "PhaseOne" &&
                Track(AttemptPhase.Combat, 2, false) == "PhaseTwo" && Track(AttemptPhase.Victory, 2, false) == "Victory" &&
                Track(AttemptPhase.Defeat, 2, false) == "Defeat" && Track(AttemptPhase.Abandoned, 2, false) == "Stopped",
                "The phase cue and confirmed result must control the score.");
        }

        private static void CheckArena()
        {
            var scene = EditorSceneManager.OpenPreviewScene(BeastSetup.ArenaPath);
            try
            {
                var root = scene.GetRootGameObjects().Single(item => item.name == BeastSetup.ArenaAudioName);
                var emitters = root.GetComponentsInChildren<AudioSource>();
                Require(emitters.Length == 4 && emitters.Count(source => source.spatialBlend == 1) == 3 &&
                    emitters.Count(source => source.spatialBlend == 0) == 1 && root.GetComponentInChildren<AudioListener>() == null,
                    "Heath needs one wind bed and three positioned emitters on the existing listener.");
                foreach (var source in emitters)
                {
                    Require(source.loop && source.playOnAwake && source.priority > 128 && source.volume < .4f &&
                        source.outputAudioMixerGroup == BeastSetup.AudioGroup("Ambience") &&
                        source.TryGetComponent<SessionAudioVolume>(out var volume) && !volume.IsMusic &&
                        source.rolloffMode == AudioRolloffMode.Linear && source.maxDistance > source.minDistance,
                        "Incorrect Heath ambience routing or range: " + source.name);
                    bool local = source.spatialBlend == 1;
                    CheckClip(source.clip, local ? "Ambience/HeathFang/HeathThicket.wav" : "Ambience/HeathFang/HeathWind.wav",
                        local ? 1 : 2, AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static AudioClip Shared(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(BeastSetup.AudioRoot + path);

        private static T Reference<T>(Component component, string field) where T : UnityEngine.Object
        {
            using var serialized = new SerializedObject(component);
            var reference = serialized.FindProperty(field)?.objectReferenceValue as T;
            Require(reference != null, "Missing Heath audio binding: " + field);
            return reference;
        }

        private static void CheckClip(AudioClip clip, string path, int channels, AudioClipLoadType load, AudioCompressionFormat format)
        {
            Require(clip != null && AssetDatabase.GetAssetPath(clip) == BeastSetup.AudioRoot + path && clip.channels == channels &&
                clip.frequency == 48000 && clip.loadType == load && clip.length > .25f, "Invalid Heath clip: " + path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(BeastSetup.AudioRoot + path);
            var settings = importer.defaultSampleSettings;
            Require(settings.compressionFormat == format && settings.preloadAudioData == (load != AudioClipLoadType.Streaming),
                "Wrong import settings: " + path);
        }

        private static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }
    }
}
