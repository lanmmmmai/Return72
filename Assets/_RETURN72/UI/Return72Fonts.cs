using UnityEngine;

namespace RETURN72.UI
{
    /// <summary>
    /// Phông chữ tiếng Việt. Bản web (WebGL) không đọc được phông của máy, nên phông dựng sẵn của Unity thiếu chữ
    /// (vd. "ĐĂNG NHẬP" hiện thành "ĐĂNG NH P"). Trên web dùng Roboto đi kèm game (Resources/Fonts, Apache 2.0);
    /// iPhone/Mac giữ phông hệ thống như cũ.
    /// </summary>
    public static class Return72Fonts
    {
        private static Font _bundled;

        public static bool UseBundled => Application.platform == RuntimePlatform.WebGLPlayer;

        public static Font Bundled
        {
            get
            {
                if (_bundled == null) _bundled = Resources.Load<Font>("Fonts/Roboto-Regular");
                return _bundled;
            }
        }

        /// <summary>Phông cho chữ tiếng Việt: Roboto trên web, phông hệ thống ở nơi khác.</summary>
        public static Font Vietnamese(int size = 20)
        {
            if (UseBundled && Bundled != null) return Bundled;
            return Font.CreateDynamicFontFromOSFont(new[] { "Helvetica Neue", "Arial", "Helvetica" }, size);
        }
    }

    /// <summary>Trên web: gán Roboto làm phông mặc định của GUI.skin, để mọi GUIStyle không tự đặt phông đều hiện đủ dấu.</summary>
    [DefaultExecutionOrder(-10000)]
    public class Return72WebFontApplier : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Return72Fonts.UseBundled || Return72Fonts.Bundled == null) return;
            var go = new GameObject("R72_WebFont");
            DontDestroyOnLoad(go);
            go.AddComponent<Return72WebFontApplier>();
        }

        private void OnGUI()
        {
            var f = Return72Fonts.Bundled;
            if (f != null && GUI.skin.font != f) GUI.skin.font = f;
        }
    }
}
