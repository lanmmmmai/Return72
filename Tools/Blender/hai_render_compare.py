# Render so sánh: mô hình gốc và bản dựng lại (texture), 4 góc nhìn. run_in_blender.py hai_render_compare.py -- <goc.glb> <v2.blend|v2.glb> <out.png> [pose_action] [frame]
import bpy, json, sys, os, mathutils as M
argv = sys.argv[sys.argv.index("--")+1:]
GOC, V2, OUT = argv[:3]
ACT = argv[3] if len(argv) > 3 else ""
FR = float(argv[4]) if len(argv) > 4 else 1
def setup_scene():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x = 420; sc.render.resolution_y = 620
    sc.render.film_transparent = False
    sc.world = sc.world or bpy.data.worlds.new("w")
    return sc
def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if path.endswith(".blend"):
        bpy.ops.wm.open_mainfile(filepath=path)
    else:
        bpy.ops.import_scene.gltf(filepath=path)
    for ob in list(bpy.data.objects):
        if ob.name.startswith("Icosphere") or ob.type == 'CAMERA': bpy.data.objects.remove(ob)
    if path.endswith(".blend") and "Char_Body" in bpy.data.objects and any(o.name.startswith("Hai_") for o in bpy.data.objects):
        bpy.data.objects.remove(bpy.data.objects["Char_Body"])
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    if arm:
        arm = arm[0]
        if ACT and ACT in bpy.data.actions:
            arm.animation_data_create(); arm.animation_data.action = bpy.data.actions[ACT]
            bpy.context.scene.frame_set(int(FR))
        else:
            if arm.animation_data: arm.animation_data.action = None
            for pb in arm.pose.bones: pb.matrix_basis = M.Matrix()
    bpy.context.view_layer.update()
def shots(tag):
    sc = setup_scene()
    pts = []
    dg = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type == 'MESH' and not o.hide_render:
            pts += [o.matrix_world @ M.Vector(c) for c in o.bound_box]
    mn = [min(p[i] for p in pts) for i in range(3)]; mx = [max(p[i] for p in pts) for i in range(3)]
    C = M.Vector([(mn[i]+mx[i])/2 for i in range(3)]); H = mx[2]-mn[2]
    cam = bpy.data.cameras.new("c"); cam.type = 'ORTHO'; cam.ortho_scale = H*1.05
    co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    files = []
    for k, d in {"front": (0,-1,0.12), "q34": (-0.75,-0.75,0.15), "side": (-1,0,0.1), "back": (0.3,1,0.15)}.items():
        dv = M.Vector(d).normalized()
        co.location = C + dv*20; co.rotation_euler = (-dv).to_track_quat('-Z','Y').to_euler()
        f = os.path.join(os.path.dirname(OUT), f"cmp_{tag}_{k}.png"); sc.render.filepath = f
        bpy.ops.render.render(write_still=True); files.append(f)
    return files
load(GOC); a = shots("goc")
load(V2); b = shots("v2")
print("@@JSON@@" + json.dumps(a + b))
