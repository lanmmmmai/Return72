using RETURN72.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Menu RETURN72 > Kiểm tra Thành cổ: chạy scene GB_Walls_Prototype ở chế độ kiểm tra (bỏ intro, camera bay)
    /// hoặc chạy bình thường. Cờ kiểm tra chỉ sống trong phiên Editor và tự tắt khi dừng Play.
    /// </summary>
    [InitializeOnLoad]
    public static class CitadelCheckMenu
    {
        private const string ScenePath = "Assets/_RETURN72/Scenes/GB_Walls_Prototype.unity";
        private const string Root = "RETURN72/Kiểm tra Thành cổ/";

        static CitadelCheckMenu()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.SetBool(CitadelCheckMode.SessionKey, false);
                }
            };
        }

        // Phím tắt: Cmd+Shift+K (macOS) / Ctrl+Shift+K (Windows)
        [MenuItem(Root + "Chạy kiểm tra (bỏ intro, camera bay) %#k", false, 1)]
        private static void RunCheck() => Run(true);

        [MenuItem(Root + "Chạy bình thường (có intro + đăng nhập)", false, 2)]
        private static void RunNormal() => Run(false);

        [MenuItem(Root + "Chạy kiểm tra (bỏ intro, camera bay) %#k", true)]
        [MenuItem(Root + "Chạy bình thường (có intro + đăng nhập)", true)]
        private static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Root + "Xem trước phần thành bổ sung (Edit mode)", false, 20)]
        private static void PreviewInEditMode()
        {
            if (!OpenTargetScene()) return;
            var placer = Object.FindAnyObjectByType<CitadelModelPlacer>();
            if (placer == null)
            {
                EditorUtility.DisplayDialog("Kiểm tra Thành cổ", "Không tìm thấy CitadelModelPlacer trong scene.", "OK");
                return;
            }
            var builder = placer.GetComponent<CitadelCompletionBuilder>();
            if (builder == null) builder = Undo.AddComponent<CitadelCompletionBuilder>(placer.gameObject);
            builder.Build();
            var root = GameObject.Find(CitadelCompletionBuilder.RootName);
            if (root != null) Selection.activeGameObject = root;
            Debug.Log("[CitadelCheck] Đã dựng bản xem trước trong Edit mode. Vật liệu gốc chỉ khớp nếu model đã có sẵn trong scene; khi Play sẽ dựng lại.");
        }

        [MenuItem(Root + "Xóa bản xem trước", false, 21)]
        private static void ClearPreview()
        {
            var root = GameObject.Find(CitadelCompletionBuilder.RootName);
            if (root != null)
            {
                var scene = root.scene;
                Undo.DestroyObjectImmediate(root);
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        private static void Run(bool check)
        {
            if (!OpenTargetScene()) return;
            SessionState.SetBool(CitadelCheckMode.SessionKey, check);
            EditorApplication.EnterPlaymode();
        }

        private static bool OpenTargetScene()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path == ScenePath) return true;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return true;
        }
    }
}
