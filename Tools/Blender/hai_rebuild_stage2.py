# Bước 2: dời chuỗi xương tay vào giữa cánh tay thấy được, skin lại, xuất glb.
#  - thân: chép trọng số từ mô hình gốc (chân/thân vốn chạy ổn), bỏ phần trọng số của xương tay;
#  - tay (nhãn _PART_ARMR/_PART_ARML từ bước 1): chia theo vị trí dọc cánh tay vai → khuỷu → cổ tay → bàn tay.
# Chạy: run_in_blender.py hai_rebuild_stage2.py -- <hai_v2_stage1.blend> <hai_1972_goc.glb> <out.glb>
import bpy, sys, json, mathutils as M
argv = sys.argv[sys.argv.index("--")+1:]
STAGE1, GOC, OUT = argv[:3]
bpy.ops.wm.open_mainfile(filepath=STAGE1)
ctx = bpy.context
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
low = bpy.data.objects["Hai_Low"]

# --- nguồn trọng số: mô hình gốc
old_objs = set(bpy.data.objects); old_acts = set(bpy.data.actions)
bpy.ops.import_scene.gltf(filepath=GOC)
new_objs = [o for o in bpy.data.objects if o not in old_objs]
src = max((o for o in new_objs if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
SRC_NAME = src.name.split(".")[0]   # giữ tên mesh gốc (Char_Body, Saly_Body…)
for o in new_objs:
    if o.type == 'ARMATURE':
        for pb in o.pose.bones: pb.matrix_basis = M.Matrix()
        if o.animation_data: o.animation_data.action = None
ctx.view_layer.update()

# --- dời xương tay (toạ độ Blender, đo từ cánh tay thấy được)
CFG = json.load(open(argv[4])) if len(argv) > 4 else {}
_caps = CFG.get("caps", {"R": [[-0.22, -0.05, 0.46], [-0.25, -0.13, -0.14]], "L": [[0.25, 0.22, 0.46], [0.31, 0.11, -0.24]]})
CAPS = {k: (M.Vector(v[0]), M.Vector(v[1])) for k, v in _caps.items()}
import os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import arm_path
PATHS = {k: arm_path.Path(v) for k, v in arm_path.paths(CFG).items()}
CHAIN = lambda s: ["upper_arm."+s, "upper_arm."+s+".001", "forearm."+s, "forearm."+s+".001", "hand."+s]
for o in bpy.data.objects: o.select_set(False)
ctx.view_layer.objects.active = arm; arm.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.data.edit_bones
T = {}
for s, PA in PATHS.items():
    # khớp xương đặt theo đường tay: vai, giữa bắp tay, khuỷu, giữa cẳng tay, cổ tay, đầu ngón
    names = CHAIN(s)
    ts = PA.joint_ts()
    T[s] = ts
    for i, n in enumerate(names):
        b = eb[n]; b.use_connect = False
        b.head = PA.point(ts[i]); b.tail = PA.point(ts[i+1])
    eb["shoulder."+s].tail = PA.point(0.0)
bpy.ops.object.mode_set(mode='OBJECT')

# --- thân: chép trọng số từ mô hình gốc
for o in bpy.data.objects: o.select_set(False)
ctx.view_layer.objects.active = low; low.select_set(True)
dt = low.modifiers.new("dt", 'DATA_TRANSFER')
dt.object = src; dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}
dt.vert_mapping = 'POLYINTERP_NEAREST'
dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
bpy.ops.object.datalayout_transfer(modifier="dt")
bpy.ops.object.modifier_apply(modifier="dt")

vg = {g.name: g for g in low.vertex_groups}
for b in arm.data.bones:
    if b.name not in vg: vg[b.name] = low.vertex_groups.new(name=b.name)
gR, gL = vg["_PART_ARMR"].index, vg["_PART_ARML"].index
gRf = vg["_PART_RIFLE"].index if "_PART_RIFLE" in vg else -1
ARM_BONES = set(CHAIN("R") + CHAIN("L"))

def ss(a, b, x):
    if x <= a: return 0.0
    if x >= b: return 1.0
    u = (x-a)/(b-a); return u*u*(3-2*u)
# nửa bề rộng vùng chuyển tiếp ở mỗi khớp (theo t dọc cánh tay): vai, giữa bắp tay, khuỷu, giữa cẳng tay, cổ tay
HW = [0.07, 0.07, 0.06, 0.08, 0.035]
nR = nL = 0
for v in low.data.vertices:
    gw = {g.group: g.weight for g in v.groups}
    if gRf >= 0 and gw.get(gRf, 0) > 0.5:
        # súng (NPC): cứng, theo hẳn bàn tay phải
        for gi in [g.group for g in v.groups if not low.vertex_groups[g.group].name.startswith("_PART")]:
            low.vertex_groups[gi].remove([v.index])
        vg["hand.R"].add([v.index], 1.0, 'REPLACE')
        continue
    side = "R" if gw.get(gR, 0) > 0.5 else ("L" if gw.get(gL, 0) > 0.5 else None)
    if side is None:
        # đọc chỉ số trước rồi mới xoá (xoá trong lúc duyệt v.groups làm lệch phần tử)
        for gi in [g.group for g in v.groups if low.vertex_groups[g.group].name in ARM_BONES]:
            low.vertex_groups[gi].remove([v.index])
        continue
    if side == "R": nR += 1
    else: nL += 1
    for gi in [g.group for g in v.groups if not low.vertex_groups[g.group].name.startswith("_PART")]:
        low.vertex_groups[gi].remove([v.index])
    t = PATHS[side].project(v.co)[0]
    ts = T[side]; names = ["shoulder."+side] + CHAIN(side)
    # khớp k nằm ở ts[k] (k=0 vai … 4 cổ tay); xương i (0 = shoulder) chiếm [ts[i-1], ts[i]]
    w = []
    for i in range(len(names)):
        up = 1.0 if i == 0 else ss(ts[i-1]-HW[i-1], ts[i-1]+HW[i-1], t)
        dn = 1.0 if i == len(names)-1 else 1.0 - ss(ts[i]-HW[i], ts[i]+HW[i], t)
        w.append(up*dn)
    w[0] *= 0.6   # vai chỉ kéo nhẹ phần đầu cánh tay
    tot = sum(w) or 1.0
    for n, x in zip(names, w):
        if x/tot > 0.002: vg[n].add([v.index], x/tot, 'REPLACE')

for n in ("_PART_ARMR", "_PART_ARML", "_PART_RIFLE"):
    if n in low.vertex_groups: low.vertex_groups.remove(low.vertex_groups[n])
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
unw = sum(1 for v in low.data.vertices if not v.groups)

# --- dọn nguồn, gắn armature
for o in new_objs: bpy.data.objects.remove(o, do_unlink=True)
for a in list(bpy.data.actions):
    if a not in old_acts: bpy.data.actions.remove(a)
DAMP = float(argv[3]) if len(argv) > 3 else 1.0
if DAMP < 1.0:
    # NPC: giảm biên độ vung tay của hoạt ảnh gốc (vốn quá đà vì trước đây tay không theo xương)
    ARMSET = set(CHAIN("R") + CHAIN("L"))
    for act in bpy.data.actions:
        fcs = []
        for layer in act.layers:
            for st in layer.strips:
                for cb in st.channelbags: fcs += list(cb.fcurves)
        by = {}
        for fc in fcs:
            if fc.data_path.endswith("rotation_quaternion") and '"' in fc.data_path:
                bn = fc.data_path.split('"')[1]
                if bn in ARMSET: by.setdefault(bn, {})[fc.array_index] = fc
        for bn, d in by.items():
            if len(d) != 4: continue
            n = min(len(d[i].keyframe_points) for i in range(4))
            for k in range(n):
                q = M.Quaternion([d[i].keyframe_points[k].co[1] for i in range(4)])
                q = M.Quaternion().slerp(q, DAMP)
                for i in range(4):
                    kp = d[i].keyframe_points[k]; kp.co[1] = q[i]; kp.handle_left[1] = q[i]; kp.handle_right[1] = q[i]
            for i in range(4): d[i].update()
low.parent = arm
am = low.modifiers.new("Armature", 'ARMATURE'); am.object = arm
low.name = SRC_NAME; low.data.name = SRC_NAME
img = [i for i in bpy.data.images if i.name.startswith("Hai1972_v2")][0]
img.scale(1024, 1024)   # 1024 đủ cho góc nhìn thứ ba, nhẹ cho bản web
img.pack()
bpy.ops.wm.save_as_mainfile(filepath=OUT.replace(".glb", ".blend"))

for o in bpy.data.objects: o.select_set(o in (arm, low))
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True,
                          export_animations=True, export_animation_mode='ACTIONS',
                          export_skins=True, export_yup=True, export_apply=False,
                          export_image_format='JPEG', export_jpeg_quality=90)
print("@@JSON@@" + json.dumps({"armR": nR, "armL": nL, "unweighted": unw, "verts": len(low.data.vertices),
                               "actions": sorted(a.name for a in bpy.data.actions), "T": T}))
