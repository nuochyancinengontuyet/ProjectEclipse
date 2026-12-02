#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Eclipse.Editor
{
    public sealed class EclipseBrandingImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            var importer = (TextureImporter)assetImporter;
            if (p.EndsWith("/Assets/Eclipse/GameCursor.png") || p == "Assets/Eclipse/GameCursor.png")
            {
                importer.textureType = TextureImporterType.Cursor;
                importer.isReadable = true;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (p.EndsWith("/Assets/Eclipse/GameIcon.png") || p == "Assets/Eclipse/GameIcon.png")
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
            }
        }
    }

    [InitializeOnLoad]
    public static class EclipseBrandingSetup
    {
        static EclipseBrandingSetup()
        {
            EditorApplication.delayCall += ApplyBranding;
        }

        [MenuItem("Eclipse/Apply Game Icon & Cursor")]
        public static void ApplyBranding()
        {
            bool changed = false;
            if (PlayerSettings.companyName != "doanduc") { PlayerSettings.companyName = "doanduc"; changed = true; }
            if (PlayerSettings.productName != "Project Eclipse") { PlayerSettings.productName = "Project Eclipse"; changed = true; }
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1.0")
            {
                PlayerSettings.bundleVersion = "0.1-beta";
                changed = true;
            }

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Eclipse/GameIcon.png");
            if (icon)
            {
                var currentIcons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
                if (currentIcons == null || currentIcons.Length == 0 || currentIcons[0] != icon)
                {
                    PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                    changed = true;
                }
            }

            var cursor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Eclipse/GameCursor.png");
            if (cursor && PlayerSettings.defaultCursor != cursor)
            {
                PlayerSettings.defaultCursor = cursor;
                PlayerSettings.cursorHotspot = new Vector2(4f, 2f);
                changed = true;
            }

            if (changed) AssetDatabase.SaveAssets();
        }
    }
}
#endif
