using RETURN72.Auth;
using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RETURN72.UI
{
    /// <summary>
    /// Giao diện Menu Tạm dừng (Tiếp tục / Bảng Kỷ vật / Lưu tiến độ / Cài đặt / Thoát),
    /// Bảng Cài đặt (Chất lượng đồ họa, Độ nhạy camera, Âm lượng Nhạc/SFX/Thoại, Phụ đề)
    /// và Bảng "Kỷ vật" xem lại các hiện vật lịch sử đã thu thập (gồm Chiếc bi đông móp A3) kèm nguồn tư liệu.
    /// </summary>
    [DisallowMultipleComponent]
    public class PauseAndSettingsUI : MonoBehaviour
    {
        public static PauseAndSettingsUI Instance { get; private set; }

        private enum PanelMode
        {
            Hidden = 0,
            PauseMain = 1,
            Settings = 2,
            RelicsJournal = 3
        }

        private PanelMode currentPanel = PanelMode.Hidden;
        private int selectedRelicIndex = 0;

        // Biến tạm khi chỉnh Cài đặt
        private int editQuality = 2;
        private float editCamSens = 1.0f;
        private float editMusicVol = 0.65f;
        private float editSfxVol = 0.85f;
        private float editVoiceVol = 0.95f;
        private bool editSubtitles = true;
        private bool editAct4HudHidden;
        private int editTouchUi;

        private Texture2D dimBgTex;
        private Texture2D cardBgTex;
        private Texture2D btnGoldTex;
        private Texture2D btnSubtleTex;
        private Font vnFont;

        public bool IsAnyPanelOpen => currentPanel != PanelMode.Hidden;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_PauseSettingsRelicsUI");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PauseAndSettingsUI>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public static void TogglePauseMenu()
        {
            if (Instance == null) return;
            if (Instance.currentPanel == PanelMode.Hidden)
            {
                Instance.OpenPanel(PanelMode.PauseMain);
            }
            else
            {
                Instance.CloseAllPanels();
            }
        }

        public static void OpenRelicsPanel()
        {
            if (Instance == null) return;
            Instance.OpenPanel(PanelMode.RelicsJournal);
        }

        public static void OpenSettingsPanel()
        {
            if (Instance == null) return;
            Instance.OpenPanel(PanelMode.Settings);
        }

        private void OpenPanel(PanelMode mode)
        {
            currentPanel = mode;
            if (GameManager.Instance != null)
            {
                editQuality = GameManager.Instance.GraphicsQualityLevel;
                editCamSens = GameManager.Instance.CameraSensitivity;
                editMusicVol = GameManager.Instance.MusicVolume;
                editSfxVol = GameManager.Instance.SfxVolume;
                editVoiceVol = GameManager.Instance.VoiceVolume;
                editSubtitles = GameManager.Instance.SubtitlesEnabled;
                editAct4HudHidden = RETURN72.Player.MobileCombatSkillHUD.Act4HudHidden;
                editTouchUi = RETURN72.Player.MobileCombatSkillHUD.TouchUiMode;
                GameManager.Instance.SetState(GameState.Paused);
            }
        }

        public void CloseAllPanels()
        {
            currentPanel = PanelMode.Hidden;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
            {
                GameManager.Instance.SetState(GameState.Playing);
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (SalyAskUI.IsOpen || SalyAskUI.ClosedThisFrame) return;   // Esc đang dùng để đóng khung Hỏi Saly
                if (PlayerSkillAndMemoryUI.IsOpen) return;                   // Esc đang dùng để đóng Bảng Kỹ Năng
                if ((RETURN72.Player.PlayerWeaponPose.Active != null && RETURN72.Player.PlayerWeaponPose.Active.GrenadeAiming) || RETURN72.Player.PlayerWeaponPose.EscapeConsumedThisFrame) return;   // Esc hủy ngắm lựu đạn
                if (MobileCombatSkillHUD.HudActive || IsAnyPanelOpen)
                {
                    TogglePauseMenu();
                }
            }
        }

        private void EnsureAssets()
        {
            if (dimBgTex != null) return;
            vnFont = RETURN72.UI.Return72Fonts.Vietnamese(20);
            dimBgTex = MakeTex(new Color(0.02f, 0.03f, 0.04f, 0.72f));
            cardBgTex = MakeTex(new Color(0.08f, 0.09f, 0.10f, 0.96f));
            btnGoldTex = MakeTex(new Color(0.76f, 0.62f, 0.34f, 0.96f));
            btnSubtleTex = MakeTex(new Color(0.18f, 0.20f, 0.20f, 0.95f));
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            if (currentPanel == PanelMode.Hidden) return;
            EnsureAssets();

            int prevDepth = GUI.depth;
            GUI.depth = -500;

            float s = Mathf.Max(0.45f, Screen.height / 720f);
            Matrix4x4 prevMat = GUI.matrix;
            Color prevCol = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float sw = Screen.width / s;
            float sh = 720f;

            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), dimBgTex);

            float cardW = currentPanel == PanelMode.RelicsJournal ? 820f : 640f;
            float cardH = currentPanel == PanelMode.PauseMain ? 536f : 480f;
            float cx = (sw - cardW) * 0.5f;
            float cy = (sh - cardH) * 0.5f;

            string headerTitle = currentPanel == PanelMode.PauseMain
                ? "TẠM DỪNG — RETURN 72"
                : (currentPanel == PanelMode.Settings ? "CÀI ĐẶT HỆ THỐNG" : "BẢNG KỶ VẬT LỊCH SỬ THÀNH CỔ QUẢNG TRỊ");

            Return72VintageFrame.DrawFrameWithHeader(
                new Rect(cx, cy, cardW, cardH),
                headerTitle,
                vnFont,
                CloseAllPanels,
                out GUIStyle goldBtn,
                out GUIStyle darkBtn,
                out GUIStyle footerBtn);

            var titleSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            titleSt.normal.textColor = new Color(0.96f, 0.86f, 0.58f, 1f);

            if (currentPanel == PanelMode.PauseMain)
            {
                DrawPauseMainContent(cx, cy, cardW, cardH, titleSt, goldBtn, darkBtn);
            }
            else if (currentPanel == PanelMode.Settings)
            {
                DrawSettingsContent(cx, cy, cardW, cardH, titleSt, goldBtn, darkBtn);
            }
            else if (currentPanel == PanelMode.RelicsJournal)
            {
                DrawRelicsJournalContent(cx, cy, cardW, cardH, titleSt, goldBtn, darkBtn, footerBtn);
            }

            GUI.color = prevCol;
            GUI.matrix = prevMat;
            GUI.depth = prevDepth;
        }

        private void DrawPauseMainContent(float cx, float cy, float w, float h, GUIStyle titleSt, GUIStyle goldBtn, GUIStyle darkBtn)
        {
            float bw = w - 160f, bx = cx + 80f;
            int skillPts = SaveService.Instance?.Data != null ? SaveService.Instance.Data.skillPoints : 0;
            string skillMenuLabel = skillPts > 0
                ? $"BẢNG KỸ NĂNG & MẢNH KÝ ỨC (+{skillPts} ĐIỂM)"
                : "BẢNG KỸ NĂNG & MẢNH KÝ ỨC [K]";

            if (GUI.Button(new Rect(bx, cy + 70f, bw, 44f), "TIẾP TỤC HÀNH TRÌNH", goldBtn))
            {
                CloseAllPanels();
            }
            if (GUI.Button(new Rect(bx, cy + 124f, bw, 44f), skillMenuLabel, skillPts > 0 ? goldBtn : darkBtn))
            {
                PlayerSkillAndMemoryUI.OpenSkillBoard();
            }
            if (GUI.Button(new Rect(bx, cy + 178f, bw, 44f), "BẢNG KỶ VẬT LỊCH SỬ", darkBtn))
            {
                currentPanel = PanelMode.RelicsJournal;
            }
            if (GUI.Button(new Rect(bx, cy + 232f, bw, 44f), "CÀI ĐẶT (ĐỒ HỌA • ÂM THANH • PHỤ ĐỀ)", darkBtn))
            {
                currentPanel = PanelMode.Settings;
            }
            if (GUI.Button(new Rect(bx, cy + 286f, bw, 44f), "LƯU TIẾN ĐỘ", darkBtn))
            {
                var pc = FindAnyObjectByType<PlayerController>();
                SaveService.Instance.SaveToDisk(pc != null ? pc.transform : null, SceneManager.GetActiveScene().name);
                CloseAllPanels();
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Đã lưu vị trí, kỹ năng, mảnh ký ức và kỷ vật.");
            }
            if (GUI.Button(new Rect(bx, cy + 340f, bw, 44f), "VỀ TRANG CHỦ (1972)", darkBtn))
            {
                var pc = FindAnyObjectByType<PlayerController>();
                SaveService.Instance.SaveToDisk(pc != null ? pc.transform : null, SceneManager.GetActiveScene().name);
                CloseAllPanels();
                MobileCombatSkillHUD.Instance?.SetHudEnabled(false);
                RETURN72.World.MemorialChamberSequence.ReturnTo1972HomeLobby();
            }
            if (GUI.Button(new Rect(bx, cy + 394f, bw, 44f), "THOÁT VỀ MÀN HÌNH ĐẦU", darkBtn))
            {
                var pc = FindAnyObjectByType<PlayerController>();
                SaveService.Instance.SaveToDisk(pc != null ? pc.transform : null, SceneManager.GetActiveScene().name);
                CloseAllPanels();
                MobileCombatSkillHUD.Instance?.SetHudEnabled(false);
                Return72AuthStore.Instance.Logout();
                SceneLoader.Instance?.LoadSceneWithScreen(SceneManager.GetActiveScene().name, "ĐANG QUAY VỀ CỔNG TIỀN THÀNH CỔ", "Đã lưu tiến độ an toàn.");
            }
        }

        private void DrawSettingsContent(float cx, float cy, float w, float h, GUIStyle titleSt, GUIStyle goldBtn, GUIStyle darkBtn)
        {
            var lbl = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            lbl.normal.textColor = new Color(0.92f, 0.90f, 0.84f, 1f);

            float lx = cx + 42f, rx = cx + 275f, rw = w - 320f;

            // 1. Chất lượng đồ họa
            GUI.Label(new Rect(lx, cy + 74f, 220f, 34f), "Chất lượng đồ họa:", lbl);
            string[] qNames = { "Thấp", "Trung bình", "Cao (60 FPS)" };
            var qBtnStyle = new GUIStyle(goldBtn) { fontSize = 14 };
            var qDarkStyle = new GUIStyle(darkBtn) { fontSize = 14 };
            for (int i = 0; i < 3; i++)
            {
                float qw = (rw - 16f) / 3f;
                if (GUI.Button(new Rect(rx + i * (qw + 8f), cy + 74f, qw, 34f), qNames[i], editQuality == i ? qBtnStyle : qDarkStyle))
                {
                    editQuality = i;
                }
            }

            // 2. Độ nhạy camera
            GUI.Label(new Rect(lx, cy + 128f, 230f, 30f), $"Độ nhạy Camera ({editCamSens:0.0}x):", lbl);
            editCamSens = GUI.HorizontalSlider(new Rect(rx, cy + 138f, rw, 20f), editCamSens, 0.3f, 2.2f);

            // 3. Âm lượng Nhạc nền
            GUI.Label(new Rect(lx, cy + 178f, 230f, 30f), $"Âm lượng Nhạc nền ({Mathf.RoundToInt(editMusicVol * 100)}%):", lbl);
            editMusicVol = GUI.HorizontalSlider(new Rect(rx, cy + 188f, rw, 20f), editMusicVol, 0f, 1f);

            // 4. Âm lượng Hiệu ứng
            GUI.Label(new Rect(lx, cy + 228f, 230f, 30f), $"Âm lượng Hiệu ứng ({Mathf.RoundToInt(editSfxVol * 100)}%):", lbl);
            editSfxVol = GUI.HorizontalSlider(new Rect(rx, cy + 238f, rw, 20f), editSfxVol, 0f, 1f);

            // 5. Âm lượng Lời thoại
            GUI.Label(new Rect(lx, cy + 278f, 230f, 30f), $"Âm lượng Lời thoại ({Mathf.RoundToInt(editVoiceVol * 100)}%):", lbl);
            editVoiceVol = GUI.HorizontalSlider(new Rect(rx, cy + 288f, rw, 20f), editVoiceVol, 0f, 1f);

            // 6. Phụ đề tiếng Việt
            GUI.Label(new Rect(lx, cy + 328f, 220f, 34f), "Hiển thị Phụ đề:", lbl);
            if (GUI.Button(new Rect(rx, cy + 328f, 160f, 34f), editSubtitles ? "ĐANG BẬT" : "ĐANG TẮT", editSubtitles ? goldBtn : darkBtn))
            {
                editSubtitles = !editSubtitles;
            }

            // 7. H4-07 (đã chốt: người chơi tự ẩn) — Hồi 04 chỉ có HUD tối giản; cho phép ẩn nốt.
            GUI.Label(new Rect(lx, cy + 370f, 220f, 34f), "HUD ở Hồi 4:", lbl);
            if (GUI.Button(new Rect(rx, cy + 370f, 160f, 34f), editAct4HudHidden ? "ẨN HẾT" : "TỐI GIẢN", editAct4HudHidden ? darkBtn : goldBtn))
            {
                editAct4HudHidden = !editAct4HudHidden;
            }

            // 8. Nút cảm ứng (bản máy tính mặc định ẩn, dùng bàn phím)
            GUI.Label(new Rect(lx, cy + 412f, 220f, 34f), "Nút cảm ứng:", lbl);
            string[] tNames = { "TỰ ĐỘNG", "LUÔN HIỆN", "ẨN" };
            for (int i = 0; i < 3; i++)
            {
                float tw = (rw - 16f) / 3f;
                if (GUI.Button(new Rect(rx + i * (tw + 8f), cy + 412f, tw, 34f), tNames[i], editTouchUi == i ? qBtnStyle : qDarkStyle))
                    editTouchUi = i;
            }

            if (GUI.Button(new Rect(cx + 100f, cy + h - 68f, 200f, 44f), "<< QUAY LẠI", darkBtn))
            {
                currentPanel = PanelMode.PauseMain;
            }
            if (GUI.Button(new Rect(cx + w - 300f, cy + h - 68f, 200f, 44f), "LƯU CÀI ĐẶT", goldBtn))
            {
                GameManager.Instance?.UpdateSettings(editQuality, editCamSens, editMusicVol, editSfxVol, editVoiceVol, editSubtitles);
                RETURN72.Player.MobileCombatSkillHUD.Act4HudHidden = editAct4HudHidden;
                RETURN72.Player.MobileCombatSkillHUD.TouchUiMode = editTouchUi;
                currentPanel = PanelMode.PauseMain;
            }
        }

        private void DrawRelicsJournalContent(float cx, float cy, float w, float h, GUIStyle titleSt, GUIStyle goldBtn, GUIStyle darkBtn, GUIStyle footerBtn)
        {
            var relics = HistoricalItemCatalog.AllRelics;
            float leftW = 280f;
            float lx = cx + 28f, topY = cy + 68f;

            for (int i = 0; i < relics.Length; i++)
            {
                bool collected = SaveService.Instance.HasItem(relics[i].ItemId);
                string btnLabel = collected ? relics[i].DisplayName : $"[Chưa tìm thấy] Kỷ vật #{i + 1}";
                GUIStyle st = (selectedRelicIndex == i) ? goldBtn : darkBtn;
                if (GUI.Button(new Rect(lx, topY + i * 56f, leftW, 48f), btnLabel, st))
                {
                    selectedRelicIndex = i;
                }
            }

            // Khung chi tiết kỷ vật bên phải
            float dx = lx + leftW + 24f;
            float dw = w - leftW - 80f;
            var sel = relics[Mathf.Clamp(selectedRelicIndex, 0, relics.Length - 1)];
            bool isOwned = SaveService.Instance.HasItem(sel.ItemId);

            var hSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 20, fontStyle = FontStyle.Bold, wordWrap = true };
            hSt.normal.textColor = new Color(0.96f, 0.86f, 0.56f, 1f);

            var bodySt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 16, wordWrap = true };
            bodySt.normal.textColor = new Color(0.92f, 0.92f, 0.90f, 1f);

            var srcSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 14, fontStyle = FontStyle.Italic, wordWrap = true };
            srcSt.normal.textColor = new Color(0.74f, 0.78f, 0.72f, 1f);

            if (isOwned)
            {
                GUI.Label(new Rect(dx, topY, dw, 52f), $"{sel.DisplayName}\n({sel.EraLabel})", hSt);
                GUI.Label(new Rect(dx, topY + 64f, dw, 165f), sel.Description, bodySt);
                GUI.Label(new Rect(dx, topY + 236f, dw, 56f), $"Nguồn tư liệu: {sel.SourceCitation}", srcSt);
            }
            else
            {
                GUI.Label(new Rect(dx, topY + 40f, dw, 80f), "Kỷ vật này chưa được Hải tìm thấy trong hành trình hồi ức 81 ngày đêm.", bodySt);
            }

            if (GUI.Button(new Rect(cx + (w - 220f) * 0.5f, cy + h - 64f, 220f, 44f), "ĐÓNG BẢNG KỶ VẬT", footerBtn))
            {
                CloseAllPanels();
            }
        }
    }
}
