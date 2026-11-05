using System;
using System.Linq;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class LegendarySetup
    {
        [MenuItem("Contract Slayers/Configure Phase 13 Legendary Campaign")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Legendary setup is edit-mode only.");
            Require(!SceneManager.GetSceneByPath(TrialSession.RefugeScenePath).isLoaded, "Close the refuge before configuring its saved trophies.");
            for (int boss = 1; boss <= 5; boss++)
            {
                Require(Contract(boss, 0).IsAvailable && Contract(boss, 2) != null, "The existing campaign catalog and five Normal encounters are required.");
                var source = Contract(boss, 0); var target = Contract(boss, 2);
                target.Boss = source.Boss; target.EncounterPrefab = source.EncounterPrefab;
                target.ArenaScenePath = source.ArenaScenePath; target.ArenaDisplayName = source.ArenaDisplayName;
                target.Conditions = boss == 5 ? "Furia prolongada al 50% y 20%" : EncounterConditionRules.Name(EncounterConditionRules.Legendary(boss));
                target.Requirements = CampaignRules.Requirements(boss, 2);
                EditorUtility.SetDirty(target);
            }
            var ash = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            ash.LegendaryTripleOpener = JsonUtility.FromJson<AttackDefinition>(JsonUtility.ToJson(ash.Combo[0]));
            ash.LegendaryTripleOpener.Timing.Windup = 1.1f;
            EditorUtility.SetDirty(ash);
            foreach (string path in ConditionSetup.Prefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try { new Fusion.Editor.NetworkObjectBakerEditTime().Bake(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            ConfigureTrophies();
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable(); AssetDatabase.SaveAssets();
            Debug.Log("Phase 13 configured: five Legendary encounters, fixed conditions and personal refuge trophies. No runner, build or personal save used.");
        }

        private static void ConfigureTrophies()
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(TrialSession.RefugeScenePath, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var root = scene.GetRootGameObjects().FirstOrDefault(o => o.GetComponent<RefugeTrophies>() != null) ?? new GameObject("PersonalLegendaryTrophies");
                root.transform.SetPositionAndRotation(new Vector3(-11.4f, 2.1f, -5), Quaternion.Euler(0, -90, 0));
                var text = root.GetComponent<TextMeshPro>() ?? root.AddComponent<TextMeshPro>();
                text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                text.fontSize = 3; text.rectTransform.sizeDelta = new Vector2(4, 3);
                text.alignment = TextAlignmentOptions.Center; text.color = new Color(1, .88f, .6f);
                var trophies = root.GetComponent<RefugeTrophies>() ?? root.AddComponent<RefugeTrophies>(); TrialSetup.Set(trophies, "display", text);
                trophies.Draw(new PlayerProfile());
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Could not save the refuge trophies.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(previous); }
        }

        internal static ContractDefinition Contract(int boss, int difficulty) => AssetDatabase.LoadAssetAtPath<ContractDefinition>(boss == 1 && difficulty == 0 ?
            ExpeditionSetup.ContractPath : "Assets/09_Data/Contracts/" + CampaignRules.ContractId(boss, difficulty) + ".asset");
        private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
