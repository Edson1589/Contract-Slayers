using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using Cue = ContractSlayers.SovereignAudio.Cue;
using static ContractSlayers.Editor.SovereignAudioSetup;

namespace ContractSlayers.Editor
{
    public static class SovereignAudioChecks
    {
        [MenuItem("Contract Slayers/Validation/Ruin Sovereign audio (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Ruin Sovereign audio checks require Edit Mode.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.SovereignPrefab);
            Require(prefab != null && prefab.GetComponent<SovereignAudio>() != null && prefab.GetComponent<EncounterAudio>() != null,
                "Missing Ruin Sovereign encounter audio components.");
            Require(prefab.GetComponent<AudioSource>() == null && prefab.GetComponent<SessionAudioVolume>() == null,
                "The old prefab emitter can duplicate the encounter cues.");
            var output = new SerializedObject(prefab.GetComponent<EncounterAudio>());
            foreach (var (field, group) in new[] { ("effects", "Combat"), ("warnings", "Telegraphs"), ("music", "Music") })
                Require((output.FindProperty(field).objectReferenceValue as AudioMixerGroup)?.name == group, "Wrong mixer bus: " + field);

            CheckClip(Clip(output, "phaseOne"), "Music", "PhaseOne", AudioClipLoadType.Streaming, 2, 50);
            CheckClip(Clip(output, "phaseTwo"), "Music", "PhaseTwo", AudioClipLoadType.Streaming, 2, 50);
            CheckClip(Clip(output, "phaseThree"), "Music", "PhaseThree", AudioClipLoadType.Streaming, 2, 50);
            CheckClip(Clip(output, "victory"), "Music", "Victory", AudioClipLoadType.Streaming, 2, 20);
            Require(AssetDatabase.GetAssetPath(Clip(output, "defeat")) == MonolithAudioSetup.DefeatPath, "Wrong defeat cue.");

            var sovereign = new SerializedObject(prefab.GetComponent<SovereignAudio>());
            CheckClip(Clip(sovereign, "vortexLoop"), "SFX", "VortexLoop", AudioClipLoadType.CompressedInMemory, 1, 5);
            CheckClip(Clip(sovereign, "pillarLoop"), "SFX", "PillarLoop", AudioClipLoadType.CompressedInMemory, 1, 5);
            Require(AssetDatabase.GetAssetPath(Clip(sovereign, "shieldImpact")) == ShieldPath, "Wrong shield cue.");
            var cues = sovereign.FindProperty("cues");
            Require(cues.arraySize == (int)Cue.Count, "The cue bank does not cover the complete enum.");
            int variations = 0;
            foreach (var cue in Cues)
            {
                var takes = cues.GetArrayElementAtIndex((int)cue).FindPropertyRelative("Clips");
                Require(takes.arraySize is 1 or 2, "Missing or unexpected takes for " + cue);
                for (int i = 0; i < takes.arraySize; i++)
                    CheckClip(takes.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip, "SFX",
                        cue + (i == 0 ? "" : "Alt"), AudioClipLoadType.DecompressOnLoad, 1, .14f);
                variations += takes.arraySize - 1;
            }
            Require(variations >= 6, "Frequently repeated cues need distinct recordings.");
            CheckArena();
            CheckTracksAndTelegraphs();
            var presentation = AssetDatabase.LoadAssetAtPath<EncounterPresentationSettings>(PresentationPath);
            Require(presentation.Bosses[4].Boss == "Soberano de la Ruina", "Final introduction title is incomplete.");
            Debug.Log($"Ruin Sovereign audio checks passed: {Cues.Length} cues, {variations} alternates, 4 scores, 2 threat loops, 5 arena sources.");
        }

        private static void CheckArena()
        {
            var scene = SceneManager.GetSceneByPath(ArenaPath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
            try
            {
                var root = scene.GetRootGameObjects().Single(item => item.name == ArenaAudioName);
                var sources = root.GetComponentsInChildren<AudioSource>(true);
                Require(sources.Length == 5 && sources.Count(source => source.spatialBlend == 1) == 4,
                    "Expected one wind bed and four localized sources in RuinThrone.");
                var imported = new HashSet<AudioClip>();
                foreach (var source in sources)
                {
                    var volume = source.GetComponent<SessionAudioVolume>();
                    Require(source.clip != null && source.loop && !source.playOnAwake && source.dopplerLevel == 0 &&
                        source.outputAudioMixerGroup?.name == "Ambience" && volume != null && volume.EncounterAmbience && volume.AmbiencePhaseBoost > 0,
                        "Bad arena source: " + source.name);
                    if (imported.Add(source.clip))
                        CheckClip(source.clip, "Ambience", source.clip.name, AudioClipLoadType.CompressedInMemory, source.spatialBlend == 1 ? 1 : 2, 12);
                }
                Require(imported.Count == 3, "Expected three independently authored arena ambience beds.");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void CheckTracksAndTelegraphs()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var select = typeof(EncounterAudio).GetMethod("SelectSovereignTrack", flags);
            Require(select != null, "Missing Sovereign score selection.");
            foreach (var (result, phase, building, dying, track) in new[]
            {
                (AttemptPhase.Preparation, 1, false, false, "Silent"),
                (AttemptPhase.Combat, 1, false, false, "PhaseOne"),
                (AttemptPhase.Combat, 2, true, false, "PhaseOne"),
                (AttemptPhase.Combat, 2, false, false, "PhaseTwo"),
                (AttemptPhase.Combat, 3, true, false, "PhaseTwo"),
                (AttemptPhase.Combat, 3, false, false, "PhaseThree"),
                (AttemptPhase.Victory, 3, false, true, "Silent"),
                (AttemptPhase.Victory, 3, false, false, "Victory"),
                (AttemptPhase.Defeat, 3, false, false, "Defeat"),
                (AttemptPhase.Abandoned, 3, false, false, "Stopped")
            })
                Require(select.Invoke(null, new object[] { result, phase, building, dying }).ToString() == track,
                    $"Wrong music cue for phase {phase}, result {result}, expected {track}.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.SovereignData);
            Require(data.Tactics.Moves.Length == 18, "The configured arsenal changed. Review the cue coverage.");
            var tell = typeof(SovereignAudio).GetMethod("AttackTell", flags);
            Require(tell != null, "Missing Sovereign telegraph selection.");
            foreach (var (action, cue) in new[]
            {
                (BossPattern.Punch, Cue.HeavyTell), (BossPattern.Sweep, Cue.BladeTell), (BossPattern.Stomp, Cue.PulseTell),
                (BossPattern.DoubleSlam, Cue.CollapseTell), (BossPattern.RuinWave, Cue.BladeTell),
                (BossPattern.RuinArsenal, Cue.ArsenalTell), (BossPattern.RuinRain, Cue.RainTell),
                (BossPattern.RuinFracture, Cue.FractureTell), (BossPattern.RuinGuardians, Cue.GuardianCall),
                (BossPattern.RuinPillars, Cue.PillarTell), (BossPattern.RuinVortex, Cue.VortexTell), (BossPattern.RuinFinale, Cue.FinaleCast)
            })
                Require((Cue)tell.Invoke(null, new object[] { action }) == cue, "Missing warning for " + action);
            var burst = typeof(SovereignAudio).GetMethod("TransitionBurstTime", flags);
            Require(burst != null, "Missing Sovereign transition timing.");
            float second = (float)burst.Invoke(null, new object[] { 2, data.TransitionDuration });
            float third = (float)burst.Invoke(null, new object[] { 3, data.TransitionDuration });
            Require(second > 0 && third > second && third < data.TransitionDuration,
                "Both phase release cues must fit inside their replicated transitions.");
        }

        private static AudioClip Clip(SerializedObject source, string field) => source.FindProperty(field).objectReferenceValue as AudioClip;

        private static void CheckClip(AudioClip clip, string folder, string name, AudioClipLoadType load, int channels, float minimum)
        {
            string path = ClipPath(folder, name);
            Require(clip != null && AssetDatabase.GetAssetPath(clip) == path && clip.channels == channels && clip.length >= minimum,
                "Wrong audio clip, channel count, or duration: " + path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Require(importer.defaultSampleSettings.loadType == load && importer.forceToMono == (channels == 1),
                "Wrong audio profile: " + path);
        }
    }
}
