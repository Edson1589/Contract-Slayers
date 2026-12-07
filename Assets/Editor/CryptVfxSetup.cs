using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class CryptVfxSetup
    {
        internal const string Folder = "Assets/08_VFX/CryptExecutioner/";
        internal const string PrefabPath = Folder + "CryptVfx.prefab";
        internal const string MeshPath = "Assets/05_Art/Characters/CryptExecutioner/VFX/CryptExecutionerVfx.fbx";
        private const string ShaderPrefix = "Contract Slayers/Crypt/";
        private const string EchoMaterial = "Assets/03_Materials/CryptCombat/MAT_Crypt_Echo.mat";
        private const string GemMaterial = "Assets/03_Materials/CryptCombat/MAT_Crypt_Amethyst.mat";
        private const string BoneMaterial = "Assets/03_Materials/CryptCombat/MAT_Crypt_Bone.mat";

        [MenuItem("Contract Slayers/Setup/Crypt VFX (Edit Mode)")]
        public static void Apply()
        {
            MonolithCombatSetup.RequireEditMode();
            var importer = (ModelImporter)AssetImporter.GetAtPath(MeshPath);
            if (importer == null) throw new InvalidOperationException("Missing crypt VFX FBX.");
            if (importer.importAnimation || importer.importCameras || importer.importLights ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }
            var meshes = AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            var mask = ImportMask();
            var energy = SaveMaterial(Folder + "CryptEnergy.mat", "Energy");
            var warning = SaveMaterial(Folder + "CryptWarning.mat", "Warning");
            var apparition = SaveMaterial(EchoMaterial, "Apparition");
            apparition.SetColor("_Tint", new Color(.089f, .045f, .23f));
            apparition.SetColor("_Core", new Color(.56f, .83f, 1.55f));
            apparition.SetFloat("_Fade", .68f);
            apparition.SetFloat("_Reveal", 1);
            apparition.SetVector("_CryptHeight", new Vector4(0, .36f, 0, 0));
            apparition.SetFloat("_Refract", 0);
            var smoke = SaveMaterial(Folder + "CryptMist.mat", "Particles", 0);
            var spirits = SaveMaterial(Folder + "CryptSouls.mat", "Particles", 1);
            var splinters = SaveMaterial(Folder + "CryptBoneSplinters.mat", "Particles", 2);
            var ribbon = SaveMaterial(Folder + "CryptRibbon.mat", "Particles", 3);
            var gem = AssetDatabase.LoadAssetAtPath<Material>(GemMaterial);
            gem.EnableKeyword("_EMISSION");
            gem.SetColor("_EmissionColor", new Color(.28f, .16f, .55f));
            EditorUtility.SetDirty(gem);
            foreach (var material in new[] { energy, apparition, smoke, warning })
            {
                material.SetTexture("_CryptPatterns", mask);
                EditorUtility.SetDirty(material);
            }

            var boss = PrefabUtility.LoadPrefabContents(FinalBossSetup.ExecutionerPrefab);
            try
            {
                var animator = boss.GetComponentInChildren<Animator>();
                var clips = animator.runtimeAnimatorController.animationClips;
                var stage = EditorSceneManager.NewPreviewScene();
                try
                {
                    var root = new GameObject("Crypt VFX");
                    SceneManager.MoveGameObjectToScene(root, stage);
                    var profile = root.AddComponent<CryptVfxRig>();
                    var setup = new SerializedObject(profile);
                    void Bind(string field, UnityEngine.Object resource) => setup.FindProperty(field).objectReferenceValue = resource;

                    Bind("seal", meshes["CryptRitualSeal"]);
                    Bind("crescent", meshes["CryptCrescent"]);
                    Bind("lance", meshes["CryptLance"]);
                    Bind("fracture", meshes["CryptFracture"]);
                    Bind("veil", meshes["CryptVeil"]);
                    Bind("wisp", meshes["CryptWisp"]);
                    Bind("eyes", meshes["CryptEyes"]);
                    Bind("warningQuad", AssetDatabase.LoadAssetAtPath<Mesh>("Assets/08_VFX/HeathFang/HeathTelegraphQuad.asset"));
                    Bind("energy", energy);
                    Bind("apparition", apparition);
                    Bind("warning", warning);
                    Bind("ribbon", ribbon);
                    Bind("boneSurface", AssetDatabase.LoadAssetAtPath<Material>(BoneMaterial));
                    Bind("crystalSurface", gem);
                    SetEchoClips(setup, clips);
                    Bind("smoke", Emitter(root.transform, "Spectral mist", smoke, 44, .05f,
                        new Vector2(.68f, 1.30f), new Vector2(.12f, .48f), ParticleSystemRenderMode.Billboard));
                    Bind("souls", Emitter(root.transform, "Loose souls", spirits, 68, -.02f,
                        new Vector2(.84f, .18f), new Vector2(.25f, .71f), ParticleSystemRenderMode.Billboard));
                    Bind("sparks", Emitter(root.transform, "Necromantic embers", spirits, 86, .31f,
                        new Vector2(1f, .12f), new Vector2(.12f, .39f), ParticleSystemRenderMode.Stretch));
                    Bind("bones", Emitter(root.transform, "Bone splinters", splinters, 44, .78f,
                        new Vector2(1f, .60f), new Vector2(.08f, .72f), ParticleSystemRenderMode.Mesh, meshes["CryptBoneSplinter"]));
                    Bind("chips", Emitter(root.transform, "Cryptstone chips", splinters, 28, .69f,
                        new Vector2(1f, .52f), new Vector2(.08f, .66f), ParticleSystemRenderMode.Mesh, meshes["CryptRuinShard"]));
                    Bind("trail", Trail(root.transform, ribbon));
                    var light = Child(root.transform, "Bounded purple accent").gameObject.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.shadows = LightShadows.None;
                    light.range = 3.8f;
                    light.intensity = 1;
                    light.enabled = false;
                    Bind("accent", light);
                    setup.ApplyModifiedPropertiesWithoutUndo();
                    if (!profile.IsConfigured) throw new InvalidOperationException("Incomplete crypt VFX rig.");
                    var asset = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                    if (asset == null) throw new InvalidOperationException("Could not save the crypt VFX prefab.");
                    BindBoss(boss, animator, asset.GetComponent<CryptVfxRig>());
                }
                finally { EditorSceneManager.ClosePreviewScene(stage); }
            }
            finally { PrefabUtility.UnloadPrefabContents(boss); }

            EditorUtility.SetDirty(warning);
            EditorUtility.SetDirty(apparition);
            foreach (var material in new[] { energy, warning, apparition, smoke, spirits, splinters, ribbon, gem })
                AssetDatabase.SaveAssetIfDirty(material);
            Debug.Log("Crypt VFX integrated on the Executioner prefab in Edit Mode.");
        }

        internal static void BindBoss(GameObject boss, Animator animator, CryptVfxRig rig)
        {
            var marks = new SerializedObject(boss.GetComponent<CryptMarkers>());
            var nodes = animator.GetComponentsInChildren<Transform>(true);
            void Bind(string field, string node) => marks.FindProperty(field).objectReferenceValue =
                nodes.Single(transform => transform.name == node);
            marks.FindProperty("vfxPrefab").objectReferenceValue = rig;
            Bind("axe", "ExecutionAxeHead");
            Bind("axeEdge", "ExecutionAxeEdge");
            Bind("axeHeel", "ExecutionAxeHeel");
            Bind("helm", "CryptHelmGlint");
            Bind("chest", "CryptArmorSigil");
            Bind("castingPalm", "CryptCastingPalm");
            var renderers = animator.GetComponentsInChildren<Renderer>();
            var body = marks.FindProperty("body");
            body.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++) body.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            marks.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.SaveAsPrefabAsset(boss, FinalBossSetup.ExecutionerPrefab) == null)
                throw new InvalidOperationException("Could not save VFX bindings on the Executioner.");
        }

        internal static void BindEchoClips(AnimationClip[] clips)
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var profile = new SerializedObject(root.GetComponent<CryptVfxRig>());
                SetEchoClips(profile, clips);
                profile.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                    throw new InvalidOperationException("Could not bind the authored Crypt echo clips.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void SetEchoClips(SerializedObject profile, AnimationClip[] clips)
        {
            profile.FindProperty("echoSwipe").objectReferenceValue = clips.Single(clip => clip.name == "EchoSlash");
            profile.FindProperty("echoIdle").objectReferenceValue = clips.Single(clip => clip.name == "Idle");
        }

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            SceneManager.MoveGameObjectToScene(child, parent.gameObject.scene);
            child.transform.SetParent(parent, false);
            child.layer = parent.gameObject.layer;
            return child.transform;
        }

        private static Material SaveMaterial(string path, string shaderName, float mode = -1)
        {
            var shader = Shader.Find(ShaderPrefix + shaderName);
            if (shader == null) throw new InvalidOperationException("Missing crypt shader " + shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else material.shader = shader;
            if (mode >= 0) material.SetFloat("_Mode", mode);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D ImportMask()
        {
            string path = Folder + "CryptPatterns.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException("Missing crypt mask atlas.");
            if (importer.sRGBTexture || importer.wrapMode != TextureWrapMode.Repeat || importer.maxTextureSize != 128 ||
                importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.sRGBTexture = false;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.maxTextureSize = 128;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static ParticleSystem Emitter(Transform root, string name, Material material, int capacity,
            float gravity, Vector2 size, Vector2 fade, ParticleSystemRenderMode mode, Mesh mesh = null)
        {
            var emitter = Child(root, name).gameObject.AddComponent<ParticleSystem>();
            var main = emitter.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 2;
            main.maxParticles = capacity;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = emitter.emission;
            emission.enabled = false;
            var shape = emitter.shape;
            shape.enabled = false;

            var colors = emitter.colorOverLifetime;
            colors.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[]
            {
                new GradientAlphaKey(.28f, 0), new GradientAlphaKey(1, fade.x),
                new GradientAlphaKey(.68f, fade.y), new GradientAlphaKey(0, 1)
            });
            colors.color = gradient;
            var sizing = emitter.sizeOverLifetime;
            sizing.enabled = true;
            sizing.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, size.x, 1, size.y));

            if (mode == ParticleSystemRenderMode.Mesh || mode == ParticleSystemRenderMode.Billboard)
            {
                var spin = emitter.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            }

            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = mode;
            if (mesh != null) renderer.mesh = mesh;
            renderer.lengthScale = 2.05f;
            renderer.velocityScale = .28f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV
            });
            return emitter;
        }

        private static TrailRenderer Trail(Transform root, Material material)
        {
            var trail = Child(root, "Spectral trail template").gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.emitting = false;
            trail.time = .32f;
            trail.minVertexDistance = .042f;
            trail.numCapVertices = 2;
            trail.numCornerVertices = 1;
            trail.textureMode = LineTextureMode.Stretch;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(.27f, .71f), new Keyframe(1, .02f));
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.gameObject.SetActive(false);
            return trail;
        }
    }
}
