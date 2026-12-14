// Chỉ biên dịch trong Editor và bản build kiểm thử (ký hiệu R72_DEV, bật trong Return72VideoEncode.BuildCapturePlayer);
// bản phát hành (itch, iOS, WebGL) không chứa code này.
#if UNITY_EDITOR || R72_DEV
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using RETURN72.Core;
using UnityEngine;

namespace RETURN72.Dev
{
    /// <summary>
    /// Chỉ dùng cho chơi thử tự động: xếp một hàng NPC (nạp glb lúc chạy như trong game), đứng yên ở một khung hình
    /// của hoạt ảnh cho trước, ghim máy quay nhìn vào hàng để chụp — kiểm tra mô hình dựng lại hiện đúng trong game.
    /// </summary>
    [DefaultExecutionOrder(10000)]   // sau bộ điều khiển camera để giữ khung hình
    public class Return72NpcLineup : MonoBehaviour
    {
        private readonly List<GameObject> people = new List<GameObject>();
        private Vector3 camPos, lookAt;
        private bool pin;

        public int Loaded => people.Count;

        public static Return72NpcLineup Create() => new GameObject("RETURN72_Dev_NpcLineup").AddComponent<Return72NpcLineup>();

        /// <summary>Nạp các file thành hàng dọc theo trục z từ 'start', cách nhau 'gap' m, mọi người quay theo góc 'yaw'.</summary>
        public IEnumerator Load(IList<string> files, Vector3 start, float gap, float yaw)
        {
            for (int i = 0; i < files.Count; i++)
            {
                string path = Return72ModelPaths.Resolve(files[i]);
                if (!Return72ModelPaths.Exists(path)) continue;
                var holder = new GameObject("Lineup_" + files[i]);
                holder.transform.SetParent(transform, false);
                Task<bool> t = Return72RuntimeGltfCache.InstantiateIntoAsync(path, holder.transform);
                while (!t.IsCompleted) yield return null;
                if (!t.Result) { Destroy(holder); continue; }
                var rs = holder.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) { Destroy(holder); continue; }
                Bounds b = rs[0].bounds;
                for (int k = 1; k < rs.Length; k++) b.Encapsulate(rs[k].bounds);
                if (b.size.y > 0.01f) holder.transform.localScale = Vector3.one * (1.68f / b.size.y);
                holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                holder.transform.position = start + Vector3.forward * (gap * i);
                Bounds wb = rs[0].bounds;
                for (int k = 1; k < rs.Length; k++) wb.Encapsulate(rs[k].bounds);
                holder.transform.position += new Vector3(0f, start.y - wb.min.y, 0f);
                people.Add(holder);
            }
        }

        /// <summary>Đặt mọi người về khung hình 'frac' (0..1) của hoạt ảnh 'clip' và giữ đứng yên.</summary>
        public void Pose(string clip, float frac)
        {
            foreach (var p in people)
            {
                var anim = p.GetComponentInChildren<Animation>(true);
                if (anim == null || anim.GetClip(clip) == null) continue;
                anim.Play(clip);
                var st = anim[clip];
                st.time = st.length * frac;
                st.speed = 0f;
                anim.Sample();
            }
        }

        /// <summary>Với mỗi người, dò 'steps' khung của 'clip' và dừng ở khung hai bàn chân cách xa nhau nhất (bước dài nhất).</summary>
        public void PoseWidestStride(string clip, int steps = 24)
        {
            foreach (var p in people)
            {
                var anim = p.GetComponentInChildren<Animation>(true);
                if (anim == null || anim.GetClip(clip) == null) continue;
                Transform fl = null, fr = null;
                foreach (var t in p.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if (n.Contains("foot") && !n.Contains("tail"))
                    {
                        if (fl == null && (n.EndsWith(".l") || n.EndsWith("_l") || n.EndsWith("left"))) fl = t;
                        else if (fr == null && (n.EndsWith(".r") || n.EndsWith("_r") || n.EndsWith("right"))) fr = t;
                    }
                }
                anim.Play(clip);
                var st = anim[clip];
                st.speed = 0f;
                float best = 0.3f, bestD = -1f;
                if (fl != null && fr != null)
                {
                    for (int i = 0; i < steps; i++)
                    {
                        float f = i / (float)steps;
                        st.time = st.length * f;
                        anim.Sample();
                        Vector3 d = fl.position - fr.position; d.y = 0f;
                        if (d.magnitude > bestD) { bestD = d.magnitude; best = f; }
                    }
                }
                st.time = st.length * best;
                anim.Sample();
            }
        }

        /// <summary>Xoay mọi người tại chỗ sang góc 'yaw' (vd. chụp nghiêng để thấy bước chân).</summary>
        public void SetYaw(float yaw)
        {
            foreach (var p in people) p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void PinCamera(Vector3 pos, Vector3 target) { camPos = pos; lookAt = target; pin = true; }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (!pin || cam == null) return;
            cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(lookAt - camPos, Vector3.up));
        }
    }
}
#endif
