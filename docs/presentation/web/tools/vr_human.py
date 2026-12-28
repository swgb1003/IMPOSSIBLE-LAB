# 発表スライドの人：実験に出る人（LabHuman）に、2 つの姿の動きを付けて GLB にする。
#   vr   ：表紙。Quest をかけ、両手にコントローラーを持って遊んでいる（6 秒でくり返す）
#   rain ：3 枚目と最後。雨の実験と同じく、左手にスマホ、右手に紙袋（4 秒でくり返す。息と重心の揺れ）
#   despair：3 枚目の段 1。両手で頭を抱えて膝から崩れ落ちる（0〜2 秒）、そのあと肩で息をする（2〜5 秒をくり返す）
#   assemble：社会的意義の 2 枚目。Quest をかけて、目の前の試作品を部品から組み立てて回して眺める（8 秒でくり返す）
#   work   ：社会的意義の 2 枚。白衣で机に向かい、キーボードを打ち、はんだごてを基板に当てる（10 秒でくり返す。机は desk.py）
#   receive：社会的意義の 1 枚目の段 1。机の輪に届いた試作品を手に取って見て、戻す（6 秒）
#   dance  ：最後のスライド。雨よけの下でキレのあるブレイクダンス（トップロック → ドロップ → フットワーク → ヘッドスピン → フリーズ。約 12.7 秒でくり返す）
# 白衣（LabCoat）はシャツをもとに作り、work・receive のときだけスライドで出す。
# ヘッドセット・コントローラー（quest_gear.py）とスマホ・紙袋（LabHumanProps.fbx）は骨に付け、スライドの側で姿ごとに出し入れする。
# 出力：docs/presentation/web/media/models/human.glb（確かめの画像は引数のフォルダへ）
#   blender --background --factory-startup --python vr_human.py -- [確かめの画像のフォルダ]
import bpy, json, math, os, sys, importlib.util
from mathutils import Vector, Matrix, Quaternion, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
CHAR = os.path.join(ROOT, "Assets", "_ImpossibleLab", "Art", "Characters", "LabHuman")
OUT = os.path.join(HERE, "..", "media", "models", "human.glb")
HOLD = json.load(open(os.path.join(HERE, "phone_hold.json"), encoding="utf-8"))   # アプリのスマホの持ち方（Unity の LabHumanPoseDump.cs が書く）
FPS = 30

spec = importlib.util.spec_from_file_location("quest_gear", os.path.join(HERE, "quest_gear.py"))
qg = importlib.util.module_from_spec(spec); spec.loader.exec_module(qg)


# ---------------- 読み込み ----------------
def setup_scene(live=False):
    if live:
        sc = bpy.data.scenes.get("ILAB_VRHuman") or bpy.data.scenes.new("ILAB_VRHuman")
        bpy.context.window.scene = sc
        for o in list(sc.objects): bpy.data.objects.remove(o, do_unlink=True)
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.fps = FPS
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(CHAR, "LabHuman.fbx"))
    human = [o for o in bpy.data.objects if o not in before]
    for o in [o for o in human if o.name.startswith("LabBody_feet")]:       # 靴を脱いだときの素足（アプリの靴の試用用）は使わない
        human.remove(o); bpy.data.objects.remove(o, do_unlink=True)
    for o in human:                                                          # 裾をしまう変形も使わない
        if o.type == 'MESH' and o.data.shape_keys: o.shape_key_clear()
    arm = next(o for o in human if o.type == 'ARMATURE')
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(CHAR, "LabHumanProps.fbx"))
    props = [o for o in bpy.data.objects if o not in before]
    sc.render.fps = FPS; sc.render.fps_base = 1.0          # FBX の読み込みがこまの速さを書き換えるので、読み込んだ後に戻す
    for o in props:
        for m in o.material_slots:
            if m.material: _fix_prop_mat(m.material)
    return arm, [o for o in human if o.type == 'MESH'], props


def _fix_prop_mat(m):
    """小物の素材（Unity で置き換える前提の MAT_*）に、Blender での色を入れる。"""
    cols = {"PhoneBody": ((0.08, 0.085, 0.09), 0.35, 0.6), "PhoneScreen": ((0.03, 0.05, 0.08), 0.1, 0.0),
            "Kraft": ((0.55, 0.40, 0.25), 0.85, 0.0), "Rope": ((0.30, 0.22, 0.14), 0.9, 0.0)}
    for k, (c, r, mt) in cols.items():
        if k in m.name:
            m.use_nodes = True
            b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
            b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Roughness"].default_value = r; b.inputs["Metallic"].default_value = mt


def bone_w(arm, name, tail=False):
    b = arm.data.bones[name]
    return arm.matrix_world @ (b.tail_local if tail else b.head_local)


# ---------------- 頭の寸法 ----------------
def head_metrics(arm, meshes):
    body = next(m for m in meshes if m.name.startswith("Body"))
    eyes = next(m for m in meshes if m.name.startswith("low-poly"))
    hair = next((m for m in meshes if m.name.startswith(("short04", "Hair"))), None)
    ew = [eyes.matrix_world @ Vector(c) for c in eyes.bound_box]
    eye_c = sum(ew, Vector()) / 8
    eye_front = min(p.y for p in ew)
    bw = [body.matrix_world @ v.co for v in body.data.vertices]
    band = [p for p in bw if abs(p.z - (eye_c.z + 0.012)) < 0.02]
    half_w = max(abs(p.x) for p in band)
    back = max(p.y for p in band)
    brow = min(p.y for p in bw if abs(p.x) < 0.05 and eye_c.z - 0.01 < p.z < eye_c.z + 0.035)
    hair_w = 0
    if hair:
        hw = [hair.matrix_world @ v.co for v in hair.data.vertices]
        hb = [p for p in hw if abs(p.z - (eye_c.z + 0.012)) < 0.02]
        if hb:
            hair_w = max(abs(p.x) for p in hb); back = max(back, max(p.y for p in hb))
    return {"eye": eye_c, "eye_front": eye_front, "brow": brow, "half_w": max(half_w, hair_w), "back": back}


# ---------------- ヘッドセットとコントローラー ----------------
def attach(o, arm, bone):
    """o を今の位置のまま、骨の子にする。"""
    mw = o.matrix_world.copy()
    o.parent = arm; o.parent_type = 'BONE'; o.parent_bone = bone
    bpy.context.view_layer.update()
    o.matrix_world = mw


def place_gear(arm, meshes, sub=1):
    hm = head_metrics(arm, meshes)
    # ストラップの寸法：ヘッドセットの前面（y=0）からの頭の横幅と後ろ
    front_y = hm["brow"] - 0.0805          # 顔当て（後ろの端 y≈0.084）が眉に少しめり込む位置
    qg.HEAD["half_w"] = hm["half_w"] + 0.004
    qg.HEAD["back"] = hm["back"] - front_y + 0.004
    qg.SUB[0] = sub
    head, cr, cl = qg.build_all()
    head.location = (0, front_y, hm["eye"].z + 0.006)
    bpy.context.view_layer.update()
    attach(head, arm, "head")
    print("ILAB_VR head", {k: (tuple(round(x, 3) for x in v) if hasattr(v, "x") else round(v, 3)) for k, v in hm.items()})
    return head, cr, cl


def hand_frame(arm, side):
    """休みの姿勢での手の向き：f＝指の向き、t＝小指から人さし指へ、n＝手のひらの向き、palm＝手のひらの中心。"""
    s = "_" + side
    h0, h1 = bone_w(arm, "hand" + s), bone_w(arm, "hand" + s, True)
    mid0, mid3 = bone_w(arm, "middle_01" + s), bone_w(arm, "middle_03" + s, True)
    idx, pky = bone_w(arm, "index_01" + s), bone_w(arm, "pinky_01" + s)
    thumb = bone_w(arm, "thumb_03" + s, True)
    f = (mid3 - h0).normalized()
    t = (idx - pky); t = (t - f * t.dot(f)).normalized()
    n = f.cross(t).normalized()
    palm = (h0 + mid0) / 2
    if n.dot(thumb - palm) < 0: n = -n
    return {"f": f, "t": t, "n": n, "palm": palm, "wrist": h0, "knuckle": (idx + pky) / 2}


def place_controller(arm, ctrl, side):
    """握りを手の中に置く：握りの上向き＝小指から人さし指へ（指の方へ少し倒す）、トリガーの側＝指の向き（握ると指の腹が当たる側）。"""
    H = hand_frame(arm, side)
    up = (H["t"] + H["f"] * 0.18).normalized()
    fr = H["f"] + H["n"] * 0.35
    front = (fr - up * fr.dot(up)).normalized()
    c_local = Vector(ctrl["grip_center"]); up_l = Vector(ctrl["grip_up"]); fr_l = Vector(ctrl["grip_front"])
    # 握りの座標（上・前・横）を、手の座標（up・front・横）に重ねる
    def basis(u, fw):
        x = fw.cross(u).normalized()
        return Matrix((x, fw, u)).transposed()
    R = basis(up, front) @ basis(up_l, fr_l).inverted()
    center = H["knuckle"] - H["f"] * 0.012 + H["n"] * 0.030      # 指の付け根のすぐ後ろ、手のひらの下
    ctrl.matrix_world = Matrix.Translation(center) @ R.to_4x4() @ Matrix.Translation(-c_local)
    bpy.context.view_layer.update()
    attach(ctrl, arm, "hand_" + side)
    return H


# ---------------- 指 ----------------
def curl(arm, side, angles, H):
    """指を手のひらの向きへ曲げる（休みの姿勢の上で、骨の付け根を軸に回す）。angles = {指: (付け根, 中, 先)}。"""
    s = "_" + side
    axis = H["f"].cross(H["n"]).normalized()       # f を n の方へ回す軸
    for finger, angs in angles.items():
        for k, a in enumerate(angs):
            name = f"{finger}_0{k + 1}{s}"
            pb = arm.pose.bones[name]
            _rotate_world(arm, pb, axis, math.radians(a))


def _rotate_world(arm, pb, axis, ang):
    bpy.context.view_layer.update()
    M = arm.matrix_world @ pb.matrix
    head = M.translation
    R = Matrix.Translation(head) @ Matrix.Rotation(ang, 4, axis) @ Matrix.Translation(-head)
    pb.matrix = arm.matrix_world.inverted() @ (R @ M)
    bpy.context.view_layer.update()




# ---------------- 動き ----------------
# 腕は IK（前腕から 2 本）で手首を目標へ。手の向きは「指の向き f」と「手のひらの向き n」で決め、目標の空の回転で写す。
# 頭と背骨は骨の向きで回す（x：うなずき＝正で下を見る、y：首を振る＝正で左を見る）。最後に毎こま焼き付けて、制約を外す。
def rest_hand(arm, side):
    H = hand_frame(arm, side)
    B = Matrix((H["f"], H["t"], H["n"])).transposed()
    R0 = (arm.matrix_world @ arm.data.bones["hand_" + side].matrix_local).to_3x3()
    hand = 1.0 if H["f"].cross(H["n"]).dot(H["t"]) > 0 else -1.0     # 左右の手で f・t・n の右手系・左手系が逆になる
    return B, R0, hand


def hand_rot(rest, f, n):
    B, R0, hand = rest
    f = f.normalized(); n = (n - f * n.dot(f)).normalized()
    t = f.cross(n) * hand
    B2 = Matrix((f, t, n)).transposed()
    return B2 @ B.inverted() @ R0


# スライドは正面から見るので、アプリの形のままだとスマホが口元に重なる。肩を軸に、腕を少し下げる（手とスマホの形は変えない）
HOLD_LOWER = Matrix.Rotation(math.radians(10), 3, 'X')


def _hold_turn(n):
    D = Matrix(HOLD[n]["turn"])
    return D if n == "clavicle_l" else HOLD_LOWER @ D


def app_hold(arm):
    """アプリの「スマホを見る」左腕と左手の形を、骨の回転（親に対して）にして返す。体が休みの姿勢のときの値。"""
    rest = {b.name: b.matrix_local.to_3x3() for b in arm.data.bones}
    W = arm.matrix_world.to_3x3().normalized()
    def pose(n):
        return (W.inverted() @ _hold_turn(n) @ W @ rest[n]) if n in HOLD else rest[n]
    out = {}
    for n in HOLD:
        if n.startswith("_"): continue
        par = arm.data.bones[n].parent.name
        r = (rest[par].inverted() @ rest[n]).inverted() @ (pose(par).inverted() @ pose(n))
        out[n] = r.normalized().to_quaternion()
    return out


def app_hold_wrist(arm):
    """上の形の手首・ひじの位置と、手の向き（指の向き f・手のひらの向き n）。体が休みの姿勢のときの値。"""
    H = hand_frame(arm, "l")
    D = {n: _hold_turn(n) for n in ("clavicle_l", "upperarm_l", "lowerarm_l", "hand_l")}
    J = {n: bone_w(arm, n) for n in D}
    sh = J["clavicle_l"] + D["clavicle_l"] @ (J["upperarm_l"] - J["clavicle_l"])
    el = sh + D["upperarm_l"] @ (J["lowerarm_l"] - J["upperarm_l"])
    wr = el + D["lowerarm_l"] @ (J["hand_l"] - J["lowerarm_l"])
    return {"shoulder": sh, "elbow": el, "wrist": wr, "f": D["hand_l"] @ H["f"], "n": D["hand_l"] @ H["n"]}


def ik_setup(arm, sides=("r", "l")):
    sc = bpy.context.scene
    E = {}
    for side, sx in (("r", -1), ("l", 1)):
        if side not in sides: continue
        tgt = bpy.data.objects.new("IK_hand_" + side, None); sc.collection.objects.link(tgt)
        pole = bpy.data.objects.new("IK_pole_" + side, None); sc.collection.objects.link(pole)
        tgt.rotation_mode = 'QUATERNION'
        pole.location = (sx * 0.34, 0.10, 0.70)              # ひじは下・少し外・少し後ろへ
        lb = arm.pose.bones["lowerarm_" + side]
        lb.rotation_mode = 'QUATERNION'
        lb.rotation_quaternion = Quaternion((1, 0, 0), math.radians(25))   # まっすぐのままだと IK が曲げないので、少し曲げておく
        ik = lb.constraints.new('IK'); ik.target = tgt; ik.pole_target = pole; ik.chain_count = 2; ik.pole_angle = math.radians(-90)
        hb = arm.pose.bones["hand_" + side]
        cr = hb.constraints.new('COPY_ROTATION'); cr.target = tgt
        E[side] = {"tgt": tgt, "rest": rest_hand(arm, side), "q": None}
    return E


def key_hand(E, side, frame, wrist, f, n):
    e = E[side]
    R = hand_rot(e["rest"], Vector(f), Vector(n))
    q = R.to_quaternion()
    if e["q"] is not None and q.dot(e["q"]) < 0: q.negate()
    e["q"] = q
    e["tgt"].location = wrist
    e["tgt"].rotation_quaternion = q
    e["tgt"].keyframe_insert("location", frame=frame)
    e["tgt"].keyframe_insert("rotation_quaternion", frame=frame)


def key_bone(arm, name, frame, x=0.0, y=0.0, z=0.0):
    pb = arm.pose.bones[name]
    pb.rotation_mode = 'QUATERNION'
    pb.rotation_quaternion = Euler((math.radians(x), math.radians(y), math.radians(z)), 'XYZ').to_quaternion()
    pb.keyframe_insert("rotation_quaternion", frame=frame)


def cyclic(objs):
    """くり返しの継ぎ目でも動きがなめらかになるように、F カーブを周期にする。"""
    for o in objs:
        ad = o.animation_data
        if not ad or not ad.action: continue
        for fc in _fcurves(ad.action):
            if not any(m.type == 'CYCLES' for m in fc.modifiers): fc.modifiers.new('CYCLES')
            for kp in fc.keyframe_points: kp.interpolation = 'BEZIER'; kp.handle_left_type = kp.handle_right_type = 'AUTO_CLAMPED'
            fc.update()


def _fcurves(action):
    if hasattr(action, "fcurves") and action.fcurves is not None:
        try:
            return list(action.fcurves)
        except Exception:
            pass
    out = []
    for layer in getattr(action, "layers", []):
        for strip in layer.strips:
            for bag in strip.channelbags:
                out += list(bag.fcurves)
    return out


def pointing(wrist, at, side, pron):
    """手首から at へ向けて持つ：f＝向ける向き、n＝手のひらを内側へ（pron 度だけ下へ返す）。"""
    w, a = Vector(wrist), Vector(at)
    f = (a - w).normalized()
    inward = Vector((1, 0, 0)) if side == "r" else Vector((-1, 0, 0))
    inward = (inward - f * inward.dot(f)).normalized()
    down = Vector((0, 0, -1)); down = (down - f * down.dot(f)).normalized()
    p = math.radians(pron)
    return f, inward * math.cos(p) + down * math.sin(p)


def bake(arm, name, f0, f1):
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = f0, f1
    for o in bpy.context.selected_objects: o.select_set(False)
    arm.select_set(True); bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.select_all(action='SELECT')
    tmp = arm.animation_data.action if arm.animation_data else None
    bpy.ops.nla.bake(frame_start=f0, frame_end=f1, only_selected=False, visual_keying=True, clear_constraints=True,
                     use_current_action=False, bake_types={'POSE'})
    bpy.ops.object.mode_set(mode='OBJECT')
    act = arm.animation_data.action
    act.name = name; act.use_fake_user = True
    if tmp is not None and tmp != act: bpy.data.actions.remove(tmp)
    for n in [o for o in bpy.data.objects if o.name.startswith("IK_")]:
        if n.animation_data and n.animation_data.action: bpy.data.actions.remove(n.animation_data.action)
        bpy.data.objects.remove(n, do_unlink=True)
    # 次の姿のために、骨の姿勢を休みに戻して、焼いた動きは NLA に置く
    arm.animation_data.action = None
    tr = arm.animation_data.nla_tracks.new(); tr.name = name
    tr.strips.new(name, f0, act); tr.mute = True
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix()
    return act


def reset_pose(arm):
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix()
        for c in list(pb.constraints): pb.constraints.remove(c)
    bpy.context.view_layer.update()


GRIP = {"index": (40, 55, 30), "middle": (72, 85, 45), "ring": (75, 85, 45), "pinky": (78, 85, 45)}


def anim_vr(arm):
    """表紙：Quest をかけて、右手のコントローラーで前の何かを指して動かし、左手も添える。6 秒でくり返す。"""
    reset_pose(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    for side in ("r", "l"):
        curl(arm, side, GRIP, hand_frame(arm, side))
    E = ik_setup(arm)
    L = 180
    # （こま、右手首、右で指す所、左手首、左で指す所、頭のうなずき・首振り）
    keys = [
        (0,   (-0.16, -0.46, 1.25), (-0.05, -1.6, 1.62), (0.20, -0.40, 1.17), (0.30, -1.4, 1.10), -7, 0),
        (45,  (-0.30, -0.42, 1.30), (-0.75, -1.4, 1.65), (0.17, -0.42, 1.21), (0.25, -1.4, 1.20), -5, -14),
        (90,  (-0.20, -0.40, 1.42), (-0.30, -1.3, 2.05), (0.12, -0.44, 1.29), (0.10, -1.4, 1.55), -13, -6),
        (135, (-0.05, -0.46, 1.27), (0.40, -1.5, 1.55), (0.22, -0.40, 1.15), (0.35, -1.4, 1.05), -6, 10),
        (180, (-0.16, -0.46, 1.25), (-0.05, -1.6, 1.62), (0.20, -0.40, 1.17), (0.30, -1.4, 1.10), -7, 0),
    ]
    for (fr, rw, ra, lw, la, nod, yaw) in keys:
        f, n = pointing(rw, ra, "r", 35); key_hand(E, "r", fr, rw, f, n)
        f, n = pointing(lw, la, "l", 45); key_hand(E, "l", fr, lw, f, n)
        key_bone(arm, "head", fr, x=nod * 0.6, y=yaw * 0.6)
        key_bone(arm, "neck_01", fr, x=nod * 0.4, y=yaw * 0.3)
        key_bone(arm, "spine_03", fr, y=yaw * 0.25, x=-2)
        key_bone(arm, "pelvis", fr, z=math.sin(fr / L * 2 * math.pi) * 1.5)
    bpy.ops.object.mode_set(mode='OBJECT')
    cyclic([arm] + [e["tgt"] for e in E.values()])
    return bake(arm, "vr", 0, L)


def place_prop_phone(arm, phone):
    """スマホを左手に持たせる：アプリと同じ位置と向き（手のひらは裏の左下、指は裏を斜めに通って右の縁に掛かる）。"""
    phone.parent = None
    P = HOLD["_phone_on_rest_hand"]
    dims = phone.dimensions
    # スマホの座標：画面は -Y、長い辺は大きい方の軸
    long_l = Vector((0, 0, 1)) if dims.z >= dims.x else Vector((1, 0, 0))
    screen_l = Vector((0, -1, 0))
    def basis(a, b):
        c = a.cross(b).normalized()
        return Matrix((a, b, c)).transposed()
    R = basis(Vector(P["up"]), Vector(P["screen"])) @ basis(long_l, screen_l).inverted()
    mid = sum((Vector(c) for c in phone.bound_box), Vector()) / 8
    S = Matrix.Diagonal(phone.scale).to_4x4()
    phone.matrix_world = Matrix.Translation(Vector(P["center"])) @ R.to_4x4() @ S @ Matrix.Translation(-mid)
    bpy.context.view_layer.update()
    attach(phone, arm, "hand_l")


def place_prop_bag(arm, bag, H):
    """紙袋の持ち手の上の端を、右のこぶしの中に。袋は指の向きへ下がる。"""
    bag.parent = None
    R = Matrix.Identity(3)
    # 袋の座標：持ち手の上が原点、袋は -Z へ下がる。下がる向きを f に、袋の幅を t に合わせる
    def basis(a, b):
        c = a.cross(b).normalized()
        return Matrix((a, b, c)).transposed()
    R = basis(-H["f"] * -1, H["t"]) @ basis(Vector((0, 0, -1)), Vector((1, 0, 0))).inverted()
    center = H["knuckle"] - H["f"] * 0.010 + H["n"] * 0.022
    bag.matrix_world = Matrix.Translation(center) @ R.to_4x4()
    bpy.context.view_layer.update()
    attach(bag, arm, "hand_r")


def anim_rain(arm):
    """3 枚目：左手のスマホを見て、右手に紙袋。息と重心の揺れだけ（4 秒でくり返す）。"""
    reset_pose(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    curl(arm, "r", {"index": (70, 85, 50), "middle": (75, 88, 50), "ring": (78, 88, 50), "pinky": (80, 88, 50)}, hand_frame(arm, "r"))
    # 左腕：アプリの形のまま（胸の動きに付いて動く）
    for n, q in app_hold(arm).items():
        pb = arm.pose.bones[n]; pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = q
        for fr in (0, 120): pb.keyframe_insert("rotation_quaternion", frame=fr)
    E = ik_setup(arm, ("r",))
    L = 120
    for fr in (0, 30, 60, 90, 120):
        ph = fr / L * 2 * math.pi
        br = math.sin(ph)
        rw = Vector((-0.235, 0.005, 0.86 + 0.004 * br))
        key_hand(E, "r", fr, rw, Vector((0.05, 0.0, -1)), Vector((1, 0, 0.1)))
        key_bone(arm, "head", fr, x=16 + 1.2 * br, y=3)
        key_bone(arm, "neck_01", fr, x=10)
        key_bone(arm, "spine_03", fr, x=2 + 0.8 * br)
        key_bone(arm, "spine_02", fr, x=0.5 * br)
        key_bone(arm, "pelvis", fr, z=1.2 * math.sin(ph))
    bpy.ops.object.mode_set(mode='OBJECT')
    cyclic([arm] + [e["tgt"] for e in E.values()])
    return bake(arm, "rain", 0, L)


# ---------------- 崩れ落ちる（3 枚目の段 1） ----------------
# 部品が壊れて落ちるのと同時に：驚いて少し見上げる → 両手を耳に当てて頭を抱える（スマホと紙袋はスライドの側で放り出す）
# → 膝から崩れ落ちる（つま先を立てて両膝を床に）→ 背を丸めて肩で息をする。
# 0〜2 秒（0〜60 こま）が崩れる動き、2〜5 秒（60〜150 こま）が息。スライドは 5 秒のあと 2〜5 秒をくり返す。
DESPAIR_FALL, DESPAIR_END = 60, 150
RAIN_FINGERS = {"r": {"index": (70, 85, 50), "middle": (75, 88, 50), "ring": (78, 88, 50), "pinky": (80, 88, 50)}}
HOLD_FINGERS = {"index": (10, 14, 8), "middle": (12, 16, 8), "ring": (16, 18, 10), "pinky": (20, 20, 10)}
FINGERS = [f"{n}_0{k}_{s}" for n in ("index", "middle", "ring", "pinky", "thumb") for k in (1, 2, 3) for s in ("l", "r")]


def _ease(x):
    x = min(1.0, max(0.0, x)); return x * x * (3 - 2 * x)


def _finger_quats(arm, sets):
    """指の曲げ（左右）を、骨の回転として先に求めておく（キーを打つ前に。打った後は姿勢が動きで上書きされるため）。"""
    for n in FINGERS: arm.pose.bones[n].matrix_basis = Matrix()
    bpy.context.view_layer.update()
    for side, angles in sets.items():
        curl(arm, side, angles, hand_frame(arm, side))
    out = {}
    for n in FINGERS:
        pb = arm.pose.bones[n]; pb.rotation_mode = 'QUATERNION'
        out[n] = pb.rotation_quaternion.copy()
        pb.matrix_basis = Matrix()
    return out


def _key_fingers(arm, frame, quats):
    for n, q in quats.items():
        pb = arm.pose.bones[n]; pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = q
        pb.keyframe_insert("rotation_quaternion", frame=frame)


def _key_pelvis(arm, frame, pos, pitch):
    """骨盤を世界の位置 pos（骨盤の付け根）に置き、前へ pitch 度倒す。"""
    pb = arm.pose.bones["pelvis"]
    pb.rotation_mode = 'QUATERNION'
    rest = arm.matrix_world @ arm.data.bones["pelvis"].matrix_local
    R = Matrix.Rotation(math.radians(pitch), 3, 'X') @ rest.to_3x3()
    pb.matrix = arm.matrix_world.inverted() @ (Matrix.Translation(Vector(pos)) @ R.to_4x4())
    pb.keyframe_insert("location", frame=frame)
    pb.keyframe_insert("rotation_quaternion", frame=frame)


def leg_ik_setup(arm):
    sc = bpy.context.scene
    L = {}
    for side, sx in (("r", -1), ("l", 1)):
        tgt = bpy.data.objects.new("IK_foot_" + side, None); sc.collection.objects.link(tgt)
        pole = bpy.data.objects.new("IK_knee_" + side, None); sc.collection.objects.link(pole)
        tgt.rotation_mode = 'QUATERNION'
        pole.location = (sx * 0.34, -1.2, 0.30)              # 膝は前へ（腰の幅に開く）
        cb = arm.pose.bones["calf_" + side]
        cb.rotation_mode = 'QUATERNION'
        cb.rotation_quaternion = Quaternion((1, 0, 0), math.radians(15))     # 膝を少し曲げておく（IK が曲げる向きの手がかり）
        ik = cb.constraints.new('IK'); ik.target = tgt; ik.pole_target = pole; ik.chain_count = 2; ik.pole_angle = math.radians(-90)
        fb = arm.pose.bones["foot_" + side]
        cr = fb.constraints.new('COPY_ROTATION'); cr.target = tgt
        rest = arm.matrix_world @ arm.data.bones["foot_" + side].matrix_local
        L[side] = {"tgt": tgt, "pole": pole, "ankle": rest.translation.copy(), "rot": rest.to_3x3()}
    return L


def _key_foot(L, side, frame, ankle, toe_down):
    e = L[side]
    e["tgt"].location = ankle
    e["tgt"].rotation_quaternion = (Matrix.Rotation(math.radians(toe_down), 3, 'X') @ e["rot"]).to_quaternion()
    e["tgt"].keyframe_insert("location", frame=frame)
    e["tgt"].keyframe_insert("rotation_quaternion", frame=frame)


def anim_despair(arm):
    reset_pose(arm)
    sc = bpy.context.scene
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    # 指：雨の姿（スマホ・紙袋）→ 頭を抱える手
    q_rain = _finger_quats(arm, RAIN_FINGERS)
    q_rain.update({n: q for n, q in app_hold(arm).items() if n in FINGERS})      # 左手はアプリの持ち方
    q_hold = _finger_quats(arm, {"l": HOLD_FINGERS, "r": HOLD_FINGERS})
    _key_fingers(arm, 0, q_rain)
    _key_fingers(arm, 6, q_rain)
    _key_fingers(arm, 16, q_hold)
    _key_fingers(arm, DESPAIR_END, q_hold)
    # 骨盤：立ったまま → 膝が抜ける → 両膝が床に（太ももはほぼ縦）→ 少し前へ倒れて落ち着く
    p0 = (arm.matrix_world @ arm.data.bones["pelvis"].matrix_local).translation.copy()
    pel = [(0, p0, 0), (10, p0 + Vector((0, 0.01, 0.01)), -2), (18, p0 + Vector((0, -0.04, -0.06)), 4),
           (28, Vector((0, -0.30, 0.66)), 8), (36, Vector((0, -0.42, 0.50)), 11), (44, Vector((0, -0.43, 0.49)), 12),
           (DESPAIR_FALL, Vector((0, -0.43, 0.495)), 10)]
    for fr, pos, pitch in pel: _key_pelvis(arm, fr, pos, pitch)
    # 背骨と頭（x が正で前へ曲がる・下を見る）
    torso = [(0, 0, 2, 10, 16), (8, 0, -2, 2, -12), (14, 2, 0, 0, -8), (30, 5, 6, 6, 10), (42, 7, 12, 9, 20), (DESPAIR_FALL, 6, 11, 9, 18)]
    for fr, s1, s3, nk, hd in torso:
        key_bone(arm, "spine_01", fr, x=s1); key_bone(arm, "spine_02", fr, x=s1 * 0.8)
        key_bone(arm, "spine_03", fr, x=s3); key_bone(arm, "neck_01", fr, x=nk); key_bone(arm, "head", fr, x=hd)
    # 息：肩で 3 回（2〜5 秒）。60 こまと 150 こまは同じ姿
    for k in range(1, 9):
        fr = DESPAIR_FALL + k * (DESPAIR_END - DESPAIR_FALL) // 8
        b = math.sin(2 * math.pi * 3 * (fr - DESPAIR_FALL) / (DESPAIR_END - DESPAIR_FALL))
        key_bone(arm, "spine_01", fr, x=6); key_bone(arm, "spine_02", fr, x=6 * 0.8)
        key_bone(arm, "spine_03", fr, x=11 - 2.5 * b); key_bone(arm, "neck_01", fr, x=9); key_bone(arm, "head", fr, x=18 + 1.5 * b)
    _key_pelvis(arm, DESPAIR_END, Vector((0, -0.43, 0.495)), 10)
    # 脚：足は元の場所のまま、膝が前へ落ちる。最後はつま先を立てて（足の甲は前、指は床）
    L = leg_ik_setup(arm)
    for side, sx in (("r", -1), ("l", 1)):
        a0 = L[side]["ankle"]
        _key_foot(L, side, 0, a0, 0)
        _key_foot(L, side, 14, a0, 0)
        _key_foot(L, side, 26, a0 + Vector((0, -0.04, 0.02)), 35)
        _key_foot(L, side, 36, Vector((sx * 0.155, -0.08, 0.150)), 78)
        _key_foot(L, side, DESPAIR_END, Vector((sx * 0.155, -0.08, 0.150)), 78)
    # 腕：雨の姿の手首から、耳の横へ（頭の骨に付いて動く位置を、こまごとに求めて打つ）
    E = ik_setup(arm)
    head_b = arm.data.bones["head"]
    A = app_hold_wrist(arm)
    rain_l = (A["wrist"], A["f"], A["n"])
    mid_l = (A["shoulder"] + A["wrist"]) / 2
    pole_l = mid_l + (A["elbow"] - mid_l).normalized() * 0.7 - bone_w(arm, "spine_03")      # 雨の姿のひじの向き
    rain_r = (Vector((-0.235, 0.005, 0.86)), Vector((0.05, 0.0, -1)), Vector((1, 0, 0.1)))
    rest_head = (arm.matrix_world @ head_b.matrix_local).to_3x3()
    for fr in list(range(0, DESPAIR_FALL + 1, 2)) + list(range(DESPAIR_FALL + 6, DESPAIR_END + 1, 6)):
        sc.frame_set(fr)
        Hm = arm.matrix_world @ arm.pose.bones["head"].matrix
        Hr = Hm.to_3x3().normalized()
        # 頭の骨の向き：x＝左、y＝上、z＝前（休みの姿勢の向きと同じ取り方）
        ax_x, ax_y, ax_z = Hr.col[0].normalized(), Hr.col[1].normalized(), Hr.col[2].normalized()
        ch = arm.matrix_world @ arm.pose.bones["spine_03"].matrix
        w = _ease((fr - 5) / 12.0)                             # 5〜17 こまで手が耳へ
        for side, sx in (("l", 1), ("r", -1)):
            ear_wrist = Hm.translation + ax_x * (sx * 0.100) + ax_y * (-0.050) + ax_z * (0.000)     # 手のひらが耳に当たる
            f_hold = (ax_y - ax_z * 0.35).normalized()
            n_hold = -ax_x * sx
            w0, f0, n0 = rain_l if side == "l" else rain_r
            wrist = w0.lerp(ear_wrist, w)
            # 途中は少し外へふくらませて、体に刺さらないように
            wrist = wrist + ax_x * (sx * 0.10 * math.sin(math.pi * w)) + ax_z * (0.08 * math.sin(math.pi * w))
            f = f0.normalized().lerp(f_hold, w).normalized()
            n = n0.normalized().lerp(n_hold, w).normalized()
            key_hand(E, side, fr, wrist, f, n)
            # ひじ：頭を抱えている間は横・前へ張る
            pole = ch.translation + (pole_l if side == "l" else Vector((sx * 0.34, 0.10, -0.70))).lerp(Vector((sx * 0.55, -0.45, 0.05)), w)
            E_pole = bpy.data.objects["IK_pole_" + side]
            E_pole.location = pole; E_pole.keyframe_insert("location", frame=fr)
    bpy.ops.object.mode_set(mode='OBJECT')
    return bake(arm, "despair", 0, DESPAIR_END)


# ---------------- 社会的意義の 2 枚（組み立てる人・作業する技術者） ----------------
# 位置はどれも、身長 1.75 m の人の値。ほかの身長の人は s（身長 ÷ 1.75）を掛けて使う。
ASSEMBLE_LEN = 240            # 8 秒でくり返す
ASSEMBLE_PLACE = [32, 62, 92, 122]          # 部品を置くこま（スライドの側で、この時刻に部品が付く）
ASSEMBLE_TURN = (135, 175, 215)             # 両手で持って回す（0° → 60° → 0°）


def _v(t, s):
    return Vector(t) * s


def anim_assemble(arm, s=1.0, name="assemble"):
    """Quest をかけて、右手で横の部品を取っては目の前の試作品に付ける（4 回）。そのあと両手で持って回して眺める。"""
    reset_pose(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    for side in ("r", "l"):
        curl(arm, side, GRIP, hand_frame(arm, side))
    E = ik_setup(arm)
    for side, sx in (("r", -1), ("l", 1)):
        bpy.data.objects["IK_pole_" + side].location = _v((sx * 0.40, 0.15, 0.80), s)
    M = _v((0.0, -0.42, 1.12), s)                 # 試作品の中心
    TRAY = _v((-0.40, -0.34, 1.24), s)            # 部品を取る所（右前）
    offs = [(-0.06, 0.0, 0.04), (0.05, 0.0, 0.03), (0.0, 0.04, -0.02), (0.0, -0.04, 0.05)]
    L_HOLD = _v((0.17, -0.36, 1.08), s)

    def key_r(fr, w, at, pron=35):
        f, n = pointing(w, at, "r", pron); key_hand(E, "r", fr, w, f, n)

    def key_l(fr, w, at, pron=40):
        f, n = pointing(w, at, "l", pron); key_hand(E, "l", fr, w, f, n)

    # 右手：置く → 取りに行く → 置く（4 回）
    key_r(0, M + _v((-0.10, 0.05, 0.02), s), M + _v((0, -0.3, 0), s))
    for k, c in enumerate([6, 36, 66, 96]):
        o = _v(offs[k], s)
        key_r(c + 12, TRAY, TRAY + _v((-0.2, -0.4, 0.05), s))
        key_r(c + 26, M + o + _v((-0.06, 0.06, 0.0), s), M + o)
    # 左手：試作品の左を支える（少し揺れる）
    for fr in (0, 40, 80, 120):
        key_l(fr, L_HOLD + _v((0, 0, 0.01 * math.sin(fr / 20)), s), M)
    # 両手で持って回す：手は試作品の両側を、中心のまわりに回る
    for fr, ang in ((135, 0), (155, 35), (175, 60), (195, 35), (215, 0)):
        a = math.radians(ang)
        for side, sx in (("r", -1), ("l", 1)):
            r = Vector((sx * 0.15 * math.cos(a), sx * 0.15 * math.sin(a), 0)) * s
            w = M + Vector((r.x, r.y, 0)) + _v((0, 0.07, -0.02), s)
            (key_r if side == "r" else key_l)(fr, w, M)
    # 元へ
    key_r(ASSEMBLE_LEN, M + _v((-0.10, 0.05, 0.02), s), M + _v((0, -0.3, 0), s))
    key_l(ASSEMBLE_LEN, L_HOLD, M)
    # 頭：試作品を見る。部品を取りに行くときは右を見る。回すときは少しのぞき込む
    heads = [(0, 18, 0)]
    for c in (6, 36, 66, 96):
        heads += [(c + 10, 12, -16), (c + 24, 20, -2)]
    heads += [(135, 18, 0), (175, 22, 8), (215, 18, 0), (ASSEMBLE_LEN, 18, 0)]
    for fr, nod, yaw in heads:
        key_bone(arm, "head", fr, x=nod * 0.6, y=yaw * 0.6)
        key_bone(arm, "neck_01", fr, x=nod * 0.4, y=yaw * 0.3)
        key_bone(arm, "spine_03", fr, y=yaw * 0.2, x=2)
    bpy.ops.object.mode_set(mode='OBJECT')
    cyclic([arm] + [e["tgt"] for e in E.values()])
    return bake(arm, name, 0, ASSEMBLE_LEN)


PUSH_LEN = 120


def anim_push(arm, s=1.0):
    """組み上がった試作品を、両手で前へそっと押し出す。そのあと手を下ろし、左（技術者の方）を見送る。2 秒のあとは息だけ（2〜4 秒をくり返す）。"""
    reset_pose(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    for side in ("r", "l"):
        curl(arm, side, GRIP, hand_frame(arm, side))
    E = ik_setup(arm)
    for side, sx in (("r", -1), ("l", 1)):
        bpy.data.objects["IK_pole_" + side].location = _v((sx * 0.40, 0.15, 0.80), s)
    M = _v((0.0, -0.42, 1.12), s)
    for fr, reach, low in ((0, 0.0, 0.0), (10, 0.10, 0.0), (20, 0.22, 0.0), (40, 0.12, 0.10), (60, 0.0, 0.16), (PUSH_LEN, 0.0, 0.16)):
        for side, sx in (("r", -1), ("l", 1)):
            w = M + _v((sx * 0.15, 0.07 - reach, -0.02 - low), s)
            if low > 0.05: w = w + _v((sx * 0.05, 0.12, 0), s)
            at = w + _v((0, -0.6, 0.05 - low * 2), s)
            f, n = pointing(w, at, side, 35 if side == "r" else 40)
            key_hand(E, side, fr, w, f, n)
    for k in range(0, 5):
        fr = 60 + k * 15
        b = math.sin(2 * math.pi * (fr - 60) / 60)
        key_bone(arm, "spine_03", fr, x=1 + 1.2 * b)
        key_bone(arm, "head", fr, x=4 + 1.0 * b, y=16)
        key_bone(arm, "neck_01", fr, x=2, y=10)
    for fr, nod, yaw in ((0, 18, 0), (14, 14, 0), (34, 6, 10), (50, 4, 16)):
        key_bone(arm, "head", fr, x=nod * 0.6, y=yaw)
        key_bone(arm, "neck_01", fr, x=nod * 0.4, y=yaw * 0.6)
        key_bone(arm, "spine_03", fr, x=2)
    bpy.ops.object.mode_set(mode='OBJECT')
    return bake(arm, "push", 0, PUSH_LEN)


# ---- 技術者：机に向かって座る（白衣）----
DESK = {
    "seat": (0.0, 0.06, 0.47), "top": 0.74, "front": -0.25, "back": -0.95, "half": 0.80,
    "keyboard": (0.0, -0.43, 0.752), "mouse": (-0.33, -0.43, 0.752),
    "monitor": (0.0, -0.83, 1.10), "stand": (-0.50, -0.62, 0.74), "board": (0.20, -0.50, 0.745),
    "ring": (-0.52, -0.40, 0.742),
}
WORK_LEN = 300
WORK_IRON = (140, 265)        # はんだごてを持っている間（こま）
RECEIVE_LEN = 180
RECEIVE_HOLD = (46, 108)      # 試作品を持っている間（こま）


def _seated_body(arm, fr, lean=8, nod=10, yaw=0, br=0.0):
    _key_pelvis(arm, fr, Vector((0.0, 0.07, 0.535)), -6 + lean * 0.3)
    key_bone(arm, "spine_01", fr, x=lean * 0.4); key_bone(arm, "spine_02", fr, x=lean * 0.3)
    key_bone(arm, "spine_03", fr, x=lean * 0.4 + br, y=yaw * 0.25)
    key_bone(arm, "neck_01", fr, x=nod * 0.4, y=yaw * 0.35)
    key_bone(arm, "head", fr, x=nod * 0.6, y=yaw * 0.6)


def _seated_legs(arm):
    L = leg_ik_setup(arm)
    for side, sx in (("r", -1), ("l", 1)):
        L[side]["pole"].location = (sx * 0.26, -1.4, 0.55)
        _key_foot(L, side, 0, Vector((sx * 0.15, -0.46, 0.088)), 0)
    return L


def _typing(E, fr, phase=0.0):
    """キーボードを打つ手（両手。少しずつ上下させる）。"""
    kb = Vector(DESK["keyboard"])
    for side, sx in (("r", -1), ("l", 1)):
        bob = 0.008 * math.sin(phase + (0 if side == "r" else 1.7))
        w = kb + Vector((sx * 0.13, 0.11, 0.035 + bob))
        f = Vector((-sx * 0.12, -1.0, -0.12)); n = Vector((sx * 0.25, 0, -1))
        key_hand(E, side, fr, w, f, n)


def anim_work(arm):
    """白衣で机に向かい、キーボードを打つ。途中で右手ではんだごてを取り、左の基板に当てて、また戻して打つ（10 秒でくり返す）。"""
    reset_pose(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    q_type = _finger_quats(arm, {"l": TYPE_FINGERS, "r": TYPE_FINGERS})
    q_iron = _finger_quats(arm, {"l": TYPE_FINGERS, "r": PEN_FINGERS})
    for fr in (0, 128, 140, 262, 276, WORK_LEN): _key_fingers(arm, fr, q_iron if 135 <= fr <= 266 else q_type)
    _seated_legs(arm)
    E = ik_setup(arm)
    for side, sx in (("r", -1), ("l", 1)):
        bpy.data.objects["IK_pole_" + side].location = (sx * 0.55, 0.30, 0.60)
    # 打つ（0〜110、290〜300）
    for fr in range(0, 111, 10): _typing(E, fr, fr * 0.7)
    stand, board = Vector(DESK["stand"]), Vector(DESK["board"])
    grip_w = stand + Vector((0.02, 0.06, 0.14))          # はんだごての柄をつかむ手首
    # 右手：はんだごてを取りに行く → 基板へ → 当てる → 戻す → キーボードへ
    seq_r = [(125, grip_w + Vector((0, 0.05, 0.06)), Vector((-0.3, -1, -0.4)), Vector((1, 0, -0.6))),
             (140, grip_w, Vector((-0.2, -1, -0.5)), Vector((1, 0, -0.4))),
             (160, board + Vector((-0.10, 0.10, 0.16)), Vector((0.5, -1, -0.7)), Vector((1, -0.2, -0.3))),
             (175, board + Vector((-0.08, 0.09, 0.12)), Vector((0.5, -1, -0.8)), Vector((1, -0.2, -0.3))),
             (205, board + Vector((-0.07, 0.08, 0.11)), Vector((0.5, -1, -0.8)), Vector((1, -0.2, -0.3))),
             (235, board + Vector((-0.08, 0.09, 0.12)), Vector((0.5, -1, -0.8)), Vector((1, -0.2, -0.3))),
             (252, grip_w + Vector((0, 0.04, 0.05)), Vector((-0.2, -1, -0.5)), Vector((1, 0, -0.4))),
             (265, grip_w, Vector((-0.2, -1, -0.5)), Vector((1, 0, -0.4))),
             (280, grip_w + Vector((0.08, 0.10, 0.08)), Vector((-0.3, -1, -0.3)), Vector((1, 0, -0.8)))]
    for fr, w, f, n in seq_r: key_hand(E, "r", fr, w, f, n)
    # 左手：はんだ付けの間は基板の横を押さえる
    kb = Vector(DESK["keyboard"])
    for fr in (110, 120, 268, 285):
        w = kb + Vector((0.13, 0.11, 0.035)); key_hand(E, "l", fr, w, Vector((-0.12, -1, -0.12)), Vector((0.25, 0, -1)))
    for fr in (150, 250):
        w = board + Vector((0.10, 0.08, 0.04)); key_hand(E, "l", fr, w, Vector((-0.4, -1, -0.3)), Vector((-0.2, 0, -1)))
    for fr in (290, WORK_LEN): _typing(E, fr, fr * 0.7)
    # 体と頭：打つ間はモニター、はんだごてのときは手元をのぞき込む
    for fr, lean, nod, yaw in ((0, 8, 8, 0), (60, 8, 9, 2), (110, 8, 8, 0), (130, 10, 14, -22), (150, 14, 26, 4),
                               (205, 18, 32, 8), (240, 16, 28, 4), (258, 10, 14, -20), (280, 8, 9, 0), (WORK_LEN, 8, 8, 0)):
        _seated_body(arm, fr, lean, nod, yaw)
    bpy.ops.object.mode_set(mode='OBJECT')
    cyclic([arm] + [o for o in bpy.data.objects if o.name.startswith("IK_")])
    return bake(arm, "work", 0, WORK_LEN)


def anim_receive(arm):
    """机の右の輪に届いた試作品を、両手で取って持ち上げ、回して見てから戻し、キーボードに戻る（6 秒）。"""
    reset_pose(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    q_type = _finger_quats(arm, {"l": TYPE_FINGERS, "r": TYPE_FINGERS})
    q_hold = _finger_quats(arm, {"l": HOLD_FINGERS, "r": HOLD_FINGERS})
    for fr in (0, 30): _key_fingers(arm, fr, q_type)
    for fr in (44, 112): _key_fingers(arm, fr, q_hold)
    for fr in (126, RECEIVE_LEN): _key_fingers(arm, fr, q_type)
    _seated_legs(arm)
    E = ik_setup(arm)
    for side, sx in (("r", -1), ("l", 1)):
        bpy.data.objects["IK_pole_" + side].location = (sx * 0.55, 0.30, 0.60)
    for fr in (0, 18): _typing(E, fr, fr * 0.7)
    ring = Vector(DESK["ring"])
    C = Vector((-0.14, -0.40, 1.02))       # 持ち上げて見る所（胸の前）
    def hold(fr, c, ang):
        a = math.radians(ang)
        for side, sx in (("r", -1), ("l", 1)):
            r = Vector((sx * 0.10 * math.cos(a), sx * 0.10 * math.sin(a), 0))
            w = c + r + Vector((0, 0.05, -0.03))
            f = (c - w).normalized() + Vector((0, -0.6, 0.2)); n = (c - w).normalized()
            key_hand(E, side, fr, w, f, n)
    hold(36, ring + Vector((0, 0.02, 0.10)), 0)
    hold(46, ring + Vector((0, 0.02, 0.06)), 0)
    hold(66, C, 0); hold(82, C, 40); hold(96, C, -20); hold(104, C, 0)
    hold(108, ring + Vector((0, 0.02, 0.06)), 0)
    hold(116, ring + Vector((0, 0.04, 0.12)), 0)
    for fr in (140, 160, RECEIVE_LEN): _typing(E, fr, fr * 0.7)
    for fr, lean, nod, yaw in ((0, 8, 8, 0), (16, 8, 14, -26), (40, 12, 24, -30), (66, 6, 6, -10), (82, 6, 4, -6),
                               (100, 6, 6, -10), (112, 10, 22, -28), (140, 8, 9, 0), (RECEIVE_LEN, 8, 8, 0)):
        _seated_body(arm, fr, lean, nod, yaw)
    bpy.ops.object.mode_set(mode='OBJECT')
    return bake(arm, "receive", 0, RECEIVE_LEN)


TYPE_FINGERS = {"index": (22, 30, 15), "middle": (24, 30, 15), "ring": (26, 30, 15), "pinky": (28, 30, 15)}
PEN_FINGERS = {"index": (35, 30, 20), "middle": (60, 70, 40), "ring": (70, 80, 45), "pinky": (75, 80, 45)}


def make_labcoat(arm, meshes):
    """白衣：いつもの人のシャツを少し外へふくらませた上半分に、腰からひざまでのすそ（筒）を足す。骨の重みはシャツと服から写す。"""
    import bmesh as _bm
    suit = next(m for m in meshes if m.name.startswith("male_casualsuit01"))
    coat = suit.copy(); coat.data = suit.data.copy(); coat.name = "LabCoat"
    bpy.context.scene.collection.objects.link(coat)
    bm = _bm.new(); bm.from_mesh(coat.data)
    mw = coat.matrix_world
    kill = [f for f in bm.faces if (mw @ f.calc_center_median()).z < 1.00]
    _bm.ops.delete(bm, geom=kill, context='FACES')
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * 0.013
    bm.to_mesh(coat.data); bm.free()
    coat.data.materials.clear()
    m = bpy.data.materials.new("LabCoat"); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs["Base Color"].default_value = (0.90, 0.91, 0.92, 1); b.inputs["Roughness"].default_value = 0.78
    coat.data.materials.append(m)
    # すそ：腰の高さでの胴の輪郭から、ひざ上まで少し広がる筒
    pts = [suit.matrix_world @ v.co for v in suit.data.vertices]
    band = [p for p in pts if abs(p.z - 1.02) < 0.02]
    xs = [p.x for p in band]; ys = [p.y for p in band]
    cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
    a0, b0 = (max(xs) - min(xs)) / 2 + 0.018, (max(ys) - min(ys)) / 2 + 0.020
    me = bpy.data.meshes.new("LabCoatSkirt"); bm = _bm.new(); segs = 48; rings = []
    for k, (z, da, db) in enumerate(((1.06, 0.0, 0.0), (0.96, 0.012, 0.012), (0.84, 0.03, 0.03), (0.70, 0.05, 0.05), (0.56, 0.07, 0.065))):
        ring = []
        for i in range(segs):
            t = 2 * math.pi * i / segs
            x, y = qg.superellipse(a0 + da, b0 + db, 2.3, t)
            ring.append(bm.verts.new((cx + x, cy + y, z)))
        rings.append(ring)
    for r in range(len(rings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((rings[r][i], rings[r][j], rings[r + 1][j], rings[r + 1][i]))
    _bm.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    skirt = bpy.data.objects.new("LabCoatSkirt", me); bpy.context.scene.collection.objects.link(skirt)
    me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    for g in suit.vertex_groups: skirt.vertex_groups.new(name=g.name)
    dt = skirt.modifiers.new("w", 'DATA_TRANSFER'); dt.object = suit
    dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}; dt.vert_mapping = 'POLYINTERP_NEAREST'
    dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
    with bpy.context.temp_override(object=skirt, active_object=skirt, selected_objects=[skirt]):
        bpy.ops.object.modifier_apply(modifier=dt.name)
    # 上半分とすそを 1 つにまとめ、骨で動かす
    for o in bpy.context.selected_objects: o.select_set(False)
    coat.select_set(True); skirt.select_set(True); bpy.context.view_layer.objects.active = coat
    bpy.ops.object.join()
    coat = bpy.context.object
    for md in list(coat.modifiers):
        if md.type != 'ARMATURE': coat.modifiers.remove(md)
    if not any(md.type == 'ARMATURE' for md in coat.modifiers):
        md = coat.modifiers.new("Armature", 'ARMATURE'); md.object = arm
    coat.parent = arm
    return coat


# ---------------- ブレイクダンス（最後のスライド） ----------------
# 約 12.7 秒でくり返す：トップロック（立って足を交差させるステップ、腕を拍に合わせて振る）→ ドロップ（床へ沈む）
# → フットワーク（床に手をついて、片足ずつ横・前へ蹴り出す）→ ヘッドスピン（逆立ちで脚を V に開き、頭を軸に 2 秒で 3 回）
# → フリーズ（片膝をついて片手で上を指し、ぴたっと止まる）→ 立ち上がる。
# キレを出すため、決めの形（拍）でほんの少し止めてから、次の形へ速く移る。
BREAK_LEN = 380
FIST = {"index": (75, 95, 60), "middle": (80, 98, 60), "ring": (84, 98, 60), "pinky": (88, 98, 60)}
FLAT = {"index": (4, 4, 2), "middle": (4, 4, 2), "ring": (5, 4, 2), "pinky": (6, 4, 2)}


def _key_pelvis3(arm, fr, pos, pitch=0.0, yaw=0.0, roll=0.0):
    pb = arm.pose.bones["pelvis"]
    pb.rotation_mode = 'QUATERNION'
    rest = arm.matrix_world @ arm.data.bones["pelvis"].matrix_local
    R = Matrix.Rotation(math.radians(yaw), 3, 'Z') @ Matrix.Rotation(math.radians(pitch), 3, 'X') @ Matrix.Rotation(math.radians(roll), 3, 'Y') @ rest.to_3x3()
    pb.matrix = arm.matrix_world.inverted() @ (Matrix.Translation(Vector(pos)) @ R.to_4x4())
    pb.keyframe_insert("location", frame=fr)
    pb.keyframe_insert("rotation_quaternion", frame=fr)


def _quat_continuity(action, path):
    """向きのキーの符号をそろえる（回り続けるとき、隣のキーと逆の符号だと遠回りに回ってしまうため）。"""
    fcs = sorted([fc for fc in _fcurves(action) if fc.data_path == path], key=lambda f: f.array_index)
    if len(fcs) != 4: return
    prev = None
    for k in range(len(fcs[0].keyframe_points)):
        q = [fc.keyframe_points[k].co[1] for fc in fcs]
        if prev and sum(x * y for x, y in zip(q, prev)) < 0:
            q = [-v for v in q]
            for fc, v in zip(fcs, q):
                kp = fc.keyframe_points[k]; d = v - kp.co[1]
                kp.co[1] = v; kp.handle_left[1] += d; kp.handle_right[1] += d
        prev = q
    for fc in fcs: fc.update()


def anim_breakdance(arm):
    reset_pose(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    q_fist = _finger_quats(arm, {"l": FIST, "r": FIST})
    q_flat = _finger_quats(arm, {"l": FLAT, "r": FLAT})
    for fr in (0, 96): _key_fingers(arm, fr, q_fist)
    for fr in (104, 284): _key_fingers(arm, fr, q_flat)
    for fr in (292, BREAK_LEN): _key_fingers(arm, fr, q_fist)
    L = leg_ik_setup(arm)
    E = ik_setup(arm)
    A = {"l": L["l"]["ankle"], "r": L["r"]["ankle"]}
    V = Vector

    def feet(fr, l, r, tl=0.0, tr=0.0):
        _key_foot(L, "l", fr, V(l), tl); _key_foot(L, "r", fr, V(r), tr)

    def hand(fr, side, w, f, n):
        key_hand(E, side, fr, V(w), V(f), V(n))

    def body(fr, s1=0.0, s3=0.0, sz=0.0, sy=0.0, nod=0.0, hy=0.0, hz=0.0):
        key_bone(arm, "spine_01", fr, x=s1, z=sz * 0.5, y=sy * 0.3); key_bone(arm, "spine_02", fr, x=s1 * 0.7, z=sz * 0.5, y=sy * 0.3)
        key_bone(arm, "spine_03", fr, x=s3, z=sz, y=sy * 0.4)
        key_bone(arm, "neck_01", fr, x=nod * 0.4, y=hy * 0.4, z=hz * 0.4); key_bone(arm, "head", fr, x=nod * 0.6, y=hy * 0.6, z=hz * 0.6)

    al, ar = tuple(A["l"]), tuple(A["r"])
    # 構え（拍ごとに少し沈む）。こぶしは胸の前
    def guard(fr, down=0.03, yaw=0.0):
        _key_pelvis3(arm, fr, (0, 0.0, 0.905 - down), pitch=-4, yaw=yaw)
        hand(fr, "l", (0.20, -0.24, 1.18), (-0.3, -1, 0.6), (-1, 0, 0.2)); hand(fr, "r", (-0.20, -0.24, 1.18), (0.3, -1, 0.6), (1, 0, 0.2))
        body(fr, s1=-3, s3=4, nod=6)

    # ---- トップロック：0〜90 ----
    guard(0); feet(0, al, ar)
    # 右足を左前へ交差（15）。腰は左へ、右腕は胸の前を横切り、左腕は横へ開く
    feet(8, al, (-0.10, -0.18, 0.20)); _key_pelvis3(arm, 8, (0, -0.04, 0.89), pitch=-6, yaw=10)
    for fr in (15, 19):
        feet(fr, al, (0.03, -0.33, 0.088)); _key_pelvis3(arm, fr, (0.0, -0.10, 0.86), pitch=-8, yaw=22)
        hand(fr, "r", (0.08, -0.32, 1.26), (1, -0.4, 0.2), (0, 1, 0.3)); hand(fr, "l", (0.52, -0.06, 1.10), (1, -0.2, -0.4), (0, -1, 0))
        body(fr, s1=-6, s3=8, sy=10, nod=10, hy=14)
    feet(24, al, (-0.10, -0.15, 0.18))
    guard(30); feet(30, al, ar)
    # 左足を右前へ交差（45）
    feet(38, (0.10, -0.18, 0.20), ar); _key_pelvis3(arm, 38, (0, -0.04, 0.89), pitch=-6, yaw=-10)
    for fr in (45, 49):
        feet(fr, (-0.03, -0.33, 0.088), ar); _key_pelvis3(arm, fr, (0.0, -0.10, 0.86), pitch=-8, yaw=-22)
        hand(fr, "l", (-0.08, -0.32, 1.26), (-1, -0.4, 0.2), (0, 1, 0.3)); hand(fr, "r", (-0.52, -0.06, 1.10), (-1, -0.2, -0.4), (0, -1, 0))
        body(fr, s1=-6, s3=8, sy=-10, nod=10, hy=-14)
    feet(54, (0.10, -0.15, 0.18), ar)
    guard(60); feet(60, al, ar)
    # 右足を前へ蹴る（72）。両こぶしを肩の高さで突き出す
    feet(66, al, (-0.16, -0.25, 0.25)); _key_pelvis3(arm, 66, (0, 0.02, 0.88), pitch=-10, yaw=-8)
    for fr in (72, 76):
        feet(fr, al, (-0.17, -0.55, 0.42), 0, -40); _key_pelvis3(arm, fr, (0, 0.08, 0.86), pitch=-14, yaw=-12)
        hand(fr, "l", (0.16, -0.48, 1.30), (0, -1, 0.1), (-0.6, 0, -0.8)); hand(fr, "r", (-0.30, -0.10, 1.05), (-0.5, 0.5, -0.6), (0.6, 0, -0.3))
        body(fr, s1=-10, s3=-6, nod=-6, hy=-8)
    guard(86, 0.05); feet(86, al, ar)
    # ---- ドロップ：90〜108。床へ沈んで右手をつく ----
    _key_pelvis3(arm, 96, (0, -0.02, 0.60), pitch=22, yaw=0)
    feet(96, (0.24, -0.06, 0.09), (-0.24, -0.06, 0.09), 25, 25)
    hand(96, "r", (-0.30, -0.40, 0.40), (0, -0.6, -1), (0, 0, -1)); hand(96, "l", (0.30, -0.40, 0.55), (0, -1, -0.5), (0, 0.2, -1))
    body(96, s1=14, s3=18, nod=8)
    # ---- フットワーク：108〜200。床に手をついて、片足ずつ蹴り出す ----
    def squat(fr, plant="r", yaw=0.0):
        sx = -1 if plant == "r" else 1
        _key_pelvis3(arm, fr, (sx * 0.06, 0.04, 0.40), pitch=30, yaw=yaw, roll=sx * 18)
        feet(fr, (0.20, 0.02, 0.10), (-0.20, 0.02, 0.10), 45, 45)
        hand(fr, plant, (sx * 0.40, -0.20, 0.08), (sx * 0.3, -1, 0), (0, 0, -1))
        other = "l" if plant == "r" else "r"
        hand(fr, other, (-sx * 0.30, -0.38, 0.42), (0, -1, -0.3), (0, 0, -1))
        body(fr, s1=18, s3=16, sz=sx * 14, nod=4, hz=sx * 6)
    def kick(fr, side, to, yaw=0.0):
        sx = 1 if side == "l" else -1                     # 蹴る足の側
        plant = "r" if side == "l" else "l"               # 反対の手をつく
        px = -sx * 0.10
        _key_pelvis3(arm, fr, (px, 0.06, 0.34), pitch=26, yaw=yaw, roll=-sx * 24)
        stay = (-sx * 0.16, 0.06, 0.10)
        if side == "l": feet(fr, to, stay, -20, 50)
        else: feet(fr, stay, to, 50, -20)
        hand(fr, plant, (-sx * 0.44, -0.12, 0.08), (-sx * 0.3, -1, 0), (0, 0, -1))
        free = "l" if plant == "r" else "r"
        hand(fr, free, (sx * 0.38, -0.20, 0.80), (sx * 1, -0.3, 0.4), (0, -1, 0))
        body(fr, s1=16, s3=12, sz=-sx * 18, nod=-4, hy=sx * 10, hz=-sx * 8)
    squat(108, "r")
    for fr in (120, 125): kick(fr, "l", (0.82, -0.05, 0.10))
    squat(133, "l")
    for fr in (145, 150): kick(fr, "r", (-0.82, -0.05, 0.10))
    squat(158, "r", yaw=15)
    for fr in (170, 175): kick(fr, "l", (0.58, -0.62, 0.10), yaw=25)
    squat(183, "l", yaw=-15)
    for fr in (195, 200): kick(fr, "r", (-0.58, -0.62, 0.10), yaw=-25)
    # ---- ヘッドスピン：205〜288。両手と頭を床について逆立ちになり、脚を V に開いて、頭を軸に 2 秒で 3 回まわる ----
    P0 = (arm.matrix_world @ arm.data.bones["pelvis"].matrix_local).translation.copy()
    K0 = Vector((0.0, -0.03, 1.76))                     # 頭のてっぺん（休みの姿勢）
    C = Vector((0.0, -0.12, 0.0))                       # まわる軸（頭をつく所）
    poles = {s_: bpy.data.objects["IK_pole_" + s_] for s_ in ("l", "r")}
    for fr in (0, 204, 290, BREAK_LEN):                 # ヘッドスピンの外では、ひじ・膝の向きの目印は元の場所
        for s_, sx_ in (("l", 1), ("r", -1)):
            poles[s_].location = (sx_ * 0.34, 0.10, 0.70); poles[s_].keyframe_insert("location", frame=fr)
            L[s_]["pole"].location = (sx_ * 0.34, -1.2, 0.30); L[s_]["pole"].keyframe_insert("location", frame=fr)
    # 入り：両手を前につき、頭を下ろして腰を持ち上げる
    _key_pelvis3(arm, 210, (0, -0.02, 0.50), pitch=62)
    feet(210, (0.20, 0.08, 0.10), (-0.20, 0.08, 0.10), 50, 50)
    hand(210, "l", (0.24, -0.36, 0.08), (0.1, -1, 0), (0, 0, -1)); hand(210, "r", (-0.24, -0.36, 0.08), (-0.1, -1, 0), (0, 0, -1))
    body(210, s1=20, s3=24, nod=30)
    def inverted(fr, spin, spread, tuck=0.0, arms_out=1.0):
        R = Matrix.Rotation(math.radians(spin), 3, 'Z') @ Matrix.Rotation(math.radians(180 - tuck), 3, 'X')
        P = C - R @ (K0 - P0)
        pb = arm.pose.bones["pelvis"]
        rest = arm.matrix_world @ arm.data.bones["pelvis"].matrix_local
        pb.matrix = arm.matrix_world.inverted() @ (Matrix.Translation(P) @ (R @ rest.to_3x3()).to_4x4())
        pb.keyframe_insert("location", frame=fr); pb.keyframe_insert("rotation_quaternion", frame=fr)
        body(fr)
        a = math.radians(spread)
        for s_, sx_ in (("l", 1), ("r", -1)):
            ankle = P + R @ Vector((sx_ * (0.19 + 0.84 * math.sin(a)), -0.01, -0.84 * math.cos(a) * (1 - 0.45 * tuck / 90)))
            e = L[s_]
            e["tgt"].location = ankle
            q = (R @ e["rot"]).to_quaternion()
            prev = e.get("q")
            if prev is not None and q.dot(prev) < 0: q.negate()
            e["q"] = q
            e["tgt"].rotation_quaternion = q
            e["tgt"].keyframe_insert("location", frame=fr); e["tgt"].keyframe_insert("rotation_quaternion", frame=fr)
            # 腕は横へ開く（手のひらは下＝床の反対）
            w = P + R @ Vector((sx_ * (0.19 + 0.50 * arms_out), -0.02, 0.44 - 0.30 * (1 - arms_out)))
            key_hand(E, s_, fr, w, R @ Vector((sx_, 0, -0.2 * (1 - arms_out))), R @ Vector((0, 0, -1)))
            poles[s_].location = P + R @ Vector((sx_ * 0.4, 0.3, 0.3)); poles[s_].keyframe_insert("location", frame=fr)
            L[s_]["pole"].location = P + R @ Vector((sx_ * 0.25, -0.6, -0.4)); L[s_]["pole"].keyframe_insert("location", frame=fr)
    inverted(218, 0, 8, tuck=25, arms_out=0.2)          # 頭をついて、腰を頭の上へ持ち上げる
    inverted(224, 15, 25, tuck=10, arms_out=0.7)
    for k, fr in enumerate(range(226, 285, 2)):          # 2 秒で 3 回（1 こま 18°）
        inverted(fr, 15 + (fr - 224) * 18, 32, arms_out=1.0)
    inverted(286, 15 + 62 * 18, 20, tuck=25, arms_out=0.6)
    # ---- フリーズ：292〜332。右膝をつき、右手で上を指し、左腕は胸の前。ぴたっと止まる ----
    for fr in (292, 332):
        _key_pelvis3(arm, fr, (0.02, 0.06, 0.56), pitch=-4, yaw=-16)
        feet(fr, (0.20, -0.36, 0.088), (-0.14, 0.40, 0.13), 0, 80)
        hand(fr, "r", (-0.36, -0.22, 1.42), (-0.4, -0.3, 1), (1, 0, 0)); hand(fr, "l", (-0.06, -0.22, 0.98), (-1, -0.2, 0.3), (0, 1, 0))
        body(fr, s1=-2, s3=-4, sz=6, sy=-12, nod=-12, hy=-22, hz=14)
    # ---- 立ち上がる：332〜380 ----
    _key_pelvis3(arm, 347, (0, 0.0, 0.70), pitch=12, yaw=-6)
    feet(347, (0.22, -0.10, 0.09), (-0.22, 0.05, 0.10), 0, 20)
    hand(347, "l", (0.22, -0.30, 1.00), (-0.3, -1, 0.3), (-1, 0, 0.2)); hand(347, "r", (-0.22, -0.30, 1.00), (0.3, -1, 0.3), (1, 0, 0.2))
    body(347, s1=6, s3=8, nod=8)
    guard(364, 0.04); feet(364, al, ar)
    guard(BREAK_LEN); feet(BREAK_LEN, al, ar)
    bpy.ops.object.mode_set(mode='OBJECT')
    cyclic([arm] + [o for o in bpy.data.objects if o.name.startswith("IK_")])
    _quat_continuity(arm.animation_data.action, 'pose.bones["pelvis"].rotation_quaternion')
    return bake(arm, "dance", 0, BREAK_LEN)

# ---------------- 素材と書き出し ----------------
CUTOUT = ("eyebrow", "eyelash", "short0", "ponytail", "bob0", "long0", "hair")   # 透明度で切り抜く画像（髪・眉・まつげ）


def fix_materials(meshes):
    """肌・服・靴は不透明に（元の FBX は画像の透明度をつないでいて、首などが透ける）。髪・眉・まつげは切り抜きのまま。"""
    for o in meshes:
        for s in o.material_slots:
            m = s.material
            if not m or not m.node_tree: continue
            b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if not b: continue
            if o.name == "Hair" or any(k in m.name for k in CUTOUT): continue
            for l in list(b.inputs["Alpha"].links): m.node_tree.links.remove(l)
            b.inputs["Alpha"].default_value = 1.0


def simplify_materials(meshes):
    """MakeSkin の素材（書き出しが読めない形）を、色の画像（と法線の画像）をつないだ普通の素材に置き換える。"""
    done = []
    for o in meshes:
        for slot in o.material_slots:
            m = slot.material
            if not m or not m.node_tree: continue
            nodes = m.node_tree.nodes
            bsdf = next((n for n in nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if bsdf and bsdf.inputs["Base Color"].is_linked: continue          # もう画像がつながっている
            imgs = []
            def walk(tree):
                for n in tree.nodes:
                    if n.type == 'TEX_IMAGE' and n.image: imgs.append(n.image)
                    elif n.type == 'GROUP' and n.node_tree: walk(n.node_tree)
            walk(m.node_tree)
            diff = next((i for i in imgs if "diffuse" in i.name.lower() or "albedo" in i.name.lower() or "color" in i.name.lower()), None)
            if diff is None: diff = next((i for i in imgs if not any(k in i.name.lower() for k in ("normal", "bump", "rough", "spec", "ao"))), None)
            nrm = next((i for i in imgs if "normal" in i.name.lower()), None)
            col = list(bsdf.inputs["Base Color"].default_value) if bsdf else [0.8, 0.8, 0.8, 1]
            nodes.clear()
            out = nodes.new('ShaderNodeOutputMaterial'); out.location = (400, 0)
            b = nodes.new('ShaderNodeBsdfPrincipled'); b.location = (100, 0)
            b.inputs["Roughness"].default_value = 0.75
            m.node_tree.links.new(b.outputs[0], out.inputs[0])
            cut = o.name == "Hair" or any(k in m.name for k in CUTOUT)
            if diff:
                t = nodes.new('ShaderNodeTexImage'); t.image = diff; t.location = (-300, 100)
                m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
                if cut: m.node_tree.links.new(t.outputs["Alpha"], b.inputs["Alpha"])
            else:
                b.inputs["Base Color"].default_value = col
            if nrm:
                t2 = nodes.new('ShaderNodeTexImage'); t2.image = nrm; t2.location = (-500, -200)
                nrm.colorspace_settings.name = 'Non-Color'
                nm = nodes.new('ShaderNodeNormalMap'); nm.location = (-200, -200)
                m.node_tree.links.new(t2.outputs["Color"], nm.inputs["Color"])
                m.node_tree.links.new(nm.outputs["Normal"], b.inputs["Normal"])
            done.append((o.name, m.name, diff.name if diff else None, nrm.name if nrm else None))
    for d in done: print("ILAB_MAT", d)


def shrink_images(max_px=1024):
    """画像を小さくする（肌と服は JPEG に）。"""
    import tempfile
    tmp = tempfile.mkdtemp(prefix="ilab_tex_")
    for img in bpy.data.images:
        if img.size[0] == 0:
            try: img.pixels[0]                     # 埋め込みの画像は、読むまで大きさが 0 のことがある
            except Exception: pass
        if img.size[0] == 0 or not img.users: continue
        if img.packed_file:                        # 埋め込みのままだと、書き出しが元の大きさの画像を使うので、外へ出してから縮める
            try: img.unpack(method='WRITE_LOCAL')
            except Exception as e: print("ILAB_TEX unpack", img.name, e)
        w, h = img.size
        if max(w, h) > max_px:
            img.scale(max_px, max_px * h // w)
        name = os.path.splitext(os.path.basename(img.filepath))[0] or img.name
        alpha = any(k in name.lower() for k in CUTOUT)
        if alpha:
            path = os.path.join(tmp, name + ".png"); img.file_format = 'PNG'
        else:
            path = os.path.join(tmp, name + ".jpg"); img.file_format = 'JPEG'
        img.filepath_raw = path
        bpy.context.scene.render.image_settings.quality = 88
        img.save()
        img.filepath = path; img.reload()


def build(live=False):
    arm, meshes, props = setup_scene(live=live)
    fix_materials(meshes)
    head, cr, cl = place_gear(arm, meshes)
    place_controller(arm, cr, "r"); place_controller(arm, cl, "l")
    phone = next(o for o in props if o.name.startswith("PROP_Phone") and o.parent is None)
    bag = next(o for o in props if o.name.startswith("PROP_Bag") and o.parent is None)
    place_prop_phone(arm, phone)
    place_prop_bag(arm, bag, hand_frame(arm, "r"))
    head.name, cr.name, cl.name = "VR_Headset", "VR_Controller_R", "VR_Controller_L"
    phone.name, bag.name = "PROP_Phone", "PROP_Bag"
    anim_vr(arm)
    anim_rain(arm)
    anim_despair(arm)
    make_labcoat(arm, meshes)          # 白衣（work・receive のときだけスライドで出す）
    anim_work(arm)
    anim_receive(arm)
    anim_assemble(arm, 1.0)
    anim_breakdance(arm)
    return arm, meshes, props, (head, cr, cl)


def export_glb(path):
    """GLB を別名で書いてから置き換える（書き出し先がほかのプログラムに開かれていて書けないことがあるため）。"""
    import time
    tmp = path + ".tmp.glb"
    bpy.ops.export_scene.gltf(filepath=tmp, export_format='GLB', use_selection=False, export_yup=True,
                              export_animations=True, export_animation_mode='ACTIONS', export_skins=True,
                              export_morph=False, export_image_format='AUTO', export_force_sampling=True,
                              export_optimize_animation_size=True, export_def_bones=False, export_cameras=False, export_lights=False)
    for k in range(20):
        try:
            os.replace(tmp, path); return
        except OSError as e:
            print("ILAB_EXPORT retry", k, e); time.sleep(0.5)
    raise RuntimeError("could not replace " + path)


def export(path):
    shrink_images()
    export_glb(path)
    print("ILAB_VR exported", path, os.path.getsize(path))


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    build(live=False)
    export(os.path.abspath(OUT))
