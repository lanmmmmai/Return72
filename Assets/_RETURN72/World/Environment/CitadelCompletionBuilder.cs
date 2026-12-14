using System.Collections.Generic;
using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// Bổ sung các phần Thành cổ Quảng Trị còn thiếu trong scene so với thực tế (xem docs/CITADEL_COMPLETENESS_CHECK.md):
    /// - Tường thành khép kín 4 mặt (thành vuông), lối đi trên tường có tường nữ 2 bên.
    /// - 4 pháo đài góc (giản lược thành khối vuông + bệ xoay 45°).
    /// - Hào nước bao quanh 3 mặt Đông, Tây, Bắc và nối với hào Nam có sẵn.
    /// - Cầu qua hào trước cổng Đông, Tây, Bắc.
    /// - Lối đi lát đá từ 3 cổng vào Đài tưởng niệm ở tâm (đài có 4 lối lên theo 4 hướng).
    /// 3 cổng Đông/Tây/Bắc dùng lại thanhco.glb, được khai báo trong CitadelModelPlacer.CreateDefaultTourLayout().
    ///
    /// Mobile: mọi khối được gộp thành vài mesh (mỗi vật liệu 1 mesh), texture sinh 128 px, va chạm dùng BoxCollider.
    /// Tỷ lệ thu gọn theo bố cục tour hiện tại (cổng Nam ở gốc, Đài tưởng niệm ở z = 52), không phải 500 m thật.
    /// </summary>
    [DisallowMultipleComponent]
    public class CitadelCompletionBuilder : MonoBehaviour
    {
        public const string RootName = "_CitadelCompletion";

        [Header("Bố cục (m) — khớp CitadelModelPlacer: cổng Nam ở gốc, Đài tưởng niệm ở tâm")]
        [SerializeField] private Vector2 center = new Vector2(0f, 52f);
        [SerializeField] private float halfSize = 52f;
        [SerializeField] private float wallHeight = 5.15f;
        [SerializeField] private float wallThickness = 3.4f;
        [Tooltip("Mép ngoài của 2 cánh tường congthanh.glb cạnh cổng Nam (x = ±11,6, rộng ~14,4 m).")]
        [SerializeField] private float southWingEnd = 18.6f;
        [Tooltip("Nửa bề rộng của cổng thanhco.glb (targetSize 10 m).")]
        [SerializeField] private float gateHalfWidth = 5f;
        [SerializeField] private float bastionSize = 10f;

        [Header("Hào nước")]
        [SerializeField] private float moatOffset = 15.3f;
        [SerializeField] private float moatWidth = 19.6f;
        [SerializeField] private float moatWaterY = 0.15f;
        [SerializeField] private float southMoatWaterY = -1.19f;
        [Tooltip("Mặt nước hào Nam có sẵn trải tới x = ±70.")]
        [SerializeField] private float southMoatHalfLength = 70f;
        [Tooltip("Mép nền đất bên trong (Ground_InnerCitadel) bắt đầu ở z = -6,95.")]
        [SerializeField] private float innerGroundStartZ = -6.9f;
        [SerializeField] private float bridgeWidth = 5f;

        [Header("Lối đi trong thành")]
        [SerializeField] private float pathWidth = 5f;
        [SerializeField] private float memorialHalf = 9.7f;

        [SerializeField] private bool buildOnStart = true;

        private Material wallMat, capMat, waterMat, stoneMat, curbMat;
        private readonly Dictionary<Material, MeshBatch> batches = new Dictionary<Material, MeshBatch>();
        private Transform root;
        private Transform colliderRoot;

        private class MeshBatch
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttach()
        {
            var placer = FindAnyObjectByType<CitadelModelPlacer>();
            if (placer != null && placer.GetComponent<CitadelCompletionBuilder>() == null)
            {
                placer.gameObject.AddComponent<CitadelCompletionBuilder>();
            }
        }

        private void Start()
        {
            if (!buildOnStart) return;
            Build();
            StartCoroutine(MatchOriginalMaterialsWhenReady());
        }

        /// <summary>
        /// Chờ CitadelModelPlacer nạp xong model rồi dùng đúng vật liệu gốc cho phần mới,
        /// để tường mới cùng màu với congthanh.glb, kè cùng màu kè hào Nam, mặt nước cùng màu hào Nam.
        /// </summary>
        private System.Collections.IEnumerator MatchOriginalMaterialsWhenReady()
        {
            float deadline = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (FindSourceRenderer("congthanh") != null) break;
                yield return new WaitForSeconds(0.5f);
            }
            MatchOriginalMaterials();
        }

        [ContextMenu("Lấy lại vật liệu gốc cho phần mới")]
        public void MatchOriginalMaterials()
        {
            if (wallMat == null) return;
            int matched = 0;
            // Giữ vật liệu vữa vôi rêu phong đồng màu tường congthanh.glb cho 4 pháo đài góc (không copy UV-atlas của GLB lên box tránh bị loang hạt!)
            matched += CopyFrom(curbMat, FindSourceRenderer("MoatCoping_"), 1f) ? 1 : 0;
            matched += CopyFrom(stoneMat, FindSourceRenderer("duongdi_san"), 2f) ? 1 : 0;
            matched += CopyFrom(waterMat, FindSourceRenderer("River_Water_Surface"), 1f) ? 1 : 0;
            Debug.Log($"[CitadelCompletion] Đã đồng bộ vật liệu kè, đá lát, nước ({matched}/3); tường 4 mặt & 4 cầu đã dùng trực tiếp model GLB gốc.", root);
            CitadelDualEraWorld.Instance?.RefreshCurrentEraVisuals();
        }

        /// <summary>Tìm renderer có chính nó hoặc cha mang tên bắt đầu bằng key (bỏ qua phần do builder này dựng).</summary>
        private static Renderer FindSourceRenderer(string key)
        {
            foreach (var r in FindObjectsByType<Renderer>())
            {
                if (r == null || r.sharedMaterial == null) continue;
                if (r.transform.root.name == RootName) continue;
                for (var t = r.transform; t != null; t = t.parent)
                {
                    if (t.name.StartsWith(key, System.StringComparison.OrdinalIgnoreCase)) return r;
                }
            }
            return null;
        }

        /// <summary>Chép shader + thuộc tính của vật liệu gốc; texture lặp lại theo mét qua UV của mesh gộp.</summary>
        private static bool CopyFrom(Material target, Renderer source, float textureScale)
        {
            if (target == null || source == null) return false;
            var src = source.sharedMaterial;
            string keepName = target.name;
            target.shader = src.shader;
            target.CopyPropertiesFromMaterial(src);
            target.name = keepName;
            // UV mesh gộp tính theo mét, nhân thêm để vân đá có kích thước gần với model gốc
            target.mainTextureScale = Vector2.one * (1f / textureScale);
            target.mainTextureOffset = Vector2.zero;
            target.enableInstancing = true;
            return true;
        }

        [ContextMenu("Dựng phần Thành cổ còn thiếu")]
        public void Build()
        {
            var old = GameObject.Find(RootName);
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
            }

            batches.Clear();
            CreateMaterials();

            root = new GameObject(RootName).transform;
            colliderRoot = new GameObject("Colliders").transform;
            colliderRoot.SetParent(root, false);

            float cx = center.x, cz = center.y, h = halfSize;
            float south = cz - h, north = cz + h, west = cx - h, east = cx + h;

            // 1. Tường thành 4 mặt + 4 cổng + 4 cầu đá nay đã được CitadelModelPlacer dựng đồng bộ 100% bằng congthanh.glb, thanhco.glb, duongdi_ngang.glb, duongdi_cau.glb!
            // 2. Pháo đài 4 góc (cùng chiều cao & tông vữa rêu phong nối khít 4 góc tường congthanh.glb)
            Bastion("PhaoDai_TayNam", new Vector3(west, 0f, south));
            Bastion("PhaoDai_DongNam", new Vector3(east, 0f, south));
            Bastion("PhaoDai_TayBac", new Vector3(west, 0f, north));
            Bastion("PhaoDai_DongBac", new Vector3(east, 0f, north));

            // 3. Hào nước Đông, Tây, Bắc + nối góc với hào Nam
            float inner = h + moatOffset - moatWidth * 0.5f;   // khoảng cách từ tâm tới mép trong hào
            float outer = h + moatOffset + moatWidth * 0.5f;   // tới mép ngoài hào
            float moatSouthZ = innerGroundStartZ;
            float moatNorthZ = cz + outer;

            MoatAlongZ("Hao_Tay", cx - h - moatOffset, moatSouthZ, moatNorthZ, cx - inner, cx - outer, cz, cz + inner);
            MoatAlongZ("Hao_Dong", cx + h + moatOffset, moatSouthZ, moatNorthZ, cx + inner, cx + outer, cz, cz + inner);
            MoatNorth("Hao_Bac", cz + h + moatOffset, cx - inner, cx + inner, cz + inner, cz + outer, cx - outer, cx + outer);

            float southMoatCenterZ = south - moatOffset;
            float extLen = (cx + outer) - southMoatHalfLength;
            if (extLen > 0.1f)
            {
                Water("Hao_Nam_NoiGocTay", new Vector3(cx - southMoatHalfLength - extLen * 0.5f, southMoatWaterY - 0.05f, southMoatCenterZ), new Vector3(extLen, 0.1f, moatWidth));
                Water("Hao_Nam_NoiGocDong", new Vector3(cx + southMoatHalfLength + extLen * 0.5f, southMoatWaterY - 0.05f, southMoatCenterZ), new Vector3(extLen, 0.1f, moatWidth));
            }

            // 5. Lối đi lát đá từ 3 cổng vào Đài tưởng niệm
            float pathStart = h - wallThickness * 0.5f - 0.2f;
            Path("LoiDi_Tay", new Vector3(cx - (pathStart + memorialHalf) * 0.5f, 0f, cz), new Vector3(pathStart - memorialHalf, 0.06f, pathWidth));
            Path("LoiDi_Dong", new Vector3(cx + (pathStart + memorialHalf) * 0.5f, 0f, cz), new Vector3(pathStart - memorialHalf, 0.06f, pathWidth));
            Path("LoiDi_Bac", new Vector3(cx, 0f, cz + (pathStart + memorialHalf) * 0.5f), new Vector3(pathWidth, 0.06f, pathStart - memorialHalf));

            FlushBatches();
            if (!Application.isPlaying) MatchOriginalMaterials();
            Debug.Log("[CitadelCompletion] Đã dựng tường 4 mặt, 4 pháo đài góc, hào 3 mặt, 3 cầu và 3 lối đi vào Đài tưởng niệm.", root);
        }

        // ---------------------------------------------------------------- thành phần

        private void Wall(string name, Vector3 a, Vector3 b)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.5f) return;
            float yRot = Mathf.Abs(dir.x) >= Mathf.Abs(dir.z) ? 0f : 90f;
            Vector3 mid = (a + b) * 0.5f;
            Quaternion q = Quaternion.Euler(0f, yRot, 0f);

            // Thân tường + mặt lát đỉnh + tường nữ 2 bên (lỗ châu mai giản lược)
            AddBox(wallMat, mid + Vector3.up * (wallHeight * 0.5f), new Vector3(len, wallHeight, wallThickness), q, 2.4f);
            AddBox(capMat, mid + Vector3.up * (wallHeight + 0.06f), new Vector3(len, 0.12f, wallThickness + 0.2f), q, 2.0f);
            float off = wallThickness * 0.5f - 0.25f;
            for (int s = -1; s <= 1; s += 2)
            {
                AddBox(wallMat, mid + q * new Vector3(0f, wallHeight + 0.12f + 0.45f, s * off), new Vector3(len, 0.9f, 0.5f), q, 2.4f);
            }
            AddCollider(name, mid + Vector3.up * ((wallHeight + 1f) * 0.5f), new Vector3(len, wallHeight + 1f, wallThickness), q);
        }

        private void Bastion(string name, Vector3 corner)
        {
            // Khớp chính xác chiều cao đỉnh tường congthanh.glb (~5.15m) với gờ gạch cổ trên đỉnh
            float bh = wallHeight;
            Quaternion q0 = Quaternion.identity;
            Quaternion q45 = Quaternion.Euler(0f, 45f, 0f);

            AddBox(wallMat, corner + Vector3.up * (bh * 0.5f), new Vector3(bastionSize, bh, bastionSize), q0, 2.4f);
            AddBox(wallMat, corner + Vector3.up * 0.9f, new Vector3(bastionSize * 0.95f, 1.8f, bastionSize * 0.95f), q45, 2.4f);
            AddBox(capMat, corner + Vector3.up * (bh + 0.08f), new Vector3(bastionSize + 0.2f, 0.16f, bastionSize + 0.2f), q0, 2.0f);
            AddCollider(name, corner + Vector3.up * (bh * 0.5f), new Vector3(bastionSize, bh, bastionSize), q0);
        }

        /// <summary>Hào chạy dọc trục Z (mặt Tây/Đông). Có chừa chỗ cầu ở giữa (bridgeZ).</summary>
        private void MoatAlongZ(string name, float xCenter, float zStart, float zEnd, float innerX, float outerX, float bridgeZ, float innerEndZ)
        {
            Water(name + "_Nuoc", new Vector3(xCenter, moatWaterY - 0.05f, (zStart + zEnd) * 0.5f), new Vector3(moatWidth, 0.1f, zEnd - zStart));
            float bw = bridgeWidth * 0.5f;
            CurbZ(name + "_KeTrong_Nam", innerX, zStart, bridgeZ - bw, true);
            CurbZ(name + "_KeTrong_Bac", innerX, bridgeZ + bw, innerEndZ, true);
            CurbZ(name + "_KeNgoai_Nam", outerX, zStart, bridgeZ - bw, false);
            CurbZ(name + "_KeNgoai_Bac", outerX, bridgeZ + bw, zEnd, false);
        }

        private void MoatNorth(string name, float zCenter, float xStart, float xEnd, float innerZ, float outerZ, float outerXStart, float outerXEnd)
        {
            // Phần góc đã có nước của hào Đông/Tây, nên nước hào Bắc chỉ nằm giữa mép trong 2 hào đó
            Water(name + "_Nuoc", new Vector3((xStart + xEnd) * 0.5f, moatWaterY - 0.05f, zCenter), new Vector3(xEnd - xStart, 0.1f, moatWidth));
            float bw = bridgeWidth * 0.5f;
            float cx = center.x;
            CurbX(name + "_KeTrong_Tay", innerZ, xStart, cx - bw, true);
            CurbX(name + "_KeTrong_Dong", innerZ, cx + bw, xEnd, true);
            CurbX(name + "_KeNgoai_Tay", outerZ, outerXStart, cx - bw, false);
            CurbX(name + "_KeNgoai_Dong", outerZ, cx + bw, outerXEnd, false);
        }

        private void CurbZ(string name, float x, float z0, float z1, bool innerEdge)
        {
            float len = z1 - z0;
            if (len < 0.2f) return;
            Vector3 c = new Vector3(x, 0.3f, (z0 + z1) * 0.5f);
            AddBox(curbMat, c, new Vector3(0.6f, 0.6f, len), Quaternion.identity, 1.5f);
            // Kè trong có tường chắn vô hình cao 2,5 m để Hải không nhảy xuống hào
            float ch = innerEdge ? 2.5f : 0.6f;
            AddCollider(name, new Vector3(x, ch * 0.5f, c.z), new Vector3(0.6f, ch, len), Quaternion.identity);
        }

        private void CurbX(string name, float z, float x0, float x1, bool innerEdge)
        {
            float len = x1 - x0;
            if (len < 0.2f) return;
            Vector3 c = new Vector3((x0 + x1) * 0.5f, 0.3f, z);
            AddBox(curbMat, c, new Vector3(len, 0.6f, 0.6f), Quaternion.identity, 1.5f);
            float ch = innerEdge ? 2.5f : 0.6f;
            AddCollider(name, new Vector3(c.x, ch * 0.5f, z), new Vector3(len, ch, 0.6f), Quaternion.identity);
        }

        private void Water(string name, Vector3 c, Vector3 size)
        {
            AddBox(waterMat, c, size, Quaternion.identity, 6f);
        }

        /// <summary>Cầu: mặt cầu thấp (0,25 m, Hải bước lên được) và lan can trên đoạn qua nước.</summary>
        private void Bridge(string name, Vector3 mid, float length, float yRot, float waterInner, float waterOuter, bool alongX)
        {
            Quaternion q = Quaternion.Euler(0f, yRot, 0f);
            // yRot 90: trục dài cục bộ (z) nằm theo X thế giới; yRot 0: theo Z thế giới
            AddBox(stoneMat, mid + Vector3.up * 0.1f, new Vector3(bridgeWidth, 0.3f, length), q, 2f);
            AddCollider(name + "_Mat", mid + Vector3.up * 0.1f, new Vector3(bridgeWidth, 0.3f, length), q);

            float spanMid = (waterInner + waterOuter) * 0.5f;
            float spanLen = Mathf.Abs(waterOuter - waterInner);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 rp = alongX
                    ? new Vector3(spanMid, 0.25f + 0.45f, mid.z + s * (bridgeWidth * 0.5f - 0.15f))
                    : new Vector3(mid.x + s * (bridgeWidth * 0.5f - 0.15f), 0.25f + 0.45f, spanMid);
                Vector3 rs = alongX ? new Vector3(spanLen, 0.9f, 0.3f) : new Vector3(0.3f, 0.9f, spanLen);
                AddBox(curbMat, rp, rs, Quaternion.identity, 1.5f);
                AddCollider(name + (s < 0 ? "_LanCan_A" : "_LanCan_B"), rp, rs, Quaternion.identity);
            }
        }

        private void Path(string name, Vector3 c, Vector3 size)
        {
            AddBox(stoneMat, c, size, Quaternion.identity, 2f);
        }

        // ---------------------------------------------------------------- mesh và vật liệu

        private void AddCollider(string name, Vector3 c, Vector3 size, Quaternion q)
        {
            var go = new GameObject(name);
            go.transform.SetParent(colliderRoot, false);
            go.transform.SetPositionAndRotation(c, q);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private void AddBox(Material mat, Vector3 c, Vector3 size, Quaternion q, float tileMeters)
        {
            if (!batches.TryGetValue(mat, out var b))
            {
                b = new MeshBatch();
                batches[mat] = b;
            }

            Vector3 he = size * 0.5f;
            // (pháp tuyến, trục U); trục V = Cross(U, N) để mọi mặt cùng chiều cuốn
            var faces = new[]
            {
                (Vector3.right, Vector3.forward), (Vector3.left, Vector3.back),
                (Vector3.forward, Vector3.left), (Vector3.back, Vector3.right),
                (Vector3.up, Vector3.right), (Vector3.down, Vector3.right)
            };

            foreach (var (n, u) in faces)
            {
                Vector3 v = Vector3.Cross(u, n);
                float hn = Abs(n, he), hu = Abs(u, he), hv = Abs(v, he);
                Vector3 fc = n * hn;
                int i0 = b.v.Count;
                Vector3[] corners =
                {
                    fc - u * hu - v * hv, fc - u * hu + v * hv,
                    fc + u * hu + v * hv, fc + u * hu - v * hv
                };
                Vector2[] uvs =
                {
                    new Vector2(-hu, -hv), new Vector2(-hu, hv),
                    new Vector2(hu, hv), new Vector2(hu, -hv)
                };
                Vector3 wn = q * n;
                for (int k = 0; k < 4; k++)
                {
                    b.v.Add(c + q * corners[k]);
                    b.n.Add(wn);
                    b.uv.Add(uvs[k] / tileMeters);
                }
                b.t.Add(i0); b.t.Add(i0 + 1); b.t.Add(i0 + 2);
                b.t.Add(i0); b.t.Add(i0 + 2); b.t.Add(i0 + 3);
            }
        }

        private static float Abs(Vector3 axis, Vector3 he)
        {
            return Mathf.Abs(axis.x) * he.x + Mathf.Abs(axis.y) * he.y + Mathf.Abs(axis.z) * he.z;
        }

        private void FlushBatches()
        {
            foreach (var kv in batches)
            {
                var mesh = new Mesh { name = "CitadelCompletion_" + kv.Key.name };
                if (kv.Value.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(kv.Value.v);
                mesh.SetNormals(kv.Value.n);
                mesh.SetUVs(0, kv.Value.uv);
                mesh.SetTriangles(kv.Value.t, 0);
                mesh.RecalculateBounds();

                var go = new GameObject("Mesh_" + kv.Key.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key;
                bool isWater = kv.Key == waterMat;
                mr.shadowCastingMode = isWater ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                mr.receiveShadows = true;
                go.isStatic = true;
            }
            batches.Clear();
        }

        private void CreateMaterials()
        {
            // Màu dự phòng = màu trung bình texture congthanh.glb (0,44; 0,41; 0,36), dùng khi chưa lấy được vật liệu gốc
            wallMat = MakeMat("M_TuongThanh", Color.white,
                BrickTexture(new Color(0.46f, 0.42f, 0.38f), new Color(0.34f, 0.32f, 0.29f), 4, 4, true, 11), 0.15f);
            capMat = MakeMat("M_MatTuong", Color.white,
                BrickTexture(new Color(0.50f, 0.47f, 0.43f), new Color(0.38f, 0.36f, 0.33f), 2, 2, false, 23), 0.2f);
            stoneMat = MakeMat("M_DaLat", new Color(0.78f, 0.77f, 0.74f),
                BrickTexture(new Color(0.76f, 0.75f, 0.72f), new Color(0.58f, 0.57f, 0.54f), 2, 2, false, 37), 0.25f);
            curbMat = MakeMat("M_KeDa", new Color(0.66f, 0.65f, 0.61f),
                BrickTexture(new Color(0.62f, 0.61f, 0.57f), new Color(0.45f, 0.44f, 0.41f), 4, 2, false, 41), 0.2f);
            waterMat = MakeMat("M_NuocHao", new Color(0.16f, 0.24f, 0.14f), null, 0.85f);
        }

        private static Material MakeMat(string name, Color color, Texture2D tex, float smoothness)
        {
            return RETURN72.Core.Return72MobileGraphics.CreateLitMaterial(name, color, smoothness, 0f, tex);
        }

        /// <summary>Texture gạch đá 128×64 lặp được; tùy chọn thêm vết loang lổ (vết đạn, rêu) như tường thật.</summary>
        private static Texture2D BrickTexture(Color brick, Color mortar, int cols, int rows, bool scars, int seed)
        {
            const int w = 128, hgt = 64;
            var tex = new Texture2D(w, hgt, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var rnd = new System.Random(seed);
            var px = new Color[w * hgt];
            int bw = w / cols, bh = hgt / rows;
            var tone = new float[cols * rows + cols];
            for (int i = 0; i < tone.Length; i++) tone[i] = 0.88f + (float)rnd.NextDouble() * 0.24f;

            for (int y = 0; y < hgt; y++)
            {
                int row = y / bh;
                int shift = (row % 2) * (bw / 2);
                for (int x = 0; x < w; x++)
                {
                    int sx = (x + shift) % w;
                    int col = sx / bw;
                    bool isMortar = (y % bh) < 2 || (sx % bw) < 2;
                    float noise = 0.94f + (float)rnd.NextDouble() * 0.12f;
                    Color c = isMortar ? mortar : brick * tone[row * cols + col];
                    px[y * w + x] = c * noise;
                }
            }

            if (scars)
            {
                for (int s = 0; s < 18; s++)
                {
                    int cxp = rnd.Next(w), cyp = rnd.Next(hgt), r = 1 + rnd.Next(3);
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            if (dx * dx + dy * dy > r * r) continue;
                            int x = (cxp + dx + w) % w, y = (cyp + dy + hgt) % hgt;
                            px[y * w + x] *= 0.55f;
                        }
                }
                // Rêu mờ ở mép dưới
                for (int y = 0; y < hgt / 5; y++)
                    for (int x = 0; x < w; x++)
                        px[y * w + x] = Color.Lerp(px[y * w + x], new Color(0.30f, 0.36f, 0.22f), 0.25f * (1f - y / (hgt / 5f)));
            }

            for (int i = 0; i < px.Length; i++) px[i].a = 1f;
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
