using System;
using System.Collections.Generic;
using RETURN72.Characters;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// Hồi 03 · Người ở lại sau cùng — thoại theo docs/kich_ban/Hoi3_Thoai_NHAP.md (tác giả cho đưa vào game, trừ cảnh Cửa Tây
    /// còn chờ sensitivity review). Nhân vật: Toàn (tổ liên lạc), Nghiêm, Người chỉ huy, Duyên, Tín (chỉ khi Lựa chọn 02 = thuốc).
    /// Cờ chính: act3_montage_done → act3_road_talk → act3_hold_corridor_done → binary_choice_3 (A = tổ liên lạc, B = thương binh)
    ///           → act3_duyen_notebook.
    /// </summary>
    public static class Act3GocDongBacStory
    {
        public const string Toan = "Toàn";
        public const string Nghiem = "Nghiêm";
        public const string ChiHuy = "Người chỉ huy";
        public const string Duyen = "Duyên";
        public const string Tin = "Tín";
        private const string Narr = "";

        public const string FlagMontage = War1972Act3Montage.DoneFlag;
        public const string FlagRoad = "act3_road_talk";
        public const string FlagHold = War1972HoldCorridor.DoneFlag;
        public const string FlagTinPresent = "act3_tin_present";
        public const string FlagNotebook = "act3_duyen_notebook";

        /// <summary>H3-04 / H3-19: Tín có mặt ở Hồi 03 khi Lựa chọn 02 đã chọn mang thuốc (nhánh A). Dùng chung cho game và kiểm thử.</summary>
        public static bool TinPresent(Func<string, bool> getFlag) =>
            getFlag("binary_choice_2_done") && !getFlag("binary_choice_2_branchB");

        private static DialogueNodeData N(string id, string speaker, string text, string next = "", string setFlag = "")
            => new DialogueNodeData { nodeId = id, speakerName = speaker, subtitleText = text, nextNodeId = next, setFlagOnEnter = setFlag };

        private static DialogueNodeData Cond(DialogueNodeData n, string required, string forbidden)
        {
            n.requiredFlag = required ?? "";
            n.forbiddenFlag = forbidden ?? "";
            return n;
        }

        private static DialogueGraphSO Graph(string id, string entry, List<DialogueNodeData> nodes)
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = id;
            g.entryNodeId = entry;
            g.nodes = nodes;
            return g;
        }

        // ---------------------------------------------------------------- Beat 01: lời trong 4 việc montage
        public static DialogueGraphSO BuildMontageLine(string task)
        {
            switch (task)
            {
                case "tatnuoc":
                    return Graph("Dialogue_Act3_Montage_TatNuoc", "m1", new List<DialogueNodeData>
                    {
                        N("m1", Toan, "Tát đi, tát đi. Nó dâng nhanh hơn mình tát.", "m2"),
                        N("m2", Toan, "(cười khẽ) Ở quê tôi tát nước ruộng còn có người hát."),
                    });
                case "giaco":
                    return Graph("Dialogue_Act3_Montage_GiaCo", "m1", new List<DialogueNodeData>
                    {
                        N("m1", Nghiem, "Đưa cọc đây. Tôi giữ, anh nện.", "m2"),
                        N("m2", Nghiem, "Tôi mới vào được hai tuần. Đừng hỏi tôi nện có đúng không."),
                    });
                case "chialuong":
                    return Graph("Dialogue_Act3_Montage_ChiaLuong", "m1", new List<DialogueNodeData>
                    {
                        N("m1", Toan, "Mỗi người một miếng. Ai có thư nhà thì giữ cho khô."),
                    });
                default:
                    return Graph("Dialogue_Act3_Montage_ThayChot", "m1", new List<DialogueNodeData>
                    {
                        N("m1", Nghiem, "(ngáp) Đến lượt tôi rồi à. Mưa này ngủ cũng không được."),
                    });
            }
        }

        // ---------------------------------------------------------------- Toàn (tổ liên lạc) qua cả hồi
        public static DialogueGraphSO BuildToanDialogue()
        {
            return Graph("Dialogue_Act3_Toan", "w0", new List<DialogueNodeData>
            {
                // Node mở đầu có điều kiện đứng đầu danh sách.
                // Đã gặp Toàn ở Hồi 02 (Interactable tự ghi cờ interacted_NPC_Toan_H2) thì không giới thiệu lại.
                Cond(N("wk", Toan, "Lại gặp nhau. Mưa này còn lâu — làm đi, đừng đứng."), "interacted_NPC_Toan_H2", FlagMontage),
                Cond(N("w0", Toan, "Tôi là Toàn, tổ liên lạc. Mưa này còn lâu — làm đi, đừng đứng."), "", FlagMontage),
                Cond(N("r1", Toan, "Góc này giữ thêm được một ngày. Giờ sang bên kia sân.", "r2"), FlagMontage, FlagRoad),
                Cond(N("h0", Toan, "Người chỉ huy cần người giữ hành lang cho tổ cáng."), FlagRoad, FlagHold),
                Cond(N("c0", Toan, "Người chỉ huy gọi về hầm. Đi đi."), FlagHold, "binary_choice_3_done"),
                Cond(N("ta", Toan, "Tôi sẽ đọc tên từng người khi sang tới bờ."), "binary_choice_3_done", "binary_choice_3_branchB"),
                Cond(N("tb", Toan, "Tôi giữ sổ. Chuyến sau tôi qua."), "binary_choice_3_branchB", ""),

                // Beat 02 · Qua ba góc thành, đường cũ bị chặn
                N("r2", Toan, "Đường cũ lấp hết rồi. Đi giữa sân, cúi thấp.", "r3"),
                N("r3", Nghiem, "Hôm qua còn đi được lối này.", "r4"),
                N("r4", Toan, "Hôm qua là hôm qua.", "", FlagRoad),
            });
        }

        public static DialogueGraphSO BuildNghiemDialogue()
        {
            return Graph("Dialogue_Act3_Nghiem", "n0", new List<DialogueNodeData>
            {
                Cond(N("n0", Nghiem, "Mưa thế này hầm sập mất. Chống cọc giúp tôi với."), "", FlagMontage),
                Cond(N("n1", Nghiem, "Tôi theo anh. Anh đi đâu tôi đi đó."), FlagMontage, "binary_choice_3_done"),
                Cond(N("na", Nghiem, "(im một nhịp) Ừ. Tôi ở lại với anh em."), "binary_choice_3_done", "binary_choice_3_branchB"),
                Cond(N("nb", Nghiem, "Tôi khiêng một đầu cáng. Anh khiêng đầu kia."), "binary_choice_3_branchB", ""),
            });
        }

        // ---------------------------------------------------------------- Beat 05: lệnh rút, phân nhóm, Lựa chọn 03
        public static DialogueGraphSO BuildCommanderDialogue()
        {
            var choice = N("k9", ChiHuy, "Tôi không chọn thay được. Cậu đi cùng thuyền, cậu chọn.");
            choice.choices = new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption { choiceLabel = "Để tổ liên lạc qua trước", binaryChoiceSlot = 3, binaryBranchB = false, nextNodeId = "a1" },
                new DialogueChoiceOption { choiceLabel = "Để thương binh qua trước", binaryChoiceSlot = 3, binaryBranchB = true, nextNodeId = "b1" },
            };
            // Tín chỉ nói khi có mặt (H3-04). Node có điều kiện bị bỏ qua thì đi thẳng sang lựa chọn — không ai thay lời Tín.
            var tin = Cond(N("k8", Tin, "(ngồi dựa vách, đã đỡ hơn) Tôi còn đi được. Đừng tính tôi vào thương binh. Chọn cho người khác. Đừng chọn cho tôi.", "k9"),
                           FlagTinPresent, "");
            return Graph("Dialogue_Act3_NguoiChiHuy", "kw", new List<DialogueNodeData>
            {
                Cond(N("kw", ChiHuy, "Giữ hành lang trước đã. Tổ cáng đang qua."), "", FlagHold),
                Cond(N("k1", ChiHuy, "Có lệnh rút qua sông đêm nay.", "k2"), FlagHold, "binary_choice_3_done"),
                Cond(N("kd", ChiHuy, "Chuẩn bị đi. Ra Cửa Tây, có người đợi cậu ở đó."), "binary_choice_3_done", ""),

                N("k2", ChiHuy, "Bến chỉ còn một thuyền trước sáng. Chở được một nhóm.", "k3"),
                N("k3", ChiHuy, "Thương binh, hoặc tổ liên lạc mang sổ sách, thư từ.", "k4"),
                N("k4", Toan, "Sổ ghi tên người. Ai còn, ai mất. Mất sổ là mất cả tên.", "k5"),
                N("k5", Nghiem, "Anh em bị thương không tự bơi được. Tôi biết. Tôi đã thử.", "k8"),
                tin,
                choice,

                N("a1", Toan, "Tôi sẽ đọc tên từng người khi sang tới bờ.", "a2"),
                N("a2", Nghiem, "(im một nhịp) Ừ. Tôi ở lại với anh em."),
                N("b1", Toan, "(gói cuộn giấy vào túi nilon) Vậy tôi giữ sổ. Chuyến sau tôi qua.", "b2"),
                N("b2", Nghiem, "Tôi khiêng một đầu cáng. Anh khiêng đầu kia."),
            });
        }

        public static DialogueGraphSO BuildTinAct3Dialogue()
        {
            return Graph("Dialogue_Act3_Tin", "t1", new List<DialogueNodeData>
            {
                Cond(N("t1", Tin, "Thuốc đắng mà được việc. Tôi còn đi được, đừng lo."), "", "binary_choice_3_done"),
                Cond(N("t2", Tin, "Đi đi. Gặp nhau bên kia sông."), "binary_choice_3_done", ""),
            });
        }

        // ---------------------------------------------------------------- Beat 06: Duyên trao sổ tay trước Cửa Tây
        public static DialogueGraphSO BuildDuyenDialogue()
        {
            var give = N("d2", Duyen, "Nếu tôi không qua được, ai đọc thì đọc cho đủ tên.", "", FlagNotebook);
            give.grantItemId = "Item_SoTay72";
            return Graph("Dialogue_Act3_Duyen", "d1", new List<DialogueNodeData>
            {
                Cond(N("d1", Duyen, "Cầm lấy. Sổ của tổ liên lạc. Trong đó có tên mọi người.", "d2"), "", FlagNotebook),
                Cond(N("dd", Duyen, "Giữ cho khô. Đừng mở ra lúc mưa."), FlagNotebook, ""),
                give,
            });
        }
    }

    /// <summary>
    /// Điều phối Hồi 03 ngoài lời thoại: cờ Tín có mặt, ai hiện ở đâu, câu của Toàn khi tới gần tường chứng tích MP-04,
    /// thẻ mốc ngày thay video d74 sau đoạn "đường cũ bị chặn".
    /// </summary>
    [DisallowMultipleComponent]
    public class Act3GocDongBacDirector : MonoBehaviour
    {
        private static readonly Vector3 WallPos = new Vector3(45.2f, 0.17f, 95.5f);
        private GameObject tin, duyen;
        private bool roadSeen, wallLine;
        private float cardTimer = -1f;
        private Font font;

        public void Configure(GameObject tinNpc, GameObject duyenNpc)
        {
            tin = tinNpc;
            duyen = duyenNpc;
            roadSeen = SaveService.Instance.GetFlag(Act3GocDongBacStory.FlagRoad);
        }

        private void Update()
        {
            var save = SaveService.Instance;
            var gm = GameManager.Instance;
            bool act3 = gm != null && gm.CurrentAct == 3;

            bool present = Act3GocDongBacStory.TinPresent(save.GetFlag);
            if (save.GetFlag(Act3GocDongBacStory.FlagTinPresent) != present) save.SetFlag(Act3GocDongBacStory.FlagTinPresent, present);

            SetActive(tin, act3 && present);
            SetActive(duyen, act3 && save.GetFlag("binary_choice_3_done") && !save.GetFlag(Act3CuaTayRearguard.LeftFlag));

            // H3-16: Duyên trao sổ xong (thoại đã đóng) → cảnh Cửa Tây, Hải ở lại chặn hậu (bản thử chờ review).
            if (act3 && gm.CurrentEra == TimelineEra.War1972 && gm.State == GameState.Playing &&
                !Act3CuaTayRearguard.Active && Act3CuaTayRearguard.ShouldBegin(save.GetFlag) &&
                (DialogueManager.Instance == null || !DialogueManager.Instance.IsDialogueOpen))
                Act3CuaTayRearguard.Begin();

            if (!roadSeen && save.GetFlag(Act3GocDongBacStory.FlagRoad))
            {
                roadSeen = true;
                if (!RETURN72.UI.Return72VideoSlot.TryPlay("d74")) cardTimer = 0f;   // H3-06: có d74.mp4 thì phát video, chưa có (chờ quyền sử dụng) thì thẻ ngày
            }
            if (cardTimer >= 0f)
            {
                cardTimer += Time.unscaledDeltaTime;
                if (cardTimer > 4.2f) cardTimer = -1f;
            }

            if (!wallLine && act3 && gm.CurrentEra == TimelineEra.War1972 && save.GetFlag(Act3GocDongBacStory.FlagRoad))
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null && Vector3.Distance(pc.transform.position, WallPos) < 6f)
                {
                    wallLine = true;
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Toàn: Tường này còn đứng là còn chỗ nấp. Đừng tựa vào, nó rung.");
                }
            }
        }

        private void OnGUI()
        {
            if (cardTimer < 0f) return;
            if (font == null) font = RETURN72.UI.Return72Fonts.Vietnamese(30);
            float a = Mathf.Clamp01(cardTimer / 0.5f) * Mathf.Clamp01((4.2f - cardTimer) / 0.7f);
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, a);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            var st = new GUIStyle(GUI.skin.label) { font = font, fontSize = Mathf.RoundToInt(Screen.height / 22f), alignment = TextAnchor.MiddleCenter };
            st.normal.textColor = new Color(0.92f, 0.89f, 0.80f, a);
            GUI.color = Color.white;
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "9/9/1972", st);
            GUI.color = prev;
        }

        private static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
