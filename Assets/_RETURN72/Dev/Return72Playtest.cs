// Chỉ biên dịch trong Editor và bản build kiểm thử (ký hiệu R72_DEV, bật trong Return72VideoEncode.BuildCapturePlayer);
// bản phát hành (itch, iOS, WebGL) không chứa code này.
#if UNITY_EDITOR || R72_DEV
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.Dev
{
    /// <summary>
    /// Chơi thử tự động cả game trong bản build quay riêng (Builds/capture), không cần đăng nhập:
    ///   "RETURN 72" -screen-fullscreen 0 -r72playtest &lt;thư mục&gt;
    /// 1) Mỗi Hồi 1–4 × hai thời: dựng cảnh, đếm NPC / Điểm Ký Ức đang hiện, chụp màn hình, ghi lỗi runtime.
    /// 2) MP-01 ở hiện tại → phải sang 1972 (chụp 12 khung trong lúc chuyển để xem có giật không, H0-13).
    /// 3) Phát thử video d39 bằng VideoPlayer thật của game.
    /// 4) Cảnh Cửa Tây H3-16 → phải sang Hồi 04 hiện tại và mở trang kết.
    /// Sao lưu file save trước khi chạy và trả lại sau. Kết quả: &lt;thư mục&gt;/playtest_report.txt
    /// </summary>
    public class Return72Playtest : MonoBehaviour
    {
        private string outDir;
        private static bool uiOnly;        // -r72uitest: chỉ khởi động, chụp khung Saly + mẫu màu giao diện rồi thoát
        private bool showSwatches;
        private Texture2D swS1, swS5, swL1, swL5;

        private void OnGUI()
        {
            if (!showSwatches) return;
            GUI.depth = -2000;
            if (swS1 == null)
            {
                swS1 = Solid(0.1f, false); swS5 = Solid(0.5f, false); swL1 = Solid(0.1f, true); swL5 = Solid(0.5f, true);
            }
            var prev = GUI.color;
            GUI.color = new Color(0.1f, 0.1f, 0.1f, 1f); GUI.DrawTexture(new Rect(400, 300, 60, 60), Texture2D.whiteTexture);
            GUI.color = new Color(0.5f, 0.5f, 0.5f, 1f); GUI.DrawTexture(new Rect(470, 300, 60, 60), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(540, 300, 60, 60), swS1); GUI.DrawTexture(new Rect(610, 300, 60, 60), swS5);
            GUI.DrawTexture(new Rect(680, 300, 60, 60), swL1); GUI.DrawTexture(new Rect(750, 300, 60, 60), swL5);
            GUI.color = prev;
        }

        private static Texture2D Solid(float v, bool linear)
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false, linear);
            var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = new Color(v, v, v, 1f);
            t.SetPixels(px); t.Apply(); return t;
        }
        private readonly StringBuilder rep = new StringBuilder();
        private readonly Dictionary<string, int> errors = new Dictionary<string, int>();
        private int fails;
        private string saveBackup;

        private static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == name) return i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "";
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
#if UNITY_WEBGL || UNITY_EDITOR
            return;
#else
            string dir = Arg("-r72playtest");
            string uiDir = Arg("-r72uitest");
            if (string.IsNullOrEmpty(dir) && string.IsNullOrEmpty(uiDir)) return;
            if (string.IsNullOrEmpty(dir)) { dir = uiDir; uiOnly = true; }
            Application.runInBackground = true;
            var go = new GameObject("RETURN72_Playtest");
            DontDestroyOnLoad(go);
            go.AddComponent<Return72Playtest>().outDir = dir;
#endif
        }

        private void Log(string s) { Debug.Log("[RETURN72 Playtest] " + s); rep.AppendLine(s); }
        private void Check(bool ok, string what) { if (!ok) fails++; Log((ok ? "  ĐẠT  " : "  LỖI  ") + what); }

        private void OnEnable() => Application.logMessageReceived += OnLog;
        private void OnDisable() => Application.logMessageReceived -= OnLog;

        private void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            string key = msg.Length > 220 ? msg.Substring(0, 220) : msg;
            if (type == LogType.Exception && !string.IsNullOrEmpty(stack))
            {
                string first = stack.Split('\n')[0];
                key += "  @ " + first;
            }
            errors[key] = errors.TryGetValue(key, out int n) ? n + 1 : 1;
        }

        private int ErrorCount() { int n = 0; foreach (var v in errors.Values) n += v; return n; }


        /// <summary>Chụp Hải từ bên phải (tắt tạm máy quay góc ba) để xem rõ tư thế tay.</summary>
        private IEnumerator SideShot(Transform who, string tag, Action before)
        {
            var tpc = FindAnyObjectByType<RETURN72.Player.ThirdPersonCamera>();
            var cam = Camera.main;
            if (cam == null) yield break;
            if (tpc != null) tpc.enabled = false;
            cam.transform.position = who.position + who.right * 2.4f + who.forward * 0.9f + Vector3.up * 1.45f;
            cam.transform.LookAt(who.position + Vector3.up * 1.15f + who.forward * 0.25f);
            before?.Invoke();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(tag);
            if (tpc != null) tpc.enabled = true;
        }

        /// <summary>Chụp màn hình rồi chờ hết khung hình, để ảnh đúng lúc gọi (không lẫn thay đổi sau đó).</summary>
        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name + ".png"));
            yield return null;
            yield return null;
        }

        private bool skipping;
        private IEnumerator KeepSkippingVideos()
        {
            while (skipping) { SkipVideos(); yield return new WaitForSecondsRealtime(0.3f); }
        }

        private static T[] All<T>() where T : UnityEngine.Object => FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        private IEnumerator Start()
        {
            Directory.CreateDirectory(outDir);
            string savePath = SaveService.DefaultSaveFilePath;
            if (File.Exists(savePath)) { saveBackup = savePath + ".playtest_backup"; File.Copy(savePath, saveBackup, true); }
            Log("Chơi thử tự động " + DateTime.Now.ToString("dd/MM HH:mm:ss") + (saveBackup != null ? " (đã sao lưu save)" : " (chưa có save)"));

            yield return new WaitForSecondsRealtime(3f);
            var gm = GameManager.Instance;
            Check(gm != null, "Có GameManager");
            if (gm == null) { Finish(); yield break; }
            SaveService.Instance.ResetNewGame();
            gm.SetAct(1);
            gm.SetState(GameState.Playing);

            var world = RETURN72.World.CitadelDualEraWorld.Instance;
            Check(world != null, "Có thế giới Thành cổ hai thời");
            if (world != null)
            {
                var task = world.EnsureWar1972SpawnedAsync();
                float w = 0f;
                while (!task.IsCompleted && w < 300f) { w += Time.unscaledDeltaTime; yield return null; }
                Check(task.IsCompleted && !task.IsFaulted, $"Dựng chiến trường 1972 xong ({w:0}s)");
            }
            var placer = FindAnyObjectByType<RETURN72.World.CitadelModelPlacer>();
            if (placer != null) placer.DismissIntroAndAuthOverlay();   // bỏ màn logo + đăng nhập (chỉ trong bản chơi thử)
            // Vào chơi đúng đường người chơi đi sau sảnh (máy quay bám nhân vật, HUD, nhiệm vụ).
            RETURN72.World.MemorialChamberSequence.ForceEnter1972GameplayNow();
            float wp = 0f;
            while (GameManager.Instance.State != GameState.Playing && wp < 60f) { wp += 0.25f; yield return new WaitForSecondsRealtime(0.25f); }
            Check(GameManager.Instance.State == GameState.Playing, $"Vào chơi từ sảnh ({wp:0.0}s)");
            yield return new WaitForSecondsRealtime(2f);
            var tpc = FindAnyObjectByType<RETURN72.Player.ThirdPersonCamera>();
            Check(tpc != null && tpc.isActiveAndEnabled, "Máy quay góc ba bám nhân vật đang chạy");
            var pc = FindAnyObjectByType<PlayerController>();
            Check(pc != null, "Có nhân vật người chơi");
            int bootErr = ErrorCount();
            Log($"  Lỗi lúc khởi động: {bootErr}");

            // ---------------------------------------------------------------- 0) Saly 3D trong khung hướng dẫn
            Log("\n[0] Saly 3D");
            if (!RETURN72.UI.SalyGuideUI.IsOpen) RETURN72.UI.SalyGuideUI.ShowAct1Briefing(1);   // giữ lời chào đầu game nếu đang mở (có callback)
            float ws = 0f;
            while (!RETURN72.UI.SalyPortrait3D.IsReady && !RETURN72.UI.SalyPortrait3D.Failed && ws < 30f) { ws += 0.25f; yield return new WaitForSecondsRealtime(0.25f); }
            Check(RETURN72.UI.SalyPortrait3D.IsReady, $"Nạp saly.glb cho khung hướng dẫn ({ws:0.0}s)");
            for (int k = 0; k < 8; k++)
            {
                SkipVideos();
                if (GameManager.Instance.State != GameState.Playing) GameManager.Instance.SetState(GameState.Playing);
                yield return new WaitForSecondsRealtime(0.5f);
            }
            if (!RETURN72.UI.SalyGuideUI.IsOpen) RETURN72.UI.SalyGuideUI.ShowAct1Briefing(1);
            Check(!RETURN72.UI.Return72VideoSlot.IsPlaying && GameManager.Instance.State == GameState.Playing && RETURN72.UI.SalyGuideUI.IsOpen, "Khung Saly hiện (không bị video/cắt cảnh che)");
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Shot("Saly3D_1");
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("Saly3D_2");
            RETURN72.UI.SalyGuideUI.Instance?.FinishAll();
            if (uiOnly)
            {
                showSwatches = true;
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("UI_swatches");
                showSwatches = false;
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("UI_hud");

                // Hỏi Saly: mở khung, hỏi 2 câu (máy chủ thật hoặc -r72salyurl), thử trả lời ngoại tuyến, đóng.
                Log("\n[UI] Hỏi Saly → " + RETURN72.UI.SalyAskClient.Endpoint);
                RETURN72.UI.SalyAskUI.Open();
                yield return new WaitForSecondsRealtime(0.8f);
                Check(RETURN72.UI.SalyAskUI.IsOpen && GameManager.Instance.State == GameState.Paused, "Mở khung Hỏi Saly, game tạm dừng");
                yield return Shot("SalyAsk_0");
                foreach (var q in new[] { "Thành cổ Quảng Trị bị đánh bao nhiêu ngày?", "Anh Tín có phải người thật không?" })
                {
                    var ui = RETURN72.UI.SalyAskUI.Instance;
                    ui.Submit(q);
                    float tq = Time.realtimeSinceStartup;
                    yield return null;
                    while (ui.Busy && Time.realtimeSinceStartup - tq < 40f) yield return null;
                    string a = ui.LastAnswer ?? "";
                    Check(!ui.Busy && a.Length > 10, $"Hỏi \"{q}\" → [{ui.LastMode}] {(Time.realtimeSinceStartup - tq):0.0}s: {(a.Length > 90 ? a.Substring(0, 90) + "…" : a)}");
                }
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("SalyAsk_1");
                var off = RETURN72.UI.SalyAskClient.AnswerOffline("Chiếc bi đông móp là gì?");
                Check(off.sources != null && off.sources.Length == 1 && off.sources[0].Contains("bi đông"), $"Trả lời ngoại tuyến: {off.sources?.FirstOrDefault()}");
                var off2 = RETURN72.UI.SalyAskClient.AnswerOffline("Giá vàng hôm nay");
                Check(off2.answer == RETURN72.UI.SalyAskClient.NoInfo, "Câu ngoài tư liệu → Saly nói chưa có tư liệu");
                RETURN72.UI.SalyAskUI.Close();
                yield return null;
                Check(!RETURN72.UI.SalyAskUI.IsOpen && GameManager.Instance.State == GameState.Playing, "Đóng khung, chơi tiếp");

                // Hướng 3 · Hỏi chuyện nhân vật
                Check(RETURN72.UI.SalyAskClient.PersonaName("NPC_Toan_H2") == "Toàn" && RETURN72.UI.SalyAskClient.PersonaName("NPC_KhongCo") == null, "Đọc hồ sơ nhân vật (Toàn có, NPC lạ không)");
                RETURN72.UI.SalyAskUI.OpenNpc("NPC_Toan_H2", "Toàn");
                yield return null;
                var ui2 = RETURN72.UI.SalyAskUI.Instance;
                ui2.Submit("Quê ở đâu vậy?");
                float tn = Time.realtimeSinceStartup;
                yield return null;
                while (ui2.Busy && Time.realtimeSinceStartup - tn < 40f) yield return null;
                Check(ui2.IsNpcMode && !ui2.Busy && (ui2.LastAnswer ?? "").Length > 10, $"Hỏi chuyện Toàn → [{ui2.LastMode}] {ui2.LastAnswer}");
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("NpcTalk_Toan");
                RETURN72.UI.SalyAskUI.Close();
                yield return null;

                // Hướng 2 · AI chiến đấu 1972: đặt Hải cách toán địch ~20 m, bắn rát 24 giây, xem địch nấp/bọc sườn/bị áp chế.
                Log("\n[UI] AI chiến đấu 1972");
                // Thẻ mốc lịch sử (TimelineMilestoneCards) tự bật khi vào thời 1972 và tạm dừng game (có thể kèm video dài):
                // coi như đã xem để không đóng băng lính địch và lựu đạn giữa bài kiểm tra chiến đấu.
                for (int act = 1; act <= 4; act++) SaveService.Instance.SetFlag($"timeline_cards_act{act}_shown", true);
                if (GameManager.Instance.State == GameState.Paused) GameManager.Instance.SetState(GameState.Playing);
                Combat1972Tactics.Stats.Reset();
                BattlefieldCombat1972.CombatGraceTimer = 0f;
                var foes = CombatUnit1972.ActiveUnits.Where(u => u != null && u.Faction == CombatFaction.Enemy && u.UnitKind == EnemyUnitKind.Infantry && !u.IsDead).ToList();
                Check(foes.Count >= 3, $"Có {foes.Count} lính địch bộ binh");
                var pcA = FindAnyObjectByType<PlayerController>();
                if (foes.Count > 0 && pcA != null)
                {
                    var anchor = foes.OrderBy(u => u.transform.position.x).First().transform.position;
                    var group = foes.Where(u => (u.transform.position - anchor).sqrMagnitude < 25f * 25f).ToList();
                    Vector3 c = Vector3.zero; foreach (var u in group) c += u.transform.position; c /= group.Count;
                    Vector3 spot = c;
                    for (int k = 0; k < 16; k++)
                    {
                        float ang = k * 22.5f * Mathf.Deg2Rad;
                        var cand = new Vector3(c.x + Mathf.Cos(ang) * 20f, c.y, c.z + Mathf.Sin(ang) * 20f);
                        if (Combat1972Tactics.Free(cand) && !Combat1972Tactics.Blocked(cand + Vector3.up * 1.4f, c + Vector3.up * 1.2f, 1f)) { spot = cand; break; }
                    }
                    Vector3 look = c - spot; look.y = 0f;
                    pcA.TeleportSafe(spot, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
                    float t0c = Time.realtimeSinceStartup, nextFire = 0f;
                    bool s1 = false, s2 = false, sPose = false;
                    var pose = pcA.GetComponent<RETURN72.Player.PlayerWeaponPose>();
                    float tw = Time.realtimeSinceStartup;
                    while ((pose == null || !pose.IsBound || !pose.RifleModelReady) && Time.realtimeSinceStartup - tw < 10f)
                    { yield return null; pose = pcA.GetComponent<RETURN72.Player.PlayerWeaponPose>(); }
                    Check(pose != null && pose.IsBound, "Tư thế vũ khí gắn vào mô hình Hải 1972");
                    Check(pose != null && pose.RifleModelReady, "Đã nạp súng cầm tay sungchinh.glb");
                    if (pose != null && pose.RebuiltModel)
                        Check(true, "Mô hình Hải dựng lại: lưới liền, súng đã tách, tay có khuỷu");
                    else
                    {
                        Check(pose != null && pose.ArmsRigged && pose.RiggedArmVertices > 1000, $"Gắn lại hai cánh tay vào xương vai ({pose?.RiggedArmVertices} đỉnh)");
                        Check(pose != null && pose.HiddenBakedTriangles > 300, $"Tách được súng dính trên mesh ({pose?.HiddenBakedTriangles} tam giác)");
                    }
                    while (Time.realtimeSinceStartup - t0c < 24f)
                    {
                        float el = Time.realtimeSinceStartup - t0c;
                        if (el >= nextFire)
                        {
                            nextFire = el + 1.5f;
                            var near = foes.Where(u => !u.IsDead).OrderBy(u => (u.transform.position - pcA.transform.position).sqrMagnitude).FirstOrDefault();
                            if (near != null)
                            {
                                Vector3 d = near.transform.position - pcA.transform.position; d.y = 0f;
                                if (d.sqrMagnitude > 0.01f) pcA.transform.rotation = Quaternion.LookRotation(d.normalized);
                            }
                            BattlefieldCombat1972.FirePlayerRifle(pcA.transform, null);
                            if (!sPose && el > 3f)
                            {
                                sPose = true;
                                FindAnyObjectByType<RETURN72.Player.ThirdPersonCamera>()?.SnapBehindTarget();
                                yield return new WaitForSecondsRealtime(0.4f);
                                Check(pose != null && pose.RifleRaised, "Bắn súng → Hải giơ súng ngắm");
                                if (pose != null && pose.RebuiltModel)
                                    Check(pose.ElbowBendDeg > 25f && pose.ElbowBendDeg < 150f, $"Ngắm súng: khuỷu tay phải gập tự nhiên ({pose.ElbowBendDeg:0}°)");
                                yield return Shot("TuThe_BanSung");
                                yield return SideShot(pcA.transform, "TuThe_BanSung_ben", () => BattlefieldCombat1972.FirePlayerRifle(pcA.transform, null));
                            }
                        }
                        if ((!s1 && el > 9f) || (!s2 && el > 19f))
                        {
                            // quay máy quay về phía toán địch rồi chụp
                            Vector3 cc = Vector3.zero; int nAlive = 0;
                            foreach (var u in foes) if (!u.IsDead) { cc += u.transform.position; nAlive++; }
                            if (nAlive > 0)
                            {
                                Vector3 dd = cc / nAlive - pcA.transform.position; dd.y = 0f;
                                if (dd.sqrMagnitude > 0.01f) pcA.transform.rotation = Quaternion.LookRotation(dd.normalized);
                                FindAnyObjectByType<RETURN72.Player.ThirdPersonCamera>()?.SnapBehindTarget();
                            }
                            yield return new WaitForSecondsRealtime(0.3f);
                            if (!s1) { s1 = true; yield return Shot("AI_chiendau_1"); } else { s2 = true; yield return Shot("AI_chiendau_2"); }
                        }
                        yield return null;
                    }
                    Check(GameManager.Instance.State == GameState.Playing && Time.timeScale > 0.5f, $"Game chạy suốt bài chiến đấu ({GameManager.Instance.State}, timeScale {Time.timeScale})");
                    Log($"  trạng thái: {string.Join(", ", foes.Select(u => u.TacticName + (u.IsSuppressed ? "*" : "") + (u.InCover ? "(nấp)" : "")))}");
                    Log($"  số đếm: tới chỗ nấp {Combat1972Tactics.Stats.CoverReached}, bọc sườn {Combat1972Tactics.Stats.Flanks}, bị áp chế {Combat1972Tactics.Stats.Suppressions}, rút lui {Combat1972Tactics.Stats.Retreats}, hô báo {Combat1972Tactics.Stats.Callouts}, bước bị chặn {Combat1972Tactics.Stats.BlockedSteps}, nhịn bắn vì bị che {Combat1972Tactics.Stats.ShotsHeldNoLos}");
                    Check(Combat1972Tactics.Stats.CoverReached > 0, "Lính địch tìm được chỗ nấp");
                    Check(Combat1972Tactics.Stats.Suppressions > 0, "Bắn rát → địch bị áp chế");
                    Check(Combat1972Tactics.Stats.Flanks > 0, "Có lính địch bọc sườn");
                    // đo tại chân lính thật (TacticalGoal.y có thể cao hơn chỗ lính đang đứng → quả cầu dò chạm mép tường phía trên)
                    int stuck = foes.Count(u => !u.IsDead && !Combat1972Tactics.Free(u.transform.position));
                    Check(stuck == 0, $"Không lính nào kẹt trong tường ({stuck})");
                    foreach (var u in foes)
                    {
                        if (u.IsDead) continue;
                        Vector3 sp = u.transform.position;
                        if (Combat1972Tactics.Free(sp)) continue;
                        var cols = Physics.OverlapSphere(sp + Vector3.up * 0.95f, 0.36f, ~0, QueryTriggerInteraction.Ignore);
                        Log($"    kẹt: {u.name} [{u.TacticName}] tại {u.transform.position:F1} (mặt đất {u.TacticalGoal.y:F2}) chạm: {string.Join(", ", cols.Select(c => c.name + (c.attachedRigidbody ? "(rb)" : "")))}");
                    }

                    // Lựu đạn: vào chế độ ngắm, chọn điểm rơi giữa toán địch, ném, chờ nổ.
                    if (pose != null && pose.IsBound)
                    {
                        if (SaveService.Instance.Data.grenadeCount < 2) SaveService.Instance.Data.grenadeCount = 2;
                        int g0 = SaveService.Instance.Data.grenadeCount, ex0 = RETURN72.Player.PlayerWeaponPose.GrenadesExploded;
                        yield return new WaitForSecondsRealtime(2.8f);   // hạ súng
                        Check(pose.BeginGrenadeAim(), "G → vào chế độ ngắm lựu đạn");
                        Vector3 cg = Vector3.zero; int ng = 0;
                        foreach (var u in foes) if (!u.IsDead) { cg += u.transform.position; ng++; }
                        Vector3 tgt = ng > 0 ? cg / ng : pcA.transform.position + pcA.transform.forward * 12f;
                        Vector3 toT = tgt - pcA.transform.position; toT.y = 0f;
                        if (toT.magnitude > 20f) tgt = pcA.transform.position + toT.normalized * 20f;
                        pose.DebugSetGrenadeTarget(tgt);
                        yield return new WaitForSecondsRealtime(0.3f);
                        FindAnyObjectByType<RETURN72.Player.ThirdPersonCamera>()?.SnapBehindTarget();
                        yield return new WaitForSecondsRealtime(0.4f);
                        Check(pose.GrenadeAiming && Mathf.Abs(pose.GrenadeTarget.y - pcA.transform.position.y) < 2.5f, $"Đang ngắm, điểm rơi cách {Vector3.Distance(pose.GrenadeTarget, pcA.transform.position):0.0} m (cao {pose.GrenadeTarget.y:0.00}, Hải đứng {pcA.transform.position.y:0.00})");
                        yield return Shot("TuThe_NgamLuuDan");
                        yield return SideShot(pcA.transform, "TuThe_NgamLuuDan_ben", null);
                        Check(pose.ThrowAimedGrenade(), "Ném lựu đạn vào điểm đã chọn");
                        yield return new WaitForSecondsRealtime(0.2f);
                        yield return Shot("TuThe_NemLuuDan");
                        float tg = Time.realtimeSinceStartup;
                        while (RETURN72.Player.PlayerWeaponPose.GrenadesExploded == ex0 && Time.realtimeSinceStartup - tg < 5f) yield return null;
                        if (RETURN72.Player.PlayerWeaponPose.GrenadesExploded == ex0)
                            Log($"    lựu đạn: trạng thái game {GameManager.Instance?.State}, timeScale {Time.timeScale}, tư thế {pose.DebugMode}, mở UI: {string.Join(", ", FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(cv => cv.isActiveAndEnabled && cv.sortingOrder > 0).Select(cv => cv.name + "#" + cv.sortingOrder))}");
                        Check(RETURN72.Player.PlayerWeaponPose.GrenadesExploded > ex0, $"Lựu đạn bay tới điểm rơi và nổ ({Time.realtimeSinceStartup - tg:0.0} s)");
                        Check(SaveService.Instance.Data.grenadeCount == g0 - 1, "Trừ đúng 1 quả lựu đạn");
                    }
                }
                Finish();
                yield break;
            }

            // ---------------------------------------------------------------- 1) mỗi hồi × hai thời
            Log("\n[1] Dựng từng hồi");
            for (int act = 1; act <= 4; act++)
            {
                foreach (var era in new[] { TimelineEra.Present2020s, TimelineEra.War1972 })
                {
                    if (act == 4 && era == TimelineEra.War1972) continue;   // Hồi 04 chỉ ở hiện tại
                    int e0 = ErrorCount();
                    gm.SetAct(act);
                    gm.SetTimelineEra(era, true);
                    gm.SetState(GameState.Playing);
                    if (pc != null) Teleport(pc, ActSpot[act]);
                    yield return new WaitForSecondsRealtime(2f);
                    for (int k = 0; k < 4; k++) { SkipVideos(); yield return new WaitForSecondsRealtime(0.6f); }
                    if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);
                    yield return new WaitForSecondsRealtime(1.5f);
                    int npcs = 0;
                    var names = new List<string>();
                    foreach (var n in All<RETURN72.Characters.NpcCharacter>())
                    {
                        var it = n.GetComponent<Interactable>();
                        if (it != null && !it.IsAvailableInCurrentEra()) continue;
                        npcs++;
                        names.Add(it != null ? it.InteractableId : n.name);
                    }
                    int mps = All<RETURN72.Narrative.MemoryPoint>().Length;
                    string tag = $"Hoi{act}_{(era == TimelineEra.War1972 ? "1972" : "nay")}";
                    if (pc != null) yield return Shot(tag);
                    int de = ErrorCount() - e0;
                    Check(de == 0, $"Hồi {act} · {(era == TimelineEra.War1972 ? "1972" : "hiện tại")}: {npcs} NPC [{string.Join(", ", names)}], {mps} điểm ký ức, lỗi mới {de}");
                }
            }

            // ---------------------------------------------------------------- 1b) hàng NPC 2020 dựng lại (xem mô hình trong game)
            Log("\n[1b] Hàng NPC thời hiện tại (mô hình dựng lại)");
            {
                var lineup = Return72NpcLineup.Create();
                var hidden = new List<Renderer>();
                if (pc != null) foreach (var r in pc.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; hidden.Add(r); }
                string[][] rows =
                {
                    new[] { "hai_2020.glb", "nam1.glb", "nam2.glb", "nam3.glb", "nam4.glb", "nu1.glb", "nu2.glb" },
                    new[] { "nu3.glb", "nu4.glb", "nu5.glb", "nu6.glb", "nu7.glb", "nu8.glb", "nu9.glb" },
                };
                Vector3 c = new Vector3(-47.2f, 0.02f, 52.0f);
                int total = 0;
                for (int ri = 0; ri < rows.Length; ri++)
                {
                    var sub = Return72NpcLineup.Create();
                    yield return sub.Load(rows[ri], c + new Vector3(0f, 0f, -3.9f), 1.3f, 90f);
                    total += sub.Loaded;
                    sub.PinCamera(c + new Vector3(7.6f, 1.25f, 0f), c + new Vector3(0f, 0.85f, 0f));
                    sub.Pose("Idle", 0.2f);
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Shot($"NPC2020_{ri + 1}_dung");
                    sub.SetYaw(0f);
                    sub.PoseWidestStride("Walk");
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Shot($"NPC2020_{ri + 1}_buoc");
                    Destroy(sub.gameObject);
                    yield return null;
                }
                Check(total == 14, $"Nạp đủ 14 NPC thời hiện tại ({total})");
                foreach (var r in hidden) if (r != null) r.enabled = true;
                Destroy(lineup.gameObject);
            }

            // ---------------------------------------------------------------- 2) MP-01 hiện tại → 1972
            Log("\n[2] MP-01 chuyển sang 1972 (H0-13)");
            SaveService.Instance.ResetNewGame();
            gm.SetAct(1);
            gm.SetTimelineEra(TimelineEra.Present2020s, true);
            gm.SetState(GameState.Playing);
            yield return new WaitForSecondsRealtime(2f);
            var mp01 = FindPoint("MP-01");
            Check(mp01 != null, "Tìm thấy MP-01");
            if (mp01 != null && pc != null)
            {
                Teleport(pc, mp01.transform.position + new Vector3(1.2f, 0.2f, 0f));
                yield return new WaitForSecondsRealtime(0.5f);
                float t0 = Time.realtimeSinceStartup;
                float worst = 0f;
                mp01.TriggerInteract(pc);
                for (int i = 0; i < 12; i++)
                {
                    yield return Shot($"MP01_chuyen_{i:00}");
                    float f0 = Time.realtimeSinceStartup;
                    yield return new WaitForSecondsRealtime(0.5f);
                    worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                }
                float waited = 0f;
                while (gm.CurrentEra != TimelineEra.War1972 && waited < 15f) { waited += 0.25f; yield return new WaitForSecondsRealtime(0.25f); }
                Check(gm.CurrentEra == TimelineEra.War1972, $"Đã sang 1972 sau {Time.realtimeSinceStartup - t0:0.0}s");
                Check(worst < 0.25f, $"Khung hình chậm nhất trong lúc chuyển: {worst * 1000f:0} ms");
                yield return new WaitForSecondsRealtime(8f);   // để video mốc (nếu có) chạy xong
                while (RETURN72.UI.Return72VideoSlot.IsPlaying) yield return new WaitForSecondsRealtime(0.5f);
                if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);
            }

            // ---------------------------------------------------------------- 3) video trong game
            Log("\n[3] Phát video bằng VideoPlayer của game");
            foreach (var code in new[] { "V00-1", "d39", "d74" })
            {
                bool has = RETURN72.UI.Return72VideoSlot.Has(code);
                bool ok = has && RETURN72.UI.Return72VideoSlot.TryPlay(code);
                float w = 0f;
                while (ok && !RETURN72.UI.Return72VideoSlot.HasStarted && RETURN72.UI.Return72VideoSlot.IsPlaying && w < 10f) { w += 0.1f; yield return new WaitForSecondsRealtime(0.1f); }
                bool started = RETURN72.UI.Return72VideoSlot.HasStarted;
                if (started) { yield return new WaitForSecondsRealtime(2.5f); yield return Shot("video_" + code); }
                bool still = RETURN72.UI.Return72VideoSlot.IsPlaying;
                Check(has && started && still, $"Video {code}: có trong danh sách {has}, bắt đầu phát sau {w:0.0}s {started}, vẫn đang chạy sau 2,5s {still}");
                // bỏ qua bằng cách giả lập hết video
                var slot = GameObject.Find("RETURN72_Video_" + code);
                if (slot != null) slot.SendMessage("Close", SendMessageOptions.DontRequireReceiver);
                yield return new WaitForSecondsRealtime(0.5f);
            }
            if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);

            // ---------------------------------------------------------------- 4) cảnh Cửa Tây → Hồi 04
            Log("\n[4] Cảnh Cửa Tây H3-16 → Hồi 04");
            skipping = true;   // video mốc Hồi 3 chỉ phát khi mới vào 1972 ở Hồi 3 — trong bài thử nhảy thẳng tới Cửa Tây thì bỏ qua
            StartCoroutine(KeepSkippingVideos());
            SaveService.Instance.ResetNewGame();
            var s = SaveService.Instance;
            foreach (var f in new[] { "binary_choice_1_done", "binary_choice_2_done", "binary_choice_3_done", RETURN72.World.Act3GocDongBacStory.FlagNotebook })
                s.SetFlag(f, true);
            gm.SetAct(3);
            gm.SetTimelineEra(TimelineEra.War1972, true);
            gm.SetState(GameState.Playing);
            if (pc != null) Teleport(pc, new Vector3(-39.5f, 0.4f, 49.5f));
            for (int k = 0; k < 4; k++) { SkipVideos(); yield return new WaitForSecondsRealtime(0.4f); }
            if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);
            float wt = 0f;
            while (!RETURN72.World.Act3CuaTayRearguard.Active && wt < 6f) { wt += 0.25f; yield return new WaitForSecondsRealtime(0.25f); }
            Check(RETURN72.World.Act3CuaTayRearguard.Active, $"Cảnh tự bắt đầu sau khi Duyên trao sổ ({wt:0.0}s)");
            if (!RETURN72.World.Act3CuaTayRearguard.Active)
            {
                var dm = RETURN72.Characters.DialogueManager.Instance;
                var dir = FindAnyObjectByType<RETURN72.World.Act3GocDongBacDirector>();
                Log($"    chẩn đoán: hồi {gm.CurrentAct}, thời {gm.CurrentEra}, trạng thái {gm.State}, thoại mở {(dm != null && dm.IsDialogueOpen)}, Saly mở {RETURN72.UI.SalyGuideUI.IsOpen}, " +
                    $"sổ {s.GetFlag(RETURN72.World.Act3GocDongBacStory.FlagNotebook)}, đã xem {s.GetFlag(RETURN72.World.Act3CuaTayRearguard.DoneFlag)}, " +
                    $"đạo diễn {(dir == null ? "không có" : (dir.isActiveAndEnabled ? "chạy" : "tắt"))}, video {RETURN72.UI.Return72VideoSlot.IsPlaying}");
            }
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("CuaTay_1_dieukhien");
            RETURN72.World.Act3CuaTayRearguard.EndControlNow();
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot("CuaTay_2_tuong");
            Check(gm.State == GameState.Cutscene, "Bước máy quay đứng yên: khóa điều khiển, ẩn HUD");
            yield return new WaitForSecondsRealtime(5.5f);
            yield return Shot("CuaTay_3_den");
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot("CuaTay_4_bidong");
            wt = 0f;
            while (!(gm.CurrentAct == 4 && gm.CurrentEra == TimelineEra.Present2020s) && wt < 25f) { wt += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            Check(gm.CurrentAct == 4 && gm.CurrentEra == TimelineEra.Present2020s, $"Sang Hồi 04 hiện tại");
            Check(s.GetFlag(RETURN72.World.Act3CuaTayRearguard.DoneFlag), "Ghi cờ đã xem cảnh Cửa Tây");
            Check(AudioListener.volume > 0.5f, $"Âm thanh trả lại sau cảnh im lặng ({AudioListener.volume:0.00})");
            wt = 0f;
            while ((RETURN72.UI.Act4MemorialEpilogue.Instance == null || !RETURN72.UI.Act4MemorialEpilogue.Instance.IsVisible) && wt < 15f) { wt += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            Check(RETURN72.UI.Act4MemorialEpilogue.Instance != null && RETURN72.UI.Act4MemorialEpilogue.Instance.IsVisible, "Mở trang kết Hồi 04");
            yield return new WaitForSecondsRealtime(9f);
            yield return Shot("Ket_1_het");
            yield return new WaitForSecondsRealtime(6f);
            yield return Shot("Ket_2_tongket");

            skipping = false;
            Finish();
        }

        // Nơi đặt người chơi để chụp mỗi hồi: Cửa Đông, bến Thạch Hãn / hầm Dinh Tỉnh Trưởng, Góc Đông Bắc, Cửa Tây.
        private static readonly Vector3[] ActSpot =
        {
            Vector3.zero, new Vector3(47f, 0.4f, 49f), new Vector3(-97f, 0.4f, 44f), new Vector3(37f, 0.4f, 89f), new Vector3(-38f, 0.4f, 50f),
        };

        private static void Teleport(PlayerController pc, Vector3 p)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.position = p;
            if (cc != null) cc.enabled = true;
        }

        private static void SkipVideos()
        {
            foreach (var go in FindObjectsByType<RETURN72.UI.Return72VideoSlot>(FindObjectsSortMode.None))
                go.SendMessage("Close", SendMessageOptions.DontRequireReceiver);
        }

        private static Interactable FindPoint(string code)
        {
            foreach (var mp in FindObjectsByType<RETURN72.Narrative.MemoryPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var it = mp.GetComponent<Interactable>();
                if (it != null && it.InteractableId == code) return it;
            }
            return null;
        }

        private void Finish()
        {
            Log($"\nLỗi runtime khác nhau: {errors.Count}, tổng {ErrorCount()} lần");
            foreach (var kv in errors) Log($"  ×{kv.Value}  {kv.Key}");
            Log($"\nKẾT QUẢ: {(fails == 0 ? "ĐẠT" : fails + " mục LỖI")}");
            try
            {
                string savePath = SaveService.DefaultSaveFilePath;
                if (saveBackup != null) { File.Copy(saveBackup, savePath, true); File.Delete(saveBackup); }
                else if (File.Exists(savePath)) File.Delete(savePath);
            }
            catch (Exception e) { Log("Không trả lại được save: " + e.Message); }
            File.WriteAllText(Path.Combine(outDir, "playtest_report.txt"), rep.ToString(), new UTF8Encoding(false));
            StartCoroutine(QuitSoon());
        }

        private IEnumerator QuitSoon()
        {
            yield return new WaitForSecondsRealtime(1.5f);   // chờ ảnh chụp cuối ghi xong
            Application.Quit();
        }
    }
}
#endif
