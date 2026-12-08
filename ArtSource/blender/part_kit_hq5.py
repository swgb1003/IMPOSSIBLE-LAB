# IMPOSSIBLE LAB — 部品キットの作り込み 第5段（2026-12-01、よく使われる順の続き：壊れていた形・取り込みの警告が出ていた形・専用の見た目が無かった形）
# part_kit.py → part_kit_hq4.py（hq〜hq3 を含む）のあとに実行する。
# 実行（MCP for Blender）：exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq5.py", encoding="utf-8").read())
# 新しく足す形：KIT_connector_cylinder・KIT_connector_box・KIT_thruster_box（いままでは素の箱・円柱で出ていた）
# 実寸の比率で作る形（bake_real）：キャスター・ギア付きモーター・丸いファン・クローラー。Unity 側で帯の処理をしない（ProductLook.Fits）。
import bpy, bmesh, math
from mathutils import Vector, Matrix

exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq4.py", encoding="utf-8").read())

ROT_SIDE = Matrix.Rotation(math.pi / 2, 4, 'Y')                 # Z 向きの回転体を横（X 向き）に


def prism(bm, pts, a0, a1, plane='XZ'):
    """2次元の輪郭 pts を押し出した柱。plane='XZ' は Y の a0〜a1、'YZ' は X、'XY' は Z に押し出す。ふたは三角形に分ける（へこんだ輪郭でも面が交差しない）。"""
    def P(u, v, w):
        return (u, w, v) if plane == 'XZ' else (w, u, v) if plane == 'YZ' else (u, v, w)
    A = [bm.verts.new(P(u, v, a0)) for u, v in pts]
    B = [bm.verts.new(P(u, v, a1)) for u, v in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((A[i], A[j], B[j], B[i]))
    caps = [bm.faces.new(list(reversed(A))), bm.faces.new(B)]
    bmesh.ops.triangulate(bm, faces=caps, quad_method='BEAUTY', ngon_method='EAR_CLIP')


def side_disc(bm, prof, seg, x=0.0, y=0.0, z=0.0):
    """Z 向きの回転体の断面 prof を、横（X 向き）にして (x, y, z) に置く（車輪など）。"""
    merge(bm, lambda b: (lathe(b, prof, seg), bmesh.ops.transform(b, matrix=Matrix.Translation((x, y, z)) @ ROT_SIDE, verts=b.verts)))


def bake_real(parts, f):
    """実寸の比率で作った形を、キットの基準（箱 1、円柱 直径1・高さ2）へ縮める。面取りと切り欠きは先に形にし、法線も同じ変形に合わせる。"""
    dg = bpy.context.evaluated_depsgraph_get()
    for o in parts:
        cuts = [m.object for m in o.modifiers if m.type == 'BOOLEAN' and m.object]
        me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
        try:
            ns = [Vector(c.vector) for c in me.corner_normals]
        except AttributeError:
            me.calc_normals_split()
            ns = [Vector(l.normal) for l in me.loops]
        for v in me.vertices:
            v.co = Vector((v.co.x * f[0], v.co.y * f[1], v.co.z * f[2]))
        ns = [Vector((n.x / f[0], n.y / f[1], n.z / f[2])).normalized() for n in ns]
        if hasattr(me, "use_auto_smooth"):
            me.use_auto_smooth = True
        me.normals_split_custom_set(ns)
        old = o.data
        o.modifiers.clear()
        o.data = me
        name = old.name
        bpy.data.meshes.remove(old)
        me.name = name
        for c in cuts:
            bpy.data.objects.remove(c, do_unlink=True)
    return parts


def square_hole(bm, half, r, z0, z1, seg=48):
    """上下に丸い穴の抜けた四角い板（ファンの枠など）。切り抜き（boolean）を使わずに、四角の縁と円を同じ角度の点どうしでつなぐ。"""
    def sq(a):
        c, s = math.cos(a), math.sin(a)
        k = half / max(abs(c), abs(s))
        return c * k, s * k
    A = [TAU * i / seg for i in range(seg)]
    ot = [bm.verts.new((*sq(a), z1)) for a in A]
    ob = [bm.verts.new((*sq(a), z0)) for a in A]
    it = [bm.verts.new((r * math.cos(a), r * math.sin(a), z1)) for a in A]
    ib = [bm.verts.new((r * math.cos(a), r * math.sin(a), z0)) for a in A]
    for i in range(seg):
        j = (i + 1) % seg
        bm.faces.new((ot[i], ot[j], it[j], it[i]))
        bm.faces.new((ob[j], ob[i], ib[i], ib[j]))
        bm.faces.new((ob[i], ob[j], ot[j], ot[i]))
        bm.faces.new((ib[j], ib[i], it[i], it[j]))


def basis(t, n, p):
    """X はそのまま、Y を接線 t、Z を外向き n にした置き方（YZ 平面の上の (y, z) に）。"""
    return Matrix(((1, 0, 0, 0), (0, t[0], n[0], p[0]), (0, t[1], n[1], p[1]), (0, 0, 0, 1)))


# ---------------- 1. キャスター（円柱）：取り付け板・回転の軸受け・フォーク・車輪（実寸の比率 直径 1：高さ 1.33） ----------------
def caster_cylinder():
    P = "KIT_caster_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    H = 0.665                                                    # 高さの半分（直径 1 に対して）
    R, ay, az = 0.36, -0.13, -H + 0.36                          # 車輪の半径・軸の位置（後ろへずらす）

    def tire(bm):
        side_disc(bm, [(0.22, -0.15), (0.3, -0.15), (0.34, -0.13), (R, -0.08), (R, 0.08), (0.34, 0.13), (0.3, 0.15), (0.22, 0.15), (0.22, -0.15)], 40, 0, ay, az)
    parts = [obj(P, C, M['white'], tire, smooth=True, angle=40)]
    parts.append(obj(P + "__HUB", C, M['white'], lambda bm: side_disc(bm, [(0.05, -0.135), (0.22, -0.135), (0.22, 0.135), (0.05, 0.135), (0.05, -0.135)], 32, 0, ay, az), smooth=True, angle=40))
    parts.append(obj(P + "__AXLE", C, M['dark'], lambda bm: side_disc(bm, [(0, -0.25), (0.06, -0.25), (0.07, -0.23), (0.07, 0.23), (0.06, 0.25), (0, 0.25)], 6, 0, ay, az), bevel=0.006, seg=1))

    def plate(bm):
        box(bm, (0.8, 0.8, 0.05), (0, 0, H - 0.025))
    parts.append(obj(P + "__PLATE", C, M['metal'], plate, bevel=0.02, seg=2, angle=30))
    parts.append(obj(P + "__HOLE", C, M['dark'], lambda bm: [merge(bm, lambda b, sx=sx, sy=sy: (cyl(b, 0.045, H - 0.002, H + 0.002, 16), bmesh.ops.translate(b, verts=b.verts, vec=(sx, sy, 0))))
                                                             for sx in (-0.29, 0.29) for sy in (-0.29, 0.29)], smooth=True, angle=40))
    # 回転の軸受け（2段の輪）とフォーク
    parts.append(obj(P + "__BEARING", C, M['metal'], lambda bm: lathe(bm, [(0, H - 0.05), (0.3, H - 0.05), (0.3, H - 0.08), (0.25, H - 0.1), (0.25, H - 0.12), (0.3, H - 0.14), (0.3, H - 0.17), (0, H - 0.17)], 40), smooth=True, angle=35))

    def fork(bm):
        top = H - 0.17
        box(bm, (0.48, 0.52, 0.05), (0, -0.06, top - 0.025))
        arc = [(ay + 0.12 * math.cos(a), az + 0.12 * math.sin(a)) for a in [0.35 - (math.pi + 0.7) * i / 10 for i in range(11)]]
        prof = [(0.2, top - 0.05)] + arc + [(-0.32, top - 0.05)]
        for sx in (-1, 1):
            prism(bm, prof, sx * 0.2 - 0.02, sx * 0.2 + 0.02, plane='YZ')
    parts.append(obj(P + "__FORK", C, M['metal'], fork, bevel=0.01, seg=1, angle=30))
    bake_real(parts, (1.0, 1.0, 1.0 / H))
    return finish(P, x)


# ---------------- 2. 持ち手（箱）：一体の弓形・ゴムの握り・取り付けの座 ----------------
def handle_box():
    P = "KIT_handle_box"
    x = kit_x(P, next_x())
    drop(P)
    U = [(-0.5, -0.5), (-0.5, 0.5), (0.5, 0.5), (0.5, -0.5), (0.36, -0.5), (0.36, 0.02), (-0.36, 0.02), (-0.36, -0.5)]
    obj(P, C, M['white'], lambda bm: prism(bm, U, -0.5, 0.5, 'XZ'), bevel=0.05, seg=3, angle=30)

    def grip(bm):
        box(bm, (0.62, 1.06, 0.52), (0, 0, 0.26))
        for i in range(5):
            box(bm, (0.025, 1.085, 0.545), (-0.2 + i * 0.1, 0, 0.26))
    obj(P + "__GRIP", C, M['rubber'], grip, bevel=0.03, seg=2, angle=30)
    obj(P + "__SEAT", C, M['dark'], lambda bm: [box(bm, (0.2, 1.08, 0.05), (sx * 0.43, 0, -0.485)) for sx in (-1, 1)], bevel=0.01, seg=1)
    return finish(P, x)


# ---------------- 3. ファン（円柱）：枠・7枚の羽根・支え・真ん中のシール（実寸の比率 直径 1：厚み 0.5） ----------------
def fan_cylinder():
    P = "KIT_fan_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    T = 0.25
    parts = [obj(P, C, M['white'], lambda bm: lathe(bm, [(0.44, -T), (0.5, -T), (0.5, T - 0.03), (0.48, T), (0.44, T), (0.43, T - 0.04), (0.43, -T + 0.03), (0.44, -T)], 48), smooth=True, angle=35)]

    def hub(bm):
        lathe(bm, [(0, -T + 0.01), (0.15, -T + 0.01), (0.15, 0.08), (0.13, 0.12), (0, 0.12)], 32)
        for i in range(3):
            bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Rotation(TAU * i / 3 + 0.4, 4, 'Z') @ Matrix.Translation((0.29, 0, -T + 0.03)) @ Matrix.Diagonal((0.3, 0.04, 0.04, 1.0)))
    parts.append(obj(P + "__HUB", C, M['dark'], hub, bevel=0.006, seg=1, angle=30))
    parts.append(obj(P + "__BLADE", C, M['dark'], lambda bm: [bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Rotation(TAU * i / 7, 4, 'Z') @ Matrix.Translation((0.285, 0, 0.0)) @ Matrix.Rotation(0.55, 4, 'X') @ Matrix.Diagonal((0.27, 0.16, 0.014, 1.0)))
                                                               for i in range(7)], bevel=0.004, seg=1, angle=30))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: cyl(bm, 0.08, 0.12, 0.126, 24), smooth=True, angle=60))
    bake_real(parts, (1.0, 1.0, 1.0 / T))
    return finish(P, x)


# ---------------- 4. ファン（箱）：四角い枠と丸い穴・四隅の穴・7枚の羽根・支え ----------------
def fan_box():
    P = "KIT_fan_box"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: square_hole(bm, 0.5, 0.46, -0.5, 0.5, 64), bevel=0.02, seg=2, angle=30)
    obj(P + "__HOLE", C, M['dark'], lambda bm: [merge(bm, lambda b, sx=sx, sy=sy, z=z: (cyl(b, 0.04, z - 0.003, z + 0.003, 16), bmesh.ops.translate(b, verts=b.verts, vec=(sx, sy, 0))))
                                                for sx in (-0.42, 0.42) for sy in (-0.42, 0.42) for z in (-0.5, 0.5)], smooth=True, angle=40)

    def hub(bm):
        lathe(bm, [(0, -0.45), (0.17, -0.45), (0.17, 0.3), (0.15, 0.35), (0, 0.35)], 32)
        for i in range(3):
            bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Rotation(TAU * i / 3 + 0.4, 4, 'Z') @ Matrix.Translation((0.31, 0, -0.42)) @ Matrix.Diagonal((0.32, 0.05, 0.08, 1.0)))
    obj(P + "__HUB", C, M['dark'], hub, bevel=0.008, seg=1, angle=30)
    obj(P + "__BLADE", C, M['dark'], lambda bm: [bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Rotation(TAU * i / 7, 4, 'Z') @ Matrix.Translation((0.305, 0, 0.0)) @ Matrix.Rotation(0.55, 4, 'X') @ Matrix.Diagonal((0.27, 0.3, 0.02, 1.0)))
                                                 for i in range(7)], bevel=0.005, seg=1, angle=30)
    obj(P + "__ACC", C, M['blue'], lambda bm: cyl(bm, 0.1, 0.35, 0.36, 24), smooth=True, angle=60)
    return finish(P, x)


# ---------------- 5. 反射板（箱）：縁の枠と、角すいを並べた反射の面 ----------------
def reflector_box():
    P = "KIT_reflector_box"
    x = kit_x(P, next_x())
    drop(P)

    def plate(bm):
        box(bm, (1.0, 1.0, 1.0), (0, 0, 0))
        bm.normal_update()
        bmesh.ops.inset_individual(bm, faces=[f for f in bm.faces if f.normal.y > 0.5], thickness=0.08, depth=-0.3, use_even_offset=True)
    obj(P, C, M['white'], plate, bevel=0.03, seg=2, angle=30)

    def prisms(bm):
        nx, nz = 12, 6
        w, h = 0.84 / nx, 0.84 / nz
        for i in range(nx):
            for j in range(nz):
                cx, cz = -0.42 + w * (i + 0.5), -0.42 + h * (j + 0.5)
                b = [bm.verts.new((cx + sx * w * 0.47, 0.2, cz + sz * h * 0.47)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                t = bm.verts.new((cx, 0.36, cz))
                for k in range(4):
                    bm.faces.new((b[k], b[(k + 1) % 4], t))
                bm.faces.new(list(reversed(b)))
    obj(P + "__ACC", C, M['orange'], prisms, smooth=False)
    return finish(P, x)


# ---------------- 6. ギア付きモーター（円柱）：モーターの缶・減速機・偏心した出力軸・上の面のねじ穴（実寸の比率 直径 1：長さ 2.3） ----------------
def motor_cylinder_gear():
    P = "KIT_motor_cylinder-gear"
    x = kit_x(P, next_x())
    drop(P)
    H = 1.15
    parts = [obj(P, C, M['white'], lambda bm: lathe(bm, [(0, -H + 0.12), (0.43, -H + 0.12), (0.46, -H + 0.14), (0.47, -H + 0.18), (0.47, 0.05), (0, 0.05)], 40), smooth=True, angle=35)]
    parts.append(obj(P + "__GEAR", C, M['metal'], lambda bm: lathe(bm, [(0, 0.05), (0.49, 0.05), (0.5, 0.07), (0.5, 0.4), (0.485, 0.41), (0.485, 0.44), (0.5, 0.45), (0.5, H - 0.25), (0.48, H - 0.2), (0, H - 0.2)], 48),
                     smooth=True, angle=35))
    parts.append(obj(P + "__SHAFT", C, M['metal'], lambda bm: (merge(bm, lambda b: (lathe(b, [(0, H - 0.2), (0.17, H - 0.2), (0.17, H - 0.14), (0.1, H - 0.12), (0, H - 0.12)], 32), bmesh.ops.translate(b, verts=b.verts, vec=(0, 0.13, 0)))),
                                                               merge(bm, lambda b: (cyl(b, 0.075, H - 0.13, H, 24), bmesh.ops.translate(b, verts=b.verts, vec=(0, 0.13, 0)),
                                                                                    [setattr(v, "co", Vector((v.co.x, min(v.co.y, 0.17), v.co.z))) for v in b.verts if v.co.z > H - 0.08]))),
                     smooth=True, angle=40))
    parts.append(obj(P + "__HOLE", C, M['dark'], lambda bm: [merge(bm, lambda b, a=a: (cyl(b, 0.035, H - 0.205, H - 0.195, 12), bmesh.ops.translate(b, verts=b.verts, vec=(0.36 * math.cos(a), 0.36 * math.sin(a), 0))))
                                                             for a in (0.5, 0.5 + math.pi * 2 / 3, 0.5 + math.pi * 4 / 3)], smooth=True, angle=40))
    parts.append(obj(P + "__CAP", C, M['dark'], lambda bm: lathe(bm, [(0, -H + 0.04), (0.4, -H + 0.04), (0.44, -H + 0.07), (0.45, -H + 0.12), (0, -H + 0.12)], 40), smooth=True, angle=35))
    parts.append(obj(P + "__TERM", C, M['metal'], lambda bm: [box(bm, (0.1, 0.03, 0.06), (sx, 0, -H + 0.03)) for sx in (-0.2, 0.2)], bevel=0.005, seg=1))
    bake_real(parts, (1.0, 1.0, 1.0 / H))
    return finish(P, x)


# ---------------- 7. 太陽電池（箱）：上向きの面・セルの並び・集電の線・縁の枠 ----------------
def solar_box():
    P = "KIT_solar_box"
    x = kit_x(P, next_x())
    drop(P)

    def frame(bm):
        box(bm, (1.0, 1.0, 1.0), (0, 0, 0))
        bm.normal_update()
        bmesh.ops.inset_individual(bm, faces=[f for f in bm.faces if f.normal.z > 0.5], thickness=0.05, depth=-0.3, use_even_offset=True)
    obj(P, C, M['white'], frame, bevel=0.02, seg=2, angle=30)
    nx, ny, g = 6, 4, 0.015
    w, d = (0.88 - g * (nx - 1)) / nx, (0.88 - g * (ny - 1)) / ny
    cells = [(-0.44 + w / 2 + i * (w + g), -0.44 + d / 2 + j * (d + g)) for i in range(nx) for j in range(ny)]
    obj(P + "__CELL", C, M['dark'], lambda bm: [box(bm, (w, d, 0.1), (cx, cy, 0.25)) for cx, cy in cells], bevel=0.008, seg=1, angle=30)
    obj(P + "__BUS", C, M['metal'], lambda bm: [box(bm, (0.008, 0.88, 0.04), (cx + sx * w * 0.25, 0, 0.31)) for cx in {c[0] for c in cells} for sx in (-1, 1)], smooth=False)
    return finish(P, x)


# ---------------- 8. クリップ（箱）：取り付けの板・ばねの舌・すべり止め ----------------
def clip_box():
    P = "KIT_clip_box"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: box(bm, (1.0, 0.36, 1.0), (0, -0.32, 0)), bevel=0.05, seg=3, angle=30)
    path = [(-0.15, 0.4), (-0.02, 0.47), (0.12, 0.44), (0.2, 0.32), (0.22, 0.1), (0.22, -0.2), (0.26, -0.36), (0.38, -0.46)]

    def tongue(bm):
        outer, inner = [], []
        for i, (py, pz) in enumerate(path):
            a, b = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]
            ty, tz = b[0] - a[0], b[1] - a[1]
            L = math.hypot(ty, tz)
            ny, nz = tz / L, -ty / L                              # 進む向きの右（外側）
            outer.append((py + ny * 0.04, pz + nz * 0.04))
            inner.append((py - ny * 0.04, pz - nz * 0.04))
        prism(bm, outer + list(reversed(inner)), -0.34, 0.34, 'YZ')
    obj(P + "__TONGUE", C, M['metal'], tongue, bevel=0.012, seg=1, angle=30)
    obj(P + "__RIB", C, M['dark'], lambda bm: [box(bm, (0.5, 0.03, 0.04), (0, 0.27, z)) for z in (0.12, 0.0, -0.12)], bevel=0.008, seg=1)
    return finish(P, x)


# ---------------- 9. 覆い（円柱）：骨のあいだでたわむ布・放射状の骨・真ん中の留め・縁の玉縁 ----------------
def canopy_cylinder():
    P = "KIT_canopy_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    seg, nr, th = 64, 10, 0.35

    def zt(r, a):
        return 0.9 - 0.45 * (r / 0.5) ** 2 - 0.3 * (r / 0.5) * abs(math.sin(4 * a))

    def cloth(bm):
        top = [[bm.verts.new((r * math.cos(TAU * k / seg), r * math.sin(TAU * k / seg), zt(r, TAU * k / seg))) for k in range(seg)] for r in [0.5 * i / nr for i in range(1, nr + 1)]]
        bot = [[bm.verts.new((v.co.x, v.co.y, v.co.z - th)) for v in ring_] for ring_ in top]
        ct, cb = bm.verts.new((0, 0, zt(0, 0))), bm.verts.new((0, 0, zt(0, 0) - th))
        for k in range(seg):
            j = (k + 1) % seg
            bm.faces.new((ct, top[0][k], top[0][j]))
            bm.faces.new((cb, bot[0][j], bot[0][k]))
            for i in range(nr - 1):
                bm.faces.new((top[i][k], top[i + 1][k], top[i + 1][j], top[i][j]))
                bm.faces.new((bot[i][j], bot[i + 1][j], bot[i + 1][k], bot[i][k]))
            bm.faces.new((top[-1][k], bot[-1][k], bot[-1][j], top[-1][j]))
    obj(P, C, M['white'], cloth, smooth=True, angle=50)

    def ribs(bm):
        for k in range(8):
            a = math.pi * k / 4
            pts = [(r * math.cos(a), r * math.sin(a), zt(r, a) - th - 0.05) for r in (0.06, 0.18, 0.3, 0.42, 0.48)]
            tube(bm, pts, 0.008, 6)
    obj(P + "__RIB", C, M['metal'], ribs, smooth=True, angle=60)
    obj(P + "__HUB", C, M['dark'], lambda bm: (lathe(bm, [(0, 1.0), (0.025, 0.99), (0.035, 0.9), (0.035, 0.85), (0, 0.85)], 24),
                                               lathe(bm, [(0, 0.45), (0.045, 0.45), (0.045, 0.56), (0, 0.56)], 24)), smooth=True, angle=40)
    def hem(bm):
        # 縁の縫い代（上と下の面に沿う帯。上から見ても縁が分かる）
        for sgn, dz in ((1, 0.03), (-1, -th - 0.03)):
            a_ = [bm.verts.new((0.465 * math.cos(TAU * k / seg), 0.465 * math.sin(TAU * k / seg), zt(0.465, TAU * k / seg) + dz)) for k in range(seg)]
            b_ = [bm.verts.new((0.502 * math.cos(TAU * k / seg), 0.502 * math.sin(TAU * k / seg), zt(0.502, TAU * k / seg) + dz)) for k in range(seg)]
            for k in range(seg):
                j = (k + 1) % seg
                bm.faces.new((a_[k], b_[k], b_[j], a_[j]) if sgn > 0 else (a_[j], b_[j], b_[k], a_[k]))
    def hem_up(bm):
        bm.normal_update()
        for f in bm.faces:
            c = f.calc_center_median()
            upper = c.z > zt(math.hypot(c.x, c.y), math.atan2(c.y, c.x)) - th / 2     # 上の面の帯は上向き、下の面の帯は下向き
            if upper != (f.normal.z > 0):
                f.normal_flip()
    obj(P + "__EDGE", C, M['dark'], hem, smooth=True, angle=60, fix=hem_up)
    return finish(P, x)


# ---------------- 10. クローラー（箱）：ゴムの帯と山・駆動の歯車・誘導輪・転輪（実寸の比率 幅 0.8：長さ 6：高さ 1.4） ----------------
def crawler_box():
    P = "KIT_crawler_box"
    x = kit_x(P, next_x())
    drop(P)
    cy, R, t, w = 2.3, 0.62, 0.12, 0.4
    pts = []
    for i in range(16):
        pts.append(((-cy + 2 * cy * i / 16, R), (0.0, 1.0)))
    for i in range(12):
        a = math.pi / 2 - math.pi * i / 12
        pts.append(((cy + R * math.cos(a), R * math.sin(a)), (math.cos(a), math.sin(a))))
    for i in range(16):
        pts.append(((cy - 2 * cy * i / 16, -R), (0.0, -1.0)))
    for i in range(12):
        a = -math.pi / 2 - math.pi * i / 12
        pts.append(((-cy + R * math.cos(a), R * math.sin(a)), (math.cos(a), math.sin(a))))

    def belt(bm):
        rings = [[bm.verts.new((-w, p[0], p[1])), bm.verts.new((w, p[0], p[1])), bm.verts.new((w, p[0] - n[0] * t, p[1] - n[1] * t)), bm.verts.new((-w, p[0] - n[0] * t, p[1] - n[1] * t))]
                 for p, n in pts]
        for i in range(len(rings)):
            A, B = rings[i], rings[(i + 1) % len(rings)]
            for k in range(4):
                bm.faces.new((A[k], A[(k + 1) % 4], B[(k + 1) % 4], B[k]))
        for i, (p, n) in enumerate(pts):
            if i % 2 and not (0 <= i < 16 or 28 <= i < 44):
                continue
            tvec = (n[1], -n[0])
            bmesh.ops.create_cube(bm, size=1.0, matrix=basis(tvec, n, (p[0] + n[0] * 0.04, p[1] + n[1] * 0.04)) @ Matrix.Diagonal((0.76, 0.13, 0.08, 1.0)))
    parts = [obj(P, C, M['white'], belt, bevel=0.015, seg=1, angle=30)]

    def wheels(bm):
        for sy in (-cy, cy):                                    # 駆動の歯車（後ろ）と誘導輪（前）
            side_disc(bm, [(0, -0.28), (0.44, -0.28), (0.48, -0.24), (0.48, 0.24), (0.44, 0.28), (0, 0.28)], 36, 0, sy, 0)
        for i in range(14):                                      # 歯（後ろだけ）
            a = TAU * i / 14
            bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((0, -cy + 0.48 * math.cos(a), 0.48 * math.sin(a))) @ Matrix.Rotation(a, 4, 'X') @ Matrix.Diagonal((0.4, 0.08, 0.06, 1.0)))
        for sy in (-1.3, -0.45, 0.45, 1.3):                      # 転輪
            side_disc(bm, [(0, -0.26), (0.18, -0.26), (0.2, -0.23), (0.2, 0.23), (0.18, 0.26), (0, 0.26)], 24, 0, sy, -R + t + 0.2)
        for sy in (-0.9, 0.9):                                   # 上の受け輪
            side_disc(bm, [(0, -0.18), (0.09, -0.18), (0.1, -0.16), (0.1, 0.16), (0.09, 0.18), (0, 0.18)], 16, 0, sy, R - t - 0.1)
    parts.append(obj(P + "__WHEEL", C, M['metal'], wheels, smooth=True, angle=35))
    parts.append(obj(P + "__CAP", C, M['dark'], lambda bm: [side_disc(bm, [(0, -0.34), (0.14, -0.34), (0.14, 0.34), (0, 0.34)], 6, 0, sy, 0) for sy in (-cy, cy)]
                     + [side_disc(bm, [(0, -0.3), (0.07, -0.3), (0.07, 0.3), (0, 0.3)], 6, 0, sy, -R + t + 0.2) for sy in (-1.3, -0.45, 0.45, 1.3)], bevel=0.01, seg=1))
    bake_real(parts, (1.0 / 0.8, 1.0 / 6.0, 1.0 / 1.4))
    return finish(P, x)


# ---------------- 11. ポンプ（箱）：前のポンプの頭・後ろのモーター・ホースの口・ねじ ----------------
def pump_box():
    P = "KIT_pump_box"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: box(bm, (1.0, 0.32, 1.0), (0, 0.24, 0)), bevel=0.04, seg=2, angle=30)
    EX = 0.875                                                   # 幅 40 mm・高さ 35 mm の箱で、モーターを丸く見せる

    def can(bm):
        merge(bm, lambda b: (lathe(b, [(0, -0.44), (0.43, -0.44), (0.46, -0.41), (0.46, 0.08), (0, 0.08)], 40),
                             bmesh.ops.transform(b, matrix=Matrix.Diagonal((EX, 1, 1, 1)) @ ROT_FRONT, verts=b.verts)))
    obj(P + "__CAN", C, M['metal'], can, smooth=True, angle=35)
    obj(P + "__CAP", C, M['dark'], lambda bm: merge(bm, lambda b: (lathe(b, [(0, -0.5), (0.38, -0.5), (0.42, -0.47), (0.42, -0.44), (0, -0.44)], 40),
                                                                   bmesh.ops.transform(b, matrix=Matrix.Diagonal((EX, 1, 1, 1)) @ ROT_FRONT, verts=b.verts))), smooth=True, angle=35)
    obj(P + "__PORT", C, M['metal'], lambda bm: [front_disc(bm, [(0, 0.0), (0.09, 0.0), (0.09, 0.03), (0.07, 0.03), (0.075, 0.06), (0.055, 0.1), (0, 0.1)], 20, 0.4, sx, 0.18) for sx in (-0.24, 0.24)],
        smooth=True, angle=40)
    screws_front_ = lambda bm: screws_front(bm, [(sx, sz) for sx in (-0.38, 0.38) for sz in (-0.36, 0.36)], 0.4, 0.04)
    obj(P + "__SCREW", C, M['dark'], screws_front_, smooth=True, angle=50)
    obj(P + "__TERM", C, M['metal'], lambda bm: [box(bm, (0.08, 0.04, 0.12), (sx, -0.5, 0.12)) for sx in (-0.14, 0.14)], bevel=0.006, seg=1)
    return finish(P, x)


# ---------------- 12. 充電の口（箱）：小さな箱・USB-C の口・充電中の表示灯（口と表示灯は比率を保つ） ----------------
def charger_box():
    P = "KIT_charger_box"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: box(bm, (1.0, 1.0, 1.0), (0, 0, 0)), bevel=0.06, seg=3, angle=30)
    # USB-C の口（正面の幅と高さの小さい方 = 1 の大きさで作る：幅 1.48・高さ 0.53）
    def stadium(hw, r):
        up = [-math.pi / 2 + math.pi * i / 8 for i in range(9)]
        return [(hw - r + r * math.cos(a), r * math.sin(a)) for a in up] + [(-(hw - r) - r * math.cos(a), r * math.sin(a)) for a in reversed(up)]

    def shell(bm):
        pts, inn = stadium(0.74, 0.265), stadium(0.65, 0.19)
        o0 = [bm.verts.new((u, 0.47, v)) for u, v in pts]
        o1 = [bm.verts.new((u, 0.53, v)) for u, v in pts]
        i1 = [bm.verts.new((u, 0.53, v)) for u, v in inn]
        i0 = [bm.verts.new((u, 0.47, v)) for u, v in inn]
        n = len(pts)
        for k in range(n):
            j = (k + 1) % n
            bm.faces.new((o0[k], o0[j], o1[j], o1[k]))
            bm.faces.new((o1[k], o1[j], i1[j], i1[k]))
            bm.faces.new((i1[k], i1[j], i0[j], i0[k]))
    obj(P + "__PORT_U", C, M['metal'], shell, smooth=True, angle=40)
    obj(P + "__SLOT_U", C, M['dark'], lambda bm: (box(bm, (1.3, 0.02, 0.38), (0, 0.505, 0)), box(bm, (0.9, 0.02, 0.1), (0, 0.515, 0))), bevel=0.005, seg=1)
    # 細部の位置はキットの単位、大きさは正面の小さい方 = 1 の単位（真ん中を基準に縮むため）
    obj(P + "__ACC_U", C, M['blue'], lambda bm: front_disc(bm, [(0, 0.0), (0.09, 0.0), (0.09, 0.02), (0, 0.02)], 12, 0.5, 0.4, 0.0), smooth=True, angle=60)
    return finish(P, x)


# ---------------- 13. 加熱（PTC・箱）：枠・波形のアルミのひれ・発熱の素子の帯・端子 ----------------
def heater_box_ptc():
    P = "KIT_heater_box-ptc"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: rect_ring(bm, 1.0, 1.0, 0.84, 0.8, -0.5, 0.5, 0, 0), bevel=0.025, seg=2, angle=30)
    rows = (-0.27, 0.0, 0.27)
    obj(P + "__ACC", C, M['orange'], lambda bm: [box(bm, (0.84, 0.7, 0.035), (0, 0, z)) for z in rows], bevel=0.006, seg=1)

    def fins(bm):
        for zc in (-0.135, 0.135, -0.335, 0.335):
            hgt = 0.2 if abs(zc) < 0.2 else 0.11
            for i in range(14):
                xc = -0.39 + i * 0.06
                bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((xc, 0, zc)) @ Matrix.Rotation((0.45 if i % 2 else -0.45), 4, 'Y') @ Matrix.Diagonal((0.01, 0.72, hgt / math.cos(0.45), 1.0)))
    obj(P + "__FIN", C, M['metal'], fins, smooth=False)
    obj(P + "__TERM", C, M['metal'], lambda bm: [box(bm, (0.1, 0.05, 0.14), (sx, 0, -0.55)) for sx in (-0.25, 0.25)], bevel=0.008, seg=1)
    return finish(P, x)


# ---------------- 14. 電池（セルの組・箱）：収縮チューブで包んだ組・上下の絶縁板・ニッケルの帯・表示の帯 ----------------
def battery_box_cell():
    P = "KIT_battery_box-cell"
    x = kit_x(P, next_x())
    drop(P)

    def rrect(h, r):
        q = []
        for cx, cy, a0 in ((h - r, h - r, 0.0), (-h + r, h - r, math.pi / 2), (-h + r, -h + r, math.pi), (h - r, -h + r, math.pi * 1.5)):
            q += [(cx + r * math.cos(a0 + math.pi / 2 * i / 4), cy + r * math.sin(a0 + math.pi / 2 * i / 4)) for i in range(5)]
        return q

    def wrap(bm):
        g = 0.035
        q = rrect(0.5, 0.14)
        # 正面と背面の真ん中（2本のセルの境）の溝
        out = q[:5] + [(g, 0.5), (0, 0.5 - g), (-g, 0.5)] + q[5:15] + [(-g, -0.5), (0, -0.5 + g), (g, -0.5)] + q[15:]
        prism(bm, out, -0.5, 0.5, 'XY')
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.normal_update()
        bmesh.ops.inset_region(bm, faces=[f for f in bm.faces if f.normal.z > 0.5], thickness=0.07, depth=-0.03, use_even_offset=True)
        bm.normal_update()
        bmesh.ops.inset_region(bm, faces=[f for f in bm.faces if f.normal.z < -0.5 and f.calc_center_median().z < -0.49], thickness=0.07, depth=-0.03, use_even_offset=True)
    obj(P, C, M['white'], wrap, bevel=0.025, seg=2, angle=30)
    obj(P + "__STRIP", C, M['metal'], lambda bm: [box(bm, (0.7, 0.2, 0.014), (0, 0, sz * 0.474)) for sz in (-1, 1)], bevel=0.004, seg=1)
    obj(P + "__WELD", C, M['dark'], lambda bm: [merge(bm, lambda b, sx=sx, sy=sy: (cyl(b, 0.022, 0.481, 0.484, 8), bmesh.ops.translate(b, verts=b.verts, vec=(sx, sy, 0))))
                                                for sx in (-0.3, -0.2, 0.2, 0.3) for sy in (-0.04, 0.04)], smooth=True, angle=60)
    obj(P + "__ACC", C, M['blue'], lambda bm: prism(bm, rrect(0.506, 0.146), -0.16, -0.04, 'XY'), bevel=0.006, seg=1, angle=50)
    return finish(P, x)


# ---------------- 15. 接続部（円柱）：軸をつなぐ金属の継手・締め付けの溝・止めねじ（新しい形） ----------------
def connector_cylinder():
    P = "KIT_connector_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    prof = [(0, -0.9), (0.16, -0.9), (0.16, -1.0), (0.46, -1.0), (0.5, -0.96), (0.5, -0.62), (0.47, -0.6), (0.47, -0.54), (0.5, -0.52), (0.5, 0.52), (0.47, 0.54), (0.47, 0.6), (0.5, 0.62),
            (0.5, 0.96), (0.46, 1.0), (0.16, 1.0), (0.16, 0.9), (0, 0.9)]
    obj(P, C, M['white'], lambda bm: lathe(bm, prof, 48), smooth=True, angle=35)
    obj(P + "__SCREW", C, M['dark'], lambda bm: [merge(bm, lambda b, z=z: (lathe(b, [(0, 0.0), (0.07, 0.0), (0.07, 0.03), (0, 0.03)], 6), bmesh.ops.transform(b, matrix=Matrix.Translation((0, 0.475, z)) @ ROT_FRONT, verts=b.verts)))
                                                 for z in (-0.8, 0.8)], bevel=0.006, seg=1)
    obj(P + "__BORE", C, M['dark'], lambda bm: (cyl(bm, 0.155, -0.95, -0.9, 24), cyl(bm, 0.155, 0.9, 0.95, 24)), smooth=True, angle=40)
    return finish(P, x)


# ---------------- 16. 接続部（箱）：金属の継手のブロック・正面の溝・上の面の六角穴付きボルト（ボルトは比率を保つ。新しい形） ----------------
def connector_box():
    P = "KIT_connector_box"
    x = kit_x(P, next_x())
    drop(P)
    blk = obj(P, C, M['white'], lambda bm: box(bm, (1.0, 1.0, 1.0), (0, 0, 0)), bevel=0.04, seg=2, angle=30)
    boolean_cut(blk, [cutter("CUT_conn_slot", lambda bm: box(bm, (1.2, 0.2, 0.18), (0, 0.5, 0)))])
    for i, sx in enumerate((-0.28, 0.28)):
        obj(P + f"__BOLT{i}_U", C, M['metal'], lambda bm, sx=sx: lathe(bm, [(0, 0.5), (0.13, 0.5), (0.13, 0.56), (0.11, 0.58), (0, 0.58)], 6) or bmesh.ops.translate(bm, verts=bm.verts, vec=(sx, 0, 0)),
            bevel=0.006, seg=1)
        obj(P + f"__SOCK{i}_U", C, M['dark'], lambda bm, sx=sx: lathe(bm, [(0, 0.578), (0.055, 0.578), (0.055, 0.583), (0, 0.583)], 6) or bmesh.ops.translate(bm, verts=bm.verts, vec=(sx, 0, 0)),
            smooth=False)
    return finish(P, x)


# ---------------- 17. 推進ユニット（箱）：四角い枠と丸いダクト・2枚の羽根・モーター・入口の光る輪（新しい形） ----------------
def thruster_box():
    P = "KIT_thruster_box"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: square_hole(bm, 0.5, 0.44, -0.5, 0.5, 64), bevel=0.03, seg=2, angle=30)

    def motor(bm):
        lathe(bm, [(0, -0.3), (0.12, -0.3), (0.13, -0.27), (0.13, 0.08), (0.11, 0.1), (0, 0.1)], 28)
        for i in range(4):
            bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Rotation(TAU * i / 4 + math.pi / 4, 4, 'Z') @ Matrix.Translation((0.29, 0, -0.36)) @ Matrix.Diagonal((0.32, 0.05, 0.08, 1.0)))
    obj(P + "__MOTOR", C, M['metal'], motor, bevel=0.008, seg=1, angle=30)
    obj(P + "__FAN", C, M['dark'], lambda bm: [bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Rotation(a, 4, 'Z') @ Matrix.Translation((0.23, 0, 0.17)) @ Matrix.Rotation(0.3, 4, 'X') @ Matrix.Diagonal((0.38, 0.1, 0.016, 1.0)))
                                               for a in (0.0, math.pi)] + [cone(bm, 0.06, 0.015, 0.12, 0.24, 16)], bevel=0.005, seg=1, angle=30)
    obj(P + "__ACC", C, M['blue'], lambda bm: ring(bm, 0.47, 0.445, 0.49, 0.502, 56), smooth=True, angle=60)
    return finish(P, x)


hq5 = (caster_cylinder() + handle_box() + fan_cylinder() + fan_box() + reflector_box() + motor_cylinder_gear() + solar_box() + clip_box() + canopy_cylinder()
       + crawler_box() + pump_box() + charger_box() + heater_box_ptc() + battery_box_cell() + connector_cylinder() + connector_box() + thruster_box())
print("HQ5", [(o.name, tri_count([o])) for o in hq5])
