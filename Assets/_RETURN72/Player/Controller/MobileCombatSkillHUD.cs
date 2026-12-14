using System.Collections.Generic;
using RETURN72.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace RETURN72.Player
{
    /// <summary>
    /// Giao diện điều khiển trinh sát & sinh tồn tôn nghiêm cho RETURN 72 (chuẩn Safe Area iPhone 15 Plus):
    /// - Đã loại bỏ hoàn toàn thanh máu nổi trên đầu, cấp độ [15], số sát thương bay lên và đếm hạ gục kiểu MOBA.
    /// - Giữ bố cục nút cảm ứng chuẩn mực: Joystick góc dưới trái; cụm nút Tương tác [E] / Nhảy / Cúi / Chạy góc dưới phải;
    ///   kéo nửa phải màn hình để xoay ThirdPersonCamera, chụm 2 ngón để zoom.
    /// - Phản hồi chấn động trầm mặc: thanh "Sức người" (Stamina) mảnh, thông tin "Sức mang", chớp đỏ sẫm mờ ở mép màn hình.
    /// - HUD Hồi 4: tự động ẩn thanh trạng thái và dòng nhiệm vụ, chỉ giữ gợi ý tương tác tối giản khi đứng gần vật thể.
    /// </summary>
    [DisallowMultipleComponent]
    public class MobileCombatSkillHUD : MonoBehaviour
    {
        public static MobileCombatSkillHUD Instance { get; private set; }
        public static Vector2 MoveInput { get; private set; }
        public static bool HudActive { get; private set; }
        public static bool SprintHeld { get; private set; }

        // Giữ struct tương thích nếu code cũ từng truyền danh sách đồng đội, nhưng KHÔNG vẽ thanh máu / cấp độ MOBA
        public class CombatUnit
        {
            public Transform transform;
            public string displayName;
            public int level;
            public float maxHp;
            public float hp;
            public bool isEnemy;
            public Vector3 homePos;
            public float patrolPhase;
        }

        private static bool pendingJumpPress;
        private static bool pendingCrouchToggle;
        private static bool pendingInteractPress;

        [Header("Tham chiếu Nhân vật & Camera")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Camera followCamera;
        [SerializeField] private bool showOnAwake = false;

        // Trạng thái cảm ứng Joystick & nút
        private int moveFingerId = -1;
        private int sprintFingerId = -1;
        private bool moveMouseActive = false;
        private Vector2 moveOrigin;
        private Vector2 moveKnob;

        // Trạng thái HUD nhận qua EventBus
        private float staminaRatio = 1f;
        private bool isStaminaExhausted = false;
        private string activeMissionTitle = "";
        private string activeObjectiveText = "";
        private bool hasNearbyInteractable = false;
        private string nearbyInteractPrompt = "";
        private float shockVignetteAlpha = 0f;
        private string subtleToastText = "";
        private float subtleToastTimer = 0f;
        private float fpsSmoothed = 60f;

        // Textures tông trầm bán thực tế, không viền vuông
        private Texture2D padOrbTex;
        private Texture2D knobOrbTex;
        private Texture2D mainBtnFrameTex;
        private Texture2D mainBtnHighlightTex;
        private Texture2D subBtnFrameTex;
        private Texture2D subBtnHighlightTex;
        private Texture2D iconInteractTex;
        private Texture2D iconJumpTex;
        private Texture2D iconCrouchTex;
        private Texture2D iconSprintTex;
        private Texture2D iconSettingsGearTex;
        private Texture2D pillDarkTex;
        private Texture2D staminaFillTex;
        private Texture2D edgeShockVignetteTex;
        private Texture2D miniMapWallTex;
        private Texture2D miniMapRiverTex;
        private Font vnFont;
        private bool miniMapExpanded;
        private bool showCombatGuideModal;
        private const string PrefSeenCombatGuide = "RETURN72_SEEN_GUIDE";

        private const float VirtualH = 720f;
        private static float StaticUiScale => Mathf.Max(0.45f, Screen.height / VirtualH);
        private float UiScale => StaticUiScale;
        private static float StaticSw => Screen.width / StaticUiScale;
        private float Sw => StaticSw;
        private float Sh => VirtualH;

        private static float StaticSafeLeft => Mathf.Max(18f, Screen.safeArea.xMin / StaticUiScale + 10f);
        private static float StaticSafeRight => Mathf.Max(18f, (Screen.width - Screen.safeArea.xMax) / StaticUiScale + 10f);
        private static float StaticSafeBottom => Mathf.Max(14f, Screen.safeArea.yMin / StaticUiScale + 8f);
        private float SafeLeft => StaticSafeLeft;
        private float SafeRight => StaticSafeRight;
        private float SafeTop => Mathf.Max(12f, (Screen.height - Screen.safeArea.yMax) / UiScale + 8f);
        private float SafeBottom => StaticSafeBottom;

        // ===== Tùy chỉnh điều khiển (Cài đặt > Điều khiển), lưu PlayerPrefs =====
        public const float MinButtonScale = 0.7f;
        public const float MaxButtonScale = 1.3f;
        private const string PrefButtonScale = "R72_BtnScale";
        private const string PrefPadOffX = "R72_PadOffX", PrefPadOffY = "R72_PadOffY";
        private const string PrefActOffX = "R72_ActOffX", PrefActOffY = "R72_ActOffY";
        private const string PrefShowFps = "R72_ShowFps";

        private static bool controlPrefsLoaded;
        private static float buttonScale = 1f;
        private static Vector2 movePadOffset;
        private static Vector2 actionClusterOffset;
        private static bool showFps = true;

        private static void EnsureControlPrefs()
        {
            if (controlPrefsLoaded) return;
            controlPrefsLoaded = true;
            buttonScale = Mathf.Clamp(PlayerPrefs.GetFloat(PrefButtonScale, 1f), MinButtonScale, MaxButtonScale);
            movePadOffset = new Vector2(PlayerPrefs.GetFloat(PrefPadOffX, 0f), PlayerPrefs.GetFloat(PrefPadOffY, 0f));
            actionClusterOffset = new Vector2(PlayerPrefs.GetFloat(PrefActOffX, 0f), PlayerPrefs.GetFloat(PrefActOffY, 0f));
            showFps = PlayerPrefs.GetInt(PrefShowFps, 1) == 1;
        }

        public static float ButtonScale { get { EnsureControlPrefs(); return buttonScale; } }
        public static bool ShowFps { get { EnsureControlPrefs(); return showFps; } }

        public static void SetButtonScale(float value)
        {
            EnsureControlPrefs();
            buttonScale = Mathf.Clamp(value, MinButtonScale, MaxButtonScale);
            PlayerPrefs.SetFloat(PrefButtonScale, buttonScale);
        }

        public static void SetShowFps(bool value)
        {
            EnsureControlPrefs();
            showFps = value;
            PlayerPrefs.SetInt(PrefShowFps, value ? 1 : 0);
        }

        /// <summary>Dời cụm joystick hoặc cụm nút hành động (dùng khi người chơi kéo thả trong chế độ Tùy chỉnh).</summary>
        public static void SetLayoutOffsets(Vector2 padOffset, Vector2 actionOffset)
        {
            EnsureControlPrefs();
            movePadOffset = padOffset;
            actionClusterOffset = actionOffset;
            PlayerPrefs.SetFloat(PrefPadOffX, padOffset.x);
            PlayerPrefs.SetFloat(PrefPadOffY, padOffset.y);
            PlayerPrefs.SetFloat(PrefActOffX, actionOffset.x);
            PlayerPrefs.SetFloat(PrefActOffY, actionOffset.y);
        }

        public static Vector2 MovePadOffset { get { EnsureControlPrefs(); return movePadOffset; } }
        public static Vector2 ActionClusterOffset { get { EnsureControlPrefs(); return actionClusterOffset; } }

        public static void ResetControlLayout()
        {
            SetButtonScale(1f);
            SetLayoutOffsets(Vector2.zero, Vector2.zero);
            PlayerPrefs.Save();
        }

        /// <summary>Vị trí mặc định (chưa dời) của tâm joystick và nút Tương tác, theo hệ tọa độ ảo cao 720.</summary>
        public static Vector2 DefaultMovePadCenter => new Vector2(StaticSafeLeft + 114f * ButtonScale, VirtualH - StaticSafeBottom - 114f * ButtonScale);
        public static Vector2 DefaultInteractCenter => new Vector2(StaticSw - StaticSafeRight - 94f * ButtonScale, VirtualH - StaticSafeBottom - 94f * ButtonScale);

        // Bố cục nút cảm ứng rộng rãi, nằm gọn trong Safe Area iPhone 15 Plus (có thể phóng to/thu nhỏ và dời vị trí)
        public static Vector2 StaticMovePadCenter => DefaultMovePadCenter + MovePadOffset;
        public static float MovePadRadius => 84f * ButtonScale;

        // Nút chính góc dưới phải: TƯƠNG TÁC (to rõ, sáng lên khi có vật thể <= 2,5 m)
        public static Vector2 StaticInteractCenter => DefaultInteractCenter + ActionClusterOffset;
        public static float InteractBtnRadius => 56f * ButtonScale;

        // 3 nút vòng cung quanh nút Tương tác: Nhảy, Cúi, Chạy (Sức người)
        public static Vector2 JumpOffset => new Vector2(-148f, 18f) * ButtonScale;
        public static Vector2 CrouchOffset => new Vector2(-108f, -98f) * ButtonScale;
        public static Vector2 SprintOffset => new Vector2(8f, -146f) * ButtonScale;
        public static float SubActionRadius => 43f * ButtonScale;

        private Vector2 MovePadCenter => StaticMovePadCenter;
        private Vector2 InteractBtnCenter => StaticInteractCenter;
        private Vector2 JumpBtnCenter => InteractBtnCenter + JumpOffset;
        private Vector2 CrouchBtnCenter => InteractBtnCenter + CrouchOffset;
        private Vector2 SprintBtnCenter => InteractBtnCenter + SprintOffset;
        private Vector2 FireBtnCenter => InteractBtnCenter + new Vector2(-214f, -86f) * ButtonScale;
        private Vector2 GrenadeBtnCenter => InteractBtnCenter + new Vector2(-118f, -196f) * ButtonScale;
        private float fireCooldownTimer;

        public static bool ConsumeJumpPress()
        {
            if (!pendingJumpPress) return false;
            pendingJumpPress = false;
            return true;
        }

        public static bool ConsumeCrouchToggle()
        {
            if (!pendingCrouchToggle) return false;
            pendingCrouchToggle = false;
            return true;
        }

        public static bool ConsumeInteractPress()
        {
            if (!pendingInteractPress) return false;
            pendingInteractPress = false;
            return true;
        }

        public static bool IsFingerUsedByControl(int fingerIndex)
        {
            if (Instance == null || !HudActive) return false;
            return fingerIndex == Instance.moveFingerId || fingerIndex == Instance.sprintFingerId;
        }

        public static bool IsScreenPointOverButton(Vector2 screenPosBottomLeft)
        {
            if (Instance == null || !HudActive) return false;
            Vector2 vp = Instance.ScreenToVirtual(screenPosBottomLeft);
            if (vp.y < Instance.SafeTop + 52f && vp.x > Instance.Sw - 360f) return true;
            float mapW = Instance.miniMapExpanded ? 236f : 132f;
            float mapH = Instance.miniMapExpanded ? 136f : 78f;
            Rect mapR = new Rect(Instance.Sw - Instance.SafeRight - mapW, Instance.SafeTop + 48f, mapW, mapH);
            if (mapR.Contains(vp)) return true;
            if (Vector2.Distance(vp, Instance.MovePadCenter) <= MovePadRadius) return true;
            if (Vector2.Distance(vp, Instance.InteractBtnCenter) <= InteractBtnRadius) return true;
            if (Vector2.Distance(vp, Instance.JumpBtnCenter) <= SubActionRadius) return true;
            if (Vector2.Distance(vp, Instance.CrouchBtnCenter) <= SubActionRadius) return true;
            if (Vector2.Distance(vp, Instance.SprintBtnCenter) <= SubActionRadius) return true;
            return false;
        }

        public static MobileCombatSkillHUD Activate(Transform player = null, Camera cam = null)
        {
            if (Instance == null)
            {
                var go = new GameObject("RETURN72_MobileSurvivalHUD");
                Instance = go.AddComponent<MobileCombatSkillHUD>();
            }
            if (player != null) Instance.playerTransform = player;
            if (cam != null) Instance.followCamera = cam;
            Instance.SetHudEnabled(true);
            return Instance;
        }

        public static void RegisterCombatUnits(List<CombatUnit> units)
        {
            // Giữ chữ ký hàm tương thích ngược nhưng không hiển thị thanh máu MOBA lệch tông
        }

        public void SetHudEnabled(bool active)
        {
            HudActive = active;
            enabled = active;
            if (!active)
            {
                MoveInput = Vector2.zero;
                SprintHeld = false;
                moveFingerId = -1;
                sprintFingerId = -1;
            }
            else
            {
                LocatePlayerAndCamera();
                if (GameManager.Instance != null) GameManager.Instance.SetState(GameState.Playing);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            HudActive = showOnAwake;
            if (!showOnAwake) enabled = false;
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            HudActive = true;
            LocatePlayerAndCamera();

            EventBus.Subscribe<PlayerStaminaEvent>(OnStaminaChanged);
            EventBus.Subscribe<InteractionPromptEvent>(OnInteractionPrompt);
            EventBus.Subscribe<MissionStartedEvent>(OnMissionStarted);
            EventBus.Subscribe<ObjectiveUpdatedEvent>(OnObjectiveUpdated);
            EventBus.Subscribe<MissionCompletedEvent>(OnMissionCompleted);
            EventBus.Subscribe<ItemCollectedEvent>(OnItemCollected);
            EventBus.Subscribe<PlayerShockFeedbackEvent>(OnShockFeedback);

            if (PlayerPrefs.GetInt(PrefSeenCombatGuide, 0) == 0 && !RETURN72.UI.SalyGuideUI.IsOpen)
            {
                showCombatGuideModal = false;
                PlayerPrefs.SetInt(PrefSeenCombatGuide, 1);
            }
        }

        private void OnDisable()
        {
            HudActive = false;
            MoveInput = Vector2.zero;
            SprintHeld = false;
            moveFingerId = -1;
            sprintFingerId = -1;

            EventBus.Unsubscribe<PlayerStaminaEvent>(OnStaminaChanged);
            EventBus.Unsubscribe<InteractionPromptEvent>(OnInteractionPrompt);
            EventBus.Unsubscribe<MissionStartedEvent>(OnMissionStarted);
            EventBus.Unsubscribe<ObjectiveUpdatedEvent>(OnObjectiveUpdated);
            EventBus.Unsubscribe<MissionCompletedEvent>(OnMissionCompleted);
            EventBus.Unsubscribe<ItemCollectedEvent>(OnItemCollected);
            EventBus.Unsubscribe<PlayerShockFeedbackEvent>(OnShockFeedback);
        }

        private void OnStaminaChanged(PlayerStaminaEvent e)
        {
            staminaRatio = e.StaminaRatio;
            isStaminaExhausted = e.IsExhausted;
        }

        private void OnInteractionPrompt(InteractionPromptEvent e)
        {
            hasNearbyInteractable = e.Visible;
            nearbyInteractPrompt = e.PromptLabel ?? "";
        }

        private void OnMissionStarted(MissionStartedEvent e)
        {
            activeMissionTitle = e.MissionTitle;
            activeObjectiveText = e.CurrentObjectiveText;
            ShowSubtleNotice($"Nhiệm vụ: {e.MissionTitle}");
        }

        private void OnObjectiveUpdated(ObjectiveUpdatedEvent e)
        {
            activeObjectiveText = e.ObjectiveText;
        }

        private void OnMissionCompleted(MissionCompletedEvent e)
        {
            activeObjectiveText = "Đã hoàn thành mục tiêu.";
            ShowSubtleNotice($"Hoàn thành: {e.MissionTitle}");
        }

        private void OnItemCollected(ItemCollectedEvent e)
        {
            ShowSubtleNotice($"Đã lưu giữ kỷ vật: {e.DisplayName}");
        }

        private void OnShockFeedback(PlayerShockFeedbackEvent e)
        {
            shockVignetteAlpha = Mathf.Clamp01(Mathf.Max(shockVignetteAlpha, e.Intensity * 0.85f));
        }

        public void ShowSubtleNotice(string text)
        {
            subtleToastText = text;
            subtleToastTimer = 3.0f;
        }

        private void LocatePlayerAndCamera()
        {
            if (followCamera == null)
            {
                followCamera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            }
            if (playerTransform == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) playerTransform = pc.transform;
            }
            if (followCamera != null && playerTransform != null)
            {
                var tpc = followCamera.GetComponent<ThirdPersonCamera>();
                if (tpc == null) tpc = followCamera.gameObject.AddComponent<ThirdPersonCamera>();
                tpc.Target = playerTransform;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f) fpsSmoothed = Mathf.Lerp(fpsSmoothed, 1f / dt, 0.08f);

            if (shockVignetteAlpha > 0f)
            {
                shockVignetteAlpha = Mathf.MoveTowards(shockVignetteAlpha, 0f, Time.deltaTime * 0.65f);
            }
            if (subtleToastTimer > 0f)
            {
                subtleToastTimer = Mathf.Max(0f, subtleToastTimer - Time.deltaTime);
            }

            if (GameManager.Instance != null &&
                (GameManager.Instance.State == GameState.Paused || GameManager.Instance.State == GameState.Cutscene))
            {
                MoveInput = Vector2.zero;
                SprintHeld = false;
                return;
            }

            // Đang mở hội thoại thì ẩn thao tác di chuyển
            if (RETURN72.Characters.DialogueManager.Instance != null && RETURN72.Characters.DialogueManager.Instance.IsDialogueOpen)
            {
                MoveInput = Vector2.zero;
                SprintHeld = false;
                return;
            }

            // Khung hướng dẫn Saly đang mở (không chơi): nút điều khiển ẩn, không nhận chạm.
            if (!ControlsVisible)
            {
                MoveInput = Vector2.zero;
                SprintHeld = false;
                moveFingerId = -1; sprintFingerId = -1; moveMouseActive = false;
                return;
            }

            if (fireCooldownTimer > 0f) fireCooldownTimer -= Time.unscaledDeltaTime;
            RETURN72.Gameplay.BattlefieldCombat1972.TickTimers(Time.deltaTime);
            if (RETURN72.Gameplay.BattlefieldCombat1972.CombatGraceTimer > 0f && !RETURN72.UI.SalyGuideUI.IsOpen)
            {
                RETURN72.Gameplay.BattlefieldCombat1972.CombatGraceTimer = Mathf.Max(0f, RETURN72.Gameplay.BattlefieldCombat1972.CombatGraceTimer - Time.deltaTime);
            }

            var kb = Keyboard.current;
            if (kb != null && GameManager.Instance != null &&
                GameManager.Instance.CurrentEra == TimelineEra.War1972 &&
                !GameManager.Instance.IsAct4MinimalHud)
            {
                if ((kb.fKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame) && fireCooldownTimer <= 0f)
                {
                    fireCooldownTimer = 0.18f;
                    RETURN72.Gameplay.BattlefieldCombat1972.FirePlayerRifle(playerTransform, followCamera);
                }
                else if (kb.gKey.wasPressedThisFrame && fireCooldownTimer <= 0f)
                {
                    fireCooldownTimer = 0.35f;
                    GrenadeButtonPressed();
                }
            }

            ProcessTouchAndMouseControls();
        }

        /// <summary>
        /// Nút/phím lựu đạn: lần 1 vào chế độ ngắm (hiện đường bay + điểm rơi), lần 2 ném vào điểm đang ngắm.
        /// Nếu mô hình chưa sẵn sàng thì ném ngay như cũ.
        /// </summary>
        private void GrenadeButtonPressed()
        {
            var pose = playerTransform != null ? playerTransform.GetComponent<PlayerWeaponPose>() : null;
            if (pose == null || !pose.IsBound)
            {
                RETURN72.Gameplay.BattlefieldCombat1972.ThrowPlayerGrenade(playerTransform, followCamera);
                return;
            }
            if (pose.GrenadeAiming) pose.ThrowAimedGrenade();
            else pose.BeginGrenadeAim();
        }

        private static bool GrenadeAimingNow =>
            PlayerWeaponPose.Active != null && PlayerWeaponPose.Active.GrenadeAiming;

        private Vector2 ScreenToVirtual(Vector2 screenPosBottomLeft)
        {
            float s = UiScale;
            return new Vector2(screenPosBottomLeft.x / s, (Screen.height - screenPosBottomLeft.y) / s);
        }

        private void ProcessTouchAndMouseControls()
        {
            if (Touch.activeTouches.Count > 0)
            {
                touchSeen = true;   // máy có màn cảm ứng: hiện lại nút chạm (chế độ Tự động)
                HandleMultiTouch();
                return;
            }

            SprintHeld = false;
            var mouse = Mouse.current;
            if (mouse == null) return;
            // Bản máy tính (không hiện nút chạm): chuột không lái joystick, dùng bàn phím.
            if (!TouchUiActive) { moveMouseActive = false; return; }

            Vector2 mousePos = mouse.position.ReadValue();
            if (moveMouseActive)
            {
                Vector2 vp = ScreenToVirtual(mousePos);
                UpdateMoveDrag(vp);
                if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
                {
                    moveMouseActive = false;
                    MoveInput = Vector2.zero;
                }
            }
            else if (mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 vp = ScreenToVirtual(mousePos);
                if (Vector2.Distance(vp, MovePadCenter) <= MovePadRadius)
                {
                    moveMouseActive = true;
                    moveOrigin = MovePadCenter;
                    UpdateMoveDrag(vp);
                }
                else if (Vector2.Distance(vp, InteractBtnCenter) <= InteractBtnRadius)
                {
                    pendingInteractPress = true;
                }
                else if (Vector2.Distance(vp, JumpBtnCenter) <= SubActionRadius)
                {
                    pendingJumpPress = true;
                }
                else if (Vector2.Distance(vp, CrouchBtnCenter) <= SubActionRadius)
                {
                    pendingCrouchToggle = true;
                }
            }
        }

        private void HandleMultiTouch()
        {
            bool foundMove = false;
            bool foundSprint = false;

            foreach (var t in Touch.activeTouches)
            {
                Vector2 vp = ScreenToVirtual(t.screenPosition);
                int fid = t.finger.index;

                if (fid == moveFingerId)
                {
                    foundMove = true;
                    UpdateMoveDrag(vp);
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                    {
                        moveFingerId = -1;
                        MoveInput = Vector2.zero;
                    }
                }
                else if (fid == sprintFingerId)
                {
                    foundSprint = true;
                    SprintHeld = true;
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                    {
                        sprintFingerId = -1;
                        SprintHeld = false;
                    }
                }
                else if (t.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    if (moveFingerId < 0 && Vector2.Distance(vp, MovePadCenter) <= MovePadRadius)
                    {
                        moveFingerId = fid;
                        moveOrigin = MovePadCenter;
                        UpdateMoveDrag(vp);
                        foundMove = true;
                    }
                    else if (Vector2.Distance(vp, InteractBtnCenter) <= InteractBtnRadius)
                    {
                        pendingInteractPress = true;
                    }
                    else if (Vector2.Distance(vp, JumpBtnCenter) <= SubActionRadius)
                    {
                        pendingJumpPress = true;
                    }
                    else if (Vector2.Distance(vp, CrouchBtnCenter) <= SubActionRadius)
                    {
                        pendingCrouchToggle = true;
                    }
                    else if (sprintFingerId < 0 && Vector2.Distance(vp, SprintBtnCenter) <= SubActionRadius)
                    {
                        sprintFingerId = fid;
                        SprintHeld = true;
                        foundSprint = true;
                    }
                    else if (GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972 && !GameManager.Instance.IsAct4MinimalHud)
                    {
                        if (Vector2.Distance(vp, FireBtnCenter) <= SubActionRadius && fireCooldownTimer <= 0f)
                        {
                            fireCooldownTimer = 0.18f;
                            RETURN72.Gameplay.BattlefieldCombat1972.FirePlayerRifle(playerTransform, followCamera);
                        }
                        else if (Vector2.Distance(vp, GrenadeBtnCenter) <= 36f * ButtonScale && fireCooldownTimer <= 0f)
                        {
                            fireCooldownTimer = 0.35f;
                            GrenadeButtonPressed();
                        }
                    }
                }
            }

            if (!foundMove && moveFingerId >= 0) { moveFingerId = -1; MoveInput = Vector2.zero; }
            if (!foundSprint && sprintFingerId >= 0) { sprintFingerId = -1; SprintHeld = false; }
        }

        private void UpdateMoveDrag(Vector2 vp)
        {
            Vector2 delta = vp - moveOrigin;
            Vector2 clamped = Vector2.ClampMagnitude(delta, MovePadRadius * 0.72f);
            moveKnob = moveOrigin + clamped;
            Vector2 norm = clamped / (MovePadRadius * 0.72f);
            MoveInput = norm.magnitude < 0.12f ? Vector2.zero : new Vector2(norm.x, -norm.y);
        }

        private void EnsureTextures()
        {
            if (padOrbTex != null) return;
            vnFont = RETURN72.UI.Return72Fonts.Vietnamese(20);

            padOrbTex = MakeJoystickPadWithArrowsTex(256);
            knobOrbTex = MakeGlossyKnobTex(128);
            mainBtnFrameTex = MakeTacticalButtonFrameTex(256, isMainButton: true, highlighted: false);
            mainBtnHighlightTex = MakeTacticalButtonFrameTex(256, isMainButton: true, highlighted: true);
            subBtnFrameTex = MakeTacticalButtonFrameTex(192, isMainButton: false, highlighted: false);
            subBtnHighlightTex = MakeTacticalButtonFrameTex(192, isMainButton: false, highlighted: true);

            iconInteractTex = MakeInteractHandGearIconTex(128);
            iconJumpTex = MakeJumpIconTex(128);
            iconCrouchTex = MakeCrouchIconTex(128);
            iconSprintTex = MakeSprintIconTex(128);
            iconSettingsGearTex = MakeSettingsGearIconTex(128);

            pillDarkTex = MakeCapsuleTex(256, 64, new Color(0.06f, 0.07f, 0.08f, 0.76f));
            staminaFillTex = MakeCapsuleTex(128, 32, new Color(0.78f, 0.70f, 0.46f, 0.95f));
            edgeShockVignetteTex = MakeEdgeVignetteTexture(256);
            miniMapWallTex = MakeCapsuleTex(16, 16, new Color(0.70f, 0.62f, 0.46f, 0.85f));
            miniMapRiverTex = MakeCapsuleTex(16, 16, new Color(0.24f, 0.44f, 0.56f, 0.55f));
        }

        private static Texture2D MakeJoystickPadWithArrowsTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            float rMax = half - 2f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / rMax;
                    float ny = (y - half) / rMax;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 1.0f) { px[y * size + x] = Color.clear; continue; }

                    float aa = Mathf.Clamp01((1.0f - r) * rMax * 0.85f);
                    Color c = new Color(0.06f, 0.08f, 0.10f, 0.44f);
                    float innerRing = Mathf.Exp(-Mathf.Pow((r - 0.62f) / 0.015f, 2f));
                    c = Color.Lerp(c, new Color(0.75f, 0.78f, 0.82f, 0.28f), innerRing);
                    float outerRing = Mathf.Exp(-Mathf.Pow((r - 0.94f) / 0.022f, 2f));
                    c = Color.Lerp(c, new Color(0.92f, 0.94f, 0.96f, 0.86f), outerRing);

                    // 4 tam giác chỉ hướng ở 4 phía (Trên, Dưới, Trái, Phải)
                    bool inArrow =
                        (ny > 0.71f && ny < 0.83f && Mathf.Abs(nx) < (0.83f - ny) * 0.82f) ||
                        (ny < -0.71f && ny > -0.83f && Mathf.Abs(nx) < (0.83f + ny) * 0.82f) ||
                        (nx > 0.71f && nx < 0.83f && Mathf.Abs(ny) < (0.83f - nx) * 0.82f) ||
                        (nx < -0.71f && nx > -0.83f && Mathf.Abs(ny) < (0.83f + nx) * 0.82f);
                    if (inArrow)
                    {
                        c = new Color(0.90f, 0.92f, 0.95f, 0.82f);
                    }

                    c.a *= aa;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeGlossyKnobTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            float rMax = half - 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / rMax;
                    float ny = (y - half) / rMax;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 1.0f) { px[y * size + x] = Color.clear; continue; }
                    float aa = Mathf.Clamp01((1.0f - r) * rMax * 0.85f);
                    float sphereZ = Mathf.Sqrt(Mathf.Max(0f, 1.0f - r * r));
                    float shade = Mathf.Clamp01(0.45f + sphereZ * 0.45f - ny * 0.16f);
                    Color c = new Color(shade * 0.92f, shade * 0.94f, shade * 0.96f, 0.94f);
                    float glint = Mathf.Pow(Mathf.Clamp01(1.0f - Vector2.Distance(new Vector2(nx * 0.85f, ny + 0.35f), Vector2.zero) * 1.9f), 2.0f) * 0.32f;
                    c = Color.Lerp(c, new Color(1f, 1f, 1f, 0.98f), glint);
                    float rim = Mathf.Exp(-Mathf.Pow((r - 0.92f) / 0.035f, 2f));
                    c = Color.Lerp(c, new Color(0.96f, 0.97f, 0.99f, 0.95f), rim * 0.75f);
                    c.a *= aa;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeTacticalButtonFrameTex(int size, bool isMainButton, bool highlighted)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            float rMax = half - 2f;

            Color rimCol = highlighted ? new Color(0.98f, 0.86f, 0.42f, 0.98f) : new Color(0.94f, 0.96f, 0.98f, 0.92f);
            Color fillCore = highlighted ? new Color(0.28f, 0.22f, 0.08f, 0.78f) : new Color(0.06f, 0.08f, 0.10f, 0.64f);
            Color fillMid = highlighted ? new Color(0.42f, 0.32f, 0.12f, 0.82f) : new Color(0.16f, 0.19f, 0.22f, 0.72f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / rMax;
                    float ny = (y - half) / rMax;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 1.0f) { px[y * size + x] = Color.clear; continue; }

                    float aa = Mathf.Clamp01((1.0f - r) * rMax * 0.85f);
                    float sphereZ = Mathf.Sqrt(Mathf.Max(0f, 1.0f - r * r));
                    Color c = Color.Lerp(fillCore, fillMid, sphereZ * 0.8f);

                    float mainRingR = isMainButton ? 0.79f : 0.91f;
                    float mainRing = Mathf.Exp(-Mathf.Pow((r - mainRingR) / 0.024f, 2f));
                    c = Color.Lerp(c, rimCol, mainRing);

                    if (isMainButton)
                    {
                        float outerHaloRing = Mathf.Exp(-Mathf.Pow((r - 0.94f) / 0.018f, 2f));
                        c = Color.Lerp(c, new Color(rimCol.r, rimCol.g, rimCol.b, 0.78f), outerHaloRing);

                        // 4 mũi tên nhỏ 4 hướng trên vòng ngoài nút Tương tác
                        bool tick =
                            (ny > 0.86f && ny < 0.97f && Mathf.Abs(nx) < (0.97f - ny) * 0.85f) ||
                            (ny < -0.86f && ny > -0.97f && Mathf.Abs(nx) < (0.97f + ny) * 0.85f) ||
                            (nx > 0.86f && nx < 0.97f && Mathf.Abs(ny) < (0.97f - nx) * 0.85f) ||
                            (nx < -0.86f && nx > -0.97f && Mathf.Abs(ny) < (0.97f + nx) * 0.85f);
                        if (tick) c = rimCol;
                    }

                    c.a *= aa;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        private static Texture2D BuildSilhouetteIcon(int size, System.Func<Vector2, float> sdfFunc)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float d = sdfFunc(new Vector2(nx, ny));
                    float a = Mathf.Clamp01((0.02f - d) * 48f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeInteractHandGearIconTex(int size)
        {
            return BuildSilhouetteIcon(size, p =>
            {
                // Bánh răng phía trên trái + bàn tay bấm vào tâm bánh răng (giống ảnh mẫu!)
                Vector2 gCenter = new Vector2(-0.04f, 0.16f);
                Vector2 gp = p - gCenter;
                float gr = gp.magnitude;
                float ang = Mathf.Atan2(gp.y, gp.x);
                float tooth = 0.055f * Mathf.Clamp(Mathf.Cos(ang * 8f) * 3.5f, -1f, 1f);
                float gearOuter = gr - (0.31f + tooth);
                float gearHole = 0.14f - gr;
                float dGear = Mathf.Max(gearOuter, gearHole);

                // Ngón tay trỏ vươn lên tâm bánh răng + lòng bàn tay dưới phải
                float dFinger = DistToSegment(p, new Vector2(0.06f, 0.16f), new Vector2(0.06f, -0.18f)) - 0.065f;
                float dPalm = Mathf.Max(
                    Vector2.Distance(p, new Vector2(0.14f, -0.26f)) - 0.19f,
                    -(p.y + 0.44f));
                float dThumb = DistToSegment(p, new Vector2(-0.03f, -0.22f), new Vector2(-0.15f, -0.12f)) - 0.055f;
                float dHand = Mathf.Min(dFinger, Mathf.Min(dPalm, dThumb));

                return Mathf.Min(dGear, dHand);
            });
        }

        private static Texture2D MakeJumpIconTex(int size)
        {
            return BuildSilhouetteIcon(size, p =>
            {
                float d = Vector2.Distance(p, new Vector2(0.02f, 0.42f)) - 0.11f; // Đầu
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.00f, 0.28f), new Vector2(-0.04f, -0.02f)) - 0.075f); // Thân
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.00f, 0.24f), new Vector2(-0.24f, 0.34f)) - 0.045f); // Tay trái giơ
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.02f, 0.24f), new Vector2(0.28f, 0.18f)) - 0.045f);  // Tay phải
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.04f, -0.02f), new Vector2(-0.22f, -0.22f)) - 0.055f); // Đùi trái
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.22f, -0.22f), new Vector2(-0.18f, -0.44f)) - 0.045f); // Cẳng trái
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.02f, -0.02f), new Vector2(0.18f, -0.14f)) - 0.055f);  // Đùi phải co
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.18f, -0.14f), new Vector2(0.10f, -0.36f)) - 0.045f);   // Cẳng phải
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.32f, -0.52f), new Vector2(0.28f, -0.46f)) - 0.018f);  // Vạch bật nhảy
                return d;
            });
        }

        private static Texture2D MakeCrouchIconTex(int size)
        {
            return BuildSilhouetteIcon(size, p =>
            {
                float d = Vector2.Distance(p, new Vector2(-0.14f, 0.34f)) - 0.11f; // Đầu cúi
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.08f, 0.22f), new Vector2(0.10f, -0.04f)) - 0.085f); // Lưng khom
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.06f, 0.16f), new Vector2(-0.22f, -0.06f)) - 0.05f); // Tay chống/giữ
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.10f, -0.04f), new Vector2(-0.14f, -0.18f)) - 0.06f); // Đùi gập
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.14f, -0.18f), new Vector2(-0.04f, -0.44f)) - 0.05f); // Cẳng chân
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.10f, -0.04f), new Vector2(0.20f, -0.42f)) - 0.05f);  // Chân sau
                return d;
            });
        }

        private static Texture2D MakeSprintIconTex(int size)
        {
            return BuildSilhouetteIcon(size, p =>
            {
                float d = Vector2.Distance(p, new Vector2(0.12f, 0.42f)) - 0.105f; // Đầu lao về trước
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.08f, 0.28f), new Vector2(-0.06f, -0.02f)) - 0.07f); // Thân nghiêng
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.06f, 0.24f), new Vector2(0.30f, 0.22f)) - 0.045f); // Tay trước
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.04f, 0.22f), new Vector2(-0.24f, 0.10f)) - 0.045f); // Tay sau
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.06f, -0.02f), new Vector2(0.20f, -0.22f)) - 0.055f); // Đùi trước
                d = Mathf.Min(d, DistToSegment(p, new Vector2(0.20f, -0.22f), new Vector2(0.12f, -0.46f)) - 0.045f);  // Cẳng trước
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.06f, -0.02f), new Vector2(-0.28f, -0.24f)) - 0.055f);// Đùi sau
                d = Mathf.Min(d, DistToSegment(p, new Vector2(-0.28f, -0.24f), new Vector2(-0.42f, -0.14f)) - 0.045f);// Cẳng sau
                return d;
            });
        }

        private static Texture2D MakeSettingsGearIconTex(int size)
        {
            return BuildSilhouetteIcon(size, p =>
            {
                float r = p.magnitude;
                float ang = Mathf.Atan2(p.y, p.x);
                float tooth = 0.095f * Mathf.Clamp(Mathf.Cos(ang * 8f) * 3.8f, -1f, 1f);
                float outer = r - (0.56f + tooth);
                float innerHole = 0.24f - r;
                return Mathf.Max(outer, innerHole);
            });
        }

        private static Texture2D MakeCapsuleTex(int w, int h, Color col)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            float r = (h - 2) * 0.5f, cy = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float cx = Mathf.Clamp(x, r + 1f, w - 2f - r);
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    if (d > r) { px[y * w + x] = Color.clear; continue; }
                    Color c = col;
                    c.a *= Mathf.Clamp01(r - d + 0.8f);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeEdgeVignetteTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float edge = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                    float radial = Mathf.Clamp01((Mathf.Sqrt(nx * nx + ny * ny) - 0.65f) / 0.65f);
                    float a = Mathf.Pow(Mathf.Max(Mathf.Clamp01((edge - 0.72f) / 0.28f), radial), 1.6f);
                    // Sắc đỏ trầm ở mép màn hình (không vệt máu)
                    px[y * size + x] = new Color(0.42f, 0.06f, 0.05f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            if (!HudActive) return;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Cutscene) return;
            // Trang kết Hồi 04 (màn đen, "Hết", khung hình người sinh viên, bảng tổng kết): không vẽ cần điều khiển, nút đè lên.
            if (RETURN72.UI.Act4MemorialEpilogue.Instance != null && RETURN72.UI.Act4MemorialEpilogue.Instance.IsVisible) return;
            if (RETURN72.Characters.DialogueManager.Instance != null && RETURN72.Characters.DialogueManager.Instance.IsDialogueOpen) return;
            if (RETURN72.UI.PauseAndSettingsUI.Instance != null && RETURN72.UI.PauseAndSettingsUI.Instance.IsAnyPanelOpen) return;

            EnsureTextures();

            float s = UiScale;
            Matrix4x4 prevMatrix = GUI.matrix;
            Color prevColor = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));

            // 1. Hiệu ứng chớp đỏ sẫm mờ ở mép màn hình khi pháo kích / chấn động (không máu me)
            if (shockVignetteAlpha > 0.01f)
            {
                GUI.color = new Color(1f, 1f, 1f, shockVignetteAlpha);
                GUI.DrawTexture(new Rect(0f, 0f, Sw, Sh), edgeShockVignetteTex);
            }

            bool isAct4Minimal = GameManager.Instance != null && GameManager.Instance.IsAct4MinimalHud;

            // 2. Gợi ý tương tác giữa dưới màn hình ([E] Tương tác — giữ lại cả ở Hồi 4 để tránh soft-lock!)
            if (hasNearbyInteractable && !string.IsNullOrEmpty(nearbyInteractPrompt) && ControlsVisible)
            {
                float pw = 360f, ph = 40f;
                float px = (Sw - pw) * 0.5f, py = Sh - SafeBottom - 118f;
                GUI.color = Color.white;
                RETURN72.UI.Return72BronzeHud.Plate(new Rect(px, py, pw, ph + 4f), 0.95f);
                var promptStyle = new GUIStyle(GUI.skin.label)
                {
                    font = vnFont,
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                promptStyle.normal.textColor = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.GoldBright);
                GUI.Label(new Rect(px, py, pw, ph), nearbyInteractPrompt, promptStyle);

                // Hướng 3 · Hỏi chuyện: NPC có hồ sơ → nút nhỏ ngay dưới (máy tính: phím T).
                if (RETURN72.UI.SalyAskUI.NearbyNpc(out var talkId, out var talkName))
                {
                    Rect tr = new Rect((Sw - 260f) * 0.5f, py + ph + 10f, 260f, 34f);
                    RETURN72.UI.Return72BronzeHud.Button(tr);
                    var ts = new GUIStyle(promptStyle) { fontSize = 14 };
                    ts.normal.textColor = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.Cream);
                    GUI.Label(tr, (TouchUiActive ? "" : "[T]  ") + "Hỏi chuyện " + talkName, ts);
                    if (GUI.Button(tr, GUIContent.none, GUIStyle.none)) RETURN72.UI.SalyAskUI.OpenNpc(talkId, talkName);
                }
            }

            // 3. Nếu KHÔNG phải Hồi 4: vẽ thanh "Sinh lực", "Sức người", "Sức mang", dòng Nhiệm vụ, thanh máu địch 1972 và nút Kỷ vật / Tạm dừng
            if (!isAct4Minimal)
            {
                DrawObjectiveWaypointMarker();
                DrawEnemyHealthBars1972();
                DrawTopLeftStaminaAndMission();
                DrawTopRightUtilityButtons();
            }
            else
            {
                DrawAct4QuietArchiveButton();
            }

            // 4. Bộ điều khiển cảm ứng (Joystick + Tương tác / Nhảy / Cúi / Chạy)
            DrawTouchControls(isAct4Minimal);

            if (showCombatGuideModal && !isAct4Minimal)
            {
                DrawCombatGuideModal();
            }

            // 5. Thông báo trầm nhẹ giữa trên màn hình
            if (!isAct4Minimal && subtleToastTimer > 0f && !string.IsNullOrEmpty(subtleToastText))
            {
                float alpha = Mathf.Clamp01(subtleToastTimer * 1.2f);
                float tw = 520f, th = 36f;
                float tx = (Sw - tw) * 0.5f, ty = SafeTop + 58f;
                GUI.color = new Color(1f, 1f, 1f, alpha * 0.9f);
                GUI.DrawTexture(new Rect(tx, ty, tw, th), pillDarkTex);
                var tst = new GUIStyle(GUI.skin.label)
                {
                    font = vnFont,
                    fontSize = 15,
                    fontStyle = FontStyle.Italic,
                    alignment = TextAnchor.MiddleCenter
                };
                tst.normal.textColor = new Color(0.94f, 0.88f, 0.72f, alpha);
                GUI.Label(new Rect(tx, ty, tw, th), subtleToastText, tst);
            }

            GUI.color = prevColor;
            GUI.matrix = prevMatrix;
        }

        private void DrawTopLeftStaminaAndMission()
        {
            float x = SafeLeft;
            float y = SafeTop;

            // Khung Sinh lực, Sức người & Sức mang
            bool isWar1972 = GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972;
            float boxH = isWar1972 ? 90f : 54f;   // 1972: thêm dòng thuốc/nước/đang vác (H2-12)
            boxH += 8f;
            GUI.color = Color.white;
            RETURN72.UI.Return72BronzeHud.Plate(new Rect(x, y, 290f, boxH));

            var lbl = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            lbl.normal.textColor = RETURN72.UI.Return72BronzeHud.G(isStaminaExhausted
                ? new Color(0.92f, 0.42f, 0.34f, 1f)
                : RETURN72.UI.Return72BronzeHud.Cream);

            string eraTag = isWar1972
                ? $"1972 • Hồi {GameManager.Instance.CurrentAct}"
                : "Hiện tại • Thành cổ";

            float curY = y + 9f;
            if (isWar1972)
            {
                var pStats = playerTransform != null ? playerTransform.GetComponent<PlayerSurvivalStats>() : null;
                float hpRatio = pStats != null ? pStats.HealthRatio : 1f;
                int hpVal = pStats != null ? Mathf.CeilToInt(pStats.CurrentHealth) : 100;
                int maxHpVal = pStats != null ? Mathf.CeilToInt(pStats.EffectiveMaxHealth) : 100;
                GUI.Label(new Rect(x + 16f, curY, 258f, 16f), $"SINH LỰC: {hpVal}/{maxHpVal}  ({eraTag})", lbl);
                curY += 18f;
                RETURN72.UI.Return72BronzeHud.SegmentBar(new Rect(x + 16f, curY, 256f, 10f), hpRatio,
                    hpRatio > 0.3f ? new Color(0.90f, 0.85f, 0.70f) : new Color(0.84f, 0.30f, 0.22f));
                curY += 13f;
            }
            else
            {
                GUI.Label(new Rect(x + 16f, curY, 244f, 18f), $"SỨC NGƯỜI  ({eraTag})", lbl);
                curY += 22f;
            }

            // Thanh Sức người mảnh
            // Sức người: vạch mảnh vàng đồng dưới thanh sinh lực
            GUI.color = RETURN72.UI.Return72BronzeHud.G(0.05f, 0.05f, 0.04f, 0.85f);
            GUI.DrawTexture(new Rect(x + 16f, curY, 256f, 3f), Texture2D.whiteTexture);
            GUI.color = RETURN72.UI.Return72BronzeHud.G(isStaminaExhausted ? new Color(0.82f, 0.32f, 0.24f, 0.95f) : new Color(0.80f, 0.66f, 0.36f, 0.95f));
            GUI.DrawTexture(new Rect(x + 16f, curY, 256f * Mathf.Clamp01(staminaRatio), 3f), Texture2D.whiteTexture);

            // Sức mang (chỉ hiện khi Hải đang mang trang bị năm 1972)
            var save = SaveService.Instance.Data;
            if (isWar1972)
            {
                var pStats = playerTransform != null ? playerTransform.GetComponent<PlayerSurvivalStats>() : null;
                int rounds = pStats != null ? pStats.CurrentMagazineRounds : 30;
                var sub = new GUIStyle(lbl) { fontSize = 11, fontStyle = FontStyle.Normal };
                sub.normal.textColor = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.TextDim);
                string wpn = string.IsNullOrEmpty(save.primaryWeaponId) || save.primaryWeaponId == "AK-47" ? "Súng trường" : save.primaryWeaponId;   // H1-10: không nêu tên loại súng cụ thể
                GUI.color = Color.white;
                GUI.Label(new Rect(x + 16f, curY + 6f, 262f, 16f), $"Sức mang: {wpn} ({rounds}) | Băng:{save.ammoMagazines} Lựu:{save.grenadeCount}", sub);
                GUI.Label(new Rect(x + 16f, curY + 22f, 262f, 16f), RETURN72.Gameplay.SupplyParcelCarry.SupplyStatusLine(), sub);
            }

            // Dòng mục tiêu nhiệm vụ hiện hành + La bàn khoảng cách tới mục tiêu
            if (!string.IsNullOrEmpty(activeObjectiveText))
            {
                float my = y + boxH + 8f;
                GUI.color = Color.white;
                RETURN72.UI.Return72BronzeHud.Plate(new Rect(x, my, 360f, 46f), 0.92f);
                var qStyle = new GUIStyle(GUI.skin.label)
                {
                    font = vnFont,
                    fontSize = 13,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = true
                };
                qStyle.normal.textColor = RETURN72.UI.Return72BronzeHud.G(new Color(0.94f, 0.88f, 0.70f, 0.96f));
                GUI.Label(new Rect(x + 16f, my + 4f, 330f, 36f), $"• {activeObjectiveText}", qStyle);

                bool isFinalEndpoint = RETURN72.Gameplay.MissionManager.Instance != null &&
                                       RETURN72.Gameplay.MissionManager.Instance.IsOnFinalActObjective();
                Vector3? targetPos = RETURN72.Gameplay.MissionManager.Instance != null
                    ? RETURN72.Gameplay.MissionManager.Instance.GetCurrentObjectiveWorldPosition()
                    : null;
                if (targetPos.HasValue && playerTransform != null)
                {
                    Vector3 delta = targetPos.Value - playerTransform.position;
                    float dist = new Vector2(delta.x, delta.z).magnitude;
                    string arrow = GetCompassArrow(delta);
                    float cy = my + 50f;
                    RETURN72.UI.Return72BronzeHud.Button(new Rect(x, cy, 260f, 28f), isFinalEndpoint);
                    var dirSt = new GUIStyle(qStyle) { fontSize = 12, fontStyle = FontStyle.Bold };
                    dirSt.normal.textColor = isFinalEndpoint
                        ? new Color(1.0f, 0.90f, 0.44f, 0.98f)
                        : new Color(0.76f, 0.90f, 0.76f, 0.96f);
                    string distLabel = isFinalEndpoint
                        ? $"{arrow} ĐIỂM CUỐI HỒI: cách {Mathf.RoundToInt(dist)} m"
                        : $"{arrow} Cách mục tiêu: {Mathf.RoundToInt(dist)} m";
                    GUI.Label(new Rect(x + 14f, cy, 234f, 26f), distLabel, dirSt);

                    string smartHint;
                    var pStats = playerTransform.GetComponent<PlayerSurvivalStats>();
                    if (RETURN72.Gameplay.ArtilleryBarrageSystem.IsWarningActive)
                        smartHint = "Gợi ý: Bấm [CÚI / C] hoặc nấp công sự bao cát ngay!";
                    else if (isFinalEndpoint)
                        smartHint = $"Chỉ dẫn: Đi theo mũi tên {arrow} tới Điểm cuối để tổng kết & nhận thưởng!";
                    else if (hasNearbyInteractable)
                        smartHint = $"Gợi ý: Bấm [TƯƠNG TÁC / E] — {nearbyInteractPrompt}";
                    else if (pStats != null && pStats.IsCarryingComrade)
                        smartHint = "Gợi ý: Đưa đồng đội theo mũi tên về Hầm phẫu thuật MP-02.";
                    else
                        smartHint = $"Gợi ý: Đi theo mũi tên {arrow} hoặc chấm vàng trên bản đồ.";

                    float hy = cy + 30f;
                    RETURN72.UI.Return72BronzeHud.Plate(new Rect(x, hy, 360f, 36f), 0.9f);
                    var hintSt = new GUIStyle(qStyle) { fontSize = 12, fontStyle = FontStyle.Italic };
                    hintSt.normal.textColor = new Color(1.0f, 0.90f, 0.56f, 0.96f);
                    GUI.Label(new Rect(x + 14f, hy + 2f, 334f, 30f), smartHint, hintSt);
                }
            }

            // Bảng quân số chiến trường trực tiếp (Quân ta vs Quân địch) & Cảnh báo máy bay bổ nhào ném bom
            if (isWar1972)
            {
                RETURN72.Gameplay.BattlefieldCombat1972.GetLiveForceCounts(out int alliesAlive, out int enemiesAlive);
                float fw = 312f, fh = 28f;
                float fx = (Sw - fw) * 0.5f, fy = SafeTop + 2f;
                RETURN72.UI.Return72BronzeHud.Plate(new Rect(fx, fy, fw, fh), 0.90f);
                var forceSt = new GUIStyle(lbl) { fontSize = 12, alignment = TextAnchor.MiddleCenter, richText = true };
                forceSt.normal.textColor = new Color(0.94f, 0.94f, 0.90f, 0.98f);
                GUI.color = Color.white;
                GUI.Label(new Rect(fx, fy, fw, fh),
                    $"<color=#63E686>QUÂN TA: {alliesAlive + 1}</color>   •   <color=#FF6B5E>QUÂN ĐỊCH: {enemiesAlive}</color>",
                    forceSt);
            }

            float bannerY = SafeTop + 34f;
            if (isWar1972 && RETURN72.Gameplay.BattlefieldCombat1972.AirstrikeWarningTimer > 0f)
            {
                float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * 11f);
                float aw = 524f, ah = 36f;
                float ax = (Sw - aw) * 0.5f;
                GUI.color = new Color(0.66f, 0.12f, 0.10f, 0.92f * pulse);
                GUI.DrawTexture(new Rect(ax, bannerY, aw, ah), pillDarkTex);
                var airSt = new GUIStyle(lbl) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
                airSt.normal.textColor = new Color(1.0f, 0.92f, 0.62f, 1f);
                GUI.color = Color.white;
                GUI.Label(new Rect(ax, bannerY, aw, ah),
                    "✈ MÁY BAY CƯỜNG KÍCH ĐỊCH BỔ NHÀO NÉM BOM — CÚI NẤP HOẶC TRÁNH VÒNG ĐỎ!", airSt);
                bannerY += 40f;
            }

            if (isWar1972 && RETURN72.Gameplay.BattlefieldCombat1972.ArmorWarningTimer > 0f)
            {
                float pulse = 0.82f + 0.18f * Mathf.Sin(Time.time * 9f);
                float mw = 540f, mh = 36f;
                float mx = (Sw - mw) * 0.5f;
                GUI.color = new Color(0.62f, 0.28f, 0.08f, 0.92f * pulse);
                GUI.DrawTexture(new Rect(mx, bannerY, mw, mh), pillDarkTex);
                var armorSt = new GUIStyle(lbl) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
                armorSt.normal.textColor = new Color(1.0f, 0.88f, 0.54f, 1f);
                GUI.color = Color.white;
                GUI.Label(new Rect(mx, bannerY, mw, mh),
                    RETURN72.Gameplay.BattlefieldCombat1972.ArmorWarningText, armorSt);
                bannerY += 40f;
            }

            // Cảnh báo Pháo kích 1972 (nấp công sự / bấm Cúi để an toàn)
            if (RETURN72.Gameplay.ArtilleryBarrageSystem.IsWarningActive)
            {
                float ww = 470f, wh = 38f;
                float wx = (Sw - ww) * 0.5f, wy = bannerY;
                GUI.color = new Color(0.55f, 0.22f, 0.12f, 0.92f);
                GUI.DrawTexture(new Rect(wx, wy, ww, wh), pillDarkTex);
                var warnSt = new GUIStyle(lbl) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
                warnSt.normal.textColor = new Color(1.0f, 0.86f, 0.52f, 1f);
                GUI.Label(new Rect(wx, wy, ww, wh),
                    $"⚠ PHÁO KÍCH ĐANG TỚI — BẤM [CÚI] HOẶC NẤP HẦM ({Mathf.CeilToInt(RETURN72.Gameplay.ArtilleryBarrageSystem.WarningTimeLeft)}s)", warnSt);
            }

            // Đồng hồ MP-03 Tiếng Vọng Bến Vượt (60–90 giây trở về Hiện tại)
            float echoRem = RETURN72.Narrative.MemoryPoint.ActiveEchoSecondsRemaining;
            if (echoRem >= 0f)
            {
                float ew = 370f, eh = 34f;
                float ex = (Sw - ew) * 0.5f, ey = SafeTop + 14f;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(ex, ey, ew, eh), pillDarkTex);
                var echoSt = new GUIStyle(lbl) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
                echoSt.normal.textColor = new Color(0.68f, 0.88f, 0.98f, 1f);
                GUI.Label(new Rect(ex, ey, ew, eh), $"Tiếng vọng Thạch Hãn — về hiện tại sau {Mathf.CeilToInt(echoRem)}s", echoSt);
            }
        }

        private string GetCompassArrow(Vector3 worldDelta)
        {
            if (followCamera == null) return "➜";
            Vector3 camFwd = Vector3.ProjectOnPlane(followCamera.transform.forward, Vector3.up).normalized;
            Vector3 dirXZ = Vector3.ProjectOnPlane(worldDelta, Vector3.up).normalized;
            if (camFwd.sqrMagnitude < 0.01f || dirXZ.sqrMagnitude < 0.01f) return "➜";
            float ang = Vector3.SignedAngle(camFwd, dirXZ, Vector3.up);
            if (ang >= -22.5f && ang < 22.5f) return "↑";
            if (ang >= 22.5f && ang < 67.5f) return "↗";
            if (ang >= 67.5f && ang < 112.5f) return "→";
            if (ang >= 112.5f && ang < 157.5f) return "↘";
            if (ang >= -67.5f && ang < -22.5f) return "↖";
            if (ang >= -112.5f && ang < -67.5f) return "←";
            if (ang >= -157.5f && ang < -112.5f) return "↙";
            return "↓";
        }

        private void DrawTopRightUtilityButtons()
        {
            float barW = 594f, barH = 46f;
            float rightPad = Mathf.Max(22f, SafeRight);
            float x = Sw - rightPad - barW;
            float y = SafeTop;

            GUI.color = Color.white;
            RETURN72.UI.Return72BronzeHud.Plate(new Rect(x, y, barW, barH));

            var st = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            st.normal.textColor = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.Cream);
            if (ShowFps) GUI.Label(new Rect(x + 10f, y, 70f, barH), $"{Mathf.RoundToInt(fpsSmoothed)} FPS", st);
            // vạch ngăn sau FPS
            GUI.color = RETURN72.UI.Return72BronzeHud.G(0.55f, 0.45f, 0.26f, 0.8f);
            GUI.DrawTexture(new Rect(x + 82f, y + 11f, 1.5f, barH - 22f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            var btnStyle = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            btnStyle.normal.textColor = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.GoldBright);

            Rect guideR = new Rect(x + 90f, y + 7f, 34f, 32f);
            RETURN72.UI.Return72BronzeHud.Button(guideR, showCombatGuideModal);
            GUI.Label(guideR, "?", btnStyle);
            if (GUI.Button(guideR, GUIContent.none, GUIStyle.none))
            {
                showCombatGuideModal = !showCombatGuideModal;
            }

            Rect askR = new Rect(x + 130f, y + 7f, 94f, 32f);
            RETURN72.UI.Return72BronzeHud.Button(askR, RETURN72.UI.SalyAskUI.IsOpen);
            GUI.Label(askR, "Hỏi Saly", btnStyle);
            if (GUI.Button(askR, GUIContent.none, GUIStyle.none))
            {
                RETURN72.UI.SalyAskUI.Open();
            }

            int unspentPts = SaveService.Instance?.Data != null ? SaveService.Instance.Data.skillPoints : 0;
            string skillBtnText = unspentPts > 0 ? $"Kỹ năng (+{unspentPts})" : "Kỹ năng";
            Rect skillR = new Rect(x + 230f, y + 7f, 110f, 32f);
            RETURN72.UI.Return72BronzeHud.Button(skillR, unspentPts > 0 || RETURN72.UI.PlayerSkillAndMemoryUI.IsOpen);
            GUI.Label(skillR, skillBtnText, btnStyle);
            if (GUI.Button(skillR, GUIContent.none, GUIStyle.none))
            {
                RETURN72.UI.PlayerSkillAndMemoryUI.OpenSkillBoard();
            }

            Rect relicR = new Rect(x + 346f, y + 7f, 92f, 32f);
            RETURN72.UI.Return72BronzeHud.Button(relicR);
            GUI.Label(relicR, "Kỷ vật", btnStyle);
            if (GUI.Button(relicR, GUIContent.none, GUIStyle.none))
            {
                RETURN72.UI.PauseAndSettingsUI.OpenRelicsPanel();
            }

            Rect pauseR = new Rect(x + 444f, y + 7f, 100f, 32f);
            RETURN72.UI.Return72BronzeHud.Button(pauseR);
            GUI.Label(pauseR, "Tạm dừng", btnStyle);
            if (GUI.Button(pauseR, GUIContent.none, GUIStyle.none))
            {
                RETURN72.UI.PauseAndSettingsUI.TogglePauseMenu();
            }

            // Bánh răng Cài đặt
            Rect gearBtnR = new Rect(x + 550f, y + 7f, 34f, 32f);
            RETURN72.UI.Return72BronzeHud.Button(gearBtnR);
            GUI.color = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.GoldBright);
            GUI.DrawTexture(new Rect(gearBtnR.x + 7f, gearBtnR.y + 6f, 20f, 20f), iconSettingsGearTex);
            GUI.color = Color.white;
            if (GUI.Button(gearBtnR, GUIContent.none, GUIStyle.none))
            {
                RETURN72.UI.PauseAndSettingsUI.OpenSettingsPanel();
            }

            DrawTacticalMiniMap();
        }

        /// <summary>
        /// Checklist H4-02: Hồi 4 đi tự do, không nhiệm vụ; kho Kỷ vật vẫn mở nhưng không ép đọc —
        /// chỉ một nút nhỏ, mờ ở góc trên phải (thay cho cả dải nút), không nhấp nháy, không nhắc.
        /// </summary>
        /// <summary>H4-07: người chơi tự ẩn HUD Hồi 04 (Cài đặt → HUD ở Hồi 4). Gợi ý tương tác và nút điều khiển vẫn giữ để không kẹt.</summary>
        public static bool Act4HudHidden
        {
            get => PlayerPrefs.GetInt("R72_Act4HudHidden", 0) == 1;
            set { PlayerPrefs.SetInt("R72_Act4HudHidden", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>
        /// Nút cảm ứng: 0 = Tự động (điện thoại/máy tính bảng, hoặc khi vừa chạm màn hình), 1 = Luôn hiện, 2 = Ẩn.
        /// Bản Desktop (MacBook) mặc định ẩn joystick/nút chạm, thay bằng một dòng gợi ý phím nhỏ.
        /// </summary>
        public static int TouchUiMode
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("R72_TouchUi", 0), 0, 2);
            set { PlayerPrefs.SetInt("R72_TouchUi", Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
        }
        private static bool touchSeen;
        public static bool TouchUiActive =>
            TouchUiMode == 1 || (TouchUiMode == 0 && (Application.isMobilePlatform || touchSeen));

        /// <summary>Gợi ý phím cho bản máy tính, đặt chỗ joystick (dưới trái), mờ và nhỏ để không che cảnh.</summary>
        private void DrawKeyboardHint(bool minimalAct4)
        {
            bool war = GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972 && !minimalAct4;
            string line1 = "WASD  di chuyển   ·   Shift  chạy   ·   Space  nhảy   ·   C  cúi   ·   E  tương tác";
            string line2 = war ? "F  bắn   ·   G  ngắm / ném lựu đạn   ·   H  hỏi Saly   ·   Esc  tạm dừng" : "H  hỏi Saly   ·   Esc  tạm dừng";
            var st = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            st.normal.textColor = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.Cream);
            float vh = Screen.height / UiScale;
            float w = 560f, h = 52f, x = 18f, y = vh - h - 16f;
            var prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, minimalAct4 ? 0.45f : 0.8f);
            RETURN72.UI.Return72BronzeHud.Plate(new Rect(x, y, w, h), 0.55f);
            GUI.Label(new Rect(x + 24f, y + 5f, w - 34f, 20f), line1, st);
            GUI.Label(new Rect(x + 24f, y + 26f, w - 34f, 20f), line2, st);
            GUI.color = prev;
        }

        private void DrawAct4QuietArchiveButton()
        {
            if (Act4HudHidden) return;
            float rightPad = Mathf.Max(22f, SafeRight);
            Rect r = new Rect(Sw - rightPad - 82f, SafeTop + 4f, 82f, 28f);
            var st = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };
            st.normal.textColor = new Color(0.92f, 0.88f, 0.76f, 0.55f);
            GUI.color = new Color(1f, 1f, 1f, 0.45f);
            GUI.DrawTexture(r, pillDarkTex);
            GUI.color = Color.white;
            GUI.Label(r, "Kỷ vật", st);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            {
                RETURN72.UI.PauseAndSettingsUI.OpenRelicsPanel();
            }

            // Hồi 4 đi tự do: hỏi Saly về Thành cổ hôm nay, cùng kiểu nút mờ.
            Rect ask = new Rect(r.x - 96f, r.y, 88f, r.height);
            GUI.color = new Color(1f, 1f, 1f, 0.45f);
            GUI.DrawTexture(ask, pillDarkTex);
            GUI.color = Color.white;
            GUI.Label(ask, "Hỏi Saly", st);
            if (GUI.Button(ask, GUIContent.none, GUIStyle.none))
            {
                RETURN72.UI.SalyAskUI.Open();
            }
        }

        /// <summary>
        /// La bàn radar tròn vành đồng (góc trên phải): xoay theo hướng máy quay, Hải ở tâm (mũi tên),
        /// mục tiêu nhiệm vụ chấm vàng, địch 1972 chấm đỏ; ngoài tầm thì ghim ở mép. Chạm để phóng to.
        /// </summary>
        private void DrawTacticalMiniMap()
        {
            if (playerTransform == null) return;
            float d = miniMapExpanded ? 210f : 132f;
            float mx = Sw - Mathf.Max(22f, SafeRight) - d;
            float my = SafeTop + 54f;
            Rect face = new Rect(mx, my, d, d);
            Vector2 c = face.center;
            float R = d * 0.5f;
            RETURN72.UI.Return72BronzeHud.CompassFace(face);

            float yaw = followCamera != null ? followCamera.transform.eulerAngles.y : playerTransform.eulerAngles.y;
            float range = miniMapExpanded ? 90f : 60f;     // mét tính tới mép trong la bàn
            float inner = R * 0.70f;
            Vector2 ToFace(Vector3 wp, out bool clamped)
            {
                Vector3 dl = wp - playerTransform.position;
                Vector2 v = new Vector2(dl.x, dl.z);
                v = Quaternion.Euler(0f, 0f, yaw) * v;                       // xoay để hướng nhìn lên trên
                Vector2 pnt = v / range * inner;
                clamped = pnt.magnitude > inner;
                if (clamped) pnt = pnt.normalized * inner;
                return new Vector2(c.x + pnt.x, c.y - pnt.y);
            }

            // Chữ N/E/S/W xoay quanh vành
            var dirSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = miniMapExpanded ? 13 : 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            string[] names = { "N", "E", "S", "W" };
            for (int i = 0; i < 4; i++)
            {
                float ang = (i * 90f - yaw) * Mathf.Deg2Rad;
                Vector2 q = c + new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang)) * (R * 0.80f);
                dirSt.normal.textColor = RETURN72.UI.Return72BronzeHud.G(i == 0 ? new Color(0.95f, 0.45f, 0.32f) : RETURN72.UI.Return72BronzeHud.Cream);
                GUI.Label(new Rect(q.x - 10f, q.y - 9f, 20f, 18f), names[i], dirSt);
            }

            // Quân ta (chấm xanh lá) & Quân địch 1972 (chấm đỏ) trên radar la bàn
            if (GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972)
            {
                var allUnits = RETURN72.Gameplay.CombatUnit1972.ActiveUnits;
                for (int i = 0; i < allUnits.Count; i++)
                {
                    var u = allUnits[i];
                    if (u == null || u.IsDead) continue;
                    Vector2 up = ToFace(u.transform.position, out bool cl);
                    if (cl) continue;
                    if (u.Faction == RETURN72.Gameplay.CombatFaction.Ally)
                        RETURN72.UI.Return72BronzeHud.Dot(up, 2.9f, new Color(0.28f, 0.88f, 0.44f, 0.94f));
                    else
                        RETURN72.UI.Return72BronzeHud.Dot(up, 3.2f, new Color(0.95f, 0.28f, 0.22f, 0.95f));
                }
            }

            // Mục tiêu nhiệm vụ (ghim ở mép nếu xa)
            Vector3? objPos = RETURN72.Gameplay.MissionManager.Instance?.GetCurrentObjectiveWorldPosition();
            if (objPos.HasValue)
            {
                Vector2 op = ToFace(objPos.Value, out _);
                RETURN72.UI.Return72BronzeHud.Dot(op, 6f, new Color(1f, 0.85f, 0.35f, 0.35f));
                RETURN72.UI.Return72BronzeHud.Dot(op, 3.6f, new Color(1f, 0.86f, 0.38f, 1f));
            }

            // Hải ở tâm: mũi tên hướng lên (hướng nhìn)
            GUI.color = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.Cream);
            var arrowSt = new GUIStyle(GUI.skin.label) { fontSize = miniMapExpanded ? 18 : 15, alignment = TextAnchor.MiddleCenter };
            arrowSt.normal.textColor = RETURN72.UI.Return72BronzeHud.G(new Color(0.96f, 0.94f, 0.86f));
            GUI.Label(new Rect(c.x - 12f, c.y - 13f, 24f, 24f), "▲", arrowSt);
            GUI.color = Color.white;

            if (GUI.Button(face, GUIContent.none, GUIStyle.none))
            {
                miniMapExpanded = !miniMapExpanded;
            }
        }

        /// <summary>Nút điều khiển chỉ hiện khi đang chơi thật: không hiện lúc Saly nói, tạm dừng, cắt cảnh, menu.</summary>
        public static bool ControlsVisible =>
            !RETURN72.UI.SalyGuideUI.IsOpen && !RETURN72.UI.SalyAskUI.IsOpen &&
            (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing);

        private void DrawTouchControls(bool minimalAct4)
        {
            if (!ControlsVisible) return;
            if (!TouchUiActive) { DrawKeyboardHint(minimalAct4); return; }
            // Joystick dưới trái
            Vector2 pad = MovePadCenter;
            Vector2 knob = (moveFingerId >= 0 || moveMouseActive) ? moveKnob : pad;
            GUI.color = Color.white;
            // Vành đồng có vạch chia + bốn mũi tên vàng; núm đồng ở giữa
            RETURN72.UI.Return72BronzeHud.CompassFace(new Rect(pad.x - MovePadRadius, pad.y - MovePadRadius, MovePadRadius * 2f, MovePadRadius * 2f));
            var arrowSt = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15f * ButtonScale), alignment = TextAnchor.MiddleCenter };
            arrowSt.normal.textColor = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.Gold);
            float ar = MovePadRadius * 0.62f;
            GUI.Label(new Rect(pad.x - 12f, pad.y - ar - 12f, 24f, 24f), "▲", arrowSt);
            GUI.Label(new Rect(pad.x - 12f, pad.y + ar - 12f, 24f, 24f), "▼", arrowSt);
            GUI.Label(new Rect(pad.x - ar - 12f, pad.y - 12f, 24f, 24f), "◀", arrowSt);
            GUI.Label(new Rect(pad.x + ar - 12f, pad.y - 12f, 24f, 24f), "▶", arrowSt);
            float knobR = 34f * ButtonScale;
            RETURN72.UI.Return72BronzeHud.Knob(new Rect(knob.x - knobR, knob.y - knobR, knobR * 2f, knobR * 2f));

            var btnLbl = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            btnLbl.normal.textColor = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.Cream);

            // Nút TƯƠNG TÁC chính (biểu tượng bàn tay & bánh răng trên vòng tròn kép)
            Vector2 ic = InteractBtnCenter;
            Rect iRect = new Rect(ic.x - InteractBtnRadius, ic.y - InteractBtnRadius, InteractBtnRadius * 2f, InteractBtnRadius * 2f);
            RETURN72.UI.Return72BronzeHud.Ring(iRect, hasNearbyInteractable ? 1 : 0);
            float iPad = InteractBtnRadius * 0.46f;
            GUI.color = RETURN72.UI.Return72BronzeHud.G(hasNearbyInteractable ? RETURN72.UI.Return72BronzeHud.GoldBright : RETURN72.UI.Return72BronzeHud.Cream);
            GUI.DrawTexture(new Rect(ic.x - iPad, ic.y - iPad, iPad * 2f, iPad * 2f), iconInteractTex);
            GUI.color = Color.white;

            if (minimalAct4) return;

            bool isCrouching = playerTransform != null && playerTransform.GetComponent<PlayerController>() != null && playerTransform.GetComponent<PlayerController>().IsCrouching;
            float sPad = SubActionRadius * 0.54f;

            // Nút Nhảy (icon nhảy)
            Rect jRect = new Rect(JumpBtnCenter.x - SubActionRadius, JumpBtnCenter.y - SubActionRadius, SubActionRadius * 2f, SubActionRadius * 2f);
            RETURN72.UI.Return72BronzeHud.Ring(jRect);
            GUI.color = RETURN72.UI.Return72BronzeHud.G(RETURN72.UI.Return72BronzeHud.Cream);
            GUI.DrawTexture(new Rect(JumpBtnCenter.x - sPad, JumpBtnCenter.y - sPad, sPad * 2f, sPad * 2f), iconJumpTex);

            // Nút Cúi (icon cúi)
            Rect cRect = new Rect(CrouchBtnCenter.x - SubActionRadius, CrouchBtnCenter.y - SubActionRadius, SubActionRadius * 2f, SubActionRadius * 2f);
            RETURN72.UI.Return72BronzeHud.Ring(cRect, isCrouching ? 1 : 0);
            GUI.color = RETURN72.UI.Return72BronzeHud.G(isCrouching ? RETURN72.UI.Return72BronzeHud.GoldBright : RETURN72.UI.Return72BronzeHud.Cream);
            GUI.DrawTexture(new Rect(CrouchBtnCenter.x - sPad, CrouchBtnCenter.y - sPad, sPad * 2f, sPad * 2f), iconCrouchTex);

            // Nút Chạy (icon chạy)
            Rect sRect = new Rect(SprintBtnCenter.x - SubActionRadius, SprintBtnCenter.y - SubActionRadius, SubActionRadius * 2f, SubActionRadius * 2f);
            RETURN72.UI.Return72BronzeHud.Ring(sRect, SprintHeld ? 1 : 0);
            GUI.color = RETURN72.UI.Return72BronzeHud.G(SprintHeld ? RETURN72.UI.Return72BronzeHud.GoldBright : RETURN72.UI.Return72BronzeHud.Cream);
            GUI.DrawTexture(new Rect(SprintBtnCenter.x - sPad, SprintBtnCenter.y - sPad, sPad * 2f, sPad * 2f), iconSprintTex);

            GUI.color = Color.white;
            // Nút BẮN SÚNG (AK-47) & LỰU ĐẠN (chỉ hiện trong năm 1972)
            if (GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972)
            {
                Rect fRect = new Rect(FireBtnCenter.x - SubActionRadius, FireBtnCenter.y - SubActionRadius, SubActionRadius * 2f, SubActionRadius * 2f);
                RETURN72.UI.Return72BronzeHud.Ring(fRect, 2);
                GUI.Label(fRect, "BẮN\nAK", btnLbl);
                if (GUI.Button(fRect, GUIContent.none, GUIStyle.none) && fireCooldownTimer <= 0f)
                {
                    fireCooldownTimer = 0.18f;
                    RETURN72.Gameplay.BattlefieldCombat1972.FirePlayerRifle(playerTransform, followCamera);
                }

                float gRad = 36f * ButtonScale;
                Rect gRect = new Rect(GrenadeBtnCenter.x - gRad, GrenadeBtnCenter.y - gRad, gRad * 2f, gRad * 2f);
                RETURN72.UI.Return72BronzeHud.Ring(gRect);
                GUI.Label(gRect, GrenadeAimingNow ? "NÉM" : $"LỰU\n({SaveService.Instance.Data.grenadeCount})", new GUIStyle(btnLbl) { fontSize = GrenadeAimingNow ? 15 : 12 });
                if (GrenadeAimingNow)
                {
                    Rect cancelRect = new Rect(gRect.x - gRad * 2.3f, gRect.y + gRad * 0.35f, gRad * 1.9f, gRad * 1.3f);
                    RETURN72.UI.Return72BronzeHud.Button(cancelRect);
                    GUI.Label(cancelRect, "HỦY", new GUIStyle(btnLbl) { fontSize = 13 });
                    if (GUI.Button(cancelRect, GUIContent.none, GUIStyle.none)) PlayerWeaponPose.Active.CancelGrenadeAim();
                }
                if (GUI.Button(gRect, GUIContent.none, GUIStyle.none) && fireCooldownTimer <= 0f)
                {
                    fireCooldownTimer = 0.35f;
                    GrenadeButtonPressed();
                }
            }
        }

        private void DrawEnemyHealthBars1972()
        {
            if (followCamera == null || GameManager.Instance == null || GameManager.Instance.CurrentEra != TimelineEra.War1972) return;
            var units = RETURN72.Gameplay.CombatUnit1972.ActiveUnits;
            float scale = Mathf.Max(0.45f, Screen.height / VirtualH);

            // Tâm ngắm súng trường & Hit-Marker (✕) khi đạn/mảnh nổ trúng mục tiêu địch
            float cx = Sw * 0.5f;
            float cy = Sh * 0.46f;
            GUI.color = new Color(0.96f, 0.95f, 0.86f, 0.55f);
            GUI.DrawTexture(new Rect(cx - 11f, cy - 1f, 7f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + 4f, cy - 1f, 7f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1f, cy - 11f, 2f, 7f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1f, cy + 4f, 2f, 7f), Texture2D.whiteTexture);

            if (RETURN72.Gameplay.BattlefieldCombat1972.HitMarkerTimer > 0f)
            {
                var hitSt = new GUIStyle(GUI.skin.label)
                {
                    font = vnFont,
                    fontSize = RETURN72.Gameplay.BattlefieldCombat1972.HitMarkerWasKill ? 22 : 18,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                hitSt.normal.textColor = RETURN72.Gameplay.BattlefieldCombat1972.HitMarkerWasKill
                    ? new Color(1.0f, 0.34f, 0.24f, 1f)
                    : new Color(1.0f, 0.92f, 0.46f, 1f);
                GUI.color = Color.white;
                GUI.Label(new Rect(cx - 18f, cy - 18f, 36f, 36f), "✕", hitSt);
            }

            var enemyNameSt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            enemyNameSt.normal.textColor = new Color(1.0f, 0.84f, 0.78f, 0.96f);

            var allyNameSt = new GUIStyle(enemyNameSt);
            allyNameSt.normal.textColor = new Color(0.80f, 0.98f, 0.84f, 0.95f);

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.IsDead) continue;

                bool isAlly = u.Faction == RETURN72.Gameplay.CombatFaction.Ally;
                Vector3 wp = u.transform.position + Vector3.up * u.HealthBarHeight;
                float dist = Vector3.Distance(followCamera.transform.position, wp);
                float maxBarDist = isAlly ? 44f : 52f;
                if (dist > maxBarDist) continue;

                Vector3 sp = followCamera.WorldToScreenPoint(wp);
                if (sp.z <= 0.1f) continue;

                float vx = sp.x / scale;
                float vy = (Screen.height - sp.y) / scale;
                float bw = u.UnitKind == RETURN72.Gameplay.EnemyUnitKind.Armor ? 98f : (isAlly ? 62f : 68f);
                float bh = u.UnitKind == RETURN72.Gameplay.EnemyUnitKind.Armor ? 8f : 6.5f;
                float bx = vx - bw * 0.5f;
                float by = vy - bh * 0.5f;

                GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.86f);
                GUI.DrawTexture(new Rect(bx - 1.5f, by - 1.5f, bw + 3f, bh + 3f), Texture2D.whiteTexture);

                float drainRatio = Mathf.Max(u.HealthRatio, u.DisplayedDrainRatio);
                if (drainRatio > u.HealthRatio + 0.005f)
                {
                    GUI.color = new Color(1.0f, 0.90f, 0.58f, 0.90f);
                    GUI.DrawTexture(new Rect(bx, by, bw * drainRatio, bh), Texture2D.whiteTexture);
                }

                if (isAlly)
                {
                    GUI.color = u.HealthRatio > 0.38f
                        ? new Color(0.24f, 0.84f, 0.44f, 0.96f)
                        : new Color(0.95f, 0.62f, 0.18f, 0.96f);
                }
                else
                {
                    GUI.color = new Color(0.90f, 0.20f, 0.16f, 0.96f);
                }
                GUI.DrawTexture(new Rect(bx, by, bw * u.HealthRatio, bh), Texture2D.whiteTexture);

                GUI.color = Color.white;
                bool showHpNumbers = u.RecentHitTimer > 0f || dist < 24f;
                string title = showHpNumbers
                    ? $"{u.DisplayName} ({Mathf.CeilToInt(u.CurrentHealth)})"
                    : u.DisplayName;
                GUI.Label(new Rect(bx - 34f, by - 16f, bw + 68f, 15f), title, isAlly ? allyNameSt : enemyNameSt);
            }
        }

        private void DrawObjectiveWaypointMarker()
        {
            if (followCamera == null || playerTransform == null) return;
            Vector3? objPos = RETURN72.Gameplay.MissionManager.Instance?.GetCurrentObjectiveWorldPosition();
            if (!objPos.HasValue) return;

            Vector3 wp = objPos.Value + Vector3.up * 2.1f;
            float dist = Vector3.Distance(playerTransform.position, objPos.Value);
            Vector3 sp = followCamera.WorldToScreenPoint(wp);
            float scale = UiScale;

            float vx = sp.x / scale;
            float vy = (Screen.height - sp.y) / scale;
            if (sp.z < 0.1f)
            {
                vx = Sw - vx;
                vy = Sh - 90f;
            }
            vx = Mathf.Clamp(vx, 84f, Sw - 84f);
            vy = Mathf.Clamp(vy, 70f, Sh - 96f);

            bool isFinalEndpoint = RETURN72.Gameplay.MissionManager.Instance != null &&
                                   RETURN72.Gameplay.MissionManager.Instance.IsOnFinalActObjective();
            float boxW = isFinalEndpoint ? 172f : 128f;
            GUI.color = isFinalEndpoint ? new Color(0.28f, 0.18f, 0.06f, 0.90f) : new Color(0.08f, 0.08f, 0.06f, 0.78f);
            GUI.DrawTexture(new Rect(vx - boxW * 0.5f, vy - 14f, boxW, 28f), pillDarkTex);
            var wpSt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            wpSt.normal.textColor = isFinalEndpoint
                ? new Color(1.0f, 0.92f, 0.44f, 1f)
                : new Color(1.0f, 0.88f, 0.36f, 1f);
            GUI.color = Color.white;
            string wpLabel = isFinalEndpoint
                ? $"⚑ ĐIỂM CUỐI HỒI • {Mathf.RoundToInt(dist)}m"
                : $"★ MỤC TIÊU • {Mathf.RoundToInt(dist)}m";
            GUI.Label(new Rect(vx - boxW * 0.5f, vy - 14f, boxW, 28f), wpLabel, wpSt);
        }

        private void DrawCombatGuideModal()
        {
            float w = 660f, h = 410f;
            float x = (Sw - w) * 0.5f, y = (Sh - h) * 0.5f;

            GUI.color = new Color(0.02f, 0.02f, 0.03f, 0.68f);
            GUI.DrawTexture(new Rect(0f, 0f, Sw, Sh), Texture2D.whiteTexture);

            RETURN72.UI.Return72VintageFrame.DrawFrameWithHeader(
                new Rect(x, y, w, h),
                "HƯỚNG DẪN NHIỆM VỤ & ĐIỀU KHIỂN",
                vnFont,
                () =>
                {
                    showCombatGuideModal = false;
                    PlayerPrefs.SetInt(PrefSeenCombatGuide, 1);
                    PlayerPrefs.Save();
                },
                out _,
                out _,
                out GUIStyle footerBtn);

            GUI.DrawTexture(new Rect(x + 24f, y + 62f, w - 48f, h - 134f), RETURN72.UI.Return72VintageFrame.InnerFrameTex);

            var bSt = new GUIStyle(GUI.skin.label) { font = vnFont, fontSize = 14, alignment = TextAnchor.UpperLeft, wordWrap = true };
            bSt.normal.textColor = new Color(0.92f, 0.92f, 0.88f, 0.98f);
            string body =
                "• MỤC TIÊU CỦA HẢI: Nhìn dòng nhiệm vụ ở góc trên trái và đi theo điểm [★ MỤC TIÊU] màu vàng trên màn hình (hoặc chấm vàng trên bản đồ nhỏ).\n\n" +
                "• TƯƠNG TÁC & CỐT TRUYỆN: Khi lại gần kỷ vật, đồng đội hoặc Điểm Ký Ức (≤ 2,5 m), bấm nút [TƯƠNG TÁC] lớn góc phải (hoặc phím E).\n\n" +
                "• CHIẾN ĐẤU 1972: Bấm [BẮN AK] (phím F/J) hoặc [LỰU] (phím G) để tiêu diệt lính địch & thiết giáp. Bấm [CÚI] (phím C) khi có cảnh báo pháo kích.\n\n" +
                "• DI CHUYỂN: Joystick trái (hoặc W A S D), giữ [CHẠY] (Shift), bấm [NHẢY] (Space), kéo nửa phải màn hình (hoặc giữ chuột phải) để xoay góc nhìn.";
            GUI.Label(new Rect(x + 38f, y + 74f, w - 76f, h - 156f), body, bSt);

            if (GUI.Button(new Rect(x + (w - 240f) * 0.5f, y + h - 58f, 240f, 42f), "ĐÃ HIỂU — BẮT ĐẦU", footerBtn))
            {
                showCombatGuideModal = false;
                PlayerPrefs.SetInt(PrefSeenCombatGuide, 1);
                PlayerPrefs.Save();
            }
        }
    }
}
