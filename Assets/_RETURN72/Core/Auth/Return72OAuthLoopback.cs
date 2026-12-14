using System;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace RETURN72.Auth
{
    /// <summary>
    /// Nhận kết quả đăng nhập Google/Facebook khi chạy trong Unity Editor hoặc bản Mac/PC, nơi link return72:// không mở lại được game.
    /// Supabase chuyển trình duyệt về http://127.0.0.1:53172/auth/callback#access_token=...; trang này đọc phần sau dấu # (trình duyệt
    /// không gửi phần đó lên máy chủ) rồi gửi lại cho game qua /auth/done?... Trên iPhone/Android game dùng return72:// như cũ.
    /// </summary>
    public static class Return72OAuthLoopback
    {
        public const int Port = 53172;
        public static string RedirectUri => $"http://127.0.0.1:{Port}/auth/callback";

        public static bool IsNeeded =>
            Application.platform != RuntimePlatform.IPhonePlayer && Application.platform != RuntimePlatform.Android
            && Application.platform != RuntimePlatform.WebGLPlayer;

        private static HttpListener _listener;

        /// <summary>
        /// Mở cổng nghe trên máy rồi chờ trình duyệt quay về. Trả về link dạng return72://auth/callback?... để đưa vào
        /// Return72SupabaseClient.HandleDeepLinkAsync, hoặc null nếu quá giờ hay không mở được cổng.
        /// </summary>
        public static async Task<string> WaitForCallbackAsync(TimeSpan timeout)
        {
            Stop();
            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
                _listener.Start();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RETURN72 OAuth] Không mở được cổng {Port}: {e.Message}");
                Stop();
                return null;
            }

            var listener = _listener;
            var deadline = DateTime.UtcNow + timeout;
            try
            {
                while (DateTime.UtcNow < deadline && listener.IsListening)
                {
                    var ctxTask = listener.GetContextAsync();
                    var done = await Task.WhenAny(ctxTask, Task.Delay(deadline - DateTime.UtcNow));
                    if (done != ctxTask) break;

                    var ctx = ctxTask.Result;
                    string path = ctx.Request.Url.AbsolutePath;
                    if (path == "/auth/callback")
                    {
                        Respond(ctx, Page("Đang hoàn tất đăng nhập...",
                            "<script>var h=location.hash.substring(1),q=location.search.substring(1);" +
                            "location.replace('/auth/done?'+[q,h].filter(Boolean).join('&'));</script>"));
                    }
                    else if (path == "/auth/done")
                    {
                        string query = ctx.Request.Url.Query.TrimStart('?');
                        bool ok = query.Contains("access_token=");
                        Respond(ctx, Page(ok ? "Đăng nhập thành công!" : "Đăng nhập chưa hoàn tất",
                            ok ? "<p>Bạn có thể đóng tab này và quay lại RETURN 72.</p>"
                               : "<p>Quay lại game để xem chi tiết.</p>"));
                        return Return72SupabaseClient.AppRedirectUri + "?" + query;
                    }
                    else
                    {
                        ctx.Response.StatusCode = 404;
                        ctx.Response.Close();
                    }
                }
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RETURN72 OAuth] Lỗi khi chờ trình duyệt quay về: {e.Message}");
                return null;
            }
            finally
            {
                if (_listener == listener) Stop();
            }
        }

        public static void Stop()
        {
            try { _listener?.Stop(); _listener?.Close(); } catch { }
            _listener = null;
        }

        private static string Page(string title, string body) =>
            "<!DOCTYPE html><html lang=\"vi\"><head><meta charset=\"utf-8\"><title>RETURN 72</title></head>" +
            "<body style=\"font-family:Arial,sans-serif;background:#F3F3F1;color:#333;text-align:center;padding-top:80px;\">" +
            $"<h2 style=\"color:#556B2F;\">{title}</h2>{body}</body></html>";

        private static void Respond(HttpListenerContext ctx, string html)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(html);
            ctx.Response.ContentType = "text/html; charset=utf-8";
            ctx.Response.ContentLength64 = bytes.Length;
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.Close();
        }
    }
}
