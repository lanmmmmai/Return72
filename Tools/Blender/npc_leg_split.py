# Sửa "màng" kéo giữa hai chân khi đi: đỉnh dưới đáy quần đang ăn trọng số của CẢ chân trái lẫn chân phải
# (từ mô hình gốc), nên khi bước chân, lưới giữa hai ống quần/giày bị kéo căng thành tấm.
#  - đỉnh dưới đáy quần, lệch hẳn về một bên: bỏ trọng số chân bên kia (chuẩn hoá lại);
#  - váy (mode skirt): đỉnh sát đường giữa mà đang trộn cả hai chân (vạt váy giữa hai chân) giao cho xương hông;
#  - quần (mode pants): khi đúc voxel, mặt trong hai ống quần sát nhau bị dính liền → cắt bỏ dải mặt nối hai bên.
# Chạy: run_in_blender.py npc_leg_split.py -- <in.blend> <out.glb> [band=0.035] [pants|skirt|skirtcut] [san_vay=0.35 (× ống chân, tính từ cổ chân)]
import bpy, sys, json, mathutils as M
argv = sys.argv[sys.argv.index("--")+1:]
SRC, OUT = argv[:2]
BAND = float(argv[2]) if len(argv) > 2 else 0.035
MODE = argv[3] if len(argv) > 3 else "skirt"
if MODE == "pants": BAND = -1.0
bpy.ops.wm.open_mainfile(filepath=SRC)
ctx = bpy.context
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
low = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
for pb in arm.pose.bones: pb.matrix_basis = M.Matrix()
ctx.view_layer.update()

B = arm.data.bones
def wpos(n, tail=False): return arm.matrix_world @ (B[n].tail_local if tail else B[n].head_local)
hL, hR = wpos("thigh.L"), wpos("thigh.R")
mid_x = (hL.x + hR.x) / 2
thigh_len = (wpos("thigh.L") - wpos("thigh.L.001", True)).length
zc = min(hL.z, hR.z) - 0.25 * thigh_len          # đáy quần
hip = "spine" if "spine" in B else B[0].name
# dưới mức này (bốt, cổ chân) không áp luật vạt váy: đỉnh giữa hai chân vẫn tách theo chân gần nhất
zf = min(wpos("foot.L").z, wpos("foot.R").z)
shin_len = (wpos("shin.L") - wpos("foot.L")).length
zb = zf + (float(argv[4]) if len(argv) > 4 else 0.35) * shin_len
side_of = lambda n: "L" if ".L" in n else ("R" if ".R" in n else None)
LEG = {b.name for b in B if any(k in b.name for k in ("thigh", "shin", "foot", "toe")) and side_of(b.name)}

names = {g.index: g.name for g in low.vertex_groups}
gi = {g.name: g for g in low.vertex_groups}
if hip not in gi: gi[hip] = low.vertex_groups.new(name=hip)
mw = low.matrix_world
def chain(sd):
    pts = [wpos("thigh."+sd), wpos("shin."+sd), wpos("foot."+sd), wpos("foot."+sd, True)]
    return list(zip(pts[:-1], pts[1:]))
CH = {"L": chain("L"), "R": chain("R")}
def dist(p, sd):
    best = 1e9
    for a, b in CH[sd]:
        ab = b - a; u = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
        best = min(best, (p - (a + ab * u)).length)
    return best
mirror = lambda n: n.replace(".L", ".#").replace(".R", ".L").replace(".#", ".R")
n_split = n_hip = 0
for v in low.data.vertices:
    W = {names[g.group]: g.weight for g in v.groups}
    wl = sum(w for n, w in W.items() if n in LEG and side_of(n) == "L")
    wr = sum(w for n, w in W.items() if n in LEG and side_of(n) == "R")
    if wl + wr < 0.02: continue
    p = mw @ v.co
    # mức áp dụng: 0 ở trên đáy quần 4 cm, 1 ở dưới đáy quần 4 cm
    f = max(0.0, min(1.0, (zc + 0.04 - p.z) / 0.08))
    if f <= 0: continue
    dL, dR = dist(p, "L"), dist(p, "R")
    if abs(dL - dR) < BAND and min(wl, wr) > 0.15 and p.z > zb:
        # vạt giữa hai chân (váy): chuyển phần trọng số chân sang hông
        moved = 0.0
        for n, w in W.items():
            if n in LEG:
                keep = w * (1 - f); moved += w - keep
                if keep > 0.002: gi[n].add([v.index], keep, 'REPLACE')
                else: gi[n].remove([v.index])
        gi[hip].add([v.index], W.get(hip, 0.0) + moved, 'REPLACE')
        n_hip += 1
        continue
    mine = "L" if dL < dR else "R"
    other = "R" if mine == "L" else "L"
    if (wl if other == "L" else wr) < 0.01: continue
    # trọng số đang nằm ở chân bên kia: chuyển sang xương đối xứng của chân mình
    for n, w in list(W.items()):
        if n in LEG and side_of(n) == other:
            m = mirror(n)
            if m not in gi: gi[m] = low.vertex_groups.new(name=m)
            keep = w * (1 - f)
            if keep > 0.002: gi[n].add([v.index], keep, 'REPLACE')
            else: gi[n].remove([v.index])
            gi[m].add([v.index], W.get(m, 0.0) + w * f, 'REPLACE'); W[m] = W.get(m, 0.0) + w * f
    n_split += 1

n_cut = 0
if MODE in ("pants", "skirtcut"):
    import bmesh
    names = {g.index: g.name for g in low.vertex_groups}
    side = {}
    for v in low.data.vertices:
        if (mw @ v.co).z > zc - 0.03: continue
        wl = sum(g.weight for g in v.groups if names[g.group] in LEG and side_of(names[g.group]) == "L")
        wr = sum(g.weight for g in v.groups if names[g.group] in LEG and side_of(names[g.group]) == "R")
        if wl + wr > 0.5: side[v.index] = "L" if wl > wr else "R"
    bm = bmesh.new(); bm.from_mesh(low.data)
    dead = [f for f in bm.faces if len({side.get(v.index) for v in f.verts} - {None}) == 2]
    n_cut = len(dead)
    bmesh.ops.delete(bm, geom=dead, context='FACES_ONLY')
    bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context='EDGES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_edges], context='VERTS')
    # mảnh nhỏ bị cắt rời ở chân (thường ăn nhầm trọng số chân kia) → bỏ
    bm.verts.ensure_lookup_table(); seen = set(); junk = []
    for v in bm.verts:
        if v.index in seen: continue
        st = [v]; c = []; seen.add(v.index)
        while st:
            x = st.pop(); c.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen: seen.add(y.index); st.append(y)
        if len(c) < 0.01 * len(bm.verts) and max((mw @ x.co).z for x in c) < zc:
            junk += c
    n_cut += len(junk)
    bmesh.ops.delete(bm, geom=junk, context='VERTS')
    bm.to_mesh(low.data); bm.free()

for x in bpy.data.objects: x.select_set(x == low)
ctx.view_layer.objects.active = low
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
unw = sum(1 for v in low.data.vertices if not v.groups)
bpy.ops.wm.save_as_mainfile(filepath=OUT.replace(".glb", ".blend"))
for o in bpy.data.objects: o.select_set(o in (arm, low))
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True,
                          export_animations=True, export_animation_mode='ACTIONS',
                          export_skins=True, export_yup=True, export_apply=False,
                          export_image_format='JPEG', export_jpeg_quality=90)
print("@@JSON@@" + json.dumps({"cut": n_cut, "split": n_split, "to_hip": n_hip, "unweighted": unw, "zc": round(zc, 3), "zb": round(zb, 3),
                               "mid_x": round(mid_x, 3), "hip": hip}))
