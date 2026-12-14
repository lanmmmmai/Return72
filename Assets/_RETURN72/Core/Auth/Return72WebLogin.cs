using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace RETURN72.Auth
{
    /// <summary>
    /// Đăng nhập Google/Facebook khi chạy bản web (WebGL trên itch.io, chơi được bằng trình duyệt điện thoại).
    /// 1. Mở trang đăng nhập ở tab mới, quay về r72_auth_callback.html (nằm cạnh index.html của bản build) kèm mã sid ngẫu nhiên.
    /// 2. Trang đó gửi phiên đăng nhập lên Supabase (hàm r72_handoff_put) theo sid.
    /// 3. Game hỏi Supabase (r72_handoff_take) mỗi 2 giây; mỗi phiên chỉ lấy được một lần, hết hạn sau 10 phút.
    /// Không dùng window.opener vì Google/Facebook cắt liên kết giữa tab đăng nhập và tab game.
    /// </summary>
    public static class Return72WebLogin
    {
        public const string CallbackPage = "r72_auth_callback.html";

        public static bool IsWeb => Application.platform == RuntimePlatform.WebGLPlayer;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int R72_OpenPopup(string url);
        [DllImport("__Internal")] private static extern string R72_PageBaseUrl();
#else
        private static int R72_OpenPopup(string url) { Application.OpenURL(url); return 1; }
        private static string R72_PageBaseUrl() => "";
#endif

        /// <summary>Mở trang đăng nhập. Trả về sid để chờ kết quả, và opened=false nếu tab sẽ mở ở lần chạm kế tiếp.</summary>
        public static (string sid, bool opened) Begin(string provider)
        {
            string sid = NewSid();
            string redirect = R72_PageBaseUrl() + CallbackPage + "?sid=" + sid;
            string url = Return72SupabaseClient.GetOAuthAuthorizeUrl(provider, redirect);
            bool opened = R72_OpenPopup(url) == 1;
            Debug.Log($"[RETURN72 Web] Mở đăng nhập {provider}: {url}");
            return (sid, opened);
        }

        /// <summary>Chờ phiên đăng nhập. Trả về link return72://auth/callback#... cho HandleDeepLinkAsync, hoặc null nếu quá giờ.</summary>
        public static async Task<string> WaitAsync(string sid, TimeSpan timeout, Func<bool> keepWaiting = null)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < deadline)
            {
                await Awaitable.WaitForSecondsAsync(2f); // Task.Delay không chạy trên WebGL (một luồng)
                if (keepWaiting != null && !keepWaiting()) return null;
                string payload = await Return72SupabaseClient.TakeWebHandoffAsync(sid);
                if (!string.IsNullOrEmpty(payload))
                    return Return72SupabaseClient.AppRedirectUri + "#" + payload.TrimStart('#', '?');
            }
            return null;
        }

        private static string NewSid()
        {
            try
            {
                var bytes = new byte[24];
                using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
            catch
            {
                return Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
            }
        }
    }
}
