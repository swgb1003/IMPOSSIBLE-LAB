# IMPOSSIBLE LAB — 部品キットの作り込み 第4段（2026-12-01、よく使われる順の 14〜：専用の見た目が無かった形を含む）
# part_kit.py → part_kit_hq3.py（hq・hq2 を含む）のあとに実行する。
# 実行（MCP for Blender）：exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq4.py", encoding="utf-8").read())
# 新しく足す形：KIT_motor_box・KIT_light_box・KIT_frame_cylinder・KIT_speaker_box・KIT_sensor_box
#   （いままでは KIT_any_box・KIT_any_cylinder の素の形で代わりに出ていた）
import bpy, bmesh, math
from mathutils import Vector, Matrix

exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq3.py", encoding="utf-8").read())

ROT_FRONT = Matrix.Rotation(-math.pi / 2, 4, 'X')               # Z 向きの回転体を正面（+Y）向きに


def front_disc(bm, prof, seg, y, x=0.0, z=0.0):
    """Z 向きの回転体の断面 prof を、正面（+Y）向きにして (x, y, z) に置く。"""
    merge(bm, lambda b: (lathe(b, prof, seg), bmesh.ops.transform(b, matrix=Matrix.Translation((x, y, z)) @ ROT_FRONT, verts=b.verts)))


def next_x():
    xs = [o.get("kit_x", 0.0) for o in C.objects]
    return (max(xs) if xs else 0.0) + 1.6


# ---------------- 14. 駆動部（箱）：減速機の箱と後ろのモーター・出力軸・取り付け穴（新しい形） ----------------
def motor_box():
    P = "KIT_motor_box"
    x = kit_x(P, next_x())
    drop(P)

    def gearbox(bm):
        box(bm, (1.0, 0.56, 1.0), (0, 0.22, 0))                 # 減速機の箱：前の 56 %
        box(bm, (0.9, 0.06, 0.9), (0, -0.08, 0))                # 箱とモーターのあいだの段
    obj(P, C, M['white'], gearbox, bevel=0.03, seg=2, angle=30)
    # 後ろのモーター（金属の缶）：Y 向きの円柱
    def can(bm):
        merge(bm, lambda b: (lathe(b, [(0, -0.5), (0.3, -0.5), (0.34, -0.47), (0.35, -0.42), (0.35, -0.1), (0, -0.1)], 40),
                             bmesh.ops.transform(b, matrix=ROT_FRONT, verts=b.verts)))
    obj(P + "__CAN", C, M['metal'], can, smooth=True, angle=40)
    # 出力軸（金属。D カット）と軸受け
    def shaft(bm):
        front_disc(bm, [(0, 0.0), (0.16, 0.0), (0.16, 0.04), (0.12, 0.06), (0, 0.06)], 32, 0.5)
        front_disc(bm, [(0, 0.0), (0.065, 0.0), (0.065, 0.22), (0, 0.22)], 24, 0.5)
        for v in bm.verts:
            if v.co.y > 0.58 and v.co.z > 0.035:
                v.co.z = 0.035
    obj(P + "__SHAFT", C, M['metal'], shaft, smooth=True, angle=40)
    # 取り付け穴（暗い）：正面の四隅
    obj(P + "__HOLE", C, M['dark'], lambda bm: [front_disc(bm, [(0, 0.0), (0.05, 0.0), (0.05, 0.012), (0, 0.012)], 16, 0.5, sx, sz)
                                                 for sx in (-0.38, 0.38) for sz in (-0.38, 0.38)], smooth=True, angle=40)
    # 端子と電線（後ろ）
    obj(P + "__TERM", C, M['dark'], lambda bm: (box(bm, (0.16, 0.06, 0.12), (0, -0.52, 0.22)),
                                                 tube(bm, [(0.04, -0.55, 0.24), (0.06, -0.62, 0.3), (0.1, -0.66, 0.42)], 0.022),
                                                 tube(bm, [(-0.04, -0.55, 0.24), (-0.06, -0.62, 0.3), (-0.1, -0.66, 0.42)], 0.022)), smooth=True, angle=60)
    return finish(P, x)


# ---------------- 15. 姿勢安定（箱）：上の面にジャイロの輪・取り付けの耳 ----------------
def stabilizer_box():
    P = "KIT_stabilizer_box"
    x = kit_x(P, next_x())
    drop(P)

    def shell(bm):
        box(bm, (1.0, 1.0, 0.8), (0, 0, -0.1))
        bm.normal_update()
        top = [f for f in bm.faces if f.normal.z > 0.5]
        bmesh.ops.inset_individual(bm, faces=top, thickness=0.1, depth=-0.04, use_even_offset=True)
        for sx in (-0.56, 0.56):                                 # 取り付けの耳（左右）
            box(bm, (0.14, 0.4, 0.08), (sx, 0, -0.46))
    obj(P, C, M['white'], shell, bevel=0.03, seg=2, angle=30)
    # 耳の穴（暗い）
    obj(P + "__HOLE", C, M['dark'], lambda bm: [merge(bm, lambda b, sx=sx: (cyl(b, 0.04, -0.505, -0.415, 16), bmesh.ops.translate(b, verts=b.verts, vec=(sx, 0, 0))))
                                                 for sx in (-0.58, 0.58)], smooth=True, angle=40)
    # 上の面のジャイロの輪（機能の色）と軸の印
    obj(P + "__ACC", C, M['blue'], lambda bm: (ring(bm, 0.28, 0.24, 0.255, 0.275, 48), ring(bm, 0.16, 0.13, 0.255, 0.275, 40)), smooth=True, angle=60)
    obj(P + "__AXIS", C, M['dark'], lambda bm: (box(bm, (0.4, 0.03, 0.012), (0, 0, 0.275)), box(bm, (0.03, 0.4, 0.012), (0, 0, 0.275))), bevel=0.004, seg=1)
    return finish(P, x)


# ---------------- 16. つかむ部品（箱）：台・2本の指・ゴムの当て・案内のレール ----------------
def gripper_box():
    P = "KIT_gripper_box"
    x = kit_x(P, next_x())
    drop(P)

    def base(bm):
        box(bm, (1.0, 1.0, 0.36), (0, 0, -0.32))                # 台：下の 36 %
        box(bm, (0.86, 0.3, 0.06), (0, 0, -0.11))               # 案内のレール
    obj(P, C, M['white'], base, bevel=0.03, seg=2, angle=30)

    def fingers(bm):
        for sx in (-1, 1):
            box(bm, (0.16, 0.5, 0.62), (sx * 0.3, 0, 0.19))     # 指（金属）
            box(bm, (0.22, 0.3, 0.1), (sx * 0.3, 0, -0.06))     # 指の付け根（レールに乗る）
    obj(P + "__FINGER", C, M['metal'], fingers, bevel=0.02, seg=2, angle=30)
    # 指の内側のゴムの当て（滑り止めの溝つき）
    def pads(bm):
        for sx in (-1, 1):
            for k in range(5):
                box(bm, (0.05, 0.42, 0.075), (sx * 0.195, 0, 0.0 + k * 0.1))
    obj(P + "__PAD", C, M['rubber'], pads, bevel=0.01, seg=1, angle=30)
    obj(P + "__ACC", C, M['blue'], lambda bm: box(bm, (0.5, 0.012, 0.06), (0, 0.505, -0.32)), bevel=0.006, seg=1)
    return finish(P, x)


# ---------------- 17. 加熱（箱）：平たい発熱の板・蛇行する発熱線・角の留め・操作の箱 ----------------
def heater_box():
    P = "KIT_heater_box"
    x = kit_x(P, next_x())
    drop(P)

    def pad(bm):
        box(bm, (1.0, 1.0, 1.0), (0, 0, 0))
        bm.normal_update()
        faces = [f for f in bm.faces if f.normal.y > 0.5]
        bmesh.ops.inset_individual(bm, faces=faces, thickness=0.08, depth=-0.04, use_even_offset=True)
    obj(P, C, M['white'], pad, bevel=0.03, seg=2, angle=30)

    # 蛇行する発熱線（機能の色）：正面のくぼみの中
    def wire(bm):
        pts = []
        rows = 6
        for i in range(rows):
            z = -0.32 + i * (0.64 / (rows - 1))
            xs = (-0.36, 0.36) if i % 2 == 0 else (0.36, -0.36)
            pts += [(xs[0], 0.47, z), (xs[1], 0.47, z)]
        tube(bm, pts, 0.018, 8)
    obj(P + "__ACC", C, M['orange'], wire, smooth=True, angle=60)
    # 角の留め（金属）
    obj(P + "__RIVET", C, M['metal'], lambda bm: [front_disc(bm, [(0, 0.0), (0.03, 0.0), (0.025, 0.015), (0, 0.02)], 12, 0.5, sx, sz)
                                                   for sx in (-0.45, 0.45) for sz in (-0.44, 0.44)], smooth=True, angle=50)
    # 操作の箱と電線（比率を保つ。右下の角）
    obj(P + "__CTRL_U", C, M['dark'], lambda bm: (box(bm, (0.5, 0.3, 0.32), (0.6, 0.62, -0.32)),
                                                  tube(bm, [(0.6, 0.62, -0.5), (0.6, 0.6, -0.62), (0.5, 0.55, -0.72)], 0.05)), smooth=False)   # 面取りすると電線と箱の境で面が交差する
    return finish(P, x)


# ---------------- 18. 冷却（箱）：冷やす面・放熱のひれ・小さなファン ----------------
def cooler_box():
    P = "KIT_cooler_box"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: box(bm, (1.0, 1.0, 0.3), (0, 0, -0.35)), bevel=0.03, seg=2, angle=30)   # 台：下の 30 %
    # 冷やす面（機能の色）：台の下
    obj(P + "__ACC", C, M['blue'], lambda bm: box(bm, (0.84, 0.84, 0.03), (0, 0, -0.505)), bevel=0.01, seg=1)
    # 放熱のひれ（金属）：上に 9 枚
    def fins(bm):
        box(bm, (0.96, 0.96, 0.06), (0, 0, -0.17))
        for i in range(9):
            box(bm, (0.035, 0.96, 0.6), (-0.44 + i * 0.11, 0, 0.16))
    obj(P + "__FIN", C, M['metal'], fins, bevel=0.006, seg=1, angle=30)
    # 小さなファン（暗い）：ひれの上
    def fan(bm):
        box(bm, (0.7, 0.7, 0.08), (0, 0, 0.5))
        bm.normal_update()
    fan_o = obj(P + "__FAN", C, M['dark'], fan, bevel=0.02, seg=2, angle=30)
    hole = cutter("CUT_cooler_fan", lambda bm: cyl(bm, 0.3, 0.42, 0.6, 32))
    boolean_cut(fan_o, [hole])
    obj(P + "__BLADE", C, M['dark'], lambda bm: [bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Rotation(TAU * i / 5, 4, 'Z') @ Matrix.Translation((0.15, 0, 0.5)) @ Matrix.Rotation(0.5, 4, 'X') @ Matrix.Diagonal((0.2, 0.08, 0.012, 1.0)))
                                                  for i in range(5)] + [cyl(bm, 0.08, 0.47, 0.53, 20)], bevel=0.004, seg=1, angle=30)
    return finish(P, x)


# ---------------- 19. 照明（箱）：細長い LED の灯具・乳白の窓・両端のふた・取り付け金具（新しい形） ----------------
def light_box():
    P = "KIT_light_box"
    x = kit_x(P, next_x())
    drop(P)

    def body(bm):
        box(bm, (0.92, 1.0, 1.0), (0, 0, 0))
    obj(P, C, M['white'], body, bevel=0.04, seg=3, angle=30)
    # 両端のふた（暗い樹脂）：外側の帯の中
    obj(P + "__CAP", C, M['dark'], lambda bm: [box(bm, (0.05, 1.02, 1.02), (sx * 0.475, 0, 0)) for sx in (-1, 1)], bevel=0.02, seg=2, angle=30)
    # 乳白の窓（機能の色）：正面
    obj(P + "__ACC", C, M['blue'], lambda bm: box(bm, (0.84, 0.03, 0.7), (0, 0.5, 0)), bevel=0.02, seg=2, angle=30)
    # 取り付け金具（金属）：後ろの左右
    obj(P + "__CLIP", C, M['metal'], lambda bm: [box(bm, (0.08, 0.1, 1.08), (sx * 0.3, -0.52, 0)) for sx in (-1, 1)], bevel=0.01, seg=1)
    return finish(P, x)


# ---------------- 20. 骨組み（円柱）：金属の管・両端のふた・締め付けの輪（新しい形） ----------------
def frame_cylinder():
    P = "KIT_frame_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: lathe(bm, [(0, -0.94), (0.47, -0.94), (0.5, -0.9), (0.5, 0.9), (0.47, 0.94), (0, 0.94)], 40), smooth=True, angle=35)
    # 両端のふた（暗い樹脂）：外側の帯の中
    obj(P + "__CAP", C, M['dark'], lambda bm: (lathe(bm, [(0, -1.0), (0.44, -1.0), (0.5, -0.97), (0.52, -0.92), (0.52, -0.9), (0, -0.9)], 40),
                                               lathe(bm, [(0, 0.9), (0.52, 0.9), (0.52, 0.92), (0.5, 0.97), (0.44, 1.0), (0, 1.0)], 40)), smooth=True, angle=40)
    # 締め付けの輪（金属）：両端の近く
    obj(P + "__CLAMP", C, M['metal'], lambda bm: [ring(bm, 0.535, 0.49, z - 0.03, z + 0.03, 40) for z in (-0.82, 0.82)], smooth=True, angle=40)
    return finish(P, x)


# ---------------- 21. スピーカー（円柱）：網の付いた前面・縁の輪・後ろの磁石 ----------------
def speaker_cylinder():
    P = "KIT_speaker_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: lathe(bm, [(0, -1.0), (0.44, -1.0), (0.48, -0.97), (0.5, -0.9), (0.5, 0.78), (0.49, 0.82), (0, 0.82)], 48), smooth=True, angle=35)
    # 前面の縁（金属）
    obj(P + "__RIM", C, M['metal'], lambda bm: ring(bm, 0.5, 0.43, 0.8, 0.9, 48), smooth=True, angle=40)
    # 網（暗い）：円の中に細い格子
    def grille(bm):
        cyl(bm, 0.43, 0.78, 0.825, 40)
        for i in range(-7, 8):
            v = i * 0.055
            L = 2 * math.sqrt(max(0.0, 0.42 ** 2 - v ** 2))
            if L > 0.05:
                box(bm, (L, 0.014, 0.03), (0, v, 0.84))
                box(bm, (0.014, L, 0.03), (v, 0, 0.84))
    obj(P + "__GRILLE", C, M['dark'], grille, smooth=False)
    # 真ん中のキャップ（機能の色。音が出ているところ）
    obj(P + "__ACC", C, M['blue'], lambda bm: lathe(bm, [(0, 0.88), (0.06, 0.875), (0.1, 0.86), (0.1, 0.84), (0, 0.84)], 24), smooth=True, angle=60)
    return finish(P, x)


# ---------------- 22. スピーカー（箱）：箱の前面に丸い網と縁（網は比率を保つ。新しい形） ----------------
def speaker_box():
    P = "KIT_speaker_box"
    x = kit_x(P, next_x())
    drop(P)
    obj(P, C, M['white'], lambda bm: box(bm, (1.0, 1.0, 1.0), (0, 0, 0)), bevel=0.05, seg=3, angle=30)

    def face(bm):
        front_disc(bm, [(0.3, 0.0), (0.38, 0.0), (0.38, 0.03), (0.34, 0.05), (0.3, 0.04)], 40, 0.5, 0, 0.06)    # 縁の輪
    obj(P + "__RIM_U", C, M['metal'], face, smooth=True, angle=40)

    def grille(bm):
        front_disc(bm, [(0, 0.0), (0.31, 0.0), (0.31, 0.015), (0, 0.015)], 40, 0.5, 0, 0.06)
        for i in range(-5, 6):
            for j in range(-5, 6):
                px, pz = i * 0.05, j * 0.05
                if px * px + pz * pz < 0.27 ** 2:
                    box(bm, (0.022, 0.02, 0.022), (px, 0.52, 0.06 + pz))
    obj(P + "__GRILLE_U", C, M['dark'], grille, smooth=False)
    # 上の小さな表示灯（機能の色）
    obj(P + "__ACC_U", C, M['blue'], lambda bm: front_disc(bm, [(0, 0.0), (0.025, 0.0), (0.025, 0.01), (0, 0.01)], 12, 0.5, 0, -0.36), smooth=True, angle=60)
    return finish(P, x)


# ---------------- 23. センサー（箱）：小さな基板の箱・丸い窓・表示灯（窓は比率を保つ。新しい形） ----------------
def sensor_box():
    P = "KIT_sensor_box"
    x = kit_x(P, next_x())
    drop(P)

    def shell(bm):
        box(bm, (1.0, 1.0, 1.0), (0, 0, 0))
        bm.normal_update()
        back = [f for f in bm.faces if f.normal.y < -0.5]
        bmesh.ops.inset_individual(bm, faces=back, thickness=0.06, depth=-0.04, use_even_offset=True)
    obj(P, C, M['white'], shell, bevel=0.04, seg=2, angle=30)
    obj(P + "__BEZEL_U", C, M['metal'], lambda bm: front_disc(bm, [(0.2, 0.0), (0.28, 0.0), (0.28, 0.03), (0.22, 0.05), (0.2, 0.04)], 32, 0.5), smooth=True, angle=40)
    obj(P + "__LENS_U", C, M['dark'], lambda bm: front_disc(bm, [(0, 0.0), (0.21, 0.0), (0.2, 0.035), (0.12, 0.055), (0, 0.06)], 32, 0.5), smooth=True, angle=60)
    obj(P + "__ACC_U", C, M['blue'], lambda bm: front_disc(bm, [(0, 0.0), (0.03, 0.0), (0.03, 0.012), (0, 0.012)], 12, 0.5, 0.33, 0.33), smooth=True, angle=60)
    return finish(P, x)


hq4 = (motor_box() + stabilizer_box() + gripper_box() + heater_box() + cooler_box() + light_box() + frame_cylinder()
       + speaker_cylinder() + speaker_box() + sensor_box())
print("HQ4", [(o.name, tri_count([o])) for o in hq4])
