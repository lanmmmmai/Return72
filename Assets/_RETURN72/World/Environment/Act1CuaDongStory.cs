using System.Collections.Generic;
using RETURN72.Audio;
using RETURN72.Characters;
using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// Hồi 01 · Giữ cửa Đông — thoại theo docs/kich_ban/Hoi1_Thoai_NHAP.md (bản nháp đã được tác giả cho đưa vào game).
    /// Nhân vật: Tín (giao lệnh, bị thương), Bộ đội 1, Bộ đội 2. Hải không nói thành tiếng (Lock 01 chưa chốt).
    /// Cờ chính: act1_tin_briefed → binary_choice_1 (kéo người / nối dây) → act1_combat_start → act1_tin_down
    ///           → act1_tin_carried → act1_beat07_done.
    /// </summary>
    public static class Act1CuaDongStory
    {
        public const string Tin = "Tín";
        public const string BoDoi1 = "Bộ đội 1";
        public const string BoDoi2 = "Bộ đội 2";
        private const string Narr = "";   // dòng dẫn cảnh (không giọng)

        public const string FlagBriefed = "act1_tin_briefed";
        public const string FlagShell = "act1_beat03_shell";
        public const string FlagStatic = "act1_beat03_static";
        public const string FlagCollapse = "act1_beat04_collapse";
        public const string FlagWire = "act1_wire_spliced";
        public const string FlagCombat = "act1_combat_start";
        public const string FlagTinDown = "act1_tin_down";
        public const string FlagTinCarried = "act1_tin_carried";
        public const string FlagBeat07 = "act1_beat07_done";
        public const string FlagReturnCue = "act1_return_cue_played";

        private static DialogueNodeData N(string id, string speaker, string text, string next = "", string setFlag = "")
            => new DialogueNodeData { nodeId = id, speakerName = speaker, subtitleText = text, nextNodeId = next, setFlagOnEnter = setFlag };

        // ---------------------------------------------------------------- Beat 01 + 01A: Tín trong hầm Cửa Đông
        public static DialogueGraphSO BuildTinBriefing()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act1_Tin_Brief";
            g.entryNodeId = "t1";
            var askChoices = new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption { choiceLabel = "Tổ mình còn mấy người?", nextNodeId = "q1" },
                new DialogueChoiceOption { choiceLabel = "Anh có ra tuyến không?", nextNodeId = "q2" },
                new DialogueChoiceOption { choiceLabel = "Rõ. Tôi ra tuyến.", nextNodeId = "c1" },
            };
            var t5 = N("t5", Tin, "Có gì không rõ thì hỏi ngay bây giờ. Ra ngoài kia không hỏi được nữa.");
            t5.choices = askChoices;
            var t5b = N("t5b", Tin, "Còn gì nữa không?");
            t5b.choices = askChoices;
            var c1 = N("c1", Tin, "Cầm lấy. Bi đông của thằng Quang tổ hai.", "c2");
            c1.grantItemId = SaveService.AnchorCanteenItemId;
            var close = N("close", Tin, "Ra tuyến gạch đổ. Hai anh em tổ ba đang chờ.", "", FlagBriefed);
            close.startMissionId = "Mission_A1_KyUcBiDong";

            var t1 = N("t1", Tin, "Vào đi. Cúi đầu, nóc thấp.", "t2");
            t1.forbiddenFlag = FlagBriefed;
            var idle = N("i1", Tin, "Ra tuyến đi. Dây đứt thì nối, đừng chờ ai.");
            idle.requiredFlag = FlagBriefed;

            // Lưu ý: DialogueManager chọn node mở đầu là node đầu tiên trong danh sách thỏa điều kiện cờ,
            // nên các node mở đầu có điều kiện phải đứng trước các node không điều kiện.
            g.nodes = new List<DialogueNodeData>
            {
                t1,
                idle,
                N("t2", Tin, "Đêm nay mặt Đông yên quá. Yên thế là không yên.", "t3"),
                N("t3", Tin, "(gấp tờ giấy, đưa ra) Lệnh của đại đội. Đọc rồi trả lại tôi.", "order"),
                N("order", "Tờ lệnh",
                  "Tổ ba giữ tuyến gạch đổ phía Đông, từ hốc gác đến lỗ châu mai. Giữ liên lạc với hầm chỉ huy bằng dây. Không rời tuyến khi chưa có lệnh.", "t4"),
                N("t4", Tin, "Dây điện thoại là mạng của cả tuyến. Đứt thì nối, đừng chờ ai.", "t5"),
                t5,
                N("q1", Tin, "Đủ để giữ. Không đủ để mất ai.", "t5b"),
                N("q2", Tin, "Tôi ra sau. Hầm này còn cần một người nghe máy.", "t5b"),
                t5b,
                c1,
                N("c2", Tin, "Móp thế thôi, vẫn đựng được nước.", "c3"),
                N("c3", Tin, "(im một nhịp) Uống tiết kiệm. Giếng ngoài kia không còn gần nữa.", "close"),
                close,
            };
            return g;
        }

        // ---------------------------------------------------------------- Beat 02–05 + 07: Bộ đội 1 và 2 ở tuyến gạch đổ
        public static DialogueGraphSO BuildLineDialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act1_TuyenGachDo";
            g.entryNodeId = "b1";

            var b1 = N("b1", BoDoi1, "Tổ ba à? Nằm xuống đây. Thẳng lưng là thành bia.", "b2");
            b1.requiredFlag = FlagBriefed;
            b1.forbiddenFlag = "binary_choice_1_done";

            var choice = N("b14", BoDoi2, "Đi nối dây đi. Tôi đợi được.");
            choice.choices = new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption { choiceLabel = "Kéo anh ấy ra trước", binaryChoiceSlot = 1, binaryBranchB = false, nextNodeId = "a0" },
                new DialogueChoiceOption { choiceLabel = "Chạy đi nối dây", binaryChoiceSlot = 1, binaryBranchB = true, nextNodeId = "x0" },
            };

            var waitTin = N("w0", BoDoi1, "Tổ ba à? Vào hầm gặp anh Tín nhận lệnh trước đã.");
            waitTin.forbiddenFlag = FlagBriefed;

            var holding = N("h0", BoDoi1, "Giữ chỗ. Nó còn ở rãnh nước.");
            holding.requiredFlag = "binary_choice_1_done";
            holding.forbiddenFlag = FlagTinCarried;

            var r1 = N("r1", BoDoi1, "Nó rút rồi.", "r2");
            r1.requiredFlag = FlagTinCarried;
            r1.forbiddenFlag = FlagBeat07;

            var done = N("d0", BoDoi1, "Về hầm nghỉ đi. Đêm còn dài.");
            done.requiredFlag = FlagBeat07;

            g.nodes = new List<DialogueNodeData>
            {
                // Các node mở đầu có điều kiện đứng đầu danh sách (xem lưu ý ở BuildTinBriefing).
                b1,
                waitTin,
                holding,
                r1,
                done,
                N("b2", BoDoi2, "Dây chạy dọc tường, tới hốc gác thì rẽ. Nhớ đường nó.", "b3"),
                N("b3", BoDoi1, "Đêm qua nó đứt ba lần. Lần nào cũng ở chỗ cây cột gãy.", "b4"),
                N("b4", BoDoi2, "Anh lại đếm rồi.", "b5"),
                N("b5", BoDoi1, "Không đếm thì làm gì cho đỡ buồn ngủ.", "n1"),
                N("n1", Narr, "(Còi rít — pháo kích. Bấm [Cúi], sát vách hào.)", "b6"),
                N("b6", BoDoi1, "Nằm xuống! Sát vách!", "b7", FlagShell),
                N("b7", BoDoi2, "…nghe không? Có nghe tôi không?", "b8"),
                N("b8", BoDoi1, "Im. Nhìn mép hào bên phải.", "b9"),
                N("b9", BoDoi1, "Bóng người. Ba, bốn… Nó luồn theo rãnh nước.", "b10"),
                N("b10", BoDoi2, "Tôi gọi về hầm—", "n2"),
                N("n2", Narr, "(Máy điện thoại chỉ có tiếng rè.)", "b11", FlagStatic),
                N("b11", BoDoi2, "Đứt rồi. Lại đứt.", "n3"),
                N("n3", Narr, "(Một quả nổ sập mép hào. Bộ đội 2 bị gạch đè ngang chân.)", "b12", FlagCollapse),
                N("b12", BoDoi2, "Chân tôi… kẹt rồi. Không sao, không sao.", "b13"),
                N("b13", BoDoi1, "Dây! Không có dây thì hầm không biết địch vào!", "b14"),
                choice,

                // Nhánh A · Kéo người
                N("a0", Narr, "(Dỡ từng viên gạch khỏi chân Bộ đội 2.)", "a1"),
                N("a1", BoDoi2, "Được rồi. Được rồi. Cảm ơn.", "a2"),
                N("a2", BoDoi1, "Giờ thì dây. Tôi yểm, anh chạy.", "a3"),
                N("a3", Narr, "(Nối dây ở cây cột gãy — muộn hơn một nhịp.)", "a4", FlagWire),
                N("a4", Tin + " (qua điện thoại)", "…Tổ ba, nghe rõ. Biết rồi. Giữ chỗ.", "a5"),
                N("a5", BoDoi1, "Đừng bắn hết một lúc. Bắn khi nó nhô lên.", "a6"),
                N("a6", BoDoi2, "Tôi vẫn bắn được. Đừng lo tôi.", "fight"),

                // Nhánh B · Nối dây
                N("x0", Narr, "(Chạy dọc tường tới cây cột gãy, nối dây.)", "x1", FlagWire),
                N("x1", Tin + " (qua điện thoại)", "…Tổ ba, nghe rõ. Chặn ở rãnh nước. Tôi cho người ra.", "x2"),
                N("x2", Narr, "(Quay lại: Bộ đội 1 đã tự kéo được Bộ đội 2 ra.)", "x3"),
                N("x3", BoDoi1, "Tôi kéo được. Lần sau đừng để tôi một mình.", "x4"),
                N("x4", BoDoi2, "Anh ấy làm đúng. Đừng nói thế.", "x5"),
                N("x5", BoDoi1, "Lựu đạn — vào rãnh, đừng ném lên mép.", "fight"),

                N("fight", Narr, "(Chặn toán luồn ở mặt Đông.)", "", FlagCombat),

                // Beat 07 · Toán biệt kích bỏ chạy (mở đầu ở r1)
                N("r2", BoDoi2, "Rút thôi. Sáng nó lại bắn.", "r3"),
                N("r3", Narr, "(Bộ đội 1 nhặt một ba lô địch bỏ lại, nhìn rồi đặt xuống.)", "r4"),
                N("r4", BoDoi1, "Ghi vào sổ. Trời sáng nộp lên.", "", FlagBeat07),
            };
            return g;
        }

        /// <summary>Bộ đội 2 — vài câu theo nhánh khi người chơi bắt chuyện riêng.</summary>
        public static DialogueGraphSO BuildBoDoi2Dialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act1_BoDoi2";
            g.entryNodeId = "p0";
            var p0 = N("p0", BoDoi2, "Nói với anh ấy kia. Tôi đang buộc lại cuộn dây.");
            p0.forbiddenFlag = "binary_choice_1_done";
            var pa = N("pa", BoDoi2, "Chân còn tê. Lần sau tôi tự bò ra được.");
            pa.requiredFlag = "binary_choice_1_done";
            pa.forbiddenFlag = "binary_choice_1_branchB";
            var pb = N("pb", BoDoi2, "Dây giữ được thì cả tuyến nghe được. Anh làm đúng.");
            pb.requiredFlag = "binary_choice_1_branchB";
            g.nodes = new List<DialogueNodeData> { p0, pa, pb };
            return g;
        }

        // ---------------------------------------------------------------- Beat 06: Tín bị thương, cáng vào hầm
        public static DialogueGraphSO BuildTinWounded()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act1_Tin_Wounded";
            g.entryNodeId = "w1";
            g.nodes = new List<DialogueNodeData>
            {
                N("w1", Tin, "Không sao. Đừng nhìn tôi, nhìn rãnh.", "w2"),
                N("w2", BoDoi1, "Cáng! Đưa anh Tín vào hầm.", "w3"),
                N("w3", Narr, "(Đặt anh Tín lên cáng, cùng Bộ đội 1 khiêng vào hầm Cửa Đông.)", "w4"),
                N("w4", Tin, "Bi đông… còn nước không?", "w5"),
                N("w5", Narr, "(Đưa bi đông móp.)", "w6"),
                N("w6", Tin, "Đủ rồi. Giữ lấy, còn đường dài.", "", FlagTinCarried),
            };
            return g;
        }

        // ---------------------------------------------------------------- MP-01 ECHO (giọng Bộ đội 1, hai nhánh)
        public static DialogueGraphSO BuildMp01Echo(string reenterCutsceneId)
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_MP01_Echo";
            g.entryNodeId = "ea";
            var ea = N("ea", BoDoi1 + " (ký ức)",
                "Thằng nhỏ dỡ gạch cho thằng Hòa. Tay nó run, mà không dừng. Dây nối muộn, nhưng tuyến vẫn giữ được.", "ask");
            ea.forbiddenFlag = "binary_choice_1_branchB";
            var eb = N("eb", BoDoi1 + " (ký ức)",
                "Nó chạy đi nối dây, để tôi một mình với thằng Hòa. Tôi giận nó cả tuần. Sau mới hiểu, không có dây thì cả tuyến mù.", "ask");
            eb.requiredFlag = "binary_choice_1_branchB";
            var ask = N("ask", "MP-01", "Dấu tích Cửa Đông vẫn còn ấm.");
            ask.choices = new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption { choiceLabel = "Ở lại hiện tại", nextNodeId = "" },
                new DialogueChoiceOption { choiceLabel = "Trở lại ký ức Cửa Đông", nextNodeId = "back" },
            };
            var back = N("back", Narr, "(Chạm lại hốc gạch…)");
            back.triggerCutsceneId = reenterCutsceneId;
            g.nodes = new List<DialogueNodeData> { ea, eb, ask, back };
            return g;
        }
    }

    /// <summary>
    /// Điều phối các nhịp Hồi 01 không nằm trong lời thoại: tiếng pháo/ù tai/tiếng rè theo cờ dòng thoại,
    /// Tín ra tuyến và bị thương sau khi bắt đầu chặn toán luồn, quân tăng viện ở nhánh B, đổi chỗ Tín (đứng → nằm cáng).
    /// </summary>
    [DisallowMultipleComponent]
    public class Act1CuaDongDirector : MonoBehaviour
    {
        private const float TinDownDelay = 40f;   // giây combat sau khi bắt đầu chặn toán luồn
        private readonly HashSet<string> fired = new HashSet<string>();
        private float combatTimer;
        private GameObject tinStanding, tinWounded, tinOnStretcher, reinforcement;

        public void Configure(GameObject standing, GameObject wounded, GameObject onStretcher, GameObject allyReinforcement)
        {
            tinStanding = standing;
            tinWounded = wounded;
            tinOnStretcher = onStretcher;
            reinforcement = allyReinforcement;
            // Đã qua các nhịp ở lần chơi trước thì không phát lại hiệu ứng.
            foreach (var f in new[] { Act1CuaDongStory.FlagShell, Act1CuaDongStory.FlagStatic, Act1CuaDongStory.FlagCollapse, Act1CuaDongStory.FlagTinDown })
            {
                if (SaveService.Instance.GetFlag(f)) fired.Add(f);
            }
            ApplyVisibility();
        }

        private void Update()
        {
            var save = SaveService.Instance;
            var gm = GameManager.Instance;
            bool act1War = gm != null && gm.CurrentAct == 1 && gm.CurrentEra == TimelineEra.War1972;

            Once(Act1CuaDongStory.FlagShell, () =>
            {
                AudioManager.Instance?.PlayShellImpact(9f);
                AudioManager.Instance?.TriggerEarRinging(0.8f, 3f);
                EventBus.Publish(new PlayerShockFeedbackEvent { Intensity = 0.6f });
            });
            Once(Act1CuaDongStory.FlagStatic, () => AudioManager.Instance?.PlayRadioStatic(1.6f));
            Once(Act1CuaDongStory.FlagCollapse, () =>
            {
                AudioManager.Instance?.PlayShellImpact(6f);
                EventBus.Publish(new PlayerShockFeedbackEvent { Intensity = 0.7f });
            });

            if (act1War && save.GetFlag(Act1CuaDongStory.FlagCombat) && !save.GetFlag(Act1CuaDongStory.FlagTinDown) &&
                gm.State == GameState.Playing)
            {
                combatTimer += Time.deltaTime;
                if (combatTimer >= TinDownDelay)
                {
                    save.SetFlag(Act1CuaDongStory.FlagTinDown, true);
                    fired.Add(Act1CuaDongStory.FlagTinDown);
                    AudioManager.Instance?.PlayShellImpact(12f);
                    EventBus.Publish(new PlayerShockFeedbackEvent { Intensity = 0.5f });
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Anh Tín ra tuyến… một quả nổ gần hốc gác!");
                }
            }
            ApplyVisibility();
        }

        private void Once(string flag, System.Action fx)
        {
            if (fired.Contains(flag) || !SaveService.Instance.GetFlag(flag)) return;
            fired.Add(flag);
            fx();
        }

        private void ApplyVisibility()
        {
            var save = SaveService.Instance;
            var gm = GameManager.Instance;
            bool act1 = gm == null || gm.CurrentAct == 1;
            bool down = save.GetFlag(Act1CuaDongStory.FlagTinDown);
            bool carried = save.GetFlag(Act1CuaDongStory.FlagTinCarried);
            SetActive(tinStanding, act1 && !down);
            SetActive(tinWounded, act1 && down && !carried);
            // Sau khi được cáng vào, Tín nằm lại trong hầm (cả các Hồi sau vẫn là vết thương của Tín; Hồi 2–3 dùng cờ này).
            SetActive(tinOnStretcher, carried && (gm == null || gm.CurrentAct <= 1));
            // Nhánh B: hầm nhận tin sớm → thêm một chiến sĩ từ hầm ra yểm trợ trong lúc chặn toán luồn.
            SetActive(reinforcement, act1 && save.GetFlag("binary_choice_1_branchB") && save.GetFlag(Act1CuaDongStory.FlagCombat) && !save.GetFlag(Act1CuaDongStory.FlagBeat07));
        }

        private static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
