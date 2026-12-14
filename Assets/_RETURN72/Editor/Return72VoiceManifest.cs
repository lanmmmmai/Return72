using System.Collections.Generic;
using System.IO;
using System.Text;
using RETURN72.Characters;
using UnityEditor;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Xuất danh sách mọi câu thoại có người nói của Hồi 01–04 ra Logs/voice_manifest.tsv (mã|người nói|câu đọc)
    /// để Tools/Voice/make_temp_voices.py tạo GIỌNG TẠM bằng giọng tiếng Việt "Linh" của macOS.
    /// Mã = Return72VoiceKey.For(câu) — DialogueManager dùng đúng mã này để tìm file trong Resources/RETURN72Voice.
    /// Chạy: menu RETURN72 → Xuất danh sách giọng tạm, hoặc -executeMethod RETURN72.EditorTools.Return72VoiceManifest.Export
    /// </summary>
    public static class Return72VoiceManifest
    {
        [MenuItem("RETURN72/Xuất danh sách giọng tạm")]
        public static void Export()
        {
            var graphs = AllGraphs();
            WriteManifest(graphs);
        }

        /// <summary>Mọi đồ thị thoại của Hồi 01–04 (đủ mọi nhánh ECHO Hồi 04). Dùng chung cho xuất giọng và kiểm tra toàn game.</summary>
        public static List<DialogueGraphSO> AllGraphs()
        {
            var graphs = new List<DialogueGraphSO>
            {
                World.Act1CuaDongStory.BuildTinBriefing(), World.Act1CuaDongStory.BuildLineDialogue(),
                World.Act1CuaDongStory.BuildBoDoi2Dialogue(), World.Act1CuaDongStory.BuildTinWounded(),
                World.Act1CuaDongStory.BuildMp01Echo("x"),
                World.Act2ThachHanStory.BuildBenDialogue(), World.Act2ThachHanStory.BuildGuideDialogue(),
                World.Act2ThachHanStory.BuildBlackoutStart(), World.Act2ThachHanStory.BuildBlackoutFound(),
                World.Act2ThachHanStory.BuildNurseDialogue(), World.Act2ThachHanStory.BuildSignalRoomDialogue(),
                World.Act2ThachHanStory.BuildCommanderDialogue(), World.Act2ThachHanStory.BuildMp03EchoTin(),
                World.Act2ThachHanStory.BuildToanIntro(),
                World.Act3GocDongBacStory.BuildMontageLine("tatnuoc"), World.Act3GocDongBacStory.BuildMontageLine("giaco"),
                World.Act3GocDongBacStory.BuildMontageLine("chialuong"), World.Act3GocDongBacStory.BuildMontageLine("thaychot"),
                World.Act3GocDongBacStory.BuildToanDialogue(), World.Act3GocDongBacStory.BuildNghiemDialogue(),
                World.Act3GocDongBacStory.BuildCommanderDialogue(), World.Act3GocDongBacStory.BuildTinAct3Dialogue(),
                World.Act3GocDongBacStory.BuildDuyenDialogue(),
            };
            // Hồi 04: đủ mọi nhánh của ba đoạn ECHO.
            for (int combo = 0; combo < 8; combo++)
            {
                int c = combo;
                bool Get(string k) => k.EndsWith("_done") ||
                    (k == "binary_choice_1_branchB" && (c & 1) != 0) ||
                    (k == "binary_choice_2_branchB" && (c & 2) != 0) ||
                    (k == "binary_choice_3_branchB" && (c & 4) != 0);
                var echoes = World.Act4CuaTayEchoes.Build(Get);
                for (int i = 0; i < echoes.Length; i++) graphs.Add(World.Act4CuaTayEchoes.ToGraph(echoes[i], i));
            }
            return graphs;
        }

        private static void WriteManifest(List<DialogueGraphSO> graphs)
        {

            var seen = new HashSet<string>();
            var sb = new StringBuilder();
            int count = 0;
            foreach (var g in graphs)
            {
                foreach (var n in g.nodes)
                {
                    // Lựa chọn của người chơi: Hải đọc câu trên nút (Lock 01).
                    foreach (var c in n.choices)
                    {
                        string ck = Return72VoiceKey.For(c.choiceLabel);
                        if (string.IsNullOrWhiteSpace(c.choiceLabel) || !seen.Add(ck)) continue;
                        sb.Append(ck).Append('|').Append(Return72VoiceKey.HaiSpeaker).Append('|').Append(Return72VoiceKey.SpokenText(c.choiceLabel).Replace("|", "/")).Append('\n');
                        count++;
                    }
                    string spoken = Return72VoiceKey.SpokenText(n.subtitleText);
                    if (!Return72VoiceKey.IsVoiced(n.speakerName) || string.IsNullOrWhiteSpace(spoken)) continue;
                    string key = Return72VoiceKey.For(n.subtitleText);
                    if (!seen.Add(key)) continue;
                    sb.Append(key).Append('|').Append(n.speakerName.Replace("|", "/")).Append('|').Append(spoken.Replace("|", "/")).Append('\n');
                    count++;
                }
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/voice_manifest.tsv", sb.ToString(), new UTF8Encoding(false));
            Debug.Log($"[RETURN72 Voice] Đã xuất {count} câu ra Logs/voice_manifest.tsv");
        }
    }
}
