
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
            foreach (string name in new[] { "boss", "rigPrefab", "visuals", "modelSkin", "body", "coreAnchor",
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
            foreach (var kind in new[] { RuinHazardKind.Vortex, RuinHazardKind.Meteor })
                Require(Mathf.Approximately((float)Call("HazardRadius", null, new RuinHazard { Kind = kind, Volume = volume }), 2.2f),
                    "Ground disc matches ElementalVolume.ResolveDisc.");
            volume.Size.x = data.Sovereign.KingdomEnd.Range;
            Require(Mathf.Approximately((float)Call("HazardRadius", null, new RuinHazard { Kind = RuinHazardKind.Sector, Volume = volume }),
                data.Sovereign.KingdomEnd.Range), "Kingdom End matches ResolveRing's sector radius.");

            for (int phase = 1; phase <= data.Tactics.Phases.Length; phase++)
            {
                var timing = data.StrikeTiming(BossPattern.Stomp, 0, phase);
                foreach (int hz in new[] { 30, 60, 120 })
                {
                    float delta = 1f / hz;
                    int contact = CombatRules.Ticks(timing.Windup, delta);
                    var band = (Vector2)Call("PulseBand", null, data, contact, delta, 0, timing);
                    Require(band.y > band.x &&
                        GuardianRules.InWave(Vector3.forward * ((band.x + band.y) * .5f), Vector3.zero,
                            GuardianRules.WaveRadius(data, contact - 1, delta, timing: timing),
                            GuardianRules.WaveRadius(data, contact, delta, timing: timing), data.WaveThickness),
                        $"The expanding pulse follows the swept band in phase {phase} at {hz} Hz.");
                }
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
                var collapseMark = Mark(view, "attackMark");
                var collapse = CheckMark(collapseMark, Vector3.zero, rotation, Vector2.one * radius);
                Require(Mathf.Approximately(collapse.GetVector("_Rule").y, LaterBossRules.CorridorHalfWidth),
                    "Collapse reserves the authored corridor at the center of the mark.");

                var sector = new RuinHazard
                {
                    Kind = RuinHazardKind.Sector,
                    Volume = new ElementalVolume { Size = new Vector2(data.Sovereign.KingdomEnd.Range, 0), Rotation = rotation }
                };
                var hazards = (Array)Presentation.GetField("hazards", Internals).GetValue(view);
                var site = hazards.GetValue(0);
                Call("DrawSite", view, site, sector, false, .73f, 0);
                var sectorMark = Mark(site, "Floor");
                var footprint = CheckMark(sectorMark, Vector3.zero, rotation, Vector2.one * sector.Volume.Size.x)
                    .GetVector("_Footprint");
                float halfArc = data.Sovereign.SectorArc * .5f * Mathf.Deg2Rad;
                Require(Mathf.Approximately(footprint.z, Mathf.Sin(halfArc)) && Mathf.Approximately(footprint.w, Mathf.Cos(halfArc)),
                    "Kingdom End clips the new rim and glyph to the committed sector.");

                var lane = hazards.GetValue(1);
                var start = new Vector3(2, .1f, 3);
                var path = new ElementalVolume
                {
                    Shape = ElementalShape.Box, Origin = start, Destination = start + rotation * Vector3.forward * 12,
                    Rotation = rotation, Size = new Vector2(.9f, .44f), StartTick = 100, EndTick = 132
                };
                var wave = new RuinHazard { Kind = RuinHazardKind.Wave, Volume = path };
                Presentation.GetField("reduced", Internals).SetValue(view, true);
                Presentation.GetField("delta", Internals).SetValue(view, 1f / 60f);
                Presentation.GetField("clock", Internals).SetValue(view, 2f);
                Presentation.GetField("tick", Internals).SetValue(view, 120);
                Call("DrawProjectile", view, lane, wave, false, .63f, 1);
                var laneMark = Mark(lane, "Floor");
                var warning = CheckMark(laneMark, (path.Origin + path.Destination) * .5f, rotation,
                    new Vector2(path.Size.x * .5f, (12 + path.Size.y) * .5f));
                Require(Mathf.Approximately(warning.GetVector("_Rule").z, 0) &&
                    Vector4.Distance(warning.GetVector("_Control"), new Vector4(1, .63f, 0, 1)) < .001f,
                    "Reduced motion keeps the lane and committed progress with a static pattern.");
                Call("DrawProjectile", view, lane, wave, true, 1f, 1);
                var before = path.Position(119);
                var after = path.Position(120);
                var contact = CheckMark(laneMark, (before + after) * .5f, rotation,
                    new Vector2(path.Size.x * .5f, (Vector3.Distance(before, after) + path.Size.y) * .5f));
                Require(contact.GetVector("_Control").z == 1 && laneMark.sortingOrder > sectorMark.sortingOrder,
                    "The moving contact box is distinct from a queued warning.");

                var waveLanes = (Array)Presentation.GetField("waves", Internals).GetValue(view);
                Require(waveLanes.Length == 10, "The wave warns ten directions.");
                wave.Volume.StartTick = 130;
                wave.Volume.EndTick = 190;
                wave.WarningTick = 100;
                wave.Variant = (1 << waveLanes.Length) - 1;
                Call("DrawWaveLanes", view, wave, false);
                var pivot = start - rotation * Vector3.forward * 2;
                var expectedHalfSize = new Vector2(path.Size.x * .5f, (12 + path.Size.y) * .5f);
                for (int i = 0; i < waveLanes.Length; i++)
                {
                    var facing = Quaternion.Euler(0, i * 36, 0) * rotation;
                    var center = pivot + facing * Vector3.forward * 8;
                    CheckMark(Mark(waveLanes.GetValue(i), "Floor"), center, facing, expectedHalfSize);
                }
                wave.Variant &= ~(1 << 4);
                Call("DrawWaveLanes", view, wave, false);
                Require(!Mark(waveLanes.GetValue(4), "Floor").enabled && Mark(waveLanes.GetValue(5), "Floor").enabled,
                    "Stopping one lane leaves the other warnings in place.");

                var walls = (Array)Presentation.GetField("fractures", Internals).GetValue(view);
                var wall = walls.GetValue(0);
                var fracture = new RuinHazard
                {
                    Kind = RuinHazardKind.Fracture, Volume = new ElementalVolume
                    {
                        Shape = ElementalShape.Box, Size = SovereignCombat.FractureSize, Rotation = rotation
                    }
                };
                Call("DrawSite", view, wall, fracture, false, .38f, 0);
                var fractureMark = Mark(wall, "Floor");
                var crystal = CheckMark(fractureMark, Vector3.zero, rotation, SovereignCombat.FractureSize * .5f);
                Require(crystal.GetVector("_Control").w == 3, "A crystal line uses its own rectangular ground pattern.");
                Call("ResetView", view);
                Require(!collapseMark.enabled && !sectorMark.enabled && !laneMark.enabled && !fractureMark.enabled,
                    "Ending or restarting clears the ground marks.");
                foreach (var waveLane in waveLanes)
                    Require(!Mark(waveLane, "Floor").enabled, "Ending or restarting clears every wave lane.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static MeshRenderer Mark(object target, string field)
        {
            var layer = target.GetType().GetField(field, Internals).GetValue(target);
            return (MeshRenderer)layer.GetType().GetField("Renderer", Internals).GetValue(layer);
        }

        private static MaterialPropertyBlock CheckMark(MeshRenderer renderer, Vector3 center, Quaternion rotation, Vector2 halfSize)
        {
            var mark = renderer.transform;
            var offset = mark.position - center;
            Require(renderer.enabled && offset.y is > .08f and < .13f &&
                new Vector2(offset.x, offset.z).sqrMagnitude < .000001f && Quaternion.Angle(mark.rotation, rotation) < .05f &&
                Vector3.Distance(mark.lossyScale, new Vector3(halfSize.x, 1, halfSize.y)) < .001f,
                "Ground mesh matches the position and extent of the committed attack.");
            var paint = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(paint);
            var footprint = paint.GetVector("_Footprint");
            Require(Vector2.Distance(new Vector2(footprint.x, footprint.y), halfSize) < .001f,
                "Ground shader uses the same extent as the mesh.");
            return paint;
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
