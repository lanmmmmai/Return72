using System;
using RETURN72.Auth;
using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Player;
using RETURN72.World;
using UnityEngine;

namespace RETURN72.UI
{
    /// <summary>
    /// Trang chủ 1972 (Lobby trước khi vào trận) dựng trên nền 3D trực tiếp của Hải (hai_1972.glb)
    /// giữa chiến trường Thành cổ Quảng Trị năm 1972:
    /// - Góc trên trái: Hồ sơ chiến sĩ Hải & tiến độ Hồi 1–4.
    /// - Góc trên phải: 4 nút biểu tượng Cài đặt, Thư Thành cổ, Kỷ vật, Thông báo.
    /// - Góc dưới trái: 4 nút chức năng (Thư Thành cổ, Hành trang, Đồng đội, Nhật ký 81 ngày đêm).
    /// - Góc dưới phải: Chế độ (Trinh sát / Đồng đội / Chiến dịch) + nút CHƠI & VÀO TRẬN.
    /// </summary>
    [DisallowMultipleComponent]
    public class Return72HomeLobbyUI : MonoBehaviour
    {
        public static Return72HomeLobbyUI Instance { get; private set; }
        public static bool IsLobbyOpen => Instance != null && Instance.isVisible;

        public enum LobbyPlayMode
        {
            Recon = 0,
            Comrade = 1,
            Campaign = 2
        }

        public static LobbyPlayMode SelectedPlayMode { get; private set; } = LobbyPlayMode.Campaign;

        private enum LobbySubModal
        {
            None = 0,
            Letters = 1,
            Comrades = 2,
            CampaignNotes = 3,
            Guide = 4,
            BattleSelect = 5
        }

        public static int SelectedCampaignActOverride { get; private set; } = 0; // 0 = dùng tiến độ hiện tại

        private bool isVisible;
        private int selectedModeTab = 2; // 0: Trinh sát, 1: Đồng đội, 2: Chiến dịch
        private LobbySubModal activeModal = LobbySubModal.None;
        private Action onEnterBattleCallback;

        private Transform playerTransform;
        private Camera lobbyCam;

        private Texture2D darkPanelTex;
        private Texture2D darkPillTex;
        private Texture2D goldBorderTex;
        private Texture2D crimsonBtnTex;
        private Texture2D crimsonBrightTex;
        private Texture2D goldTabTex;
        private Texture2D staminaBarTex;
        private Font vnFont;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_HomeLobbyUI");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<Return72HomeLobbyUI>();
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

        public static void ShowLobby(Transform haiTransform, Camera cam, Action onEnterBattle)
        {
            if (Instance == null) EnsureInstance();
            Instance.playerTransform = haiTransform;
            Instance.lobbyCam = cam != null ? cam : Camera.main;
            Instance.onEnterBattleCallback = onEnterBattle;
            Instance.activeModal = LobbySubModal.None;
            Instance.isVisible = true;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetState(GameState.Menu);
            }
            MobileCombatSkillHUD.Instance?.SetHudEnabled(false);
            Instance.PositionLobbyHeroCamera();
        }

        public static void HideLobby()
        {
            if (Instance != null)
            {
                Instance.isVisible = false;
                Instance.activeModal = LobbySubModal.None;
            }
        }

        private void PositionLobbyHeroCamera()
        {
            if (lobbyCam == null) lobbyCam = Camera.main;
            if (lobbyCam == null || playerTransform == null) return;

            // Đặt camera nhìn chính diện hơi chéo tôn lên Hải (hai_1972.glb) cùng chiến hào, đèn dầu và Tòa Dinh đổ nát phía sau
            Vector3 heroPos = playerTransform.position;
            playerTransform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Vector3 camPos = heroPos + new Vector3(0.18f, 1.38f, -3.15f);
            Vector3 lookAt = heroPos + new Vector3(0f, 1.15f, 0.4f);
            lobbyCam.transform.position = camPos;
            lobbyCam.transform.rotation = Quaternion.LookRotation(lookAt - camPos, Vector3.up);
            lobbyCam.fieldOfView = 48f;
        }

        private void Update()
        {
            if (!isVisible) return;
            if (lobbyCam != null && playerTransform != null && (PauseAndSettingsUI.Instance == null || !PauseAndSettingsUI.Instance.IsAnyPanelOpen))
            {
                float sway = Mathf.Sin(Time.unscaledTime * 0.4f) * 0.08f;
                Vector3 heroPos = playerTransform.position;
                Vector3 camPos = heroPos + new Vector3(0.18f + sway, 1.38f, -3.15f);
                Vector3 lookAt = heroPos + new Vector3(0f, 1.15f, 0.4f);
                lobbyCam.transform.position = camPos;
                lobbyCam.transform.rotation = Quaternion.LookRotation(lookAt - camPos, Vector3.up);
            }
        }

        private void EnsureAssets()
        {
            if (darkPanelTex != null) return;
            vnFont = RETURN72.UI.Return72Fonts.Vietnamese(20);
            darkPanelTex = MakeTex(new Color(0.06f, 0.06f, 0.07f, 0.84f));
            darkPillTex = MakeTex(new Color(0.09f, 0.10f, 0.10f, 0.78f));
            goldBorderTex = MakeTex(new Color(0.84f, 0.68f, 0.34f, 0.92f));
            crimsonBtnTex = MakeTex(new Color(0.36f, 0.10f, 0.09f, 0.94f));
            crimsonBrightTex = MakeTex(new Color(0.52f, 0.14f, 0.11f, 0.98f));
            goldTabTex = MakeTex(new Color(0.76f, 0.60f, 0.28f, 0.96f));
            staminaBarTex = MakeTex(new Color(0.82f, 0.70f, 0.38f, 1f));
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
            if (!isVisible) return;
            if (PauseAndSettingsUI.Instance != null && PauseAndSettingsUI.Instance.IsAnyPanelOpen) return;

            EnsureAssets();

            float s = Mathf.Max(0.45f, Screen.height / 720f);
            Matrix4x4 prevM = GUI.matrix;
            Color prevC = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float sw = Screen.width / s;
            float sh = 720f;

            float padL = Mathf.Max(22f, Screen.safeArea.xMin / s + 12f);
            float padR = Mathf.Max(22f, (Screen.width - Screen.safeArea.xMax) / s + 12f);
            float padT = Mathf.Max(14f, (Screen.height - Screen.safeArea.yMax) / s + 8f);
            float padB = Mathf.Max(18f, Screen.safeArea.yMin / s + 10f);

            var data = SaveService.Instance.Data;

            // 1. Góc trên trái: Hồ sơ chiến sĩ Hải (BỘ ĐỘI_1972)
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(padL - 1f, padT - 1f, 292f, 70f), goldBorderTex);
            GUI.DrawTexture(new Rect(padL, padT, 290f, 68f), darkPanelTex);

            var titleLbl = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            titleLbl.normal.textColor = new Color(0.96f, 0.88f, 0.66f, 1f);
            var activeAcc = Return72AuthStore.Instance.GetActiveAccount();
            string rawName = (activeAcc != null && !string.IsNullOrEmpty(activeAcc.email))
                ? activeAcc.email.Split('@')[0].ToUpperInvariant()
                : "BỘ ĐỘI_1972";
            string displayName = rawName.Length > 12 ? rawName.Substring(0, 12) + "…" : rawName;
            GUI.Label(new Rect(padL + 14f, padT + 6f, 264f, 22f), $"{displayName} • TRINH SÁT", titleLbl);

            var subLbl = new GUIStyle(titleLbl) { fontSize = 12, fontStyle = FontStyle.Normal };
            subLbl.normal.textColor = new Color(0.84f, 0.84f, 0.80f, 0.92f);
            GUI.Label(new Rect(padL + 14f, padT + 27f, 260f, 18f), $"Hồi {data.currentAct}/4  |  Kỷ vật: {data.collectedItemIds.Count}/4", subLbl);

            GUI.color = new Color(0.22f, 0.22f, 0.24f, 0.9f);
            GUI.DrawTexture(new Rect(padL + 14f, padT + 49f, 260f, 7f), staminaBarTex);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(padL + 14f, padT + 49f, 260f * Mathf.Clamp01(data.currentAct / 4f), 7f), staminaBarTex);

            // 2. Giữa trên: Tiêu đề game "RETURN 72"
            var bannerSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 36, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bannerSt.normal.textColor = new Color(0.94f, 0.82f, 0.54f, 1f);
            GUI.Label(new Rect(0f, padT + 12f, sw, 44f), "RETURN 72", bannerSt);

            var subBannerSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 13, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter };
            subBannerSt.normal.textColor = new Color(0.88f, 0.86f, 0.78f, 0.92f);
            GUI.Label(new Rect(0f, padT + 56f, sw, 20f), "81 ngày đêm Thành cổ Quảng Trị (28/6 – 16/9/1972)", subBannerSt);

            // 3. Góc trên phải: 4 nút tiện ích (Cài đặt, Thư, Kỷ vật, Thông báo)
            DrawTopRightLobbyIcons(sw - padR, padT);

            // 4 & 5. Chỉ vẽ cụm nút dưới trái & dưới phải khi Saly KHÔNG đang nói chuyện (tránh đè lên Saly & nút TIẾP TỤC)
            if (!SalyGuideUI.IsOpen)
            {
                DrawBottomLeftLobbyMenu(padL, sh - padB);
                DrawBottomRightActionCluster(sw - padR, sh - padB, data.currentAct);
            }

            // 6. Cửa sổ phụ nếu người chơi mở Thư / Đồng đội / Nhật ký
            if (activeModal != LobbySubModal.None)
            {
                DrawSubModal(sw, sh);
            }

            GUI.color = prevC;
            GUI.matrix = prevM;
        }

        private void DrawTopRightLobbyIcons(float rightX, float topY)
        {
            var iconBtnSt = new GUIStyle(GUI.skin.button)
            {
                font = vnFont,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(2, 2, 4, 4),
                clipping = TextClipping.Overflow
            };
            iconBtnSt.normal.background = darkPillTex;
            iconBtnSt.normal.textColor = new Color(0.94f, 0.88f, 0.72f, 1f);

            string[] labels = { "?\nHướng dẫn", "⚙\nCài đặt", "✉\nThư", "★\nKỷ vật", "◉\nChiến dịch" };
            float bw = 84f, gap = 7f;
            float startX = rightX - (bw * 5f + gap * 4f);
            for (int i = 0; i < 5; i++)
            {
                Rect r = new Rect(startX + i * (bw + gap), topY, bw, 52f);
                GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), goldBorderTex);
                if (GUI.Button(r, labels[i], iconBtnSt))
                {
                    if (i == 0) activeModal = LobbySubModal.Guide;
                    else if (i == 1) PauseAndSettingsUI.OpenSettingsPanel();
                    else if (i == 2) activeModal = LobbySubModal.Letters;
                    else if (i == 3) PauseAndSettingsUI.OpenRelicsPanel();
                    else if (i == 4) activeModal = LobbySubModal.CampaignNotes;
                }
            }

            // Thẻ gợi ý nhanh ngay dưới cụm icon để người chơi mới biết phải bấm gì sau khi đăng nhập
            float tipW = 360f;
            float tipX = rightX - tipW;
            float tipY = topY + 60f;
            GUI.DrawTexture(new Rect(tipX, tipY, tipW, 46f), darkPillTex);
            var tipSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 12, alignment = TextAnchor.MiddleRight, wordWrap = true };
            tipSt.normal.textColor = new Color(0.95f, 0.88f, 0.66f, 0.96f);
            GUI.Label(new Rect(tipX + 10f, tipY + 4f, tipW - 20f, 38f),
                "Hướng dẫn: Chọn chế độ ở góc dưới phải (Chiến dịch / Trinh sát / Đồng đội) rồi bấm VÀO TRẬN.", tipSt);
        }

        private void DrawBottomLeftLobbyMenu(float leftX, float bottomY)
        {
            var menuSt = new GUIStyle(GUI.skin.button) { font = vnFont, fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            menuSt.normal.background = darkPillTex;
            menuSt.normal.textColor = new Color(0.94f, 0.90f, 0.78f, 1f);
            menuSt.padding = new RectOffset(18, 12, 0, 0);

            string[] items =
            {
                "✉   THƯ THÀNH CỔ",
                "★   KỶ VẬT & HÀNH TRANG",
                "◆   ĐỒNG ĐỘI TIỂU ĐỘI",
                "◉   NHẬT KÝ 81 NGÀY ĐÊM"
            };
            float bw = 248f, bh = 44f, gap = 8f;
            float topStart = bottomY - (bh * 4f + gap * 3f);

            for (int i = 0; i < items.Length; i++)
            {
                Rect r = new Rect(leftX, topStart + i * (bh + gap), bw, bh);
                GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), goldBorderTex);
                if (GUI.Button(r, items[i], menuSt))
                {
                    if (i == 0) activeModal = LobbySubModal.Letters;
                    else if (i == 1) PauseAndSettingsUI.OpenRelicsPanel();
                    else if (i == 2) activeModal = LobbySubModal.Comrades;
                    else if (i == 3) activeModal = LobbySubModal.CampaignNotes;
                }
            }
        }

        private void DrawBottomRightActionCluster(float rightX, float bottomY, int currentAct)
        {
            float totalW = 356f;
            float sx = rightX - totalW;

            // 3 tab chế độ
            var tabSt = new GUIStyle(GUI.skin.button) { font = vnFont, fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            string[] tabs = { "TRINH SÁT", "ĐỒNG ĐỘI", "CHIẾN DỊCH" };
            float tw = (totalW - 12f) / 3f;
            float tabY = bottomY - 124f;
            for (int i = 0; i < 3; i++)
            {
                bool active = (selectedModeTab == i);
                tabSt.normal.background = active ? goldTabTex : darkPillTex;
                tabSt.normal.textColor = active ? new Color(0.08f, 0.06f, 0.02f, 1f) : new Color(0.88f, 0.86f, 0.78f, 1f);
                if (GUI.Button(new Rect(sx + i * (tw + 6f), tabY, tw, 30f), tabs[i], tabSt))
                {
                    selectedModeTab = i;
                }
            }

            var modeSub = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            modeSub.normal.textColor = new Color(0.94f, 0.86f, 0.62f, 1f);
            string modeDesc = selectedModeTab == 0
                ? "TRINH SÁT: Báo tọa độ 3 điểm 1972"
                : (selectedModeTab == 1 ? "ĐỒNG ĐỘI: Cõng thương binh & Tiếp tế" : $"CHIẾN DỊCH: Hồi {currentAct} — Thành cổ 1972");
            GUI.Label(new Rect(sx, tabY + 32f, totalW, 22f), modeDesc, modeSub);

            // 2 nút chính: CHƠI & VÀO TRẬN
            float btnY = bottomY - 64f;
            var playSt = new GUIStyle(GUI.skin.button) { font = vnFont, fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            playSt.normal.background = crimsonBtnTex;
            playSt.normal.textColor = new Color(0.96f, 0.90f, 0.78f, 1f);

            Rect rPlay = new Rect(sx, btnY, 134f, 62f);
            GUI.DrawTexture(new Rect(rPlay.x - 1.5f, rPlay.y - 1.5f, rPlay.width + 3f, rPlay.height + 3f), goldBorderTex);
            if (GUI.Button(rPlay, "CHƠI", playSt))
            {
                SelectedCampaignActOverride = 0;
                EnterBattleFromLobby();
            }

            var battleSt = new GUIStyle(playSt) { fontSize = 24 };
            battleSt.normal.background = crimsonBrightTex;
            battleSt.normal.textColor = Color.white;
            Rect rBattle = new Rect(sx + 144f, btnY, 212f, 62f);
            GUI.DrawTexture(new Rect(rBattle.x - 2f, rBattle.y - 2f, rBattle.width + 4f, rBattle.height + 4f), goldBorderTex);
            if (GUI.Button(rBattle, "VÀO TRẬN", battleSt))
            {
                activeModal = LobbySubModal.BattleSelect;
            }
        }

        private void EnterBattleFromLobby()
        {
            SelectedPlayMode = (LobbyPlayMode)selectedModeTab;
            isVisible = false;
            activeModal = LobbySubModal.None;
            onEnterBattleCallback?.Invoke();
        }

        private void EnterBattleAtAct(int actNumber, bool resetNewGame)
        {
            var data = SaveService.Instance.Data;
            if (resetNewGame)
            {
                data.currentAct = 1;
                data.activeMissionId = "Mission_A1_KyUcBiDong";
                data.activeObjectiveIndex = 0;
                data.completedMissionIds.Clear();
                SaveService.Instance.SaveToDisk();
            }
            selectedModeTab = (int)LobbyPlayMode.Campaign;
            SelectedCampaignActOverride = Mathf.Clamp(actNumber, 1, 4);
            EnterBattleFromLobby();
        }

        private void DrawSubModal(float sw, float sh)
        {
            if (activeModal == LobbySubModal.BattleSelect)
            {
                DrawBattleSelectModal(sw, sh);
                return;
            }

            GUI.color = new Color(0.02f, 0.02f, 0.03f, 0.72f);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            float w = 700f, h = 430f;
            float x = (sw - w) * 0.5f, y = (sh - h) * 0.5f;

            var bSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 15, alignment = TextAnchor.UpperLeft, wordWrap = true };
            bSt.normal.textColor = new Color(0.90f, 0.90f, 0.86f, 0.96f);

            string heading = "";
            string content = "";
            if (activeModal == LobbySubModal.Guide)
            {
                heading = "HƯỚNG DẪN CHƠI — RETURN 72";
                content =
                    "1. CHỌN CHẾ ĐỘ & VÀO TRẬN:\n" +
                    "   • CHIẾN DỊCH: Đi theo cốt truyện 81 ngày đêm (Hồi 1 → Hồi 4).\n" +
                    "   • TRINH SÁT: Ra tuyến Cửa Đông báo tọa độ 3 điểm chiến trường.\n" +
                    "   • ĐỒNG ĐỘI: Cõng thương binh về Hầm phẫu thuật MP-02.\n\n" +
                    "2. CÁCH CHƠI TRONG TRẬN:\n" +
                    "   • Đi theo chỉ dẫn màu vàng (★ MỤC TIÊU) & chấm vàng trên bản đồ nhỏ.\n" +
                    "   • Máy tính: WASD di chuyển | E tương tác | F/J bắn AK | G ném lựu đạn | C cúi nấp pháo.\n" +
                    "   • Điện thoại: Joystick trái để đi, chạm nút Tương tác / Bắn AK / Lựu / Cúi ở góc phải.";
            }
            else if (activeModal == LobbySubModal.Letters)
            {
                heading = "THƯ THÀNH CỔ QUẢNG TRỊ — 1972";
                content =
                    "• \"Mẹ kính yêu, hôm nay con vượt sông Thạch Hãn vào giữ Thành cổ. Nước sông chảy xiết nhưng anh em K3 Tam Đảo ai cũng vững tâm...\"\n\n" +
                    "• \"Chiếc bi đông nhôm dù móp vì mảnh pháo vẫn giữ trọn ngụm nước ngọt cho thương binh dưới hầm Dinh Tỉnh Trưởng.\"\n\n" +
                    "• Ký ức không phải để lãng quên — hãy vào trận và tìm đủ 4 kỷ vật lịch sử.";
            }
            else if (activeModal == LobbySubModal.Comrades)
            {
                heading = "ĐỒNG ĐỘI TIỂU ĐỘI TRINH SÁT";
                content =
                    "• Tín: Giao lệnh giữ tuyến gạch đổ trong hầm Cửa Đông (Hồi 1).\n\n" +
                    "• Bộ đội 1 và Bộ đội 2: Tổ ba giữ tuyến gạch đổ mặt Đông.\n\n" +
                    "• Bộ đội 3, Bộ đội nữ 1, Người chỉ huy: Bến đò Thạch Hãn và hầm ba gian Dinh Tỉnh Trưởng (Hồi 2).\n\n" +
                    "• Toàn, Nghiêm, Duyên: Tổ liên lạc và những người ở lại Góc Đông Bắc, Cửa Tây (Hồi 3).";
            }
            else
            {
                heading = "NHẬT KÝ 81 NGÀY ĐÊM & 5 ĐIỂM KÝ ỨC";
                content =
                    "• MP-01 Cửa Đông (Mở Hồi 1) — Bám trụ cửa mở, trinh sát M48/M113 địch.\n" +
                    "• MP-02 Hầm Dinh Tỉnh Trưởng (TÁI DỰNG — Mở Hồi 2) — Cõng thương binh về hầm.\n" +
                    "• MP-03 Bến Vượt Sông Thạch Hãn (Điểm Vọng) — Đếm ngược 65s trở về Hiện tại.\n" +
                    "• MP-04 Góc Đông Bắc (Mở Hồi 3) — Dấu tích tường gạch vồ chi chít vết đạn.\n" +
                    "• MP-05 Cửa Tây (Khép lại Hồi 4 — 16/9/1972).";
            }

            Return72VintageFrame.DrawFrameWithHeader(
                new Rect(x, y, w, h),
                heading,
                vnFont,
                () => activeModal = LobbySubModal.None,
                out _,
                out _,
                out GUIStyle footerBtn);

            GUI.DrawTexture(new Rect(x + 28f, y + 66f, w - 56f, h - 140f), Return72VintageFrame.InnerFrameTex);
            GUI.Label(new Rect(x + 44f, y + 80f, w - 88f, h - 166f), content, bSt);

            if (GUI.Button(new Rect(x + (w - 200f) * 0.5f, y + h - 60f, 200f, 42f), "ĐÓNG", footerBtn))
            {
                activeModal = LobbySubModal.None;
            }
        }

        private void DrawBattleSelectModal(float sw, float sh)
        {
            GUI.color = new Color(0.02f, 0.02f, 0.03f, 0.78f);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            float w = 760f, h = 500f;
            float x = (sw - w) * 0.5f, y = (sh - h) * 0.5f;

            var data = SaveService.Instance.Data;
            int unlockedAct = Mathf.Clamp(data.currentAct, 1, 4);
            bool isNewPlayer = (unlockedAct <= 1 && data.completedMissionIds.Count == 0 && data.collectedItemIds.Count == 0);

            Return72VintageFrame.DrawFrameWithHeader(
                new Rect(x, y, w, h),
                "CHỌN TRẬN CHIẾN DỊCH — RETURN 72",
                vnFont,
                () => activeModal = LobbySubModal.None,
                out GUIStyle secondaryBtn,
                out GUIStyle lockedBtn,
                out GUIStyle footerBtn);

            var subSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 13, alignment = TextAnchor.MiddleCenter };
            subSt.normal.textColor = new Color(0.86f, 0.86f, 0.80f, 0.94f);
            string statusLine = isNewPlayer
                ? "Người chơi mới: Bắt đầu từ Hồi 1 để mở khóa từng chặng ký ức."
                : $"Tiến độ hiện tại: Đang ở Hồi {unlockedAct}/4  |  Kỷ vật: {data.collectedItemIds.Count}/4  |  Nhiệm vụ xong: {data.completedMissionIds.Count}";
            GUI.Label(new Rect(x + 24f, y + 58f, w - 48f, 22f), statusLine, subSt);

            var primaryBtn = new GUIStyle(secondaryBtn) { fontSize = 15 };
            primaryBtn.normal.background = crimsonBrightTex;
            primaryBtn.normal.textColor = Color.white;

            // Nút nhanh trên cùng: Tiếp tục hoặc Chơi từ đầu
            if (!isNewPlayer)
            {
                if (GUI.Button(new Rect(x + 36f, y + 84f, 324f, 44f), $"TIẾP TỤC TIẾN ĐỘ (HỒI {unlockedAct})", primaryBtn))
                {
                    EnterBattleAtAct(unlockedAct, resetNewGame: false);
                    return;
                }
                if (GUI.Button(new Rect(x + 380f, y + 84f, 324f, 44f), "CHƠI LẠI TỪ ĐẦU (HỒI 1)", secondaryBtn))
                {
                    EnterBattleAtAct(1, resetNewGame: true);
                    return;
                }
            }
            else
            {
                if (GUI.Button(new Rect(x + 160f, y + 84f, w - 320f, 44f), "BẮT ĐẦU TỪ ĐẦU — HỒI 1", primaryBtn))
                {
                    EnterBattleAtAct(1, resetNewGame: true);
                    return;
                }
            }

            // Danh sách 4 trận (Hồi 1 -> Hồi 4)
            string[] actTitles =
            {
                "HỒI 1 — CỬA ĐÔNG THÀNH CỔ (1972)",
                "HỒI 2 — HẦM DINH TỈNH TRƯỞNG & BẾN VƯỢT THẠCH HÃN",
                "HỒI 3 — DẤU TÍCH GÓC ĐÔNG BẮC",
                "HỒI 4 — CỬA TÂY (16/9/1972)"
            };
            string[] actDescs =
            {
                "Nhận lệnh của anh Tín, giữ tuyến gạch đổ, Lựa chọn 01: kéo người hay nối dây.",
                "Ba kiện hàng qua sông Thạch Hãn đêm, hầm ba gian, Lựa chọn 02: thuốc hay đạn.",
                "Mưa lũ ở Góc Đông Bắc, giữ hành lang, Lựa chọn 03: tổ liên lạc hay thương binh.",
                "Khép lại hành trình ký ức 81 ngày đêm trong tiếng chuông Thành cổ."
            };

            var rowTitleSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            rowTitleSt.normal.textColor = new Color(0.96f, 0.88f, 0.64f, 1f);
            var rowDescSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 12, alignment = TextAnchor.MiddleLeft };
            rowDescSt.normal.textColor = new Color(0.84f, 0.84f, 0.80f, 0.92f);

            float rowY = y + 144f;
            for (int i = 0; i < 4; i++)
            {
                int actNum = i + 1;
                bool isUnlocked = actNum <= unlockedAct;
                Rect rowR = new Rect(x + 36f, rowY + i * 68f, w - 72f, 58f);
                GUI.DrawTexture(rowR, Return72VintageFrame.InnerFrameTex);

                GUI.Label(new Rect(rowR.x + 14f, rowR.y + 6f, rowR.width - 170f, 22f), actTitles[i], rowTitleSt);
                GUI.Label(new Rect(rowR.x + 14f, rowR.y + 29f, rowR.width - 170f, 22f), actDescs[i], rowDescSt);

                Rect actBtnR = new Rect(rowR.x + rowR.width - 148f, rowR.y + 10f, 134f, 38f);
                if (isUnlocked)
                {
                    string btnTxt = (actNum == unlockedAct && !isNewPlayer) ? "TIẾP TỤC" : "VÀO TRẬN";
                    if (GUI.Button(actBtnR, btnTxt, actNum == unlockedAct ? primaryBtn : secondaryBtn))
                    {
                        EnterBattleAtAct(actNum, resetNewGame: false);
                        return;
                    }
                }
                else
                {
                    GUI.Button(actBtnR, "CHƯA MỞ", lockedBtn);
                }
            }

            if (GUI.Button(new Rect(x + (w - 200f) * 0.5f, y + h - 56f, 200f, 40f), "ĐÓNG", footerBtn))
            {
                activeModal = LobbySubModal.None;
            }
        }
    }
}
