using System;
using System.IO;
using ContractSlayers;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class CampaignSetup
    {
        [MenuItem("Contract Slayers/Phase 8/Use Disposable Test Profile")]
        public static void UseTestProfile() => SelectTestProfile(true);

        [MenuItem("Contract Slayers/Phase 8/Use Fresh Test Profile")]
        public static void UseFreshTestProfile() => SelectTestProfile(false);

        [MenuItem("Contract Slayers/Phase 8/Use Existing Test Profile")]
        public static void UseExistingTestProfile()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Select the fixture before manually entering Play Mode.");
            string path = EditorUtility.OpenFilePanel("Select a previously created disposable fixture.json", Path.GetTempPath(), "json");
            if (string.IsNullOrEmpty(path)) return;
            if (!Path.GetFileName(Path.GetDirectoryName(path)).StartsWith("ContractSlayersPhase8Manual-", StringComparison.Ordinal))
                throw new InvalidOperationException("Select an existing Phase 8 disposable fixture, not a personal profile.");
            var store = new ProfileStore(path); store.Load();
            if (!store.CanWrite) throw new InvalidOperationException(store.Notice);
            SessionState.SetString("ContractSlayers.Phase8FixturePath", path);
            Debug.Log("Existing disposable fixture selected without resetting it: " + path);
        }

        private static void SelectTestProfile(bool advanced)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Select the fixture before manually entering Play Mode.");
            string path = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase8Manual-" + Guid.NewGuid().ToString("N"), "fixture.json");
            var store = new ProfileStore(path); var profile = store.Load();
            if (advanced)
            {
                profile.Coins = 1900; profile.Iron = 4; profile.Fangs = 6; profile.Cores = 8; profile.Experience = 1800; profile.TutorialCompleted = true;
                for (int boss = 1; boss <= 5; boss++)
                {
                    profile.Victories.Add(CampaignRules.ContractId(boss, 0)); profile.Victories.Add(CampaignRules.ContractId(boss, 1));
                    if (boss < 5) { profile.Victories.Add(CampaignRules.ContractId(boss, 2)); profile.LegendarySeals.Add(CampaignRules.BossIds[boss - 1]); }
                }
            }
            CampaignRules.Synchronize(profile);
            if (!store.TrySave(profile, out string error)) throw new InvalidOperationException(error);
            SessionState.SetString("ContractSlayers.Phase8FixturePath", path);
            Debug.Log("Disposable profile selected: " + path + ". Personal saves are untouched. After restarting the Editor, use Phase 8 > Use Existing Test Profile to resume this file; Use Personal Profile restores the personal selection.");
        }
        [MenuItem("Contract Slayers/Phase 8/Use Personal Profile")]
        public static void UsePersonalProfile()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode manually before changing profile selection.");
            SessionState.EraseString("ContractSlayers.Phase8FixturePath");
            Debug.Log("Personal profile selected. No profile file was modified.");
        }

        [MenuItem("Contract Slayers/Configure Phase 8 Campaign Data")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Campaign setup is edit-mode only.");
            var initial = AssetDatabase.LoadAssetAtPath<ContractDefinition>(ExpeditionSetup.ContractPath);
            if (initial == null) throw new InvalidOperationException("The existing Guardian contract is required.");
            var catalog = new ContractDefinition[15];
            var conditions = new[] { "Caza sin auxilio", "Acecho continuo", "Furia prolongada", "Terreno inestable", "Furia prolongada al 50% y 20%" };
            for (int boss = 1; boss <= 5; boss++)
                for (int difficulty = 0; difficulty < 3; difficulty++)
                {
                    string id = CampaignRules.ContractId(boss, difficulty);
                    string path = boss == 1 && difficulty == 0 ? ExpeditionSetup.ContractPath : "Assets/09_Data/Contracts/" + id + ".asset";
                    var data = AssetDatabase.LoadAssetAtPath<ContractDefinition>(path);
                    if (data == null) { data = ScriptableObject.CreateInstance<ContractDefinition>(); AssetDatabase.CreateAsset(data, path); }
                    data.Id = id; data.BossNumber = boss; data.DifficultyIndex = difficulty;
                    data.DisplayName = CampaignRules.BossNames[boss - 1] + " — " + CampaignRules.Difficulties[difficulty];
                    data.Difficulty = CampaignRules.Difficulties[difficulty];
                    data.AvailableFromStart = boss == 1 && difficulty == 0;
                    data.Requirements = CampaignRules.Requirements(boss, difficulty);
                    data.Conditions = difficulty == 2 ? conditions[boss - 1] : "Ninguna";
                    data.ExpectedCoins = difficulty == 0 ? 100 : difficulty == 1 ? 170 : 250;
                    data.ExpectedExperience = difficulty == 0 ? 100 : difficulty == 1 ? 150 : 200;
                    int materials = difficulty + 2;
                    data.ExpectedIron = boss == 1 || boss == 4 ? materials : 0;
                    data.ExpectedFangs = boss == 2 ? materials : 0;
                    data.ExpectedCores = boss == 3 || boss == 5 ? materials : 0;
                    data.PhaseCount = 2;
                    // Later identities and legendary conditions need their actual encounters before travel is enabled.
                    bool playable = boss == 1 && difficulty < 2;
                    if (playable)
                    {
                        data.Boss = initial.Boss; data.EncounterPrefab = initial.EncounterPrefab;
                        data.ArenaScenePath = initial.ArenaScenePath; data.ArenaDisplayName = initial.ArenaDisplayName;
                    }
                    else if (data.EncounterPrefab == null)
                    {
                        data.Boss = boss == 1 ? initial.Boss : null; data.ArenaScenePath = "";
                        data.ArenaDisplayName = boss == 1 ? initial.ArenaDisplayName : "Encuentro pendiente";
                    }
                    EditorUtility.SetDirty(data);
                    catalog[(boss - 1) * 3 + difficulty] = data;
                }
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var session = new SerializedObject(root.GetComponentInChildren<TrialSession>(true));
                var entries = session.FindProperty("contracts"); entries.arraySize = catalog.Length;
                for (int i = 0; i < catalog.Length; i++) entries.GetArrayElementAtIndex(i).objectReferenceValue = catalog[i];
                session.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Campaign catalog configured: 15 definitions; previously authored encounter references retained. No profile was opened.");
        }
    }
}
