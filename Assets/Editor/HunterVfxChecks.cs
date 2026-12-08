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
            var profiles = Enumerable.Range(0, cues.arraySize).Select(cues.GetArrayElementAtIndex).ToArray();
            var usedMeshes = profiles.Select(cue => cue.FindPropertyRelative("Mesh").objectReferenceValue).ToArray();
            Require(usedMeshes.All(mesh => mesh != null) && meshes.Where(m => m.name != "Hunter_Chip").All(usedMeshes.Contains),
                "Every authored cue must have a mesh, and every energy mesh must be in use.");
            Require(profiles.All(cue => cue.FindPropertyRelative("Color").colorValue.a > 0 &&
                cue.FindPropertyRelative("Accent").colorValue.a > 0 && cue.FindPropertyRelative("Flame").floatValue is >= 0 and <= 1),
                "All cues must have an authored body, core and flame amount.");
            Require(profiles[(int)HunterVfxCue.Evade].FindPropertyRelative("Rise").floatValue > 0 &&
                profiles[(int)HunterVfxCue.DashWake].FindPropertyRelative("Rise").floatValue > 0,
                "Dash flames need volume at takeoff and along the wake.");
            Require(HunterCombatVisuals.DashWakeSamples(0, 0) == 0 &&
                HunterCombatVisuals.DashWakeSamples(.55f, 0) == 1 &&
                HunterCombatVisuals.DashWakeSamples(3, 0) == 4 &&
                HunterCombatVisuals.DashWakeSamples(3, 3) == 1 &&
                HunterCombatVisuals.DashWakeSamples(3, 4) == 0,
                "Dash wake samples must follow traveled distance and stay within the per-dash budget.");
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
            Debug.Log("Hunter VFX checks passed: prefab, anchors, flame profiles, URP shaders, dash wake budget, bounded pooling and cleanup. Edit Mode only.");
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
                rig.ReducedMotion = true;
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
                var properties = new MaterialPropertyBlock();
                int motionId = Shader.PropertyToID("_Motion");
                sweep.GetPropertyBlock(properties);
                Require(properties.GetFloat(motionId) == 0, "Reduced motion must stop animated shader flow.");
                rig.ReducedMotion = false;
                rig.Advance(.055f);
                sweep.GetPropertyBlock(properties);
                float extension = Vector3.Distance(sweep.transform.TransformPoint(generated.vertices[3]), tip);
                Require(extension is > .03f and < .16f && properties.GetFloat(motionId) == 1,
                    "The outer flame edge must stay close to the blade's sampled path.");
                rig.SampleBlade(HunterAction.Light3, 13, Vector3.up, tip, .08f, false, false, false);
                rig.Advance(.09f);
                Require(!sweep.enabled, "The next strike must not connect the ribbon across unrelated poses.");

                rig.Burst(HunterVfxCue.DashWake, Vector3.zero, Quaternion.identity, .09f);
                rig.Advance(.13f);
                var wake = renderers.Single(renderer => renderer.enabled &&
                    renderer.GetComponent<MeshFilter>().sharedMesh?.name == "Hunter_Wake");
                wake.GetPropertyBlock(properties);
                Require(properties.GetFloat(Shader.PropertyToID("_Rise")) > 0 &&
                    wake.localBounds.size.y > wake.GetComponent<MeshFilter>().sharedMesh.bounds.size.y,
                    "The pooled dash wake needs room for its elevated flame geometry.");
                for (int i = 0; i < 18; i++)
                    rig.Burst(HunterVfxCue.CutGlint, Vector3.right * i, Quaternion.identity, .13f);
                rig.Burst(HunterVfxCue.Parry, Vector3.up, Quaternion.identity, .13f);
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
