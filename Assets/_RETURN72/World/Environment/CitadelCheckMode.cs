using RETURN72.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace RETURN72.World
{
    /// <summary>
    /// Chế độ kiểm tra Thành cổ: bỏ cảnh mở đầu + màn đăng nhập, bật camera bay tự do với các điểm nhìn đặt sẵn.
    /// Bật bằng menu RETURN72 > Kiểm tra Thành cổ > Chạy kiểm tra (chỉ trong Editor, tự tắt khi dừng Play).
    /// </summary>
    public static class CitadelCheckMode
    {
        public const string SessionKey = "RETURN72_CitadelCheckMode";

        public static bool Enabled
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.SessionState.GetBool(SessionKey, false);
#else
                return false;
#endif
            }
        }

        // AfterSceneLoad chạy sau Awake và trước Start, nên kịp tắt cảnh mở đầu của CitadelModelPlacer
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Apply()
        {
            if (!Enabled) return;

            var placer = Object.FindAnyObjectByType<CitadelModelPlacer>();
            if (placer != null) placer.PlayOpeningOnStart = false;

            // Không cho Hải đi theo phím WASD trong lúc bay camera
            foreach (var pc in Object.FindObjectsByType<PlayerController>())
            {
                pc.enabled = false;
            }

            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (cam != null && cam.GetComponent<CitadelInspectCamera>() == null)
            {
                cam.gameObject.AddComponent<CitadelInspectCamera>();
            }
            Debug.Log("[CitadelCheckMode] Đang ở chế độ kiểm tra: phím 1–8 đổi điểm nhìn, chuột phải + WASD/QE để bay, H ẩn/hiện bảng.");
        }
    }

    /// <summary>Camera bay tự do cho chế độ kiểm tra. Máy tính: chuột phải + WASD/QE. Điện thoại: nửa trái di chuyển, nửa phải xoay.</summary>
    public class CitadelInspectCamera : MonoBehaviour
    {
        private struct Viewpoint
        {
            public string name;
            public Vector3 pos;
            public Vector3 lookAt;
            public Viewpoint(string n, Vector3 p, Vector3 l) { name = n; pos = p; lookAt = l; }
        }

        // Tâm thành = Đài tưởng niệm (0, 52); cạnh thành 104 m (xem CitadelCompletionBuilder)
        private static readonly Viewpoint[] Views =
        {
            new Viewpoint("Cổng Tiền (Nam)", new Vector3(0f, 4f, -40f), new Vector3(0f, 4f, 0f)),
            new Viewpoint("Toàn cảnh trên cao", new Vector3(0f, 125f, -70f), new Vector3(0f, 0f, 52f)),
            new Viewpoint("Cổng Hữu (Tây)", new Vector3(-92f, 6f, 52f), new Vector3(-52f, 4f, 52f)),
            new Viewpoint("Cổng Tả (Đông)", new Vector3(92f, 6f, 52f), new Vector3(52f, 4f, 52f)),
            new Viewpoint("Cổng Hậu (Bắc)", new Vector3(0f, 6f, 146f), new Vector3(0f, 4f, 104f)),
            new Viewpoint("Pháo đài góc Tây Nam", new Vector3(-82f, 16f, -28f), new Vector3(-52f, 3f, 0f)),
            new Viewpoint("Đài tưởng niệm", new Vector3(0f, 8f, 24f), new Vector3(0f, 5f, 52f)),
            new Viewpoint("Nối tường mới với tường gốc", new Vector3(26f, 9f, -14f), new Vector3(15f, 4f, 0f)),
        };

        [SerializeField] private float moveSpeed = 12f;
        [SerializeField] private float lookSensitivity = 0.15f;
        [SerializeField] private float touchLookSensitivity = 0.12f;

        private float yaw, pitch;
        private bool showPanel = true;
        private int initFrames = 3;
        private float fps;
        private int lookFinger = -1;
        private Vector2 lastLookPos;
        private float verticalInput;

        private void OnEnable() { EnhancedTouchSupport.Enable(); }

        private void Update()
        {
            // Đợi vài khung để CitadelModelPlacer đặt camera khởi đầu xong rồi mới ghi đè
            if (initFrames > 0)
            {
                initFrames--;
                if (initFrames == 0) GoTo(1);
                return;
            }

            float dt = Time.unscaledDeltaTime;
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(dt, 0.0001f), 0.1f);

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null)
            {
                for (int i = 0; i < Views.Length && i < 9; i++)
                {
                    var key = kb[(Key)((int)Key.Digit1 + i)];
                    if (key != null && key.wasPressedThisFrame) GoTo(i);
                }
                if (kb.hKey.wasPressedThisFrame) showPanel = !showPanel;
            }

            // Xoay: chuột phải trên máy tính, ngón tay ở nửa phải màn hình trên điện thoại
            Vector2 look = Vector2.zero;
            if (mouse != null && mouse.rightButton.isPressed) look = mouse.delta.ReadValue() * lookSensitivity;
            look += ReadTouchLook() * touchLookSensitivity;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -89f, 89f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            Vector3 move = Vector3.zero;
            float speed = moveSpeed;
            if (kb != null)
            {
                if (kb.wKey.isPressed) move += Vector3.forward;
                if (kb.sKey.isPressed) move += Vector3.back;
                if (kb.aKey.isPressed) move += Vector3.left;
                if (kb.dKey.isPressed) move += Vector3.right;
                if (kb.eKey.isPressed) move += Vector3.up;
                if (kb.qKey.isPressed) move += Vector3.down;
                if (kb.shiftKey.isPressed) speed *= 4f;
            }
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) moveSpeed = Mathf.Clamp(moveSpeed * (scroll > 0 ? 1.15f : 0.87f), 2f, 120f);
            }

            Vector2 joy = MobileTouchJoystick.Value;
            move += new Vector3(joy.x, verticalInput, joy.y);

            Vector3 world = transform.rotation * new Vector3(move.x, 0f, move.z) + Vector3.up * move.y;
            transform.position += world * speed * dt;
        }

        private Vector2 ReadTouchLook()
        {
            Vector2 delta = Vector2.zero;
            bool found = false;
            foreach (var t in Touch.activeTouches)
            {
                if (t.finger.index == lookFinger)
                {
                    found = true;
                    delta = t.screenPosition - lastLookPos;
                    lastLookPos = t.screenPosition;
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled) lookFinger = -1;
                    break;
                }
            }
            if (!found)
            {
                lookFinger = -1;
                foreach (var t in Touch.activeTouches)
                {
                    // Nửa phải, bỏ qua vùng bảng nút bên phải
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Began && t.screenPosition.x > Screen.width * 0.5f && t.screenPosition.x < Screen.width - PanelWidth())
                    {
                        lookFinger = t.finger.index;
                        lastLookPos = t.screenPosition;
                        break;
                    }
                }
            }
            return delta;
        }

        private void GoTo(int i)
        {
            if (i < 0 || i >= Views.Length) return;
            transform.position = Views[i].pos;
            Vector3 dir = Views[i].lookAt - Views[i].pos;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up).eulerAngles;
            yaw = rot.y;
            pitch = rot.x > 180f ? rot.x - 360f : rot.x;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        private static float PanelWidth() => Mathf.Clamp(Screen.width * 0.22f, 220f, 340f);

        private void OnGUI()
        {
            float s = Mathf.Max(1f, Screen.height / 720f);
            var btn = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(13 * s), alignment = TextAnchor.MiddleLeft };
            var lbl = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(12 * s) };
            float w = PanelWidth();
            float x = Screen.width - w - 10f;
            float rowH = 30f * s;

            if (GUI.Button(new Rect(x, 10f, w, rowH), showPanel ? "Ẩn bảng kiểm tra (H)" : "Hiện bảng kiểm tra (H)", btn)) showPanel = !showPanel;
            if (!showPanel) return;

            float y = 10f + rowH + 6f;
            GUI.Box(new Rect(x - 4f, y - 4f, w + 8f, rowH * (Views.Length + 4) + 16f), GUIContent.none);
            GUI.Label(new Rect(x, y, w, rowH), $"KIỂM TRA THÀNH CỔ   {fps:0} fps", lbl);
            y += rowH;
            for (int i = 0; i < Views.Length; i++)
            {
                if (GUI.Button(new Rect(x, y, w, rowH - 2f), $"{i + 1}. {Views[i].name}", btn)) GoTo(i);
                y += rowH;
            }

            // Nút lên/xuống cho điện thoại (giữ để bay)
            float half = (w - 6f) * 0.5f;
            verticalInput = 0f;
            if (GUI.RepeatButton(new Rect(x, y, half, rowH - 2f), "▲ Lên", btn)) verticalInput = 1f;
            if (GUI.RepeatButton(new Rect(x + half + 6f, y, half, rowH - 2f), "▼ Xuống", btn)) verticalInput = -1f;
            y += rowH;

            Vector3 p = transform.position;
            GUI.Label(new Rect(x, y, w, rowH * 2f), $"Vị trí: {p.x:0.0}, {p.y:0.0}, {p.z:0.0}\nChuột phải + WASD/QE, Shift nhanh, cuộn đổi tốc độ", lbl);
        }
    }
}
