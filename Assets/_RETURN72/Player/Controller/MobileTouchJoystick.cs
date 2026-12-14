using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace RETURN72.Player
{
    /// <summary>
    /// Joystick ảo cho điện thoại/tablet. Chạm ở nửa trái màn hình để kéo, thả tay để dừng.
    /// Kết quả đưa qua <see cref="Value"/>; PlayerController cộng thêm vào input bàn phím/gamepad.
    /// Tự tạo khi chạy trên thiết bị cảm ứng (xem RuntimeBootstrap).
    /// </summary>
    public class MobileTouchJoystick : MonoBehaviour
    {
        public static Vector2 Value { get; private set; }

        [Tooltip("Bán kính vùng kéo tính theo tỉ lệ chiều cao màn hình.")]
        [SerializeField, Range(0.05f, 0.4f)] private float radiusScreenRatio = 0.12f;
        [Tooltip("Tỉ lệ chiều rộng màn hình được coi là vùng joystick (từ trái sang).")]
        [SerializeField, Range(0.2f, 0.6f)] private float zoneWidthRatio = 0.45f;
        [SerializeField] private float deadZone = 0.15f;
        [SerializeField] private Color baseColor = new Color(1f, 1f, 1f, 0.25f);
        [SerializeField] private Color knobColor = new Color(1f, 1f, 1f, 0.5f);

        private int activeFingerId = -1;
        private Vector2 origin;
        private Vector2 knob;
        private Texture2D whiteTex;

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            EnhancedTouchSupport.Disable();
            Value = Vector2.zero;
        }

        private void Update()
        {
            float radius = Screen.height * radiusScreenRatio;
            float zoneMaxX = Screen.width * zoneWidthRatio;

            Touch tracked = default;
            bool found = false;
            foreach (var t in Touch.activeTouches)
            {
                if (t.finger.index == activeFingerId) { tracked = t; found = true; break; }
            }

            if (!found)
            {
                activeFingerId = -1;
                Value = Vector2.zero;

                foreach (var t in Touch.activeTouches)
                {
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Began && t.screenPosition.x < zoneMaxX)
                    {
                        activeFingerId = t.finger.index;
                        origin = t.screenPosition;
                        knob = origin;
                        break;
                    }
                }
                return;
            }

            Vector2 offset = tracked.screenPosition - origin;
            Vector2 clamped = Vector2.ClampMagnitude(offset, radius);
            knob = origin + clamped;

            Vector2 v = clamped / radius;
            if (v.magnitude < deadZone) v = Vector2.zero;
            Value = v;

            if (tracked.phase == UnityEngine.InputSystem.TouchPhase.Ended || tracked.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
            {
                activeFingerId = -1;
                Value = Vector2.zero;
            }
        }

        private void OnGUI()
        {
            if (activeFingerId < 0) return;

            if (whiteTex == null)
            {
                whiteTex = Texture2D.whiteTexture;
            }

            float radius = Screen.height * radiusScreenRatio;
            // Tọa độ GUI gốc ở góc trên trái, Touch gốc ở góc dưới trái
            Vector2 o = new Vector2(origin.x, Screen.height - origin.y);
            Vector2 k = new Vector2(knob.x, Screen.height - knob.y);

            GUI.color = baseColor;
            GUI.DrawTexture(new Rect(o.x - radius, o.y - radius, radius * 2f, radius * 2f), whiteTex);
            GUI.color = knobColor;
            float kr = radius * 0.45f;
            GUI.DrawTexture(new Rect(k.x - kr, k.y - kr, kr * 2f, kr * 2f), whiteTex);
            GUI.color = Color.white;
        }
    }

    /// <summary>Tự bật joystick và cấu hình hiệu năng khi chạy trên điện thoại.</summary>
    public static class RuntimeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            bool touch = Application.isMobilePlatform || Touchscreen.current != null;
            if (!touch) return;

            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (Object.FindAnyObjectByType<MobileTouchJoystick>() == null)
            {
                new GameObject("MobileTouchJoystick").AddComponent<MobileTouchJoystick>();
            }
        }
    }
}
