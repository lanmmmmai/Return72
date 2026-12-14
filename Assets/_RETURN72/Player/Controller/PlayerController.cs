using RETURN72.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RETURN72.Player
{
    /// <summary>
    /// Điều khiển nhân vật chính Hải (20 tuổi, sinh viên Lịch sử / chiến sĩ trinh sát năm 1972) bằng CharacterController:
    /// - Máy tính: WASD di chuyển, Shift chạy, Space nhảy, C cúi nấp, E tương tác.
    /// - Điện thoại: Joystick dưới trái + các nút Nhảy / Tương tác / Cúi / Chạy trong vùng Safe Area.
    /// - Đồng bộ ThirdPersonCamera (chống xuyên tường), PlayerAnimation (7 clip xương) và PlayerSurvivalStats ("Sức người").
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Input (Assets/InputSystem_Actions.inputactions)")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Tốc độ di chuyển (m/s)")]
        [SerializeField] private float walkSpeed = 2f;
        [SerializeField] private float runSpeed = 5f;
        [SerializeField] private float crouchSpeed = 1.25f;
        [SerializeField] private float carrySpeed = 1.45f;
        [SerializeField] private float rotationSpeed = 720f;

        [Header("Nhảy, Cúi & Trọng lực")]
        [SerializeField] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float groundedStick = -2f;
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchingHeight = 1.15f;

        [Header("Camera")]
        [SerializeField] private Transform cameraTransform;

        private CharacterController controller;
        private PlayerAnimation playerAnimation;
        private PlayerSurvivalStats survivalStats;

        private InputActionMap playerMap;
        private InputAction moveAction;
        private InputAction sprintAction;
        private InputAction jumpAction;
        private InputAction crouchAction;
        private InputAction interactAction;

        private Vector3 verticalVelocity;

        public bool IsGrounded => controller != null && controller.isGrounded;
        public bool IsRunning { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsCarrying => survivalStats != null && survivalStats.IsCarryingComrade;
        public float CurrentSpeed { get; private set; }
        public PlayerSurvivalStats SurvivalStats => survivalStats;
        public PlayerAnimation AnimationController => playerAnimation;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.slopeLimit = 45f;
            controller.stepOffset = 0.3f;
            controller.minMoveDistance = 0f;

            playerAnimation = GetComponent<PlayerAnimation>();
            if (playerAnimation == null) playerAnimation = gameObject.AddComponent<PlayerAnimation>();

            survivalStats = GetComponent<PlayerSurvivalStats>();
            if (survivalStats == null) survivalStats = gameObject.AddComponent<PlayerSurvivalStats>();

            if (inputActions != null)
            {
                playerMap = inputActions.FindActionMap("Player", false);
                if (playerMap != null)
                {
                    moveAction = playerMap.FindAction("Move", false);
                    sprintAction = playerMap.FindAction("Sprint", false);
                    jumpAction = playerMap.FindAction("Jump", false);
                    crouchAction = playerMap.FindAction("Crouch", false);
                    interactAction = playerMap.FindAction("Interact", false);
                }
            }

            EnsureThirdPersonCamera();
        }

        private void EnsureThirdPersonCamera()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
            if (cameraTransform != null)
            {
                var tpc = cameraTransform.GetComponent<ThirdPersonCamera>();
                if (tpc == null)
                {
                    tpc = cameraTransform.gameObject.AddComponent<ThirdPersonCamera>();
                }
                tpc.Target = transform;
            }
        }

        private void OnEnable()
        {
            playerMap?.Enable();
            verticalVelocity = Vector3.zero;
            EnsureThirdPersonCamera();
            var anim = GetComponent<PlayerAnimation>();
            anim?.SetVisualVisible(true);
        }

        private void OnDisable()
        {
            playerMap?.Disable();
            verticalVelocity = Vector3.zero;
        }

        public void TeleportSafe(Vector3 worldPos, float yawDegrees)
        {
            bool wasEnabled = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            verticalVelocity = Vector3.zero;
            transform.position = worldPos;
            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            if (controller != null) controller.enabled = wasEnabled;
        }

        public void SetCrouchState(bool crouch)
        {
            IsCrouching = crouch;
            float h = IsCrouching ? crouchingHeight : standingHeight;
            if (controller != null)
            {
                controller.height = h;
                controller.center = new Vector3(0f, h * 0.5f, 0f);
            }
        }

        public void ToggleCrouch()
        {
            SetCrouchState(!IsCrouching);
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            {
                CurrentSpeed = 0f;
                verticalVelocity = Vector3.zero;
                playerAnimation?.SyncLocomotion(0f, false, true, IsCrouching, IsCarrying, Time.deltaTime);
                return;
            }

            // Bảo vệ chống lọt sàn / tụt xuống lòng hào nước dưới mọi tình huống vật lý
            if (transform.position.y < -0.55f)
            {
                RecoverAboveWaterOrGround();
            }

            float dt = Time.deltaTime;
            var kb = Keyboard.current;

            // 1. Xử lý Cúi / Nấp (phím C, nút Crouch InputSystem hoặc nút Cúi trên Mobile HUD)
            bool crouchTogglePressed = (crouchAction != null && crouchAction.WasPressedThisFrame())
                                       || (kb != null && kb.cKey.wasPressedThisFrame && (crouchAction == null))
                                       || MobileCombatSkillHUD.ConsumeCrouchToggle();
            if (crouchTogglePressed)
            {
                ToggleCrouch();
            }

            // 2. Xử lý Tương tác (phím E hoặc nút Tương tác trên Mobile HUD)
            bool interactPressed = (kb != null && kb.eKey.wasPressedThisFrame)
                                   || (interactAction != null && interactAction.WasPressedThisFrame())
                                   || MobileCombatSkillHUD.ConsumeInteractPress();
            if (interactPressed)
            {
                if (RETURN72.Gameplay.InteractionDetector.TryTriggerCurrentInteractable(this))
                {
                    playerAnimation?.TriggerInteractAnimation();
                }
            }

            // 3. Đọc hướng di chuyển từ bàn phím/gamepad + Joystick cảm ứng
            Vector2 rawMove = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
            if (rawMove.sqrMagnitude < 0.001f && kb != null)
            {
                float kx = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float ky = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                rawMove = new Vector2(kx, ky);
            }

            Vector2 touchMove = MobileCombatSkillHUD.HudActive ? MobileCombatSkillHUD.MoveInput : MobileTouchJoystick.Value;
            Vector2 input = Vector2.ClampMagnitude(rawMove + touchMove, 1f);
            Vector3 moveDir = GetCameraRelativeDirection(input);

            bool hasInput = moveDir.sqrMagnitude > 0.001f;
            bool wantsSprint = (sprintAction != null && sprintAction.IsPressed())
                               || (kb != null && kb.leftShiftKey.isPressed)
                               || MobileCombatSkillHUD.SprintHeld
                               || touchMove.magnitude > 0.90f;

            bool canSprint = survivalStats == null || survivalStats.CanSprint;
            IsRunning = hasInput && wantsSprint && canSprint && !IsCrouching && !IsCarrying;
            if (IsRunning && IsCrouching)
            {
                SetCrouchState(false);
            }

            float targetSpeed = 0f;
            if (hasInput)
            {
                if (IsCarrying) targetSpeed = carrySpeed;
                else if (IsCrouching) targetSpeed = crouchSpeed;
                else if (IsRunning) targetSpeed = runSpeed;
                else targetSpeed = walkSpeed;
            }
            CurrentSpeed = targetSpeed;

            survivalStats?.TickStamina(dt, hasInput, IsRunning, IsCrouching);

            if (hasInput)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, rotationSpeed * dt);
            }

            // 4. Trọng lực & Nhảy (Space hoặc nút Nhảy trên Mobile HUD)
            if (IsGrounded && verticalVelocity.y < 0f)
            {
                verticalVelocity.y = groundedStick;
            }

            bool jumpPressed = (jumpAction != null && jumpAction.WasPressedThisFrame())
                               || (kb != null && kb.spaceKey.wasPressedThisFrame && jumpAction == null)
                               || MobileCombatSkillHUD.ConsumeJumpPress();
            if (jumpPressed && IsGrounded && !IsCarrying)
            {
                if (IsCrouching)
                {
                    SetCrouchState(false);
                }
                else if (survivalStats == null || survivalStats.TryConsumeJumpStamina())
                {
                    verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                    playerAnimation?.TriggerJumpAnimation();
                }
            }

            verticalVelocity.y += gravity * dt;

            Vector3 motion = moveDir * targetSpeed + Vector3.up * verticalVelocity.y;
            controller.Move(motion * dt);

            float normSpeed = targetSpeed / Mathf.Max(0.1f, runSpeed);
            playerAnimation?.SyncLocomotion(normSpeed, IsRunning, IsGrounded, IsCrouching, IsCarrying, dt);
        }

        private Vector3 GetCameraRelativeDirection(Vector2 input)
        {
            if (input.sqrMagnitude < 0.0001f) return Vector3.zero;

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;

            if (cameraTransform != null)
            {
                forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
            }

            Vector3 dir = forward * input.y + right * input.x;
            return Vector3.ClampMagnitude(dir, 1f);
        }

        private void RecoverAboveWaterOrGround()
        {
            Vector3 cur = transform.position;
            Vector3 safeTarget = new Vector3(0f, 0.24f, 11.5f);

            // Nếu đang ở khu cầu Cổng Tiền (|x| < 4, z trong [-26, -5]) -> đặt thẳng lên mặt cầu đá y = 0.22
            if (Mathf.Abs(cur.x) < 4.5f && cur.z >= -26f && cur.z <= -5f)
            {
                safeTarget = new Vector3(Mathf.Clamp(cur.x, -1.6f, 1.6f), 0.24f, cur.z);
            }
            else if (Physics.Raycast(new Vector3(cur.x, 12f, cur.z), Vector3.down, out RaycastHit hit, 13f) && hit.point.y > -0.45f)
            {
                safeTarget = new Vector3(cur.x, hit.point.y + 0.08f, cur.z);
            }

            TeleportSafe(safeTarget, transform.eulerAngles.y);
        }
    }
}
