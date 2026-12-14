# Thêm hai ống chân cho NPC mà mô hình gốc bị thiếu lưới chân (từ đáy váy tới giày trống trơn, ví dụ nu9).
# Mỗi chân là một ống kín dựng theo đường hông → gối → cổ chân (gối lấy từ xương, cổ chân lấy giữa miệng giày),
# bán kính thuôn dần, gắn trọng số theo chuỗi thigh / thigh.001 / shin / shin.001, màu lấy một điểm ảnh tối từ giày (tất đen).
# Chạy: run_in_blender.py npc_add_legs.py -- <in.blend> <out.glb> [top_z=-0.12] [ankle_z=-0.80]
import bpy, bmesh, sys, json, math, mathutils as M
argv = sys.argv[sys.argv.index("--")+1:]
SRC, OUT = argv[:2]
TOP_Z = float(argv[2]) if len(argv) > 2 else -0.12
ANK_Z = float(argv[3]) if len(argv) > 3 else -0.80
bpy.ops.wm.open_mainfile(filepath=SRC)
ctx = bpy.context
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
low = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
for pb in arm.pose.bones: pb.matrix_basis = M.Matrix()
ctx.view_layer.update()
B = arm.data.bones
wp = lambda n, tail=False: arm.matrix_world @ (B[n].tail_local if tail else B[n].head_local)
mw = low.matrix_world; mwi = mw.inverted()
WS = [mw @ v.co for v in low.data.vertices]

# --- màu: điểm ảnh tối nhất trong vùng giày
img = [n.image for n in low.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE'][0]
W_, H_ = img.size; PX = list(img.pixels)
uvl = low.data.uv_layers.active.data
best = None
for poly in low.data.polygons:
    for li in poly.loop_indices:
        vi = low.data.loops[li].vertex_index
        if WS[vi].z > ANK_Z - 0.03: continue
        u, v = uvl[li].uv
        x = min(W_-1, max(0, int(u * W_))); y = min(H_-1, max(0, int(v * H_)))
        k = (y * W_ + x) * 4; lum = PX[k] + PX[k+1] + PX[k+2]
        if best is None or lum < best[0]: best = (lum, (u, v), PX[k:k+3])
DARK_UV = best[1]

def legpath(sd):
    shoe = [p for p in WS if p.z < ANK_Z + 0.02 and ((p.x > 0.01) if sd == "L" else (p.x < 0.01))]
    cx = sum(p.x for p in shoe) / len(shoe)
    top = [p for p in shoe if p.z > ANK_Z - 0.06] or shoe
    cy = sum(p.y for p in top) / len(top)
    hip = wp("thigh." + sd); knee = wp("shin." + sd)
    return [M.Vector((hip.x, hip.y, TOP_Z)), M.Vector((knee.x * 0.5 + cx * 0.5, knee.y, knee.z)), M.Vector((cx, cy, ANK_Z))]

def radius(t):
    # đùi 4,6 cm → gối 3,2 → bắp chân 3,6 → cổ chân 2,5 (theo tỉ lệ mô hình cao 1,9)
    K = [(0.0, 0.046), (0.5, 0.032), (0.68, 0.036), (1.0, 0.025)]
    for (a, ra), (b, rb) in zip(K[:-1], K[1:]):
        if t <= b: return ra + (rb - ra) * (t - a) / (b - a)
    return K[-1][1]

def ss(a, b, x):
    if x <= a: return 0.0
    if x >= b: return 1.0
    u = (x - a) / (b - a); return u * u * (3 - 2 * u)

# --- giày: gán hẳn cho bàn chân bên mình, cắt mặt nối hai chiếc
SHOE_MID = (legpath("L")[2].x + legpath("R")[2].x) / 2
gi0 = {g.name: g for g in low.vertex_groups}
shoe_side = {}
for v in low.data.vertices:
    p = WS[v.index]
    if p.z > ANK_Z + 0.03: continue
    sd = "L" if (p.x > SHOE_MID) == (wp("foot.L").x > SHOE_MID) else "R"
    shoe_side[v.index] = sd
    for g in list(v.groups): low.vertex_groups[g.group].remove([v.index])
    gi0["foot." + sd].add([v.index], 1.0, 'REPLACE')
bm0 = bmesh.new(); bm0.from_mesh(low.data)
dead = [f for f in bm0.faces if len({shoe_side.get(x.index) for x in f.verts} - {None}) == 2]
bmesh.ops.delete(bm0, geom=dead, context='FACES_ONLY')
bmesh.ops.delete(bm0, geom=[e for e in bm0.edges if not e.link_faces], context='EDGES')
bmesh.ops.delete(bm0, geom=[x for x in bm0.verts if not x.link_edges], context='VERTS')
bm0.to_mesh(low.data); bm0.free()
SHOE_CUT = len(dead)

NS, NA = 28, 14
me = low.data
bm = bmesh.new(); bm.from_mesh(me)
uvL = bm.loops.layers.uv.active
dl = bm.verts.layers.deform.verify()
gidx = {g.name: g.index for g in low.vertex_groups}
for n in [f"{a}.{s}" for s in "LR" for a in ("thigh", "shin")] + [f"{a}.{s}.001" for s in "LR" for a in ("thigh", "shin")]:
    if n not in gidx: gidx[n] = low.vertex_groups.new(name=n).index
added = 0; NEWF = []
for sd in ("L", "R"):
    P = legpath(sd)
    seg = [P[1] - P[0], P[2] - P[1]]; L0, L1 = seg[0].length, seg[1].length; Lt = L0 + L1
    chain = [("thigh." + sd, wp("thigh." + sd).z), ("thigh." + sd + ".001", wp("thigh." + sd + ".001").z),
             ("shin." + sd, wp("shin." + sd).z), ("shin." + sd + ".001", wp("shin." + sd + ".001").z)]
    rings = []
    for i in range(NS):
        t = i / (NS - 1); s = t * Lt
        if s <= L0: c = P[0] + seg[0] * (s / L0); ax = seg[0].normalized()
        else: c = P[1] + seg[1] * ((s - L0) / L1); ax = seg[1].normalized()
        # hướng trục trộn mượt qua gối
        bl = ss(L0 - 0.04, L0 + 0.04, s); ax = (seg[0].normalized() * (1 - bl) + seg[1].normalized() * bl).normalized()
        u = ax.cross(M.Vector((1, 0, 0))).normalized(); v = ax.cross(u).normalized()
        r = radius(t)
        row = [bm.verts.new(c + (u * math.cos(2 * math.pi * k / NA) + v * math.sin(2 * math.pi * k / NA)) * r) for k in range(NA)]
        # trọng số theo độ cao, chuyển tiếp mượt ±3 cm quanh mỗi khớp
        z = c.z; w = []
        for j, (n, zh) in enumerate(chain):
            below_top = 1.0 if j == 0 else 1.0 - ss(zh - 0.03, zh + 0.03, z)
            above_bot = 1.0 if j == len(chain) - 1 else ss(chain[j+1][1] - 0.03, chain[j+1][1] + 0.03, z)
            w.append((n, below_top * above_bot))
        tot = sum(x for _, x in w) or 1.0
        for vt in row:
            for n, x in w:
                if x / tot > 0.01: vt[dl][gidx[n]] = x / tot
        rings.append((row, c))
    for i in range(NS - 1):
        a, b = rings[i][0], rings[i+1][0]
        for k in range(NA):
            NEWF.append(bm.faces.new((a[k], b[k], b[(k+1) % NA], a[(k+1) % NA])))
    for (row, c), sgn in ((rings[0], 1), (rings[-1], -1)):
        cen = bm.verts.new(c)
        for gk, gw in row[0][dl].items(): cen[dl][gk] = gw
        for k in range(NA):
            NEWF.append(bm.faces.new((row[k], row[(k+1) % NA], cen) if sgn > 0 else (row[(k+1) % NA], row[k], cen)))
    added += NS * NA + 2
bmesh.ops.recalc_face_normals(bm, faces=NEWF)
for f in NEWF:
    for l in f.loops: l[uvL].uv = DARK_UV
    f.smooth = True
# toạ độ đang ở hệ thế giới → về hệ của lưới
bm.to_mesh(me); bm.free()
n0 = len(me.vertices) - added
for v in me.vertices[n0:]: v.co = mwi @ v.co
me.update()

for x in bpy.data.objects: x.select_set(x == low)
ctx.view_layer.objects.active = low
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
bpy.ops.wm.save_as_mainfile(filepath=OUT.replace(".glb", ".blend"))
for o in bpy.data.objects: o.select_set(o in (arm, low))
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True,
                          export_animations=True, export_animation_mode='ACTIONS',
                          export_skins=True, export_yup=True, export_apply=False,
                          export_image_format='JPEG', export_jpeg_quality=90)
print("@@JSON@@" + json.dumps({"shoe_cut": SHOE_CUT, "added": added, "dark_rgb": [round(x, 3) for x in best[2]], "uv": [round(x, 3) for x in DARK_UV],
                               "paths": {s: [[round(c, 3) for c in p] for p in legpath(s)] for s in "LR"}}))
