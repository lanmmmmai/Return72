using RETURN72.Audio;
using RETURN72.Core;
using RETURN72.Narrative;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// H3-16 · Cửa Tây 16/9/1972 — Hải ở lại chặn hậu, hy sinh NGOÀI MÀN HÌNH. BẢN THỬ, CHỜ SENSITIVITY REVIEW (Lock 05, #7).
    /// Tác giả chốt 30/11: người chơi điều khiển khoảng 30 giây; bi đông móp hiện ở khung tĩnh 1972 rồi vẫn nằm đó ở hiện tại.
    /// Không lời thoại cho khoảnh khắc hy sinh, không slow-mo, không thấy Hải ngã, không chữ ở khung tĩnh.
    ///   1. Control  — nhóm cuối đã rời Cửa Tây; người chơi đi lại bình thường, không mục tiêu, không đồng hồ.
    ///                 Hết 30 giây (hoặc đứng ở lỗ châu mai sau 12 giây, hoặc chạm MP-05) thì sang bước 2.
    ///   2. Wall     — máy quay đứng yên ở tường Cửa Tây, KHÔNG theo Hải (Hải không ở trong khung); một đợt pháo, tiếng xa dần.
    ///   3. Silence  — cắt hẳn: màn đen, im lặng.
    ///   4. Still    — khung tĩnh bi đông móp trên bậc gạch Cửa Tây 1972. Không chữ.
    ///   5. Sang Hồi 04 (Act4_CuaTay_Closure) — bi đông vẫn ở Cửa Tây hiện tại.
    /// </summary>
    [DefaultExecutionOrder(10000)]   // chạy sau bộ điều khiển camera để giữ khung hình đứng yên
    public class Act3CuaTayRearguard : MonoBehaviour
    {
        public const string DoneFlag = "act3_cuatay_rearguard_done";
        public const string LeftFlag = "act3_cuatay_group_left";   // nhóm cuối đã rời: ẩn Duyên

        public const float ControlSeconds = 30f;
        public const float ControlMinSeconds = 12f;
        public const float WallSeconds = 7f;
        public const float SilenceSeconds = 3f;
        public const float StillSeconds = 5f;

        private static readonly Vector3 Loophole = new Vector3(-42.8f, 0.2f, 48.6f);   // công sự cuối (khungdanh) cạnh MP-05
        private static readonly Vector3 WallCam = new Vector3(-35.8f, 1.7f, 46.2f);
        private static readonly Vector3 WallLook = new Vector3(-45.6f, 2.1f, 52.6f);
        public static readonly Vector3 StillOffset = new Vector3(0.72f, 0.38f, -0.58f);
        private static readonly Vector3 CanteenFallback = new Vector3(-43.5f, 0.55f, 51.8f);

        private enum Phase { Control, Wall, Silence, Still, Done }

        private static Act3CuaTayRearguard instance;
        public static bool Active => instance != null;

        private Phase phase;
        private float t;
        private int shellsPlayed;
        private Camera cam;
        private Renderer[] hiddenPlayer;
        private Vector3 stillCam, stillLook;
        private float savedListener = 1f;

        /// <summary>Đủ điều kiện mở cảnh: Hồi 03, đang ở 1972, Duyên đã trao sổ, chưa xem cảnh.</summary>
        public static bool ShouldBegin(System.Func<string, bool> getFlag) =>
            getFlag(Act3GocDongBacStory.FlagNotebook) && !getFlag(DoneFlag);

        public static void Begin()
        {
            if (instance != null) return;
            var go = new GameObject("RETURN72_Act3CuaTayRearguard");
            instance = go.AddComponent<Act3CuaTayRearguard>();
            SaveService.Instance.SetFlag(LeftFlag, true);
            MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Nhóm cuối đã rời Cửa Tây.");
        }

        /// <summary>MP-05 bị chạm giữa lúc điều khiển: vào luôn bước máy quay đứng yên.</summary>
        public static void EndControlNow()
        {
            if (instance != null && instance.phase == Phase.Control) instance.Enter(Phase.Wall);
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            // Rời 1972 / Hồi 03 giữa chừng (về sảnh, nạp lại): bỏ cảnh, lần sau vào lại thì chạy lại từ đầu.
            if (phase == Phase.Control && (gm.CurrentEra != TimelineEra.War1972 || gm.CurrentAct != 3)) { Abort(); return; }

            t += Time.unscaledDeltaTime;
            switch (phase)
            {
                case Phase.Control:
                    if (gm.State != GameState.Playing) { t -= Time.unscaledDeltaTime; return; }   // thoại / tạm dừng: không tính giờ
                    var pc = FindAnyObjectByType<PlayerController>();
                    bool atLoophole = pc != null && Flat(pc.transform.position, Loophole) < 2.2f;
                    if (t >= ControlSeconds || (t >= ControlMinSeconds && atLoophole)) Enter(Phase.Wall);
                    break;

                case Phase.Wall:
                    // Một đợt pháo: ba quả, quả sau xa hơn; âm thanh chung lặng dần về cuối.
                    float[] at = { 1.2f, 2.6f, 3.7f };
                    float[] dist = { 14f, 22f, 34f };
                    if (shellsPlayed < at.Length && t >= at[shellsPlayed])
                    {
                        AudioManager.Instance?.PlayShellImpact(dist[shellsPlayed]);
                        shellsPlayed++;
                    }
                    AudioListener.volume = savedListener * Mathf.Clamp01(1f - Mathf.InverseLerp(4.2f, WallSeconds, t));
                    if (t >= WallSeconds) Enter(Phase.Silence);
                    break;

                case Phase.Silence:
                    AudioListener.volume = 0f;
                    if (t >= SilenceSeconds) Enter(Phase.Still);
                    break;

                case Phase.Still:
                    AudioListener.volume = 0f;
                    if (t >= StillSeconds) Enter(Phase.Done);
                    break;
            }
        }

        private void Enter(Phase next)
        {
            phase = next;
            t = 0f;
            var gm = GameManager.Instance;
            switch (next)
            {
                case Phase.Wall:
                    cam = Camera.main;
                    savedListener = AudioListener.volume > 0.01f ? AudioListener.volume : 1f;
                    gm?.SetState(GameState.Cutscene);   // ẩn HUD, khóa điều khiển, dừng pháo kích ngẫu nhiên
                    AudioManager.Instance?.StopVoiceLine();
                    HidePlayer();
                    HideMarkers();
                    break;

                case Phase.Still:
                    var canteen = GameObject.Find("Act4_BiDongChienSi_CuaTay");
                    Vector3 c = CanteenFallback;
                    if (canteen != null)
                    {
                        var rs = canteen.GetComponentsInChildren<Renderer>(true);
                        if (rs.Length > 0)
                        {
                            Bounds b = rs[0].bounds;
                            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                            c = b.center;
                        }
                    }
                    stillLook = c;
                    stillCam = c + StillOffset;
                    // Khung tĩnh chỉ có bi đông (phác thảo H3-16): ẩn mũ cối nằm cạnh để không nói thay điều đã xảy ra.
                    var helmet = GameObject.Find("Act4_MuCoiChienSi_CuaTay");
                    if (helmet != null)
                        foreach (var r in helmet.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; hiddenMarkers.Add(r); }
                    break;

                case Phase.Done:
                    AudioListener.volume = savedListener;
                    RestorePlayer();
                    RestoreMarkers();
                    SaveService.Instance.SetFlag(DoneFlag, true);
                    SaveService.Instance.SaveToDisk();
                    if (gm != null && gm.State == GameState.Cutscene) gm.SetState(GameState.Playing);
                    instance = null;
                    Destroy(gameObject);
                    TimelineCutsceneController.Instance?.PlayNamedCutscene("Act4_CuaTay_Closure");
                    break;
            }
        }

        private void Abort()
        {
            AudioListener.volume = savedListener;
            RestorePlayer();
            RestoreMarkers();
            SaveService.Instance.SetFlag(LeftFlag, false);
            instance = null;
            Destroy(gameObject);
        }

        private void LateUpdate()
        {
            if (cam == null) return;
            if (phase == Phase.Wall)
                cam.transform.SetPositionAndRotation(WallCam, Quaternion.LookRotation(WallLook - WallCam, Vector3.up));
            else if (phase == Phase.Still)
                cam.transform.SetPositionAndRotation(stillCam, Quaternion.LookRotation(stillLook - stillCam, Vector3.up));
        }

        private void OnGUI()
        {
            if (phase != Phase.Silence) return;
            GUI.depth = -150;
            var prev = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;
        }

        private readonly System.Collections.Generic.List<Behaviour> hiddenLights = new System.Collections.Generic.List<Behaviour>();
        private readonly System.Collections.Generic.List<Renderer> hiddenMarkers = new System.Collections.Generic.List<Renderer>();

        /// <summary>Vòng sáng, nhãn của các Điểm Ký Ức (MP-05 nằm ngay cạnh bi đông) không được lọt vào khung tĩnh.</summary>
        private void HideMarkers()
        {
            foreach (var mp in FindObjectsByType<RETURN72.Narrative.MemoryPoint>(FindObjectsSortMode.None))
            {
                foreach (var r in mp.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; hiddenMarkers.Add(r); }
                foreach (var l in mp.GetComponentsInChildren<Light>(true)) if (l.enabled) { l.enabled = false; hiddenLights.Add(l); }
            }
        }

        private void RestoreMarkers()
        {
            foreach (var r in hiddenMarkers) if (r != null) r.enabled = true;
            foreach (var l in hiddenLights) if (l != null) l.enabled = true;
            hiddenMarkers.Clear();
            hiddenLights.Clear();
        }

        private void HidePlayer()
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return;
            var rs = pc.GetComponentsInChildren<Renderer>(true);
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in rs) if (r.enabled) { r.enabled = false; list.Add(r); }
            hiddenPlayer = list.ToArray();
        }

        private void RestorePlayer()
        {
            if (hiddenPlayer == null) return;
            foreach (var r in hiddenPlayer) if (r != null) r.enabled = true;
            hiddenPlayer = null;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}
