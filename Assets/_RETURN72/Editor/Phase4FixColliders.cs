using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Xóa MeshCollider trùng và MeshCollider thừa trên khối greybox (đã có BoxCollider),
    /// để Odin Validator không chặn Play.
    /// </summary>
    public static class Phase4FixColliders
    {
        [MenuItem("RETURN72/Phase 4/Fix Duplicate Colliders")]
        public static void Fix()
        {
            var root = GameObject.Find("PF_Area_CuaNam");
            if (root == null)
            {
                Debug.LogError("[Phase4] Không tìm thấy PF_Area_CuaNam trong scene.");
                return;
            }

            int removed = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var colliders = t.GetComponents<Collider>();
                bool hasBox = false;
                foreach (var c in colliders)
                {
                    if (c is BoxCollider && !hasBox) { hasBox = true; continue; }
                }
                int meshKept = 0;
                foreach (var c in colliders)
                {
                    if (c is MeshCollider)
                    {
                        if (hasBox || meshKept > 0)
                        {
                            Object.DestroyImmediate(c);
                            removed++;
                        }
                        else
                        {
                            meshKept++;
                        }
                    }
                    else if (c is BoxCollider)
                    {
                        // giữ BoxCollider đầu tiên, xóa các BoxCollider trùng
                        if (hasBox && t.GetComponents<BoxCollider>().Length > 1)
                        {
                            Object.DestroyImmediate(c);
                            removed++;
                            hasBox = false;
                        }
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Debug.Log($"[Phase4] Đã xóa {removed} collider trùng/thừa.");
        }
    }
}
