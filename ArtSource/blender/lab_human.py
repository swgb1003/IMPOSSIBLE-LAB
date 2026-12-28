# 実験に出る人（男性）を Unity 用に仕上げる。
# 元：MPFB（MakeHuman）で作った ArtSource/human/LabHuman_base.fbx（プリセット human.ilab_test_man.json：
#   男性・若い成人・game_engine の骨・male_casualsuit01・shoes05・short04・young_asian_male の肌。すべて CC0）。
# ここで行うこと：
#   1. 靴の底から頭のてっぺん（髪を除く体）までを 1.75 m にそろえる（雨の実験の判定の円筒と同じ高さ）
#   2. 腕を水平にした T ポーズを休みの姿勢にする（Unity の人型の基準。元は腕を下げた A ポーズ）
#   2b. 靴の部品をはく発明のための準備（2026-12-25、D-114）：靴を左右に分ける・素足を足す（LabPerson の素足。骨の名前と位置は同じ）・
#       ズボンのすそを長ぐつの中に入れる変形（TuckL・TuckR）
#   3. 画像を小さくする（Quest 向け：肌・服 2048、ほか 1024）
#   4. Assets/_ImpossibleLab/Art/Characters/LabHuman/LabHuman.fbx と画像に書き出す
#   5. 確認用の画像を Logs/human/ に撮る
# 実行：blender --background --factory-startup --python ArtSource/blender/lab_human.py
#
# 写真のような人（2026-12-26、D-117）：末尾に「-- photo」を付けると、骨・服の形・靴・素足・すその変形はそのままで、
# 頭・目・髪・手を ArtSource/human/photo/LabHumanPhoto_mesh.npz に替え、写真から作った画像を使い、
# 点の色の R に陰り（すき間の暗さ）を焼いて、Art/Characters/LabHumanPhoto/ に書き出す。前の人のファイルは変えない。
import bpy, os, math, sys
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "ArtSource", "human", "LabHuman_base.fbx")
OUT_DIR = os.path.join(ROOT, "Assets", "_ImpossibleLab", "Art", "Characters", "LabHuman")
PREV = os.path.join(ROOT, "Logs", "human")
HEIGHT = 1.75
PHOTO = "--" in sys.argv and "photo" in sys.argv[sys.argv.index("--") + 1:]
if PHOTO: OUT_DIR = os.path.join(os.path.dirname(OUT_DIR), "LabHumanPhoto")
OUT_NAME = "LabHumanPhoto" if PHOTO else "LabHuman"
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

# ---- 2b. 靴を左右に分ける・素足を足す・すそを入れる変形 ----
import numpy as np
AWAY = os.path.join(ROOT, "Assets", "_ImpossibleLab", "Art", "Characters", "LabPerson")
left_x = 1.0 if (arm.matrix_world @ arm.data.bones["foot_l"].head_local).x > 0 else -1.0

shoe = next(m for m in meshes if "shoes05" in m.name)
select_only([shoe], shoe)
right = shoe.copy(); right.data = shoe.data.copy(); bpy.context.scene.collection.objects.link(right)
import bmesh
for o, side in ((shoe, 1.0), (right, -1.0)):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if (o.matrix_world @ v.co).x * left_x * side < 0], context='VERTS')
    # 靴下の筒を細くする：すねの所でズボンから突き出て、薄い色の点に見えていた（高さ 0.09 m から効き、0.13 m で 0.8 倍）
    b = "foot_l" if side > 0 else "foot_r"; k = "calf_l" if side > 0 else "calf_r"
    a_ = arm.matrix_world @ arm.data.bones[b].head_local; k_ = arm.matrix_world @ arm.data.bones[k].head_local
    mi_ = o.matrix_world.inverted()
    for v in bm.verts:
        p = o.matrix_world @ v.co
        w = min(1.0, max(0.0, (p.z - 0.09) / 0.04)); w = w * w * (3 - 2 * w)
        if w <= 0: continue
        c = a_.lerp(k_, (p.z - a_.z) / (k_.z - a_.z))
        q = 1 - 0.2 * w
        v.co = mi_ @ Vector((c.x + (p.x - c.x) * q, c.y + (p.y - c.y) * q, p.z))
    bm.to_mesh(o.data); bm.free()
shoe.name = "Human.shoes05_l"; right.name = "Human.shoes05_r"
meshes.append(right)
print("ILAB_HUMAN shoes", len(shoe.data.vertices), len(right.data.vertices))

# 素足（LabPerson）。皮の画像は、足の所だけを切り出して、この人の肌の色に寄せる
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=os.path.join(AWAY, "LabPerson.fbx"))
new = [o for o in bpy.data.objects if o not in before]
bpy.context.view_layer.update()
parm = next(o for o in new if o.type == 'ARMATURE')
for b in ("foot_l", "ball_l", "calf_l"):
    d = (arm.matrix_world @ arm.data.bones[b].head_local) - (parm.matrix_world @ parm.data.bones[b].head_local)
    print(f"ILAB_HUMAN bone {b} differs {d.length * 1000:.2f} mm")
src = {o.name[-1]: o for o in new if o.type == 'MESH' and "feet" in o.name}
uvs = [np.array([l.uv[:] for l in o.data.uv_layers[0].data]) for o in src.values()]
u0 = np.min([u.min(0) for u in uvs], 0); u1 = np.max([u.max(0) for u in uvs], 0)
img = bpy.data.images.load(os.path.join(AWAY, "Skin.png")); W, H = img.size
px = np.array(img.pixels[:], np.float32).reshape(H, W, 4)
x0, x1 = max(0, int(u0[0] * W) - 6), min(W, int(math.ceil(u1[0] * W)) + 6)
y0, y1 = max(0, int(u0[1] * H) - 6), min(H, int(math.ceil(u1[1] * H)) + 6)
crop = px[y0:y1, x0:x1, :3].copy()
skin = next(i for i in bpy.data.images if "lightskinned" in i.name.lower())
sk = np.array(skin.pixels[:], np.float32).reshape(skin.size[1], skin.size[0], 4)
# 手の皮の色（手の骨に付く点の画像の色）に、明るさと色合いを合わせる
hand = {g.index for g in body.vertex_groups if g.name in ("hand_l", "middle_01_l", "ring_01_l")}
hv = {v.index for v in body.data.vertices if v.groups and max(v.groups, key=lambda g: g.weight).group in hand}
hc = np.array([sk[int(l_uv[1] * (sk.shape[0] - 1)) % sk.shape[0], int(l_uv[0] * (sk.shape[1] - 1)) % sk.shape[1], :3]
               for l_uv in (body.data.uv_layers[0].data[li].uv[:] for p in body.data.polygons for li, vi in zip(p.loop_indices, p.vertices) if vi in hv)])
fc = np.concatenate([px[(u[:, 1] * (H - 1)).astype(int) % H, (u[:, 0] * (W - 1)).astype(int) % W, :3] for u in uvs])
if PHOTO: hc = np.array([[206, 160, 132]], np.float32) / 255  # 写真の人の手の色
gain = np.median(hc, 0) / np.maximum(np.median(fc, 0), 1e-3)
print("ILAB_HUMAN feet uv", u0, u1, "crop", x1 - x0, y1 - y0, "hand", np.median(hc, 0), "feet", np.median(fc, 0), "gain", gain)
out = np.ones((y1 - y0, x1 - x0, 4), np.float32); out[..., :3] = np.clip(crop * gain, 0, 1)
feet_img = bpy.data.images.new("LabHuman_feet", x1 - x0, y1 - y0); feet_img.pixels.foreach_set(out.ravel())
feet_img.scale(1024, 1024)  # 足は 3D Builds の皮の画像の中に散らばっているので、画像の全体を使う
feet_img.filepath_raw = os.path.join(OUT_DIR, "Feet.png" if PHOTO else "LabHuman_feet.png"); feet_img.file_format = 'PNG'; feet_img.save()
fmat = bpy.data.materials.new("LabHuman_feet")
for side, o in src.items():
    mw = o.matrix_world
    vs = [(mw @ v.co)[:] for v in o.data.vertices]
    me = bpy.data.meshes.new("LabHuman_feet_" + side)
    me.from_pydata(vs, [], [p.vertices[:] for p in o.data.polygons])
    uvl = me.uv_layers.new(name="UVMap")
    for i, l in enumerate(o.data.uv_layers[0].data):
        uvl.data[i].uv = ((l.uv[0] * W - x0) / (x1 - x0), (l.uv[1] * H - y0) / (y1 - y0))
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.materials.append(fmat)
    f = bpy.data.objects.new("LabHuman_feet_" + side, me); bpy.context.scene.collection.objects.link(f)
    names = {g.index: g.name for g in o.vertex_groups}
    for n in names.values(): f.vertex_groups.new(name=n)
    for v in o.data.vertices:
        for g in v.groups:
            if g.weight > 0: f.vertex_groups[names[g.group]].add([v.index], g.weight, 'REPLACE')
    md = f.modifiers.new("Armature", 'ARMATURE'); md.object = arm; f.parent = arm
    meshes.append(f)
for o in new: bpy.data.objects.remove(o, do_unlink=True)
bpy.data.images.remove(img)

# ズボンのすそを細くして、長ぐつの筒（内側の半径およそ 5 cm）に入れる。高さ 0.285 m より下で効き、0.345 m まで弱める
suit = next(m for m in meshes if "casualsuit" in m.name)
suit.shape_key_add(name="Basis")
co = np.array([(suit.matrix_world @ v.co)[:] for v in suit.data.vertices]); inv = suit.matrix_world.inverted()
for key, side in (("TuckL", "l"), ("TuckR", "r")):
    a = np.array((arm.matrix_world @ arm.data.bones["foot_" + side].head_local)[:]); k = np.array((arm.matrix_world @ arm.data.bones["calf_" + side].head_local)[:])
    f = (co[:, 2] - a[2]) / (k[2] - a[2]); c = a[None, :2] + (k - a)[None, :2] * f[:, None]
    v = co[:, :2] - c; r = np.linalg.norm(v, axis=1)
    w = np.clip((0.345 - co[:, 2]) / 0.06, 0, 1); w = w * w * (3 - 2 * w) * (co[:, 0] * a[0] > 0)
    r2 = r * (1 - w) + np.minimum(r, 0.036 + 0.10 * r) * w
    q = co.copy(); q[:, :2] = c + v * (r2 / np.maximum(r, 1e-6))[:, None]
    sk_ = suit.shape_key_add(name=key); sk_.value = 0.0
    for i in np.where(w > 0)[0]: sk_.data[i].co = inv @ Vector(q[i])
    print(f"ILAB_HUMAN {key} moves {int((w > 0).sum())} verts, hem radius max {r[w > 0.99].max():.3f} -> {r2[w > 0.99].max():.3f}")

# ---- 2c. 写真のような人：頭・目・髪・手を替える、陰りを焼く ----
if PHOTO:
    from mathutils.bvhtree import BVHTree
    pd = np.load(os.path.join(ROOT, "ArtSource", "human", "photo", "LabHumanPhoto_mesh.npz")); bones = [str(b) for b in pd["bones"]]
    # 手の点の位置が元の体と合う（＝骨の休みの姿勢が、形を作ったときと同じ）ことを確かめる
    bw = np.array([(body.matrix_world @ v.co)[:] for v in body.data.vertices]); bw = bw[np.abs(bw[:, 0]) > 0.3]
    hv_ = pd["Hands/v"]; d_ = max(np.abs(bw - p).max(1).min() for p in hv_[::97])
    print(f"ILAB_HUMAN hands differ {d_ * 1000:.3f} mm"); assert d_ < 1e-3
    for m in [m for m in meshes if m is body or any(k in m.name for k in ("short04", "eyebrow", "eyelash", "low-poly"))]:
        meshes.remove(m); bpy.data.objects.remove(m, do_unlink=True)

    def add_mesh(part, name, tris=0):
        v, t, uv, wt = pd[part + "/v"], pd[part + "/t"], pd[part + "/uv"], pd[part + "/w"]
        me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], t.tolist())
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", uv.reshape(-1)); me.polygons.foreach_set("use_smooth", np.ones(len(t), bool))
        me.materials.append(bpy.data.materials.new("LabHumanPhoto_" + part)); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
        for k in np.where(wt.max(0) > 0)[0]:
            g = o.vertex_groups.new(name=bones[k])
            for i in np.where(wt[:, k] > 0)[0]: g.add([int(i)], float(wt[i, k]), 'REPLACE')
        if tris and len(t) > tris:  # 目・口・耳のまわりは細かいまま、頭の丸い所と首を減らす
            keep = o.vertex_groups.new(name="keep"); face = np.clip((-0.075 - v[:, 1]) / 0.03, 0, 1) * np.clip((v[:, 2] - 1.525) / 0.02, 0, 1) * np.clip((1.665 - v[:, 2]) / 0.02, 0, 1)
            for i in range(len(v)): keep.add([i], float(1 - 0.85 * face[i]), 'REPLACE')
            md = o.modifiers.new("Reduce", 'DECIMATE'); md.ratio = tris / len(t); md.vertex_group = "keep"; md.vertex_group_factor = 4.0
            select_only([o], o); bpy.ops.object.modifier_apply(modifier=md.name); o.vertex_groups.remove(o.vertex_groups["keep"])
        md = o.modifiers.new("Armature", 'ARMATURE'); md.object = arm; o.parent = arm; meshes.append(o); return o
    add_mesh("Head", "Head", 13000); add_mesh("Eyes", "low-poly"); add_mesh("Hair", "Hair"); add_mesh("Hands", "Hands")
    for m in meshes:
        n = "Clothes" if "casualsuit" in m.name else "Shoes" if "shoes05" in m.name else "Feet" if "feet" in m.name else None
        if n:
            mt = bpy.data.materials.get("LabHumanPhoto_" + n) or bpy.data.materials.new("LabHumanPhoto_" + n)
            m.data.materials.clear(); m.data.materials.append(mt)
    # 陰り：それぞれの点から半球に光の線を出し、体のほかの所に当たる割合（素足は靴と、靴は素足と重なるので、互いに数えない）
    bpy.context.view_layer.update(); rng = np.random.default_rng(1); dirs = rng.normal(size=(96, 3)); dirs /= np.linalg.norm(dirs, axis=1)[:, None]
    def tree(objs):
        vs, ps = [], []
        for o in objs:
            k = len(vs); vs += [o.matrix_world @ v.co for v in o.data.vertices]; ps += [tuple(k + i for i in p.vertices) for p in o.data.polygons]
        return BVHTree.FromPolygons(vs, ps)
    full = [m for m in meshes if "feet" not in m.name and m.name != "Hair"]; T1 = tree(full); T2 = tree([m for m in meshes if "shoes05" not in m.name and m.name != "Hair"])
    for m in meshes:
        T_ = T2 if "feet" in m.name else T1; R3 = m.matrix_world.to_3x3(); ao = np.ones(len(m.data.vertices), np.float32)
        for v in m.data.vertices:
            nrm = (R3 @ v.normal).normalized(); p = m.matrix_world @ v.co + nrm * 0.0025; hit = tot = 0.0
            for d in dirs:
                c = float(d @ np.array(nrm))
                if c < 0: c = -c; d = -d
                h_ = T_.ray_cast(p, Vector(d), 0.22); tot += c
                if h_[0] is not None: hit += c * (1 - h_[3] / 0.22)
            ao[v.index] = 1 - hit / max(tot, 1e-6)
        # となりの点とならす（点ごとのざらつきを消す）
        e = np.array([x.vertices[:] for x in m.data.edges])
        for _ in range(2):
            s_ = np.zeros(len(ao)); c_ = np.zeros(len(ao)); np.add.at(s_, e[:, 0], ao[e[:, 1]]); np.add.at(s_, e[:, 1], ao[e[:, 0]]); np.add.at(c_, e.ravel(), 1); ao = 0.5 * ao + 0.5 * s_ / np.maximum(c_, 1)
        # 目玉はまぶたの内がわに入っているので弱く、髪の毛束は数えない
        ao = 1 - (1 - ao) * (0.0 if m.name == "Hair" else 0.45 if m.name == "low-poly" else 0.85); ao = np.clip(ao, 0.25, 1)
        ca = m.data.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER'); li = np.zeros(len(m.data.loops), int); m.data.loops.foreach_get("vertex_index", li)
        buf = np.ones((len(li), 4), np.float32); buf[:, :3] = ao[li][:, None]; ca.data.foreach_set("color_srgb", buf.ravel())
        print(f"ILAB_HUMAN ao {m.name} median {np.median(ao):.2f} min {ao.min():.2f}")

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
for img in [] if PHOTO else bpy.data.images:
    if img.size[0] == 0 or not img.has_data or img == feet_img: continue
    base = os.path.splitext(os.path.basename(img.filepath or img.name))[0] or img.name
    path = os.path.join(OUT_DIR, "LabHuman_" + base + ".png")
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
select_only([arm] + meshes, arm)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT_DIR, OUT_NAME + ".fbx"), use_selection=True, path_mode='RELATIVE',
                         embed_textures=False, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                         mesh_smooth_type='FACE', add_leaf_bones=False, use_armature_deform_only=True, bake_anim=False)
print("ILAB_HUMAN exported", os.path.join(OUT_DIR, OUT_NAME + ".fbx"))

if PHOTO: sys.exit(0)  # 見た目は Unity で確かめる（LabHumanPreview.Run）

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
