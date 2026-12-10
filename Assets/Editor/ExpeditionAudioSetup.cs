using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class ExpeditionAudioSetup
    {
        internal const string Root = "Assets/06_Audio/";
        internal const string Music = "Music/Expedition/";
        internal const string Environment = "Ambience/Refuge/";
        internal const string Hunter = "SFX/Hunter/";
        internal const string Interface = "SFX/UI/Expedition/";
        internal const string HunterPrefab = "Assets/02_Prefabs/Player/Hunter.prefab";

        [MenuItem("Contract Slayers/Audio/Apply Expedition Audio")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Audio setup requires Edit Mode.");
            var refuge = SceneManager.GetSceneByPath(TrialSession.RefugeScenePath);
            if (refuge.isLoaded && refuge.isDirty)
                throw new InvalidOperationException("Save your open refuge changes before rebuilding its authored emitters.");

            var music = BeastSetup.AudioGroup("Music");
            var ui = BeastSetup.AudioGroup("Interface");
            var ambience = BeastSetup.AudioGroup("Ambience");
            var effects = BeastSetup.AudioGroup("Combat");
            var telegraphs = BeastSetup.AudioGroup("Telegraphs");
            ImportClips();
            EditPrefab(ExpeditionSetup.SystemsPath, ConfigureSystems);
            EditPrefab(HunterPrefab, ConfigureHunter);
            bool opened = !refuge.isLoaded;
            if (opened) refuge = EditorSceneManager.OpenScene(TrialSession.RefugeScenePath, OpenSceneMode.Additive);
            try
            {
                ConfigureRefuge(refuge);
                if (!EditorSceneManager.SaveScene(refuge)) throw new InvalidOperationException("Could not save refuge audio.");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(refuge, true);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Expedition audio imported and bound to the Hunter, menu and refuge.");

            void ConfigureSystems(GameObject root)
            {
                var existingSource = root.transform.Find("RefugeMusic").GetComponent<AudioSource>();
                if (existingSource.TryGetComponent<SessionAudioVolume>(out var oldGain))
                    UnityEngine.Object.DestroyImmediate(oldGain);
                if (!existingSource.TryGetComponent<ExpeditionScore>(out var score))
                    score = existingSource.gameObject.AddComponent<ExpeditionScore>();
                existingSource.outputAudioMixerGroup = music;
                existingSource.playOnAwake = false;
                existingSource.spatialBlend = 0;
                existingSource.bypassReverbZones = true;
                existingSource.dopplerLevel = 0;
                existingSource.priority = 52;
                existingSource.loop = true;
                existingSource.volume = 0;
                existingSource.clip = Clip(Music + "Refuge.ogg");
                TrialSetup.Set(score, "session", root.GetComponentInChildren<TrialSession>(true));
                var hud = root.GetComponentInChildren<ExpeditionHud>(true);
                TrialSetup.Set(score, "hud", hud);
                TrialSetup.Set(score, "menu", Clip(Music + "Menu.ogg"));
                TrialSetup.Set(score, "refuge", existingSource.clip);
                TrialSetup.Set(score, "unscoredArena", Clip("Music/GuildAmbience.wav"));
                TrialSetup.Set(score, "departure", Clip(Music + "Depart.wav"));
                TrialSetup.Set(score, "homecoming", Clip(Music + "Homecoming.wav"));
                TrialSetup.Set(score, "milestone", Clip(Music + "Milestone.wav"));

                var feedback = root.GetComponentInChildren<UiFeedback>(true);
                TrialSetup.Set(feedback, "score", score);
                UiFeedbackSetup.ConfigureAudio(feedback, ui);
                UiFeedbackSetup.ConfigureAmbienceVolume(hud);
            }

            void ConfigureHunter(GameObject root)
            {
                var visuals = root.GetComponentInChildren<HunterCombatVisuals>(true);
                if (!visuals.TryGetComponent<HunterAudio>(out var audio))
                    audio = visuals.gameObject.AddComponent<HunterAudio>();
                TrialSetup.Set(audio, "effects", effects);
                TrialSetup.Set(audio, "warnings", telegraphs);
                var data = new SerializedObject(audio);
                var cues = data.FindProperty("cues");
                cues.arraySize = (int)HunterSound.Count;
                for (int i = 0; i < cues.arraySize; i++)
                    SetClips(cues.GetArrayElementAtIndex(i).FindPropertyRelative("Clips"), Takes(Hunter + ((HunterSound)i)));
                data.ApplyModifiedPropertiesWithoutUndo();
                foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
                    if (source.outputAudioMixerGroup == null) source.outputAudioMixerGroup = effects;
            }

            void ConfigureRefuge(Scene scene)
            {
                var context = ExpeditionScene.RequireContext(scene);
                var objects = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
                Vector3 At(string name) => objects.First(t => t.name == name).position;
                var root = context.transform.Find("Audio Soundscape");
                if (root == null)
                {
                    var group = new GameObject("Audio Soundscape");
                    SceneManager.MoveGameObjectToScene(group, scene);
                    root = group.transform;
                    root.SetParent(context.transform, false);
                }
                if (!root.TryGetComponent<RefugeSoundscape>(out var soundscape))
                    soundscape = root.gameObject.AddComponent<RefugeSoundscape>();
                var emitters = new List<(AudioSource source, AudioClip[] cues, Vector2 timing)>();
                var north = At("North ironbound gate");
                var south = At("South ironbound gate");
                var hearth = At("Guild Hall Hearth");
                var forge = At("Forge Coals");
                var anvil = At("SmithAnvil");
                var bench = At("SmithWorkbench");
                var chandelier = At("Hall candle chandelier");
                if (!root.TryGetComponent<AudioReverbZone>(out var acoustics))
                    acoustics = root.gameObject.AddComponent<AudioReverbZone>();
                acoustics.reverbPreset = AudioReverbPreset.Stoneroom;
                acoustics.minDistance = 4;
                acoustics.maxDistance = 13.5f;
                Add("Hall resonance", chandelier + Vector3.down * 2.3f, "Interior", 4, 16, .19f);
                Add("North gate draft", north + Vector3.up * 2.2f, "Air", 1.6f, 13, .38f);
                Add("South gate draft", south + Vector3.up * 1.5f, "Air", 1.3f, 9, .27f, .92f);
                Add("Beyond the north gate", north + new Vector3(-1.8f, 2, 3.2f), "Trees", 1.2f, 13, .25f);
                Add("Distant ravens", north + new Vector3(3.8f, 3.1f, 4), "DistantNature", 1.2f, 17, .34f, 1, 19, 53);
                Add("Hearth embers", hearth + new Vector3(.5f, .85f, -.5f), "Embers", 1.7f, 9.5f, .64f);
                Add("Hall candles", chandelier, "Embers", 1.1f, 6.5f, .21f, 1.14f);
                Add("West sconce", At("Gate Sconce West"), "Embers", 1.2f, 6.2f, .23f, 1.06f);
                Add("East sconce", At("Gate Sconce East"), "Embers", 1.2f, 6.2f, .21f, 1.17f);
                Add("Forge coals", forge, "ForgeFire", 2.4f, 12.5f, .71f);
                Add("Hammer at the anvil", anvil + Vector3.up * .82f, "Anvil", 2, 13.5f, .51f, 1, 5, 14);
                Add("Tools at the workbench", bench + Vector3.up, "MetalHandling", 1.4f, 9, .49f, 1, 8, 21);
                Add("Blade sharpening", bench + new Vector3(.65f, .9f, .25f), "Whetstone", 1.35f, 8.5f, .32f, 1, 12, 28);
                Add("Timber above the training floor", context.TrainingFocus.position + new Vector3(1.7f, 3.2f, 0),
                    "WoodCreak", 2.2f, 11.9f, .43f, 1, 13, 32);
                var banners = objects.Where(t => t.name == "GuildBanner").ToArray();
                for (int i = 0; i < banners.Length; i++)
                    Add("Banner cloth " + (i + 1), banners[i].position, "Cloth", 1.15f, 9.6f, .33f, 1, 8, 27);

                var data = new SerializedObject(soundscape);
                var entries = data.FindProperty("emitters");
                entries.arraySize = emitters.Count;
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var item = entries.GetArrayElementAtIndex(i);
                    item.FindPropertyRelative("Source").objectReferenceValue = emitters[i].source;
                    item.FindPropertyRelative("Interval").vector2Value = emitters[i].timing;
                    SetClips(item.FindPropertyRelative("Cues").FindPropertyRelative("Clips"), emitters[i].cues);
                }
                data.ApplyModifiedPropertiesWithoutUndo();

                void Add(string name, Vector3 point, string cue, float near, float far, float gain,
                    float pitch = 1, float waitMin = 0, float waitMax = 0)
                {
                    var child = root.Find(name);
                    if (child == null)
                    {
                        child = new GameObject(name).transform;
                        child.SetParent(root, false);
                    }
                    child.position = point;
                    if (!child.TryGetComponent<AudioSource>(out var source)) source = child.gameObject.AddComponent<AudioSource>();
                    bool loop = waitMax <= 0;
                    source.outputAudioMixerGroup = ambience;
                    source.clip = loop ? Clip(Environment + cue + ".ogg") : null;
                    source.playOnAwake = false;
                    source.loop = loop;
                    source.spatialBlend = 1;
                    source.dopplerLevel = 0;
                    source.reverbZoneMix = .24f;
                    source.rolloffMode = AudioRolloffMode.Linear;
                    source.minDistance = near;
                    source.maxDistance = far;
                    source.volume = gain;
                    source.pitch = pitch;
                    source.priority = loop ? 194 : 170;
                    emitters.Add((source, loop ? Array.Empty<AudioClip>() : Takes(Environment + cue), new Vector2(waitMin, waitMax)));
                }
            }
        }

        private static void ImportClips()
        {
            var folders = new[] { Music, Environment, Hunter, Interface }.Select(folder => Root + folder.TrimEnd('/')).ToArray();
            foreach (string id in AssetDatabase.FindAssets("t:AudioClip", folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (path == Root + Hunter + "PerfectDodge.wav") continue;
                if (AssetImporter.GetAtPath(path) is not AudioImporter importer) continue;
                bool streaming = path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase);
                bool mono = !path.StartsWith(Root + Music, StringComparison.Ordinal);
                var settings = importer.defaultSampleSettings;
                var load = streaming ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                var format = streaming ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                if (importer.forceToMono == mono && importer.loadInBackground == streaming &&
                    settings.loadType == load && settings.compressionFormat == format &&
                    settings.preloadAudioData == !streaming && Mathf.Approximately(settings.quality, .88f)) continue;
                importer.forceToMono = mono;
                importer.loadInBackground = streaming;
                settings.loadType = load;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                settings.compressionFormat = format;
                settings.quality = .88f;
                settings.preloadAudioData = !streaming;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }

        private static void EditPrefab(string path, Action<GameObject> configure)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                configure(root);
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("Could not save " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        internal static AudioClip Clip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + path);
            return clip != null ? clip : throw new InvalidOperationException("Missing expedition audio: " + path);
        }

        internal static AudioClip[] Takes(string prefix)
        {
            var clips = new List<AudioClip> { Clip(prefix + ".wav") };
            for (int i = 2; i <= 4; i++)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + prefix + "_" + i + ".wav");
                if (clip != null) clips.Add(clip);
            }
            return clips.ToArray();
        }

        internal static void SetClips(SerializedProperty array, IReadOnlyList<AudioClip> clips)
        {
            array.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }
    }
}
