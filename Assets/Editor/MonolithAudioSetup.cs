using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class MonolithAudioSetup
    {
        internal const string ArenaPath = "Assets/00_Scenes/Arenas/Ruins.unity";
        internal const string ArenaAudioName = "Monolith Arena Audio";
        internal const string BossPath = "Assets/02_Prefabs/Bosses/MonolithSentinel.prefab";
        internal const string AudioRoot = "Assets/06_Audio/";
        internal const string VictoryPath = AudioRoot + "Music/AshGuardian/Victory.wav";
        internal const string DefeatPath = AudioRoot + "Music/AshGuardian/Defeat.wav";
        private const string SharedSfx = AudioRoot + "SFX/AshGuardian/Encounter/";
        internal static readonly string[] EffectsClips =
        {
            "StoneStep", "StoneMotion", "ParryTell", "HeavyTell", "StoneSweep", "GraniteStrike", "GroundShock",
            "RockExtract", "RockRelease", "BoulderLanding", "StoneShatter", "PillarRise", "EarthFracture", "CoreCharge",
            "CoreBeam", "CorePulse", "StoneBind", "PhaseFracture", "StoneCollapse", "Awakening", "FragmentStep", "BossHit"
        };

        [MenuItem("Contract Slayers/Audio/Configure Monolith Sentinel")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Monolith audio setup requires Edit Mode.");
            var scene = SceneManager.GetSceneByPath(ArenaPath);
            Require(!scene.isLoaded || !scene.isDirty, "Save the open Ruins scene before configuring its audio.");

            var effects = EffectsClips.Select(name => Import("SFX", name, AudioClipLoadType.DecompressOnLoad, true)).ToArray();
            var phaseOne = Import("Music", "PhaseOne", AudioClipLoadType.Streaming, false);
            var phaseTwo = Import("Music", "PhaseTwo", AudioClipLoadType.Streaming, false);
            var wind = Import("Ambience", "SanctuaryWind", AudioClipLoadType.CompressedInMemory, false);
            var resonance = Import("Ambience", "ObeliskResonance", AudioClipLoadType.CompressedInMemory, true);
            var masonry = Import("Ambience", "Masonry", AudioClipLoadType.CompressedInMemory, true);
            var victory = Load(VictoryPath);
            var defeat = Load(DefeatPath);
            var parry = Load(SharedSfx + "ParryImpact.wav");
            var shield = Load(SharedSfx + "ShieldImpact.wav");

            var prefab = PrefabUtility.LoadPrefabContents(BossPath);
            try
            {
                if (!prefab.TryGetComponent(out EncounterAudio output)) output = prefab.AddComponent<EncounterAudio>();
                if (!prefab.TryGetComponent(out MonolithAudio sentinel)) sentinel = prefab.AddComponent<MonolithAudio>();
                TrialSetup.Set(output, "effects", BeastSetup.AudioGroup("Combat"));
                TrialSetup.Set(output, "warnings", BeastSetup.AudioGroup("Telegraphs"));
                TrialSetup.Set(output, "music", BeastSetup.AudioGroup("Music"));
                TrialSetup.Set(output, "phaseOne", phaseOne);
                TrialSetup.Set(output, "phaseTwo", phaseTwo);
                TrialSetup.Set(output, "victory", victory);
                TrialSetup.Set(output, "defeat", defeat);
                for (int i = 0; i < EffectsClips.Length; i++)
                    TrialSetup.Set(sentinel, ClipField(EffectsClips[i]), effects[i]);
                TrialSetup.Set(sentinel, "parryImpact", parry);
                TrialSetup.Set(sentinel, "shieldImpact", shield);

                if (prefab.TryGetComponent<SessionAudioVolume>(out var legacyVolume)) UnityEngine.Object.DestroyImmediate(legacyVolume);
                if (prefab.TryGetComponent<AudioSource>(out var legacySource)) UnityEngine.Object.DestroyImmediate(legacySource);
                PrefabUtility.SaveAsPrefabAsset(prefab, BossPath, out bool saved);
                Require(saved, "Could not save the Sentinel's audio bindings.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
            try
            {
                ConfigureArena(scene, wind, resonance, masonry);
                Require(EditorSceneManager.SaveScene(scene), "Could not save Ruins audio.");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            Debug.Log("Monolith Sentinel audio bindings and Ruins emitters saved.");
        }

        private static void ConfigureArena(Scene scene, AudioClip wind, AudioClip resonance, AudioClip masonry)
        {
            var roots = scene.GetRootGameObjects();
            var landmarks = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            var obelisk = landmarks.SingleOrDefault(item => item.name == "Obelisk of Vows");
            var wardPillars = landmarks.Where(item => item.name == "ChiseledWardPillar").OrderBy(item => item.position.x).ToArray();
            Require(obelisk != null && wardPillars.Length >= 2, "Missing the Ruins obelisk or ward pillars.");
            var bus = BeastSetup.AudioGroup("Ambience");
            var audio = roots.SingleOrDefault(root => root.name == ArenaAudioName);
            if (audio == null)
            {
                audio = new GameObject(ArenaAudioName);
                SceneManager.MoveGameObjectToScene(audio, scene);
            }
            AddEmitter("Sanctuary wind", wind, Vector3.zero, false, .24f, 1, 24);
            AddEmitter("Obelisk resonance", resonance, obelisk.position + Vector3.up * 2.2f, true, .30f, 1, 25);
            AddEmitter("West ward masonry", masonry, wardPillars[0].position + Vector3.up * 1.3f, true, .25f, .91f, 18);
            AddEmitter("East ward masonry", masonry, wardPillars[^1].position + Vector3.up * 1.3f, true, .22f, 1.08f, 18);

            void AddEmitter(string label, AudioClip clip, Vector3 point, bool spatial, float gain, float pitch, float distance)
            {
                var emitter = audio.transform.Find(label);
                if (emitter == null)
                {
                    var child = new GameObject(label);
                    SceneManager.MoveGameObjectToScene(child, scene);
                    emitter = child.transform;
                    emitter.SetParent(audio.transform, false);
                }
                emitter.position = point;
                if (!emitter.TryGetComponent(out AudioSource source)) source = emitter.gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                source.outputAudioMixerGroup = bus;
                source.spatialBlend = spatial ? 1 : 0;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 3.5f;
                source.maxDistance = distance;
                source.dopplerLevel = 0;
                source.priority = 192;
                source.volume = gain;
                source.pitch = pitch;
                source.loop = true;
                source.playOnAwake = false;
                if (!emitter.TryGetComponent(out SessionAudioVolume volume)) volume = emitter.gameObject.AddComponent<SessionAudioVolume>();
                volume.IsMusic = false;
                volume.EncounterAmbience = true;
            }
        }

        internal static string ClipField(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);
        internal static string ClipPath(string folder, string name) => $"{AudioRoot}{folder}/MonolithSentinel/{name}.wav";

        private static AudioClip Import(string folder, string name, AudioClipLoadType load, bool mono)
        {
            string path = ClipPath(folder, name);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            Require(importer != null, "Missing Monolith audio importer: " + path);
            var settings = importer.defaultSampleSettings;
            bool streaming = load == AudioClipLoadType.Streaming;
            var format = load == AudioClipLoadType.DecompressOnLoad ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
            float quality = streaming ? .9f : .8f;
            if (settings.loadType != load || settings.compressionFormat != format || !Mathf.Approximately(settings.quality, quality) ||
                settings.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate || settings.preloadAudioData == streaming ||
                importer.loadInBackground != streaming || importer.forceToMono != mono)
            {
                settings.loadType = load;
                settings.compressionFormat = format;
                settings.quality = quality;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                settings.preloadAudioData = !streaming;
                importer.defaultSampleSettings = settings;
                importer.loadInBackground = streaming;
                importer.forceToMono = mono;
                importer.SaveAndReimport();
            }
            return Load(path);
        }

        private static AudioClip Load(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Require(clip != null, "Missing encounter audio: " + path);
            return clip;
        }

        internal static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
