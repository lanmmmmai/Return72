using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace RETURN72.Characters
{
    /// <summary>
    /// Ghép câu thoại với file giọng trong Resources/RETURN72Voice. Mã file = băm FNV-1a 64 bit của phụ đề, nên
    /// sửa lời thì câu đó tự rơi về tiếng xì xào cho tới khi tạo lại giọng (Tools/Voice/make_temp_voices.py).
    /// Giọng hiện có là GIỌNG TẠM (giọng "Linh" của macOS) để thử nhịp; thay bằng giọng thu thật cùng tên file là xong.
    /// </summary>
    public static class Return72VoiceKey
    {
        public const string Folder = "RETURN72Voice/";
        public const string HaiSpeaker = "Hải";
        private static readonly Regex StageDirection = new Regex(@"\([^)]*\)", RegexOptions.Compiled);

        public static string For(string subtitle)
        {
            ulong h = 14695981039346656037UL;
            foreach (byte b in Encoding.UTF8.GetBytes(subtitle ?? ""))
            {
                h ^= b;
                h *= 1099511628211UL;
            }
            return "v_" + h.ToString("x16");
        }

        /// <summary>Phần được đọc thành tiếng: bỏ chỉ dẫn diễn xuất trong ngoặc, ví dụ "(thì thầm)".</summary>
        public static string SpokenText(string subtitle)
        {
            return StageDirection.Replace(subtitle ?? "", " ").Replace("  ", " ").Trim();
        }

        /// <summary>Dòng dẫn cảnh, tờ lệnh, lời hệ thống và nhánh im lặng thì không đọc.</summary>
        public static bool IsVoiced(string speaker)
        {
            if (string.IsNullOrWhiteSpace(speaker)) return false;
            return speaker != "Tờ lệnh" && speaker != "MP-01" && speaker != "(im lặng)";
        }

        /// <summary>Giọng tạm chỉ có một giọng nữ: hạ cao độ cho các nhân vật nam để dễ phân biệt.</summary>
        public static float PitchFor(string speaker)
        {
            // Mỗi nhân vật nam một cao độ riêng (H1-07: Bộ đội 1 và 2 nói chung cảnh phải nghe khác nhau).
            if (string.IsNullOrEmpty(speaker)) return 1f;
            if (speaker.StartsWith("Bộ đội nữ") || speaker.StartsWith("Duyên")) return 1.0f;
            if (speaker.StartsWith("Nghiêm")) return 0.96f;        // trẻ nhất
            if (speaker.StartsWith("Bộ đội 2")) return 0.94f;
            if (speaker.StartsWith("Toàn")) return 0.92f;
            if (speaker == HaiSpeaker) return 0.90f;
            if (speaker.StartsWith("Bộ đội 3")) return 0.88f;
            if (speaker.StartsWith("Tín")) return 0.86f;
            if (speaker.StartsWith("Người dẫn đường")) return 0.84f;
            if (speaker.StartsWith("Bộ đội 1")) return 0.82f;
            if (speaker.StartsWith("Người chỉ huy")) return 0.78f;
            return 0.86f;
        }

        public static AudioClip Load(string subtitle) => Resources.Load<AudioClip>(Folder + For(subtitle));
    }
}
