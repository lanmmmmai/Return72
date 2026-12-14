using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using RETURN72.Auth;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RETURN72.World
{
    /// <summary>
    /// Phân cảnh trong Hầm Vòm Đài Tưởng Niệm ("Hành trang người lính"):
    /// 1. Sau khi đăng nhập thành công -> chuyển mượt vào Hầm Vòm 4 cột đồng, chuông đồng và Hộp Kính Hành Trang.
    /// 2. Hải và cả đoàn sinh viên đứng quanh cùng ngắm di vật + thoại dẫn truyện.
    /// 3. Người chơi bấm "CHẠM VÀO HỘP KÍNH" (hoặc chạm thẳng vào hộp kính / phím E) ->
    ///    Hải tiến lại chạm hộp kính -> lóe sáng xuyên không trở về MÙA HÈ ĐỎ LỬA 1972 + tự động lưu lên Supabase Cloud!
    /// </summary>
    public class MemorialChamberSequence : MonoBehaviour
    {
        // Đặt Hầm Vòm cao hẳn lên Y = 30m để không bao giờ bị nền cỏ xanh Ground_InnerCitadel (Y = 0) xuyên lên sàn đá!
        public static readonly Vector3 ChamberOrigin = new Vector3(0f, 30f, 180f);

        private enum ChamberPhase
        {
            Inactive = 0,
            FadeIn = 1,
            ViewingRelics = 2,
            TouchingGlass = 3,
            TimeWarp1972 = 4,
            Completed1972 = 5
        }

        private ChamberPhase phase = ChamberPhase.Inactive;
        private Camera activeCam;
        private GameObject chamberRoot;
        private Transform glassCaseCenter;
        private Transform haiTransform;
        private readonly List<Transform> viewerTransforms = new List<Transform>();

        private float fadeAlpha = 0f;
        private Color fadeColor = Color.black;
        private float viewingTimer = 0f;
        private bool canTouchGlass = false;
        private float touchButtonPulse = 0f;
        private string currentSpeaker = "";
        private string currentDialogue = "";
        private float title1972Alpha = 0f;
        private string cloudSaveNote = "";

        private Texture2D solidDarkBgTex;
        private Texture2D goldBtnTex;
        private Texture2D goldBtnHoverTex;

        public bool IsRunning => phase != ChamberPhase.Inactive;

        public void BeginChamberSequence(Camera cam, List<Transform> students)
        {
            if (phase != ChamberPhase.Inactive) return;

            // Đảm bảo tắt sạch Logo RETURN 72 & Khung đăng nhập trước khi vào Hầm Vòm
            var placer = FindAnyObjectByType<CitadelModelPlacer>();
            placer?.DismissIntroAndAuthOverlay();

            if (RETURN72.Core.GameManager.Instance != null)
            {
                RETURN72.Core.GameManager.Instance.SetState(RETURN72.Core.GameState.Cutscene);
            }

            activeCam = cam != null ? cam : Camera.main;
            viewerTransforms.Clear();
            if (students != null)
            {
                for (int i = 0; i < students.Count; i++)
                {
                    if (students[i] != null) viewerTransforms.Add(students[i]);
                }
            }
            StartCoroutine(RunChamberFlowRoutine());
        }

        private IEnumerator RunChamberFlowRoutine()
        {
            phase = ChamberPhase.FadeIn;
            fadeColor = Color.black;
            fadeAlpha = 0f;

            // 1. Mờ đen màn hình chuyển cảnh mượt từ màn Đăng nhập vào Hầm Vòm
            while (fadeAlpha < 1f)
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 1f, Time.deltaTime * 2.2f);
                yield return null;
            }

            // 2. Nạp model Hầm Vòm Hành Trang Người Lính (ham_hanh_trang.glb) tại ChamberOrigin
            var loadTask = SpawnChamberAsync();
            while (!loadTask.IsCompleted)
            {
                yield return null;
            }

            // 3. Đặt ánh sáng bảo tàng ấm cúng & bố trí Hải + đoàn sinh viên đứng ngắm Hộp Kính
            SetupChamberLightingAndCharacters();

            // Đặt góc Camera chuẩn đúng góc ảnh thực tế Hầm Vòm (4 cột đồng, chuông đồng phải, vòm sáng trái, hộp kính giữa)
            Vector3 camBasePos = ChamberOrigin + new Vector3(-0.92f, 1.72f, -3.55f);
            Quaternion camBaseRot = Quaternion.LookRotation((ChamberOrigin + new Vector3(0.35f, 1.22f, 0.75f)) - camBasePos);
            if (activeCam != null)
            {
                activeCam.transform.position = camBasePos;
                activeCam.transform.rotation = camBaseRot;
                activeCam.fieldOfView = 54f;
                activeCam.backgroundColor = new Color(0.75f, 0.86f, 0.92f, 1f);
            }

            // Mở sáng dần vào Hầm Vòm
            while (fadeAlpha > 0f)
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, Time.deltaTime * 1.4f);
                yield return null;
            }

            // 4. Giai đoạn mọi người cùng xem di vật trong Hộp Kính
            phase = ChamberPhase.ViewingRelics;
            viewingTimer = 0f;
            canTouchGlass = false;

            while (phase == ChamberPhase.ViewingRelics)
            {
                viewingTimer += Time.deltaTime;
                touchButtonPulse += Time.deltaTime * 3.2f;

                // Camera lia nhẹ đầy điện ảnh quanh hộp kính
                if (activeCam != null)
                {
                    float sway = Mathf.Sin(viewingTimer * 0.45f) * 0.14f;
                    activeCam.transform.position = camBasePos + new Vector3(sway, Mathf.Sin(viewingTimer * 0.35f) * 0.04f, 0f);
                    activeCam.transform.rotation = Quaternion.LookRotation((ChamberOrigin + new Vector3(0.28f, 1.20f, 0.45f)) - activeCam.transform.position);
                }

                // Lời thoại dẫn dắt cảm xúc
                if (viewingTimer < 4.0f)
                {
                    currentSpeaker = "Bạn cùng lớp";
                    currentDialogue = "Đây là tủ kính 'Hành trang người lính' — chiếc mũ cối, ba lô và khẩu súng của các anh giải phóng năm 1972...";
                }
                else
                {
                    currentSpeaker = "Hải";
                    currentDialogue = "Lạ thật... Sao nhìn chiếc mũ cối trong hộp kính này, mình lại có cảm giác quen thuộc đến nghẹn thở?";
                    canTouchGlass = true;
                }

                // Hỗ trợ nhấn phím E trên Mac hoặc chạm thẳng vào hộp kính bằng chuột/ngón tay (New Input System)
                if (canTouchGlass)
                {
                    var kb = Keyboard.current;
                    var mouse = Mouse.current;
                    if (kb != null && kb.eKey.wasPressedThisFrame)
                    {
                        TriggerTouchGlass();
                    }
                    else if (mouse != null && mouse.leftButton.wasPressedThisFrame && activeCam != null && glassCaseCenter != null)
                    {
                        Ray ray = activeCam.ScreenPointToRay(mouse.position.ReadValue());
                        if (Physics.Raycast(ray, out RaycastHit hit, 15f))
                        {
                            if (hit.transform == glassCaseCenter || hit.transform.name.Contains("GlassTrigger"))
                            {
                                TriggerTouchGlass();
                            }
                        }
                    }
                }

                yield return null;
            }

            // 5. Hải tiến sát & chạm tay vào Hộp Kính -> Camera zoom sát vào di vật
            phase = ChamberPhase.TouchingGlass;
            currentSpeaker = "Hải";
            currentDialogue = "Chiếc mũ cối này... năm 1972...";
            canTouchGlass = false;

            Vector3 haiStart = haiTransform != null ? haiTransform.position : Vector3.zero;
            Vector3 haiTarget = ChamberOrigin + new Vector3(-0.42f, 0f, -0.82f);
            Vector3 camZoomStart = activeCam != null ? activeCam.transform.position : camBasePos;
            Vector3 camZoomTarget = ChamberOrigin + new Vector3(-0.22f, 1.48f, -1.65f);

            float tTouch = 0f;
            float touchDur = 1.65f;
            while (tTouch < touchDur)
            {
                tTouch += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, tTouch / touchDur);
                if (haiTransform != null)
                {
                    haiTransform.position = Vector3.Lerp(haiStart, haiTarget, u);
                    haiTransform.LookAt(ChamberOrigin + new Vector3(0f, haiTransform.position.y, 0f));
                }
                if (activeCam != null)
                {
                    float shake = tTouch > 1.0f ? (tTouch - 1.0f) * 0.08f : 0f;
                    Vector3 jitter = new Vector3(
                        UnityEngine.Random.Range(-shake, shake),
                        UnityEngine.Random.Range(-shake, shake),
                        0f);
                    activeCam.transform.position = Vector3.Lerp(camZoomStart, camZoomTarget, u) + jitter;
                    activeCam.transform.rotation = Quaternion.LookRotation((ChamberOrigin + new Vector3(0f, 1.22f, 0f)) - activeCam.transform.position);
                }
                yield return null;
            }

            // 6. Lóe sáng trắng-vàng xuyên không TRỞ VỀ NĂM 1972!
            phase = ChamberPhase.TimeWarp1972;
            fadeColor = new Color(1.0f, 0.94f, 0.78f, 1f);
            while (fadeAlpha < 1f)
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 1f, Time.deltaTime * 2.8f);
                yield return null;
            }

            // NGAY TRONG LÚC MÀN HÌNH ĐANG LÓE TRẮNG (fadeAlpha = 1):
            // Xóa Hầm Vòm hiện đại, dựng trọn vẹn chiến trường Thành cổ năm 1972 và đưa Hải nhập thẳng vào thân thể chiến sĩ bộ đội 1972!
            var build1972Task = Prepare1972SoldierAndBattlefieldAsync();
            while (!build1972Task.IsCompleted)
            {
                yield return null;
            }
            Save1972CheckpointAsync();

            // Hạ dần lớp chớp sáng xuống màn mờ nhẹ (0.24) để người chơi NHÌN THẤY NGAY thân thể bộ đội của Hải & chiến trường Thành cổ 1972 phía sau tiêu đề!
            fadeColor = new Color(0.05f, 0.04f, 0.04f, 1f);
            title1972Alpha = 0f;
            float revealT = 0f;
            while (revealT < 1.0f)
            {
                revealT += Time.deltaTime * 1.35f;
                fadeAlpha = Mathf.Lerp(1.0f, 0.24f, Mathf.Clamp01(revealT));
                title1972Alpha = Mathf.Clamp01(revealT * 1.2f);
                yield return null;
            }

            phase = ChamberPhase.Completed1972;

            // Giữ tiêu đề 2.2 giây trên nền cảnh 1972 sống động (hoặc bấm nút TIẾP TỤC — 1972 bất kỳ lúc nào) rồi tự động mở HUD điều khiển!
            float autoEnterTimer = 0f;
            while (phase == ChamberPhase.Completed1972 && autoEnterTimer < 2.2f)
            {
                autoEnterTimer += Time.deltaTime;
                yield return null;
            }
            if (phase == ChamberPhase.Completed1972)
            {
                Enter1972HomeLobby(showSalyTimeWarpIntro: true);
            }
        }

        private void TriggerTouchGlass()
        {
            if (phase == ChamberPhase.ViewingRelics)
            {
                phase = ChamberPhase.TouchingGlass;
            }
        }

        private async Task SpawnChamberAsync()
        {
            if (chamberRoot != null) Destroy(chamberRoot);
            chamberRoot = new GameObject("MemorialChamber_HanhTrangNguoiLinh");
            chamberRoot.transform.position = ChamberOrigin;

            // Editor: Assets/_RETURN72/Art/Models; máy thật: StreamingAssets/RETURN72Models (qua bộ đệm chống tràn RAM iOS)
            string glbPath = RETURN72.Return72ModelPaths.Resolve("ham_hanh_trang.glb");
            if (RETURN72.Return72ModelPaths.Exists(glbPath))
            {
                var holder = new GameObject("Ham_HanhTrang_Mesh");
                holder.transform.SetParent(chamberRoot.transform, false);
                bool ok = await RETURN72.Core.Return72RuntimeGltfCache.InstantiateIntoAsync(glbPath, holder.transform);
                if (ok)
                {
                    // Gán trực tiếp Material kính URP Transparent chuẩn từ Resources/RETURN72Materials
                    // để trên iPhone/Android mặt kính KHÔNG BAO GIỜ bị trắng đục do Shader Stripping, nhìn rõ 100% di vật bên trong!
                    Material clearGlassMat = RETURN72.Core.Return72MobileGraphics.CreateGlassMaterial(isEdgeTrim: false);
                    Material edgeGlassMat = RETURN72.Core.Return72MobileGraphics.CreateGlassMaterial(isEdgeTrim: true);

                    foreach (var mr in holder.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var sharedMats = mr.sharedMaterials;
                        bool replaced = false;
                        for (int mIdx = 0; mIdx < sharedMats.Length; mIdx++)
                        {
                            var mat = sharedMats[mIdx];
                            if (mat == null) continue;
                            if (mat.name.Contains("GlassEdge"))
                            {
                                sharedMats[mIdx] = edgeGlassMat;
                                replaced = true;
                            }
                            else if (mat.name.Contains("Glass"))
                            {
                                sharedMats[mIdx] = clearGlassMat;
                                replaced = true;
                            }
                        }
                        if (replaced)
                        {
                            mr.sharedMaterials = sharedMats;
                        }
                    }
                }
            }

            // Tạo vùng collider vô hình quanh Hộp Kính để người chơi có thể bấm/chạm trực tiếp lên hộp kính
            var triggerGo = new GameObject("GlassTrigger_HanhTrang");
            triggerGo.transform.SetParent(chamberRoot.transform, false);
            triggerGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            var boxCol = triggerGo.AddComponent<BoxCollider>();
            boxCol.size = new Vector3(1.55f, 1.15f, 1.15f);
            glassCaseCenter = triggerGo.transform;

            // Ánh sáng bảo tàng ấm chiếu thẳng xuống Hộp Kính Hành Trang
            var spotGo = new GameObject("Chamber_RelicSpotlight");
            spotGo.transform.SetParent(chamberRoot.transform, false);
            spotGo.transform.localPosition = new Vector3(0f, 3.65f, -0.25f);
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Point;
            spot.color = new Color(1.0f, 0.90f, 0.72f, 1f);
            spot.intensity = 7.5f;
            spot.range = 14f;

            // Ánh sáng ban ngày trắng xanh rọi từ cửa vòm lối ra (giống hệt vòm sáng bên trái trong ảnh mẫu!)
            var exitLightGo = new GameObject("Chamber_ExitDaylightGlow");
            exitLightGo.transform.SetParent(chamberRoot.transform, false);
            exitLightGo.transform.localPosition = new Vector3(0f, 2.25f, 6.2f);
            var exitLight = exitLightGo.AddComponent<Light>();
            exitLight.type = LightType.Point;
            exitLight.color = new Color(0.84f, 0.95f, 1.0f, 1f);
            exitLight.intensity = 16.0f;
            exitLight.range = 18f;

            // Tấm nền sáng trắng xanh ngoài cửa vòm để tạo độ tương phản ngược sáng như ảnh mẫu
            var brightPortal = GameObject.CreatePrimitive(PrimitiveType.Quad);
            brightPortal.name = "Chamber_SunlitArchBackdrop";
            brightPortal.transform.SetParent(chamberRoot.transform, false);
            brightPortal.transform.localPosition = new Vector3(0f, 2.1f, 7.6f);
            brightPortal.transform.localScale = new Vector3(7.5f, 6.0f, 1f);
            var col = brightPortal.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var bMat = RETURN72.Core.Return72MobileGraphics.CreateUnlitMaterial("M_Chamber_SunlitPortal", new Color(0.88f, 0.95f, 0.97f, 1f));
            brightPortal.GetComponent<MeshRenderer>().sharedMaterial = bMat;
        }

        private void SetupChamberLightingAndCharacters()
        {
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.14f, 0.12f, 0.11f, 1f);
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 40f;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.42f, 0.38f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.28f, 0.25f, 1f);

            // Bố trí Hải + 4 bạn sinh viên đứng quây quanh Hộp Kính Hành Trang cùng quan sát!
            Vector3[] offsets =
            {
                new Vector3(-1.05f, 0f, -1.35f), // Hải (đứng trước-trái hộp kính, sẵn sàng bước tới chạm!)
                new Vector3(-1.55f, 0f, -0.15f), // Bạn nữ 1 (bên trái hộp kính)
                new Vector3(-0.75f, 0f,  1.25f), // Bạn nam 2 (phía sau-trái hộp kính)
                new Vector3( 0.85f, 0f,  1.15f), // Bạn nữ 2 (phía sau-phải hộp kính)
                new Vector3( 1.38f, 0f, -0.55f), // Bạn nam 3 (bên phải gần chuông đồng)
            };

            for (int i = 0; i < viewerTransforms.Count && i < offsets.Length; i++)
            {
                var t = viewerTransforms[i];
                if (t == null) continue;
                t.gameObject.SetActive(true);
                t.rotation = Quaternion.identity;
                PlaceCharacterOnSurface(t, ChamberOrigin.x + offsets[i].x, ChamberOrigin.y, ChamberOrigin.z + offsets[i].z);
                // Xoay ngang trên mặt phẳng XZ nhìn vào Hộp Kính (tuyệt đối không LookAt lên trời Y=60 gây nằm ngửa!)
                Vector3 dir = ChamberOrigin - t.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    t.rotation = Quaternion.LookRotation(dir.normalized);
                }

                // Chuyển về dáng đứng Idle chăm chú ngắm di vật
                var anim = t.GetComponentInChildren<Animation>(true);
                if (anim != null && anim.GetClip("Idle") != null)
                {
                    anim.CrossFade("Idle", 0.2f);
                }

                if (i == 0) haiTransform = t;
            }
        }

        private static float MeasureCharacterLowestY(Transform root)
        {
            float minY = float.MaxValue;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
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
            if (minY < float.MaxValue) return minY;

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && r.bounds.min.y < minY) minY = r.bounds.min.y;
            }
            return minY < float.MaxValue ? minY : root.position.y;
        }

        private static void PlaceCharacterOnSurface(Transform t, float x, float surfaceY, float z)
        {
            t.position = new Vector3(x, surfaceY, z);
            float lowestY = MeasureCharacterLowestY(t);
            t.position += new Vector3(0f, surfaceY - lowestY, 0f);
        }

        private void Apply1972WartimeAtmosphere()
        {
            // Chiều tà khói lửa 1972 (dùng chung với CitadelDualEraWorld)
            War1972DuskAtmosphere.Apply(Camera.main);
        }

        private async void Save1972CheckpointAsync()
        {
            var res = Return72AuthStore.Instance.SaveActivePlayerProgress(
                chapter: "Chương 2: Mùa hè đỏ lửa 1972",
                sceneName: gameObject.scene.name,
                checkpointId: "flashback_1972",
                playerPos: new Vector3(0f, 0.2f, 22f),
                addPlayTimeSeconds: 30f,
                completedQuestId: "Q01_ChamHopKinh"
            );

            if (res.Success && !string.IsNullOrEmpty(Return72SupabaseClient.CurrentAccessToken))
            {
                bool synced = await Return72SupabaseClient.UpsertCloudSaveAsync(
                    Return72SupabaseClient.CurrentAccessToken,
                    Return72SupabaseClient.CurrentUserId,
                    res.Account
                );
                cloudSaveNote = synced ? "Đã đồng bộ tiến độ trực tuyến." : "Đã lưu tiến độ cục bộ.";
            }
            else
            {
                cloudSaveNote = "Đã lưu tiến độ Chương 2 (1972).";
            }
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            if (phase == ChamberPhase.Inactive) return;

            if (solidDarkBgTex == null)
            {
                solidDarkBgTex  = MakeTex(new Color(0.05f, 0.05f, 0.07f, 0.84f));
                goldBtnTex      = MakeTex(new Color(0.84f, 0.64f, 0.24f, 0.96f));
                goldBtnHoverTex = MakeTex(new Color(0.95f, 0.76f, 0.34f, 1.00f));
            }

            float uiScale = Mathf.Max(0.45f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
            Matrix4x4 prevMatrix = GUI.matrix;
            Color prevColor = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));
            float sw = Screen.width / uiScale;
            float sh = Screen.height / uiScale;

            // 1. Khung thoại phía dưới khi Hải & các bạn đang xem Hộp Kính
            if (phase == ChamberPhase.ViewingRelics || phase == ChamberPhase.TouchingGlass)
            {
                float boxW = Mathf.Clamp(sw * 0.76f, 740f, 980f);
                float boxH = 104f;
                float boxX = (sw - boxW) * 0.5f;
                float boxY = sh - boxH - 24f;

                GUI.color = new Color(0.86f, 0.69f, 0.32f, 0.85f);
                GUI.DrawTexture(new Rect(boxX - 2f, boxY - 2f, boxW + 4f, boxH + 4f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(boxX, boxY, boxW, boxH), solidDarkBgTex);

                var spkStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                spkStyle.normal.textColor = new Color(0.98f, 0.84f, 0.45f, 1f);
                GUI.Label(new Rect(boxX + 22f, boxY + 10f, boxW - 44f, 26f), currentSpeaker, spkStyle);

                var dlgStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true, alignment = TextAnchor.UpperLeft };
                dlgStyle.normal.textColor = new Color(0.95f, 0.95f, 0.95f, 1f);
                GUI.Label(new Rect(boxX + 22f, boxY + 38f, boxW - 44f, 58f), currentDialogue, dlgStyle);

                // Nút tương tác nổi bật: CHẠM VÀO HỘP KÍNH (chuẩn cảm ứng điện thoại ngang)
                if (canTouchGlass && phase == ChamberPhase.ViewingRelics)
                {
                    float pulse = 1.0f + 0.03f * Mathf.Sin(touchButtonPulse);
                    float btnW = 340f * pulse;
                    float btnH = 62f * pulse;
                    float btnX = (sw - btnW) * 0.5f;
                    float btnY = boxY - btnH - 22f;

                    GUI.color = new Color(1.0f, 0.86f, 0.42f, 0.95f);
                    GUI.DrawTexture(new Rect(btnX - 3f, btnY - 3f, btnW + 6f, btnH + 6f), Texture2D.whiteTexture);
                    GUI.color = Color.white;

                    var btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                    btnStyle.normal.background = goldBtnTex;
                    btnStyle.hover.background = goldBtnHoverTex;
                    btnStyle.normal.textColor = new Color(0.08f, 0.05f, 0.02f, 1f);
                    btnStyle.hover.textColor = Color.black;

                    if (GUI.Button(new Rect(btnX, btnY, btnW, btnH), "CHẠM VÀO HỘP KÍNH", btnStyle))
                    {
                        TriggerTouchGlass();
                    }
                }

                // Nút Bỏ qua nhanh góc trên phải để vào Trang chủ 1972
                var skipStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                skipStyle.normal.background = solidDarkBgTex;
                skipStyle.normal.textColor = new Color(0.98f, 0.86f, 0.48f, 1f);
                if (GUI.Button(new Rect(sw - 170f, 18f, 150f, 42f), "Bỏ qua >>", skipStyle))
                {
                    Enter1972HomeLobby(showSalyTimeWarpIntro: true);
                }
            }

            // 2. Lớp phủ Fade (đen chuyển cảnh / lóe trắng-vàng xuyên không 1972)
            if (fadeAlpha > 0.01f)
            {
                GUI.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, fadeAlpha);
                GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
            }

            // 3. Màn hình hồi ức "MÙA HÈ ĐỎ LỬA — 1972" sau khi Hải chạm vào hộp kính
            if (phase == ChamberPhase.TimeWarp1972 || phase == ChamberPhase.Completed1972)
            {
                GUI.color = new Color(1f, 1f, 1f, title1972Alpha);

                var yearStyle = new GUIStyle(GUI.skin.label) { fontSize = 58, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                yearStyle.normal.textColor = new Color(0.98f, 0.42f, 0.20f, 1f);
                GUI.Label(new Rect(0f, sh * 0.30f, sw, 78f), "RETURN 72 — 1972", yearStyle);

                var subStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter };
                subStyle.normal.textColor = new Color(0.95f, 0.88f, 0.72f, 1f);
                GUI.Label(new Rect(0f, sh * 0.43f, sw, 40f), "Hải trở về 1972 — nhập hồn vào chiến sĩ Thành cổ Quảng Trị...", subStyle);

                if (!string.IsNullOrEmpty(cloudSaveNote))
                {
                    var noteStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
                    noteStyle.normal.textColor = new Color(0.60f, 0.94f, 0.65f, 0.95f);
                    GUI.Label(new Rect(0f, sh * 0.54f, sw, 30f), cloudSaveNote, noteStyle);
                }

                if (phase == ChamberPhase.Completed1972)
                {
                    float cW = 300f;
                    float cH = 58f;
                    float cX = (sw - cW) * 0.5f;
                    float cY = sh * 0.66f;
                    var contStyle = new GUIStyle(GUI.skin.button) { fontSize = 21, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                    contStyle.normal.background = goldBtnTex;
                    contStyle.hover.background = goldBtnHoverTex;
                    contStyle.normal.textColor = new Color(0.08f, 0.05f, 0.02f, 1f);
                    contStyle.hover.textColor = Color.black;

                    if (GUI.Button(new Rect(cX, cY, cW, cH), "TIẾP TỤC — 1972", contStyle))
                    {
                        Enter1972HomeLobby(showSalyTimeWarpIntro: true);
                    }
                }
            }

            GUI.color = prevColor;
            GUI.matrix = prevMatrix;
        }

        /// <summary>
        /// Sau khi Hải chạm vào hộp kính "Hành trang người lính" (hoặc khôi phục tiến độ đã lưu):
        /// - Ẩn đoàn sinh viên hiện đại, chuyển thế giới sang Mùa hè đỏ lửa 1972 qua GameManager & CitadelDualEraWorld.
        /// - Khôi phục vị trí Hải từ SaveService nếu có bản lưu trước đó, hoặc đặt Hải tại Cổng Tiền (0, y, 11.5) với trang phục trinh sát hai_1972.glb.
        /// - Khởi động nhiệm vụ mẫu Mission_A1_KyUcBiDong (nhặt bi đông móp A3 -> hội thoại 2 nhánh -> tới Cửa Đông).
        /// </summary>
        private bool isPrepared1972;
        private Transform preparedSoldierTransform;

        /// <summary>
        /// Dựng toàn bộ khung cảnh Thành cổ năm 1972 và đưa Hải nhập vào thân thể chiến sĩ bộ đội (hai_1972.glb: quân phục, mũ cối, ba lô, bi đông, súng AK).
        /// Luôn ép sang TimelineEra.War1972 (tuyệt đối không đọc nhầm save cũ thời 2020s!).
        /// </summary>
        private async Task Prepare1972SoldierAndBattlefieldAsync()
        {
            if (isPrepared1972 && preparedSoldierTransform != null) return;

            if (chamberRoot != null)
            {
                Destroy(chamberRoot);
                chamberRoot = null;
            }
            RETURN72.Core.Return72RuntimeGltfCache.ReleaseModelByFileName("ham_hanh_trang.glb");

            var placer = FindAnyObjectByType<CitadelModelPlacer>();
            placer?.DismissIntroAndAuthOverlay();

            for (int i = 0; i < viewerTransforms.Count; i++)
            {
                if (viewerTransforms[i] != null)
                {
                    viewerTransforms[i].gameObject.SetActive(false);
                }
            }

            Apply1972WartimeAtmosphere();

            const RETURN72.Core.TimelineEra targetEra = RETURN72.Core.TimelineEra.War1972;
            var save = RETURN72.Core.SaveService.Instance;
            save.Data.timelineEra = 1;

            if (RETURN72.Core.GameManager.Instance != null)
            {
                RETURN72.Core.GameManager.Instance.SetAct(1);
                RETURN72.Core.GameManager.Instance.SetTimelineEra(targetEra, instant: true);
            }

            if (CitadelDualEraWorld.Instance == null)
            {
                var worldGo = new GameObject("_RETURN72_DualEraWorld");
                worldGo.AddComponent<CitadelDualEraWorld>();
            }
            if (CitadelDualEraWorld.Instance != null)
            {
                await CitadelDualEraWorld.Instance.BuildWorldExtensionsAsync();
                await CitadelDualEraWorld.Instance.EnsureWar1972SpawnedAsync();
                CitadelDualEraWorld.Instance.ApplyEraVisuals(targetEra);
            }

            float courtyardSurfaceY = 0.18f;
            if (Physics.Raycast(new Vector3(0f, 6f, 10.0f), Vector3.down, out RaycastHit groundHit, 12f) && groundHit.point.y > -0.3f)
            {
                courtyardSurfaceY = groundHit.point.y;
            }

            // Đặt Hải đứng ngay đầu chiến hào sân trong Thành cổ (0, y, 9.2) hướng thẳng về phía Bắc (0 độ)
            // nhìn trọn vẹn bức tường gạch vồ đổ bên chiến hào, công sự bao cát, Tiểu đội trưởng Hùng (K3 Tam Đảo),
            // hố bom ngập nước, pháo sáng đèn dù, cây cháy và Hành Cung / Khu Lao Xá đổ nát năm 1972!
            Vector3 spawnPos = new Vector3(0f, courtyardSurfaceY + 0.04f, 9.2f);
            const float spawnYaw = 0f;

            var pc = FindAnyObjectByType<RETURN72.Player.PlayerController>(FindObjectsInactive.Include);
            if (pc == null)
            {
                var haiGo = new GameObject("Hai");
                var ccNew = haiGo.AddComponent<CharacterController>();
                ccNew.height = 1.8f;
                ccNew.radius = 0.3f;
                ccNew.center = new Vector3(0f, 0.9f, 0f);
                pc = haiGo.AddComponent<RETURN72.Player.PlayerController>();
            }

            pc.gameObject.SetActive(true);
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.position = spawnPos;
            pc.transform.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
            if (cc != null) cc.enabled = true;
            pc.enabled = true;

            var pAnim = pc.GetComponent<RETURN72.Player.PlayerAnimation>();
            if (pAnim == null) pAnim = pc.gameObject.AddComponent<RETURN72.Player.PlayerAnimation>();
            await pAnim.LoadEraCharacterModelAsync(targetEra);
            pAnim.SetVisualVisible(true);

            preparedSoldierTransform = pc.transform;
            isPrepared1972 = true;

            if (activeCam == null) activeCam = Camera.main;
            if (activeCam != null && preparedSoldierTransform != null)
            {
                var tpc = activeCam.GetComponent<RETURN72.Player.ThirdPersonCamera>();
                if (tpc == null) tpc = activeCam.gameObject.AddComponent<RETURN72.Player.ThirdPersonCamera>();
                tpc.Target = preparedSoldierTransform;
                tpc.SnapBehindTarget();
                // Đặt góc nhìn điện ảnh ngay sau lưng người lính Hải trong lúc hiện chữ MÙA HÈ ĐỎ LỬA — 1972
                Vector3 pivot = preparedSoldierTransform.position + Vector3.up * 1.48f;
                Vector3 camPos = pivot + Quaternion.Euler(14f, spawnYaw, 0f) * Vector3.back * 3.8f;
                activeCam.transform.position = camPos;
                activeCam.transform.rotation = Quaternion.LookRotation(pivot - camPos, Vector3.up);
            }
        }

        private async void Enter1972HomeLobby(bool showSalyTimeWarpIntro = false)
        {
            StopAllCoroutines();
            phase = ChamberPhase.Inactive;
            fadeAlpha = 0f;
            title1972Alpha = 0f;

            await Prepare1972SoldierAndBattlefieldAsync();

            if (RETURN72.Core.GameManager.Instance != null)
            {
                RETURN72.Core.GameManager.Instance.SetTimelineEra(RETURN72.Core.TimelineEra.War1972, instant: true);
                RETURN72.Core.GameManager.Instance.SetState(RETURN72.Core.GameState.Menu);
            }
            CitadelDualEraWorld.Instance?.ApplyEraVisuals(RETURN72.Core.TimelineEra.War1972);

            RETURN72.UI.Return72HomeLobbyUI.ShowLobby(preparedSoldierTransform, activeCam, () =>
            {
                EnterGameplayWithRealStudents();
            });

            if (showSalyTimeWarpIntro)
            {
                RETURN72.UI.SalyGuideUI.ShowTimeWarpIntro(null);
            }
        }

        private async void EnterGameplayWithRealStudents()
        {
            phase = ChamberPhase.Inactive;
            fadeAlpha = 0f;

            await Prepare1972SoldierAndBattlefieldAsync();

            var save = RETURN72.Core.SaveService.Instance;
            var mode = RETURN72.UI.Return72HomeLobbyUI.SelectedPlayMode;

            int targetAct = RETURN72.UI.Return72HomeLobbyUI.SelectedCampaignActOverride > 0
                ? RETURN72.UI.Return72HomeLobbyUI.SelectedCampaignActOverride
                : Mathf.Clamp(save.Data.currentAct, 1, 4);
            string targetMissionId = "Mission_A1_KyUcBiDong";
            bool allowReplay = false;
            Vector3? modeSpawnPos = null;
            string modeToast = "";

            if (mode == RETURN72.UI.Return72HomeLobbyUI.LobbyPlayMode.Recon)
            {
                targetAct = 1;
                targetMissionId = "Mission_Mode_TrinhSat";
                allowReplay = true;
                modeSpawnPos = new Vector3(36.0f, 0.12f, 44.0f);
                modeToast = "Chế độ TRINH SÁT: Báo tọa độ 3 điểm chiến trường 1972.";
            }
            else if (mode == RETURN72.UI.Return72HomeLobbyUI.LobbyPlayMode.Comrade)
            {
                targetAct = 2;
                targetMissionId = "Mission_Mode_DongDoi";
                allowReplay = true;
                modeSpawnPos = new Vector3(-76.0f, 0.12f, 46.5f);
                modeToast = "Chế độ ĐỒNG ĐỘI: Đỡ thương binh (-84, 48) về Hầm phẫu thuật MP-02.";
            }
            else
            {
                if (targetAct >= 3 || save.Data.completedMissionIds.Contains("Mission_A2_HanhTrinh81NgayDem"))
                {
                    targetMissionId = "Mission_A3_GocDongBacVaCuaTay";
                    allowReplay = RETURN72.UI.Return72HomeLobbyUI.SelectedCampaignActOverride > 0;
                }
                else if (targetAct == 2 || save.Data.completedMissionIds.Contains("Mission_A1_KyUcBiDong"))
                {
                    targetAct = Mathf.Max(targetAct, 2);
                    targetMissionId = "Mission_A2_HanhTrinh81NgayDem";
                    allowReplay = RETURN72.UI.Return72HomeLobbyUI.SelectedCampaignActOverride > 0;
                }
                else
                {
                    allowReplay = RETURN72.UI.Return72HomeLobbyUI.SelectedCampaignActOverride == 1;
                }
            }

            if (modeSpawnPos.HasValue && preparedSoldierTransform != null)
            {
                var cc = preparedSoldierTransform.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                preparedSoldierTransform.position = modeSpawnPos.Value;
                if (cc != null) cc.enabled = true;
            }

            if (RETURN72.Core.GameManager.Instance != null)
            {
                RETURN72.Core.GameManager.Instance.SetAct(targetAct);
                RETURN72.Core.GameManager.Instance.SetTimelineEra(RETURN72.Core.TimelineEra.War1972, instant: true);
                RETURN72.Core.GameManager.Instance.SetState(RETURN72.Core.GameState.Playing);
            }
            CitadelDualEraWorld.Instance?.ApplyEraVisuals(RETURN72.Core.TimelineEra.War1972);

            save.Data.timelineEra = 1;
            save.SetLoadout("Súng trường", magazines: 2, grenades: 1);
            RETURN72.Gameplay.MissionManager.Instance?.StartMissionById(targetMissionId, allowReplay);
            save.SaveToDisk(preparedSoldierTransform, gameObject.scene.name);

            if (activeCam != null && preparedSoldierTransform != null)
            {
                var tpc = activeCam.GetComponent<RETURN72.Player.ThirdPersonCamera>();
                if (tpc == null) tpc = activeCam.gameObject.AddComponent<RETURN72.Player.ThirdPersonCamera>();
                tpc.Target = preparedSoldierTransform;
                tpc.SnapBehindTarget();
            }

            RETURN72.Player.MobileCombatSkillHUD.Activate(preparedSoldierTransform, activeCam);
            preparedSoldierTransform?.GetComponent<RETURN72.Player.PlayerSurvivalStats>()?.ResetFullHealthAndStamina();
            RETURN72.Gameplay.BattlefieldCombat1972.CombatGraceTimer = 4.0f;
            if (!string.IsNullOrEmpty(modeToast))
            {
                RETURN72.Player.MobileCombatSkillHUD.Instance?.ShowSubtleNotice(modeToast);
            }
            RETURN72.UI.SalyGuideUI.ShowAct1Briefing(targetAct);
        }

        public static void ReturnTo1972HomeLobby()
        {
            var seq = FindAnyObjectByType<MemorialChamberSequence>();
            if (seq == null)
            {
                var placer = FindAnyObjectByType<CitadelModelPlacer>();
                GameObject host = placer != null ? placer.gameObject : new GameObject("MemorialChamberHost");
                seq = host.GetComponent<MemorialChamberSequence>() ?? host.AddComponent<MemorialChamberSequence>();
            }
            seq.Enter1972HomeLobby();
        }

        public static void ForceEnter1972GameplayNow()
        {
            var seq = FindAnyObjectByType<MemorialChamberSequence>();
            if (seq == null)
            {
                var placer = FindAnyObjectByType<CitadelModelPlacer>();
                GameObject host = placer != null ? placer.gameObject : new GameObject("MemorialChamberHost");
                seq = host.GetComponent<MemorialChamberSequence>() ?? host.AddComponent<MemorialChamberSequence>();
            }
            seq.StopAllCoroutines();
            seq.activeCam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            seq.EnterGameplayWithRealStudents();
        }
    }
}
