using RETURN72.Player;
using RETURN72.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RETURN72.EditorTools
{
    [InitializeOnLoad]
    public static class Phase4ModelPlacerMenu
    {
        static Phase4ModelPlacerMenu()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void AutoHealSceneIfMissingPrefabs()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var placer = Object.FindAnyObjectByType<CitadelModelPlacer>();
            if (placer == null) return;

            var spawned = placer.transform.Find("_SpawnedModels");
            bool needsRebuild = spawned == null;
            bool hasMonument = false;
            bool hasMuseum = false;
            bool hasRedBrick = false;
            if (spawned != null)
            {
                foreach (Transform child in spawned)
                {
                    if (child != null && child.name.IndexOf("daituongniem", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hasMonument = true;
                    }
                    if (child != null && child.name.IndexOf("baotang_thanhco", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hasMuseum = true;
                    }
                    if (child != null && child.name.IndexOf("san_gachdo", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hasRedBrick = true;
                    }
                    if (child == null || child.name.Contains("Missing Prefab") || child.GetComponentsInChildren<Renderer>(true).Length == 0)
                    {
                        needsRebuild = true;
                        break;
                    }
                    for (int i = 0; i < child.childCount; i++)
                    {
                        var sub = child.GetChild(i);
                        if (sub != null && (sub.name.Contains("Missing Prefab") || PrefabUtility.IsPrefabAssetMissing(sub.gameObject)))
                        {
                            needsRebuild = true;
                            break;
                        }
                    }
                    if (needsRebuild) break;
                }

                if (!hasMonument || !hasMuseum || !hasRedBrick || spawned.childCount < 85)
                {
                    needsRebuild = true;
                }
            }

            if (needsRebuild)
            {
                AssetDatabase.Refresh();
                SetupCitadelTour();
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            // Khi người dùng nhấn nút Play, tự động mở tab Game theo CHIỀU NGANG (16:9 Landscape) để thấy trọn vẹn cảnh & UI
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                var gameViewType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
                if (gameViewType != null)
                {
                    EditorApplication.delayCall += () =>
                    {
                        var gw = EditorWindow.GetWindow(gameViewType, false, "Game", true);
                        if (gw != null)
                        {
                            // Nếu cửa sổ Game đang là dạng dọc hoặc quá to so với màn hình điện thoại ngang, chỉnh về khung điện thoại ngang gọn đẹp (960x500)
                            Rect r = gw.position;
                            if (r.width < r.height || r.width < 760f || r.height > 620f)
                            {
                                float targetW = 960f;
                                float targetH = 500f;
                                gw.position = new Rect(Mathf.Max(60f, r.x), Mathf.Max(60f, r.y), targetW, targetH);
                            }
                            gw.Focus();
                        }
                    };
                }
            }
        }
        [MenuItem("RETURN72/Mobile HUD/Bật thử Màn hình Kéo Di chuyển & Chiêu thức ngay")]
        public static void PreviewMobileCombatHudInPlayMode()
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("RETURN 72 - Mobile HUD", "Hãy bấm Play trước rồi chọn menu này để vào ngay thân thể chiến sĩ 1972 kèm giao diện điều khiển!", "OK");
                return;
            }
            MemorialChamberSequence.ForceEnter1972GameplayNow();
        }

        [MenuItem("RETURN72/Kiểm tra Thành cổ/Vào thẳng Chiến trường 1972 (Nhập thân Bộ đội) %#7", false, 15)]
        public static void JumpStraightTo1972SoldierInPlayMode()
        {
            if (!Application.isPlaying)
            {
                EditorApplication.EnterPlaymode();
                EditorApplication.delayCall += () =>
                {
                    EditorApplication.delayCall += MemorialChamberSequence.ForceEnter1972GameplayNow;
                };
                return;
            }
            MemorialChamberSequence.ForceEnter1972GameplayNow();
        }

        [MenuItem("RETURN72/Phase 4/1. Setup Citadel Tour (Remove Greybox + Spawn GLBs)")]
        public static async void SetupCitadelTour()
        {
            CleanupStrayGltfObjects();

            var placer = EnsurePlacerInScene();
            placer.ResetToDefaultLayout();

            // Xóa toàn bộ Greybox khỏi scene theo yêu cầu
            var greybox = GameObject.Find("PF_Area_CuaNam");
            if (greybox != null)
            {
                Undo.DestroyObjectImmediate(greybox);
            }

            // Đặt lại vị trí nhân vật Hải và Main Camera gần cổng tham quan Thành cổ
            RepositionPlayerAndCamera();

            await placer.RebuildAllAsync();

            CleanupStrayGltfObjects();

            // Đưa góc nhìn Scene View tới đúng góc chéo như Ảnh 2 Blender
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(new Vector3(0f, 2f, -10f), Quaternion.Euler(22f, -25f, 0f), 32f);
            }

            EditorUtility.SetDirty(placer);
            EditorSceneManager.MarkSceneDirty(placer.gameObject.scene);
            EditorSceneManager.SaveScene(placer.gameObject.scene);
            Debug.Log($"[Phase4] Đã xóa Greybox và dựng mặt bằng tham quan Thành cổ (.glb) trong scene {placer.gameObject.scene.name}.");
        }

        private static void CleanupStrayGltfObjects()
        {
            while (true)
            {
                var stray = GameObject.Find("glTF-StableFramerate");
                if (stray == null) break;
                Object.DestroyImmediate(stray);
            }
        }

        [MenuItem("RETURN72/Phase 4/2. Rebuild Models From Current List")]
        public static async void RebuildCurrentModels()
        {
            var placer = EnsurePlacerInScene();
            await placer.RebuildAllAsync();
            EditorUtility.SetDirty(placer);
            EditorSceneManager.MarkSceneDirty(placer.gameObject.scene);
        }

        [MenuItem("RETURN72/Phase 4/3. Clear Spawned Models")]
        public static void ClearModels()
        {
            var placer = Object.FindAnyObjectByType<CitadelModelPlacer>();
            if (placer == null) return;
            placer.ClearSpawnedModels();
            EditorSceneManager.MarkSceneDirty(placer.gameObject.scene);
        }

        [MenuItem("RETURN72/Phase 4/Add Citadel Model Placer")]
        public static void AddPlacer()
        {
            EnsurePlacerInScene();
        }

        private static CitadelModelPlacer EnsurePlacerInScene()
        {
            var existing = Object.FindAnyObjectByType<CitadelModelPlacer>();
            if (existing != null)
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(existing.gameObject);
                existing.EnsureDefaultEntries();
                return existing;
            }

            var go = new GameObject("CitadelModels");
            var placer = go.AddComponent<CitadelModelPlacer>();
            placer.EnsureDefaultEntries();

            EditorSceneManager.MarkSceneDirty(go.scene);
            return placer;
        }

        private static void RepositionPlayerAndCamera()
        {
            // Đưa Hải đứng an toàn trên nền sân Thành cổ (tuyệt đối không đặt ở z = -20 trên mặt nước hào!)
            var player = Object.FindAnyObjectByType<PlayerController>();
            GameObject haiGo = player != null ? player.gameObject : GameObject.Find("Hai");
            if (haiGo != null)
            {
                var cc = haiGo.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                haiGo.transform.position = new Vector3(0f, 0.24f, 11.5f);
                haiGo.transform.rotation = Quaternion.identity;
                if (cc != null) cc.enabled = true;
                EditorUtility.SetDirty(haiGo.transform);
            }

            // Đặt Main Camera ở góc nhìn thấy trọn vẹn Xe khách + Cầu qua sông + Đoàn người + Cổng Thành
            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.transform.position = new Vector3(-4.5f, 7.5f, -38.5f);
            cam.transform.rotation = Quaternion.Euler(14f, 6f, 0f);
            EditorUtility.SetDirty(cam.transform);
        }
    }

    [CustomEditor(typeof(CitadelModelPlacer))]
    public class CitadelModelPlacerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Công cụ dựng nhanh trong Editor", EditorStyles.boldLabel);

            var placer = (CitadelModelPlacer)target;

            if (GUILayout.Button("1. Xóa Greybox & Dựng Mặt Bằng Tham Quan (.glb)", GUILayout.Height(30)))
            {
                Phase4ModelPlacerMenu.SetupCitadelTour();
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("2. Dựng lại theo danh sách hiện tại", GUILayout.Height(26)))
            {
                _ = placer.RebuildAllAsync();
                EditorSceneManager.MarkSceneDirty(placer.gameObject.scene);
            }

            if (GUILayout.Button("3. Xóa các Model đã sinh", GUILayout.Height(26)))
            {
                placer.ClearSpawnedModels();
                EditorSceneManager.MarkSceneDirty(placer.gameObject.scene);
            }
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Khôi phục danh sách mẫu (Reset Layout)"))
            {
                Undo.RecordObject(placer, "Reset Tour Layout");
                placer.ResetToDefaultLayout();
                EditorUtility.SetDirty(placer);
            }
        }
    }
}
