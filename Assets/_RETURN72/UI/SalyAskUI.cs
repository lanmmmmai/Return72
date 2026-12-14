using System.Collections.Generic;
using System.Runtime.InteropServices;
using RETURN72.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RETURN72.UI
{
    /// <summary>
    /// "Hỏi Saly": người chơi hỏi về Thành cổ Quảng Trị / trò chơi; Saly trả lời qua máy chủ saly-ask (DeepSeek,
    /// chỉ dựa trên tư liệu đã duyệt). Mở bằng nút "Hỏi Saly" trên HUD hoặc phím H. Khi mở: tạm dừng game.
    /// Bản web dùng ô nhập HTML (bộ gõ tiếng Việt chạy đúng), điện thoại dùng bàn phím hệ thống, máy tính dùng ô chữ IMGUI.
    /// </summary>
    [DisallowMultipleComponent]
    public class SalyAskUI : MonoBehaviour
    {
        public static SalyAskUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;
        /// <summary>Khung vừa đóng bằng Esc trong khung hình này (để menu Tạm dừng không mở theo).</summary>
        public static bool ClosedThisFrame => Instance != null && Instance.closedFrame == Time.frameCount;
        public bool Busy => busy;
        public string LastAnswer { get; private set; } = "";
        public string LastMode { get; private set; } = "";

        private class Entry { public string q, a, sources, mode; }

        // Hướng 3 · Hỏi chuyện: khi npcId khác rỗng, khung nói chuyện với nhân vật đó thay vì Saly. Mỗi người một sổ hội thoại.
        private string npcId = "", npcName = "";
        public bool IsNpcMode => !string.IsNullOrEmpty(npcId);
        private readonly Dictionary<string, List<Entry>> logs = new Dictionary<string, List<Entry>>();

        private bool open, busy, pausedByMe, focusPending;
        private int closedFrame = -1;
        private List<Entry> log = new List<Entry>();
        private string typed = "";
        private int remaining = -1;
        private Vector2 scroll;
        private float contentH;
        private Font vnFont;
        private TouchScreenKeyboard tsk;
        private Vector2Int webInputScreen;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void R72_SalyInputOpen(string placeholder, float leftPct, float topPct, float widthPct);
        [DllImport("__Internal")] private static extern void R72_SalyInputClose();
        [DllImport("__Internal")] private static extern string R72_SalyInputPoll();
#endif
        private static bool UseWebInput =>
#if UNITY_WEBGL && !UNITY_EDITOR
            true;
#else
            false;
#endif
        private static bool UseTouchKeyboard => !UseWebInput && Application.isMobilePlatform && TouchScreenKeyboard.isSupported;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_SalyAskUI");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SalyAskUI>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public static void Open() => OpenWith("", "");

        /// <summary>Mở khung Hỏi chuyện với một NPC có hồ sơ (npc_personas.json).</summary>
        public static void OpenNpc(string npcId, string name) => OpenWith(npcId ?? "", name ?? "");

        private static void OpenWith(string npcId, string npcName)
        {
            if (Instance == null) EnsureInstance();
            var me = Instance;
            if (me.open) return;
            me.npcId = npcId; me.npcName = npcName;
            if (!me.logs.TryGetValue(npcId, out me.log)) { me.log = new List<Entry>(); me.logs[npcId] = me.log; }
            me.scroll.y = float.MaxValue;
            me.open = true;
            me.focusPending = true;
            me.webInputScreen = Vector2Int.zero;
            var gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.Playing) { gm.SetState(GameState.Paused); me.pausedByMe = true; }
        }

        public static void Close()
        {
            var me = Instance;
            if (me == null || !me.open) return;
            me.open = false;
            me.closedFrame = Time.frameCount;
            me.tsk = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            R72_SalyInputClose();
#endif
            var gm = GameManager.Instance;
            if (me.pausedByMe && gm != null && gm.State == GameState.Paused) gm.SetState(GameState.Playing);
            me.pausedByMe = false;
        }

        /// <summary>Gửi một câu hỏi (cũng dùng cho câu gợi ý và chơi thử tự động).</summary>
        public void Submit(string question)
        {
            question = (question ?? "").Trim();
            if (busy || question.Length < 2) return;
            if (question.Length > 300) question = question.Substring(0, 300);
            var history = new List<SalyAskClient.Turn>();
            for (int i = Mathf.Max(0, log.Count - 2); i < log.Count; i++)
                if (!string.IsNullOrEmpty(log[i].a) && log[i].mode != "no_info")
                    history.Add(new SalyAskClient.Turn { q = log[i].q, a = log[i].a });
            var e = new Entry { q = question };
            log.Add(e);
            if (log.Count > 20) log.RemoveAt(0);
            busy = true;
            typed = "";
            scroll.y = float.MaxValue;
            var gm = GameManager.Instance;
            int act = gm != null ? gm.CurrentAct : 1;
            string era = gm != null && gm.CurrentEra == TimelineEra.War1972 ? "War1972" : "Present";
            string talkTo = npcId;
            StartCoroutine(SalyAskClient.Ask(question, act, era, history, r =>
            {
                e.a = r.answer;
                e.mode = r.mode ?? "";
                e.sources = r.sources != null && r.sources.Length > 0 ? string.Join(" · ", r.sources) : "";
                if (r.remaining >= 0) remaining = r.remaining;
                LastAnswer = r.answer;
                LastMode = e.mode;
                busy = false;
                scroll.y = float.MaxValue;
            }, string.IsNullOrEmpty(talkTo) ? null : talkTo));
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var gm = GameManager.Instance;
            if (!open)
            {
                bool free = gm != null && gm.State == GameState.Playing && !SalyGuideUI.IsOpen
                    && (PauseAndSettingsUI.Instance == null || !PauseAndSettingsUI.Instance.IsAnyPanelOpen)
                    && (RETURN72.Characters.DialogueManager.Instance == null || !RETURN72.Characters.DialogueManager.Instance.IsDialogueOpen);
                if (kb != null && free && kb.hKey.wasPressedThisFrame) Open();
                else if (kb != null && free && kb.tKey.wasPressedThisFrame && NearbyNpc(out var nid, out var nname)) OpenNpc(nid, nname);
                return;
            }
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            // Cắt cảnh / video chen vào thì đóng khung hỏi.
            if (gm != null && gm.State == GameState.Cutscene) { Close(); return; }

#if UNITY_WEBGL && !UNITY_EDITOR
            string sent = R72_SalyInputPoll();
            if (!string.IsNullOrEmpty(sent))
            {
                if (sent == "\u001b") { Close(); return; }
                Submit(sent);
            }
#endif
            if (tsk != null)
            {
                if (tsk.status == TouchScreenKeyboard.Status.Done) { string t = tsk.text; tsk = null; Submit(t); }
                else if (tsk.status != TouchScreenKeyboard.Status.Visible) tsk = null;
            }
        }

        /// <summary>NPC có hồ sơ "Hỏi chuyện" đang ở gần (đối tượng tương tác tốt nhất hiện tại).</summary>
        public static bool NearbyNpc(out string id, out string name)
        {
            id = RETURN72.Gameplay.InteractionDetector.CurrentBest != null ? RETURN72.Gameplay.InteractionDetector.CurrentBest.InteractableId : null;
            name = SalyAskClient.PersonaName(id);
            return name != null;
        }

        private string[] Suggestions()
        {
            if (IsNpcMode)
                return new[] { "Quê ở đâu vậy?", "Đang làm việc gì thế?", "Có nhắn gì về nhà không?", "Ở đây nhớ điều gì nhất?" };
            var gm = GameManager.Instance;
            int act = gm != null ? gm.CurrentAct : 1;
            bool war = gm != null && gm.CurrentEra == TimelineEra.War1972;
            string a1, a2;
            if (!war || act >= 4) { a1 = "Thành cổ ngày nay thế nào?"; a2 = "Thả hoa đăng ở đâu?"; }
            else if (act == 1) { a1 = "Anh Tín có phải người thật không?"; a2 = "Chiếc bi đông móp là gì?"; }
            else if (act == 2) { a1 = "Vì sao phải vượt sông Thạch Hãn?"; a2 = "Những người lính sinh viên là ai?"; }
            else { a1 = "Đêm 16/9/1972 điều gì xảy ra?"; a2 = "Cuốn sổ tay là kỷ vật gì?"; }
            return new[] { "Thành cổ bị đánh bao nhiêu ngày?", a1, a2, "Ai xây Thành cổ Quảng Trị?" };
        }

        private void OnGUI()
        {
            if (!open) return;
            if (vnFont == null) vnFont = Return72Fonts.Vietnamese(20);
            int prevDepth = GUI.depth;
            GUI.depth = -450;
            float s = Mathf.Max(0.45f, Screen.height / 720f);
            Matrix4x4 prevMat = GUI.matrix;
            Color prevCol = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float sw = Screen.width / s, sh = 720f;

            // Saly 3D bên trái (cùng ô chân dung với khung hướng dẫn), khung hỏi đáp bên phải.
            float pH = 445f, pW = pH * SalyPortrait3D.Aspect;
            bool showPortrait = sw >= 980f && !IsNpcMode;   // chân dung 3D chỉ có cho Saly
            float boxW = Mathf.Min(680f, sw - (showPortrait ? pW : 0f) - 48f);
            float groupW = (showPortrait ? pW - 36f : 0f) + boxW;
            float pX = Mathf.Max(24f, (sw - groupW) * 0.5f);
            if (showPortrait) SalyPortrait3D.Request(new Rect(pX * s, (sh - pH) * s, pW * s, pH * s));
            float bx = showPortrait ? pX + pW - 36f : pX;
            float bh = 590f, by = sh - bh - 28f;
            Rect box = new Rect(bx, by, boxW, bh);
            GUI.color = Color.white;
            Return72BronzeHud.Plate(box);
            Return72BronzeHud.CornerBrackets(box, 18f, 9f);

            var title = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 21, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            title.normal.textColor = Return72BronzeHud.G(Return72BronzeHud.GoldBright);
            GUI.Label(new Rect(bx + 26f, by + 14f, boxW - 160f, 30f), IsNpcMode ? "HỎI CHUYỆN · " + npcName.ToUpperInvariant() : "HỎI SALY", title);

            var btn = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            btn.normal.textColor = Return72BronzeHud.G(Return72BronzeHud.GoldBright);
            Rect closeR = new Rect(bx + boxW - 122f, by + 14f, 96f, 30f);
            Return72BronzeHud.Button(closeR);
            GUI.Label(closeR, "✕  ĐÓNG", btn);
            if (GUI.Button(closeR, GUIContent.none, GUIStyle.none)) { Close(); Restore(prevMat, prevCol, prevDepth); return; }
            Return72BronzeHud.Rule(new Rect(bx + 24f, by + 50f, boxW - 48f, 1.5f));

            var dim = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 12, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            dim.normal.textColor = Return72BronzeHud.G(Return72BronzeHud.TextDim);
            string quota = remaining >= 0 ? $"  ·  còn {remaining} lượt hỏi hôm nay" : "";
            GUI.Label(new Rect(bx + 26f, by + 54f, boxW - 52f, 22f), (IsNpcMode ? $"{npcName} là nhân vật hư cấu; lời đáp do AI tạo theo hồ sơ nhân vật" : "Saly trả lời dựa trên tư liệu của trò chơi, có thể chưa đầy đủ") + quota, dim);

            // ---- hội thoại
            var qSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = true };
            qSt.normal.textColor = Return72BronzeHud.G(Return72BronzeHud.Gold);
            var aSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 16, wordWrap = true };
            aSt.normal.textColor = Return72BronzeHud.G(Return72BronzeHud.Cream);
            var srcSt = new GUIStyle(dim) { fontSize = 11, fontStyle = FontStyle.Italic };

            float chipsH = busy ? 0f : 84f;
            Rect view = new Rect(bx + 24f, by + 82f, boxW - 48f, bh - 82f - 70f - chipsH);
            float cw = view.width - 18f;
            Rect content = new Rect(0f, 0f, cw, Mathf.Max(contentH, view.height));
            scroll = GUI.BeginScrollView(view, scroll, content, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            float yy = 0f;
            if (log.Count == 0)
            {
                string hi = IsNpcMode ? $"{npcName} đang ở cạnh bạn. Hỏi chuyện vài câu, hoặc chọn một câu gợi ý bên dưới." : "Chào bạn! Hãy hỏi Saly về 81 ngày đêm Thành cổ, sông Thạch Hãn, những người lính sinh viên, các kỷ vật hay các hồi trong trò chơi.";
                float h0 = aSt.CalcHeight(new GUIContent(hi), cw);
                GUI.Label(new Rect(0f, yy, cw, h0), hi, aSt);
                yy += h0 + 8f;
            }
            foreach (var e in log)
            {
                string q = "Bạn: " + e.q;
                float hq = qSt.CalcHeight(new GUIContent(q), cw);
                GUI.Label(new Rect(0f, yy, cw, hq), q, qSt);
                yy += hq + 4f;
                string a = e.a != null ? (IsNpcMode ? npcName + ": " + e.a : e.a) : ((IsNpcMode ? npcName + " đang nghĩ" : "Saly đang lục tư liệu") + new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3));
                float ha = aSt.CalcHeight(new GUIContent(a), cw);
                GUI.Label(new Rect(0f, yy, cw, ha), a, aSt);
                yy += ha + 2f;
                string tag = e.mode == "offline" ? "ngoại tuyến · " : e.mode == "mock" ? "bản thử (chưa có AI) · " : e.mode == "fallback" ? "AI bận, trích tư liệu · " : "";
                if (!string.IsNullOrEmpty(e.sources) || tag.Length > 0)
                {
                    string src = tag + (string.IsNullOrEmpty(e.sources) ? "" : "Tư liệu: " + e.sources);
                    float hs = srcSt.CalcHeight(new GUIContent(src), cw);
                    GUI.Label(new Rect(0f, yy, cw, hs), src, srcSt);
                    yy += hs;
                }
                yy += 14f;
            }
            contentH = yy;
            GUI.EndScrollView();

            // ---- câu gợi ý
            if (!busy)
            {
                var sug = Suggestions();
                var chip = new GUIStyle(btn) { fontSize = 13, fontStyle = FontStyle.Normal, wordWrap = true };
                chip.normal.textColor = Return72BronzeHud.G(Return72BronzeHud.Cream);
                float chW = (boxW - 48f - 10f) * 0.5f, chY = by + bh - 70f - chipsH + 4f;
                for (int i = 0; i < sug.Length; i++)
                {
                    Rect r = new Rect(bx + 24f + (i % 2) * (chW + 10f), chY + (i / 2) * 40f, chW, 34f);
                    Return72BronzeHud.Button(r);
                    GUI.Label(r, sug[i], chip);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Submit(sug[i]);
                }
            }

            // ---- ô nhập
            Rect inR = new Rect(bx + 24f, by + bh - 58f, boxW - 48f, 38f);
            if (UseWebInput)
            {
                var sz = new Vector2Int(Screen.width, Screen.height);
                if (sz != webInputScreen)
                {
                    webInputScreen = sz;
#if UNITY_WEBGL && !UNITY_EDITOR
                    R72_SalyInputOpen(IsNpcMode ? $"Nói với {npcName} rồi nhấn Enter…" : "Gõ câu hỏi cho Saly rồi nhấn Enter…", inR.x * s / Screen.width, inR.y * s / Screen.height, inR.width * s / Screen.width);
#endif
                }
            }
            else
            {
                Rect fieldR = new Rect(inR.x, inR.y, inR.width - 96f, inR.height);
                Rect askR = new Rect(inR.xMax - 88f, inR.y, 88f, inR.height);
                var field = new GUIStyle(GUI.skin.textField) { font = vnFont, fontSize = 16, alignment = TextAnchor.MiddleLeft };
                field.normal.textColor = field.focused.textColor = Return72BronzeHud.G(Return72BronzeHud.Cream);
                if (UseTouchKeyboard)
                {
                    Return72BronzeHud.Button(fieldR);
                    var ph = new GUIStyle(dim) { fontSize = 15 };
                    GUI.Label(new Rect(fieldR.x + 12f, fieldR.y, fieldR.width - 20f, fieldR.height), "Chạm để gõ câu hỏi…", ph);
                    if (GUI.Button(fieldR, GUIContent.none, GUIStyle.none) && tsk == null && !busy)
                        tsk = TouchScreenKeyboard.Open("", TouchScreenKeyboardType.Default, false, false, false, false, "Hỏi Saly…", 300);
                }
                else
                {
                    bool enter = Event.current.type == EventType.KeyDown &&
                                 (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter) &&
                                 GUI.GetNameOfFocusedControl() == "r72salyq";
                    GUI.SetNextControlName("r72salyq");
                    typed = GUI.TextField(fieldR, typed ?? "", 300, field);
                    if (focusPending) { GUI.FocusControl("r72salyq"); focusPending = false; }
                    if (string.IsNullOrEmpty(typed) && GUI.GetNameOfFocusedControl() != "r72salyq")
                        GUI.Label(new Rect(fieldR.x + 10f, fieldR.y, fieldR.width - 20f, fieldR.height), IsNpcMode ? $"Nói với {npcName} rồi nhấn Enter…" : "Gõ câu hỏi cho Saly rồi nhấn Enter…", dim);
                    if (enter) { Submit(typed); Event.current.Use(); }
                }
                Return72BronzeHud.Button(askR, !busy);
                GUI.Label(askR, busy ? "…" : "HỎI", btn);
                if (GUI.Button(askR, GUIContent.none, GUIStyle.none) && !busy && !UseTouchKeyboard) Submit(typed);
            }

            Restore(prevMat, prevCol, prevDepth);
        }

        private static void Restore(Matrix4x4 m, Color c, int d)
        {
            GUI.color = c;
            GUI.matrix = m;
            GUI.depth = d;
        }
    }
}
