using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using RETURN72.Auth;
using RETURN72.Characters;
using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Narrative;
using RETURN72.Player;
using RETURN72.UI;
using RETURN72.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// 1. Tự động khởi tạo AnimatorController (AC_Player_Hai.controller) và ScriptableObject dữ liệu chuẩn.
    /// 2. Dọn các bản sao mesh _SpawnedModels lưu thừa trong scene để giảm mạnh dung lượng Data/ từ ~1,4 GB xuống gọn nhẹ.
    /// 3. Thực thi kiểm thử thực tế trong Play Mode (8 điểm nhìn + FPS, luồng Intro -> Đăng nhập -> Hầm vòm -> 1972,
    ///    vòng lặp Nhặt Bi đông A3 -> Hội thoại 2 nhánh -> Lưu/Thoát/Nạp lại) và Build iOS tự động.
    /// </summary>
    [InitializeOnLoad]
    public static class Return72AssetAndVerificationSuite
    {
        private const string AnimDir = "Assets/Resources/RETURN72Animations";
        private const string DataDir = "Assets/Resources/RETURN72Data";
        private const string MainScenePath = "Assets/_RETURN72/Scenes/GB_Walls_Prototype.unity";
        private static string CmdFilePath => Path.Combine(Directory.GetCurrentDirectory(), "Logs", "editor_cmd.txt");
        private static string StatusFilePath => Path.Combine(Directory.GetCurrentDirectory(), "Logs", "editor_cmd_status.txt");
        private static double nextPollTime;

        static Return72AssetAndVerificationSuite()
        {
            EditorApplication.update += PollExternalCommand;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
                {
                    EnsureAnimatorAndScriptableAssets(silent: true);
                }
            };
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                string nextChain = SessionState.GetString("RETURN72_NextTestPhase", "");
                if (nextChain == "RUN_NORMAL_FLOW")
                {
                    SessionState.SetString("RETURN72_NextTestPhase", "");
                    EditorApplication.delayCall += () =>
                    {
                        SessionState.SetBool(CitadelCheckMode.SessionKey, false);
                        SessionState.SetBool("RETURN72_AutoRunNormalAndMissionFlow", true);
                        EditorApplication.EnterPlaymode();
                    };
                }
                else if (nextChain == "DONE_8VIEWS_THEN_IOS")
                {
                    SessionState.SetString("RETURN72_NextTestPhase", "");
                    SessionState.SetBool("RETURN72_KeepPlayerLoopTicking", false);
                    SessionState.SetBool(CitadelCheckMode.SessionKey, false);
                    EditorApplication.delayCall += () =>
                    {
                        if (File.Exists(SaveService.DefaultSaveFilePath)) File.Delete(SaveService.DefaultSaveFilePath);
                        File.WriteAllText(StatusFilePath, "RUNNING_IOS_BUILD");
                        CleanBakedSpawnedModelsInMainScene();
                        BuildResult res = Return72iOSBuild.RunBuild(headless: true);
                        File.WriteAllText(StatusFilePath, $"IOS_BUILD_{res} {DateTime.UtcNow:o}");
                    };
                }
                else if (nextChain == "DONE_ALL_PLAYMODE")
                {
                    SessionState.SetString("RETURN72_NextTestPhase", "");
                    SessionState.SetBool("RETURN72_KeepPlayerLoopTicking", false);
                    File.WriteAllText(StatusFilePath, "PLAYMODE_ALL_DONE " + DateTime.UtcNow.ToString("o"));
                }
            }
        }

        private static void PollExternalCommand()
        {
            if (EditorApplication.isPlaying &&
                (SessionState.GetBool("RETURN72_KeepPlayerLoopTicking", false) || File.Exists(StatusFilePath)))
            {
                EditorApplication.QueuePlayerLoopUpdate();
            }

            if (EditorApplication.timeSinceStartup < nextPollTime) return;
            nextPollTime = EditorApplication.timeSinceStartup + 0.75;

            if (EditorApplication.isCompiling) return;
            if (!File.Exists(CmdFilePath)) return;

            string peekCmd = File.ReadAllText(CmdFilePath).Trim();
            if (peekCmd == "STOP_PLAYMODE" && EditorApplication.isPlaying)
            {
                File.Delete(CmdFilePath);
                EditorApplication.isPlaying = false;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string cmd = peekCmd;
            File.Delete(CmdFilePath);
            if (string.IsNullOrEmpty(cmd)) return;

            Debug.Log($"[RETURN72 EditorCmd] Nhận lệnh: {cmd}");
            if (cmd == "REFRESH_ASSETS")
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                File.WriteAllText(StatusFilePath, "REFRESHED " + DateTime.UtcNow.ToString("o"));
                return;
            }
            if (cmd == "CLEAN_SCENE_AND_VERIFY_PLAYMODE")
            {
                File.WriteAllText(StatusFilePath, "RUNNING_PLAYMODE");
                SessionState.SetBool("RETURN72_KeepPlayerLoopTicking", true);
                EnsureAnimatorAndScriptableAssets(silent: false);
                CleanBakedSpawnedModelsInMainScene();
                RunAutomatedVerticalSliceTest();

                SessionState.SetString("RETURN72_NextTestPhase", "RUN_NORMAL_FLOW");
                SessionState.SetBool(CitadelCheckMode.SessionKey, true);
                SessionState.SetBool("RETURN72_AutoCapture8Views", true);
                EditorApplication.EnterPlaymode();
            }
            else if (cmd == "VERIFY_1972_FLOW_ONLY")
            {
                File.WriteAllText(StatusFilePath, "RUNNING_1972_FLOW");
                CleanBakedSpawnedModelsInMainScene();
                if (File.Exists(SaveService.DefaultSaveFilePath)) File.Delete(SaveService.DefaultSaveFilePath);
                SessionState.SetBool("RETURN72_KeepPlayerLoopTicking", true);
                SessionState.SetString("RETURN72_NextTestPhase", "DONE_ALL_PLAYMODE");
                SessionState.SetBool(CitadelCheckMode.SessionKey, false);
                SessionState.SetBool("RETURN72_AutoRunNormalAndMissionFlow", true);
                EditorApplication.EnterPlaymode();
            }
            else if (cmd == "CAPTURE_8_VIEWS_AND_BUILD_IOS")
            {
                File.WriteAllText(StatusFilePath, "RUNNING_8VIEWS");
                if (File.Exists(SaveService.DefaultSaveFilePath)) File.Delete(SaveService.DefaultSaveFilePath);
                SessionState.SetBool("RETURN72_KeepPlayerLoopTicking", true);
                SessionState.SetString("RETURN72_NextTestPhase", "DONE_8VIEWS_THEN_IOS");
                SessionState.SetBool(CitadelCheckMode.SessionKey, true);
                SessionState.SetBool("RETURN72_AutoCapture8Views", true);
                EditorApplication.EnterPlaymode();
            }
            else if (cmd == "BUILD_IOS")
            {
                File.WriteAllText(StatusFilePath, "RUNNING_IOS_BUILD");
                EnsureAnimatorAndScriptableAssets(silent: true);
                CleanBakedSpawnedModelsInMainScene();
                BuildResult res = Return72iOSBuild.RunBuild(headless: true);
                File.WriteAllText(StatusFilePath, $"IOS_BUILD_{res} {DateTime.UtcNow:o}");
            }
        }

        [MenuItem("RETURN72/Kiểm tra Thành cổ/Dọn cache model thừa trong Scene (Giảm dung lượng iOS)", false, 29)]
        public static void CleanBakedSpawnedModelsInMainScene()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path != MainScenePath)
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                active = EditorSceneManager.GetActiveScene();
            }

            bool dirty = false;
            var placer = UnityEngine.Object.FindAnyObjectByType<CitadelModelPlacer>();
            if (placer != null)
            {
                var spawned = placer.transform.Find("_SpawnedModels");
                if (spawned != null)
                {
                    UnityEngine.Object.DestroyImmediate(spawned.gameObject);
                    dirty = true;
                }
                var floor = placer.transform.Find("_CitadelGroundFloor");
                if (floor != null)
                {
                    UnityEngine.Object.DestroyImmediate(floor.gameObject);
                    dirty = true;
                }
            }

            var completion = GameObject.Find(CitadelCompletionBuilder.RootName);
            if (completion != null)
            {
                UnityEngine.Object.DestroyImmediate(completion);
                dirty = true;
            }

            // Kiểm tra không có bất kỳ GameObject nào bị Duplicate Components theo quy tắc Odin Validator
            int duplicateRemoved = AuditNoDuplicateComponentsInScene();
            if (duplicateRemoved > 0) dirty = true;

            if (dirty)
            {
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active);
                AssetDatabase.SaveAssets();
                Debug.Log("[RETURN72 SceneClean] Đã dọn sạch bản sao model tĩnh thừa trong GB_Walls_Prototype.unity để giảm dung lượng Data/ trên iPhone.");
            }
        }

        private static int AuditNoDuplicateComponentsInScene()
        {
            int removed = 0;
            foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go == null) continue;
                var seen = new HashSet<Type>();
                foreach (var comp in go.GetComponents<Component>())
                {
                    if (comp == null || comp is Transform) continue;
                    Type t = comp.GetType();
                    if (!seen.Add(t) && t.Namespace != null && t.Namespace.StartsWith("RETURN72"))
                    {
                        UnityEngine.Object.DestroyImmediate(comp);
                        removed++;
                    }
                }
            }
            return removed;
        }

        [MenuItem("RETURN72/Kiểm tra Thành cổ/Khởi tạo Animator & ScriptableObject Dữ liệu", false, 30)]
        public static void EnsureAssetsMenu() => EnsureAnimatorAndScriptableAssets(silent: false);

        public static void EnsureAnimatorAndScriptableAssets(bool silent)
        {
            if (!Directory.Exists(AnimDir)) Directory.CreateDirectory(AnimDir);
            if (!Directory.Exists(DataDir)) Directory.CreateDirectory(DataDir);

            bool createdAny = false;

            string ctrlPath = $"{AnimDir}/AC_Player_Hai.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) == null)
            {
                var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
                ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
                ctrl.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
                ctrl.AddParameter("IsCarrying", AnimatorControllerParameterType.Bool);
                ctrl.AddParameter("TriggerJump", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("TriggerInteract", AnimatorControllerParameterType.Trigger);

                var sm = ctrl.layers[0].stateMachine;
                var stIdle = sm.AddState("Idle");
                sm.defaultState = stIdle;
                sm.AddState("Walk");
                sm.AddState("Run");
                sm.AddState("Jump");
                sm.AddState("Crouch");
                sm.AddState("Carry");
                sm.AddState("Interact");
                createdAny = true;
            }

            string itemPath = $"{DataDir}/Item_A3_BiDongMop.asset";
            if (AssetDatabase.LoadAssetAtPath<HistoricalItemSO>(itemPath) == null)
            {
                var item = ScriptableObject.CreateInstance<HistoricalItemSO>();
                HistoricalItemCatalog.TryGetDefinition(SaveService.AnchorCanteenItemId, out var def);
                item.itemId = def.ItemId;
                item.displayName = def.DisplayName;
                item.eraLabel = def.EraLabel;
                item.modelFileName = def.ModelFile;
                item.historicalDescription = def.Description;
                item.sourceReference = def.SourceCitation;
                AssetDatabase.CreateAsset(item, itemPath);
                createdAny = true;
            }

            (string file, string code, string title, MemoryPointKind kind, int act, string cs, bool recon)[] mps =
            {
                ("MP_01_CuaDong", "MP-01", "Cửa Đông Thành cổ", MemoryPointKind.Gateway, 1, "Act1_CuaDong", false),
                ("MP_02_HamDinhTinhTruong", "MP-02", "Hầm Dinh Tỉnh Trưởng", MemoryPointKind.Gateway, 2, "Act2_HamDinhTinhTruong", true),
                ("MP_03_BenVuot", "MP-03", "Bến Vượt Sông Thạch Hãn", MemoryPointKind.Echo, 2, "Echo_ReturnPresent", false),
                ("MP_04_GocDongBac", "MP-04", "Góc Đông Bắc Thành cổ", MemoryPointKind.Gateway, 3, "Act3_GocDongBac", false),
                ("MP_05_CuaTay", "MP-05", "Cửa Tây Thành cổ", MemoryPointKind.Closure, 4, "Act4_CuaTay_Closure", false),
            };
            foreach (var mp in mps)
            {
                string p = $"{DataDir}/{mp.file}.asset";
                var existingMp = AssetDatabase.LoadAssetAtPath<MemoryPointSO>(p);
                if (existingMp == null)
                {
                    if (File.Exists(p)) AssetDatabase.DeleteAsset(p);
                    var asset = ScriptableObject.CreateInstance<MemoryPointSO>();
                    asset.pointCode = mp.code;
                    asset.title = mp.title;
                    asset.kind = mp.kind;
                    asset.targetAct = mp.act;
                    asset.cutsceneId = mp.cs;
                    asset.isReconstruction = mp.recon;
                    AssetDatabase.CreateAsset(asset, p);
                    createdAny = true;
                }
            }

            string tlPath = $"{DataDir}/TL_EraTransition.asset";
            if (AssetDatabase.LoadAssetAtPath<EraTransitionPlayableAsset>(tlPath) == null)
            {
                if (File.Exists(tlPath)) AssetDatabase.DeleteAsset(tlPath);
                var tl = ScriptableObject.CreateInstance<EraTransitionPlayableAsset>();
                AssetDatabase.CreateAsset(tl, tlPath);
                createdAny = true;
            }

            if (createdAny)
            {
                AssetDatabase.SaveAssets();
                if (!silent) Debug.Log("[RETURN72 Editor] Đã khởi tạo đầy đủ AC_Player_Hai.controller và các ScriptableObject dữ liệu.");
            }
        }

        [MenuItem("RETURN72/Kiểm tra Thành cổ/Chạy kiểm thử Save-Load & Nhiệm vụ A3 (Tự động)", false, 31)]
        public static void RunAutomatedVerticalSliceTest()
        {
            string testSavePath = Path.Combine(Application.temporaryCachePath, "return72_test_roundtrip.json");
            if (File.Exists(testSavePath)) File.Delete(testSavePath);

            var save = new SaveService(testSavePath);
            save.ResetNewGame();

            var dummyHai = new GameObject("TempTest_Hai");
            dummyHai.transform.position = new Vector3(1.85f, 0.20f, 14.30f);
            dummyHai.transform.rotation = Quaternion.Euler(0f, 135f, 0f);

            bool addedCanteen = save.AddItem(SaveService.AnchorCanteenItemId);
            save.SetFlag("interacted_NPC_TieuDoiTruong", true);
            save.RecordNpcDialogue("NPC_TieuDoiTruong", "closing");
            save.RecordBinaryChoice(1, branchB: true, summaryText: "Men sát chân tường gạch đổ");
            save.Data.timelineEra = 1;
            save.Data.currentAct = 1;
            save.Data.activeMissionId = "Mission_A1_KyUcBiDong";
            save.Data.activeObjectiveIndex = 3;
            save.SetLoadout("AK-47", 2, 1);

            save.SaveToDisk(dummyHai.transform, "GB_Walls_Prototype", syncCloud: false);
            UnityEngine.Object.DestroyImmediate(dummyHai);

            var reloaded = new SaveService(testSavePath);
            bool loadOk = reloaded.LoadFromDisk();
            Vector3 restoredPos = reloaded.GetSavedPosition();

            bool posMatch = Vector3.Distance(restoredPos, new Vector3(1.85f, 0.20f, 14.30f)) < 0.001f
                            && Mathf.Abs(reloaded.Data.playerYaw - 135f) < 0.01f;
            bool itemMatch = reloaded.HasItem(SaveService.AnchorCanteenItemId);
            bool choiceMatch = reloaded.GetFlag("binary_choice_1_done") && reloaded.GetFlag("binary_choice_1_branchB");
            bool missionMatch = reloaded.Data.activeMissionId == "Mission_A1_KyUcBiDong" && reloaded.Data.activeObjectiveIndex == 3;
            bool npcMatch = reloaded.GetNpcState("NPC_TieuDoiTruong")?.lastNodeId == "closing";

            string reportJson = JsonUtility.ToJson(new SaveRoundTripReport
            {
                passed = addedCanteen && loadOk && posMatch && itemMatch && choiceMatch && missionMatch && npcMatch,
                saveVersion = reloaded.Data.SaveVersion,
                restoredPos = $"{restoredPos.x:0.00}, {restoredPos.y:0.00}, {restoredPos.z:0.00}",
                restoredYaw = reloaded.Data.playerYaw,
                hasAnchorCanteenA3 = itemMatch,
                binaryChoice1BranchB = choiceMatch,
                activeMission = reloaded.Data.activeMissionId,
                activeObjectiveIndex = reloaded.Data.activeObjectiveIndex,
                npcLastNode = reloaded.GetNpcState("NPC_TieuDoiTruong")?.lastNodeId ?? ""
            }, true);

            string outLog = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "return72_saveload_verify.json");
            File.WriteAllText(outLog, reportJson);
            Debug.Log("[RETURN72 Verify Save/Load + A3] " + reportJson);
        }

        [Serializable]
        private class SaveRoundTripReport
        {
            public bool passed;
            public int saveVersion;
            public string restoredPos;
            public float restoredYaw;
            public bool hasAnchorCanteenA3;
            public bool binaryChoice1BranchB;
            public string activeMission;
            public int activeObjectiveIndex;
            public string npcLastNode;
        }
    }

    /// <summary>
    /// Chạy tự động trong Play Mode để:
    /// 1) Chụp đủ 8 điểm nhìn của CitadelCheckMode + ghi FPS.
    /// 2) Chạy luồng bình thường: Intro -> Đăng nhập -> Hầm vòm -> Chạm hộp kính -> 1972 -> Nhặt Bi đông A3 -> Hội thoại 2 nhánh -> Lưu & Nạp lại!
    /// </summary>
    public class CitadelAutoScreenshotRunner : MonoBehaviour
    {
        private static readonly (string slug, Vector3 pos, Vector3 lookAt)[] Viewpoints =
        {
            ("1_CongTien_Nam",         new Vector3(0f, 4f, -40f),     new Vector3(0f, 4f, 0f)),
            ("2_ToanCanh_TrenCao",     new Vector3(0f, 125f, -70f),   new Vector3(0f, 0f, 52f)),
            ("3_CongHuu_Tay_ThachHan", new Vector3(-96f, 9f, 52f),    new Vector3(-52f, 4f, 52f)),
            ("4_CongTa_Dong",          new Vector3(92f, 6f, 52f),     new Vector3(52f, 4f, 52f)),
            ("5_CongHau_Bac",          new Vector3(0f, 6f, 146f),     new Vector3(0f, 4f, 104f)),
            ("6_PhaoDai_TayNam",       new Vector3(-82f, 16f, -28f),  new Vector3(-52f, 3f, 0f)),
            ("7_DaiTuongNiem_81m",     new Vector3(0f, 8f, 24f),      new Vector3(0f, 5f, 52f)),
            ("8_NoiTuong_ThanhCo",     new Vector3(26f, 9f, -14f),    new Vector3(15f, 4f, 0f)),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CheckAutoStart()
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("RETURN72_AutoCapture8Views", false))
            {
                UnityEditor.SessionState.SetBool("RETURN72_AutoCapture8Views", false);
                var go = new GameObject("RETURN72_AutoRunner_8Views");
                go.AddComponent<CitadelAutoScreenshotRunner>().StartCoroutine(
                    go.GetComponent<CitadelAutoScreenshotRunner>().Capture8ViewsRoutine());
            }
            else if (UnityEditor.SessionState.GetBool("RETURN72_AutoRunNormalAndMissionFlow", false))
            {
                UnityEditor.SessionState.SetBool("RETURN72_AutoRunNormalAndMissionFlow", false);
                var go = new GameObject("RETURN72_AutoRunner_NormalFlow");
                go.AddComponent<CitadelAutoScreenshotRunner>().StartCoroutine(
                    go.GetComponent<CitadelAutoScreenshotRunner>().RunNormalAndMissionFlowRoutine());
            }
#endif
        }

        private IEnumerator Capture8ViewsRoutine()
        {
            Application.runInBackground = true;
            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "CitadelScreenshots");
            Directory.CreateDirectory(outDir);

            float tLoadStart = Time.realtimeSinceStartup;
            // Chờ CitadelModelPlacer + CitadelDualEraWorld nạp xong toàn bộ model .glb
            yield return new WaitForSecondsRealtime(6.5f);
            float sceneLoadSec = Time.realtimeSinceStartup - tLoadStart;

            var cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            if (cam == null) yield break;
            cam.farClipPlane = 600f;
            GameManager.Instance?.SetTimelineEra(TimelineEra.Present2020s, instant: true);
            CitadelDualEraWorld.Instance?.ApplyEraVisuals(TimelineEra.Present2020s);

            var inspect = cam.GetComponent<CitadelInspectCamera>();
            if (inspect != null) inspect.enabled = false;

            var fpsLines = new List<string> { $"Scene & GLB async load ready in: {sceneLoadSec:0.00}s" };

            for (int i = 0; i < Viewpoints.Length; i++)
            {
                var vp = Viewpoints[i];
                cam.transform.position = vp.pos;
                cam.transform.rotation = Quaternion.LookRotation((vp.lookAt - vp.pos).normalized, Vector3.up);

                float dtSum = 0f;
                const int sampleFrames = 25;
                for (int f = 0; f < sampleFrames; f++)
                {
                    yield return null;
                    dtSum += Mathf.Clamp(Time.unscaledDeltaTime, 0.002f, 0.1f);
                }
                float avgFps = sampleFrames / Mathf.Max(0.001f, dtSum);

                string pngPath = Path.Combine(outDir, $"view_{vp.slug}.png");
                RenderCameraToPng(cam, pngPath, 1280, 720);
                fpsLines.Add($"View {vp.slug}: {avgFps:0.0} FPS -> {pngPath}");
            }

            // Chụp thêm góc Trục Tháp chuông + Nhà hành lễ + Sông Thạch Hãn phía Tây (2020s)
            cam.transform.position = new Vector3(-135f, 14f, 78f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(-106f, 2f, 48f) - cam.transform.position);
            yield return null;
            RenderCameraToPng(cam, Path.Combine(outDir, "view_WestAxis_BellTower_Hall_ThachHan.png"), 1280, 720);

            File.WriteAllLines(Path.Combine(outDir, "fps_report.txt"), fpsLines);
            Debug.Log("[RETURN72 AutoCapture 8 Views] Hoàn tất:\n" + string.Join("\n", fpsLines));

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private IEnumerator RunNormalAndMissionFlowRoutine()
        {
            Application.runInBackground = true;
            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "CitadelScreenshots");
            Directory.CreateDirectory(outDir);

            // Reset save mới để kiểm tra luồng từ đầu
            SaveService.Instance.ResetNewGame();
            if (File.Exists(SaveService.DefaultSaveFilePath)) File.Delete(SaveService.DefaultSaveFilePath);

            var cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();

            // Bước 1: Cảnh mở đầu (Xe khách chạy & Đoàn sinh viên đi qua cầu Cổng Tiền)
            yield return new WaitForSecondsRealtime(5.5f);
            if (cam != null) RenderCameraToPng(cam, Path.Combine(outDir, "flow_1_intro_bus_gate.png"), 1280, 720);

            // Bước 2: Chờ tới màn Logo RETURN 72 & Đăng nhập
            yield return new WaitForSecondsRealtime(6.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "flow_2_login_screen.png"));
            yield return null;
            if (cam != null) RenderCameraToPng(cam, Path.Combine(outDir, "flow_2b_login_3d_backdrop.png"), 1280, 720);

            // Đăng nhập tài khoản kiểm thử cục bộ & kích hoạt Hầm Vòm "Hành trang người lính"
            var auth = Return72AuthStore.Instance;
            if (auth.FindAccount("hai.lichsu@return72.vn") == null)
            {
                auth.RegisterWithMail("hai.lichsu@return72.vn", "quangtri1972", "quangtri1972");
            }
            else
            {
                auth.LoginWithMail("hai.lichsu@return72.vn", "quangtri1972");
            }

            var placer = FindAnyObjectByType<CitadelModelPlacer>();
            var seq = FindAnyObjectByType<MemorialChamberSequence>();
            if (seq == null && placer != null) seq = placer.gameObject.AddComponent<MemorialChamberSequence>();
            if (seq != null && !seq.IsRunning)
            {
                seq.BeginChamberSequence(cam, new List<Transform>());
            }

            // Bước 3: Trong Hầm Vòm "Hành trang người lính" (nhìn xuyên hộp kính trong suốt thấy mũ cối, ba lô, súng!)
            yield return new WaitForSecondsRealtime(4.8f);
            if (cam != null) RenderCameraToPng(cam, Path.Combine(outDir, "flow_3_memorial_chamber_glass.png"), 1280, 720);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "flow_3b_memorial_chamber_ui.png"));
            yield return null;

            // Bước 4: Kích hoạt chạm hộp kính -> xuyên không về 1972
            if (seq != null)
            {
                var touchMethod = typeof(MemorialChamberSequence).GetMethod("TriggerTouchGlass",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                touchMethod?.Invoke(seq, null);
            }

            yield return new WaitForSecondsRealtime(3.2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "flow_4_timewarp_1972_title.png"));
            yield return null;

            // Bước 4b: Mở Trang chủ 1972 (SỨC NGƯỜI 1972 — Thư, Kỷ vật, Đồng đội, CHƠI / VÀO TRẬN) khi bấm Bỏ qua >>
            if (seq != null)
            {
                var lobbyMethod = typeof(MemorialChamberSequence).GetMethod("Enter1972HomeLobby",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                lobbyMethod?.Invoke(seq, null);
            }
            yield return new WaitForSecondsRealtime(3.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "flow_4b_home_lobby_1972.png"));
            yield return null;
            RETURN72.UI.Return72HomeLobbyUI.HideLobby();

            // Bước 5: Vào thẳng chiến trường Thành cổ 1972 (Hải mặc quân phục hai_1972.glb, trời xám chì, hố bom, ánh lửa cam đỏ)
            if (seq != null)
            {
                var enterMethod = typeof(MemorialChamberSequence).GetMethod("EnterGameplayWithRealStudents",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                enterMethod?.Invoke(seq, null);
            }

            yield return new WaitForSecondsRealtime(4.5f);
            if (cam != null) RenderCameraToPng(cam, Path.Combine(outDir, "flow_5_1972_gameplay_hai_ruins.png"), 1280, 720);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "flow_5b_1972_solemn_hud.png"));
            yield return null;

            // Chụp thêm góc nâng cao 14m nhìn bao quát toàn bộ Thành cổ năm 1972 + góc Cửa Đông sập & Khu Lao Xá 1929
            if (cam != null)
            {
                Vector3 prevPos = cam.transform.position;
                Quaternion prevRot = cam.transform.rotation;

                cam.transform.position = new Vector3(0f, 12.5f, 5.5f);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 2.0f, 44f) - cam.transform.position);
                RenderCameraToPng(cam, Path.Combine(outDir, "flow_5c_1972_citadel_overview.png"), 1280, 720);

                // Góc Cửa Đông (MP-01) bị bom đánh sập hoàn toàn chỉ còn hai mố gạch vồ (cong_sap_1972.glb)
                cam.transform.position = new Vector3(34f, 4.5f, 43f);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(52f, 2.2f, 52f) - cam.transform.position);
                RenderCameraToPng(cam, Path.Combine(outDir, "flow_5d_1972_east_gate_collapse.png"), 1280, 720);

                // Góc Khu Lao Xá 1929 & Pháo sáng đèn dù lơ lửng trên nền Hành Cung đổ nát
                cam.transform.position = new Vector3(-8f, 4.2f, 11.5f);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(-21f, 3.5f, 30f) - cam.transform.position);
                RenderCameraToPng(cam, Path.Combine(outDir, "flow_5e_1972_laoxa_parachuteflares.png"), 1280, 720);

                // Góc ngoài đầu cầu Cửa Đông nhìn xác xe tăng M48 & M113 địch bị súng B40/B41 bắn cháy gục trên bờ đất ngoài hào
                cam.transform.position = new Vector3(93f, 4.4f, 41f);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(79f, 1.8f, 49f) - cam.transform.position);
                RenderCameraToPng(cam, Path.Combine(outDir, "flow_5f_enemy_armor_outside_east_gate.png"), 1280, 720);

                cam.transform.position = prevPos;
                cam.transform.rotation = prevRot;
            }

            // Kiểm chứng thực tế chuyển động KHUNG XƯƠNG BƯỚC ĐI (35 xương) của Hải trong năm 1972!
            var pcWalk = FindAnyObjectByType<PlayerController>();
            if (pcWalk != null && cam != null)
            {
                var pAnim = pcWalk.GetComponent<PlayerAnimation>();
                Transform thighL = null, thighR = null, shinL = null;
                foreach (var tr in pcWalk.GetComponentsInChildren<Transform>(true))
                {
                    if (tr.name == "thigh.L") thighL = tr;
                    else if (tr.name == "thigh.R") thighR = tr;
                    else if (tr.name == "shin.L") shinL = tr;
                }

                // Cho Hải bước đi thực tế 0.25s -> chụp sải chân A -> đi tiếp 0.42s -> chụp sải chân B (góc nghiêng ngang thấy rõ 2 chân bước & B40/cối 82mm!)
                pcWalk.enabled = false;
                for (int f = 0; f < 16; f++)
                {
                    pcWalk.transform.position += Vector3.forward * (2.0f * 0.016f);
                    pAnim?.SyncLocomotion(0.45f, isRunning: false, isGrounded: true, isCrouching: false, isCarrying: false, dt: 0.016f);
                    yield return null;
                }
                Quaternion rotA = thighL != null ? thighL.localRotation : Quaternion.identity;
                Vector3 camSavedP = cam.transform.position;
                Quaternion camSavedR = cam.transform.rotation;
                cam.transform.position = pcWalk.transform.position + new Vector3(2.35f, 1.25f, 0.55f);
                cam.transform.rotation = Quaternion.LookRotation((pcWalk.transform.position + Vector3.up * 0.92f) - cam.transform.position);
                RenderCameraToPng(cam, Path.Combine(outDir, "flow_5g_hai_1972_walk_stride_A.png"), 1280, 720);

                for (int f = 0; f < 26; f++)
                {
                    pcWalk.transform.position += Vector3.forward * (2.0f * 0.016f);
                    pAnim?.SyncLocomotion(0.45f, isRunning: false, isGrounded: true, isCrouching: false, isCarrying: false, dt: 0.016f);
                    yield return null;
                }
                Quaternion rotB = thighL != null ? thighL.localRotation : Quaternion.identity;
                cam.transform.position = pcWalk.transform.position + new Vector3(2.35f, 1.25f, 0.55f);
                cam.transform.rotation = Quaternion.LookRotation((pcWalk.transform.position + Vector3.up * 0.92f) - cam.transform.position);
                RenderCameraToPng(cam, Path.Combine(outDir, "flow_5h_hai_1972_walk_stride_B.png"), 1280, 720);

                cam.transform.position = camSavedP;
                cam.transform.rotation = camSavedR;
                pcWalk.enabled = true;

                float thighSwingDeg = Quaternion.Angle(rotA, rotB);
                Debug.Log($"[RETURN72 WalkRig Verify] thigh.L swing delta between Stride A & B = {thighSwingDeg:0.0} deg (shinL={shinL != null}, thighR={thighR != null})");
                File.WriteAllText(Path.Combine(outDir, "walk_rig_verify.txt"),
                    $"ThighL_SwingDeltaDeg={thighSwingDeg:0.1}\nStrideA_Rot={rotA.eulerAngles}\nStrideB_Rot={rotB.eulerAngles}\n");
            }

            // Bước 6: Thực hiện vòng lặp nhiệm vụ thực tế trong Play Mode:
            // (a) Hải tiến đến cạnh công sự bao cát (1.85, y, 14.3) và nhặt Chiếc bi đông móp A3!
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                var cc = pc.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                pc.transform.position = new Vector3(1.85f, 0.22f, 13.2f);
                pc.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                if (cc != null) cc.enabled = true;
            }
            yield return null;
            yield return null;

            // Tìm Interactable của Item_A3_BiDongMop và kích hoạt nhặt thật
            foreach (var inter in Interactable.ActiveInteractables.ToArray())
            {
                if (inter != null && inter.InteractableId == SaveService.AnchorCanteenItemId)
                {
                    inter.TriggerInteract(pc);
                    break;
                }
            }
            yield return new WaitForSecondsRealtime(0.4f);

            // (b) Hải bước sang Tiểu đội trưởng Hùng (-2.5, y, 14.6), mở hội thoại 2 nhánh, chụp ảnh và chọn Nhánh 2!
            if (pc != null)
            {
                var cc = pc.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                pc.transform.position = new Vector3(-2.1f, 0.22f, 13.2f);
                pc.transform.rotation = Quaternion.Euler(0f, -20f, 0f);
                if (cc != null) cc.enabled = true;
            }
            foreach (var inter in Interactable.ActiveInteractables.ToArray())
            {
                if (inter != null && inter.InteractableId == "NPC_TieuDoiTruong")
                {
                    inter.TriggerInteract(pc);
                    break;
                }
            }
            yield return null;
            // Từ lời chào nhận ra Bi đông móp A3 -> bấm sang node câu hỏi 2 nhánh
            DialogueManager.Instance?.AdvanceLinearNode();
            yield return new WaitForSecondsRealtime(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "flow_6_dialogue_2_branches.png"));
            yield return null;

            // Chọn nhánh 2 (index 1 -> binary_choice_1_branchB = true) rồi đóng hội thoại
            DialogueManager.Instance?.SelectChoice(1);
            yield return null;
            DialogueManager.Instance?.AdvanceLinearNode();
            yield return null;

            // Mở Bảng Cài đặt xác nhận icon Cài đặt hoạt động đúng
            PauseAndSettingsUI.OpenSettingsPanel();
            yield return new WaitForSecondsRealtime(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "flow_7b_settings_panel.png"));
            yield return null;
            PauseAndSettingsUI.Instance?.CloseAllPanels();

            // Mở Bảng Kỷ vật xác nhận Bi đông móp A3 hiển thị kèm mô tả & nguồn!
            PauseAndSettingsUI.OpenRelicsPanel();
            yield return new WaitForSecondsRealtime(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "flow_7_relics_journal_A3.png"));
            yield return null;
            PauseAndSettingsUI.Instance?.CloseAllPanels();

            // (c) Lưu vào persistentDataPath/return72_save.json -> Xóa RAM -> Nạp lại và đối chiếu!
            Vector3 savedBeforeExit = pc != null ? pc.transform.position : Vector3.zero;
            SaveService.Instance.SaveToDisk(pc != null ? pc.transform : null, "GB_Walls_Prototype", syncCloud: false);

            SaveService.Instance.ResetNewGame();
            bool reloadedOk = SaveService.Instance.LoadFromDisk();
            Vector3 posAfterReload = SaveService.Instance.GetSavedPosition();

            string playmodeVerify =
                $"ReloadedOK={reloadedOk}\n" +
                $"SavePath={SaveService.Instance.SaveFilePath}\n" +
                $"SavedPos={savedBeforeExit} | RestoredPos={posAfterReload} | PosDelta={Vector3.Distance(savedBeforeExit, posAfterReload):0.0000}\n" +
                $"HasBiDongA3={SaveService.Instance.HasItem(SaveService.AnchorCanteenItemId)}\n" +
                $"BinaryChoice1Done={SaveService.Instance.GetFlag("binary_choice_1_done")} | BranchB={SaveService.Instance.GetFlag("binary_choice_1_branchB")}\n" +
                $"ActiveMission={SaveService.Instance.Data.activeMissionId} (ObjIndex={SaveService.Instance.Data.activeObjectiveIndex})\n";

            File.WriteAllText(Path.Combine(outDir, "playmode_mission_saveload_log.txt"), playmodeVerify);
            Debug.Log("[RETURN72 PlayMode Mission + Save/Load Verified]\n" + playmodeVerify);

#if UNITY_EDITOR
            UnityEditor.SessionState.SetString("RETURN72_NextTestPhase", "DONE_ALL_PLAYMODE");
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private static void RenderCameraToPng(Camera cam, string filePath, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;

            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;

            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();

            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;

            File.WriteAllBytes(filePath, tex.EncodeToPNG());
            Destroy(tex);
            Destroy(rt);
        }
    }
}
