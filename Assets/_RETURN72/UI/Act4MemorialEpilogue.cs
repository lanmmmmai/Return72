using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.UI
{
    /// <summary>
    /// Trang Kết Tưởng Niệm Hồi 4 (sau khi Hải chạm MP-05 Cửa Tây — 16/9/1972):
    /// - Hiển thị tôn nghiêm khúc tưởng niệm sông Thạch Hãn.
    /// - Tổng hợp 3 lựa chọn nhị phân (không chấm điểm đạo đức, không đổi kết cục lịch sử) và các Kỷ vật đã lưu giữ.
    /// - Cho phép tiếp tục tự do tham quan Thành cổ 2020s hoặc quay về màn hình chính.
    /// - Checklist H4-08/H4-10: trước bảng tổng kết là màn đen với dòng chữ "Hết"; nhạc lặng đi, chỉ còn chim và gió.
    /// </summary>
    [DisallowMultipleComponent]
    public class Act4MemorialEpilogue : MonoBehaviour
    {
        public static Act4MemorialEpilogue Instance { get; private set; }

        private bool isVisible;
        public bool IsVisible => isVisible;
        private Texture2D darkPanelTex;
        private Texture2D goldBtnTex;
        private Texture2D secondaryBtnTex;
        private Font vnFont;
        private float shownAt;
        private const float EndCardSeconds = 8.0f;   // dòng mốc (Cách 2) → "Hết" → bảng tổng kết hiện dần
        private const float ShotSeconds = 5.0f;     // khung hình người sinh viên trở lại (H4-03)
        private const string EndLine = "Thành cổ Quảng Trị · 28/6 – 16/9/1972";   // H4-08 Cách 2: một dòng, không lời đọc

        public static void ShowEpilogue()
        {
            if (Instance == null)
            {
                var go = new GameObject("RETURN72_Act4MemorialEpilogue");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<Act4MemorialEpilogue>();
            }
            if (!Instance.isVisible)
            {
                Instance.shownAt = Time.unscaledTime;
                Act4StudentReturnShot.Prepare();   // nạp trước đoàn sinh viên cho khung hình sau chữ "Hết"
            }
            Instance.isVisible = true;
            RETURN72.Audio.AudioManager.Instance?.EnterEndingSilence();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetState(GameState.Paused);
            }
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

        private void EnsureAssets()
        {
            if (darkPanelTex != null) return;
            darkPanelTex = MakeTex(new Color(0.05f, 0.05f, 0.06f, 0.94f));
            goldBtnTex = MakeTex(new Color(0.76f, 0.60f, 0.28f, 0.96f));
            secondaryBtnTex = MakeTex(new Color(0.20f, 0.22f, 0.24f, 0.96f));
            vnFont = RETURN72.UI.Return72Fonts.Vietnamese(20);
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        /// <summary>
        /// Ba dòng tổng kết lựa chọn trên trang kết, theo cờ binary_choice_{1..3}_done / _branchB.
        /// Tách riêng để kiểm thử đủ 8 tổ hợp (checklist H4-09, Editor: RETURN72 → Kiểm thử 8 tổ hợp ký ức).
        /// </summary>
        public static string[] BuildChoiceLines(System.Func<string, bool> getFlag)
        {
            string c1 = getFlag("binary_choice_1_done")
                ? (getFlag("binary_choice_1_branchB") ? "• Chặng 1 (Cửa Đông): Chạy đi nối dây điện thoại trước, để cả tuyến nghe được." : "• Chặng 1 (Cửa Đông): Dỡ gạch kéo đồng đội ra trước, dây nối muộn một nhịp.")
                : "• Chặng 1 (Cửa Đông): Chưa ghi nhận lựa chọn.";
            string c2 = getFlag("binary_choice_2_done")
                ? (getFlag("binary_choice_2_branchB") ? "• Chặng 2 (Hầm Dinh Tỉnh Trưởng): Mang thùng đạn ra chốt Cửa Tây; thuốc đến sau." : "• Chặng 2 (Hầm Dinh Tỉnh Trưởng): Mang hòm thuốc sang hầm Cửa Đông cho anh Tín.")
                : "• Chặng 2 (Hầm Dinh Tỉnh Trưởng): Chưa ghi nhận lựa chọn.";
            string c3 = getFlag("binary_choice_3_done")
                ? (getFlag("binary_choice_3_branchB") ? "• Chặng 3 (Góc Đông Bắc): Để thương binh qua sông trước; Toàn giữ sổ ở lại." : "• Chặng 3 (Góc Đông Bắc): Để tổ liên lạc qua sông trước, mang theo sổ ghi tên người.")
                : "• Chặng 3 (Góc Đông Bắc): Chưa ghi nhận lựa chọn.";

            return new[] { c1, c2, c3 };
        }

        private void OnGUI()
        {
            if (!isVisible) return;
            EnsureAssets();

            float s = Mathf.Max(0.45f, Screen.height / 720f);
            Matrix4x4 prevM = GUI.matrix;
            Color prevC = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float sw = Screen.width / s;
            float sh = 720f;

            float since = Time.unscaledTime - shownAt;
            if (since < EndCardSeconds)
            {
                // Màn đen "Hết": không nhạc, không giải thích thêm.
                float black = Mathf.Clamp01(since / 1.2f);
                GUI.color = new Color(0f, 0f, 0f, black);
                GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
                // Dòng mốc hiện trước (0,8–3,6s), tắt hẳn rồi mới tới chữ "Hết" (4,0s → hết thẻ).
                float lineA = Mathf.Clamp01((since - 0.8f) / 1.0f) * (1f - Mathf.Clamp01((since - 3.0f) / 0.6f));
                var lineSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 22, alignment = TextAnchor.MiddleCenter };
                lineSt.normal.textColor = new Color(0.86f, 0.84f, 0.78f, lineA);
                GUI.color = Color.white;
                GUI.Label(new Rect(0f, sh * 0.5f - 20f, sw, 40f), EndLine, lineSt);

                float textA = Mathf.Clamp01((since - 4.0f) / 1.5f) * (1f - Mathf.Clamp01((since - EndCardSeconds + 0.6f) / 0.9f));
                var endSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 46, alignment = TextAnchor.MiddleCenter };
                endSt.normal.textColor = new Color(0.93f, 0.90f, 0.82f, textA);
                GUI.Label(new Rect(0f, sh * 0.5f - 40f, sw, 80f), "Hết", endSt);
                GUI.color = prevC;
                GUI.matrix = prevM;
                return;
            }

            // H4-03 (đã chốt: thân thể quay lại): khung hình tĩnh người sinh viên giữa đoàn ở Cửa Tây, không thoại.
            if (since < EndCardSeconds + ShotSeconds)
            {
                Act4StudentReturnShot.Show();
                float t = since - EndCardSeconds;
                float black = 1f - Mathf.Clamp01(t / 1.0f) + Mathf.Clamp01((t - (ShotSeconds - 1.0f)) / 1.0f);
                GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(black));
                GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
                GUI.color = prevC;
                GUI.matrix = prevM;
                return;
            }
            Act4StudentReturnShot.Hide();
            float panelA = Mathf.Clamp01((since - EndCardSeconds - ShotSeconds) / 1.2f);

            GUI.color = new Color(0.03f, 0.03f, 0.04f, 0.86f);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
            bool prevEnabled = GUI.enabled;
            GUI.enabled = panelA > 0.7f;   // chưa hiện rõ thì chưa bấm được nút

            float w = 820f, h = 540f;
            float x = (sw - w) * 0.5f, y = (sh - h) * 0.5f;
            GUI.color = new Color(0.78f, 0.64f, 0.34f, 0.85f * panelA);
            GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, h + 4f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, panelA);
            GUI.DrawTexture(new Rect(x, y, w, h), darkPanelTex);

            var titleSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            titleSt.normal.textColor = new Color(0.96f, 0.84f, 0.52f, 1f);
            titleSt.wordWrap = false;
            const string Title = "HỒI IV KHÉP LẠI — KÝ ỨC THÀNH CỔ QUẢNG TRỊ 1972";
            // Một dòng, không xuống dòng: thu nhỏ chữ cho vừa khung (bản cũ xuống hai dòng và bị cắt mất nửa trên).
            while (titleSt.fontSize > 18 && titleSt.CalcSize(new GUIContent(Title)).x > w - 48f) titleSt.fontSize--;
            GUI.Label(new Rect(x + 24f, y + 20f, w - 48f, 40f), Title, titleSt);

            var poemSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 17, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            poemSt.normal.textColor = new Color(0.90f, 0.89f, 0.84f, 0.96f);
            GUI.Label(new Rect(x + 48f, y + 66f, w - 96f, 54f),
                "81 ngày đêm · 28/6 – 16/9/1972", poemSt);   // H4-08: bớt giải thích — bỏ câu thơ trích dẫn

            var secSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            secSt.normal.textColor = new Color(0.94f, 0.82f, 0.48f, 1f);
            var bodySt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 14, alignment = TextAnchor.UpperLeft, wordWrap = true };
            bodySt.normal.textColor = new Color(0.88f, 0.88f, 0.85f, 0.95f);

            var data = SaveService.Instance.Data;
            GUI.Label(new Rect(x + 42f, y + 136f, w - 84f, 26f), RETURN72.Auth.Return72PlayerName.Apply("Ba dấu ấn lựa chọn của Hải trên đường hành quân:"), secSt);

            var lines = BuildChoiceLines(SaveService.Instance.GetFlag);
            string c1 = lines[0], c2 = lines[1], c3 = lines[2];

            GUI.Label(new Rect(x + 48f, y + 166f, w - 96f, 108f), $"{c1}\n{c2}\n{c3}", bodySt);

            GUI.Label(new Rect(x + 42f, y + 286f, w - 84f, 26f), $"Kỷ vật lịch sử đã lưu giữ ({data.collectedItemIds.Count}/{HistoricalItemCatalog.AllRelics.Length}):", secSt);
            string relicsSummary = "";
            for (int i = 0; i < HistoricalItemCatalog.AllRelics.Length; i++)
            {
                var r = HistoricalItemCatalog.AllRelics[i];
                bool has = data.collectedItemIds.Contains(r.ItemId);
                relicsSummary += (has ? "✓ " : "○ ") + r.DisplayName + "\n";
            }
            GUI.Label(new Rect(x + 48f, y + 316f, w - 96f, 118f), relicsSummary, bodySt);

            var btnSt = new GUIStyle(GUI.skin.button) { font = vnFont, fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            btnSt.normal.background = goldBtnTex;
            btnSt.normal.textColor = new Color(0.06f, 0.05f, 0.03f, 1f);

            if (GUI.Button(new Rect(x + 110f, y + h - 72f, 280f, 46f), "Tiếp tục tham quan Thành cổ", btnSt))
            {
                isVisible = false;
                RETURN72.Audio.AudioManager.Instance?.ExitEndingSilence();
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.SetAct(3);
                    GameManager.Instance.SetTimelineEra(TimelineEra.Present2020s, instant: true);
                    GameManager.Instance.SetState(GameState.Playing);
                }
                MobileCombatSkillHUD.Activate();
            }

            var secBtnSt = new GUIStyle(btnSt);
            secBtnSt.normal.background = secondaryBtnTex;
            secBtnSt.normal.textColor = new Color(0.94f, 0.92f, 0.86f, 1f);
            if (GUI.Button(new Rect(x + w - 390f, y + h - 72f, 280f, 46f), "Xem lại Bảng Kỷ vật", secBtnSt))
            {
                isVisible = false;
                PauseAndSettingsUI.OpenRelicsPanel();
            }

            GUI.enabled = prevEnabled;
            GUI.color = prevC;
            GUI.matrix = prevM;
        }
    }
}
