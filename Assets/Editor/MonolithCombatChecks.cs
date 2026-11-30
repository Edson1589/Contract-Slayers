using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class MonolithCombatChecks
    {
        [MenuItem("Contract Slayers/Validate Monolith combat (Edit Mode)")]
        public static void Run()
        {
            MonolithCombatSetup.RequireEditMode();
            var definition = MonolithCombatSetup.Load<BossCombatDefinition>(GuardianSetup.DataPath);
            var data = definition.Monolith;
            Check(definition.IsMonolith && data.Moves.Length == MonolithCombat.MoveCount &&
                data.Moves.Select(move => move.Pattern).Distinct().Count() == data.Moves.Length &&
                data.Moves.All(move => move.Weight > 0 && move.Cooldown > 0), "Unique configurable attack weights and cooldowns.");
            Check(BossRules.ShouldTransition(1500, 3000, 1) && !BossRules.ShouldTransition(1501, 3000, 1) &&
                !BossRules.ShouldTransition(1500, 3000, 2), "One transition at half health.");
            Check(definition.Strikes(BossPattern.Stomp, 2, 0) == 2 &&
                definition.ActionPattern(BossPattern.StompFracture, 1) == BossPattern.EarthFracture &&
                definition.ActionPattern(BossPattern.GraniteSweep, 1) == BossPattern.Sweep, "Original wave pair and two distinct linked skills.");
            Check(MonolithCombat.Exposes(BossPattern.DoubleSlam, 1, 2) && !MonolithCombat.Exposes(BossPattern.DoubleSlam, 0, 2) &&
                MonolithCombat.Exposes(BossPattern.CoreBeam, 0, 1) && MonolithCombat.Exposes(BossPattern.StompFracture, 1, 2) &&
                !MonolithCombat.Exposes(BossPattern.Punch, 0, 1), "Only final heavy recovery exposes the core.");
            Check(definition.Punch.Parryable && !definition.Sweep.Parryable && !definition.Stomp.Unblockable &&
                definition.DoubleSlam.Unblockable && data.Throw.Unblockable && data.Columns.Unblockable &&
                data.Beam.Unblockable && data.Fracture.Unblockable && !data.GraniteRock.Unblockable, "Defense flags.");
            Check(MonolithCombat.InSector(Vector3.forward, Vector3.forward, data.SectorArc) &&
                !MonolithCombat.InSector(Vector3.forward, Vector3.back, data.SectorArc) &&
                MonolithCombat.InSector(Vector3.forward, Vector3.back, 360), "Sector has an escape and full wave wraps.");
            var target = Vector3.forward * 12;
            Check(MonolithCombat.Flight(Vector3.zero, target, 3, 0) == Vector3.zero &&
                MonolithCombat.Flight(Vector3.zero, target, 3, 1) == target &&
                Mathf.Approximately(MonolithCombat.Flight(Vector3.zero, target, 3, .5f).y, 3), "Boulder lands inside the marked footprint.");
            Check(data.HealthAfterFragment(1200, 3000) == 1290 &&
                data.HealthAfterFragment(4000, 9300) == 4279 &&
                data.HealthAfterFragment(2990, 3000) == 3000 &&
                data.HealthAfterFragment(0, 3000) == 0, "Golems heal from scaled maximum health, cap at full and cannot revive the boss.");
            var armor = new TemporaryArmor { Integrity = data.ArmorResistance };
            armor.Wear(22 + data.HeavyArmorBonus, 100, Vector3.one);
            Check(armor.Integrity > 0 && armor.BreakTick == 0, "Wear accumulates before the armor breaks.");
            armor.Wear(22 + data.HeavyArmorBonus, 101, Vector3.one);
            armor.Wear(22, 102, Vector3.zero);
            Check(armor.Integrity == 0 && armor.BreakTick == 101 && armor.BreakPoint == Vector3.one,
                "Armor break is recorded once, at the first exhausted hit.");
            Check(data.MaxPillars <= MonolithCombat.PillarCapacity && data.MaxFragments <= MonolithCombat.SummonCapacity &&
                data.PillarSpacing >= 4.9f && data.PillarClearance >= 3 && data.PillarLifetime > data.DebrisLifetime,
                "Bounded obstacle and summon lifetimes with passing clearance.");

            var prefab = MonolithCombatSetup.Load<GameObject>(GuardianSetup.PrefabPath);
            Check(prefab.GetComponent<MonolithMarkers>() != null && data.Pillars.Length == 3 && data.Pillars.Distinct().Count() == 3,
                "Distinct pillar variants and marker links.");
            var markers = new SerializedObject(prefab.GetComponent<MonolithMarkers>());
            foreach (string field in new[] { "projectilePrefab", "granitePrefab", "fracturePrefab", "armorPrefab", "debrisPrefab" })
                Check(markers.FindProperty(field).objectReferenceValue is GameObject prop && prop.GetComponentInChildren<MeshFilter>()?.sharedMesh != null,
                    "Imported model on " + field);
            var golem = data.FragmentPrefab;
            CheckNetworked(golem, typeof(EncounterSummon));
            Check(new SerializedObject(golem.GetComponent<EncounterSummon>()).FindProperty("returnsToOwner").boolValue &&
                golem.GetComponent<CapsuleCollider>().gameObject.layer == 2 && golem.GetComponentInChildren<MeshFilter>()?.sharedMesh != null,
                "Returning golem has an ordinary combat hurtbox and authored geometry.");

            var stage = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                var core = instance.transform.Find("Core Hurtbox").GetComponent<BoxCollider>();
                Check(core.isTrigger && !core.enabled && instance.GetComponent<CapsuleCollider>() != null,
                    "Separate chest trigger and original solid body.");
                core.enabled = true;
                Vector3 forward = new Vector3(0, 1, 3.05f);
                Check(CombatWeakPoint.Touches(core, forward, Vector3.back, 75, 2.4f, out _) &&
                    !CombatWeakPoint.Touches(core, new Vector3(0, 1, -2), Vector3.forward, 75, 2.4f, out _) &&
                    !CombatWeakPoint.Touches(core, forward + Vector3.right * 4, Vector3.back, 75, 2.4f, out _),
                    "Front sword reach intersects the chest; flank and rear attacks do not.");
                foreach (var entry in data.Pillars)
                {
                    CheckNetworked(entry, typeof(EncounterObstacle));
                    var clone = (GameObject)PrefabUtility.InstantiatePrefab(entry.gameObject, stage);
                    var box = clone.GetComponent<BoxCollider>();
                    Check(box.enabled && !box.isTrigger && clone.layer == 0 && clone.GetComponentInChildren<MeshFilter>()?.sharedMesh != null,
                        "Pillar is solid on the KCC and damage query layer.");
                    Check(box.Raycast(new Ray(new Vector3(0, 2.15f, -4), Vector3.forward), out _, 8) &&
                        !box.Raycast(new Ray(new Vector3(2, 2.15f, -4), Vector3.forward), out _, 8),
                        "Pillar clips a beam through the center and leaves a side lane.");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
            Debug.Log("Monolith combat: PASS (rules, imported prefabs, network baking, chest contact and physical cover).");
        }

        private static void CheckNetworked(NetworkObject obj, Type behaviour)
        {
            Check(obj != null && obj.IsSpawnable && obj.GetComponent<NetworkTransform>() != null &&
                obj.NetworkedBehaviours.Any(component => component != null && component.GetType() == behaviour) &&
                AssetDatabase.GetLabels(obj.gameObject).Contains("FusionPrefab"), behaviour.Name + " registered and baked.");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
