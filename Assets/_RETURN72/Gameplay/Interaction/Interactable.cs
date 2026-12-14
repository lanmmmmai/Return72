using System;
using System.Collections.Generic;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.Gameplay
{
    public enum EraAvailability
    {
        BothEras = 0,
        OnlyPresent2020s = 1,
        OnlyWar1972 = 2
    }

    /// <summary>
    /// Thành phần gắn lên bất kỳ vật thể nhặt được, Điểm Ký Ức, cửa hầm hoặc NPC (theo docs/GAMEPLAY_SYSTEMS.md):
    /// Phát hiện khi Hải đứng trong bán kính <= 2,5 m và hướng nhìn hợp lý (Dot Product >= minLookDot).
    /// </summary>
    [DisallowMultipleComponent]
    public class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> ActiveInteractables = new List<Interactable>();

        [SerializeField] private string interactableId = "";
        [SerializeField] private string actionVerb = "Tương tác";
        [SerializeField] private float maxDistance = 2.5f;
        [SerializeField, Range(-0.2f, 0.9f)] private float minLookDot = 0.35f;
        [SerializeField] private EraAvailability availability = EraAvailability.BothEras;
        [SerializeField] private Vector3 promptOffset = new Vector3(0f, 1.1f, 0f);

        public event Action<PlayerController> Interacted;

        public string InteractableId
        {
            get => interactableId;
            set => interactableId = value;
        }

        public string ActionVerb
        {
            get => actionVerb;
            set => actionVerb = value;
        }

        public float MaxDistance
        {
            get => maxDistance;
            set => maxDistance = Mathf.Clamp(value, 0.5f, 5.0f);
        }

        public float MinLookDot
        {
            get => minLookDot;
            set => minLookDot = value;
        }

        public EraAvailability Availability
        {
            get => availability;
            set => availability = value;
        }

        public Vector3 PromptWorldPosition => transform.position + promptOffset;

        private void OnEnable()
        {
            if (!ActiveInteractables.Contains(this))
            {
                ActiveInteractables.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveInteractables.Remove(this);
        }

        public bool IsAvailableInCurrentEra()
        {
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy) return false;
            if (availability == EraAvailability.BothEras || GameManager.Instance == null) return true;
            if (availability == EraAvailability.OnlyPresent2020s) return GameManager.Instance.CurrentEra == TimelineEra.Present2020s;
            return GameManager.Instance.CurrentEra == TimelineEra.War1972;
        }

        public void TriggerInteract(PlayerController player)
        {
            if (!IsAvailableInCurrentEra()) return;
            Interacted?.Invoke(player);
            if (!string.IsNullOrEmpty(interactableId))
            {
                SaveService.Instance.SetFlag("interacted_" + interactableId, true);
            }
        }
    }

    /// <summary>
    /// Quét các Interactable quanh Hải mỗi khung hình (khoảng cách <= 2,5 m + Dot Product hướng nhìn)
    /// và phát InteractionPromptEvent để HUD hiển thị gợi ý "[E] ..." hoặc nút cảm ứng trên iPhone.
    /// </summary>
    [DisallowMultipleComponent]
    public class InteractionDetector : MonoBehaviour
    {
        public static InteractionDetector Instance { get; private set; }
        public static Interactable CurrentBest { get; private set; }

        private Transform playerTransform;
        private Camera mainCam;
        private Interactable lastPublished;
        private string lastPromptText = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureDetector()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_InteractionDetector");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<InteractionDetector>();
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
            if (GameManager.Instance != null &&
                (GameManager.Instance.State == GameState.Paused || GameManager.Instance.State == GameState.Cutscene))
            {
                SetBest(null);
                return;
            }

            if (RETURN72.Characters.DialogueManager.Instance != null && RETURN72.Characters.DialogueManager.Instance.IsDialogueOpen)
            {
                SetBest(null);
                return;
            }

            if (playerTransform == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) playerTransform = pc.transform;
            }
            if (mainCam == null) mainCam = Camera.main;

            if (playerTransform == null)
            {
                SetBest(null);
                return;
            }

            Vector3 pPos = playerTransform.position;
            Vector3 lookFwd = mainCam != null
                ? Vector3.ProjectOnPlane(mainCam.transform.forward, Vector3.up).normalized
                : playerTransform.forward;
            if (lookFwd.sqrMagnitude < 0.001f) lookFwd = playerTransform.forward;

            Interactable best = null;
            float bestScore = -999f;

            for (int i = 0; i < Interactable.ActiveInteractables.Count; i++)
            {
                var item = Interactable.ActiveInteractables[i];
                if (item == null || !item.IsAvailableInCurrentEra()) continue;

                Vector3 delta = item.transform.position - pPos;
                float horizDist = new Vector2(delta.x, delta.z).magnitude;
                if (horizDist > item.MaxDistance || Mathf.Abs(delta.y) > 2.8f) continue;

                Vector3 dirXZ = new Vector3(delta.x, 0f, delta.z);
                float dot = dirXZ.sqrMagnitude > 0.01f
                    ? Mathf.Max(
                        Vector3.Dot(lookFwd, dirXZ.normalized),
                        Vector3.Dot(playerTransform.forward, dirXZ.normalized))
                    : 1f;

                // Khi đứng sát dưới 1,0m thì nới lỏng góc nhìn để người chơi dễ tương tác trên điện thoại
                if (horizDist > 1.0f && dot < item.MinLookDot) continue;

                float score = dot * 2.0f - (horizDist / item.MaxDistance);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = item;
                }
            }

            SetBest(best);
        }

        private void SetBest(Interactable target)
        {
            CurrentBest = target;
            bool isMobile = Application.isMobilePlatform || UnityEngine.InputSystem.Touchscreen.current != null;
            string prompt = target != null
                ? (isMobile ? $"Chạm [Tương tác]: {target.ActionVerb}" : $"[E] {target.ActionVerb}")
                : "";

            if (target != lastPublished || prompt != lastPromptText)
            {
                lastPublished = target;
                lastPromptText = prompt;
                EventBus.Publish(new InteractionPromptEvent
                {
                    Visible = target != null,
                    PromptLabel = prompt,
                    WorldPosition = target != null ? target.PromptWorldPosition : Vector3.zero
                });
            }
        }

        public static bool TryTriggerCurrentInteractable(PlayerController caller)
        {
            if (CurrentBest == null) return false;
            CurrentBest.TriggerInteract(caller);
            return true;
        }
    }
}
