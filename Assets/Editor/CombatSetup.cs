using System;
using System.Linq;
using ContractSlayers;
using Fusion;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class CombatSetup
    {
        public const string DataPath = "Assets/09_Data/Combat/HunterCombat.asset";
        public const string DummyPath = "Assets/02_Prefabs/Combat/TrainingDummy.prefab";
        public const string EmitterPath = "Assets/02_Prefabs/Combat/TrainingEmitter.prefab";

        [MenuItem("Contract Slayers/Validate Phase 2 (Edit Mode)")]
        public static void Validate()
        {
            TrialSetup.Validate();
            var data = AssetDatabase.LoadAssetAtPath<CombatDefinition>(DataPath);
            Require(data != null, "Hunter combat definition is missing.");
            foreach (var path in new[] { TrialSetup.PrefabPath, DummyPath, EmitterPath })
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(root != null && Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(path, out _), "Unregistered combat prefab: " + path);
                var obj = root.GetComponent<NetworkObject>();
                Require(root.GetComponentsInChildren<NetworkBehaviour>(true).All(n => obj.NetworkedBehaviours.Contains(n)), "Network behaviour not baked: " + path);
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    Require(component != null, "Missing script: " + path);
                    if (component.GetType().Namespace != "ContractSlayers") continue;
                    var property = new SerializedObject(component).GetIterator();
                    while (property.NextVisible(true))
                        if (property.propertyType == SerializedPropertyType.ObjectReference && !TrialSetup.IsOptionalReference(component, property.propertyPath))
                            Require(property.objectReferenceValue != null, "Missing prefab reference: " + component.GetType().Name + "." + property.propertyPath);
                }
                Require(root.GetComponentsInChildren<Collider>(true).All(c => c.transform == root.transform), "Visual equipment must not add damage or physics colliders.");
            }
            CombatRuleChecks.Run(data);
            var hunter = AssetDatabase.LoadAssetAtPath<GameObject>(TrialSetup.PrefabPath);
            foreach (var weapon in new[] { "Sword", "Shield" })
            {
                var pivot = hunter.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Practice" + weapon + "Pivot");
                Require(pivot.parent.name == (weapon == "Sword" ? "mixamorig:RightHand" : "mixamorig:LeftHand"),
                    weapon + " must follow the Mixamo hand bone.");
                Require(pivot.childCount == 1 && PrefabUtility.GetCorrespondingObjectFromSource(pivot.GetChild(0).gameObject) ==
                    AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/02_Prefabs/Weapons/{weapon}.prefab"), weapon + " prefab is not equipped.");
                Require(pivot.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m =>
                    m != null && m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline/") &&
                    m.GetTexture("_BaseMap") != null)), weapon + " materials are incomplete.");
            }
            Debug.Log("Phase 2 edit-mode checks passed: combat data, references, baked prefabs and pure combat rules. Gameplay was not run.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
