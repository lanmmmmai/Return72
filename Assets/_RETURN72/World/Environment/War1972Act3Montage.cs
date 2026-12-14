using System;
using System.Collections.Generic;
using RETURN72.Audio;
using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// Checklist H3-02: montage Hồi 3 ở Góc Đông Bắc — tát nước, gia cố hầm, chia lương khô, thay chốt.
    /// Người chơi vẫn điều khiển; trong lúc còn việc montage, pháo kích thưa đi (giảm combat).
    /// Mỗi việc làm một lần, có thay đổi nhìn thấy được. Cờ: act3_montage_{id}, act3_montage_done.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972Act3Montage : MonoBehaviour
    {
        public const string DoneFlag = "act3_montage_done";
        private const float CalmFactor = 1.8f;
        private const float AreaRadius = 16f;

        private class Task
        {
            public string Id;
            public string DoneNotice;
            public Interactable Inter;
            public Action OnDone;
            public RETURN72.Characters.DialogueGraphSO Lines;
        }

        private readonly List<Task> tasks = new List<Task>();
        private bool announced;
        private PlayerController player;

        /// <summary>Thêm một việc montage tại vị trí pos. onDone đổi cảnh (dựng cọc, hạ nước…), gọi cả khi nạp lại save.</summary>
        public void AddTask(string id, string verb, string doneNotice, Vector3 pos, Action onDone,
                            RETURN72.Characters.DialogueGraphSO lines = null)
        {
            var go = new GameObject("Montage_" + id);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var inter = go.AddComponent<Interactable>();
            inter.InteractableId = "Act3_Montage_" + id;
            inter.ActionVerb = verb;
            inter.MaxDistance = 2.6f;
            inter.Availability = EraAvailability.OnlyWar1972;
            var t = new Task { Id = id, DoneNotice = doneNotice, Inter = inter, OnDone = onDone, Lines = lines };
            inter.Interacted += _ => Complete(t, fromSave: false);
            tasks.Add(t);
            if (SaveService.Instance.GetFlag(FlagFor(id))) Complete(t, fromSave: true);
        }

        private static string FlagFor(string id) => "act3_montage_" + id;

        private void Complete(Task t, bool fromSave)
        {
            if (t.Inter == null || !t.Inter.enabled) return;
            t.Inter.enabled = false;
            t.OnDone?.Invoke();
            if (fromSave) return;

            SaveService.Instance.SetFlag(FlagFor(t.Id), true);
            AudioManager.Instance?.PlayRelicPickupCue();
            if (t.Lines != null) RETURN72.Characters.DialogueManager.Instance?.StartDialogue(t.Lines, "Act3_Montage_" + t.Id);
            int done = 0;
            foreach (var x in tasks) if (SaveService.Instance.GetFlag(FlagFor(x.Id))) done++;
            if (done >= tasks.Count)
            {
                SaveService.Instance.SetFlag(DoneFlag, true);
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Toàn: Góc này giữ thêm được một ngày.");
            }
            else
            {
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice($"{t.DoneNotice} ({done}/{tasks.Count})");
            }
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            SaveService.Instance.SaveToDisk(player != null ? player.transform : null);
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            bool montageTime = gm != null && gm.CurrentEra == TimelineEra.War1972 && gm.CurrentAct == 3 &&
                               !SaveService.Instance.GetFlag(DoneFlag);
            ArtilleryBarrageSystem.CalmIntervalFactor = montageTime ? CalmFactor : 1f;
            if (!montageTime || announced) return;

            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player == null) return;
            var p = player.transform.position;
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(transform.position.x, transform.position.z)) <= AreaRadius)
            {
                announced = true;
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Mưa lũ, hầm ngập — tát nước, gia cố hầm, chia lương khô, thay chốt.");
            }
        }

        private void OnDisable()
        {
            ArtilleryBarrageSystem.CalmIntervalFactor = 1f;
        }
    }
}
