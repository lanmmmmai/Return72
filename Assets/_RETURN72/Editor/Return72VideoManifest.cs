using System.IO;
using System.Linq;
using System.Text;
using RETURN72.UI;
using UnityEditor;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Ghi danh sách mã video có file trong Assets/StreamingAssets/RETURN72Video vào Resources/RETURN72VideoManifest.txt
    /// để Return72VideoSlot biết mã nào phát video thật (bản web không liệt kê được StreamingAssets lúc chạy).
    /// Tự chạy trước mỗi lần build itch (Return72ItchBuild); chạy tay: menu RETURN72 → Cập nhật danh sách video.
    /// </summary>
    public static class Return72VideoManifest
    {
        private const string VideoDir = "Assets/StreamingAssets/" + Return72VideoSlot.Folder;
        private const string ManifestPath = "Assets/Resources/" + Return72VideoSlot.ManifestResource + ".txt";

        [MenuItem("RETURN72/Cập nhật danh sách video")]
        public static void Refresh()
        {
            string[] codes = Directory.Exists(VideoDir)
                ? Directory.GetFiles(VideoDir, "*.mp4").Select(Path.GetFileNameWithoutExtension).OrderBy(c => c).ToArray()
                : new string[0];
            string text = string.Join("\n", codes) + (codes.Length > 0 ? "\n" : "");
            string old = File.Exists(ManifestPath) ? File.ReadAllText(ManifestPath) : null;
            if (old != text)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ManifestPath));
                File.WriteAllText(ManifestPath, text, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(ManifestPath);
            }
            Debug.Log($"[RETURN72 Video] {codes.Length} video: {string.Join(", ", codes)}");
        }
    }
}
