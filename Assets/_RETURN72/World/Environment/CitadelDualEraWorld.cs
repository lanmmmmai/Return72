using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using RETURN72.Characters;
using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Narrative;
using RETURN72.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace RETURN72.World
{
    /// <summary>
    /// Quản lý không gian song hành Hai Thời Kỳ (Hiện tại 2020s ↔ Mùa hè đỏ lửa 1972) trên cùng bố cục Thành cổ Quảng Trị:
    /// - Khi sang năm 1972:
    ///   + Ẩn triệt để 100% công trình công viên hiện đại chưa tồn tại năm 1972 (Đài tưởng niệm 1990s, Bảo tàng mới,
    ///     Chòi nghỉ, Bồn hoa cây cảnh cắt tỉa, Sân đá hoa cương trắng, Thảm gạch đỏ mới, Xe khách, Hồ sen, Cây công viên xanh tốt).
    ///   + Thay 4 cổng mới bằng cổng cổ trúng pháo sứt vỡ (thanhco2.glb) & cầu đá đổ nát (cau.glb) nhưng vẫn giữ nguyên Collider vòm cổng/sàn cầu an toàn.
    ///   + Dựng nền đất bùn đỏ bazan trộn gạch vụn, 14 hố bom 3D có bờ đất đắp nổi & vũng nước đục, Tòa Dinh Hành Chính / Lao Xá cổ đổ nát
    ///     ở trung tâm (dinh_hanhchinh_do1972.glb), 22 thân cây cháy cụt ngọn (cay_chay_1972.glb), tuyến giao thông hào bao cát (khungdanh.glb,
    ///     baocat.glb, cocgo.glb), hầm chữ A chỉ huy & quân y (hamtruam.glb, hamlanhnan.glb, vogdu.glb, dienthoai.glb, dendau.glb),
    ///     xác xe tăng/thiết giáp/xe jeep cháy (xetang.glb, thietgiap.glb, xe.glb), cột khói đen, mưa mùa hè và chớp pháo chân trời.
    /// </summary>
    [DisallowMultipleComponent]
    public class CitadelDualEraWorld : MonoBehaviour
    {
        public static CitadelDualEraWorld Instance { get; private set; }

        private Transform rootSharedWestRiver;
        private Transform rootPresent2020sOnly;
        private Transform rootWar1972Only;
        private Transform rootMemoryPoints;

        private ParticleSystem rainAndAshParticles;
        private Transform cameraRainFollower;
        private Light distantArtilleryFlashLight;
        private readonly List<Light> firePointLights = new List<Light>();
        private readonly List<Transform> parachuteFlareTransforms = new List<Transform>();
        private readonly List<Vector3> parachuteFlareBasePositions = new List<Vector3>();

        private struct PatrollingSoldier1972
        {
            public Transform Root;
            public Animation LegacyAnim;
            public Vector3 PointA;
            public Vector3 PointB;
            public float Speed;
            public float PhaseOffset;
        }
        private readonly List<PatrollingSoldier1972> patrollingSoldiers1972 = new List<PatrollingSoldier1972>();

        // 6 đoạn tường Vauban gạch vồ bị bom pháo đánh sập thành cửa mở nham nhở trong 81 ngày đêm mùa hè 1972
        private static readonly Vector2[] BreachedWallSegmentCenters =
        {
            new Vector2(-25.8f,   0.0f), // Tường Nam - Trái 2
            new Vector2( 25.8f,   0.0f), // Tường Nam - Phải 2
            new Vector2(-52.0f,  26.2f), // Tường Tây - Nam 2
            new Vector2( 52.0f,  26.2f), // Tường Đông - Nam 2
            new Vector2( 52.0f,  77.8f), // Tường Đông - Bắc 2
            new Vector2(-25.8f, 104.0f), // Tường Bắc - Tây 2
        };

        private int lastObservedSpawnedChildCount = -1;
        private TimelineEra lastAppliedEra = TimelineEra.Present2020s;
        private bool isBuilt;
        private bool isWar1972Spawned;
        private bool isSpawningWar1972;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachToScene()
        {
            if (Instance != null) return;
            var placer = FindAnyObjectByType<CitadelModelPlacer>();
            if (placer == null) return;
            var go = new GameObject("_RETURN72_DualEraWorld");
            Instance = go.AddComponent<CitadelDualEraWorld>();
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

        private void OnEnable()
        {
            EventBus.Subscribe<TimelineChangedEvent>(OnTimelineChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<TimelineChangedEvent>(OnTimelineChanged);
        }

        private async void Start()
        {
            await BuildWorldExtensionsAsync();
            TimelineEra current = GameManager.Instance != null ? GameManager.Instance.CurrentEra : TimelineEra.Present2020s;
            ApplyEraVisuals(current);
        }

        private void OnTimelineChanged(TimelineChangedEvent evt)
        {
            ApplyEraVisuals(evt.Era);
        }

        public async Task BuildWorldExtensionsAsync()
        {
            if (isBuilt) return;
            isBuilt = true;

            rootSharedWestRiver = new GameObject("WestAxis_ThachHanRiver_Shared").transform;
            rootSharedWestRiver.SetParent(transform, false);

            rootPresent2020sOnly = new GameObject("Era_Present2020s_Landmarks").transform;
            rootPresent2020sOnly.SetParent(transform, false);

            rootWar1972Only = new GameObject("Era_War1972_Battlefield").transform;
            rootWar1972Only.SetParent(transform, false);

            rootMemoryPoints = new GameObject("Narrative_5_MemoryPoints").transform;
            rootMemoryPoints.SetParent(transform, false);

            BuildThachHanRiverAndWestAxisGeometry();
            Setup5MemoryPoints();
            Create1972RainAndSmokeAtmosphere();

            await SpawnPresentWestLandmarksAsync();

            // Tối ưu RAM quyết định trên iPhone (chống Jetsam OOM 3GB):
            // KHÔNG nạp trước 70 model chiến trường 1972 lúc đang chạy Intro 2020s! Chỉ nạp khi thực sự bước vào năm 1972.
            if (GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972)
            {
                await EnsureWar1972SpawnedAsync();
            }
        }

        public async Task EnsureWar1972SpawnedAsync()
        {
            if (isWar1972Spawned) return;
            while (isSpawningWar1972)
            {
                await Task.Yield();
                if (isWar1972Spawned) return;
            }
            isSpawningWar1972 = true;

            // Giải phóng ngay các model độc quyền của 2020s không dùng trong 1972 để dành trọn vẹn RAM cho chiến trường 1972!
            Return72RuntimeGltfCache.TrimUnusedMemoryAsync(
                "ham_hanh_trang.glb", "baotang_thanhco.glb", "daituongniem.glb", "xekhach.glb",
                "bonhoa_quangtruong.glb", "choinghi.glb", "cay.glb", "cay2.glb", "cay3.glb", "caydua.glb");

            await Spawn1972CitadelRuinsAndCharactersAsync();
            isWar1972Spawned = true;
            isSpawningWar1972 = false;

            // Đồng bộ lại ngay toàn bộ ẩn/hiện & màu tường ám khói sau khi dựng xong chiến trường 1972
            ApplyEraVisuals(lastAppliedEra);
        }

        // =========================================================================================
        // 1. SÔNG THẠCH HÃN, BỜ CÁT, BẾN THẢ HOA & QUẢNG TRƯỜNG GIẢI PHÓNG PHÍA TÂY CỔNG HỮU
        // =========================================================================================
        private void BuildThachHanRiverAndWestAxisGeometry()
        {
            Material stoneMat = Return72MobileGraphics.CreateLitMaterial("M_WestPlazaStone", new Color(0.68f, 0.67f, 0.63f, 1f), 0.22f);
            Material mudWestMat = Return72MobileGraphics.CreateLitMaterial("M_WestMud1972", new Color(0.24f, 0.19f, 0.15f, 1f), 0.10f);
            Material sandMat = Return72MobileGraphics.CreateLitMaterial("M_ThachHanSandBank", new Color(0.56f, 0.50f, 0.40f, 1f), 0.15f);
            Material riverMat = Return72MobileGraphics.CreateLitMaterial("M_ThachHanWater", new Color(0.13f, 0.22f, 0.18f, 1f), 0.90f, 0.12f);

            // Sàn collider dùng chung từ Cổng Tây ra bờ sông Thạch Hãn (luôn đi được ở cả 2 thời kỳ)
            var westColliderFloor = new GameObject("WestAxis_WalkableCollider");
            westColliderFloor.transform.SetParent(rootSharedWestRiver, false);
            westColliderFloor.transform.position = new Vector3(-110f, -0.02f, 52f);
            westColliderFloor.AddComponent<BoxCollider>().size = new Vector3(60f, 0.10f, 56f);

            // Mặt sân lát đá Quảng trường Giải phóng CHỈ hiện ở thời Hiện tại 2020s (nối khít tới mố ngoài Cầu Tây x = -77.1)
            CreateStaticBox(rootPresent2020sOnly, "WestPlaza_Walkway", new Vector3(-107.0f, 0.14f, 52f), new Vector3(61f, 0.28f, 8.5f), stoneMat, withCollider: false);
            CreateStaticBox(rootPresent2020sOnly, "LiberationSquare_Pad", new Vector3(-106f, 0.02f, 52f), new Vector3(36f, 0.05f, 48f), stoneMat, withCollider: false);

            // Mặt đất bùn nhão ngoài Cổng Tây nối khít từ mố ngoài Cầu Tây (x = -77.0) ra Bến Vượt năm 1972 (cao hơn mặt nước hào 0.15m)
            CreateStaticBox(rootWar1972Only, "WestBattlefield_MudGround1972", new Vector3(-107.5f, 0.15f, 52f), new Vector3(61f, 0.30f, 118f), mudWestMat, withCollider: false);

            // Bờ cát thoải sông Thạch Hãn (x = -136 .. -148)
            var slopeGo = CreateStaticBox(rootSharedWestRiver, "ThachHan_SandSlope", new Vector3(-142f, -0.22f, 52f), new Vector3(14f, 0.25f, 160f), sandMat, withCollider: true);
            slopeGo.transform.localRotation = Quaternion.Euler(0f, 0f, 3.2f);

            // Lòng sông & Mặt nước sông Thạch Hãn phía Tây
            CreateStaticBox(rootSharedWestRiver, "ThachHan_RiverBed", new Vector3(-190f, -1.8f, 52f), new Vector3(96f, 0.4f, 240f), sandMat, withCollider: true);
            var waterGo = CreateStaticBox(rootSharedWestRiver, "ThachHan_WaterSurface", new Vector3(-190f, -0.52f, 52f), new Vector3(92f, 0.08f, 240f), riverMat, withCollider: false);
            waterGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Tường chắn an toàn vô hình sát mép nước sâu (x = -148.5)
            var guardGo = new GameObject("ThachHan_DeepWaterBarrier");
            guardGo.transform.SetParent(rootSharedWestRiver, false);
            guardGo.transform.position = new Vector3(-148.5f, 1.2f, 52f);
            guardGo.AddComponent<BoxCollider>().size = new Vector3(0.8f, 3.0f, 240f);

            // Bến thả hoa & Hoa đăng trên sông Thạch Hãn (chỉ hiện ở thời Hiện tại 2020s)
            Material stepMat = Return72MobileGraphics.CreateLitMaterial("M_FlowerDockStep", new Color(0.74f, 0.72f, 0.68f, 1f), 0.28f);
            for (int s = 0; s < 5; s++)
            {
                CreateStaticBox(rootPresent2020sOnly, $"BenThaHoa_Step_{s}",
                    new Vector3(-137.5f - s * 1.4f, -0.02f - s * 0.11f, 52f),
                    new Vector3(1.5f, 0.16f, 14f), stepMat, withCollider: true);
            }

            Material lanternMat = Return72MobileGraphics.CreateUnlitMaterial("M_FloatingFlowerLantern", new Color(0.96f, 0.62f, 0.28f, 1f));
            for (int i = 0; i < 14; i++)
            {
                var fl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                fl.name = $"HoaDang_{i}";
                fl.transform.SetParent(rootPresent2020sOnly, false);
                fl.transform.position = new Vector3(-151f - (i % 4) * 3.2f, -0.46f, 38f + i * 2.2f);
                fl.transform.localScale = new Vector3(0.24f, 0.14f, 0.24f);
                if (fl.GetComponent<Collider>() != null) Destroy(fl.GetComponent<Collider>());
                fl.GetComponent<MeshRenderer>().sharedMaterial = lanternMat;
            }

            // Tương tác Hiện tại (2020s): Dâng hương Đài tưởng niệm & Thả hoa đăng sông Thạch Hãn
            var incenseGo = new GameObject("DaiTuongNiem_DangHuong_2020s");
            incenseGo.transform.SetParent(rootPresent2020sOnly, false);
            incenseGo.transform.position = new Vector3(0f, 0.22f, 41.0f);
            var incenseInter = incenseGo.AddComponent<Interactable>();
            incenseInter.InteractableId = "Present_DangHuong_DaiTuongNiem";
            incenseInter.ActionVerb = "Dâng hương tưởng niệm 81 ngày đêm Thành cổ Quảng Trị";
            incenseInter.MaxDistance = 3.0f;
            incenseInter.Availability = EraAvailability.OnlyPresent2020s;
            incenseInter.Interacted += p =>
            {
                RETURN72.Audio.AudioManager.Instance?.PlayRelicPickupCue();
                SaveService.Instance.SetFlag("tribute_incense_done", true);
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice(
                    "\"Nhẹ bước chân và nói khẽ thôi / Cho đồng đội tôi nằm yên dưới cỏ...\"");
            };

            var lanternDockGo = new GameObject("BenThaHoa_ThaHoaDang_2020s");
            lanternDockGo.transform.SetParent(rootPresent2020sOnly, false);
            lanternDockGo.transform.position = new Vector3(-138.0f, 0.05f, 52.0f);
            var lanternInter = lanternDockGo.AddComponent<Interactable>();
            lanternInter.InteractableId = "Present_ThaHoaDang_ThachHan";
            lanternInter.ActionVerb = "Thả hoa đăng tưởng niệm trên sông Thạch Hãn";
            lanternInter.MaxDistance = 3.0f;
            lanternInter.Availability = EraAvailability.OnlyPresent2020s;
            lanternInter.Interacted += p =>
            {
                SpawnReleasedRiverLantern(lanternMat);
                RETURN72.Audio.AudioManager.Instance?.PlayRelicPickupCue();
                SaveService.Instance.SetFlag("released_flower_lantern", true);
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice(
                    "Ngọn hoa đăng đã trôi nhẹ theo dòng Thạch Hãn tri ân các anh hùng liệt sĩ 1972.");
            };
        }

        private void SpawnReleasedRiverLantern(Material mat)
        {
            if (rootPresent2020sOnly == null) return;
            var fl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fl.name = "HoaDang_NguoiChoiTha";
            fl.transform.SetParent(rootPresent2020sOnly, false);
            fl.transform.position = new Vector3(-148.5f, -0.44f, 52f + UnityEngine.Random.Range(-2.5f, 2.5f));
            fl.transform.localScale = new Vector3(0.32f, 0.18f, 0.32f);
            if (fl.GetComponent<Collider>() != null) Destroy(fl.GetComponent<Collider>());
            fl.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private async Task SpawnPresentWestLandmarksAsync()
        {
            await SpawnModelSimpleAsync(rootPresent2020sOnly, "thapchuong_thanhco.glb", "ThapChuong_ThanhCo_2007", 11.6f, new Vector3(-104f, 0.05f, 68f), 0f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootPresent2020sOnly, "nhahanhle_thanhco.glb", "NhaHanhLe_ThanhCo", 16.5f, new Vector3(-118f, 0.05f, 35f), 180f, addBoxCollider: true);
        }

        // =========================================================================================
        // 2. NĂM ĐIỂM KÝ ỨC (MP-01 ĐẾN MP-05)
        // =========================================================================================
        private void Setup5MemoryPoints()
        {
            CreateMemoryPointNode("MP-01", "Cửa Đông Thành cổ (Mở Hồi 1)", MemoryPointKind.Gateway, 1, "Act1_CuaDong", false, new Vector3(44f, 0.18f, 52f));
            CreateMemoryPointNode("MP-02", "Hầm Dinh Tỉnh Trưởng (Mở Hồi 2)", MemoryPointKind.Gateway, 2, "Act2_HamDinhTinhTruong", true, new Vector3(-102f, 0.08f, 44f));
            CreateMemoryPointNode("MP-03", "Bến Vượt Sông Thạch Hãn (Điểm Vọng)", MemoryPointKind.Echo, 2, "Echo_ReturnPresent", false, new Vector3(-142f, 0.02f, 52f), echoSec: 65f);
            CreateMemoryPointNode("MP-04", "Góc Đông Bắc Thành cổ (Mở Hồi 3)", MemoryPointKind.Gateway, 3, "Act3_GocDongBac", false, new Vector3(42f, 0.18f, 94f));
            CreateMemoryPointNode("MP-05", "Cửa Tây Thành cổ (Khép Lại Hồi 4)", MemoryPointKind.Closure, 4, "Act4_CuaTay_Closure", false, new Vector3(-44f, 0.18f, 52f));
        }

        private void CreateMemoryPointNode(string code, string title, MemoryPointKind kind, int act, string cutsceneId, bool reconstruction, Vector3 pos, float echoSec = 65f)
        {
            var go = new GameObject($"{code}_{title}");
            go.transform.SetParent(rootMemoryPoints, false);
            go.transform.position = pos;
            var mp = go.AddComponent<MemoryPoint>();
            mp.Configure(code, title, kind, act, cutsceneId, reconstruction, echoSec);
        }

        // =========================================================================================
        // 3. TOÀN CẢNH THÀNH CỔ MÙA HÈ ĐỎ LỬA 1972 (KHÔNG CÒN DẤU VẾT CÔNG VIÊN HIỆN ĐẠI!)
        // =========================================================================================
        private async Task Spawn1972CitadelRuinsAndCharactersAsync()
        {
            const float cy = 0.17f;

            // (A) Mặt đất bùn đỏ bazan cày xới trộn gạch vỡ + 14 Hố bom 3D có vành đất đắp nổi + Cột khói + Pháo sáng đèn dù
            Build1972MudTerrainSculptedCratersAndSmoke(rootWar1972Only, cy);
            Build1972ParachuteFlares(rootWar1972Only);

            // (B) 4 CỔNG THÀNH & 6 ĐOẠN TƯỜNG GẠCH VỒ BỊ ĐÁNH SẬP THEO TƯ LIỆU CỤC DI SẢN VĂN HÓA (dsvh.gov.vn):
            //     - Cửa Tiền (Nam) & Cửa Hậu (Bắc): sập mái vọng lâu, khung vòm gạch vồ trúng đạn sứt vỡ (thanhco2.glb).
            //     - Cửa Tả (Đông, MP-01) & Cửa Hữu (Tây, MP-05): bị bom pháo san phẳng hoàn toàn năm 1972, chỉ còn hai mố trụ gạch vồ đổ nham nhở (cong_sap_1972.glb, chừa thông lối vòm 4m!).
            await SpawnModelSimpleAsync(rootWar1972Only, "thanhco2.glb",      "CongTien_DoNat_1972",       13.8f, new Vector3(0f, 0f, 0f),      0f,   addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "thanhco2.glb",      "CongHau_DoNat_1972",        13.8f, new Vector3(0f, 0f, 104f),   180f,  addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "cong_sap_1972.glb", "CongHuu_SapHoanToan_1972",  14.2f, new Vector3(-52f, 0f, 52f),   90f,  addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "cong_sap_1972.glb", "CongTa_SapHoanToan_1972",   14.2f, new Vector3(52f, 0f, 52f),   -90f,  addBoxCollider: false);

            // 6 đoạn tường thành gạch vồ Minh Mạng (1837) bị pháo B-52 và pháo hạm khoan thủng thành mảng tường vỡ nham nhở
            (Vector3 pos, float yaw)[] wallBreaches =
            {
                (new Vector3(-25.8f, 0f,   0.0f),   0f),
                (new Vector3( 25.8f, 0f,   0.0f), 180f),
                (new Vector3(-52.0f, 0f,  26.2f),  90f),
                (new Vector3( 52.0f, 0f,  26.2f), -90f),
                (new Vector3( 52.0f, 0f,  77.8f), -90f),
                (new Vector3(-25.8f, 0f, 104.0f), 180f),
            };
            for (int bIdx = 0; bIdx < wallBreaches.Length; bIdx++)
            {
                await SpawnModelSimpleAsync(rootWar1972Only, "cong_sap_1972.glb", $"TuongThanh_VoSap_1972_{bIdx}",
                    14.8f, wallBreaches[bIdx].pos, wallBreaches[bIdx].yaw, addBoxCollider: false);
            }

            // 4 Cầu đá qua hào năm 1972 (cau.glb) + Mố cầu đá & Bờ đất hai đầu cầu nối khít vào đất liền (KHÔNG ngắn, KHÔNG lơ lửng!)
            await SpawnBridge1972ConnectedAsync(rootWar1972Only, "CauDaVo_Nam_1972",  new Vector3(  0.0f, -0.35f, -15.3f),  90f, lengthM: 25.4f);
            await SpawnBridge1972ConnectedAsync(rootWar1972Only, "CauDaVo_Tay_1972",  new Vector3(-67.3f,  0.34f,  52.0f),   0f, lengthM: 26.0f);
            await SpawnBridge1972ConnectedAsync(rootWar1972Only, "CauDaVo_Dong_1972", new Vector3( 67.3f,  0.34f,  52.0f), 180f, lengthM: 26.0f);
            await SpawnBridge1972ConnectedAsync(rootWar1972Only, "CauDaVo_Bac_1972",  new Vector3(  0.0f,  0.34f, 119.3f), -90f, lengthM: 26.0f);
            Build1972RiverbanksAndBridgeApproaches(rootWar1972Only);

            // 4 Pháo đài góc Vauban gạch vồ trúng pháo (phaodai_1972.glb) thay thế 4 khối pháo đài trơn của 2020s
            (string cornerName, Vector3 cornerPos, float yaw)[] cornerBastions =
            {
                ("PhaoDai1972_TayNam",  new Vector3(-52f, 0f,   0f),   45f),
                ("PhaoDai1972_DongNam", new Vector3( 52f, 0f,   0f),  -45f),
                ("PhaoDai1972_DongBac", new Vector3( 52f, 0f, 104f), -135f),
                ("PhaoDai1972_TayBac",  new Vector3(-52f, 0f, 104f),  135f),
            };
            for (int cIdx = 0; cIdx < cornerBastions.Length; cIdx++)
            {
                await SpawnModelSimpleAsync(rootWar1972Only, "phaodai_1972.glb", cornerBastions[cIdx].cornerName,
                    12.5f, cornerBastions[cIdx].cornerPos, cornerBastions[cIdx].yaw, addBoxCollider: true);
            }

            // Hàng rào kẽm gai & chông chữ X phòng tuyến (barbed_wire_1972.glb) ở ngoài cửa mở Đông, Tây và bờ Nam
            (Vector3 wPos, float wYaw)[] wireSpots =
            {
                (new Vector3( 57.0f, 0.04f, 44.5f),  86f),
                (new Vector3( 57.0f, 0.04f, 59.5f),  94f),
                (new Vector3(-57.0f, 0.04f, 44.5f), -86f),
                (new Vector3(-57.0f, 0.04f, 59.5f), -94f),
                (new Vector3(-11.0f, 0.04f, -29.0f), 12f),
                (new Vector3( 11.5f, 0.04f, -29.0f),-12f),
            };
            for (int wIdx = 0; wIdx < wireSpots.Length; wIdx++)
            {
                await SpawnModelSimpleAsync(rootWar1972Only, "barbed_wire_1972.glb", $"HangRaoKemGai_1972_{wIdx}",
                    3.8f, wireSpots[wIdx].wPos, wireSpots[wIdx].wYaw, addBoxCollider: true);
            }

            // (C) CÁC CÔNG TRÌNH LỊCH SỬ TRONG NỘI THÀNH NĂM 1972 BỊ PHÁO BOM ĐÁNH SẬP (dsvh.gov.vn & ảnh tư liệu Đoàn Công Tính):
            //     1) Tâm thành (0, y, 52): Nền Hành Cung & Dinh Tuần Phủ đổ nát (thay chỗ Đài tưởng niệm hiện đại xây thập niên 1990!)
            //     2) Phía Đông (25.5, y, 33): Dinh Án Sát / Ty Phiên & Trại lính Pháp thuộc sập mái trơ vòm gạch
            //     3) Góc Tây Nam (-23.5, y, 26): Khu Lao Xá (nhà giam thực dân xây 1929) với tường gạch vồ dày & song sắt cửa sổ cong vênh
            //     4) Ngay đầu chiến hào tiền tiêu (-6.4, y, 12.6) & (7.4, y, 22.8): "Bức tường gạch vồ đổ bên chiến hào" biểu tượng mùa hè 1972!
            await SpawnModelSimpleAsync(rootWar1972Only, "dinh_hanhchinh_do1972.glb", "HanhCung_DinhTuanPhu_DoNat_1972", 23.0f, new Vector3(0f, cy - 0.05f, 52f), 0f, addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "dinh_hanhchinh_do1972.glb", "DinhAnSat_TyPhien_DoNat_1972",    16.0f, new Vector3(25.5f, cy - 0.05f, 33f), -75f, addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "laoxa_gachvo_1972.glb",     "KhuLaoXa1929_GachVo_DoNat",       14.2f, new Vector3(-23.5f, cy - 0.04f, 26f), 32f, addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "laoxa_gachvo_1972.glb",     "TuongGachVo_BenChienHao_Trai",     8.2f, new Vector3(-6.4f, cy - 0.04f, 12.4f),  18f, addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "laoxa_gachvo_1972.glb",     "TuongGachVo_BenChienHao_Phai",     7.8f, new Vector3( 7.6f, cy - 0.04f, 23.2f), -152f, addBoxCollider: false);

            // (D) Đống gạch vỡ thành cổ dọc các đoạn tường bị pháo khoan thủng (dongach.glb)
            (Vector3 pos, float yaw, float sz)[] rubblePiles =
            {
                (new Vector3(-5.2f, cy, 3.8f),   25f,  4.4f),
                (new Vector3( 5.6f, cy, 4.2f),  -40f,  4.0f),
                (new Vector3(-6.8f, cy, 45.0f),  15f,  4.8f),
                (new Vector3( 7.4f, cy, 46.5f), -60f,  4.6f),
                (new Vector3(46.8f, cy, 47.5f), -35f,  5.0f),
                (new Vector3(-46.8f,cy, 56.2f), 115f,  5.0f),
                (new Vector3(44.0f, cy, 96.0f), -65f,  5.2f),
                (new Vector3(-18.5f,cy, 22.0f),  50f,  4.2f),
            };
            for (int i = 0; i < rubblePiles.Length; i++)
            {
                await SpawnModelSimpleAsync(rootWar1972Only, "dongach.glb", $"DongGachVo_1972_{i}",
                    rubblePiles[i].sz, rubblePiles[i].pos, rubblePiles[i].yaw, addBoxCollider: true);
            }

            // (E) TUYẾN GIAO THÔNG HÀO & CHỐT BAO CÁT TIỀN TIÊU (khungdanh.glb, baocat.glb, cocgo.glb)
            //     Chạy dọc hai bên lối từ Cổng Tiền dẫn lên Tòa Dinh đổ nát trung tâm (chừa lối đi giữa cho Hải cơ động)
            await SpawnModelSimpleAsync(rootWar1972Only, "khungdanh.glb", "ChienHaoBaoCat_Trai1", 5.8f, new Vector3(-4.2f, cy, 13.8f),  14f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "khungdanh.glb", "ChienHaoBaoCat_Phai1", 5.8f, new Vector3( 4.4f, cy, 14.2f), -16f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "khungdanh.glb", "ChienHaoBaoCat_Trai2", 6.2f, new Vector3(-5.6f, cy, 24.5f),  28f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "khungdanh.glb", "ChienHaoBaoCat_Phai2", 6.2f, new Vector3( 5.8f, cy, 25.5f), -24f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "khungdanh.glb", "ChienHaoBaoCat_TrungTam", 6.5f, new Vector3(-3.5f, cy, 39.5f), 8f, addBoxCollider: true);

            await SpawnModelSimpleAsync(rootWar1972Only, "baocat.glb", "U_BaoCat_1", 2.6f, new Vector3( 2.4f, cy, 15.8f), -18f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "baocat.glb", "U_BaoCat_2", 2.6f, new Vector3(-3.0f, cy, 16.2f),  20f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "baocat.glb", "U_BaoCat_CuaDong", 2.8f, new Vector3(41.5f, cy, 49.5f), -85f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "baocat.glb", "U_BaoCat_CuaTay",  2.8f, new Vector3(-41.5f,cy, 54.5f),  85f, addBoxCollider: true);

            await SpawnModelSimpleAsync(rootWar1972Only, "cocgo.glb", "CocGoGiaCo_1", 2.3f, new Vector3(-6.2f, cy, 17.8f),  35f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "cocgo.glb", "CocGoGiaCo_2", 2.3f, new Vector3( 6.4f, cy, 21.5f), -25f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "cocgo.glb", "CocGoGiaCo_3", 2.3f, new Vector3(-8.5f, cy, 33.0f),  12f, addBoxCollider: true);

            // (F) HẦM CHỮ A CHỈ HUY THÔNG TIN (bên trái sân thành) & HẦM QUÂN Y TIỀN PHƯƠNG (bên phải sân thành)
            await SpawnModelSimpleAsync(rootWar1972Only, "hamtruam.glb",  "HamChuA_ChiHuy",  4.6f, new Vector3(-8.6f, cy, 16.5f),  58f, addBoxCollider: true);
            var radioDesk = await SpawnModelSimpleAsync(rootWar1972Only, "banbodam.glb",  "BanBoDam_1972",   1.65f,new Vector3(-5.8f, cy, 18.2f),  42f, addBoxCollider: true);
            if (radioDesk != null)
            {
                var radioInter = radioDesk.gameObject.AddComponent<Interactable>();
                radioInter.InteractableId = "Radio_CommandPost_1972";
                radioInter.ActionVerb = "Phát tín hiệu bộ đàm báo tọa độ trinh sát về Sở chỉ huy";
                radioInter.MaxDistance = 2.6f;
                radioInter.Availability = EraAvailability.OnlyWar1972;
                radioInter.Interacted += p =>
                {
                    int scoutCount = 0;
                    if (SaveService.Instance.GetFlag("scouted_Recon_CuaDong")) scoutCount++;
                    if (SaveService.Instance.GetFlag("scouted_Recon_HanhCung")) scoutCount++;
                    if (SaveService.Instance.GetFlag("scouted_Recon_BenVuot")) scoutCount++;
                    RETURN72.Audio.AudioManager.Instance?.PlayEraTransitionEcho();
                    SaveService.Instance.SetFlag("reported_recon_radio", true);
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice(scoutCount > 0
                        ? $"Đã truyền {scoutCount}/3 tọa độ trinh sát về Sở chỉ huy Trung đoàn 48!"
                        : "Đã kết nối bộ đàm Sở chỉ huy — hãy đi trinh sát các chốt để gửi tọa độ về đây.");
                };
            }
            await SpawnModelSimpleAsync(rootWar1972Only, "bodam.glb",     "MayBoDam_1972",   0.52f,new Vector3(-5.9f, cy + 0.78f, 18.2f), 42f, addBoxCollider: false, sitOnGround: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "dienthoai.glb", "DienThoaiQuayTay",0.36f,new Vector3(-5.5f, cy + 0.78f, 18.0f), 20f, addBoxCollider: false, sitOnGround: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "dendau.glb",    "DenDau_BanChiHuy",0.28f,new Vector3(-5.7f, cy + 0.78f, 18.4f),  0f, addBoxCollider: false, sitOnGround: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "vogdu.glb",     "VongDuChienSi_1", 2.8f, new Vector3(-11.2f,cy, 20.5f),  30f, addBoxCollider: false);

            await SpawnModelSimpleAsync(rootWar1972Only, "hamlanhnan.glb","HamQuanY_SanTrong",4.6f,new Vector3( 9.5f, cy, 18.8f), -58f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "cangthuong.glb","CangThuong_1",     1.9f,new Vector3( 7.2f, cy, 16.8f), -25f, addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "hopcuu.glb",    "HopCuuThuong_1",   0.6f,new Vector3( 7.8f, cy, 18.0f),  15f, addBoxCollider: false);
            var thungNuoc = await SpawnModelSimpleAsync(rootWar1972Only, "thungnuoc.glb", "ThungNuoc_1", 0.95f, new Vector3(6.8f, cy, 19.6f), 0f, addBoxCollider: true);
            if (thungNuoc != null)
            {
                var waterInter = thungNuoc.gameObject.AddComponent<Interactable>();
                waterInter.InteractableId = "Resupply_Water_1972";
                waterInter.ActionVerb = "Uống nước hồi Sức người & kiểm tra tiếp tế";
                waterInter.MaxDistance = 2.5f;
                waterInter.Availability = EraAvailability.OnlyWar1972;
                waterInter.Interacted += p =>
                {
                    p?.SurvivalStats?.RestoreStamina(100f);
                    RETURN72.Audio.AudioManager.Instance?.PlayRelicPickupCue();
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Đã uống nước ngọt tiếp sức — Sức người hồi phục đầy đủ!");
                };
            }

            // 3 Điểm Quan Sát Trinh Sát (đúng vai trò trinh sát của Hải năm 1972)
            CreateReconPoint("Recon_CuaDong", new Vector3(41.8f, cy, 46.8f),
                "Trinh sát & báo tọa độ M48/M113 địch ngoài cầu Cửa Đông",
                "Đã ghi tọa độ 2 xác cơ giới M48/M113 địch bị B40 bắn cháy ngoài đầu cầu Cửa Đông!");
            CreateReconPoint("Recon_HanhCung", new Vector3(-2.5f, cy, 38.5f),
                "Quan sát khu Hành Cung & Dinh Tuần Phủ đổ nát",
                "Ghi chép thực địa: Hành Cung & Dinh Tuần Phủ 1972 chỉ còn nền gạch vồ, trận địa K3 Tam Đảo đang bám trụ.");
            CreateReconPoint("Recon_BenVuot", new Vector3(-139.0f, 0.05f, 47.5f),
                "Trinh sát tuyến đò tiếp viện vượt sông Thạch Hãn",
                "Đã đánh dấu bến đò đêm tiếp viện lương thực & đạn dược từ bờ Bắc sang Thành cổ.");
            await SpawnModelSimpleAsync(rootWar1972Only, "kienhang.glb",  "KienHangTiepTe_1", 1.35f,new Vector3(-4.4f,cy, 20.4f),  18f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "thungdan.glb",  "ThungDan_1",       1.4f, new Vector3(-4.2f,cy, 15.0f),  20f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "danduoc.glb",   "HomDan_1",         1.1f, new Vector3( 3.8f,cy, 16.5f), -15f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "luudan_1972.glb","LuuDanGang_TrenHom_1", 0.16f, new Vector3(3.72f, cy + 0.54f, 16.45f),  15f, addBoxCollider: false, sitOnGround: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "luudan_1972.glb","LuuDanGang_TrenHom_2", 0.16f, new Vector3(3.90f, cy + 0.54f, 16.54f), -35f, addBoxCollider: false, sitOnGround: false);
            await WarmOrdnanceModelCacheAsync("dan.glb");
            await SpawnModelSimpleAsync(rootWar1972Only, "thungphuy.glb", "ThungPhuyChay_1",  1.3f, new Vector3( 5.0f,cy, 18.5f),   0f, addBoxCollider: true);

            // (G) LỊCH SỬ CHÍNH XÁC 81 NGÀY ĐÊM THÀNH CỔ (qdnd.vn, nhandan.vn, baotanglichsu.vn):
            //     1) TRONG NỘI THÀNH: Bộ đội Quân Giải phóng KHÔNG đưa xe tăng/thiết giáp vào đóng trong lòng thành hẹp 25 ha bị sông Thạch Hãn chia cắt,
            //        mà giữ chốt bằng vũ khí bộ binh, SÚNG CHỐNG TĂNG B40 / B41 và SÚNG CỐI 82mm (b40_coi82_1972.glb)!
            //     2) NGOÀI TƯỜNG THÀNH & CỬA MỞ: Xe tăng M48 Patton (xetang.glb) và thiết vận xa M113 (thietgiap.glb) là cơ giới của đối phương (Lam Sơn 72)
            //        tấn công từ ngoài vào và bị chiến sĩ ta bắn chặn ngay NGOÀI Cửa Đông & bờ Nam chân thành!
            var b40Front = await SpawnModelSimpleAsync(rootWar1972Only, "b40_coi82_1972.glb", "ToHoaLuc_B40_Coi82_TienTieu", 1.85f, new Vector3( 3.5f, cy, 14.9f),   -8f, addBoxCollider: true);
            if (b40Front != null)
            {
                var ammoInter = b40Front.gameObject.AddComponent<Interactable>();
                ammoInter.InteractableId = "Resupply_Ammo_B40";
                ammoInter.ActionVerb = "Kiểm tra & bổ sung cơ số đạn AK-47 / lựu đạn (Sức mang)";
                ammoInter.MaxDistance = 2.5f;
                ammoInter.Availability = EraAvailability.OnlyWar1972;
                ammoInter.Interacted += p =>
                {
                    SaveService.Instance.SetLoadout("AK-47", PlayerSurvivalStats.MaxMagazines, PlayerSurvivalStats.MaxGrenades);
                    RETURN72.Audio.AudioManager.Instance?.PlayRelicPickupCue();
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice(
                        $"Đã bổ sung đủ cơ số Sức mang: AK-47 | {PlayerSurvivalStats.MaxMagazines} băng đạn, {PlayerSurvivalStats.MaxGrenades} lựu đạn.");
                };
            }
            await SpawnModelSimpleAsync(rootWar1972Only, "b40_coi82_1972.glb", "ToHoaLuc_B40_ChotCuaDong",    1.85f, new Vector3(40.2f, cy, 48.2f),  -92f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "b40_coi82_1972.glb", "ToHoaLuc_B40_ChotCuaTay",     1.85f, new Vector3(-40.2f,cy, 55.4f),   88f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "b40_coi82_1972.glb", "TranDia_Coi82_TrungTam",      1.85f, new Vector3(-4.9f, cy, 40.6f),   12f, addBoxCollider: true);

            // Xe tăng M48 & thiết vận xa M113 đối phương tiến công TRÊN ĐẤT LIỀN & ĐƯỜNG DẪN ĐẦU CẦU ngoài hào (x > 77.5m ở Cửa Đông, z < -26m ở Bờ Nam — tuyệt đối KHÔNG đi trên mặt sông/hào!)
            var tankEast = await SpawnModelSimpleAsync(rootWar1972Only, "xetang.glb",    "XacXeTangDich_NgoaiCuaDong",  6.4f, new Vector3( 86.5f, 0.32f, 52.0f), -92f, addBoxCollider: true);
            tankEast?.gameObject.AddComponent<CombatUnit1972>()
                .Configure(CombatFaction.Enemy, EnemyUnitKind.Armor, "Xe tăng M48 địch (Cửa Đông)", 460f, 2.3f, 64f, 28f, 3.1f, 13f, 3.3f, allowMove: true)
                .SetAssaultWaypoint(new Vector3(68.5f, 0.38f, 52.0f)); // Lăn bánh thẳng lên mặt Cầu Đá Cửa Đông!

            var apcEast = await SpawnModelSimpleAsync(rootWar1972Only, "thietgiap.glb", "XacM113Dich_NgoaiTuongDong",  5.6f, new Vector3( 85.5f, 0.32f, 43.5f), -84f, addBoxCollider: true);
            apcEast?.gameObject.AddComponent<CombatUnit1972>()
                .Configure(CombatFaction.Enemy, EnemyUnitKind.Armor, "Thiết giáp M113 địch (Cửa Đông)", 340f, 2.7f, 62f, 28f, 2.4f, 9.5f, 2.8f, allowMove: true)
                .SetAssaultWaypoint(new Vector3(80.8f, 0.32f, 46.2f)); // Đứng trọn trên bờ đất cao ngoài đầu cầu (x >= 80.8, cách mép hào 77.1 hơn 3.7m)

            var tankSouth = await SpawnModelSimpleAsync(rootWar1972Only, "xetang.glb",    "XacXeTangDich_NgoaiBoNam",    6.4f, new Vector3( 16.5f, 0.06f,-34.5f), -14f, addBoxCollider: true);
            tankSouth?.gameObject.AddComponent<CombatUnit1972>()
                .Configure(CombatFaction.Enemy, EnemyUnitKind.Armor, "Xe tăng M48 địch (Bờ Nam)", 460f, 2.3f, 60f, 28f, 3.3f, 12f, 3.3f, allowMove: true)
                .SetAssaultWaypoint(new Vector3(10.5f, 0.06f, -29.0f)); // Đứng trọn trên bờ đất Nam ngoài hào (z <= -29.0, cách mép hào -25.1 gần 4m)

            var apcSouth = await SpawnModelSimpleAsync(rootWar1972Only, "thietgiap.glb", "XacM113Dich_NgoaiBoNamTrai",  5.6f, new Vector3(-16.5f, 0.06f,-35.5f),  18f, addBoxCollider: true);
            apcSouth?.gameObject.AddComponent<CombatUnit1972>()
                .Configure(CombatFaction.Enemy, EnemyUnitKind.Armor, "Thiết giáp M113 địch (Bờ Nam)", 340f, 2.7f, 60f, 28f, 2.6f, 9.0f, 2.8f, allowMove: true)
                .SetAssaultWaypoint(new Vector3(-10.5f, 0.06f, -29.0f));

            // Cây cháy & công sự bờ đất ngoài Cửa Đông tạo chiều sâu chiến trường tự nhiên
            await SpawnModelSimpleAsync(rootWar1972Only, "cay_chay_1972.glb", "CayChay_BoNgoaiDong_1", 6.2f, new Vector3(83.5f, 0.31f, 61.5f), 25f, addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "cay_chay_1972.glb", "CayChay_BoNgoaiDong_2", 5.8f, new Vector3(91.0f, 0.31f, 38.0f), 140f, addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "baocat.glb",        "CongSu_DauCauDong",     2.6f, new Vector3(79.2f, 0.31f, 56.2f), -90f, addBoxCollider: true);

            await SpawnModelSimpleAsync(rootWar1972Only, "xe.glb",        "XacXeJeep_NgoaiQuangTruongTay",4.2f,new Vector3(-92.0f, 0.04f, 61.5f), -55f, addBoxCollider: true);

            // Phi đội 3 máy bay cường kích A-1H Skyraider lượn vòng, bắn đại liên cánh 20mm và bổ nhào cắt chùm bom 500-lb (dan.glb)
            var plane1 = await SpawnModelSimpleAsync(rootWar1972Only, "maybaydich.glb","MayBayCuongKich_1", 12.4f, new Vector3(-18f, cy + 24f, 62f), 155f, addBoxCollider: false, sitOnGround: false);
            plane1?.gameObject.AddComponent<War1972AircraftPatrol>().Configure(new Vector3(0f, cy + 23.5f, 46f), 48f, 0.28f, 0.0f);
            var plane2 = await SpawnModelSimpleAsync(rootWar1972Only, "maybaydich.glb","MayBayCuongKich_2", 11.4f, new Vector3( 28f, cy + 27f, 74f), 148f, addBoxCollider: false, sitOnGround: false);
            plane2?.gameObject.AddComponent<War1972AircraftPatrol>().Configure(new Vector3(6f, cy + 26.5f, 52f), 55f, -0.24f, 2.15f);
            var plane3 = await SpawnModelSimpleAsync(rootWar1972Only, "maybaydich.glb","MayBayCuongKich_3", 11.8f, new Vector3( 10f, cy + 25f, 22f), -42f, addBoxCollider: false, sitOnGround: false);
            plane3?.gameObject.AddComponent<War1972AircraftPatrol>().Configure(new Vector3(-4f, cy + 25f, 40f), 51f, 0.25f, 4.25f);

            // Hồi 2 — Hành lang tới chốt (War1972CorridorClear)
            var corridorGo = new GameObject("Act2_HanhLangToiChot");
            corridorGo.transform.SetParent(rootWar1972Only, false);
            corridorGo.transform.position = new Vector3(-82f, 0.06f, 51f);
            Vector3[] corridorSpots =
            {
                new Vector3(-76.5f, 0.06f, 46.0f),
                new Vector3(-79.0f, 0.06f, 57.5f),
                new Vector3(-88.5f, 0.06f, 54.5f),
            };
            var corridorUnits = new List<CombatUnit1972>();
            for (int cIdx = 0; cIdx < corridorSpots.Length; cIdx++)
            {
                var cTr = await SpawnModelSimpleAsync(corridorGo.transform, "linhdich.glb", $"LinhDich_HanhLang_{cIdx + 1}", 1.75f, corridorSpots[cIdx], -90f, addBoxCollider: false);
                if (cTr != null)
                {
                    var cap = cTr.gameObject.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 0.9f, 0f);
                    cap.radius = 0.42f;
                    cap.height = 1.8f;
                    var cu = cTr.gameObject.AddComponent<CombatUnit1972>();
                    cu.Configure(CombatFaction.Enemy, EnemyUnitKind.Infantry, $"Lính địch chặn lối #{cIdx + 1}", 80f, 1.95f, 22f, 12f, 1.75f, 5.5f, 2.2f, allowMove: true);
                    corridorUnits.Add(cu);
                }
            }
            corridorGo.AddComponent<War1972CorridorClear>().Configure(corridorUnits.ToArray());

            // ĐỘI HÌNH 22 LÍNH ĐỊCH (linhdich.glb) XUNG PHONG 4 MŨI ĐÔNG ĐẢO — Có thanh máu đỏ, ném lựu đạn 3D, hết máu ngã gục & tiếp viện từ đầu cầu ngoài thành
            (Vector3 pos, Vector3 rearOrigin, float yaw, string label)[] enemyAssaultSquads =
            {
                // Mũi 1: Đột kích Cửa Đông & tường Đông vỡ (tiếp viện chạy qua lòng Cầu Đá Cửa Đông z = 51..53 hoặc bờ trong x = 54.5 — KHÔNG lội giữa hào!)
                (new Vector3(33.5f, cy, 46.8f), new Vector3(79.5f, 0.34f, 51.4f), -90f, "Lính địch mũi Đông #1"),
                (new Vector3(36.5f, cy, 53.6f), new Vector3(79.5f, 0.34f, 52.6f), -95f, "Lính địch mũi Đông #2"),
                (new Vector3(40.5f, cy, 48.0f), new Vector3(68.0f, 0.42f, 51.5f), -88f, "Lính địch mũi Đông #3"),
                (new Vector3(44.8f, cy, 55.2f), new Vector3(68.0f, 0.42f, 52.5f), -92f, "Lính địch mũi Đông #4"),
                (new Vector3(49.0f, cy, 44.5f), new Vector3(55.2f, 0.28f, 47.5f), -85f, "Lính địch mũi Đông #5"),
                (new Vector3(54.2f, 0.28f, 47.2f), new Vector3(55.5f, 0.28f, 49.5f), -90f, "Lính địch mũi Đông #6"),
                (new Vector3(54.5f, 0.28f, 56.8f), new Vector3(55.5f, 0.28f, 54.8f), -96f, "Lính địch mũi Đông #7"),
                (new Vector3(46.8f, cy, 30.5f), new Vector3(54.5f, 0.28f, 32.0f), -75f, "Lính địch đột phá Đông Nam"),
                (new Vector3(46.5f, cy, 74.0f), new Vector3(54.5f, 0.28f, 74.0f),-105f, "Lính địch đột phá Đông Bắc"),

                // Mũi 2: Áp sát Cửa Tiền & tường Nam vỡ (tiếp viện đi trên mặt Cầu Nam x = -1.5..1.5 hoặc bờ trong z = -3.5)
                (new Vector3(-15.5f, cy,   2.8f), new Vector3(-12.0f, 0.06f, -3.8f),  12f, "Lính địch mũi Nam #1"),
                (new Vector3( 15.8f, cy,   3.2f), new Vector3( 12.0f, 0.06f, -3.8f), -12f, "Lính địch mũi Nam #2"),
                (new Vector3(-23.5f, cy,   1.5f), new Vector3(-18.0f, 0.06f, -3.5f),  18f, "Lính địch mũi Nam #3"),
                (new Vector3( 23.8f, cy,   1.8f), new Vector3( 18.0f, 0.06f, -3.5f), -18f, "Lính địch mũi Nam #4"),
                (new Vector3( -1.3f, 0.18f,-14.5f),new Vector3( -1.2f, 0.06f, -27.5f),  4f, "Lính địch cầu Nam #5"),
                (new Vector3(  1.3f, 0.18f,-15.8f),new Vector3(  1.2f, 0.06f, -27.5f), -4f, "Lính địch cầu Nam #6"),

                // Mũi 3: Góc Đông Bắc MP-04 (4 tên, trên dải đất chân thành x = 54.5)
                (new Vector3(36.5f, cy, 84.5f), new Vector3(54.2f, 0.28f, 90.0f), -125f, "Lính địch Đông Bắc #1"),
                (new Vector3(41.5f, cy, 88.0f), new Vector3(54.5f, 0.28f, 93.0f), -130f, "Lính địch Đông Bắc #2"),
                (new Vector3(46.2f, cy, 92.5f), new Vector3(54.5f, 0.28f, 95.5f), -135f, "Lính địch Đông Bắc #3"),
                (new Vector3(31.0f, cy, 95.0f), new Vector3(52.0f, 0.28f, 98.0f), -145f, "Lính địch Đông Bắc #4"),

                // Mũi 4: Áp sát Cửa Tây & tường Tây vỡ (đi qua lòng Cầu Tây z = 51.5..52.5 hoặc bờ trong x = -54.5)
                (new Vector3(-45.5f, cy, 48.5f), new Vector3(-68.0f, 0.42f, 51.5f), 88f, "Lính địch mũi Tây #1"),
                (new Vector3(-48.0f, cy, 55.5f), new Vector3(-68.0f, 0.42f, 52.5f), 92f, "Lính địch mũi Tây #2"),
                (new Vector3(-45.0f, cy, 28.5f), new Vector3(-54.5f, 0.28f, 30.0f), 76f, "Lính địch tường Tây #3"),
            };
            for (int i = 0; i < enemyAssaultSquads.Length; i++)
            {
                var sq = enemyAssaultSquads[i];
                var enemyTr = await SpawnModelSimpleAsync(rootWar1972Only, "linhdich.glb", $"LinhDich_1972_{i + 1}", 1.75f, sq.pos, sq.yaw, addBoxCollider: false);
                if (enemyTr != null)
                {
                    AttachInfantryCombatUnit(
                        enemyTr,
                        CombatFaction.Enemy,
                        sq.label,
                        hp: 110f,
                        speed: 2.05f,
                        engageDist: 42f,
                        fireDist: 15.5f,
                        fireRateSec: 1.55f + (i % 3) * 0.14f,
                        shotDamage: 6.5f,
                        rearOrigin: sq.rearOrigin);
                }
            }

            // (H) 20 THÂN CÂY CHÁY CỤT NGỌN TRƠ TRỤI TRONG MƯA BOM (cay_chay_1972.glb — thay thế toàn bộ cây công viên xanh!)
            Vector3[] charredTreeSpots =
            {
                new Vector3(-12.5f, cy, 10.5f), new Vector3( 13.5f, cy, 11.2f),
                new Vector3(-18.0f, cy, 18.5f), new Vector3( 18.5f, cy, 22.0f),
                new Vector3(-25.0f, cy, 26.5f), new Vector3( 26.5f, cy, 42.0f),
                new Vector3(-14.5f, cy, 46.0f), new Vector3( 15.2f, cy, 47.5f),
                new Vector3(-22.0f, cy, 58.0f), new Vector3( 21.5f, cy, 60.5f),
                new Vector3(-10.5f, cy, 68.0f), new Vector3( 11.8f, cy, 70.0f),
                new Vector3(-32.0f, cy, 48.0f), new Vector3( 34.0f, cy, 55.0f),
                new Vector3(-26.0f, cy, 82.0f), new Vector3( 24.0f, cy, 84.0f),
                new Vector3( -8.5f, 0f, -25.0f), new Vector3(  9.5f, 0f, -25.0f),
                new Vector3(-94.0f, 0.04f, 58.0f), new Vector3(-116.0f, 0.04f, 38.0f),
            };
            for (int i = 0; i < charredTreeSpots.Length; i++)
            {
                float hTree = 4.6f + (i % 4) * 0.85f;
                await SpawnModelSimpleAsync(rootWar1972Only, "cay_chay_1972.glb", $"CayChay_1972_{i}",
                    hTree, charredTreeSpots[i], (i * 67f) % 360f, addBoxCollider: false);
            }

            // (I) Khu Hầm Dinh Tỉnh Trưởng (MP-02 ngoài Cổng Tây, x = -104, z = 44 — gắn biển RECONSTRUCTION rõ ràng!)
            await SpawnModelSimpleAsync(rootWar1972Only, "hamlanhnan.glb", "HamDinhTinhTruong_RECONSTRUCTION", 5.4f, new Vector3(-106f, 0.06f, 41f), 30f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "banbodam.glb",   "BanBoDam_DinhTinhTruong",          1.7f, new Vector3(-101f, 0.06f, 40f), -20f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "giuongbenh.glb", "TramPhauThuat_Giuong",             2.0f, new Vector3(-108f, 0.06f, 46f), 15f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "cangthuong.glb", "TramPhauThuat_Cang",               1.9f, new Vector3(-105f, 0.06f, 47.5f), 5f, addBoxCollider: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "thuocmen.glb",   "ThuocMen_QuanY",                   0.5f, new Vector3(-101.4f, 0.84f, 39.8f), 0f, addBoxCollider: false, sitOnGround: false);
            CreateReconstructionPlaque(rootWar1972Only, new Vector3(-104f, 2.85f, 41f),
                "HẦM DINH TỈNH TRƯỞNG & TRẠM PHẪU THUẬT 1972\n[RECONSTRUCTION — TÁI DỰNG TỪ KÝ ỨC CỰU CHIẾN BINH]");

            // (J) Bến Vượt Sông Thạch Hãn năm 1972 (thuyen.glb + cheo.glb + kienhang.glb sát bãi cát phía Tây)
            var boat1 = await SpawnModelSimpleAsync(rootWar1972Only, "thuyen.glb",   "ThuyenVuotSong_1", 4.8f, new Vector3(-147.2f, -0.48f, 49.0f), 78f, addBoxCollider: false);
            var oar1  = await SpawnModelSimpleAsync(rootWar1972Only, "cheo.glb",     "MaiCheo_1",        1.8f, new Vector3(-146.5f, -0.32f, 49.4f), 65f, addBoxCollider: false, sitOnGround: false);
            if (boat1 != null)
            {
                if (oar1 != null) oar1.SetParent(boat1, true);
                boat1.gameObject.AddComponent<War1972BoatBob>().Configure(0.07f, 4.5f, 2.2f);
                boat1.gameObject.AddComponent<War1972BoatBilgeWater>();
            }
            var boat2 = await SpawnModelSimpleAsync(rootWar1972Only, "thuyen.glb",   "ThuyenVuotSong_2", 4.8f, new Vector3(-148.0f, -0.48f, 57.5f), 102f, addBoxCollider: false);
            if (boat2 != null)
            {
                boat2.gameObject.AddComponent<War1972BoatBob>().Configure(0.09f, 5.5f, 2.6f);
                boat2.gameObject.AddComponent<War1972BoatBilgeWater>();
            }
            await SpawnModelSimpleAsync(rootWar1972Only, "kienhang.glb", "KienHangBenVuot",  1.3f, new Vector3(-143.8f,  0.02f, 52.8f),  35f, addBoxCollider: false);

            // Hồi 2 — Ba kiện hàng tiếp viện tại Bến Vượt (SupplyParcelCarry)
            var parcelSet = new GameObject("Act2_BaKienHang").transform;
            parcelSet.SetParent(rootWar1972Only, false);
            (string key, string label, string glb, float sz, Vector3 pos, float yaw)[] parcels =
            {
                ("thuoc", "hòm thuốc men",   "thuocmen.glb", 0.55f, new Vector3(-144.6f, 0.02f, 50.6f),  20f),
                ("dan",   "thùng đạn dược",  "danduoc.glb",  0.70f, new Vector3(-145.3f, 0.02f, 52.1f), -35f),
                ("luong", "bao lương khô",   "kienhang.glb", 0.85f, new Vector3(-144.3f, 0.02f, 54.3f),  70f),
            };
            for (int pIdx = 0; pIdx < parcels.Length; pIdx++)
            {
                var pcItem = parcels[pIdx];
                var pr = new GameObject($"KienHang_{pcItem.key}");
                pr.transform.SetParent(parcelSet, false);
                pr.transform.position = pcItem.pos;
                var vis = await SpawnModelSimpleAsync(pr.transform, pcItem.glb, $"KienHang_{pcItem.key}_Visual", pcItem.sz, pcItem.pos, pcItem.yaw, addBoxCollider: false);
                if (vis == null) Destroy(pr);
                else pr.AddComponent<SupplyParcelCarry>().Configure(pcItem.key, pcItem.label, pIdx, vis);
            }
            parcelSet.gameObject.AddComponent<War1972ActGate>().Configure(2);

            // (K) KỶ VẬT & DÀN NHÂN VẬT CỐT TRUYỆN HỒI 1 – HỒI 2
            SpawnCollectibleRelic(rootWar1972Only, "Item_DenDauHam", new Vector3(-101.2f, 0.85f, 40.2f), 0.28f, EraAvailability.OnlyWar1972);
            await SpawnAct1CuaDongCastAsync(cy);
            await SpawnAct2ThachHanCastAsync();

            // (L2) ĐỘI HÌNH 18 CHIẾN SĨ QUÂN TA ĐÔNG ĐẢO SÁT CÁNH CÙNG HẢI:
            //      - Tổ xung kích 3 đồng đội luôn cơ động yểm trợ hai bên sườn Hải (không bao giờ để 1 mình chiến đấu!)
            //      - 15 chiến sĩ giữ chốt tại Chiến hào Tiền tiêu, Cửa Đông, Hành Cung, Góc Đông Bắc & Cửa Tây
            //      - Có thanh máu xanh, bắn điểm xạ AK-47, ném lựu đạn 3D, hết máu cũng ngã xuống hy sinh và có đồng đội tiếp viện từ tuyến sau lên thay!
            (string glb, string name, string label, Vector3 startPos, Vector3 escortOffset, Vector3 rearOrigin, float yaw)[] escortSquad =
            {
                ("bodoi1.glb", "DongDoi_XungKich_Minh", "Chiến sĩ K3 Minh", new Vector3(-2.4f, cy, 12.2f), new Vector3(-2.6f, 0f, 2.4f), new Vector3(-7.8f, cy, 17.5f),  10f),
                ("bodoi2.glb", "DongDoi_XungKich_Tuan", "Chiến sĩ K3 Tuấn", new Vector3( 2.4f, cy, 12.4f), new Vector3( 2.6f, 0f, 2.4f), new Vector3( 7.8f, cy, 17.8f), -10f),
                ("bodoi3.glb", "DongDoi_XungKich_Viet", "Xạ thủ K3 Việt",   new Vector3( 0.4f, cy, 15.2f), new Vector3( 0.0f, 0f, 4.2f), new Vector3(-4.8f, cy, 19.6f),   0f),
            };
            for (int eIdx = 0; eIdx < escortSquad.Length; eIdx++)
            {
                var es = escortSquad[eIdx];
                var tr = await SpawnModelSimpleAsync(rootWar1972Only, es.glb, es.name, 1.75f, es.startPos, es.yaw, addBoxCollider: false);
                if (tr != null)
                {
                    PlayIdleIfAvailable(tr);
                    var cu = AttachInfantryCombatUnit(
                        tr,
                        CombatFaction.Ally,
                        es.label,
                        hp: 150f,
                        speed: 2.55f,
                        engageDist: 42f,
                        fireDist: 16.5f,
                        fireRateSec: 1.32f + eIdx * 0.12f,
                        shotDamage: 12.5f,
                        rearOrigin: es.rearOrigin);
                    cu.ConfigureAsPlayerSquadmate(es.escortOffset);
                }
            }

            (string glb, float h, Vector3 pos, Vector3 rearOrigin, float yaw, string label)[] alliedDefenders =
            {
                // Chiến hào Tiền tiêu & hai cánh Nam (5 chiến sĩ đối đầu trực diện mũi địch phía Nam)
                ("bodoi1.glb",   1.74f, new Vector3( -4.6f, cy, 14.4f), new Vector3( -8.2f, cy, 18.5f), 175f, "Chiến sĩ tiền tiêu #1"),
                ("bodoi3.glb",   1.75f, new Vector3(  4.8f, cy, 14.6f), new Vector3(  8.4f, cy, 18.5f),-175f, "Chiến sĩ tiền tiêu #2"),
                ("bodoi2.glb",   1.75f, new Vector3(-13.2f, cy, 11.8f), new Vector3( -9.5f, cy, 20.0f), 165f, "Chiến sĩ cánh trái #3"),
                ("bodoi1.glb",   1.74f, new Vector3( 13.5f, cy, 12.0f), new Vector3(  9.5f, cy, 20.0f),-165f, "Chiến sĩ cánh phải #4"),
                ("bodoi3.glb",   1.75f, new Vector3(  4.2f, cy, 24.2f), new Vector3(  6.5f, cy, 22.0f), 160f, "Chiến sĩ hào hai #5"),

                // Trung đội chốt giữ Cửa Đông MP-01 (5 chiến sĩ chặn mũi đột kích Cửa Đông)
                ("bodoi2.glb",   1.75f, new Vector3( 25.5f, cy, 47.4f), new Vector3(  6.0f, cy, 47.5f),  88f, "Chiến sĩ Cửa Đông #1"),
                ("bodoi1.glb",   1.74f, new Vector3( 26.2f, cy, 54.2f), new Vector3(  6.0f, cy, 52.5f),  92f, "Chiến sĩ Cửa Đông #2"),
                ("bodoi3.glb",   1.75f, new Vector3( 31.5f, cy, 50.5f), new Vector3( 10.5f, cy, 50.5f),  90f, "Tổ trưởng chốt Đông"),
                ("bodoi2.glb",   1.75f, new Vector3( 33.8f, cy, 42.8f), new Vector3( 12.0f, cy, 44.0f), 102f, "Chiến sĩ sườn Đông Nam"),
                ("bodoinu2.glb", 1.66f, new Vector3( 33.4f, cy, 58.6f), new Vector3( 12.0f, cy, 56.0f),  78f, "Chiến sĩ tự vệ Cửa Đông"),

                // Hành Cung Trung tâm, Góc Đông Bắc MP-04 & Cửa Tây MP-05 (5 chiến sĩ)
                ("bodoi3.glb",   1.75f, new Vector3( -4.2f, cy, 41.0f), new Vector3( -8.5f, cy, 46.0f),  80f, "Chiến sĩ giữ Hành Cung"),
                ("bodoi1.glb",   1.74f, new Vector3(  6.2f, cy, 44.8f), new Vector3( -4.0f, cy, 48.0f),  85f, "Chiến sĩ chi viện Dinh"),
                ("bodoi2.glb",   1.75f, new Vector3( 29.5f, cy, 84.8f), new Vector3( 12.0f, cy, 76.0f),  48f, "Chiến sĩ Đông Bắc #1"),
                ("bodoi3.glb",   1.75f, new Vector3( 34.5f, cy, 90.2f), new Vector3( 14.0f, cy, 80.0f),  42f, "Chiến sĩ Đông Bắc #2"),
                ("bodoi1.glb",   1.74f, new Vector3(-34.5f, cy, 51.5f), new Vector3(-16.0f, cy, 51.5f), -90f, "Chiến sĩ giữ Cửa Tây"),
            };
            for (int aIdx = 0; aIdx < alliedDefenders.Length; aIdx++)
            {
                var ad = alliedDefenders[aIdx];
                var allyTr = await SpawnModelSimpleAsync(rootWar1972Only, ad.glb, $"ChienSi_GiuChot_1972_{aIdx + 1}", ad.h, ad.pos, ad.yaw, addBoxCollider: false);
                if (allyTr != null)
                {
                    PlayIdleIfAvailable(allyTr);
                    AttachInfantryCombatUnit(
                        allyTr,
                        CombatFaction.Ally,
                        ad.label,
                        hp: 138f,
                        speed: 2.15f,
                        engageDist: 40f,
                        fireDist: 17.5f,
                        fireRateSec: 1.38f + (aIdx % 3) * 0.14f,
                        shotDamage: 11.5f,
                        rearOrigin: ad.rearOrigin);
                }
            }

            var nurse2 = await SpawnModelSimpleAsync(rootWar1972Only, "bodoinu2.glb", "QuanY_SanTrong_3", 1.65f, new Vector3(7.6f, cy, 17.4f), -125f, addBoxCollider: false);
            if (nurse2 != null) PlayIdleIfAvailable(nurse2);

            // Chiến sĩ bị thương gần đầu cầu Tây cần Hải đỡ/vác về Trạm phẫu thuật Hầm Dinh Tỉnh Trưởng (RECONSTRUCTION)
            var woundedGo = new GameObject("WoundedComrade_MP02");
            woundedGo.transform.SetParent(rootWar1972Only, false);
            woundedGo.transform.position = WoundedComradeCarry.ComradeStartPos;
            woundedGo.AddComponent<WoundedComradeCarry>();

            patrollingSoldiers1972.Clear();
            await SpawnPatrolling1972SoldierAsync("bodoi1.glb", "ChienSi_LienLac_TuanTra_1", 1.75f,
                new Vector3(-1.1f, cy, 16.5f), new Vector3(-1.1f, cy, 36.5f), speed: 1.65f, phaseOffset: 0.0f);
            await SpawnPatrolling1972SoldierAsync("bodoi3.glb", "ChienSi_TiepDan_CuaDong_2", 1.75f,
                new Vector3( 8.5f, cy, 46.5f), new Vector3(36.5f, cy, 49.5f), speed: 1.75f, phaseOffset: 2.1f);
            await SpawnPatrolling1972SoldierAsync("bodoinu1.glb", "QuanY_TaiThuong_HaoNgang_3", 1.66f,
                new Vector3(-5.2f, cy, 21.0f), new Vector3( 6.2f, cy, 21.0f), speed: 1.50f, phaseOffset: 4.0f);

            // (M) TÔ ĐIỂM CỤM CHI TIẾT ĐẶC TRƯNG TẠI 5 ĐIỂM KÝ ỨC QUA CÁC HỒI 1–4 ĐỂ KIỂM TRA TRỰC QUAN
            await SpawnActSpecificLandmarkVignettesAsync(cy);
        }

        private static CombatUnit1972 AttachInfantryCombatUnit(
            Transform unitRoot,
            CombatFaction faction,
            string title,
            float hp,
            float speed,
            float engageDist,
            float fireDist,
            float fireRateSec,
            float shotDamage,
            Vector3 rearOrigin)
        {
            var cap = unitRoot.gameObject.GetComponent<CapsuleCollider>();
            if (cap == null) cap = unitRoot.gameObject.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.9f, 0f);
            cap.radius = 0.42f;
            cap.height = 1.8f;

            var cu = unitRoot.gameObject.AddComponent<CombatUnit1972>();
            cu.Configure(
                faction,
                EnemyUnitKind.Infantry,
                title,
                hp,
                speed,
                engageDist,
                fireDist,
                fireRateSec,
                shotDamage,
                barHeight: 2.04f,
                allowMove: true);
            cu.SetReinforcementOrigin(rearOrigin);
            return cu;
        }

        private async Task WarmOrdnanceModelCacheAsync(string fileName)
        {
            string fullPath = Return72ModelPaths.Resolve(fileName);
            if (!Return72ModelPaths.Exists(fullPath)) return;
            var holder = new GameObject($"_Prewarm_{fileName}");
            holder.SetActive(false);
            holder.transform.SetParent(rootWar1972Only, false);
            await Return72RuntimeGltfCache.InstantiateIntoAsync(fullPath, holder.transform);
            if (holder != null) Destroy(holder);
        }

        private async Task SpawnAct1CuaDongCastAsync(float cy)
        {
            var tin = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi2.glb", "NPC_Tin_HamCuaDong", 1.75f, new Vector3(38.1f, cy, 62.9f), 160f, addBoxCollider: false);
            if (tin != null)
            {
                PlayIdleIfAvailable(tin);
                tin.gameObject.AddComponent<NpcCharacter>().Configure("NPC_TieuDoiTruong", "Tín", Act1CuaDongStory.BuildTinBriefing(), EraAvailability.OnlyWar1972);
            }

            var tinHurt = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi2.glb", "NPC_Tin_BiThuong_HocGac", 1.75f, new Vector3(42.2f, cy, 57.2f), 250f, addBoxCollider: false);
            if (tinHurt != null)
            {
                tinHurt.rotation = Quaternion.Euler(-20f, 250f, 0f);
                tinHurt.position += Vector3.down * 0.4f;
                tinHurt.gameObject.AddComponent<NpcCharacter>().Configure("NPC_Tin_BiThuong", "Tín", Act1CuaDongStory.BuildTinWounded(), EraAvailability.OnlyWar1972);
            }

            var stretcherSet = new GameObject("Act1_Tin_NamCang_HamCuaDong");
            stretcherSet.transform.SetParent(rootWar1972Only, false);
            await SpawnModelSimpleAsync(stretcherSet.transform, "cangthuong.glb", "Act1_CangThuong_Tin", 1.9f, new Vector3(37.8f, cy, 61.4f), 90f, addBoxCollider: false);
            var tinOnStretcher = await SpawnModelSimpleAsync(stretcherSet.transform, "bodoi2.glb", "Act1_Tin_NamCang", 1.75f, new Vector3(37.8f, cy, 61.4f), 90f, addBoxCollider: false);
            if (tinOnStretcher != null)
            {
                tinOnStretcher.rotation = Quaternion.Euler(-88f, 90f, 0f);
                tinOnStretcher.position += Vector3.up * 0.28f;
            }

            var bd1 = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi1.glb", "NPC_BoDoi1_TuyenGachDo", 1.74f, new Vector3(41f, cy, 55.6f), -90f, addBoxCollider: false);
            if (bd1 != null)
            {
                PlayIdleIfAvailable(bd1);
                bd1.gameObject.AddComponent<NpcCharacter>().Configure("NPC_BoDoi1_CuaDong", "Bộ đội 1", Act1CuaDongStory.BuildLineDialogue(), EraAvailability.OnlyWar1972);
            }

            var bd2 = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi3.glb", "NPC_BoDoi2_TuyenGachDo", 1.75f, new Vector3(41.7f, cy, 57.5f), -70f, addBoxCollider: false);
            if (bd2 != null)
            {
                PlayIdleIfAvailable(bd2);
                bd2.gameObject.AddComponent<NpcCharacter>().Configure("NPC_BoDoi2_CuaDong", "Bộ đội 2", Act1CuaDongStory.BuildBoDoi2Dialogue(), EraAvailability.OnlyWar1972);
            }

            var reinf = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi1.glb", "ChienSi_TangVien_TuHam", 1.74f, new Vector3(42.9f, cy, 59.6f), -100f, addBoxCollider: false);
            if (reinf != null)
            {
                PlayIdleIfAvailable(reinf);
                reinf.gameObject.AddComponent<CombatUnit1972>().Configure(CombatFaction.Ally, EnemyUnitKind.Infantry, "Chiến sĩ từ hầm ra", 160f, 0f, 32f, 18f, 1.6f, 12f, 2f, allowMove: false);
            }

            var dirGo = new GameObject("Act1_CuaDong_Director");
            dirGo.transform.SetParent(transform, false);
            dirGo.AddComponent<Act1CuaDongDirector>().Configure(
                tin != null ? tin.gameObject : null,
                tinHurt != null ? tinHurt.gameObject : null,
                stretcherSet,
                reinf != null ? reinf.gameObject : null);
        }

        private async Task SpawnAct2ThachHanCastAsync()
        {
            var nurse = await SpawnModelSimpleAsync(rootWar1972Only, "bodoinu1.glb", "NPC_BoDoiNu1_PhauThuat", 1.66f, new Vector3(-103.5f, 0.08f, 46.2f), 110f, addBoxCollider: false);
            if (nurse != null)
            {
                PlayIdleIfAvailable(nurse);
                nurse.gameObject.AddComponent<NpcCharacter>().Configure("NPC_BoDoiNu1", "Bộ đội nữ 1", Act2ThachHanStory.BuildNurseDialogue(), EraAvailability.OnlyWar1972);
            }

            var bd3Ben = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi3.glb", "NPC_BoDoi3_BenDo", 1.75f, new Vector3(-143.4f, 0.02f, 57.2f), 110f, addBoxCollider: false);
            if (bd3Ben != null)
            {
                PlayIdleIfAvailable(bd3Ben);
                bd3Ben.gameObject.AddComponent<NpcCharacter>().Configure("NPC_BoDoi3_Ben", "Bộ đội 3", Act2ThachHanStory.BuildBenDialogue(), EraAvailability.OnlyWar1972);
            }

            var guide = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi1.glb", "NPC_NguoiDanDuong", 1.7f, new Vector3(-145.9f, 0.02f, 50.6f), 80f, addBoxCollider: false);
            if (guide != null)
            {
                PlayIdleIfAvailable(guide);
                guide.gameObject.AddComponent<NpcCharacter>().Configure("NPC_NguoiDanDuong", "Người dẫn đường", Act2ThachHanStory.BuildGuideDialogue(), EraAvailability.OnlyWar1972);
            }

            var bd3Ham = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi3.glb", "NPC_BoDoi3_GianThongTin", 1.75f, new Vector3(-100.4f, 0.06f, 41.4f), -40f, addBoxCollider: false);
            if (bd3Ham != null)
            {
                PlayIdleIfAvailable(bd3Ham);
                bd3Ham.gameObject.AddComponent<NpcCharacter>().Configure("NPC_BoDoi3_Ham", "Bộ đội 3", Act2ThachHanStory.BuildSignalRoomDialogue(), EraAvailability.OnlyWar1972);
            }

            var toanSet = new GameObject("Act2_Toan_GianThongTin").transform;
            toanSet.SetParent(rootWar1972Only, false);
            var toanH2 = await SpawnModelSimpleAsync(toanSet, "bodoi1.glb", "NPC_Toan_H2", 1.72f, new Vector3(-99.4f, 0.06f, 42.8f), -60f, addBoxCollider: false);
            if (toanH2 != null)
            {
                PlayIdleIfAvailable(toanH2);
                toanH2.gameObject.AddComponent<NpcCharacter>().Configure("NPC_Toan_H2", "Toàn", Act2ThachHanStory.BuildToanIntro(), EraAvailability.OnlyWar1972);
            }
            toanSet.gameObject.AddComponent<War1972ActGate>().Configure(1, () => GameManager.Instance == null || GameManager.Instance.CurrentAct == 2);

            var cmd = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi2.glb", "NPC_NguoiChiHuy_TrucBan", 1.75f, new Vector3(-107.4f, 0.06f, 41.6f), 50f, addBoxCollider: false);
            if (cmd != null)
            {
                PlayIdleIfAvailable(cmd);
                cmd.gameObject.AddComponent<NpcCharacter>().Configure("NPC_NguoiChiHuy", "Người chỉ huy", Act2ThachHanStory.BuildCommanderDialogue(), EraAvailability.OnlyWar1972);
            }

            var dirGo = new GameObject("Act2_ThachHan_Director");
            dirGo.transform.SetParent(transform, false);
            dirGo.AddComponent<Act2ThachHanDirector>().Configure(
                bd3Ben != null ? bd3Ben.gameObject : null,
                guide != null ? guide.gameObject : null,
                bd3Ham != null ? bd3Ham.gameObject : null);
        }

        /// <summary>
        /// Bổ sung cụm chi tiết 3D & dàn cảnh cốt truyện Hồi 1–4.
        /// </summary>
        private async Task SpawnActSpecificLandmarkVignettesAsync(float cy)
        {
            // --- HỒI 1 (MP-01 Cửa Đông: x=44, z=52) ---
            await SpawnModelSimpleAsync(rootWar1972Only, "khungdanh.glb", "Act1_CongSuCuaDong_Bac", 5.4f, new Vector3(42.5f, cy, 56.2f), -78f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "khungdanh.glb", "Act1_CongSuCuaDong_Nam", 5.4f, new Vector3(42.5f, cy, 47.4f), -102f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "thungdan.glb",  "Act1_ThungDan_CuaDong",  1.35f,new Vector3(40.8f, cy, 50.8f),  15f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "dendau.glb",    "Act1_DenBao_CuaDong",    0.32f,new Vector3(40.8f, cy + 0.62f, 50.8f), 0f, addBoxCollider: false, sitOnGround: false);
            CreateWarmLanternPointLight(rootWar1972Only, "Act1_LanternLight_CuaDong", new Vector3(40.8f, cy + 0.95f, 50.8f), 7.5f, 2.2f);

            var hamCuaDong = await SpawnModelSimpleAsync(rootWar1972Only, "hamtruam.glb", "Act1_HamCuaDong", 5.2f, new Vector3(38.5f, cy, 62f), 180f, addBoxCollider: false);
            AddWalkableMeshColliders(hamCuaDong);
            await SpawnModelSimpleAsync(rootWar1972Only, "thungdan.glb",  "Act1_HamCuaDong_BanThungDan", 0.95f, new Vector3(38.9f, cy, 62.6f), 10f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "dendau.glb",    "Act1_HamCuaDong_DenDau",      0.30f, new Vector3(38.9f, cy + 0.55f, 62.6f), 0f, addBoxCollider: false, sitOnGround: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "dienthoai.glb", "Act1_HamCuaDong_DienThoai",   0.34f, new Vector3(38.5f, cy + 0.55f, 62.8f), 35f, addBoxCollider: false, sitOnGround: false);
            var ltAct1 = CreateWarmLanternPointLight(rootWar1972Only, "Act1_LanternLight_HamCuaDong", new Vector3(38.9f, cy + 0.9f, 62.5f), 4.5f, 1.5f);
            AddBunkerShakeZone(rootWar1972Only, "Act1_HamCuaDong_OanhKich", new Vector3(38.6f, cy, 62.3f), 1.6f, ltAct1);

            // --- HỒI 2 (MP-02 Hầm Dinh Tỉnh Trưởng: x=-102, z=44 & MP-03 Bến Vượt: x=-142, z=52) ---
            await SpawnModelSimpleAsync(rootWar1972Only, "dongach.glb",   "Act2_GachDoCheHam_1",    2.7f, new Vector3(-99.2f, 0.06f, 43.2f),  75f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "cocgo.glb",     "Act2_CocGoGiaCoHam",     2.3f, new Vector3(-103.8f,0.06f, 38.4f),  20f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "dendau.glb",    "Act2_DenBao_PhauThuat",  0.32f,new Vector3(-104.8f,0.82f, 47.2f),   0f, addBoxCollider: false, sitOnGround: false);
            var ltAct2 = CreateWarmLanternPointLight(rootWar1972Only, "Act2_LanternLight_HamDinh", new Vector3(-103.5f, 1.45f, 44.5f), 9.0f, 2.5f);
            AddBunkerShakeZone(rootWar1972Only, "Act2_HamDinh_OanhKich", new Vector3(-104.5f, 0.06f, 43.5f), 3.2f, ltAct2);

            await SpawnModelSimpleAsync(rootWar1972Only, "dongach.glb",   "Act2_GachDoBenVuot",     2.6f, new Vector3(-140.5f, 0.04f, 53.8f), 95f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "thungdan.glb",  "Act2_ThungDanTiepVien",  1.3f, new Vector3(-142.4f, 0.04f, 48.6f), 40f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "dendau.glb",    "Act2_DenTinHieuBenDo",   0.30f,new Vector3(-142.4f, 0.62f, 48.6f),  0f, addBoxCollider: false, sitOnGround: false);
            CreateWarmLanternPointLight(rootWar1972Only, "Act2_LanternLight_BenVuot", new Vector3(-142.4f, 0.95f, 48.6f), 8.0f, 2.2f);

            // --- HỒI 3 (MP-04 Góc Đông Bắc: x=42, z=94) ---
            await SpawnModelSimpleAsync(rootWar1972Only, "laoxa_gachvo_1972.glb", "Act3_TuongChungTich_DongBac_1972", 9.6f, new Vector3(45.2f, cy - 0.04f, 95.5f), -135f, addBoxCollider: true);
            var chotAct3 = await SpawnModelSimpleAsync(rootWar1972Only, "khungdanh.glb", "Act3_ChotBaoCat_DongBac_1972", 5.6f, new Vector3(39.4f, cy, 91.2f), -125f, addBoxCollider: true);
            chotAct3?.gameObject.AddComponent<War1972CollapseOnAct>().Configure("act3_congsu_dongbac_sut", 3, 0.38f, new Vector3(7f, 0f, -10f));

            var holdGo = new GameObject("Act3_HanhLangTaiThuong");
            holdGo.transform.SetParent(rootWar1972Only, false);
            holdGo.transform.position = new Vector3(40.5f, cy, 85.5f);
            holdGo.AddComponent<War1972HoldCorridor>().Configure(7f, 75f);

            await SpawnModelSimpleAsync(rootWar1972Only, "b40_coi82_1972.glb", "Act3_HoaLuc_DongBac_1972", 1.85f, new Vector3(41.0f, cy, 92.4f), -135f, addBoxCollider: true);
            CreateWarmLanternPointLight(rootWar1972Only, "Act3_FlareGlow_DongBac", new Vector3(42.5f, cy + 1.6f, 94.0f), 8.5f, 2.0f);

            var act3Set = new GameObject("Act3_DanCanh_DongBac").transform;
            act3Set.SetParent(rootWar1972Only, false);
            await SpawnModelSimpleAsync(act3Set, "mucoi.glb",  "Act3_MuCoi_HocTru",   0.36f, new Vector3(37.6f, cy + 0.02f, 93.6f),  40f, addBoxCollider: false);
            await SpawnModelSimpleAsync(act3Set, "mucoi.glb",  "Act3_MuCoi_HocTru_2", 0.36f, new Vector3(38.3f, cy + 0.02f, 94.4f), -70f, addBoxCollider: false);
            await SpawnModelSimpleAsync(act3Set, "hopcuu.glb", "Act3_HopCuuThuong",   0.55f, new Vector3(36.9f, cy, 94.9f),         15f, addBoxCollider: true);
            await SpawnModelSimpleAsync(act3Set, "dendau.glb", "Act3_DenDau_HocTru",  0.30f, new Vector3(37.4f, cy + 0.02f, 95.4f),   0f, addBoxCollider: false);
            var ltAct3 = CreateWarmLanternPointLight(act3Set, "Act3_LanternLight_HocTru", new Vector3(37.4f, cy + 0.60f, 95.2f), 5.5f, 1.6f);
            AddBunkerShakeZone(act3Set, "Act3_HocTru_OanhKich", new Vector3(37.5f, cy, 94.6f), 1.8f, ltAct3);

            (Vector3 pos, float yaw)[] blockedOldPaths =
            {
                (new Vector3( 46.8f, cy, 79.0f),  90f),
                (new Vector3( 30.5f, cy, 98.6f),   0f),
                (new Vector3(-44.5f, cy, 96.5f), -45f),
            };
            for (int i = 0; i < blockedOldPaths.Length; i++)
            {
                var bp = blockedOldPaths[i];
                Vector3 side = Quaternion.Euler(0f, bp.yaw, 0f) * Vector3.right;
                await SpawnModelSimpleAsync(act3Set, "dongach.glb",          $"Act3_DuongCuBiChan_{i + 1}_A",       3.4f, bp.pos - side * 1.3f, bp.yaw, addBoxCollider: true);
                await SpawnModelSimpleAsync(act3Set, "dongach.glb",          $"Act3_DuongCuBiChan_{i + 1}_B",       3.0f, bp.pos + side * 1.4f, bp.yaw + 40f, addBoxCollider: true);
                await SpawnModelSimpleAsync(act3Set, "barbed_wire_1972.glb", $"Act3_DuongCuBiChan_{i + 1}_DayThep", 3.6f, bp.pos + Vector3.forward * 0.2f, bp.yaw, addBoxCollider: true);
            }

            var montageGo = new GameObject("Act3_Montage_DongBac");
            montageGo.transform.SetParent(act3Set, false);
            montageGo.transform.position = new Vector3(38.5f, cy, 93f);
            var montage = montageGo.AddComponent<War1972Act3Montage>();
            await SpawnModelSimpleAsync(montageGo.transform, "thungnuoc.glb", "Montage_ThungTatNuoc", 0.60f, new Vector3(35.4f, cy, 89.4f), 25f, addBoxCollider: false);
            var cocExtra = await SpawnModelSimpleAsync(montageGo.transform, "cocgo.glb", "Montage_CocChongThem", 2.2f, new Vector3(36.4f, cy, 96.4f), 70f, addBoxCollider: true);
            if (cocExtra != null) cocExtra.gameObject.SetActive(false);
            await SpawnModelSimpleAsync(montageGo.transform, "cocgo.glb", "Montage_CocGoChoDung", 2.2f, new Vector3(39.6f, cy, 97.6f), 160f, addBoxCollider: false);
            var rations = await SpawnModelSimpleAsync(montageGo.transform, "kienhang.glb", "Montage_LuongKho", 0.45f, new Vector3(36.2f, cy, 95.2f), 10f, addBoxCollider: false);

            montage.AddTask("tatnuoc",   "Tát nước khỏi hố",       "Đã tát bớt nước — nước sẽ lại dâng.",          new Vector3(35.4f, cy, 89.4f), () => War1972RisingWater.BailAll(0.45f), Act3GocDongBacStory.BuildMontageLine("tatnuoc"));
            montage.AddTask("giaco",     "Dựng thêm cọc chống hầm","Hầm đã được chống thêm cọc.",                  new Vector3(39.6f, cy, 97.6f), () => { if (cocExtra != null) cocExtra.gameObject.SetActive(true); }, Act3GocDongBacStory.BuildMontageLine("giaco"));
            montage.AddTask("chialuong", "Chia lương khô cho tổ",  "Đã chia lương khô, mỗi người một phần nhỏ.",   new Vector3(36.2f, cy, 95.2f), () => { if (rations != null) rations.gameObject.SetActive(false); }, Act3GocDongBacStory.BuildMontageLine("chialuong"));
            montage.AddTask("thaychot",  "Thay phiên gác chốt",    "Đã thay chốt, tổ trước vào hầm nghỉ.",         new Vector3(40.6f, cy, 90.4f), null, Act3GocDongBacStory.BuildMontageLine("thaychot"));

            var toan3 = await SpawnModelSimpleAsync(act3Set, "bodoi1.glb", "NPC_Toan_ToLienLac", 1.72f, new Vector3(36.8f, cy, 91.6f), 30f, addBoxCollider: false);
            if (toan3 != null)
            {
                PlayIdleIfAvailable(toan3);
                toan3.gameObject.AddComponent<NpcCharacter>().Configure("NPC_Toan", "Toàn", Act3GocDongBacStory.BuildToanDialogue(), EraAvailability.OnlyWar1972);
            }

            var nghiem = await SpawnModelSimpleAsync(act3Set, "bodoi3.glb", "NPC_Nghiem", 1.70f, new Vector3(40.4f, cy, 95.6f), 200f, addBoxCollider: false);
            if (nghiem != null)
            {
                PlayIdleIfAvailable(nghiem);
                nghiem.gameObject.AddComponent<NpcCharacter>().Configure("NPC_Nghiem", "Nghiêm", Act3GocDongBacStory.BuildNghiemDialogue(), EraAvailability.OnlyWar1972);
            }

            var cmd3 = await SpawnModelSimpleAsync(act3Set, "bodoi2.glb", "NPC_NguoiChiHuy_GocDongBac", 1.75f, new Vector3(36.4f, cy, 93.6f), 70f, addBoxCollider: false);
            if (cmd3 != null)
            {
                PlayIdleIfAvailable(cmd3);
                cmd3.gameObject.AddComponent<NpcCharacter>().Configure("NPC_NguoiChiHuy_H3", "Người chỉ huy", Act3GocDongBacStory.BuildCommanderDialogue(), EraAvailability.OnlyWar1972);
            }

            var tin3 = await SpawnModelSimpleAsync(rootWar1972Only, "bodoi2.glb", "NPC_Tin_GocDongBac", 1.75f, new Vector3(38.6f, cy, 96.6f), 210f, addBoxCollider: false);
            if (tin3 != null)
            {
                tin3.rotation = Quaternion.Euler(-14f, 210f, 0f);
                tin3.position += Vector3.down * 0.3f;
                tin3.gameObject.AddComponent<NpcCharacter>().Configure("NPC_Tin_H3", "Tín", Act3GocDongBacStory.BuildTinAct3Dialogue(), EraAvailability.OnlyWar1972);
            }

            var duyen = await SpawnModelSimpleAsync(rootWar1972Only, "bodoinu1.glb", "NPC_Duyen_CuaTay", 1.64f, new Vector3(-40.6f, cy, 50.4f), -80f, addBoxCollider: false);
            if (duyen != null)
            {
                PlayIdleIfAvailable(duyen);
                duyen.gameObject.AddComponent<NpcCharacter>().Configure("NPC_Duyen", "Duyên", Act3GocDongBacStory.BuildDuyenDialogue(), EraAvailability.OnlyWar1972);
            }

            var dir3Go = new GameObject("Act3_GocDongBac_Director");
            dir3Go.transform.SetParent(transform, false);
            dir3Go.AddComponent<Act3GocDongBacDirector>().Configure(
                tin3 != null ? tin3.gameObject : null,
                duyen != null ? duyen.gameObject : null);
            act3Set.gameObject.AddComponent<War1972ActGate>().Configure(3);

            Vector3[] waterSpots =
            {
                new Vector3(36.0f, cy, 88.0f),
                new Vector3(44.5f, cy, 88.5f),
                new Vector3(34.5f, cy, 98.0f),
                new Vector3(47.5f, cy, 100.5f),
            };
            float[] waterSizes = { 5f, 4f, 4.5f, 3.6f };
            Material waterMat = Resources.Load<Material>("RETURN72Materials/M_GB_Water");
            for (int w = 0; w < waterSpots.Length; w++)
            {
                var wGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
                wGo.name = $"Act3_NuocDang_{w + 1}";
                wGo.transform.SetParent(rootWar1972Only, false);
                wGo.transform.position = waterSpots[w];
                wGo.transform.rotation = Quaternion.Euler(0f, w * 37f, 0f);
                wGo.transform.localScale = new Vector3(waterSizes[w] * 0.1f, 1f, waterSizes[w] * 0.1f * 0.8f);
                var wCol = wGo.GetComponent<Collider>();
                if (wCol != null) Destroy(wCol);
                var wMr = wGo.GetComponent<MeshRenderer>();
                if (waterMat != null) wMr.sharedMaterial = waterMat;
                wMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                wGo.AddComponent<War1972RisingWater>().Configure(cy, 0.16f, 80f + w * 15f, 3);
            }

            var cuonGiaySet = new GameObject("Act4_CuonGhiChep_ToLienLac_2020s").transform;
            cuonGiaySet.SetParent(rootPresent2020sOnly, false);
            await SpawnModelSimpleAsync(cuonGiaySet, "cuongiay.glb", "CuonGhiChep_ToLienLac", 0.42f, new Vector3(-41.6f, 0.02f, 49.8f), 60f, addBoxCollider: false);
            cuonGiaySet.gameObject.AddComponent<War1972ActGate>().Configure(1, () => SaveService.Instance.GetFlag("binary_choice_3_done") && !SaveService.Instance.GetFlag("binary_choice_3_branchB"));

            Material echoMat = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_Act4_EchoRing", new Color(0.92f, 0.90f, 0.82f, 0.10f));
            Vector3[] echoSpots =
            {
                new Vector3(-48.5f, 0.02f, 52.0f),
                new Vector3(-45.6f, 0.02f, 45.6f),
                new Vector3(-56.5f, 0.02f, 56.5f),
            };
            for (int e = 0; e < echoSpots.Length; e++)
            {
                var eGo = new GameObject($"Act4_VongKyUc_{e + 1}");
                eGo.transform.SetParent(rootPresent2020sOnly, false);
                eGo.transform.position = echoSpots[e];
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = "VongMo";
                disc.transform.SetParent(eGo.transform, false);
                disc.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                disc.transform.localScale = new Vector3(2.6f, 0.01f, 2.6f);
                var dCol = disc.GetComponent<Collider>();
                if (dCol != null) Destroy(dCol);
                var dMr = disc.GetComponent<MeshRenderer>();
                dMr.sharedMaterial = echoMat;
                dMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                eGo.AddComponent<Act4EchoSpot>().Configure(e, dMr);
            }

            // Ở Hiện tại 2020s tại Góc Đông Bắc (MP-04) cũng giữ lại mảng tường chứng tích rêu phong & bồn hoa tưởng niệm
            await SpawnModelSimpleAsync(rootPresent2020sOnly, "laoxa_gachvo_1972.glb", "Act3_TuongChungTich_DongBac_2020s", 8.8f, new Vector3(45.5f, 0.02f, 95.8f), -135f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootPresent2020sOnly, "bonhoa_quangtruong.glb","Act3_BonHoaTriAn_DongBac_2020s",    3.2f, new Vector3(39.5f, 0.02f, 91.5f), -45f, addBoxCollider: true);

            // --- HỒI 4 (MP-05 Cửa Tây: x=-44, z=52) — Nơi khép lại 81 ngày đêm (16/9/1972) ---
            await SpawnModelSimpleAsync(rootWar1972Only, "khungdanh.glb", "Act4_CongSuCuoi_CuaTay", 5.5f, new Vector3(-42.8f, cy, 48.2f), 102f, addBoxCollider: true);
            await SpawnModelSimpleAsync(rootWar1972Only, "mucoi.glb",     "Act4_MuCoiChienSi_CuaTay", 0.36f, new Vector3(-43.2f, cy + 0.42f, 51.4f), 25f, addBoxCollider: false, sitOnGround: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "binhnuoc.glb",  "Act4_BiDongChienSi_CuaTay",0.30f, new Vector3(-43.5f, cy + 0.38f, 51.8f), -40f, addBoxCollider: false, sitOnGround: false);
            await SpawnModelSimpleAsync(rootWar1972Only, "dendau.glb",    "Act4_DenDauTuongNiem_CuaTay", 0.30f, new Vector3(-43.0f, cy + 0.40f, 52.1f), 0f, addBoxCollider: false, sitOnGround: false);
            CreateWarmLanternPointLight(rootWar1972Only, "Act4_LanternLight_CuaTay", new Vector3(-43.2f, cy + 0.95f, 51.8f), 7.5f, 2.3f);

            await SpawnModelSimpleAsync(rootPresent2020sOnly, "bonhoa_quangtruong.glb", "Act4_BonHoaCuaTay_2020s", 3.4f, new Vector3(-42.0f, 0.02f, 47.8f), 90f, addBoxCollider: true);
        }

        private static Light CreateWarmLanternPointLight(Transform parent, string goName, Vector3 pos, float range, float intensity)
        {
            var lGo = new GameObject(goName);
            lGo.transform.SetParent(parent, false);
            lGo.transform.position = pos;
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.64f, 0.28f, 1f);
            lt.range = range;
            lt.intensity = intensity;
            lt.shadows = LightShadows.None;
            return lt;
        }

        private static void AddBunkerShakeZone(Transform parent, string goName, Vector3 pos, float radius, Light bunkerLight)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<War1972BunkerShakeZone>().Configure(radius, bunkerLight);
        }

        private static void AddWalkableMeshColliders(Transform root)
        {
            if (root == null) return;
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var mc = mf.GetComponent<MeshCollider>();
                if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }

        private async Task SpawnPatrolling1972SoldierAsync(string fileName, string goName, float heightM, Vector3 ptA, Vector3 ptB, float speed, float phaseOffset)
        {
            var tr = await SpawnModelSimpleAsync(rootWar1972Only, fileName, goName, heightM, ptA, 0f, addBoxCollider: false);
            if (tr == null) return;

            var anim = tr.GetComponentInChildren<Animation>(true);
            if (anim != null)
            {
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                if (anim.GetClip("Walk") != null)
                {
                    anim["Walk"].wrapMode = WrapMode.Loop;
                    anim["Walk"].speed = 1.05f;
                    anim.Play("Walk");
                    anim.Sample();
                }
            }

            // Canh chuẩn đế giày sau khi Sample khung xương Walk để chiến sĩ bước đi nổi hẳn trên mặt đất (không lún cổ chân!)
            float groundedY = SnapSkinnedBootsToSurface(tr, ptA.y);
            ptA.y = groundedY;
            ptB.y = groundedY;

            patrollingSoldiers1972.Add(new PatrollingSoldier1972
            {
                Root = tr,
                LegacyAnim = anim,
                PointA = ptA,
                PointB = ptB,
                Speed = speed,
                PhaseOffset = phaseOffset
            });
        }

        private static float SnapSkinnedBootsToSurface(Transform charRoot, float surfaceY)
        {
            float minY = float.MaxValue;
            foreach (var smr in charRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                smr.updateWhenOffscreen = true;
                var baked = new Mesh();
                smr.BakeMesh(baked);
                var verts = baked.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    float wy = smr.transform.TransformPoint(verts[i]).y;
                    if (wy < minY) minY = wy;
                }
                Destroy(baked);
            }
            if (minY < float.MaxValue)
            {
                charRoot.position += new Vector3(0f, surfaceY - minY, 0f);
            }
            return charRoot.position.y;
        }

        private void CreateReconPoint(string id, Vector3 pos, string verb, string report)
        {
            var go = new GameObject(id);
            go.transform.SetParent(rootWar1972Only, false);
            go.transform.position = pos;
            var rp = go.AddComponent<ReconScoutPoint>();
            rp.Configure(id, verb, report, EraAvailability.OnlyWar1972);
        }

        private static void SpawnCollectibleRelic(Transform parent, string itemId, Vector3 pos, float size, EraAvailability era)
        {
            var go = new GameObject("Collectible_" + itemId);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var c = go.AddComponent<CollectibleItem>();
            c.Configure(itemId, size, era);
        }

        private static void PlayIdleIfAvailable(Transform charRoot)
        {
            float baseGroundY = charRoot.position.y;
            var anim = charRoot.GetComponentInChildren<Animation>(true);
            if (anim != null && anim.GetClip("Idle") != null)
            {
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                anim["Idle"].wrapMode = WrapMode.Loop;
                anim.Play("Idle");
                anim.Sample();
            }
            SnapSkinnedBootsToSurface(charRoot, baseGroundY);
        }

        private static DialogueGraphSO BuildSquadLeaderDialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_TieuDoiTruong_01";
            g.entryNodeId = "greeting_with_canteen";
            g.nodes = new List<DialogueNodeData>
            {
                new DialogueNodeData
                {
                    nodeId = "greeting_with_canteen",
                    speakerName = "Tiểu đội trưởng Hùng (K3 Tam Đảo)",
                    requiredFlag = "has_" + SaveService.AnchorCanteenItemId,
                    subtitleText = RETURN72.Auth.Return72PlayerName.Apply("Hải đấy à! Cậu giữ được chiếc bi đông nhôm móp của tiểu đội rồi... 'K3 Tam Đảo còn, Thành cổ Quảng Trị còn!' — vết mảnh pháo hôm vượt sông Thạch Hãn vẫn còn nguyên đấy, giữ chặt bên người nhé."),
                    nextNodeId = "ask_choice_1"
                },
                new DialogueNodeData
                {
                    nodeId = "greeting_no_canteen",
                    speakerName = "Tiểu đội trưởng Hùng (K3 Tam Đảo)",
                    subtitleText = RETURN72.Auth.Return72PlayerName.Apply("Hải! Pháo hạm ngoài biển vừa dứt đợt bắn vào Khu Lao Xá. Chiếc bi đông nhôm móp của tiểu đội rơi ngay cạnh bao cát đằng kia, cậu nhớ nhặt theo trước khi tổ trinh sát Trung đoàn 48 xuất phát."),
                    nextNodeId = "ask_choice_1"
                },
                new DialogueNodeData
                {
                    nodeId = "ask_choice_1",
                    speakerName = "Tiểu đội trưởng Hùng (K3 Tam Đảo)",
                    subtitleText = "Trong nội thành ta không có xe tăng, chỉ có hầm chữ A và súng B40, B41 vừa bắn cháy M48, M113 địch ngay ngoài đầu cầu Cửa Đông! Đêm nay ta luồn rãnh thoát nước cổ hay men sát tường gạch vồ đổ?",
                    choices = new List<DialogueChoiceOption>
                    {
                        new DialogueChoiceOption
                        {
                            choiceLabel = "Luồn theo rãnh thoát nước cổ để che khuất ánh pháo sáng",
                            binaryChoiceSlot = 1,
                            binaryBranchB = false,
                            setFlagOnSelect = "route_drainage_trench",
                            nextNodeId = "closing"
                        },
                        new DialogueChoiceOption
                        {
                            choiceLabel = "Men sát chân tường gạch đổ để kịp chi viện cho chốt Cửa Đông",
                            binaryChoiceSlot = 1,
                            binaryBranchB = true,
                            setFlagOnSelect = "route_broken_wall",
                            nextNodeId = "closing"
                        }
                    }
                },
                new DialogueNodeData
                {
                    nodeId = "closing",
                    speakerName = "Tiểu đội trưởng Hùng",
                    subtitleText = "Rõ! Phương án thận trọng đấy. Cậu kiểm tra lại trang bị rồi tiến sang Điểm Ký Ức Cửa Đông (MP-01) nắm tình hình trước nhé!",
                    startMissionId = "Mission_A1_KyUcBiDong"
                }
            };
            return g;
        }

        private static DialogueGraphSO BuildMedicDialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_QuanY_01";
            g.entryNodeId = "start";
            g.nodes = new List<DialogueNodeData>
            {
                new DialogueNodeData
                {
                    nodeId = "start",
                    speakerName = "Y tá Quân y Lan",
                    subtitleText = RETURN72.Auth.Return72PlayerName.Apply("Dưới hầm Dinh Tỉnh Trưởng này nước ngọt quý từng giọt cho thương binh. Hải này, phần nước cuối trong chiếc bi đông móp cậu định để dành cho ca mổ đêm nay hay chia cho tổ vượt sông?"),
                    choices = new List<DialogueChoiceOption>
                    {
                        new DialogueChoiceOption
                        {
                            choiceLabel = "Để lại toàn bộ bi đông nước ngọt cho thương binh trạm phẫu thuật",
                            binaryChoiceSlot = 2,
                            binaryBranchB = false,
                            nextNodeId = "end_medic"
                        },
                        new DialogueChoiceOption
                        {
                            choiceLabel = "San một nửa cho thương binh, giữ một nửa cho tổ trinh sát vượt sông",
                            binaryChoiceSlot = 2,
                            binaryBranchB = true,
                            nextNodeId = "end_medic"
                        }
                    }
                },
                new DialogueNodeData
                {
                    nodeId = "end_medic",
                    speakerName = "Y tá Quân y Lan",
                    subtitleText = RETURN72.Auth.Return72PlayerName.Apply("Cảm ơn cậu, Hải... Giữ gìn sức khỏe nhé. Ngoài bến sông Thạch Hãn gió mưa đang lớn lắm.")
                }
            };
            return g;
        }

        private static DialogueGraphSO BuildRiverScoutDialogue()
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_LienLac_01";
            g.entryNodeId = "start";
            g.nodes = new List<DialogueNodeData>
            {
                new DialogueNodeData
                {
                    nodeId = "start",
                    speakerName = "Chiến sĩ liên lạc Nam",
                    subtitleText = "Chuyến đò đêm sắp rời bến Thạch Hãn về bờ Bắc rồi. Cậu muốn gửi cuốn sổ ghi chép lại cho hậu phương hay giữ trong ngực áo khi quay vào giữ Cửa Tây?",
                    choices = new List<DialogueChoiceOption>
                    {
                        new DialogueChoiceOption
                        {
                            choiceLabel = "Gửi cuốn sổ qua đò về bờ Bắc để gia đình biết tin",
                            binaryChoiceSlot = 3,
                            binaryBranchB = false,
                            nextNodeId = "end_river"
                        },
                        new DialogueChoiceOption
                        {
                            choiceLabel = "Giữ cuốn sổ bên mình cùng đồng đội bám trụ Cửa Tây đến cùng",
                            binaryChoiceSlot = 3,
                            binaryBranchB = true,
                            nextNodeId = "end_river"
                        }
                    }
                },
                new DialogueNodeData
                {
                    nodeId = "end_river",
                    speakerName = "Chiến sĩ liên lạc Nam",
                    subtitleText = "Tôi nhớ rồi, đồng hương Quảng Trị ạ. Hẹn ngày hòa bình anh em mình lại đứng ngắm dòng Thạch Hãn trong xanh!"
                }
            };
            return g;
        }

        // =========================================================================================
        // 4. NỀN ĐẤT BÙN ĐỎ GẠCH VỤN, HỐ BOM 3D CÓ VÀNH ĐẮP NỔI, KHÓI CHIẾN TRƯỜNG & ÁNH LỬA 1972
        // =========================================================================================
        private void Build1972MudTerrainSculptedCratersAndSmoke(Transform parent, float groundY)
        {
            // 1. Tấm nền đất bùn đỏ bazan & gạch vụn Thành cổ phủ toàn bộ mặt sân trong thành (x=[-50..50], z=[0..104])
            //    Thay thế hoàn toàn mặt sân đá hoa cương trắng công viên hiện đại!
            var mudTex = CreateProcedural1972MudBrickTexture();
            var mudMat = Return72MobileGraphics.CreateLitMaterial("M_CitadelMudBrick1972", Color.white, 0.09f);
            mudMat.mainTexture = mudTex;
            mudMat.mainTextureScale = new Vector2(7f, 7f);
            if (mudMat.HasProperty("_BaseMap"))
            {
                mudMat.SetTexture("_BaseMap", mudTex);
                mudMat.SetTextureScale("_BaseMap", new Vector2(7f, 7f));
            }

            var innerMudOverlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            innerMudOverlay.name = "Citadel1972_ChurnedMudAndBrickGround";
            innerMudOverlay.transform.SetParent(parent, false);
            innerMudOverlay.transform.position = new Vector3(0f, groundY - 0.01f, 52f);
            innerMudOverlay.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            innerMudOverlay.transform.localScale = new Vector3(103f, 105f, 1f);
            if (innerMudOverlay.GetComponent<Collider>() != null) Destroy(innerMudOverlay.GetComponent<Collider>());
            innerMudOverlay.GetComponent<MeshRenderer>().sharedMaterial = mudMat;

            // Mặt đường đất bùn phía bờ Nam ngoài cầu Cổng Tiền
            var outerMudOverlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            outerMudOverlay.name = "Citadel1972_OuterSouthMudGround";
            outerMudOverlay.transform.SetParent(parent, false);
            outerMudOverlay.transform.position = new Vector3(0f, 0.03f, -34f);
            outerMudOverlay.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            outerMudOverlay.transform.localScale = new Vector3(90f, 22f, 1f);
            if (outerMudOverlay.GetComponent<Collider>() != null) Destroy(outerMudOverlay.GetComponent<Collider>());
            outerMudOverlay.GetComponent<MeshRenderer>().sharedMaterial = mudMat;

            // 2. 14 Hố bom điêu khắc 3D (có vành đất bazan lật nổi vòng quanh + lòng hố cháy sém + vũng nước mưa đục, KHÔNG phải hình tròn đen phẳng!)
            Vector3[] craterPositions =
            {
                new Vector3(-10.5f, groundY, 21.5f),
                new Vector3( 10.2f, groundY, 23.0f),
                new Vector3(-15.5f, groundY, 31.0f),
                new Vector3( 16.0f, groundY, 36.5f),
                new Vector3( -7.5f, groundY, 35.0f),
                new Vector3(  8.0f, groundY, 38.0f),
                new Vector3(-19.0f, groundY, 61.0f),
                new Vector3( 19.5f, groundY, 65.0f),
                new Vector3( -9.0f, groundY, 78.0f),
                new Vector3( 12.5f, groundY, 83.0f),
                new Vector3( 31.0f, groundY, 48.0f),
                new Vector3(-31.5f, groundY, 46.5f),
                new Vector3(-92.0f, 0.04f,   47.0f),
                new Vector3(-115.0f,0.04f,   58.5f),
            };

            Material craterRimMat = Return72MobileGraphics.CreateLitMaterial("M_CraterEarthenRim1972", new Color(0.22f, 0.15f, 0.11f, 1f), 0.10f);
            Material muddyWaterMat = Return72MobileGraphics.CreateLitMaterial("M_CraterMudWater1972", new Color(0.14f, 0.11f, 0.08f, 1f), 0.16f);

            var craterRoot = new GameObject("Sculpted3D_BombCraters").transform;
            craterRoot.SetParent(parent, false);

            var rimCombines = new List<CombineInstance>();
            var waterCombines = new List<CombineInstance>();
            Mesh unitRingMesh = CreateSculptedCraterRingMesh(segments: 20);
            Mesh unitDiscMesh = CreateFlatDiscMesh(segments: 16);

            for (int i = 0; i < craterPositions.Length; i++)
            {
                float radius = 2.5f + (i % 3) * 0.9f;
                float rimHeight = 0.34f + (i % 2) * 0.12f;
                Vector3 p = craterPositions[i];

                rimCombines.Add(new CombineInstance
                {
                    mesh = unitRingMesh,
                    transform = Matrix4x4.TRS(p, Quaternion.Euler(0f, i * 29f, 0f), new Vector3(radius, rimHeight, radius))
                });

                waterCombines.Add(new CombineInstance
                {
                    mesh = unitDiscMesh,
                    transform = Matrix4x4.TRS(p + Vector3.up * 0.025f, Quaternion.identity, new Vector3(radius * 0.56f, 1f, radius * 0.56f))
                });
            }

            var mergedRimsGo = new GameObject("Merged_BombCraterRims");
            mergedRimsGo.transform.SetParent(craterRoot, false);
            var mergedRimMesh = new Mesh { name = "Mesh_SculptedCraterRims1972" };
            mergedRimMesh.CombineMeshes(rimCombines.ToArray(), true, true);
            mergedRimMesh.RecalculateNormals();
            mergedRimMesh.RecalculateBounds();
            mergedRimsGo.AddComponent<MeshFilter>().sharedMesh = mergedRimMesh;
            mergedRimsGo.AddComponent<MeshRenderer>().sharedMaterial = craterRimMat;

            var mergedWaterGo = new GameObject("Merged_BombCraterPuddles");
            mergedWaterGo.transform.SetParent(craterRoot, false);
            var mergedWaterMesh = new Mesh { name = "Mesh_CraterPuddles1972" };
            mergedWaterMesh.CombineMeshes(waterCombines.ToArray(), true, true);
            mergedWaterMesh.RecalculateBounds();
            mergedWaterGo.AddComponent<MeshFilter>().sharedMesh = mergedWaterMesh;
            mergedWaterGo.AddComponent<MeshRenderer>().sharedMaterial = muddyWaterMat;

            // 3. Ánh lửa cam đỏ & Cột khói đen bốc lên từ các phế tích trúng bom trong thành và xác xe tăng M48/M113 địch cháy ngoài cửa mở
            Vector3[] fireAndSmokeSpots =
            {
                new Vector3( -5.0f, groundY + 0.9f,  4.0f), // Chân tường Cổng Tiền trúng pháo
                new Vector3( -2.5f, groundY + 1.4f, 50.5f), // Nền Hành Cung trung tâm đổ nát
                new Vector3(-22.5f, groundY + 1.2f, 26.5f), // Khu Lao Xá 1929 bốc khói
                new Vector3( 46.5f, groundY + 1.2f, 48.5f), // Cửa mở Cửa Đông trúng pháo
                new Vector3( 82.0f, 1.35f,          51.2f), // Xác xe tăng M48 địch bị B40 bắn cháy ngoài đầu cầu Cửa Đông
                new Vector3( 20.5f, 1.35f,         -31.0f), // Xác xe tăng M48 địch cháy ngoài bờ Nam
            };

            Texture2D softPuffTex = CreateSoftRadialParticleTexture();
            Material emberMat = Return72MobileGraphics.CreateUnlitMaterial("M_EmberFireCore", new Color(1.0f, 0.44f, 0.12f, 1f));
            Material smokeMat = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_WarSmokePlume", new Color(0.14f, 0.14f, 0.15f, 0.52f), softPuffTex);

            for (int i = 0; i < fireAndSmokeSpots.Length; i++)
            {
                var fg = new GameObject($"WarFireAndSmoke_{i}");
                fg.transform.SetParent(craterRoot, false);
                fg.transform.position = fireAndSmokeSpots[i];

                var l = fg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.45f, 0.14f, 1f);
                l.intensity = 4.5f;
                l.range = 16f;
                l.shadows = LightShadows.None;
                firePointLights.Add(l);

                var ember = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ember.transform.SetParent(fg.transform, false);
                ember.transform.localPosition = Vector3.down * 0.4f;
                ember.transform.localScale = new Vector3(0.55f, 0.28f, 0.55f);
                if (ember.GetComponent<Collider>() != null) Destroy(ember.GetComponent<Collider>());
                ember.GetComponent<MeshRenderer>().sharedMaterial = emberMat;

                // Cột khói đen cuồn cuộn bay lên trời xám chì 1972
                var smokeGo = new GameObject("SmokePlume");
                smokeGo.transform.SetParent(fg.transform, false);
                var ps = smokeGo.AddComponent<ParticleSystem>();
                var pm = ps.main;
                pm.loop = true;
                pm.startLifetime = 4.8f;
                pm.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
                pm.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.8f);
                pm.startColor = new Color(0.13f, 0.13f, 0.14f, 0.34f);
                pm.maxParticles = 28;
                pm.gravityModifier = -0.06f;

                var em = ps.emission;
                em.rateOverTime = 5.5f;

                var sh = ps.shape;
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = 14f;
                sh.radius = 0.45f;
                sh.rotation = new Vector3(-90f, 0f, 0f);

                var psr = smokeGo.GetComponent<ParticleSystemRenderer>();
                psr.sharedMaterial = smokeMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static Texture2D CreateSoftRadialParticleTexture()
        {
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "Tex_SoftRadialSmokePuff",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r2 = dx * dx + dy * dy;
                    if (r2 >= 1f)
                    {
                        px[y * sz + x] = new Color(1f, 1f, 1f, 0f);
                    }
                    else
                    {
                        float n = 0.82f + 0.18f * Mathf.PerlinNoise(x * 0.12f + 4.2f, y * 0.12f + 8.7f);
                        float falloff = Mathf.Pow(1f - r2, 2.2f) * n;
                        px[y * sz + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(falloff));
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        private static Texture2D CreateProcedural1972MudBrickTexture()
        {
            const int sz = 256;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true)
            {
                name = "Tex_1972_MudAndCrushedBrick",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                // Seamless periodic coordinates via 4D/toroidal Perlin sampling
                float u = x_unused_placeholder(y, sz);
                for (int x = 0; x < sz; x++)
                {
                    float angX = (x / (float)sz) * Mathf.PI * 2f;
                    float angY = (y / (float)sz) * Mathf.PI * 2f;
                    float nx1 = Mathf.Cos(angX) * 1.4f + 10f;
                    float ny1 = Mathf.Sin(angX) * 1.4f + 10f;
                    float nz1 = Mathf.Cos(angY) * 1.4f + 20f;
                    float nw1 = Mathf.Sin(angY) * 1.4f + 20f;

                    float macro = Mathf.PerlinNoise(nx1 + nz1 * 0.7f, ny1 + nw1 * 0.7f);
                    float mid = Mathf.PerlinNoise(nx1 * 2.7f - nw1 * 1.9f, ny1 * 2.7f + nz1 * 1.9f);
                    float fine = Mathf.PerlinNoise(x * 0.23f + 5.3f, y * 0.23f + 9.1f);
                    float rubbleCluster = Mathf.PerlinNoise(nx1 * 4.3f + 31.7f, nz1 * 4.3f + 17.2f);

                    Color darkMud = new Color(0.16f, 0.13f, 0.11f, 1f);
                    Color bazanClay = new Color(0.25f, 0.16f, 0.12f, 1f);
                    Color sootPatch = new Color(0.09f, 0.09f, 0.09f, 1f);
                    Color crushedBrick = new Color(0.36f, 0.17f, 0.12f, 1f);

                    Color c = Color.Lerp(darkMud, bazanClay, macro);
                    c = Color.Lerp(c, sootPatch, Mathf.SmoothStep(0.58f, 0.86f, mid) * 0.72f);
                    if (rubbleCluster > 0.64f && fine > 0.56f)
                    {
                        c = Color.Lerp(c, crushedBrick, (rubbleCluster - 0.64f) * 2.1f);
                    }
                    c *= (0.90f + 0.16f * fine);
                    c.a = 1f;
                    px[y * sz + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        private static float x_unused_placeholder(int y, int sz) => y / (float)sz;

        private static Mesh CreateSculptedCraterRingMesh(int segments)
        {
            // Vòng hố bom: từ tâm r=0 (thấp y=0.01) -> sườn trong r=0.58 (y=0.02) -> đỉnh bờ đất đắp r=0.80 (y=1.0) -> chân ngoài r=1.18 (y=0.0)
            float[] radii = { 0.0f, 0.56f, 0.78f, 1.18f };
            float[] heights = { 0.01f, 0.03f, 1.0f, 0.0f };
            int rings = radii.Length;

            var verts = new Vector3[rings * segments];
            var uvs = new Vector2[verts.Length];
            var tris = new List<int>();

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    float ang = (s / (float)segments) * Mathf.PI * 2f;
                    float wobble = (r >= 2) ? (1f + 0.08f * Mathf.Sin(ang * 5f + r)) : 1f;
                    float rad = radii[r] * wobble;
                    int idx = r * segments + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * rad, heights[r], Mathf.Sin(ang) * rad);
                    uvs[idx] = new Vector2(s / (float)segments, r / (float)(rings - 1));
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int nextS = (s + 1) % segments;
                    int i0 = r * segments + s;
                    int i1 = r * segments + nextS;
                    int i2 = (r + 1) * segments + s;
                    int i3 = (r + 1) * segments + nextS;

                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var m = new Mesh { name = "UnitCraterRing" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris.ToArray();
            m.RecalculateNormals();
            return m;
        }

        private static Mesh CreateFlatDiscMesh(int segments)
        {
            var verts = new Vector3[segments + 1];
            var tris = new int[segments * 3];
            verts[0] = Vector3.zero;
            for (int s = 0; s < segments; s++)
            {
                float ang = (s / (float)segments) * Mathf.PI * 2f;
                verts[s + 1] = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                int next = ((s + 1) % segments) + 1;
                tris[s * 3] = 0;
                tris[s * 3 + 1] = next;
                tris[s * 3 + 2] = s + 1;
            }
            var m = new Mesh { name = "UnitDisc" };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }

        private void Build1972ParachuteFlares(Transform parent)
        {
            parachuteFlareTransforms.Clear();
            parachuteFlareBasePositions.Clear();

            Vector3[] flareSpots =
            {
                new Vector3( -8.5f, 24.5f, 34.0f), // Treo lơ lửng trên khu chiến hào & Khu Lao Xá
                new Vector3( 14.0f, 27.5f, 58.0f), // Treo trên nền Hành Cung đổ nát trung tâm
                new Vector3(-116.0f,26.0f, 50.0f), // Pháo sáng soi mặt sông Thạch Hãn & Bến Vượt
            };

            Texture2D softGlowTex = CreateSoftRadialParticleTexture();
            Material canopyMat = Return72MobileGraphics.CreateLitMaterial("M_FlareParachuteCanopy", new Color(0.58f, 0.56f, 0.52f, 1f), 0.15f);
            Material cordMat = Return72MobileGraphics.CreateUnlitMaterial("M_FlareCord", new Color(0.32f, 0.30f, 0.28f, 1f));
            Material flareStarMat = Return72MobileGraphics.CreateUnlitMaterial("M_ParachuteFlareCore", new Color(1.0f, 0.88f, 0.60f, 1f));
            Material flareHaloMat = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_ParachuteFlareHalo", new Color(1.0f, 0.76f, 0.38f, 0.34f), softGlowTex);

            for (int i = 0; i < flareSpots.Length; i++)
            {
                var root = new GameObject($"PhaoSang_DenDu_1972_{i}");
                root.transform.SetParent(parent, false);
                root.transform.position = flareSpots[i];

                // Vòm dù xám nhỏ phía trên
                var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                canopy.name = "ParachuteCanopy";
                canopy.transform.SetParent(root.transform, false);
                canopy.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                canopy.transform.localScale = new Vector3(1.85f, 0.72f, 1.85f);
                if (canopy.GetComponent<Collider>() != null) Destroy(canopy.GetComponent<Collider>());
                canopy.GetComponent<MeshRenderer>().sharedMaterial = canopyMat;

                // Dây treo đèn dù
                var cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cord.name = "FlareRigLine";
                cord.transform.SetParent(root.transform, false);
                cord.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                cord.transform.localScale = new Vector3(0.03f, 1.05f, 0.03f);
                if (cord.GetComponent<Collider>() != null) Destroy(cord.GetComponent<Collider>());
                cord.GetComponent<MeshRenderer>().sharedMaterial = cordMat;

                // Nhân pháo sáng cháy rực vàng cam giữa trời xám chì
                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "FlareMagnesiumCore";
                core.transform.SetParent(root.transform, false);
                core.transform.localPosition = Vector3.zero;
                core.transform.localScale = Vector3.one * 0.48f;
                if (core.GetComponent<Collider>() != null) Destroy(core.GetComponent<Collider>());
                core.GetComponent<MeshRenderer>().sharedMaterial = flareStarMat;

                var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                halo.name = "FlareGlowHalo";
                halo.transform.SetParent(root.transform, false);
                halo.transform.localPosition = Vector3.zero;
                halo.transform.localScale = Vector3.one * 1.95f;
                if (halo.GetComponent<Collider>() != null) Destroy(halo.GetComponent<Collider>());
                halo.GetComponent<MeshRenderer>().sharedMaterial = flareHaloMat;

                var flLight = root.AddComponent<Light>();
                flLight.type = LightType.Point;
                flLight.color = new Color(1.0f, 0.78f, 0.44f, 1f);
                flLight.intensity = 5.2f;
                flLight.range = 42f;
                flLight.shadows = LightShadows.None;
                firePointLights.Add(flLight);

                parachuteFlareTransforms.Add(root.transform);
                parachuteFlareBasePositions.Add(flareSpots[i]);
            }
        }

        private void Create1972RainAndSmokeAtmosphere()
        {
            var rainGo = new GameObject("War1972_SummerRainParticles");
            rainGo.transform.SetParent(rootWar1972Only, false);
            cameraRainFollower = rainGo.transform;

            rainAndAshParticles = rainGo.AddComponent<ParticleSystem>();
            var main = rainAndAshParticles.main;
            main.loop = true;
            main.startLifetime = 1.05f;
            main.startSpeed = 17f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.028f, 0.055f);
            main.startColor = new Color(0.66f, 0.70f, 0.74f, 0.34f);
            main.maxParticles = 340;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = rainAndAshParticles.emission;
            emission.rateOverTime = 240f;

            var shape = rainAndAshParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, 1f, 30f);

            var psr = rainGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 5.8f;
            psr.sharedMaterial = Return72MobileGraphics.CreateUnlitTransparentMaterial(
                "M_SummerRainStreak", new Color(0.68f, 0.72f, 0.76f, 0.24f), CreateSoftRadialParticleTexture());
            psr.shadowCastingMode = ShadowCastingMode.Off;

            // Ánh chớp pháo sáng chập chờn ở chân trời mùa hè đỏ lửa 1972
            var flashGo = new GameObject("War1972_HorizonArtilleryFlash");
            flashGo.transform.SetParent(rootWar1972Only, false);
            flashGo.transform.rotation = Quaternion.Euler(22f, -135f, 0f);
            distantArtilleryFlashLight = flashGo.AddComponent<Light>();
            distantArtilleryFlashLight.type = LightType.Directional;
            distantArtilleryFlashLight.color = new Color(1.0f, 0.56f, 0.26f, 1f);
            distantArtilleryFlashLight.intensity = 0f;
            distantArtilleryFlashLight.shadows = LightShadows.None;
        }

        private static void CreateReconstructionPlaque(Transform parent, Vector3 pos, string text)
        {
            var go = new GameObject("Sign_RECONSTRUCTION");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var tm = go.AddComponent<TextMesh>();
            Font f = Font.CreateDynamicFontFromOSFont(new[] { "Helvetica Neue", "Arial", "Helvetica" }, 44);
            if (f != null)
            {
                tm.font = f;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null && f.material != null) mr.sharedMaterial = f.material;
            }
            tm.text = text;
            tm.fontSize = 44;
            tm.characterSize = 0.036f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(0.96f, 0.84f, 0.50f, 0.95f);
        }

        private void Update()
        {
            // Nếu CitadelModelPlacer vừa nạp thêm các model công viên 2020s bất đồng bộ -> tự động cập nhật ẩn/hiện ngay lập tức!
            var placer = FindAnyObjectByType<CitadelModelPlacer>();
            if (placer != null)
            {
                var spawned = placer.transform.Find("_SpawnedModels");
                int curCount = spawned != null ? spawned.childCount : 0;
                if (curCount != lastObservedSpawnedChildCount)
                {
                    lastObservedSpawnedChildCount = curCount;
                    ApplyEraVisuals(lastAppliedEra);
                }
            }

            if (rootWar1972Only == null || !rootWar1972Only.gameObject.activeSelf) return;

            var cam = Camera.main;
            if (cam != null && cameraRainFollower != null)
            {
                cameraRainFollower.position = cam.transform.position + new Vector3(0f, 12f, 4f);
            }

            float t = Time.time;
            for (int i = 0; i < firePointLights.Count; i++)
            {
                var l = firePointLights[i];
                if (l != null)
                {
                    l.intensity = 4.0f + Mathf.PerlinNoise(t * 6.5f, i * 3.1f) * 2.2f;
                }
            }

            if (distantArtilleryFlashLight != null)
            {
                float burst = Mathf.PerlinNoise(t * 2.4f, 9.7f);
                distantArtilleryFlashLight.intensity = burst > 0.76f ? (burst - 0.76f) * 2.2f : 0f;
            }

            // Đung đưa nhẹ các quả pháo sáng đèn dù lơ lửng trong gió mưa mùa hè 1972
            for (int i = 0; i < parachuteFlareTransforms.Count; i++)
            {
                var ft = parachuteFlareTransforms[i];
                if (ft == null) continue;
                Vector3 bp = parachuteFlareBasePositions[i];
                float swayX = Mathf.Sin(t * 0.55f + i * 2.1f) * 1.35f;
                float swayY = Mathf.Cos(t * 0.42f + i * 1.7f) * 0.65f;
                ft.position = bp + new Vector3(swayX, swayY, 0f);
                ft.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f + i) * 6f, t * 8f, Mathf.Cos(t * 0.8f + i) * 6f);
            }

            // Điều khiển các chiến sĩ liên lạc / tiếp đạn bước đi tự nhiên bằng khung xương 35 xương ("Walk") dọc chiến hào 1972
            for (int i = 0; i < patrollingSoldiers1972.Count; i++)
            {
                var ps = patrollingSoldiers1972[i];
                if (ps.Root == null) continue;
                float dist = Vector3.Distance(ps.PointA, ps.PointB);
                if (dist < 0.2f) continue;

                float cycleDur = dist / Mathf.Max(0.2f, ps.Speed);
                float raw = (t + ps.PhaseOffset) / cycleDur;
                int leg = Mathf.FloorToInt(raw);
                float frac = raw - leg;
                bool reverse = (leg & 1) == 1;
                Vector3 from = reverse ? ps.PointB : ps.PointA;
                Vector3 to = reverse ? ps.PointA : ps.PointB;

                ps.Root.position = Vector3.Lerp(from, to, frac);
                Vector3 dir = to - from;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    ps.Root.rotation = Quaternion.Slerp(ps.Root.rotation, Quaternion.LookRotation(dir.normalized), Time.deltaTime * 10f);
                }
                if (ps.LegacyAnim != null && !ps.LegacyAnim.IsPlaying("Walk") && ps.LegacyAnim.GetClip("Walk") != null)
                {
                    ps.LegacyAnim.CrossFade("Walk", 0.15f);
                }
            }
        }

        // =========================================================================================
        // 5. CHUYỂN ĐỔI TRIỆT ĐỂ GIỮA CÔNG VIÊN TƯỞNG NIỆM HIỆN ĐẠI (2020s) ↔ CHIẾN TRƯỜNG NĂM 1972
        // =========================================================================================
        public void RefreshCurrentEraVisuals()
        {
            ApplyEraVisuals(lastAppliedEra);
        }

        public void ApplyEraVisuals(TimelineEra era)
        {
            lastAppliedEra = era;
            bool is1972 = (era == TimelineEra.War1972);

            if (is1972 && !isWar1972Spawned)
            {
                _ = EnsureWar1972SpawnedAsync();
            }

            if (rootPresent2020sOnly != null) rootPresent2020sOnly.gameObject.SetActive(!is1972);
            if (rootWar1972Only != null) rootWar1972Only.gameObject.SetActive(is1972);

            SyncAllCitadelObjectsForEra(showPresent: !is1972);

            var cam = Camera.main;
            var skyDome = GameObject.Find("Realistic_QuangTri_SkyDome");
            if (skyDome != null) skyDome.SetActive(!is1972);

            if (is1972)
            {
                Color warSkyFog = new Color(0.24f, 0.22f, 0.21f, 1f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = warSkyFog;
                RenderSettings.fogDensity = 0.0072f;
                RenderSettings.ambientSkyColor = new Color(0.32f, 0.34f, 0.38f, 1f);
                RenderSettings.ambientEquatorColor = new Color(0.28f, 0.24f, 0.21f, 1f);
                RenderSettings.reflectionIntensity = 0.18f;
                if (cam != null) cam.backgroundColor = warSkyFog;

                foreach (var l in FindObjectsByType<Light>())
                {
                    if (l == distantArtilleryFlashLight) continue;
                    if (l.type == LightType.Directional)
                    {
                        l.color = new Color(0.84f, 0.78f, 0.72f, 1f);
                        l.intensity = 0.92f;
                    }
                }

                TintCitadelGroundAndMoat(
                    groundColor: new Color(0.21f, 0.15f, 0.11f, 1f),
                    moatWaterColor: new Color(0.10f, 0.12f, 0.09f, 1f),
                    groundSmoothness: 0.04f,
                    waterSmoothness: 0.22f);
            }
            else
            {
                Color overcastSky = new Color(0.78f, 0.84f, 0.88f, 1f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = overcastSky;
                RenderSettings.fogStartDistance = 115f;
                RenderSettings.fogEndDistance = 360f;
                RenderSettings.ambientSkyColor = new Color(0.74f, 0.80f, 0.84f, 1f);
                RenderSettings.ambientEquatorColor = new Color(0.58f, 0.62f, 0.60f, 1f);
                RenderSettings.reflectionIntensity = 1.0f;
                if (cam != null) cam.backgroundColor = overcastSky;

                foreach (var l in FindObjectsByType<Light>())
                {
                    if (l == distantArtilleryFlashLight) continue;
                    if (l.type == LightType.Directional)
                    {
                        l.color = new Color(0.96f, 0.95f, 0.92f, 1f);
                        l.intensity = 1.08f;
                    }
                }

                TintCitadelGroundAndMoat(
                    groundColor: new Color(0.24f, 0.34f, 0.18f, 1f),
                    moatWaterColor: new Color(0.14f, 0.21f, 0.11f, 1f));
            }
        }

        private void SyncAllCitadelObjectsForEra(bool showPresent)
        {
            // A. Quét các model trong CitadelModelPlacer._SpawnedModels
            var placer = FindAnyObjectByType<CitadelModelPlacer>();
            if (placer != null)
            {
                var spawned = placer.transform.Find("_SpawnedModels");
                if (spawned != null)
                {
                    foreach (Transform child in spawned)
                    {
                        if (child == null) continue;
                        string n = child.name.ToLowerInvariant();

                        // 1) Các công trình, sinh viên tham quan 2020s & cây xanh công viên hiện đại KHÔNG HỀ TỒN TẠI năm 1972 -> Tắt hẳn GameObject khi ở 1972!
                        bool isModernParkOnly =
                            n.Contains("daituongniem") ||
                            n.Contains("baotang_thanhco") ||
                            n.Contains("choinghi") ||
                            n.Contains("bonhoa_quangtruong") ||
                            n.Contains("san_gachdo") ||
                            n.Contains("xekhach") ||
                            n.StartsWith("nam") ||
                            n.StartsWith("nu") ||
                            n.StartsWith("contactshadow_") ||
                            n.StartsWith("cay"); // ẩn toàn bộ cay, cay2, cay3, caydua xanh mướt (đã thay bằng cay_chay_1972)

                        if (isModernParkOnly)
                        {
                            child.gameObject.SetActive(showPresent);
                            continue;
                        }

                        // Tường thành congthanh.glb:
                        // - 6 đoạn bị bom đánh sập năm 1972: ẩn Renderer khối nguyên vẹn (đã đặt cong_sap_1972.glb gạch vồ nham nhở vào đúng khe vỡ, giữ nguyên BoxCollider bao quanh thành).
                        // - Các đoạn còn trụ lại: năm 1972 nhuộm gạch vồ ám khói pháo đen sẫm, năm 2020s sáng rêu phong tự nhiên.
                        if (n.Contains("congthanh"))
                        {
                            bool isBreachedIn1972 = !showPresent && IsBreachedWallSegment(child.position);
                            Color wallTint = showPresent ? Color.white : new Color(0.42f, 0.34f, 0.30f, 1f);
                            foreach (var r in child.GetComponentsInChildren<Renderer>(true))
                            {
                                if (r == null) continue;
                                r.enabled = !isBreachedIn1972;
                                if (r.sharedMaterial != null)
                                {
                                    Return72MobileGraphics.ApplyColor(r.sharedMaterial, wallTint);
                                }
                            }
                        }

                        // 2) Các mặt sân đá hoa cương trắng, lan can trắng, cổng mới & cầu mới:
                        //    Khi sang 1972: TẮT Renderer hình ảnh hiện đại (nhưng GIỮ NGUYÊN Collider mặt sàn/vòm cổng để Hải đi lại an toàn 100%)!
                        bool hideModernVisualKeepCollider =
                            n.Contains("duongdi_san") ||
                            n.Contains("duongdi_ngang") ||
                            n.Contains("duongdi_cau") ||
                            n.Contains("thanhco");

                        if (hideModernVisualKeepCollider)
                        {
                            foreach (var r in child.GetComponentsInChildren<Renderer>(true))
                            {
                                if (r != null) r.enabled = showPresent;
                            }
                        }
                    }
                }

                // Ẩn hồ sen thanh bình & lối đi đá trắng trong _CitadelGroundFloor khi ở năm 1972 + nhuộm sẫm kè hào ám khói
                var floor = placer.transform.Find("_CitadelGroundFloor");
                if (floor != null)
                {
                    var lotus = floor.Find("River_Lotus_And_Duckweed");
                    if (lotus != null) lotus.gameObject.SetActive(showPresent);

                    var blvd = floor.Find("Inner_Boulevard_Path");
                    if (blvd != null)
                    {
                        var mr = blvd.GetComponent<Renderer>();
                        if (mr != null) mr.enabled = showPresent;
                    }

                    Color copingTint = showPresent ? Color.white : new Color(0.40f, 0.34f, 0.30f, 1f);
                    foreach (Transform fChild in floor)
                    {
                        if (fChild == null) continue;
                        string fn = fChild.name;
                        if (fn.StartsWith("MoatCoping", StringComparison.OrdinalIgnoreCase) ||
                            fn.StartsWith("Rugged_River", StringComparison.OrdinalIgnoreCase))
                        {
                            foreach (var r in fChild.GetComponentsInChildren<Renderer>(true))
                            {
                                if (r != null && r.sharedMaterial != null)
                                {
                                    Return72MobileGraphics.ApplyColor(r.sharedMaterial, copingTint);
                                }
                            }
                        }
                    }
                }
            }

            // B. _CitadelCompletion: ẩn lối đá trắng dẫn vào Đài tưởng niệm & nhuộm sẫm 4 pháo đài góc + nước hào 3 mặt khi ở năm 1972
            var completion = GameObject.Find(CitadelCompletionBuilder.RootName);
            if (completion != null)
            {
                Color bastionTint = showPresent ? Color.white : new Color(0.40f, 0.33f, 0.29f, 1f);
                Color moatTint = showPresent ? new Color(0.14f, 0.21f, 0.11f, 1f) : new Color(0.18f, 0.15f, 0.12f, 1f);
                foreach (Transform c in completion.transform)
                {
                    if (c == null) continue;
                    var mr = c.GetComponent<Renderer>();
                    if (mr == null) continue;

                    if (c.name.IndexOf("Stone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        c.name.IndexOf("DaLat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        c.name.StartsWith("PhaoDai", StringComparison.OrdinalIgnoreCase))
                    {
                        mr.enabled = showPresent;
                    }
                    else if (c.name.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             c.name.IndexOf("Nuoc", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (mr.sharedMaterial != null)
                        {
                            Return72MobileGraphics.ApplyColor(mr.sharedMaterial, moatTint);
                            if (mr.sharedMaterial.HasProperty("_Smoothness"))
                                mr.sharedMaterial.SetFloat("_Smoothness", showPresent ? 0.85f : 0.18f);
                            if (mr.sharedMaterial.HasProperty("_Metallic"))
                                mr.sharedMaterial.SetFloat("_Metallic", 0f);
                        }
                    }
                    else if (mr.sharedMaterial != null)
                    {
                        Return72MobileGraphics.ApplyColor(mr.sharedMaterial, bastionTint);
                    }
                }
            }
        }

        private static bool IsBreachedWallSegment(Vector3 worldPos)
        {
            Vector2 p = new Vector2(worldPos.x, worldPos.z);
            for (int i = 0; i < BreachedWallSegmentCenters.Length; i++)
            {
                if (Vector2.Distance(p, BreachedWallSegmentCenters[i]) < 4.5f)
                {
                    return true;
                }
            }
            return false;
        }

        private static void TintCitadelGroundAndMoat(Color groundColor, Color moatWaterColor, float groundSmoothness = 0.10f, float waterSmoothness = 0.85f)
        {
            string[] groundNames = { "Ground_InnerCitadel", "Ground_OuterStreet" };
            for (int i = 0; i < groundNames.Length; i++)
            {
                var g = GameObject.Find(groundNames[i]);
                if (g != null)
                {
                    var mr = g.GetComponent<MeshRenderer>();
                    if (mr != null && mr.sharedMaterial != null)
                    {
                        Return72MobileGraphics.ApplyColor(mr.sharedMaterial, groundColor);
                        if (mr.sharedMaterial.HasProperty("_Smoothness"))
                            mr.sharedMaterial.SetFloat("_Smoothness", groundSmoothness);
                    }
                }
            }

            string[] waterNames = { "River_Water_Surface", "ThachHan_WaterSurface" };
            for (int w = 0; w < waterNames.Length; w++)
            {
                var water = GameObject.Find(waterNames[w]);
                if (water != null)
                {
                    var mr = water.GetComponent<MeshRenderer>();
                    if (mr != null && mr.sharedMaterial != null)
                    {
                        Return72MobileGraphics.ApplyColor(mr.sharedMaterial, moatWaterColor);
                        if (mr.sharedMaterial.HasProperty("_Smoothness"))
                            mr.sharedMaterial.SetFloat("_Smoothness", waterSmoothness);
                        if (mr.sharedMaterial.HasProperty("_Metallic"))
                            mr.sharedMaterial.SetFloat("_Metallic", waterSmoothness > 0.6f ? 0.08f : 0.0f);
                    }
                }
            }
        }

        private static async Task<Transform> SpawnBridge1972ConnectedAsync(Transform parent, string goName, Vector3 pos, float yawDeg, float lengthM)
        {
            string fullPath = Return72ModelPaths.Resolve("cau.glb");
            if (!Return72ModelPaths.Exists(fullPath) || parent == null) return null;

            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(fullPath, go.transform);
            if (!ok || go == null)
            {
                if (go != null) Destroy(go);
                return null;
            }

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                float maxD = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (maxD > 0.01f)
                {
                    float s = lengthM / maxD;
                    // Giống tỷ lệ cầu 2020s (duongdi_cau.glb): hạ độ vồng đứng & thu bề ngang vừa vòm cổng, kéo dài gối hẳn lên 2 bờ đất!
                    go.transform.localScale = new Vector3(s, s * 0.44f, s * 0.54f);
                }
            }

            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.position = pos;
            return go.transform;
        }

        private static void Build1972RiverbanksAndBridgeApproaches(Transform parent)
        {
            Material bankMudMat = Return72MobileGraphics.CreateLitMaterial("M_BankMud1972", new Color(0.22f, 0.16f, 0.12f, 1f), 0.04f);
            Material roadMudMat = Return72MobileGraphics.CreateLitMaterial("M_BridgeRoadMud1972", new Color(0.27f, 0.20f, 0.14f, 1f), 0.06f);
            Material stoneAbutMat = Return72MobileGraphics.CreateLitMaterial("M_BridgeStoneAbut1972", new Color(0.32f, 0.29f, 0.25f, 1f), 0.12f);

            // 1. Dải đất chân thành phía trong kè hào (cao hơn mặt nước hào 0.15m) nối liền cổng thành ra mố cầu trong
            CreateStaticBox(parent, "InnerBerm_East1972",  new Vector3( 54.8f, 0.13f,  52.0f), new Vector3(5.6f, 0.26f, 112f), bankMudMat, withCollider: true);
            CreateStaticBox(parent, "InnerBerm_West1972",  new Vector3(-54.8f, 0.13f,  52.0f), new Vector3(5.6f, 0.26f, 112f), bankMudMat, withCollider: true);
            CreateStaticBox(parent, "InnerBerm_North1972", new Vector3(  0.0f, 0.13f, 106.8f), new Vector3(116f, 0.26f, 5.6f), bankMudMat, withCollider: true);

            // 2. Bờ đất liền phía ngoài kè hào Đông, Bắc, Nam (cao 0.31m > mặt nước hào 0.15m để hào nước nằm lọt giữa 2 bờ đất thật!)
            CreateStaticBox(parent, "OuterBank_East1972",  new Vector3(112.0f, 0.155f,  52.0f), new Vector3(70f,  0.31f, 176f), bankMudMat, withCollider: true);
            CreateStaticBox(parent, "OuterBank_North1972", new Vector3(  0.0f, 0.155f, 154.0f), new Vector3(220f, 0.31f,  50f), bankMudMat, withCollider: true);
            CreateStaticBox(parent, "OuterBank_South1972", new Vector3(  0.0f, 0.03f,  -50.0f), new Vector3(190f, 0.08f,  50f), bankMudMat, withCollider: false);

            // 3. Mố cầu đá & Đường dẫn đất đắp ở CẢ HAI ĐẦU cho cả 4 cây cầu (Đông, Tây, Bắc, Nam) để cầu gối vững chãi lên đất liền!
            // Cửa Đông (x = 52 .. 77.1)
            CreateStaticBox(parent, "Abutment_East_Inner", new Vector3( 55.6f, 0.24f, 52.0f), new Vector3(6.8f, 0.48f, 6.4f), stoneAbutMat, withCollider: true);
            CreateStaticBox(parent, "Abutment_East_Outer", new Vector3( 78.6f, 0.24f, 52.0f), new Vector3(6.4f, 0.48f, 6.4f), stoneAbutMat, withCollider: true);
            CreateStaticBox(parent, "ApproachRoad_East",   new Vector3( 96.0f, 0.32f, 52.0f), new Vector3(34f,  0.06f, 6.2f), roadMudMat,   withCollider: false);

            // Cửa Tây (x = -52 .. -77.1)
            CreateStaticBox(parent, "Abutment_West_Inner", new Vector3(-55.6f, 0.24f, 52.0f), new Vector3(6.8f, 0.48f, 6.4f), stoneAbutMat, withCollider: true);
            CreateStaticBox(parent, "Abutment_West_Outer", new Vector3(-78.6f, 0.24f, 52.0f), new Vector3(6.4f, 0.48f, 6.4f), stoneAbutMat, withCollider: true);
            CreateStaticBox(parent, "ApproachRoad_West",   new Vector3(-96.0f, 0.31f, 52.0f), new Vector3(34f,  0.05f, 6.2f), roadMudMat,   withCollider: false);

            // Cửa Bắc (z = 104 .. 129.1)
            CreateStaticBox(parent, "Abutment_North_Inner", new Vector3(0.0f, 0.24f, 107.6f), new Vector3(6.4f, 0.48f, 6.8f), stoneAbutMat, withCollider: true);
            CreateStaticBox(parent, "Abutment_North_Outer", new Vector3(0.0f, 0.24f, 130.6f), new Vector3(6.4f, 0.48f, 6.4f), stoneAbutMat, withCollider: true);

            // Cửa Nam (hào sâu z = -5.5 .. -25.1)
            CreateStaticBox(parent, "Abutment_South_Inner", new Vector3(0.0f, -0.25f,  -4.8f), new Vector3(6.4f, 0.65f, 5.2f), stoneAbutMat, withCollider: true);
            CreateStaticBox(parent, "Abutment_South_Outer", new Vector3(0.0f, -0.25f, -25.8f), new Vector3(6.4f, 0.65f, 5.2f), stoneAbutMat, withCollider: true);
        }

        private static GameObject CreateStaticBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (!withCollider && go.GetComponent<Collider>() != null)
            {
                Destroy(go.GetComponent<Collider>());
            }
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private static async Task<Transform> SpawnModelSimpleAsync(
            Transform parent, string fileName, string goName, float targetMaxDim, Vector3 pos, float yawDeg, bool addBoxCollider, bool sitOnGround = true)
        {
            string fullPath = Return72ModelPaths.Resolve(fileName);
            if (!Return72ModelPaths.Exists(fullPath) || parent == null) return null;

            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(fullPath, go.transform);
            if (!ok || go == null)
            {
                if (go != null) Destroy(go);
                return null;
            }

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (i > 0) b.Encapsulate(renderers[i].bounds);
                    foreach (var m in renderers[i].sharedMaterials)
                    {
                        if (m != null) m.enableInstancing = true;
                    }
                }
                float maxD = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (maxD > 0.01f)
                {
                    go.transform.localScale = Vector3.one * (targetMaxDim / maxD);
                }
            }

            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.position = pos;

            if (sitOnGround && renderers.Length > 0)
            {
                Bounds wb = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) wb.Encapsulate(renderers[i].bounds);
                go.transform.position += new Vector3(0f, pos.y - wb.min.y, 0f);
            }

            if (addBoxCollider && renderers.Length > 0)
            {
                Bounds localB = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) localB.Encapsulate(renderers[i].bounds);
                var bc = go.AddComponent<BoxCollider>();
                bc.center = go.transform.InverseTransformPoint(localB.center);
                Vector3 ls = go.transform.lossyScale;
                bc.size = new Vector3(
                    localB.size.x / Mathf.Max(0.001f, Mathf.Abs(ls.x)),
                    localB.size.y / Mathf.Max(0.001f, Mathf.Abs(ls.y)),
                    localB.size.z / Mathf.Max(0.001f, Mathf.Abs(ls.z)));
            }

            return go.transform;
        }
    }
}
