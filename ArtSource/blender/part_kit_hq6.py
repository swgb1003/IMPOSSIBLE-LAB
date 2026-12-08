# IMPOSSIBLE LAB — 部品キット 第6段（2026-12-01、機能 第2弾で足す部品 16 種類。docs/DECISIONS.md D-68）
# part_kit.py → part_kit_hq6.py（hq〜hq5 を含む）の順に実行する。
# 実行（MCP for Blender）：exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq6.py", encoding="utf-8").read())
# どの形も、よく使う品番の実寸の比率で作ってからキットの基準（箱 1、円柱 直径1・高さ2）へ縮める（bake_real）。
# Unity 側では帯の処理をしない（ProductLook.Fits）。ダクトともみ玉だけは、キットの基準のまま作る。
# 通り抜ける板（フィルター）は上下（Z）に抜けるように作る。前や横に向けた板は Unity 側で回す（InventionBuilder.ThroughHoleAxis）。
import bpy, bmesh, math
from mathutils import Vector, Matrix

exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq5.py", encoding="utf-8").read())


def rr(w, d, r, seg=6, cx=0.0, cy=0.0):
    """角を丸めた長方形の輪郭（反時計回り。XY・XZ・YZ のどの面にも使う）。"""
    r = min(r, w * 0.5 - 1e-4, d * 0.5 - 1e-4)
    pts = []
    for (x, y, a0) in ((w / 2 - r, d / 2 - r, 0.0), (-w / 2 + r, d / 2 - r, math.pi / 2), (-w / 2 + r, -d / 2 + r, math.pi), (w / 2 - r, -d / 2 + r, 1.5 * math.pi)):
        for i in range(seg + 1):
            a = a0 + (math.pi / 2) * i / seg
            pts.append((cx + x + r * math.cos(a), cy + y + r * math.sin(a)))
    return pts


def rbox(bm, w, d, z0, z1, r, seg=6, cx=0.0, cy=0.0):
    """角を丸めた箱（上から見て丸い角。上下の縁は bevel で丸める）。"""
    prism(bm, rr(w, d, r, seg, cx, cy), z0, z1, 'XY')


def loft(bm, lo, hi, z0, z1):
    """同じ点の数の輪郭 lo（z0）と hi（z1）をつないだ側面と、上下のふた。"""
    A = [bm.verts.new((x, y, z0)) for x, y in lo]
    B = [bm.verts.new((x, y, z1)) for x, y in hi]
    n = len(lo)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((A[i], A[j], B[j], B[i]))
    caps = [bm.faces.new(list(reversed(A))), bm.faces.new(B)]
    bmesh.ops.triangulate(bm, faces=caps, quad_method='BEAUTY', ngon_method='EAR_CLIP')


def placed(bm, build, m):
    """build で作った形を行列 m で動かして足す。"""
    merge(bm, lambda b: (build(b), bmesh.ops.transform(b, matrix=m, verts=b.verts)))


def rod(bm, p0, p1, r, seg=12, r1=None):
    """p0 から p1 への丸い棒（円すい台）。"""
    a, b = Vector(p0), Vector(p1)
    d = b - a
    q = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    m = Matrix.Translation((a + b) * 0.5) @ q
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r, radius2=r if r1 is None else r1, depth=d.length, matrix=m)


# ---------------- 1. スプリンクラー（円柱）：台・軸・回る頭・3 本の腕と吹き出し口（実寸 直径 1：高さ 0.8） ----------------
def sprinkler_cylinder():
    P = "KIT_sprinkler_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    H = 0.4
    parts = [obj(P, C, M['white'], lambda bm: lathe(bm, [(0, -H), (0.44, -H), (0.5, -H + 0.03), (0.5, -H + 0.07), (0.42, -H + 0.11), (0.14, -H + 0.16), (0.11, -H + 0.2), (0, -H + 0.2)], 48),
                 smooth=True, angle=35)]
    parts.append(obj(P + "__STEM", C, M['metal'], lambda bm: lathe(bm, [(0, -0.2), (0.075, -0.2), (0.075, 0.04), (0.1, 0.06), (0.1, 0.09), (0, 0.09)], 24), smooth=True, angle=35))
    parts.append(obj(P + "__HEAD", C, M['white'], lambda bm: lathe(bm, [(0, 0.08), (0.22, 0.08), (0.25, 0.11), (0.25, 0.2), (0.21, 0.25), (0.1, 0.27), (0, 0.27)], 40), smooth=True, angle=35))

    def arms(bm):
        for i in range(3):
            a = math.tau * i / 3
            c, s = math.cos(a), math.sin(a)
            rod(bm, (0.2 * c, 0.2 * s, 0.17), (0.43 * c, 0.43 * s, 0.24), 0.032, 14)
    parts.append(obj(P + "__ARM", C, M['metal'], arms, bevel=0.004, seg=1, angle=30))

    def tips(bm):
        for i in range(3):
            a = math.tau * i / 3
            c, s = math.cos(a), math.sin(a)
            rod(bm, (0.42 * c, 0.42 * s, 0.235), (0.49 * c, 0.49 * s, 0.27), 0.045, 14, r1=0.025)
    parts.append(obj(P + "__TIP", C, M['dark'], tips, smooth=True, angle=40))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: lathe(bm, [(0, 0.27), (0.08, 0.27), (0.08, 0.29), (0.06, 0.305), (0, 0.305)], 24), smooth=True, angle=40))
    # 台の穴（地面に打ち込む杭の代わりのねじ穴）
    parts.append(obj(P + "__HOLE", C, M['dark'], lambda bm: [merge(bm, lambda b, a=a: (cyl(b, 0.03, -H + 0.085, -H + 0.095, 12),
                                                                                       bmesh.ops.translate(b, verts=b.verts, vec=(0.32 * math.cos(a), 0.32 * math.sin(a), 0))))
                                                             for a in (0.5, 0.5 + math.tau / 3, 0.5 + 2 * math.tau / 3)], smooth=True, angle=40))
    bake_real(parts, (1.0, 1.0, 1.0 / H))
    return finish(P, x)


# ---------------- 2. ダクト（円柱）：じゃばらの管・両端の口金とバンド（キットの基準のまま。両端は Unity の帯の処理で実寸を保つ） ----------------
def duct_cylinder():
    P = "KIT_duct_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    N = 24
    out = [(0.47, -1.0), (0.47, -0.86)]
    for i in range(N):
        z0 = -0.84 + 1.68 * i / N
        z1 = -0.84 + 1.68 * (i + 0.5) / N
        out += [(0.44, z0), (0.5, z0 + 0.012), (0.5, z1 - 0.012), (0.44, z1)]
    out += [(0.44, 0.84), (0.47, 0.86), (0.47, 1.0)]
    prof = out + [(0.41, 1.0), (0.41, -1.0), out[0]]
    obj(P, C, M['white'], lambda bm: lathe(bm, prof, 28), smooth=True, angle=50)
    obj(P + "__IN", C, M['dark'], lambda bm: cyl(bm, 0.405, -0.995, 0.995, 32, caps=False), smooth=True, angle=60,
        fix=lambda bm: bmesh.ops.reverse_faces(bm, faces=bm.faces))
    obj(P + "__BAND", C, M['metal'], lambda bm: [ring(bm, 0.485, 0.46, z0, z0 + 0.07, 40) for z0 in (-0.96, 0.89)], bevel=0.005, seg=1, angle=30)
    return finish(P, x)


# ---------------- 3. 吸い込み口（箱）：前が低い外殻・底の吸い口・前後の毛・後ろの首と車輪（実寸 幅 1：奥行き 0.28：高さ 0.16） ----------------
def suction_inlet_box():
    P = "KIT_suction_inlet_box"
    x = kit_x(P, next_x())
    drop(P)
    side = [(-0.14, -0.08), (0.14, -0.08), (0.14, -0.035), (0.12, 0.0), (0.04, 0.045), (-0.06, 0.06), (-0.14, 0.06)]
    parts = [obj(P, C, M['white'], lambda bm: prism(bm, side, -0.47, 0.47, 'YZ'), bevel=0.012, seg=2, angle=25)]
    parts.append(obj(P + "__BUMP", C, M['rubber'], lambda bm: [prism(bm, [(y * 0.96, z * 0.92) for y, z in side], sx - 0.03, sx + 0.03, 'YZ') for sx in (-0.47, 0.47)],
                     bevel=0.01, seg=2, angle=25))
    parts.append(obj(P + "__SLOT", C, M['dark'], lambda bm: box(bm, (0.86, 0.07, 0.006), (0, 0.025, -0.081)), smooth=False))
    parts.append(obj(P + "__BRISTLE", C, M['rubber'], lambda bm: [box(bm, (0.88, 0.014, 0.018), (0, sy, -0.086)) for sy in (0.105, -0.06)], bevel=0.003, seg=1))
    # 首：後ろの上から、斜め後ろへ出る管（外形の中に収める）と、口の暗い穴
    parts.append(obj(P + "__NECK", C, M['metal'], lambda bm: (rod(bm, (0, 0.0, 0.035), (0, -0.135, 0.05), 0.042, 28), rod(bm, (0, -0.11, 0.048), (0, -0.14, 0.051), 0.047, 28)),
                     bevel=0.004, seg=1, angle=35))
    parts.append(obj(P + "__BORE", C, M['dark'], lambda bm: rod(bm, (0, -0.135, 0.0505), (0, -0.142, 0.0512), 0.03, 24), smooth=False))
    parts.append(obj(P + "__WHEEL", C, M['dark'], lambda bm: [cyl_x(bm, 0.03, sx - 0.018, sx + 0.018, 16, y=-0.11, z=-0.055) for sx in (-0.33, 0.33)], bevel=0.004, seg=1))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: placed(bm, lambda b: box(b, (0.5, 0.012, 0.006), (0, 0, 0)),
                                                                 Matrix.Translation((0, 0.08, 0.026)) @ Matrix.Rotation(0.51, 4, 'X')), smooth=False))
    bake_real(parts, (1.0, 1.0 / 0.28, 1.0 / 0.16))
    return finish(P, x)


# ---------------- 4. フィルター（箱・上下に抜ける）：ひだを折った濾材・樹脂の枠・押さえの格子（実寸 1：1：厚み 0.16） ----------------
def filter_box():
    P = "KIT_filter_box"
    x = kit_x(P, next_x())
    drop(P)
    N, T = 26, 0.012

    def media(bm):
        top = [(-0.45 + 0.9 * i / N, 0.065 if i % 2 == 0 else -0.065) for i in range(N + 1)]
        pts = top + [(px, pz - T) for (px, pz) in reversed(top)]       # 下の線は上の線を T だけ下げる（交差させない。交差すると面が裏返る）
        prism(bm, pts, -0.45, 0.45, 'XZ')
    parts = [obj(P, C, M['white'], media, smooth=False)]
    parts.append(obj(P + "__FRAME", C, M['white'], lambda bm: [box(bm, s, l) for s, l in (((1.0, 0.05, 0.16), (0, 0.475, 0)), ((1.0, 0.05, 0.16), (0, -0.475, 0)),
                                                                                            ((0.05, 0.9, 0.16), (0.475, 0, 0)), ((0.05, 0.9, 0.16), (-0.475, 0, 0)))],
                     bevel=0.012, seg=2, angle=30))
    parts.append(obj(P + "__GRID", C, M['dark'], lambda bm: [box(bm, (0.012, 0.92, 0.012), (gx, 0, sz)) for gx in (-0.3, 0.0, 0.3) for sz in (0.074, -0.074)]
                     + [box(bm, (0.92, 0.012, 0.012), (0, gy, sz)) for gy in (-0.3, 0.0, 0.3) for sz in (0.074, -0.074)], smooth=False))
    parts.append(obj(P + "__TAB", C, M['dark'], lambda bm: box(bm, (0.16, 0.03, 0.06), (0, 0.515, 0.0)), bevel=0.008, seg=1))
    bake_real(parts, (1.0, 1.0, 1.0 / 0.16))
    return finish(P, x)


# ---------------- 5. 霧化器（円柱）：丸い本体・上の振動板・霧の出口・光る輪・吸気の溝（実寸 直径 1：高さ 0.75） ----------------
def atomizer_cylinder():
    P = "KIT_atomizer_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    H = 0.375
    parts = [obj(P, C, M['white'], lambda bm: lathe(bm, [(0, -H), (0.44, -H), (0.5, -H + 0.05), (0.5, 0.17), (0.47, 0.23), (0.36, 0.26), (0.2, 0.27), (0, 0.27)], 56),
                 smooth=True, angle=35)]
    parts.append(obj(P + "__DISC", C, M['metal'], lambda bm: lathe(bm, [(0, 0.27), (0.2, 0.27), (0.2, 0.285), (0, 0.29)], 40), smooth=True, angle=40))
    parts.append(obj(P + "__OUT", C, M['white'], lambda bm: ring(bm, 0.15, 0.11, 0.27, H, 40), bevel=0.01, seg=2, angle=30))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: ring(bm, 0.43, 0.39, 0.248, 0.262, 56), smooth=True, angle=60))

    def slots(bm):
        for i in range(16):
            a = math.tau * i / 16
            placed(bm, lambda b: box(b, (0.012, 0.03, 0.18), (0, 0, 0)), Matrix.Translation((0.495 * math.cos(a), 0.495 * math.sin(a), -0.17)) @ Matrix.Rotation(a, 4, 'Z'))
    parts.append(obj(P + "__VENT", C, M['dark'], slots, smooth=False))
    bake_real(parts, (1.0, 1.0, 1.0 / H))
    return finish(P, x)


# ---------------- 6. ブラシ（箱）：持ち手の台・すべり止め・毛の束（実寸 幅 1：奥行き 0.25：高さ 0.2） ----------------
def brush_box():
    P = "KIT_brush_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: rbox(bm, 1.0, 0.25, -0.01, 0.1, 0.06), bevel=0.02, seg=3, angle=30)]
    parts.append(obj(P + "__GRIP", C, M['rubber'], lambda bm: rbox(bm, 0.66, 0.1, 0.095, 0.104, 0.04), bevel=0.003, seg=1))
    parts.append(obj(P + "__BASE", C, M['dark'], lambda bm: rbox(bm, 0.96, 0.22, -0.03, -0.008, 0.05), bevel=0.004, seg=1))

    def tufts(bm):
        for i in range(18):
            for j, sy in enumerate((-0.07, 0.0, 0.07)):
                sx = -0.43 + 0.86 * i / 17 + (0.024 if j == 1 else 0.0)
                if abs(sx) > 0.45:
                    continue
                merge(bm, lambda b, sx=sx, sy=sy: (cone(b, 0.016, 0.019, -0.1, -0.03, 8), bmesh.ops.translate(b, verts=b.verts, vec=(sx, sy, 0))))
    parts.append(obj(P + "__BRISTLE", C, M['rubber'], tufts, smooth=True, angle=50))
    bake_real(parts, (1.0, 4.0, 5.0))
    return finish(P, x)


# ---------------- 7. モップ・ワイパー（箱）：布のパッド・押さえの板・首振りの継ぎ手（実寸 幅 1：奥行き 0.4：高さ 0.1） ----------------
def wiper_box():
    P = "KIT_wiper_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: rbox(bm, 1.0, 0.4, -0.05, -0.016, 0.07), bevel=0.012, seg=3, angle=30)]
    parts.append(obj(P + "__PLATE", C, M['white'], lambda bm: rbox(bm, 0.94, 0.34, -0.018, 0.0, 0.06), bevel=0.006, seg=2, angle=30))
    parts.append(obj(P + "__CLAMP", C, M['dark'], lambda bm: [rbox(bm, 0.05, 0.3, -0.004, 0.006, 0.02, cx=sx) for sx in (-0.4, 0.4)], bevel=0.003, seg=1))
    parts.append(obj(P + "__JOINT", C, M['dark'], lambda bm: (rbox(bm, 0.14, 0.1, 0.0, 0.022, 0.03), cyl_x(bm, 0.017, -0.045, 0.045, 16, y=0.0, z=0.032)), bevel=0.004, seg=1))
    parts.append(obj(P + "__POLE", C, M['metal'], lambda bm: rod(bm, (0, 0, 0.03), (0, -0.02, 0.05), 0.016, 16), smooth=True, angle=40))
    bake_real(parts, (1.0, 2.5, 10.0))
    return finish(P, x)


# ---------------- 8. ローラー（円柱・横倒し）：やわらかい巻き・両端の受け・軸（実寸 直径 1：長さ 3.2） ----------------
def roller_cylinder():
    P = "KIT_roller_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    L = 1.6
    parts = [obj(P, C, M['white'], lambda bm: lathe(bm, [(0.3, -L + 0.12), (0.46, -L + 0.12), (0.5, -L + 0.18), (0.5, L - 0.18), (0.46, L - 0.12), (0.3, L - 0.12)], 48),
                 smooth=True, angle=40)]
    parts.append(obj(P + "__CAP", C, M['white'], lambda bm: [lathe(bm, [(0, z0), (0.36, z0), (0.4, z0 + sgn * 0.04), (0.4, z0 + sgn * 0.1), (0, z0 + sgn * 0.1)], 40)
                                                            for z0, sgn in ((-L + 0.02, 1), (L - 0.02, -1))], smooth=True, angle=35,
                     fix=lambda bm: bmesh.ops.recalc_face_normals(bm, faces=bm.faces)))
    parts.append(obj(P + "__AXLE", C, M['metal'], lambda bm: cyl(bm, 0.08, -L, L, 20), bevel=0.01, seg=1))
    parts.append(obj(P + "__SEAM", C, M['dark'], lambda bm: [ring(bm, 0.502, 0.49, z, z + 0.012, 48) for z in (-0.9, 0.0, 0.9)], smooth=True, angle=60))
    bake_real(parts, (1.0, 1.0, 1.0 / L))
    return finish(P, x)


# ---------------- 9. ディスペンサー（箱）：本体・上のホッパー受け・回転の羽根が見える窓・前の出口・光る点（実寸 1：1：1.2） ----------------
def dispenser_box():
    P = "KIT_dispenser_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: rbox(bm, 1.0, 1.0, -0.6, 0.46, 0.14), bevel=0.04, seg=3, angle=30)]
    parts.append(obj(P + "__COLLAR", C, M['white'], lambda bm: [box(bm, s, l) for s, l in (((0.72, 0.07, 0.14), (0, 0.325, 0.53)), ((0.72, 0.07, 0.14), (0, -0.325, 0.53)),
                                                                                            ((0.07, 0.58, 0.14), (0.325, 0, 0.53)), ((0.07, 0.58, 0.14), (-0.325, 0, 0.53)))],
                     bevel=0.015, seg=2, angle=30))
    parts.append(obj(P + "__WIN", C, M['glass'], lambda bm: placed(bm, lambda b: rbox(b, 0.46, 0.4, -0.01, 0.01, 0.06), Matrix.Translation((0, 0.505, 0.12)) @ Matrix.Rotation(math.pi / 2, 4, 'X')),
                     smooth=True, angle=40))

    def wheel(bm):
        cyl_y(bm, 0.17, 0.44, 0.49, 32, x=0.0, z=0.12)
        for i in range(6):
            a = math.tau * i / 6
            placed(bm, lambda b: box(b, (0.03, 0.04, 0.17), (0, 0, 0.085)), Matrix.Translation((0, 0.47, 0.12)) @ Matrix.Rotation(a, 4, 'Y'))       # 窓（0.495〜0.515）の後ろ
    parts.append(obj(P + "__WHEEL", C, M['dark'], wheel, bevel=0.004, seg=1, angle=30))
    parts.append(obj(P + "__CHUTE", C, M['dark'], lambda bm: placed(bm, lambda b: rbox(b, 0.34, 0.14, -0.01, 0.01, 0.05), Matrix.Translation((0, 0.505, -0.43)) @ Matrix.Rotation(math.pi / 2, 4, 'X')),
                     smooth=True, angle=40))
    parts.append(obj(P + "__LIP", C, M['metal'], lambda bm: box(bm, (0.4, 0.05, 0.025), (0, 0.49, -0.515)), bevel=0.008, seg=1))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: cyl_y(bm, 0.03, 0.49, 0.508, 16, x=0.34, z=0.36), smooth=True, angle=60))
    parts.append(obj(P + "__FOOT", C, M['rubber'], lambda bm: [merge(bm, lambda b, sx=sx, sy=sy: (cyl(b, 0.06, -0.62, -0.595, 16), bmesh.ops.translate(b, verts=b.verts, vec=(sx, sy, 0))))
                                                             for sx in (-0.36, 0.36) for sy in (-0.36, 0.36)], bevel=0.005, seg=1))
    bake_real(parts, (1.0, 1.0, 1.0 / 1.2))
    return finish(P, x)


# ---------------- 10. ホッパー（箱）：上の四角い胴・下へすぼまる漏斗・出口の首・ふた・残りの量の窓（実寸 1：1：1.1） ----------------
def hopper_box():
    P = "KIT_hopper_box"
    x = kit_x(P, next_x())
    drop(P)
    top = rr(1.0, 1.0, 0.1, 6)
    low = rr(0.3, 0.3, 0.03, 6)

    def body(bm):
        prism(bm, top, 0.0, 0.46, 'XY')
        loft(bm, low, top, -0.42, 0.0)
    parts = [obj(P, C, M['white'], body, bevel=0.015, seg=2, angle=25)]
    parts.append(obj(P + "__NECK", C, M['dark'], lambda bm: lathe(bm, [(0, -0.55), (0.11, -0.55), (0.12, -0.53), (0.12, -0.41), (0, -0.41)], 28), smooth=True, angle=35))
    parts.append(obj(P + "__LID", C, M['white'], lambda bm: rbox(bm, 1.0, 1.0, 0.46, 0.53, 0.1), bevel=0.02, seg=2, angle=30))
    parts.append(obj(P + "__KNOB", C, M['dark'], lambda bm: rbox(bm, 0.3, 0.08, 0.53, 0.55, 0.03), bevel=0.008, seg=1))
    parts.append(obj(P + "__WIN", C, M['glass'], lambda bm: placed(bm, lambda b: rbox(b, 0.1, 0.36, -0.006, 0.006, 0.04), Matrix.Translation((0.3, 0.502, 0.22)) @ Matrix.Rotation(math.pi / 2, 4, 'X')),
                     smooth=True, angle=40))
    parts.append(obj(P + "__TICK", C, M['dark'], lambda bm: [box(bm, (0.05, 0.006, 0.008), (0.39, 0.503, 0.08 + 0.09 * k)) for k in range(4)], smooth=False))
    bake_real(parts, (1.0, 1.0, 1.0 / 1.1))
    return finish(P, x)


# ---------------- 11. 引き出し（箱）：外の箱・少し出た前板・手をかける取っ手・名札の枠（実寸 幅 1：奥行き 1.33：高さ 0.33） ----------------
def drawer_box():
    P = "KIT_drawer_box"
    x = kit_x(P, next_x())
    drop(P)
    D = 0.665
    parts = [obj(P, C, M['white'], lambda bm: box(bm, (1.0, 2 * D - 0.06, 0.33), (0, -0.03, 0)), bevel=0.02, seg=2, angle=30)]
    parts.append(obj(P + "__GAP", C, M['dark'], lambda bm: box(bm, (0.96, 0.01, 0.3), (0, D - 0.06, 0)), smooth=False))
    parts.append(obj(P + "__FRONT", C, M['white'], lambda bm: box(bm, (0.94, 0.05, 0.29), (0, D - 0.025, 0)), bevel=0.012, seg=2, angle=30))
    parts.append(obj(P + "__PULL", C, M['dark'], lambda bm: box(bm, (0.34, 0.02, 0.07), (0, D - 0.004, 0.05)), bevel=0.006, seg=1))
    parts.append(obj(P + "__LIP", C, M['metal'], lambda bm: box(bm, (0.36, 0.018, 0.016), (0, D - 0.004, 0.09)), bevel=0.004, seg=1))
    parts.append(obj(P + "__LABEL", C, M['metal'], lambda bm: [box(bm, s, l) for s, l in (((0.22, 0.012, 0.01), (0, D - 0.003, -0.04)), ((0.22, 0.012, 0.01), (0, D - 0.003, -0.1)),
                                                                                         ((0.01, 0.012, 0.07), (0.11, D - 0.003, -0.07)), ((0.01, 0.012, 0.07), (-0.11, D - 0.003, -0.07)))],
                     smooth=False))
    bake_real(parts, (1.0, 1.0 / 1.33, 1.0 / 0.33))
    return finish(P, x)


# ---------------- 12. ホルダー（箱）：背の板・左右のつかむ爪とゴム・伸びる腕・下の受け・後ろの玉継ぎ手（実寸 幅 1：奥行き 0.44：高さ 0.67） ----------------
def holder_box():
    P = "KIT_holder_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: placed(bm, lambda b: rbox(b, 0.78, 0.48, -0.035, 0.035, 0.08), Matrix.Translation((0, -0.12, 0)) @ Matrix.Rotation(math.pi / 2, 4, 'X')),
                 bevel=0.015, seg=2, angle=30)]
    L = [(0.36, -0.2), (0.5, -0.2), (0.5, 0.2), (0.33, 0.2), (0.33, 0.13), (0.43, 0.13), (0.43, -0.09), (0.36, -0.09)]
    parts.append(obj(P + "__JAW", C, M['white'], lambda bm: [prism(bm, [(sx * px, py) for px, py in (L if sx > 0 else list(reversed(L)))], -0.2, 0.2, 'XY') for sx in (-1, 1)],
                     bevel=0.012, seg=2, angle=30))
    parts.append(obj(P + "__PAD", C, M['rubber'], lambda bm: [box(bm, (0.025, 0.2, 0.36), (sx * 0.418, 0.02, 0)) for sx in (-1, 1)], bevel=0.006, seg=1))
    parts.append(obj(P + "__ARM", C, M['metal'], lambda bm: box(bm, (0.76, 0.05, 0.08), (0, -0.165, 0)), bevel=0.008, seg=1))
    parts.append(obj(P + "__LIP", C, M['rubber'], lambda bm: rbox(bm, 0.34, 0.26, -0.29, -0.235, 0.05, cy=0.03), bevel=0.01, seg=2))
    parts.append(obj(P + "__BALL", C, M['dark'], lambda bm: (cyl_y(bm, 0.09, -0.2, -0.15, 24), placed(bm, lambda b: bmesh.ops.create_uvsphere(b, u_segments=20, v_segments=10, radius=0.06),
                                                                                                      Matrix.Translation((0, -0.205, 0)))), smooth=True, angle=50))
    bake_real(parts, (1.0, 1.0 / 0.44, 1.0 / 0.67))
    return finish(P, x)


# ---------------- 13. プロジェクター（箱）：本体・前のレンズと焦点の輪・光る輪・横の通気口・上のボタン（実寸 1：1：高さ 0.3） ----------------
def projector_box():
    P = "KIT_projector_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: rbox(bm, 1.0, 1.0, -0.15, 0.15, 0.16), bevel=0.05, seg=3, angle=30)]
    lx = 0.22
    parts.append(obj(P + "__BARREL", C, M['dark'], lambda bm: cyl_y(bm, 0.12, 0.46, 0.53, 40, x=lx, z=0.0), bevel=0.01, seg=2, angle=30))
    parts.append(obj(P + "__RING", C, M['metal'], lambda bm: ring_y(bm, 0.125, 0.105, 0.47, 0.5, 40, x=lx, z=0.0), bevel=0.004, seg=1, angle=30))
    parts.append(obj(P + "__LENS", C, M['glass'], lambda bm: front_disc(bm, [(0, 0.012), (0.06, 0.008), (0.085, 0.0), (0, 0.0)], 32, 0.53, x=lx, z=0.0), smooth=True, angle=60))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: ring_y(bm, 0.1, 0.088, 0.53, 0.536, 40, x=lx, z=0.0), smooth=True, angle=60))
    parts.append(obj(P + "__VENT", C, M['dark'], lambda bm: [box(bm, (0.012, 0.05, 0.16), (sx * 0.5, -0.3 + 0.1 * k, 0.0)) for sx in (-1, 1) for k in range(7)], smooth=False))
    parts.append(obj(P + "__BTN", C, M['dark'], lambda bm: [merge(bm, lambda b, bx=bx: (cyl(b, 0.04, 0.15, 0.162, 20), bmesh.ops.translate(b, verts=b.verts, vec=(bx, -0.25, 0))))
                                                            for bx in (-0.28, -0.16, -0.04)], smooth=True, angle=50))
    parts.append(obj(P + "__FOOT", C, M['rubber'], lambda bm: [merge(bm, lambda b, sx=sx, sy=sy: (cyl(b, 0.05, -0.17, -0.15, 16), bmesh.ops.translate(b, verts=b.verts, vec=(sx, sy, 0))))
                                                             for sx in (-0.38, 0.38) for sy in (-0.38, 0.38)], bevel=0.004, seg=1))
    bake_real(parts, (1.0, 1.0, 1.0 / 0.3))
    return finish(P, x)


# ---------------- 14. 座面（箱）：ふくらんだクッション・縁のパイピング・下の板・留めボタン（実寸 1：1：厚み 0.1） ----------------
def seat_box():
    P = "KIT_seat_box"
    x = kit_x(P, next_x())
    drop(P)
    def cushion(bm):
        rbox(bm, 0.98, 0.98, -0.03, 0.04, 0.1, 8)
        # 上面のふくらみ（つぶした球）
        placed(bm, lambda b: bmesh.ops.create_uvsphere(b, u_segments=32, v_segments=10, radius=0.5), Matrix.Translation((0, 0, 0.03)) @ Matrix.Diagonal((0.86, 0.86, 0.04, 1.0)))
    parts = [obj(P, C, M['white'], cushion, bevel=0.028, seg=5, angle=25)]
    parts.append(obj(P + "__PIPE", C, M['dark'], lambda bm: prism(bm, rr(0.995, 0.995, 0.105, 8), 0.004, 0.012, 'XY'), smooth=True, angle=40))
    parts.append(obj(P + "__BASE", C, M['dark'], lambda bm: rbox(bm, 0.94, 0.94, -0.05, -0.03, 0.08), bevel=0.004, seg=1))
    parts.append(obj(P + "__BTN", C, M['dark'], lambda bm: [merge(bm, lambda b, sx=sx, sy=sy: (cyl(b, 0.018, 0.042, 0.049, 16), bmesh.ops.translate(b, verts=b.verts, vec=(sx, sy, 0))))   # ふくらみに少し埋める
                                                            for sx in (-0.2, 0.2) for sy in (-0.2, 0.2)], smooth=True, angle=50))
    bake_real(parts, (1.0, 1.0, 10.0))
    return finish(P, x)


# ---------------- 15. 背もたれ（箱）：体に沿って曲がった殻・前のクッション・腰の当て（実寸 幅 1：厚み 0.1：高さ 1.07） ----------------
def backrest_box():
    P = "KIT_backrest_box"
    x = kit_x(P, next_x())
    drop(P)
    N = 16

    def band(x0, x1, yb, t):
        """x0〜x1 で、背中側 y = yb + 0.03 (x/0.5)²、厚み t の曲がった帯の輪郭（XY）。"""
        xs = [x0 + (x1 - x0) * i / N for i in range(N + 1)]
        back = [(sx, yb + 0.03 * (sx / 0.5) ** 2) for sx in xs]
        front = [(sx, y + t) for sx, y in reversed(back)]
        return back + front
    def cushion(bm):
        prism(bm, band(-0.46, 0.46, -0.015, 0.04), -0.47, 0.44, 'XY')
        prism(bm, band(-0.38, 0.38, 0.02, 0.018), -0.3, -0.1, 'XY')         # 腰の当て
    parts = [obj(P, C, M['white'], cushion, bevel=0.016, seg=3, angle=25)]
    parts.append(obj(P + "__SHELL", C, M['white'], lambda bm: prism(bm, band(-0.5, 0.5, -0.045, 0.03), -0.535, 0.535, 'XY'), bevel=0.012, seg=2, angle=25))
    parts.append(obj(P + "__SEAM", C, M['dark'], lambda bm: prism(bm, band(-0.465, 0.465, -0.016, 0.042), 0.0, 0.008, 'XY'), smooth=False))
    bake_real(parts, (1.0, 10.0, 1.0 / 1.07))
    return finish(P, x)


# ---------------- 16. もみ玉（球）：丸い玉と、まわりの小さな突起（キットの基準のまま。球は同じ比率で縮む） ----------------
def massage_ball_sphere():
    P = "KIT_massage_ball_sphere"
    x = kit_x(P, next_x())
    drop(P)
    def ball(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=40, v_segments=20, radius=0.46)
        nubs(bm)

    def nubs(bm):
        n = 40
        g = math.pi * (3 - math.sqrt(5))
        for i in range(n):
            zz = 1 - 2 * (i + 0.5) / n
            r = math.sqrt(1 - zz * zz)
            v = Vector((r * math.cos(g * i), r * math.sin(g * i), zz))
            q = v.to_track_quat('Z', 'Y').to_matrix().to_4x4()
            placed(bm, lambda b: lathe(b, [(0, 0.0), (0.065, 0.0), (0.055, 0.025), (0.03, 0.04), (0, 0.045)], 14), Matrix.Translation(v * 0.445) @ q)
    obj(P, C, M['white'], ball, smooth=True, angle=60)
    return finish(P, x)


hq6 = (sprinkler_cylinder() + duct_cylinder() + suction_inlet_box() + filter_box() + atomizer_cylinder() + brush_box() + wiper_box() + roller_cylinder()
       + dispenser_box() + hopper_box() + drawer_box() + holder_box() + projector_box() + seat_box() + backrest_box() + massage_ball_sphere())
print("HQ6", [(o.name, tri_count([o])) for o in hq6 if "__" not in o.name])
