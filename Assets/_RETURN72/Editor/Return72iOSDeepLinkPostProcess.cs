using System.IO;
using RETURN72.Auth;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Tự động thêm URL Scheme "return72://" vào Info.plist của Xcode project khi build iOS,
    /// để khi người chơi bấm link xác nhận trong hộp thư (Gmail / Apple Mail) sẽ tự động nhảy thẳng về app RETURN 72!
    /// </summary>
    public class Return72iOSDeepLinkPostProcess : IPostprocessBuildWithReport
    {
        public int callbackOrder => 99;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS) return;

            string plistPath = Path.Combine(report.summary.outputPath, "Info.plist");
            if (!File.Exists(plistPath)) return;

            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);

            PlistElementDict root = plist.root;
            PlistElementArray urlTypes = root["CFBundleURLTypes"] as PlistElementArray ?? root.CreateArray("CFBundleURLTypes");

            // Kiểm tra xem đã có scheme "return72" chưa để tránh trùng lặp
            bool exists = false;
            foreach (var elem in urlTypes.values)
            {
                if (elem is PlistElementDict d && d["CFBundleURLSchemes"] is PlistElementArray schemes)
                {
                    foreach (var s in schemes.values)
                    {
                        if (s is PlistElementString str && str.value == Return72SupabaseClient.AppDeepLinkScheme)
                        {
                            exists = true;
                            break;
                        }
                    }
                }
            }

            if (!exists)
            {
                PlistElementDict urlEntry = urlTypes.AddDict();
                urlEntry.SetString("CFBundleTypeRole", "Editor");
                urlEntry.SetString("CFBundleURLName", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS));
                PlistElementArray schemes = urlEntry.CreateArray("CFBundleURLSchemes");
                schemes.AddString(Return72SupabaseClient.AppDeepLinkScheme);
            }

            plist.WriteToFile(plistPath);
            Debug.Log($"[RETURN72 iOS] Đã đăng ký Deep Link '{Return72SupabaseClient.AppDeepLinkScheme}://' vào Info.plist.");
        }
    }
}
