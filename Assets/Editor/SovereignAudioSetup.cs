using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ContractSlayers.Editor
{
    public static class SovereignAudioSetup
    {
        internal const string ArenaPath = "Assets/00_Scenes/Arenas/RuinThrone.unity";
        internal const string ArenaAudioName = "Ruin Throne Audio";
        internal const string PresentationPath = "Assets/09_Data/EncounterPresentation.asset";
        internal const string ShieldPath = "Assets/06_Audio/SFX/AshGuardian/Encounter/ShieldImpact.wav";
        internal static readonly SovereignAudio.Cue[] Cues = Enum.GetValues(typeof(SovereignAudio.Cue))
            .Cast<SovereignAudio.Cue>().Where(cue => cue != SovereignAudio.Cue.Count).ToArray();

        [MenuItem("Contract Slayers/Audio/Configure Ruin Sovereign")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Ruin Sovereign audio requires Edit Mode.");
            var scene = SceneManager.GetSceneByPath(ArenaPath);
            Require(!scene.isLoaded || !scene.isDirty, "Save the open RuinThrone scene before configuring its audio.");
            var clips = Cues.Select(cue => Takes(cue.ToString())).ToArray();
            var score = new[] { "PhaseOne", "PhaseTwo", "PhaseThree", "Victory" }
                .Select(name => Import("Music", name, AudioClipLoadType.Streaming, 2)).ToArray();
            var vortex = Import("SFX", "VortexLoop", AudioClipLoadType.CompressedInMemory, 1);
            var pillar = Import("SFX", "PillarLoop", AudioClipLoadType.CompressedInMemory, 1);
            var wind = Import("Ambience", "ThroneWind", AudioClipLoadType.CompressedInMemory, 2);
            var stone = Import("Ambience", "RoyalStone", AudioClipLoadType.CompressedInMemory, 1);
            var corruption = Import("Ambience", "CorruptionBed", AudioClipLoadType.CompressedInMemory, 1);
            foreach (var name in new[] { "Combat", "Telegraphs", "Music", "Ambience" })
                Require(BeastSetup.AudioGroup(name) != null, "Missing Encounter mixer group: " + name);

            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
            try
            {
                ConfigureArena(scene, wind, stone, corruption);
                ConfigurePrefab(clips, score, vortex, pillar);
                var presentation = AssetDatabase.LoadAssetAtPath<EncounterPresentationSettings>(PresentationPath);
                Require(presentation != null && presentation.Bosses.Length >= 5, "Missing final boss introduction.");
                presentation.Bosses[4].Boss = "Soberano de la Ruina";
                EditorUtility.SetDirty(presentation);
                Require(EditorSceneManager.SaveScene(scene), "Could not save Ruin Throne audio emitters.");
                AssetDatabase.SaveAssetIfDirty(presentation);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            Debug.Log("Ruin Sovereign audio bound to the encounter prefab and RuinThrone.");
        }

        private static void ConfigurePrefab(AudioClip[][] clips, AudioClip[] score, AudioClip vortex, AudioClip pillar)
        {
            var defeat = Load(MonolithAudioSetup.DefeatPath);
            var shield = Load(ShieldPath);
            string path = FinalBossSetup.SovereignPrefab;
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Require(prefab.GetComponent<SovereignIndicators>() != null, "Missing final boss indicators.");
                if (!prefab.TryGetComponent(out EncounterAudio output)) output = prefab.AddComponent<EncounterAudio>();
                if (!prefab.TryGetComponent(out SovereignAudio sovereign)) sovereign = prefab.AddComponent<SovereignAudio>();
                TrialSetup.Set(output, "effects", BeastSetup.AudioGroup("Combat"));
                TrialSetup.Set(output, "warnings", BeastSetup.AudioGroup("Telegraphs"));
                TrialSetup.Set(output, "music", BeastSetup.AudioGroup("Music"));
                TrialSetup.Set(output, "phaseOne", score[0]);
                TrialSetup.Set(output, "phaseTwo", score[1]);
                TrialSetup.Set(output, "phaseThree", score[2]);
                TrialSetup.Set(output, "victory", score[3]);
                TrialSetup.Set(output, "defeat", defeat);
                TrialSetup.Set(sovereign, "vortexLoop", vortex);
                TrialSetup.Set(sovereign, "pillarLoop", pillar);
                TrialSetup.Set(sovereign, "shieldImpact", shield);
                var serialized = new SerializedObject(sovereign);
                var cues = serialized.FindProperty("cues");
                cues.arraySize = clips.Length;
                for (int i = 0; i < clips.Length; i++)
                {
                    var takes = cues.GetArrayElementAtIndex(i).FindPropertyRelative("Clips");
                    takes.arraySize = clips[i].Length;
                    for (int j = 0; j < takes.arraySize; j++) takes.GetArrayElementAtIndex(j).objectReferenceValue = clips[i][j];
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (prefab.TryGetComponent(out SessionAudioVolume oldVolume)) Object.DestroyImmediate(oldVolume);
                if (prefab.TryGetComponent(out AudioSource oldSource)) Object.DestroyImmediate(oldSource);
                PrefabUtility.RemoveUnusedOverrides(new[] { prefab }, InteractionMode.AutomatedAction);
                PrefabUtility.SaveAsPrefabAsset(prefab, path, out bool saved);
                Require(saved, "Could not save Ruin Sovereign audio bindings.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        private static void ConfigureArena(Scene scene, AudioClip wind, AudioClip stone, AudioClip corruption)
        {
            var roots = scene.GetRootGameObjects();
            var nodes = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            Vector3 west = Position("West broken crown pier 1");
            Vector3 east = Position("East broken crown pier 1");
            Vector3 fissureWest = Position("Royal Fracture 1");
            Vector3 fissureEast = Position("Royal Fracture 9");
            var audio = roots.SingleOrDefault(root => root.name == ArenaAudioName);
            if (audio == null)
            {
                audio = new GameObject(ArenaAudioName);
                SceneManager.MoveGameObjectToScene(audio, scene);
            }

            var bus = BeastSetup.AudioGroup("Ambience");
            Emitter("Court wind", wind, Vector3.zero, false, .31f, 1, 25, .06f);
            Emitter("West broken pier", stone, west + Vector3.up * 1.3f, true, .31f, .94f, 23, .12f);
            Emitter("East broken pier", stone, east + Vector3.up * 1.3f, true, .28f, 1.07f, 23, .12f);
            Emitter("West corruption fissure", corruption, fissureWest + Vector3.up * .20f, true, .27f, .94f, 17, .25f);
            Emitter("East corruption fissure", corruption, fissureEast + Vector3.up * .20f, true, .26f, 1.09f, 17, .25f);

            Vector3 Position(string name)
            {
                var node = nodes.SingleOrDefault(item => item.name == name);
                Require(node != null, "Missing Ruin Throne audio landmark: " + name);
                return node.position;
            }

            void Emitter(string name, AudioClip clip, Vector3 point, bool spatial, float gain, float pitch, float distance, float phaseBoost)
            {
                var emitter = audio.transform.Find(name);
                if (emitter == null)
                {
                    emitter = new GameObject(name).transform;
                    SceneManager.MoveGameObjectToScene(emitter.gameObject, scene);
                    emitter.SetParent(audio.transform, false);
                }
                emitter.position = point;
                if (!emitter.TryGetComponent(out AudioSource source)) source = emitter.gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                source.outputAudioMixerGroup = bus;
                source.spatialBlend = spatial ? 1 : 0;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 3;
                source.maxDistance = distance;
                source.dopplerLevel = 0;
                source.priority = 195;
                source.volume = gain;
                source.pitch = pitch;
                source.loop = true;
                source.playOnAwake = false;
                if (!emitter.TryGetComponent(out SessionAudioVolume volume)) volume = emitter.gameObject.AddComponent<SessionAudioVolume>();
                volume.IsMusic = false;
                volume.EncounterAmbience = true;
                volume.AmbiencePhaseBoost = phaseBoost;
            }
        }

        internal static string ClipPath(string folder, string name) => $"Assets/06_Audio/{folder}/RuinSovereign/{name}.wav";

        private static AudioClip[] Takes(string name)
        {
            var clips = new List<AudioClip>(2) { Import("SFX", name, AudioClipLoadType.DecompressOnLoad, 1) };
            if (AssetImporter.GetAtPath(ClipPath("SFX", name + "Alt")) != null)
                clips.Add(Import("SFX", name + "Alt", AudioClipLoadType.DecompressOnLoad, 1));
            return clips.ToArray();
        }

        private static AudioClip Import(string folder, string name, AudioClipLoadType load, int channels)
        {
            string path = ClipPath(folder, name);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            Require(importer != null, "Missing Ruin Sovereign audio importer: " + path);
            var settings = importer.defaultSampleSettings;
            bool streaming = load == AudioClipLoadType.Streaming;
            bool mono = channels == 1;
            var format = load == AudioClipLoadType.DecompressOnLoad ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
            float quality = streaming ? .92f : .83f;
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
