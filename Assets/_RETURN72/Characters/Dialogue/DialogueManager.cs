using System.Collections.Generic;
using RETURN72.Core;
using RETURN72.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RETURN72.Characters
{
    /// <summary>
    /// Thực thi DialogueGraphSO và hiển thị khung hội thoại phụ đề tiếng Việt tôn nghiêm:
    /// - Hỗ trợ rẽ nhánh lựa chọn (gồm 3 lựa chọn nhị phân lưu vào SaveService).
    /// - Kiểm tra điều kiện cờ (ví dụ nhánh đặc biệt khi Hải đã nhặt Bi đông móp A3).
    /// </summary>
    [DisallowMultipleComponent]
    public class DialogueManager : MonoBehaviour
    {
        public static DialogueManager Instance { get; private set; }

        public bool IsDialogueOpen => activeGraph != null && activeNode != null;

        private DialogueGraphSO activeGraph;
        private DialogueNodeData activeNode;
        private string activeNpcId = "";

        private Texture2D boxBgTex;
        private Texture2D choiceBgTex;
        private Texture2D borderGoldTex;
        private Font vnFont;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_DialogueManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DialogueManager>();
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

        public void StartDialogue(DialogueGraphSO graph, string npcId = "")
        {
            if (graph == null || graph.nodes == null || graph.nodes.Count == 0) return;

            activeGraph = graph;
            activeNpcId = npcId ?? "";

            // Chọn node đầu tiên thỏa điều kiện cờ (ưu tiên entryNodeId, nếu không thỏa thì tìm node kế tiếp phù hợp)
            DialogueNodeData startNode = ResolveEligibleEntryNode(graph);
            if (startNode == null)
            {
                activeGraph = null;
                return;
            }

            EventBus.Publish(new DialogueStartedEvent { DialogueId = graph.dialogueId, NpcId = activeNpcId });
            EnterNode(startNode);
        }

        private static DialogueNodeData ResolveEligibleEntryNode(DialogueGraphSO graph)
        {
            var first = graph.FindNode(graph.entryNodeId);
            if (first != null && IsNodeConditionMet(first)) return first;

            for (int i = 0; i < graph.nodes.Count; i++)
            {
                if (IsNodeConditionMet(graph.nodes[i])) return graph.nodes[i];
            }
            return first;
        }

        private static bool IsNodeConditionMet(DialogueNodeData node)
        {
            if (node == null) return false;
            var save = SaveService.Instance;
            if (!string.IsNullOrEmpty(node.requiredFlag) && !save.GetFlag(node.requiredFlag)) return false;
            if (!string.IsNullOrEmpty(node.forbiddenFlag) && save.GetFlag(node.forbiddenFlag)) return false;
            return true;
        }

        private void EnterNode(DialogueNodeData node)
        {
            activeNode = node;
            if (node == null)
            {
                EndDialogue();
                return;
            }

            var save = SaveService.Instance;
            if (!string.IsNullOrEmpty(node.setFlagOnEnter))
            {
                save.SetFlag(node.setFlagOnEnter, true);
            }
            if (!string.IsNullOrEmpty(node.grantItemId))
            {
                HistoricalItemCatalog.GrantItemById(node.grantItemId);
            }
            if (!string.IsNullOrEmpty(node.startMissionId) && MissionManager.Instance != null)
            {
                MissionManager.Instance.StartMissionById(node.startMissionId);
            }
            if (!string.IsNullOrEmpty(node.triggerCutsceneId) && RETURN72.Narrative.TimelineCutsceneController.Instance != null)
            {
                RETURN72.Narrative.TimelineCutsceneController.Instance.PlayNamedCutscene(node.triggerCutsceneId);
            }

            save.RecordNpcDialogue(activeNpcId, node.nodeId);
            // Giọng của câu (giọng tạm hoặc giọng thu thật cùng mã); thiếu file thì giữ tiếng xì xào cũ.
            var voice = Return72VoiceKey.IsVoiced(node.speakerName) ? Return72VoiceKey.Load(node.subtitleText) : null;
            if (voice != null) RETURN72.Audio.AudioManager.Instance?.PlayVoiceLine(voice, Return72VoiceKey.PitchFor(node.speakerName));
            else if (!string.IsNullOrEmpty(node.speakerName)) RETURN72.Audio.AudioManager.Instance?.PlayVoiceCue();
            else RETURN72.Audio.AudioManager.Instance?.StopVoiceLine();
        }

        public void SelectChoice(int choiceIndex)
        {
            if (!IsDialogueOpen) return;
            var visibleChoices = GetVisibleChoices(activeNode);
            if (choiceIndex < 0 || choiceIndex >= visibleChoices.Count) return;

            var chosen = visibleChoices[choiceIndex];
            var save = SaveService.Instance;

            if (!string.IsNullOrEmpty(chosen.setFlagOnSelect))
            {
                save.SetFlag(chosen.setFlagOnSelect, true);
            }
            if (chosen.binaryChoiceSlot >= 1 && chosen.binaryChoiceSlot <= 3)
            {
                save.RecordBinaryChoice(chosen.binaryChoiceSlot, chosen.binaryBranchB, chosen.choiceLabel);
            }

            // Lock 01 (đã chốt: Hải có giọng): Hải đọc thành tiếng câu mình vừa chọn.
            var haiVoice = Return72VoiceKey.Load(chosen.choiceLabel);
            if (haiVoice != null) RETURN72.Audio.AudioManager.Instance?.PlayVoiceLine(haiVoice, Return72VoiceKey.PitchFor(Return72VoiceKey.HaiSpeaker), holdUntilDone: true);

            if (string.IsNullOrEmpty(chosen.nextNodeId))
            {
                EndDialogue();
            }
            else
            {
                EnterNode(activeGraph.FindNode(chosen.nextNodeId));
            }
        }

        public void AdvanceLinearNode()
        {
            if (!IsDialogueOpen) return;
            if (GetVisibleChoices(activeNode).Count > 0) return;

            if (string.IsNullOrEmpty(activeNode.nextNodeId))
            {
                EndDialogue();
            }
            else
            {
                var next = activeGraph.FindNode(activeNode.nextNodeId);
                if (next != null && !IsNodeConditionMet(next) && !string.IsNullOrEmpty(next.nextNodeId))
                {
                    next = activeGraph.FindNode(next.nextNodeId);
                }
                EnterNode(next);
            }
        }

        public void EndDialogue()
        {
            RETURN72.Audio.AudioManager.Instance?.StopVoiceLine();
            string dId = activeGraph != null ? activeGraph.dialogueId : "";
            string nId = activeNpcId;
            activeGraph = null;
            activeNode = null;
            activeNpcId = "";
            SaveService.Instance.SaveToDisk();
            EventBus.Publish(new DialogueEndedEvent { DialogueId = dId, NpcId = nId });
        }

        private static List<DialogueChoiceOption> GetVisibleChoices(DialogueNodeData node)
        {
            var list = new List<DialogueChoiceOption>();
            if (node?.choices == null) return list;
            for (int i = 0; i < node.choices.Count; i++)
            {
                var c = node.choices[i];
                if (c == null) continue;
                if (!string.IsNullOrEmpty(c.requiredFlag) && !SaveService.Instance.GetFlag(c.requiredFlag))
                    continue;
                list.Add(c);
            }
            return list;
        }

        private void Update()
        {
            if (!IsDialogueOpen) return;
            var kb = Keyboard.current;
            if (kb != null)
            {
                var choices = GetVisibleChoices(activeNode);
                if (choices.Count == 0 && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                {
                    AdvanceLinearNode();
                }
                else if (choices.Count > 0)
                {
                    if (kb.digit1Key.wasPressedThisFrame && choices.Count >= 1) SelectChoice(0);
                    else if (kb.digit2Key.wasPressedThisFrame && choices.Count >= 2) SelectChoice(1);
                }
            }
        }

        private void EnsureGuiTextures()
        {
            if (boxBgTex != null) return;
            vnFont = RETURN72.UI.Return72Fonts.Vietnamese(20);
            boxBgTex = MakeTex(new Color(0.06f, 0.07f, 0.08f, 0.90f));
            choiceBgTex = MakeTex(new Color(0.16f, 0.18f, 0.17f, 0.95f));
            borderGoldTex = MakeTex(new Color(0.76f, 0.66f, 0.42f, 0.85f));
        }

        private static Texture2D MakeTex(Color col)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, col);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            if (!IsDialogueOpen) return;
            EnsureGuiTextures();

            float s = Mathf.Max(0.45f, Screen.height / 720f);
            Matrix4x4 prevMat = GUI.matrix;
            Color prevCol = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float sw = Screen.width / s;
            float sh = 720f;
            float safeBottom = Mathf.Max(16f, Screen.safeArea.yMin / s + 10f);

            var choices = GetVisibleChoices(activeNode);
            bool showSubtitles = GameManager.Instance == null || GameManager.Instance.SubtitlesEnabled || choices.Count > 0;

            float boxW = Mathf.Clamp(sw * 0.78f, 680f, 980f);
            float boxH = 128f;
            float boxX = (sw - boxW) * 0.5f;
            float boxY = sh - safeBottom - boxH;

            // Vẽ các nút lựa chọn rẽ nhánh phía trên hộp thoại
            if (choices.Count > 0)
            {
                var chStyle = new GUIStyle(GUI.skin.button)
                {
                    font = vnFont,
                    fontSize = 17,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(20, 20, 6, 6)
                };
                chStyle.normal.background = choiceBgTex;
                chStyle.hover.background = borderGoldTex;
                chStyle.normal.textColor = new Color(0.96f, 0.90f, 0.72f, 1f);
                chStyle.hover.textColor = new Color(0.08f, 0.07f, 0.05f, 1f);

                for (int i = 0; i < choices.Count; i++)
                {
                    float cy = boxY - (choices.Count - i) * 52f - 10f;
                    Rect cr = new Rect(boxX + 40f, cy, boxW - 80f, 44f);
                    GUI.DrawTexture(new Rect(cr.x - 1f, cr.y - 1f, cr.width + 2f, cr.height + 2f), borderGoldTex);
                    if (GUI.Button(cr, $"{i + 1}. {choices[i].choiceLabel}", chStyle))
                    {
                        SelectChoice(i);
                        GUI.color = prevCol;
                        GUI.matrix = prevMat;
                        return;
                    }
                }
            }

            if (showSubtitles)
            {
                GUI.DrawTexture(new Rect(boxX - 1f, boxY - 1f, boxW + 2f, boxH + 2f), borderGoldTex);
                GUI.DrawTexture(new Rect(boxX, boxY, boxW, boxH), boxBgTex);

                var spkStyle = new GUIStyle(GUI.skin.label)
                {
                    font = vnFont,
                    fontSize = 19,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                spkStyle.normal.textColor = new Color(0.92f, 0.80f, 0.50f, 1f);
                GUI.Label(new Rect(boxX + 24f, boxY + 12f, boxW - 48f, 26f), activeNode.speakerName, spkStyle);

                var subStyle = new GUIStyle(GUI.skin.label)
                {
                    font = vnFont,
                    fontSize = 18,
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft
                };
                subStyle.normal.textColor = new Color(0.94f, 0.94f, 0.92f, 1f);
                GUI.Label(new Rect(boxX + 24f, boxY + 42f, boxW - 48f, 64f), activeNode.subtitleText, subStyle);
            }

            if (choices.Count == 0)
            {
                var nextBtn = new GUIStyle(GUI.skin.button)
                {
                    font = vnFont,
                    fontSize = 15,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                nextBtn.normal.background = borderGoldTex;
                nextBtn.normal.textColor = new Color(0.08f, 0.06f, 0.03f, 1f);

                if (GUI.Button(new Rect(boxX + boxW - 148f, boxY + boxH - 42f, 132f, 32f), "Tiếp tục >>", nextBtn))
                {
                    AdvanceLinearNode();
                }
            }

            GUI.color = prevCol;
            GUI.matrix = prevMat;
        }
    }

    /// <summary>
    /// Component NPC gắn trên đồng đội / nhân chứng lịch sử, kết nối Interactable với DialogueGraphSO.
    /// </summary>
    [DisallowMultipleComponent]
    public class NpcCharacter : MonoBehaviour
    {
        [SerializeField] private string npcId = "NPC_TieuDoiTruong";
        [SerializeField] private string displayName = "Tiểu đội trưởng Hùng";
        [SerializeField] private DialogueGraphSO dialogueGraph;
        [SerializeField] private EraAvailability eraAvailability = EraAvailability.OnlyWar1972;

        public void Configure(string id, string nameLabel, DialogueGraphSO graph, EraAvailability era)
        {
            npcId = id;
            displayName = nameLabel;
            dialogueGraph = graph;
            eraAvailability = era;
            SetupInteractable();
        }

        private void Start()
        {
            SetupInteractable();
        }

        private void SetupInteractable()
        {
            var inter = GetComponent<Interactable>();
            if (inter == null) inter = gameObject.AddComponent<Interactable>();
            inter.InteractableId = npcId;
            inter.ActionVerb = $"Trò chuyện với {displayName}";
            inter.MaxDistance = 2.5f;
            inter.Availability = eraAvailability;
            inter.Interacted -= OnInteracted;
            inter.Interacted += OnInteracted;
        }

        private void OnInteracted(RETURN72.Player.PlayerController player)
        {
            if (dialogueGraph != null && DialogueManager.Instance != null)
            {
                DialogueManager.Instance.StartDialogue(dialogueGraph, npcId);
            }
        }
    }
}
