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
            var summon = new SerializedObject(golem.GetComponent<EncounterSummon>());
            Check(summon.FindProperty("returnsToOwner").boolValue && summon.FindProperty("visualBody").objectReferenceValue != null &&
                golem.GetComponent<CapsuleCollider>().gameObject.layer == 2 && golem.GetComponentInChildren<MeshFilter>()?.sharedMesh != null,
                "Returning golem has an ordinary combat hurtbox and authored geometry.");
            CheckPresentation(prefab.GetComponent<MonolithMarkers>(), markers);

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
            Debug.Log("Monolith combat: PASS (rules, presentation, imported prefabs, network baking, chest contact and physical cover).");
        }

        private static void CheckPresentation(MonolithMarkers presentation, SerializedObject markers)
        {
            Check(presentation.IsConfigured, "The live boss prefab has the mineral rig and pose anchors.");
            var rig = (MonolithVfxRig)markers.FindProperty("rigPrefab").objectReferenceValue;
            string path = AssetDatabase.GetAssetPath(rig);
            var emitters = rig.GetComponentsInChildren<ParticleSystem>(true);
            Check(rig.GetComponentsInChildren<Collider>(true).Length == 0 &&
                rig.GetComponentsInChildren<NetworkObject>(true).Length == 0 &&
                emitters.Length == 3 && emitters.Sum(emitter => emitter.main.maxParticles) <= 300 &&
                emitters.All(emitter => emitter.main.simulationSpace == ParticleSystemSimulationSpace.World && !emitter.emission.enabled),
                "Bounded local emitters with no combat actors or colliders.");
            Check(rig.GetComponentsInChildren<Light>(true).Length == 1 &&
                rig.GetComponentInChildren<Light>(true).shadows == LightShadows.None, "One shadowless local VFX light.");
            foreach (var shader in AssetDatabase.GetDependencies(path)
                .Where(dependency => dependency.EndsWith(".shader", StringComparison.Ordinal))
                .Select(AssetDatabase.LoadAssetAtPath<Shader>))
                Check(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader),
                    "Compiled URP shader on the local graphics API.");
            var rigFields = new SerializedObject(rig);
            var telegraphQuad = (Mesh)rigFields.FindProperty("telegraphQuad").objectReferenceValue;
            var telegraphMaterial = (Material)rigFields.FindProperty("telegraphMaterial").objectReferenceValue;
            Check(telegraphQuad.vertexCount == 4 && telegraphQuad.bounds.center == Vector3.zero &&
                telegraphQuad.bounds.size == new Vector3(1, 0, 1) &&
                telegraphMaterial.shader.name == "ContractSlayers/Monolith Telegraph",
                "Danger masks use the centered unit ground quad and the Monolith telegraph shader.");
            var front = (Mesh)rigFields.FindProperty("shockFront").objectReferenceValue;
            var beam = (Mesh)rigFields.FindProperty("beamSleeve").objectReferenceValue;
            var meshes = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(front)).OfType<Mesh>().ToArray();
            Check(meshes.Length == 5 && meshes.Sum(mesh => (int)mesh.GetIndexCount(0) / 3) <= 700 &&
                meshes.All(mesh => mesh.subMeshCount == 1 &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal)),
                "Imported mineral meshes have UVs, normals and a bounded triangle count.");
            Check(Mathf.Abs(front.bounds.size.y) < .01f && Mathf.Abs(front.bounds.extents.x - 1) < .02f &&
                Mathf.Abs(beam.bounds.min.y) < .02f && Mathf.Abs(beam.bounds.max.y - 1) < .02f,
                "The ring stays on the ground and the beam spans exactly from origin to the clipped end.");
            var origin = new Vector3(0, 2.55f, 1.24f);
            Check(MonolithMarkers.BeamVisible(origin, origin + Vector3.forward * 5, Vector3.forward) &&
                !MonolithMarkers.BeamVisible(origin, origin, Vector3.forward) &&
                !MonolithMarkers.BeamVisible(origin, Vector3.zero, Vector3.forward),
                "A valid clipped beam draws; its zero-length end and reset position stay hidden.");
            int last = 0;
            Check(!MonolithMarkers.AcceptEvent(100, -.02f, .2f, ref last) &&
                MonolithMarkers.AcceptEvent(100, 0, .2f, ref last) &&
                !MonolithMarkers.AcceptEvent(100, .02f, .2f, ref last) &&
                !MonolithMarkers.AcceptEvent(99, .03f, .2f, ref last) &&
                !MonolithMarkers.AcceptEvent(101, .4f, .2f, ref last) &&
                MonolithMarkers.AcceptEvent(102, .1f, .2f, ref last), "Future, stale and replayed ticks cannot repeat visual bursts.");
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
