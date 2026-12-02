#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Eclipse.Editor
{
    public sealed class EclipseMusicImportSettings : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Eclipse/Music/")) return;
            var importer = (AudioImporter)assetImporter;
            importer.loadInBackground = false;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
        }
    }
}
#endif
