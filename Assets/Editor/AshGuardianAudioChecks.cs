using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace ContractSlayers.Editor
{
    public static class AshGuardianAudioChecks
    {
        [MenuItem("Contract Slayers/Validate Ash Guardian Audio (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Audio checks require Edit Mode.");
            CheckTimeline();

            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/06_Audio/Encounter.mixer");
            var output = AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.PrefabPath);
            Check(mixer != null && output != null, "Missing encounter mixer or boss prefab.");
            var score = output.GetComponent<EncounterAudio>();
            var guardian = output.GetComponent<AshGuardianAudio>();
            Check(score != null && guardian != null && score.enabled && guardian.enabled, "Missing boss audio presentation.");
            Check(Reference<AudioMixerGroup>(score, "effects") == Group(mixer, "Combat") &&
                Reference<AudioMixerGroup>(score, "warnings") == Group(mixer, "Telegraphs") &&
                Reference<AudioMixerGroup>(score, "music") == Group(mixer, "Music"), "Incorrect encounter routing.");
            Check(Reference<Transform>(guardian, "leftFoot").name == "Left_Foot" &&
                Reference<Transform>(guardian, "rightFoot").name == "Right_Foot", "Footfalls need the authored foot bones.");

            string[] effects = { "armoredStep", "weaponReady", "parryTell", "heavyTell", "fireTell", "lightCut", "heavyCut",
                "thrustRelease", "stoneSlam", "burningRush", "ashWave", "column", "blast", "trailIgnite", "armorHit",
                "parryImpact", "shieldImpact", "postureBreak", "ignition", "entrance", "collapse" };
            var cues = effects.Select(name => Reference<AudioClip>(guardian, name)).ToArray();
            Check(cues.Distinct().Count() == effects.Length, "Each authored effect needs its own clip binding.");
            foreach (var cue in cues) CheckClip(cue, 1, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.PCM);

            var phaseOne = Reference<AudioClip>(score, "phaseOne");
            var phaseTwo = Reference<AudioClip>(score, "phaseTwo");
            foreach (var phase in new[] { phaseOne, phaseTwo })
            {
                CheckClip(phase, 2, AudioClipLoadType.Streaming, AudioCompressionFormat.Vorbis);
                Check(phase.length > 30, "The combat loop must carry a full musical phrase.");
            }
            Check(phaseOne != phaseTwo, "Phase two needs a distinct loop.");
            var victory = Reference<AudioClip>(score, "victory");
            var defeat = Reference<AudioClip>(score, "defeat");
            var presentation = AssetDatabase.LoadAssetAtPath<EncounterPresentationSettings>("Assets/09_Data/EncounterPresentation.asset");
            foreach (var stinger in new[] { victory, defeat })
                CheckClip(stinger, 2, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.Vorbis);
            Check(victory.length + .1f <= presentation.Victory.Seconds && defeat.length + .1f <= presentation.Defeat.Seconds,
                "Result stingers must fit the presentation window, including DSP scheduling.");
            var systems = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefabs/UI/ExpeditionSystems.prefab");
            var refuge = systems.GetComponentInChildren<ExpeditionScore>(true).GetComponent<AudioSource>();
            Check(refuge.loop && !refuge.playOnAwake && refuge.outputAudioMixerGroup == Group(mixer, "Music"),
                "The persistent refuge loop must use the music volume handoff.");

            var arena = EditorSceneManager.OpenPreviewScene(ExpeditionSetup.ArenaPath);
            try
            {
                var root = arena.GetRootGameObjects().Single(obj => obj.name == "Ash Guardian Arena Audio");
                var emitters = root.GetComponentsInChildren<AudioSource>(true);
                Check(emitters.Length == 5 && emitters.All(s => s.loop && s.playOnAwake && s.priority > 128 &&
                    s.outputAudioMixerGroup == Group(mixer, "Ambience") && s.TryGetComponent<SessionAudioVolume>(out var volume) &&
                    !volume.IsMusic), "The courtyard needs five low-priority emitters on the effects volume.");
                foreach (var emitter in emitters)
                    CheckClip(emitter.clip, emitter.spatialBlend == 1 ? 1 : 2, AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis);
                Check(emitters.Count(s => s.spatialBlend == 1 && s.minDistance < s.maxDistance) == 4 &&
                    emitters.Count(s => s.spatialBlend == 0) == 1 && root.GetComponentInChildren<AudioListener>() == null,
                    "Four localized fires and one wind bed must share the existing player listener.");
            }
            finally { EditorSceneManager.ClosePreviewScene(arena); }
            Debug.Log("Ash Guardian audio checks passed: 27 clips, phase and result cues, mixer routing and arena emitters.");
        }

        private static void CheckTimeline()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var select = typeof(EncounterAudio).GetMethod("SelectTrack", flags);
            string Track(AttemptPhase stage, int phase = 1, bool beforeIgnition = false) =>
                select.Invoke(null, new object[] { stage, phase, beforeIgnition }).ToString();
            Check(Track(AttemptPhase.Preparation) == "Silent" && Track(AttemptPhase.Combat) == "PhaseOne" &&
                Track(AttemptPhase.Combat, 2, true) == "PhaseOne" && Track(AttemptPhase.Combat, 2) == "PhaseTwo" &&
                Track(AttemptPhase.Victory, 2) == "Victory" && Track(AttemptPhase.Defeat, 2) == "Defeat" &&
                Track(AttemptPhase.Abandoned, 2) == "Stopped", "The score must follow ignition and the confirmed encounter result.");
            var cross = typeof(AshGuardianAudio).GetMethod("CrossedContact", flags);
            bool Cross(float from, float travel, float phase) => (bool)cross.Invoke(null, new object[] { from, travel, phase });
            Check(Cross(.16f, .03f, .18f) && Cross(.96f, .23f, .18f) && Cross(.66f, .03f, .68f) &&
                !Cross(.18f, .03f, .18f) && !Cross(.96f, .13f, .18f), "Foot contacts must play once when the sampled stride crosses them.");
        }

        private static AudioMixerGroup Group(AudioMixer mixer, string name) => mixer.FindMatchingGroups(name).Single(group => group.name == name);

        private static T Reference<T>(Component component, string field) where T : UnityEngine.Object
        {
            using var serialized = new SerializedObject(component);
            var value = serialized.FindProperty(field)?.objectReferenceValue as T;
            Check(value != null, "Missing audio binding: " + field);
            return value;
        }

        private static void CheckClip(AudioClip clip, int channels, AudioClipLoadType load, AudioCompressionFormat format)
        {
            Check(clip != null && clip.channels == channels && clip.loadType == load && clip.length > .25f,
                "Invalid audio clip format: " + (clip == null ? "missing" : clip.name));
            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
            var settings = importer.defaultSampleSettings;
            Check(settings.compressionFormat == format && clip.frequency == 48000 &&
                settings.preloadAudioData == (load != AudioClipLoadType.Streaming), "Invalid import settings: " + clip.name);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
