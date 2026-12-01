# 実験に出る人（男性）を Unity 用に仕上げる。
# 元：MPFB（MakeHuman）で作った ArtSource/human/LabHuman_base.fbx（プリセット human.ilab_test_man.json：
#   男性・若い成人・game_engine の骨・male_casualsuit01・shoes05・short04・young_asian_male の肌。すべて CC0）。
# ここで行うこと：
#   1. 靴の底から頭のてっぺん（髪を除く体）までを 1.75 m にそろえる（雨の実験の判定の円筒と同じ高さ）
#   2. 腕を水平にした T ポーズを休みの姿勢にする（Unity の人型の基準。元は腕を下げた A ポーズ）
#   3. 画像を小さくする（Quest 向け：肌・服 2048、ほか 1024）
#   4. Assets/_ImpossibleLab/Art/Characters/LabHuman/LabHuman.fbx と画像に書き出す
#   5. 確認用の画像を Logs/human/ に撮る
# 実行：blender --background --factory-startup --python ArtSource/blender/lab_human.py
import bpy, os, math, sys
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "ArtSource", "human", "LabHuman_base.fbx")
OUT_DIR = os.path.join(ROOT, "Assets", "_ImpossibleLab", "Art", "Characters", "LabHuman")
PREV = os.path.join(ROOT, "Logs", "human")
HEIGHT = 1.75
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(PREV, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
arm.name = "LabHuman"
body = next((m for m in meshes if m.name.startswith("Human_export_copy")), meshes[0])
print("ILAB_HUMAN objects", [o.name for o in bpy.data.objects])


def world_bounds(objs):
    lo = Vector((1e9, 1e9, 1e9)); hi = -lo
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    return lo, hi


def select_only(objs, active):
    bpy.ops.object.mode_set(mode='OBJECT') if bpy.context.object and bpy.context.object.mode != 'OBJECT' else None
    for o in bpy.data.objects: o.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = active


# ---- 1. 高さ：靴の底から体の頭のてっぺんまでを 1.75 m に、靴の底を床（0）に ----
# 体のメッシュは服と靴の下を消してあるので、底は靴、てっぺんは体（髪を除く）で測る
bpy.context.view_layer.update()
solid = [m for m in meshes if "short04" not in m.name and "eyebrow" not in m.name and "eyelash" not in m.name]
_, top = world_bounds([body])
bottom, _ = world_bounds(solid)
s = HEIGHT / (top.z - bottom.z)
print(f"ILAB_HUMAN height sole-to-head {top.z - bottom.z:.3f} m -> scale {s:.4f}")
arm.scale = arm.scale * s
bpy.context.view_layer.update()
select_only([arm] + meshes, arm)
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
bottom, _ = world_bounds(solid)
for o in [arm]: o.location.z -= bottom.z  # 靴の底を床へ
bpy.context.view_layer.update()
select_only([arm] + meshes, arm)
bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

# ---- 2. T ポーズ：上腕・前腕・手を水平（体の左右）に向けて、休みの姿勢にする ----
def aim(pb, direction):
    bpy.context.view_layer.update()
    M = arm.matrix_world @ pb.matrix
    cur = (M.to_3x3() @ Vector((0, 1, 0))).normalized()
    q = cur.rotation_difference(direction.normalized())
    head = M.translation
    newM = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ M
    pb.matrix = arm.matrix_world.inverted() @ newM
    bpy.context.view_layer.update()

select_only([arm], arm)
bpy.ops.object.mode_set(mode='POSE')
pbs = arm.pose.bones
for side, sx in (("l", 1.0), ("r", -1.0)):
    # 体の左（_l）は +X 側か確かめる
    hx = (arm.matrix_world @ pbs["upperarm_" + side].head).x
    d = Vector((1.0 if hx > 0 else -1.0, 0, 0))
    for b in ("upperarm_", "lowerarm_", "hand_"):
        aim(pbs[b + side], d)
    for f in ("index", "middle", "ring", "pinky"):
        for k in ("_01_", "_02_", "_03_"):
            n = f + k + side
            if n in pbs: aim(pbs[n], d)
bpy.ops.object.mode_set(mode='OBJECT')
# 姿勢をメッシュに焼いてから、骨の休みの姿勢にする
for m in meshes:
    mods = [md for md in m.modifiers if md.type == 'ARMATURE']
    for md in mods:
        with bpy.context.temp_override(object=m, active_object=m, selected_objects=[m]):
            bpy.ops.object.modifier_apply(modifier=md.name)
select_only([arm], arm)
bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='OBJECT')
for m in meshes:
    md = m.modifiers.new("Armature", 'ARMATURE')
    md.object = arm
    m.parent = arm

# ---- 3. 画像を小さくする ----
for img in bpy.data.images:
    if img.size[0] == 0: continue
    name = img.name.lower()
    big = any(k in name for k in ("young", "skin", "body", "casualsuit", "suit"))
    limit = 2048 if big else 1024
    w, h = img.size
    if max(w, h) > limit:
        f = limit / max(w, h)
        img.scale(max(1, int(w * f)), max(1, int(h * f)))
    print(f"ILAB_HUMAN image {img.name} {w}x{h} -> {img.size[0]}x{img.size[1]}")

# ---- 三角形の数 ----
tris = 0
for m in meshes:
    me = m.data
    t = sum(len(p.vertices) - 2 for p in me.polygons)
    tris += t
    print(f"ILAB_HUMAN mesh {m.name} tris={t} mats={[s.material.name for s in m.material_slots if s.material]}")
print(f"ILAB_HUMAN total tris={tris}")

# ---- 4. 書き出し（画像は FBX のとなりに写す） ----
for m in meshes:
    m.name = m.name.replace("Human.", "").replace("_export_copy", "").replace("Human", "Body")
for img in bpy.data.images:
    if img.size[0] == 0 or not img.has_data: continue
    base = os.path.splitext(os.path.basename(img.filepath or img.name))[0] or img.name
    path = os.path.join(OUT_DIR, "LabHuman_" + base + ".png")
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
select_only([arm] + meshes, arm)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT_DIR, "LabHuman.fbx"), use_selection=True, path_mode='RELATIVE',
                         embed_textures=False, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                         mesh_smooth_type='FACE', add_leaf_bones=False, use_armature_deform_only=True, bake_anim=False)
print("ILAB_HUMAN exported", os.path.join(OUT_DIR, "LabHuman.fbx"))

# ---- 5. 確認用の画像 ----
scn = bpy.context.scene
for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "BLENDER_WORKBENCH"):
    try:
        scn.render.engine = eng; break
    except TypeError:
        continue
scn.render.resolution_x, scn.render.resolution_y = 900, 1200
world = bpy.data.worlds.new("W"); scn.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.57, 0.6, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
for name, rot, energy in (("Key", (math.radians(50), 0, math.radians(30)), 4.0), ("Fill", (math.radians(60), 0, math.radians(-120)), 1.5)):
    ld = bpy.data.lights.new(name, 'SUN'); ld.energy = energy
    lo_ = bpy.data.objects.new(name, ld); lo_.rotation_euler = rot; scn.collection.objects.link(lo_)
cd = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cd); scn.collection.objects.link(cam); scn.camera = cam


def shot(name, eye, look, lens=50):
    cam.location = Vector(eye)
    d = Vector(look) - cam.location
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    cd.lens = lens
    scn.render.filepath = os.path.join(PREV, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("ILAB_HUMAN shot", scn.render.filepath)

shot("human_front", (0, -4.2, 1.0), (0, 0, 0.9))
shot("human_side", (4.2, 0, 1.0), (0, 0, 0.9))
shot("human_34", (2.6, -3.2, 1.3), (0, 0, 0.95))
shot("human_face", (0.25, -0.9, 1.66), (0, 0, 1.6), lens=70)
