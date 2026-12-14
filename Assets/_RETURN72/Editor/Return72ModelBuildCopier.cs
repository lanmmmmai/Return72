using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Khi build (iOS/Android/desktop): chép các file .glb mà game thật sự dùng từ Assets/_RETURN72/Art/Models
    /// vào Assets/StreamingAssets/RETURN72Models để có trong app; build xong thì xóa bản chép.
    /// Lúc chạy, RETURN72.Return72ModelPaths đọc model từ thư mục này.
    ///
    /// Danh sách model = mọi chuỗi "xxx.glb" trong code runtime của _RETURN72 + trường fileName trong các scene được build.
    /// </summary>
    public class Return72ModelBuildCopier : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string SourceDir = "Assets/" + Return72ModelPaths.DefaultModelFolder;
        private const string StreamingRoot = "Assets/StreamingAssets";
        private static readonly string TargetDir = StreamingRoot + "/" + Return72ModelPaths.StreamingFolder;
        private const string CreatedRootFlag = "RETURN72_ModelCopier_CreatedStreamingRoot";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            // Trên iOS: KHÔNG chép vào Assets/StreamingAssets (nằm trong iCloud Drive, hay bị iCloud khóa gây lỗi "source file was 0 bytes"!).
            // Thay vào đó sẽ chép trực tiếp vào <outputPath>/Data/Raw/RETURN72Models (nằm trên ổ SSD cục bộ ngoài iCloud) ở OnPostprocessBuild!
            if (report.summary.platform == BuildTarget.iOS)
            {
                CleanupCopiedModels();
                return;
            }

            var files = CollectUsedModels();
            bool createdRoot = !Directory.Exists(StreamingRoot);
            SessionState.SetBool(CreatedRootFlag, createdRoot);

            if (Directory.Exists(TargetDir)) Directory.Delete(TargetDir, true);
            Directory.CreateDirectory(TargetDir);

            long bytes = 0;
            var missing = new List<string>();
            foreach (var f in files)
            {
                string src = Path.Combine(SourceDir, f);
                if (!File.Exists(src)) { missing.Add(f); continue; }
                File.Copy(src, Path.Combine(TargetDir, f), true);
                bytes += new FileInfo(src).Length;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[RETURN72 Build] Đã chép {files.Count - missing.Count} model ({bytes / 1048576f:0.0} MB) vào {TargetDir}: {string.Join(", ", files.Except(missing))}");
            if (missing.Count > 0)
            {
                Debug.LogWarning($"[RETURN72 Build] Thiếu file model trong {SourceDir}: {string.Join(", ", missing)}");
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.iOS)
            {
                CopyModelsDirectlyToIosBuildOutput(report.summary.outputPath);
                return;
            }
            Cleanup();
        }

        private static void CopyModelsDirectlyToIosBuildOutput(string iosBuildOutputDir)
        {
            if (string.IsNullOrEmpty(iosBuildOutputDir)) return;
            string destDir = Path.Combine(iosBuildOutputDir, "Data", "Raw", Return72ModelPaths.StreamingFolder);
            if (Directory.Exists(destDir)) Directory.Delete(destDir, true);
            Directory.CreateDirectory(destDir);

            var files = CollectUsedModels();
            long bytes = 0;
            int copied = 0;
            foreach (var f in files)
            {
                string src = Path.Combine(SourceDir, f);
                if (!File.Exists(src)) continue;
                // Đọc toàn bộ byte nguồn để đảm bảo macOS iCloud đã tải đầy đủ trước khi ghi ra SSD cục bộ
                byte[] data = File.ReadAllBytes(src);
                File.WriteAllBytes(Path.Combine(destDir, f), data);
                bytes += data.Length;
                copied++;
            }
            Debug.Log($"[RETURN72 Build iOS] Đã chép trực tiếp {copied} model ({bytes / 1048576f:0.0} MB) ra {destDir} (ngoài iCloud, tránh lỗi 0 bytes).");
        }

        [MenuItem("RETURN72/iOS/Xem danh sách model sẽ đưa vào bản build")]
        private static void ShowModelList()
        {
            var files = CollectUsedModels();
            long bytes = files.Select(f => Path.Combine(SourceDir, f)).Where(File.Exists).Sum(p => new FileInfo(p).Length);
            string msg = $"{files.Count} model, tổng {bytes / 1048576f:0.0} MB:\n\n" + string.Join("\n", files);
            Debug.Log("[RETURN72 Build] " + msg.Replace("\n\n", " ").Replace("\n", ", "));
            EditorUtility.DisplayDialog("Model trong bản build", msg, "OK");
        }

        [MenuItem("RETURN72/iOS/Dọn bản chép model trong StreamingAssets")]
        private static void Cleanup() => CleanupCopiedModels();

        public static void CleanupCopiedModels()
        {
            if (Directory.Exists(TargetDir))
            {
                Directory.Delete(TargetDir, true);
                if (File.Exists(TargetDir + ".meta")) File.Delete(TargetDir + ".meta");
            }
            // Chỉ xóa StreamingAssets nếu chính bước build này tạo ra và giờ đã trống
            if (SessionState.GetBool(CreatedRootFlag, false) && Directory.Exists(StreamingRoot)
                && !Directory.EnumerateFileSystemEntries(StreamingRoot).Any())
            {
                Directory.Delete(StreamingRoot);
                if (File.Exists(StreamingRoot + ".meta")) File.Delete(StreamingRoot + ".meta");
            }
            SessionState.EraseBool(CreatedRootFlag);
            AssetDatabase.Refresh();
        }

        private static List<string> CollectUsedModels()
        {
            var names = new SortedSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var glbLiteral = new Regex(@"""([A-Za-z0-9_\-]+\.glb)""");
            var sceneField = new Regex(@"fileName:\s*([A-Za-z0-9_\-]+\.glb)");

            foreach (var cs in Directory.GetFiles("Assets/_RETURN72", "*.cs", SearchOption.AllDirectories))
            {
                if (cs.Replace('\\', '/').Contains("/Editor/")) continue;
                foreach (Match m in glbLiteral.Matches(File.ReadAllText(cs))) names.Add(m.Groups[1].Value);
            }

            foreach (var s in EditorBuildSettings.scenes.Where(s => s.enabled))
            {
                if (!File.Exists(s.path)) continue;
                foreach (Match m in sceneField.Matches(File.ReadAllText(s.path))) names.Add(m.Groups[1].Value);
            }

            // Chỉ giữ tên có file thật (bỏ ví dụ trong chú thích như "thanhco.glb" nếu file không tồn tại)
            return names.Where(n => File.Exists(Path.Combine(SourceDir, n))).ToList();
        }
    }
}
