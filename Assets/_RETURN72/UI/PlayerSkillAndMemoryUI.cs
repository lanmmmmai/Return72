using System;
using RETURN72.Audio;
using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RETURN72.UI
{
    /// <summary>
    /// Hệ thống Bảng Kỹ Năng Chiến Sĩ, Bộ Sưu Tập Mảnh Ký Ức Rời Rạc & Bảng Hoàn Thành Nhiệm Vụ Từng Hồi:
    /// - Mỗi khi người chơi đến Điểm cuối và hoàn thành nhiệm vụ của từng Hồi:
    ///   1) Hiện Bảng Hoàn Thành & Nhận Phần Thưởng (+1 Điểm Kỹ Năng, +1 Mảnh Ký Ức Rời Rạc, hồi phục & tiếp tế).
    ///   2) Sau khi bấm nhận thưởng -> Chiếu cụm Video chuyển hồi (Return72VideoSlot).
    ///   3) Chiếu xong video -> Chuyển sang Hồi tiếp theo và bắt đầu nhiệm vụ Hồi tiếp.
    /// - Người chơi có thể mở Bảng Kỹ Năng bất cứ lúc nào bằng nút [Kỹ năng] trên HUD, phím [K], hoặc trong Menu Tạm dừng.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerSkillAndMemoryUI : MonoBehaviour
    {
        public static PlayerSkillAndMemoryUI Instance { get; private set; }

        public struct SkillDef
        {
            public int Index;
            public string Title;
            public string Subtitle;
            public string EffectPerLevel;
        }

        public struct MemoryFragmentDef
        {
            public string FragmentId;
            public string ActBadge;
            public string Title;
            public string DocLabel;
            public string Excerpt;
            public string UnlockHint;
        }

        public static readonly SkillDef[] Skills =
        {
            new SkillDef
            {
                Index = 0,
                Title = "Bền Bỉ Hành Quân",
                Subtitle = "Thể chất & Sức người chiến hào",
                EffectPerLevel = "+20 Sinh lực, +20 Sức người tối đa & +25% tốc độ hồi sức mỗi cấp."
            },
            new SkillDef
            {
                Index = 1,
                Title = "Tiếp Vận Chiến Hào",
                Subtitle = "Sức mang đạn dược & lựu đạn",
                EffectPerLevel = "+1 giới hạn Băng đạn, +1 Lựu đạn mang theo & tiếp tế ngay khi nâng."
            },
            new SkillDef
            {
                Index = 2,
                Title = "Bản Lĩnh Công Sự",
                Subtitle = "Chống chịu pháo kích & không kích",
                EffectPerLevel = "Giảm 16% sát thương nhận từ bom, pháo kích và hỏa lực mỗi cấp."
            },
            new SkillDef
            {
                Index = 3,
                Title = "Xạ Thuật Trinh Sát",
                Subtitle = "Hỏa lực điểm xạ chính xác",
                EffectPerLevel = "Tăng +25% sát thương súng trường mỗi cấp khi giao chiến 1972."
            }
        };

        public static readonly MemoryFragmentDef[] Fragments =
        {
            new MemoryFragmentDef
            {
                FragmentId = "Frag_Act1_CuaDong",
                ActBadge = "Mảnh 01 • Hồi 1",
                Title = "Mảnh giấy kẹp trong bao đạn Cửa Đông",
                DocLabel = "HỒI ỨC CÁ NHÂN • THÁNG 7/1972",
                Excerpt = "“Đêm đầu vượt sông vào giữ tuyến gạch đổ Cửa Đông, khói pháo đặc quánh mùi bùn đỏ bazan. Cuộn dây thông tin nối về hầm chỉ huy cứ đứt rồi lại nối bằng tay trần giữa những chớp lửa...”",
                UnlockHint = "Hoàn thành nhiệm vụ Hồi 1 tại Điểm cuối Cửa Đông để thu thập."
            },
            new MemoryFragmentDef
            {
                FragmentId = "Frag_Act2_ThachHan",
                ActBadge = "Mảnh 02 • Hồi 2",
                Title = "Vệt khói đèn dầu nơi Bến Vượt Thạch Hãn",
                DocLabel = "TÁI DỰNG & HỒI ỨC • THÁNG 8/1972",
                Excerpt = "“Mặt sông Thạch Hãn lặng ngắt dưới ánh pháo sáng dù treo lơ lửng. Dưới căn hầm phẫu thuật phía Tây, ngọn đèn chế từ lọ thuốc tiêm vẫn cháy suốt đêm soi từng vòng băng trắng...”",
                UnlockHint = "Hoàn thành nhiệm vụ Hồi 2 tại Điểm cuối Bến Vượt để thu thập."
            },
            new MemoryFragmentDef
            {
                FragmentId = "Frag_Act3_CuaTay",
                ActBadge = "Mảnh 03 • Hồi 3",
                Title = "Trang sổ nhòe mưa ngày thứ 81",
                DocLabel = "TƯ LIỆU ĐÃ KIỂM CHỨNG & HỒI ỨC • 16/9/1972",
                Excerpt = "“Mưa tháng Chín trút xuống công sự Góc Đông Bắc, nước sông dâng ngập hào giao thông. Chuyến đò cuối trước rạng sáng rời bến, để lại chiếc bi đông nhôm nằm lặng bên bậc gạch Cửa Tây...”",
                UnlockHint = "Hoàn thành nhiệm vụ Hồi 3 tại Điểm cuối Cửa Tây để thu thập."
            },
            new MemoryFragmentDef
            {
                FragmentId = "Frag_Bonus_TrinhSat",
                ActBadge = "Mảnh Phụ • Trinh sát",
                Title = "Sơ đồ chì hỏa điểm ngoài cầu Cửa Đông",
                DocLabel = "TÁI DỰNG TỪ TƯ LIỆU • MÙA HÈ 1972",
                Excerpt = "“Góc giấy sờn vẽ vội vị trí xe tăng M48 và thiết giáp M113 đối phương án ngữ đầu cầu, kèm cự ly cho tổ B40 giữ chốt tiền tiêu.”",
                UnlockHint = "Hoàn thành nhiệm vụ Trinh sát thực địa Thành cổ 1972 để thu thập."
            },
            new MemoryFragmentDef
            {
                FragmentId = "Frag_Bonus_DongDoi",
                ActBadge = "Mảnh Phụ • Đồng đội",
                Title = "Dải băng quân y bên lối vào hầm",
                DocLabel = "HỒI ỨC CÁ NHÂN • MÙA HÈ 1972",
                Excerpt = "“Không ai kịp hỏi quê quán của nhau giữa hai đợt pháo, chỉ nhớ hơi ấm bờ vai đồng đội tì nặng suốt quãng hào bùn dẫn về trạm phẫu thuật.”",
                UnlockHint = "Hoàn thành nhiệm vụ Đồng đội: Giải cứu thương binh để thu thập."
            }
        };

        private enum UiView
        {
            None = 0,
            SkillBoard = 1,
            ActCompletionReward = 2
        }

        private UiView currentView = UiView.None;
        private bool returnToRewardAfterSkillBoard;
        private int selectedFragmentIdx = 0;

        // Trạng thái bảng hoàn thành hồi
        private string rewardHeading = "";
        private string rewardMissionTitle = "";
        private int rewardedSkillPoints = 1;
        private MemoryFragmentDef rewardedFragment;
        private string[] pendingVideoCodes;
        private int pendingNextAct;
        private Action onRewardAndVideoFinished;

        private Texture2D dimTex;
        private Texture2D cardHighlightTex;
        private Font vnFont;

        public static bool IsOpen => Instance != null && Instance.currentView != UiView.None;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_PlayerSkillAndMemoryUI");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PlayerSkillAndMemoryUI>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.kKey.wasPressedThisFrame)
            {
                if (SalyAskUI.IsOpen || Return72VideoSlot.IsPlaying) return;
                if (currentView == UiView.SkillBoard)
                {
                    CloseSkillBoard();
                }
                else if (currentView == UiView.None && MobileCombatSkillHUD.HudActive &&
                         (GameManager.Instance == null || !GameManager.Instance.IsAct4MinimalHud))
                {
                    OpenSkillBoard();
                }
            }
            else if (kb.escapeKey.wasPressedThisFrame && currentView == UiView.SkillBoard)
            {
                CloseSkillBoard();
            }
        }

        public static void OpenSkillBoard()
        {
            EnsureInstance();
            if (PauseAndSettingsUI.Instance != null && PauseAndSettingsUI.Instance.IsAnyPanelOpen)
            {
                PauseAndSettingsUI.Instance.CloseAllPanels();
            }
            Instance.returnToRewardAfterSkillBoard = Instance.currentView == UiView.ActCompletionReward;
            Instance.currentView = UiView.SkillBoard;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
            {
                GameManager.Instance.SetState(GameState.Paused);
            }
        }

        public void CloseSkillBoard()
        {
            if (returnToRewardAfterSkillBoard)
            {
                returnToRewardAfterSkillBoard = false;
                currentView = UiView.ActCompletionReward;
                return;
            }

            currentView = UiView.None;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused && !Return72VideoSlot.IsPlaying)
            {
                GameManager.Instance.SetState(GameState.Playing);
            }
        }

        /// <summary>
        /// Được gọi khi hoàn thành nhiệm vụ của một Hồi (tại Điểm cuối):
        /// Trao +1 Điểm kỹ năng & +1 Mảnh ký ức rời rạc -> Hiện bảng hoàn thành -> Chiếu video -> Sang nhiệm vụ Hồi tiếp.
        /// </summary>
        public static void HandleMissionCompletedFlow(MissionSO finishedMission, Action startNextMissionCallback)
        {
            EnsureInstance();
            if (finishedMission == null)
            {
                startNextMissionCallback?.Invoke();
                return;
            }

            // Trong chế độ chạy kiểm thử tự động (-r72playtest), bỏ qua modal chặn tay để không treo script tự động
            if (IsAutomatedPlaytestRunning())
            {
                GrantMissionRewardsImmediate(finishedMission, out _, out _);
                startNextMissionCallback?.Invoke();
                return;
            }

            GrantMissionRewardsImmediate(finishedMission, out int ptsGranted, out MemoryFragmentDef fragDef);
            ResolveTransitionVideosAndAct(finishedMission.missionId, out string heading, out string[] videos, out int nextAct);

            Instance.rewardHeading = heading;
            Instance.rewardMissionTitle = finishedMission.missionTitle;
            Instance.rewardedSkillPoints = ptsGranted;
            Instance.rewardedFragment = fragDef;
            Instance.pendingVideoCodes = videos;
            Instance.pendingNextAct = nextAct;
            Instance.onRewardAndVideoFinished = startNextMissionCallback;
            Instance.returnToRewardAfterSkillBoard = false;
            Instance.currentView = UiView.ActCompletionReward;

            // Chọn sẵn mảnh ký ức vừa mở trong Bảng Kỹ Năng để người chơi xem dễ dàng
            for (int i = 0; i < Fragments.Length; i++)
            {
                if (Fragments[i].FragmentId == fragDef.FragmentId)
                {
                    Instance.selectedFragmentIdx = i;
                    break;
                }
            }

            AudioManager.Instance?.PlayRelicPickupCue();
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
            {
                GameManager.Instance.SetState(GameState.Paused);
            }
        }

        private static bool IsAutomatedPlaytestRunning()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-r72playtest" || args[i] == "-r72uitest") return true;
            }
            return false;
        }

        private static void GrantMissionRewardsImmediate(MissionSO finishedMission, out int skillPts, out MemoryFragmentDef fragment)
        {
            var save = SaveService.Instance;
            fragment = ResolveFragmentForMission(finishedMission.missionId);
            string rewardFlag = "skill_rewarded_" + finishedMission.missionId;

            if (!save.GetFlag(rewardFlag))
            {
                save.SetFlag(rewardFlag, true);
                skillPts = 1;
                save.AddSkillPoints(skillPts);
            }
            else
            {
                skillPts = 1; // Hiển thị thông tin phần thưởng của hồi khi chơi lại
            }

            save.UnlockMemoryFragment(fragment.FragmentId);

            var pc = FindAnyObjectByType<PlayerController>();
            var stats = pc != null ? pc.GetComponent<PlayerSurvivalStats>() : null;
            if (stats != null)
            {
                stats.ApplyMissionReward(healthBonus: 15f, staminaBonus: 15f, addMagazines: 1, addGrenades: 1);
            }
            save.SaveToDisk(pc != null ? pc.transform : null);
        }

        private static MemoryFragmentDef ResolveFragmentForMission(string missionId)
        {
            if (string.Equals(missionId, "Mission_A1_KyUcBiDong", StringComparison.OrdinalIgnoreCase))
                return Fragments[0];
            if (string.Equals(missionId, "Mission_A2_HanhTrinh81NgayDem", StringComparison.OrdinalIgnoreCase))
                return Fragments[1];
            if (string.Equals(missionId, "Mission_A3_GocDongBacVaCuaTay", StringComparison.OrdinalIgnoreCase))
                return Fragments[2];
            if (string.Equals(missionId, "Mission_Mode_TrinhSat", StringComparison.OrdinalIgnoreCase))
                return Fragments[3];
            return Fragments[4];
        }

        private static void ResolveTransitionVideosAndAct(string missionId, out string heading, out string[] videos, out int nextAct)
        {
            if (string.Equals(missionId, "Mission_A1_KyUcBiDong", StringComparison.OrdinalIgnoreCase))
            {
                heading = "HOÀN THÀNH NHIỆM VỤ HỒI 1 — CỬA ĐÔNG";
                // Chiếu cụm video chuyển tiếp từ Hồi 1 sang Hồi 2
                videos = new[] { "V01", "V02-1", "V02-2", "V02-3", "V02-4" };
                nextAct = 2;
                return;
            }
            if (string.Equals(missionId, "Mission_A2_HanhTrinh81NgayDem", StringComparison.OrdinalIgnoreCase))
            {
                heading = "HOÀN THÀNH NHIỆM VỤ HỒI 2 — HẦM DINH & BẾN VƯỢT";
                // Chiếu cụm video chuyển tiếp từ Hồi 2 sang Hồi 3
                videos = new[] { "V03-1", "V03-2" };
                nextAct = 3;
                return;
            }
            if (string.Equals(missionId, "Mission_A3_GocDongBacVaCuaTay", StringComparison.OrdinalIgnoreCase))
            {
                heading = "HOÀN THÀNH NHIỆM VỤ HỒI 3 — GÓC ĐÔNG BẮC & CỬA TÂY";
                videos = new[] { "d74" };
                nextAct = 4;
                return;
            }

            heading = "HOÀN THÀNH NHIỆM VỤ CHIẾN TRƯỜNG";
            videos = Array.Empty<string>();
            nextAct = 0;
        }

        private void ConfirmRewardAndPlayVideos()
        {
            currentView = UiView.None;
            var videos = pendingVideoCodes;
            int nextAct = pendingNextAct;
            var finishCb = onRewardAndVideoFinished;
            pendingVideoCodes = null;
            onRewardAndVideoFinished = null;

            // Đánh dấu cụm thẻ/video của Hồi kế tiếp đã phát để TimelineMilestoneCards không phát lặp lại
            if (nextAct == 2 || nextAct == 3)
            {
                SaveService.Instance.SetFlag($"timeline_cards_act{nextAct}_shown", true);
            }

            PlayVideoChain(videos, 0, () =>
            {
                if (nextAct >= 2 && nextAct <= 3 && GameManager.Instance != null)
                {
                    GameManager.Instance.SetAct(nextAct);
                    if (GameManager.Instance.State == GameState.Paused)
                    {
                        GameManager.Instance.SetState(GameState.Playing);
                    }
                    SaveService.Instance.SaveToDisk();
                    finishCb?.Invoke();
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice(
                        $"Đã chuyển sang Hồi {nextAct}! Hãy đi theo chỉ dẫn ★ MỤC TIÊU để tiếp tục hành trình.");
                }
                else if (nextAct == 4)
                {
                    if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                    {
                        GameManager.Instance.SetState(GameState.Playing);
                    }
                    finishCb?.Invoke();
                    // Khép lại hành trình sang Hồi 4 tại Điểm cuối Cửa Tây
                    RETURN72.Narrative.TimelineCutsceneController.Instance?.PlayNamedCutscene("Act4_CuaTay_Closure");
                }
                else
                {
                    if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
                    {
                        GameManager.Instance.SetState(GameState.Playing);
                    }
                    finishCb?.Invoke();
                }
            });
        }

        private static void PlayVideoChain(string[] codes, int idx, Action onAllDone)
        {
            if (codes == null || idx >= codes.Length)
            {
                onAllDone?.Invoke();
                return;
            }

            string code = codes[idx];
            if (Return72VideoSlot.Has(code) && Return72VideoSlot.TryPlay(code, () => PlayVideoChain(codes, idx + 1, onAllDone)))
            {
                return;
            }
            PlayVideoChain(codes, idx + 1, onAllDone);
        }

        private void EnsureAssets()
        {
            if (dimTex != null) return;
            vnFont = Return72Fonts.Vietnamese(20);
            dimTex = new Texture2D(1, 1);
            dimTex.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.03f, 0.78f));
            dimTex.Apply();

            cardHighlightTex = new Texture2D(1, 1);
            cardHighlightTex.SetPixel(0, 0, new Color(0.24f, 0.22f, 0.16f, 0.92f));
            cardHighlightTex.Apply();
        }

        private void OnGUI()
        {
            if (currentView == UiView.None || Return72VideoSlot.IsPlaying) return;
            EnsureAssets();

            int prevDepth = GUI.depth;
            GUI.depth = -650;

            float s = Mathf.Max(0.45f, Screen.height / 720f);
            Matrix4x4 prevMat = GUI.matrix;
            Color prevCol = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float sw = Screen.width / s;
            float sh = 720f;

            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), dimTex);

            if (currentView == UiView.ActCompletionReward)
            {
                DrawActCompletionRewardModal(sw, sh);
            }
            else if (currentView == UiView.SkillBoard)
            {
                DrawSkillAndMemoryBoard(sw, sh);
            }

            GUI.color = prevCol;
            GUI.matrix = prevMat;
            GUI.depth = prevDepth;
        }

        private void DrawActCompletionRewardModal(float sw, float sh)
        {
            float w = 780f, h = 500f;
            float x = (sw - w) * 0.5f, y = (sh - h) * 0.5f;

            Return72VintageFrame.DrawFrameWithHeader(
                new Rect(x, y, w, h),
                rewardHeading,
                vnFont,
                ConfirmRewardAndPlayVideos,
                out GUIStyle goldBtn,
                out GUIStyle darkBtn,
                out _);

            var subTitleSt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            subTitleSt.normal.textColor = new Color(0.96f, 0.88f, 0.64f, 1f);
            GUI.Label(new Rect(x + 28f, y + 58f, w - 56f, 26f), $"Nhiệm vụ hoàn thành: {rewardMissionTitle}", subTitleSt);

            // Khối 1: Điểm kỹ năng & Tiếp tế
            Rect box1 = new Rect(x + 28f, y + 90f, w - 56f, 118f);
            GUI.DrawTexture(box1, Return72VintageFrame.InnerFrameTex);

            var secHeadSt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            secHeadSt.normal.textColor = new Color(0.98f, 0.84f, 0.44f, 1f);
            GUI.Label(new Rect(box1.x + 16f, box1.y + 10f, 440f, 22f), "PHẦN THƯỞNG CHIẾN TRƯỜNG", secHeadSt);

            var bodySt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 13,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true
            };
            bodySt.normal.textColor = new Color(0.92f, 0.92f, 0.88f, 1f);

            int curPts = SaveService.Instance.Data.skillPoints;
            GUI.Label(
                new Rect(box1.x + 16f, box1.y + 36f, box1.width - 210f, 72f),
                $"• +{rewardedSkillPoints} Điểm Kỹ Năng Chiến Sĩ (Hiện có: {curPts} điểm chưa dùng)\n" +
                "• Hồi phục 100% Sinh lực & Sức người, +15 giới hạn Thể lực\n" +
                "• Tiếp tế thêm +1 Băng đạn dự trữ & +1 Lựu đạn",
                bodySt);

            if (GUI.Button(new Rect(box1.xMax - 184f, box1.y + 38f, 168f, 42f), "MỞ BẢNG KỸ NĂNG", darkBtn))
            {
                OpenSkillBoard();
            }

            // Khối 2: Mảnh ký ức rời rạc vừa thu thập
            Rect box2 = new Rect(x + 28f, y + 218f, w - 56f, 188f);
            GUI.DrawTexture(box2, Return72VintageFrame.InnerFrameTex);

            GUI.Label(
                new Rect(box2.x + 16f, box2.y + 10f, box2.width - 32f, 22f),
                $"MẢNH KÝ ỨC RỜI RẠC THU THẬP (+1):  {rewardedFragment.ActBadge} — {rewardedFragment.Title}",
                secHeadSt);

            var tagSt = new GUIStyle(bodySt) { fontSize = 11, fontStyle = FontStyle.Italic };
            tagSt.normal.textColor = new Color(0.76f, 0.86f, 0.76f, 0.95f);
            GUI.Label(new Rect(box2.x + 16f, box2.y + 34f, box2.width - 32f, 18f), $"Nhãn tư liệu: [{rewardedFragment.DocLabel}]", tagSt);

            var quoteSt = new GUIStyle(bodySt) { fontSize = 14, fontStyle = FontStyle.Italic };
            quoteSt.normal.textColor = new Color(0.95f, 0.92f, 0.82f, 1f);
            GUI.Label(new Rect(box2.x + 16f, box2.y + 60f, box2.width - 32f, 114f), rewardedFragment.Excerpt, quoteSt);

            // Nút xác nhận nhận thưởng -> Chiếu video -> Sang nhiệm vụ hồi tiếp
            bool hasVideo = pendingVideoCodes != null && pendingVideoCodes.Length > 0;
            string confirmLabel = hasVideo
                ? "NHẬN PHẦN THƯỞNG & XEM VIDEO CHUYỂN HỒI  ➜"
                : "NHẬN PHẦN THƯỞNG & TIẾP TỤC NHIỆM VỤ  ➜";

            if (GUI.Button(new Rect(x + (w - 430f) * 0.5f, y + h - 72f, 430f, 46f), confirmLabel, goldBtn))
            {
                ConfirmRewardAndPlayVideos();
            }
        }

        private void DrawSkillAndMemoryBoard(float sw, float sh)
        {
            float w = 920f, h = 560f;
            float x = (sw - w) * 0.5f, y = (sh - h) * 0.5f;

            var save = SaveService.Instance;
            int pts = save.Data.skillPoints;

            Return72VintageFrame.DrawFrameWithHeader(
                new Rect(x, y, w, h),
                $"BẢNG KỸ NĂNG CHIẾN SĨ & MẢNH KÝ ỨC RỜI RẠC   (ĐIỂM KỸ NĂNG: {pts})",
                vnFont,
                CloseSkillBoard,
                out GUIStyle goldBtn,
                out GUIStyle darkBtn,
                out GUIStyle footerBtn);

            // Cột trái: 4 Kỹ năng nâng cấp
            Rect leftCol = new Rect(x + 24f, y + 62f, 436f, h - 132f);
            GUI.DrawTexture(leftCol, Return72VintageFrame.InnerFrameTex);

            var colHeadSt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            colHeadSt.normal.textColor = new Color(0.98f, 0.86f, 0.48f, 1f);
            GUI.Label(new Rect(leftCol.x + 14f, leftCol.y + 8f, 408f, 24f), $"KỸ NĂNG CHIẾN ĐẤU & SINH TỒN (Điểm hiện có: {pts})", colHeadSt);

            var nameSt = new GUIStyle(colHeadSt) { fontSize = 13 };
            var descSt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 12,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true
            };
            descSt.normal.textColor = new Color(0.88f, 0.88f, 0.84f, 0.96f);

            float sy = leftCol.y + 38f;
            for (int i = 0; i < Skills.Length; i++)
            {
                var sk = Skills[i];
                int lv = save.GetSkillLevel(sk.Index);
                Rect cardR = new Rect(leftCol.x + 10f, sy, leftCol.width - 20f, 92f);
                GUI.DrawTexture(cardR, cardHighlightTex);

                string pips = "";
                for (int p = 0; p < 3; p++) pips += p < lv ? "★ " : "☆ ";

                GUI.Label(new Rect(cardR.x + 10f, cardR.y + 6f, 285f, 20f), $"{sk.Title}   [{pips.TrimEnd()}]", nameSt);
                GUI.Label(new Rect(cardR.x + 10f, cardR.y + 28f, 290f, 56f), sk.EffectPerLevel, descSt);

                Rect upR = new Rect(cardR.xMax - 114f, cardR.y + 24f, 104f, 42f);
                if (lv >= 3)
                {
                    GUI.enabled = false;
                    GUI.Button(upR, "TỐI ĐA", darkBtn);
                    GUI.enabled = true;
                }
                else if (pts > 0)
                {
                    if (GUI.Button(upR, "NÂNG (+1)", goldBtn))
                    {
                        if (save.TryUpgradeSkill(sk.Index))
                        {
                            AudioManager.Instance?.PlayRelicPickupCue();
                            var pc = FindAnyObjectByType<PlayerController>();
                            pc?.GetComponent<PlayerSurvivalStats>()?.ResetFullHealthAndStamina();
                        }
                    }
                }
                else
                {
                    GUI.enabled = false;
                    GUI.Button(upR, $"Cấp {lv}/3", darkBtn);
                    GUI.enabled = true;
                }

                sy += 98f;
            }

            // Cột phải: Bộ sưu tập Mảnh ký ức rời rạc
            Rect rightCol = new Rect(x + 472f, y + 62f, 424f, h - 132f);
            GUI.DrawTexture(rightCol, Return72VintageFrame.InnerFrameTex);

            int unlockedCount = 0;
            for (int i = 0; i < Fragments.Length; i++)
            {
                if (save.HasMemoryFragment(Fragments[i].FragmentId)) unlockedCount++;
            }

            GUI.Label(
                new Rect(rightCol.x + 14f, rightCol.y + 8f, 396f, 24f),
                $"MẢNH KÝ ỨC RỜI RẠC ĐÃ THU THẬP ({unlockedCount}/{Fragments.Length})",
                colHeadSt);

            float fy = rightCol.y + 38f;
            for (int i = 0; i < Fragments.Length; i++)
            {
                var fg = Fragments[i];
                bool unlocked = save.HasMemoryFragment(fg.FragmentId);
                bool sel = selectedFragmentIdx == i;
                string rowLabel = unlocked
                    ? $"✓ {fg.ActBadge}: {fg.Title}"
                    : $"🔒 {fg.ActBadge}: (Chưa thu thập)";

                if (GUI.Button(new Rect(rightCol.x + 10f, fy, rightCol.width - 20f, 34f), rowLabel, sel ? goldBtn : darkBtn))
                {
                    selectedFragmentIdx = i;
                }
                fy += 38f;
            }

            // Khung đọc chi tiết mảnh ký ức đang chọn
            var curFrag = Fragments[Mathf.Clamp(selectedFragmentIdx, 0, Fragments.Length - 1)];
            bool curUnlocked = save.HasMemoryFragment(curFrag.FragmentId);
            Rect detailR = new Rect(rightCol.x + 10f, fy + 6f, rightCol.width - 20f, rightCol.yMax - (fy + 16f));
            GUI.DrawTexture(detailR, cardHighlightTex);

            if (curUnlocked)
            {
                GUI.Label(new Rect(detailR.x + 12f, detailR.y + 8f, detailR.width - 24f, 22f), curFrag.Title, nameSt);
                var lblTag = new GUIStyle(descSt) { fontSize = 11, fontStyle = FontStyle.Italic };
                lblTag.normal.textColor = new Color(0.74f, 0.88f, 0.74f, 0.95f);
                GUI.Label(new Rect(detailR.x + 12f, detailR.y + 30f, detailR.width - 24f, 18f), $"[{curFrag.DocLabel}]", lblTag);

                var quoteSt = new GUIStyle(descSt) { fontSize = 13, fontStyle = FontStyle.Italic };
                quoteSt.normal.textColor = new Color(0.95f, 0.92f, 0.82f, 1f);
                GUI.Label(new Rect(detailR.x + 12f, detailR.y + 52f, detailR.width - 24f, detailR.height - 60f), curFrag.Excerpt, quoteSt);
            }
            else
            {
                var lockSt = new GUIStyle(descSt) { fontSize = 13, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
                lockSt.normal.textColor = new Color(0.76f, 0.74f, 0.68f, 0.92f);
                GUI.Label(new Rect(detailR.x + 16f, detailR.y + 12f, detailR.width - 32f, detailR.height - 24f), curFrag.UnlockHint, lockSt);
            }

            string closeTxt = returnToRewardAfterSkillBoard ? "QUAY LẠI BẢNG PHẦN THƯỞNG" : "ĐÓNG BẢNG KỸ NĂNG [K / ESC]";
            if (GUI.Button(new Rect(x + (w - 280f) * 0.5f, y + h - 56f, 280f, 40f), closeTxt, footerBtn))
            {
                CloseSkillBoard();
            }
        }
    }
}
