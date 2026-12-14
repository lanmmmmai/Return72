using System;
using System.IO;
using System.Linq;
using RETURN72.Dev;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Media;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Hai bước Editor cho video mốc tái dựng (xem Return72VideoCapture):
    ///  1. BuildCapturePlayer: build bản macOS riêng (Builds/capture) chứa bộ quay; mở với -r72capture &lt;thư mục&gt;.
    ///  2. EncodeAll: ghép Logs/video_frames/&lt;mã&gt;/*.jpg + Logs/capture_audio/&lt;mã&gt;.f32 thành
    ///     Assets/StreamingAssets/RETURN72Video/&lt;mã&gt;.mp4 (H.264 + AAC), rồi cập nhật danh sách video.
    /// Quay trong Editor không dùng được vì Editor tự biên dịch hoặc nạp lại tài nguyên giữa lúc quay và làm treo.
    /// </summary>
    public static class Return72VideoEncode
    {
        public const string CaptureApp = "Builds/capture/RETURN72_Capture.app";
        private const string FramesDir = "Logs/video_frames";
        private const string AudioDir = "Logs/capture_audio";
        private const string FinalDir = "Assets/StreamingAssets/RETURN72Video";
        private const int W = 1280, H = 720, Rate = 48000;

        [MenuItem("RETURN72/Video mốc · 1. Build bản quay (macOS)")]
        public static void BuildCapturePlayer()
        {
            var prevTarget = EditorUserBuildSettings.activeBuildTarget;
            var prevGroup = BuildPipeline.GetBuildTargetGroup(prevTarget);
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (Directory.Exists("Builds/capture")) Directory.Delete("Builds/capture", true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = CaptureApp,
                target = BuildTarget.StandaloneOSX, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None,
                extraScriptingDefines = new[] { "R72_DEV" },   // bật code kiểm thử trong Assets/_RETURN72/Dev
            });
            if (EditorUserBuildSettings.activeBuildTarget != prevTarget) EditorUserBuildSettings.SwitchActiveBuildTarget(prevGroup, prevTarget);
            Debug.Log($"[RETURN72 Video] Build bản quay: {report.summary.result}");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        [MenuItem("RETURN72/Video mốc · 2. Ghép mp4 từ ảnh đã quay")]
        public static void EncodeAll()
        {
            Directory.CreateDirectory(FinalDir);
            int made = 0;
            foreach (string code in Return72VideoCapture.Codes)
            {
                if (code.StartsWith("CT-")) continue;
                string dir = Path.Combine(FramesDir, code);
                if (!Directory.Exists(dir)) continue;
                var jpgs = Directory.GetFiles(dir, "*.jpg").OrderBy(f => f, StringComparer.Ordinal).ToArray();
                if (jpgs.Length == 0) continue;
                float[] pcm = ReadF32(Path.Combine(AudioDir, code + ".f32"));
                string outPath = Path.Combine(FinalDir, code + ".mp4");
                if (File.Exists(outPath)) File.Delete(outPath);

                var vAttr = new VideoTrackEncoderAttributes(new H264EncoderAttributes
                {
                    gopSize = 30, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High,
                })
                {
                    frameRate = new MediaRational(Return72VideoCapture.FrameRate), width = W, height = H,
                    includeAlpha = false, bitRateMode = VideoBitrateMode.Medium,
                };
                var aAttr = new AudioTrackAttributes { sampleRate = new MediaRational(Rate), channelCount = 2, language = "vi" };
                int spf = Rate / Return72VideoCapture.FrameRate * 2;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                var rgba = new Texture2D(W, H, TextureFormat.RGBA32, false);   // JPG nạp ra RGB24, bộ mã hoá cần RGBA32
                var chunk = new float[spf];
                using (var enc = new MediaEncoder(outPath, vAttr, aAttr))
                {
                    for (int i = 0; i < jpgs.Length; i++)
                    {
                        tex.LoadImage(File.ReadAllBytes(jpgs[i]));
                        if (tex.width != W || tex.height != H) throw new Exception($"{jpgs[i]}: {tex.width}×{tex.height}");
                        rgba.SetPixels32(tex.GetPixels32());
                        rgba.Apply(false);
                        enc.AddFrame(rgba);
                        int off = i * spf;
                        for (int k = 0; k < spf; k++) chunk[k] = off + k < pcm.Length ? pcm[off + k] : 0f;
                        using (var buf = new NativeArray<float>(chunk, Allocator.Temp)) enc.AddSamples(buf);
                    }
                }
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(rgba);
                Debug.Log($"[RETURN72 Video] {code}: {jpgs.Length} hình, tiếng {(pcm.Length > 0 ? "có" : "KHÔNG")}, {new FileInfo(outPath).Length / 1024} KB");
                made++;
            }
            Return72VideoManifest.Refresh();
            AssetDatabase.Refresh();
            Debug.Log($"[RETURN72 Video] Đã ghép {made} video vào {FinalDir}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static float[] ReadF32(string path)
        {
            if (!File.Exists(path)) return new float[0];
            var bytes = File.ReadAllBytes(path);
            var f = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, f, 0, f.Length * 4);
            return f;
        }
    }
}
