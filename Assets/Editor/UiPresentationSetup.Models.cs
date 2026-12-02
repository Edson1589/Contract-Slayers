using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static partial class UiPresentationSetup
    {
        private const string Models = "Assets/02_Prefabs/UI/Previews/";
        private static readonly string[] PreviewSources =
        {
            "Player/Hunter", "Bosses/AshGuardian", "Bosses/HeathFang", "Bosses/MonolithSentinel",
            "Bosses/CryptExecutioner", "Bosses/RuinSovereign", "Weapons/Sword", "Weapons/Shield"
        };

        [MenuItem("Contract Slayers/UI/Bake Model Previews")]
        public static void BindModels()
        {
            RequireEditMode();
            EnsurePreviewLayer();
            if (!AssetDatabase.IsValidFolder(Models.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/02_Prefabs/UI", "Previews");
            var amulet = ImportOrnament("BrezalAmulet");
            var insignia = ImportOrnament("GuildInsignia");
            var models = PreviewSources.Select(name => BakeModel(name, amulet)).ToArray();
            var pendant = ImportSprite("BrezalAmulet");
            ModifyView(view =>
            {
                var serialized = new SerializedObject(view);
                SetModels(serialized, "previewModels", models.Take(6).ToArray());
                SetModels(serialized, "equipmentModels", new[] { models[6], models[7], amulet, insignia });
                Set(serialized, "brezalAmulet", pendant);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            });
            AssetDatabase.SaveAssets();
            Debug.Log("Guild preview models baked with live gameplay components removed.");
        }

        private static void SetModels(SerializedObject serialized, string field, GameObject[] models)
        {
            var entries = serialized.FindProperty(field);
            entries.arraySize = models.Length;
            for (int i = 0; i < models.Length; i++) entries.GetArrayElementAtIndex(i).objectReferenceValue = models[i];
        }

        internal static void BakeCryptPreview() => BakeModel("Bosses/CryptExecutioner", null);
        internal static void BakeHeathPreview() => BakeModel("Bosses/HeathFang", null);

        private static GameObject BakeModel(string path, GameObject amulet)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefabs/" + path + ".prefab");
            var model = UnityEngine.Object.Instantiate(source);
            model.name = source.name + "Preview";
            try
            {
                var animator = model.GetComponentInChildren<Animator>(true);
                var idle = animator != null && animator.runtimeAnimatorController != null ?
                    animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name.Contains("Idle", StringComparison.OrdinalIgnoreCase)) : null;
                if (animator != null) animator.runtimeAnimatorController = null;
                foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true)
                    .OrderBy(part => part is HunterController or BossController ? 0 : part is Fusion.NetworkObject ? 2 : 1))
                    if (script != null) UnityEngine.Object.DestroyImmediate(script);
                foreach (var part in model.GetComponentsInChildren<Component>(true).Reverse())
                {
                    if (part == null || part is Transform or Animator) continue;
                    if (part is MeshRenderer or SkinnedMeshRenderer)
                    {
                        var renderer = (Renderer)part;
                        if (renderer.enabled && part.gameObject.activeInHierarchy && part.name != "StateCue" &&
                            !part.name.StartsWith("SectorLabel", StringComparison.Ordinal))
                        {
                            if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                            continue;
                        }
                    }
                    if (part is MeshFilter) continue;
                    UnityEngine.Object.DestroyImmediate(part);
                }
                foreach (var emptyFilter in model.GetComponentsInChildren<MeshFilter>(true))
                    if (emptyFilter.GetComponent<MeshRenderer>() == null) UnityEngine.Object.DestroyImmediate(emptyFilter);
                if (path.StartsWith("Weapons/", StringComparison.Ordinal))
                    return PrefabUtility.SaveAsPrefabAsset(model, Models + model.name + ".prefab");

                var preview = model.AddComponent<UiPreviewModel>();
                var serialized = new SerializedObject(preview);
                serialized.FindProperty("animator").objectReferenceValue = animator;
                serialized.FindProperty("idle").objectReferenceValue = idle;
                if (animator == null) serialized.FindProperty("idleMotion").objectReferenceValue = model.transform.Find("GuardianVisualRoot");
                if (path == "Player/Hunter")
                {
                    var meshes = model.GetComponentsInChildren<Renderer>();
                    SetParts(serialized, "sword", meshes.Where(r => r.name == "SwordModel").ToArray());
                    SetParts(serialized, "shield", meshes.Where(r => r.name == "ShieldModel").ToArray());
                    SetParts(serialized, "armor", meshes.OfType<SkinnedMeshRenderer>().ToArray());
                    if (animator != null && animator.isHuman)
                    {
                        var chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
                        if (chest != null)
                        {
                            var pendant = UnityEngine.Object.Instantiate(amulet, chest);
                            pendant.name = "BrezalPendant";
                            pendant.transform.position = chest.position + model.transform.forward * .12f - Vector3.up * .07f;
                            pendant.transform.rotation = model.transform.rotation * Quaternion.Euler(90, 0, 0);
                            pendant.SetActive(false);
                            serialized.FindProperty("amulet").objectReferenceValue = pendant;
                        }
                    }
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (!model.GetComponentsInChildren<Renderer>().Any(r => r.enabled))
                    throw new InvalidOperationException(path + " has no visible preview model.");
                return PrefabUtility.SaveAsPrefabAsset(model, Models + model.name + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(model); }
        }

        private static void SetParts(SerializedObject serialized, string field, Renderer[] parts)
        {
            var array = serialized.FindProperty(field);
            array.arraySize = parts.Length;
            for (int i = 0; i < parts.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = parts[i];
        }

        private static GameObject ImportOrnament(string name)
        {
            string path = "Assets/05_Art/Weapons/EquipmentPreviews/" + name + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            var materials = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray();
            foreach (var original in materials)
            {
                string materialName = original.name;
                string destination = Models + materialName + ".mat";
                var paint = AssetDatabase.LoadAssetAtPath<Material>(destination);
                if (paint == null)
                {
                    paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    paint.SetColor("_BaseColor", materialName switch
                    {
                        "MAT_AgedBrass" or "MAT_WornEdge" => new Color(.65f, .43f, .16f),
                        "MAT_DarkIvory" => new Color(.79f, .72f, .50f),
                        "MAT_BrezalStone" => new Color(.24f, .50f, .36f),
                        "MAT_CarmineEnamel" => new Color(.38f, .075f, .10f),
                        _ => new Color(.23f, .26f, .30f)
                    });
                    paint.SetFloat("_Metallic", materialName == "MAT_DarkIvory" ? .10f : .44f);
                    paint.SetFloat("_Smoothness", materialName == "MAT_BrezalStone" ? .64f : .47f);
                    AssetDatabase.CreateAsset(paint, destination);
                }
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), materialName), paint);
            }
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static void EnsurePreviewLayer()
        {
            if (LayerMask.NameToLayer(UiPreviewImage.PreviewLayer) >= 0) return;
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            for (int i = layers.arraySize - 1; i >= 8; i--)
            {
                var candidate = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(candidate.stringValue)) continue;
                candidate.stringValue = UiPreviewImage.PreviewLayer;
                tags.ApplyModifiedPropertiesWithoutUndo();
                return;
            }
            throw new InvalidOperationException("There is no layer for isolated guild previews.");
        }
    }
}
