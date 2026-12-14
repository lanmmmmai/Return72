using System;
using System.IO;
using System.Linq;
using RETURN72.Auth;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Build để đưa lên itch.io bằng butler:
    ///   - Web (WebGL): kênh "web", chơi ngay trên trình duyệt kể cả điện thoại. Cần module Web Build Support.
    ///   - macOS: kênh "mac".
    /// Chạy bằng menu RETURN72 → Build ..., hoặc tạo file Temp/r72_build_web.trigger / Temp/r72_build_mac.trigger khi Editor
    /// đang mở. Kết quả ghi vào Temp/r72_build_result.txt. Build xong tự chuyển nền tảng về như cũ (thường là iOS).
    /// </summary>
    [InitializeOnLoad]
    public static class Return72ItchBuild
    {
        public const string WebDir = "Builds/itch/web";
        public const string MacDir = "Builds/itch/mac";
        const string ResultPath = "Temp/r72_build_result.txt";

        static Return72ItchBuild()
        {
            EditorApplication.update += PollTrigger;
        }

        static double _nextPoll;

        static void PollTrigger()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 2.0;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer
                || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (TakeTrigger("Temp/r72_build_web.trigger")) BuildWeb();
            else if (TakeTrigger("Temp/r72_build_mac.trigger")) BuildMac();
        }

        static bool TakeTrigger(string path)
        {
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }

        [MenuItem("RETURN72/Build Web (itch.io, chơi trên điện thoại)")]
        public static void BuildWeb()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                Finish("FAIL|module|Chưa cài Web Build Support. Unity Hub → Installs → 6000.6.7f1 → Add modules → Web Build Support.");
                return;
            }

            // itch.io không gửi header Content-Encoding cho file .gz: bật decompression fallback để trình duyệt tự giải nén.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            // Một thư viện native trong project (bindings.cpp) dùng embind của Emscripten: thiếu cờ này thì wasm-ld báo
            // "undefined symbol: _embind_register_class".
            // Thư viện đó đến từ com.unity.dt.app-ui (gói phụ của Unity AI Assistant). Truyền -lembind không đủ vì Unity không
            // tự kéo thư viện hệ thống của Emscripten, nên trỏ thẳng tới libembind.a trong bộ WebGL của Editor.
            string embindLib = Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.WebGL, BuildOptions.None),
                "BuildTools/Emscripten/emscripten/cache/sysroot/lib/wasm32-emscripten/libembind.a");
            PlayerSettings.WebGL.emscriptenArgs = File.Exists(embindLib) ? $"-lembind \"{embindLib}\"" : "-lembind";

            Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, WebDir, WebDir, () =>
            {
                // Unity có thể báo Success dù bước đóng gói WebGL lỗi (vd. module vừa cài mà chưa khởi động lại Editor).
                if (!File.Exists(Path.Combine(WebDir, "index.html")))
                    throw new Exception("Build không tạo ra index.html. Nếu vừa cài Web Build Support, hãy tắt và mở lại Unity.");
                File.WriteAllText(Path.Combine(WebDir, Return72WebLogin.CallbackPage), CallbackHtml());
            });
        }

        [MenuItem("RETURN72/Build macOS (itch.io)")]
        public static void BuildMac()
        {
            Build(BuildTarget.StandaloneOSX, BuildTargetGroup.Standalone, MacDir, Path.Combine(MacDir, "RETURN 72.app"), null);
        }

        static void Build(BuildTarget target, BuildTargetGroup group, string dir, string location, Action after)
        {
            var previousTarget = EditorUserBuildSettings.activeBuildTarget;
            var previousGroup = BuildPipeline.GetBuildTargetGroup(previousTarget);
            string result;
            try
            {
                Return72VideoManifest.Refresh();   // mã video nào có file thì game phát video thay thẻ ngày
                string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0) throw new Exception("Build Settings chưa có scene nào được bật.");

                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = location,
                    target = target,
                    targetGroup = group,
                    options = BuildOptions.None,
                });

                var s = report.summary;
                if (s.result == BuildResult.Succeeded)
                {
                    after?.Invoke(); // có thể ném lỗi nếu bản build thiếu file
                    result = $"OK|{target}|{Path.GetFullPath(dir)}|{s.totalSize / (1024 * 1024)} MB|{s.totalTime.TotalMinutes:0.0} phút";
                }
                else
                {
                    result = $"FAIL|{target}|{s.result}|{s.totalErrors} lỗi|" + string.Join(" / ",
                        report.steps.SelectMany(st => st.messages)
                              .Where(m => m.type == LogType.Error || m.type == LogType.Exception)
                              .Select(m => m.content).Take(5));
                }
            }
            catch (Exception e)
            {
                result = $"FAIL|{target}|exception|{e.Message}";
            }
            finally
            {
                if (EditorUserBuildSettings.activeBuildTarget != previousTarget)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(previousGroup, previousTarget);
            }
            Finish(result);
        }

        static void Finish(string result)
        {
            Directory.CreateDirectory("Temp");
            File.WriteAllText(ResultPath, result);
            Debug.Log("[RETURN72 itch] " + result);
        }

        /// <summary>
        /// Trang mà Google/Facebook (qua Supabase) quay về sau khi đăng nhập trên bản web. Nó gửi phiên đăng nhập lên
        /// Supabase theo sid (hàm r72_handoff_put), xoá token khỏi thanh địa chỉ, rồi nhắc người chơi quay lại tab game.
        /// </summary>
        static string CallbackHtml() => @"<!DOCTYPE html>
<html lang=""vi""><head><meta charset=""utf-8""><meta name=""viewport"" content=""width=device-width,initial-scale=1"">
<title>RETURN 72 - Đăng nhập</title></head>
<body style=""margin:0;font-family:Arial,Helvetica,sans-serif;background:#F3F3F1;color:#333;text-align:center;padding:64px 20px;"">
<div style=""font-size:24px;font-weight:bold;letter-spacing:1px;color:#556B2F;"">RETURN 72</div>
<h2 id=""t"" style=""color:#444;margin:28px 0 12px;"">Đang hoàn tất đăng nhập...</h2>
<p id=""m"" style=""font-size:15px;line-height:22px;color:#555;""></p>
<script>
(function () {
  var q = new URLSearchParams(location.search), sid = q.get('sid') || '';
  q.delete('sid');
  var h = location.hash.replace(/^#/, ''), rest = q.toString();
  var payload = [h, rest].filter(Boolean).join('&');
  var T = document.getElementById('t'), M = document.getElementById('m');
  if (!/^[0-9a-f]{32,128}$/.test(sid) || !payload) {
    T.textContent = 'Liên kết đăng nhập không hợp lệ';
    M.textContent = 'Quay lại game và bấm đăng nhập lại.';
    return;
  }
  fetch('" + Return72SupabaseClient.SupabaseUrl + @"/rest/v1/rpc/r72_handoff_put', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'apikey': '" + Return72SupabaseClient.SupabasePublishableKey + @"' },
    body: JSON.stringify({ p_sid: sid, p_payload: payload })
  }).then(function (r) {
    if (!r.ok) throw new Error(r.status);
    history.replaceState(null, '', location.pathname);
    var ok = payload.indexOf('access_token=') >= 0;
    T.textContent = ok ? 'Đăng nhập thành công!' : 'Đăng nhập chưa hoàn tất';
    M.textContent = ok ? 'Quay lại tab RETURN 72, game sẽ tự vào trong vài giây.' : 'Quay lại game để xem chi tiết.';
    setTimeout(function () { try { window.close(); } catch (e) {} }, 1500);
  }).catch(function () {
    T.textContent = 'Không gửi được kết quả đăng nhập';
    M.textContent = 'Kiểm tra mạng rồi bấm đăng nhập lại trong game.';
  });
})();
</script>
</body></html>
";
    }
}
