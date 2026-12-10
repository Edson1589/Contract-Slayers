using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ContractSlayers.Editor
{
    public static class ExpeditionAudioChecks
    {
        [MenuItem("Contract Slayers/Audio/Validate Expedition Audio (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Audio checks require Edit Mode.");
            CheckHunter();
            CheckSystems();
            CheckRefuge();
            CheckAudioOptions();
            CheckTravelSelection();
            Debug.Log("Expedition audio checks passed: Hunter variations and surfaces, score handoff, UI mixer, refuge emitters and audio preferences.");
        }

        private static void CheckHunter()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionAudioSetup.HunterPrefab);
            var visuals = root.GetComponentInChildren<HunterCombatVisuals>(true);
            var audio = visuals.GetComponent<HunterAudio>();
            var fields = new SerializedObject(audio);
            Require(fields.FindProperty("effects").objectReferenceValue == BeastSetup.AudioGroup("Combat") &&
                fields.FindProperty("warnings").objectReferenceValue == BeastSetup.AudioGroup("Telegraphs"), "Hunter buses are misconfigured.");
            var cues = fields.FindProperty("cues");
            Require(cues.arraySize == (int)HunterSound.Count, "Every Hunter cue must be bound.");
            for (int i = 0; i < cues.arraySize; i++)
            {
                var clips = cues.GetArrayElementAtIndex(i).FindPropertyRelative("Clips");
                Require(clips.arraySize >= 3, "Missing recorded takes for " + (HunterSound)i);
                for (int j = 0; j < clips.arraySize; j++) CheckClip(AsClip(clips.GetArrayElementAtIndex(j)), false);
            }
            Require(Map("Step", HunterVfxSurface.Grass) == HunterSound.StepGrass &&
                Map("Step", HunterVfxSurface.Wood) == HunterSound.StepWood &&
                Map("Step", HunterVfxSurface.Metal) == HunterSound.StepMetal &&
                Map("Step", HunterVfxSurface.Ash) == HunterSound.StepSoil &&
                Map("Contact", HunterVfxSurface.Flesh) == HunterSound.FleshHit &&
                Map("Contact", HunterVfxSurface.Stone) == HunterSound.StoneHit,
                "The physical surface must select the matching sound family.");

            var bank = typeof(HunterAudio).Assembly.GetType("ContractSlayers.SoundVariations");
            var choices = Activator.CreateInstance(bank, true);
            var takes = ExpeditionAudioSetup.Takes(ExpeditionAudioSetup.Hunter + "LightOne");
            bank.GetField("Clips").SetValue(choices, takes);
            var pick = bank.GetMethod("Pick", BindingFlags.Instance | BindingFlags.NonPublic);
            var args = new object[] { new System.Random(842), -1 };
            AudioClip last = null;
            for (int i = 0; i < 40; i++)
            {
                var next = (AudioClip)pick.Invoke(choices, args);
                Require(next != last && takes.Contains(next), "A multi-take cue may not repeat its previous take.");
                last = next;
            }

            static HunterSound Map(string method, HunterVfxSurface surface) =>
                (HunterSound)typeof(HunterAudio).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, new object[] { surface });
        }

        private static void CheckSystems()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var score = root.GetComponentInChildren<ExpeditionScore>(true);
            var feedback = root.GetComponentInChildren<UiFeedback>(true);
            Require(root.GetComponentsInChildren<AudioListener>(true).Length == 1, "Systems must own one listener.");
            var source = score.GetComponent<AudioSource>();
            Require(source.spatialBlend == 0 && source.loop && !source.playOnAwake &&
                source.outputAudioMixerGroup == BeastSetup.AudioGroup("Music"), "The score source must support the music handoff.");
            var tracks = new SerializedObject(score);
            var menu = AsClip(tracks.FindProperty("menu"));
            var refuge = AsClip(tracks.FindProperty("refuge"));
            Require(menu != refuge && menu.channels == 2 && refuge.channels == 2 && menu.length > 30 && refuge.length > 30,
                "The title and refuge need distinct stereo music loops.");
            CheckClip(menu, true);
            CheckClip(refuge, true);
            foreach (string cue in new[] { "departure", "homecoming", "milestone" })
            {
                var clip = AsClip(tracks.FindProperty(cue));
                CheckClip(clip, false);
                Require(clip.length <= 6, "Travel and milestone accents must be brief.");
            }

            var ui = new SerializedObject(feedback);
            Require(ui.FindProperty("score").objectReferenceValue == score, "The receipt must reach the score once.");
            var voices = ui.FindProperty("voices");
            Require(voices.arraySize == 3, "UI voices must be bounded.");
            for (int i = 0; i < voices.arraySize; i++)
            {
                var voice = (AudioSource)voices.GetArrayElementAtIndex(i).objectReferenceValue;
                Require(voice.spatialBlend == 0 && voice.bypassReverbZones &&
                    voice.outputAudioMixerGroup == BeastSetup.AudioGroup("Interface"), "UI voices must be local and isolated.");
            }
            var hud = root.GetComponentInChildren<ExpeditionHud>(true);
            var options = new SerializedObject(hud);
            var sliders = new[] { "master", "music", "effects", "interfaceVolume", "ambienceVolume" }
                .Select(field => (Slider)options.FindProperty(field).objectReferenceValue).ToArray();
            Require(sliders.Distinct().Count() == 5 && sliders.All(slider => slider != null && slider.minValue == 0 && slider.maxValue == 1),
                "Five independently bound audio controls are required.");
        }

        private static void CheckRefuge()
        {
            var scene = EditorSceneManager.OpenPreviewScene(TrialSession.RefugeScenePath);
            try
            {
                var context = ExpeditionScene.RequireContext(scene);
                var soundscape = context.GetComponentInChildren<RefugeSoundscape>();
                Require(soundscape != null && soundscape.GetComponent<AudioReverbZone>() != null, "The refuge needs an authored soundscape.");
                var field = new SerializedObject(soundscape).FindProperty("emitters");
                Require(field.arraySize >= 14, "The hall, forge and gates need distinct spatial emitters.");
                var unique = new System.Collections.Generic.HashSet<AudioSource>();
                int loops = 0, intermittent = 0;
                for (int i = 0; i < field.arraySize; i++)
                {
                    var row = field.GetArrayElementAtIndex(i);
                    var emitter = (AudioSource)row.FindPropertyRelative("Source").objectReferenceValue;
                    Require(emitter != null && unique.Add(emitter) && emitter.spatialBlend == 1 &&
                        emitter.minDistance > 0 && emitter.maxDistance > emitter.minDistance && !emitter.playOnAwake &&
                        emitter.outputAudioMixerGroup == BeastSetup.AudioGroup("Ambience"), "Invalid or duplicate refuge emitter.");
                    if (emitter.loop)
                    {
                        loops++;
                        CheckClip(emitter.clip, true);
                    }
                    else
                    {
                        intermittent++;
                        var interval = row.FindPropertyRelative("Interval").vector2Value;
                        var clips = row.FindPropertyRelative("Cues").FindPropertyRelative("Clips");
                        Require(interval.x > 0 && interval.y > interval.x && clips.arraySize >= 3,
                            "Incidental sounds require varied clips and quiet intervals.");
                    }
                }
                Require(loops >= 7 && intermittent >= 7, "Combine close ambience beds with intermittent details.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void CheckAudioOptions()
        {
            var fields = new[] { "MasterVolume", "MusicVolume", "EffectsVolume", "InterfaceVolume", "AmbienceVolume" };
            var keys = fields.Select(field => "ContractSlayers.Audio." + field).ToArray();
            var previous = keys.Select(key => PlayerPrefs.HasKey(key) ? (float?)PlayerPrefs.GetFloat(key) : null).ToArray();
            try
            {
                var original = new ExpeditionOptions
                {
                    MasterVolume = .37f, MusicVolume = .28f, EffectsVolume = .56f, InterfaceVolume = .68f, AmbienceVolume = .79f
                };
                typeof(ExpeditionOptions).GetMethod("StoreAudio", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(original, null);
                var revived = new ExpeditionOptions();
                typeof(ExpeditionOptions).GetMethod("LoadAudio", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(revived, null);
                foreach (string field in fields)
                    Require(Equals(typeof(ExpeditionOptions).GetField(field).GetValue(original),
                        typeof(ExpeditionOptions).GetField(field).GetValue(revived)), "Audio option was not recovered: " + field);
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i].HasValue) PlayerPrefs.SetFloat(keys[i], previous[i].Value);
                    else PlayerPrefs.DeleteKey(keys[i]);
            }
        }

        private static void CheckTravelSelection()
        {
            var type = typeof(ExpeditionScore);
            var method = type.GetMethod("SelectLocation", BindingFlags.Static | BindingFlags.NonPublic);
            var location = method.ReturnType;
            Require(Select(false, false, false, false, "Arena") == "Menu" &&
                Select(true, true, false, false, "Refuge") == "Transit" &&
                Select(true, true, false, false, "Arena") == "Transit" &&
                Select(true, false, true, false, "Refuge") == "Arena" &&
                Select(true, false, true, true, "Arena") == "Refuge", "Score selection must follow travel and shutdown states.");

            string Select(bool running, bool busy, bool inScene, bool refuge, string last) =>
                method.Invoke(null, new[] { (object)running, busy, inScene, refuge, Enum.Parse(location, last) }).ToString();
        }

        private static void CheckClip(AudioClip clip, bool streaming)
        {
            Require(clip != null && clip.length > .08f, "Missing or empty audio clip.");
            if (streaming)
                Require(clip.loadType == AudioClipLoadType.Streaming, "Long beds should stream: " + clip.name);
        }

        private static AudioClip AsClip(SerializedProperty property) => (AudioClip)property.objectReferenceValue;

        private static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }
    }
}
