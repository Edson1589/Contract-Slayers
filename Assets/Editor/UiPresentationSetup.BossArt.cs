using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static partial class UiPresentationSetup
    {
        private const string BossArt = "Assets/05_Art/Bosses/Presentation/";
        private const string PartAsset = BossArt + "ContractBossParts.asset";

        [MenuItem("Contract Slayers/UI/Connect Authored Boss Armor")]
        public static void BindBossArmor()
        {
            RequireEditMode();
            string path = BossArt + "ContractBossArmor.fbx";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = true;
            importer.importAnimation = false;
            importer.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var library = AssetDatabase.LoadAllAssetsAtPath(PartAsset).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            var groups = model.GetComponentsInChildren<Transform>().Where(t => t.childCount > 0 &&
                (t.name.StartsWith("Sentinel_", StringComparison.Ordinal) || t.name.StartsWith("Ruin_", StringComparison.Ordinal) || t.name == "Crypt_AxeHead"));
            var parts = groups.ToDictionary(group => group.name, group => BakeArmorPart(group, library));
            RequireParts(parts.Count == 19, "The armor model must contain nineteen named parts.");
            SetBossGeometry("MonolithSentinel", "Sentinel_", parts);
            SetBossGeometry("RuinSovereign", "Ruin_", parts);
            SetBossGeometry("CryptExecutioner", "Crypt_", parts);
            AssetDatabase.SaveAssets();
            for (int index = 3; index <= 5; index++) UiIllustratedSetup.RenderPortrait(index, true);
        }

        private static (Mesh mesh, Material[] materials) BakeArmorPart(Transform group, System.Collections.Generic.Dictionary<string, Mesh> library)
        {
            var pieces = group.GetComponentsInChildren<MeshFilter>()
                .SelectMany(filter => filter.GetComponent<MeshRenderer>().sharedMaterials.Select((material, index) => (filter, material, index)))
                .GroupBy(piece => piece.material.name).ToArray();
            var layers = new CombineInstance[pieces.Length];
            var metals = new Material[pieces.Length];
            var centered = Matrix4x4.Translate(-group.position);
            try
            {
                for (int i = 0; i < pieces.Length; i++)
                {
                    metals[i] = ArmorMaterial(pieces[i].Key);
                    var mesh = new Mesh();
                    layers[i] = new CombineInstance { mesh = mesh, transform = Matrix4x4.identity };
                    mesh.CombineMeshes(pieces[i].Select(piece => new CombineInstance
                    {
                        mesh = piece.filter.sharedMesh,
                        subMeshIndex = piece.index,
                        transform = centered * piece.filter.transform.localToWorldMatrix
                    }).ToArray(), true, true);
                }
                var finished = new Mesh { name = group.name };
                finished.CombineMeshes(layers, false, false);
                finished.RecalculateBounds();
                RequireParts(finished.bounds.size.magnitude is > .5f and < 2.75f, group.name + " must fit the existing part pivot.");
                if (library.TryGetValue(group.name, out var saved))
                {
                    EditorUtility.CopySerialized(finished, saved);
                    UnityEngine.Object.DestroyImmediate(finished);
                    finished = saved;
                }
                else if (AssetDatabase.LoadMainAssetAtPath(PartAsset) == null) AssetDatabase.CreateAsset(finished, PartAsset);
                else AssetDatabase.AddObjectToAsset(finished, PartAsset);
                return (finished, metals);
            }
            finally
            {
                foreach (var layer in layers) UnityEngine.Object.DestroyImmediate(layer.mesh);
            }
        }

        private static Material ArmorMaterial(string name)
        {
            string path = BossArt + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", name switch
            {
                "MAT_UI_SentinelStone" => new Color(.33f, .42f, .53f),
                "MAT_UI_SentinelSlate" => new Color(.21f, .27f, .35f),
                "MAT_UI_VerdigrisMetal" => new Color(.33f, .63f, .57f),
                "MAT_UI_AgedBanding" => new Color(.63f, .45f, .25f),
                "MAT_UI_RuinArmor" => new Color(.33f, .25f, .30f),
                "MAT_UI_RuinEdge" => new Color(.78f, .49f, .23f),
                "MAT_UI_RuinCarmine" => new Color(.48f, .12f, .20f),
                _ => new Color(.57f, .67f, .77f)
            });
            bool stone = name is "MAT_UI_SentinelStone" or "MAT_UI_SentinelSlate";
            material.SetFloat("_Metallic", stone ? .12f : .55f);
            material.SetFloat("_Smoothness", stone ? .26f : .49f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void SetBossGeometry(string name, string prefix,
            System.Collections.Generic.Dictionary<string, (Mesh mesh, Material[] materials)> parts)
        {
            string path = "Assets/02_Prefabs/Bosses/" + name + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int replaced = 0;
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    if (renderer == null) continue;
                    if (name == "RuinSovereign" && filter.name.StartsWith("CrownStone", StringComparison.Ordinal)) renderer.enabled = false;
                    string key = prefix + (filter.name == "ExecutionAxeHead" ? "AxeHead" : filter.name);
                    if (!parts.TryGetValue(key, out var part)) continue;
                    filter.sharedMesh = part.mesh;
                    renderer.sharedMaterials = part.materials;
                    replaced++;
                }
                RequireParts(replaced == (name == "CryptExecutioner" ? 1 : 13), "Could not find every geometry socket on " + name);
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + name);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void RequireParts(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
