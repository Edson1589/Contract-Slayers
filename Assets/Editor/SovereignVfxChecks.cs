
using System;
using System.Linq;
using System.Reflection;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ContractSlayers.Editor
{
    public static class SovereignVfxChecks
    {
        private const BindingFlags Internals = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Type Presentation = typeof(SovereignIndicators);

        [MenuItem("Contract Slayers/Validate Ruin Sovereign VFX (Edit Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Edit Mode is required.");

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.SovereignPrefab);
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>(SovereignVfxSetup.RigPath).GetComponent<SovereignVfxRig>();
            var wiring = new SerializedObject(prefab.GetComponent<SovereignIndicators>());
            foreach (string name in new[] { "boss", "boundaryMaterial", "rigPrefab", "visuals", "modelSkin", "body", "coreAnchor",
                "crownAnchor", "leftPauldron", "rightPauldron", "leftFist", "rightFist", "leftFoot", "rightFoot" })
                Require(wiring.FindProperty(name).objectReferenceValue != null, "Missing " + name);

            var references = new SerializedObject(rig);
            foreach (string name in new[] { "ground", "seal", "fissure", "helix", "crescent", "waveFront", "spire", "lens", "aegis" })
            {
                var mesh = references.FindProperty(name).objectReferenceValue as Mesh;
                Require(mesh != null && mesh.HasVertexAttribute(VertexAttribute.TexCoord0) &&
                    mesh.HasVertexAttribute(VertexAttribute.Normal) && mesh.GetIndexCount(0) <= 1350, "Invalid VFX mesh " + name);
                if (name is "crescent" or "waveFront")
                    Require(mesh.bounds.center.z > 0, "Directional effect must face forward: " + name);
            }
            var floor = (Mesh)references.FindProperty("ground").objectReferenceValue;
            Require(Vector3.Distance(floor.bounds.size, new Vector3(2, 0, 2)) < .025f, "Ground FBX must import into XZ at unit radius.");
            foreach (string name in new[] { "groundMaterial", "energy", "mineral", "apparition", "ribbon", "refraction" })
            {
                var material = references.FindProperty(name).objectReferenceValue as Material;
                Require(material != null && material.shader.isSupported && !ShaderUtil.ShaderHasError(material.shader),
                    "Missing or broken VFX surface " + name);
            }

            var light = (Light)references.FindProperty("keyLight").objectReferenceValue;
            Require(rig.GetComponentsInChildren<Light>(true).Length == 1 && light.shadows == LightShadows.None && !light.enabled,
                "Ruin lighting is a single disabled, shadowless accent.");
            var volume = (Volume)references.FindProperty("bloom").objectReferenceValue;
            Require(volume.weight == 0 && volume.gameObject.layer == LayerMask.NameToLayer("TransparentFX") &&
                volume.sharedProfile.TryGet<Bloom>(out var bloom) && bloom.intensity.value < .4f && bloom.maxIterations.value <= 3,
                "The local camera bloom starts dormant and uses a bounded profile.");
            var emitters = rig.GetComponentsInChildren<ParticleSystem>(true);
            Require(emitters.Length == 3 && emitters.Sum(p => p.main.maxParticles) <= 320 &&
                emitters.All(p => !p.main.playOnAwake && !p.emission.enabled && p.main.simulationSpace == ParticleSystemSimulationSpace.World),
                "Three bounded, local burst emitters drive the encounter.");

            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.SovereignData);
            foreach (var actor in new[] { data.Sovereign.FracturePrefab, data.Sovereign.PillarPrefab,
                data.Sovereign.BladeGuardian, data.Sovereign.StaffGuardian })
            {
                var art = (GameObject)Call("VisualModel", null, actor);
                Require(art.GetComponentsInChildren<Renderer>().Length > 0 &&
                    art.GetComponentsInChildren<Collider>().Length == 0 && art.GetComponentsInChildren<NetworkBehaviour>().Length == 0,
                    "Pooled afterimages clone art without simulation components.");
            }
            CheckGeometry(data, prefab);
            CheckStamps();
            Debug.Log("Ruin Sovereign VFX verified in Edit Mode.");
        }

        private static void CheckGeometry(BossCombatDefinition data, GameObject prefab)
        {
            var volume = new ElementalVolume { Size = new Vector2(4.4f, 0) };
            foreach (var kind in new[] { RuinHazardKind.Vortex, RuinHazardKind.Meteor, RuinHazardKind.Fracture })
                Require(Mathf.Approximately((float)Call("HazardRadius", null, new RuinHazard { Kind = kind, Volume = volume }), 2.2f),
                    "Ground disc matches ElementalVolume.ResolveDisc.");
            volume.Size.x = data.Sovereign.KingdomEnd.Range;
            Require(Mathf.Approximately((float)Call("HazardRadius", null, new RuinHazard { Kind = RuinHazardKind.Sector, Volume = volume }),
                data.Sovereign.KingdomEnd.Range), "Kingdom End matches ResolveRing's sector radius.");

            foreach (int hz in new[] { 30, 60, 120 })
            {
                float delta = 1f / hz;
                int contact = CombatRules.Ticks(data.Stomp.Timing.Windup, delta);
                var band = (Vector2)Call("PulseBand", null, data, contact, delta, 0);
                Require(band.y > band.x &&
                    GuardianRules.InWave(Vector3.forward * ((band.x + band.y) * .5f), Vector3.zero,
                        GuardianRules.WaveRadius(data, contact - 1, delta), GuardianRules.WaveRadius(data, contact, delta), data.WaveThickness),
                    $"The expanding pulse follows the swept band at {hz} Hz.");
            }

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                var view = root.GetComponent<SovereignIndicators>();
                Call("Awake", view);
                var rotation = Quaternion.Euler(0, 37, 0);
                float radius = data.DoubleSlam.Range;
                Call("DrawCollapse", view, Vector3.zero, rotation, radius, .78f, false, false);
                foreach (string name in new[] { "attackBoundary", "innerBoundary" })
                {
                    var edge = (LineRenderer)Presentation.GetField(name, Internals).GetValue(view);
                    Require(edge.enabled && edge.positionCount > 32, "Both collapse caps are visible.");
                    for (int i = 0; i < edge.positionCount; i++)
                    {
                        var local = Quaternion.Inverse(rotation) * edge.GetPosition(i);
                        Require(Mathf.Abs(local.z) > LaterBossRules.CorridorHalfWidth - .001f &&
                            new Vector2(local.x, local.z).magnitude <= radius + .001f, "Collapse edge crossed a safe route.");
                    }
                }
                var sector = new RuinHazard
                {
                    Kind = RuinHazardKind.Sector,
                    Volume = new ElementalVolume { Size = new Vector2(data.Sovereign.KingdomEnd.Range, 0), Rotation = rotation }
                };
                var hazards = (Array)Presentation.GetField("hazards", Internals).GetValue(view);
                var site = hazards.GetValue(0);
                Call("DrawSite", view, site, sector, false, .73f, 0);
                var sectorEdge = (LineRenderer)site.GetType().GetField("Line", Internals).GetValue(site);
                Require(sectorEdge.enabled && sectorEdge.GetPosition(0).x == 0 && sectorEdge.GetPosition(0).z == 0,
                    "Kingdom End renders the two radial boundaries of its committed sector.");
                for (int i = 1; i < sectorEdge.positionCount - 1; i++)
                {
                    var local = Quaternion.Inverse(rotation) * sectorEdge.GetPosition(i);
                    Require(Mathf.Abs(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg) < data.Sovereign.SectorArc * .5f + .01f,
                        "Kingdom End's warning crossed into a safe sector.");
                }
                Call("ResetView", view);
                Require(root.GetComponentsInChildren<LineRenderer>(true)
                    .Where(r => r.name is "Committed attack edge" or "Secondary attack edge").All(r => !r.enabled),
                    "Ending or restarting clears attack indicators.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void CheckStamps()
        {
            object[] args = { 41, 40, int.MinValue };
            var method = Presentation.GetMethod("ReachedNewStamp", Internals);
            Require(!(bool)method.Invoke(null, args), "Future event remains pending.");
            args[1] = 41;
            Require((bool)method.Invoke(null, args) && (int)args[2] == 41, "Reached event is recorded.");
            Require(!(bool)method.Invoke(null, args), "Duplicate state snapshots cannot replay the event.");
            args[0] = 40;
            Require(!(bool)method.Invoke(null, args), "Older snapshots cannot replay a phase or impact.");
            args[0] = args[1] = 54;
            Require((bool)method.Invoke(null, args), "Consecutive events are independent.");
        }

        private static object Call(string name, object target, params object[] args) =>
            Presentation.GetMethod(name, Internals).Invoke(target, args);

        private static void Require(bool condition, string detail)
        {
            if (!condition) throw new InvalidOperationException(detail);
        }
    }
}
