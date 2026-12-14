using System.Collections.Generic;
using System.IO;
using System.Text;
using RETURN72.Characters;
using UnityEditor;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Kiểm tra toàn game (phần cần Unity): mọi đồ thị thoại Hồi 01–04 không có node treo / trỏ sai,
    /// mọi câu có người nói và mọi câu Hải chọn đều có file giọng (giọng tạm hoặc thu thật).
    /// Chạy: -executeMethod RETURN72.EditorTools.Return72FullGameAudit.Run → Logs/audit_dialogue.txt
    /// Phần tĩnh (nhiệm vụ, model, video) ở Tools/Audit/static_audit.py.
    /// </summary>
    public static class Return72FullGameAudit
    {
        [MenuItem("RETURN72/Kiểm tra toàn game (thoại & giọng)")]
        public static void Run()
        {
            var sb = new StringBuilder();
            int bad = 0, lines = 0, voiced = 0, missingVoice = 0;
            var seenGraph = new HashSet<string>();
            var seenKey = new HashSet<string>();
            foreach (var g in Return72VoiceManifest.AllGraphs())
            {
                if (g == null) { bad++; sb.AppendLine("LỖI: đồ thị null"); continue; }
                string gid = string.IsNullOrEmpty(g.dialogueId) ? "(không tên)" : g.dialogueId;
                bool firstTime = seenGraph.Add(gid + "|" + g.nodes.Count + "|" + (g.nodes.Count > 0 ? g.nodes[0].subtitleText : ""));
                if (!firstTime) continue;
                if (g.FindNode(g.entryNodeId) == null) { bad++; sb.AppendLine($"LỖI {gid}: node mở đầu '{g.entryNodeId}' không có"); }
                var ids = new HashSet<string>();
                foreach (var n in g.nodes)
                {
                    if (!ids.Add(n.nodeId)) { bad++; sb.AppendLine($"LỖI {gid}: trùng node '{n.nodeId}'"); }
                    if (!string.IsNullOrEmpty(n.nextNodeId) && g.FindNode(n.nextNodeId) == null) { bad++; sb.AppendLine($"LỖI {gid}/{n.nodeId}: next '{n.nextNodeId}' không có"); }
                    if (n.choices != null)
                        foreach (var c in n.choices)
                        {
                            if (!string.IsNullOrEmpty(c.nextNodeId) && g.FindNode(c.nextNodeId) == null) { bad++; sb.AppendLine($"LỖI {gid}/{n.nodeId}: lựa chọn '{c.choiceLabel}' trỏ '{c.nextNodeId}' không có"); }
                            if (string.IsNullOrWhiteSpace(c.choiceLabel)) continue;
                            if (!seenKey.Add(Return72VoiceKey.For(c.choiceLabel))) continue;
                            voiced++;
                            if (Return72VoiceKey.Load(c.choiceLabel) == null) { missingVoice++; sb.AppendLine($"THIẾU GIỌNG Hải ({gid}): {c.choiceLabel}"); }
                        }
                    if (string.IsNullOrWhiteSpace(n.subtitleText)) continue;
                    lines++;
                    if (!Return72VoiceKey.IsVoiced(n.speakerName) || string.IsNullOrWhiteSpace(Return72VoiceKey.SpokenText(n.subtitleText))) continue;
                    if (!seenKey.Add(Return72VoiceKey.For(n.subtitleText))) continue;
                    voiced++;
                    if (Return72VoiceKey.Load(n.subtitleText) == null) { missingVoice++; sb.AppendLine($"THIẾU GIỌNG {n.speakerName} ({gid}): {n.subtitleText}"); }
                }
            }
            var head = $"[RETURN72 Audit] Thoại: {seenGraph.Count} đồ thị, {lines} dòng, {bad} lỗi liên kết. Giọng: {voiced - missingVoice}/{voiced} câu có file, thiếu {missingVoice}.";
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/audit_dialogue.txt", head + "\n" + sb, new UTF8Encoding(false));
            Debug.Log(head);
            if (Application.isBatchMode && (bad > 0)) EditorApplication.Exit(1);
        }
    }
}
