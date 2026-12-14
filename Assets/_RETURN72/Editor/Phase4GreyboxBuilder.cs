using RETURN72.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.Shapes;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Dựng greybox Thành cổ Quảng Trị (4 tường, 4 cổng, 4 góc, hào, cầu) bằng ProBuilder.
    /// 1 đơn vị = 1 m. Tâm thành tại (0, 0, 0). Menu: RETURN72 > Phase 4 > Build ThanhCo Greybox.
    /// </summary>
    public static class Phase4GreyboxBuilder
    {
        private const string ScenePath = "Assets/_RETURN72/Scenes/GB_Walls_Prototype.unity";
        private const string PrefabAreaPath = "Assets/_RETURN72/World/Environment/PF_Area_CuaNam.prefab";
        private const string PrefabWallPath = "Assets/_RETURN72/World/Environment/PF_Wall_Sample.prefab";
        private const string MaterialFolder = "Assets/_RETURN72/Art/Materials";
        private const string InputAssetPath = "Assets/InputSystem_Actions.inputactions";

        // Hình học (m): cạnh thành 500 m, tường dày 6 m, cao 4 m, hào 18 m
        private const float WallCenter = 250f;   // tâm tường cách tâm thành
        private const float Inner = 247f;        // mặt trong tường
        private const float Outer = 253f;        // mặt ngoài tường
        private const float MoatOuter = 271f;    // mép ngoài hào
        private const float GateHalf = 1.7f;     // cổng rộng 3,4 m
        private const float Lane = 2.5f;         // lối đi trên tường
        private const float ParapetH = 0.7f;
        private const float ParapetT = 1.75f;

        private static Material matWall, matGround, matPath, matWater, matPlaceholder;

        [MenuItem("RETURN72/Phase 4/Build ThanhCo Greybox")]
        public static void Build()
        {
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            if (inputAsset == null)
            {
                Debug.LogError($"[Phase4] Không tìm thấy {InputAssetPath}.");
                return;
            }

            EnsureFolder("Assets/_RETURN72/Scenes");
            EnsureFolder("Assets/_RETURN72/World/Environment");
            EnsureFolder(MaterialFolder);
            CreateMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("Directional Light");
            lightGo.AddComponent<Light>().type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 380f, -520f);
            camGo.transform.LookAt(Vector3.zero);

            var root = new GameObject("PF_Area_CuaNam").transform;
            var ground = Group(root, "00_Ground");
            var moat = Group(root, "01_Moat");
            var walls = Group(root, "02_Walls");
            var stairs = Group(root, "03_Stairs");
            var props = Group(root, "04_Props");

            BuildGround(ground);
            BuildMoat(moat);
            BuildWalls(walls);
            BuildCorners(walls);
            BuildStairs(stairs);
            BuildProps(props);
            BuildPlayer(inputAsset);

            ValidateSite(root);

            PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabAreaPath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Phase4] Đã tạo {ScenePath} và prefab {PrefabAreaPath}. Nhấn Play để kiểm tra.");
        }

        // ---------- Mặt đất và hào ----------
        private static void BuildGround(Transform g)
        {
            // Nền trong thành, mặt trên y = 0, phủ tới mép ngoài tường (253 m)
            Rect(g, "PB_Ground_TrongThanh", -Outer, Outer, -Outer, Outer, -3f, 0f, matGround);
            // Đất bao quanh hào, đến 700 m
            Rect(g, "PB_Ground_Bac", -700f, 700f, MoatOuter, 700f, -3f, 0f, matGround);
            Rect(g, "PB_Ground_Nam", -700f, 700f, -700f, -MoatOuter, -3f, 0f, matGround);
            Rect(g, "PB_Ground_Tay", -700f, -MoatOuter, -MoatOuter, MoatOuter, -3f, 0f, matGround);
            Rect(g, "PB_Ground_Dong", MoatOuter, 700f, -MoatOuter, MoatOuter, -3f, 0f, matGround);
        }

        private static void BuildMoat(Transform m)
        {
            // Đáy hào sâu 3 m, bao quanh thành (rộng 18 m)
            Rect(m, "PB_Moat_Bac", -MoatOuter, MoatOuter, Outer, MoatOuter, -3.1f, -3f, matWater);
            Rect(m, "PB_Moat_Nam", -MoatOuter, MoatOuter, -MoatOuter, -Outer, -3.1f, -3f, matWater);
            Rect(m, "PB_Moat_Dong", Outer, MoatOuter, -Outer, Outer, -3.1f, -3f, matWater);
            Rect(m, "PB_Moat_Tay", -MoatOuter, -Outer, -Outer, Outer, -3.1f, -3f, matWater);

            // Cầu qua hào tại mỗi cổng (rộng 3,4 m, dài 18 m)
            Rect(m, "PB_Cau_Nam", -GateHalf, GateHalf, -MoatOuter, -Outer, -0.5f, 0f, matPath);
            Rect(m, "PB_Cau_Bac", -GateHalf, GateHalf, Outer, MoatOuter, -0.5f, 0f, matPath);
            Rect(m, "PB_Cau_Dong", Outer, MoatOuter, -GateHalf, GateHalf, -0.5f, 0f, matPath);
            Rect(m, "PB_Cau_Tay", -MoatOuter, -Outer, -GateHalf, GateHalf, -0.5f, 0f, matPath);
        }

        // ---------- Tường ----------
        private static void BuildWalls(Transform w)
        {
            // Tường Nam có cầu thang ở phía trong (lối lên đỉnh tường)
            WallSide(w, "Wall_Nam", true, -WallCenter, true);
            WallSide(w, "Wall_Bac", true, WallCenter, false);
            WallSide(w, "Wall_Dong", false, WallCenter, false);
            WallSide(w, "Wall_Tay", false, -WallCenter, false);
        }

        // Một mặt tường: đoạn tường hai bên cổng, lintel, chòi cổng, lan can hai bên đỉnh
        // horizontal = true: tường chạy theo trục X tại z = c; false: chạy theo Z tại x = c
        private static void WallSide(Transform parent, string name, bool horizontal, float c, bool stairSide)
        {
            var g = Group(parent, name);
            float s = Mathf.Sign(c);

            Plate(g, "PB_Tuong_A", horizontal, -Inner, -GateHalf, c - 3f, c + 3f, 0f, 4f, matWall);
            Plate(g, "PB_Tuong_B", horizontal, GateHalf, Inner, c - 3f, c + 3f, 0f, 4f, matWall);
            Plate(g, "PB_Lintel_Cong", horizontal, -GateHalf, GateHalf, c - 3f, c + 3f, 3f, 4f, matWall);
            Plate(g, "PB_Choi_Cong", horizontal, -GateHalf, GateHalf, c - 2f, c + 2f, 4f, 5.5f, matWall);

            // Lan can phía ngoài: chừa khe ở cổng
            float o1 = c + s * (3f - ParapetT), o2 = c + s * 3f;
            Plate(g, "PB_LanCan_Ngoai_A", horizontal, -Inner, -Lane, o1, o2, 4f, 4f + ParapetH, matWall);
            Plate(g, "PB_LanCan_Ngoai_B", horizontal, Lane, Inner, o1, o2, 4f, 4f + ParapetH, matWall);

            // Lan can phía trong: chừa khe ở cổng; Nam chừa thêm khe cho cầu thang
            float i1 = c - s * (3f - ParapetT), i2 = c - s * 3f;
            if (stairSide)
            {
                Plate(g, "PB_LanCan_Trong_A", horizontal, -Inner, -Lane, i1, i2, 4f, 4f + ParapetH, matWall);
                Plate(g, "PB_LanCan_Trong_B", horizontal, Lane, 8.5f, i1, i2, 4f, 4f + ParapetH, matWall);
                Plate(g, "PB_LanCan_Trong_C", horizontal, 11.5f, Inner, i1, i2, 4f, 4f + ParapetH, matWall);
            }
            else
            {
                Plate(g, "PB_LanCan_Trong_A", horizontal, -Inner, -Lane, i1, i2, 4f, 4f + ParapetH, matWall);
                Plate(g, "PB_LanCan_Trong_B", horizontal, Lane, Inner, i1, i2, 4f, 4f + ParapetH, matWall);
            }
        }

        // Bốn góc tháp: 6 × 6 m, cao 4 m, nối hai đầu tường
        private static void BuildCorners(Transform w)
        {
            var g = Group(w, "Corners");
            Rect(g, "PB_Corner_DongBac", Inner, Outer, Inner, Outer, 0f, 4f, matWall);
            Rect(g, "PB_Corner_TayBac", -Outer, -Inner, Inner, Outer, 0f, 4f, matWall);
            Rect(g, "PB_Corner_DongNam", Inner, Outer, -Outer, -Inner, 0f, 4f, matWall);
            Rect(g, "PB_Corner_TayNam", -Outer, -Inner, -Outer, -Inner, 0f, 4f, matWall);
        }

        // 22 bậc từ sân trong lên đỉnh tường Nam (x = 10, rộng 3 m, cao 4 m)
        private static void BuildStairs(Transform s)
        {
            const int steps = 22;
            float stepH = 4f / steps;
            for (int i = 0; i < steps; i++)
            {
                float h = (i + 1) * stepH;
                float zc = -Inner + 0.3f * (steps - 1 - i) + 0.15f;
                Rect(s, $"PB_Bac_{i + 1:00}", 8.5f, 11.5f, zc - 0.15f, zc + 0.15f, 0f, h, matWall);
            }
        }

        // Placeholder Dinh tỉnh trưởng ngoài cổng Tây, và một tường mẫu cho prefab
        private static void BuildProps(Transform p)
        {
            Rect(p, "PH_DinhTinhTruong_RECONSTRUCTION", -340f, -328f, -5f, 5f, 0f, 4f, matPlaceholder);

            var sample = Rect(p, "PB_Wall_Sample", 380f, 420f, 395f, 401f, 0f, 4f, matWall);
            PrefabUtility.SaveAsPrefabAsset(sample.gameObject, PrefabWallPath);
        }

        private static void BuildPlayer(InputActionAsset inputAsset)
        {
            // Hải bắt đầu trên cầu Nam, trước cổng Nam
            var hai = new GameObject("Hai");
            hai.transform.position = new Vector3(0f, 0f, -262f);

            var cc = hai.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);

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

        // ---------- Kiểm tra theo checklist ----------
        private static void ValidateSite(Transform root)
        {
            int corners = 0, missingCollider = 0, total = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>())
            {
                if (t.name.StartsWith("PB_Corner_")) corners++;
                if (t.name.StartsWith("PB_") || t.name.StartsWith("PH_"))
                {
                    total++;
                    if (t.GetComponent<Collider>() == null) missingCollider++;
                }
            }
            Debug.Log($"[Phase4] Kiểm tra: góc tường={corners}/4, khối={total}, thiếu collider={missingCollider}.");
        }

        // ---------- Tiện ích ----------
        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // Khối có mép min/max theo trục X, Z (y0..y1 theo trục Y)
        private static ProBuilderMesh Rect(Transform parent, string name, float x0, float x1, float z0, float z1, float y0, float y1, Material mat)
        {
            float minX = Mathf.Min(x0, x1), maxX = Mathf.Max(x0, x1);
            float minZ = Mathf.Min(z0, z1), maxZ = Mathf.Max(z0, z1);
            float minY = Mathf.Min(y0, y1), maxY = Mathf.Max(y0, y1);
            var center = new Vector3((minX + maxX) / 2f, (minY + maxY) / 2f, (minZ + maxZ) / 2f);
            var size = new Vector3(maxX - minX, maxY - minY, maxZ - minZ);
            return Box(parent, name, center, size, mat);
        }

        // Khối trên tường: u là trục chạy dọc tường, v là trục vuông góc với tường
        private static ProBuilderMesh Plate(Transform parent, string name, bool horizontal, float u0, float u1, float v0, float v1, float y0, float y1, Material mat)
        {
            return horizontal
                ? Rect(parent, name, u0, u1, v0, v1, y0, y1, mat)
                : Rect(parent, name, v0, v1, u0, u1, y0, y1, mat);
        }

        private static ProBuilderMesh Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
        {
            ProBuilderMesh pb = ShapeGenerator.CreateShape(ShapeType.Cube);
            pb.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.localPosition = center;
            pb.transform.localScale = size;
            var mr = pb.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            if (pb.GetComponent<Collider>() == null)
            {
                pb.gameObject.AddComponent<BoxCollider>();
            }
            return pb;
        }

        private static void CreateMaterials()
        {
            matWall = GetOrCreateMaterial("M_GB_Wall", new Color(0.80f, 0.77f, 0.70f));
            matGround = GetOrCreateMaterial("M_GB_Ground", new Color(0.42f, 0.46f, 0.36f));
            matPath = GetOrCreateMaterial("M_GB_Path", new Color(0.55f, 0.53f, 0.48f));
            matWater = GetOrCreateMaterial("M_GB_Water", new Color(0.12f, 0.20f, 0.18f));
            matPlaceholder = GetOrCreateMaterial("M_GB_Placeholder", new Color(0.90f, 0.55f, 0.20f));
        }

        private static Material GetOrCreateMaterial(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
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
