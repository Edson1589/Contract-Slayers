using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers.Editor
{
    public static class HunterVfxChecks
    {
        private const string Art = "Assets/08_VFX/Hunter/";
        private const string HunterPath = "Assets/02_Prefabs/Player/Hunter.prefab";

        [MenuItem("Contract Slayers/VFX/Check Hunter")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Hunter VFX checks require Edit Mode.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HunterPath);
            var kit = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "HunterVfx.prefab").GetComponent<HunterVfxRig>();
            var visual = new SerializedObject(prefab.GetComponent<HunterCombatVisuals>());
            var bound = visual.FindProperty("effects").objectReferenceValue as HunterVfxRig;
            Require(bound != null && bound.IsConfigured && PrefabUtility.GetCorrespondingObjectFromSource(bound) == kit,
                "The gameplay Hunter must use the authored VFX prefab.");
            var bladeBase = Anchor(visual, "bladeBase");
            var bladeTip = Anchor(visual, "bladeTip");
            var sword = Anchor(visual, "swordPivot");
            Require(bladeBase.IsChildOf(sword) && bladeTip.IsChildOf(sword) &&
                Vector3.Distance(bladeBase.position, bladeTip.position) > .5f &&
                Anchor(visual, "shieldFace").IsChildOf(Anchor(visual, "shieldPivot")) &&
                Anchor(visual, "leftFoot") != Anchor(visual, "rightFoot") &&
                Anchor(visual, "flaskHand") != null && prefab.transform.Find("ActionIndicator") == null,
                "Use the animated weapon and rig anchors, with no provisional action indicator.");

            var meshes = AssetDatabase.LoadAllAssetsAtPath(Art + "HunterVfx.fbx").OfType<Mesh>().ToArray();
            Require(meshes.Length == 10 && meshes.Sum(mesh => (int)mesh.GetIndexCount(0) / 3) <= 1900 &&
                meshes.All(mesh => mesh.subMeshCount == 1 && mesh.HasVertexAttribute(VertexAttribute.Normal) &&
                    mesh.HasVertexAttribute(VertexAttribute.TexCoord0)),
                "The imported VFX kit must contain ten lightweight, UV-mapped meshes with normals.");
            var cut = meshes.Single(mesh => mesh.name == "Hunter_Cut");
            Require(cut.bounds.max.z is > .95f and < 1.05f && cut.bounds.min.z > 0,
                "Corte and Juramento require a unit crescent pointing along Unity +Z.");

            var data = new SerializedObject(kit);
            var cues = data.FindProperty("cues");
            var usedMeshes = Enumerable.Range(0, cues.arraySize)
                .Select(i => cues.GetArrayElementAtIndex(i).FindPropertyRelative("Mesh").objectReferenceValue).ToArray();
            Require(usedMeshes.All(mesh => mesh != null) && meshes.Where(m => m.name != "Hunter_Chip").All(usedMeshes.Contains),
                "Every authored cue must have a mesh, and every energy mesh must be in use.");
            var emitters = kit.GetComponentsInChildren<ParticleSystem>(true);
            Require(emitters.Length == 4 && emitters.Sum(p => p.main.maxParticles) <= 104 &&
                emitters.All(p => !p.main.playOnAwake && !p.emission.enabled && !p.collision.enabled &&
                    p.main.simulationSpace == ParticleSystemSimulationSpace.World &&
                    p.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name == "ContractSlayers/Hunter Particles") &&
                kit.GetComponentsInChildren<Collider>(true).Length == 0 &&
                kit.GetComponentsInChildren<Fusion.NetworkBehaviour>(true).Length == 0,
                "VFX cannot affect gameplay or exceed the configured particle budget.");
            foreach (string name in new[] { "HunterEnergy", "HunterParticles" })
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(Art + name + ".shader");
                Require(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader) &&
                    shader.renderQueue < (int)RenderQueue.Transparent - 20, "Invalid Hunter VFX shader or warning order: " + name);
            }

            Require(HunterCombatVisuals.SurfaceFrom("IronGrate", "Heath") == HunterVfxSurface.Metal &&
                HunterCombatVisuals.SurfaceFrom("OakPlank", "Crypt") == HunterVfxSurface.Wood &&
                HunterCombatVisuals.SurfaceFrom("Flagstone", "AshGuardianArena") == HunterVfxSurface.Stone &&
                HunterCombatVisuals.SurfaceFrom("ClearingFloor", "Heath") == HunterVfxSurface.Grass &&
                HunterCombatVisuals.SurfaceFrom("CourtyardFloor", "AshGuardianArena") == HunterVfxSurface.Ash,
                "Use contact surface labels before arena fallbacks.");
            CheckLifetime(kit);
            Debug.Log("Hunter VFX checks passed: prefab, anchors, ten imported meshes, two URP shaders, surfaces, bounded pooling and cleanup. Edit Mode only.");
        }

        private static Transform Anchor(SerializedObject source, string field) =>
            (Transform)source.FindProperty(field).objectReferenceValue;

        private static void CheckLifetime(HunterVfxRig asset)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            Mesh generated = null;
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(asset.gameObject, scene);
                var rig = root.GetComponent<HunterVfxRig>();
                rig.Initialize();
                var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
                var sweep = renderers.Single(r => r.name == "Blade sweep");
                generated = sweep.GetComponent<MeshFilter>().sharedMesh;
                rig.SampleBlade(HunterAction.Light2, 12, Vector3.up, Vector3.up + Vector3.forward, 0, false, false, false);
                var tip = new Vector3(1, 1, .8f);
                rig.SampleBlade(HunterAction.Light2, 12, Vector3.up, tip, .025f, false, false, false);
                root.transform.position += Vector3.right * 2;
                rig.Advance(.05f);
                Require(sweep.enabled && generated.GetIndexCount(0) == 6 &&
                    Vector3.Distance(sweep.transform.TransformPoint(generated.vertices[3]), tip) < .001f,
                    "The rendered ribbon must stay on the sampled world path when the Hunter moves.");
                rig.SampleBlade(HunterAction.Light3, 13, Vector3.up, tip, .08f, false, false, false);
                rig.Advance(.09f);
                Require(!sweep.enabled, "The next strike must not connect the ribbon across unrelated poses.");

                for (int i = 0; i < 18; i++)
                    rig.Burst(HunterVfxCue.CutGlint, Vector3.right * i, Quaternion.identity, .09f);
                rig.Burst(HunterVfxCue.Parry, Vector3.up, Quaternion.identity, .09f);
                rig.Hold(HunterVfxLoop.Flask, HunterVfxCue.Flask, Vector3.up, Quaternion.identity, 1, 1);
                rig.Spray(HunterVfxParticle.Spark, Vector3.zero, Vector3.up, Color.white, 15, 1, .1f, .25f, true);
                Require(root.GetComponentsInChildren<ParticleSystem>().Single(p => p.name == "Sparks").particleCount == 2 &&
                    renderers.Count(item => item.enabled) == 10, "Use the fixed mesh pool and reduced-motion particle limit.");
                rig.Hide(HunterVfxLoop.Flask);
                rig.Advance(.8f);
                Require(renderers.All(item => !item.enabled), "Impacts must expire and an interrupted flask must stop drawing.");
                rig.Clear();
                Require(root.GetComponentsInChildren<ParticleSystem>().All(p => p.particleCount == 0),
                    "Reset and defeat must clear emitted particles immediately.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                if (generated != null) UnityEngine.Object.DestroyImmediate(generated);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
