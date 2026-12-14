using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Checklist H4-09: kiểm thử đủ 8 tổ hợp ký ức (3 lựa chọn nhị phân) trên trang kết Hồi 4.
    /// Không đụng file save thật: dựng cờ giả cho từng tổ hợp đúng như SaveService.RecordBinaryChoice ghi.
    /// Chạy: menu RETURN72 → Kiểm thử 8 tổ hợp ký ức, hoặc
    ///   Unity -batchmode -quit -projectPath . -executeMethod RETURN72.EditorTools.Return72ChoiceComboTest.Run
    /// Kết quả ghi ở Logs/choice_combo_test.txt; batch mode thoát mã 1 nếu có lỗi.
    /// </summary>
    public static class Return72ChoiceComboTest
    {
        private struct WalkEnd
        {
            public HashSet<string> Flags;
            public List<string> Path;
        }

        /// <summary>
        /// Đi mọi nhánh từ node mở đầu (chọn như DialogueManager.ResolveEligibleEntryNode, bỏ qua một node không thỏa cờ như
        /// AdvanceLinearNode). Báo lỗi nếu nhánh nào thiếu cờ bắt buộc, đi quá dài, hoặc (mustVisit) đi/không đi qua node chỉ định.
        /// Hai nhánh của lựa chọn nhị phân phải kết thúc với cờ _branchB khác nhau.
        /// </summary>
        private static int CheckBranches(StringBuilder report, string title, RETURN72.Characters.DialogueGraphSO g,
                                         string[] startFlags, string mustVisit, string[] requiredAtEnd)
        {
            var ends = new List<WalkEnd>();
            var start = new HashSet<string>(startFlags);
            bool Met(RETURN72.Characters.DialogueNodeData n, HashSet<string> f) =>
                n != null && (string.IsNullOrEmpty(n.requiredFlag) || f.Contains(n.requiredFlag)) &&
                (string.IsNullOrEmpty(n.forbiddenFlag) || !f.Contains(n.forbiddenFlag));

            RETURN72.Characters.DialogueNodeData entry = g.FindNode(g.entryNodeId);
            if (!Met(entry, start)) { entry = null; foreach (var n in g.nodes) if (Met(n, start)) { entry = n; break; } }
            int bad = 0;
            if (entry == null) { report.AppendLine($"LỖI {title}: không có node mở đầu"); return 1; }

            void Walk(RETURN72.Characters.DialogueNodeData node, HashSet<string> flags, List<string> path, int depth)
            {
                if (node == null) { ends.Add(new WalkEnd { Flags = flags, Path = path }); return; }
                if (depth > 120) { bad++; report.AppendLine($"LỖI {title}: nhánh quá dài/lặp ({string.Join(">", path)})"); return; }
                path = new List<string>(path) { node.nodeId };
                flags = new HashSet<string>(flags);
                if (!string.IsNullOrEmpty(node.setFlagOnEnter)) flags.Add(node.setFlagOnEnter);
                if (node.choices != null && node.choices.Count > 0)
                {
                    foreach (var c in node.choices)
                    {
                        if (!string.IsNullOrEmpty(c.requiredFlag) && !flags.Contains(c.requiredFlag)) continue;
                        // Câu hỏi phụ quay vòng (ví dụ "Tổ mình còn mấy người?") chỉ đi một lần mỗi nhánh.
                        if (!string.IsNullOrEmpty(c.nextNodeId) && path.Contains(c.nextNodeId)) continue;
                        var f2 = new HashSet<string>(flags);
                        if (!string.IsNullOrEmpty(c.setFlagOnSelect)) f2.Add(c.setFlagOnSelect);
                        if (c.binaryChoiceSlot >= 1 && c.binaryChoiceSlot <= 3)
                        {
                            f2.Add($"binary_choice_{c.binaryChoiceSlot}_done");
                            if (c.binaryBranchB) f2.Add($"binary_choice_{c.binaryChoiceSlot}_branchB");
                        }
                        Walk(string.IsNullOrEmpty(c.nextNodeId) ? null : g.FindNode(c.nextNodeId), f2, path, depth + 1);
                    }
                    return;
                }
                if (string.IsNullOrEmpty(node.nextNodeId)) { ends.Add(new WalkEnd { Flags = flags, Path = path }); return; }
                var next = g.FindNode(node.nextNodeId);
                if (next != null && !Met(next, flags) && !string.IsNullOrEmpty(next.nextNodeId)) next = g.FindNode(next.nextNodeId);
                Walk(next, flags, path, depth + 1);
            }

            Walk(entry, start, new List<string>(), 0);
            var branchKinds = new HashSet<string>();
            foreach (var e in ends)
            {
                foreach (var r in requiredAtEnd)
                    if (!e.Flags.Contains(r)) { bad++; report.AppendLine($"LỖI {title}: nhánh {string.Join(">", e.Path)} thiếu cờ {r}"); }
                if (mustVisit != null)
                {
                    bool want = !mustVisit.StartsWith("!");
                    string id = want ? mustVisit : mustVisit.Substring(1);
                    if (e.Path.Contains(id) != want) { bad++; report.AppendLine($"LỖI {title}: node {id} {(want ? "không được đi qua" : "lại bị đi qua")}"); }
                }
                var kind = new List<string>();
                foreach (var f in e.Flags) if (f.EndsWith("_branchB")) kind.Add(f);
                kind.Sort();
                branchKinds.Add(string.Join(",", kind));
            }
            bool hasBinary = false;
            foreach (var n in g.nodes) foreach (var c in n.choices) if (c.binaryChoiceSlot > 0) hasBinary = true;
            if (hasBinary && branchKinds.Count < 2) { bad++; report.AppendLine($"LỖI {title}: hai nhánh không khác nhau"); }
            report.AppendLine($"Nhánh {title}: {ends.Count} đường đi, {(bad == 0 ? "đều đủ cờ" : bad + " lỗi")}");
            return bad;
        }

        [MenuItem("RETURN72/Kiểm thử 8 tổ hợp ký ức")]
        public static void Run()
        {
            var report = new StringBuilder();
            int failures = 0;
            var seen = new HashSet<string>();
            var seenEchoes = new HashSet<string>();

            for (int combo = 0; combo < 8; combo++)
            {
                var flags = new Dictionary<string, bool>();
                for (int slot = 1; slot <= 3; slot++)
                {
                    flags[$"binary_choice_{slot}_branchB"] = (combo & (1 << (slot - 1))) != 0;
                    flags[$"binary_choice_{slot}_done"] = true;
                }
                bool Get(string k) => flags.TryGetValue(k, out var v) && v;

                var lines = RETURN72.UI.Act4MemorialEpilogue.BuildChoiceLines(Get);
                string joined = string.Join(" | ", lines);
                report.AppendLine($"Tổ hợp {combo} (A/B = {(Get("binary_choice_1_branchB") ? "B" : "A")}{(Get("binary_choice_2_branchB") ? "B" : "A")}{(Get("binary_choice_3_branchB") ? "B" : "A")}):");
                foreach (var l in lines) report.AppendLine("   " + l);

                if (lines.Length != 3) { failures++; report.AppendLine("   LỖI: không đủ 3 dòng"); }
                foreach (var l in lines)
                {
                    if (string.IsNullOrWhiteSpace(l) || l.Contains("Chưa ghi nhận"))
                    {
                        failures++;
                        report.AppendLine("   LỖI: dòng trống hoặc 'Chưa ghi nhận' dù đã chọn");
                    }
                }
                if (!seen.Add(joined)) { failures++; report.AppendLine("   LỖI: trùng nội dung với tổ hợp khác"); }

                // Mã tổ hợp phải khớp công thức của SaveService.GetBinaryChoiceCombinationIndex.
                int idx = (Get("binary_choice_1_branchB") ? 1 : 0) | (Get("binary_choice_2_branchB") ? 2 : 0) | (Get("binary_choice_3_branchB") ? 4 : 0);
                if (idx != combo) { failures++; report.AppendLine($"   LỖI: mã tổ hợp {idx} != {combo}"); }

                // H3-19: Tín có mặt ở Hồi 03 đúng khi Lựa chọn 02 là nhánh A (thuốc), vắng khi nhánh B (đạn).
                bool tinPresent = RETURN72.World.Act3GocDongBacStory.TinPresent(Get);
                if (tinPresent == Get("binary_choice_2_branchB")) { failures++; report.AppendLine("   LỖI: trạng thái Tín ở Hồi 03 sai"); }
                report.AppendLine($"   Tín ở Hồi 03: {(tinPresent ? "có mặt" : "vắng")}");

                // H4-04/05/06/09: ba đoạn ECHO Hồi 04 — đủ ba đoạn, Đoạn 2 im lặng đúng khi chọn đạn,
                // không lặp câu đã dùng ở ECHO MP-01 (Hồi 01) và MP-03 (Hồi 02).
                var echoes = RETURN72.World.Act4CuaTayEchoes.Build(Get);
                var earlier = new List<string>();
                foreach (var gEarly in new[] { RETURN72.World.Act1CuaDongStory.BuildMp01Echo("x"), RETURN72.World.Act2ThachHanStory.BuildMp03EchoTin() })
                    foreach (var n in gEarly.nodes) earlier.Add(n.subtitleText);
                for (int ei = 0; ei < echoes.Length; ei++)
                {
                    if (string.IsNullOrEmpty(echoes[ei].Speaker)) { failures++; report.AppendLine($"   LỖI: thiếu Đoạn {ei + 1} Hồi 04"); }
                    if (!string.IsNullOrEmpty(echoes[ei].Line) && earlier.Contains(echoes[ei].Line)) { failures++; report.AppendLine($"   LỖI: Đoạn {ei + 1} lặp câu ECHO trước"); }
                }
                bool silent2 = string.IsNullOrEmpty(echoes[1].Line);
                if (silent2 != Get("binary_choice_2_branchB")) { failures++; report.AppendLine("   LỖI: Đoạn 2 im lặng sai nhánh"); }
                string echoKey = string.Join("|", System.Array.ConvertAll(echoes, x => x.Line));
                if (!seenEchoes.Add(echoKey)) { failures++; report.AppendLine("   LỖI: ba đoạn ECHO trùng với tổ hợp khác"); }
                report.AppendLine("   ECHO Hồi 04: " + string.Join(" / ", System.Array.ConvertAll(echoes, x => string.IsNullOrEmpty(x.Line) ? "(im lặng)" : x.Speaker)));

                // H3-15: cuộn ghi chép chỉ hiện ở hiện tại khi Lựa chọn 03 là nhánh A.
                bool scroll = Get("binary_choice_3_done") && !Get("binary_choice_3_branchB");
                report.AppendLine($"   Cuộn ghi chép ở Cửa Tây hiện tại: {(scroll ? "có" : "không")}");
            }

            // Trường hợp chưa chọn gì: phải hiện 'Chưa ghi nhận' cho cả 3 dòng, không lỗi.
            var none = RETURN72.UI.Act4MemorialEpilogue.BuildChoiceLines(_ => false);
            foreach (var l in none)
            {
                if (!l.Contains("Chưa ghi nhận")) { failures++; report.AppendLine("LỖI: chưa chọn mà không hiện 'Chưa ghi nhận': " + l); }
            }

            // Hồi 01–03: mọi nextNodeId / lựa chọn phải trỏ tới node có thật; mỗi đồ thị có node mở đầu.
            var graphs = new[]
            {
                RETURN72.World.Act1CuaDongStory.BuildTinBriefing(),
                RETURN72.World.Act1CuaDongStory.BuildLineDialogue(),
                RETURN72.World.Act1CuaDongStory.BuildBoDoi2Dialogue(),
                RETURN72.World.Act1CuaDongStory.BuildTinWounded(),
                RETURN72.World.Act1CuaDongStory.BuildMp01Echo("Act1_CuaDong"),
                RETURN72.World.Act2ThachHanStory.BuildBenDialogue(),
                RETURN72.World.Act2ThachHanStory.BuildGuideDialogue(),
                RETURN72.World.Act2ThachHanStory.BuildBlackoutStart(),
                RETURN72.World.Act2ThachHanStory.BuildBlackoutFound(),
                RETURN72.World.Act2ThachHanStory.BuildNurseDialogue(),
                RETURN72.World.Act2ThachHanStory.BuildSignalRoomDialogue(),
                RETURN72.World.Act2ThachHanStory.BuildCommanderDialogue(),
                RETURN72.World.Act2ThachHanStory.BuildMp03EchoTin(),
                RETURN72.World.Act2ThachHanStory.BuildToanIntro(),
                RETURN72.World.Act3GocDongBacStory.BuildMontageLine("tatnuoc"),
                RETURN72.World.Act3GocDongBacStory.BuildMontageLine("giaco"),
                RETURN72.World.Act3GocDongBacStory.BuildMontageLine("chialuong"),
                RETURN72.World.Act3GocDongBacStory.BuildMontageLine("thaychot"),
                RETURN72.World.Act3GocDongBacStory.BuildToanDialogue(),
                RETURN72.World.Act3GocDongBacStory.BuildNghiemDialogue(),
                RETURN72.World.Act3GocDongBacStory.BuildCommanderDialogue(),
                RETURN72.World.Act3GocDongBacStory.BuildTinAct3Dialogue(),
                RETURN72.World.Act3GocDongBacStory.BuildDuyenDialogue(),
            };
            report.AppendLine();
            foreach (var g in graphs)
            {
                int bad = 0;
                if (g.FindNode(g.entryNodeId) == null) { bad++; report.AppendLine($"LỖI {g.dialogueId}: thiếu node mở đầu {g.entryNodeId}"); }
                foreach (var n in g.nodes)
                {
                    if (!string.IsNullOrEmpty(n.nextNodeId) && g.FindNode(n.nextNodeId) == null) { bad++; report.AppendLine($"LỖI {g.dialogueId}: {n.nodeId} → {n.nextNodeId} không tồn tại"); }
                    foreach (var c in n.choices)
                        if (!string.IsNullOrEmpty(c.nextNodeId) && g.FindNode(c.nextNodeId) == null) { bad++; report.AppendLine($"LỖI {g.dialogueId}: lựa chọn '{c.choiceLabel}' → {c.nextNodeId} không tồn tại"); }
                }
                failures += bad;
                report.AppendLine($"Thoại {g.dialogueId}: {g.nodes.Count} node, {(bad == 0 ? "liên kết đủ" : bad + " lỗi")}");
            }

            // H1-17 / H2-18 / H3-19: đi hết mọi nhánh của các đoạn có lựa chọn (mô phỏng DialogueManager, không đụng save thật).
            report.AppendLine();
            failures += CheckBranches(report, "Hồi 01 · Lựa chọn 01", RETURN72.World.Act1CuaDongStory.BuildLineDialogue(),
                new[] { RETURN72.World.Act1CuaDongStory.FlagBriefed }, null,
                new[] { "binary_choice_1_done", RETURN72.World.Act1CuaDongStory.FlagWire, RETURN72.World.Act1CuaDongStory.FlagCombat });
            failures += CheckBranches(report, "Hồi 02 · Lựa chọn 02", RETURN72.World.Act2ThachHanStory.BuildCommanderDialogue(),
                new[] { RETURN72.World.Act2ThachHanStory.FlagMedicine }, null,
                new[] { "binary_choice_2_done", RETURN72.World.Act2ThachHanStory.FlagCanteen });
            failures += CheckBranches(report, "Hồi 03 · Lựa chọn 03 (có Tín)", RETURN72.World.Act3GocDongBacStory.BuildCommanderDialogue(),
                new[] { RETURN72.World.Act3GocDongBacStory.FlagHold, RETURN72.World.Act3GocDongBacStory.FlagTinPresent }, "k8",
                new[] { "binary_choice_3_done" });
            failures += CheckBranches(report, "Hồi 03 · Lựa chọn 03 (vắng Tín)", RETURN72.World.Act3GocDongBacStory.BuildCommanderDialogue(),
                new[] { RETURN72.World.Act3GocDongBacStory.FlagHold }, "!k8",
                new[] { "binary_choice_3_done" });
            failures += CheckBranches(report, "Hồi 02 · Bến đò → qua sông", RETURN72.World.Act2ThachHanStory.BuildBenDialogue(),
                new[] { RETURN72.World.Act2ThachHanStory.FlagBenBriefed, RETURN72.World.Act2ThachHanStory.FlagParcels }, null,
                new[] { RETURN72.World.Act2ThachHanStory.FlagFlare, RETURN72.World.Act2ThachHanStory.FlagCrossing });
            failures += CheckBranches(report, "Hồi 01 · Tín giao lệnh", RETURN72.World.Act1CuaDongStory.BuildTinBriefing(),
                new string[0], null, new[] { RETURN72.World.Act1CuaDongStory.FlagBriefed });

            report.Insert(0, failures == 0
                ? "[RETURN72 Test] 8 tổ hợp ký ức: ĐẠT (8/8 khác nhau, không thiếu dòng)\n\n"
                : $"[RETURN72 Test] 8 tổ hợp ký ức: LỖI {failures}\n\n");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/choice_combo_test.txt", report.ToString(), Encoding.UTF8);
            Debug.Log(report.ToString());

            if (Application.isBatchMode) EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
