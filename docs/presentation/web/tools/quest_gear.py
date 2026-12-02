# 表紙の人がかける VR ヘッドセットと、両手に持つコントローラー（Meta Quest 3 と Touch Plus を手本にした形）。
# 白い外装・前面のセンサー（左右に 3 つずつ）・下の濃い灰色の顔当て・横のアームと後ろのストラップ、
# コントローラーは握り・頭の部分・上面の濃い灰色の板・スティック・ボタン 2 つ・トリガー・グリップボタン。
# ロゴは入れない。寸法は実物に近い値（m）。
#   単体で確かめる：blender --background --factory-startup --python quest_gear.py -- <出力の画像のフォルダ>
import bpy, bmesh, math, sys, os
from mathutils import Vector, Matrix

# ---------------- 素材 ----------------
def _mat(name, color, rough, metal=0.0, coat=0.0, spec=0.5):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    for k in ("Coat Weight", "Clearcoat"):
        if k in b.inputs: b.inputs[k].default_value = coat; break
    for k in ("Specular IOR Level", "Specular"):
        if k in b.inputs: b.inputs[k].default_value = spec; break
    return m


def materials():
    return {
        "white": _mat("QG_White", (0.86, 0.87, 0.89), 0.42, coat=0.15),       # 外装の白（少しつやのある樹脂）
        "pale": _mat("QG_Pale", (0.74, 0.76, 0.80), 0.55),                     # 合わせ目・ストラップの影の白
        "dark": _mat("QG_Dark", (0.055, 0.06, 0.075), 0.6),                     # 顔当て・上面の板（濃い灰色）
        "slate": _mat("QG_Slate", (0.10, 0.11, 0.13), 0.45),                    # スティック・ボタン
        "lens": _mat("QG_Lens", (0.006, 0.007, 0.010), 0.14, coat=0.4, spec=0.6),  # センサーの黒いガラス
        "ring": _mat("QG_Ring", (0.62, 0.66, 0.72), 0.25, metal=0.6),          # カメラの明るい縁
        "fabric": _mat("QG_Fabric", (0.82, 0.83, 0.86), 0.85),                 # 後ろのストラップ（布）
    }


# ---------------- 形を作る道具 ----------------
def superellipse(a, b, n, t):
    c, s = math.cos(t), math.sin(t)
    x = a * math.copysign(abs(c) ** (2 / n), c)
    z = b * math.copysign(abs(s) ** (2 / n), s)
    return x, z


def loft(name, rings, segs=64, cap_front=True, cap_back=False, mats=None, face_mat=None):
    """rings: [(y, a, b, n, fn)]。fn(x, z, y) -> (x, y, z) で輪の点を曲げられる（None ならそのまま）。
    face_mat(ring_index, cx, cz) -> 素材の番号。輪どうしを四角形でつなぎ、前を扇でふさぐ。"""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    vrings = []
    for (y, a, b, n, fn) in rings:
        ring = []
        for i in range(segs):
            t = 2 * math.pi * i / segs
            x, z = superellipse(a, b, n, t)
            p = fn(x, z, y) if fn else (x, y, z)
            ring.append(bm.verts.new(p))
        vrings.append(ring)
    for r in range(len(vrings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            f = bm.faces.new((vrings[r][i], vrings[r][j], vrings[r + 1][j], vrings[r + 1][i]))
            if face_mat:
                c = f.calc_center_median()
                f.material_index = face_mat(r, c.x, c.z)
    if cap_front:
        c = bm.verts.new(sum((v.co for v in vrings[0]), Vector()) / segs)
        for i in range(segs):
            f = bm.faces.new((vrings[0][(i + 1) % segs], vrings[0][i], c))
            if face_mat: f.material_index = face_mat(-1, 0, 0)
    if cap_back:
        c = bm.verts.new(sum((v.co for v in vrings[-1]), Vector()) / segs)
        for i in range(segs):
            f = bm.faces.new((vrings[-1][i], vrings[-1][(i + 1) % segs], c))
            if face_mat: f.material_index = face_mat(len(vrings), 0, 0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    for m in (mats or []): me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return o


SUB = [2]   # 細分化の段数（確かめの絵は 2、スライドに書き出すときは 1）


def subsurf(o, level=2, crease_edges=None):
    level = max(0, level - (2 - SUB[0]))
    if level == 0: return None
    md = o.modifiers.new("Subdivision", 'SUBSURF'); md.levels = level; md.render_levels = level
    return md


def apply_all(o):
    bpy.context.view_layer.objects.active = o
    for o2 in bpy.context.selected_objects: o2.select_set(False)
    o.select_set(True)
    for md in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=md.name)


def cylinder(name, r, depth, mat, segs=48, bevel=0.0, bevel_segs=3):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r, depth=depth)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat)
    if bevel > 0:
        md = o.modifiers.new("Bevel", 'BEVEL'); md.width = bevel; md.segments = bevel_segs; md.limit_method = 'ANGLE'
    for p in me.polygons: p.use_smooth = True
    md = o.modifiers.new("Smooth", 'WEIGHTED_NORMAL') if hasattr(bpy.types, "WeightedNormalModifier") else None
    return o


def orient_to(o, pos, normal):
    """+Z を normal に向けて pos に置く。"""
    q = Vector((0, 0, 1)).rotation_difference(normal)
    o.matrix_world = Matrix.Translation(pos) @ q.to_matrix().to_4x4()


def join(objs, name):
    for o in bpy.context.selected_objects: o.select_set(False)
    for o in objs:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.object; o.name = name
    return o


# ---------------- ヘッドセット ----------------
# 前面のいちばん前を y=0、顔の方を +y（かける人は -Y を向くので、前面は人の前）。中心の高さを z=0。
A, B = 0.092, 0.049        # 外装の横・縦の半分
N = 3.0                    # 角の丸さ（大きいほど四角）


def headset(M):
    parts = []
    # 1) 白い前面の外装：前の面は中心がいちばん前、縁は 6 mm 奥。縁は半径 12 mm で丸めて側面へ
    R = 0.016
    rings = []
    for s in (0.3, 0.55, 0.75, 0.88):
        rings.append((0.0095 * s * s, (A - R) * s, (B - R) * s, N, None))
    for k in range(7):                    # 縁の丸み（四分円）
        th = math.radians(90 * k / 6)
        rings.append((0.0095 + R * (1 - math.cos(th)), A - R + R * math.sin(th), B - R + R * math.sin(th), N, None))
    rings += [(0.030, A - 0.0004, B - 0.0004, N, None), (0.0385, A - 0.0010, B - 0.0010, N, None)]
    shell = loft("QG_Shell", rings, segs=96, mats=[M["white"]])
    subsurf(shell, 2)
    parts.append(shell)

    # 2) 外装の後ろ：細い合わせ目（濃い溝）→ 本体（上は白、下は濃い灰色）→ 顔当て（濃い灰色、横ほど奥へ回り込み、鼻の切り欠き）
    def face_curve(x, z, y, depth_k=1.0, nose=True):
        yy = y + depth_k * 0.028 * (abs(x) / A) ** 2.2          # 横ほど奥へ（顔の丸みに沿う）
        zz = z * (1 + 0.10 * depth_k) if z < 0 else z          # 下は少し下へ（前から見て白い外装の下にのぞく）
        if nose and z < 0:
            zz = z + 0.030 * math.exp(-(x / 0.020) ** 2) * min(1.0, -z / (B * 0.6))   # 鼻の切り欠き
        return (x, yy, zz)

    def body_mat(r, cx, cz):
        if r == 1: return 1                  # 溝の底
        if r >= 5: return 2                  # 顔当て
        if r <= 2: return 0
        return 2 if cz < -0.012 else 0       # 本体の下は濃い灰色
    body_rings = [
        (0.0380, A - 0.0010, B - 0.0010, N, None),
        (0.0392, A - 0.0030, B - 0.0030, N, None),     # 溝の底
        (0.0412, A - 0.0030, B - 0.0030, N, None),
        (0.0425, A - 0.0012, B - 0.0012, N, None),
        (0.0560, A - 0.0040, B - 0.0030, N, lambda x, z, y: face_curve(x, z, y, 0.35, False)),
        (0.0640, A - 0.0090, B - 0.0055, N, lambda x, z, y: face_curve(x, z, y, 0.7)),
        (0.0760, A - 0.0150, B - 0.0090, N * 0.9, lambda x, z, y: face_curve(x, z, y, 1.0)),
        (0.0840, A - 0.0190, B - 0.0110, N * 0.9, lambda x, z, y: face_curve(x, z, y, 1.05)),
    ]
    body = loft("QG_Body", body_rings, segs=96, cap_front=False, cap_back=True,
                mats=[M["white"], M["dark"], M["dark"]], face_mat=body_mat)
    subsurf(body, 2)
    parts.append(body)

    # 3) 前面のセンサー：左右に 3 つずつ（内側の上が明るい縁のカメラ、外側と下が黒いセンサー）
    shell_eval = shell.evaluated_get(bpy.context.evaluated_depsgraph_get())
    from mathutils.bvhtree import BVHTree
    bpy.context.view_layer.update()
    tree = BVHTree.FromObject(shell, bpy.context.evaluated_depsgraph_get())

    def on_front(x, z):
        hit = tree.ray_cast(Vector((x, -0.2, z)), Vector((0, 1, 0)))
        return hit[0], hit[1]
    pods = []
    for sx in (1, -1):
        for (dx, dz, kind) in ((0.039, 0.011, "cam"), (0.057, 0.001, "ir"), (0.042, -0.009, "ir")):
            pods.append((sx * dx, dz, kind))
    for (x, z, kind) in pods:
        p, nrm = on_front(x, z)
        nrm = -Vector((0, 1, 0)) * 0.6 + nrm * 0.4 if nrm.y > 0 else nrm
        nrm = nrm.normalized()
        # 窪み（濃い縁）→ ガラス
        base = cylinder("QG_PodBase", 0.0080, 0.004, M["dark"], segs=48, bevel=0.0012)
        orient_to(base, p + nrm * 0.0003, nrm)
        glass = cylinder("QG_PodGlass", 0.0069, 0.0042, M["lens"], segs=48, bevel=0.0018)
        orient_to(glass, p + nrm * 0.0009, nrm)
        parts += [base, glass]
        if kind == "cam":
            ring = cylinder("QG_CamRing", 0.0054, 0.0046, M["ring"], segs=48, bevel=0.0010)
            orient_to(ring, p + nrm * 0.0011, nrm)
            eye = cylinder("QG_CamEye", 0.0032, 0.005, M["lens"], segs=32, bevel=0.0008)
            orient_to(eye, p + nrm * 0.0013, nrm)
            parts += [ring, eye]
    # 中央の小さな距離センサー
    p, nrm = on_front(0.0, -0.016)
    dot = cylinder("QG_Depth", 0.0026, 0.003, M["lens"], segs=32, bevel=0.0008)
    orient_to(dot, p + nrm * 0.0004, nrm); parts.append(dot)

    # 4) 横のアーム（白い硬い部分）：本体の横から耳の上へ。縦 30 mm・厚さ 9 mm、角を丸める
    for sx in (1, -1):
        arm = side_arm(M, sx)
        parts.append(arm)
    return parts


def band(name, path, height, thick, mat, segs_h=8, n=2.6, twist=None):
    """道（点の並び）に沿って、縦 height・厚さ thick の角の丸い帯を作る（道は水平面の曲線、帯は上下に立つ）。"""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    rings = []
    m = 24
    for k, p in enumerate(path):
        a = path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]
        t = a.normalized()
        up = Vector((0, 0, 1))
        side = t.cross(up).normalized()
        h = height[k] if isinstance(height, (list, tuple)) else height
        th = thick[k] if isinstance(thick, (list, tuple)) else thick
        ring = []
        for i in range(m):
            ang = 2 * math.pi * i / m
            u, v = superellipse(th / 2, h / 2, n, ang)
            ring.append(bm.verts.new(p + side * u + up * v))
        rings.append(ring)
    for r in range(len(rings) - 1):
        for i in range(m):
            j = (i + 1) % m
            bm.faces.new((rings[r][i], rings[r][j], rings[r + 1][j], rings[r + 1][i]))
    for ring, rev in ((rings[0], True), (rings[-1], False)):
        c = bm.verts.new(sum((v.co for v in ring), Vector()) / m)
        for i in range(m):
            vs = (ring[i], ring[(i + 1) % m], c)
            bm.faces.new(vs[::-1] if rev else vs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat)
    for p in me.polygons: p.use_smooth = True
    subsurf(o, 2)
    return o


# 頭の大きさ（かける人の頭に合わせて、組み立てるときに置き換える）
HEAD = {"half_w": 0.080, "back": 0.262}


def side_arm(M, sx):
    # 本体の横（y≈0.06）から後ろへ、頭の横に沿って耳の上（y≈0.13）まで
    hw = HEAD["half_w"] + 0.010
    pts = []
    for k in range(9):
        u = k / 8
        y = 0.050 + u * 0.085
        x = sx * (A - 0.006 + (hw - (A - 0.006)) * math.sin(u * math.pi / 2))
        z = 0.004 - u * 0.004
        pts.append(Vector((x, y, z)))
    hs = [0.036 - 0.006 * (k / 8) for k in range(9)]
    return band("QG_Arm", pts, hs, 0.010, M["white"])


def strap(M):
    """耳の上から頭の後ろを回る布のストラップ。"""
    hw = HEAD["half_w"] + 0.010
    y0, yb = 0.130, HEAD["back"]
    pts = []
    for k in range(25):
        t = math.pi * k / 24          # 0（左）→ π（右）を後ろ回り
        x = hw * math.cos(t)
        y = y0 + (yb - y0) * math.sin(t)
        z = -0.002 - 0.018 * math.sin(t)          # 後ろは少し下がる
        pts.append(Vector((x, y, z)))
    return band("QG_Strap", pts, 0.030, 0.0045, M["fabric"], n=3.0)


# ---------------- コントローラー ----------------
# 頭の部分の座標で作る：x は幅、-y が前（トリガーの側）、+z が上面。握りは頭の下の後ろから、下へ斜め後ろに伸びる。
# 持たせるときのために、握りの中心・握りの上向き・前向きを custom property（grip_center・grip_up・grip_front）に残す。
GRIP_RAKE = math.radians(36)          # 握りの傾き（上面の法線から後ろへ）
GRIP_LEN = 0.092


def stack(name, rings, segs, mats, shape=None, cap_top=True, cap_bottom=True):
    """z の高さごとの輪（z, a, b, n, cx, cy）を下から積む。shape(x, y) -> (x, y) で輪の形を曲げる。"""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    vr = []
    for (z, a, b, n, cx, cy) in rings:
        ring = []
        for i in range(segs):
            t = 2 * math.pi * i / segs
            x, y = superellipse(a, b, n, t)
            if shape: x, y = shape(x, y)
            ring.append(bm.verts.new((x + cx, y + cy, z)))
        vr.append(ring)
    _skin_open(bm, vr, segs)
    if cap_bottom: _cap(bm, vr[0], segs, True)
    if cap_top: _cap(bm, vr[-1], segs, False)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for m in mats: me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return o


def tube(name, path, a, b, ref, mats, segs=40, n=2.4):
    """道（点の並び）に沿った管。断面は ref に近い向きに a、それと直角に b の半径。両端はふさぐ。"""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    vr = []
    for k, p in enumerate(path):
        t = (path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]).normalized()
        side = (ref - t * ref.dot(t)).normalized()
        nrm = t.cross(side).normalized()
        ak = a[k] if isinstance(a, (list, tuple)) else a
        bk = b[k] if isinstance(b, (list, tuple)) else b
        ring = []
        for i in range(segs):
            u, v = superellipse(ak, bk, n, 2 * math.pi * i / segs)
            ring.append(bm.verts.new(p + side * u + nrm * v))
        vr.append(ring)
    _skin_open(bm, vr, segs)
    _cap(bm, vr[0], segs, True); _cap(bm, vr[-1], segs, False)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for m in mats: me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return o


def _skin_open(bm, rings, m):
    for r in range(len(rings) - 1):
        for i in range(m):
            j = (i + 1) % m
            bm.faces.new((rings[r][i], rings[r][j], rings[r + 1][j], rings[r + 1][i]))


def _cap(bm, ring, m, rev):
    c = bm.verts.new(sum((v.co for v in ring), Vector()) / m)
    for i in range(m):
        vs = (ring[i], ring[(i + 1) % m], c)
        bm.faces.new(vs[::-1] if rev else vs)


def controller(M, side="R"):
    sx = 1 if side == "R" else -1
    parts = []
    # 1) 頭の部分：上から見て前が少し細い楕円。上面は平らで、縁は大きく丸める
    def tear(x, y):
        return x * (1.0 - 0.14 * min(1.0, max(0.0, -y / 0.031))), y
    rings = [(-0.018, 0.0170, 0.020, 2.4, 0, 0.007), (-0.013, 0.0240, 0.0272, 2.4, 0, 0.003),
             (-0.006, 0.0283, 0.0310, 2.5, 0, 0.0), (0.001, 0.0292, 0.0320, 2.5, 0, 0.0),
             (0.0060, 0.0288, 0.0316, 2.5, 0, 0.0), (0.0088, 0.0276, 0.0304, 2.5, 0, 0.0),
             (0.0100, 0.0262, 0.0290, 2.5, 0, 0.0)]
    head = stack("QG_Head", rings, 64, [M["white"]], tear)
    subsurf(head, 2); parts.append(head)
    # 上面の濃い灰色の板
    plate = stack("QG_Plate", [(0.0094, 0.0262, 0.0290, 2.5, 0, 0.0004), (0.0108, 0.0254, 0.0282, 2.5, 0, 0.0004)], 64, [M["dark"]], tear,
                  cap_bottom=False)
    subsurf(plate, 1); parts.append(plate)
    zt = 0.0108
    # スティック（内側の前寄り）、ボタン 2 つ（外側の後ろ寄り）、メニュー（内側の後ろ）
    def put(o, x, y, z):
        o.location = (x, y, z); return o
    parts += [
        put(cylinder("QG_StickWell", 0.0112, 0.0016, M["lens"], segs=48, bevel=0.0005), -sx * 0.0045, -0.0070, zt + 0.0002),
        put(cylinder("QG_StickStem", 0.0038, 0.0080, M["slate"], segs=24), -sx * 0.0045, -0.0070, zt + 0.0040),
        put(cylinder("QG_StickCap", 0.0090, 0.0040, M["slate"], segs=48, bevel=0.0017), -sx * 0.0045, -0.0070, zt + 0.0082),
        put(cylinder("QG_BtnA", 0.0049, 0.0032, M["slate"], segs=32, bevel=0.0013), sx * 0.0125, 0.0040, zt + 0.0010),
        put(cylinder("QG_BtnB", 0.0049, 0.0032, M["slate"], segs=32, bevel=0.0013), sx * 0.0045, 0.0140, zt + 0.0010),
        put(cylinder("QG_Menu", 0.0026, 0.0020, M["slate"], segs=24, bevel=0.0007), -sx * 0.0120, 0.0130, zt + 0.0005),
    ]
    # 2) 握り：頭の下の後ろから、下へ斜め後ろに。下へ行くほど細く、少し前へ反る
    d = Vector((0, math.sin(GRIP_RAKE), -math.cos(GRIP_RAKE)))
    fwd = Vector((0, -math.cos(GRIP_RAKE), -math.sin(GRIP_RAKE)))      # 握りに直角な前向き
    p0 = Vector((0, 0.008, -0.006))
    path, ga, gb = [], [], []
    K = 12
    for k in range(K + 1):
        u = k / K
        path.append(p0 + d * (GRIP_LEN * u) + fwd * (0.004 * math.sin(math.pi * u)))
        ga.append(0.0170 - 0.0028 * u)
        gb.append(0.0200 + 0.0025 * math.sin(math.pi * min(1, u * 1.6)) - 0.0040 * u)   # 手のひらの当たる所を少しふくらませる
    for s_ in (0.80, 0.45):            # 下の端を丸く
        path.append(path[-1] + d * 0.0035)
        ga.append(ga[K] * s_); gb.append(gb[K] * s_)
    grip = tube("QG_Grip", path, ga, gb, Vector((1, 0, 0)), [M["white"]], segs=40, n=2.3)
    subsurf(grip, 2); parts.append(grip)
    # 3) トリガー：頭の前の下に、前へふくらむ弓なりの板
    tp = []
    for k in range(9):
        u = k / 8
        tp.append(Vector((0, -0.017 - 0.008 * math.sin(math.pi * (0.15 + 0.85 * u)), -0.006 - 0.030 * u)))
    trig = tube("QG_Trigger", tp, [0.0085 - 0.0010 * k / 8 for k in range(9)], [0.0052 - 0.0012 * k / 8 for k in range(9)], Vector((1, 0, 0)), [M["pale"]], segs=28, n=2.6)
    subsurf(trig, 2); parts.append(trig)
    # 4) グリップボタン：握りの内側（中指の側）の上の方に、浅い板と合わせ目
    gp = [path[k] + Vector((-sx, 0, 0)) * (ga[k] - 0.0008) for k in range(1, 7)]
    gbtn = tube("QG_GripBtn", gp, 0.0030, 0.0145, Vector((1, 0, 0)), [M["white"]], segs=24, n=2.8)
    subsurf(gbtn, 2); parts.append(gbtn)
    seam = tube("QG_GripSeam", [p + Vector((sx * 0.0004, 0, 0)) for p in gp], 0.0026, 0.0158, Vector((1, 0, 0)), [M["pale"]], segs=24, n=2.8)
    subsurf(seam, 2); parts.append(seam)
    grip_center = p0 + d * (GRIP_LEN * 0.42)
    return parts, grip_center, -d, fwd


def band_y(name, pts, width, thick, mat):
    """縦に並んだ点に沿って、左右（x）に幅のある細長い板（トリガー用）。"""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    m = 20; rings = []
    for k, p in enumerate(pts):
        t = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        side = Vector((1, 0, 0))
        nrm = t.cross(side).normalized()
        ring = []
        for i in range(m):
            ang = 2 * math.pi * i / m
            u, v = superellipse(width / 2, thick / 2, 2.6, ang)
            ring.append(bm.verts.new(p + side * u + nrm * v))
        rings.append(ring)
    _skin(bm, rings, m)
    me2 = me; bm.to_mesh(me2); bm.free()
    o = bpy.data.objects.new(name, me2); bpy.context.scene.collection.objects.link(o)
    me2.materials.append(mat)
    for p in me2.polygons: p.use_smooth = True
    subsurf(o, 2)
    return o


def band_x(name, pts, width, thick, mat):
    """縦に並んだ点に沿って、前後（y）に幅のある板（グリップボタン用）。"""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    m = 20; rings = []
    for k, p in enumerate(pts):
        side = Vector((0, 1, 0)); nrm = Vector((1, 0, 0))
        ring = []
        for i in range(m):
            ang = 2 * math.pi * i / m
            u, v = superellipse(width / 2, thick / 2, 2.8, ang)
            ring.append(bm.verts.new(p + side * u + nrm * v))
        rings.append(ring)
    _skin(bm, rings, m)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat)
    for p in me.polygons: p.use_smooth = True
    subsurf(o, 2)
    return o


def _skin(bm, rings, m):
    for r in range(len(rings) - 1):
        for i in range(m):
            j = (i + 1) % m
            bm.faces.new((rings[r][i], rings[r][j], rings[r + 1][j], rings[r + 1][i]))
    for ring, rev in ((rings[0], True), (rings[-1], False)):
        c = bm.verts.new(sum((v.co for v in ring), Vector()) / m)
        for i in range(m):
            vs = (ring[i], ring[(i + 1) % m], c)
            bm.faces.new(vs[::-1] if rev else vs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def build_all():
    """ヘッドセット（ストラップ込み）と左右のコントローラーを作り、それぞれ 1 つのオブジェクトにまとめて返す。"""
    M = materials()
    hs = headset(M) + [strap(M)]
    head = join(hs, "VR_Headset")
    pr, c_r, up_r, f_r = controller(M, "R")
    pl, c_l, up_l, f_l = controller(M, "L")
    cr = join(pr, "VR_Controller_R")
    cl = join(pl, "VR_Controller_L")
    for o, c, up, f in ((cr, c_r, up_r, f_r), (cl, c_l, up_l, f_l)):
        o["grip_center"] = list(c); o["grip_up"] = list(up); o["grip_front"] = list(f)
    for o in (head, cr, cl):
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    return head, cr, cl


# ---------------- 単体の確かめ ----------------
def preview(out_dir, head, cr, cl):
    scn = bpy.context.scene
    try:
        scn.render.engine = 'BLENDER_EEVEE'
    except TypeError:
        scn.render.engine = 'CYCLES'
    scn.render.resolution_x, scn.render.resolution_y = 1200, 760
    scn.render.film_transparent = False
    w = bpy.data.worlds.new("W"); scn.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (0.78, 0.86, 0.95, 1); bg.inputs[1].default_value = 0.9
    for (loc, en, size) in (((0.6, -1.2, 0.9), 60, 1.2), ((-0.9, -0.6, 0.4), 25, 1.0), ((0.2, 1.0, 1.2), 40, 1.5)):
        ld = bpy.data.lights.new("L", 'AREA'); ld.energy = en; ld.size = size
        lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo); lo.location = loc
        lo.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cr.location = (0.17, -0.02, -0.09); cr.rotation_euler = (math.radians(10), 0, math.radians(-25))
    cl.location = (-0.17, -0.02, -0.09); cl.rotation_euler = (math.radians(10), 0, math.radians(25))
    cam_d = bpy.data.cameras.new("C"); cam_d.lens = 70
    cam = bpy.data.objects.new("C", cam_d); scn.collection.objects.link(cam); scn.camera = cam
    shots = {"front34": (Vector((-0.30, -0.62, 0.16)), Vector((0, 0.03, -0.03))),
             "side": (Vector((-0.70, 0.08, 0.08)), Vector((0, 0.08, -0.02))),
             "below": (Vector((-0.25, -0.55, -0.32)), Vector((0, 0.03, -0.04))),
             "ctrl": (Vector((0.42, -0.40, 0.02)), Vector((0.17, -0.02, -0.08)))}
    for name, (eye, at) in shots.items():
        cam.location = eye
        cam.rotation_euler = (at - eye).to_track_quat('-Z', 'Y').to_euler()
        scn.render.filepath = os.path.join(out_dir, f"gear_{name}.png")
        bpy.ops.render.render(write_still=True)
        print("ILAB_GEAR shot", scn.render.filepath)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = argv[0] if argv else os.getcwd()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    h, r, l = build_all()
    for o in (h, r, l):
        print("ILAB_GEAR", o.name, tuple(round(v, 4) for v in o.dimensions), len(o.data.polygons))
    preview(out, h, r, l)
