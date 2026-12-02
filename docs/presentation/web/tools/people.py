# 社会的意義の 2 枚に出る人（女性・子ども・年配の男性・年配の女性）を、MPFB の書き出し（tools/people/*.fbx）から GLB にする。
# どの人も Quest をかけてコントローラーを持ち、目の前の試作品を組み立てる動き（assemble）を持つ。女性は押し出す動き（push）も。
# 元：MPFB のプリセット tools/people/human.ilab_deck_*.json（素材はすべて CC0）。
#   blender --background --factory-startup --python people.py -- [名前 ...]
import bpy, os, sys, math, importlib.util
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUTDIR = os.path.join(HERE, "..", "media", "models")
spec = importlib.util.spec_from_file_location("vr_human", os.path.join(HERE, "vr_human.py"))
vh = importlib.util.module_from_spec(spec); spec.loader.exec_module(vh)

# 名前：（身長 m、画像の大きさ、髪を灰色にするか、動き）
PEOPLE = {
    "woman": ("ilab_deck_woman", 1.60, 1024, False, ("assemble", "push")),
    "child": ("ilab_deck_child", 1.34, 512, False, ("assemble",)),
    "elder_man": ("ilab_deck_elder_man", 1.66, 512, True, ("assemble",)),
    "elder_woman": ("ilab_deck_elder_woman", 1.52, 512, False, ("assemble",)),
}


def world_bounds(objs):
    lo = Vector((1e9, 1e9, 1e9)); hi = -lo
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    return lo, hi


def select_only(objs, active):
    for o in bpy.data.objects: o.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = active


def load(src, height):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(HERE, "people", src + ".fbx"))
    sc = bpy.context.scene; sc.render.fps = vh.FPS; sc.render.fps_base = 1.0
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    # 名前をそろえる（Body・low-poly・Hair・服）
    hair_names = ("ponytail", "short0", "bob0", "long0")
    for m in meshes:
        n = m.name.replace(src + ".", "").replace("_export_copy", "")
        if n.startswith("body"): n = "Body"
        elif any(n.startswith(h) for h in hair_names): n = "Hair"
        m.name = n
    arm.name = "LabHuman"
    # 1. 高さ：靴の底から頭のてっぺん（髪を除く）を height に、靴の底を床へ
    bpy.context.view_layer.update()
    body = next(m for m in meshes if m.name == "Body")
    solid = [m for m in meshes if m.name not in ("Hair",) and "eyebrow" not in m.name and "eyelash" not in m.name]
    _, top = world_bounds([body]); bottom, _ = world_bounds(solid)
    s = height / (top.z - bottom.z)
    arm.scale = arm.scale * s
    bpy.context.view_layer.update()
    select_only([arm] + meshes, arm)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bottom, _ = world_bounds(solid)
    pel = arm.matrix_world @ arm.data.bones["pelvis"].head_local       # 骨盤の付け根を真上から見て原点に（いつもの人と同じ）
    arm.location -= Vector((pel.x, pel.y, bottom.z))
    bpy.context.view_layer.update()
    select_only([arm] + meshes, arm)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    # 2. T ポーズを休みの姿勢に（腕と指を水平に。lab_human.py と同じ）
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
    for side in ("l", "r"):
        hx = (arm.matrix_world @ pbs["upperarm_" + side].head).x
        d = Vector((1.0 if hx > 0 else -1.0, 0, 0))
        for b in ("upperarm_", "lowerarm_", "hand_"):
            aim(pbs[b + side], d)
        for f in ("index", "middle", "ring", "pinky"):
            for k in ("_01_", "_02_", "_03_"):
                n = f + k + side
                if n in pbs: aim(pbs[n], d)
    bpy.ops.object.mode_set(mode='OBJECT')
    for m in meshes:
        for md in [md for md in m.modifiers if md.type == 'ARMATURE']:
            with bpy.context.temp_override(object=m, active_object=m, selected_objects=[m]):
                bpy.ops.object.modifier_apply(modifier=md.name)
        for md in [md for md in m.modifiers if md.type == 'SUBSURF']:
            m.modifiers.remove(md)
    select_only([arm], arm)
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    for m in meshes:
        md = m.modifiers.new("Armature", 'ARMATURE'); md.object = arm
        m.parent = arm
    print("ILAB_PEOPLE", src, "scale", round(s, 4), "height", height)
    return arm, meshes


def inflate_tops(meshes, height):
    """T シャツを外へ少しふくらませる（すそのあたりは多めに。ズボンの腰がすそから突き出ないように）。"""
    import bmesh
    for m in meshes:
        if "t-shirt" not in m.name and "polo" not in m.name: continue
        bm = bmesh.new(); bm.from_mesh(m.data); bm.normal_update()
        waist = 0.62 * height
        for v in bm.verts:
            z = (m.matrix_world @ v.co).z
            v.co += v.normal * (0.006 if z < waist + 0.06 else 0.0025)
        bm.to_mesh(m.data); bm.free()


def grey_hair(meshes):
    """髪の画像を灰色にする（年配の男性）。明るさは少し上げる。"""
    import numpy as np
    hair = next((m for m in meshes if m.name == "Hair"), None)
    if not hair: return
    for slot in hair.material_slots:
        if not slot.material or not slot.material.node_tree: continue
        for n in slot.material.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image and n.image.size[0] > 0:
                img = n.image
                px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)
                lum = px[:, :3] @ np.array([0.3, 0.59, 0.11], dtype=np.float32)
                g = np.clip(0.30 + lum * 1.25, 0, 1)
                px[:, 0] = g * 0.97; px[:, 1] = g * 0.97; px[:, 2] = g
                img.pixels[:] = px.ravel()
                img.update()


def build(key):
    src, height, tex, grey, anims = PEOPLE[key]
    arm, meshes = load(src, height)
    vh.simplify_materials(meshes)
    vh.fix_materials(meshes)
    inflate_tops(meshes, height)
    if grey: grey_hair(meshes)
    head, cr, cl = vh.place_gear(arm, meshes, sub=0)          # 小さく映るので、Quest は細分化しない形で軽くする
    vh.place_controller(arm, cr, "r"); vh.place_controller(arm, cl, "l")
    head.name, cr.name, cl.name = "VR_Headset", "VR_Controller_R", "VR_Controller_L"
    s = height / 1.75
    if "assemble" in anims: vh.anim_assemble(arm, s)
    if "push" in anims: vh.anim_push(arm, s)
    vh.shrink_images(tex)
    out = os.path.abspath(os.path.join(OUTDIR, key + ".glb"))
    vh.export_glb(out)
    print("ILAB_PEOPLE exported", out, os.path.getsize(out))


def _unused():
    out = ""
    bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=False, export_yup=True,
                              export_animations=True, export_animation_mode='ACTIONS', export_skins=True,
                              export_morph=False, export_image_format='AUTO', export_force_sampling=True,
                              export_optimize_animation_size=True, export_def_bones=False, export_cameras=False, export_lights=False)
    print("ILAB_PEOPLE exported", out, os.path.getsize(out))


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for k in (argv or list(PEOPLE)):
        build(k)
