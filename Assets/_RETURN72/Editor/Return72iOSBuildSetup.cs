using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Cấu hình tự động 1-click toàn bộ Player Settings cho iPhone 15 Plus (iOS, Landscape, ARM64, Metal)
    /// để build trực tiếp ra Xcode và cài qua dây USB-C.
    /// </summary>
    public static class Return72iOSBuildSetup
    {
        private const string MainScenePath = "Assets/_RETURN72/Scenes/GB_Walls_Prototype.unity";
        public const string AppIconAssetPath = "Assets/_RETURN72/Art/UI/RETURN72_AppIcon_1024.png";

        public static void ApplyReturn72AppIcon()
        {
            var importer = AssetImporter.GetAtPath(AppIconAssetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; dirty = true; }
                if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (importer.alphaSource != TextureImporterAlphaSource.None) { importer.alphaSource = TextureImporterAlphaSource.None; dirty = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (importer.maxTextureSize < 1024) { importer.maxTextureSize = 1024; dirty = true; }
                if (dirty) importer.SaveAndReimport();
            }

            var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconAssetPath);
            if (iconTex == null)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconAssetPath);
            }
            if (iconTex == null)
            {
                Debug.LogWarning($"[RETURN72 iOS] Không tìm thấy icon tại {AppIconAssetPath}");
                return;
            }

            // Đặt làm Default Icon (mọi nền tảng)
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);

            // Đặt cho toàn bộ các nhóm Icon iOS (Application, Settings, Notification, Spotlight, Store)
            var iosTarget = UnityEditor.Build.NamedBuildTarget.iOS;
            foreach (IconKind kind in new[] { IconKind.Application, IconKind.Settings, IconKind.Notification, IconKind.Spotlight, IconKind.Store })
            {
                int[] sizes = PlayerSettings.GetIconSizes(iosTarget, kind);
                if (sizes != null && sizes.Length > 0)
                {
                    var icons = new Texture2D[sizes.Length];
                    for (int i = 0; i < icons.Length; i++) icons[i] = iconTex;
                    PlayerSettings.SetIcons(iosTarget, icons, kind);
                }
            }
            Debug.Log("[RETURN72 iOS] Đã đặt App Icon thành RETURN72_AppIcon_1024.png cho Default & toàn bộ kích thước iOS.");
        }

        [MenuItem("RETURN72/iOS/1. Cấu hình chuẩn cho iPhone 15 Plus (Landscape)")]
        public static void ConfigureForiPhone15Plus()
        {
            ApplyReturn72AppIcon();
            Return72MobileGraphicsValidator.EnsureMobileGraphicsAssets(silent: false);
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "RETURN72";
            PlayerSettings.productName = "RETURN 72";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.return72.quangtri");
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.iOS.buildNumber = "1";

            // Khóa màn hình chiều ngang (Landscape) cho game điện thoại
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Tối ưu chuẩn cho iPhone 15 Plus (chip A16 Bionic, iOS 17/18)
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.iOS, 1); // ARM64
            PlayerSettings.iOS.hideHomeButton = true;
            PlayerSettings.iOS.statusBarStyle = iOSStatusBarStyle.LightContent;
            PlayerSettings.statusBarHidden = true;

            // Đảm bảo Scene chính nằm đầu tiên trong Build Settings
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };
            EditorBuildSettings.scenes = scenes.ToArray();

            AssetDatabase.SaveAssets();
            Debug.Log("[RETURN72 iOS] Đã cấu hình xong Player Settings chuẩn iPhone 15 Plus (Landscape, ARM64, com.return72.quangtri).");

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                bool switchNow = EditorUtility.DisplayDialog(
                    "RETURN 72 - iPhone 15 Plus",
                    "Đã cấu hình chuẩn iPhone 15 Plus (Landscape, ARM64, com.return72.quangtri).\n\nBạn có muốn chuyển nền tảng Build sang iOS ngay bây giờ không?",
                    "Chuyển sang iOS",
                    "Để sau"
                );
                if (switchNow)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
                }
            }
            else
            {
                EditorUtility.DisplayDialog(
                    "RETURN 72 - iPhone 15 Plus",
                    "Đã cấu hình chuẩn iPhone 15 Plus thành công!\n\nTiếp theo chọn: File -> Build Profiles -> iOS -> Build (xuất ra thư mục Xcode rồi mở bằng Xcode để chạy qua dây USB-C).",
                    "OK"
                );
            }
        }
    }
}
