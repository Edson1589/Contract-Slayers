using System;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class ConditionSetup
    {
        public static readonly string[] Prefabs = { BossSetup.PrefabPath, BeastSetup.PrefabPath, GuardianSetup.PrefabPath,
            FinalBossSetup.ExecutionerPrefab, FinalBossSetup.SovereignPrefab };

        [MenuItem("Contract Slayers/Configure Phase 12 Conditions")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Condition setup is edit-mode only.");
            foreach (string path in Prefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var boss = root.GetComponent<BossController>();
                    if (root.transform.Find("TerrainDamageOrigin") == null)
                    {
                        var origin = new GameObject("TerrainDamageOrigin"); origin.transform.SetParent(root.transform, false);
                        var box = origin.AddComponent<MeleeHitbox>();
                        var so = new SerializedObject(box); so.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies; so.ApplyModifiedPropertiesWithoutUndo();
                        TrialSetup.Set(boss, "terrainHitbox", box);
                    }
                    if (root.GetComponent<ConditionVisuals>() == null)
                    {
                        var visual = root.AddComponent<ConditionVisuals>(); TrialSetup.Set(visual, "boss", boss);
                        var lines = new LineRenderer[4]; var labels = new TMP_Text[4];
                        for (int i = 0; i < 4; i++)
                        {
                            var child = new GameObject("ConditionSector" + i); child.layer = 2; child.transform.SetParent(root.transform, false);
                            var line = child.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.enabled = false;
                            line.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/Bosses/AshSignal.mat");
                            line.startWidth = line.endWidth = 1; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            line.receiveShadows = false; lines[i] = line;
                            var sign = new GameObject("SectorLabel" + i); sign.layer = 2; sign.transform.SetParent(root.transform, false);
                            var text = sign.AddComponent<TextMeshPro>(); text.enabled = false;
                            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                            text.fontSize = 12; text.alignment = TextAlignmentOptions.Center; text.rectTransform.sizeDelta = new Vector2(12, 2);
                            labels[i] = text;
                        }
                        SetArray(visual, "sectors", lines); SetArray(visual, "labels", labels);
                    }
                    foreach (var label in root.GetComponentsInChildren<TMP_Text>(true)) if (label.name.StartsWith("SectorLabel", StringComparison.Ordinal))
                    { label.fontSize = 12; label.rectTransform.sizeDelta = new Vector2(12, 2); }
                    new Fusion.Editor.NetworkObjectBakerEditTime().Bake(root);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable(); AssetDatabase.SaveAssets();
            Debug.Log("Phase 12 condition hitboxes and warning presentation configured for five encounter prefabs. Legendary contracts remain unavailable.");
        }

        private static void SetArray(Component component, string field, UnityEngine.Object[] values)
        {
            var so = new SerializedObject(component); var property = so.FindProperty(field); property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
