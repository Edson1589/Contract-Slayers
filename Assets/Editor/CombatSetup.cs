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

        [MenuItem("Contract Slayers/Validate Phase 2 (Edit Mode)")]
        public static void Validate()
        {
            TrialSetup.Validate();
            var data = AssetDatabase.LoadAssetAtPath<CombatDefinition>(DataPath);
            Require(data != null, "Hunter combat definition is missing.");
            var path = TrialSetup.PrefabPath;
            var hunter = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(hunter != null && Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(path, out _), "Unregistered combat prefab: " + path);
            var obj = hunter.GetComponent<NetworkObject>();
            Require(hunter.GetComponentsInChildren<NetworkBehaviour>(true).All(n => obj.NetworkedBehaviours.Contains(n)), "Network behaviour not baked: " + path);
            foreach (var component in hunter.GetComponentsInChildren<MonoBehaviour>(true))
            {
                Require(component != null, "Missing script: " + path);
                if (component.GetType().Namespace != "ContractSlayers") continue;
                var property = new SerializedObject(component).GetIterator();
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && !TrialSetup.IsOptionalReference(component, property.propertyPath))
                        Require(property.objectReferenceValue != null, "Missing prefab reference: " + component.GetType().Name + "." + property.propertyPath);
            }
            Require(hunter.GetComponentsInChildren<Collider>(true).All(c => c.transform == hunter.transform), "Visual equipment must not add damage or physics colliders.");
            CombatRuleChecks.Run(data);
            foreach (var weapon in new[] { "Sword", "Shield" })
            {
                var pivot = hunter.GetComponentsInChildren<Transform>(true).Single(t => t.name == weapon + "Pivot");
                Require(pivot.parent.name == (weapon == "Sword" ? "mixamorig:RightHand" : "mixamorig:LeftHand"),
                    weapon + " must follow the Mixamo hand bone.");
                Require(pivot.childCount == 1 && PrefabUtility.GetCorrespondingObjectFromSource(pivot.GetChild(0).gameObject) ==
                    AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/02_Prefabs/Weapons/{weapon}.prefab"), weapon + " prefab is not equipped.");
                Require(pivot.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m =>
                    m != null && m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline/") &&
                    m.GetTexture("_BaseMap") != null)), weapon + " materials are incomplete.");
            }
            Debug.Log("Phase 2 edit-mode checks passed: combat data, references, baked Hunter prefab and pure combat rules. Gameplay was not run.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
