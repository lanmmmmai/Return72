using RETURN72.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RETURN72.UI
{
    /// <summary>
    /// Chân dung 3D của Saly cho khung thoại hướng dẫn: cùng bộ mô hình với các chiến sĩ trong game
    /// (saly.glb, dựng trong Blender từ bodoinu1: quân phục ô-liu, mũ cối, khăn rằn, túi dết, ba lô).
    /// Mô hình đặt xa thế giới (y = -500) trên layer riêng; một camera Overlay (URP camera stack) vẽ thẳng
    /// lên màn hình với phép chiếu lệch tâm để Saly nằm đúng ô chân dung — màu và độ trong suốt đúng như
    /// nhân vật trong cảnh (không qua RenderTexture). Chưa nạp xong / lỗi thì SalyGuideUI dùng ảnh 2D.
    /// </summary>
    public class SalyPortrait3D : MonoBehaviour
    {
        public const string ModelFile = "saly.glb";
        public const float Aspect = 0.70f;          // rộng / cao của ô chân dung
        private const int PortraitLayer = 30;
        private const float FovDeg = 24f;           // góc nhìn dọc của ô chân dung
        private static readonly Vector3 StageOrigin = new Vector3(0f, -500f, 0f);
        private const float BaseYaw = -22f;         // hơi xoay về phía khung chữ bên phải

        private static SalyPortrait3D instance;
        public static bool IsReady => instance != null && instance.ready;
        public static bool Failed => instance != null && instance.failed;

        private Camera cam;
        private Camera stackedOn;
        private Transform holder;
        private Animation anim;
        private bool ready, loading, failed;
        private float lastWanted = -10f;
        private Rect wantedPixels;

        /// <summary>
        /// Gọi mỗi khung (OnGUI) khi khung thoại Saly đang mở, với ô chân dung tính theo pixel màn hình
        /// (gốc trên-trái như GUI). Trả về true nếu Saly 3D đang được vẽ (khi đó không vẽ ảnh 2D).
        /// </summary>
        public static bool Request(Rect screenPixelsTopLeft)
        {
            if (instance == null)
            {
                var go = new GameObject("RETURN72_SalyPortrait3D");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<SalyPortrait3D>();
            }
            return instance.Want(screenPixelsTopLeft);
        }

        private bool Want(Rect r)
        {
            lastWanted = Time.unscaledTime;
            wantedPixels = r;
            if (failed) return false;
            if (!ready) { if (!loading) Load(); return false; }
            return Attach();
        }

        private async void Load()
        {
            loading = true;
            string path = Return72ModelPaths.Resolve(ModelFile);
            if (!Return72ModelPaths.Exists(path)) { failed = true; return; }

            var stage = new GameObject("Stage");
            stage.transform.SetParent(transform, false);
            stage.transform.position = StageOrigin;
            holder = new GameObject("Saly").transform;
            holder.SetParent(stage.transform, false);

            bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(path, holder);
            if (this == null) return;
            var rs = holder.GetComponentsInChildren<Renderer>(true);
            if (!ok || rs.Length == 0) { failed = true; Destroy(stage); return; }

            foreach (var t in holder.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PortraitLayer;
            foreach (var r in rs)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }

            // Cao 1.62 m, chân chạm StageOrigin.
            Bounds b = Encapsulate(rs);
            if (b.size.y > 0.01f) holder.localScale = Vector3.one * (1.62f / b.size.y);
            holder.rotation = Quaternion.Euler(0f, BaseYaw, 0f);
            b = Encapsulate(rs);
            holder.position += new Vector3(StageOrigin.x - b.center.x, StageOrigin.y - b.min.y, StageOrigin.z - b.center.z);

            anim = holder.GetComponentInChildren<Animation>(true);
            if (anim != null && anim.GetClip("Idle") != null)
            {
                anim.wrapMode = WrapMode.Loop;
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                anim.Play("Idle");
            }

            // Ánh sáng chiều tà: đèn chính ấm bên trái, đèn phụ lạnh, viền lửa phía sau. Tầm ngắn: chỉ chạm Saly.
            AddLight(stage.transform, new Vector3(-1.1f, 2.0f, 1.7f), new Color(1f, 0.82f, 0.62f), 3.0f);
            AddLight(stage.transform, new Vector3(1.3f, 1.3f, 1.2f), new Color(0.62f, 0.70f, 0.85f), 0.9f);
            AddLight(stage.transform, new Vector3(0.6f, 1.7f, -1.1f), new Color(1f, 0.58f, 0.28f), 2.2f);

            var camGo = new GameObject("SalyPortraitCam");
            camGo.transform.SetParent(stage.transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << PortraitLayer;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 10f;
            cam.allowHDR = false;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            data.renderPostProcessing = false;
            data.renderShadows = false;
            // Khung từ gối trở lên, camera ngang tầm ngực.
            var look = StageOrigin + new Vector3(0f, 1.12f, 0f);
            camGo.transform.position = StageOrigin + new Vector3(0f, 1.18f, 3.15f);
            camGo.transform.rotation = Quaternion.LookRotation(look - camGo.transform.position, Vector3.up);
            cam.enabled = false;

            ready = true;
            loading = false;
        }

        /// <summary>Gắn camera Saly vào stack của camera chính và đặt phép chiếu lệch tâm theo ô chân dung.</summary>
        private bool Attach()
        {
            var main = Camera.main;
            if (main == null) return false;
            var mainData = main.GetUniversalAdditionalCameraData();
            if (mainData == null || mainData.renderType != CameraRenderType.Base) return false;
            if (stackedOn != main)
            {
                Detach();
                if (!mainData.cameraStack.Contains(cam)) mainData.cameraStack.Add(cam);
                stackedOn = main;
            }
            main.cullingMask &= ~(1 << PortraitLayer);

            // Phép chiếu cho cả màn hình sao cho ô chân dung (pixel) có góc nhìn dọc FovDeg, tâm nhìn vào giữa ô.
            float W = main.pixelWidth, H = main.pixelHeight;
            Rect r = wantedPixels;
            float cx = r.center.x, cy = H - r.center.y;   // GUI (trên-trái) -> màn hình (dưới-trái)
            float n = cam.nearClipPlane;
            float k = 2f * n * Mathf.Tan(FovDeg * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1f, r.height);
            cam.projectionMatrix = Matrix4x4.Frustum((0f - cx) * k, (W - cx) * k, (0f - cy) * k, (H - cy) * k, n, cam.farClipPlane);
            cam.enabled = true;
            return true;
        }

        private void Detach()
        {
            if (stackedOn != null)
            {
                var d = stackedOn.GetUniversalAdditionalCameraData();
                if (d != null) d.cameraStack.Remove(cam);
            }
            stackedOn = null;
        }

        private static void AddLight(Transform parent, Vector3 local, Color c, float intensity)
        {
            var go = new GameObject("SalyLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.layer = PortraitLayer;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 5f;
            l.color = c;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        private static Bounds Encapsulate(Renderer[] rs)
        {
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        private void LateUpdate()
        {
            if (!ready) return;
            bool wanted = Time.unscaledTime - lastWanted < 0.25f;
            if (!wanted)
            {
                if (cam.enabled) { cam.enabled = false; Detach(); }
                return;
            }
            // Game tạm dừng (Hỏi Saly, timeScale = 0): tự đẩy hoạt ảnh Idle theo giờ thật để Saly vẫn thở.
            if (Time.timeScale < 0.01f && anim != null)
            {
                var st = anim["Idle"];
                if (st != null) { st.enabled = true; st.weight = 1f; st.time += Time.unscaledDeltaTime; anim.Sample(); }
            }
            // Nhịp thở / xoay nhẹ để nhân vật không đứng cứng.
            float t = Time.unscaledTime;
            holder.rotation = Quaternion.Euler(0f, BaseYaw + Mathf.Sin(t * 0.55f) * 4f, Mathf.Sin(t * 0.9f) * 0.6f);
        }

        private void OnDestroy()
        {
            Detach();
            if (instance == this) instance = null;
        }
    }
}
