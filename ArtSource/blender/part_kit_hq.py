# IMPOSSIBLE LAB — 部品キットの作り込み（2026-11-30、品質の基準づくり）
# part_kit.py・part_kit_more.py・part_kit_parts3.py のあとに実行し、同じ名前の見た目を作り込んだものに置き換える。
# 実行（MCP for Blender）：exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq.py", encoding="utf-8").read())
#
# 決まり
# - 大きさの基準は part_kit.py と同じ（箱 1×1×1、円柱 直径1・高さ2、Blender の +Y が前）。
# - 本体（名前に __ が無いもの）は DNA の素材の色で塗られる。色を変えたい細部は __X の別のオブジェクトにする。
# - Unity では外側の帯（キットの単位で 0.12、ProductFit.Zone）だけが実寸で縮み、真ん中が伸びる。
#   角の丸み・足・継ぎ目のように大きさを保ちたい細部は外側の帯の中に置く。
#   モーターのように形の比率そのものが大事な部品は、ProductLook.Fits で帯の処理を外し、そのまま縮める。
# - 三角形の数の目安：箱の外装 3,000 以下、モーターなどの品番の部品 5,000 以下。1つの発明の 3D（GLB）は 600 KB まで
#   （Quest から送る大きさ。ProductExport.TargetBytes）なので、12 部品で 3 万三角形ほどが上限になる。
import bpy, bmesh, math
from mathutils import Vector, Matrix

exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_common.py", encoding="utf-8").read())

M = materials()
M['rubber'] = mat('MAT_Rubber', (0.03, 0.032, 0.035), 0.0, 0.85)
M['wire_red'] = mat('MAT_WireRed', (0.62, 0.05, 0.04), 0.0, 0.45)
C = collection("PartKit", clear=False)
SEG = 48


def drop(prefix):
    """同じ名前（と __ の細部）の古い見た目を消す。"""
    for o in list(C.objects):
        if o.name == prefix or o.name.startswith(prefix + "__"):
            bpy.data.objects.remove(o, do_unlink=True)


def lathe(bm, prof, seg=SEG):
    """(半径, 高さ) の列を Z 軸のまわりに回した面。半径 0 の点は軸の上の1点にまとめる。"""
    axis = {j: bm.verts.new((0, 0, z)) for j, (r, z) in enumerate(prof) if r <= 1e-6}
    rings = []
    for i in range(seg):
        a = TAU * i / seg
        c, s = math.cos(a), math.sin(a)
        rings.append([None if r <= 1e-6 else bm.verts.new((r * c, r * s, z)) for r, z in prof])
    for i in range(seg):
        A, B = rings[i], rings[(i + 1) % seg]
        for j in range(len(prof) - 1):
            q = [A[j] or axis[j], B[j] or axis[j], B[j + 1] or axis[j + 1], A[j + 1] or axis[j + 1]]
            u = []
            for v in q:
                if v not in u:
                    u.append(v)
            if len(u) >= 3:
                bm.faces.new(u)


def tube(bm, pts, r, seg=10):
    """折れ線に沿った管（電線）。両端はふさぐ。"""
    pts = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        up = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
        a = d.cross(up).normalized()
        b = d.cross(a).normalized()
        rings.append([bm.verts.new(p + (a * math.cos(TAU * k / seg) + b * math.sin(TAU * k / seg)) * r) for k in range(seg)])
    for i in range(len(rings) - 1):
        for k in range(seg):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])


def text_on_cylinder(bm, text, R, z0, size, extrude, angle0=0.0):
    """文字を円柱の面に巻き付けて浮き出させる（正面 +Y を中心に）。"""
    cu = bpy.data.curves.new("tmp_text", 'FONT')
    cu.body = text
    cu.size = size
    cu.extrude = extrude
    cu.align_x = 'CENTER'
    cu.resolution_u = 2      # 文字の曲線の細かさ（既定の 12 は三角形が多すぎる）
    tmp = bpy.data.objects.new("tmp_text", cu)
    bpy.context.scene.collection.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    me = tmp.evaluated_get(dg).to_mesh()
    vmap = {}
    for v in me.vertices:
        x, y, e = v.co
        a = angle0 - x / R   # 正面（+Y）から見て左から右へ読めるように
        rr = R + extrude + e
        vmap[v.index] = bm.verts.new((rr * math.sin(a), rr * math.cos(a), z0 + y))
    for p in me.polygons:
        try:
            bm.faces.new([vmap[i] for i in p.vertices])
        except ValueError:
            pass
    tmp.evaluated_get(dg).to_mesh_clear()
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.curves.remove(cu)


def boolean_cut(target, cutters):
    """細部の切り欠き（通気口など）。書き出しでモディファイアごと形にする。"""
    for i, c in enumerate(cutters):
        c.parent = target            # 部品と一緒に動く（書き出しで原点へ戻すときも）
        c.display_type = 'WIRE'
        c.hide_render = True
        c.hide_set(True)
        m = target.modifiers.new(f"Cut{i}", 'BOOLEAN')
        m.operation = 'DIFFERENCE'
        m.object = c
        m.solver = 'EXACT'
        m.use_self = True            # 重なった箱（胴・ふた）でも切れるように
        m.use_hole_tolerant = True
    # 面取りは切り欠きのあと
    for b in [m for m in target.modifiers if m.type == 'BEVEL']:
        target.modifiers.move(target.modifiers.find(b.name), len(target.modifiers) - 1)


def cutter(name, build):
    bm = bmesh.new()
    build(bm)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


# ---------------- 駆動部（モーター・円柱）：12V の直流モーター ----------------
def motor_cylinder():
    drop("KIT_motor_cylinder")
    x = 200.0
    # 缶（素材の色）：前後に巻き締めの溝、前の肩は丸める
    can = [(0, -0.60), (0.44, -0.60), (0.47, -0.585), (0.48, -0.56), (0.48, -0.47), (0.466, -0.455), (0.466, -0.425), (0.48, -0.41),
           (0.48, 0.55), (0.466, 0.565), (0.466, 0.595), (0.48, 0.61), (0.48, 0.70), (0.47, 0.745), (0.44, 0.772), (0.38, 0.78), (0, 0.78)]
    body = obj("KIT_motor_cylinder", C, M['white'], lambda bm: lathe(bm, can, 40), bevel=0.006, seg=1, angle=25)
    # 前の軸受けの盛り上がり（金属）
    boss = [(0, 0.775), (0.25, 0.775), (0.25, 0.815), (0.235, 0.84), (0.13, 0.85), (0.115, 0.87), (0.115, 0.9), (0, 0.9)]
    obj("KIT_motor_cylinder__BOSS", C, M['metal'], lambda bm: lathe(bm, boss, 32), bevel=0.004, seg=1, angle=25)

    # 取り付けねじ2本（十字の溝つき）
    def screws(bm):
        for sx in (-0.33, 0.33):
            prof = [(0, 0.776), (0.055, 0.776), (0.055, 0.79), (0.045, 0.80), (0, 0.802)]
            sub = bmesh.new()
            lathe(sub, prof, 24)
            bmesh.ops.translate(sub, verts=sub.verts, vec=(sx, 0, 0))
            me = bpy.data.meshes.new("tmp")
            sub.to_mesh(me)
            sub.free()
            bm.from_mesh(me)
            bpy.data.meshes.remove(me)
    sc = obj("KIT_motor_cylinder__SCREW", C, M['dark'], screws, smooth=True)
    slot = cutter("CUT_motor_slot", lambda bm: [box(bm, (0.075, 0.012, 0.03), (sx, 0, 0.802)) for sx in (-0.33, 0.33)] +
                  [box(bm, (0.012, 0.075, 0.03), (sx, 0, 0.802)) for sx in (-0.33, 0.33)])
    boolean_cut(sc, [slot])

    # 軸：先を D 字にカット（金属）
    def shaft(bm):
        cyl(bm, 0.075, 0.9, 1.0, 32)
        for v in bm.verts:
            if v.co.y > 0.045 and v.co.z > 0.93:
                v.co.y = 0.045
    obj("KIT_motor_cylinder__SHAFT", C, M['metal'], shaft, bevel=0.004, seg=1, angle=30)

    # 後ろのふた（黒い樹脂）：ブラシの押さえの出っ張り
    cap = [(0, -0.865), (0.40, -0.865), (0.45, -0.85), (0.47, -0.82), (0.47, -0.605), (0.455, -0.595), (0, -0.595)]
    capo = obj("KIT_motor_cylinder__CAP", C, M['dark'], lambda bm: (lathe(bm, cap, 32), box(bm, (0.16, 0.10, 0.05), (0, 0.27, -0.885)),
                                                                     box(bm, (0.16, 0.10, 0.05), (0, -0.27, -0.885))), bevel=0.006, seg=2, angle=30)

    # 通気口は黒い樹脂の上ではほとんど見えず三角形だけ増えるので、付けない（GLB の大きさの上限のため）

    # 端子2つ（金属）と電線（赤と黒）
    obj("KIT_motor_cylinder__TERM", C, M['metal'], lambda bm: [box(bm, (0.09, 0.025, 0.07), (sx, 0, -0.895)) for sx in (-0.2, 0.2)],
        bevel=0.003, seg=1)
    red = [(0.2, 0.0, -0.92), (0.22, 0.02, -0.955), (0.27, 0.08, -0.975), (0.33, 0.17, -0.978), (0.36, 0.28, -0.972)]
    blk = [(-0.2, 0.0, -0.92), (-0.22, 0.02, -0.955), (-0.27, 0.08, -0.975), (-0.33, 0.17, -0.978), (-0.36, 0.28, -0.972)]
    obj("KIT_motor_cylinder__WIRE", C, M['wire_red'], lambda bm: tube(bm, red, 0.022), smooth=True, angle=80)
    obj("KIT_motor_cylinder__WIRE2", C, M['dark'], lambda bm: tube(bm, blk, 0.022), smooth=True, angle=80)

    # 銘板（白）と浮き出し文字（黒）：正面の帯
    def plate(bm):
        lathe_part = bmesh.new()
        prof = [(0.4835, 0.06), (0.4835, 0.38)]
        a0, a1 = -0.95, 0.95
        n = 28
        vs = []
        for i in range(n + 1):
            a = a0 + (a1 - a0) * i / n
            vs.append([bm.verts.new((0.4835 * math.sin(a), 0.4835 * math.cos(a), z)) for _, z in prof])
        # 銘板は缶より少し明るい銀（白で塗ると缶と見分けにくい）
        for i in range(n):
            bm.faces.new((vs[i][0], vs[i + 1][0], vs[i + 1][1], vs[i][1]))
        lathe_part.free()
    obj("KIT_motor_cylinder__PLATE", C, M['white'], plate, smooth=True, angle=60)
    obj("KIT_motor_cylinder__TEXT", C, M['dark'], lambda bm: text_on_cylinder(bm, "DC 12V", 0.4835, 0.2, 0.1, 0.003), smooth=False)

    parts = [o for o in C.objects if o.name == "KIT_motor_cylinder" or o.name.startswith("KIT_motor_cylinder__")]
    for o in parts:
        o.location = (x, 0, 0)
        o["kit_x"] = x
    return parts


# ---------------- 本体（箱）：ふたと胴の継ぎ目、くぼんだ側板、ゴムの足、取っ手のくぼみ、表示灯 ----------------
def body_box():
    drop("KIT_body_box")
    x = 204.0

    def shell(bm):
        box(bm, (1.0, 1.0, 0.855), (0, 0, -0.0425))          # 胴：z -0.47〜0.385（ふたとのあいだ 0.02 が継ぎ目の溝）
        bm.normal_update()
        side = [f for f in bm.faces if abs(f.normal.z) < 0.5]
        # 側面の板：縁を 0.075 残して浅くくぼませる（縁は外側の帯の中なので、どの大きさでも同じ太さ）
        bmesh.ops.inset_individual(bm, faces=side, thickness=0.075, depth=-0.05, use_even_offset=True)
        box(bm, (0.95, 0.95, 0.03), (0, 0, 0.395))           # ふたとの継ぎ目の奥（溝の底。幅 0.02・深さ 0.025）
        box(bm, (1.0, 1.0, 0.095), (0, 0, 0.4525))           # ふた：z 0.405〜0.5
    body = obj("KIT_body_box", C, M['white'], shell, bevel=0.022, seg=3, angle=30)

    # 取っ手は付けない：外装は平たい箱（高さ 15 cm・幅 50 cm など）に伸ばされることが多く、面の真ん中は縮むので、
    # 実寸の取っ手（高さ 3 cm ほど）にならない（試したら 9 mm になった）。実寸の取っ手は、通気口と同じく実行時に置く形で別に作る

    def feet(bm):
        for sx in (-0.4, 0.4):
            for sy in (-0.4, 0.4):
                sub = bmesh.new()
                lathe(sub, [(0, -0.5), (0.045, -0.5), (0.055, -0.49), (0.055, -0.47), (0, -0.47)], 24)
                bmesh.ops.translate(sub, verts=sub.verts, vec=(sx, sy, 0))
                me = bpy.data.meshes.new("tmp")
                sub.to_mesh(me)
                sub.free()
                bm.from_mesh(me)
                bpy.data.meshes.remove(me)
    obj("KIT_body_box__FOOT", C, M['rubber'], feet, smooth=True)

    # 正面のふたの表示灯（機能の色）
    obj("KIT_body_box__ACC", C, M['blue'], lambda bm: box(bm, (0.5, 0.008, 0.022), (0, 0.5005, 0.447)), bevel=0.004, seg=1)
    # 正面の右下の銘板（白い板と黒い浮き出し文字）。角の帯の中に置き、大きさが変わっても同じ大きさに見える
    obj("KIT_body_box__PLATE", C, M['white'], lambda bm: box(bm, (0.15, 0.006, 0.075), (-0.36, 0.4905, -0.385)), bevel=0.006, seg=2)

    def label(bm):
        for text, z, size in (("12V  2.5A", -0.392, 0.026),):
            cu = bpy.data.curves.new("tmp_text", 'FONT')
            cu.body = text; cu.size = size; cu.extrude = 0.0015; cu.align_x = 'CENTER'; cu.resolution_u = 2
            tmp = bpy.data.objects.new("tmp_text", cu)
            bpy.context.scene.collection.objects.link(tmp)
            dg = bpy.context.evaluated_depsgraph_get()
            me = tmp.evaluated_get(dg).to_mesh()
            vmap = {v.index: bm.verts.new((-0.36 - v.co.x, 0.4935 + 0.0015 + v.co.z, z + v.co.y)) for v in me.vertices}
            for p in me.polygons:
                try:
                    bm.faces.new([vmap[i] for i in p.vertices])
                except ValueError:
                    pass
            tmp.evaluated_get(dg).to_mesh_clear()
            bpy.data.objects.remove(tmp, do_unlink=True)
            bpy.data.curves.remove(cu)
    obj("KIT_body_box__TEXT", C, M['dark'], label, smooth=False)

    parts = [o for o in C.objects if o.name == "KIT_body_box" or o.name.startswith("KIT_body_box__")]
    for o in parts:
        o.location = (x, 0, 0)
        o["kit_x"] = x
    return parts


hq = motor_cylinder() + body_box()
print("HQ", [(o.name, tri_count([o])) for o in hq])
