using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Build iOS 1 click ra ~/Builds/RETURN72_iOS (ngoài iCloud), không cần chọn thư mục.
    /// Sau khi build: mở Unity-iPhone.xcodeproj bằng Xcode để ký và chạy trên iPhone.
    /// </summary>
    public static class Return72iOSBuild
    {
        public static string OutputDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Builds", "RETURN72_iOS");

        // Dấu "/" trong tên menu sẽ tạo menu con, nên không ghi đường dẫn vào tên
        [MenuItem("RETURN72/iOS/2. Build iPhone (ra thư mục Builds trong máy)", false, 2)]
        public static void BuildToHomeFolder() => RunBuild(headless: false);

        /// <summary>Chạy từ dòng lệnh: Unity -batchmode -quit -projectPath ... -executeMethod RETURN72.EditorTools.Return72iOSBuild.BuildFromCommandLine</summary>
        public static void BuildFromCommandLine()
        {
            var result = RunBuild(headless: true);
            EditorApplication.Exit(result == BuildResult.Succeeded ? 0 : 1);
        }

        public static BuildResult RunBuild(bool headless)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                if (!headless)
                    EditorUtility.DisplayDialog("RETURN 72 - Build iOS", "Chưa có scene trong Build Settings. Chạy mục 1 (Cấu hình chuẩn) trước.", "OK");
                return BuildResult.Failed;
            }

            Directory.CreateDirectory(OutputDir);

            Return72iOSBuildSetup.ApplyReturn72AppIcon();
            Return72MobileGraphicsValidator.EnsureMobileGraphicsAssets(silent: true);
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            if (string.IsNullOrEmpty(PlayerSettings.iOS.appleDeveloperTeamID))
            {
                PlayerSettings.iOS.appleDeveloperTeamID = "D9UHCFNTQ3";
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputDir,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None
            };

            Debug.Log($"[RETURN72 Build] Bắt đầu build iOS ra {OutputDir} ({string.Join(", ", scenes)})");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            string msg = $"Kết quả: {summary.result}, {summary.totalErrors} lỗi, {summary.totalWarnings} cảnh báo, " +
                         $"{summary.totalSize / 1048576f:0.0} MB, {summary.totalTime:hh\\:mm\\:ss}";

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[RETURN72 Build] THÀNH CÔNG. {msg}. Mở {Path.Combine(OutputDir, "Unity-iPhone.xcodeproj")} bằng Xcode.");
                if (!headless) EditorUtility.RevealInFinder(Path.Combine(OutputDir, "Unity-iPhone.xcodeproj"));
            }
            else
            {
                Return72ModelBuildCopier.CleanupCopiedModels();
                Debug.LogError($"[RETURN72 Build] THẤT BẠI. {msg}. Xem các lỗi đỏ phía trên trong Console.");
            }
            return summary.result;
        }
    }
}
