using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace StatuteCity.EditorTools
{
    /// <summary>
    /// Prepares the assets of the desk UI (UI spec v1.0 §4/§7) so that it can run from the command line:
    /// <list type="number">
    /// <item>imports the TextMeshPro essentials (TMP Settings, SDF shaders) when the project has none,</item>
    /// <item>makes a dynamic SDF font asset per Noto font in Assets/StatuteCity/Fonts (SIL OFL 1.1) into Resources/Ui/Fonts,
    /// with the serif faces falling back to Noto Sans JP for symbols they lack,</item>
    /// <item>sets the import settings of the glyph sprites and the wood texture.</item>
    /// </list>
    /// Idempotent. On a project without the TMP essentials the first run only imports them; run it twice. Run: Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.UiAssetSetup.Run
    /// BuildPlayer calls Ensure() before every build.
    /// </summary>
    public static class UiAssetSetup
    {
        private const string FontDir = "Assets/StatuteCity/Fonts";
        private const string FontAssetDir = "Assets/StatuteCity/Resources/Ui/Fonts";
        private const string GlyphDir = "Assets/StatuteCity/Resources/Ui/Glyphs";
        private const string WoodPath = "Assets/StatuteCity/Resources/Ui/Desk/Wood.jpg";
        private const string FallbackFace = "NotoSansJP-Regular";

        public static void Run()
        {
            Ensure();
            Debug.Log("[StatuteCity] UI assets ready");
        }

        public static void Ensure()
        {
            EnsureTmpEssentials();
            if (TMP_Settings.instance == null)
            {
                // The package import finishes after this call returns; the font assets need TMP Settings, so run once more.
                Debug.LogWarning("[StatuteCity] TMP essentials are being imported; run UiAssetSetup.Run again to create the font assets");
                return;
            }
            EnsureFontAssets();
            EnsureTextureSettings();
            AssetDatabase.SaveAssets();
        }

        private static void EnsureTmpEssentials()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0) return;
            // TMP_PackageUtilities.ImportProjectResourcesMenu is internal; the same package is imported here without a dialog.
            const string package = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
            string full = Path.GetFullPath(package);
            Debug.Log("[StatuteCity] importing TMP essentials from " + full);
            AssetDatabase.ImportPackage(full, false);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void EnsureFontAssets()
        {
            if (!Directory.Exists(FontDir)) { Debug.LogWarning("[StatuteCity] no fonts in " + FontDir); return; }
            Directory.CreateDirectory(FontAssetDir);
            TMP_FontAsset fallback = null;
            // the sans face first, so the serif faces can fall back to it
            string[] files = Directory.GetFiles(FontDir, "*.otf");
            System.Array.Sort(files, (a, b) => (Path.GetFileNameWithoutExtension(a) == FallbackFace ? 0 : 1).CompareTo(Path.GetFileNameWithoutExtension(b) == FallbackFace ? 0 : 1));
            foreach (string file in files)
            {
                string fontPath = file.Replace('\\', '/');
                string face = Path.GetFileNameWithoutExtension(fontPath);
                var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(fontPath);
                if (importer != null && (!importer.includeFontData || importer.fontTextureCase != FontTextureCase.Dynamic))
                {
                    importer.includeFontData = true;   // dynamic TMP atlases read the font file at runtime
                    importer.fontTextureCase = FontTextureCase.Dynamic;
                    importer.SaveAndReimport();
                }
                string assetPath = FontAssetDir + "/" + face + " SDF.asset";
                var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
                if (existing == null)
                {
                    var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
                    if (font == null) { Debug.LogError("[StatuteCity] cannot load font " + fontPath); continue; }
                    // 2048 atlases at 48 pt, padding 6: enough room for Japanese text; more atlases are added on demand.
                    existing = TMP_FontAsset.CreateFontAsset(font, 48, 6, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
                    existing.name = face + " SDF";
                    AssetDatabase.CreateAsset(existing, assetPath);
                    existing.atlasTextures[0].name = face + " Atlas";
                    AssetDatabase.AddObjectToAsset(existing.atlasTextures[0], existing);
                    existing.material.name = face + " Material";
                    AssetDatabase.AddObjectToAsset(existing.material, existing);
                    Debug.Log("[StatuteCity] created " + assetPath);
                }
                existing.isMultiAtlasTexturesEnabled = true;
                // ship empty atlases; glyphs are rendered at runtime (the property is internal, the field is serialized)
                var so = new SerializedObject(existing);
                var clear = so.FindProperty("m_ClearDynamicDataOnBuild");
                if (clear != null && !clear.boolValue) { clear.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
                if (face == FallbackFace)
                {
                    fallback = existing;
                }
                else if (fallback != null)
                {
                    if (existing.fallbackFontAssetTable == null) existing.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                    if (!existing.fallbackFontAssetTable.Contains(fallback)) existing.fallbackFontAssetTable.Add(fallback);
                }
                EditorUtility.SetDirty(existing);
            }
        }

        private static void EnsureTextureSettings()
        {
            if (Directory.Exists(GlyphDir))
            {
                foreach (string file in Directory.GetFiles(GlyphDir, "*.png"))
                {
                    var ti = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                    if (ti == null || (ti.alphaIsTransparency && !ti.mipmapEnabled && ti.textureCompression == TextureImporterCompression.Uncompressed)) continue;
                    ti.textureType = TextureImporterType.Default;
                    ti.alphaIsTransparency = true;
                    ti.mipmapEnabled = false;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;   // thin strokes; tiny files
                    ti.SaveAndReimport();
                }
            }
            var wood = (TextureImporter)AssetImporter.GetAtPath(WoodPath);
            if (wood != null && (wood.wrapMode != TextureWrapMode.Repeat || wood.maxTextureSize != 1024))
            {
                wood.wrapMode = TextureWrapMode.Repeat;
                wood.maxTextureSize = 1024;
                wood.mipmapEnabled = true;
                wood.SaveAndReimport();
            }
        }
    }
}
