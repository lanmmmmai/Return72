using System;
using System.IO;
using UnityEngine;

namespace RETURN72
{
    /// <summary>
    /// Đường dẫn tới file .glb lúc chạy.
    /// - Trong Editor: Assets/_RETURN72/Art/Models (thư mục gốc của model).
    /// - Trên máy thật (iOS/Android/macOS build): StreamingAssets/RETURN72Models,
    ///   do Editor/Return72ModelBuildCopier tự chép vào khi build rồi xóa sau khi build xong.
    /// </summary>
    public static class Return72ModelPaths
    {
        public const string DefaultModelFolder = "_RETURN72/Art/Models";
        public const string StreamingFolder = "RETURN72Models";

        /// <summary>Trả về đường dẫn đầy đủ của model. modelFolder tính từ thư mục Assets (vd "_RETURN72/Art/Models").</summary>
        public static string Resolve(string modelFolder, string fileName)
        {
            string editorPath = Path.Combine(Application.dataPath, modelFolder ?? DefaultModelFolder, fileName);
#if UNITY_EDITOR
            return editorPath;
#else
            string streamingPath = Path.Combine(Application.streamingAssetsPath, StreamingFolder, fileName);
            // Bản build desktop có thể vẫn còn file cạnh dataPath; ưu tiên StreamingAssets
            if (IsUrl(streamingPath) || File.Exists(streamingPath)) return streamingPath;
            return editorPath;
#endif
        }

        public static string Resolve(string fileName) => Resolve(DefaultModelFolder, fileName);

        /// <summary>Android để StreamingAssets trong file .apk (jar:file://...), không kiểm tra File.Exists được.</summary>
        public static bool Exists(string path) => IsUrl(path) || File.Exists(path);

        /// <summary>Chuyển đường dẫn thành URI cho glTFast (giữ nguyên nếu đã là URL).</summary>
        public static string ToUri(string path) => IsUrl(path) ? path : new Uri(path).AbsoluteUri;

        private static bool IsUrl(string path) => path != null && path.Contains("://");
    }
}
