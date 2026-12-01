
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class SovereignVfxSetup
    {
        internal const string Directory = "Assets/08_VFX/RuinSovereign/";
        internal const string RigPath = Directory + "RuinSovereignVfx.prefab";
        internal const string ModelsPath = Directory + "RuinSovereignEffects.fbx";
        private const string FlowPath = Directory + "RuinFlowMasks.png";
        private const string Crypt = "Assets/08_VFX/CryptExecutioner/";
        private const string Refraction = "Assets/08_VFX/MonolithSentinel/MonolithRefraction.mat";

        [MenuItem("Contract Slayers/Setup Ruin Sovereign VFX")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Edit Mode is required.");

            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelsPath);
            if (importer.importAnimation || !importer.bakeAxisConversion || importer.importCameras || importer.importLights ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.animationType != ModelImporterAnimationType.None)
            {
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.bakeAxisConversion = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }
            var texture = (TextureImporter)AssetImporter.GetAtPath(FlowPath);
            if (texture.sRGBTexture || texture.wrapMode != TextureWrapMode.Repeat || texture.maxTextureSize != 128 ||
                texture.textureCompression != TextureImporterCompression.Uncompressed)
            {
                texture.sRGBTexture = false;
                texture.wrapMode = TextureWrapMode.Repeat;
                texture.maxTextureSize = 128;
                texture.textureCompression = TextureImporterCompression.Uncompressed;
                texture.SaveAndReimport();
            }

            var art = AssetDatabase.LoadAllAssetsAtPath(ModelsPath).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            var flow = AssetDatabase.LoadAssetAtPath<Texture2D>(FlowPath);
            var ground = Surface("RuinGround", "Contract Slayers/Ruin/Ground", "_RuinFlow", flow);
            var energy = Surface("RuinEnergy", "Contract Slayers/Ruin/Energy", "_RuinFlow", flow);
            var mineral = Surface("RuinMineral", "Contract Slayers/Ruin/Mineral", "_RuinFlow", flow);
            var apparition = Surface("RuinApparition", "Contract Slayers/Crypt/Apparition", "_CryptPatterns", flow);
            var ribbon = AssetDatabase.LoadAssetAtPath<Material>(Crypt + "CryptRibbon.mat");
            var refraction = AssetDatabase.LoadAssetAtPath<Material>(Refraction);

            bool existing = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath) != null;
            var preview = existing ? default : EditorSceneManager.NewPreviewScene();
            var root = existing ? PrefabUtility.LoadPrefabContents(RigPath) : new GameObject("RuinSovereignVfx");
            try
            {
                if (!existing) SceneManager.MoveGameObjectToScene(root, preview);
                var rig = root.GetComponent<SovereignVfxRig>();
                if (rig == null) rig = root.AddComponent<SovereignVfxRig>();
                var dust = Emitter(root.transform, "Stone dust and spectral smoke", Crypt + "CryptMist.mat", 72, .02f, null, 1.45f);
                var sparks = Emitter(root.transform, "Ruin sparks", Crypt + "CryptSouls.mat", 152, .28f, null, .20f);
                var chips = Emitter(root.transform, "Ruin mineral splinters", Crypt + "CryptBoneSplinters.mat", 96, .93f, art["RuinChip"], .53f);
                var lightRoot = Child(root.transform, "Shadowless royal accent");
                var light = lightRoot.GetComponent<Light>();
                if (light == null) light = lightRoot.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.intensity = .30f;
                light.range = 12;
                light.enabled = false;
                var post = Child(root.transform, "Ruin arena bloom");
                post.layer = LayerMask.NameToLayer("TransparentFX");
                var volume = post.GetComponent<Volume>();
                if (volume == null) volume = post.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 8;
                volume.weight = 0;
                volume.sharedProfile = BloomProfile();

                Bind(rig, ("ground", art["RuinGround"]), ("seal", art["RuinSeal"]), ("fissure", art["RuinFissure"]),
                    ("helix", art["RuinHelix"]), ("crescent", art["RuinCrescent"]), ("waveFront", art["RuinWaveFront"]),
                    ("spire", art["RuinSpire"]), ("lens", art["RuinLens"]), ("aegis", art["RuinAegis"]),
                    ("groundMaterial", ground), ("energy", energy), ("mineral", mineral), ("apparition", apparition),
                    ("ribbon", ribbon), ("refraction", refraction), ("dust", dust), ("sparks", sparks), ("chips", chips),
                    ("keyLight", light), ("bloom", volume));
                PrefabUtility.SaveAsPrefabAsset(root, RigPath);
            }
            finally
            {
                if (existing) PrefabUtility.UnloadPrefabContents(root);
                else EditorSceneManager.ClosePreviewScene(preview);
            }

            var boss = PrefabUtility.LoadPrefabContents(FinalBossSetup.SovereignPrefab);
            try
            {
                var indicators = boss.GetComponent<SovereignIndicators>();
                var body = boss.transform.Find("GuardianVisualRoot");
                var rig = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath).GetComponent<SovereignVfxRig>();
                Bind(indicators, ("rigPrefab", rig), ("body", body), ("coreAnchor", body.Find("Core")),
                    ("coreShutter", body.Find("CoreCoverPivot/CoreShutter").GetComponent<Renderer>()),
                    ("leftFist", body.Find("ArmPivot0/StoneFist")), ("rightFist", body.Find("ArmPivot1/StoneFist")),
                    ("leftFoot", body.Find("LegPivot0/Foot")), ("rightFoot", body.Find("LegPivot1/Foot")));
                PrefabUtility.SaveAsPrefabAsset(boss, FinalBossSetup.SovereignPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(boss); }

            Debug.Log("Ruin Sovereign VFX rig, materials and combat prefab are wired.");
        }

        private static Material Surface(string filename, string shaderName, string property, Texture2D texture)
        {
            string path = Directory + filename + ".mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Missing shader " + shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture(property, texture);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static VolumeProfile BloomProfile()
        {
            string path = Directory + "RuinArenaBloom.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            if (!profile.TryGet<Bloom>(out var bloom))
            {
                bloom = profile.Add<Bloom>();
                bloom.name = "Ruin Bloom";
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.threshold.Override(1.22f);
            bloom.intensity.Override(.31f);
            bloom.scatter.Override(.42f);
            bloom.clamp.Override(4.2f);
            bloom.maxIterations.Override(3);
            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        private static ParticleSystem Emitter(Transform root, string name, string materialPath, int count,
            float gravity, Mesh mesh, float sizeAtEnd)
        {
            var child = Child(root, name);
            var particles = child.GetComponent<ParticleSystem>();
            if (particles == null) particles = child.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = count;
            main.gravityModifier = gravity;
            main.duration = 2;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = particles.emission; emission.enabled = false;
            var shape = particles.shape; shape.enabled = false;
            var sizes = particles.sizeOverLifetime;
            sizes.enabled = true;
            sizes.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .72f, 1, sizeAtEnd));
            var colors = particles.colorOverLifetime;
            colors.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.25f, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.65f, .59f),
                    new GradientAlphaKey(0, 1) });
            colors.color = fade;
            var spin = particles.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-1.75f, 1.75f);

            var render = particles.GetComponent<ParticleSystemRenderer>();
            render.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            render.shadowCastingMode = ShadowCastingMode.Off;
            render.receiveShadows = false;
            render.lightProbeUsage = LightProbeUsage.Off;
            render.renderMode = mesh != null ? ParticleSystemRenderMode.Mesh :
                count > 100 ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            render.lengthScale = 1.65f;
            render.velocityScale = .38f;
            render.maxParticleSize = .25f;
            if (mesh != null) render.mesh = mesh;
            render.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV
            });
            return particles;
        }

        private static GameObject Child(Transform parent, string name)
        {
            var found = parent.Find(name);
            if (found != null) return found.gameObject;
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static void Bind(UnityEngine.Object component, params (string Name, UnityEngine.Object Asset)[] bindings)
        {
            var serialized = new SerializedObject(component);
            foreach (var (name, asset) in bindings)
            {
                if (asset == null) throw new InvalidOperationException("Missing Ruin VFX binding " + name);
                serialized.FindProperty(name).objectReferenceValue = asset;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
