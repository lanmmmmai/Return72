# Dựng lại lưới Hải 1972: tách súng, chia thân/tay, đúc lưới liền (voxel remesh), giảm đa giác, UV, bake màu từ mô hình gốc.
# Chạy: run_in_blender.py hai_rebuild_stage1.py -- <hai_1972_goc.glb> <armR_ids.json> <armL_ids.json> <out_dir> [voxel_body] [voxel_arm]
import bpy, bmesh, json, sys, os, mathutils as M
argv = sys.argv[sys.argv.index("--")+1:]
SRC, IDR, IDL, OUT = argv[:4]
VB = float(argv[4]) if len(argv) > 4 else 0.010
VA = float(argv[5]) if len(argv) > 5 else 0.007
THICK = float(argv[6]) if len(argv) > 6 else 0.016
KEEP_RIFLE = len(argv) > 7 and argv[7] == "rifle"   # NPC: giữ súng, đúc riêng, gắn vào bàn tay phải
CFG = json.load(open(argv[8])) if len(argv) > 8 else {}   # thông số riêng từng mô hình (mặc định: Hải)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
for ob in list(bpy.data.objects):
    if ob.name.startswith("Icosphere"): bpy.data.objects.remove(ob)
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for pb in arm.pose.bones: pb.matrix_basis = M.Matrix()
arm.animation_data.action = None if arm.animation_data else None
body = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
ctx = bpy.context

RIFLE = [tuple(b) for b in CFG.get("rifle_boxes", [(-0.36,-0.02,-0.6,-0.15,-0.8,0.1), (-0.45,-0.22,-0.5,0.02,-0.5,-0.24), (-0.08,0.03,-0.65,-0.25,-0.98,-0.55)])]
WOOD = CFG.get("wood_region", [-0.12, -0.35, 0.35])
_caps = CFG.get("caps", {"R": [[-0.22, -0.05, 0.46], [-0.25, -0.13, -0.14]], "L": [[0.25, 0.22, 0.46], [0.31, 0.11, -0.24]]})
CAPS_CFG = {k: (M.Vector(v[0]), M.Vector(v[1])) for k, v in _caps.items()}
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import arm_path
PATHS = {k: arm_path.Path(v) for k, v in arm_path.paths(CFG).items()}   # đường tay gấp khúc (tay thẳng = trường hợp riêng)
def in_rifle_box(c): return any(b[0]<c.x<b[1] and b[2]<c.y<b[3] and b[4]<c.z<b[5] for b in RIFLE)
def auto_ids(side):
    # mảnh lưới rời có >= island_frac số đỉnh nằm trong ống quanh trục tay (đo từ tay thấy được)
    PA = PATHS[side]; R = CFG.get("caps_radius", {}).get(side, 0.085); fr = CFG.get("island_frac", 0.5)
    me = body.data; par = list(range(len(me.vertices)))
    def f(a):
        while par[a] != a: par[a] = par[par[a]]; a = par[a]
        return a
    for e in me.edges:
        a, b = f(e.vertices[0]), f(e.vertices[1])
        if a != b: par[a] = b
    ins = {}; tot = {}
    for v in me.vertices:
        t, dist = PA.project(v.co)
        r = f(v.index); tot[r] = tot.get(r, 0) + 1
        if -0.06 <= t <= 1.06 and dist < R: ins[r] = ins.get(r, 0) + 1
    good = {r for r in ins if ins[r] >= fr*tot[r]}
    return {i for i in range(len(me.vertices)) if f(i) in good}
idsR = auto_ids("R") if IDR == "auto" else set(json.load(open(IDR)))
idsL = auto_ids("L") if IDL == "auto" else set(json.load(open(IDL)))
idsL -= idsR

# --- mẩu súng nằm ngoài hộp (báng gỗ sau tay phải): mảnh lưới rời có > 45% mặt mang màu gỗ cam-nâu
import colorsys
def wood_islands(o):
    me = o.data; img = None
    for n in o.active_material.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image and 'ormal' not in n.image.name: img = n.image; break
    W, H = img.size; px = img.pixels[:]; uv = me.uv_layers.active.data
    par = list(range(len(me.vertices)))
    def f(a):
        while par[a] != a: par[a] = par[par[a]]; a = par[a]
        return a
    for e in me.edges:
        a, b = f(e.vertices[0]), f(e.vertices[1])
        if a != b: par[a] = b
    tot = {}; wood = {}
    for p in me.polygons:
        u = sum(uv[i].uv.x for i in p.loop_indices)/p.loop_total; v = sum(uv[i].uv.y for i in p.loop_indices)/p.loop_total
        k = (min(H-1, max(0, int(v*H)))*W + min(W-1, max(0, int(u*W))))*4
        h, s_, vv = colorsys.rgb_to_hsv(px[k], px[k+1], px[k+2])
        r = f(p.vertices[0]); tot[r] = tot.get(r, 0) + 1
        c = p.center
        if 0.02 < h < 0.09 and s_ > 0.6 and vv > 0.12 and c.x < WOOD[0] and WOOD[1] < c.z < WOOD[2]: wood[r] = wood.get(r, 0) + 1
    bad = {r for r in wood if wood[r] >= 3 and wood[r] > 0.45*tot[r]}
    out = {i for i in range(len(me.vertices)) if f(i) in bad}
    # gỗ dính liền mảnh tay (ốp lót tay súng trong bàn tay phải): đỉnh mà đa số mặt quanh nó là gỗ tối (da tay sáng hơn nhiều)
    vw = {}; vt = {}
    for p in me.polygons:
        c = p.center
        u = sum(uv[i].uv.x for i in p.loop_indices)/p.loop_total; v = sum(uv[i].uv.y for i in p.loop_indices)/p.loop_total
        k = (min(H-1, max(0, int(v*H)))*W + min(W-1, max(0, int(u*W))))*4
        h, s_, vv = colorsys.rgb_to_hsv(px[k], px[k+1], px[k+2])
        isw = 0.02 < h < 0.11 and s_ >= 0.5 and vv < 0.5 and c.x < WOOD[0] and WOOD[1] < c.z < min(0.2, WOOD[2])
        for i in p.vertices:
            vt[i] = vt.get(i, 0) + 1
            if isw: vw[i] = vw.get(i, 0) + 1
    out |= {i for i in vw if vw[i]*2 > vt[i]}
    return out
def metal_near_hand(o):
    """Mặt kim loại súng (xám-đen, ít màu) quanh bàn tay phải: chỉ bỏ khỏi nguồn bake để bàn tay không in vệt đen."""
    me = o.data; img = None
    for n in o.active_material.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image and 'ormal' not in n.image.name: img = n.image; break
    W, H = img.size; px = img.pixels[:]; uv = me.uv_layers.active.data
    hand = M.Vector(CFG.get("hand_R", (-0.25, -0.13, -0.10))); dead = []
    for p in me.polygons:
        if (p.center - hand).length > 0.13: continue
        u = sum(uv[i].uv.x for i in p.loop_indices)/p.loop_total; v = sum(uv[i].uv.y for i in p.loop_indices)/p.loop_total
        k = (min(H-1, max(0, int(v*H)))*W + min(W-1, max(0, int(u*W))))*4
        h, s_, vv = colorsys.rgb_to_hsv(px[k], px[k+1], px[k+2])
        if vv < 0.16 and s_ < 0.45: dead.append(p.index)
    return set(dead)
RIFLE_X = wood_islands(body)
CAPS0 = CAPS_CFG
def skin_near_hands(o):
    """Mẩu da (ngón tay gốc) không nằm trong danh sách đỉnh tay: nằm quanh cẳng tay/bàn tay → bỏ khỏi thân, kẻo dính lại ở hông."""
    me = o.data; img = None
    for n in o.active_material.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image and 'ormal' not in n.image.name: img = n.image; break
    W, H = img.size; px = img.pixels[:]; uv = me.uv_layers.active.data
    out = set()
    for p in me.polygons:
        c = p.center; near = False
        for PA in PATHS.values():
            t, dist = PA.project(c)
            if 0.55 < t < 1.12 and dist < 0.09: near = True
        if not near: continue
        u = sum(uv[i].uv.x for i in p.loop_indices)/p.loop_total; v = sum(uv[i].uv.y for i in p.loop_indices)/p.loop_total
        k = (min(H-1, max(0, int(v*H)))*W + min(W-1, max(0, int(u*W))))*4
        h, s_, vv = colorsys.rgb_to_hsv(px[k], px[k+1], px[k+2])
        if 0.0 < h < 0.12 and 0.15 < s_ < 0.6 and vv > 0.4: out.update(p.vertices)
    return out
SKIN_X = skin_near_hands(body)

# --- nguồn bake: bản sao mô hình gốc, bỏ súng (để màu súng không in lên ống quần)
def dup(o, name):
    d = o.copy(); d.data = o.data.copy(); d.name = name; ctx.collection.objects.link(d)
    for m in list(d.modifiers): d.modifiers.remove(m)
    d.parent = None; d.matrix_world = o.matrix_world.copy()
    d.vertex_groups.clear()
    return d
RIFLE_SET = set()
if KEEP_RIFLE:
    METAL_V0 = set()
    # vải ống quần nằm trong hộp súng (xanh ô-liu) không thuộc súng: lọc theo màu, trả về thân
    me_ = body.data; img_ = None
    for n in body.active_material.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image and 'ormal' not in n.image.name: img_ = n.image; break
    W_, H_ = img_.size; px_ = img_.pixels[:]; uv_ = me_.uv_layers.active.data
    cl = {}; ct = {}
    for p in me_.polygons:
        u = sum(uv_[i].uv.x for i in p.loop_indices)/p.loop_total; v = sum(uv_[i].uv.y for i in p.loop_indices)/p.loop_total
        k = (min(H_-1, max(0, int(v*H_)))*W_ + min(W_-1, max(0, int(u*W_))))*4
        h, s_, vv = colorsys.rgb_to_hsv(px_[k], px_[k+1], px_[k+2])
        cloth = 0.11 < h < 0.35 and s_ > 0.18 and vv > 0.12
        for i in p.vertices:
            ct[i] = ct.get(i, 0) + 1
            if cloth: cl[i] = cl.get(i, 0) + 1
    CLOTH_V = {i for i in cl if cl[i]*2 > ct[i]}
    RIFLE_SET = {v.index for v in body.data.vertices if ((in_rifle_box(v.co) and v.index not in CLOTH_V) or v.index in RIFLE_X or v.index in METAL_V0) and v.index not in idsR and v.index not in idsL}

src = dup(body, "BakeSource")
METAL = metal_near_hand(body)
bm = bmesh.new(); bm.from_mesh(src.data); bm.faces.ensure_lookup_table()
if KEEP_RIFLE:
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index in METAL or all(v.index in RIFLE_SET for v in f.verts)], context='FACES')
else:
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index in METAL or all(in_rifle_box(v.co) or v.index in RIFLE_X for v in f.verts)], context='FACES')
bm.to_mesh(src.data); bm.free()

# --- ba phần: thân, tay phải, tay trái
def part(name, keep):
    d = dup(body, name)
    bm = bmesh.new(); bm.from_mesh(d.data); bm.verts.ensure_lookup_table()
    dead = [v for v in bm.verts if not keep(v)]
    bmesh.ops.delete(bm, geom=dead, context='VERTS')
    bm.to_mesh(d.data); bm.free()
    return d
pBody = part("Hai_Body", lambda v: v.index not in idsR and v.index not in idsL and not in_rifle_box(v.co) and v.index not in RIFLE_X and v.index not in SKIN_X)
pR = part("Hai_ArmR", lambda v: (v.index in idsR or (v.index in SKIN_X and v.co.x < 0)) and not in_rifle_box(v.co) and v.index not in RIFLE_X)
pL = part("Hai_ArmL", lambda v: v.index in idsL or (v.index in SKIN_X and v.co.x > 0))
pRifle = srcRifle = None
if KEEP_RIFLE:
    METAL_V = {i for p in body.data.polygons if p.index in METAL for i in p.vertices}
    RIFLE_SET |= METAL_V
    pRifle = part("Hai_Rifle", lambda v: v.index in RIFLE_SET)
    # vải trả về thân
    pBody2 = part("Hai_BodyCloth", lambda v: in_rifle_box(v.co) and v.index not in RIFLE_SET and v.index not in idsR and v.index not in idsL)
    for x in bpy.data.objects: x.select_set(x in (pBody, pBody2))
    ctx.view_layer.objects.active = pBody; bpy.ops.object.join()
    srcRifle = dup(pRifle, "BakeRifle")

LIM_MN = [min(v.co[i] for v in body.data.vertices) for i in range(3)]
LIM_MX = [max(v.co[i] for v in body.data.vertices) for i in range(3)]
def remesh(o, voxel, target_tris):
    ctx.view_layer.objects.active = o
    for x in bpy.data.objects: x.select_set(x == o)
    # làm dày các mảnh vỏ hở (dày 1,6 cm, vào trong) để khi đúc voxel chúng chồng lên nhau thành một khối liền
    so = o.modifiers.new("sol", 'SOLIDIFY'); so.thickness = THICK; so.offset = -1.0; so.use_even_offset = False  # even offset tạo gai dài ở tam giác suy biến
    bpy.ops.object.modifier_apply(modifier="sol")
    m = o.modifiers.new("vox", 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel; m.use_smooth_shade = True
    bpy.ops.object.modifier_apply(modifier="vox")
    # bỏ vỏ trong (mặt trong của lớp vỏ mỏng) và mảnh vụn: giữ thành phần lớn nhất + các mảnh > 3% 
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
    seen=set(); comps=[]
    for v in bm.verts:
        if v.index in seen: continue
        st=[v]; c=[]; seen.add(v.index)
        while st:
            x=st.pop(); c.append(x)
            for e in x.link_edges:
                y=e.other_vert(x)
                if y.index not in seen: seen.add(y.index); st.append(y)
        comps.append(c)
    comps.sort(key=len, reverse=True)
    def bbox_vol(c):
        mn=[min(v.co[i] for v in c) for i in range(3)]; mx=[max(v.co[i] for v in c) for i in range(3)]
        return (mx[0]-mn[0])*(mx[1]-mn[1])*(mx[2]-mn[2]), mn, mx
    big_vol, bmn, bmx = bbox_vol(comps[0])
    dead=[]
    for c in comps[1:]:
        vol, mn, mx = bbox_vol(c)
        inside = all(bmn[i]-0.002<=mn[i] and mx[i]<=bmx[i]+0.002 for i in range(3))
        # vỏ trong: nằm gọn trong hộp của khối chính và khá lớn → mặt trong, bỏ; mảnh rất nhỏ → bỏ
        if len(c) < 0.004*len(comps[0]) or (inside and vol > 0.25*big_vol):
            dead.extend(c)
    bmesh.ops.delete(bm, geom=list(set(dead)), context='VERTS')
    bm.to_mesh(o.data); bm.free()
    # chặn gai: xoá đỉnh nằm ngoài hộp của mô hình gốc (+2 cm)
    bm = bmesh.new(); bm.from_mesh(o.data)
    out_v = [v for v in bm.verts if not all(LIM_MN[i]-0.02 <= v.co[i] <= LIM_MX[i]+0.02 for i in range(3))]
    bmesh.ops.delete(bm, geom=out_v, context='VERTS'); bm.to_mesh(o.data); bm.free()
    n0 = len(o.data.polygons)
    m = o.modifiers.new("dec", 'DECIMATE'); m.ratio = min(1.0, target_tris / max(1, n0*2))
    bpy.ops.object.modifier_apply(modifier="dec")
    vs=[v.co for v in o.data.vertices]
    bb=[round(min(v[i] for v in vs),3) for i in range(3)]+[round(max(v[i] for v in vs),3) for i in range(3)]
    return n0, len(o.data.polygons), len(comps), [len(c) for c in comps[:6]], bb

import math
CAPS = CAPS_CFG
def loft(o, side, NS=48, NA=18):
    """Dựng lại tay thành ống kín theo đường tay gấp khúc: mỗi lát cắt lấy bán kính theo 18 hướng quanh đường
    (từ đỉnh tay gốc), khung lát cắt xoay theo đường (không xoắn), làm mượt, nối thành ống, bịt hai đầu."""
    PA = PATHS[side]
    P = [x.co.copy() for x in o.data.vertices]
    pr = [PA.project(p) for p in P]
    ts = [a for a, _ in pr]
    t0, t1 = max(-0.04, min(ts)), min(1.02, max(ts))
    RCAP = CFG.get("loft_rcap", 0.12); PCT = CFG.get("loft_pct", 1.0)
    rings = []; frame = None
    for i in range(NS):
        t = t0 + (t1 - t0) * i / (NS - 1)
        ax = PA.tangent(t)
        if frame is None:
            u = ax.cross(M.Vector((0, 1, 0)))
            if u.length < 1e-4: u = ax.cross(M.Vector((1, 0, 0)))
            u.normalize()
        else:
            u = frame - ax * frame.dot(ax)
            u = u.normalized() if u.length > 1e-6 else ax.cross(M.Vector((0, 1, 0))).normalized()
        frame = u; v = ax.cross(u).normalized()
        win = 0.03
        pts = [p for p, (tt, dd) in zip(P, pr) if abs(tt - t) < win and dd < RCAP * 1.4]
        while len(pts) < 12 and win < 0.12:
            win *= 1.6; pts = [p for p, (tt, dd) in zip(P, pr) if abs(tt - t) < win and dd < RCAP * 1.4]
        c0 = PA.point(t)
        if pts:
            cu = sum((p - c0).dot(u) for p in pts) / len(pts); cv = sum((p - c0).dot(v) for p in pts) / len(pts)
        else: cu = cv = 0.0
        c = c0 + u * cu + v * cv
        buck = [[] for _ in range(NA)]
        for p in pts:
            q = p - c; a = (math.atan2(q.dot(v), q.dot(u)) + 2*math.pi) % (2*math.pi)
            k = int(a / (2*math.pi) * NA) % NA
            r = math.hypot(q.dot(u), q.dot(v))
            if r < RCAP: buck[k].append(r)
        R = [sorted(b)[min(len(b)-1, int(PCT*(len(b)-1)))] if b else 0.0 for b in buck]
        for _ in range(NA):
            for k in range(NA):
                if R[k] == 0: R[k] = max(R[k-1], R[(k+1) % NA]) * 0.95
        R = [(R[k-1] + 2*R[k] + R[(k+1) % NA]) / 4 for k in range(NA)]
        rings.append([c, R, u, v, ax])
    for _ in range(2):
        rings = [rings[0]] + [[(rings[i-1][0] + rings[i][0]*2 + rings[i+1][0]) / 4,
                               [(rings[i-1][1][k] + 2*rings[i][1][k] + rings[i+1][1][k]) / 4 for k in range(NA)],
                               rings[i][2], rings[i][3], rings[i][4]]
                              for i in range(1, NS-1)] + [rings[-1]]
    bm = bmesh.new(); vs = []
    for c, R, u, v, ax in rings:
        row = []
        for k in range(NA):
            a = (k + 0.5) / NA * 2*math.pi
            row.append(bm.verts.new(c + (u*math.cos(a) + v*math.sin(a)) * max(0.012, R[k])))
        vs.append(row)
    for i in range(NS-1):
        for k in range(NA):
            bm.faces.new((vs[i][k], vs[i][(k+1) % NA], vs[i+1][(k+1) % NA], vs[i+1][k]))
    for row, rev, ax in ((vs[0], True, rings[0][4]), (vs[-1], False, rings[-1][4])):
        cen = bm.verts.new(sum((x.co for x in row), M.Vector()) / NA + (-ax if rev else ax) * 0.01)
        for k in range(NA):
            f = (row[k], row[(k+1) % NA], cen)
            bm.faces.new(f[::-1] if not rev else f)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data); bm.free()
    for poly in o.data.polygons: poly.use_smooth = True
    return len(o.data.polygons), round(t0, 3), round(t1, 3)

stats = {}
stats["body"] = remesh(pBody, VB, 14000)
stats["armR"] = loft(pR, "R")
stats["armL"] = loft(pL, "L")
if pRifle is not None:
    stats["rifle"] = remesh(pRifle, 0.005, 3000)
    # bỏ mảnh vụn rời (vải/dây lọt vào hộp súng) — nếu để lại chúng bay theo bàn tay phải
    bm = bmesh.new(); bm.from_mesh(pRifle.data); bm.verts.ensure_lookup_table()
    seen = set(); comps = []
    for v in bm.verts:
        if v.index in seen: continue
        st = [v]; c = []; seen.add(v.index)
        while st:
            x = st.pop(); c.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen: seen.add(y.index); st.append(y)
        comps.append(c)
    big = max(len(c) for c in comps)
    junk = [v for c in comps if len(c) < CFG.get("rifle_min_frac", 0.12) * big for v in c]
    bmesh.ops.delete(bm, geom=junk, context='VERTS')
    bm.to_mesh(pRifle.data); bm.free()
    stats["rifle_junk"] = len(junk)

# --- UV + bake màu
IMG = bpy.data.images.new("Hai1972_v2_albedo", 2048, 2048)
IMG.generated_color = (0.35, 0.33, 0.27, 1)
mat = bpy.data.materials.new("Hai1972_v2"); mat.use_nodes = True
nt = mat.node_tree; bsdf = nt.nodes.get("Principled BSDF")
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = IMG
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.85
nt.nodes.active = tex

for x in bpy.data.objects: x.select_set(False)
parts = [pBody, pR, pL] + ([pRifle] if pRifle is not None else [])
for p_, g in ((pR, "_PART_ARMR"), (pL, "_PART_ARML")) + (((pRifle, "_PART_RIFLE"),) if pRifle is not None else ()):   # nhãn để bước 2 biết đỉnh nào thuộc tay
    vg = p_.vertex_groups.new(name=g); vg.add(range(len(p_.data.vertices)), 1.0, 'REPLACE')
for p in parts:
    p.data.materials.clear(); p.data.materials.append(mat)
    p.select_set(True)
ctx.view_layer.objects.active = pBody
bpy.ops.object.join()          # một mesh, ba khối rời (để bake chung một UV)
low = pBody; low.name = "Hai_Low"
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.004)
bpy.ops.object.mode_set(mode='OBJECT')

sc = ctx.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'
sc.render.bake.use_selected_to_active = True
sc.render.bake.cage_extrusion = 0.035; sc.render.bake.max_ray_distance = 0.09
sc.render.bake.use_pass_direct = False; sc.render.bake.use_pass_indirect = False; sc.render.bake.use_pass_color = True
sc.render.bake.margin = 8
for x in bpy.data.objects: x.select_set(False)
src.select_set(True); low.select_set(True); ctx.view_layer.objects.active = low
bpy.ops.object.bake(type='DIFFUSE')
rifle_px = 0
if pRifle is not None:
    # lượt bake thứ hai chỉ từ súng gốc, rồi chép điểm ảnh vào phần súng (để ống quần không in màu súng và ngược lại)
    PX1 = list(IMG.pixels[:])
    for x in bpy.data.objects: x.select_set(False)
    srcRifle.select_set(True); low.select_set(True); ctx.view_layer.objects.active = low
    bpy.ops.object.bake(type='DIFFUSE')
    PX2 = IMG.pixels[:]
    W2_ = IMG.size[0]; uvl_ = low.data.uv_layers.active.data
    gR_ = {g.name: g.index for g in low.vertex_groups}["_PART_RIFLE"]
    rifle_vs = {v.index for v in low.data.vertices if any(e.group == gR_ for e in v.groups)}
    import itertools
    def _tri(p):
        uvs = [uvl_[i].uv for i in p.loop_indices]
        for j in range(1, len(uvs)-1):
            a_, b_, c_ = uvs[0]*W2_, uvs[j]*W2_, uvs[j+1]*W2_
            den = (b_.y-c_.y)*(a_.x-c_.x) + (c_.x-b_.x)*(a_.y-c_.y)
            if abs(den) < 1e-9: continue
            for y in range(max(0, int(min(a_.y, b_.y, c_.y))-2), min(W2_, int(max(a_.y, b_.y, c_.y))+3)):
                for x in range(max(0, int(min(a_.x, b_.x, c_.x))-2), min(W2_, int(max(a_.x, b_.x, c_.x))+3)):
                    l1 = ((b_.y-c_.y)*(x+0.5-c_.x) + (c_.x-b_.x)*(y+0.5-c_.y))/den
                    l2 = ((c_.y-a_.y)*(x+0.5-c_.x) + (a_.x-c_.x)*(y+0.5-c_.y))/den
                    if l1 >= -0.15 and l2 >= -0.15 and 1-l1-l2 >= -0.15: yield (y*W2_ + x)*4
    for p in low.data.polygons:
        if all(i in rifle_vs for i in p.vertices):
            for k in _tri(p):
                PX1[k:k+4] = PX2[k:k+4]; rifle_px += 1
    IMG.pixels[:] = PX1
    bpy.data.objects.remove(srcRifle)
# vá vệt tối trên bàn tay (phần tay cầm súng gốc in lên): điểm ảnh tối ở đoạn bàn tay → màu da trung bình của cẳng tay
W2 = IMG.size[0]; PX = list(IMG.pixels[:]); uvl = low.data.uv_layers.active.data
gidx = {g.name: g.index for g in low.vertex_groups}
def face_side(p):
    for sd, g in (("R", "_PART_ARMR"), ("L", "_PART_ARML")):
        if all(any(e.group == gidx[g] for e in low.data.vertices[i].groups) for i in p.vertices): return sd
    return None
def tri_pixels(p):
    uvs = [uvl[i].uv for i in p.loop_indices]
    for j in range(1, len(uvs)-1):
        a_, b_, c_ = uvs[0]*W2, uvs[j]*W2, uvs[j+1]*W2
        x0, x1 = int(min(a_.x, b_.x, c_.x))-1, int(max(a_.x, b_.x, c_.x))+2
        y0, y1 = int(min(a_.y, b_.y, c_.y))-1, int(max(a_.y, b_.y, c_.y))+2
        den = (b_.y-c_.y)*(a_.x-c_.x) + (c_.x-b_.x)*(a_.y-c_.y)
        if abs(den) < 1e-9: continue
        for y in range(max(0, y0), min(W2, y1)):
            for x in range(max(0, x0), min(W2, x1)):
                px_, py_ = x+0.5, y+0.5
                l1 = ((b_.y-c_.y)*(px_-c_.x) + (c_.x-b_.x)*(py_-c_.y))/den
                l2 = ((c_.y-a_.y)*(px_-c_.x) + (a_.x-c_.x)*(py_-c_.y))/den
                if l1 >= -0.08 and l2 >= -0.08 and 1-l1-l2 >= -0.08: yield (y*W2 + x)*4
fixed = 0
for sd in ("R", "L"):
    PA = PATHS[sd]
    faces = [p for p in low.data.polygons if face_side(p) == sd]
    tt = {p.index: PA.project(p.center)[0] for p in faces}
    acc = [0.0, 0.0, 0.0]; n = 0
    for p in faces:
        if 0.55 < tt[p.index] < 0.75:
            for k in tri_pixels(p):
                r, g, b = PX[k], PX[k+1], PX[k+2]
                if r > 0.25 and r > b: acc[0] += r; acc[1] += g; acc[2] += b; n += 1
    if not n: continue
    skin = [x/n for x in acc]
    for p in faces:
        if tt[p.index] > 0.72:
            for k in tri_pixels(p):
                if PX[k]*0.3 + PX[k+1]*0.59 + PX[k+2]*0.11 < 0.14:
                    PX[k], PX[k+1], PX[k+2] = skin[0]*0.8, skin[1]*0.8, skin[2]*0.8; fixed += 1
IMG.pixels[:] = PX
IMG.filepath_raw = os.path.join(OUT, "hai1972_v2_albedo.png"); IMG.file_format = 'PNG'; IMG.save()
bpy.data.objects.remove(src)
bpy.data.objects.remove(body)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "hai_v2_stage1.blend"))
print("@@JSON@@" + json.dumps({"idsR": len(idsR), "idsL": len(idsL), "rifle_extra": len(RIFLE_X), "metal": len(METAL), "skin_x": len(SKIN_X), "hand_px_fixed": fixed, "rifle_px": rifle_px, "stats": stats, "tris": len(low.data.polygons)}))
