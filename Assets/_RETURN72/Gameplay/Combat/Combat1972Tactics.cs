using System.Collections.Generic;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.Gameplay
{
    /// <summary>
    /// Hướng 2 · AI chiến thuật cho lính 1972 (chạy trong game, không cần mạng):
    /// tìm chỗ nấp bằng raycast, chia vai bọc sườn, bị bắn rát thì nằm im (áp chế), đồng đội hô báo.
    /// Dùng chung cho CombatUnit1972; số đếm Stats để playtest tự động kiểm tra.
    /// </summary>
    public static class Combat1972Tactics
    {
        public static class Stats
        {
            public static int CoverReached, Flanks, Retreats, Suppressions, Callouts, BlockedSteps, ShotsHeldNoLos;
            public static void Reset() { CoverReached = Flanks = Retreats = Suppressions = Callouts = BlockedSteps = ShotsHeldNoLos = 0; }
        }

        private const int Mask = Physics.DefaultRaycastLayers;
        private static PlayerController cachedPlayer;
        private static float nextCalloutTime;

        public static PlayerController Player
        {
            get
            {
                if (cachedPlayer == null) cachedPlayer = Object.FindAnyObjectByType<PlayerController>();
                return cachedPlayer;
            }
        }

        /// <summary>Collider này có phải vật cản cố định (tường, bao cát…) không — không phải lính hay người chơi.</summary>
        public static bool IsStatic(Collider c)
        {
            if (c == null || c.isTrigger) return false;
            if (c.GetComponentInParent<CombatUnit1972>() != null) return false;
            if (c.GetComponentInParent<PlayerController>() != null) return false;
            if (c is CharacterController) return false;
            return true;
        }

        /// <summary>Đường thẳng từ a tới b có bị vật cản cố định chặn không.</summary>
        public static bool Blocked(Vector3 a, Vector3 b, float endSlack = 0.4f)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.05f) return false;
            var hits = Physics.RaycastAll(a, d / len, Mathf.Max(0f, len - endSlack), Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++) if (IsStatic(hits[i].collider)) return true;
            return false;
        }

        private static readonly Collider[] overlap = new Collider[8];

        /// <summary>Chỗ đứng p (mặt đất) có trống không (không nằm trong tường).</summary>
        public static bool Free(Vector3 p)
        {
            int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * 0.95f, 0.36f, overlap, Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (IsStatic(overlap[i])) return false;
            return true;
        }

        /// <summary>
        /// Tìm chỗ nấp gần 'around': thấp (0.7 m) bị che khỏi 'threat', cao (1.5 m) vẫn nhô lên nhìn thấy được để bắn,
        /// cách threat trong [minD, maxD], không trùng chỗ đồng bọn đã chọn. covered = false nếu chỉ tìm được chỗ trống.
        /// </summary>
        public static Vector3 FindCover(CombatUnit1972 self, Vector3 around, Vector3 threat, float radius, float minD, float maxD, out bool covered)
        {
            float bestScore = float.NegativeInfinity;
            Vector3 best = around;
            covered = false;
            float gy = around.y;
            Vector3 threatLow = threat + Vector3.up * 0.75f, threatHigh = threat + Vector3.up * 1.3f;
            float mid = (minD + maxD) * 0.5f;
            for (int ring = 0; ring < 3; ring++)
            {
                float r = radius * (ring + 1) / 3f;
                int n = 6 + ring * 2;
                float off = Random.value * Mathf.PI * 2f;
                for (int k = 0; k < n; k++)
                {
                    float a = off + k * Mathf.PI * 2f / n;
                    Vector3 p = new Vector3(around.x + Mathf.Cos(a) * r, gy, around.z + Mathf.Sin(a) * r);
                    Vector3 flat = p - threat; flat.y = 0f;
                    float dT = flat.magnitude;
                    if (dT < minD * 0.7f || dT > maxD * 1.15f) continue;
                    if (!Free(p)) continue;
                    bool low = Blocked(p + Vector3.up * 0.7f, threatLow, 0.6f);
                    bool peek = !Blocked(p + Vector3.up * 1.5f, threatHigh, 0.6f);
                    float score = (low ? 6f : 0f) + (low && peek ? 3f : 0f) - Mathf.Abs(dT - mid) * 0.25f - r * 0.12f;
                    if (Crowded(self, p)) score -= 5f;
                    if (score > bestScore) { bestScore = score; best = p; covered = low; }
                }
            }
            return best;
        }

        private static bool Crowded(CombatUnit1972 self, Vector3 p)
        {
            var list = CombatUnit1972.ActiveUnits;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u == null || u == self || u.IsDead) continue;
                if ((u.TacticalGoal - p).sqrMagnitude < 2.4f * 2.4f) return true;
            }
            return false;
        }

        /// <summary>Bước đi có né vật cản: thử thẳng, rồi lệch ±40°, ±80°, ±120°. Trả về false nếu kẹt.</summary>
        public static bool StepToward(Transform t, Vector3 goal, float dist)
        {
            Vector3 dir = goal - t.position; dir.y = 0f;
            if (dir.sqrMagnitude < 0.0004f) return true;
            dir.Normalize();
            float[] angles = { 0f, 40f, -40f, 80f, -80f, 120f, -120f };
            // Bước đi phải dừng ở chỗ trống (cùng tiêu chí với Free): dò phía trước thôi thì đi chéo/trượt dọc tường
            // vẫn lấn dần vào tường. Lính đã lỡ đứng lấn thì vẫn cho bước để tự thoát ra.
            bool startFree = Free(t.position);
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0f, angles[i], 0f) * dir;
                if (!Physics.SphereCast(t.position + Vector3.up * 0.95f, 0.3f, d, out RaycastHit hit, dist + 0.35f, Mask, QueryTriggerInteraction.Ignore)
                    || !IsStatic(hit.collider))
                {
                    Vector3 np = t.position + d * dist;
                    if (startFree && !Free(np))
                    {
                        // bước đầy lấn tường thì thử nửa bước (đi men sát góc tường)
                        np = t.position + d * (dist * 0.5f);
                        if (!Free(np)) continue;
                    }
                    t.position = np;
                    return true;
                }
            }
            Stats.BlockedSteps++;
            return false;
        }

        /// <summary>Phát đạn bay từ a tới b: lính phe 'victims' đứng gần đường đạn bị áp chế (nằm im, bắn kém) một lúc.</summary>
        public static void NotifyShot(Vector3 a, Vector3 b, CombatFaction victims, float radius = 2.6f, float seconds = 2.4f)
        {
            var list = CombatUnit1972.ActiveUnits;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u == null || u.IsDead || u.Faction != victims || u.UnitKind != EnemyUnitKind.Infantry) continue;
                Vector3 p = u.transform.position + Vector3.up * 1.0f;
                Vector3 ab = b - a;
                float tt = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                if ((a + ab * tt - p).sqrMagnitude <= radius * radius) u.Suppress(seconds);
            }
        }

        /// <summary>Đồng đội hô báo (phụ đề nhỏ), giãn cách để không ồn.</summary>
        public static void Callout(string text, float minGap = 14f)
        {
            if (Time.time < nextCalloutTime) return;
            nextCalloutTime = Time.time + minGap;
            Stats.Callouts++;
            MobileCombatSkillHUD.Instance?.ShowSubtleNotice(text);
        }

        /// <summary>Có đồng đội (bên mình) nào đứng trong bán kính r quanh người chơi không — để lời hô có người nói.</summary>
        public static bool AllyNearPlayer(float r)
        {
            var pc = Player;
            if (pc == null) return false;
            var list = CombatUnit1972.ActiveUnits;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u != null && !u.IsDead && u.Faction == CombatFaction.Ally && (u.transform.position - pc.transform.position).sqrMagnitude < r * r) return true;
            }
            return false;
        }

        /// <summary>"trái"/"phải" của điểm p so với hướng máy quay của người chơi.</summary>
        public static string SideOf(Vector3 p)
        {
            var pc = Player;
            var cam = Camera.main;
            if (pc == null) return "bên sườn";
            Vector3 fwd = cam != null ? cam.transform.forward : pc.transform.forward;
            fwd.y = 0f;
            Vector3 to = p - pc.transform.position; to.y = 0f;
            float cross = fwd.x * to.z - fwd.z * to.x;
            return cross > 0f ? "bên trái" : "bên phải";
        }
    }
}
