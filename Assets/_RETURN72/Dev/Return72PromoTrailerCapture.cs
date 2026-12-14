// Chỉ biên dịch trong Editor và bản build kiểm thử (ký hiệu R72_DEV, bật trong Return72VideoEncode.BuildCapturePlayer);
// bản phát hành (itch, iOS, WebGL) không chứa code này.
#if UNITY_EDITOR || R72_DEV
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Player;
using RETURN72.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RETURN72.Dev
{
    /// <summary>
    /// Bộ quay Trailer Quảng Bá 100% chuyển động 3D thời gian thực (30 FPS, 1280x720) trực tiếp trong engine Unity:
    /// Quay 8 phân cảnh hành động & điện ảnh liên tục (không dùng ảnh tĩnh):
    ///  T01: Thành cổ hiện tại (2020s) — cầu đá, hào sen, đoàn sinh viên bước qua Cổng Tiền.
    ///  T02: Xuyên không về 1972 — Hải chạy qua Cửa Đông đổ nát giữa mưa tro, khói lửa và pháo sáng.
    ///  T03: Giao chiến bộ binh trực diện — Hải & đồng đội tiến công, bắn đạn vạch đường, ném lựu đạn 3D nổ tung.
    ///  T04: Cơ giới địch tấn công — Xe tăng M48 & thiết giáp M113 lăn bánh áp sát Cửa Đông và nã pháo.
    ///  T05: Không kích bổ nhào — Máy bay A-1H lao thấp qua bầu trời Thành cổ, cắt chùm 3 quả bom nổ liên hoàn.
    ///  T06: Đêm vượt sông Thạch Hãn & ánh đèn dầu Hầm phẫu thuật tiền phương (Hồi 2).
    ///  T07: Mưa lũ tháng Chín Góc Đông Bắc & hầm chỉ huy giữa bom pháo (Hồi 3).
    ///  T08: Cận cảnh xoay 3D quanh Bi đông móp Kỷ vật A3 & đèn bão tại Cửa Tây dưới mưa chiều 16/9.
    /// </summary>
    public class Return72PromoTrailerCapture : MonoBehaviour
    {
        private const int W = 1280, H = 720, Fps = 30;

        private string outRoot;
        private Camera cam;
        private RenderTexture rt;
        private Texture2D frameTex;
        private ColorAdjustments colorAdj;

        private HashSet<string> onlyClips;

        public static bool TryAutoStart(string outDir, string onlyCsv = null)
        {
            if (string.IsNullOrEmpty(outDir)) return false;
            Application.runInBackground = true;
            var go = new GameObject("RETURN72_PromoTrailerCapture");
            DontDestroyOnLoad(go);
            var cap = go.AddComponent<Return72PromoTrailerCapture>();
            cap.outRoot = outDir;
            if (!string.IsNullOrEmpty(onlyCsv))
                cap.onlyClips = new HashSet<string>(onlyCsv.Split(','), StringComparer.OrdinalIgnoreCase);
            return true;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(outRoot);
            Debug.Log("[RETURN72 Trailer] Khởi động bộ quay 3D thời gian thực -> " + outRoot);

            yield return new WaitForSecondsRealtime(2.5f);

            // Thẻ mốc lịch sử tự bật khi vào 1972 và tạm dừng game → coi như đã xem để cảnh không bị đóng băng.
            for (int act = 1; act <= 4; act++) SaveService.Instance.SetFlag($"timeline_cards_act{act}_shown", true);

            // Tắt màn hình đăng nhập/intro để cảnh 3D sạch hoàn toàn
            var placer = FindAnyObjectByType<CitadelModelPlacer>();
            if (placer != null) placer.DismissIntroAndAuthOverlay();

            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.UpdateSettings(2, gm.CameraSensitivity, 0f, 0f, 0f, false);
                gm.SetAct(1);
                gm.SetState(GameState.Playing);
            }

            var world = CitadelDualEraWorld.Instance;
            if (world != null)
            {
                var t1972 = world.EnsureWar1972SpawnedAsync();
                float w = 0f;
                while (!t1972.IsCompleted && w < 240f)
                {
                    w += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            // Đưa nhân vật Hải vào trạng thái chiến sĩ 1972 đầy đủ vũ khí để quay các cảnh hành động
            MemorialChamberSequence.ForceEnter1972GameplayNow();
            yield return new WaitForSecondsRealtime(1.8f);
            RETURN72.UI.SalyGuideUI.Instance?.FinishAll();
            MobileCombatSkillHUD.Instance?.SetHudEnabled(false);

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            SetupCaptureCamera();
            // Trailer cần cảnh có chủ đích: tắt máy bay tuần tra & pháo kích ngẫu nhiên (bom/pháo rơi sát ống kính che kín khung hình).
            // Máy bay ở T05 được điều khiển theo kịch bản nên không cần bộ tuần tra.
            foreach (var ap in FindObjectsByType<War1972AircraftPatrol>(FindObjectsSortMode.None)) ap.enabled = false;
            foreach (var ab in FindObjectsByType<ArtilleryBarrageSystem>(FindObjectsSortMode.None)) ab.enabled = false;

            var pc = FindAnyObjectByType<PlayerController>();
            var tpc = FindAnyObjectByType<ThirdPersonCamera>();
            if (tpc != null) tpc.enabled = false;

            // =========================================================================
            // T01 (5.0s = 150 frames): Thành cổ hiện tại 2020s — Cầu đá & Cổng Tiền
            // =========================================================================
            if (gm != null)
            {
                gm.SetAct(1);
                gm.SetTimelineEra(TimelineEra.Present2020s, instant: true);
                gm.SetState(GameState.Playing);
            }
            world?.ApplyEraVisuals(TimelineEra.Present2020s);
            SetExposure(0.15f);
            yield return new WaitForSecondsRealtime(1.5f);

            yield return RecordClip("T01", 150, (t, frameIdx) =>
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                Vector3 camPos = Vector3.Lerp(new Vector3(-3.2f, 2.5f, -24.5f), new Vector3(1.4f, 3.6f, -7.5f), s);
                Vector3 lookAt = Vector3.Lerp(new Vector3(0f, 2.8f, 4.0f), new Vector3(0f, 3.4f, 26.0f), s);
                SetCam(camPos, lookAt);
            });

            // =========================================================================
            // T02 (5.5s = 165 frames): Hải tiến vào Thành cổ 1972 giữa khói lửa & pháo sáng
            // =========================================================================
            if (gm != null)
            {
                gm.SetAct(1);
                gm.SetTimelineEra(TimelineEra.War1972, instant: true);
                gm.SetState(GameState.Playing);
            }
            world?.ApplyEraVisuals(TimelineEra.War1972);
            BattlefieldCombat1972.CombatGraceTimer = 0f;
            SetExposure(1.30f);
            yield return new WaitForSecondsRealtime(1.5f);

            Vector3 haiRunStart = new Vector3(36.5f, 0.20f, 51.2f);
            Vector3 haiRunEnd = new Vector3(18.5f, 0.20f, 47.0f);
            yield return RecordClip("T02", 165, (t, frameIdx) =>
            {
                if (pc != null)
                {
                    Vector3 curPos = Vector3.Lerp(haiRunStart, haiRunEnd, t);
                    Vector3 dir = (haiRunEnd - haiRunStart).normalized;
                    MoveCharacterDirect(pc, curPos, dir, "Run");
                }
                float s = Mathf.SmoothStep(0f, 1f, t);
                // Máy quay bay vòng từ sau vai Hải sang góc nghiêng điện ảnh thấy toàn cảnh khói lửa phía sau
                float ang = Mathf.Lerp(-25f, 48f, s) * Mathf.Deg2Rad;
                Vector3 pivot = pc != null ? pc.transform.position : Vector3.Lerp(haiRunStart, haiRunEnd, t);
                Vector3 offset = new Vector3(Mathf.Cos(ang) * 4.4f, Mathf.Lerp(2.0f, 3.1f, s), Mathf.Sin(ang) * 4.4f);
                SetCam(pivot + offset, pivot + Vector3.up * 1.35f + (haiRunEnd - haiRunStart).normalized * 3.5f);

                if (frameIdx == 45)
                {
                    BattlefieldCombat1972.SpawnExplosionEffect(new Vector3(24f, 0.25f, 56.5f), 3.6f);
                }
            });

            // =========================================================================
            // T03 (6.0s = 180 frames): Giao chiến bộ binh — Hải bắn điểm xạ & ném lựu đạn 3D nổ tung
            // =========================================================================
            Vector3 combatStart = new Vector3(16.0f, 0.20f, 45.5f);
            Vector3 combatEnd = new Vector3(9.5f, 0.20f, 41.5f);
            Vector3 combatAimDir = new Vector3(-0.75f, 0f, -0.65f).normalized;
            if (pc != null)
            {
                pc.GetComponent<PlayerSurvivalStats>()?.ApplyMissionReward(0f, 0f, 4, 2);
            }

            yield return RecordClip("T03", 180, (t, frameIdx) =>
            {
                Vector3 haiPos = Vector3.Lerp(combatStart, combatEnd, Mathf.SmoothStep(0f, 1f, t));
                if (pc != null)
                {
                    MoveCharacterDirect(pc, haiPos, combatAimDir, t < 0.75f ? "Walk" : "Idle");

                    // Hải bắn điểm xạ liên tục tạo chớp đầu nòng & đường đạn vạch đường
                    if (frameIdx % 11 == 4)
                    {
                        cam.transform.rotation = Quaternion.LookRotation(combatAimDir, Vector3.up);
                        BattlefieldCombat1972.FirePlayerRifle(pc.transform, cam);
                    }
                    // Ném 2 quả lựu đạn 3D bay vòng cung phát nổ trước ống kính
                    if (frameIdx == 18 || frameIdx == 68)
                    {
                        Vector3 hand = haiPos + Vector3.up * 1.45f + combatAimDir * 0.45f;
                        Vector3 land = haiPos + combatAimDir * (frameIdx == 18 ? 10.5f : 13.0f) + new Vector3(1.5f, 0f, -1.0f);
                        BattlefieldCombat1972.Launch3DGrenade(hand, land, CombatFaction.Ally, fromPlayer: true);
                    }
                }

                // Góc quay cận chiến qua vai & lướt ngang chiến hào
                Vector3 right = Vector3.Cross(Vector3.up, combatAimDir).normalized;
                Vector3 camPos = haiPos - combatAimDir * Mathf.Lerp(3.3f, 2.7f, t) + right * Mathf.Lerp(1.35f, -1.1f, t) + Vector3.up * 1.85f;
                Vector3 lookAt = haiPos + combatAimDir * 9.5f + Vector3.up * 1.15f;
                SetCam(camPos, lookAt);
            });

            // =========================================================================
            // T04 (5.5s = 165 frames): Xe tăng M48 tiến thẳng lên Cầu Đá Cửa Đông (nối liền 2 bờ đất) & M113 đi trên bờ đất cao ngoài hào
            // =========================================================================
            var tankGo = GameObject.Find("XacXeTangDich_NgoaiCuaDong");
            var apcGo = GameObject.Find("XacM113Dich_NgoaiTuongDong");
            // Tuyệt đối đi trên mặt đường đất & mặt cầu đá (x > 78m là bờ đất ngoài hào, z = 52m là mặt cầu đá Cửa Đông!)
            Vector3 tankStart = new Vector3(84.5f, 0.34f, 52.0f);
            Vector3 tankEnd = new Vector3(69.5f, 0.42f, 52.0f);
            Vector3 apcStart = new Vector3(89.5f, 0.33f, 44.5f);
            Vector3 apcEnd = new Vector3(80.2f, 0.33f, 46.8f);

            yield return RecordClip("T04", 165, (t, frameIdx) =>
            {
                if (tankGo != null)
                {
                    float hBridge = Mathf.Lerp(0.34f, 0.48f, Mathf.Clamp01((t - 0.35f) / 0.65f));
                    Vector3 tp = Vector3.Lerp(tankStart, tankEnd, t);
                    tp.y = hBridge;
                    tankGo.transform.position = tp;
                    tankGo.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, 0f, 0f), Vector3.up);
                }
                if (apcGo != null)
                {
                    apcGo.transform.position = Vector3.Lerp(apcStart, apcEnd, t);
                    apcGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.96f, 0f, 0.25f).normalized, Vector3.up);
                }

                // Hỏa lực pháo xe tăng M48 & đại liên M113 bắn từ cầu đá & bờ đất vào cửa mở Cửa Đông
                if (tankGo != null && (frameIdx == 22 || frameIdx == 78 || frameIdx == 132))
                {
                    Vector3 muzzle = tankGo.transform.position + Vector3.up * 1.85f + tankGo.transform.forward * 2.9f;
                    Vector3 hitPos = new Vector3(50.5f, 0.8f, 51.5f + Mathf.Sin(frameIdx) * 2.2f);
                    Color fireCol = new Color(2.2f, 0.95f, 0.28f, 0.98f);
                    BattlefieldCombat1972.SpawnMuzzleFlash(muzzle, fireCol, 0.95f);
                    BattlefieldCombat1972.SpawnTracer(muzzle, hitPos, fireCol, 0.13f);
                    BattlefieldCombat1972.SpawnExplosionEffect(hitPos, 3.1f);
                }
                if (apcGo != null && frameIdx % 10 == 3)
                {
                    Vector3 muzzle = apcGo.transform.position + Vector3.up * 1.65f + apcGo.transform.forward * 2.2f;
                    Vector3 hitPos = new Vector3(52.0f, 1.3f, 47.5f + Mathf.Cos(frameIdx) * 1.8f);
                    Color mgCol = new Color(1.8f, 0.72f, 0.24f, 0.95f);
                    BattlefieldCombat1972.SpawnMuzzleFlash(muzzle, mgCol, 0.42f);
                    BattlefieldCombat1972.SpawnTracer(muzzle, hitPos, mgCol, 0.08f);
                }

                float s = Mathf.SmoothStep(0f, 1f, t);
                // Máy quay lướt trên bờ đất cao ngoài hào Cửa Đông, thấy rõ cả 2 bờ đất nối khít mố cầu đá, M113 trên bờ đất & M48 lăn bánh lên mặt cầu!
                Vector3 camPos = Vector3.Lerp(new Vector3(94.5f, 4.3f, 39.5f), new Vector3(84.5f, 3.6f, 42.5f), s);
                Vector3 lookAt = Vector3.Lerp(new Vector3(76.0f, 1.4f, 50.5f), new Vector3(66.0f, 1.5f, 51.8f), s);
                SetCam(camPos, lookAt);
            });

            // =========================================================================
            // T05 (6.0s = 180 frames): Máy bay cường kích A-1H bổ nhào thấp & cắt chùm 3 quả bom nổ liên hoàn
            // =========================================================================
            var planeGo = GameObject.Find("MayBayCuongKich_1");
            var patrol = planeGo != null ? planeGo.GetComponent<War1972AircraftPatrol>() : null;
            if (patrol != null) patrol.enabled = false; // Điều khiển đường bổ nhào điện ảnh chính xác qua khung hình

            Vector3 diveStart = new Vector3(-34f, 25f, 24f);
            Vector3 diveMid = new Vector3(6f, 13.0f, 48f);
            Vector3 diveEnd = new Vector3(46f, 22f, 74f);
            Vector3 bombBase = new Vector3(8f, 0.18f, 49f);
            Vector3 bombDir = new Vector3(0.75f, 0f, 0.66f).normalized;

            yield return RecordClip("T05", 180, (t, frameIdx) =>
            {
                if (planeGo != null)
                {
                    // Đường bay Bezier bậc 2 bổ nhào xuống 13m ngay giữa bãi trống rồi ngóc đầu vọt lên
                    float u = 1f - t;
                    Vector3 pPos = u * u * diveStart + 2f * u * t * diveMid + t * t * diveEnd;
                    Vector3 tangent = (2f * u * (diveMid - diveStart) + 2f * t * (diveEnd - diveMid)).normalized;
                    planeGo.transform.position = pPos;
                    float pitch = Mathf.Lerp(16f, -16f, t);
                    planeGo.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(pitch, 0f, -14f);

                    // Bắn đại liên cánh khi lao xuống
                    if (frameIdx == 20 || frameIdx == 32 || frameIdx == 44)
                    {
                        Color sc = new Color(1f, 0.48f, 0.18f, 0.95f);
                        BattlefieldCombat1972.SpawnTracer(pPos - planeGo.transform.right * 2.4f, bombBase + bombDir * (frameIdx * 0.15f), sc, 0.11f);
                        BattlefieldCombat1972.SpawnTracer(pPos + planeGo.transform.right * 2.4f, bombBase + bombDir * (frameIdx * 0.15f + 2f), sc, 0.11f);
                    }
                    // Cắt chùm 3 quả bom 3D rơi xuống vòng đỏ và phát nổ dữ dội trong khung hình!
                    if (frameIdx == 36 || frameIdx == 48 || frameIdx == 60)
                    {
                        int bIdx = (frameIdx - 36) / 12;
                        Vector3 target = bombBase + bombDir * (bIdx * 6.5f);
                        Vector3 pylon = pPos + Vector3.down * 0.9f + planeGo.transform.right * (bIdx % 2 == 0 ? -1.6f : 1.6f);
                        BattlefieldCombat1972.Drop3DAerialBomb(pylon, target, tangent * 26f);
                    }
                }

                float s = Mathf.SmoothStep(0f, 1f, t);
                // Đặt máy quay cao thoáng phía Đông-Nam để thấy trọn cả máy bay A-1H lao xuống lẫn 3 vòng đỏ & 3 vụ nổ bom trên mặt đất!
                // Đặt cao (≈15 m) để nhìn qua các mảng tường đổ không có va chạm (bản cũ máy quay chui vào trong tường ở nửa sau).
                Vector3 camPos = Vector3.Lerp(new Vector3(24.0f, 16.0f, 24.0f), new Vector3(20.0f, 14.0f, 27.0f), s);
                Vector3 focus = planeGo != null && t < 0.44f
                    ? Vector3.Lerp(planeGo.transform.position, bombBase + Vector3.up * 3.0f, t * 1.3f)
                    : bombBase + bombDir * 6.5f + Vector3.up * 1.8f;
                SetCam(camPos, focus);
            });

            // =========================================================================
            // T06 (5.5s = 165 frames): Đêm vượt sông Thạch Hãn & Hầm Dinh Tỉnh Trưởng (Hồi 2)
            // =========================================================================
            if (gm != null)
            {
                gm.SetAct(2);
                gm.SetTimelineEra(TimelineEra.War1972, instant: true);
                gm.SetState(GameState.Playing);
            }
            SetExposure(1.45f);
            yield return new WaitForSecondsRealtime(2.5f);

            yield return RecordClip("T06", 165, (t, frameIdx) =>
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                if (t < 0.52f)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / 0.52f);
                    // Lướt dọc bờ sông Thạch Hãn qua những con thuyền vượt sông & chiến sĩ bến đò
                    Vector3 camPos = Vector3.Lerp(new Vector3(-154f, 2.2f, 42f), new Vector3(-146f, 2.5f, 58f), k);
                    Vector3 lookAt = Vector3.Lerp(new Vector3(-143f, 0.9f, 50f), new Vector3(-141f, 1.1f, 55f), k);
                    SetCam(camPos, lookAt);
                }
                else
                {
                    float k = Mathf.SmoothStep(0f, 1f, (t - 0.52f) / 0.48f);
                    // Tiến sát vào khu Hầm Dinh Tỉnh Trưởng & Trạm phẫu thuật đèn dầu ấm áp
                    Vector3 camPos = Vector3.Lerp(new Vector3(-94.5f, 2.8f, 32.0f), new Vector3(-100.0f, 2.1f, 37.5f), k);
                    Vector3 lookAt = Vector3.Lerp(new Vector3(-105.5f, 1.1f, 42.0f), new Vector3(-106.0f, 1.0f, 43.0f), k);
                    SetCam(camPos, lookAt);
                }
                if (frameIdx == 95)
                {
                    War1972BunkerShakeZone.NotifyShellImpact(new Vector3(-104f, 0.2f, 42f));
                }
            });

            // =========================================================================
            // T07 (5.5s = 165 frames): Mưa lũ tháng Chín Góc Đông Bắc & Chiến hào chỉ huy (Hồi 3)
            // =========================================================================
            if (gm != null)
            {
                gm.SetAct(3);
                gm.SetTimelineEra(TimelineEra.War1972, instant: true);
                gm.SetState(GameState.Playing);
            }
            SetExposure(1.35f);
            yield return new WaitForSecondsRealtime(2.5f);

            yield return RecordClip("T07", 165, (t, frameIdx) =>
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                // Quay vòng cung mượt quanh chiến hào Góc Đông Bắc nơi Toàn, Nghiêm, Người chỉ huy đang bám trụ
                Vector3 center = new Vector3(38.5f, 1.1f, 92.5f);
                float ang = Mathf.Lerp(215f, 135f, s) * Mathf.Deg2Rad;
                Vector3 camPos = center + new Vector3(Mathf.Cos(ang) * 7.2f, Mathf.Lerp(2.4f, 1.8f, s), Mathf.Sin(ang) * 7.2f);
                SetCam(camPos, center);
            });

            // =========================================================================
            // T08 (6.0s = 180 frames): Cận cảnh xoay 3D quanh Bi đông móp A3 & đèn bão tại Cửa Tây
            // =========================================================================
            SetExposure(1.25f);
            var helmet = GameObject.Find("Act4_MuCoiChienSi_CuaTay");
            if (helmet != null) foreach (var r in helmet.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            Vector3 relicCenter = new Vector3(-43.25f, 0.56f, 51.95f);

            yield return RecordClip("T08", 180, (t, frameIdx) =>
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                float ang = Mathf.Lerp(-40f, -6f, s) * Mathf.Deg2Rad;   // nửa cung sau lấn vào bao cát → dừng ở -6°
                float radius = Mathf.Lerp(1.35f, 1.05f, s);
                Vector3 camPos = relicCenter + new Vector3(Mathf.Cos(ang) * radius, Mathf.Lerp(0.52f, 0.38f, s), Mathf.Sin(ang) * radius);
                SetCam(camPos, relicCenter + new Vector3(0f, 0.04f, 0f));
            });

            Time.captureFramerate = 0;
            Debug.Log("[RETURN72 Trailer] Đã quay xong toàn bộ 8 phân cảnh 3D chuyển động!");
            Application.Quit(0);
        }

        private static void MoveCharacterDirect(PlayerController pc, Vector3 pos, Vector3 forward, string clipName)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.position = pos;
            if (forward.sqrMagnitude > 0.01f)
            {
                pc.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
            if (cc != null) cc.enabled = true;

            var anim = pc.GetComponentInChildren<Animation>(true);
            if (anim != null && anim.GetClip(clipName) != null)
            {
                var st = anim[clipName];
                if (st != null)
                {
                    st.wrapMode = WrapMode.Loop;
                    st.speed = clipName == "Run" ? 1.15f : 1.0f;
                }
                if (!anim.IsPlaying(clipName)) anim.CrossFade(clipName, 0.12f);
            }
        }

        private void SetupCaptureCamera()
        {
            var go = new GameObject("RETURN72_TrailerCam");
            go.transform.SetParent(transform, false);
            cam = go.AddComponent<Camera>();
            var main = Camera.main;
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 1200f;
            cam.depth = (main != null ? main.depth : 0f) - 10f;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.enabled = false; // Tự gọi cam.Render() trực tiếp lên Metal GPU ngay cả trong -batchmode!

            cam.allowHDR = true;

            var uData = go.GetComponent<UniversalAdditionalCameraData>() ?? go.AddComponent<UniversalAdditionalCameraData>();
            uData.renderPostProcessing = true;
            uData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            frameTex = new Texture2D(W, H, TextureFormat.RGBA32, false);

            var vgo = new GameObject("RETURN72_TrailerPostFX");
            vgo.transform.SetParent(transform, false);
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1200f;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();

            colorAdj = prof.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(1.15f);
            colorAdj.contrast.Override(14f);
            colorAdj.saturation.Override(8f);

            var bloom = prof.Add<Bloom>(true);
            bloom.threshold.Override(0.88f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.68f);

            var tone = prof.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var vig = prof.Add<Vignette>(true);
            vig.intensity.Override(0.24f);
            vig.smoothness.Override(0.45f);

            vol.sharedProfile = prof;
        }

        private void SetExposure(float exp)
        {
            if (colorAdj != null) colorAdj.postExposure.Override(exp);
        }

        private void SetCam(Vector3 pos, Vector3 lookAt)
        {
            Vector3 d = lookAt - pos;
            if (d.sqrMagnitude < 0.0001f) d = Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            cam.transform.SetPositionAndRotation(pos, rot);
            var main = Camera.main;
            if (main != null && main != cam)
            {
                main.transform.SetPositionAndRotation(pos, rot);
                main.backgroundColor = RenderSettings.fogColor;
            }
            cam.backgroundColor = RenderSettings.fogColor;
        }

        private void HideWorldLabels()
        {
            foreach (var mp in FindObjectsByType<RETURN72.Narrative.MemoryPoint>(FindObjectsSortMode.None))
            {
                foreach (var r in mp.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.gameObject.name.StartsWith("MP_TouchObject_")) r.enabled = false;
                }
            }
        }

        /// <summary>Vòng cảnh báo đỏ (lựu đạn/bom) là gợi ý luật chơi, không hợp với hình quảng bá.</summary>
        private static void HideDangerRings()
        {
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                string n = r.gameObject.name;
                if (r.enabled && (n == "GrenadeDangerRing1972" || n == "AirstrikeBombZone1972")) r.enabled = false;
            }
        }

        private IEnumerator RecordClip(string code, int totalFrames, Action<float, int> stepFn)
        {
            if (onlyClips != null && !onlyClips.Contains(code)) yield break;
            string dir = Path.Combine(outRoot, code);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);

            Time.captureFramerate = Fps;
            HideWorldLabels();
            foreach (var ap in FindObjectsByType<War1972AircraftPatrol>(FindObjectsSortMode.None)) ap.enabled = false;
            foreach (var ab in FindObjectsByType<ArtilleryBarrageSystem>(FindObjectsSortMode.None)) ab.enabled = false;

            for (int i = 0; i < totalFrames; i++)
            {
                if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
                {
                    GameManager.Instance.SetState(GameState.Playing);
                }
                RETURN72.UI.SalyGuideUI.Instance?.FinishAll();
                if (i % 30 == 0) HideWorldLabels();
                HideDangerRings();

                float t = totalFrames > 1 ? i / (float)(totalFrames - 1) : 0f;
                stepFn?.Invoke(t, i);

                yield return null;
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                frameTex.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
                frameTex.Apply(false);
                RenderTexture.active = prev;

                File.WriteAllBytes(Path.Combine(dir, $"f{i:00000}.jpg"), frameTex.EncodeToJPG(93));
            }

            Debug.Log($"[RETURN72 Trailer] Đã quay {code}: {totalFrames} khung hình.");
        }
    }
}
#endif
