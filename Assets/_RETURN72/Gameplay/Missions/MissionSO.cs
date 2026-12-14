using System;
using System.Collections.Generic;
using RETURN72.Core;
using UnityEngine;

namespace RETURN72.Gameplay
{
    public enum MissionObjectiveType
    {
        StoryBeat = 0,
        Cutscene = 1,
        Choice = 2,
        Reach = 3,
        Interact = 4,
        Collect = 5
    }

    [Serializable]
    public class MissionObjectiveData
    {
        public string objectiveId = "obj_01";
        public MissionObjectiveType type = MissionObjectiveType.Reach;
        public string description = "";
        public string targetId = "";         // ItemId, InteractableId, FlagKey hoặc CutsceneId
        public Vector3 targetPosition;       // Dùng cho loại Reach
        public float reachRadius = 3.5f;
    }

    /// <summary>
    /// ScriptableObject nhiệm vụ theo docs/GAMEPLAY_SYSTEMS.md (mục 5):
    /// Hỗ trợ tuần tự / song song và đủ 6 loại mục tiêu: StoryBeat, Cutscene, Choice, Reach, Interact, Collect.
    /// </summary>
    [CreateAssetMenu(menuName = "RETURN72/Missions/Mission Definition", fileName = "Mission_New")]
    public class MissionSO : ScriptableObject
    {
        public string missionId = "Mission_A1_ChotThanhCo";
        public string missionTitle = "Giữ vững chốt Thành cổ";
        public bool sequentialObjectives = true;
        public string completionFlag = "mission_a1_completed";
        public string nextMissionId = "";
        public List<MissionObjectiveData> objectives = new List<MissionObjectiveData>();
    }

    /// <summary>
    /// Quản lý đánh giá tiến độ MissionSO, phát sự kiện qua EventBus và tự động lưu vào SaveService.
    /// </summary>
    [DisallowMultipleComponent]
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        private readonly Dictionary<string, MissionSO> missionRegistry = new Dictionary<string, MissionSO>(StringComparer.OrdinalIgnoreCase);
        private MissionSO activeMission;
        private int currentIndex;
        private Transform playerTransform;

        public MissionSO ActiveMission => activeMission;
        public int CurrentObjectiveIndex => currentIndex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_MissionManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<MissionManager>();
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
            RegisterDefaultMissions();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ItemCollectedEvent>(OnItemCollected);
            EventBus.Subscribe<ChoiceMadeEvent>(OnChoiceMade);
            EventBus.Subscribe<FlagChangedEvent>(OnFlagChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ItemCollectedEvent>(OnItemCollected);
            EventBus.Unsubscribe<ChoiceMadeEvent>(OnChoiceMade);
            EventBus.Unsubscribe<FlagChangedEvent>(OnFlagChanged);
        }

        public void RegisterMission(MissionSO mission)
        {
            if (mission == null || string.IsNullOrEmpty(mission.missionId)) return;
            missionRegistry[mission.missionId] = mission;
        }

        private void RegisterDefaultMissions()
        {
            // Tải thêm mọi MissionSO trong Resources nếu có
            var resMissions = Resources.LoadAll<MissionSO>("RETURN72Data");
            if (resMissions != null)
            {
                for (int i = 0; i < resMissions.Length; i++) RegisterMission(resMissions[i]);
            }

            // Nhiệm vụ mẫu Vertical Slice chuẩn theo docs/PROJECT_STRUCTURE.md & DEVELOPMENT_ROADMAP.md:
            // Nhặt chiếc bi đông móp A3 -> Trò chuyện & đưa ra lựa chọn 2 nhánh với Tiểu đội trưởng -> Tới vị trí chốt Cửa Đông / Cửa Tây
            if (!missionRegistry.ContainsKey("Mission_A1_KyUcBiDong"))
            {
                var m1 = ScriptableObject.CreateInstance<MissionSO>();
                m1.missionId = "Mission_A1_KyUcBiDong";
                m1.missionTitle = "Hồi 1: Kỷ vật người lính trinh sát";
                m1.sequentialObjectives = true;
                m1.completionFlag = "completed_Mission_A1_KyUcBiDong";
                m1.nextMissionId = "Mission_A2_HanhTrinh81NgayDem";
                m1.objectives = new List<MissionObjectiveData>
                {
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_collect_a3",
                        type = MissionObjectiveType.Collect,
                        description = "Nhận chiếc bi đông móp (Kỷ vật A3) từ anh Tín trong hầm Cửa Đông",
                        targetId = SaveService.AnchorCanteenItemId
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_talk_squad_leader",
                        type = MissionObjectiveType.Interact,
                        description = "Vào hầm Cửa Đông nhận lệnh của anh Tín",
                        targetId = "NPC_TieuDoiTruong"
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_binary_choice_1",
                        type = MissionObjectiveType.Choice,
                        description = "Ra tuyến gạch đổ cùng Bộ đội 1, 2 — Lựa chọn 01: kéo người hay nối dây",
                        targetId = "binary_choice_1_done",
                        targetPosition = new Vector3(41.0f, 0.2f, 55.6f)
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_activate_mp01",
                        type = MissionObjectiveType.Cutscene,
                        description = "Theo chỉ dẫn tới Điểm cuối Hồi 1 tại Cửa Đông Thành cổ (44, 52)",
                        targetId = "Act1_CuaDong",
                        targetPosition = new Vector3(44f, 0.2f, 52f),
                        reachRadius = 4.5f
                    }
                };
                RegisterMission(m1);
            }

            if (!missionRegistry.ContainsKey("Mission_A2_HanhTrinh81NgayDem"))
            {
                var m2 = ScriptableObject.CreateInstance<MissionSO>();
                m2.missionId = "Mission_A2_HanhTrinh81NgayDem";
                m2.missionTitle = "Hồi 2: Hầm Dinh Tỉnh Trưởng & Bến Vượt Thạch Hãn";
                m2.sequentialObjectives = true;
                m2.completionFlag = "completed_Mission_A2_HanhTrinh81NgayDem";
                m2.nextMissionId = "Mission_A3_GocDongBacVaCuaTay";
                m2.objectives = new List<MissionObjectiveData>
                {
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_activate_mp02",
                        type = MissionObjectiveType.Cutscene,
                        description = "Ra ngoài Cổng Tây tới MP-02 Hầm Dinh Tỉnh Trưởng (tái dựng)",
                        targetId = "Act2_HamDinhTinhTruong",
                        targetPosition = new Vector3(-102f, 0.2f, 44f),
                        reachRadius = 6.5f
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_act2_parcels",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Ra bến đò gặp Bộ đội 3, vác đủ ba kiện hàng về kho hầm",
                        targetId = "act2_parcels_all_delivered",
                        targetPosition = new Vector3(-143.4f, 0.1f, 57.2f),
                        reachRadius = 4.0f
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_act2_crossing",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Xuống thuyền cùng người dẫn đường qua sông Thạch Hãn",
                        targetId = "act2_crossing_done",
                        targetPosition = new Vector3(-143.4f, 0.1f, 57.2f),
                        reachRadius = 4.0f
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_act2_blackout",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Về kho hầm Dinh Tỉnh Trưởng",
                        targetId = "act2_medicine_found",
                        targetPosition = new Vector3(-102.2f, 0.1f, 42.6f),
                        reachRadius = 4.0f
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_rescue_wounded",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Đỡ đồng đội bị thương tại (-84, 48) đưa về Trạm phẫu thuật MP-02",
                        targetId = "rescued_wounded_comrade",
                        targetPosition = new Vector3(-84f, 0.1f, 48.5f),
                        reachRadius = 4.0f
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_collect_dendau",
                        type = MissionObjectiveType.Collect,
                        description = "Nhặt Chiếc đèn dầu tự chế dưới hầm phẫu thuật MP-02",
                        targetId = "Item_DenDauHam",
                        targetPosition = new Vector3(-101.2f, 0.85f, 40.2f)
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_talk_medic_lan",
                        type = MissionObjectiveType.Choice,
                        description = "Gặp Người chỉ huy ở gian trực ban — Lựa chọn 02: thuốc hay đạn",
                        targetId = "binary_choice_2_done",
                        targetPosition = new Vector3(-107.4f, 0.1f, 41.6f)
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_echo_mp03",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Theo chỉ dẫn tới Điểm cuối Hồi 2 tại Bến Vượt Sông Thạch Hãn (-142, 52)",
                        targetId = "activated_MP-03",
                        targetPosition = new Vector3(-142f, 0.1f, 52f),
                        reachRadius = 4.5f
                    }
                };
                RegisterMission(m2);
            }

            if (!missionRegistry.ContainsKey("Mission_A3_GocDongBacVaCuaTay"))
            {
                var m3 = ScriptableObject.CreateInstance<MissionSO>();
                m3.missionId = "Mission_A3_GocDongBacVaCuaTay";
                m3.missionTitle = "Hồi 3–4: Dấu tích Góc Đông Bắc & Cửa Tây";
                m3.sequentialObjectives = true;
                m3.completionFlag = "completed_Mission_A3_GocDongBacVaCuaTay";
                m3.objectives = new List<MissionObjectiveData>
                {
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_activate_mp04",
                        type = MissionObjectiveType.Cutscene,
                        description = "Tới MP-04 Góc Đông Bắc Thành cổ (42, 94) ghi nhận dấu tích 1972",
                        targetId = "Act3_GocDongBac",
                        targetPosition = new Vector3(42f, 0.2f, 94f)
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_act3_montage",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Mưa lũ: tát nước, chống cọc hầm, chia lương khô, thay chốt",
                        targetId = "act3_montage_done",
                        targetPosition = new Vector3(38.5f, 0.2f, 93.0f),
                        reachRadius = 6.0f
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_act3_hold",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Giữ hành lang tải thương trước Góc Đông Bắc",
                        targetId = "act3_hold_corridor_done",
                        targetPosition = new Vector3(40.5f, 0.2f, 85.5f),
                        reachRadius = 7.0f
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_act3_choice3",
                        type = MissionObjectiveType.Choice,
                        description = "Về hầm gặp Người chỉ huy — Lựa chọn 03: tổ liên lạc hay thương binh",
                        targetId = "binary_choice_3_done",
                        targetPosition = new Vector3(36.4f, 0.2f, 93.6f)
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_act3_notebook",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Ra Cửa Tây gặp Duyên",
                        targetId = "act3_duyen_notebook",
                        targetPosition = new Vector3(-40.6f, 0.2f, 50.4f),
                        reachRadius = 4.0f
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "obj_closure_mp05",
                        type = MissionObjectiveType.Cutscene,
                        description = "Theo chỉ dẫn tới Điểm cuối Hồi 3 tại Cửa Tây (-44, 52) tổng kết hành trình",
                        targetId = "Act4_CuaTay_Closure",
                        targetPosition = new Vector3(-44f, 0.2f, 52f),
                        reachRadius = 4.5f
                    }
                };
                RegisterMission(m3);
            }

            if (!missionRegistry.ContainsKey("Mission_Mode_TrinhSat"))
            {
                var mRecon = ScriptableObject.CreateInstance<MissionSO>();
                mRecon.missionId = "Mission_Mode_TrinhSat";
                mRecon.missionTitle = "Trinh sát thực địa Thành cổ 1972";
                mRecon.sequentialObjectives = false;
                mRecon.completionFlag = "completed_Mission_Mode_TrinhSat";
                mRecon.objectives = new List<MissionObjectiveData>
                {
                    new MissionObjectiveData
                    {
                        objectiveId = "recon_cua_dong",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Trinh sát & báo tọa độ M48/M113 địch ngoài cầu Cửa Đông",
                        targetId = "scouted_Recon_CuaDong",
                        targetPosition = new Vector3(41.8f, 0.2f, 46.8f)
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "recon_hanh_cung",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Quan sát khu Hành Cung & Dinh Tuần Phủ đổ nát",
                        targetId = "scouted_Recon_HanhCung",
                        targetPosition = new Vector3(-2.5f, 0.2f, 38.5f)
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "recon_ben_vuot",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Trinh sát tuyến đò tiếp viện vượt sông Thạch Hãn",
                        targetId = "scouted_Recon_BenVuot",
                        targetPosition = new Vector3(-139.0f, 0.2f, 47.5f)
                    }
                };
                RegisterMission(mRecon);
            }

            if (!missionRegistry.ContainsKey("Mission_Mode_DongDoi"))
            {
                var mComrade = ScriptableObject.CreateInstance<MissionSO>();
                mComrade.missionId = "Mission_Mode_DongDoi";
                mComrade.missionTitle = "Đồng đội: Giải cứu thương binh & Tiếp tế";
                mComrade.sequentialObjectives = true;
                mComrade.completionFlag = "completed_Mission_Mode_DongDoi";
                mComrade.objectives = new List<MissionObjectiveData>
                {
                    new MissionObjectiveData
                    {
                        objectiveId = "comrade_rescue_wounded",
                        type = MissionObjectiveType.StoryBeat,
                        description = "Đỡ đồng đội bị thương tại (-84, 48) đưa về Trạm phẫu thuật MP-02",
                        targetId = "rescued_wounded_comrade",
                        targetPosition = new Vector3(-84f, 0.2f, 48.5f)
                    },
                    new MissionObjectiveData
                    {
                        objectiveId = "comrade_report_lan",
                        type = MissionObjectiveType.Interact,
                        description = "Báo cáo tình hình thương binh cho Bộ đội nữ 1 ở gian phẫu thuật hầm MP-02",
                        targetId = "NPC_BoDoiNu1",   // Y tá Lan đã thay bằng Bộ đội nữ 1 (H2-10); NpcCharacter ghi interacted_NPC_BoDoiNu1
                        targetPosition = new Vector3(-103.5f, 0.2f, 46.2f)
                    }
                };
                RegisterMission(mComrade);
            }
        }

        public bool IsOnFinalActObjective()
        {
            if (activeMission == null || activeMission.objectives == null || activeMission.objectives.Count == 0)
                return false;
            return currentIndex == activeMission.objectives.Count - 1 &&
                   (activeMission.missionId == "Mission_A1_KyUcBiDong" ||
                    activeMission.missionId == "Mission_A2_HanhTrinh81NgayDem" ||
                    activeMission.missionId == "Mission_A3_GocDongBacVaCuaTay");
        }

        public Vector3? GetCurrentObjectiveWorldPosition()
        {
            if (activeMission == null || activeMission.objectives == null || currentIndex >= activeMission.objectives.Count)
                return null;

            var obj = activeMission.objectives[currentIndex];
            if (obj == null) return null;

            if (obj.objectiveId == "obj_rescue_wounded" &&
                playerTransform != null &&
                playerTransform.GetComponent<RETURN72.Player.PlayerSurvivalStats>()?.IsCarryingComrade == true)
            {
                return WoundedComradeCarry.SurgicalCotDropPos;
            }

            if (obj.targetPosition.sqrMagnitude > 0.1f)
            {
                return obj.targetPosition;
            }

            if (!string.IsNullOrEmpty(obj.targetId))
            {
                for (int i = 0; i < Interactable.ActiveInteractables.Count; i++)
                {
                    var inter = Interactable.ActiveInteractables[i];
                    if (inter != null && inter.InteractableId == obj.targetId)
                    {
                        return inter.transform.position;
                    }
                }
            }
            return null;
        }

        public void RestoreActiveMissionFromSave()
        {
            var data = SaveService.Instance.Data;
            if (!string.IsNullOrEmpty(data.activeMissionId) && missionRegistry.TryGetValue(data.activeMissionId, out var savedMission))
            {
                activeMission = savedMission;
                currentIndex = Mathf.Clamp(data.activeObjectiveIndex, 0, Mathf.Max(0, savedMission.objectives.Count - 1));
                PublishCurrentState(isStart: true);
            }
        }

        public void StartMissionById(string missionId, bool allowReplay = false)
        {
            if (string.IsNullOrEmpty(missionId) || !missionRegistry.TryGetValue(missionId, out var m)) return;
            if (!allowReplay && SaveService.Instance.Data.completedMissionIds.Contains(missionId)) return;

            activeMission = m;
            currentIndex = 0;
            SaveService.Instance.Data.activeMissionId = m.missionId;
            SaveService.Instance.Data.activeObjectiveIndex = 0;

            // Bỏ qua các bước mục tiêu đã thỏa sẵn (ví dụ người chơi đã nhặt bi đông A3 trước khi nhận nhiệm vụ!)
            AdvanceSatisfiedObjectives();
            PublishCurrentState(isStart: true);
        }

        private void OnItemCollected(ItemCollectedEvent e) => AdvanceSatisfiedObjectives();
        private void OnChoiceMade(ChoiceMadeEvent e) => AdvanceSatisfiedObjectives();
        private void OnFlagChanged(FlagChangedEvent e) => AdvanceSatisfiedObjectives();

        private void Update()
        {
            if (activeMission == null) return;
            if (playerTransform == null)
            {
                var pc = FindAnyObjectByType<RETURN72.Player.PlayerController>();
                if (pc != null) playerTransform = pc.transform;
            }
            AdvanceSatisfiedObjectives();
        }

        private void AdvanceSatisfiedObjectives()
        {
            if (activeMission == null || activeMission.objectives == null) return;

            bool progressed = false;
            while (currentIndex < activeMission.objectives.Count && IsObjectiveSatisfied(activeMission.objectives[currentIndex]))
            {
                currentIndex++;
                progressed = true;
            }

            if (currentIndex >= activeMission.objectives.Count)
            {
                CompleteActiveMission();
            }
            else if (progressed)
            {
                SaveService.Instance.Data.activeObjectiveIndex = currentIndex;
                SaveService.Instance.SaveToDisk(playerTransform);
                PublishCurrentState(isStart: false);
            }
        }

        private bool IsObjectiveSatisfied(MissionObjectiveData obj)
        {
            if (obj == null) return true;
            var save = SaveService.Instance;

            // Ba điểm cuối của Hồi 1, Hồi 2, Hồi 3: không dùng chòm sáng, chỉ cần đi theo chỉ dẫn đến Điểm cuối
            // (hoặc bấm tương tác tại điểm cuối) sau khi đã xong các bước trước của Hồi.
            if (obj.objectiveId == "obj_activate_mp01")
            {
                if (save.GetFlag("act1_endpoint_reached")) return true;
                if (save.GetFlag("binary_choice_1_done") && IsPlayerWithinReach(obj))
                {
                    save.SetFlag("act1_endpoint_reached", true);
                    save.SetFlag("cutscene_" + obj.targetId, true);
                    return true;
                }
                return false;
            }
            if (obj.objectiveId == "obj_echo_mp03")
            {
                if (save.GetFlag(obj.targetId)) return true;
                if (save.GetFlag("binary_choice_2_done") && IsPlayerWithinReach(obj))
                {
                    save.SetFlag(obj.targetId, true);
                    return true;
                }
                return false;
            }
            if (obj.objectiveId == "obj_closure_mp05")
            {
                if (save.GetFlag("cutscene_" + obj.targetId) || save.GetFlag("act3_endpoint_reached")) return true;
                if (save.GetFlag("act3_duyen_notebook") && IsPlayerWithinReach(obj))
                {
                    save.SetFlag("act3_endpoint_reached", true);
                    return true;
                }
                return false;
            }

            switch (obj.type)
            {
                case MissionObjectiveType.Collect:
                    return save.HasItem(obj.targetId);

                case MissionObjectiveType.Interact:
                    return save.GetFlag("interacted_" + obj.targetId);

                case MissionObjectiveType.Choice:
                case MissionObjectiveType.StoryBeat:
                    return save.GetFlag(obj.targetId);

                case MissionObjectiveType.Cutscene:
                    return save.GetFlag("cutscene_" + obj.targetId);

                case MissionObjectiveType.Reach:
                    return IsPlayerWithinReach(obj);

                default:
                    return false;
            }
        }

        private bool IsPlayerWithinReach(MissionObjectiveData obj)
        {
            if (playerTransform == null || obj == null) return false;
            float r = obj.reachRadius > 0.5f ? obj.reachRadius : 4.2f;
            Vector2 a = new Vector2(playerTransform.position.x, playerTransform.position.z);
            Vector2 b = new Vector2(obj.targetPosition.x, obj.targetPosition.z);
            return Vector2.Distance(a, b) <= r;
        }

        private void CompleteActiveMission()
        {
            var finished = activeMission;
            activeMission = null;

            var save = SaveService.Instance;
            if (!save.Data.completedMissionIds.Contains(finished.missionId))
            {
                save.Data.completedMissionIds.Add(finished.missionId);
            }
            if (!string.IsNullOrEmpty(finished.completionFlag))
            {
                save.SetFlag(finished.completionFlag, true);
            }
            save.Data.activeMissionId = "";
            save.Data.activeObjectiveIndex = 0;
            save.SaveToDisk(playerTransform);

            EventBus.Publish(new MissionCompletedEvent
            {
                MissionId = finished.missionId,
                MissionTitle = finished.missionTitle,
                CompletionFlag = finished.completionFlag
            });

            // Hiện Bảng Hoàn Thành & Nhận Phần Thưởng (+Điểm Kỹ Năng & +1 Mảnh Ký Ức Rời Rạc)
            // -> Chiếu Video chuyển hồi -> Sang nhiệm vụ Hồi tiếp theo!
            RETURN72.UI.PlayerSkillAndMemoryUI.HandleMissionCompletedFlow(finished, () =>
            {
                if (!string.IsNullOrEmpty(finished.nextMissionId))
                {
                    StartMissionById(finished.nextMissionId);
                }
            });
        }

        private void PublishCurrentState(bool isStart)
        {
            if (activeMission == null || currentIndex >= activeMission.objectives.Count) return;
            string objText = activeMission.objectives[currentIndex].description;

            if (isStart)
            {
                EventBus.Publish(new MissionStartedEvent
                {
                    MissionId = activeMission.missionId,
                    MissionTitle = activeMission.missionTitle,
                    CurrentObjectiveText = objText
                });
            }
            else
            {
                EventBus.Publish(new ObjectiveUpdatedEvent
                {
                    MissionId = activeMission.missionId,
                    ObjectiveIndex = currentIndex,
                    ObjectiveText = objText
                });
            }
        }
    }
}
