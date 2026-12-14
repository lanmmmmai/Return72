using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RETURN72.UI
{
    /// <summary>
    /// Gửi câu hỏi "Hỏi Saly" tới hàm Supabase saly-ask (máy chủ giữ key DeepSeek, game không chứa key nào bí mật).
    /// Mất mạng / máy chủ lỗi: trả lời ngoại tuyến bằng bộ tư liệu đóng gói sẵn (Resources/Saly/saly_knowledge.json).
    /// </summary>
    public static class SalyAskClient
    {
        public const string NoInfo = "Saly chưa có tư liệu về điều này. Bạn thử hỏi về 81 ngày đêm Thành cổ, sông Thạch Hãn, các kỷ vật hay các hồi trong trò chơi nhé.";

        [Serializable] public class Turn { public string q; public string a; }
        [Serializable] private class Req { public string question; public int act; public string era; public string npc; public Turn[] history; }
        [Serializable] public class Reply { public string answer; public string[] sources; public int remaining = -1; public string mode; public string error; public string speaker; }
        [Serializable] private class Persona { public string id, name, npc_ids; public bool approved; }
        [Serializable] private class PFile { public Persona[] personas; }

        private static Dictionary<string, string> personaNames;

        /// <summary>Hướng 3: tên nhân vật nếu NPC này có hồ sơ "Hỏi chuyện" đã duyệt, ngược lại null.</summary>
        public static string PersonaName(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            if (personaNames == null)
            {
                personaNames = new Dictionary<string, string>();
                var ta = Resources.Load<TextAsset>("Saly/npc_personas");
                try
                {
                    var f = ta != null ? JsonUtility.FromJson<PFile>(ta.text) : null;
                    if (f?.personas != null)
                        foreach (var p in f.personas)
                            if (p.approved)
                                foreach (var id in (p.npc_ids ?? "").Split(','))
                                    if (id.Trim().Length > 0) personaNames[id.Trim()] = p.name;
                }
                catch { }
            }
            return personaNames.TryGetValue(npcId, out var n) ? n : null;
        }

        /// <summary>Câu nhân vật nói khi không có mạng / máy chủ lỗi (giống npcMock phía máy chủ).</summary>
        public static string NpcOffline(string name) => $"({name} lặng im một lúc.) Giờ chưa phải lúc nói nhiều. Làm xong việc đã, cậu ạ.";

        [Serializable] private class KItem { public string id, kind, title, keywords, text, source; public bool approved; }
        [Serializable] private class KFile { public KItem[] items; }

        /// <summary>Địa chỉ hàm. Có thể đổi khi chạy thử: -r72salyurl http://127.0.0.1:8799/saly-ask</summary>
        public static string Endpoint
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-r72salyurl") return args[i + 1];
                return RETURN72.Auth.Return72SupabaseClient.SupabaseUrl + "/functions/v1/saly-ask";
            }
        }

        public static IEnumerator Ask(string question, int act, string era, List<Turn> history, Action<Reply> done, string npcId = null)
        {
            var body = new Req { question = question, act = act, era = era, npc = npcId ?? "", history = history?.ToArray() ?? new Turn[0] };
            using (var req = new UnityWebRequest(Endpoint, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("apikey", RETURN72.Auth.Return72SupabaseClient.SupabasePublishableKey);
                string tok = RETURN72.Auth.Return72SupabaseClient.CurrentAccessToken;
                if (!string.IsNullOrEmpty(tok)) req.SetRequestHeader("Authorization", "Bearer " + tok);
                req.timeout = 30;
                yield return req.SendWebRequest();

                Reply r = null;
                if (req.result == UnityWebRequest.Result.Success)
                {
                    try { r = JsonUtility.FromJson<Reply>(req.downloadHandler.text); } catch { r = null; }
                }
                else
                {
                    Debug.LogWarning($"[RETURN72] Hỏi Saly: máy chủ không trả lời ({req.responseCode} {req.error}) → dùng tư liệu ngoại tuyến");
                }
                if (r == null || string.IsNullOrEmpty(r.answer))
                {
                    string nm = PersonaName(npcId);
                    r = nm != null ? new Reply { answer = NpcOffline(nm), sources = new string[0], mode = "offline", speaker = nm } : AnswerOffline(question);
                }
                done?.Invoke(r);
            }
        }

        // ------------------------------------------------------------------ ngoại tuyến
        private static KItem[] local;

        public static Reply AnswerOffline(string question)
        {
            if (local == null)
            {
                var ta = Resources.Load<TextAsset>("Saly/saly_knowledge");
                try { local = ta != null ? (JsonUtility.FromJson<KFile>(ta.text)?.items ?? new KItem[0]) : new KItem[0]; }
                catch { local = new KItem[0]; }
            }
            string qn = " " + Norm(question) + " ";
            var qt = new HashSet<string>(Tokens(question));
            KItem best = null; int bestS = 0;
            foreach (var it in local)
            {
                if (!it.approved) continue;
                int s = 0;
                foreach (var ph in (it.keywords ?? "").Split(','))
                {
                    string p = Norm(ph);
                    if (p.Length >= 2 && qn.Contains(" " + p + " ")) s += p.Contains(" ") ? 8 : 5;
                }
                var tt = new HashSet<string>(Tokens(it.title));
                var bt = new HashSet<string>(Tokens(it.text));
                foreach (var w in qt) { if (tt.Contains(w)) s += 2; if (bt.Contains(w)) s += 1; }
                if (s > bestS) { bestS = s; best = it; }
            }
            if (best == null || bestS < 3)
                return new Reply { answer = NoInfo, sources = new string[0], mode = "offline" };
            return new Reply { answer = best.text, sources = new[] { best.title }, mode = "offline" };
        }

        private const string Accented = "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ";
        private const string Plain    = "aaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyyd";
        private static readonly HashSet<string> Stop = new HashSet<string>((
            "la cua va co cho voi thi ma nhung cac mot nay do kia gi nao sao the nhu bao nhieu " +
            "ve o tai trong tren duoi khong chua da duoc bi den tu ra vao hay hoac neu khi luc ban minh toi em anh chi " +
            "saly oi a nhe nha vay roi cung lam di").Split(' '));

        /// <summary>Chữ thường, bỏ dấu tiếng Việt, bỏ ký tự lạ — giống hàm norm() phía máy chủ.</summary>
        public static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char c0 in s.ToLowerInvariant())
            {
                char c = c0;
                if (c >= '\u0300' && c <= '\u036f') continue;   // dấu tổ hợp (chữ gõ dạng tách dấu)
                int k = Accented.IndexOf(c);
                if (k >= 0) c = Plain[k];
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '/';
                if (ok) { sb.Append(c); space = false; }
                else if (!space && sb.Length > 0) { sb.Append(' '); space = true; }
            }
            return sb.ToString().Trim();
        }

        private static IEnumerable<string> Tokens(string s)
        {
            foreach (var w in Norm(s).Split(' '))
                if (w.Length >= 2 && !Stop.Contains(w)) yield return w;
        }
    }
}
