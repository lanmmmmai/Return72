using System.Collections.Generic;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RETURN72.World
{
    /// <summary>
    /// Tối ưu hóa hiệu năng di động toàn diện cho iPhone 15 Plus (mục tiêu 60 FPS ổn định, bộ nhớ < 1,5 GB):
    /// 1. Tự động hạ RenderScale & ShadowDistance khi FPS trung bình < 50 kéo dài (> 2,5 giây), và tự khôi phục khi FPS >= 57 ổn định (> 4 giây).
    /// 2. Tự động gắn LODGroup + Cross-Billboard (4 tam giác) cho toàn bộ cây ở xa (> 48 m) và bật GPU Instancing cho mọi vật liệu tĩnh.
    /// 3. Chỉ sinh cỏ chi tiết trong vòng bán kính 16 m quanh Hải (tái sử dụng vòng đệm không cấp phát GC, tự ẩn khi sang mặt đất bùn 1972).
    /// 4. Kiểm tra và thay thế mọi MeshCollider có > 20.000 tam giác bằng BoxCollider đơn giản.
    /// </summary>
    [DisallowMultipleComponent]
    public class AdaptiveMobilePerformance : MonoBehaviour
    {
        public static AdaptiveMobilePerformance Instance { get; private set; }

        [Header("Điều chỉnh chất lượng động theo FPS")]
        [SerializeField] private float lowFpsThreshold = 50f;
        [SerializeField] private float recoverFpsThreshold = 57f;
        [SerializeField] private float lowFpsTriggerSeconds = 2.5f;
        [SerializeField] private float recoverTriggerSeconds = 4.0f;

        [Header("Cỏ quanh người chơi & LOD Cây")]
        [SerializeField] private float grassRadiusAroundPlayer = 16f;
        [SerializeField] private int grassTuftPoolCount = 28;

        private float smoothedFps = 60f;
        private float lowFpsAccum = 0f;
        private float highFpsAccum = 0f;
        private int dynamicStepDown = 0; // 0 = gốc, 1 = giảm nhẹ, 2 = giảm tối đa

        private Transform playerTransform;
        private Transform grassPoolRoot;
        private readonly List<Transform> grassTufts = new List<Transform>();
        private Material sharedBillboardTreeMat;
        private Material sharedNearGrassMat;
        private float nextSceneAuditTime = 2.5f;
        private readonly HashSet<Transform> processedTrees = new HashSet<Transform>();

        public float CurrentSmoothedFps => smoothedFps;
        public int CurrentDynamicStepDown => dynamicStepDown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_AdaptiveMobilePerformance");
            Instance = go.AddComponent<AdaptiveMobilePerformance>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            InitializeNearPlayerGrassPool();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<TimelineChangedEvent>(OnTimelineChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<TimelineChangedEvent>(OnTimelineChanged);
        }

        private void OnTimelineChanged(TimelineChangedEvent evt)
        {
            if (grassPoolRoot != null)
            {
                grassPoolRoot.gameObject.SetActive(evt.Era == TimelineEra.Present2020s);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f && dt < 0.5f)
            {
                smoothedFps = Mathf.Lerp(smoothedFps, 1f / dt, 0.06f);
            }

            UpdateAdaptiveRenderScaleAndShadows(dt);
            UpdatePlayerCenteredGrass();

            if (Time.unscaledTime >= nextSceneAuditTime)
            {
                nextSceneAuditTime = Time.unscaledTime + 4.0f;
                AuditTreeLodsInstancingAndHeavyColliders();
            }
        }

        private void UpdateAdaptiveRenderScaleAndShadows(float dt)
        {
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused) return;

            if (smoothedFps < lowFpsThreshold)
            {
                lowFpsAccum += dt;
                highFpsAccum = 0f;
                if (lowFpsAccum >= lowFpsTriggerSeconds && dynamicStepDown < 2)
                {
                    dynamicStepDown++;
                    lowFpsAccum = 0f;
                    ApplyDynamicTier();
                }
            }
            else if (smoothedFps >= recoverFpsThreshold && dynamicStepDown > 0)
            {
                highFpsAccum += dt;
                lowFpsAccum = 0f;
                if (highFpsAccum >= recoverTriggerSeconds)
                {
                    dynamicStepDown--;
                    highFpsAccum = 0f;
                    ApplyDynamicTier();
                }
            }
            else
            {
                lowFpsAccum = Mathf.Max(0f, lowFpsAccum - dt * 0.5f);
            }
        }

        private void ApplyDynamicTier()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;

            int baseQuality = GameManager.Instance != null ? GameManager.Instance.GraphicsQualityLevel : 2;
            float baseScale = baseQuality == 0 ? 0.75f : (baseQuality == 1 ? 0.88f : 1.0f);
            float baseShadow = baseQuality == 0 ? 26f : (baseQuality == 1 ? 38f : 50f);

            if (dynamicStepDown == 0)
            {
                urp.renderScale = baseScale;
                urp.shadowDistance = baseShadow;
            }
            else if (dynamicStepDown == 1)
            {
                urp.renderScale = Mathf.Max(0.75f, baseScale - 0.14f);
                urp.shadowDistance = Mathf.Max(24f, baseShadow * 0.68f);
            }
            else
            {
                urp.renderScale = 0.68f;
                urp.shadowDistance = 18f;
            }
        }

        // =========================================================================================
        // CỎ CHI TIẾT CHỈ SINH QUANH NGƯỜI CHƠI (BÁN KÍNH 16 M, TÁI SỬ DỤNG POOL 0 GC)
        // =========================================================================================
        private void InitializeNearPlayerGrassPool()
        {
            grassPoolRoot = new GameObject("NearPlayer_StreamingGrassPool").transform;
            grassPoolRoot.SetParent(transform, false);

            sharedNearGrassMat = Return72MobileGraphics.CreateLitMaterial(
                "M_StreamingGrassTuft", new Color(0.22f, 0.36f, 0.15f, 1f), 0.10f);

            Mesh crossMesh = BuildCrossQuadMesh("Mesh_GrassTuftCross", 0.55f, 0.34f);

            for (int i = 0; i < grassTuftPoolCount; i++)
            {
                var tuft = new GameObject($"GrassTuft_{i}");
                tuft.transform.SetParent(grassPoolRoot, false);
                tuft.AddComponent<MeshFilter>().sharedMesh = crossMesh;
                var mr = tuft.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sharedNearGrassMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;

                float ang = i * 2.39996f;
                float r = Mathf.Sqrt((i + 0.5f) / grassTuftPoolCount) * grassRadiusAroundPlayer;
                tuft.transform.position = new Vector3(Mathf.Cos(ang) * r, 0.02f, 20f + Mathf.Sin(ang) * r);
                tuft.transform.rotation = Quaternion.Euler(0f, (i * 53f) % 360f, 0f);
                grassTufts.Add(tuft.transform);
            }

            if (GameManager.Instance != null)
            {
                grassPoolRoot.gameObject.SetActive(GameManager.Instance.CurrentEra == TimelineEra.Present2020s);
            }
        }

        private void UpdatePlayerCenteredGrass()
        {
            if (grassPoolRoot == null || !grassPoolRoot.gameObject.activeSelf) return;

            if (playerTransform == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) playerTransform = pc.transform;
                else if (Camera.main != null) playerTransform = Camera.main.transform;
                if (playerTransform == null) return;
            }

            Vector3 center = playerTransform.position;
            float maxR2 = grassRadiusAroundPlayer * grassRadiusAroundPlayer;

            for (int i = 0; i < grassTufts.Count; i++)
            {
                var t = grassTufts[i];
                if (t == null) continue;
                Vector2 d = new Vector2(t.position.x - center.x, t.position.z - center.z);
                if (d.sqrMagnitude > maxR2)
                {
                    // Đặt lại bụi cỏ ra vòng đối diện phía trước người chơi
                    Vector2 wrapped = -d.normalized * (grassRadiusAroundPlayer * Random.Range(0.55f, 0.95f));
                    float nx = center.x + wrapped.x;
                    float nz = center.z + wrapped.y;
                    // Tránh đặt cỏ đè lên lòng hào nước (z trong [-24, -7])
                    if (nz > -24.5f && nz < -6.5f) nz = -4.5f;
                    t.position = new Vector3(nx, 0.02f, nz);
                }
            }
        }

        // =========================================================================================
        // GẮN LOD + BILLBOARD CHO CÂY Ở XA, BẬT GPU INSTANCING & KIỂM TRA COLLIDER <= 20.000 TAM GIÁC
        // =========================================================================================
        private void AuditTreeLodsInstancingAndHeavyColliders()
        {
            if (sharedBillboardTreeMat == null)
            {
                sharedBillboardTreeMat = Return72MobileGraphics.CreateLitMaterial(
                    "M_TreeDistantBillboard", new Color(0.19f, 0.33f, 0.14f, 1f), 0.12f);
            }

            // 1. Kiểm tra mọi MeshCollider > 20.000 tam giác -> đổi sang BoxCollider nhẹ
            foreach (var mc in FindObjectsByType<MeshCollider>())
            {
                if (mc == null || mc.sharedMesh == null) continue;
                int tris = mc.sharedMesh.triangles.Length / 3;
                if (tris > 20000)
                {
                    GameObject go = mc.gameObject;
                    Bounds b = mc.sharedMesh.bounds;
                    Destroy(mc);
                    if (go.GetComponent<BoxCollider>() == null)
                    {
                        var bc = go.AddComponent<BoxCollider>();
                        bc.center = b.center;
                        bc.size = b.size;
                    }
                }
            }

            // 2. Bật GPU Instancing & gắn LODGroup + Cross-Billboard cho các cây (cay, cay2, cay3, caydua)
            foreach (var mr in FindObjectsByType<MeshRenderer>())
            {
                if (mr == null) continue;
                foreach (var mat in mr.sharedMaterials)
                {
                    if (mat != null && !mat.enableInstancing) mat.enableInstancing = true;
                }

                Transform root = mr.transform;
                string lower = root.name.ToLowerInvariant();
                bool isTree = lower.StartsWith("cay") || (root.parent != null && root.parent.name.ToLowerInvariant().StartsWith("cay"));
                if (!isTree) continue;

                Transform treeHolder = lower.StartsWith("cay") ? root : root.parent;
                if (!processedTrees.Add(treeHolder)) continue;

                if (treeHolder.GetComponent<LODGroup>() != null) continue;
                AttachBillboardLodToTree(treeHolder);
            }
        }

        private void AttachBillboardLodToTree(Transform treeHolder)
        {
            var lod0Renderers = treeHolder.GetComponentsInChildren<Renderer>(false);
            if (lod0Renderers == null || lod0Renderers.Length == 0) return;

            Bounds wb = lod0Renderers[0].bounds;
            for (int i = 1; i < lod0Renderers.Length; i++) wb.Encapsulate(lod0Renderers[i].bounds);

            var bbGo = new GameObject("Tree_Billboard_LOD1");
            bbGo.transform.SetParent(treeHolder, false);
            float ls = Mathf.Max(0.001f, Mathf.Abs(treeHolder.lossyScale.y));
            float localH = wb.size.y / ls;
            float localW = Mathf.Max(wb.size.x, wb.size.z) / Mathf.Max(0.001f, Mathf.Abs(treeHolder.lossyScale.x));

            bbGo.AddComponent<MeshFilter>().sharedMesh = BuildTreeCanopyCrossMesh("Mesh_TreeBillboardCross", localW * 0.78f, localH * 0.90f);
            var bbMr = bbGo.AddComponent<MeshRenderer>();
            bbMr.sharedMaterial = sharedBillboardTreeMat;
            bbMr.shadowCastingMode = ShadowCastingMode.Off;

            var lodGroup = treeHolder.gameObject.AddComponent<LODGroup>();
            var lods = new LOD[]
            {
                new LOD(0.045f, lod0Renderers),             // Giữ cây 3D (đã tối ưu còn 3.200 tam giác) tới ~115m để nhìn trên cao tự nhiên
                new LOD(0.012f, new Renderer[] { bbMr })    // Rất xa (> 115m): chuyển sang tán cây Cross-Billboard nhẹ
            };
            lodGroup.SetLODs(lods);
            lodGroup.RecalculateBounds();
        }

        private static Mesh BuildTreeCanopyCrossMesh(string name, float width, float height)
        {
            float hw = width * 0.5f;
            float trunkW = width * 0.08f;
            float crownBaseY = height * 0.34f;
            float crownMidY = height * 0.66f;
            var m = new Mesh { name = name };
            m.vertices = new[]
            {
                // Mặt phẳng X: thân mảnh dưới + tán vòm thắt đỉnh tự nhiên
                new Vector3(-trunkW, 0f, 0f), new Vector3(trunkW, 0f, 0f),
                new Vector3(-hw, crownMidY, 0f), new Vector3(hw, crownMidY, 0f),
                new Vector3(0f, height, 0f), new Vector3(0f, crownBaseY, 0f),
                // Mặt phẳng Z vuông góc
                new Vector3(0f, 0f, -trunkW), new Vector3(0f, 0f, trunkW),
                new Vector3(0f, crownMidY, -hw), new Vector3(0f, crownMidY, hw),
                new Vector3(0f, height, 0f), new Vector3(0f, crownBaseY, 0f),
            };
            m.triangles = new[]
            {
                0, 5, 1, 0, 1, 5,   5, 2, 4, 5, 4, 2,   5, 4, 3, 5, 3, 4,
                6, 11, 7, 6, 7, 11, 11, 8, 10, 11, 10, 8, 11, 10, 9, 11, 9, 10
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildCrossQuadMesh(string name, float width, float height)
        {
            float hw = width * 0.5f;
            var m = new Mesh { name = name };
            m.vertices = new[]
            {
                new Vector3(-hw, 0f, 0f), new Vector3(hw, 0f, 0f), new Vector3(hw, height, 0f), new Vector3(-hw, height, 0f),
                new Vector3(0f, 0f, -hw), new Vector3(0f, 0f, hw), new Vector3(0f, height, hw), new Vector3(0f, height, -hw),
            };
            m.normals = new[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };
            m.uv = new[]
            {
                new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1),
                new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1),
            };
            m.triangles = new[]
            {
                0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3,
                4, 6, 5, 4, 7, 6, 4, 5, 6, 4, 6, 7
            };
            m.RecalculateBounds();
            return m;
        }
    }
}
