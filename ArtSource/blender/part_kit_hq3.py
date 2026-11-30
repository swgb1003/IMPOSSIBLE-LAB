# IMPOSSIBLE LAB — 部品キットの作り込み 第3段（2026-12-01、いまの部品の作り直し：よく使われる順の 6〜12）
# part_kit.py → part_kit_hq.py → part_kit_hq2.py のあとに実行する（kit_x・finish・add_mesh・front_text・rect_ring を使う）。
# 実行（MCP for Blender）：exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq3.py", encoding="utf-8").read())
import bpy, bmesh, math
from mathutils import Vector, Matrix

exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq2.py", encoding="utf-8").read())


def merge(bm, build):
    """build(sub) で作った形を bm に足す。"""
    sub = bmesh.new()
    build(sub)
    me = bpy.data.meshes.new("tmp")
    sub.to_mesh(me)
    sub.free()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)


def screws_front(bm, pts, y, r=0.03):
    """正面（+Y）の皿ねじ（十字の溝は省く）。pts は (x, z)。"""
    for (sx, sz) in pts:
        merge(bm, lambda b, sx=sx, sz=sz: (lathe(b, [(0, 0.0), (r, 0.0), (r * 0.85, r * 0.35), (0, r * 0.45)], 12),
                                           bmesh.ops.transform(b, matrix=Matrix.Translation((sx, y, sz)) @ Matrix.Rotation(-math.pi / 2, 4, 'X'), verts=b.verts)))


# ---------------- 6. 板（箱）：縁を残した浅いくぼみと、角の皿ねじ ----------------
def panel_box():
    P = "KIT_panel_box"
    x = kit_x(P, 240.0)
    drop(P)

    def plate(bm):
        box(bm, (1.0, 1.0, 1.0), (0, 0, 0))
        bm.normal_update()
        faces = [f for f in bm.faces if abs(f.normal.y) > 0.5]
        bmesh.ops.inset_individual(bm, faces=faces, thickness=0.09, depth=-0.04, use_even_offset=True)
    obj(P, C, M['white'], plate, bevel=0.02, seg=2, angle=30)
    obj(P + "__SCREW", C, M['metal'], lambda bm: (screws_front(bm, [(sx, sz) for sx in (-0.455, 0.455) for sz in (-0.455, 0.455)], 0.5, 0.026),
                                                    [bmesh.ops.scale(bm, vec=(1, 1, 1), verts=bm.verts)]), smooth=True, angle=40)
    return finish(P, x)


# ---------------- 7. 照明（円柱）：下に乳白のレンズと反射の輪、上に放熱のひれ ----------------
def light_cylinder():
    P = "KIT_light_cylinder"
    x = kit_x(P, 242.0)
    drop(P)
    # 胴（素材の色）：上の肩を丸め、下は少し絞る
    obj(P, C, M['white'], lambda bm: lathe(bm, [(0, 0.82), (0.42, 0.82), (0.47, 0.78), (0.5, 0.68), (0.5, -0.7), (0.48, -0.86), (0.4, -0.9), (0, -0.9)], 48),
        smooth=True, angle=35)
    # 放熱のひれ（暗い金属）：上の面に平行な 7 枚（円に収まる長さ）
    def fins(bm):
        for i in range(7):
            yy = -0.3 + i * 0.1
            L = 2 * math.sqrt(max(0.0, 0.4 ** 2 - yy ** 2))
            box(bm, (L, 0.03, 0.15), (0, yy, 0.895))
        cyl(bm, 0.4, 0.8, 0.83, 40)                              # ひれの台
    obj(P + "__FIN", C, M['dark'], fins, bevel=0.008, seg=1, angle=30)
    # 反射の輪（金属）とレンズ（機能の色）
    obj(P + "__RIM", C, M['metal'], lambda bm: ring(bm, 0.42, 0.33, -0.96, -0.88, 48), smooth=True, angle=40)
    # レンズ（下の面）と、横から光って見える下の縁の帯（機能の色）
    obj(P + "__ACC", C, M['blue'], lambda bm: (lathe(bm, [(0, -0.92), (0.2, -0.935), (0.33, -0.95), (0.33, -0.9), (0, -0.9)], 48),
                                               ring(bm, 0.505, 0.49, -0.62, -0.52, 48)), smooth=True, angle=60)
    return finish(P, x)


# ---------------- 8. 本体（円柱）：ふたの継ぎ目・横の通気口・ふたのボタンと光る輪・ゴムの足 ----------------
def body_cylinder():
    P = "KIT_body_cylinder"
    x = kit_x(P, 244.0)
    drop(P)
    # 胴：上の継ぎ目（溝）の下まで。外側の帯の中で角を丸める
    can = [(0, -1.0), (0.44, -1.0), (0.48, -0.985), (0.5, -0.95), (0.5, 0.72), (0.485, 0.74), (0.485, 0.78), (0, 0.78)]
    body = obj(P, C, M['white'], lambda bm: lathe(bm, can, 56), smooth=True, angle=35)
    # 横の通気口（胴を細長く切り欠く。正面の左右）
    def vents(bm):
        for i in range(6):
            a = -0.55 + i * 0.22
            m = Matrix.Rotation(a, 4, 'Z') @ Matrix.Translation((0, 0.5, -0.1))
            bmesh.ops.create_cube(bm, size=1.0, matrix=m @ Matrix.Diagonal((0.035, 0.06, 0.9, 1.0)))
    boolean_cut(body, [cutter("CUT_bodycyl_vent", vents)])
    # ふた（素材の色）：継ぎ目の上。上の面の真ん中をくぼませる
    lid = [(0, 0.86), (0.22, 0.86), (0.24, 0.9), (0.41, 0.9), (0.47, 0.96), (0.5, 0.9), (0.5, 0.8), (0.47, 0.79), (0, 0.79)]
    obj(P + "__LID", C, M['white'], lambda bm: lathe(bm, [(0, 0.79), (0.47, 0.79), (0.5, 0.82), (0.5, 0.93), (0.47, 0.985), (0.42, 1.0), (0.26, 1.0), (0.24, 0.97), (0, 0.97)], 56),
        smooth=True, angle=35)
    # ボタン（暗い樹脂）と光る輪（機能の色）：ふたの真ん中。比率を保つ
    obj(P + "__BTN_U", C, M['dark'], lambda bm: lathe(bm, [(0, 0.995), (0.13, 0.995), (0.15, 0.98), (0.15, 0.96), (0, 0.96)], 32), smooth=True, angle=40)
    obj(P + "__ACC_U", C, M['blue'], lambda bm: ring(bm, 0.2, 0.17, 0.965, 0.978, 40), smooth=True, angle=60)
    # ゴムの足（下の輪）
    obj(P + "__FOOT", C, M['rubber'], lambda bm: ring(bm, 0.42, 0.3, -1.02, -0.99, 40), smooth=True, angle=40)
    return finish(P, x)


# ---------------- 9. 緩衝材（球）：ゴムの玉・取り付けの台 ----------------
def cushion_sphere():
    P = "KIT_cushion_sphere"
    x = kit_x(P, 246.0)
    drop(P)
    prof = []
    for i in range(21):                                          # 下を少し平らにした玉
        a = -math.pi / 2 + math.pi * i / 20
        r, z = 0.5 * math.cos(a), 0.5 * math.sin(a)
        prof.append((max(0.0, r), max(z, -0.42)))
    prof[0] = (0.0, -0.42); prof[-1] = (0.0, 0.5)
    obj(P, C, M['white'], lambda bm: lathe(bm, prof, 36), smooth=True, angle=60)   # 下を平らにしたゴムの玉（溝は縞に見えるので付けない）
    obj(P + "__BASE", C, M['metal'], lambda bm: lathe(bm, [(0, -0.5), (0.3, -0.5), (0.32, -0.48), (0.32, -0.43), (0.25, -0.41), (0, -0.41)], 32), smooth=True, angle=40)
    return finish(P, x)


# ---------------- 10. 容器（箱）：ふた・縦の補強・正面の留め金・横の取っ手 ----------------
def container_box():
    P = "KIT_container_box"
    x = kit_x(P, 248.0)
    drop(P)

    def tub(bm):
        box(bm, (1.0, 1.0, 0.86), (0, 0, -0.07))                 # 胴：z -0.5〜0.36
        # 縦の補強（左右の面と正面の外側の帯）
        for sx in (-0.5, 0.5):
            for sy in (-0.3, 0.3):
                box(bm, (0.03, 0.06, 0.8), (sx, sy, -0.08))
        for sx in (-0.32, 0.32):
            for sy in (-0.5, 0.5):
                box(bm, (0.06, 0.03, 0.8), (sx, sy, -0.08))
    obj(P, C, M['white'], tub, bevel=0.025, seg=2, angle=30)

    def lid(bm):
        box(bm, (1.04, 1.04, 0.1), (0, 0, 0.41))                 # ふた：z 0.36〜0.46（少し張り出す）
        box(bm, (0.9, 0.9, 0.05), (0, 0, 0.475))                 # 上の面の段
    obj(P + "__LID", C, M['white'], lid, bevel=0.02, seg=2, angle=30)

    # 正面の留め金（暗い樹脂）：比率を保つ（容器の高さを 1 とした寸法）
    def latch(bm):
        for sx in (-0.42, 0.42):
            box(bm, (0.16, 0.05, 0.22), (sx, 0.55, 0.3))
            box(bm, (0.12, 0.05, 0.06), (sx, 0.55, 0.43))
    obj(P + "__LATCH_U", C, M['dark'], latch, bevel=0.015, seg=2, angle=30)

    # 横の取っ手（くぼみの上のつまみ。暗い樹脂）
    def handles(bm):
        for sx in (-1, 1):
            box(bm, (0.05, 0.36, 0.05), (sx * 0.53, 0, 0.2))
            for sy in (-0.17, 0.17):
                box(bm, (0.05, 0.04, 0.1), (sx * 0.515, sy, 0.17))
    obj(P + "__HANDLE", C, M['dark'], handles, bevel=0.012, seg=2, angle=30)
    return finish(P, x)


# ---------------- 11. 推進ユニット（円柱）：ダクト・7枚の羽根・支えの腕・中の駆動部 ----------------
def thruster_cylinder():
    P = "KIT_thruster_cylinder"
    x = kit_x(P, 250.0)
    drop(P)
    # ダクト（素材の色）：入口の縁を丸め、内側は少し絞る
    duct = [(0.42, -1.0), (0.48, -1.0), (0.5, -0.9), (0.5, 0.82), (0.49, 0.94), (0.46, 1.0), (0.43, 0.98), (0.41, 0.85), (0.4, 0.4), (0.41, -0.9), (0.42, -1.0)]
    obj(P, C, M['white'], lambda bm: lathe(bm, duct, 56), smooth=True, angle=35)

    def rotor(bm):
        cyl(bm, 0.1, 0.18, 0.5, 24)                              # 羽根の中心
        for i in range(7):
            a = TAU * i / 7
            m = Matrix.Rotation(a, 4, 'Z') @ Matrix.Translation((0.25, 0, 0.34)) @ Matrix.Rotation(0.5, 4, 'X')
            bmesh.ops.create_cube(bm, size=1.0, matrix=m @ Matrix.Diagonal((0.3, 0.11, 0.018, 1.0)))
    obj(P + "__FAN", C, M['dark'], rotor, bevel=0.01, seg=1, angle=30)

    def stator(bm):
        lathe(bm, [(0, -0.5), (0.13, -0.5), (0.15, -0.4), (0.15, 0.15), (0.12, 0.18), (0, 0.18)], 32)   # 駆動部（中）
        for i in range(3):
            a = TAU * i / 3 + 0.3
            bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Rotation(a, 4, 'Z') @ Matrix.Translation((0.28, 0, -0.25)) @ Matrix.Diagonal((0.28, 0.04, 0.2, 1.0)))
    obj(P + "__STATOR", C, M['metal'], stator, bevel=0.008, seg=1, angle=30)
    # 入口の光る輪（機能の色）
    obj(P + "__ACC", C, M['blue'], lambda bm: ring(bm, 0.47, 0.44, 0.985, 0.998, 56), smooth=True, angle=60)
    return finish(P, x)


# ---------------- 12. 緩衝材（箱）：縫い目で区切ったクッション・縁の玉縁 ----------------
def cushion_box():
    P = "KIT_cushion_box"
    x = kit_x(P, 252.0)
    drop(P)

    def pad(bm):
        # 3つのふくらみ（横に並ぶ）を、縫い目の溝でつなぐ
        n = 3
        w = 1.0 / n
        for i in range(n):
            cx = -0.5 + w * (i + 0.5)
            box(bm, (w - 0.045, 0.96, 0.96), (cx, 0, 0))
        box(bm, (0.98, 0.55, 0.98), (0, 0, 0))                   # 溝の底（つながる芯。縫い目を深く）
    obj(P, C, M['white'], pad, bevel=0.14, seg=4, angle=30)
    return finish(P, x)


hq3 = panel_box() + light_cylinder() + body_cylinder() + cushion_sphere() + container_box() + thruster_cylinder() + cushion_box()
print("HQ3", [(o.name, tri_count([o])) for o in hq3])
