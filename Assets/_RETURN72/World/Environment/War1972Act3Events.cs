using RETURN72.Audio;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// Checklist H3-08: giữ hành lang tải thương ở Góc Đông Bắc (Hồi 3, 1972). Mục tiêu là GIỮ THỜI GIAN, không phải diệt địch:
    /// đứng trong hành lang đủ holdSeconds cho tổ tải thương đi qua. Rời hành lang quá lâu thì phải giữ lại từ đầu.
    /// Cờ lưu: act3_hold_corridor_done.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972HoldCorridor : MonoBehaviour
    {
        public const string DoneFlag = "act3_hold_corridor_done";
        private float radius = 7f;
        private float holdSeconds = 75f;
        private const float GraceOutside = 8f;

        private float held;
        private float outside;
        private bool active;
        private int lastAnnounced = -1;
        private PlayerController player;

        public void Configure(float zoneRadius, float secondsToHold)
        {
            radius = zoneRadius;
            holdSeconds = secondsToHold;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.CurrentEra != TimelineEra.War1972 || gm.CurrentAct != 3 || gm.State != GameState.Playing) return;
            if (SaveService.Instance.GetFlag(DoneFlag)) { enabled = false; return; }

            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player == null) return;

            var p = player.transform.position;
            bool inside = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(transform.position.x, transform.position.z)) <= radius;

            if (!active)
            {
                if (!inside) return;
                active = true;
                held = 0f;
                outside = 0f;
                lastAnnounced = -1;
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Người chỉ huy: Tổ cáng qua chưa hết. Giữ đó.");
                return;
            }

            if (inside)
            {
                outside = 0f;
                held += Time.deltaTime;
                int left = Mathf.CeilToInt(holdSeconds - held);
                // Nhắc thưa (mỗi 15 giây) để không biến thành đồng hồ HUD.
                if (left > 0 && left % 15 == 0 && left != lastAnnounced)
                {
                    lastAnnounced = left;
                    // Giữa chừng là câu của Nghiêm khi địch dùng súng phun lửa; còn lại nhắc thưa, không thành đồng hồ HUD.
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice(left == 45
                        ? "Nghiêm: Nó có lửa! Lùi khỏi bao, xuống hào!"
                        : "Tổ cáng còn đang qua hành lang…");
                }
                if (held >= holdSeconds) Complete();
            }
            else
            {
                outside += Time.deltaTime;
                if (outside > GraceOutside)
                {
                    active = false;
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Hành lang bị bỏ trống — tổ cáng phải dừng lại. Quay về giữ vị trí.");
                }
            }
        }

        private void Complete()
        {
            active = false;
            SaveService.Instance.SetFlag(DoneFlag, true);
            SaveService.Instance.SaveToDisk(player != null ? player.transform : null);
            AudioManager.Instance?.PlayRelicPickupCue();
            MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Người chỉ huy: Qua hết rồi. Về hầm, tôi có việc cần nói.");
            enabled = false;
        }
    }

    /// <summary>
    /// Checklist H3-01: công sự sụt trong mưa lũ. Lần đầu vào 1972 ở Hồi 3, một đoạn công sự lún xuống và nghiêng hẳn
    /// (kèm tiếng nổ trầm, rung, bụi). Đã sụt thì giữ nguyên trạng thái sụt cho những lần sau.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972CollapseOnAct : MonoBehaviour
    {
        private string flag;
        private int fromAct = 3;
        private float sink = 0.35f;
        private Vector3 tiltEuler = new Vector3(7f, 0f, -9f);
        private Vector3 basePos;
        private Quaternion baseRot;
        private float t = -1f;   // -1: chưa sụt; 0..1: đang sụt; 1: đã sụt
        private const float Duration = 1.4f;

        public void Configure(string saveFlag, int minAct, float sinkMeters, Vector3 tilt)
        {
            flag = saveFlag;
            fromAct = minAct;
            sink = sinkMeters;
            tiltEuler = tilt;
            basePos = transform.position;
            baseRot = transform.rotation;
            if (SaveService.Instance.GetFlag(flag)) { t = 1f; Apply(1f); }
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            bool collapsedState = gm.CurrentAct >= fromAct;
            if (!collapsedState) { if (t >= 0f) { t = -1f; Apply(0f); } return; }

            if (t < 0f)
            {
                if (gm.CurrentEra != TimelineEra.War1972 || gm.State != GameState.Playing) return;
                t = 0f;
                AudioManager.Instance?.PlayShellImpact(14f);
                EventBus.Publish(new PlayerShockFeedbackEvent { Intensity = 0.5f });
                War1972BunkerShakeZone.NotifyShellImpact(transform.position);
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Mưa lũ làm công sự sụt — đường hào cũ không còn đi được.");
            }
            if (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / Duration);
                float k = 1f - (1f - t) * (1f - t) * (1f - t);   // sụt nhanh rồi lún chậm
                Apply(k);
                if (t >= 1f) SaveService.Instance.SetFlag(flag, true);
            }
        }

        private void Apply(float k)
        {
            transform.SetPositionAndRotation(basePos + Vector3.down * (sink * k),
                                             baseRot * Quaternion.Euler(tiltEuler * k));
        }
    }

    /// <summary>
    /// Checklist H2-04: nước tràn mạn — một lớp nước đục đọng trong lòng thuyền, sóng sánh theo nhịp chao.
    /// Tự đo kích thước thuyền từ renderer để đặt mặt nước vừa lòng thuyền.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972BoatBilgeWater : MonoBehaviour
    {
        private Transform water;
        private Vector3 waterBaseLocal;
        private float phase;

        private void Start()
        {
            // Đo hộp bao của thuyền trong hệ toạ độ cục bộ của thuyền (không phụ thuộc thuyền đang xoay hướng nào).
            var mfs = GetComponentsInChildren<MeshFilter>(true);
            bool any = false;
            Bounds lb = new Bounds();
            foreach (var mf in mfs)
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var local = transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { lb = new Bounds(local, Vector3.zero); any = true; }
                    else lb.Encapsulate(local);
                }
            }
            if (!any) { enabled = false; return; }

            var w = GameObject.CreatePrimitive(PrimitiveType.Plane);
            w.name = "NuocTranMan";
            var c = w.GetComponent<Collider>();
            if (c != null) Destroy(c);
            var mat = Resources.Load<Material>("RETURN72Materials/M_GB_Water");
            var mr = w.GetComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            w.transform.SetParent(transform, worldPositionStays: false);
            w.transform.localRotation = Quaternion.identity;
            w.transform.localPosition = new Vector3(lb.center.x, lb.min.y + lb.size.y * 0.30f, lb.center.z);
            // Plane 10x10 đơn vị; nước chiếm ~55% trục dài và ~40% trục ngắn của lòng thuyền.
            bool longX = lb.size.x >= lb.size.z;
            float sx = lb.size.x * (longX ? 0.55f : 0.40f) / 10f;
            float sz = lb.size.z * (longX ? 0.40f : 0.55f) / 10f;
            w.transform.localScale = new Vector3(sx, 1f, sz);
            water = w.transform;
            waterBaseLocal = water.localPosition;
            phase = Random.Range(0f, 6f);
        }

        private void Update()
        {
            if (water == null) return;
            float s = Mathf.Sin((Time.time + phase) * 2.6f) * 0.012f;
            water.localPosition = waterBaseLocal + Vector3.up * (s / Mathf.Max(0.0001f, transform.lossyScale.y));
        }
    }
}

namespace RETURN72.World
{
    /// <summary>
    /// Checklist H2-08 (Hồi 2): mở hành lang tới chốt — một toán địch nhỏ chắn đường từ hầm Dinh Tỉnh Trưởng ra chỗ
    /// đồng đội bị thương ngoài Cửa Tây. Yểm hộ ngắn ở tầm gần; hạ hết toán này thì hành lang mở, toán không quay lại.
    /// Chỉ xuất hiện ở Hồi 2 khi chưa mở hành lang. Cờ: act2_corridor_open.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972CorridorClear : MonoBehaviour
    {
        public const string DoneFlag = "act2_corridor_open";
        private RETURN72.Gameplay.CombatUnit1972[] units = new RETURN72.Gameplay.CombatUnit1972[0];
        private bool[] downOnce = new bool[0];
        private int lastShown = -1;
        private bool announced;

        public void Configure(RETURN72.Gameplay.CombatUnit1972[] enemyUnits)
        {
            units = enemyUnits ?? new RETURN72.Gameplay.CombatUnit1972[0];
            downOnce = new bool[units.Length];
            Apply();
        }

        private void Update() => Apply();

        private void Apply()
        {
            var gm = GameManager.Instance;
            bool done = SaveService.Instance.GetFlag(DoneFlag);
            bool show = gm != null && gm.CurrentAct == 2 && !done;
            int s = show ? 1 : 0;
            if (s != lastShown)
            {
                lastShown = s;
                for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(show);
            }
            if (!show || units.Length == 0) return;
            if (gm.CurrentEra != TimelineEra.War1972 || gm.State != GameState.Playing) return;

            if (!announced)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null && Vector3.Distance(pc.transform.position, transform.position) < 26f)
                {
                    announced = true;
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Bộ đội 3: Ba đứa, gần lắm. Ném lựu đạn rồi lăn sang bên. Đừng đuổi — mở lối được là đủ.");
                }
            }

            // Lính ngã sẽ tự hồi sau ~24 giây (CombatUnit1972); ở đây chỉ cần mỗi lính bị hạ ít nhất một lần.
            bool all = true;
            for (int i = 0; i < units.Length; i++)
            {
                if (units[i] == null || units[i].IsDead) downOnce[i] = true;
                if (!downOnce[i]) all = false;
            }
            if (!all) return;
            SaveService.Instance.SetFlag(DoneFlag, true);
            AudioManager.Instance?.PlayRelicPickupCue();
            MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Bộ đội 3: Đưa anh ấy về hầm. Tôi giữ chỗ này.");
        }
    }
}
