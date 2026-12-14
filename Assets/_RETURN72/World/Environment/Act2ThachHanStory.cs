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
    /// Hồi 02 · Đêm qua Thạch Hãn — thoại theo docs/kich_ban/Hoi2_Thoai_NHAP.md (tác giả cho đưa vào game).
    /// Nhân vật: Bộ đội 3, Người dẫn đường, Bộ đội nữ 1, Người chỉ huy, Tín (qua điện thoại).
    /// Cờ chính: act2_ben_briefed → act2_parcels_all_delivered → act2_crossing_done → act2_medicine_found
    ///           → binary_choice_2 (thuốc cho Tín / đạn cho chốt) → act2_canteen_passed.
    /// Hệ quả cho Hồi 03: nhánh A (thuốc) → Tín có mặt; nhánh B (đạn) → Tín vắng (xem TinPresentInAct3).
    /// </summary>
    public static class Act2ThachHanStory
    {
        public const string BoDoi3 = "Bộ đội 3";
        public const string DanDuong = "Người dẫn đường";
        public const string BoDoiNu1 = "Bộ đội nữ 1";
        public const string ChiHuy = "Người chỉ huy";
        public const string TinPhone = "Tín (qua điện thoại)";
        private const string Narr = "";

        public const string FlagBenBriefed = "act2_ben_briefed";
        public const string FlagParcels = SupplyParcelCarry.AllDeliveredFlag;
        public const string FlagFlare = "act2_flare";
        public const string FlagCrossing = "act2_crossing_done";
        public const string FlagMedicine = "act2_medicine_found";
        public const string FlagCanteen = "act2_canteen_passed";

        /// <summary>Hồi 03 có Tín khi Lựa chọn 02 đã chọn mang thuốc (nhánh A).</summary>
        public static bool TinPresentInAct3 =>
            SaveService.Instance.GetFlag("binary_choice_2_done") && !SaveService.Instance.GetFlag("binary_choice_2_branchB");

        private static DialogueNodeData N(string id, string speaker, string text, string next = "", string setFlag = "")
            => new DialogueNodeData { nodeId = id, speakerName = speaker, subtitleText = text, nextNodeId = next, setFlagOnEnter = setFlag };

        private static DialogueNodeData Cond(DialogueNodeData n, string required, string forbidden)
        {
            n.requiredFlag = required ?? "";
            n.forbiddenFlag = forbidden ?? "";
            return n;
        }

        // ---------------------------------------------------------------- Beat 01–03: bến đò, qua sông, người dẫn đường
        public static DialogueGraphSO BuildBenDialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act2_Ben_BoDoi3";
            g.entryNodeId = "k1";
            // Node mở đầu có điều kiện đứng đầu danh sách (DialogueManager lấy node đầu tiên thỏa cờ).
            g.nodes = new List<DialogueNodeData>
            {
                Cond(N("k1", BoDoi3, "Tổ Cửa Đông phải không? Nghe nói anh Tín bị thương.", "k2"), "", FlagBenBriefed),
                Cond(N("m0", BoDoi3, "Mỗi lượt một kiện thôi. Vác hai kiện, xuống nước là chìm."), FlagBenBriefed, FlagParcels),
                Cond(N("s0", BoDoi3, "Đủ rồi. Xuống thuyền. Người dẫn đường đi cùng chuyến này.", "s1"), FlagParcels, FlagCrossing),
                Cond(N("z0", BoDoi3, "Về hầm đi. Đêm nay nó sẽ bắn vào đó."), FlagCrossing, ""),

                N("k2", BoDoi3, "Còn nằm ở hầm bên kia. Chưa ai đưa được thuốc sang.", "k3"),
                N("k3", BoDoi3, "Ba kiện. Hòm nhỏ là thuốc, thùng dài là đạn, bao to là lương khô.", "k4"),
                N("k4", BoDoi3, "Nhìn kỹ hình nó. Lúc tắt đèn không ai đọc chữ được.", "k5"),
                N("k5", BoDoi3, "Mỗi lượt một kiện thôi. Vác hai kiện, xuống nước là chìm.", "k6"),
                N("k6", Narr, "(Vác từng kiện từ bãi cát về kho Hầm Dinh Tỉnh Trưởng.)", "", FlagBenBriefed),

                // Beat 02 · Giữa sông — không bắn trả
                N("s1", Narr, "(Thuyền rời bến. Nước tràn mạn, thuyền chao.)", "s2"),
                N("s2", BoDoi3, "(thì thầm) Đừng nói. Tiếng nói trên nước đi xa lắm.", "s3"),
                N("s3", BoDoi3, "Nước vào thì tát. Đừng bắn, dù nó bắn.", "s4"),
                N("s4", Narr, "(Pháo sáng bừng lên. Cúi rạp trong lòng thuyền, không ai động.)", "s5", FlagFlare),
                N("s5", BoDoi3, "Chèo tiếp.", "s6"),
                // Beat 03 · Đưa người dẫn đường vào bờ
                N("s6", Narr, "(Thuyền chạm bờ bên kia. Người dẫn đường ôm túi vải bước xuống.)", "s7"),
                N("s7", DanDuong, "Theo bờ tre này. Đến cây gạo cháy thì rẽ trái.", "s8"),
                N("s8", DanDuong, "Tôi về được. Các anh đi đi.", "s9"),
                N("s9", Narr, "(Thuyền quay về bến.)", "", FlagCrossing),
            };
            return g;
        }

        public static DialogueGraphSO BuildGuideDialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act2_DanDuong";
            g.entryNodeId = "g1";
            g.nodes = new List<DialogueNodeData> { N("g1", DanDuong, "Tôi đi cùng chuyến này. Đừng hỏi tên.") };
            return g;
        }

        // ---------------------------------------------------------------- Beat 04: oanh kích, tắt đèn, mò hòm thuốc
        public static DialogueGraphSO BuildBlackoutStart()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act2_TatDen";
            g.entryNodeId = "o1";
            g.nodes = new List<DialogueNodeData>
            {
                N("o1", BoDoiNu1, "Tắt đèn rồi! Đừng ai đứng dậy!", "o2"),
                N("o2", BoDoiNu1, "Hòm thuốc — ai nhớ hòm thuốc để đâu?", "o3"),
                N("o3", Narr, "(Tối đen. Mò tay theo trí nhớ chỗ cất kiện ở kho.)"),
            };
            return g;
        }

        public static DialogueGraphSO BuildBlackoutFound()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act2_TimThayThuoc";
            g.entryNodeId = "f1";
            g.nodes = new List<DialogueNodeData>
            {
                N("f1", BoDoiNu1, "Đây rồi. Giữ chặt, đừng buông.", "f2"),
                N("f2", BoDoi3, "Bụi lấp mất lối gian bên. Phải đào ra.", "f3"),
                N("f3", Narr, "(Đèn được thắp lại.)"),
            };
            return g;
        }

        // ---------------------------------------------------------------- Beat 06: hầm ba gian
        public static DialogueGraphSO BuildNurseDialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act2_BoDoiNu1";
            g.entryNodeId = "q0";
            g.nodes = new List<DialogueNodeData>
            {
                Cond(N("q0", BoDoiNu1, "Đêm nay hầm này sẽ bị bắn. Nhớ chỗ cất hòm thuốc."), "", FlagMedicine),
                Cond(N("q1", BoDoiNu1, "Thuốc còn đúng một hòm. Đêm nay phải chia."), FlagMedicine, "binary_choice_2_done"),
                Cond(N("qa", BoDoiNu1, "Bảo anh ấy uống hết. Đừng để dành cho ai."), "binary_choice_2_done", "binary_choice_2_branchB"),
                Cond(N("qb", BoDoiNu1, "(im một nhịp) …Tôi sẽ gọi cho anh ấy."), "binary_choice_2_branchB", ""),
            };
            return g;
        }

        public static DialogueGraphSO BuildSignalRoomDialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act2_GianThongTin";
            g.entryNodeId = "i1";
            g.nodes = new List<DialogueNodeData>
            {
                Cond(N("i1", BoDoi3, "Chốt Cửa Tây gọi ba lần rồi. Họ còn mười băng đạn."), "", "binary_choice_2_done"),
                Cond(N("i2", BoDoi3, "Ra chốt thì men theo hào. Đừng chạy giữa sân."), "binary_choice_2_done", ""),
            };
            return g;
        }

        /// <summary>Lock 04 (đã chốt): giới thiệu Toàn sớm ở Hồi 02, cạnh Bộ đội 3 trong gian thông tin–trinh sát.</summary>
        public static DialogueGraphSO BuildToanIntro()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act2_Toan";
            g.entryNodeId = "t1";
            g.nodes = new List<DialogueNodeData>
            {
                N("t1", "Toàn", "Tôi là Toàn, tổ liên lạc. Có thư gì gửi về thì đưa tôi."),
            };
            return g;
        }

        // ---------------------------------------------------------------- Beat 07–08: Tín qua điện thoại, Lựa chọn 02
        public static DialogueGraphSO BuildCommanderDialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act2_NguoiChiHuy";
            g.entryNodeId = "c0";
            var choice = N("c7", ChiHuy, "Cậu vác chuyến này. Cậu chọn cái gì đi.");
            choice.choices = new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption { choiceLabel = "Mang thuốc sang cho anh Tín", binaryChoiceSlot = 2, binaryBranchB = false, nextNodeId = "a1" },
                new DialogueChoiceOption { choiceLabel = "Mang đạn ra chốt Cửa Tây", binaryChoiceSlot = 2, binaryBranchB = true, nextNodeId = "b1" },
            };
            g.nodes = new List<DialogueNodeData>
            {
                Cond(N("cw", ChiHuy, "Ngồi đi. Đêm nay còn dài."), "", FlagMedicine),
                Cond(N("c0", ChiHuy, "Ngồi đi. Đêm nay tôi không ra lệnh việc này.", "c1"), FlagMedicine, "binary_choice_2_done"),
                Cond(N("cd", ChiHuy, "Đi đi. Trời sắp sáng."), "binary_choice_2_done", ""),

                N("c1", ChiHuy, "Hòm thuốc, thùng đạn — chỉ đi được một chuyến trước sáng.", "c2"),
                N("c2", Narr, "(Điện thoại từ hầm Cửa Đông. Người chỉ huy đưa máy.)", "c3"),
                N("c3", TinPhone, "…Tổ ba đấy à. Bi đông còn giữ không?", "c4"),
                N("c4", TinPhone, "Vết ở sườn hơi nóng. Không sao. Đừng để ý.", "c5"),
                N("c5", TinPhone, "Chốt Cửa Tây cần hơn tôi. Nghĩ cho đúng.", "c6"),
                N("c6", Narr, "(Máy tắt.)", "c7"),
                choice,

                N("a1", ChiHuy, "Đi đi. Chốt Cửa Tây tôi lo cách khác.", "a2"),
                N("a2", BoDoiNu1, "Bảo anh ấy uống hết. Đừng để dành cho ai.", "p1"),
                N("b1", ChiHuy, "Đi đi. Gọi Cửa Đông, nói thuốc sẽ đến sau.", "b2"),
                N("b2", BoDoiNu1, "(im một nhịp) …Tôi sẽ gọi cho anh ấy.", "p1"),

                // H2-14: bi đông chuyền tay — không lời, không chú giải theo trạng thái Tín.
                N("p1", Narr, "(Bi đông móp chuyền qua từng người trong gian phẫu thuật. Mỗi người một ngụm.)", "", FlagCanteen),
            };
            return g;
        }

        // ---------------------------------------------------------------- H2-15: MP-03 ECHO
        public static DialogueGraphSO BuildMp03EchoTin()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_MP03_Echo_Tin";
            g.entryNodeId = "e1";
            g.nodes = new List<DialogueNodeData>
            {
                N("e1", "Tín (ký ức)", "Thuốc đắng lắm. Tôi uống hết, như cô ấy dặn. Sáng ra, sườn bớt nóng."),
            };
            return g;
        }
    }

    /// <summary>
    /// Điều phối Hồi 02 ngoài lời thoại: ai đứng ở đâu theo tiến trình, pháo sáng giữa sông, thẻ mốc ngày thay video d39,
    /// trận oanh kích tắt đèn và việc mò tìm hòm thuốc bằng tay trong kho.
    /// </summary>
    [DisallowMultipleComponent]
    public class Act2ThachHanDirector : MonoBehaviour
    {
        private const float BlackoutTriggerRadius = 7f;
        private GameObject bd3Ben, guide, bd3Bunker;
        private Light flareLight;
        private float flareTimer = -1f;
        private bool flareFired, crossingSeen, blackoutActive;
        private float cardTimer = -1f;
        private readonly List<GameObject> searchSpots = new List<GameObject>();
        private Font font;

        public void Configure(GameObject benBd3, GameObject guideNpc, GameObject bunkerBd3)
        {
            bd3Ben = benBd3;
            guide = guideNpc;
            bd3Bunker = bunkerBd3;
            var save = SaveService.Instance;
            flareFired = save.GetFlag(Act2ThachHanStory.FlagFlare);
            crossingSeen = save.GetFlag(Act2ThachHanStory.FlagCrossing);

            // Ba chỗ mò tay đúng vị trí kiện đã cất trong kho (cùng công thức SupplyParcelCarry.PlaceInStore).
            for (int slot = 0; slot < SupplyParcelCarry.AllIds.Length; slot++)
            {
                var go = new GameObject("Act2_MoTim_" + SupplyParcelCarry.AllIds[slot]);
                go.transform.SetParent(transform, false);
                go.transform.position = SupplyParcelCarry.StoreCenter + new Vector3(0.75f * (slot - 1), 0.2f, 0f);
                var inter = go.AddComponent<Interactable>();
                inter.InteractableId = "Act2_MoTim_" + slot;
                inter.ActionVerb = "Mò tìm kiện hàng";
                inter.MaxDistance = 1.6f;
                inter.MinLookDot = -0.2f;
                inter.Availability = EraAvailability.OnlyWar1972;
                int s = slot;
                inter.Interacted += _ => OnSearchTouched(s);
                go.SetActive(false);
                searchSpots.Add(go);
            }

            var fl = new GameObject("Act2_PhaoSang_GiuaSong");
            fl.transform.SetParent(transform, false);
            fl.transform.position = new Vector3(-152f, 26f, 52f);
            flareLight = fl.AddComponent<Light>();
            flareLight.type = LightType.Point;
            flareLight.color = new Color(1f, 0.97f, 0.88f, 1f);
            flareLight.range = 90f;
            flareLight.intensity = 0f;
            flareLight.shadows = LightShadows.None;
            fl.SetActive(false);
        }

        private void Update()
        {
            var save = SaveService.Instance;
            var gm = GameManager.Instance;
            bool act2 = gm != null && gm.CurrentAct == 2;
            bool war = gm != null && gm.CurrentEra == TimelineEra.War1972;
            bool crossing = save.GetFlag(Act2ThachHanStory.FlagCrossing);

            SetActive(bd3Ben, act2 && !crossing);
            SetActive(guide, act2 && !crossing);
            SetActive(bd3Bunker, gm == null || gm.CurrentAct > 2 || crossing);

            // Pháo sáng giữa sông (Beat 02): sáng bừng rồi tắt dần trong ~4 giây.
            if (!flareFired && save.GetFlag(Act2ThachHanStory.FlagFlare))
            {
                flareFired = true;
                flareTimer = 0f;
                if (flareLight != null) flareLight.gameObject.SetActive(true);
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Pháo sáng! Bấm [Cúi] — không ai động.");
            }
            if (flareTimer >= 0f && flareLight != null)
            {
                flareTimer += Time.unscaledDeltaTime;
                float k = flareTimer < 0.4f ? flareTimer / 0.4f : Mathf.Clamp01(1f - (flareTimer - 0.4f) / 3.8f);
                flareLight.intensity = 3.2f * k;
                if (flareTimer > 4.4f) { flareTimer = -1f; flareLight.gameObject.SetActive(false); }
            }

            // Thẻ mốc ngày thay video d39 (quyền sử dụng chưa chốt): màn đen 3 giây khi vừa qua sông xong.
            if (!crossingSeen && crossing)
            {
                crossingSeen = true;
                if (!RETURN72.UI.Return72VideoSlot.TryPlay("d39")) cardTimer = 0f;   // có d39.mp4 thì phát video, chưa có thì thẻ ngày
            }
            if (cardTimer >= 0f)
            {
                cardTimer += Time.unscaledDeltaTime;
                if (cardTimer > 4.2f) cardTimer = -1f;
            }

            // Beat 04: về tới kho hầm sau khi qua sông → oanh kích, tắt đèn, mò tìm hòm thuốc.
            if (act2 && war && crossing && !save.GetFlag(Act2ThachHanStory.FlagMedicine) && !blackoutActive &&
                gm.State == GameState.Playing && !(DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen))
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null)
                {
                    var p = pc.transform.position;
                    var c = SupplyParcelCarry.StoreCenter;
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z)) <= BlackoutTriggerRadius) BeginBlackout();
                }
            }
            if (blackoutActive && !war) EndBlackout(found: false);   // rời 1972 giữa chừng: lần sau làm lại
        }

        private void BeginBlackout()
        {
            blackoutActive = true;
            AudioManager.Instance?.PlayShellImpact(8f);
            AudioManager.Instance?.TriggerEarRinging(0.55f, 2.4f);
            EventBus.Publish(new PlayerShockFeedbackEvent { Intensity = 0.65f });
            War1972BunkerShakeZone.NotifyShellImpact(SupplyParcelCarry.StoreCenter);
            War1972BunkerShakeZone.SetForcedDark(SupplyParcelCarry.StoreCenter, 14f, true);
            foreach (var s in searchSpots) s.SetActive(true);
            DialogueManager.Instance?.StartDialogue(Act2ThachHanStory.BuildBlackoutStart(), "Act2_TatDen");
        }

        private void OnSearchTouched(int slot)
        {
            if (!blackoutActive) return;
            if (slot != 0)   // slot 0 = thuốc (SupplyParcelCarry.AllIds[0])
            {
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice(Act2ThachHanStory.BoDoiNu1 + ": Không phải. Cái nhỏ hơn.");
                return;
            }
            SaveService.Instance.SetFlag(Act2ThachHanStory.FlagMedicine, true);
            EndBlackout(found: true);
            DialogueManager.Instance?.StartDialogue(Act2ThachHanStory.BuildBlackoutFound(), "Act2_TimThayThuoc");
        }

        private void EndBlackout(bool found)
        {
            blackoutActive = false;
            War1972BunkerShakeZone.SetForcedDark(SupplyParcelCarry.StoreCenter, 14f, false);
            foreach (var s in searchSpots) s.SetActive(false);
            if (found) AudioManager.Instance?.PlayRelicPickupCue();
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
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "5/8/1972", st);
            GUI.color = prev;
        }

        private static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
