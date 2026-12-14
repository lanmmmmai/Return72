using System;
using System.Collections.Generic;
using UnityEngine;

namespace RETURN72.Characters
{
    [Serializable]
    public class DialogueChoiceOption
    {
        public string choiceLabel = "";
        public string requiredFlag = "";
        public string setFlagOnSelect = "";
        [Tooltip("Nếu > 0 (1..3), lựa chọn này ghi nhận vào 1 trong 3 Lựa chọn Nhị phân (8 tổ hợp).")]
        public int binaryChoiceSlot = 0;
        public bool binaryBranchB = false;
        public string nextNodeId = "";
    }

    [Serializable]
    public class DialogueNodeData
    {
        public string nodeId = "start";
        public string speakerName = "";
        [TextArea(2, 5)]
        public string subtitleText = "";
        public string requiredFlag = "";
        public string forbiddenFlag = "";
        public string setFlagOnEnter = "";
        public string grantItemId = "";
        public string startMissionId = "";
        public string triggerCutsceneId = "";
        public string nextNodeId = ""; // Dùng khi không có lựa chọn rẽ nhánh
        public List<DialogueChoiceOption> choices = new List<DialogueChoiceOption>();
    }

    /// <summary>
    /// ScriptableObject hội thoại phân nhánh theo docs/GAMEPLAY_SYSTEMS.md (mục 4):
    /// Gồm lời thoại, lựa chọn rẽ nhánh, điều kiện kiểm tra cờ (Flag Condition) và hành động đặt cờ / trao vật phẩm.
    /// </summary>
    [CreateAssetMenu(menuName = "RETURN72/Dialogue/Dialogue Graph", fileName = "Dialogue_New")]
    public class DialogueGraphSO : ScriptableObject
    {
        public string dialogueId = "Dialogue_Default";
        public string entryNodeId = "start";
        public List<DialogueNodeData> nodes = new List<DialogueNodeData>();

        public DialogueNodeData FindNode(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (string.Equals(nodes[i].nodeId, id, StringComparison.OrdinalIgnoreCase))
                {
                    return nodes[i];
                }
            }
            return null;
        }
    }
}
