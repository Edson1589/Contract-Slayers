using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers.Editor
{
    public static class HeathVfxChecks
    {
        private const string Art = "Assets/08_VFX/HeathFang/";

        [MenuItem("Contract Slayers/VFX/Check Heath Fang")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Heath VFX checks require Edit Mode.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeastSetup.PrefabPath);
            var bound = new SerializedObject(prefab.GetComponent<BeastVisuals>()).FindProperty("effects").objectReferenceValue as HeathFangEffects;
            var kit = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "HeathFangVfx.prefab").GetComponent<HeathFangEffects>();
            Require(bound && bound.IsConfigured && PrefabUtility.GetCorrespondingObjectFromSource(bound) == kit,
                "The Heath encounter must reference the authored, complete VFX prefab.");
            Require(kit.GetComponentsInChildren<Collider>(true).Length == 0 &&
                kit.GetComponentsInChildren<NetworkBehaviour>(true).Length == 0 && kit.GetComponentsInChildren<AudioSource>(true).Length == 0,
                "VFX prefab must contain no gameplay, network or sound components.");

            var particles = kit.GetComponentsInChildren<ParticleSystem>(true);
            Require(particles.Length == 4 && particles.Sum(p => p.main.maxParticles) <= 300 &&
                particles.All(p => !p.main.playOnAwake && !p.emission.enabled &&
                    p.main.simulationSpace == ParticleSystemSimulationSpace.World),
                "The four pooled emitters must be bounded and emit only on demand.");
            var serialized = new SerializedObject(kit);
            var ground = serialized.FindProperty("warningMesh").objectReferenceValue as Mesh;
            var groundMaterial = serialized.FindProperty("warningMaterial").objectReferenceValue as Material;
            var flowMaterial = (Material)serialized.FindProperty("flowMaterial").objectReferenceValue;
            Require(ground && ground.vertexCount == 4 && ground.GetIndexCount(0) == 6 &&
                ground.bounds.size == new Vector3(1, 0, 1) && ground.HasVertexAttribute(VertexAttribute.TexCoord0) &&
                groundMaterial && groundMaterial.shader.name == "ContractSlayers/Heath Telegraph" &&
                groundMaterial.renderQueue < flowMaterial.renderQueue,
                "Heath warnings need one unit XZ quad and the dedicated shader below decorative VFX.");
            var ribbon = serialized.FindProperty("trailPrefab").objectReferenceValue as TrailRenderer;
            Require(ribbon && !ribbon.emitting && !ribbon.autodestruct && ribbon.time <= .25f && ribbon.minVertexDistance >= .05f,
                "The shared ribbon must remain idle until requested and have a bounded tail.");

            var pack = AssetDatabase.LoadAssetAtPath<GameObject>(HeathCombatSetup.SummonPath).GetComponent<EncounterSummon>();
            var body = new SerializedObject(pack).FindProperty("visualBody").objectReferenceValue as SkinnedMeshRenderer;
            Require(body && body.sharedMaterial.shader.name == "ContractSlayers/Heath Bark" &&
                Mathf.Approximately(body.sharedMaterial.GetFloat("_Coat"), 1),
                "Packling birth and expiry need the textured bark dissolve.");

            var meshes = AssetDatabase.LoadAllAssetsAtPath(Art + "HeathFangEffects.fbx").OfType<Mesh>().ToArray();
            Require(meshes.Length == 13 && meshes.Sum(mesh => (int)mesh.GetIndexCount(0) / 3) < 2700 &&
                meshes.All(mesh => mesh.subMeshCount == 1 && mesh.HasVertexAttribute(VertexAttribute.TexCoord0) &&
                    mesh.HasVertexAttribute(VertexAttribute.Normal)), "Verify topology, UVs, normals and the FBX triangle budget.");
            Require(meshes.Single(mesh => mesh.name.EndsWith("_Quill", StringComparison.Ordinal)).bounds.size.z > .95f &&
                meshes.Single(mesh => mesh.name.EndsWith("_Rake", StringComparison.Ordinal)).bounds.center.z > .18f,
                "Quill and rake must face Unity +Z with unit-scale import.");
            foreach (string name in new[] { "HeathFlow", "HeathBark", "HeathParticles", "HeathTelegraph" })
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(Art + name + ".shader");
                Require(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "Shader failed to compile: " + name);
            }

            var shot = new HeathHazard
            {
                Kind = HeathHazardKind.Quill, Launch = Vector3.up * 2, Center = Vector3.forward * 7, LaunchTick = 80, ImpactTick = 120
            };
            var neighbor = shot;
            neighbor.Center += Vector3.right * 2;
            Require(HeathFangEffects.SameHazard(shot, shot) && !HeathFangEffects.SameHazard(shot, neighbor),
                "Compacted hazard slots need an identity that distinguishes simultaneous impacts.");
            Require(HeathFangEffects.QuillPosition(shot, 80, 4, out var launch) == shot.Launch &&
                HeathFangEffects.QuillPosition(shot, 100, 4, out _) == (shot.Center + shot.Launch) * .5f + Vector3.up * 4 &&
                HeathFangEffects.QuillPosition(shot, 120, 4, out var land) == shot.Center && launch.y > 0 && land.y < 0,
                "Quill head and ribbon must follow the replicated arc to its actual landing tick.");
            var spineOffset = new Vector3(.2f, .45f, .85f);
            Require(HeathFangEffects.QuillPosition(shot, 80, 4, out _, spineOffset) == shot.Launch + spineOffset &&
                HeathFangEffects.QuillPosition(shot, 120, 4, out _, spineOffset) == shot.Center,
                "The shoulder launch socket must leave the replicated landing point intact.");
            int stamp = int.MinValue;
            Require(HeathFangEffects.AcceptStamp(120, ref stamp) && !HeathFangEffects.AcceptStamp(120, ref stamp) &&
                !HeathFangEffects.AcceptStamp(119, ref stamp) && HeathFangEffects.AcceptStamp(121, ref stamp),
                "Reobserving the same or an older tick must not replay a VFX burst.");

            Debug.Log("Heath Fang VFX checks passed: prefab, packling, imported meshes, ground telegraphs, URP shaders, budgets and timing.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
