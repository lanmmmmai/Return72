# Dựng lại lưới NPC (tầng 1): đúc lưới liền cả khối (voxel), giảm đa giác, UV mới, bake màu từ mô hình gốc,
# chép trọng số xương từ bản gốc (chuyển động giữ y như cũ), giữ nguyên xương và hoạt ảnh, xuất glb.
# Chạy: run_in_blender.py npc_rebuild.py -- <goc.glb> <out.glb> [voxel=0.008] [thick=0.016] [tris=16000] [tex=1024]
import bpy, bmesh, json, sys, os, mathutils as M
argv = sys.argv[sys.argv.index("--")+1:]
SRC, OUT = argv[:2]
VOX = float(argv[2]) if len(argv) > 2 else 0.008
THICK = float(argv[3]) if len(argv) > 3 else 0.016
TRIS = int(argv[4]) if len(argv) > 4 else 16000
TEX = int(argv[5]) if len(argv) > 5 else 1024
ctx = bpy.context
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
for ob in list(bpy.data.objects):
    if ob.name.startswith("Icosphere"): bpy.data.objects.remove(ob)
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for pb in arm.pose.bones: pb.matrix_basis = M.Matrix()
if arm.animation_data: arm.animation_data.action = None
ctx.view_layer.update()
body = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
body_name, mesh_name = body.name, body.data.name

low = body.copy(); low.data = body.data.copy(); low.name = "NPC_Low"; ctx.collection.objects.link(low)
for m in list(low.modifiers): low.modifiers.remove(m)
low.parent = None; low.matrix_world = body.matrix_world.copy(); low.vertex_groups.clear()
LIM_MN = [min((body.matrix_world @ v.co)[i] for v in body.data.vertices) for i in range(3)]
LIM_MX = [max((body.matrix_world @ v.co)[i] for v in body.data.vertices) for i in range(3)]

for x in bpy.data.objects: x.select_set(x == low)
ctx.view_layer.objects.active = low
so = low.modifiers.new("sol", 'SOLIDIFY'); so.thickness = THICK; so.offset = -1.0; so.use_even_offset = False
bpy.ops.object.modifier_apply(modifier="sol")
rm = low.modifiers.new("vox", 'REMESH'); rm.mode = 'VOXEL'; rm.voxel_size = VOX; rm.use_smooth_shade = True
bpy.ops.object.modifier_apply(modifier="vox")

# bỏ vỏ trong + mảnh vụn + gai ngoài hộp gốc
bm = bmesh.new(); bm.from_mesh(low.data); bm.verts.ensure_lookup_table()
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
comps.sort(key=len, reverse=True)
def bbox(c):
    mn = [min(v.co[i] for v in c) for i in range(3)]; mx = [max(v.co[i] for v in c) for i in range(3)]
    return (mx[0]-mn[0])*(mx[1]-mn[1])*(mx[2]-mn[2]), mn, mx
bigv, bmn, bmx = bbox(comps[0])
dead = []
for c in comps[1:]:
    vol, mn, mx = bbox(c)
    inside = all(bmn[i]-0.002 <= mn[i] and mx[i] <= bmx[i]+0.002 for i in range(3))
    if len(c) < 0.004*len(comps[0]) or (inside and vol > 0.25*bigv): dead.extend(c)
dead = set(dead)
dead |= {v for v in bm.verts if not all(LIM_MN[i]-0.02 <= v.co[i] <= LIM_MX[i]+0.02 for i in range(3))}
bmesh.ops.delete(bm, geom=list(dead), context='VERTS')
bm.to_mesh(low.data); bm.free()
n0 = len(low.data.polygons)
dm = low.modifiers.new("dec", 'DECIMATE'); dm.ratio = min(1.0, TRIS / max(1, n0*2))
bpy.ops.object.modifier_apply(modifier="dec")

# UV + bake màu
IMG = bpy.data.images.new("NPC_v2_albedo", 2048, 2048); IMG.generated_color = (0.35, 0.33, 0.28, 1)
mat = bpy.data.materials.new("NPC_v2"); mat.use_nodes = True
nt = mat.node_tree; bsdf = nt.nodes.get("Principled BSDF")
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = IMG
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.85
nt.nodes.active = tex
low.data.materials.clear(); low.data.materials.append(mat)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.004)
bpy.ops.object.mode_set(mode='OBJECT')
sc = ctx.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'
bk = sc.render.bake
bk.use_selected_to_active = True; bk.cage_extrusion = 0.03; bk.max_ray_distance = 0.08
bk.use_pass_direct = False; bk.use_pass_indirect = False; bk.use_pass_color = True; bk.margin = 8
src = body.copy(); src.data = body.data.copy(); ctx.collection.objects.link(src)
for m in list(src.modifiers): src.modifiers.remove(m)
src.parent = None; src.matrix_world = body.matrix_world.copy()
for x in bpy.data.objects: x.select_set(False)
src.select_set(True); low.select_set(True); ctx.view_layer.objects.active = low
bpy.ops.object.bake(type='DIFFUSE')
bpy.data.objects.remove(src, do_unlink=True)

# chép trọng số từ bản gốc
for x in bpy.data.objects: x.select_set(x == low)
ctx.view_layer.objects.active = low
dt = low.modifiers.new("dt", 'DATA_TRANSFER')
dt.object = body; dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}
dt.vert_mapping = 'POLYINTERP_NEAREST'; dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
bpy.ops.object.datalayout_transfer(modifier="dt")
bpy.ops.object.modifier_apply(modifier="dt")
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
unw = sum(1 for v in low.data.vertices if not v.groups)

bpy.data.objects.remove(body, do_unlink=True)
low.parent = arm
am = low.modifiers.new("Armature", 'ARMATURE'); am.object = arm
low.name = body_name; low.data.name = mesh_name if mesh_name != body_name else body_name
IMG.scale(TEX, TEX); IMG.pack()
bpy.ops.wm.save_as_mainfile(filepath=OUT.replace(".glb", ".blend"))
for o in bpy.data.objects: o.select_set(o in (arm, low))
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True,
                          export_animations=True, export_animation_mode='ACTIONS',
                          export_skins=True, export_yup=True, export_apply=False,
                          export_image_format='JPEG', export_jpeg_quality=90)
print("@@JSON@@" + json.dumps({"remesh_polys": n0, "tris": len(low.data.polygons), "verts": len(low.data.vertices),
                               "comps": len(comps), "unweighted": unw, "actions": sorted(a.name for a in bpy.data.actions)}))
