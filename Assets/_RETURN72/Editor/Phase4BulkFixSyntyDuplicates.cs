using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RETURN72.EditorTools
{
    // Sửa hàng loạt lỗi Odin "Duplicate Components" và "Missing Script" trong Assets/SyntyStudios.
    // Với mỗi GameObject: xóa component Missing Script, rồi giữ lại 1 component mỗi loại (Transform bỏ qua).
    // Chạy từ menu: RETURN72 > Phase 4 > Bulk Fix SyntyStudios Duplicates
    public static class Phase4BulkFixSyntyDuplicates
    {
        const string Root = "Assets/SyntyStudios";
        const string ReturnScene = "Assets/_RETURN72/Scenes/GB_Walls_Prototype.unity";

        [MenuItem("RETURN72/Phase 4/Bulk Fix SyntyStudios Duplicates")]
        public static void Run()
        {
            bool ok = EditorUtility.DisplayDialog(
                "Sửa hàng loạt SyntyStudios",
                "Sẽ xóa component trùng và component Missing Script trong " + Root + " (prefab và scene Demo).\n\nBạn đã sao lưu thư mục chưa?",
                "Chạy", "Hủy");
            if (!ok) return;

            int removedTotal = 0, prefabsChanged = 0, scenesChanged = 0;

            try
            {
                var prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { Root });
                for (int i = 0; i < prefabGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                    EditorUtility.DisplayProgressBar("Sửa SyntyStudios", "Prefab " + (i + 1) + "/" + prefabGuids.Length, (float)i / prefabGuids.Length);

                    GameObject root = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        int n = FixHierarchy(root);
                        if (n > 0)
                        {
                            PrefabUtility.SaveAsPrefabAsset(root, path);
                            prefabsChanged++;
                            removedTotal += n;
                        }
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(root);
                    }
                }

                EditorSceneManager.SaveOpenScenes();
                var sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { Root });
                for (int i = 0; i < sceneGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(sceneGuids[i]);
                    EditorUtility.DisplayProgressBar("Sửa SyntyStudios", "Scene " + (i + 1) + "/" + sceneGuids.Length, (float)i / sceneGuids.Length);

                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    int n = 0;
                    foreach (var go in scene.GetRootGameObjects())
                        n += FixHierarchy(go);
                    if (n > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                        scenesChanged++;
                        removedTotal += n;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                if (System.IO.File.Exists(ReturnScene))
                    EditorSceneManager.OpenScene(ReturnScene, OpenSceneMode.Single);
            }

            Debug.Log("[Phase4BulkFix] Đã xóa " + removedTotal + " component. Prefab đổi: " + prefabsChanged + ", scene đổi: " + scenesChanged + ".");
        }

        static int FixHierarchy(GameObject root)
        {
            int count = 0;
            var objects = root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject).ToArray();
            foreach (var go in objects)
            {
                count += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);

                var groups = go.GetComponents<Component>()
                    .Where(c => c != null && !(c is Transform))
                    .GroupBy(c => c.GetType());
                foreach (var g in groups)
                {
                    foreach (var extra in g.Skip(1).ToArray())
                    {
                        Object.DestroyImmediate(extra, true);
                        count++;
                    }
                }
            }
            return count;
        }
    }
}
