using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using RETURN72.Auth;
using UnityEngine;
using UnityEngine.Rendering;

namespace RETURN72.World
{
    public enum ColliderKind
    {
        Auto = 0,
        Box = 1,
        Mesh = 2,
        None = 3
    }

    public enum RoadMeshTrimMode
    {
        None = 0,
        [Tooltip("Dành cho đoạn đường sát chân tường thành: cắt bỏ lan can phía sát tường và phần lan can giao nhau ở ngã 3 giữa cổng.")]
        HorizontalCrosswalk = 1,
        [Tooltip("Dành cho đường phố chỗ xe khách đỗ: cắt bỏ toàn bộ lan can 2 bên để lấy mặt đường đá lát phẳng.")]
        StreetSidewalk = 2,
        [Tooltip("Dành cho tường thành (congthanh.glb): cắt bỏ hoàn toàn đầu gạch bị vỡ nham nhở ở mép tường để tường thành nguyên vẹn, vuông vức.")]
        CleanWallEdge = 3,
        [Tooltip("Dành cho cầu đá bắc qua sông: cắt gọn 2 đầu lan can cầu để nối vuông góc khít chữ L với lan can bờ sông, không bị thò đoạn thừa như Ảnh 2.")]
        BridgeSpan = 4
    }

    [Serializable]
    public class ModelEntry
    {
        public string label;                 // Mô tả khu vực/vai trò
        public string fileName;              // ví dụ "thanhco.glb"
        public bool enabled = true;
        public Vector3 position;
        public Vector3 eulerRotation;
        [Tooltip("Kích thước mục tiêu theo mét (chiều lớn nhất X/Y/Z của model sẽ được scale về giá trị này). Nếu <= 0 sẽ dùng trường scale.")]
        public float targetSizeMeters = 0f;
        public float scale = 1f;
        [Tooltip("Hệ số nhân tỷ lệ riêng từng trục (ví dụ (-1, 1, 1) để lật gương đối xứng cánh tường trái/phải).")]
        public Vector3 axisScaleMultiplier = Vector3.one;
        [Tooltip("Tự động nâng Y sao cho điểm thấp nhất của model chạm đúng position.y (mặt đất).")]
        public bool sitOnGround = true;
        public ColliderKind colliderKind = ColliderKind.Auto;
        public RoadMeshTrimMode trimMode = RoadMeshTrimMode.None;
    }

    /// <summary>
    /// Nạp các model .glb (glTFast) từ Assets/_RETURN72/Art/Models, dựng cảnh Cổng Thành + Sông nước,
    /// và chạy đoạn mở đầu (Intro Cutscene): Xe khách chạy đi -> Đoàn người bước vào cổng thành -> Chữ đá "RETURN 72" hạ xuống.
    /// </summary>
    public class CitadelModelPlacer : MonoBehaviour
    {
        [SerializeField] private string modelFolder = "_RETURN72/Art/Models";
        [SerializeField] private GameObject greyboxRoot;
        [SerializeField] private bool removeGreybox = true;
        [SerializeField] private bool createWalkableGroundFloor = true;
        [SerializeField] private Vector2 groundFloorSize = new Vector2(400f, 400f);
        [Tooltip("Trên mobile/M2: mesh vượt số tam giác này sẽ dùng BoxCollider thay vì MeshCollider.")]
        [SerializeField] private int mobileMeshColliderTriangleLimit = 20000;
        [SerializeField] private List<ModelEntry> models = new List<ModelEntry>();

        [Header("Kịch bản mở đầu (Intro Cutscene)")]
        [SerializeField] private bool playOpeningOnStart = true;
        [SerializeField] private float busStartDelay = 0.3f;
        [SerializeField] private float busAcceleration = 5.5f;
        [SerializeField] private float busMaxSpeed = 14f;
        [SerializeField] private float crowdWalkSpeed = 1.42f;
        [SerializeField] private Vector3 titleLandingCenter = new Vector3(0f, 3.8f, -7.2f);
        [SerializeField] private float letterDropHeight = 8.5f;
        [SerializeField] private float letterDropDuration = 0.36f;
        [SerializeField] private float letterStaggerDelay = 0.12f;
        [SerializeField] private float cameraShakeIntensity = 0.16f;

        [Header("Bầu trời & Tông màu toàn cảnh (Như ảnh thực tế Quảng Trị - Không đĩa mặt trời)")]
        [SerializeField] private Color skyZenithColor = new Color(0.66f, 0.78f, 0.87f, 1f);
        [SerializeField] private Color skyHorizonColor = new Color(0.86f, 0.90f, 0.93f, 1f);
        [SerializeField] private Color skyCloudWispColor = new Color(0.95f, 0.97f, 0.99f, 1f);
        [SerializeField] private Color atmosphereBackgroundColor = new Color(0.80f, 0.86f, 0.90f, 1f);
        [SerializeField] private Color ambientSkyTint = new Color(0.76f, 0.82f, 0.86f, 1f);
        [SerializeField] private Color groundGrassTint = new Color(0.24f, 0.34f, 0.18f, 1f);
        [SerializeField] private Color riverWaterTint = new Color(0.14f, 0.21f, 0.11f, 1f);
        private const float MoatWaterSurfaceY = -1.18f;

        private const string SpawnedContainerName = "_SpawnedModels";
        private const string GroundFloorName = "_CitadelGroundFloor";

        private Transform busTransform;
        private AudioSource busAudioSource;
        private readonly List<Transform> busWheelHubSpokes = new List<Transform>();
        private Transform riverSurfaceTransform;
        private bool showIntroProgressBar = false;
        private float introProgressValue = 0f;
        private string introProgressLabel = "Đang tải ký ức Thành cổ Quảng Trị...";
        private bool showTitleLogoOverlay = false;
        private float titleLogoSlamT = 0f;
        private float titleBackdropAlpha = 0f;
        private Texture2D return72LogoTex;
        private bool showAuthOverlayUI = false;
        private bool showAuthFormModal = false;
        private bool isAuthRequestInFlight = false;
        private float authOverlayAlpha = 0f;
        private bool isRegisterMode = false;
        private string authEmailInput = "";
        private string authPasswordInput = "";
        private string authConfirmPasswordInput = "";
        private string authFeedbackMessage = "";
        private bool authFeedbackIsError = false;
        private bool isOtpVerificationStep = false;
        private string otpCodeInput = "";
        private string otpPendingEmail = "";
        private bool isForgotPasswordMode = false;
        private bool isForgotPasswordOtpSent = false;
        private string resetNewPasswordInput = "";
        private string resetConfirmPasswordInput = "";
        private Texture2D blurVignetteTex;
        private Texture2D buttonGoldTex;
        private Texture2D buttonGoldHoverTex;
        private Texture2D authCardBgTex;
        private Texture2D authInputBgTex;
        private Texture2D authTabActiveTex;
        private Texture2D authTabInactiveTex;
        private Texture2D facebookBtnTex;
        private Texture2D facebookBtnHoverTex;
        private Texture2D googleBtnTex;
        private Texture2D googleBtnHoverTex;
        private Texture2D progressTrackTex;
        private Texture2D progressFillTex;
        private Mesh riverSurfaceMesh;
        private Vector3[] riverBaseVertices;
        private Vector3[] riverWorkingVertices;
        private readonly List<Transform> lotusClusters = new List<Transform>();
        private readonly List<WalkerState> walkers = new List<WalkerState>();
        private GameObject titleRootGo;

        private class WalkerState
        {
            public Transform transform;
            public Transform contactShadow;
            public float baseY;
            public float phaseOffset;
            public float speedMultiplier;
            public Animation legacyAnim;
            public string walkClipName;
            public string idleClipName;
            public bool isPlayingWalkClip;
            // Dự phòng điều khiển trực tiếp xương Rigify trên iOS/Android nếu Legacy Animation không khả dụng
            public Transform boneThighL, boneThighR, boneShinL, boneShinR, boneArmL, boneArmR, boneSpine;
            public Quaternion baseThighL, baseThighR, baseShinL, baseShinR, baseArmL, baseArmR, baseSpine;
            public bool hasProceduralBoneRig;
            public Mesh runtimeMesh;
            public Vector3[] baseVertices;
            public Vector3[] workingVertices;
            public int[] leftLegIndices;
            public int[] rightLegIndices;
            public int[] leftArmIndices;
            public int[] rightArmIndices;
        }

        private float resolvedWalkwaySurfaceY = 0.168f;
        private Material sharedContactShadowMat;

        public List<ModelEntry> Models => models;

        /// <summary>Chế độ kiểm tra (CitadelCheckMode) tắt cảnh mở đầu + màn đăng nhập để đi xem thành ngay.</summary>
        public bool PlayOpeningOnStart
        {
            get => playOpeningOnStart;
            set => playOpeningOnStart = value;
        }

        private void Update()
        {
            AnimateRiverWavesAndLotus(Time.time);
        }

        private void AnimateRiverWavesAndLotus(float time)
        {
            // Tạo sóng gợn nhẹ thời gian thực trên mặt sông
            if (riverSurfaceMesh == null)
            {
                var floor = transform.Find(GroundFloorName);
                if (floor != null)
                {
                    var surf = floor.Find("River_Water_Surface");
                    if (surf != null)
                    {
                        var mf = surf.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            riverSurfaceMesh = mf.sharedMesh;
                            riverBaseVertices = riverSurfaceMesh.vertices;
                        }
                    }
                }
            }

            if (riverSurfaceMesh != null && riverBaseVertices != null && riverBaseVertices.Length > 0)
            {
                // Chỉ cập nhật sóng gợn 2 frame/lần và tái sử dụng mảng cố định (0 byte GC mỗi frame trên iPhone!)
                if (Time.frameCount % 2 == 0)
                {
                    if (riverWorkingVertices == null || riverWorkingVertices.Length != riverBaseVertices.Length)
                    {
                        riverWorkingVertices = new Vector3[riverBaseVertices.Length];
                    }
                    for (int i = 0; i < riverBaseVertices.Length; i++)
                    {
                        Vector3 v = riverBaseVertices[i];
                        float wave1 = Mathf.Sin(v.x * 0.45f + time * 1.1f) * 0.012f;
                        float wave2 = Mathf.Cos(v.z * 0.70f - time * 0.9f) * 0.010f;
                        float ripple = Mathf.Sin((v.x + v.z) * 1.3f + time * 1.6f) * 0.006f;
                        v.y += wave1 + wave2 + ripple;
                        riverWorkingVertices[i] = v;
                    }
                    riverSurfaceMesh.vertices = riverWorkingVertices;
                }
            }

            // Đung đưa rất nhẹ các thảm lá súng/lá sen nổi sát mặt nước hào
            for (int i = 0; i < lotusClusters.Count; i++)
            {
                var lt = lotusClusters[i];
                if (lt == null) continue;
                Vector3 p = lt.localPosition;
                p.y = MoatWaterSurfaceY + 0.018f + Mathf.Sin(time * 1.1f + i * 0.9f) * 0.008f;
                lt.localPosition = p;
                lt.localRotation = Quaternion.Euler(
                    Mathf.Sin(time * 0.9f + i) * 1.0f,
                    (i * 47f) % 360f,
                    Mathf.Cos(time * 1.0f + i) * 1.0f
                );
            }
        }

        public void EnsureDefaultEntries()
        {
            if (models != null && models.Count > 0) return;
            models = CreateDefaultTourLayout();
        }

        [ContextMenu("Reset To Default Tour Layout")]
        public void ResetToDefaultLayout()
        {
            models = CreateDefaultTourLayout();
        }

        /// <summary>
        /// Bố cục khu vực Cổng Thành cổ Quảng Trị:
        /// - Đã xóa hoàn toàn cobolai.glb (lá cờ 3 sọc).
        /// - Tạo dòng sông nước trong xanh dưới cầu.
        /// - Bố trí Xe khách và Đoàn 5 sinh viên đi từ đầu cầu vào Cổng Thành.
        /// </summary>
        public static List<ModelEntry> CreateDefaultTourLayout()
        {
            return new List<ModelEntry>
            {
                // ================= 1. CỤM CỔNG THÀNH - TƯỜNG THÀNH - ĐƯỜNG NGANG - CẦU - ĐƯỜNG XE KHÁCH =================
                new ModelEntry
                {
                    label = "Cổng Thành Chính (Vòm cổng + Lầu mái ngói)",
                    fileName = "thanhco.glb",
                    enabled = true,
                    position = new Vector3(0f, 0f, 0f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 10f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Tường Thành Nam - Trái 1 (Khít trụ Cổng Tiền)",
                    fileName = "congthanh.glb",
                    enabled = true,
                    position = new Vector3(-11.6f, 0f, 0f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 12.526f,
                    axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry { label = "Tường Thành Nam - Trái 2", fileName = "congthanh.glb", enabled = true, position = new Vector3(-25.8f, 0f, 0f), eulerRotation = Vector3.zero, targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Nam - Trái 3 (Nối góc Tây Nam)", fileName = "congthanh.glb", enabled = true, position = new Vector3(-40.0f, 0f, 0f), eulerRotation = Vector3.zero, targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry
                {
                    label = "Tường Thành Nam - Phải 1 (Khít trụ Cổng Tiền)",
                    fileName = "congthanh.glb",
                    enabled = true,
                    position = new Vector3(11.6f, 0f, 0f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 12.526f,
                    axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry { label = "Tường Thành Nam - Phải 2", fileName = "congthanh.glb", enabled = true, position = new Vector3(25.8f, 0f, 0f), eulerRotation = Vector3.zero, targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Nam - Phải 3 (Nối góc Đông Nam)", fileName = "congthanh.glb", enabled = true, position = new Vector3(40.0f, 0f, 0f), eulerRotation = Vector3.zero, targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },

                // --- CỔNG HỮU (PHÍA TÂY) + TƯỜNG THÀNH + ĐƯỜNG NGANG + CẦU ĐÁ GIỐNG HỆT CỔNG TIỀN ---
                new ModelEntry { label = "Cổng Hữu - phía Tây (Giống hệt Cổng Tiền)", fileName = "thanhco.glb", enabled = true, position = new Vector3(-52f, 0f, 52f), eulerRotation = new Vector3(0f, 90f, 0f), targetSizeMeters = 10f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Tường Thành Tây - Nam 1", fileName = "congthanh.glb", enabled = true, position = new Vector3(-52f, 0f, 40.4f), eulerRotation = new Vector3(0f, 90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Tây - Nam 2", fileName = "congthanh.glb", enabled = true, position = new Vector3(-52f, 0f, 26.2f), eulerRotation = new Vector3(0f, 90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),  sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Tây - Nam 3", fileName = "congthanh.glb", enabled = true, position = new Vector3(-52f, 0f, 12.0f), eulerRotation = new Vector3(0f, 90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Tây - Bắc 1", fileName = "congthanh.glb", enabled = true, position = new Vector3(-52f, 0f, 63.6f), eulerRotation = new Vector3(0f, 90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),  sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Tây - Bắc 2", fileName = "congthanh.glb", enabled = true, position = new Vector3(-52f, 0f, 77.8f), eulerRotation = new Vector3(0f, 90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Tây - Bắc 3", fileName = "congthanh.glb", enabled = true, position = new Vector3(-52f, 0f, 92.0f), eulerRotation = new Vector3(0f, 90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),  sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Đường ngang Cổng Hữu (Tây)", fileName = "duongdi_ngang.glb", enabled = true, position = new Vector3(-55.8f, 0.02f, 52f), eulerRotation = new Vector3(0f, 90f, 0f), targetSizeMeters = 36f, axisScaleMultiplier = new Vector3(1f, 0.34333f, 0.45f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Cầu đá Cổng Hữu (Tây)",      fileName = "duongdi_cau.glb",   enabled = true, position = new Vector3(-67.3f, 0.025f, 52f), eulerRotation = new Vector3(0f, 0f, 0f),  targetSizeMeters = 20.6f, axisScaleMultiplier = new Vector3(1f, 0.60f, 0.56f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },

                // --- CỔNG TẢ (PHÍA ĐÔNG) + TƯỜNG THÀNH + ĐƯỜNG NGANG + CẦU ĐÁ GIỐNG HỆT CỔNG TIỀN ---
                new ModelEntry { label = "Cổng Tả - phía Đông (Giống hệt Cổng Tiền)", fileName = "thanhco.glb", enabled = true, position = new Vector3(52f, 0f, 52f), eulerRotation = new Vector3(0f, -90f, 0f), targetSizeMeters = 10f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Tường Thành Đông - Nam 1", fileName = "congthanh.glb", enabled = true, position = new Vector3(52f, 0f, 40.4f), eulerRotation = new Vector3(0f, -90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),  sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Đông - Nam 2", fileName = "congthanh.glb", enabled = true, position = new Vector3(52f, 0f, 26.2f), eulerRotation = new Vector3(0f, -90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Đông - Nam 3", fileName = "congthanh.glb", enabled = true, position = new Vector3(52f, 0f, 12.0f), eulerRotation = new Vector3(0f, -90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),  sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Đông - Bắc 1", fileName = "congthanh.glb", enabled = true, position = new Vector3(52f, 0f, 63.6f), eulerRotation = new Vector3(0f, -90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Đông - Bắc 2", fileName = "congthanh.glb", enabled = true, position = new Vector3(52f, 0f, 77.8f), eulerRotation = new Vector3(0f, -90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),  sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Đông - Bắc 3", fileName = "congthanh.glb", enabled = true, position = new Vector3(52f, 0f, 92.0f), eulerRotation = new Vector3(0f, -90f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Đường ngang Cổng Tả (Đông)", fileName = "duongdi_ngang.glb", enabled = true, position = new Vector3(55.8f, 0.02f, 52f), eulerRotation = new Vector3(0f, -90f, 0f), targetSizeMeters = 36f, axisScaleMultiplier = new Vector3(1f, 0.34333f, 0.45f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Cầu đá Cổng Tả (Đông)",      fileName = "duongdi_cau.glb",   enabled = true, position = new Vector3(67.3f, 0.025f, 52f), eulerRotation = new Vector3(0f, 180f, 0f), targetSizeMeters = 20.6f, axisScaleMultiplier = new Vector3(1f, 0.60f, 0.56f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },

                // --- CỔNG HẬU (PHÍA BẮC) + TƯỜNG THÀNH + ĐƯỜNG NGANG + CẦU ĐÁ GIỐNG HỆT CỔNG TIỀN ---
                new ModelEntry { label = "Cổng Hậu - phía Bắc (Giống hệt Cổng Tiền)", fileName = "thanhco.glb", enabled = true, position = new Vector3(0f, 0f, 104f), eulerRotation = new Vector3(0f, 180f, 0f), targetSizeMeters = 10f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Tường Thành Bắc - Tây 1", fileName = "congthanh.glb", enabled = true, position = new Vector3(-11.6f, 0f, 104f), eulerRotation = new Vector3(0f, 180f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Bắc - Tây 2", fileName = "congthanh.glb", enabled = true, position = new Vector3(-25.8f, 0f, 104f), eulerRotation = new Vector3(0f, 180f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),  sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Bắc - Tây 3", fileName = "congthanh.glb", enabled = true, position = new Vector3(-40.0f, 0f, 104f), eulerRotation = new Vector3(0f, 180f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Bắc - Đông 1", fileName = "congthanh.glb", enabled = true, position = new Vector3(11.6f, 0f, 104f), eulerRotation = new Vector3(0f, 180f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),  sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Bắc - Đông 2", fileName = "congthanh.glb", enabled = true, position = new Vector3(25.8f, 0f, 104f), eulerRotation = new Vector3(0f, 180f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(-1.15f, 0.72f, 1.0f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Tường Thành Bắc - Đông 3", fileName = "congthanh.glb", enabled = true, position = new Vector3(40.0f, 0f, 104f), eulerRotation = new Vector3(0f, 180f, 0f), targetSizeMeters = 12.526f, axisScaleMultiplier = new Vector3(1.15f, 0.72f, 1.0f),  sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Đường ngang Cổng Hậu (Bắc)", fileName = "duongdi_ngang.glb", enabled = true, position = new Vector3(0f, 0.02f, 107.8f), eulerRotation = new Vector3(0f, 180f, 0f), targetSizeMeters = 36f, axisScaleMultiplier = new Vector3(1f, 0.34333f, 0.45f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry { label = "Cầu đá Cổng Hậu (Bắc)",      fileName = "duongdi_cau.glb",   enabled = true, position = new Vector3(0f, 0.025f, 119.3f), eulerRotation = new Vector3(0f, -90f, 0f), targetSizeMeters = 20.6f, axisScaleMultiplier = new Vector3(1f, 0.60f, 0.56f), sitOnGround = true, colliderKind = ColliderKind.Box, trimMode = RoadMeshTrimMode.None },
                new ModelEntry
                {
                    label = "Đường đi ngang sát bờ tường (Đã cắt phẳng & vá kín mặt cắt trong Blender)",
                    fileName = "duongdi_ngang.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.02f, -3.8f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(1f, 0.34333f, 0.45f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Cầu đá lan can bắc qua sông dẫn thẳng vào Cổng Thành (Đã cắt phẳng & đóng nắp 2 đầu cầu trong Blender)",
                    fileName = "duongdi_cau.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.025f, -15.3f),
                    eulerRotation = new Vector3(0f, 90f, 0f),
                    targetSizeMeters = 20.6f,
                    axisScaleMultiplier = new Vector3(1f, 0.60f, 0.56f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Đường đi ngang bờ sông chỗ Xe Khách (Nối khít chữ L 90 độ đồng cao độ với đầu cầu trong Blender)",
                    fileName = "duongdi_ngang.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.02f, -26.8f),
                    eulerRotation = new Vector3(0f, 180f, 0f),
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(1f, 0.34333f, 0.45f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Mặt đường đá lát mở rộng chỗ Xe Khách chạy (Đã cắt phẳng lan can & vá kín trong Blender)",
                    fileName = "duongdi_san.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.015f, -33.2f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(1f, 0.34333f, 0.55f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Sân nền gạch đá phía sau Cổng Thành 1 (Giống nền gạch ở đường đi)",
                    fileName = "duongdi_san.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.018f, 3.8f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(1f, 0.34333f, 0.65f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Sân nền gạch đá phía sau Cổng Thành 2 (Trải rộng vào trong sân thành)",
                    fileName = "duongdi_san.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.018f, 11.5f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(1f, 0.34333f, 0.65f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Sân nền gạch đá Quảng trường Đài Tưởng Niệm 3 (Dọc trục bồn hoa 1)",
                    fileName = "duongdi_san.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.018f, 19.2f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(0.55f, 0.34333f, 0.65f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Sân nền gạch đá Quảng trường Đài Tưởng Niệm 4 (Dọc trục bồn hoa 2)",
                    fileName = "duongdi_san.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.018f, 26.9f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(0.55f, 0.34333f, 0.65f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Sân nền gạch đá Quảng trường Trung Tâm 5 (Mở rộng trước Đài tưởng niệm)",
                    fileName = "duongdi_san.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.018f, 34.8f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(0.85f, 0.34333f, 0.72f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Sân nền gạch đá Quảng trường Trung Tâm 6 (Sân rộng trước Đài tưởng niệm)",
                    fileName = "duongdi_san.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.018f, 43.4f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(0.95f, 0.34333f, 0.72f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Sân nền gạch đá Quảng trường Trung Tâm 7 (Dưới chân Đài tưởng niệm)",
                    fileName = "duongdi_san.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.018f, 52.0f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 36f,
                    axisScaleMultiplier = new Vector3(1.0f, 0.34333f, 0.78f),
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box,
                    trimMode = RoadMeshTrimMode.None
                },
                new ModelEntry
                {
                    label = "Bồn hoa trục chính Quảng trường 1 (Viền đá trắng + cây xanh cắt tỉa giữa lối đi)",
                    fileName = "bonhoa_quangtruong.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.02f, 12.5f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 6.4f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Bồn hoa trục chính Quảng trường 2 (Viền đá trắng + cây xanh cắt tỉa giữa lối đi)",
                    fileName = "bonhoa_quangtruong.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.02f, 22.0f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 6.4f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Thảm gạch đỏ Bát Tràng trung tâm dẫn thẳng lên chân Đài Tưởng Niệm (Như ảnh thực tế)",
                    fileName = "san_gachdo.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.055f, 36.5f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 19.5f,
                    sitOnGround = false,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Đài Tưởng Niệm Trung Tâm Thành Cổ Quảng Trị (Cuối trục Quảng trường chính, nhìn thẳng qua vòm cổng)",
                    fileName = "daituongniem.glb",
                    enabled = true,
                    position = new Vector3(0f, 0.02f, 52.0f),
                    eulerRotation = new Vector3(0f, 180f, 0f),
                    targetSizeMeters = 19.3f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Mesh
                },
                new ModelEntry
                {
                    label = "Khu Nhà Bảo Tàng & Nhà Đón Tiếp Thành Cổ Quảng Trị (Mái ngói đỏ 3 khối bên phải sau Cổng Thành)",
                    fileName = "baotang_thanhco.glb",
                    enabled = true,
                    position = new Vector3(27.5f, 0.02f, 16.5f),
                    eulerRotation = new Vector3(0f, 180f, 0f),
                    targetSizeMeters = 30.7f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Chòi nghỉ mái xanh công viên bên trái sau Cổng Thành",
                    fileName = "choinghi.glb",
                    enabled = true,
                    position = new Vector3(-14.5f, 0.02f, 8.2f),
                    eulerRotation = new Vector3(0f, 15f, 0f),
                    targetSizeMeters = 5.4f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Xe khách đoàn tham quan đỗ trên đường đầu cầu (4 bánh xe 3D tròn 360 độ giống hệt nhau)",
                    fileName = "xekhach.glb",
                    enabled = true,
                    position = new Vector3(1.5f, 0.34f, -28.0f),
                    eulerRotation = Vector3.zero,
                    targetSizeMeters = 11.5f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },

                // ================= 2. HÀNG CÂY XANH BỜ SÔNG CHỖ XE KHÁCH & BÊN TRONG THÀNH (ĐỐI XỨNG 2 BÊN CẦU) =================
                new ModelEntry
                {
                    label = "Cây xanh bờ sông cạnh cầu (Bên phải 1)",
                    fileName = "cay2.glb",
                    enabled = true,
                    position = new Vector3(6.5f, 0f, -24.8f),
                    targetSizeMeters = 7.5f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Cây xanh bờ sông cạnh xe khách (Bên phải 2)",
                    fileName = "cay.glb",
                    enabled = true,
                    position = new Vector3(12.0f, 0f, -24.8f),
                    eulerRotation = new Vector3(0f, 40f, 0f),
                    targetSizeMeters = 7.5f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Cây xanh bờ sông (Bên phải 3)",
                    fileName = "cay3.glb",
                    enabled = true,
                    position = new Vector3(17.5f, 0f, -24.8f),
                    targetSizeMeters = 7.0f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Cây xanh bờ sông đầu cầu (Bên trái 1)",
                    fileName = "cay2.glb",
                    enabled = true,
                    position = new Vector3(-6.5f, 0f, -24.8f),
                    targetSizeMeters = 7.5f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Cây xanh bờ sông (Bên trái 2)",
                    fileName = "cay.glb",
                    enabled = true,
                    position = new Vector3(-12.0f, 0f, -24.8f),
                    eulerRotation = new Vector3(0f, -40f, 0f),
                    targetSizeMeters = 7.5f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Cây xanh bờ sông (Bên trái 3)",
                    fileName = "cay3.glb",
                    enabled = true,
                    position = new Vector3(-17.5f, 0f, -24.8f),
                    targetSizeMeters = 7.0f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                // Rặng cây xanh phía sau tường thành & Hàng dừa bên trái + Công viên xanh bao quanh Đài tưởng niệm (Đúng góc nhìn trên cao)
                new ModelEntry { label = "Cây xanh bờ hào trong (Trái 1)", fileName = "cay2.glb", enabled = true, position = new Vector3(-11f, 0f, 4.5f), targetSizeMeters = 7.5f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây xanh bờ hào trong (Trái 2)", fileName = "cay.glb",  enabled = true, position = new Vector3(-21f, 0f, 3.8f), targetSizeMeters = 7.0f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây xanh bờ hào trong (Trái 3)", fileName = "cay3.glb", enabled = true, position = new Vector3(-31f, 0f, 3.8f), targetSizeMeters = 7.2f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây xanh bờ hào trong (Phải 1)", fileName = "cay3.glb", enabled = true, position = new Vector3(12f,  0f, 4.2f), targetSizeMeters = 7.5f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây xanh bờ hào trong (Phải 2)", fileName = "cay2.glb", enabled = true, position = new Vector3(22f,  0f, 3.6f), targetSizeMeters = 6.8f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây xanh bờ hào trong (Phải 3)", fileName = "cay.glb",  enabled = true, position = new Vector3(33f,  0f, 3.6f), targetSizeMeters = 7.0f, sitOnGround = true, colliderKind = ColliderKind.Box },
                // Mở rộng hàng cây bờ sông ngoài (trái & phải cầu)
                new ModelEntry { label = "Cây xanh bờ sông ngoài (Phải 4)", fileName = "cay2.glb", enabled = true, position = new Vector3(24.0f, 0f, -24.8f), targetSizeMeters = 8.0f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây xanh bờ sông ngoài (Phải 5)", fileName = "cay.glb",  enabled = true, position = new Vector3(31.0f, 0f, -24.8f), targetSizeMeters = 7.6f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây xanh bờ sông ngoài (Trái 4)", fileName = "cay2.glb", enabled = true, position = new Vector3(-24.0f, 0f, -24.8f), targetSizeMeters = 8.0f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây xanh bờ sông ngoài (Trái 5)", fileName = "cay.glb",  enabled = true, position = new Vector3(-31.0f, 0f, -24.8f), targetSizeMeters = 7.6f, sitOnGround = true, colliderKind = ColliderKind.Box },
                // Hàng cây Dừa Quảng Trị bên trái sau Cổng Thành (2 hàng so le như ảnh flycam)
                new ModelEntry { label = "Cây dừa Quảng Trị (Trái - Hàng 1 #1)", fileName = "caydua.glb", enabled = true, position = new Vector3(-18.5f, 0f, 11.5f), eulerRotation = new Vector3(0f, 15f, 0f),  targetSizeMeters = 10.8f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây dừa Quảng Trị (Trái - Hàng 1 #2)", fileName = "caydua.glb", enabled = true, position = new Vector3(-24.0f, 0f, 11.0f), eulerRotation = new Vector3(0f, 75f, 0f),  targetSizeMeters = 11.4f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây dừa Quảng Trị (Trái - Hàng 1 #3)", fileName = "caydua.glb", enabled = true, position = new Vector3(-29.5f, 0f, 11.8f), eulerRotation = new Vector3(0f, 140f, 0f), targetSizeMeters = 10.5f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây dừa Quảng Trị (Trái - Hàng 1 #4)", fileName = "caydua.glb", enabled = true, position = new Vector3(-35.0f, 0f, 11.2f), eulerRotation = new Vector3(0f, 210f, 0f), targetSizeMeters = 11.2f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây dừa Quảng Trị (Trái - Hàng 1 #5)", fileName = "caydua.glb", enabled = true, position = new Vector3(-40.5f, 0f, 11.6f), eulerRotation = new Vector3(0f, 295f, 0f), targetSizeMeters = 10.6f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây dừa Quảng Trị (Trái - Hàng 2 #1)", fileName = "caydua.glb", enabled = true, position = new Vector3(-21.0f, 0f, 17.5f), eulerRotation = new Vector3(0f, 45f, 0f),  targetSizeMeters = 11.0f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây dừa Quảng Trị (Trái - Hàng 2 #2)", fileName = "caydua.glb", enabled = true, position = new Vector3(-27.0f, 0f, 18.0f), eulerRotation = new Vector3(0f, 165f, 0f), targetSizeMeters = 10.2f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây dừa Quảng Trị (Trái - Hàng 2 #3)", fileName = "caydua.glb", enabled = true, position = new Vector3(-33.0f, 0f, 17.2f), eulerRotation = new Vector3(0f, 250f, 0f), targetSizeMeters = 11.5f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây dừa Quảng Trị (Trái - Hàng 2 #4)", fileName = "caydua.glb", enabled = true, position = new Vector3(-39.0f, 0f, 18.2f), eulerRotation = new Vector3(0f, 320f, 0f), targetSizeMeters = 10.8f, sitOnGround = true, colliderKind = ColliderKind.Box },
                // Công viên cây xanh rợp bóng hai bên trục Quảng trường & vòng cung phía sau Đài Tưởng Niệm
                new ModelEntry { label = "Cây công viên bên trái trục chính 1", fileName = "cay.glb",  enabled = true, position = new Vector3(-13.5f, 0f, 19.0f), targetSizeMeters = 8.8f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây công viên bên trái trục chính 2", fileName = "cay2.glb", enabled = true, position = new Vector3(-17.0f, 0f, 28.5f), targetSizeMeters = 9.2f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây công viên bên trái trục chính 3", fileName = "cay3.glb", enabled = true, position = new Vector3(-26.5f, 0f, 31.0f), targetSizeMeters = 9.5f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây công viên bên trái trục chính 4", fileName = "cay.glb",  enabled = true, position = new Vector3(-19.5f, 0f, 40.0f), targetSizeMeters = 9.0f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây công viên bên trái trục chính 5", fileName = "cay2.glb", enabled = true, position = new Vector3(-31.0f, 0f, 44.0f), targetSizeMeters = 9.6f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây công viên bên phải (sau Bảo tàng) 1", fileName = "cay3.glb", enabled = true, position = new Vector3(16.5f, 0f, 32.0f), targetSizeMeters = 9.0f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây công viên bên phải (sau Bảo tàng) 2", fileName = "cay.glb",  enabled = true, position = new Vector3(27.0f, 0f, 36.0f), targetSizeMeters = 9.4f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây công viên bên phải (sau Bảo tàng) 3", fileName = "cay2.glb", enabled = true, position = new Vector3(38.0f, 0f, 34.0f), targetSizeMeters = 9.0f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Cây công viên bên phải Đài tưởng niệm",   fileName = "cay3.glb", enabled = true, position = new Vector3(21.5f, 0f, 46.5f), targetSizeMeters = 9.2f, sitOnGround = true, colliderKind = ColliderKind.Box },
                // Vòng cung cây xanh ôm sau Đài Tưởng Niệm Trung Tâm
                new ModelEntry { label = "Rặng cây nền sau Đài tưởng niệm (Trái ngoài)", fileName = "cay2.glb", enabled = true, position = new Vector3(-24.0f, 0f, 57.0f), targetSizeMeters = 10.2f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Rặng cây nền sau Đài tưởng niệm (Trái giữa)",  fileName = "cay.glb",  enabled = true, position = new Vector3(-14.5f, 0f, 64.5f), targetSizeMeters = 10.8f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Rặng cây nền sau Đài tưởng niệm (Chính giữa)", fileName = "cay3.glb", enabled = true, position = new Vector3(0.0f,   0f, 67.5f), targetSizeMeters = 11.2f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Rặng cây nền sau Đài tưởng niệm (Phải giữa)",  fileName = "cay2.glb", enabled = true, position = new Vector3(14.5f,  0f, 64.5f), targetSizeMeters = 10.8f, sitOnGround = true, colliderKind = ColliderKind.Box },
                new ModelEntry { label = "Rặng cây nền sau Đài tưởng niệm (Phải ngoài)", fileName = "cay.glb",  enabled = true, position = new Vector3(24.0f,  0f, 57.0f), targetSizeMeters = 10.2f, sitOnGround = true, colliderKind = ColliderKind.Box },

                // ================= 3. ĐOÀN NGƯỜI THAM QUAN ĐỨNG NGAY GẦN XE KHÁCH (ĐẦU CẦU) RỒI MỚI BƯỚC ĐI =================
                new ModelEntry
                {
                    label = "Sinh viên tham quan 1 (Dẫn đầu đoàn - ngay đầu cầu gần xe khách)",
                    fileName = "nam1.glb",
                    enabled = true,
                    position = new Vector3(-0.45f, 0.168f, -22.2f),
                    eulerRotation = new Vector3(0f, 0f, 0f),
                    targetSizeMeters = 1.75f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Sinh viên tham quan 2 (Đi hàng 2 bên phải - gần xe khách)",
                    fileName = "nu1.glb",
                    enabled = true,
                    position = new Vector3(0.55f, 0.168f, -23.0f),
                    eulerRotation = new Vector3(0f, 0f, 0f),
                    targetSizeMeters = 1.65f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Sinh viên tham quan 3 (Đi hàng 3 bên trái - gần xe khách)",
                    fileName = "nam2.glb",
                    enabled = true,
                    position = new Vector3(-0.35f, 0.168f, -23.9f),
                    eulerRotation = new Vector3(0f, 0f, 0f),
                    targetSizeMeters = 1.75f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Sinh viên tham quan 4 (Đi hàng 4 bên phải - sát lề xe khách)",
                    fileName = "nu2.glb",
                    enabled = true,
                    position = new Vector3(0.65f, 0.168f, -24.7f),
                    eulerRotation = new Vector3(0f, 0f, 0f),
                    targetSizeMeters = 1.65f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                },
                new ModelEntry
                {
                    label = "Sinh viên tham quan 5 (Vừa bước xuống ngay sát cửa xe khách)",
                    fileName = "nam3.glb",
                    enabled = true,
                    position = new Vector3(-0.10f, 0.168f, -25.6f),
                    eulerRotation = new Vector3(0f, 0f, 0f),
                    targetSizeMeters = 1.75f,
                    sitOnGround = true,
                    colliderKind = ColliderKind.Box
                }
            };
        }

        private void OnEnable()
        {
            Application.deepLinkActivated += OnDeepLinkActivated;
        }

        private void OnDisable()
        {
            Application.deepLinkActivated -= OnDeepLinkActivated;
            Return72OAuthLoopback.Stop();
        }

        private bool socialLoginBusy;
        private string webLoginSid;

        /// <summary>
        /// Đăng nhập Google/Facebook qua Supabase. Người chơi chưa đăng ký vẫn đăng nhập được: chỉ cần bấm đồng ý trên trang
        /// Google/Facebook, Supabase tự tạo tài khoản và game tự tạo hồ sơ trên máy (lần đầu sẽ hiện bảng đặt tên nhân vật).
        /// iPhone/Android quay về game qua return72://auth/callback; Editor và bản Mac/PC nhận qua cổng 127.0.0.1:53172.
        /// </summary>
        private async void StartSocialLogin(string provider)
        {
            if (socialLoginBusy) return;
            string label = provider == "google" ? "Google" : "Facebook";
            socialLoginBusy = true;
            authFeedbackIsError = false;
            authFeedbackMessage = $"Đang kết nối {label}...";
            try
            {
                // Bản web (itch.io, trình duyệt điện thoại): mở tab đăng nhập ngay trong lần chạm này, trước mọi lệnh chờ mạng,
                // vì trình duyệt chỉ cho mở tab mới ngay sau thao tác của người chơi.
                if (Return72WebLogin.IsWeb)
                {
                    var (sid, opened) = Return72WebLogin.Begin(provider);
                    webLoginSid = sid;
                    socialLoginBusy = false; // bấm lại nút sẽ mở lần đăng nhập mới và bỏ lần đang chờ
                    authFeedbackMessage = opened
                        ? $"Đã mở tab {label}. Chọn tài khoản, bấm đồng ý rồi quay lại tab game."
                        : $"Trình duyệt chặn tab mới. Chạm vào màn hình một lần nữa để mở trang {label}.";
                    string webCallback = await Return72WebLogin.WaitAsync(sid, TimeSpan.FromMinutes(8), () => webLoginSid == sid);
                    if (webLoginSid != sid) return;
                    webLoginSid = null;
                    if (string.IsNullOrEmpty(webCallback))
                    {
                        authFeedbackIsError = true;
                        authFeedbackMessage = $"Chưa nhận được kết quả đăng nhập {label}. Bấm lại nút để thử lần nữa.";
                        return;
                    }
                    OnDeepLinkActivated(webCallback);
                    return;
                }

                bool? enabled = await Return72SupabaseClient.IsProviderEnabledAsync(provider);
                if (enabled == false)
                {
                    authFeedbackIsError = true;
                    authFeedbackMessage = $"Đăng nhập {label} chưa được bật trên máy chủ. Hãy dùng email hoặc thử lại sau.";
                    return;
                }

                bool loopback = Return72OAuthLoopback.IsNeeded;
                var wait = loopback ? Return72OAuthLoopback.WaitForCallbackAsync(TimeSpan.FromMinutes(5)) : null;
                string oauthUrl = Return72SupabaseClient.GetOAuthAuthorizeUrl(provider, loopback ? Return72OAuthLoopback.RedirectUri : null);
                Application.OpenURL(oauthUrl);
                authFeedbackMessage = $"Đã mở trang {label}. Chọn tài khoản và bấm đồng ý, game sẽ tự đăng nhập.";
                Debug.Log($"[RETURN72 Supabase] Mở {label} OAuth: {oauthUrl}");

                if (wait != null)
                {
                    string callbackUrl = await wait;
                    if (string.IsNullOrEmpty(callbackUrl))
                    {
                        authFeedbackIsError = true;
                        authFeedbackMessage = $"Chưa nhận được kết quả đăng nhập {label}. Bấm lại nút để thử lần nữa.";
                        return;
                    }
                    OnDeepLinkActivated(callbackUrl);
                }
            }
            finally
            {
                socialLoginBusy = false;
            }
        }

        private async void OnDeepLinkActivated(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            var res = await Return72SupabaseClient.HandleDeepLinkAsync(url);
            if (string.IsNullOrEmpty(res.Message)) return;

            authFeedbackIsError = !res.Success;
            authFeedbackMessage = res.Message;
            if (!string.IsNullOrEmpty(res.Email))
            {
                authEmailInput = res.Email;
            }

            if (res.Success)
            {
                Debug.Log($"[RETURN72 DeepLink] Quay lại app & đăng nhập thành công: {res.Email}");
                StartCoroutine(EnterMemorialChamberAfterAuthRoutine());
            }
        }

        private async void Start()
        {
            ApplySceneAtmosphereAndLighting();
            RemoveGreyboxIfNeeded();
            EnsureGroundFloor();

            // Trong lúc chạy cảnh mở đầu (xe khách & đoàn sinh viên đi qua cầu -> Đăng nhập -> Hầm Vòm):
            // Khóa GameManager ở trạng thái Menu (Present2020s) và tạm tắt PlayerController/CharacterController của Hải
            // để Hải KHÔNG BAO GIỜ bị rơi tự do xuống hào nước hoặc kéo Camera lệch khỏi cảnh mở đầu!
            var hai = GameObject.Find("Hai");
            if (hai != null)
            {
                var vis = hai.transform.Find("Visual");
                if (vis != null) vis.gameObject.SetActive(false);

                var pc = hai.GetComponent<RETURN72.Player.PlayerController>();
                var cc = hai.GetComponent<CharacterController>();
                var pAnim = hai.GetComponent<RETURN72.Player.PlayerAnimation>();

                if (playOpeningOnStart)
                {
                    if (cc != null) cc.enabled = false;
                    hai.transform.position = new Vector3(0f, 0.24f, 11.5f);
                    if (pc != null) pc.enabled = false;
                    pAnim?.SetVisualVisible(false);

                    if (RETURN72.Core.GameManager.Instance != null)
                    {
                        RETURN72.Core.GameManager.Instance.SetTimelineEra(RETURN72.Core.TimelineEra.Present2020s, instant: true);
                        RETURN72.Core.GameManager.Instance.SetState(RETURN72.Core.GameState.Menu);
                    }
                }
                else
                {
                    // Chế độ kiểm tra (Cmd+Shift+K): đặt Hải đứng vững trên sân Thành cổ (0, 0.24, 11.5) ở thời Hiện tại 2020s
                    if (cc != null) cc.enabled = false;
                    hai.transform.position = new Vector3(0f, 0.24f, 11.5f);
                    if (cc != null) cc.enabled = true;
                    if (pc != null) pc.enabled = true;
                    if (RETURN72.Core.GameManager.Instance != null)
                    {
                        RETURN72.Core.GameManager.Instance.SetTimelineEra(RETURN72.Core.TimelineEra.Present2020s, instant: true);
                        RETURN72.Core.GameManager.Instance.SetState(RETURN72.Core.GameState.Playing);
                    }
                }
            }

            // Khóa màn hình chiều ngang khi chạy trên điện thoại (Android / iOS)
            Screen.orientation = ScreenOrientation.LandscapeLeft;

            // Nếu app được mở trực tiếp từ link xác nhận trong Mail (Cold Launch Deep Link) -> tự xử lý đăng nhập luôn
            if (!string.IsNullOrEmpty(Application.absoluteURL))
            {
                OnDeepLinkActivated(Application.absoluteURL);
            }

            // Tự động nạp lại tài khoản đã lưu từ lần chơi trước (nếu có) từ file JSON bền vững
            var savedAcc = Return72AuthStore.Instance.GetActiveAccount();
            if (savedAcc != null)
            {
                authEmailInput = savedAcc.email;
            }

            // Đặt ngay góc Camera khởi đầu thấp & bật thanh tiến độ ở khung hình đầu tiên để KHÔNG bị khựng/đứng yên lúc mới Play!
            Camera startCam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            if (startCam != null)
            {
                startCam.transform.position = new Vector3(0.0f, 0.85f, -35.5f);
                startCam.transform.rotation = Quaternion.Euler(-8.0f, 0f, 0f);
            }
            showIntroProgressBar = true;
            introProgressValue = 0f;
            introProgressLabel = "Đang tải Thành cổ Quảng Trị...";

            // Chỉ rebuild nếu trong scene chưa có sẵn đủ toàn bộ model mới nhất (tránh đứng hình 1-2 giây khi bấm Play!)
            models = CreateDefaultTourLayout();
            var existingSpawned = transform.Find(SpawnedContainerName);
            bool alreadyBuilt = existingSpawned != null
                && existingSpawned.childCount >= models.Count - 2
                && existingSpawned.Find("daituongniem") == null; // kiểm tra bên dưới theo tên chứa
            if (existingSpawned != null && existingSpawned.childCount >= models.Count - 2)
            {
                bool hasMonument = false;
                bool hasMuseum = false;
                foreach (Transform c in existingSpawned)
                {
                    if (c.name.IndexOf("daituongniem", StringComparison.OrdinalIgnoreCase) >= 0) hasMonument = true;
                    if (c.name.IndexOf("baotang_thanhco", StringComparison.OrdinalIgnoreCase) >= 0) hasMuseum = true;
                }
                alreadyBuilt = hasMonument && hasMuseum;
            }
            else
            {
                alreadyBuilt = false;
            }

            if (!alreadyBuilt)
            {
                await RebuildAllAsync();
            }

            if (playOpeningOnStart)
            {
                StartCoroutine(PlayOpeningRoutine());
            }
            else
            {
                // Chế độ kiểm tra: không có cảnh mở đầu nên tắt thanh tải ngay khi dựng xong
                showIntroProgressBar = false;
            }
        }

        /// <summary>
        /// Thiết kế bầu trời ban ngày dịu nhẹ đúng như ảnh chụp thực tế Thành cổ Quảng Trị:
        /// - Xanh nhạt pha trắng ngà, có gợn mây mỏng tự nhiên nhưng tuyệt đối KHÔNG có đĩa mặt trời chói.
        /// - Ánh sáng ban ngày trong trẻo làm nổi bật rêu phong trên cổng đá, lá sen và hàng cây.
        /// </summary>
        public void ApplySceneAtmosphereAndLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSkyTint;
            RenderSettings.ambientEquatorColor = skyHorizonColor;
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.40f, 0.36f, 1f);

            // Sương mù chân trời màu trắng xanh dịu (khớp màu đường chân trời ảnh thực)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = skyHorizonColor;
            RenderSettings.fogStartDistance = 65f;
            RenderSettings.fogEndDistance = 190f;

            // Ánh sáng ban ngày dịu nhẹ (Overcast Daylight) có đổ bóng người rõ nét nối liền ngay từ đế giày xuống mặt cầu đá
            var lights = FindObjectsByType<Light>();
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    l.color = new Color(0.98f, 0.97f, 0.94f, 1f);
                    l.intensity = 1.12f;
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.80f;
                    l.shadowBias = 0.005f;
                    l.shadowNormalBias = 0.01f;
                    l.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
                }
            }

            var cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = skyHorizonColor;
            }
        }

        // =========================================================================
        // KỊCH BẢN MỞ ĐẦU: XE KHÁCH CHẠY QUA -> CAM QUAY THEO ĐOÀN NGƯỜI VÀO HẾT CỔNG -> KHUNG ĐEN HIỆN CHỮ ĐÁ RETURN 72
        // =========================================================================
        private void LocateSceneActors()
        {
            walkers.Clear();
            busTransform = null;

            var spawned = transform.Find(SpawnedContainerName);
            Transform searchRoot = spawned != null ? spawned : transform;

            // 1. Đo chính xác từng milimet cao độ mặt đá lát của lòng cầu (duongdi_cau) trước khi đặt chân sinh viên
            resolvedWalkwaySurfaceY = MeasureExactBridgeWalkwaySurfaceY(searchRoot);

            int walkerIndex = 0;
            foreach (Transform child in searchRoot)
            {
                string n = child.name.ToLowerInvariant();
                if (n.Contains("xekhach"))
                {
                    busTransform = child;
                    // Đảm bảo xe khách luôn được nâng cao đủ để toàn bộ bánh xe nằm trên mặt sàn đường đi ngang (không bị chìm lốp)
                    if (busTransform.position.y < 0.28f)
                    {
                        Bounds b = CalculateHierarchyBounds(busTransform);
                        float lift = 0.28f - b.min.y;
                        busTransform.position += new Vector3(0f, lift, 0f);
                    }
                    PrepareBusWheelSpinMesh(busTransform);
                    SetupBusEngineAudio(busTransform);
                }
                else if (n.StartsWith("nam") || n.StartsWith("nu"))
                {
                    child.localRotation = Quaternion.identity;

                    // Bật đổ bóng thật (Cast Shadows) và updateWhenOffscreen cho SkinnedMeshRenderer
                    foreach (var r in child.GetComponentsInChildren<Renderer>(true))
                    {
                        r.shadowCastingMode = ShadowCastingMode.On;
                        r.receiveShadows = true;
                        if (r is SkinnedMeshRenderer smr)
                        {
                            smr.updateWhenOffscreen = true;
                        }
                    }

                    // Đo trực tiếp cao độ Y thực tế của các đỉnh đế giày (không dùng SkinnedMeshRenderer.bounds bị nở đệm!)
                    // rồi ép đế giày chạm khít 100% xuống mặt đá lát của cầu (resolvedWalkwaySurfaceY - 0.008m)!
                    float trueShoeBottomY = MeasureTrueShoeBottomWorldY(child);
                    float groundDelta = (resolvedWalkwaySurfaceY - 0.008f) - trueShoeBottomY;
                    child.position += new Vector3(0f, groundDelta, 0f);

                    var ws = new WalkerState
                    {
                        transform = child,
                        contactShadow = CreateGroundedContactShadow(searchRoot, child.name, child.position),
                        baseY = child.position.y,
                        phaseOffset = walkerIndex * 1.4f,
                        speedMultiplier = UnityEngine.Random.Range(0.95f, 1.06f)
                    };
                    PrepareProceduralWalkMesh(ws);
                    walkers.Add(ws);
                    walkerIndex++;
                }
                else if (n.Contains("duongdi") || n.Contains("thanhco") || n.Contains("congthanh"))
                {
                    // Đảm bảo mặt cầu đá và nền sân nhận bóng đổ của người đi
                    foreach (var r in child.GetComponentsInChildren<Renderer>(true))
                    {
                        r.receiveShadows = true;
                    }
                }
            }
        }

        /// <summary>
        /// Quét các đỉnh mặt sàn ở chính giữa lòng cầu (|worldX| < 1.4m, loại bỏ lan can) của duongdi_cau
        /// để lấy cao độ mặt đá lát chính xác tới từng milimet!
        /// </summary>
        private static float MeasureExactBridgeWalkwaySurfaceY(Transform searchRoot)
        {
            if (searchRoot == null) return 0.168f;
            float maxWalkwayY = float.MinValue;
            foreach (Transform child in searchRoot)
            {
                if (!child.name.ToLowerInvariant().Contains("duongdi_cau")) continue;
                foreach (var mf in child.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    Vector3[] verts = mf.sharedMesh.vertices;
                    Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 wp = l2w.MultiplyPoint3x4(verts[i]);
                        if (Mathf.Abs(wp.x) < 1.35f && wp.y < 0.65f && wp.y > maxWalkwayY)
                        {
                            maxWalkwayY = wp.y;
                        }
                    }
                }
            }
            return maxWalkwayY > float.MinValue ? maxWalkwayY : 0.168f;
        }

        /// <summary>
        /// Đo trực tiếp cao độ Y thấp nhất của các đỉnh đế giày nhân vật (BakeMesh với SkinnedMeshRenderer)
        /// thay vì dùng Renderer.bounds (vốn bị Unity đệm thêm 10-15cm dưới chân làm nhân vật lơ lửng!).
        /// </summary>
        private static float MeasureTrueShoeBottomWorldY(Transform charRoot)
        {
            float minY = float.MaxValue;
            var smr = charRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMesh != null)
            {
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                Vector3[] verts = baked.vertices;
                Matrix4x4 l2w = smr.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++)
                {
                    float wy = l2w.MultiplyPoint3x4(verts[i]).y;
                    if (wy < minY) minY = wy;
                }
                if (Application.isPlaying) Destroy(baked);
                else DestroyImmediate(baked);
                if (minY < float.MaxValue) return minY;
            }

            foreach (var mf in charRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Vector3[] verts = mf.sharedMesh.vertices;
                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++)
                {
                    float wy = l2w.MultiplyPoint3x4(verts[i]).y;
                    if (wy < minY) minY = wy;
                }
            }

            return minY < float.MaxValue ? minY : CalculateHierarchyBounds(charRoot).min.y;
        }

        private Transform CreateGroundedContactShadow(Transform parent, string ownerName, Vector3 worldPos)
        {
            if (sharedContactShadowMat == null)
            {
                const int sz = 64;
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    name = "Tex_PersonContactShadow",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var pixels = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    float dy = (y - half) / half;
                    for (int x = 0; x < sz; x++)
                    {
                        float dx = (x - half) / half;
                        float r2 = dx * dx + dy * dy;
                        // Bóng tiếp xúc chân đậm rõ ngay dưới 2 đế giày và tan mềm ra xung quanh
                        float a = r2 >= 1f ? 0f : Mathf.Exp(-2.8f * r2) * (1f - r2) * 0.72f;
                        pixels[y * sz + x] = new Color(0.03f, 0.04f, 0.06f, a);
                    }
                }
                tex.SetPixels(pixels);
                tex.Apply();

                sharedContactShadowMat = RETURN72.Core.Return72MobileGraphics.CreateSpriteMaterial("Mat_PersonContactShadow", Color.white, tex);
            }

            var shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowGo.name = $"ContactShadow_{ownerName}";
            shadowGo.transform.SetParent(parent, false);
            shadowGo.transform.position = new Vector3(worldPos.x, resolvedWalkwaySurfaceY + 0.015f, worldPos.z);
            shadowGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            shadowGo.transform.localScale = new Vector3(0.82f, 1.05f, 1f);
            var col = shadowGo.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var mr = shadowGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = sharedContactShadowMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return shadowGo.transform;
        }

        /// <summary>
        /// Tạo và gắn âm thanh động cơ Diesel + tiếng lốp xe khách lăn bánh thực tế (Procedural Diesel Bus Engine AudioClip)
        /// để khi xe khách chạy qua có tiếng nổ máy, rồ ga tăng tốc và nhỏ dần khi xe chạy xa!
        /// </summary>
        private void SetupBusEngineAudio(Transform busRoot)
        {
            if (busRoot == null) return;
            busAudioSource = busRoot.GetComponent<AudioSource>();
            if (busAudioSource == null)
            {
                busAudioSource = busRoot.gameObject.AddComponent<AudioSource>();
            }

            int sampleRate = 44100;
            int durationSeconds = 4;
            int sampleCount = sampleRate * durationSeconds;
            var samples = new float[sampleCount];

            // Tổng hợp tiếng động cơ xe khách 6 xi-lanh Diesel trầm ấm + tiếng lăn bánh trên mặt đường
            float phase1 = 0f, phase2 = 0f, phase3 = 0f, chugPhase = 0f;
            uint rngState = 1234567u;

            for (int i = 0; i < sampleCount; i++)
            {
                float dt = 1f / sampleRate;
                chugPhase += 2f * Mathf.PI * 14f * dt;
                float rpmJitter = 1f + Mathf.Sin(chugPhase) * 0.04f;

                phase1 += 2f * Mathf.PI * (52f * rpmJitter) * dt;
                phase2 += 2f * Mathf.PI * (104f * rpmJitter) * dt;
                phase3 += 2f * Mathf.PI * (156f * rpmJitter) * dt;

                // Sóng động cơ trầm
                float engineHarmonics =
                    Mathf.Sin(phase1) * 0.48f +
                    Mathf.Sin(phase2) * 0.28f +
                    Mathf.Sin(phase3) * 0.14f;
                // Làm giàu âm sắc (soft saturation) giống tiếng ống xả xe khách
                engineHarmonics = (float)Math.Tanh(engineHarmonics * 1.8f) * 0.55f;

                // Tiếng xì hơi / lốp xe ma sát mặt đường (filtered noise)
                rngState = rngState * 1664525u + 1013904223u;
                float whiteNoise = ((rngState & 0xFFFF) / 32768f) - 1f;
                float chugEnvelope = 0.65f + 0.35f * Mathf.Sin(chugPhase);
                float tireAndExhaust = whiteNoise * 0.18f * chugEnvelope;

                samples[i] = Mathf.Clamp(engineHarmonics + tireAndExhaust, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("BusDieselEngineLoop", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);

            busAudioSource.clip = clip;
            busAudioSource.loop = true;
            busAudioSource.playOnAwake = false;
            busAudioSource.spatialBlend = 0.65f; // Âm thanh 3D kết hợp 2D để nghe rõ tiếng xe chạy từ trái sang phải
            busAudioSource.minDistance = 8f;
            busAudioSource.maxDistance = 65f;
            busAudioSource.volume = 0.75f;
            busAudioSource.pitch = 0.85f; // Lúc đang nổ máy chờ (Idle)
            busAudioSource.Play();
        }

        /// <summary>
        /// Kết nối trực tiếp 4 object bánh xe 3D tách rời từ Blender (Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR) trong xekhach.glb:
        /// - Giữ nguyên 100% khung xe, thân xe và texture mâm/lốp gốc của xekhach.glb.
        /// - Cả 4 bánh xe xoay 360 độ đồng tâm tuyệt đối quanh trục bánh xe thực tế đã chuẩn hóa từ Blender.
        /// </summary>
        private void PrepareBusWheelSpinMesh(Transform busRoot)
        {
            busWheelHubSpokes.Clear();
            if (busRoot == null) return;

            // Xóa bỏ cụm mâm giả WheelSpinHubs cũ (nếu có từ phiên bản trước)
            foreach (var t in busRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name == "WheelSpinHubs")
                {
                    if (Application.isPlaying) Destroy(t.gameObject);
                    else DestroyImmediate(t.gameObject);
                }
            }

            // Tìm 4 bánh xe 3D thật đã được tách độc lập trong Blender (Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR)
            foreach (var t in busRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name.StartsWith("Wheel_", StringComparison.OrdinalIgnoreCase))
                {
                    busWheelHubSpokes.Add(t);
                }
            }
        }

        private void SpinBusWheels(float wheelAngleRadians)
        {
            float deg = -wheelAngleRadians * Mathf.Rad2Deg;
            for (int i = 0; i < busWheelHubSpokes.Count; i++)
            {
                if (busWheelHubSpokes[i] != null)
                {
                    busWheelHubSpokes[i].localRotation = Quaternion.Euler(0f, 0f, deg);
                }
            }
        }

        /// <summary>
        /// Kích hoạt bộ xương Rigify (35 bones) và 3 AnimationClip nhúng trong file .glb (Idle, Walk, Run)
        /// cho Hải và đoàn sinh viên (nam1..nam4.glb, nu1..nu9.glb).
        /// Trong lúc chờ xe khách rời cầu thì phát "Idle", khi bắt đầu bước qua cầu thì CrossFade sang "Walk".
        /// </summary>
        private static void PrepareProceduralWalkMesh(WalkerState ws)
        {
            if (ws.transform == null) return;

            // 1. Tìm Legacy Animation + clip Walk/Idle linh hoạt (hỗ trợ cả Editor Importer & glTFast Runtime trên iPhone)
            ws.legacyAnim = ws.transform.GetComponentInChildren<Animation>(true);
            ws.walkClipName = null;
            ws.idleClipName = null;

            if (ws.legacyAnim != null)
            {
                ws.legacyAnim.enabled = true;
                ws.legacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;
                ws.legacyAnim.wrapMode = WrapMode.Loop;

                var allClipNames = new List<string>();
                foreach (AnimationState st in ws.legacyAnim)
                {
                    if (st == null) continue;
                    st.wrapMode = WrapMode.Loop;
                    if (st.clip != null) st.clip.wrapMode = WrapMode.Loop;
                    allClipNames.Add(st.name);

                    string lower = st.name.ToLowerInvariant();
                    if (lower.Contains("walk")) ws.walkClipName = st.name;
                    else if (lower.Contains("idle")) ws.idleClipName = st.name;
                }

                // Nếu glTFast runtime đổi tên clip (vd: "Anim_0", "Anim_1", "Anim_2"), chọn clip số 2 (Walk) hoặc clip đầu tiên
                if (string.IsNullOrEmpty(ws.walkClipName) && allClipNames.Count > 0)
                {
                    ws.walkClipName = allClipNames.Count >= 2 ? allClipNames[1] : allClipNames[0];
                }

                if (!string.IsNullOrEmpty(ws.walkClipName))
                {
                    if (!string.IsNullOrEmpty(ws.idleClipName))
                    {
                        var idleState = ws.legacyAnim[ws.idleClipName];
                        if (idleState != null)
                        {
                            idleState.wrapMode = WrapMode.Loop;
                            idleState.normalizedTime = (ws.phaseOffset * 0.19f) % 1f;
                        }
                        ws.legacyAnim.Play(ws.idleClipName);
                    }
                    else
                    {
                        var walkState = ws.legacyAnim[ws.walkClipName];
                        if (walkState != null)
                        {
                            walkState.wrapMode = WrapMode.Loop;
                            walkState.speed = 0f;
                        }
                        ws.legacyAnim.Play(ws.walkClipName);
                    }

                    ws.isPlayingWalkClip = false;
                    return;
                }
            }

            // 2. Dự phòng chắc chắn 100% cho iPhone/Android: lấy trực tiếp các xương đùi/gối/tay của SkinnedMeshRenderer (Rigify)
            var smr = ws.transform.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.bones != null && smr.bones.Length > 0)
            {
                smr.updateWhenOffscreen = true;
                foreach (var b in smr.bones)
                {
                    if (b == null) continue;
                    string n = b.name.ToLowerInvariant();
                    if (n.Contains("thigh") && (n.EndsWith(".l") || n.Contains("_l") || n.Contains("left"))) { ws.boneThighL = b; ws.baseThighL = b.localRotation; }
                    else if (n.Contains("thigh") && (n.EndsWith(".r") || n.Contains("_r") || n.Contains("right"))) { ws.boneThighR = b; ws.baseThighR = b.localRotation; }
                    else if (n.Contains("shin") && (n.EndsWith(".l") || n.Contains("_l") || n.Contains("left"))) { ws.boneShinL = b; ws.baseShinL = b.localRotation; }
                    else if (n.Contains("shin") && (n.EndsWith(".r") || n.Contains("_r") || n.Contains("right"))) { ws.boneShinR = b; ws.baseShinR = b.localRotation; }
                    else if (n.Contains("upper_arm") && (n.EndsWith(".l") || n.Contains("_l") || n.Contains("left"))) { ws.boneArmL = b; ws.baseArmL = b.localRotation; }
                    else if (n.Contains("upper_arm") && (n.EndsWith(".r") || n.Contains("_r") || n.Contains("right"))) { ws.boneArmR = b; ws.baseArmR = b.localRotation; }
                    else if (n == "spine" || n == "def-spine") { ws.boneSpine = b; ws.baseSpine = b.localRotation; }
                }

                if (ws.boneThighL != null && ws.boneThighR != null)
                {
                    ws.hasProceduralBoneRig = true;
                    return;
                }
            }

            var mf = ws.transform.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            Mesh clone = Instantiate(mf.sharedMesh);
            clone.name = mf.sharedMesh.name + "_WalkingRuntime";
            mf.sharedMesh = clone;

            Vector3[] verts = clone.vertices;
            ws.runtimeMesh = clone;
            ws.baseVertices = verts;
            ws.workingVertices = (Vector3[])verts.Clone();

            var leftLeg = new List<int>();
            var rightLeg = new List<int>();
            var leftArm = new List<int>();
            var rightArm = new List<int>();

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                if (v.y < -0.05f)
                {
                    if (v.x < -0.005f) leftLeg.Add(i);
                    else if (v.x > 0.005f) rightLeg.Add(i);
                }
                else if (v.y > -0.05f && v.y < 0.48f)
                {
                    if (v.x < -0.18f) leftArm.Add(i);
                    else if (v.x > 0.18f) rightArm.Add(i);
                }
            }

            ws.leftLegIndices = leftLeg.ToArray();
            ws.rightLegIndices = rightLeg.ToArray();
            ws.leftArmIndices = leftArm.ToArray();
            ws.rightArmIndices = rightArm.ToArray();
        }

        /// <summary>
        /// Phát hoạt ảnh bước đi trên bộ xương Rigify (Walk / Run) đồng bộ tốc độ bước chân 1:1 với tốc độ di chuyển thực tế
        /// để tránh hiện tượng trượt chân / lướt bay trên mặt cầu.
        /// </summary>
        private static void DeformWalkerStep(WalkerState ws, float cyclePhase, float stepSpeedMetersPerSec = 1.42f)
        {
            if (ws.legacyAnim != null && !string.IsNullOrEmpty(ws.walkClipName))
            {
                var walkState = ws.legacyAnim[ws.walkClipName];
                if (walkState != null)
                {
                    walkState.wrapMode = WrapMode.Loop;
                    walkState.speed = Mathf.Clamp(stepSpeedMetersPerSec / 1.26f, 0.8f, 1.45f);
                }

                if (!ws.isPlayingWalkClip || !ws.legacyAnim.IsPlaying(ws.walkClipName))
                {
                    if (walkState != null && !ws.isPlayingWalkClip)
                    {
                        walkState.normalizedTime = (ws.phaseOffset * 0.23f) % 1f;
                    }
                    ws.legacyAnim.Play(ws.walkClipName);
                    ws.isPlayingWalkClip = true;
                }
                return;
            }

            // Dự phòng điều khiển trực tiếp xương đùi/gối/tay Rigify (đảm bảo KHÔNG BAO GIỜ bị bay/trượt trên iPhone!)
            if (ws.hasProceduralBoneRig)
            {
                float s = Mathf.Sin(cyclePhase);
                float c = Mathf.Cos(cyclePhase);
                float thighDeg = 28f * s;
                float shinLDeg = Mathf.Max(0f, -c) * 34f;
                float shinRDeg = Mathf.Max(0f,  c) * 34f;
                float armDeg   = 20f * s;

                if (ws.boneThighL != null) ws.boneThighL.localRotation = ws.baseThighL * Quaternion.Euler( thighDeg, 0f, 0f);
                if (ws.boneThighR != null) ws.boneThighR.localRotation = ws.baseThighR * Quaternion.Euler(-thighDeg, 0f, 0f);
                if (ws.boneShinL  != null) ws.boneShinL.localRotation  = ws.baseShinL  * Quaternion.Euler(-shinLDeg, 0f, 0f);
                if (ws.boneShinR  != null) ws.boneShinR.localRotation  = ws.baseShinR  * Quaternion.Euler(-shinRDeg, 0f, 0f);
                if (ws.boneArmL   != null) ws.boneArmL.localRotation   = ws.baseArmL   * Quaternion.Euler(-armDeg, 0f, 0f);
                if (ws.boneArmR   != null) ws.boneArmR.localRotation   = ws.baseArmR   * Quaternion.Euler( armDeg, 0f, 0f);
                if (ws.boneSpine  != null) ws.boneSpine.localRotation  = ws.baseSpine  * Quaternion.Euler(0f, s * 4.5f, 0f);
                return;
            }

            if (ws.runtimeMesh == null || ws.baseVertices == null) return;

            float sin = Mathf.Sin(cyclePhase);
            float cos = Mathf.Cos(cyclePhase);

            // Góc bước chân tối đa ~ 26 độ (0.45 rad) quanh khớp hông (hipY = -0.05)
            const float hipY = -0.05f;
            const float maxLegAngle = 0.44f;

            float leftAngle = sin * maxLegAngle;
            float rightAngle = -sin * maxLegAngle;

            float sinL = Mathf.Sin(leftAngle), cosL = Mathf.Cos(leftAngle);
            float sinR = Mathf.Sin(rightAngle), cosR = Mathf.Cos(rightAngle);

            // Khi chân đưa về phía trước thì hơi nhấc gối/bàn chân lên nhẹ
            float leftLift = Mathf.Max(0f, cos) * 0.06f;
            float rightLift = Mathf.Max(0f, -cos) * 0.06f;

            Vector3[] src = ws.baseVertices;
            Vector3[] dst = ws.workingVertices;

            // 1. Xoay chân trái quanh khớp hông
            int[] lIndices = ws.leftLegIndices;
            for (int k = 0; k < lIndices.Length; k++)
            {
                int idx = lIndices[k];
                Vector3 v = src[idx];
                float dy = v.y - hipY;
                float dz = v.z;
                // Xoay quanh trục X tại khớp hông, biên độ tăng dần từ hông xuống bàn chân
                float weight = Mathf.Clamp01((-dy) / 0.85f);
                float rotY = hipY + (dy * cosL - dz * sinL);
                float rotZ = (dy * sinL + dz * cosL);
                dst[idx] = new Vector3(v.x, Mathf.Lerp(v.y, rotY, weight) + leftLift * weight, Mathf.Lerp(v.z, rotZ, weight));
            }

            // 2. Xoay chân phải ngược pha với chân trái
            int[] rIndices = ws.rightLegIndices;
            for (int k = 0; k < rIndices.Length; k++)
            {
                int idx = rIndices[k];
                Vector3 v = src[idx];
                float dy = v.y - hipY;
                float dz = v.z;
                float weight = Mathf.Clamp01((-dy) / 0.85f);
                float rotY = hipY + (dy * cosR - dz * sinR);
                float rotZ = (dy * sinR + dz * cosR);
                dst[idx] = new Vector3(v.x, Mathf.Lerp(v.y, rotY, weight) + rightLift * weight, Mathf.Lerp(v.z, rotZ, weight));
            }

            // 3. Đánh tay nhẹ ngược chiều với chân
            int[] laIndices = ws.leftArmIndices;
            for (int k = 0; k < laIndices.Length; k++)
            {
                int idx = laIndices[k];
                Vector3 v = src[idx];
                float armWeight = Mathf.Clamp01((0.48f - v.y) / 0.50f);
                dst[idx] = new Vector3(v.x, v.y, v.z - sin * 0.12f * armWeight);
            }

            int[] raIndices = ws.rightArmIndices;
            for (int k = 0; k < raIndices.Length; k++)
            {
                int idx = raIndices[k];
                Vector3 v = src[idx];
                float armWeight = Mathf.Clamp01((0.48f - v.y) / 0.50f);
                dst[idx] = new Vector3(v.x, v.y, v.z + sin * 0.12f * armWeight);
            }

            ws.runtimeMesh.vertices = dst;
        }

        private IEnumerator PlayOpeningRoutine()
        {
            yield return null;
            ApplySceneAtmosphereAndLighting();
            LocateSceneActors();

#if UNITY_EDITOR
            // Tắt hiển thị các icon Gizmos (như icon bóng đèn, icon mặt trời của Directional Light) và lưới Grid trong Scene View
            // để không xuất hiện 2 biểu tượng mặt trời/bóng đèn trên màn hình như ảnh của bạn!
            if (UnityEditor.SceneView.lastActiveSceneView != null)
            {
                UnityEditor.SceneView.lastActiveSceneView.drawGizmos = false;
                UnityEditor.SceneView.lastActiveSceneView.showGrid = false;
            }
#endif

            Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.enabled = true;
            cam.gameObject.SetActive(true);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = atmosphereBackgroundColor;

            // GIAI ĐOẠN 1 (Vừa bấm Play): Camera đặt thấp sát mặt đường rồi ZOOM TIẾN + NÂNG CAO LIÊN TỤC ngay từ giây 0!
            Vector3 camStartLowPos = new Vector3(0.0f, 0.85f, -35.5f);
            Quaternion camStartLowRot = Quaternion.Euler(-8.0f, 0f, 0f);
            cam.transform.position = camStartLowPos;
            cam.transform.rotation = camStartLowRot;

            // Điểm giữa sau khi camera vừa nâng từ dưới lên vừa zoom tiến sát phía sau đoàn sinh viên
            Vector3 camMidRisePos = new Vector3(0.0f, 3.05f, -26.5f);
            Quaternion camMidRiseRot = Quaternion.Euler(4.0f, 0f, 0f);

            // Điểm cuối khi camera tiếp tục zoom tiến êm qua cầu hướng thẳng vào Cổng Thành & Đài Tưởng Niệm
            Vector3 camBridgeViewPos = new Vector3(0.0f, 3.55f, -17.0f);
            Quaternion camBridgeViewRot = Quaternion.Euler(5.5f, 0f, 0f);

            float elapsed = 0f;
            float walkElapsed = 0f;
            float currentBusSpeed = 0f;
            float busWheelAngle = 0f;
            float gateInsideZ = 2.8f;
            // Điểm giữa chặng đường (đầu cầu z = -22.2m -> cổng thành z = -2.2m => 1 nửa chặng đường là z = -12.2m)
            float walkerStartZ = -22.2f;
            float halfwayTriggerZ = -12.2f;

            // Bật thanh tiến độ ngay từ đầu (0%) cho tới đúng lúc Logo RETURN 72 hiện ra là đầy 100%
            showIntroProgressBar = true;
            introProgressValue = 0f;
            introProgressLabel = "Đang tải Thành cổ Quảng Trị...";
            showTitleLogoOverlay = false;
            showAuthOverlayUI = false;
            showAuthFormModal = false;

            // Ngay khi xe khách vừa bắt đầu chạy (elapsed >= busStartDelay) là đoàn sinh viên bước đi ngay lập tức!
            bool walkersStarted = false;
            bool titleSequenceStarted = false;

            while (true)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                // 1. Xe khách tăng tốc, bánh xe lăn tròn, tiếng động cơ rồ ga và chạy sang phải rời khỏi đầu cầu
                if (busTransform != null && elapsed >= busStartDelay)
                {
                    walkersStarted = true;
                    currentBusSpeed = Mathf.MoveTowards(currentBusSpeed, busMaxSpeed, busAcceleration * dt);
                    float moveDist = currentBusSpeed * dt;
                    busTransform.position += new Vector3(moveDist, 0f, 0f);

                    // Xoay bánh xe theo quãng đường di chuyển
                    busWheelAngle += moveDist / 0.48f;
                    SpinBusWheels(busWheelAngle);

                    // Điều chỉnh âm thanh động cơ: tăng Pitch khi rồ ga và giảm dần Volume khi xe chạy xa khỏi cầu
                    if (busAudioSource != null)
                    {
                        float speedRatio = Mathf.Clamp01(currentBusSpeed / busMaxSpeed);
                        busAudioSource.pitch = Mathf.Lerp(0.85f, 1.38f, speedRatio);
                        float distFromCenter = Mathf.Max(0f, busTransform.position.x - 6f);
                        busAudioSource.volume = Mathf.Clamp01(0.85f * (1f - distFromCenter / 42f));
                        if (busAudioSource.volume <= 0.01f && busAudioSource.isPlaying)
                        {
                            busAudioSource.Stop();
                        }
                    }
                }
                else if (elapsed >= busStartDelay)
                {
                    walkersStarted = true;
                }

                // 2. Xe vừa lăn bánh phát là đoàn sinh viên bước đi ngay lập tức!
                //    Khi người đi đầu đạt 1 NỬA CHẶNG ĐƯỜNG (z >= -12.2m) thì kích hoạt ngay chữ RETURN 72,
                //    trong khi cả đoàn vẫn tiếp tục bước đều vào Cổng Thành phía sau chữ!
                int insideGateCount = 0;
                bool firstWalkerReachedHalfway = false;
                if (walkersStarted)
                {
                    walkElapsed += dt;
                }

                if (walkers.Count > 0)
                {
                    for (int i = 0; i < walkers.Count; i++)
                    {
                        var w = walkers[i];
                        if (w.transform == null)
                        {
                            insideGateCount++;
                            continue;
                        }

                        Vector3 pos = w.transform.position;
                        if (walkersStarted)
                        {
                            if (pos.z < gateInsideZ)
                            {
                                // Tốc độ bước đi bộ tham quan thực tế (~1.42 m/s), khớp 1:1 với độ dài sải chân của Rigify Walk
                                float baseWalkSpeed = Mathf.Clamp(crowdWalkSpeed, 1.15f, 1.65f);
                                float stepSpeed = baseWalkSpeed * w.speedMultiplier;
                                pos.z += stepSpeed * dt;

                                // Khi đến gần cổng (z > -6.5m), thu hẹp hàng ngũ vào chính giữa vòm cổng
                                if (pos.z > -6.5f)
                                {
                                    pos.x = Mathf.MoveTowards(pos.x, 0f, 0.45f * dt);
                                }

                                // Ngay khi người đi đầu đi được 1 NỬA CHẶNG ĐƯỜNG (z >= -12.2m) -> thanh tiến độ đầy 100% và kích hoạt RETURN 72 luôn!
                                if (i == 0 && !titleSequenceStarted)
                                {
                                    float walkRatio = Mathf.Clamp01((pos.z - walkerStartZ) / Mathf.Max(0.01f, halfwayTriggerZ - walkerStartZ));
                                    introProgressValue = Mathf.Max(introProgressValue, walkRatio);
                                    introProgressLabel = walkRatio < 0.5f
                                        ? "Đang tiến vào Thành cổ Quảng Trị..."
                                        : "Đang mở ký ức 1972...";
                                }
                                if (pos.z >= halfwayTriggerZ - 0.08f)
                                {
                                    introProgressValue = 1.0f;
                                    firstWalkerReachedHalfway = true;
                                }

                                pos.y = w.baseY;
                                w.transform.position = pos;

                                // Giữ bóng tiếp xúc chân luôn bám sát dưới đế giày trên mặt cầu đá
                                if (w.contactShadow != null)
                                {
                                    w.contactShadow.position = new Vector3(pos.x, resolvedWalkwaySurfaceY + 0.015f, pos.z);
                                }

                                // Phát nhịp bước chân đồng bộ 1:1 với vận tốc di chuyển (không bị lướt/bay)
                                float walkPhase = walkElapsed * 6.0f * w.speedMultiplier + w.phaseOffset;
                                DeformWalkerStep(w, walkPhase, stepSpeed);
                            }
                            else
                            {
                                insideGateCount++;
                                w.transform.gameObject.SetActive(false);
                                if (w.contactShadow != null) w.contactShadow.gameObject.SetActive(false);
                            }
                        }
                    }
                }
                else
                {
                    firstWalkerReachedHalfway = true;
                    insideGateCount = 1;
                }

                // 3. Chuyển động Camera điện ảnh: Ngay từ giây 0 khi bấm Play, camera đi mượt TỪ DƯỚI LÊN TRÊN (Crane Up)
                //    trong 2.8 giây đầu, sau đó trượt tiến êm theo đoàn sinh viên hướng về phía Cổng Thành!
                if (elapsed <= 2.8f)
                {
                    float riseT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 2.8f));
                    cam.transform.position = Vector3.Lerp(camStartLowPos, camMidRisePos, riseT);
                    cam.transform.rotation = Quaternion.Slerp(camStartLowRot, camMidRiseRot, riseT);
                }
                else
                {
                    float trackT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 2.8f) / 6.5f));
                    cam.transform.position = Vector3.Lerp(camMidRisePos, camBridgeViewPos, trackT);
                    cam.transform.rotation = Quaternion.Slerp(camMidRiseRot, camBridgeViewRot, trackT);
                }

                // 4. NGAY KHI NGƯỜI ĐI ĐẦU ĐẠT 1 NỬA CHẶNG ĐƯỜNG:
                //    Chạy song song hiệu ứng màn lọc mờ + chữ đá RETURN 72 rơi xuống + hiện nút Đăng nhập,
                //    trong khi vòng lặp này vẫn chạy tiếp để cả đoàn bước tiếp vào cổng!
                if (firstWalkerReachedHalfway && !titleSequenceStarted)
                {
                    titleSequenceStarted = true;
                    StartCoroutine(TransitionToBlackAndSlamStoneTitleRoutine(cam));
                }

#if UNITY_EDITOR
                if (UnityEditor.SceneView.lastActiveSceneView != null)
                {
                    UnityEditor.SceneView.lastActiveSceneView.AlignViewToObject(cam.transform);
                }
#endif

                if (insideGateCount >= walkers.Count || elapsed > 36f)
                {
                    break;
                }

                yield return null;
            }
        }

        private IEnumerator TransitionToBlackAndSlamStoneTitleRoutine(Camera cam)
        {
            if (titleRootGo != null)
            {
                Destroy(titleRootGo);
            }

            Material stoneMat = ResolveStoneMaterial();

            // Đặt cụm tiêu đề & màn lọc mờ ở khoảng cách 0.90m ngay trước ống kính Camera (với tỷ lệ tương đương 0.90 / 6.8)
            // Vì mặt cầu gần nhất cũng cách Camera > 2.45m, nên đặt ở 0.90m giúp tấm màn lọc mờ nằm PHÍA TRƯỚC toàn bộ cây cầu (phủ kín 100% màn hình không bị cắt ngang cầu),
            // đồng thời chữ RETURN 72 và nút ĐĂNG NHẬP nằm phía trước tấm màn lọc nên sáng rõ rực rỡ!
            titleRootGo = new GameObject("CitadelBackdrop_StoneTitle_RETURN72");
            titleRootGo.transform.SetParent(cam.transform, false);
            const float nearPlaneDist = 0.90f;
            const float refDist = 6.8f;
            float scaleFactor = nearPlaneDist / refDist;
            titleRootGo.transform.localPosition = new Vector3(0f, 0.35f * scaleFactor, nearPlaneDist);
            titleRootGo.transform.localRotation = Quaternion.identity;
            titleRootGo.transform.localScale = Vector3.one * scaleFactor;

            // Tắt vòm trời ban ngày sáng để nền trời phía sau Cổng Thành chuyển sang màu tối điện ảnh, nhưng GIỮ NGUYÊN Cổng Thành, Tường Thành và Thành cổ phía sau!
            var floor = transform.Find(GroundFloorName);
            if (floor != null)
            {
                var skyDome = floor.Find("Realistic_QuangTri_SkyDome");
                if (skyDome != null) skyDome.gameObject.SetActive(false);
            }

            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.06f, 0.06f, 0.08f, 1f);
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 95f;

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f);

            // Hạ dịu ánh sáng môi trường xuống tông trầm để Cổng Thành và Thành cổ hiện lên uy nghiêm phía sau dòng chữ RETURN 72
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional)
                {
                    l.intensity = 0.45f;
                    l.color = new Color(0.85f, 0.72f, 0.58f, 1f);
                }
            }

            // 1. Tạo Tấm Lọc Mờ nhẹ phía sau (giữ khung cảnh Cổng Thành & Đài Tưởng Niệm uy nghiêm phía sau Logo)
            GameObject loginUi3D = CreateFrostedBlurOverlayQuad(titleRootGo.transform);
            if (loginUi3D != null) loginUi3D.SetActive(false);

            // Đồng bộ Scene View lần cuối
#if UNITY_EDITOR
            if (UnityEditor.SceneView.lastActiveSceneView != null)
            {
                UnityEditor.SceneView.lastActiveSceneView.AlignViewToObject(cam.transform);
            }
#endif

            // 2. Nạp Logo chính thức RETURN 72 (đã tách nền trong suốt) & chạy hiệu ứng giáng mạnh từ trên xuống
            LoadReturn72LogoTexture();
            // Đánh dấu thanh tiến độ ĐẦY 100% đúng lúc Logo hiện ra!
            introProgressValue = 1.0f;
            introProgressLabel = "Hoàn tất!";
            showTitleLogoOverlay = true;
            titleLogoSlamT = 0f;
            titleBackdropAlpha = 0f;

            float slamDuration = 0.42f;
            float elapsedSlam = 0f;
            while (elapsedSlam < slamDuration)
            {
                elapsedSlam += Time.deltaTime;
                titleLogoSlamT = Mathf.Clamp01(elapsedSlam / slamDuration);
                titleBackdropAlpha = Mathf.Clamp01(elapsedSlam / 0.35f);
                yield return null;
            }
            titleLogoSlamT = 1f;
            titleBackdropAlpha = 1f;

            // 3. Sau khi Logo RETURN 72 đã hiện xong -> ẩn thanh tiến độ, chỉ hiện 2 nút [Đăng nhập] và [Đăng ký]
            //    (Chỉ khi người dùng CLICK vào nút mới bật khung form Đăng nhập / Đăng ký!)
            yield return new WaitForSeconds(0.18f);
            showIntroProgressBar = false;
            showAuthOverlayUI = true;
            showAuthFormModal = false;
            authOverlayAlpha = 0f;
            while (authOverlayAlpha < 1f)
            {
                authOverlayAlpha = Mathf.MoveTowards(authOverlayAlpha, 1f, Time.deltaTime * 2.8f);
                yield return null;
            }
        }

        private void LoadReturn72LogoTexture()
        {
            if (return72LogoTex != null) return;
            return72LogoTex = Resources.Load<Texture2D>("RETURN72_Logo");
            if (return72LogoTex != null) return;

            string[] candidatePaths =
            {
                Path.Combine(Application.dataPath, "_RETURN72/Art/UI/RETURN72_Logo.png"),
                Path.Combine(Application.dataPath, "Resources/RETURN72_Logo.png")
            };
            foreach (string p in candidatePaths)
            {
                if (File.Exists(p))
                {
                    byte[] bytes = File.ReadAllBytes(p);
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (tex.LoadImage(bytes))
                    {
                        tex.filterMode = FilterMode.Bilinear;
                        tex.wrapMode = TextureWrapMode.Clamp;
                        return72LogoTex = tex;
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// Tạo tấm lọc mờ bán trong suốt (Frosted Vignette Filter) và trả về cụm Nút "Đăng nhập" + "Nếu chưa có tài khoản? Đăng ký"
        /// được kéo xuống gần cuối màn hình (y = -1.75f) để thông thoáng và chỉ bật lên sau khi RETURN 72 đã rơi xong!
        /// </summary>
        private GameObject CreateFrostedBlurOverlayQuad(Transform parent)
        {
            // Đặt tấm màn lọc mờ ngay phía sau chữ RETURN 72 (localPosition.z = 0.6f trong không gian titleRootGo, tức ~0.98m từ Camera)
            // Nhờ gần Camera hơn toàn bộ mặt cầu (> 2.45m), tấm màn che phủ kín 100% toàn màn hình từ đỉnh xuống đáy mà không bị mặt cầu cắt ngang!
            var filterQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            filterQuad.name = "FrostedBlurFilterOverlay_FullScreen";
            filterQuad.transform.SetParent(parent, false);
            filterQuad.transform.localPosition = new Vector3(0f, 0f, 0.6f);
            filterQuad.transform.localScale = new Vector3(45f, 30f, 1f);
            var col = filterQuad.GetComponent<Collider>();
            if (col != null) Destroy(col);

            // Dùng phông chữ Arial / Helvetica chuẩn của macOS hỗ trợ 100% tiếng Việt có dấu (Đăng nhập / Đăng ký)
            Font vnFont = RETURN72.UI.Return72Fonts.Vietnamese(96);

            // Kéo cụm nút Đăng nhập & Đăng ký xuống gần cuối màn hình (y = -1.75f thay vì -0.78f như cũ)
            var btn3DRoot = new GameObject("LoginUI_3DPreview").transform;
            btn3DRoot.SetParent(parent, false);
            btn3DRoot.localPosition = new Vector3(0f, -1.75f, 0f);

            var unlitShader = RETURN72.Core.Return72MobileGraphics.FindSafeUrpUnlitShader();

            // Khung viền vàng của nút "Đăng nhập" (nằm ở z = +0.10f)
            var btnPlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            btnPlate.name = "Btn_DangNhap_Border";
            btnPlate.transform.SetParent(btn3DRoot, false);
            btnPlate.transform.localPosition = new Vector3(0f, 0f, 0.10f);
            btnPlate.transform.localScale = new Vector3(2.45f, 0.58f, 0.02f);
            var bCol = btnPlate.GetComponent<Collider>();
            if (bCol != null) Destroy(bCol);

            var btnMat = new Material(unlitShader) { color = new Color(0.85f, 0.68f, 0.32f, 1f) };
            if (btnMat.HasProperty("_BaseColor")) btnMat.SetColor("_BaseColor", new Color(0.85f, 0.68f, 0.32f, 1f));
            btnPlate.GetComponent<MeshRenderer>().sharedMaterial = btnMat;

            // Mặt nền tối bên trong nút (nằm ở z = +0.06f, phía trước viền vàng để tạo khung viền sắc nét)
            var btnInner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            btnInner.name = "Btn_DangNhap_Inner";
            btnInner.transform.SetParent(btn3DRoot, false);
            btnInner.transform.localPosition = new Vector3(0f, 0f, 0.06f);
            btnInner.transform.localScale = new Vector3(2.35f, 0.48f, 0.02f);
            var biCol = btnInner.GetComponent<Collider>();
            if (biCol != null) Destroy(biCol);
            var btnInnerMat = new Material(unlitShader) { color = new Color(0.14f, 0.12f, 0.09f, 1f) };
            if (btnInnerMat.HasProperty("_BaseColor")) btnInnerMat.SetColor("_BaseColor", new Color(0.14f, 0.12f, 0.09f, 1f));
            btnInner.GetComponent<MeshRenderer>().sharedMaterial = btnInnerMat;

            // Chữ "Đăng nhập" đặt hẳn ra phía trước mặt nút (z = -0.08f) để hiển thị rõ nét 100%, không bị mặt nút che khuất như Ảnh 3!
            var btnTextGo = new GameObject("Txt_DangNhap");
            btnTextGo.transform.SetParent(btn3DRoot, false);
            btnTextGo.transform.localPosition = new Vector3(0f, 0.01f, -0.08f);
            var btnTm = btnTextGo.AddComponent<TextMesh>();
            btnTm.text = "ĐĂNG NHẬP";
            if (vnFont != null)
            {
                btnTm.font = vnFont;
                var mr = btnTextGo.GetComponent<MeshRenderer>();
                if (mr != null && vnFont.material != null) mr.sharedMaterial = vnFont.material;
            }
            btnTm.fontSize = 96;
            btnTm.characterSize = 0.028f;
            btnTm.anchor = TextAnchor.MiddleCenter;
            btnTm.alignment = TextAlignment.Center;
            btnTm.fontStyle = FontStyle.Bold;
            btnTm.color = new Color(0.98f, 0.90f, 0.66f, 1f);

            // Dòng chữ bên dưới: "Nếu chưa có tài khoản? Đăng ký" đặt ở y = -0.52f, z = -0.08f
            var regTextGo = new GameObject("Txt_ChuaCoTaiKhoan_DangKy");
            regTextGo.transform.SetParent(btn3DRoot, false);
            regTextGo.transform.localPosition = new Vector3(0f, -0.52f, -0.08f);
            var regTm = regTextGo.AddComponent<TextMesh>();
            regTm.text = "Nếu chưa có tài khoản? <color=#FFD97D><b>Đăng ký</b></color>";
            regTm.richText = true;
            if (vnFont != null)
            {
                regTm.font = vnFont;
                var mr = regTextGo.GetComponent<MeshRenderer>();
                if (mr != null && vnFont.material != null) mr.sharedMaterial = vnFont.material;
            }
            regTm.fontSize = 84;
            regTm.characterSize = 0.023f;
            regTm.anchor = TextAnchor.MiddleCenter;
            regTm.alignment = TextAlignment.Center;
            regTm.fontStyle = FontStyle.Bold;
            regTm.color = Color.white;

            // Tấm lọc mờ bán trong suốt (Frosted Dark Filter) phủ toàn màn hình phía sau chữ RETURN 72 và nút Đăng nhập
            var spriteShader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default") ?? unlitShader;
            var filterMat = new Material(spriteShader)
            {
                name = "Mat_FrostedDarkFilter",
                color = new Color(0.03f, 0.04f, 0.06f, 0.68f)
            };
            if (filterMat.HasProperty("_BaseColor")) filterMat.SetColor("_BaseColor", new Color(0.03f, 0.04f, 0.06f, 0.68f));
            filterQuad.GetComponent<MeshRenderer>().sharedMaterial = filterMat;

            return btn3DRoot.gameObject;
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void EnsureAuthUiTextures()
        {
            if (blurVignetteTex != null) return;
            blurVignetteTex     = MakeSolidTex(new Color(0.03f, 0.04f, 0.06f, 0.55f));
            buttonGoldTex       = MakeSolidTex(new Color(0.76f, 0.58f, 0.24f, 0.96f));
            buttonGoldHoverTex  = MakeSolidTex(new Color(0.88f, 0.69f, 0.30f, 1.00f));
            authCardBgTex       = MakeSolidTex(new Color(0.07f, 0.08f, 0.11f, 0.90f));
            authInputBgTex      = MakeSolidTex(new Color(0.13f, 0.14f, 0.18f, 0.96f));
            authTabActiveTex    = MakeSolidTex(new Color(0.22f, 0.18f, 0.12f, 0.98f));
            authTabInactiveTex  = MakeSolidTex(new Color(0.10f, 0.11f, 0.14f, 0.85f));
            facebookBtnTex      = MakeSolidTex(new Color(0.09f, 0.47f, 0.95f, 0.98f));
            facebookBtnHoverTex = MakeSolidTex(new Color(0.16f, 0.54f, 1.00f, 1.00f));
            googleBtnTex        = MakeSolidTex(new Color(0.97f, 0.97f, 0.98f, 0.98f));
            googleBtnHoverTex   = MakeSolidTex(new Color(1.00f, 1.00f, 1.00f, 1.00f));
            progressTrackTex    = MakeSolidTex(new Color(0.08f, 0.09f, 0.12f, 0.82f));
            progressFillTex     = MakeSolidTex(new Color(0.88f, 0.70f, 0.30f, 0.98f));
        }

        private async void HandleEmailAuthSubmit()
        {
            if (isAuthRequestInFlight) return;
            isAuthRequestInFlight = true;
            authFeedbackIsError = false;
            authFeedbackMessage = isRegisterMode ? "Đang tạo tài khoản..." : "Đang đăng nhập...";

            try
            {
                CloudAuthResult res = isRegisterMode
                    ? await Return72SupabaseClient.SignUpWithMailAsync(authEmailInput, authPasswordInput, authConfirmPasswordInput)
                    : await Return72SupabaseClient.SignInWithMailAsync(authEmailInput, authPasswordInput);

                authFeedbackIsError = !res.Success;
                authFeedbackMessage = res.Message;

                if (res.Success && res.Account != null)
                {
                    Return72AuthStore.Instance.SaveActivePlayerProgress(
                        chapter: res.Account.currentChapter,
                        sceneName: gameObject.scene.name,
                        checkpointId: "cong_thanh_quang_tri",
                        playerPos: Vector3.zero,
                        addPlayTimeSeconds: 0f
                    );
                    if (!string.IsNullOrEmpty(res.AccessToken) && !string.IsNullOrEmpty(res.UserId))
                    {
                        await Return72SupabaseClient.UpsertCloudSaveAsync(res.AccessToken, res.UserId, Return72AuthStore.Instance.GetActiveAccount());
                    }
                    Debug.Log($"[RETURN72 Supabase] {(isRegisterMode ? "Đăng ký" : "Đăng nhập")} thành công: {res.Email} | UID: {res.UserId}");
                }

                // Khi đăng nhập (hoặc đăng ký có phiên ngay) thành công -> tự động chuyển vào Hầm Vòm "Hành trang người lính"!
                if (res.Success && res.NeedsEmailConfirmation)
                {
                    isOtpVerificationStep = true;
                    otpPendingEmail = Return72AuthStore.NormalizeEmail(authEmailInput);
                    otpCodeInput = "";
                }
                else if (!isRegisterMode && !res.Success && !string.IsNullOrEmpty(res.Message)
                    && res.Message.IndexOf("OTP", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    isOtpVerificationStep = true;
                    otpPendingEmail = Return72AuthStore.NormalizeEmail(authEmailInput);
                    otpCodeInput = "";
                }
                else if (res.Success && !res.NeedsEmailConfirmation)
                {
                    StartCoroutine(EnterMemorialChamberAfterAuthRoutine());
                }
            }
            catch (Exception ex)
            {
                authFeedbackIsError = true;
                authFeedbackMessage = "Lỗi kết nối máy chủ: " + ex.Message;
            }
            finally
            {
                isAuthRequestInFlight = false;
            }
        }

        private async void HandleVerifyOtpSubmit()
        {
            if (isAuthRequestInFlight) return;
            isAuthRequestInFlight = true;
            authFeedbackIsError = false;
            authFeedbackMessage = "Đang xác thực mã OTP 6 số...";

            try
            {
                string targetEmail = string.IsNullOrEmpty(otpPendingEmail) ? authEmailInput : otpPendingEmail;
                CloudAuthResult res = await Return72SupabaseClient.VerifyEmailOtpAsync(targetEmail, otpCodeInput);
                authFeedbackIsError = !res.Success;
                authFeedbackMessage = res.Message;

                if (res.Success && res.Account != null)
                {
                    Return72AuthStore.Instance.SaveActivePlayerProgress(
                        chapter: res.Account.currentChapter,
                        sceneName: gameObject.scene.name,
                        checkpointId: "cong_thanh_quang_tri",
                        playerPos: Vector3.zero,
                        addPlayTimeSeconds: 0f
                    );
                    if (!string.IsNullOrEmpty(res.AccessToken) && !string.IsNullOrEmpty(res.UserId))
                    {
                        await Return72SupabaseClient.UpsertCloudSaveAsync(res.AccessToken, res.UserId, Return72AuthStore.Instance.GetActiveAccount());
                    }
                    isOtpVerificationStep = false;
                    otpCodeInput = "";
                    Debug.Log($"[RETURN72 Supabase] Xác thực OTP thành công: {res.Email} | UID: {res.UserId}");
                    StartCoroutine(EnterMemorialChamberAfterAuthRoutine());
                }
            }
            catch (Exception ex)
            {
                authFeedbackIsError = true;
                authFeedbackMessage = "Lỗi xác thực OTP: " + ex.Message;
            }
            finally
            {
                isAuthRequestInFlight = false;
            }
        }

        private async void HandleResendOtpSubmit()
        {
            if (isAuthRequestInFlight) return;
            isAuthRequestInFlight = true;
            authFeedbackIsError = false;
            authFeedbackMessage = "Đang gửi lại mã OTP 6 số...";

            try
            {
                string targetEmail = string.IsNullOrEmpty(otpPendingEmail) ? authEmailInput : otpPendingEmail;
                CloudAuthResult res = await Return72SupabaseClient.ResendEmailOtpAsync(targetEmail);
                authFeedbackIsError = !res.Success;
                authFeedbackMessage = res.Message;
            }
            catch (Exception ex)
            {
                authFeedbackIsError = true;
                authFeedbackMessage = "Lỗi gửi lại OTP: " + ex.Message;
            }
            finally
            {
                isAuthRequestInFlight = false;
            }
        }

        private async void HandleRequestPasswordResetSubmit()
        {
            if (isAuthRequestInFlight) return;
            isAuthRequestInFlight = true;
            authFeedbackIsError = false;
            authFeedbackMessage = "Đang gửi mã OTP đặt lại mật khẩu...";

            try
            {
                string targetEmail = string.IsNullOrEmpty(otpPendingEmail) ? authEmailInput : otpPendingEmail;
                CloudAuthResult res = await Return72SupabaseClient.RequestPasswordResetAsync(targetEmail);
                authFeedbackIsError = !res.Success;
                authFeedbackMessage = res.Message;

                if (res.Success)
                {
                    otpPendingEmail = Return72AuthStore.NormalizeEmail(targetEmail);
                    isForgotPasswordOtpSent = true;
                }
            }
            catch (Exception ex)
            {
                authFeedbackIsError = true;
                authFeedbackMessage = "Lỗi gửi mã đặt lại mật khẩu: " + ex.Message;
            }
            finally
            {
                isAuthRequestInFlight = false;
            }
        }

        private async void HandleConfirmPasswordResetSubmit()
        {
            if (isAuthRequestInFlight) return;
            isAuthRequestInFlight = true;
            authFeedbackIsError = false;
            authFeedbackMessage = "Đang xác nhận mã OTP & cập nhật mật khẩu mới...";

            try
            {
                string targetEmail = string.IsNullOrEmpty(otpPendingEmail) ? authEmailInput : otpPendingEmail;
                CloudAuthResult res = await Return72SupabaseClient.VerifyRecoveryOtpAndResetPasswordAsync(
                    targetEmail,
                    otpCodeInput,
                    resetNewPasswordInput,
                    resetConfirmPasswordInput
                );

                authFeedbackIsError = !res.Success;
                authFeedbackMessage = res.Message;

                if (res.Success && res.Account != null)
                {
                    Return72AuthStore.Instance.SaveActivePlayerProgress(
                        chapter: res.Account.currentChapter,
                        sceneName: gameObject.scene.name,
                        checkpointId: "cong_thanh_quang_tri",
                        playerPos: Vector3.zero,
                        addPlayTimeSeconds: 0f
                    );
                    if (!string.IsNullOrEmpty(res.AccessToken) && !string.IsNullOrEmpty(res.UserId))
                    {
                        await Return72SupabaseClient.UpsertCloudSaveAsync(res.AccessToken, res.UserId, Return72AuthStore.Instance.GetActiveAccount());
                    }

                    isForgotPasswordMode = false;
                    isForgotPasswordOtpSent = false;
                    otpCodeInput = "";
                    resetNewPasswordInput = "";
                    resetConfirmPasswordInput = "";
                    authPasswordInput = "";
                    Debug.Log($"[RETURN72 Supabase] Đặt lại mật khẩu thành công: {res.Email} | UID: {res.UserId}");
                    StartCoroutine(EnterMemorialChamberAfterAuthRoutine());
                }
            }
            catch (Exception ex)
            {
                authFeedbackIsError = true;
                authFeedbackMessage = "Lỗi đặt lại mật khẩu: " + ex.Message;
            }
            finally
            {
                isAuthRequestInFlight = false;
            }
        }

        public void DismissIntroAndAuthOverlay()
        {
            StopAllCoroutines();
            showTitleLogoOverlay = false;
            showAuthOverlayUI = false;
            showAuthFormModal = false;
            showIntroProgressBar = false;
            authOverlayAlpha = 0f;
            if (titleRootGo != null)
            {
                Destroy(titleRootGo);
                titleRootGo = null;
            }
            if (busAudioSource != null && busAudioSource.isPlaying)
            {
                busAudioSource.Stop();
            }
        }

        private IEnumerator EnterMemorialChamberAfterAuthRoutine()
        {
            yield return new WaitForSeconds(0.55f);

            // Thu thập danh sách Hải + 4 bạn sinh viên trước khi tắt Coroutine mở đầu
            var studentTransforms = new List<Transform>();
            for (int i = 0; i < walkers.Count; i++)
            {
                if (walkers[i] != null && walkers[i].transform != null)
                {
                    studentTransforms.Add(walkers[i].transform);
                }
            }

            DismissIntroAndAuthOverlay();

            var chamber = GetComponent<MemorialChamberSequence>();
            if (chamber == null) chamber = gameObject.AddComponent<MemorialChamberSequence>();

            Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            chamber.BeginChamberSequence(cam, studentTransforms);
        }

        private void OnGUI()
        {
            EnsureAuthUiTextures();

            // Chuẩn hóa tỷ lệ UI cho màn hình ĐT chiều ngang (Reference 1280 x 720, tự động scale sắc nét cả trên MacBook Retina 2x & điện thoại!)
            float uiScale = Mathf.Max(0.45f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));

            float sw = Screen.width / uiScale;
            float sh = Screen.height / uiScale;
            Color prevColor = GUI.color;

            // =========================================================================
            // 1. THANH TIẾN ĐỘ PHẦN MỞ ĐẦU (To rõ cho điện thoại ngang, chạy 0% -> 100% đúng lúc hiện Logo)
            // =========================================================================
            if (showIntroProgressBar)
            {
                float barW = Mathf.Clamp(sw * 0.56f, 520f, 760f);
                float barH = 20f;
                float barX = (sw - barW) * 0.5f;
                float barY = sh - 74f;

                var progLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 20,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                progLabelStyle.normal.textColor = new Color(0.96f, 0.92f, 0.80f, 0.96f);

                int pct = Mathf.RoundToInt(Mathf.Clamp01(introProgressValue) * 100f);
                GUI.Label(new Rect(barX, barY - 34f, barW, 28f), $"{introProgressLabel}  ({pct}%)", progLabelStyle);

                GUI.color = new Color(0.86f, 0.69f, 0.32f, 0.90f);
                GUI.DrawTexture(new Rect(barX - 2f, barY - 2f, barW + 4f, barH + 4f), Texture2D.whiteTexture);

                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(barX, barY, barW, barH), progressTrackTex);

                float fillW = Mathf.Max(6f, barW * Mathf.Clamp01(introProgressValue));
                GUI.DrawTexture(new Rect(barX, barY, fillW, barH), progressFillTex);

                GUI.color = prevColor;
            }

            // =========================================================================
            // 2. LOGO RETURN 72 CHÍNH THỨC
            //    - Chưa click: Logo to, hạ thấp giữa màn hình ngay trên 2 nút [ĐĂNG NHẬP] / [ĐĂNG KÝ]
            //    - Đã click: Tự nâng lên trên gọn gàng để Khung Đăng nhập/Đăng ký to rõ bên dưới!
            // =========================================================================
            float logoBottomY = sh * 0.45f;
            if (showTitleLogoOverlay)
            {
                LoadReturn72LogoTexture();

                GUI.color = new Color(1f, 1f, 1f, titleBackdropAlpha * 0.62f);
                GUI.DrawTexture(new Rect(0f, 0f, sw, sh), blurVignetteTex);

                float aspect = (return72LogoTex != null && return72LogoTex.height > 0)
                    ? (float)return72LogoTex.width / return72LogoTex.height
                    : (849f / 502f);

                float maxLogoH = showAuthFormModal ? 195f : 310f;
                float maxLogoW = showAuthFormModal ? 380f : 560f;
                float logoH = Mathf.Min(maxLogoH, maxLogoW / aspect);
                float logoW = logoH * aspect;

                float targetLogoY = showAuthFormModal ? 22f : Mathf.Clamp(sh * 0.20f, 110f, 180f);

                float easeT = titleLogoSlamT * titleLogoSlamT * (3f - 2f * titleLogoSlamT);
                float scalePop = Mathf.Lerp(1.30f, 1.0f, easeT);
                float drawW = logoW * scalePop;
                float drawH = logoH * scalePop;
                float drawX = (sw - drawW) * 0.5f;
                float drawY = Mathf.Lerp(-drawH, targetLogoY, easeT);

                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(titleLogoSlamT * 1.6f));
                if (return72LogoTex != null)
                {
                    GUI.DrawTexture(new Rect(drawX, drawY, drawW, drawH), return72LogoTex, ScaleMode.ScaleToFit, true);
                }
                logoBottomY = targetLogoY + logoH;
                GUI.color = prevColor;
            }

            // =========================================================================
            // 3. NÚT [ĐĂNG NHẬP] & [ĐĂNG KÝ] + KHUNG ĐĂNG NHẬP TO RÕ CHO ĐIỆN THOẠI NGANG
            // =========================================================================
            if (!showAuthOverlayUI || authOverlayAlpha <= 0.01f)
            {
                GUI.matrix = prevMatrix;
                return;
            }

            GUI.color = new Color(1f, 1f, 1f, authOverlayAlpha);

            // --- TRẠNG THÁI A: Chưa click -> 1 nút duy nhất "ĐĂNG NHẬP VÀO" to rõ chuẩn cảm ứng điện thoại ---
            if (!showAuthFormModal)
            {
                float btnW = 300f;
                float btnH = 68f;
                float startX = (sw - btnW) * 0.5f;
                float btnY = Mathf.Clamp(logoBottomY + 36f, sh * 0.68f, sh - btnH - 44f);

                var loginEntryStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 25,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                loginEntryStyle.normal.background = buttonGoldTex;
                loginEntryStyle.hover.background = buttonGoldHoverTex;
                loginEntryStyle.normal.textColor = new Color(0.08f, 0.06f, 0.03f, 1f);
                loginEntryStyle.hover.textColor = Color.black;

                GUI.color = new Color(0.95f, 0.78f, 0.36f, authOverlayAlpha);
                GUI.DrawTexture(new Rect(startX - 3f, btnY - 3f, btnW + 6f, btnH + 6f), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, authOverlayAlpha);
                if (GUI.Button(new Rect(startX, btnY, btnW, btnH), "ĐĂNG NHẬP VÀO", loginEntryStyle))
                {
                    isRegisterMode = false;
                    showAuthFormModal = true;
                    authFeedbackMessage = "";
                }

                GUI.color = prevColor;
                GUI.matrix = prevMatrix;
                return;
            }

            // --- TRẠNG THÁI B: Khung Đăng nhập / Đăng ký LỚN, RÕ NÉT, DỄ BẤM TRÊN ĐIỆN THOẠI NGANG ---
            float cardW = Mathf.Clamp(sw * 0.72f, 820f, 940f);
            float cardH = (isForgotPasswordMode && isForgotPasswordOtpSent)
                ? 488f
                : (isRegisterMode ? 446f : 408f);
            float cardX = (sw - cardW) * 0.5f;
            float cardY = Mathf.Clamp(logoBottomY + 18f, 185f, Mathf.Max(120f, sh - cardH - 18f));

            GUI.color = new Color(0.88f, 0.71f, 0.34f, authOverlayAlpha * 0.95f);
            GUI.DrawTexture(new Rect(cardX - 3f, cardY - 3f, cardW + 6f, cardH + 6f), Texture2D.whiteTexture);

            GUI.color = new Color(1f, 1f, 1f, authOverlayAlpha);
            GUI.DrawTexture(new Rect(cardX, cardY, cardW, cardH), authCardBgTex);

            float pad = 28f;

            // Nút đóng (✕) to dễ bấm trên màn cảm ứng
            var closeStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            closeStyle.normal.background = authTabInactiveTex;
            closeStyle.hover.background = authTabActiveTex;
            closeStyle.normal.textColor = new Color(0.88f, 0.88f, 0.92f, 1f);
            closeStyle.hover.textColor = Color.white;
            if (GUI.Button(new Rect(cardX + cardW - 44f, cardY + 10f, 34f, 34f), "X", closeStyle))
            {
                showAuthFormModal = false;
                authFeedbackMessage = "";
            }

            var tabActiveStyle = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            tabActiveStyle.normal.background = authTabActiveTex;
            tabActiveStyle.hover.background = authTabActiveTex;
            tabActiveStyle.normal.textColor = new Color(0.99f, 0.88f, 0.56f, 1f);
            tabActiveStyle.hover.textColor = Color.white;

            var tabInactiveStyle = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleCenter };
            tabInactiveStyle.normal.background = authTabInactiveTex;
            tabInactiveStyle.hover.background = authTabActiveTex;
            tabInactiveStyle.normal.textColor = new Color(0.75f, 0.76f, 0.80f, 1f);
            tabInactiveStyle.hover.textColor = Color.white;

            var fieldLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            fieldLabelStyle.normal.textColor = new Color(0.90f, 0.88f, 0.82f, 1f);

            var inputStyle = new GUIStyle(GUI.skin.textField) { fontSize = 19, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 14, 6, 6) };
            inputStyle.normal.background = authInputBgTex;
            inputStyle.focused.background = authInputBgTex;
            inputStyle.hover.background = authInputBgTex;
            inputStyle.normal.textColor = Color.white;
            inputStyle.focused.textColor = Color.white;

            var placeholderStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(15, 8, 0, 0) };
            placeholderStyle.normal.textColor = new Color(0.55f, 0.57f, 0.62f, 0.9f);

            var submitStyle = new GUIStyle(GUI.skin.button) { fontSize = 21, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            submitStyle.normal.background = buttonGoldTex;
            submitStyle.hover.background = buttonGoldHoverTex;
            submitStyle.normal.textColor = new Color(0.08f, 0.06f, 0.03f, 1f);
            submitStyle.hover.textColor = Color.black;

            var googleStyle = new GUIStyle(GUI.skin.button) { fontSize = 19, fontStyle = FontStyle.Bold, richText = true, alignment = TextAnchor.MiddleCenter };
            googleStyle.normal.background = googleBtnTex;
            googleStyle.hover.background = googleBtnHoverTex;
            googleStyle.normal.textColor = new Color(0.14f, 0.14f, 0.16f, 1f);
            googleStyle.hover.textColor = Color.black;

            var fbStyle = new GUIStyle(GUI.skin.button) { fontSize = 19, fontStyle = FontStyle.Bold, richText = true, alignment = TextAnchor.MiddleCenter };
            fbStyle.normal.background = facebookBtnTex;
            fbStyle.hover.background = facebookBtnHoverTex;
            fbStyle.normal.textColor = Color.white;
            fbStyle.hover.textColor = Color.white;

            var fbMsgStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            fbMsgStyle.normal.textColor = authFeedbackIsError
                ? new Color(1.0f, 0.46f, 0.42f, 1f)
                : new Color(0.55f, 0.96f, 0.62f, 1f);

            // === BỐ CỤC 2 CỘT NGANG CHUẨN MOBILE LANDSCAPE ===
            float leftW = (cardW - pad * 3f) * 0.58f;
            float rightW = (cardW - pad * 3f) * 0.42f;
            float leftX = cardX + pad;
            float rightX = leftX + leftW + pad;
            float curY = cardY + 20f;

            // Tab Đăng nhập / Đăng ký
            float tabW = leftW * 0.5f;
            if (GUI.Button(new Rect(leftX, curY, tabW - 3f, 44f), "Đăng nhập", (isRegisterMode || isForgotPasswordMode) ? tabInactiveStyle : tabActiveStyle))
            {
                isRegisterMode = false;
                isOtpVerificationStep = false;
                isForgotPasswordMode = false;
                isForgotPasswordOtpSent = false;
                otpCodeInput = "";
                authFeedbackMessage = "";
            }
            if (GUI.Button(new Rect(leftX + tabW + 3f, curY, tabW - 3f, 44f), "Đăng ký", isRegisterMode ? tabActiveStyle : tabInactiveStyle))
            {
                isRegisterMode = true;
                isOtpVerificationStep = false;
                isForgotPasswordMode = false;
                isForgotPasswordOtpSent = false;
                otpCodeInput = "";
                authFeedbackMessage = "";
            }
            curY += 56f;

            if (isForgotPasswordMode)
            {
                var resetHeaderStyle = new GUIStyle(fieldLabelStyle)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold
                };
                resetHeaderStyle.normal.textColor = new Color(0.99f, 0.88f, 0.56f, 1f);
                GUI.Label(new Rect(leftX, curY, leftW, 26f), "ĐẶT LẠI MẬT KHẨU", resetHeaderStyle);
                curY += 28f;

                if (!isForgotPasswordOtpSent)
                {
                    var resetDescStyle = new GUIStyle(fieldLabelStyle)
                    {
                        fontSize = 15,
                        wordWrap = true,
                        fontStyle = FontStyle.Normal
                    };
                    resetDescStyle.normal.textColor = new Color(0.90f, 0.88f, 0.80f, 1f);
                    GUI.Label(new Rect(leftX, curY, leftW, 42f), "Nhập tài khoản email của bạn để nhận mã OTP 6 số đặt lại mật khẩu:", resetDescStyle);
                    curY += 46f;

                    GUI.Label(new Rect(leftX, curY, leftW, 24f), "Tài khoản Email", fieldLabelStyle);
                    curY += 24f;
                    Rect emailRect = new Rect(leftX, curY, leftW, 44f);
                    authEmailInput = GUI.TextField(emailRect, authEmailInput, 64, inputStyle);
                    if (string.IsNullOrEmpty(authEmailInput)) GUI.Label(emailRect, "tenban@gmail.com", placeholderStyle);
                    curY += 56f;

                    if (GUI.Button(new Rect(leftX, curY, leftW, 52f), "GỬI MÃ OTP ĐẶT LẠI MẬT KHẨU", submitStyle))
                    {
                        otpPendingEmail = Return72AuthStore.NormalizeEmail(authEmailInput);
                        HandleRequestPasswordResetSubmit();
                    }
                    curY += 62f;

                    float halfBtnW = (leftW - 10f) * 0.5f;
                    if (GUI.Button(new Rect(leftX, curY, halfBtnW, 42f), "Đã có mã OTP", tabInactiveStyle))
                    {
                        string norm = Return72AuthStore.NormalizeEmail(authEmailInput);
                        if (string.IsNullOrEmpty(norm) || !Return72AuthStore.IsValidMailFormat(norm))
                        {
                            authFeedbackIsError = true;
                            authFeedbackMessage = "Vui lòng nhập email hợp lệ trước.";
                        }
                        else
                        {
                            otpPendingEmail = norm;
                            isForgotPasswordOtpSent = true;
                            authFeedbackMessage = "";
                        }
                    }
                    if (GUI.Button(new Rect(leftX + halfBtnW + 10f, curY, halfBtnW, 42f), "Quay lại đăng nhập", tabInactiveStyle))
                    {
                        isForgotPasswordMode = false;
                        isForgotPasswordOtpSent = false;
                        authFeedbackMessage = "";
                    }
                }
                else
                {
                    var otpInfoStyle = new GUIStyle(fieldLabelStyle)
                    {
                        fontSize = 14,
                        wordWrap = true,
                        fontStyle = FontStyle.Normal
                    };
                    otpInfoStyle.normal.textColor = new Color(0.95f, 0.88f, 0.70f, 1f);
                    GUI.Label(new Rect(leftX, curY, leftW, 22f), $"Email nhận mã: <b>{otpPendingEmail}</b>", otpInfoStyle);
                    curY += 24f;

                    GUI.Label(new Rect(leftX, curY, leftW, 22f), "Mã OTP khôi phục (6 chữ số)", fieldLabelStyle);
                    curY += 22f;
                    var otpInputStyle = new GUIStyle(inputStyle)
                    {
                        fontSize = 22,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleCenter
                    };
                    Rect otpRect = new Rect(leftX, curY, leftW, 42f);
                    string rawOtp = GUI.TextField(otpRect, otpCodeInput, 6, otpInputStyle);
                    if (rawOtp != otpCodeInput)
                    {
                        var sb = new System.Text.StringBuilder(6);
                        for (int i = 0; i < rawOtp.Length && sb.Length < 6; i++)
                        {
                            if (char.IsDigit(rawOtp[i])) sb.Append(rawOtp[i]);
                        }
                        otpCodeInput = sb.ToString();
                    }
                    if (string.IsNullOrEmpty(otpCodeInput))
                    {
                        var otpPhStyle = new GUIStyle(placeholderStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
                        GUI.Label(otpRect, "• • • • • •", otpPhStyle);
                    }
                    curY += 48f;

                    GUI.Label(new Rect(leftX, curY, leftW, 22f), "Mật khẩu mới", fieldLabelStyle);
                    curY += 22f;
                    Rect newPassRect = new Rect(leftX, curY, leftW, 40f);
                    resetNewPasswordInput = GUI.PasswordField(newPassRect, resetNewPasswordInput, '•', 48, inputStyle);
                    if (string.IsNullOrEmpty(resetNewPasswordInput)) GUI.Label(newPassRect, "Tối thiểu 6 ký tự...", placeholderStyle);
                    curY += 46f;

                    GUI.Label(new Rect(leftX, curY, leftW, 22f), "Xác nhận mật khẩu mới", fieldLabelStyle);
                    curY += 22f;
                    Rect confirmNewRect = new Rect(leftX, curY, leftW, 40f);
                    resetConfirmPasswordInput = GUI.PasswordField(confirmNewRect, resetConfirmPasswordInput, '•', 48, inputStyle);
                    if (string.IsNullOrEmpty(resetConfirmPasswordInput)) GUI.Label(confirmNewRect, "Nhập lại mật khẩu mới...", placeholderStyle);
                    curY += 48f;

                    if (GUI.Button(new Rect(leftX, curY, leftW, 48f), "XÁC NHẬN ĐẶT LẠI MẬT KHẨU", submitStyle))
                    {
                        HandleConfirmPasswordResetSubmit();
                    }
                    curY += 54f;

                    float halfBtnW = (leftW - 10f) * 0.5f;
                    if (GUI.Button(new Rect(leftX, curY, halfBtnW, 38f), "Gửi lại mã OTP", tabInactiveStyle))
                    {
                        HandleRequestPasswordResetSubmit();
                    }
                    if (GUI.Button(new Rect(leftX + halfBtnW + 10f, curY, halfBtnW, 38f), "Quay lại", tabInactiveStyle))
                    {
                        isForgotPasswordOtpSent = false;
                        otpCodeInput = "";
                        authFeedbackMessage = "";
                    }
                }
            }
            else if (isOtpVerificationStep)
            {
                var otpInfoStyle = new GUIStyle(fieldLabelStyle)
                {
                    fontSize = 15,
                    wordWrap = true,
                    fontStyle = FontStyle.Normal
                };
                otpInfoStyle.normal.textColor = new Color(0.95f, 0.88f, 0.70f, 1f);
                GUI.Label(new Rect(leftX, curY, leftW, 44f), $"Nhập mã OTP 6 số đã gửi tới:\n<b>{otpPendingEmail}</b>", otpInfoStyle);
                curY += 50f;

                GUI.Label(new Rect(leftX, curY, leftW, 24f), "Mã OTP (6 chữ số)", fieldLabelStyle);
                curY += 26f;
                var otpInputStyle = new GUIStyle(inputStyle)
                {
                    fontSize = 24,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                Rect otpRect = new Rect(leftX, curY, leftW, 52f);
                string rawOtp = GUI.TextField(otpRect, otpCodeInput, 6, otpInputStyle);
                if (rawOtp != otpCodeInput)
                {
                    var sb = new System.Text.StringBuilder(6);
                    for (int i = 0; i < rawOtp.Length && sb.Length < 6; i++)
                    {
                        if (char.IsDigit(rawOtp[i])) sb.Append(rawOtp[i]);
                    }
                    otpCodeInput = sb.ToString();
                }
                if (string.IsNullOrEmpty(otpCodeInput))
                {
                    var otpPhStyle = new GUIStyle(placeholderStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 20 };
                    GUI.Label(otpRect, "• • • • • •", otpPhStyle);
                }
                curY += 64f;

                if (GUI.Button(new Rect(leftX, curY, leftW, 54f), "XÁC NHẬN MÃ OTP", submitStyle))
                {
                    HandleVerifyOtpSubmit();
                }
                curY += 64f;

                float halfBtnW = (leftW - 10f) * 0.5f;
                if (GUI.Button(new Rect(leftX, curY, halfBtnW, 44f), "Gửi lại mã OTP", tabInactiveStyle))
                {
                    HandleResendOtpSubmit();
                }
                if (GUI.Button(new Rect(leftX + halfBtnW + 10f, curY, halfBtnW, 44f), "Quay lại", tabInactiveStyle))
                {
                    isOtpVerificationStep = false;
                    otpCodeInput = "";
                    authFeedbackMessage = "";
                }
            }
            else
            {
                // Ô Tài khoản
                GUI.Label(new Rect(leftX, curY, leftW, 24f), "Tài khoản", fieldLabelStyle);
                curY += 24f;
                Rect emailRect = new Rect(leftX, curY, leftW, 44f);
                authEmailInput = GUI.TextField(emailRect, authEmailInput, 64, inputStyle);
                if (string.IsNullOrEmpty(authEmailInput)) GUI.Label(emailRect, "tenban@gmail.com", placeholderStyle);
                curY += 52f;

                // Ô Mật khẩu (+ nút Quên mật khẩu? khi ở tab Đăng nhập)
                GUI.Label(new Rect(leftX, curY, leftW * 0.5f, 24f), "Mật khẩu", fieldLabelStyle);
                if (!isRegisterMode)
                {
                    var forgotLinkStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 16,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleRight
                    };
                    forgotLinkStyle.normal.textColor = new Color(0.99f, 0.84f, 0.44f, 1f);
                    forgotLinkStyle.hover.textColor = Color.white;
                    if (GUI.Button(new Rect(leftX + leftW - 180f, curY - 2f, 180f, 26f), "Quên mật khẩu?", forgotLinkStyle))
                    {
                        isForgotPasswordMode = true;
                        isForgotPasswordOtpSent = false;
                        otpPendingEmail = Return72AuthStore.NormalizeEmail(authEmailInput);
                        otpCodeInput = "";
                        resetNewPasswordInput = "";
                        resetConfirmPasswordInput = "";
                        authFeedbackMessage = "";
                    }
                }
                curY += 24f;
                Rect passRect = new Rect(leftX, curY, leftW, 44f);
                authPasswordInput = GUI.PasswordField(passRect, authPasswordInput, '•', 48, inputStyle);
                if (string.IsNullOrEmpty(authPasswordInput)) GUI.Label(passRect, "Tối thiểu 6 ký tự...", placeholderStyle);
                curY += 52f;

                // Ô Xác nhận mật khẩu (chỉ khi Đăng ký)
                if (isRegisterMode)
                {
                    GUI.Label(new Rect(leftX, curY, leftW, 24f), "Xác nhận mật khẩu", fieldLabelStyle);
                    curY += 24f;
                    Rect confirmRect = new Rect(leftX, curY, leftW, 44f);
                    authConfirmPasswordInput = GUI.PasswordField(confirmRect, authConfirmPasswordInput, '•', 48, inputStyle);
                    if (string.IsNullOrEmpty(authConfirmPasswordInput)) GUI.Label(confirmRect, "Nhập lại mật khẩu...", placeholderStyle);
                    curY += 52f;
                }

                // Nút xác nhận vàng lớn
                if (GUI.Button(new Rect(leftX, curY + 6f, leftW, 54f), isRegisterMode ? "ĐĂNG KÝ" : "ĐĂNG NHẬP VÀO", submitStyle))
                {
                    HandleEmailAuthSubmit();
                }

                // Nút phụ "Quên mật khẩu? Đặt lại mật khẩu" rõ ràng bên dưới nút Đăng nhập
                if (!isRegisterMode)
                {
                    var forgotBottomStyle = new GUIStyle(GUI.skin.button)
                    {
                        fontSize = 15,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleCenter
                    };
                    forgotBottomStyle.normal.background = authTabInactiveTex;
                    forgotBottomStyle.hover.background = authTabActiveTex;
                    forgotBottomStyle.normal.textColor = new Color(0.96f, 0.84f, 0.50f, 1f);
                    forgotBottomStyle.hover.textColor = Color.white;
                    if (GUI.Button(new Rect(leftX, curY + 68f, leftW, 34f), "Quên mật khẩu? Đặt lại mật khẩu", forgotBottomStyle))
                    {
                        isForgotPasswordMode = true;
                        isForgotPasswordOtpSent = false;
                        otpPendingEmail = Return72AuthStore.NormalizeEmail(authEmailInput);
                        otpCodeInput = "";
                        resetNewPasswordInput = "";
                        resetConfirmPasswordInput = "";
                        authFeedbackMessage = "";
                    }
                }
            }

            // Đường kẻ dọc ngăn cách 2 cột
            GUI.color = new Color(0.86f, 0.69f, 0.34f, authOverlayAlpha * 0.40f);
            GUI.DrawTexture(new Rect(leftX + leftW + pad * 0.5f, cardY + 26f, 2f, cardH - 52f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, authOverlayAlpha);

            // Cột phải: Đăng nhập nhanh bằng Google & Facebook (nút lớn chuẩn cảm ứng)
            var socialHeader = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            socialHeader.normal.textColor = new Color(0.92f, 0.87f, 0.74f, 1f);
            float rY = cardY + 68f;
            GUI.Label(new Rect(rightX, rY, rightW, 28f), "Đăng nhập nhanh", socialHeader);
            rY += 48f;

            if (GUI.Button(new Rect(rightX, rY, rightW, 58f), "<color=#DB4437><b>G</b></color>   Đăng nhập Google", googleStyle))
            {
                StartSocialLogin("google");
            }
            rY += 74f;

            if (GUI.Button(new Rect(rightX, rY, rightW, 58f), "<b>f</b>   Đăng nhập Facebook", fbStyle))
            {
                StartSocialLogin("facebook");
            }
            rY += 72f;

            if (!string.IsNullOrEmpty(authFeedbackMessage))
            {
                GUI.Label(new Rect(rightX, rY, rightW, 54f), authFeedbackMessage, fbMsgStyle);
            }

            GUI.color = prevColor;
            GUI.matrix = prevMatrix;
        }

        private IEnumerator DropSingleStoneLetterRoutine(Transform letter, Vector3 targetLocal, Transform shakeTarget)
        {
            if (letter == null) yield break;
            letter.gameObject.SetActive(true);

            Vector3 startLocal = targetLocal + new Vector3(0f, letterDropHeight, 0f);
            Quaternion startRot = letter.localRotation;
            float t = 0f;

            while (t < letterDropDuration)
            {
                t += Time.deltaTime;
                float normalized = Mathf.Clamp01(t / letterDropDuration);
                float fallCurve = normalized * normalized; // Gia tốc rơi nặng như tảng đá
                letter.localPosition = Vector3.Lerp(startLocal, targetLocal, fallCurve);
                letter.localRotation = Quaternion.Slerp(startRot, Quaternion.identity, fallCurve);
                yield return null;
            }

            letter.localPosition = targetLocal;
            letter.localRotation = Quaternion.identity;

            // Rung chấn khung hình khi mỗi tảng đá chạm đích
            if (shakeTarget != null)
            {
                StartCoroutine(ShakeContainerRoutine(shakeTarget, 0.14f, cameraShakeIntensity));
            }

            float bounceTime = 0.12f;
            float bt = 0f;
            while (bt < bounceTime)
            {
                bt += Time.deltaTime;
                float s = Mathf.Sin((bt / bounceTime) * Mathf.PI);
                letter.localPosition = targetLocal + new Vector3(0f, s * 0.14f, 0f);
                yield return null;
            }

            letter.localPosition = targetLocal;
        }

        private IEnumerator ShakeContainerRoutine(Transform target, float duration, float magnitude)
        {
            if (target == null) yield break;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float damper = 1f - (elapsed / duration);
                Vector3 offset = UnityEngine.Random.insideUnitSphere * (magnitude * damper);
                offset.z = 0f;
                target.localPosition = offset;
                yield return null;
            }
            target.localPosition = Vector3.zero;
        }

        private Material ResolveStoneMaterial()
        {
            // Tạo vật liệu đá sa thạch vàng sáng (Warm Bright Carved Sandstone) có độ tương phản cực cao trên nền đen tuyền
            var shader = RETURN72.Core.Return72MobileGraphics.FindSafeUrpLitShader();
            var mat = new Material(shader) { name = "Mat_StoneTitle_BrightSandstone" };

            // Màu vàng kem đá cổ nổi bật rực rỡ trên nền đen, kèm phát sáng nhẹ (Emission) để nhìn cực kỳ rõ nét
            Color stoneBrightColor = new Color(0.92f, 0.82f, 0.62f, 1f);
            mat.color = stoneBrightColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", stoneBrightColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);

            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", new Color(0.38f, 0.32f, 0.22f, 1f));
            }

            return mat;
        }

        private static GameObject BuildTimesNewRomanStoneLetter(char c, Font timesFont, float sizeScale, bool isLargeNumber)
        {
            var root = new GameObject($"TimesChar_{c}");

            const int layers = 16;
            float totalDepth = 0.28f;
            Color faceColor = new Color(0.95f, 0.86f, 0.66f, 1f);
            Color sideStoneColor = new Color(0.58f, 0.50f, 0.36f, 1f);

            for (int l = 0; l < layers; l++)
            {
                float t = (float)l / (layers - 1);
                float zOffset = (t - 0.5f) * totalDepth;

                var sliceGo = new GameObject($"Slice_{l}");
                sliceGo.transform.SetParent(root.transform, false);
                sliceGo.transform.localPosition = new Vector3(0f, 0f, zOffset);
                sliceGo.transform.localScale = new Vector3(sizeScale, sizeScale, 1f);

                Color layerCol = (l == 0) ? faceColor : Color.Lerp(sideStoneColor, new Color(0.26f, 0.22f, 0.16f, 1f), t);

                var tm = sliceGo.AddComponent<TextMesh>();
                tm.text = c.ToString();
                if (timesFont != null)
                {
                    tm.font = timesFont;
                    var mr = sliceGo.GetComponent<MeshRenderer>();
                    if (mr != null && timesFont.material != null)
                    {
                        var matInstance = new Material(timesFont.material);
                        matInstance.color = layerCol;
                        mr.sharedMaterial = matInstance;
                    }
                }
                tm.fontSize = 128;
                tm.characterSize = 0.086f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                // Kiểu chữ Times New Roman Bold đứng thẳng trang nghiêm (không nghiêng Italic như Ảnh 1)
                tm.fontStyle = FontStyle.Bold;
                tm.color = layerCol;
            }

            return root;
        }

        /// <summary>
        /// Tạo Ngôi Sao Vàng 5 Cánh 3D đúc nổi gắn trên thanh ngang của chữ '7' (giống hệt Ảnh 2).
        /// </summary>
        private static GameObject BuildGoldenFivePointedStar()
        {
            var starRoot = new GameObject("GoldStar_3D");
            var mesh = new Mesh { name = "FivePointedStarMesh" };

            const int points = 5;
            const float outerR = 0.42f;
            const float innerR = 0.17f;
            const float frontZ = -0.06f;
            const float backZ = 0.06f;

            // 0: tâm trước, 1..10: 10 đỉnh vành sao, 11: tâm sau
            var verts = new Vector3[12];
            verts[0] = new Vector3(0f, 0f, frontZ);
            verts[11] = new Vector3(0f, 0f, backZ);

            for (int i = 0; i < points * 2; i++)
            {
                float angle = Mathf.PI * 0.5f + i * (Mathf.PI / points);
                float r = (i % 2 == 0) ? outerR : innerR;
                verts[1 + i] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0f);
            }

            var tris = new List<int>();
            for (int i = 0; i < points * 2; i++)
            {
                int curr = 1 + i;
                int next = 1 + ((i + 1) % (points * 2));
                // Mặt trước nổi khối kim loại
                tris.Add(0); tris.Add(next); tris.Add(curr);
                // Mặt sau
                tris.Add(11); tris.Add(curr); tris.Add(next);
            }

            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var mf = starRoot.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = starRoot.AddComponent<MeshRenderer>();

            var unlitShader = RETURN72.Core.Return72MobileGraphics.FindSafeUrpUnlitShader();
            var goldMat = new Material(unlitShader) { name = "Mat_StarGold" };
            Color goldCol = new Color(0.96f, 0.82f, 0.42f, 1f);
            goldMat.color = goldCol;
            if (goldMat.HasProperty("_BaseColor")) goldMat.SetColor("_BaseColor", goldCol);
            mr.sharedMaterial = goldMat;

            return starRoot;
        }

        /// <summary>
        /// Tạo Bệ Đá Cổ (Stone Ledge Pedestal) nằm dưới chân dòng chữ "RETURN72" và Dải Lụa Cờ Đỏ (Red Flag Drape)
        /// vắt chéo qua cụm số "72" đúng như bố cục nghệ thuật của Ảnh 2.
        /// </summary>
        private static GameObject BuildMonumentPedestalAndRedBanner(Transform parent)
        {
            var root = new GameObject("MonumentPedestal_And_RedBanner");
            root.transform.SetParent(parent, false);

            var unlitShader = RETURN72.Core.Return72MobileGraphics.FindSafeUrpUnlitShader();

            var ledgeTopMat = new Material(unlitShader) { color = new Color(0.56f, 0.52f, 0.45f, 1f) };
            if (ledgeTopMat.HasProperty("_BaseColor")) ledgeTopMat.SetColor("_BaseColor", new Color(0.56f, 0.52f, 0.45f, 1f));

            var ledgeBaseMat = new Material(unlitShader) { color = new Color(0.34f, 0.31f, 0.27f, 1f) };
            if (ledgeBaseMat.HasProperty("_BaseColor")) ledgeBaseMat.SetColor("_BaseColor", new Color(0.34f, 0.31f, 0.27f, 1f));

            var mossMat = new Material(unlitShader) { color = new Color(0.24f, 0.32f, 0.16f, 1f) };
            if (mossMat.HasProperty("_BaseColor")) mossMat.SetColor("_BaseColor", new Color(0.24f, 0.32f, 0.16f, 1f));

            var crimsonMat = new Material(unlitShader) { color = new Color(0.68f, 0.11f, 0.10f, 1f) };
            if (crimsonMat.HasProperty("_BaseColor")) crimsonMat.SetColor("_BaseColor", new Color(0.68f, 0.11f, 0.10f, 1f));

            // 1. Gờ đá phẳng trực tiếp đỡ chân chữ "RETURN72"
            CreateDecoBlock(root.transform, "Pedestal_UpperLedge", new Vector3(0.05f, 0.14f, 0f), new Vector3(6.2f, 0.14f, 0.45f), Quaternion.identity, ledgeTopMat);
            // 2. Khối bệ thành cổ gạch đá bên dưới
            CreateDecoBlock(root.transform, "Pedestal_LowerWall", new Vector3(0.05f, -0.18f, 0.05f), new Vector3(6.6f, 0.52f, 0.55f), Quaternion.identity, ledgeBaseMat);

            // Các phiến đá gồ ghề & rêu phong bám bên trái chữ R và dọc bệ đá
            for (int i = -6; i <= 6; i++)
            {
                float x = i * 0.48f;
                float h = Mathf.Sin(i * 1.9f);
                CreateDecoBlock(
                    root.transform,
                    $"StoneBrick_{i}",
                    new Vector3(x, -0.05f + h * 0.04f, -0.04f),
                    new Vector3(0.44f, 0.18f, 0.48f),
                    Quaternion.Euler(0f, 0f, h * 2.5f),
                    (i % 2 == 0) ? ledgeTopMat : ledgeBaseMat
                );
            }
            // Cụm rêu xanh bám dưới chân chữ R bên trái
            CreateDecoBlock(root.transform, "Moss_Left", new Vector3(-2.85f, 0.22f, -0.08f), new Vector3(0.55f, 0.25f, 0.35f), Quaternion.Euler(0f, 0f, 18f), mossMat);

            // 3. Dải lụa cờ đỏ (Red Banner Drape) bay vắt chéo từ dưới bệ đá lên ôm quanh cụm số "72" bên phải như Ảnh 2
            CreateDecoBlock(root.transform, "RedBanner_Flow_1", new Vector3(1.55f, 0.12f, -0.06f), new Vector3(1.85f, 0.22f, 0.32f), Quaternion.Euler(0f, 0f, 24f), crimsonMat);
            CreateDecoBlock(root.transform, "RedBanner_Flow_2", new Vector3(2.45f, 0.65f, 0.08f), new Vector3(1.95f, 0.38f, 0.28f), Quaternion.Euler(0f, 0f, 32f), crimsonMat);
            CreateDecoBlock(root.transform, "RedBanner_Flow_3", new Vector3(0.85f, -0.12f, -0.10f), new Vector3(1.35f, 0.16f, 0.30f), Quaternion.Euler(0f, 0f, 12f), crimsonMat);

            return root;
        }

        private static void CreateDecoBlock(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
        }

        private static string[] GetGlyphPattern(char c)
        {
            switch (char.ToUpperInvariant(c))
            {
                case 'R':
                    return new[] { "#### ", "#   #", "#   #", "#### ", "# #  ", "#  # ", "#   #" };
                case 'E':
                    return new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#####" };
                case 'T':
                    return new[] { "#####", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  " };
                case 'U':
                    return new[] { "#   #", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " };
                case 'N':
                    return new[] { "#   #", "##  #", "##  #", "# # #", "#  ##", "#  ##", "#   #" };
                case '7':
                    return new[] { "#####", "    #", "   # ", "  #  ", "  #  ", "  #  ", "  #  " };
                case '2':
                    return new[] { " ### ", "#   #", "    #", "  ## ", " #   ", "#    ", "#####" };
                default:
                    return new[] { "#####", "#   #", "#   #", "#   #", "#   #", "#   #", "#####" };
            }
        }

        // =========================================================================
        // XÂY DỰNG MẶT ĐẤT & DÒNG SÔNG NƯỚC XANH DƯỚI CẦU
        // =========================================================================
        public void RemoveGreyboxIfNeeded()
        {
            if (!removeGreybox) return;

            if (greyboxRoot == null)
            {
                greyboxRoot = GameObject.Find("PF_Area_CuaNam");
            }

            if (greyboxRoot != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(greyboxRoot);
                }
                else
                {
                    DestroyImmediate(greyboxRoot);
                }
                greyboxRoot = null;
            }
        }

        /// <summary>
        /// Tạo dòng sông tự nhiên có:
        /// 1. Bờ đất 2 bên uốn lượn gồ ghề tự nhiên (không thẳng băng).
        /// 2. Mặt nước sông dạng lưới đa giác có sóng gợn nhẹ nhấp nhô.
        /// 3. Các thảm lá sen xanh và búp sen hồng/trắng nở rộ hai bên chân cầu như thực tế Thành cổ Quảng Trị.
        /// </summary>
        public void EnsureGroundFloor()
        {
            if (!createWalkableGroundFloor) return;

            Transform oldFloor = transform.Find(GroundFloorName);
            if (oldFloor != null)
            {
                if (Application.isPlaying)
                    Destroy(oldFloor.gameObject);
                else
                    DestroyImmediate(oldFloor.gameObject);
            }

            riverSurfaceMesh = null;
            riverBaseVertices = null;
            lotusClusters.Clear();

            var envRoot = new GameObject(GroundFloorName).transform;
            envRoot.SetParent(transform, false);

            Material groundMat = Resources.Load<Material>("RETURN72Materials/M_GB_Ground");
            Material waterMat  = Resources.Load<Material>("RETURN72Materials/M_GB_Water");
            Material pathMat   = Resources.Load<Material>("RETURN72Materials/M_GB_Path");
            Material wallMat   = Resources.Load<Material>("RETURN72Materials/M_GB_Wall");
#if UNITY_EDITOR
            if (groundMat == null) groundMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_RETURN72/Art/Materials/M_GB_Ground.mat");
            if (waterMat  == null) waterMat  = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_RETURN72/Art/Materials/M_GB_Water.mat");
            if (pathMat   == null) pathMat   = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_RETURN72/Art/Materials/M_GB_Path.mat");
            if (wallMat   == null) wallMat   = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_RETURN72/Art/Materials/M_GB_Wall.mat");
#endif
            // Fallback tạo vật liệu URP/Lit runtime cho iOS/Android/WebGL nếu chưa load được asset (tuyệt đối không để null gây màu hồng!)
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");

            if (groundMat == null && litShader != null)
            {
                groundMat = new Material(litShader) { name = "M_Runtime_Ground" };
            }
            if (waterMat == null && litShader != null)
            {
                waterMat = new Material(litShader) { name = "M_Runtime_Water" };
            }
            if (wallMat == null && litShader != null)
            {
                wallMat = new Material(litShader) { name = "M_Runtime_Wall" };
                Color wallTone = new Color(0.48f, 0.45f, 0.41f, 1f);
                if (wallMat.HasProperty("_BaseColor")) wallMat.SetColor("_BaseColor", wallTone);
                wallMat.color = wallTone;
            }
            if (pathMat == null) pathMat = wallMat;

            if (groundMat != null)
            {
                if (groundMat.HasProperty("_BaseColor")) groundMat.SetColor("_BaseColor", groundGrassTint);
                groundMat.color = groundGrassTint;
                if (groundMat.HasProperty("_Smoothness")) groundMat.SetFloat("_Smoothness", 0.12f);
            }
            if (waterMat != null)
            {
                Color moatOlive = new Color(0.14f, 0.21f, 0.11f, 1f);
                if (waterMat.HasProperty("_BaseColor")) waterMat.SetColor("_BaseColor", moatOlive);
                waterMat.color = moatOlive;
                if (waterMat.HasProperty("_Smoothness")) waterMat.SetFloat("_Smoothness", 0.92f);
                if (waterMat.HasProperty("_Metallic")) waterMat.SetFloat("_Metallic", 0.15f);
            }
            ApplySceneAtmosphereAndLighting();

            // 1. Nền cỏ xanh hai bờ hào (mặt đất ở y = 0, khoét sâu lòng hào từ z = -23.6m đến z = -7.0m)
            CreateFlatBox(envRoot, "Ground_InnerCitadel", new Vector3(0f, -1.2f, 95.8f), new Vector3(groundFloorSize.x, 2.4f, 205.5f), groundMat, true);
            CreateFlatBox(envRoot, "Ground_OuterStreet", new Vector3(0f, -1.2f, -110.8f), new Vector3(groundFloorSize.x, 2.4f, 174.0f), groundMat, true);

            // 2. Đáy hào & Mặt nước hào xanh rêu phẳng lặng nằm thấp dưới chân kè gạch đá (MoatWaterSurfaceY = -1.18m giống ảnh thực tế)
            CreateFlatBox(envRoot, "River_Bed", new Vector3(0f, -2.6f, -15.3f), new Vector3(groundFloorSize.x, 0.4f, 22.0f), groundMat, true);
            CreateRippledWaterSurface(envRoot, new Vector3(0f, MoatWaterSurfaceY, -15.3f), 140f, 19.6f, 90, 24, waterMat);

            // 3. Kè gạch đá cổ phủ rêu dọc hai bờ hào + Bệ chân cầu vòm gạch đỏ dưới gầm cầu giống hệt ảnh thực tế Thành cổ Quảng Trị
            BuildRuggedRiverBanks(envRoot, groundMat, wallMat);

            // 4. Thảm lá súng / lá sen dày tự nhiên & dải bèo xanh ven chân tường kè
            BuildRiverLotusAndDuckweed(envRoot);

            // 5. Đại lộ phía sau cổng thành + Sàn cầu an toàn đồng bộ ngay từ Frame 0 cho cả 4 cổng (chống lọt xuống hào nước!)
            CreateFlatBox(envRoot, "Inner_Boulevard_Path", new Vector3(0f, 0.01f, 22f), new Vector3(9f, 0.02f, 44f), wallMat, false);
            BuildSynchronousBridgeSafetyColliders(envRoot);

            // 6. Vòm bầu trời thực tế Quảng Trị (xanh nhạt dịu + dải mây trắng bảng lảng như ảnh chụp, không có mặt trời)
            BuildRealisticOvercastSkyDome(envRoot);
        }

        private static void BuildSynchronousBridgeSafetyColliders(Transform parent)
        {
            var bridgeSafetyRoot = new GameObject("Bridge_SafetyDeckColliders").transform;
            bridgeSafetyRoot.SetParent(parent, false);

            // Tạo mặt sàn cầu phẳng (cao độ y = 0.17m) + 2 lan can bảo vệ cho cả 4 cây cầu đá (Nam, Tây, Đông, Bắc)
            AddBridgeDeckAndRailings(bridgeSafetyRoot, "SouthBridge_CongTien", new Vector3(0f, 0.01f, -15.3f), alongZ: true, length: 24.0f, deckWidth: 4.2f);
            AddBridgeDeckAndRailings(bridgeSafetyRoot, "WestBridge_CongHuu",   new Vector3(-67.3f, 0.01f, 52f), alongZ: false, length: 32.0f, deckWidth: 4.2f);
            AddBridgeDeckAndRailings(bridgeSafetyRoot, "EastBridge_CongTa",    new Vector3(67.3f, 0.01f, 52f),  alongZ: false, length: 32.0f, deckWidth: 4.2f);
            AddBridgeDeckAndRailings(bridgeSafetyRoot, "NorthBridge_CongHau",  new Vector3(0f, 0.01f, 119.3f), alongZ: true, length: 32.0f, deckWidth: 4.2f);
        }

        private static void AddBridgeDeckAndRailings(Transform parent, string name, Vector3 center, bool alongZ, float length, float deckWidth)
        {
            var deckGo = new GameObject(name + "_Deck");
            deckGo.transform.SetParent(parent, false);
            deckGo.transform.position = new Vector3(center.x, 0.02f, center.z);
            var deckCol = deckGo.AddComponent<BoxCollider>();
            deckCol.size = alongZ ? new Vector3(deckWidth, 0.30f, length) : new Vector3(length, 0.30f, deckWidth);

            float railOffset = deckWidth * 0.5f + 0.18f;
            for (int side = -1; side <= 1; side += 2)
            {
                var railGo = new GameObject($"{name}_Rail_{(side < 0 ? "L" : "R")}");
                railGo.transform.SetParent(parent, false);
                railGo.transform.position = alongZ
                    ? new Vector3(center.x + side * railOffset, 0.65f, center.z)
                    : new Vector3(center.x, 0.65f, center.z + side * railOffset);
                var railCol = railGo.AddComponent<BoxCollider>();
                railCol.size = alongZ ? new Vector3(0.32f, 1.15f, length * 0.86f) : new Vector3(length * 0.86f, 1.15f, 0.32f);
            }
        }

        /// <summary>
        /// Tạo vòm bầu trời 3D bao quanh Thành cổ với màu xanh thiên thanh dịu chuyển sắc sang trắng ngà ở chân trời
        /// và các dải mây mỏng mềm mại đúng như ảnh chụp thực tế Thành cổ Quảng Trị (không có đĩa mặt trời).
        /// </summary>
        private void BuildRealisticOvercastSkyDome(Transform parent)
        {
            var skyGo = new GameObject("Realistic_QuangTri_SkyDome");
            skyGo.transform.SetParent(parent, false);
            skyGo.transform.localPosition = Vector3.zero;

            var mf = skyGo.AddComponent<MeshFilter>();
            var mr = skyGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Tạo texture bầu trời 512x256 với gradient chân trời + nhiễu mây tầng mềm mại như ảnh chụp
            int texW = 512;
            int texH = 256;
            var skyTex = new Texture2D(texW, texH, TextureFormat.RGBA32, false)
            {
                name = "Tex_QuangTri_OvercastSky",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[texW * texH];
            for (int y = 0; y < texH; y++)
            {
                // v = 0 ở chân trời, v = 1 ở đỉnh trời
                float v = (float)y / (texH - 1);
                float heightGrad = Mathf.Pow(Mathf.Clamp01(v), 0.65f);
                Color baseSky = Color.Lerp(skyHorizonColor, skyZenithColor, heightGrad);

                for (int x = 0; x < texW; x++)
                {
                    float u = (float)x / texW;
                    // Tạo gợn mây tầng nhẹ nhàng liền mạch theo chu kỳ ngang (tileable)
                    float angle = u * Mathf.PI * 2f;
                    float nx = Mathf.Cos(angle) * 1.8f + 10.5f;
                    float nz = Mathf.Sin(angle) * 1.8f + 10.5f;
                    float ny = v * 4.2f;

                    float n1 = Mathf.PerlinNoise(nx + ny * 0.6f, nz + ny * 1.2f);
                    float n2 = Mathf.PerlinNoise(nx * 2.3f - ny * 1.1f + 5.7f, nz * 2.3f + ny * 1.8f);
                    float n3 = Mathf.PerlinNoise(nx * 4.5f + 13.1f, nz * 4.5f + ny * 3.5f);

                    float cloudPattern = n1 * 0.55f + n2 * 0.30f + n3 * 0.15f;
                    // Mây tập trung ở tầm trung như ảnh chụp thực tế, mờ dần ở sát chân trời và đỉnh đầu
                    float bandMask = Mathf.Sin(Mathf.Clamp01(v * 1.15f) * Mathf.PI);
                    float cloudAmount = Mathf.SmoothStep(0.42f, 0.72f, cloudPattern) * bandMask * 0.78f;

                    Color finalCol = Color.Lerp(baseSky, skyCloudWispColor, cloudAmount);
                    pixels[y * texW + x] = finalCol;
                }
            }
            skyTex.SetPixels(pixels);
            skyTex.Apply();

            var unlitShader = RETURN72.Core.Return72MobileGraphics.FindSafeUrpUnlitShader();
            var skyMat = new Material(unlitShader) { name = "Mat_QuangTri_OvercastSky" };
            skyMat.mainTexture = skyTex;
            if (skyMat.HasProperty("_BaseMap")) skyMat.SetTexture("_BaseMap", skyTex);
            if (skyMat.HasProperty("_BaseColor")) skyMat.SetColor("_BaseColor", Color.white);
            skyMat.color = Color.white;
            mr.sharedMaterial = skyMat;

            // Dựng lưới bán cầu (Hemisphere) bán kính 185m úp mặt vào trong
            int lonSegments = 48;
            int latSegments = 20;
            float radius = 185f;

            var mesh = new Mesh { name = "QuangTriSkyDomeMesh" };
            int vCount = (lonSegments + 1) * (latSegments + 1);
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[lonSegments * latSegments * 6];

            int vi = 0;
            for (int lat = 0; lat <= latSegments; lat++)
            {
                float v = (float)lat / latSegments;
                // Góc từ hơi dưới chân trời (-0.08 rad) lên đỉnh trời (PI/2)
                float phi = Mathf.Lerp(-0.08f, Mathf.PI * 0.5f, v);
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int lon = 0; lon <= lonSegments; lon++)
                {
                    float u = (float)lon / lonSegments;
                    float theta = u * Mathf.PI * 2f;

                    float x = radius * cosPhi * Mathf.Cos(theta);
                    float y = radius * sinPhi;
                    float z = radius * cosPhi * Mathf.Sin(theta);

                    verts[vi] = new Vector3(x, y, z);
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            for (int lat = 0; lat < latSegments; lat++)
            {
                for (int lon = 0; lon < lonSegments; lon++)
                {
                    int i0 = lat * (lonSegments + 1) + lon;
                    int i1 = i0 + 1;
                    int i2 = i0 + (lonSegments + 1);
                    int i3 = i2 + 1;

                    // Đảo thứ tự đỉnh để mặt trong của vòm trời hiển thị về phía Camera
                    tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i2;
                    tris[ti++] = i1; tris[ti++] = i3; tris[ti++] = i2;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
        }

        private void CreateRippledWaterSurface(Transform parent, Vector3 centerPos, float width, float depth, int segX, int segZ, Material waterMat)
        {
            var go = new GameObject("River_Water_Surface");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centerPos;

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            if (waterMat != null) mr.sharedMaterial = waterMat;

            var mesh = new Mesh { name = "ProceduralRiverWaterMesh" };
            int vCountX = segX + 1;
            int vCountZ = segZ + 1;
            var verts = new Vector3[vCountX * vCountZ];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segX * segZ * 6];

            for (int z = 0; z < vCountZ; z++)
            {
                float fz = (float)z / segZ - 0.5f;
                for (int x = 0; x < vCountX; x++)
                {
                    float fx = (float)x / segX - 0.5f;
                    float wx = fx * width;
                    float wz = fz * depth;

                    // Gợn sóng tự nhiên ngay cả trong Editor
                    float initialWave = Mathf.Sin(wx * 0.55f) * 0.04f + Mathf.Cos(wz * 0.85f) * 0.035f + Mathf.Sin((wx + wz) * 1.2f) * 0.02f;
                    int idx = z * vCountX + x;
                    verts[idx] = new Vector3(wx, initialWave, wz);
                    uvs[idx] = new Vector2((float)x / segX * 10f, (float)z / segZ * 2f);
                }
            }

            int t = 0;
            for (int z = 0; z < segZ; z++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = z * vCountX + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + vCountX;
                    int i3 = i2 + 1;

                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            mf.sharedMesh = mesh;
            riverSurfaceMesh = mesh;
            riverBaseVertices = (Vector3[])verts.Clone();
        }

        /// <summary>
        /// Dựng bờ kè hào nước đúng form ảnh thực tế Thành cổ Quảng Trị:
        /// 1. Hai bức tường kè gạch đá cổ phủ rêu thẳng tắp chạy dọc bờ trong (z = -7.0m) và bờ ngoài (z = -23.6m) xuống tận đáy hào.
        /// 2. Bệ mố cầu gạch đá rêu phong nằm dưới gầm cầu có Vòm cuốn gạch đỏ (Red Brick Arch) ở giữa nhịp cầu sát mặt nước.
        /// 3. Các bụi cỏ xanh & rêu rủ bám dọc khe tường kè ven mép nước.
        /// </summary>
        private static void BuildRuggedRiverBanks(Transform parent, Material groundMat, Material rockMat)
        {
            var banksRoot = new GameObject("Rugged_River_Banks").transform;
            banksRoot.SetParent(parent, false);

            var litShader = RETURN72.Core.Return72MobileGraphics.FindSafeUrpLitShader();

            // Tạo texture tường kè gạch đá cổ phủ rêu (Weathered Mossy Brick & Stone Embankment) giống hệt ảnh thực tế
            var wallTex = BuildMossyBrickEmbankmentTexture();
            var embankmentMat = new Material(litShader) { name = "Mat_MoatEmbankment_BrickMoss" };
            embankmentMat.mainTexture = wallTex;
            if (embankmentMat.HasProperty("_BaseMap")) embankmentMat.SetTexture("_BaseMap", wallTex);
            if (embankmentMat.HasProperty("_BaseColor")) embankmentMat.SetColor("_BaseColor", Color.white);
            if (embankmentMat.HasProperty("_Smoothness")) embankmentMat.SetFloat("_Smoothness", 0.14f);

            var redBrickMat = new Material(litShader) { name = "Mat_BridgeRedBrickArch", color = new Color(0.46f, 0.20f, 0.13f, 1f) };
            if (redBrickMat.HasProperty("_BaseColor")) redBrickMat.SetColor("_BaseColor", new Color(0.46f, 0.20f, 0.13f, 1f));
            if (redBrickMat.HasProperty("_Smoothness")) redBrickMat.SetFloat("_Smoothness", 0.15f);

            var archDarkMat = new Material(litShader) { name = "Mat_BridgeArchShadow", color = new Color(0.05f, 0.06f, 0.04f, 1f) };
            if (archDarkMat.HasProperty("_BaseColor")) archDarkMat.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.04f, 1f));

            var mossBushDarkMat = new Material(litShader) { name = "Mat_MoatMossBush_Dark", color = new Color(0.14f, 0.27f, 0.09f, 1f) };
            if (mossBushDarkMat.HasProperty("_BaseColor")) mossBushDarkMat.SetColor("_BaseColor", new Color(0.14f, 0.27f, 0.09f, 1f));
            var mossBushBrightMat = new Material(litShader) { name = "Mat_MoatMossBush_Bright", color = new Color(0.24f, 0.42f, 0.12f, 1f) };
            if (mossBushBrightMat.HasProperty("_BaseColor")) mossBushBrightMat.SetColor("_BaseColor", new Color(0.24f, 0.42f, 0.12f, 1f));

            // 1. Hai bức tường kè gạch đá cổ phủ rêu dọc bờ trong (sát Thành cổ z = -6.95m) và bờ ngoài (sát đường xe z = -23.65m)
            //    Chừa khoảng trống ở giữa cho thân cầu (|x| < 2.4m)
            float[] wallZs = { -6.95f, -23.65f };
            for (int w = 0; w < wallZs.Length; w++)
            {
                float wz = wallZs[w];
                float dirToWater = (w == 0) ? -1f : 1f;

                // Cánh trái (-68m đến -2.4m) và cánh phải (+2.4m đến +68m)
                CreateMoatBox(banksRoot, $"MoatWall_{w}_Left",  new Vector3(-35.2f, -0.95f, wz), new Vector3(65.6f, 2.0f, 0.9f), embankmentMat);
                CreateMoatBox(banksRoot, $"MoatWall_{w}_Right", new Vector3( 35.2f, -0.95f, wz), new Vector3(65.6f, 2.0f, 0.9f), embankmentMat);

                // Gờ đá mép trên của kè hào
                CreateMoatBox(banksRoot, $"MoatCoping_{w}_Left",  new Vector3(-35.2f, -0.02f, wz + dirToWater * 0.12f), new Vector3(65.6f, 0.18f, 1.05f), embankmentMat);
                CreateMoatBox(banksRoot, $"MoatCoping_{w}_Right", new Vector3( 35.2f, -0.02f, wz + dirToWater * 0.12f), new Vector3(65.6f, 0.18f, 1.05f), embankmentMat);

                // Các bụi cỏ xanh & dương xỉ rủ bám dọc theo mặt kè gạch rêu xuống gần mép nước giống hệt ảnh thực tế
                for (int i = -24; i <= 24; i++)
                {
                    float x = i * 1.55f;
                    if (Mathf.Abs(x) < 2.8f) continue;

                    float h1 = Mathf.Sin(i * 2.13f + w * 4.7f);
                    float h2 = Mathf.Cos(i * 3.17f - w * 2.3f);

                    // Bụi cỏ rủ bám mặt tường kè phía trên mặt nước
                    if (h1 > -0.35f)
                    {
                        var tuft = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        tuft.name = $"WallFernTuft_{w}_{i}";
                        tuft.transform.SetParent(banksRoot, false);
                        float ty = Mathf.Lerp(-0.98f, -0.28f, Mathf.Abs(h2));
                        tuft.transform.localPosition = new Vector3(x + h2 * 0.35f, ty, wz + dirToWater * 0.52f);
                        tuft.transform.localRotation = Quaternion.Euler(h1 * 12f, h2 * 40f, 0f);
                        tuft.transform.localScale = new Vector3(0.85f + Mathf.Abs(h1) * 0.95f, 0.42f + Mathf.Abs(h2) * 0.35f, 0.48f);
                        var col = tuft.GetComponent<Collider>();
                        if (col != null) DestroyImmediate(col);
                        tuft.GetComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? mossBushDarkMat : mossBushBrightMat;
                    }
                }
            }

            // 2. Bệ mố gạch đá rêu phong nâng đỡ thân cầu (chạy dọc dưới gầm cầu từ z = -23.6m đến z = -7.0m, rộng 4.85m)
            //    Gồm 2 đoạn mố 2 bên vòm (z = -23.6..-17.3 và z = -13.3..-7.0) và đoạn đỉnh cầu phía trên vòm gạch đỏ!
            CreateMoatBox(banksRoot, "BridgePier_South", new Vector3(0f, -0.95f, -20.45f), new Vector3(4.85f, 2.0f, 6.3f), embankmentMat);
            CreateMoatBox(banksRoot, "BridgePier_North", new Vector3(0f, -0.95f, -10.15f), new Vector3(4.85f, 2.0f, 6.3f), embankmentMat);
            CreateMoatBox(banksRoot, "BridgePier_ArchCrown", new Vector3(0f, -0.18f, -15.3f), new Vector3(4.85f, 0.48f, 4.2f), embankmentMat);

            // Lòng tối bên trong vòm cuốn dưới gầm cầu
            CreateMoatBox(banksRoot, "BridgeArch_InnerDark", new Vector3(0f, -1.05f, -15.3f), new Vector3(4.65f, 1.35f, 3.6f), archDarkMat);

            // Vòm cuốn gạch đỏ (Red Brick Arch) nổi rõ ở 2 mặt hông gầm cầu (x = ±2.44m, tâm tại z = -15.3m) giống hệt ảnh thực tế!
            const int archSegments = 14;
            const float archRadius = 1.85f;
            const float archCenterY = -1.32f;
            float[] archSideXs = { -2.44f, 2.44f };
            for (int s = 0; s < archSideXs.Length; s++)
            {
                float ax = archSideXs[s];
                for (int k = 0; k < archSegments; k++)
                {
                    float t = (k + 0.5f) / archSegments;
                    float ang = Mathf.Lerp(0.18f, Mathf.PI - 0.18f, t);
                    float az = -15.3f + Mathf.Cos(ang) * archRadius;
                    float ay = archCenterY + Mathf.Sin(ang) * (archRadius * 0.62f);

                    var brick = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    brick.name = $"RedBrickArch_{s}_{k}";
                    brick.transform.SetParent(banksRoot, false);
                    brick.transform.localPosition = new Vector3(ax, ay, az);
                    float tiltDeg = (ang - Mathf.PI * 0.5f) * Mathf.Rad2Deg * 0.72f;
                    brick.transform.localRotation = Quaternion.Euler(tiltDeg, 0f, 0f);
                    brick.transform.localScale = new Vector3(0.22f, 0.28f, 0.42f);
                    var bCol = brick.GetComponent<Collider>();
                    if (bCol != null) DestroyImmediate(bCol);
                    brick.GetComponent<MeshRenderer>().sharedMaterial = redBrickMat;
                }
            }
        }

        private static Texture2D BuildMossyBrickEmbankmentTexture()
        {
            const int w = 256;
            const int h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Tex_MoatEmbankment_BrickMoss",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1); // 0 = sát mặt nước (rêu đậm & ẩm tối), 1 = mép trên (đá xám rêu)
                int row = y / 8;
                for (int x = 0; x < w; x++)
                {
                    int col = (x + (row % 2) * 8) / 16;
                    bool mortar = (y % 8 == 0) || ((x + (row % 2) * 8) % 16 == 0);
                    float n = Mathf.PerlinNoise(x * 0.08f + 3.1f, y * 0.08f + 7.4f);
                    float mossNoise = Mathf.PerlinNoise(x * 0.05f + 19.2f, y * 0.09f + 2.5f);

                    Color stoneCol = Color.Lerp(new Color(0.24f, 0.23f, 0.20f, 1f), new Color(0.42f, 0.39f, 0.34f, 1f), n);
                    // Lẫn vài mảng gạch đỏ cũ sậm màu
                    if ((row * 7 + col * 13) % 11 == 0)
                    {
                        stoneCol = Color.Lerp(stoneCol, new Color(0.36f, 0.20f, 0.15f, 1f), 0.55f);
                    }
                    if (mortar) stoneCol *= 0.72f;

                    // Rêu xanh đậm mọc nhiều ở vùng giữa & ẩm tối sát mép nước (v < 0.35)
                    float wetDarken = Mathf.Lerp(0.48f, 1.0f, Mathf.SmoothStep(0.0f, 0.45f, v));
                    float mossMask = Mathf.SmoothStep(0.44f, 0.70f, mossNoise) * (1.0f - v * 0.45f);
                    Color mossCol = new Color(0.14f, 0.24f, 0.09f, 1f);
                    Color finalCol = Color.Lerp(stoneCol, mossCol, mossMask * 0.75f) * wetDarken;
                    finalCol.a = 1f;
                    px[y * w + x] = finalCol;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static void CreateMoatBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.receiveShadows = true;
            }
        }

        /// <summary>
        /// Dựng đầm lá súng / lá sen trải thành từng mảng tự nhiên dày sát mặt nước hào và dải bèo xanh ven chân tường kè
        /// đúng bố cục ảnh chụp thực tế Thành cổ Quảng Trị (để hở khoảng nước phản chiếu ngay gần vòm cầu).
        /// </summary>
        private void BuildRiverLotusAndDuckweed(Transform parent)
        {
            var lotusRoot = new GameObject("River_Lotus_And_Duckweed").transform;
            lotusRoot.SetParent(parent, false);

            var shader = RETURN72.Core.Return72MobileGraphics.FindSafeUrpLitShader();
            var padOliveMat = new Material(shader) { name = "Mat_LilyPad_Olive", color = new Color(0.24f, 0.38f, 0.14f, 1f) };
            padOliveMat.SetColor("_BaseColor", new Color(0.24f, 0.38f, 0.14f, 1f));
            if (padOliveMat.HasProperty("_Smoothness")) padOliveMat.SetFloat("_Smoothness", 0.32f);

            var padSunlitMat = new Material(shader) { name = "Mat_LilyPad_Sunlit", color = new Color(0.42f, 0.56f, 0.22f, 1f) };
            padSunlitMat.SetColor("_BaseColor", new Color(0.42f, 0.56f, 0.22f, 1f));
            if (padSunlitMat.HasProperty("_Smoothness")) padSunlitMat.SetFloat("_Smoothness", 0.38f);

            var padDeepMat = new Material(shader) { name = "Mat_LilyPad_Deep", color = new Color(0.15f, 0.27f, 0.10f, 1f) };
            padDeepMat.SetColor("_BaseColor", new Color(0.15f, 0.27f, 0.10f, 1f));

            var duckweedStripMat = new Material(shader) { name = "Mat_ShoreDuckweed", color = new Color(0.32f, 0.50f, 0.16f, 1f) };
            duckweedStripMat.SetColor("_BaseColor", new Color(0.32f, 0.50f, 0.16f, 1f));

            var budMat = new Material(shader) { name = "Mat_WaterLily_Bud", color = new Color(0.95f, 0.92f, 0.86f, 1f) };
            budMat.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.86f, 1f));

            Material[] padMats = { padOliveMat, padSunlitMat, padDeepMat };

            // 1. Dải bèo xanh mượt nổi sát chân tường kè bờ trong (z ~ -7.7m) và bờ ngoài (z ~ -22.9m) giống ảnh thực tế
            float[] stripZs = { -7.75f, -22.85f };
            for (int w = 0; w < stripZs.Length; w++)
            {
                for (int i = -18; i <= 18; i++)
                {
                    float sx = i * 1.45f;
                    if (Mathf.Abs(sx) < 3.2f) continue;
                    float h = Mathf.Sin(i * 1.93f + w * 3.1f);
                    var strip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    strip.name = $"ShoreDuckweed_{w}_{i}";
                    strip.transform.SetParent(lotusRoot, false);
                    strip.transform.localPosition = new Vector3(sx, MoatWaterSurfaceY + 0.014f, stripZs[w] + h * 0.28f);
                    strip.transform.localScale = new Vector3(1.25f + Mathf.Abs(h) * 0.85f, 0.008f, 0.65f + Mathf.Abs(h) * 0.45f);
                    var col = strip.GetComponent<Collider>();
                    if (col != null) DestroyImmediate(col);
                    strip.GetComponent<MeshRenderer>().sharedMaterial = duckweedStripMat;
                }
            }

            // 2. Các thảm lá súng/lá sen phẳng, mỏng tự nhiên kết thành mảng dày hai bên hào
            //    (chừa khoảng mặt nước xanh rêu phản chiếu ngay sát hai bên vòm cầu |x| < 5.2m)
            float[] sideSigns = { -1f, 1f };
            for (int s = 0; s < sideSigns.Length; s++)
            {
                float sign = sideSigns[s];
                for (int c = 0; c < 28; c++)
                {
                    float h1 = Mathf.Sin(c * 2.17f + s * 4.3f);
                    float h2 = Mathf.Cos(c * 3.71f - s * 2.8f);

                    // Phân bố thành mảng rộng tự nhiên từ x = ±5.2m ra tới ±28m
                    float cx = sign * (5.2f + (c * 0.82f) + h1 * 1.1f);
                    float cz = -15.3f + h2 * 6.4f;

                    var cluster = new GameObject($"LotusCluster_{s}_{c}").transform;
                    cluster.SetParent(lotusRoot, false);
                    cluster.localPosition = new Vector3(cx, MoatWaterSurfaceY + 0.018f, cz);
                    lotusClusters.Add(cluster);

                    int padCount = 7 + (c % 5);
                    for (int p = 0; p < padCount; p++)
                    {
                        float angle = p * (Mathf.PI * 2f / padCount) + h1 * 1.7f;
                        float dist = 0.25f + (p % 4) * 0.38f;
                        float px = Mathf.Cos(angle) * dist;
                        float pz = Mathf.Sin(angle) * dist;

                        var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        pad.name = "LilyPad";
                        pad.transform.SetParent(cluster, false);
                        float padDiam = 0.32f + ((p * 3 + c) % 4) * 0.14f;
                        pad.transform.localPosition = new Vector3(px, (p % 3) * 0.004f, pz);
                        // Lá súng mỏng dẹt nằm phẳng sát mặt nước giống ảnh thực tế
                        pad.transform.localScale = new Vector3(padDiam, 0.006f, padDiam * (0.86f + (p % 2) * 0.12f));
                        var col = pad.GetComponent<Collider>();
                        if (col != null) DestroyImmediate(col);
                        pad.GetComponent<MeshRenderer>().sharedMaterial = padMats[(p + c) % padMats.Length];
                    }

                    // Một vài nụ hoa súng trắng ngà nhỏ điểm xuyết nhẹ (không to thô như quả bóng)
                    if (c % 5 == 0)
                    {
                        var bloom = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        bloom.name = "WaterLilyBud";
                        bloom.transform.SetParent(cluster, false);
                        bloom.transform.localPosition = new Vector3(h1 * 0.22f, 0.05f, h2 * 0.22f);
                        bloom.transform.localScale = new Vector3(0.11f, 0.13f, 0.11f);
                        var bCol = bloom.GetComponent<Collider>();
                        if (bCol != null) DestroyImmediate(bCol);
                        bloom.GetComponent<MeshRenderer>().sharedMaterial = budMat;
                    }
                }
            }
        }

        private static GameObject CreateFlatBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!withCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
            }
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }
            return go;
        }

        public void ClearSpawnedModels()
        {
            var existing = transform.Find(SpawnedContainerName);
            if (existing != null)
            {
                if (Application.isPlaying)
                    Destroy(existing.gameObject);
                else
                    DestroyImmediate(existing.gameObject);
            }
        }

        public async Task RebuildAllAsync()
        {
            EnsureDefaultEntries();
            RemoveGreyboxIfNeeded();
            EnsureGroundFloor();
            ClearSpawnedModels();

            var container = new GameObject(SpawnedContainerName).transform;
            container.SetParent(transform, false);

            int placedCount = 0;
            foreach (var entry in models)
            {
                if (!entry.enabled || string.IsNullOrEmpty(entry.fileName)) continue;
                bool ok = await PlaceModel(entry, container);
                if (ok) placedCount++;
            }

            Debug.Log($"[CitadelModelPlacer] Hoàn tất đặt {placedCount} model vào Thành cổ Quảng Trị.", this);
        }

        private async Task<bool> PlaceModel(ModelEntry entry, Transform parent)
        {
            string relativeAssetPath = $"Assets/{modelFolder}/{entry.fileName}".Replace("\\", "/");
            // Editor: Assets/<modelFolder>; máy thật: StreamingAssets/RETURN72Models (chép tự động khi build)
            string fullPath = RETURN72.Return72ModelPaths.Resolve(modelFolder, entry.fileName);

            string nodeName = string.IsNullOrEmpty(entry.label)
                ? Path.GetFileNameWithoutExtension(entry.fileName)
                : $"{Path.GetFileNameWithoutExtension(entry.fileName)} ({entry.label})";

            Transform holder = null;

#if UNITY_EDITOR
            var importedPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(relativeAssetPath);
            // Nếu xekhach.glb vừa được cập nhật từ Blender (có 4 bánh rời Wheel_*) mà AssetDatabase chưa kịp reimport thì nạp trực tiếp từ đĩa qua glTFast
            if (importedPrefab != null && entry.fileName.Equals("xekhach.glb", StringComparison.OrdinalIgnoreCase))
            {
                bool hasBlenderWheels = false;
                foreach (var t in importedPrefab.GetComponentsInChildren<Transform>(true))
                {
                    if (t != null && t.name.StartsWith("Wheel_", StringComparison.OrdinalIgnoreCase))
                    {
                        hasBlenderWheels = true;
                        break;
                    }
                }
                if (!hasBlenderWheels)
                {
                    if (!Application.isPlaying)
                    {
                        UnityEditor.AssetDatabase.ImportAsset(relativeAssetPath, UnityEditor.ImportAssetOptions.ForceUpdate);
                        importedPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(relativeAssetPath);
                    }
                    else
                    {
                        importedPrefab = null;
                    }
                }
            }
            else if (importedPrefab != null && (entry.fileName.StartsWith("nam", StringComparison.OrdinalIgnoreCase) || entry.fileName.StartsWith("nu", StringComparison.OrdinalIgnoreCase)))
            {
                bool hasRigifyAnim = importedPrefab.GetComponentInChildren<SkinnedMeshRenderer>(true) != null &&
                                     importedPrefab.GetComponentInChildren<Animation>(true) != null;
                if (!hasRigifyAnim)
                {
                    if (!Application.isPlaying)
                    {
                        UnityEditor.AssetDatabase.ImportAsset(relativeAssetPath, UnityEditor.ImportAssetOptions.ForceUpdate);
                        importedPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(relativeAssetPath);
                    }
                    else
                    {
                        importedPrefab = null;
                    }
                }
            }
            else if (importedPrefab != null)
            {
                var mfCheck = importedPrefab.GetComponentInChildren<MeshFilter>(true);
                bool needsReimport = mfCheck != null && mfCheck.sharedMesh != null &&
                    (mfCheck.sharedMesh.vertexCount > 90000 ||
                     (entry.fileName.Equals("congthanh.glb", StringComparison.OrdinalIgnoreCase) && mfCheck.sharedMesh.bounds.size.x > 1.3f));
                if (needsReimport)
                {
                    if (!Application.isPlaying)
                    {
                        UnityEditor.AssetDatabase.ImportAsset(relativeAssetPath, UnityEditor.ImportAssetOptions.ForceUpdate);
                        importedPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(relativeAssetPath);
                    }
                    else
                    {
                        importedPrefab = null;
                    }
                }
            }
            else if (importedPrefab != null)
            {
                var mfCheck = importedPrefab.GetComponentInChildren<MeshFilter>(true);
                bool needsReimport = mfCheck != null && mfCheck.sharedMesh != null &&
                    (mfCheck.sharedMesh.vertexCount > 90000 ||
                     (entry.fileName.Equals("congthanh.glb", StringComparison.OrdinalIgnoreCase) && mfCheck.sharedMesh.bounds.size.x > 1.3f));
                if (needsReimport)
                {
                    if (!Application.isPlaying)
                    {
                        UnityEditor.AssetDatabase.ImportAsset(relativeAssetPath, UnityEditor.ImportAssetOptions.ForceUpdate);
                        importedPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(relativeAssetPath);
                    }
                    else
                    {
                        importedPrefab = null;
                    }
                }
            }
            else if (importedPrefab == null && !Application.isPlaying && File.Exists(fullPath))
            {
                UnityEditor.AssetDatabase.ImportAsset(relativeAssetPath, UnityEditor.ImportAssetOptions.ForceUpdate);
                importedPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(relativeAssetPath);
            }

            if (importedPrefab != null)
            {
                var holderGo = new GameObject(nodeName);
                holder = holderGo.transform;
                holder.SetParent(parent, false);
                holder.localPosition = Vector3.zero;
                holder.localRotation = Quaternion.identity;
                holder.localScale = Vector3.one;

                var instance = Instantiate(importedPrefab, holder);
                if (instance != null)
                {
                    instance.name = importedPrefab.name;
                    instance.transform.localPosition = Vector3.zero;
                    instance.transform.localRotation = Quaternion.identity;
                    instance.transform.localScale = Vector3.one;
                }
            }
#endif

            if (holder == null)
            {
                if (!RETURN72.Return72ModelPaths.Exists(fullPath))
                {
                    Debug.LogError($"[CitadelModelPlacer] Không tìm thấy {fullPath}", this);
                    return false;
                }

                holder = new GameObject(nodeName).transform;
                holder.SetParent(parent, false);
                holder.localPosition = Vector3.zero;
                holder.localRotation = Quaternion.identity;
                holder.localScale = Vector3.one;

                // Dùng bộ đệm dùng chung Return72RuntimeGltfCache để 24 tường thành, 45 cây, 4 cổng, 4 cầu chia sẻ ĐÚNG 1 Texture & Mesh trong RAM!
                bool instantiated = await RETURN72.Core.Return72RuntimeGltfCache.InstantiateIntoAsync(
                    fullPath, holder, keepCpuMeshReadable: entry.trimMode != RoadMeshTrimMode.None);
                if (!instantiated)
                {
                    Destroy(holder.gameObject);
                    Debug.LogError($"[CitadelModelPlacer] Không dựng được {entry.fileName}", this);
                    return false;
                }
            }

            // Quan trọng: luôn tính finalScale từ bounds gốc TRƯỚC khi cắt lan can (preTrimBounds)
            // để khi cắt bỏ lan can của StreetSidewalk, maxDimension không bị sụt từ 1.90 xuống 0.84 làm tấm đường bị phóng to gấp đôi gây lỗi tràn lên cầu như Ảnh 2!
            Bounds preTrimBounds = CalculateHierarchyBounds(holder);
            float maxDimension = Mathf.Max(preTrimBounds.size.x, preTrimBounds.size.y, preTrimBounds.size.z);

            if (entry.trimMode == RoadMeshTrimMode.HorizontalCrosswalk)
            {
                TrimHorizontalCrosswalkRailings(holder, trimWallSide: true, trimFrontSide: true);
            }
            else if (entry.trimMode == RoadMeshTrimMode.StreetSidewalk)
            {
                TrimStreetSidewalkRailings(holder);
            }
            else if (entry.trimMode == RoadMeshTrimMode.CleanWallEdge)
            {
                TrimBrokenWallEdge(holder);
            }
            else if (entry.trimMode == RoadMeshTrimMode.BridgeSpan)
            {
                TrimBridgeSpanEnds(holder);
            }

            float finalScale = entry.scale > 0f ? entry.scale : 1f;
            if (entry.targetSizeMeters > 0f && maxDimension > 0.0001f)
            {
                finalScale = entry.targetSizeMeters / maxDimension;
            }

            Vector3 mult = entry.axisScaleMultiplier;
            if (mult == Vector3.zero) mult = Vector3.one;
            holder.localEulerAngles = entry.eulerRotation;
            holder.localScale = new Vector3(finalScale * mult.x, finalScale * mult.y, finalScale * mult.z);

            holder.localPosition = entry.position;
            if (entry.sitOnGround)
            {
                Bounds worldBounds = CalculateHierarchyBounds(holder);
                float bottomOffset = holder.position.y - worldBounds.min.y;
                holder.position += new Vector3(0f, bottomOffset, 0f);
            }

            SetupColliders(holder, entry.colliderKind);

            return true;
        }

        /// <summary>
        /// Cắt bỏ phần đầu tường bị vỡ nham nhở (x < -0.58 hoặc x > 0.62 trong mesh congthanh.glb)
        /// để 2 cánh tường thành hoàn toàn vuông vức, nguyên vẹn, không để lộ phần gạch hỏng ở hai rìa.
        /// </summary>
        /// <summary>
        /// Cắt gọn phần đầu mút lan can cầu (|x| > 0.90f trong mesh duongdi.glb của cầu)
        /// để 2 đầu thành cầu kết thúc phẳng phiu ngay tại điểm nối chữ L với lan can bờ sông, không bị thò đoạn thừa như Ảnh 2!
        /// </summary>
        private static void TrimBridgeSpanEnds(Transform holder)
        {
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
            {
                Mesh src = mf.sharedMesh;
                if (src == null) continue;

                Vector3[] verts = src.vertices;
                int subMeshCount = src.subMeshCount;

                Mesh trimmed = Instantiate(src);
                trimmed.name = src.name + "_TrimmedBridgeSpan";
                trimmed.indexFormat = IndexFormat.UInt32;

                for (int s = 0; s < subMeshCount; s++)
                {
                    int[] tris = src.GetTriangles(s);
                    var kept = new List<int>(tris.Length);

                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 v0 = verts[tris[i]];
                        Vector3 v1 = verts[tris[i + 1]];
                        Vector3 v2 = verts[tris[i + 2]];

                        float maxY = Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y));
                        // Giữ nguyên 100% mặt sàn cầu
                        if (maxY <= -0.088f)
                        {
                            kept.Add(tris[i]);
                            kept.Add(tris[i + 1]);
                            kept.Add(tris[i + 2]);
                            continue;
                        }

                        // Đối với phần lan can cầu (y > -0.088f):
                        // Mặt lan can bờ sông nằm tại z = -5.4m và z = -25.2m (tức cách tâm cầu z = -15.3m đúng 9.9m).
                        // Với cầu dài 20.6m (scale = 10.83), 9.9m tương ứng với |x| = 0.914f nhưng do lan can có đầu vát dốc ở 2 mút (|x| > 0.72f),
                        // ta cắt phần lan can ở |avgX| > 0.86f để đầu thành cầu ăn khớp vuông vức chữ L vào đúng dãy lan can bờ sông, không thò sang hai bên như Ảnh 2!
                        float avgX = (v0.x + v1.x + v2.x) / 3f;
                        if (Mathf.Abs(avgX) > 0.86f)
                        {
                            continue;
                        }

                        kept.Add(tris[i]);
                        kept.Add(tris[i + 1]);
                        kept.Add(tris[i + 2]);
                    }

                    trimmed.SetTriangles(kept, s, true);
                }

                trimmed.RecalculateBounds();
                mf.sharedMesh = trimmed;
            }
        }

        private static void TrimBrokenWallEdge(Transform holder)
        {
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
            {
                Mesh src = mf.sharedMesh;
                if (src == null) continue;

                Vector3[] verts = src.vertices;
                int subMeshCount = src.subMeshCount;

                Mesh trimmed = Instantiate(src);
                trimmed.name = src.name + "_CleanWall";
                trimmed.indexFormat = IndexFormat.UInt32;

                for (int s = 0; s < subMeshCount; s++)
                {
                    int[] tris = src.GetTriangles(s);
                    var kept = new List<int>(tris.Length);

                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 v0 = verts[tris[i]];
                        Vector3 v1 = verts[tris[i + 1]];
                        Vector3 v2 = verts[tris[i + 2]];

                        float avgX = (v0.x + v1.x + v2.x) / 3f;
                        // Giữ lại phần thân tường nguyên vẹn từ x = -0.58 đến x = +0.58, cắt bỏ phần rìa gạch sứt mẻ ở 2 đầu
                        if (avgX < -0.58f || avgX > 0.58f)
                        {
                            continue;
                        }

                        kept.Add(tris[i]);
                        kept.Add(tris[i + 1]);
                        kept.Add(tris[i + 2]);
                    }

                    trimmed.SetTriangles(kept, s, true);
                }

                trimmed.RecalculateBounds();
                mf.sharedMesh = trimmed;
            }
        }

        private static void TrimHorizontalCrosswalkRailings(Transform holder, bool trimWallSide, bool trimFrontSide)
        {
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
            {
                Mesh src = mf.sharedMesh;
                if (src == null) continue;

                Vector3[] verts = src.vertices;
                int subMeshCount = src.subMeshCount;

                Mesh trimmed = Instantiate(src);
                trimmed.name = src.name + "_TrimmedCrosswalk";
                trimmed.indexFormat = IndexFormat.UInt32;

                for (int s = 0; s < subMeshCount; s++)
                {
                    int[] tris = src.GetTriangles(s);
                    var kept = new List<int>(tris.Length);

                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 v0 = verts[tris[i]];
                        Vector3 v1 = verts[tris[i + 1]];
                        Vector3 v2 = verts[tris[i + 2]];

                        float maxY = Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y));
                        if (maxY <= -0.088f)
                        {
                            kept.Add(tris[i]);
                            kept.Add(tris[i + 1]);
                            kept.Add(tris[i + 2]);
                            continue;
                        }

                        float avgZ = (v0.z + v1.z + v2.z) / 3f;
                        float avgX = (v0.x + v1.x + v2.x) / 3f;

                        if (trimWallSide && avgZ > 0.18f)
                        {
                            continue;
                        }

                        // Cắt bỏ đoạn lan can phía trước tại điểm giao nhau với cầu (|avgX| < 0.083f tương ứng đúng bề rộng phủ bì 3.0m của 2 thành cầu)
                        // để 2 thành lan can ngang nối khít chữ L vào đúng mặt ngoài của 2 thành lan can cầu, không bị hở khe như Ảnh 3!
                        if (trimFrontSide && avgZ < -0.18f && Mathf.Abs(avgX) < 0.083f)
                        {
                            continue;
                        }

                        kept.Add(tris[i]);
                        kept.Add(tris[i + 1]);
                        kept.Add(tris[i + 2]);
                    }

                    trimmed.SetTriangles(kept, s, true);
                }

                trimmed.RecalculateBounds();
                mf.sharedMesh = trimmed;
            }
        }

        private static void TrimStreetSidewalkRailings(Transform holder)
        {
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
            {
                Mesh src = mf.sharedMesh;
                if (src == null) continue;

                Vector3[] verts = src.vertices;
                int subMeshCount = src.subMeshCount;

                Mesh trimmed = Instantiate(src);
                trimmed.name = src.name + "_TrimmedSidewalk";
                trimmed.indexFormat = IndexFormat.UInt32;

                for (int s = 0; s < subMeshCount; s++)
                {
                    int[] tris = src.GetTriangles(s);
                    var kept = new List<int>(tris.Length);

                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 v0 = verts[tris[i]];
                        Vector3 v1 = verts[tris[i + 1]];
                        Vector3 v2 = verts[tris[i + 2]];

                        float maxY = Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y));
                        // Cắt bỏ toàn bộ cả 2 dãy lan can (y > -0.088f), chỉ giữ lại mặt sàn đá phẳng để làm lòng đường mở rộng phía trước xe khách
                        if (maxY <= -0.088f)
                        {
                            kept.Add(tris[i]);
                            kept.Add(tris[i + 1]);
                            kept.Add(tris[i + 2]);
                        }
                    }

                    trimmed.SetTriangles(kept, s, true);
                }

                trimmed.RecalculateBounds();
                mf.sharedMesh = trimmed;
            }
        }

        private static Bounds CalculateHierarchyBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return new Bounds(root.position, Vector3.one);
            }

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private void SetupColliders(Transform holder, ColliderKind kind)
        {
            if (kind == ColliderKind.None) return;

            string hName = holder.name.ToLowerInvariant();

            // 1. Cầu đá & Đường đi ngang (duongdi_cau / duongdi_ngang):
            //    TUYỆT ĐỐI không bọc 1 BoxCollider cao 1.1m trùm kín cả 2 thành lan can (sẽ đẩy nhân vật văng xuống sông hoặc chắn lối đi!).
            //    Chỉ tạo mặt sàn phẳng ở phần đế đường đi (sàn cầu đã có thêm Bridge_SafetyDeckColliders bảo vệ 2 lan can).
            if (hName.Contains("duongdi_cau") || hName.Contains("duongdi_ngang") || hName.Contains("duongdi"))
            {
                Bounds wb = CalculateHierarchyBounds(holder);
                var deckColGo = new GameObject("WalkwayFlatDeckCollider");
                deckColGo.transform.SetParent(holder, true);
                deckColGo.transform.position = new Vector3(wb.center.x, 0.08f, wb.center.z);
                deckColGo.transform.rotation = Quaternion.identity;
                deckColGo.transform.localScale = new Vector3(
                    1f / Mathf.Max(0.001f, Mathf.Abs(holder.lossyScale.x)),
                    1f / Mathf.Max(0.001f, Mathf.Abs(holder.lossyScale.y)),
                    1f / Mathf.Max(0.001f, Mathf.Abs(holder.lossyScale.z)));
                var bc = deckColGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(wb.size.x, 0.18f, wb.size.z);
                return;
            }

            // 2. Bốn Cổng Thành (thanhco.glb):
            //    Tạo 3 khối BoxCollider ghép (Trụ trái + Trụ phải + Lầu vòm phía trên) để CHỪA TRỐNG LÒNG VÒM CỔNG rộng 3.4m x cao 3.4m
            //    giúp Hải đi bộ xuyên qua cả 4 cổng (Cổng Tiền, Cổng Hữu ra sông Thạch Hãn, Cổng Tả, Cổng Hậu) mượt mà!
            if (hName.Contains("thanhco"))
            {
                var gateColRoot = new GameObject("GateCompoundArchColliders");
                gateColRoot.transform.SetParent(holder, false);
                // Quy đổi sang mét thế giới bất chấp scale của holder
                Vector3 inv = new Vector3(
                    1f / Mathf.Max(0.001f, Mathf.Abs(holder.lossyScale.x)),
                    1f / Mathf.Max(0.001f, Mathf.Abs(holder.lossyScale.y)),
                    1f / Mathf.Max(0.001f, Mathf.Abs(holder.lossyScale.z)));
                gateColRoot.transform.localScale = inv;

                var leftPillar = new GameObject("GatePillar_L");
                leftPillar.transform.SetParent(gateColRoot.transform, false);
                leftPillar.transform.localPosition = new Vector3(-3.35f, 2.5f, 0f);
                leftPillar.AddComponent<BoxCollider>().size = new Vector3(3.3f, 5.0f, 5.4f);

                var rightPillar = new GameObject("GatePillar_R");
                rightPillar.transform.SetParent(gateColRoot.transform, false);
                rightPillar.transform.localPosition = new Vector3(3.35f, 2.5f, 0f);
                rightPillar.AddComponent<BoxCollider>().size = new Vector3(3.3f, 5.0f, 5.4f);

                var topArch = new GameObject("GateUpperTower");
                topArch.transform.SetParent(gateColRoot.transform, false);
                topArch.transform.localPosition = new Vector3(0f, 5.2f, 0f);
                topArch.AddComponent<BoxCollider>().size = new Vector3(10.0f, 3.6f, 5.4f);
                return;
            }

            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;

                uint triangles = mf.sharedMesh.GetIndexCount(0) / 3u;
                bool useBox = kind == ColliderKind.Box ||
                              (kind == ColliderKind.Auto && triangles > (uint)mobileMeshColliderTriangleLimit);

                if (useBox)
                {
                    Vector3 lossy = mf.transform.lossyScale;
                    if (lossy.x < 0f || lossy.y < 0f || lossy.z < 0f)
                    {
                        var colHolder = new GameObject("Collider_PositiveScale");
                        colHolder.transform.SetParent(mf.transform, false);
                        colHolder.transform.localScale = new Vector3(
                            lossy.x < 0f ? -1f : 1f,
                            lossy.y < 0f ? -1f : 1f,
                            lossy.z < 0f ? -1f : 1f
                        );
                        var bc = colHolder.AddComponent<BoxCollider>();
                        bc.center = mf.sharedMesh.bounds.center;
                        bc.size = mf.sharedMesh.bounds.size;
                    }
                    else
                    {
                        var bc = mf.gameObject.AddComponent<BoxCollider>();
                        bc.center = mf.sharedMesh.bounds.center;
                        bc.size = mf.sharedMesh.bounds.size;
                    }
                }
                else
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
        }
    }
}
