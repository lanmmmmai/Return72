using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using RETURN72.Auth;
using UnityEngine;

namespace RETURN72.Core
{
    [Serializable]
    public class SaveFlagEntry
    {
        public string key;
        public bool value;
    }

    [Serializable]
    public class SaveNpcDialogueEntry
    {
        public string npcId;
        public string lastNodeId;
        public int interactionCount;
    }

    [Serializable]
    public class Return72SaveData
    {
        public int SaveVersion = 1;
        public string savedAtUtc = "";
        public string sceneName = "GB_Walls_Prototype";
        public int timelineEra = 0; // 0 = Present2020s, 1 = War1972
        public int currentAct = 1;  // Hồi 1..4

        // Vị trí & hướng nhìn của Hải
        public bool hasSavedTransform = false;
        public float playerPosX;
        public float playerPosY;
        public float playerPosZ;
        public float playerYaw;

        // Sức mang (tối đa 1 vũ khí chính + số ít băng đạn / lựu đạn)
        public string primaryWeaponId = "";
        public int ammoMagazines = 0;
        public int grenadeCount = 0;

        // Nhiệm vụ
        public string activeMissionId = "";
        public int activeObjectiveIndex = 0;
        public List<string> completedMissionIds = new List<string>();

        // Vật phẩm & Kỷ vật lịch sử (gồm chiếc bi đông móp Item_A3_BiDongMop)
        public List<string> collectedItemIds = new List<string>();

        // Cờ câu chuyện & 3 lựa chọn nhị phân (8 tổ hợp, không có điểm đạo đức)
        public List<SaveFlagEntry> storyFlags = new List<SaveFlagEntry>();

        // Trạng thái hội thoại của các NPC
        public List<SaveNpcDialogueEntry> npcStates = new List<SaveNpcDialogueEntry>();

        // Hệ thống Bảng Kỹ Năng & Mảnh Ký Ức Rời Rạc nhận được sau mỗi Hồi
        public int skillPoints = 0;
        public int skillEnduranceLevel = 0; // Bền bỉ hành quân (+Sinh lực/Sức người & tốc độ hồi)
        public int skillSupplyLevel = 0;    // Tiếp vận chiến hào (+Giới hạn băng đạn & lựu đạn)
        public int skillCoverLevel = 0;     // Bản lĩnh công sự (-Sát thương pháo/bom/đạn)
        public int skillMarksmanLevel = 0;  // Xạ thuật trinh sát (+Sát thương súng & lựu đạn)
        public List<string> memoryFragmentIds = new List<string>();
    }

    /// <summary>
    /// Lưu và đọc trạng thái người chơi tại Application.persistentDataPath/return72_save.json (có SaveVersion = 1).
    /// Đồng bộ tiến độ hai chiều với Return72AuthStore và bảng tiến độ Supabase đã có.
    /// </summary>
    public class SaveService
    {
        public const int CurrentSaveVersion = 1;
        public const string AnchorCanteenItemId = "Item_A3_BiDongMop";

        private static SaveService _instance;
        public static SaveService Instance => _instance ?? (_instance = new SaveService());

        public static string DefaultSaveFilePath => Path.Combine(Application.persistentDataPath, "return72_save.json");

        public string SaveFilePath { get; private set; }
        public Return72SaveData Data { get; private set; }

        private readonly Dictionary<string, bool> flagLookup = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public SaveService(string customPath = null)
        {
            SaveFilePath = string.IsNullOrEmpty(customPath) ? DefaultSaveFilePath : customPath;
            LoadFromDisk();
        }

        public void OverrideSavePathForTesting(string path)
        {
            SaveFilePath = string.IsNullOrEmpty(path) ? DefaultSaveFilePath : path;
            LoadFromDisk();
        }

        public bool HasSaveFile => File.Exists(SaveFilePath);

        public void ResetNewGame()
        {
            Data = new Return72SaveData
            {
                SaveVersion = CurrentSaveVersion,
                savedAtUtc = DateTime.UtcNow.ToString("o")
            };
            flagLookup.Clear();
        }

        public bool LoadFromDisk()
        {
            try
            {
                if (File.Exists(SaveFilePath))
                {
                    string json = File.ReadAllText(SaveFilePath, Encoding.UTF8);
                    var loaded = JsonUtility.FromJson<Return72SaveData>(json);
                    if (loaded != null)
                    {
                        MigrateIfNeeded(loaded);
                        Data = loaded;
                        RebuildFlagCache();
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RETURN72 SaveService] Không đọc được {SaveFilePath}, khởi tạo mới: {ex.Message}");
            }

            ResetNewGame();
            return false;
        }

        private static void MigrateIfNeeded(Return72SaveData d)
        {
            if (d.SaveVersion < 1) d.SaveVersion = CurrentSaveVersion;
            if (d.completedMissionIds == null) d.completedMissionIds = new List<string>();
            if (d.collectedItemIds == null) d.collectedItemIds = new List<string>();
            if (d.storyFlags == null) d.storyFlags = new List<SaveFlagEntry>();
            if (d.npcStates == null) d.npcStates = new List<SaveNpcDialogueEntry>();
            if (d.memoryFragmentIds == null) d.memoryFragmentIds = new List<string>();
            if (d.currentAct < 1 || d.currentAct > 4) d.currentAct = 1;
            d.skillPoints = Mathf.Max(0, d.skillPoints);
            d.skillEnduranceLevel = Mathf.Clamp(d.skillEnduranceLevel, 0, 3);
            d.skillSupplyLevel = Mathf.Clamp(d.skillSupplyLevel, 0, 3);
            d.skillCoverLevel = Mathf.Clamp(d.skillCoverLevel, 0, 3);
            d.skillMarksmanLevel = Mathf.Clamp(d.skillMarksmanLevel, 0, 3);
            int maxMags = 4 + d.skillSupplyLevel;
            int maxGrens = 2 + d.skillSupplyLevel;
            d.ammoMagazines = Mathf.Clamp(d.ammoMagazines, 0, maxMags);
            d.grenadeCount = Mathf.Clamp(d.grenadeCount, 0, maxGrens);
        }

        private void RebuildFlagCache()
        {
            flagLookup.Clear();
            if (Data?.storyFlags == null) return;
            for (int i = 0; i < Data.storyFlags.Count; i++)
            {
                var entry = Data.storyFlags[i];
                if (!string.IsNullOrEmpty(entry?.key))
                {
                    flagLookup[entry.key] = entry.value;
                }
            }
        }

        public void CaptureTransform(Transform haiTransform, string sceneName = null)
        {
            if (haiTransform != null)
            {
                Data.hasSavedTransform = true;
                Data.playerPosX = haiTransform.position.x;
                Data.playerPosY = haiTransform.position.y;
                Data.playerPosZ = haiTransform.position.z;
                Data.playerYaw = haiTransform.eulerAngles.y;
            }
            if (!string.IsNullOrEmpty(sceneName))
            {
                Data.sceneName = sceneName;
            }
        }

        public Vector3 GetSavedPosition() => new Vector3(Data.playerPosX, Data.playerPosY, Data.playerPosZ);

        public bool GetFlag(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return flagLookup.TryGetValue(key, out bool val) && val;
        }

        public void SetFlag(string key, bool value, bool publishEvent = true)
        {
            if (string.IsNullOrEmpty(key)) return;
            flagLookup[key] = value;

            bool found = false;
            for (int i = 0; i < Data.storyFlags.Count; i++)
            {
                if (string.Equals(Data.storyFlags[i].key, key, StringComparison.OrdinalIgnoreCase))
                {
                    Data.storyFlags[i].value = value;
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                Data.storyFlags.Add(new SaveFlagEntry { key = key, value = value });
            }

            if (publishEvent)
            {
                EventBus.Publish(new FlagChangedEvent { Key = key, Value = value });
            }
        }

        /// <summary>
        /// Ghi nhận 1 trong 3 lựa chọn nhị phân (choiceSlot = 1..3), tạo tối đa 8 tổ hợp cờ tâm lý, không tính điểm đạo đức.
        /// </summary>
        public void RecordBinaryChoice(int choiceSlot, bool branchB, string summaryText = "")
        {
            int slot = Mathf.Clamp(choiceSlot, 1, 3);
            string key = $"binary_choice_{slot}_branchB";
            string answeredKey = $"binary_choice_{slot}_done";
            SetFlag(key, branchB);
            SetFlag(answeredKey, true);
            EventBus.Publish(new ChoiceMadeEvent
            {
                ChoiceSlot = slot,
                FlagKey = key,
                ChosenBranchB = branchB,
                SummaryText = summaryText ?? ""
            });
        }

        /// <summary>Mã tổ hợp 0..7 của 3 lựa chọn nhị phân (phục vụ rẽ nhánh lời thoại tinh tế mà không đổi kết cục lịch sử).</summary>
        public int GetBinaryChoiceCombinationIndex()
        {
            int b0 = GetFlag("binary_choice_1_branchB") ? 1 : 0;
            int b1 = GetFlag("binary_choice_2_branchB") ? 2 : 0;
            int b2 = GetFlag("binary_choice_3_branchB") ? 4 : 0;
            return b0 | b1 | b2;
        }

        public bool HasItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            for (int i = 0; i < Data.collectedItemIds.Count; i++)
            {
                if (string.Equals(Data.collectedItemIds[i], itemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool AddItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || HasItem(itemId)) return false;
            Data.collectedItemIds.Add(itemId);
            SetFlag("has_" + itemId, true);
            return true;
        }

        public bool SetLoadout(string primaryWeapon, int magazines, int grenades)
        {
            // Sức mang cơ bản: 4 băng đạn + 2 lựu đạn, cộng thêm theo cấp kỹ năng Tiếp vận chiến hào
            int maxMags = 4 + Mathf.Clamp(Data.skillSupplyLevel, 0, 3);
            int maxGrens = 2 + Mathf.Clamp(Data.skillSupplyLevel, 0, 3);
            Data.primaryWeaponId = primaryWeapon ?? "";
            Data.ammoMagazines = Mathf.Clamp(magazines, 0, maxMags);
            Data.grenadeCount = Mathf.Clamp(grenades, 0, maxGrens);
            return true;
        }

        public void AddSkillPoints(int points)
        {
            if (points <= 0) return;
            Data.skillPoints += points;
        }

        public bool HasMemoryFragment(string fragmentId)
        {
            if (string.IsNullOrEmpty(fragmentId) || Data.memoryFragmentIds == null) return false;
            for (int i = 0; i < Data.memoryFragmentIds.Count; i++)
            {
                if (string.Equals(Data.memoryFragmentIds[i], fragmentId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool UnlockMemoryFragment(string fragmentId)
        {
            if (string.IsNullOrEmpty(fragmentId) || HasMemoryFragment(fragmentId)) return false;
            Data.memoryFragmentIds.Add(fragmentId);
            SetFlag("fragment_" + fragmentId, true);
            return true;
        }

        public int GetSkillLevel(int skillIndex)
        {
            switch (skillIndex)
            {
                case 0: return Data.skillEnduranceLevel;
                case 1: return Data.skillSupplyLevel;
                case 2: return Data.skillCoverLevel;
                case 3: return Data.skillMarksmanLevel;
                default: return 0;
            }
        }

        public bool TryUpgradeSkill(int skillIndex)
        {
            if (Data.skillPoints <= 0) return false;
            int lv = GetSkillLevel(skillIndex);
            if (lv >= 3) return false;

            Data.skillPoints--;
            switch (skillIndex)
            {
                case 0: Data.skillEnduranceLevel = lv + 1; break;
                case 1:
                    Data.skillSupplyLevel = lv + 1;
                    SetLoadout(
                        string.IsNullOrEmpty(Data.primaryWeaponId) ? "Súng trường" : Data.primaryWeaponId,
                        Data.ammoMagazines + 1,
                        Data.grenadeCount + 1);
                    break;
                case 2: Data.skillCoverLevel = lv + 1; break;
                case 3: Data.skillMarksmanLevel = lv + 1; break;
            }
            SaveToDisk();
            return true;
        }

        public void RecordNpcDialogue(string npcId, string lastNodeId)
        {
            if (string.IsNullOrEmpty(npcId)) return;
            for (int i = 0; i < Data.npcStates.Count; i++)
            {
                if (string.Equals(Data.npcStates[i].npcId, npcId, StringComparison.OrdinalIgnoreCase))
                {
                    Data.npcStates[i].lastNodeId = lastNodeId ?? "";
                    Data.npcStates[i].interactionCount++;
                    return;
                }
            }
            Data.npcStates.Add(new SaveNpcDialogueEntry
            {
                npcId = npcId,
                lastNodeId = lastNodeId ?? "",
                interactionCount = 1
            });
        }

        public SaveNpcDialogueEntry GetNpcState(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            for (int i = 0; i < Data.npcStates.Count; i++)
            {
                if (string.Equals(Data.npcStates[i].npcId, npcId, StringComparison.OrdinalIgnoreCase))
                    return Data.npcStates[i];
            }
            return null;
        }

        public void SaveToDisk(Transform haiTransform = null, string sceneName = null, bool syncCloud = true)
        {
            if (haiTransform != null || !string.IsNullOrEmpty(sceneName))
            {
                CaptureTransform(haiTransform, sceneName);
            }

            Data.SaveVersion = CurrentSaveVersion;
            Data.savedAtUtc = DateTime.UtcNow.ToString("o");

            string dir = Path.GetDirectoryName(SaveFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonUtility.ToJson(Data, true);
            File.WriteAllText(SaveFilePath, json, Encoding.UTF8);

            if (syncCloud)
            {
                _ = SyncWithAuthAndSupabaseAsync();
            }
        }

        public async Task<bool> SyncWithAuthAndSupabaseAsync()
        {
            var auth = Return72AuthStore.Instance;
            if (auth.GetActiveAccount() == null) return false;

            string chapterLabel = $"Hồi {Data.currentAct} ({(Data.timelineEra == 1 ? "1972" : "Hiện tại")})";
            string checkpoint = string.IsNullOrEmpty(Data.activeMissionId) ? "free_roam" : Data.activeMissionId;
            string lastCompleted = Data.completedMissionIds.Count > 0
                ? Data.completedMissionIds[Data.completedMissionIds.Count - 1]
                : (HasItem(AnchorCanteenItemId) ? AnchorCanteenItemId : null);

            var res = auth.SaveActivePlayerProgress(
                chapter: chapterLabel,
                sceneName: Data.sceneName,
                checkpointId: checkpoint,
                playerPos: GetSavedPosition(),
                addPlayTimeSeconds: 5f,
                completedQuestId: lastCompleted
            );

            if (res.Success && !string.IsNullOrEmpty(Return72SupabaseClient.CurrentAccessToken))
            {
                return await Return72SupabaseClient.UpsertCloudSaveAsync(
                    Return72SupabaseClient.CurrentAccessToken,
                    Return72SupabaseClient.CurrentUserId,
                    res.Account
                );
            }
            return res.Success;
        }
    }
}
