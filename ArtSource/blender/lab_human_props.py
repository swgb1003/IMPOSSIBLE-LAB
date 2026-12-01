# 実験に出る人が持つ小物：スマホと紙の手提げ袋（両手がふさがっていても使える、を見せるため）。
# 原点：スマホは画面の中心（画面は -Y 向き＝持つ人の顔の方）、袋は持ち手の上の端（そこを手で握る）。
# 出力：Assets/_ImpossibleLab/Art/Characters/LabHuman/LabHumanProps.fbx（マテリアル名 MAT_* は Unity で置き換える）
# 実行：blender --background --factory-startup --python ArtSource/blender/lab_human_props.py
import bpy, bmesh, os, math
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_ImpossibleLab", "Art", "Characters", "LabHuman", "LabHumanProps.fbx")
PREV = os.path.join(ROOT, "Logs", "human")
bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def mat(name, color, rough=0.5, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    return m


M_BODY = mat("MAT_PhoneBody", (0.08, 0.085, 0.09), 0.35, 0.6)
M_SCREEN = mat("MAT_PhoneScreen", (0.02, 0.03, 0.05), 0.08)
M_KRAFT = mat("MAT_Kraft", (0.55, 0.40, 0.25), 0.85)
M_ROPE = mat("MAT_Rope", (0.30, 0.22, 0.14), 0.9)


def rounded_box(name, size, bevel, segs, m):
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.object; o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    md = o.modifiers.new("Bevel", 'BEVEL'); md.width = bevel; md.segments = segs; md.limit_method = 'ANGLE'
    bpy.ops.object.modifier_apply(modifier=md.name)
    o.data.materials.append(m)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    return o


# ---- スマホ（72 × 150 × 8 mm） ----
phone = rounded_box("PROP_Phone", (0.072, 0.008, 0.150), 0.0035, 4, M_BODY)
# 画面：本体の前面（-Y）にわずかに浮かせた板
bpy.ops.mesh.primitive_plane_add(size=1)
scr = bpy.context.object; scr.name = "PROP_PhoneScreen"
scr.scale = (0.066, 0.144, 1); scr.rotation_euler = (math.radians(90), 0, 0); scr.location = (0, -0.0041, 0)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
scr.data.materials.append(M_SCREEN)
scr.parent = phone

# ---- 紙の手提げ袋（幅 32 × 高さ 36 × 奥行 13 cm）。原点は持ち手の上の端 ----
W, H, D, HANDLE = 0.32, 0.36, 0.13, 0.13
bag = rounded_box("PROP_Bag", (W, D, H), 0.004, 2, M_KRAFT)
bag.location = (0, 0, -HANDLE - H / 2)
bpy.ops.object.transform_apply(location=True)
# 口を開けるため上面を消し、厚みを付ける
bm = bmesh.new(); bm.from_mesh(bag.data)
top = [f for f in bm.faces if f.normal.z > 0.9 and f.calc_center_median().z > -HANDLE - 0.01]
bmesh.ops.delete(bm, geom=top, context='FACES')
bm.to_mesh(bag.data); bm.free()
sol = bag.modifiers.new("Solid", 'SOLIDIFY'); sol.thickness = 0.003
with bpy.context.temp_override(object=bag, active_object=bag):
    bpy.ops.object.modifier_apply(modifier=sol.name)
# 持ち手：袋の前後の口から上へ、半円の紐（前後 2 本を握る位置で合わせる）
for y in (-D / 2 + 0.01, D / 2 - 0.01):
    pts = []
    for i in range(13):
        a = math.pi * i / 12
        pts.append(Vector((0.07 * math.cos(a), y * (1 - math.sin(a) * 0.85), -HANDLE + HANDLE * math.sin(a))))
    cu = bpy.data.curves.new("Handle", 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = 0.004; cu.bevel_resolution = 2
    sp = cu.splines.new('POLY'); sp.points.add(len(pts) - 1)
    for p, v in zip(sp.points, pts): p.co = (*v, 1)
    ob = bpy.data.objects.new("PROP_BagHandle", cu); scn.collection.objects.link(ob)
    ob.data.materials.append(M_ROPE)
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    ob.parent = bag

for o in scn.objects: o.select_set(o.type == 'MESH')
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                         mesh_smooth_type='FACE', bake_anim=False)
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in scn.objects if o.type == 'MESH')
print("ILAB_PROPS exported", OUT, "tris", tris)

# 確認用の画像
for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "BLENDER_WORKBENCH"):
    try: scn.render.engine = eng; break
    except TypeError: continue
scn.render.resolution_x, scn.render.resolution_y = 800, 600
w = bpy.data.worlds.new("W"); scn.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.62, 0.65, 1)
ld = bpy.data.lights.new("Sun", 'SUN'); ld.energy = 4; lo = bpy.data.objects.new("Sun", ld); lo.rotation_euler = (0.8, 0, 0.5); scn.collection.objects.link(lo)
phone.location = (0.3, 0, -0.2)
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam); scn.camera = cam
cam.location = (0.5, -1.1, 0.1); cam.rotation_euler = (Vector((0.1, 0, -0.25)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
scn.render.filepath = os.path.join(PREV, "props.png"); bpy.ops.render.render(write_still=True)
