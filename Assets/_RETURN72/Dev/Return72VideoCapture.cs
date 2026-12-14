// Chỉ biên dịch trong Editor và bản build kiểm thử (ký hiệu R72_DEV, bật trong Return72VideoEncode.BuildCapturePlayer);
// bản phát hành (itch, iOS, WebGL) không chứa code này.
#if UNITY_EDITOR || R72_DEV
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using RETURN72.Core;
using RETURN72.UI;
using RETURN72.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RETURN72.Dev
{
    /// <summary>
    /// Quay 11 video mốc (sheet Video) bằng chính cảnh 3D 1972 của game. Hình là TÁI DỰNG trong game, không phải
    /// tư liệu gốc, nên mỗi video có nhãn "TÁI DỰNG" ở góc hình.
    /// Chỉ chạy trong bản build quay riêng, mở với cờ -r72capture &lt;thư mục&gt; [-r72codes V01,d39].
    /// Không có trong bản web; người chơi không bao giờ kích hoạt được.
    /// Mỗi video ghi 600 ảnh JPG (20 giây, 30 hình/giây, 1280×720). Return72VideoEncode ghép ảnh với tiếng
    /// (Tools/Video/make_capture_audio.py) thành Assets/StreamingAssets/RETURN72Video/&lt;mã&gt;.mp4.
    /// Cả quy trình: menu RETURN72 → Quay video mốc (tái dựng), hoặc Tools/Video/capture_all.sh
    /// </summary>
    public class Return72VideoCapture : MonoBehaviour
    {
        private const string Trigger = "Temp/r72_capture.trigger";
        private const int W = 1280, H = 720, Fps = 30;
        private const float Seconds = 20f;
        private const float Exposure = 1.1f;

        private delegate void Path(float t, out Vector3 pos, out Vector3 look);

        private struct Shot
        {
            public string Code, Date, Text;
            public int Act;
            public Path Cam;
        }

        private static Path Dolly(Vector3 a, Vector3 b, Vector3 lookA, Vector3 lookB) =>
            (float t, out Vector3 p, out Vector3 l) => { float s = Mathf.SmoothStep(0f, 1f, t); p = Vector3.Lerp(a, b, s); l = Vector3.Lerp(lookA, lookB, s); };

        private static Path Orbit(Vector3 center, float radius, float height, float deg0, float deg1) =>
            (float t, out Vector3 p, out Vector3 l) =>
            {
                float d = Mathf.Lerp(deg0, deg1, Mathf.SmoothStep(0f, 1f, t)) * Mathf.Deg2Rad;
                p = center + new Vector3(Mathf.Cos(d) * radius, height, Mathf.Sin(d) * radius);
                l = center;
            };

        // Thành cổ: x −52..52, z 0..104, tâm (0, 0, 52). Cửa Đông x=+44, Cửa Tây x=−44, sông Thạch Hãn x < −144.
        private static readonly Shot[] Shots =
        {
            new Shot { Code = "V00-1", Act = 1, Date = "28/6/1972", Text = "Lam Sơn 72 mở màn",
                Cam = Dolly(new Vector3(92f, 3.8f, 32f), new Vector3(84f, 8.2f, 40f), new Vector3(58f, 2.4f, 51f), new Vector3(54f, 1.8f, 52f)) },
            new Shot { Code = "V00-2", Act = 1, Date = "3–6/7/1972", Text = "Lực lượng tiến công áp sát ngoại vi thị xã",
                Cam = Dolly(new Vector3(96f, 3.2f, 36f), new Vector3(84f, 2.8f, 42f), new Vector3(56f, 2.0f, 50f), new Vector3(52f, 1.8f, 52f)) },
            new Shot { Code = "V01", Act = 1, Date = "16/7/1972", Text = "Vòng vây ba mặt hình thành",
                Cam = Dolly(new Vector3(62f, 11f, 122f), new Vector3(-26f, 11f, 124f), new Vector3(30f, 1f, 98f), new Vector3(-40f, 1f, 98f)) },
            new Shot { Code = "V02-1", Act = 1, Date = "18/7/1972", Text = "Phản kích giành lại các chốt",
                Cam = Dolly(new Vector3(34f, 1.7f, 42f), new Vector3(39f, 1.6f, 59f), new Vector3(48f, 1.3f, 47f), new Vector3(48f, 1.3f, 56f)) },
            new Shot { Code = "V02-2", Act = 2, Date = "22/7/1972", Text = "Trận Long Quang",
                Cam = Dolly(new Vector3(-72f, 7f, 22f), new Vector3(-76f, 6f, 64f), new Vector3(-44f, 3f, 38f), new Vector3(-44f, 3f, 60f)) },
            new Shot { Code = "V02-3", Act = 2, Date = "25–27/7/1972", Text = "Giao tranh ở góc Đông-Nam",
                Cam = Dolly(new Vector3(82f, 13f, -26f), new Vector3(76f, 12f, -19f), new Vector3(48f, 2f, 6f), new Vector3(46f, 2f, 8f)) },
            new Shot { Code = "V02-4", Act = 2, Date = "28/7/1972", Text = "Mặt trận đổi lực lượng tiến công",
                Cam = Dolly(new Vector3(-4f, 11f, -16f), new Vector3(4f, 10f, -12f), new Vector3(-40f, 0f, 58f), new Vector3(40f, 0f, 58f)) },
            new Shot { Code = "V03-1", Act = 2, Date = "24–30/8/1972", Text = "Tiếp tế ban đêm duy trì các chốt",
                Cam = Dolly(new Vector3(-157f, 1.9f, 38f), new Vector3(-156f, 1.8f, 62f), new Vector3(-147f, -0.2f, 48f), new Vector3(-147f, -0.2f, 57f)) },
            new Shot { Code = "V03-2", Act = 3, Date = "4–6/9/1972", Text = "Mưa lớn, sông dâng, công sự sụt lở",
                Cam = Dolly(new Vector3(28f, 3.2f, 78f), new Vector3(34f, 2.8f, 85f), new Vector3(43f, 0.5f, 95f), new Vector3(44f, 0.4f, 96f)) },
            new Shot { Code = "d39", Act = 2, Date = "5/8/1972", Text = "",
                Cam = Dolly(new Vector3(-93f, 3.2f, 29f), new Vector3(-99f, 2.4f, 35f), new Vector3(-106f, 1f, 42f), new Vector3(-106f, 0.8f, 43f)) },
            new Shot { Code = "d74", Act = 3, Date = "9/9/1972", Text = "",
                Cam = Dolly(new Vector3(22f, 3.6f, 80f), new Vector3(-18f, 3.6f, 86f), new Vector3(-10f, 1f, 96f), new Vector3(-44f, 1f, 96f)) },
            // Chỉ để kiểm góc máy cảnh Cửa Tây H3-16 (Act3CuaTayRearguard), không encode thành video: -r72codes CT-wall,CT-still
            new Shot { Code = "CT-wall", Act = 3, Date = "", Text = "",
                Cam = Dolly(new Vector3(-35.8f, 1.7f, 46.2f), new Vector3(-35.8f, 1.7f, 46.2f), new Vector3(-45.6f, 2.1f, 52.6f), new Vector3(-45.6f, 2.1f, 52.6f)) },
            new Shot { Code = "CT-still", Act = 3, Date = "", Text = "",
                Cam = Dolly(new Vector3(-42.78f, 0.98f, 51.22f), new Vector3(-42.78f, 0.98f, 51.22f), new Vector3(-43.5f, 0.6f, 51.8f), new Vector3(-43.5f, 0.6f, 51.8f)) },
        };

        // ---------------------------------------------------------------- khởi chạy

        /// <summary>Danh sách mã video theo thứ tự quay (bước ghép mp4 trong Editor dùng lại).</summary>
        public static string[] Codes => Array.ConvertAll(Shots, x => x.Code);
        public const int FramesPerVideo = (int)(Seconds * Fps);
        public const int FrameRate = Fps;

        private static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == name) return i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "";
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            // Chỉ chạy khi mở bản build quay riêng với cờ -r72capture (Return72VideoEncode.BuildCapturePlayer); người chơi không bao giờ kích hoạt.
#if UNITY_WEBGL || UNITY_EDITOR
            return;
#else
            string trailerDir = Arg("-r72trailer");
            if (!string.IsNullOrEmpty(trailerDir))
            {
                Return72PromoTrailerCapture.TryAutoStart(trailerDir, Arg("-r72codes"));
                return;
            }
            string outDir = Arg("-r72capture");
            if (string.IsNullOrEmpty(outDir)) return;
            string codes = Arg("-r72codes");
            Application.runInBackground = true;   // cửa sổ không cần được chọn vẫn quay tiếp
            var go = new GameObject("RETURN72_VideoCapture");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<Return72VideoCapture>();
            c.outRoot = outDir;
            c.only = !string.IsNullOrEmpty(codes) ? new HashSet<string>(codes.Split(',')) : null;
#endif
        }

        // ---------------------------------------------------------------- quay

        private HashSet<string> only;
        private string outRoot;
        private readonly StringBuilder log = new StringBuilder();
        private Camera cam;
        private RenderTexture rt;
        private Texture2D frame;
        private UnityEngine.UI.Image black;
        private UnityEngine.UI.Text dateText, bodyText, tagText;

        private void Log(string s) { Debug.Log("[RETURN72 Capture] " + s); log.AppendLine(s); }

        private IEnumerator Start()
        {
            Log("Bắt đầu " + DateTime.Now.ToString("HH:mm:ss"));
            float voice = 0f;
            var gm = GameManager.Instance;
            // Không lồng tiếng vào video mốc: tắt giọng thoại trong lúc quay, quay xong trả lại.
            if (gm != null) { voice = gm.VoiceVolume; gm.UpdateSettings(gm.GraphicsQualityLevel, gm.CameraSensitivity, gm.MusicVolume, gm.SfxVolume, 0f, gm.SubtitlesEnabled); }

            yield return new WaitForSecondsRealtime(3f);
            gm = GameManager.Instance;
            gm.SetAct(1);
            gm.SetState(GameState.Playing);
            gm.SetTimelineEra(TimelineEra.War1972, true);
            var world = CitadelDualEraWorld.Instance;
            if (world != null)
            {
                var task = world.EnsureWar1972SpawnedAsync();
                float waited = 0f;
                while (!task.IsCompleted && waited < 300f) { waited += Time.unscaledDeltaTime; yield return null; }
                Log($"Chiến trường 1972 dựng xong sau {waited:0}s");
            }
            else Log("CẢNH BÁO: không thấy CitadelDualEraWorld");

            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            SetupCamera();

            int lastAct = -1;
            foreach (var shot in Shots)
            {
                if (only != null && !only.Contains(shot.Code)) continue;
                if (only == null && shot.Code.StartsWith("CT-")) continue;   // khung kiểm góc máy: chỉ quay khi gọi tên
                if (shot.Code == "CT-still")
                {
                    var helmet = GameObject.Find("Act4_MuCoiChienSi_CuaTay");
                    if (helmet != null) foreach (var r in helmet.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                }
                if (shot.Act != lastAct)
                {
                    gm.SetAct(shot.Act);
                    gm.SetTimelineEra(TimelineEra.War1972, true);
                    lastAct = shot.Act;
                    yield return new WaitForSecondsRealtime(8f);   // các Hồi dựng NPC/ánh sáng bất đồng bộ
                }
                HideGameplayMarkers();
                yield return Record(shot);
            }

            if (gm != null) gm.UpdateSettings(gm.GraphicsQualityLevel, gm.CameraSensitivity, gm.MusicVolume, gm.SfxVolume, voice, gm.SubtitlesEnabled);
            Log("Xong " + DateTime.Now.ToString("HH:mm:ss"));
            File.WriteAllText(System.IO.Path.Combine(outRoot, "capture_log.txt"), log.ToString(), new UTF8Encoding(false));
            Application.Quit(0);
        }
        private void SetupCamera()
        {
            var go = new GameObject("RETURN72_CaptureCam");
            go.transform.SetParent(transform, false);
            cam = go.AddComponent<Camera>();
            var main = Camera.main;
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1200f;
            cam.depth = (main != null ? main.depth : 0f) - 10f;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.enabled = false;
            cam.allowHDR = true;
            var data = go.GetComponent<UniversalAdditionalCameraData>() ?? go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            frame = new Texture2D(W, H, TextureFormat.RGBA32, false);

            // Cảnh đêm của game tối cho màn hình nhỏ: nâng phơi sáng riêng lúc quay.
            var vgo = new GameObject("RETURN72_CaptureExposure");
            vgo.transform.SetParent(transform, false);
            var vol = vgo.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = true;
            vol.priority = 1000f;
            var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(Exposure);
            ca.contrast.Override(8f);
            vol.sharedProfile = prof;

            // Chữ trên hình: canvas riêng của máy quay, không dính HUD của game.
            var cgo = new GameObject("RETURN72_CaptureCanvas");
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 0.5f;
            var scaler = cgo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(W, H);
            Font font = Return72Fonts.Vietnamese(48);

            dateText = MakeText(cgo.transform, font, 54, FontStyle.Bold, new Vector2(0.5f, 0.56f), new Color(0.93f, 0.89f, 0.78f));
            bodyText = MakeText(cgo.transform, font, 30, FontStyle.Normal, new Vector2(0.5f, 0.45f), new Color(0.90f, 0.89f, 0.85f));
            tagText = MakeText(cgo.transform, font, 18, FontStyle.Normal, new Vector2(0.86f, 0.06f), new Color(0.86f, 0.84f, 0.76f));
            tagText.text = "TÁI DỰNG · không phải tư liệu gốc";

            var bgo = new GameObject("Black", typeof(RectTransform));
            bgo.transform.SetParent(cgo.transform, false);
            black = bgo.AddComponent<UnityEngine.UI.Image>();
            black.color = Color.black;
            var br = (RectTransform)bgo.transform;
            br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
            black.transform.SetAsFirstSibling();
        }

        private static UnityEngine.UI.Text MakeText(Transform parent, Font font, int size, FontStyle style, Vector2 anchor, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<UnityEngine.UI.Text>();
            t.font = font; t.fontSize = size; t.fontStyle = style; t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var shadow = go.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.sizeDelta = new Vector2(W * 0.9f, size * 2f);
            return t;
        }

        /// <summary>Video mốc không có dấu hiệu chơi game: tắt cột sáng/vòng/nhãn của điểm ký ức, vòng trinh sát, chữ nổi.</summary>
        private static void HideGameplayMarkers()
        {
            foreach (var mp in FindObjectsByType<RETURN72.Narrative.MemoryPoint>(FindObjectsSortMode.None))
            {
                foreach (var r in mp.GetComponentsInChildren<Renderer>(true))
                    if (!InTouchObject(r.transform, mp.transform)) r.enabled = false;
                foreach (var l in mp.GetComponentsInChildren<Light>(true))
                    if (!InTouchObject(l.transform, mp.transform)) l.enabled = false;
            }
            foreach (var rp in FindObjectsByType<RETURN72.Gameplay.ReconScoutPoint>(FindObjectsSortMode.None))
            {
                foreach (var r in rp.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (var l in rp.GetComponentsInChildren<Light>(true)) l.enabled = false;
            }
            foreach (var tm in FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
            {
                var r = tm.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
            }
        }

        private static bool InTouchObject(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
                if (t.name.StartsWith("MP_TouchObject_")) return true;
            return false;
        }

        private static void SetAlpha(UnityEngine.UI.Graphic g, float a) { var c = g.color; c.a = a; g.color = c; }

        private IEnumerator Record(Shot shot)
        {
            string dir = System.IO.Path.Combine(outRoot, shot.Code);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            int frames = FramesPerVideo;
            dateText.text = shot.Date;
            bodyText.text = shot.Text;
            Time.captureFramerate = Fps;
            float t0 = Time.time;
            for (int i = 0; i < frames; i++)
            {
                float sec = i / (float)Fps, t = sec / Seconds;
                if (GameManager.Instance.State != GameState.Playing) GameManager.Instance.SetState(GameState.Playing);
                if (i % 30 == 0) HideGameplayMarkers();   // NPC/đồ vật của Hồi có thể dựng muộn
                shot.Cam(t, out var p, out var l);
                Quaternion rot = Quaternion.LookRotation(l - p, Vector3.up);
                cam.transform.SetPositionAndRotation(p, rot);
                cam.backgroundColor = RenderSettings.fogColor;
                var mainCam = Camera.main;
                if (mainCam != null && mainCam != cam)
                {
                    mainCam.transform.SetPositionAndRotation(p, rot);
                    mainCam.backgroundColor = RenderSettings.fogColor;
                }

                // Mở từ đen 1s, chữ hiện 1–2,2s, giữ tới 15s, tắt dần tới 16,5s, đóng về đen 19–20s.
                SetAlpha(black, Mathf.Max(1f - sec, Mathf.Clamp01(sec - (Seconds - 1f))));
                float ta = Mathf.Clamp01((sec - 1f) / 1.2f) * Mathf.Clamp01((16.5f - sec) / 1.5f);
                SetAlpha(dateText, ta); SetAlpha(bodyText, ta);
                SetAlpha(tagText, 0.75f * Mathf.Clamp01(sec - 0.5f) * Mathf.Clamp01(Seconds - 0.5f - sec));

                yield return null;
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
                frame.Apply(false);
                RenderTexture.active = prev;
                File.WriteAllBytes(System.IO.Path.Combine(dir, $"f{i:00000}.jpg"), frame.EncodeToJPG(93));
                if (i % 150 == 0) Debug.Log($"[RETURN72 Capture] {shot.Code} hình {i}/{frames}");
            }
            Time.captureFramerate = 0;
            Log($"{shot.Code}: {frames} hình, game-time {Time.time - t0:0.0}s");
        }
    }
}
#endif
