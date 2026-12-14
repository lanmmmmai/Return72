using System;
using System.Collections.Generic;
using System.IO;
using RETURN72.Core;
using UnityEngine;
using UnityEngine.Video;

namespace RETURN72.UI
{
    /// <summary>
    /// Chỗ cắm video thật cho 11 mục trong sheet Video (V00-1 … V03-2, d39, d74).
    /// Chép file vào Assets/StreamingAssets/RETURN72Video/&lt;mã&gt;.mp4 (ví dụ d39.mp4, V02-3.mp4) rồi build lại là xong:
    /// lúc build, Return72VideoManifest ghi danh sách mã có file vào Resources/RETURN72VideoManifest.txt,
    /// game đọc danh sách đó để biết mã nào có video. Mã chưa có file thì vẫn hiện thẻ ngày như cũ.
    /// Video chạy toàn màn hình, tạm dừng game, có nút "Bỏ qua"; lỗi phát video thì tự bỏ qua.
    /// Khuyên dùng H.264 + AAC, 1280×720, dưới 15 MB mỗi video (bản web tải qua mạng).
    /// </summary>
    public class Return72VideoSlot : MonoBehaviour
    {
        public const string Folder = "RETURN72Video";
        public const string ManifestResource = "RETURN72VideoManifest";

        private static HashSet<string> available;
        private static Return72VideoSlot current;

        private VideoPlayer player;
        private RenderTexture target;
        private Action onDone;
        private GameState resumeState;
        private bool pausedGame;
        private float elapsed;
        private bool started;
        private Font font;

        public static bool IsPlaying => current != null;
        /// <summary>Video đã giải mã và đang chạy (không phải đang chờ hay đã lỗi).</summary>
        public static bool HasStarted => current != null && current.started;

        /// <summary>Mã này có file video trong bản build không.</summary>
        public static bool Has(string code)
        {
            if (available == null)
            {
                available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var ta = Resources.Load<TextAsset>(ManifestResource);
                if (ta != null)
                    foreach (var line in ta.text.Split('\n'))
                    {
                        string c = line.Trim();
                        if (c.Length > 0) available.Add(c);
                    }
            }
            return !string.IsNullOrEmpty(code) && available.Contains(code);
        }

        /// <summary>Phát video theo mã nếu có. Trả về false (không làm gì) khi chưa có file, để bên gọi hiện thẻ ngày.</summary>
        public static bool TryPlay(string code, Action done = null)
        {
            if (current != null || !Has(code)) return false;
            var go = new GameObject("RETURN72_Video_" + code);
            DontDestroyOnLoad(go);
            current = go.AddComponent<Return72VideoSlot>();
            current.Begin(code, done);
            return true;
        }

        private void Begin(string code, Action done)
        {
            onDone = done;
            var gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.Playing)
            {
                resumeState = gm.State;
                pausedGame = true;
                gm.SetState(GameState.Paused);
            }

            target = new RenderTexture(1280, 720, 0);
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.source = VideoSource.Url;
            player.url = Path.Combine(Application.streamingAssetsPath, Folder, code + ".mp4");
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = target;
            player.audioOutputMode = VideoAudioOutputMode.Direct;
            player.isLooping = false;
            player.skipOnDrop = true;
            player.errorReceived += (_, msg) => { Debug.LogWarning($"[RETURN72 Video] {code}: {msg}"); Close(); };
            player.loopPointReached += _ => Close();
            player.prepareCompleted += p => { started = true; p.Play(); };
            player.Prepare();
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            // Mạng chậm hoặc trình duyệt chặn: chờ tối đa 12 giây rồi bỏ qua, không kẹt người chơi.
            if (!started && elapsed > 12f) Close();
        }

        private void Close()
        {
            if (current != this) return;
            current = null;
            if (player != null) player.Stop();
            if (target != null) target.Release();
            if (pausedGame && GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                GameManager.Instance.SetState(resumeState);
            var cb = onDone;
            Destroy(gameObject);
            cb?.Invoke();
        }

        private void OnGUI()
        {
            if (current != this) return;
            float sw = Screen.width, sh = Screen.height;
            var prev = GUI.color;
            GUI.depth = -200;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (started && target != null)
            {
                float vh = Mathf.Min(sh, sw * 9f / 16f), vw = vh * 16f / 9f;
                GUI.DrawTexture(new Rect((sw - vw) * 0.5f, (sh - vh) * 0.5f, vw, vh), target, ScaleMode.ScaleToFit);
            }
            if (font == null) font = Return72Fonts.Vietnamese(28);
            var skip = new GUIStyle(GUI.skin.button) { font = font, fontSize = Mathf.RoundToInt(sh / 42f) };
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            float bw = sh * 0.22f, bh = sh * 0.065f;
            if (GUI.Button(new Rect(sw - bw - sh * 0.04f, sh - bh - sh * 0.04f, bw, bh), "Bỏ qua", skip))
            {
                GUI.color = prev;
                Close();
                return;
            }
            GUI.color = prev;
        }
    }
}
