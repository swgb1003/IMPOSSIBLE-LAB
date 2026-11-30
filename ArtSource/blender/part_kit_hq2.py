# IMPOSSIBLE LAB — 部品キットの作り込み 第2段（2026-12-01、いまの部品の作り直し：よく使われる順の 1〜5）
# 基準は part_kit_hq.py（D-63）と同じ。part_kit.py → part_kit_hq.py のあとに実行する（同じ名前の見た目を置き換える）。
# 実行（MCP for Blender）：exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq2.py", encoding="utf-8").read())
#
# 追加の決まり
# - 名前が _U で終わる細部（例 KIT_strap_box__BUCKLE_U）は、Unity で比率を保ったまま置く（ProductLook.Uniform）。
#   細部の真ん中（バウンディングボックスの中心）を基準に、部品の正面の幅と高さの小さい方を「1」として大きさを決める。
#   留め具・銘板・端子のように、部品がどんな比率に伸びても形が変わってはいけない細部に使う。
# - _U の細部は、部品の幅と高さの小さい方を 1 とした寸法で作る（例：ベルトの幅 1 に対して留め具の幅 1.15）。
import bpy, bmesh, math
from mathutils import Vector, Matrix

exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq.py", encoding="utf-8").read())


def kit_x(prefix, default):
    o = bpy.data.objects.get(prefix)
    return float(o.get("kit_x", default)) if o is not None else default


def finish(prefix, x):
    parts = [o for o in C.objects if o.name == prefix or o.name.startswith(prefix + "__")]
    for o in parts:
        o.location = (x, 0, 0)
        o["kit_x"] = x
    return parts


def add_mesh(bm, build):
    """別の bmesh で作った形を足す（移動・回転を付けて足したいとき）。"""
    sub = bmesh.new()
    build(sub)
    me = bpy.data.meshes.new("tmp")
    sub.to_mesh(me)
    sub.free()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)


def rect_ring(bm, wo, ho, wi, hi, y0, y1, cx, cz):
    """正面（+Y）向きの、四角い穴のある板（枠）。外 wo×ho、穴 wi×hi、厚み y0〜y1、中心 (cx, cz)。"""
    def loop(w, h, y):
        return [bm.verts.new((cx + px * w / 2, y, cz + pz * h / 2)) for px, pz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    of, inf, ob, inb = loop(wo, ho, y1), loop(wi, hi, y1), loop(wo, ho, y0), loop(wi, hi, y0)
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((of[i], of[j], inf[j], inf[i]))          # 正面
        bm.faces.new((ob[j], ob[i], inb[i], inb[j]))          # 背面
        bm.faces.new((ob[i], ob[j], of[j], of[i]))            # 外側の面
        bm.faces.new((inb[j], inb[i], inf[i], inf[j]))        # 穴の内側の面


def front_text(bm, text, cx, cy, cz, size, extrude):
    """正面（+Y）に、前から読める向きで浮き出し文字を置く。中心 (cx, cz)、面の高さ cy。"""
    cu = bpy.data.curves.new("tmp_text", 'FONT')
    cu.body = text; cu.size = size; cu.extrude = extrude; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.resolution_u = 2
    tmp = bpy.data.objects.new("tmp_text", cu)
    bpy.context.scene.collection.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    me = tmp.evaluated_get(dg).to_mesh()
    vmap = {v.index: bm.verts.new((cx - v.co.x, cy + extrude + v.co.z, cz + v.co.y)) for v in me.vertices}
    for p in me.polygons:
        try:
            bm.faces.new([vmap[i] for i in p.vertices])
        except ValueError:
            pass
    tmp.evaluated_get(dg).to_mesh_clear()
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.curves.remove(cu)


# ---------------- 1. ベルト（箱）：編んだ帯・縁の縫い目・差し込み式の留め具 ----------------
def strap_box():
    P = "KIT_strap_box"
    x = kit_x(P, 230.0)
    drop(P)

    def web(bm):
        # 断面（X 幅・Y 厚み）を Z へ押し出す：帯の両縁に折り返しのふくらみ（外側の帯の中）。箱を重ねると面が交差するので1つの形で作る
        sec = [(-0.5, -0.5), (-0.39, -0.5), (-0.39, -0.43), (0.39, -0.43), (0.39, -0.5), (0.5, -0.5),
               (0.5, 0.5), (0.39, 0.5), (0.39, 0.43), (-0.39, 0.43), (-0.39, 0.5), (-0.5, 0.5)]
        bot = [bm.verts.new((x, y, -0.5)) for x, y in sec]
        top = [bm.verts.new((x, y, 0.5)) for x, y in sec]
        n = len(sec)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((bot[i], bot[j], top[j], top[i]))
        caps = [bm.faces.new(list(reversed(bot))), bm.faces.new(top)]
        bmesh.ops.triangulate(bm, faces=caps)                    # へこんだ端の面は三角形に分けておく
    obj(P, C, M['white'], web, bevel=0.012, seg=1, angle=30)

    # 縫い目（白い糸）：縁の内側に1本ずつ、前と後ろ
    obj(P + "__STITCH", C, M['white'], lambda bm: [box(bm, (0.022, 0.012, 1.0), (sx, sy * 0.434, 0)) for sx in (-0.34, 0.34) for sy in (1, -1)],
        bevel=0.004, seg=1)

    # 差し込み式の留め具（黒い樹脂）。ベルトの幅を 1 とした寸法で、比率を保って置く
    def buckle(bm):
        y0 = 0.5
        # 受け側：正面の真ん中を浅くくぼませた箱
        sub = bmesh.new()
        box(sub, (1.16, 0.28, 0.56), (0, y0 + 0.12, 0.16))
        sub.normal_update()
        front = [f for f in sub.faces if f.normal.y > 0.5]
        bmesh.ops.inset_individual(sub, faces=front, thickness=0.12, depth=-0.04, use_even_offset=True)
        me = bpy.data.meshes.new("tmp"); sub.to_mesh(me); sub.free(); bm.from_mesh(me); bpy.data.meshes.remove(me)
        # 差し込み側の爪（左右に少し見える）
        for sx in (-0.6, 0.6):
            box(bm, (0.05, 0.14, 0.2), (sx, y0 + 0.12, 0.16))
        # 差し込み側：ベルトを通す枠（穴のある板）
        rect_ring(bm, 1.0, 0.36, 0.72, 0.14, y0 + 0.02, y0 + 0.16, 0.0, -0.34)
    obj(P + "__BUCKLE_U", C, M['dark'], buckle, bevel=0.025, seg=2, angle=30)
    return finish(P, x)


# ---------------- 2. 電池（箱）：二色の外装・継ぎ目・銘板・残量の表示・端子 ----------------
def battery_box():
    P = "KIT_battery_box"
    x = kit_x(P, 232.0)
    drop(P)

    def case(bm):
        box(bm, (1.0, 1.0, 0.8), (0, 0, -0.1))                  # 胴：z -0.5〜0.3
        bm.normal_update()
        side = [f for f in bm.faces if abs(f.normal.z) < 0.5]
        bmesh.ops.inset_individual(bm, faces=side, thickness=0.07, depth=-0.035, use_even_offset=True)
    obj(P, C, M['white'], case, bevel=0.035, seg=3, angle=30)

    # ふた（黒い樹脂）と、胴とのあいだの溝
    def cap(bm):
        box(bm, (1.0, 1.0, 0.17), (0, 0, 0.415))                # z 0.33〜0.5
        box(bm, (0.94, 0.94, 0.05), (0, 0, 0.31))               # 溝の底
    obj(P + "__CAP", C, M['dark'], cap, bevel=0.03, seg=3, angle=30)

    # 端子：ふたの上に2本（金属）。比率を保つ
    def terms(bm):
        for sx in (-0.26, 0.26):
            add_mesh(bm, lambda b, sx=sx: (lathe(b, [(0, 0.5), (0.1, 0.5), (0.1, 0.55), (0.075, 0.57), (0.075, 0.62), (0.05, 0.635), (0, 0.635)], 20),
                                           bmesh.ops.translate(b, verts=b.verts, vec=(sx, 0, 0))))
    obj(P + "__TERM_U", C, M['metal'], terms, smooth=True, angle=40)

    # 銘板（白）と文字（黒）：正面の真ん中。比率を保つ
    obj(P + "__PLATE_U", C, M['white'], lambda bm: box(bm, (0.66, 0.012, 0.3), (0, 0.506, -0.1)), bevel=0.02, seg=2)
    obj(P + "__TEXT_U", C, M['dark'], lambda bm: front_text(bm, "Li-ion 7.4V", 0, 0.512, -0.1, 0.11, 0.004), smooth=False)

    # 残量の表示（機能の色）：ふたの正面の右に4つ
    obj(P + "__ACC_U", C, M['blue'], lambda bm: [box(bm, (0.055, 0.012, 0.05), (0.18 + i * 0.075, 0.506, 0.415)) for i in range(4)], bevel=0.006, seg=1)
    return finish(P, x)


# ---------------- 3. センサー（球）：継ぎ目・金属の縁・暗いレンズ・取り付け台 ----------------
def sensor_sphere():
    P = "KIT_sensor_sphere"
    x = kit_x(P, 234.0)
    drop(P)
    prof = []
    for i in range(25):                                         # 下から上へ半円。赤道に浅い溝
        a = -math.pi / 2 + math.pi * i / 24
        r, z = 0.5 * math.cos(a), 0.5 * math.sin(a)
        prof.append((max(0.0, r), z))
        if i == 12:
            prof[-1] = (0.5, -0.012)
            prof += [(0.485, -0.008), (0.485, 0.008), (0.5, 0.012)]
    prof[0] = (0.0, -0.5); prof[-1] = (0.0, 0.5)
    obj(P, C, M['white'], lambda bm: lathe(bm, prof, 40), smooth=True, angle=50)

    rot = Matrix.Rotation(-math.pi / 2, 4, 'X')                 # Z 向きの回転体を、正面（+Y）向きに
    def bezel(bm):
        lathe(bm, [(0.2, -0.03), (0.3, -0.07), (0.322, 0.0), (0.3, 0.04), (0.2, 0.055), (0.19, 0.02), (0.2, -0.03)], 40)   # 外側は球の面に沿って沈む
        bmesh.ops.transform(bm, matrix=Matrix.Translation((0, 0.445, 0)) @ rot, verts=bm.verts)
    obj(P + "__BEZEL", C, M['metal'], bezel, smooth=True, angle=40)

    def lens(bm):
        # 暗いガラスのレンズ（少し盛り上がる）
        lathe(bm, [(0, 0.075), (0.08, 0.07), (0.15, 0.055), (0.2, 0.03), (0.2, 0.0), (0, 0.0)], 40)
        bmesh.ops.transform(bm, matrix=Matrix.Translation((0, 0.45, 0)) @ rot, verts=bm.verts)
    obj(P + "__LENS", C, M['dark'], lens, smooth=True, angle=60)

    def glow(bm):
        # 光る輪（機能の色）：縁の内側の細い輪と、右上の小さな表示灯
        ring(bm, 0.205, 0.19, 0.0, 0.012, 40)
        bmesh.ops.transform(bm, matrix=Matrix.Translation((0, 0.492, 0)) @ rot, verts=bm.verts)
        add_mesh(bm, lambda b: (cyl(b, 0.022, 0.0, 0.02, 12), bmesh.ops.transform(b, matrix=Matrix.Translation((0.24, 0.415, 0.24)) @ rot, verts=b.verts)))
    obj(P + "__ACC", C, M['blue'], glow, smooth=True, angle=60)

    def mount(bm):
        lathe(bm, [(0, -0.56), (0.24, -0.56), (0.26, -0.54), (0.26, -0.5), (0.2, -0.44), (0.16, -0.4), (0, -0.4)], 32)
    obj(P + "__MOUNT", C, M['dark'], mount, smooth=True, angle=40)
    return finish(P, x)


# ---------------- 4. 車輪（円柱）：溝のあるタイヤ・5本のスポークのホイール・ボルト ----------------
def wheel_cylinder():
    P = "KIT_wheel_cylinder"
    x = kit_x(P, 236.0)
    drop(P)
    H = 1.0                                                     # 円柱の高さの半分（キットは高さ 2）

    def tire(bm):
        # 断面：肩の丸いタイヤ（内側はホイールに沿う）
        prof = [(0.34, -0.86), (0.43, -0.9), (0.47, -0.84), (0.49, -0.7), (0.5, -0.55), (0.5, 0.55), (0.49, 0.7), (0.47, 0.84), (0.43, 0.9), (0.34, 0.86)]
        lathe(bm, prof, 56)
        # 溝のブロック：外周に互い違いの山（V 字に見える）
        n = 28
        for i in range(n):
            a = TAU * i / n
            for side, z in ((1, 0.32), (-1, -0.32)):
                aa = a + side * 0.04
                c, s = math.cos(aa), math.sin(aa)
                m = Matrix.Translation((0.505 * c, 0.505 * s, z)) @ Matrix.Rotation(aa, 4, 'Z') @ Matrix.Rotation(side * 0.35, 4, 'X')
                bmesh.ops.create_cube(bm, size=1.0, matrix=m @ Matrix.Diagonal((0.03, 0.07, 0.42, 1.0)))
    obj(P, C, M['white'], tire, smooth=True, angle=35)

    def rim(bm):
        # ホイールの縁（両側）と、中の円盤
        lathe(bm, [(0.2, -0.62), (0.36, -0.62), (0.37, -0.78), (0.4, -0.82), (0.4, -0.7), (0.38, -0.66), (0.38, 0.66), (0.4, 0.7), (0.4, 0.82), (0.37, 0.78),
                   (0.36, 0.62), (0.2, 0.62)], 48)
        # 5本のスポーク（外側の面）
        for i in range(5):
            a = TAU * i / 5 + 0.3
            m = Matrix.Rotation(a, 4, 'Z') @ Matrix.Translation((0.26, 0, 0.7))
            bmesh.ops.create_cube(bm, size=1.0, matrix=m @ Matrix.Diagonal((0.24, 0.07, 0.12, 1.0)))
        cyl(bm, 0.14, 0.62, 0.8, 32)                            # 中心のハブ
    obj(P + "__RIM", C, M['metal'], rim, bevel=0.01, seg=1, angle=35)

    def cap(bm):
        lathe(bm, [(0, 0.86), (0.07, 0.86), (0.1, 0.84), (0.11, 0.8), (0, 0.8)], 24)
    obj(P + "__CAP", C, M['dark'], cap, smooth=True, angle=40)

    def bolts(bm):
        for i in range(5):
            a = TAU * i / 5
            sub = bmesh.new()
            cyl(sub, 0.028, 0.79, 0.825, 6)
            bmesh.ops.translate(sub, verts=sub.verts, vec=(0.17 * math.cos(a + 0.6), 0.17 * math.sin(a + 0.6), 0))
            me = bpy.data.meshes.new("tmp"); sub.to_mesh(me); sub.free(); bm.from_mesh(me); bpy.data.meshes.remove(me)
    obj(P + "__BOLT", C, M['dark'], bolts, bevel=0.004, seg=1)
    return finish(P, x)


# ---------------- 5. 骨組み（箱）：面取りした金属のブロック・くぼみ・角のボルト ----------------
def frame_box():
    P = "KIT_frame_box"
    x = kit_x(P, 238.0)
    drop(P)

    def block(bm):
        box(bm, (1.0, 1.0, 1.0), (0, 0, 0))
        bm.normal_update()
        faces = [f for f in bm.faces if abs(f.normal.y) > 0.5]      # 前と後ろの面に、縁を残した浅いくぼみ
        bmesh.ops.inset_individual(bm, faces=faces, thickness=0.13, depth=-0.06, use_even_offset=True)
    obj(P, C, M['white'], block, bevel=0.025, seg=1, angle=30)        # 1段の面取り（機械で削った角）

    def bolts(bm):
        for sx in (-0.43, 0.43):
            for sz in (-0.43, 0.43):
                for sy in (1, -1):
                    sub = bmesh.new()
                    lathe(sub, [(0, 0.0), (0.035, 0.0), (0.035, 0.018), (0.03, 0.025), (0, 0.025)], 6)   # 六角穴付きの頭
                    bmesh.ops.transform(sub, matrix=Matrix.Translation((sx, sy * 0.5, sz)) @ Matrix.Rotation(-sy * math.pi / 2, 4, 'X'), verts=sub.verts)
                    me = bpy.data.meshes.new("tmp"); sub.to_mesh(me); sub.free(); bm.from_mesh(me); bpy.data.meshes.remove(me)
    obj(P + "__BOLT", C, M['dark'], bolts, smooth=False)
    return finish(P, x)


hq2 = strap_box() + battery_box() + sensor_sphere() + wheel_cylinder() + frame_box()
print("HQ2", [(o.name, tri_count([o])) for o in hq2])
