using RETURN72.Core;
using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// Checklist H2-04: thuyền trên sông Thạch Hãn chao theo sóng (nhấp nhô, nghiêng mạn, lắc mũi).
    /// Giữ nguyên tư thế gốc lúc đặt, chỉ cộng thêm dao động nhỏ; mỗi thuyền một nhịp riêng.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972BoatBob : MonoBehaviour
    {
        private Vector3 basePos;
        private Quaternion baseRot;
        private float phase;
        private float heave = 0.07f;   // mét
        private float roll = 4.5f;     // độ, nghiêng mạn
        private float pitch = 2.2f;    // độ, chúi mũi

        public War1972BoatBob Configure(float heaveMeters, float rollDeg, float pitchDeg)
        {
            heave = heaveMeters;
            roll = rollDeg;
            pitch = pitchDeg;
            return this;
        }

        private void Start()
        {
            basePos = transform.localPosition;
            baseRot = transform.localRotation;
            phase = Random.Range(0f, 10f);
        }

        private void Update()
        {
            float t = Time.time + phase;
            // Hai sóng lệch chu kỳ để không nghe/thấy lặp đều.
            float h = Mathf.Sin(t * 1.3f) * 0.65f + Mathf.Sin(t * 2.1f + 1.7f) * 0.35f;
            float r = Mathf.Sin(t * 0.9f + 0.4f) * 0.7f + Mathf.Sin(t * 1.7f) * 0.3f;
            float p = Mathf.Sin(t * 1.1f + 2.3f);
            transform.localPosition = basePos + Vector3.up * (h * heave);
            transform.localRotation = baseRot * Quaternion.Euler(p * pitch, 0f, r * roll);
        }
    }

    /// <summary>
    /// Checklist H3-10: vũ khí cầm tay đi theo một lính địch (ví dụ súng phun lửa), chỉ hiện từ Hồi minAct trở đi.
    /// Đặt là vật riêng (không làm con của lính) để không bị co giãn theo tỷ lệ model lính; ẩn khi lính ngã hoặc biến mất.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972HeldPropFollower : MonoBehaviour
    {
        private Transform carrier;
        private RETURN72.Gameplay.CombatUnit1972 carrierUnit;
        private Vector3 localOffset;
        private Quaternion localRot;
        private int minAct;
        private Renderer[] renderers;
        private bool shown = true;

        public void Configure(Transform carrierTransform, Vector3 offset, Vector3 eulerOffset, int fromAct)
        {
            carrier = carrierTransform;
            carrierUnit = carrierTransform != null ? carrierTransform.GetComponent<RETURN72.Gameplay.CombatUnit1972>() : null;
            localOffset = offset;
            localRot = Quaternion.Euler(eulerOffset);
            minAct = fromAct;
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        private void LateUpdate()
        {
            bool actOk = GameManager.Instance == null || GameManager.Instance.CurrentAct >= minAct;
            bool alive = carrier != null && carrier.gameObject.activeInHierarchy && (carrierUnit == null || !carrierUnit.IsDead);
            SetShown(actOk && alive);
            if (!alive) return;
            transform.SetPositionAndRotation(carrier.TransformPoint(localOffset / Mathf.Max(0.0001f, carrier.lossyScale.x)),
                                             carrier.rotation * localRot);
        }

        private void SetShown(bool value)
        {
            if (shown == value || renderers == null) return;
            shown = value;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = value;
            }
        }
    }
}
