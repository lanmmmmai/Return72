using RETURN72.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Tạo scene thử nghiệm Phase 2: mặt đất phẳng, dốc 10–40°, bậc thang và nhân vật Hải.
    /// Chạy từ menu: RETURN72 > Phase 2 > Build Movement Test Scene.
    /// </summary>
    public static class Phase2TestSceneBuilder
    {
        private const string ScenePath = "Assets/_RETURN72/Scenes/RT_Test_Movement.unity";
        private const string InputAssetPath = "Assets/InputSystem_Actions.inputactions";

        [MenuItem("RETURN72/Phase 2/Build Movement Test Scene")]
        public static void Build()
        {
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            if (inputAsset == null)
            {
                Debug.LogError($"[Phase2] Không tìm thấy {InputAssetPath}.");
                return;
            }

            EnsureFolder("Assets/_RETURN72/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLightAndCamera();
            CreateGround();
            CreateRamps();
            CreateStairs();
            CreatePlayer(inputAsset);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[Phase2] Đã tạo scene {ScenePath}. Mở scene và nhấn Play để kiểm tra.");
        }

        private static void CreateLightAndCamera()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 3f, -7f);
            camGo.transform.rotation = Quaternion.Euler(15f, 0f, 0f);
        }

        private static void CreateGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground_Flat";
            ground.transform.localScale = new Vector3(10f, 1f, 10f);
        }

        // Dốc 10°, 20°, 30°, 40° đặt cạnh nhau, mặt dưới chạm mặt đất
        private static void CreateRamps()
        {
            float[] angles = { 10f, 20f, 30f, 40f };
            for (int i = 0; i < angles.Length; i++)
            {
                var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ramp.name = $"Ramp_{angles[i]}deg";
                ramp.transform.localScale = new Vector3(3f, 0.5f, 6f);
                ramp.transform.rotation = Quaternion.Euler(-angles[i], 0f, 0f);
                ramp.transform.position = new Vector3(-9f + i * 6f, 0f, 10f);
                SitOnGround(ramp.transform);
            }
        }

        // Năm bậc thang cao 0.2 m mỗi bậc, kiểm tra stepOffset
        private static void CreateStairs()
        {
            for (int i = 0; i < 5; i++)
            {
                float height = 0.2f * (i + 1);
                var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = $"Stair_{i + 1}";
                step.transform.localScale = new Vector3(4f, height, 0.4f);
                step.transform.position = new Vector3(0f, height / 2f, 20f + i * 0.4f);
            }
        }

        private static void CreatePlayer(InputActionAsset inputAsset)
        {
            var hai = new GameObject("Hai");
            hai.transform.position = new Vector3(-3f, 0f, 0f);

            var cc = hai.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            // Hình hiển thị tạm thời (capsule cao 1.8 m, bán kính 0.3 m), bỏ collider để không trùng với CharacterController
            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Visual";
            visual.transform.SetParent(hai.transform, false);
            visual.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            visual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            Object.DestroyImmediate(visual.GetComponent<Collider>());

            var controller = hai.AddComponent<PlayerController>();
            var so = new SerializedObject(controller);
            so.FindProperty("inputActions").objectReferenceValue = inputAsset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Đặt object sao cho điểm thấp nhất chạm y = 0
        private static void SitOnGround(Transform t)
        {
            var renderer = t.GetComponent<Renderer>();
            if (renderer == null) return;
            float minY = renderer.bounds.min.y;
            t.position -= new Vector3(0f, minY, 0f);
        }

        private static void EnsureFolder(string path)
        {
            var parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
