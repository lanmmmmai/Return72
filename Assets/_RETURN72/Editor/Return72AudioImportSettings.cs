using UnityEditor;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Thiết lập nhập âm thanh cho Assets/Resources/RETURN72Audio (file Freesound CC0) để nhẹ RAM trên iPhone:
    /// nhạc và tiếng nền dài (music_*, amb_*) phát Streaming, tiếng ngắn (bước chân, chuông, pháo) giải nén khi nạp. Nén Vorbis, mono.
    /// </summary>
    public class Return72AudioImportSettings : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/Resources/RETURN72Audio/")) return;

            var importer = (AudioImporter)assetImporter;
            string file = System.IO.Path.GetFileName(path);
            bool isLongAmbience = file.StartsWith("amb_") || file.StartsWith("music_");

            importer.forceToMono = true;
            importer.loadInBackground = isLongAmbience;

            var s = importer.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = isLongAmbience ? 0.5f : 0.7f;
            s.loadType = isLongAmbience ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            s.sampleRateOverride = isLongAmbience ? 32000u : 44100u;
            importer.defaultSampleSettings = s;
            importer.ClearSampleSettingOverride("iOS");
        }
    }
}
