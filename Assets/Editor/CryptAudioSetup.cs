using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class CryptAudioSetup
    {
        internal const string ArenaPath = "Assets/00_Scenes/Arenas/Crypt.unity";
        internal const string ArenaAudioName = "Crypt Arena Audio";
        internal const string SharedEffects = "Assets/06_Audio/SFX/AshGuardian/Encounter/";
        internal const string SharedResults = "Assets/06_Audio/Music/AshGuardian/";
        internal static readonly string[] CueNames = Enum.GetNames(typeof(CryptAudio.Cue))
            .Where(name => name != nameof(CryptAudio.Cue.Count)).ToArray();

        [MenuItem("Contract Slayers/Audio/Configure Crypt Executioner")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Crypt audio setup requires Edit Mode.");
            var scene = SceneManager.GetSceneByPath(ArenaPath);
            Require(!scene.isLoaded || !scene.isDirty, "Save the open Crypt scene before configuring its audio.");
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var nodes = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
                var chains = Landmark("CryptHangingChains");
                var stone = Landmark("Sarcophagus0");
                var reliquary = Landmark("Reliquary of the Last Vigil");
                var wind = Import("Ambience", "CryptDraft", AudioClipLoadType.CompressedInMemory, 2);
                var chainBed = Import("Ambience", "CryptChains", AudioClipLoadType.CompressedInMemory, 1);
                var seep = Import("Ambience", "CryptSeep", AudioClipLoadType.CompressedInMemory, 1);
                var bell = Import("Ambience", "CryptBell", AudioClipLoadType.CompressedInMemory, 1);
                ConfigureBoss();
                var audio = roots.SingleOrDefault(root => root.name == ArenaAudioName);
                if (audio == null)
                {
                    audio = new GameObject(ArenaAudioName);
                    SceneManager.MoveGameObjectToScene(audio, scene);
                }
                var ambience = BeastSetup.AudioGroup("Ambience");
                Require(ambience != null, "Missing Ambience mixer group.");
                AddEmitter(audio, "Crypt draft", wind, Vector3.zero, false, .20f, 26, ambience);
                AddEmitter(audio, "Hanging chains", chainBed, chains.position, true, .27f, 19, ambience);
                AddEmitter(audio, "Stone seep", seep, stone.position + Vector3.up * .5f, true, .25f, 13, ambience);
                AddEmitter(audio, "Reliquary bell", bell, reliquary.position + Vector3.up * 1.5f, true, .23f, 23, ambience);
                Require(EditorSceneManager.SaveScene(scene), "Could not save the Crypt ambience.");

                Transform Landmark(string name) => nodes.Single(node => node.name == name);
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            Debug.Log("Crypt Executioner score, combat cues and arena ambience configured in Edit Mode.");
        }

        private static void ConfigureBoss()
        {
            var phaseOne = Import("Music", "PhaseOne", AudioClipLoadType.Streaming, 2);
            var phaseTwo = Import("Music", "PhaseTwo", AudioClipLoadType.Streaming, 2);
            var clips = CueNames.Select(name => Import("SFX", name, AudioClipLoadType.DecompressOnLoad, 1)).ToArray();
            var flight = Import("SFX", "SoulFlight", AudioClipLoadType.CompressedInMemory, 1);
            var victory = Load(SharedResults + "Victory.wav");
            var defeat = Load(SharedResults + "Defeat.wav");
            var armor = Load(SharedEffects + "ArmorHit.wav");
            var posture = Load(SharedEffects + "PostureBreak.wav");
            var parryTell = Load(SharedEffects + "ParryTell.wav");
            var parryImpact = Load(SharedEffects + "ParryImpact.wav");
            var shield = Load(SharedEffects + "ShieldImpact.wav");
            var combat = BeastSetup.AudioGroup("Combat");
            var warnings = BeastSetup.AudioGroup("Telegraphs");
            var music = BeastSetup.AudioGroup("Music");
            Require(combat != null && warnings != null && music != null, "Missing encounter mixer groups.");

            var root = PrefabUtility.LoadPrefabContents(FinalBossSetup.ExecutionerPrefab);
            try
            {
                Require(root.TryGetComponent(out CryptMarkers marks) && marks.IsConfigured, "Missing Crypt presentation on the boss.");
                if (!root.TryGetComponent(out EncounterAudio output)) output = root.AddComponent<EncounterAudio>();
                if (!root.TryGetComponent(out CryptAudio executioner)) executioner = root.AddComponent<CryptAudio>();
                if (root.TryGetComponent<AshGuardianAudio>(out var inheritedAudio))
                    UnityEngine.Object.DestroyImmediate(inheritedAudio);
                TrialSetup.Set(output, "effects", combat);
                TrialSetup.Set(output, "warnings", warnings);
                TrialSetup.Set(output, "music", music);
                TrialSetup.Set(output, "phaseOne", phaseOne);
                TrialSetup.Set(output, "phaseTwo", phaseTwo);
                TrialSetup.Set(output, "victory", victory);
                TrialSetup.Set(output, "defeat", defeat);
                TrialSetup.Set(executioner, "armorHit", armor);
                TrialSetup.Set(executioner, "postureBreak", posture);
                TrialSetup.Set(executioner, "parryTell", parryTell);
                TrialSetup.Set(executioner, "parryImpact", parryImpact);
                TrialSetup.Set(executioner, "shieldImpact", shield);
                TrialSetup.Set(executioner, "soulFlight", flight);
                var settings = new SerializedObject(executioner);
                var cues = settings.FindProperty("cues");
                cues.arraySize = clips.Length;
                for (int i = 0; i < clips.Length; i++) cues.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
                settings.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, FinalBossSetup.ExecutionerPrefab, out bool saved);
                Require(saved, "Could not save the Executioner's audio bindings.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AddEmitter(GameObject root, string name, AudioClip clip, Vector3 point, bool spatial,
            float volume, float distance, UnityEngine.Audio.AudioMixerGroup group)
        {
            var emitter = root.transform.Find(name);
            if (emitter == null)
            {
                emitter = new GameObject(name).transform;
                SceneManager.MoveGameObjectToScene(emitter.gameObject, root.scene);
                emitter.SetParent(root.transform, false);
            }
            emitter.position = point;
            if (!emitter.TryGetComponent(out AudioSource source)) source = emitter.gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.outputAudioMixerGroup = group;
            source.spatialBlend = spatial ? 1 : 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2.8f;
            source.maxDistance = distance;
            source.dopplerLevel = 0;
            source.priority = 190;
            source.volume = volume;
            source.loop = true;
            source.playOnAwake = false;
            if (!emitter.TryGetComponent(out SessionAudioVolume gain)) gain = emitter.gameObject.AddComponent<SessionAudioVolume>();
            gain.IsMusic = false;
            gain.EncounterAmbience = true;
        }

        internal static string ClipPath(string type, string name) => $"Assets/06_Audio/{type}/CryptExecutioner/{name}.wav";

        private static AudioClip Import(string type, string name, AudioClipLoadType load, int channels)
        {
            string path = ClipPath(type, name);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            Require(importer != null, "Missing Crypt audio importer: " + path);
            var settings = importer.defaultSampleSettings;
            var format = load == AudioClipLoadType.DecompressOnLoad ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
            bool streaming = load == AudioClipLoadType.Streaming;
            float quality = streaming ? .9f : .8f;
            if (settings.loadType != load || settings.compressionFormat != format || !Mathf.Approximately(settings.quality, quality) ||
                settings.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate || settings.preloadAudioData == streaming ||
                importer.loadInBackground != streaming || importer.forceToMono)
            {
                settings.loadType = load;
                settings.compressionFormat = format;
                settings.quality = quality;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                settings.preloadAudioData = !streaming;
                importer.defaultSampleSettings = settings;
                importer.loadInBackground = streaming;
                importer.forceToMono = false;
                importer.SaveAndReimport();
            }
            var clip = Load(path);
            Require(clip.channels == channels && clip.frequency == 48000, "Invalid Crypt audio format: " + path);
            return clip;
        }

        private static AudioClip Load(string path) => CryptCombatSetup.Load<AudioClip>(path);

        internal static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
