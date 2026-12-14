using System;
using System.Collections.Generic;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.UI
{
    /// <summary>
    /// Nhân vật hướng dẫn SALY (Hệ thống) và khung thoại quân sự 1972:
    /// - Xuất hiện khi chạm vào hộp kính xuyên không về quá khứ 1972.
    /// - Xuất hiện khi vào Hồi 1 để phổ biến nhiệm vụ & cơ chế thưởng Thể chất, Trí tuệ, Thuốc quân y, Đạn.
    /// - Tự động trao thưởng và chúc mừng khi Hải hoàn thành nhiệm vụ.
    /// </summary>
    [DisallowMultipleComponent]
    public class SalyGuideUI : MonoBehaviour
    {
        public static SalyGuideUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.isVisible;

        private bool isVisible;
        private string currentSpeaker = "SALY (HỆ THỐNG)";
        private readonly Queue<string> linesQueue = new Queue<string>();
        private string currentText = "";
        private Action onSequenceCompleted;

        private Texture2D salyPortraitTex;
        private Texture2D boxBgTex;
        private Texture2D boxBorderTex;
        private Font vnFont;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_SalyGuideUI");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SalyGuideUI>();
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

        private void OnEnable()
        {
            EventBus.Subscribe<MissionCompletedEvent>(OnMissionCompleted);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<MissionCompletedEvent>(OnMissionCompleted);
        }

        private void OnMissionCompleted(MissionCompletedEvent evt)
        {
            // Bảng Hoàn Thành Hồi & Nhận Phần Thưởng (PlayerSkillAndMemoryUI) đã đảm nhiệm trao thưởng
            // Điểm Kỹ Năng + Mảnh Ký Ức Rời Rạc + chiếu Video chuyển hồi nên không bật hộp thoại Saly đè lên.
        }

        public static void ShowTimeWarpIntro(Action onDone)
        {
            if (Instance == null) EnsureInstance();
            Instance.ShowDialogue(
                "SALY (HỆ THỐNG)",
                new[]
                {
                    "Chào đồng chí Hải! Hệ thống Saly đã kết nối ký ức Thành cổ Quảng Trị — RETURN 72.",
                    "Đồng chí đã xuyên không trở về thân phận chiến sĩ trinh sát năm 1972. Saly sẽ đồng hành và hướng dẫn nhiệm vụ qua từng Hồi chiến dịch!"
                },
                onDone
            );
        }

        public static void ShowAct1Briefing(int actNumber = 1)
        {
            if (Instance == null) EnsureInstance();
            string missionBrief = actNumber <= 1
                ? "Hồi 1 đã mở! Nhiệm vụ của đồng chí: Vào hầm Cửa Đông nhận lệnh của anh Tín, rồi ra tuyến gạch đổ giữ mặt Đông cùng tổ ba."
                : $"Hồi {actNumber} đã sẵn sàng! Hãy bám theo chỉ dẫn ★ MỤC TIÊU màu vàng và bản đồ nhỏ để tiếp tục nhiệm vụ Thành cổ 1972.";

            Instance.ShowDialogue(
                "SALY (HỆ THỐNG)",
                new[]
                {
                    missionBrief,
                    "Khi hoàn thành nhiệm vụ mỗi Hồi và tiến tới Điểm cuối theo chỉ dẫn, đồng chí sẽ nhận Điểm Kỹ Năng (mở Bảng Kỹ Năng [K]) và 1 Mảnh Ký Ức Rời Rạc!"
                },
                null
            );
        }

        public void ShowDialogue(string speaker, string[] lines, Action onDone)
        {
            if (lines == null || lines.Length == 0)
            {
                onDone?.Invoke();
                return;
            }

            currentSpeaker = string.IsNullOrEmpty(speaker) ? "SALY (HỆ THỐNG)" : speaker;
            linesQueue.Clear();
            for (int i = 0; i < lines.Length; i++)
            {
                if (!string.IsNullOrEmpty(lines[i])) linesQueue.Enqueue(lines[i]);
            }
            if (linesQueue.Count == 0)
            {
                onDone?.Invoke();
                return;
            }

            currentText = linesQueue.Dequeue();
            onSequenceCompleted = onDone;
            isVisible = true;
        }

        /// <summary>Đọc lướt hết các dòng còn lại như bấm TIẾP TỤC liên tục (vẫn gọi callback). Dùng cho chơi thử tự động.</summary>
        public void FinishAll()
        {
            linesQueue.Clear();
            if (isVisible) AdvanceLine();
        }

        private void AdvanceLine()
        {
            if (linesQueue.Count > 0)
            {
                currentText = linesQueue.Dequeue();
            }
            else
            {
                isVisible = false;
                var cb = onSequenceCompleted;
                onSequenceCompleted = null;
                cb?.Invoke();
            }
        }

        private void EnsureAssets()
        {
            if (vnFont == null)
            {
                vnFont = RETURN72.UI.Return72Fonts.Vietnamese(20);
            }
            if (salyPortraitTex == null)
            {
                salyPortraitTex = Resources.Load<Texture2D>("UI/saly_portrait");
            }
            if (boxBgTex == null)
            {
                boxBgTex = MakeSolidTex(new Color(0.11f, 0.12f, 0.09f, 0.92f));
                boxBorderTex = MakeSolidTex(new Color(0.68f, 0.56f, 0.34f, 0.92f));
            }
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            if (!isVisible) return;
            // Không đè lên cắt cảnh (cảnh Cửa Tây H3-16, chuyển thời), video mốc hay trang kết; hết những lúc đó thì hiện lại.
            var gmS = RETURN72.Core.GameManager.Instance;
            if (gmS != null && gmS.State == RETURN72.Core.GameState.Cutscene) return;
            if (Return72VideoSlot.IsPlaying) return;
            if (Act4MemorialEpilogue.Instance != null && Act4MemorialEpilogue.Instance.IsVisible) return;
            EnsureAssets();

            int prevDepth = GUI.depth;
            GUI.depth = -420;

            float s = Mathf.Max(0.45f, Screen.height / 720f);
            Matrix4x4 prevMat = GUI.matrix;
            Color prevCol = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float sw = Screen.width / s;
            float sh = 720f;

            // Chân dung Saly đứng sát cạnh trái khung chữ. Không phủ tối màn hình (đè lên cả Saly 3D).
            float boxW = Mathf.Min(560f, sw * 0.46f);
            float boxH = 192f;
            float pH = 445f;
            float pW = pH * SalyPortrait3D.Aspect;

            float totalGroupW = pW + boxW - 36f;
            float groupStartX = Mathf.Max(28f, (sw - totalGroupW) * 0.5f - 20f);
            float pX = groupStartX;
            float pY = sh - pH;

            // Saly 3D (saly.glb) vẽ bằng camera Overlay vào đúng ô này; chưa nạp xong thì tạm dùng ảnh 2D.
            bool drew3D = SalyPortrait3D.Request(new Rect(pX * s, pY * s, pW * s, pH * s));
            if (!drew3D && salyPortraitTex != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(pX, pY, pW, pH), salyPortraitTex, ScaleMode.ScaleToFit, alphaBlend: true);
            }

            // Khung chữ quân sự đặt ngay sát bên phải nhân vật Saly
            float boxX = Mathf.Min(pX + pW - 36f, sw - boxW - 28f);
            float boxY = sh - boxH - 46f;

            // Khung thép đồng cổ: viền đồng hai lớp, đinh tán, nẹp góc vàng (bộ Return72BronzeHud).
            Rect box = new Rect(boxX, boxY, boxW, boxH);
            Return72BronzeHud.Plate(box);
            Return72BronzeHud.CornerBrackets(box, 18f, 9f);

            var titleSt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            titleSt.normal.textColor = Return72BronzeHud.G(Return72BronzeHud.GoldBright);
            GUI.Label(new Rect(boxX + 26f, boxY + 16f, boxW - 52f, 30f), currentSpeaker, titleSt);
            Return72BronzeHud.Rule(new Rect(boxX + 24f, boxY + 50f, boxW - 48f, 1.5f));

            var bodySt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 16,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true
            };
            bodySt.normal.textColor = Return72BronzeHud.G(Return72BronzeHud.Cream);
            GUI.Label(new Rect(boxX + 26f, boxY + 60f, boxW - 52f, 84f), currentText, bodySt);

            var nextSt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            nextSt.normal.textColor = Return72BronzeHud.G(Return72BronzeHud.GoldBright);
            Rect nextR = new Rect(boxX + boxW - 190f, boxY + boxH - 46f, 164f, 32f);
            Return72BronzeHud.Rule(new Rect(boxX + boxW * 0.42f, nextR.yMax + 2f, boxW * 0.58f - 22f, 1f));
            GUI.Label(nextR, "TIẾP TỤC  ▶", nextSt);
            if (GUI.Button(nextR, GUIContent.none, GUIStyle.none))
            {
                AdvanceLine();
            }

            GUI.color = prevCol;
            GUI.matrix = prevMat;
            GUI.depth = prevDepth;
        }
    }
}
