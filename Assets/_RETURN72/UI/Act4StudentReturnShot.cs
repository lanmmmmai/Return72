using System.Collections.Generic;
using RETURN72.Core;
using UnityEngine;

namespace RETURN72.UI
{
    /// <summary>
    /// H4-03 (Lock 10, đã chốt: thân thể quay lại): sau chữ "Hết", một khung hình tĩnh — người sinh viên (hai_2020.glb)
    /// đứng ở Cửa Tây hiện tại giữa đoàn bạn cùng lớp, không thoại, rồi tắt. Máy quay đứng yên, không chuyển động.
    /// Act4MemorialEpilogue gọi Prepare() khi mở trang kết (nạp model trước) và Show()/Hide() đúng nhịp.
    /// </summary>
    [DefaultExecutionOrder(10000)]   // chạy sau bộ điều khiển camera để giữ khung hình đứng yên
    public class Act4StudentReturnShot : MonoBehaviour
    {
        private static Act4StudentReturnShot instance;
        private static readonly Vector3 GroupCenter = new Vector3(-47.2f, 0.02f, 52.0f);
        private static readonly Vector3 CamPos = new Vector3(-38.6f, 1.65f, 49.4f);
        private static readonly Vector3 LookAt = new Vector3(-47.2f, 1.25f, 52.0f);

        private readonly List<GameObject> people = new List<GameObject>();
        private readonly List<Renderer> hiddenPlayer = new List<Renderer>();
        private readonly List<Behaviour> hiddenMarkerLights = new List<Behaviour>();
        private bool showing;
        private Camera cam;
        private Vector3 savedPos;
        private Quaternion savedRot;

        public static void Prepare()
        {
            if (instance != null) return;
            var go = new GameObject("RETURN72_Act4StudentReturnShot");
            instance = go.AddComponent<Act4StudentReturnShot>();
            instance.LoadGroupAsync();
        }

        public static void Show() { if (instance != null) instance.Begin(); }

        public static void Hide()
        {
            if (instance == null) return;
            instance.End();
            Destroy(instance.gameObject);
            instance = null;
        }

        private async void LoadGroupAsync()
        {
            // Người sinh viên ở giữa, bạn cùng lớp quanh (đã có từ Hồi 00, quần áo hiện đại, không lồng tiếng).
            (string file, Vector3 offset, float yaw)[] cast =
            {
                ("hai_2020.glb", new Vector3( 0.0f, 0f,  0.0f), 105f),
                ("nam1.glb",     new Vector3(-1.1f, 0f,  1.3f), 120f),
                ("nu1.glb",      new Vector3( 0.9f, 0f,  1.5f),  95f),
                ("nam2.glb",     new Vector3(-0.6f, 0f, -1.4f), 110f),
                ("nu2.glb",      new Vector3( 1.3f, 0f, -1.0f), 100f),
            };
            foreach (var c in cast)
            {
                string path = Return72ModelPaths.Resolve(c.file);
                if (!Return72ModelPaths.Exists(path)) continue;
                var holder = new GameObject("Act4_Doan_" + c.file);
                holder.transform.SetParent(transform, false);
                bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(path, holder.transform);
                if (!ok || holder == null) continue;
                var rs = holder.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                if (b.size.y > 0.01f) holder.transform.localScale = Vector3.one * (1.68f / b.size.y);
                holder.transform.rotation = Quaternion.Euler(0f, c.yaw, 0f);
                holder.transform.position = GroupCenter + c.offset;
                Bounds wb = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) wb.Encapsulate(rs[i].bounds);
                holder.transform.position += new Vector3(0f, GroupCenter.y - wb.min.y, 0f);
                var anim = holder.GetComponentInChildren<Animation>(true);
                if (anim != null && anim.GetClip("Idle") != null) anim.Play("Idle");
                holder.SetActive(showing);
                people.Add(holder);
            }
        }

        private void Begin()
        {
            if (showing) return;
            showing = true;
            foreach (var p in people) if (p != null) p.SetActive(true);
            cam = Camera.main;
            if (cam != null)
            {
                savedPos = cam.transform.position;
                savedRot = cam.transform.rotation;
            }
            // Ẩn nhân vật người chơi (đang đứng ở MP-05, chắn giữa máy quay và đoàn).
            var pc = FindAnyObjectByType<RETURN72.Player.PlayerController>();
            hiddenPlayer.Clear();
            if (pc != null)
                foreach (var r in pc.GetComponentsInChildren<Renderer>(true))
                    if (r.enabled) { r.enabled = false; hiddenPlayer.Add(r); }
            // Ẩn vòng sáng và nhãn chữ "MP-05 — Cửa Tây…" của các Điểm Ký Ức: khung hình tĩnh không có chữ trò chơi.
            foreach (var mp in FindObjectsByType<RETURN72.Narrative.MemoryPoint>(FindObjectsSortMode.None))
            {
                foreach (var r in mp.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; hiddenPlayer.Add(r); }
                foreach (var l in mp.GetComponentsInChildren<Light>(true)) if (l.enabled) { l.enabled = false; hiddenMarkerLights.Add(l); }
            }
        }

        private void End()
        {
            if (!showing) return;
            showing = false;
            if (cam != null) cam.transform.SetPositionAndRotation(savedPos, savedRot);
            foreach (var r in hiddenPlayer) if (r != null) r.enabled = true;
            hiddenPlayer.Clear();
            foreach (var l in hiddenMarkerLights) if (l != null) l.enabled = true;
            hiddenMarkerLights.Clear();
            foreach (var p in people) if (p != null) p.SetActive(false);
        }

        private void Awake()
        {
            // Ẩn đến lúc Show(); model nạp xong cũng giữ ẩn.
            showing = false;
        }

        private void LateUpdate()
        {
            if (!showing || cam == null) return;
            cam.transform.SetPositionAndRotation(CamPos, Quaternion.LookRotation(LookAt - CamPos, Vector3.up));
        }
    }
}
