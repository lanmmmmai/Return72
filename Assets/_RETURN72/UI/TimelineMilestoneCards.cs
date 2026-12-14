using RETURN72.Core;
using UnityEngine;

namespace RETURN72.UI
{
    /// <summary>
    /// Thẻ mốc thời gian TẠM THAY 9 video mốc phụ V00–V03 (sheet Video trong checklist; quyền sử dụng và nguồn video CHƯA CHỐT).
    /// Nội dung lấy đúng cột Ngày / Nội dung / Nhãn của sheet Video. Hiện một lần, lần đầu vào 1972 ở mỗi Hồi:
    ///   Hồi 01: V00-1, V00-2 (mở timeline, trước Hồi 01)
    ///   Hồi 02: V01, V02-1..V02-4 (sau Hồi 01, trước Hồi 02)
    ///   Hồi 03: V03-1 (chuyển tiếp Hồi 02), V03-2 (trước Hồi 03)
    /// Chạm / bấm để sang thẻ sau; nút "Bỏ qua" bỏ cả cụm. Có file video thật (StreamingAssets/RETURN72Video/<mã>.mp4) thì Return72VideoSlot phát video thay thẻ đó.
    /// </summary>
    [DisallowMultipleComponent]
    public class TimelineMilestoneCards : MonoBehaviour
    {
        private struct Card
        {
            public string Code, Date, Text, Label;
            public Card(string code, string date, string text, string label = "FACT") { Code = code; Date = date; Text = text; Label = label; }
        }

        private static readonly Card[][] CardsByAct =
        {
            new Card[0],
            new[]
            {
                new Card("V00-1", "28/6/1972", "Lam Sơn 72 mở màn"),
                new Card("V00-2", "3–6/7/1972", "Lực lượng tiến công áp sát ngoại vi thị xã"),
            },
            new[]
            {
                new Card("V01", "16/7/1972", "Vòng vây ba mặt hình thành"),
                new Card("V02-1", "18/7/1972", "Phản kích giành lại các chốt"),
                new Card("V02-2", "22/7/1972", "Trận Long Quang"),
                new Card("V02-3", "25–27/7/1972", "Giao tranh ở góc Đông-Nam"),
                new Card("V02-4", "28/7/1972", "Mặt trận đổi lực lượng tiến công"),
            },
            new[]
            {
                new Card("V03-1", "24–30/8/1972", "Tiếp tế ban đêm duy trì các chốt"),
                new Card("V03-2", "4–6/9/1972", "Mưa lớn, sông dâng, công sự sụt lở"),
            },
        };

        private const float CardSeconds = 4.6f;
        private const float StartDelay = 2.5f;   // chờ màn chuyển thời của MP xong

        private int showingAct = -1;
        private int cardIndex;
        private float cardTime;
        private float readyTimer;
        private Font font;
        private bool waitingVideo;   // thẻ này có video thật (Return72VideoSlot) đang chạy

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (FindAnyObjectByType<TimelineMilestoneCards>() != null) return;
            var go = new GameObject("RETURN72_TimelineMilestoneCards");
            DontDestroyOnLoad(go);
            go.AddComponent<TimelineMilestoneCards>();
        }

        private static string FlagFor(int act) => $"timeline_cards_act{act}_shown";

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            if (showingAct < 0)
            {
                int act = gm.CurrentAct;
                bool candidate = act >= 1 && act < CardsByAct.Length && CardsByAct[act].Length > 0 &&
                                 gm.CurrentEra == TimelineEra.War1972 && gm.State == GameState.Playing &&
                                 !SaveService.Instance.GetFlag(FlagFor(act)) &&
                                 !PlayerSkillAndMemoryUI.IsOpen &&
                                 !SalyGuideUI.IsOpen &&
                                 !(RETURN72.Characters.DialogueManager.Instance != null && RETURN72.Characters.DialogueManager.Instance.IsDialogueOpen);
                readyTimer = candidate ? readyTimer + Time.unscaledDeltaTime : 0f;
                if (readyTimer < StartDelay) return;
                showingAct = act;
                cardIndex = 0;
                cardTime = 0f;
                readyTimer = 0f;
                gm.SetState(GameState.Paused);
                StartCard();
                return;
            }

            if (waitingVideo) return;
            cardTime += Time.unscaledDeltaTime;
            if (cardTime >= CardSeconds) Next();
        }

        private void Next()
        {
            cardIndex++;
            cardTime = 0f;
            if (cardIndex >= CardsByAct[showingAct].Length) Finish();
            else StartCard();
        }

        /// <summary>Có file video thật cho mã thẻ này thì phát video thay thẻ; xong video thì sang thẻ sau.</summary>
        private void StartCard()
        {
            string code = CardsByAct[showingAct][cardIndex].Code;
            waitingVideo = Return72VideoSlot.TryPlay(code, () => { waitingVideo = false; if (showingAct >= 0) Next(); });
        }

        private void Finish()
        {
            SaveService.Instance.SetFlag(FlagFor(showingAct), true);
            showingAct = -1;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                GameManager.Instance.SetState(GameState.Playing);
        }

        private void OnGUI()
        {
            if (showingAct < 0 || waitingVideo) return;
            if (font == null) font = Return72Fonts.Vietnamese(28);
            var card = CardsByAct[showingAct][cardIndex];
            float a = Mathf.Clamp01(cardTime / 0.5f) * Mathf.Clamp01((CardSeconds - cardTime) / 0.5f);
            float sh = Screen.height, sw = Screen.width;
            var prev = GUI.color;
            GUI.depth = -100;

            GUI.color = new Color(0f, 0f, 0f, 0.96f);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            var label = new GUIStyle(GUI.skin.label) { font = font, fontSize = Mathf.RoundToInt(sh / 48f), alignment = TextAnchor.MiddleCenter };
            label.normal.textColor = new Color(0.72f, 0.70f, 0.64f, a);
            var date = new GUIStyle(label) { fontSize = Mathf.RoundToInt(sh / 16f), fontStyle = FontStyle.Bold };
            date.normal.textColor = new Color(0.93f, 0.89f, 0.78f, a);
            var text = new GUIStyle(label) { fontSize = Mathf.RoundToInt(sh / 30f), wordWrap = true };
            text.normal.textColor = new Color(0.90f, 0.89f, 0.85f, a);

            GUI.color = Color.white;
            GUI.Label(new Rect(0f, sh * 0.30f, sw, sh * 0.05f), card.Label, label);
            GUI.Label(new Rect(0f, sh * 0.36f, sw, sh * 0.12f), card.Date, date);
            GUI.Label(new Rect(sw * 0.15f, sh * 0.50f, sw * 0.70f, sh * 0.12f), card.Text, text);

            // Chấm tiến độ của cụm thẻ
            int n = CardsByAct[showingAct].Length;
            float dot = Mathf.Max(6f, sh / 110f);
            float startX = sw * 0.5f - (n * dot * 2.2f) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                GUI.color = new Color(0.9f, 0.86f, 0.74f, i == cardIndex ? 0.9f : 0.3f);
                GUI.DrawTexture(new Rect(startX + i * dot * 2.2f, sh * 0.70f, dot, dot), Texture2D.whiteTexture);
            }

            var skip = new GUIStyle(GUI.skin.button) { font = font, fontSize = Mathf.RoundToInt(sh / 42f) };
            skip.normal.textColor = new Color(0.9f, 0.88f, 0.8f, 0.85f);
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            float bw = sh * 0.22f, bh = sh * 0.065f;
            if (GUI.Button(new Rect(sw - bw - sh * 0.04f, sh - bh - sh * 0.04f, bw, bh), "Bỏ qua", skip))
            {
                Finish();
                GUI.color = prev;
                return;
            }
            GUI.color = prev;

            // Chạm / bấm bất kỳ chỗ nào khác để sang thẻ sau.
            var e = Event.current;
            if (e != null && e.type == EventType.MouseDown && cardTime > 0.6f)
            {
                e.Use();
                Next();
            }
        }
    }
}
