using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ContractSlayers.Editor
{
    public static partial class UiPresentationSetup
    {
        private const string Art = "Assets/07_UI/Heraldry/";
        private static readonly string[] RetiredPanels =
        {
            "HuntBoard", "SmithPanel", "RecordPanel", "TreePanel", "IllustratedGallery", "GuildCaption", "GuildFooter", "AshWatermark", "HeaderSeal"
        };

        [MenuItem("Contract Slayers/UI/Bind Presentation Assets")]
        public static void BindArt()
        {
            RequireEditMode();
            WriteMedallion();
            var crest = ImportSprite("GuildCrest");
            var steel = ImportSprite("ForgedSteel");
            var leather = ImportSprite("BlackLeather");
            var medallion = ImportSprite("NodeMedallion");
            var display = ImportFont("Cinzel");
            var reading = ImportFont("AlegreyaSans");
            ModifyView(view =>
            {
                var serialized = new SerializedObject(view);
                Set(serialized, "guildCrest", crest);
                Set(serialized, "forgedSteel", steel);
                Set(serialized, "blackLeather", leather);
                Set(serialized, "nodeMedallion", medallion);
                Set(serialized, "displayFont", display);
                Set(serialized, "readingFont", reading);
                Set(serialized, "parchment", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Upgrade/Parchment.png"));
                Set(serialized, "posterBorder", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Upgrade/PosterFrame.png"));
                Set(serialized, "sealGlyph", UpgradeArt("Seal"));
                Set(serialized, "guildFragmentGlyph", UpgradeArt("GuildFragment"));
                SetGlyphs(serialized, "techniqueGlyphs", UiJournalSetup.TechniqueIcons);
                SetGlyphs(serialized, "nodeGlyphs", UiJournalSetup.NodeIcons);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var menu = view.transform.Find("ExpeditionMenu");
                foreach (string name in RetiredPanels)
                    if (menu.Find(name) is Transform oldPanel) UnityEngine.Object.DestroyImmediate(oldPanel.gameObject);
                foreach (var label in view.GetComponentsInChildren<TMP_Text>(true))
                    label.font = label.name == "Title" ? display : reading;
                var feedback = view.GetComponent<UiFeedback>();
                var audio = new SerializedObject(feedback);
                audio.FindProperty("clips").GetArrayElementAtIndex((int)UiSound.Purchase).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/06_Audio/SFX/UI/ForgeStrike.wav");
                audio.ApplyModifiedPropertiesWithoutUndo();
            });
            AssetDatabase.SaveAssets();
        }

        private static Sprite UpgradeArt(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Upgrade/" + name + ".png");

        private static void SetGlyphs(SerializedObject view, string field, string[] names)
        {
            var array = view.FindProperty(field);
            array.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = UpgradeArt(names[i]);
        }

        internal static bool UsesGuildPresentation()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            return root != null && root.GetComponentInChildren<UiUpgradeView>(true).HasGuildPresentation;
        }

        internal static void ModifyView(Action<UiUpgradeView> configure)
        {
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                configure(root.GetComponentInChildren<UiUpgradeView>(true));
                if (PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath) == null)
                    throw new InvalidOperationException("Could not save expedition presentation.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Set(SerializedObject target, string field, UnityEngine.Object value)
        {
            if (value == null) throw new InvalidOperationException("Missing presentation asset for " + field);
            target.FindProperty(field).objectReferenceValue = value;
        }

        private static Sprite ImportSprite(string name)
        {
            string path = Art + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static TMP_FontAsset ImportFont(string name)
        {
            const string directory = "Assets/07_UI/Fonts/";
            string assetPath = directory + name + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>(directory + name + ".ttf");
            if (source == null) throw new InvalidOperationException("Missing font " + name);
            var font = TMP_FontAsset.CreateFontAsset(source, 75, 8, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            if (font == null) throw new InvalidOperationException("TextMesh Pro could not create " + name);
            font.name = name + " SDF";
            font.atlasTexture.name = name + " Atlas";
            font.material.name = name + " Material";
            AssetDatabase.CreateAsset(font, assetPath);
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            AssetDatabase.AddObjectToAsset(font.material, font);
            font.TryAddCharacters("ABCDEFGHIJKLMNÑOPQRSTUVWXYZabcdefghijklmnñopqrstuvwxyzáéíóúüÁÉÍÓÚÜ0123456789 .,!?¿¡/+-×%·—−…:()");
            EditorUtility.SetDirty(font);
            return font;
        }

        private static void WriteMedallion()
        {
            string path = Art + "NodeMedallion.png";
            if (File.Exists(path)) return;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float band = Mathf.Max(Mathf.Clamp01(1 - Mathf.Abs(radius - .86f) * 18), Mathf.Clamp01(1 - Mathf.Abs(radius - .76f) * 42));
                float metal = Mathf.Lerp(.14f, .91f, band) + .04f * dy;
                pixels[y * size + x] = new Color(metal, metal * .97f, metal * .88f, Mathf.Clamp01((.93f - radius) * 95));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        private static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Use presentation setup in Edit Mode.");
        }
    }
}
