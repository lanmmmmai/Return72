# Đường tay gấp khúc dùng chung cho hai bước dựng lại nhân vật: vai → khuỷu → cổ tay → đầu ngón.
# Tham số s = độ dài cung chia cho tổng chiều dài (0 ở vai, 1 ở đầu ngón; ra ngoài hai đầu thì kéo dài thẳng).
import mathutils as M

# Tỉ lệ khớp của chuỗi xương gốc (upper_arm, upper_arm.001, forearm, forearm.001, hand): khuỷu ~0.40, cổ tay ~0.79.
ELBOW_T, WRIST_T = 0.40, 0.79
DEFAULT_CAPS = {"R": [[-0.22, -0.05, 0.46], [-0.25, -0.13, -0.14]], "L": [[0.25, 0.22, 0.46], [0.31, 0.11, -0.24]]}


def paths(cfg):
    """{"R": [S, khuỷu, cổ tay, ngón], "L": [...]} — từ "arm_path" nếu có, không thì dựng từ trục thẳng "caps"."""
    out = {}
    ap = cfg.get("arm_path", {})
    caps = cfg.get("caps", DEFAULT_CAPS)
    for side in ("R", "L"):
        if side in ap:
            out[side] = [M.Vector(p) for p in ap[side]]
        else:
            S, E = M.Vector(caps[side][0]), M.Vector(caps[side][1])
            out[side] = [S, S.lerp(E, ELBOW_T), S.lerp(E, WRIST_T), E]
    return out


class Path:
    def __init__(self, pts):
        self.p = [M.Vector(x) for x in pts]
        self.seg = [(self.p[i+1] - self.p[i]) for i in range(len(self.p)-1)]
        self.len = [s.length for s in self.seg]
        self.L = sum(self.len)
        acc = [0.0]
        for l in self.len: acc.append(acc[-1] + l)
        self.acc = [a / self.L for a in acc]      # tham số s tại từng đỉnh đường

    def joint_ts(self):
        """s tại 6 khớp của chuỗi 5 xương: vai, giữa bắp tay, khuỷu, giữa cẳng tay, cổ tay, đầu ngón."""
        a = self.acc
        return [0.0, a[1]*0.5, a[1], (a[1]+a[2])*0.5, a[2], 1.0]

    def point(self, s):
        if s <= 0: return self.p[0] + self.seg[0].normalized() * (s * self.L)
        if s >= 1: return self.p[-1] + self.seg[-1].normalized() * ((s - 1) * self.L)
        for i in range(len(self.seg)):
            if s <= self.acc[i+1] or i == len(self.seg)-1:
                u = (s - self.acc[i]) / max(1e-9, self.acc[i+1] - self.acc[i])
                return self.p[i] + self.seg[i] * u
        return self.p[-1]

    def tangent(self, s, blend=0.06):
        """Hướng đường tại s, trộn mượt qua các khúc gập."""
        t = M.Vector()
        for i in range(len(self.seg)):
            a, b = self.acc[i], self.acc[i+1]
            w = max(0.0, min(s + blend, b) - max(s - blend, a))
            if i == 0 and s - blend < 0: w += min(blend, -(s - blend))
            if i == len(self.seg)-1 and s + blend > 1: w += min(blend, s + blend - 1)
            t += self.seg[i].normalized() * w
        return t.normalized() if t.length > 1e-9 else self.seg[0].normalized()

    def project(self, q):
        """(s, khoảng cách) của điểm q tới đường (kể cả phần kéo dài ở hai đầu)."""
        best = (0.0, 1e9)
        for i, sg in enumerate(self.seg):
            l2 = sg.length_squared
            u = (q - self.p[i]).dot(sg) / l2
            if i > 0: u = max(0.0, u)
            if i < len(self.seg)-1: u = min(1.0, u)
            d = (q - (self.p[i] + sg * u)).length
            if d < best[1]:
                best = (self.acc[i] + u * (self.acc[i+1] - self.acc[i]), d)
        return best
