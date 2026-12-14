using RETURN72.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace RETURN72.Player
{
    /// <summary>
    /// Camera góc nhìn thứ ba tự viết bằng C# (không cài Cinemachine):
    /// - Máy tính: giữ chuột phải kéo xoay, cuộn chuột để zoom.
    /// - Điện thoại: kéo ở nửa phải màn hình (ngoài các nút bấm) để xoay, chụm 2 ngón (pinch) để zoom.
    /// - Tự động đi theo mượt sau lưng Hải khi người chơi di chuyển mà không chạm xoay camera.
    /// - Dùng Physics.SphereCast chống xuyên tường thành, cổng vòm và công sự.
    /// </summary>
    [DisallowMultipleComponent]
    public class ThirdPersonCamera : MonoBehaviour
    {
        // Cài đặt > Điều khiển: Đảo trục dọc camera (lưu PlayerPrefs)
        private static int invertYCache = -1;
        public static bool InvertY
        {
            get { if (invertYCache < 0) invertYCache = PlayerPrefs.GetInt("R72_InvertY", 0); return invertYCache == 1; }
            set { invertYCache = value ? 1 : 0; PlayerPrefs.SetInt("R72_InvertY", invertYCache); }
        }

        public static ThirdPersonCamera Instance { get; private set; }

        [Header("Mục tiêu theo dõi")]
        [SerializeField] private Transform target;
        [SerializeField] private float standingPivotHeight = 1.48f;
        [SerializeField] private float crouchingPivotHeight = 1.02f;

        [Header("Khoảng cách & Góc nhìn")]
        [SerializeField] private float distance = 4.2f;
        [SerializeField] private float minDistance = 2.0f;
        [SerializeField] private float maxDistance = 8.0f;
        [SerializeField] private float minPitch = -20f;
        [SerializeField] private float maxPitch = 68f;

        [Header("Độ nhạy & Tự bám theo")]
        [SerializeField] private float mouseSensitivity = 0.16f;
        [SerializeField] private float touchSensitivity = 0.14f;
        [SerializeField] private float zoomStepMouse = 0.45f;
        [SerializeField] private float pinchZoomSensitivity = 0.012f;
        [SerializeField] private float autoAlignDelay = 1.6f;
        [SerializeField] private float autoAlignSpeed = 2.2f;

        [Header("Chống xuyên tường (SphereCast)")]
        [SerializeField] private float collisionRadius = 0.24f;
        [SerializeField] private float wallPadding = 0.12f;
        [SerializeField] private LayerMask collisionMask = ~0;

        private float yaw;
        private float pitch = 16f;
        private float targetDistance;
        private float currentDistance;
        private float currentPivotHeight;
        private float timeSinceManualLook = 10f;
        private float trauma;
        private float aimBlend;

        private int lookFingerId = -1;
        private Vector2 lastLookPos;
        private float prevPinchDist = -1f;

        public Transform Target
        {
            get => target;
            set
            {
                target = value;
                if (target != null)
                {
                    yaw = target.eulerAngles.y;
                }
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                return;
            }
            Instance = this;
            targetDistance = distance;
            currentDistance = distance;
            currentPivotHeight = standingPivotHeight;
            Vector3 e = transform.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            EventBus.Subscribe<PlayerShockFeedbackEvent>(OnShockFeedback);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerShockFeedbackEvent>(OnShockFeedback);
            lookFingerId = -1;
            prevPinchDist = -1f;
        }

        private void OnShockFeedback(PlayerShockFeedbackEvent evt)
        {
            AddTrauma(evt.Intensity);
        }

        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + amount);
        }

        public void SnapBehindTarget()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y;
            pitch = 16f;
            currentDistance = targetDistance;
        }

        private void LateUpdate()
        {
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            {
                return;
            }

            // Không can thiệp khi đang ở chế độ camera bay kiểm tra Thành cổ (Cmd+Shift+K)
            if (GetComponent<RETURN72.World.CitadelInspectCamera>() != null)
            {
                return;
            }

            if (target == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null && pc.enabled) target = pc.transform;
                if (target == null) return;
            }

            var pcComp = target.GetComponent<PlayerController>();
            if (pcComp != null && !pcComp.enabled)
            {
                return;
            }

            float dt = Time.deltaTime;
            float sensMul = GameManager.Instance != null ? GameManager.Instance.CameraSensitivity : 1.0f;

            bool manualLook = HandleMouseInput(sensMul) | HandleTouchLookAndPinch(sensMul);
            if (manualLook)
            {
                timeSinceManualLook = 0f;
            }
            else
            {
                timeSinceManualLook += dt;
            }
            bool isCrouching = pcComp != null && pcComp.IsCrouching;
            bool isMoving = pcComp != null && pcComp.CurrentSpeed > 0.25f;

            // Tự động xoay nhẹ theo lưng Hải khi người chơi đang bước đi và không tự xoay camera
            if (!manualLook && isMoving && timeSinceManualLook >= autoAlignDelay)
            {
                yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, dt * autoAlignSpeed);
            }

            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);

            float desiredPivotH = isCrouching ? crouchingPivotHeight : standingPivotHeight;
            currentPivotHeight = Mathf.Lerp(currentPivotHeight, desiredPivotH, Mathf.Clamp01(dt * 8f));
            Vector3 pivot = target.position + Vector3.up * currentPivotHeight;

            Quaternion orbitRot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 castDir = orbitRot * Vector3.back;

            // Đang ngắm súng / lựu đạn: máy quay dời qua vai phải, lại gần hơn để thấy tay cầm súng.
            var weaponPose = target.GetComponent<PlayerWeaponPose>();
            bool aiming = weaponPose != null && weaponPose.WantsShoulderCamera;
            aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, dt * (aiming ? 5f : 2.5f));
            float shoulder = Mathf.SmoothStep(0f, 1f, aimBlend);
            if (shoulder > 0.001f)
            {
                Vector3 side = orbitRot * Vector3.right; side.y = 0f;
                Vector3 shifted = pivot + side.normalized * (0.95f * shoulder) + Vector3.up * (0.08f * shoulder);
                if (!Physics.Linecast(pivot, shifted, collisionMask, QueryTriggerInteraction.Ignore)) pivot = shifted;
            }
            float wantDist = Mathf.Lerp(targetDistance, Mathf.Min(targetDistance, 2.4f), shoulder);

            // Kiểm tra SphereCast chống xuyên tường thành / cổng / hầm
            float resolvedDist = wantDist;
            RaycastHit[] hits = Physics.SphereCastAll(pivot, collisionRadius, castDir, wantDist, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.transform == null) continue;
                if (h.transform == target || h.transform.IsChildOf(target)) continue;
                float safeD = Mathf.Max(0.55f, h.distance - wallPadding);
                if (safeD < resolvedDist)
                {
                    resolvedDist = safeD;
                }
            }

            // Thu gần ngay lập tức khi đụng tường, giãn ra mượt khi hết vật cản
            float distSpeed = resolvedDist < currentDistance ? 24f : 7f;
            currentDistance = Mathf.Lerp(currentDistance, resolvedDist, Mathf.Clamp01(dt * distSpeed));

            Vector3 finalPos = pivot + castDir * currentDistance;

            // Rung chấn trầm khi có pháo kích / chuyển thời kỳ
            if (trauma > 0.001f)
            {
                trauma = Mathf.Max(0f, trauma - dt * 1.4f);
                float shake = trauma * trauma * 0.16f;
                finalPos += new Vector3(
                    (Mathf.PerlinNoise(Time.time * 22f, 1.3f) - 0.5f) * 2f * shake,
                    (Mathf.PerlinNoise(2.7f, Time.time * 24f) - 0.5f) * 2f * shake,
                    0f);
            }

            transform.position = finalPos;
            transform.rotation = Quaternion.LookRotation(pivot - finalPos, Vector3.up);
        }

        private bool HandleMouseInput(float sensMul)
        {
            if (Touch.activeTouches.Count > 0) return false;
            var mouse = Mouse.current;
            if (mouse == null) return false;

            bool used = false;
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0.001f)
                {
                    yaw += delta.x * mouseSensitivity * sensMul;
                    pitch -= delta.y * mouseSensitivity * sensMul * (InvertY ? -1f : 1f);
                    used = true;
                }
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                targetDistance -= Mathf.Sign(scroll) * zoomStepMouse;
                used = true;
            }
            return used;
        }

        private bool HandleTouchLookAndPinch(float sensMul)
        {
            var touches = Touch.activeTouches;
            if (touches.Count == 0)
            {
                lookFingerId = -1;
                prevPinchDist = -1f;
                return false;
            }

            // Chụm 2 ngón ở nửa phải màn hình (hoặc khi không kéo joystick) để Zoom
            if (touches.Count >= 2)
            {
                Touch t0 = touches[0];
                Touch t1 = touches[1];
                bool neitherIsMoveStick = !MobileCombatSkillHUD.IsFingerUsedByControl(t0.finger.index)
                                          && !MobileCombatSkillHUD.IsFingerUsedByControl(t1.finger.index);
                if (neitherIsMoveStick)
                {
                    float curDist = Vector2.Distance(t0.screenPosition, t1.screenPosition);
                    if (prevPinchDist > 0f)
                    {
                        float diff = curDist - prevPinchDist;
                        targetDistance -= diff * pinchZoomSensitivity;
                    }
                    prevPinchDist = curDist;
                    lookFingerId = -1;
                    return true;
                }
            }
            prevPinchDist = -1f;

            // Kéo 1 ngón ở nửa phải màn hình (ngoài nút bấm) để xoay Camera
            bool foundLookFinger = false;
            foreach (var t in touches)
            {
                if (t.finger.index == lookFingerId)
                {
                    foundLookFinger = true;
                    Vector2 delta = t.screenPosition - lastLookPos;
                    lastLookPos = t.screenPosition;
                    yaw += delta.x * touchSensitivity * sensMul;
                    pitch -= delta.y * touchSensitivity * sensMul * (InvertY ? -1f : 1f);
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                    {
                        lookFingerId = -1;
                    }
                    return true;
                }
            }

            if (!foundLookFinger)
            {
                lookFingerId = -1;
                foreach (var t in touches)
                {
                    if (t.phase != UnityEngine.InputSystem.TouchPhase.Began) continue;
                    if (t.screenPosition.x < Screen.width * 0.45f) continue;
                    if (MobileCombatSkillHUD.IsScreenPointOverButton(t.screenPosition)) continue;

                    lookFingerId = t.finger.index;
                    lastLookPos = t.screenPosition;
                    return true;
                }
            }
            return false;
        }
    }
}
