using System;
using System.Linq;
using ContractSlayers;
using Fusion;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class BossSetup
    {
        public const string PrefabPath = "Assets/02_Prefabs/Bosses/AshGuardian.prefab";
        public const string DataPath = "Assets/09_Data/Bosses/AshGuardianCombat.asset";

        [MenuItem("Contract Slayers/Apply v0.2 Phase 1B Data (Edit Mode)")]
        public static void ApplyPhase1BData()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Guardian data setup is edit-mode only.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(DataPath);
            Require(data != null && data.Boss != null, "Reuse the existing Guardian definitions.");
            data.Boss.MaxHealth = 2400; data.Boss.MaxPosture = 160;
            data.TransitionDuration = 1.2f;
            data.PostureBreakDuration = 3;
            data.Combo[0].Damage = 18; data.Combo[0].Timing.Windup = .56f;
            data.Combo[1].Damage = 20; data.Combo[1].Timing.Windup = .43f - data.Combo[0].Timing.Active;
            data.Combo[1].Timing.Recovery = .90f;
            data.Combo[2].Damage = 26; data.Combo[2].Timing.Windup = .77f - data.Combo[1].Timing.Active;
            data.Combo[2].Timing.Recovery = 1.35f;
            data.Thrust.Damage = 24; data.Thrust.Timing.Windup = .72f; data.Thrust.Timing.Recovery = 1.05f;
            data.Thrust.Parryable = true; data.Thrust.Unblockable = false;
            data.Overhead.Damage = 34; data.Overhead.Timing.Windup = .95f; data.Overhead.Timing.Recovery = 1.65f;
            data.Overhead.Parryable = false; data.Overhead.Unblockable = true;
            foreach (var attack in data.Combo.Concat(new[] { data.Thrust, data.Overhead })) attack.BlockCost = 30;
            data.AshWarning = data.Overhead.Timing.Windup; data.AshDuration = 2; data.AshDamage.Damage = 12;
            var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>(ExpeditionSetup.ContractPath);
            Require(contract != null && contract.Boss == data.Boss, "Reuse the existing Guardian contract identity.");
            contract.DisplayName = "Guardián de Ceniza"; contract.Difficulty = ""; contract.Conditions = "Ninguna";
            EditorUtility.SetDirty(data.Boss); EditorUtility.SetDirty(data); EditorUtility.SetDirty(contract);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var blade = root.GetComponentsInChildren<Renderer>(true).Single(r => r.name == "AshGuardianSword");
                TrialSetup.Set(root.GetComponent<BossVisuals>(), "weaponFlash", blade);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Contract Slayers/Validate Phase 3 (Edit Mode)")]
        public static void Validate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Validation is edit-mode only.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(DataPath);
            BossRuleChecks.Run(data, AssetDatabase.LoadAssetAtPath<CombatDefinition>(CombatSetup.DataPath));
            foreach (var path in new[] { PrefabPath, TrialSetup.PrefabPath })
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(root != null && Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(path, out _), "Unregistered prefab: " + path);
                var obj = root.GetComponent<NetworkObject>();
                Require(root.GetComponentsInChildren<NetworkBehaviour>(true).All(b => obj.NetworkedBehaviours.Contains(b)), "Unbaked behaviour: " + path);
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true)) CheckReferences(component);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Require(prefab.GetComponentsInChildren<Collider>(true).Length == 1, "Boss visuals must have no contact-damage colliders.");
            Require(prefab.GetComponent<NetworkTransform>() != null && prefab.GetComponent<Rigidbody>().isKinematic, "Boss movement replication is incomplete.");
            Require(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "No runner may be started by validation.");
            Debug.Log("Phase 3 edit-mode checks passed: boss data, defense rules, phase boundaries, posture, hazard geometry, serialized references and Fusion prefab baking. No gameplay was run.");
        }

        private static void CheckReferences(MonoBehaviour component)
        {
            Require(component != null, "Missing script.");
            if (component.GetType().Namespace != "ContractSlayers") return;
            var property = new SerializedObject(component).GetIterator();
            while (property.NextVisible(true))
            {
                // Fusion serializes a null backing field for this runtime-acquired network target.
                if (TrialSetup.IsOptionalReference(component, property.propertyPath)) continue;
                if (property.propertyType == SerializedPropertyType.ObjectReference)
                    Require(property.objectReferenceValue != null, "Missing reference: " + component.GetType().Name + "." + property.propertyPath);
            }
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
