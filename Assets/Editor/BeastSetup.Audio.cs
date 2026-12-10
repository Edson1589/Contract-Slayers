using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static partial class BeastSetup
    {
        internal const string AudioRoot = "Assets/06_Audio/";
        internal const string ArenaAudioName = "Heath Arena Audio";
        internal static readonly string[] EffectsClips =
        {
            "Entrance", "Fury", "Collapse", "Breath", "Pawstep", "Windup", "Stalk", "Bite", "Claw", "Tail", "Charge",
            "Launch", "Landing", "Cast", "Howl", "Thorn", "QuillLaunch", "QuillHit", "Roots", "PacklingForm",
            "PacklingBite", "Crash", "Posture", "Hit"
        };

        [MenuItem("Contract Slayers/Audio/Configure Heath Fang")]
        public static void ApplyAudio()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Heath audio setup requires Edit Mode.");
            var scene = SceneManager.GetSceneByPath(ArenaPath);
            Require(!scene.isLoaded || !scene.isDirty, "Save the open Heath scene before configuring its audio.");

            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                ConfigureBossAudio(prefab);
                if (prefab.TryGetComponent<SessionAudioVolume>(out var legacyVolume)) Object.DestroyImmediate(legacyVolume);
                if (prefab.TryGetComponent<AudioSource>(out var legacySource)) Object.DestroyImmediate(legacySource);
                PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath, out bool saved);
                Require(saved, "Could not save the Heath Fang audio bindings.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
            try
            {
                ConfigureArenaAudio(scene);
                Require(EditorSceneManager.SaveScene(scene), "Could not save the Heath arena audio.");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            Debug.Log("Heath Fang audio bindings and arena emitters saved.");
        }

        private static void ConfigureBossAudio(GameObject root)
        {
            if (!root.TryGetComponent(out EncounterAudio audio)) audio = root.AddComponent<EncounterAudio>();
            if (!root.TryGetComponent(out HeathFangAudio beast)) beast = root.AddComponent<HeathFangAudio>();
            TrialSetup.Set(audio, "effects", AudioGroup("Combat"));
            TrialSetup.Set(audio, "warnings", AudioGroup("Telegraphs"));
            TrialSetup.Set(audio, "music", AudioGroup("Music"));
            TrialSetup.Set(audio, "phaseOne", ImportAudio("Music", "PhaseOne", AudioClipLoadType.Streaming));
            TrialSetup.Set(audio, "phaseTwo", ImportAudio("Music", "PhaseTwo", AudioClipLoadType.Streaming));
            TrialSetup.Set(audio, "victory", SharedAudio("Music/AshGuardian/Victory.wav"));
            TrialSetup.Set(audio, "defeat", SharedAudio("Music/AshGuardian/Defeat.wav"));
            foreach (string name in EffectsClips)
                TrialSetup.Set(beast, char.ToLowerInvariant(name[0]) + name.Substring(1),
                    ImportAudio("SFX", name, AudioClipLoadType.DecompressOnLoad));
            TrialSetup.Set(beast, "parryImpact", SharedAudio("SFX/AshGuardian/Encounter/ParryImpact.wav"));
            TrialSetup.Set(beast, "shieldImpact", SharedAudio("SFX/AshGuardian/Encounter/ShieldImpact.wav"));
        }

        private static void ConfigureArenaAudio(Scene scene)
        {
            var wind = ImportAudio("Ambience", "HeathWind", AudioClipLoadType.CompressedInMemory);
            var thicket = ImportAudio("Ambience", "HeathThicket", AudioClipLoadType.CompressedInMemory);
            var bus = AudioGroup("Ambience");
            var roots = scene.GetRootGameObjects();
            var plants = roots.SelectMany(item => item.GetComponentsInChildren<Transform>(true)).ToArray();
            var root = roots.SingleOrDefault(item => item.name == ArenaAudioName);
            if (root == null)
            {
                root = new GameObject(ArenaAudioName);
                SceneManager.MoveGameObjectToScene(root, scene);
            }

            AddEmitter("Canopy Wind", wind, Vector3.zero, 0, .36f, 1);
            var west = plants.FirstOrDefault(item => item.name == "Old West Yew");
            var east = plants.FirstOrDefault(item => item.name == "East Moss Yew");
            var den = plants.FirstOrDefault(item => item.name == "Yew of the Fang Den");
            AddEmitter("West Yew Rustle", thicket, west != null ? west.position : new Vector3(-15, 0, -7), 1, .32f, .94f);
            AddEmitter("East Yew Rustle", thicket, east != null ? east.position : new Vector3(16, 0, 1), 1, .27f, 1.08f);
            AddEmitter("Den Wildlife", thicket, den != null ? den.position : new Vector3(0, 0, 16), 1, .24f, .84f);

            void AddEmitter(string label, AudioClip clip, Vector3 point, float spatial, float gain, float pitch)
            {
                var emitter = root.transform.Find(label);
                if (emitter == null)
                {
                    var child = new GameObject(label);
                    SceneManager.MoveGameObjectToScene(child, scene);
                    emitter = child.transform;
                    emitter.SetParent(root.transform, false);
                }
                emitter.position = point + Vector3.up * spatial;
                if (!emitter.TryGetComponent(out AudioSource source)) source = emitter.gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                source.outputAudioMixerGroup = bus;
                source.spatialBlend = spatial;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 3;
                source.maxDistance = 23;
                source.dopplerLevel = 0;
                source.priority = 192;
                source.volume = gain;
                source.pitch = pitch;
                source.loop = source.playOnAwake = true;
                if (!emitter.TryGetComponent(out SessionAudioVolume volume)) volume = emitter.gameObject.AddComponent<SessionAudioVolume>();
                volume.IsMusic = false;
            }
        }

        internal static AudioMixerGroup AudioGroup(string name) => AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioRoot + "Encounter.mixer")
            .FindMatchingGroups(name).Single(group => group.name == name);

        private static AudioClip SharedAudio(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + path);
            Require(clip != null, "Missing encounter audio: " + path);
            return clip;
        }

        private static AudioClip ImportAudio(string folder, string name, AudioClipLoadType load)
        {
            string path = $"{folder}/HeathFang/{name}.wav";
            var importer = AssetImporter.GetAtPath(AudioRoot + path) as AudioImporter;
            Require(importer != null, "Import the generated Heath audio: " + path);
            var settings = importer.defaultSampleSettings;
            bool streaming = load == AudioClipLoadType.Streaming;
            var format = load == AudioClipLoadType.DecompressOnLoad ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
            float quality = streaming ? .86f : .78f;
            if (settings.loadType == load && settings.compressionFormat == format && Mathf.Approximately(settings.quality, quality) &&
                settings.sampleRateSetting == AudioSampleRateSetting.PreserveSampleRate && settings.preloadAudioData == !streaming &&
                importer.loadInBackground == streaming) return SharedAudio(path);

            settings.loadType = load;
            settings.compressionFormat = format;
            settings.quality = quality;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = !streaming;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = streaming;
            importer.SaveAndReimport();
            return SharedAudio(path);
        }
    }
}
