# IMPOSSIBLE LAB — 部品キット 第8段（2026-12-07、扇風機のガード）
# part_kit.py → part_kit_hq8.py（hq〜hq7 を含む）の順に実行する。
# 実行（MCP for Blender）：exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq8.py", encoding="utf-8").read())
#
# KIT_mesh_cover_box-fanguard：ファンの前に付いた、ほぼ正方形のメッシュの覆いに使う丸いガード。
#   細かい四角い格子（KIT_mesh_cover_box）では羽根が隠れて扇風機に見えなかったため、同心の輪と放射状の線にして羽根を透かす。
#   Unity では InventionBuilder.CoversFan が選ぶ（見た目だけ。DNA・品番・実験の計算は変えない）。
#   キットの基準（箱 1×1×1、Blender の Z に抜ける。+Z が Unity の前）のまま作り、帯の処理はしない（ProductLook.Fits）。
#   厚さはファンの覆いの実寸（約 6 mm）に縮むので、線は面の向きに細く、厚さの向きには深く作る。
import bpy, bmesh, math
from mathutils import Vector, Matrix

exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq7.py", encoding="utf-8").read())


def mesh_cover_fanguard():
    P = "KIT_mesh_cover_box-fanguard"
    x = kit_x(P, next_x())
    drop(P)

    def frame(bm):
        ring(bm, 0.5, 0.458, -0.5, 0.5, 72)                                   # 外の縁
        for sx in (-1, 1):                                                     # 四隅の取り付けの耳（四角いファンの枠のねじ穴に合わせる）
            for sy in (-1, 1):
                box(bm, (0.14, 0.14, 0.4), (sx * 0.41, sy * 0.41, -0.3))
    parts = [obj(P, C, M['white'], frame, bevel=0.004, seg=1, angle=30)]

    def wires(bm):
        for r in (0.392, 0.314, 0.236, 0.158):                                 # 同心の輪（間から羽根が見える）
            ring(bm, r + 0.007, r - 0.007, -0.15, 0.4, 72)
        for i in range(16):                                                    # 放射状の線
            a = math.tau * i / 16
            rm = 0.28
            box(bm, (0.37, 0.014, 0.55), (rm * math.cos(a), rm * math.sin(a), 0.125), rot_z=a)
    parts.append(obj(P + "__MESH", C, M['metal'], wires, smooth=False))

    def badge(bm):
        cyl(bm, 0.1, -0.15, 0.5, 48)                                           # 真ん中の丸い銘板
    parts.append(obj(P + "__BADGE", C, M['white'], badge, bevel=0.01, seg=2, angle=30))

    def screws(bm):                                                            # 耳のねじ（耳の前の面 z=-0.1 から出す）
        for sx in (-1, 1):
            for sy in (-1, 1):
                merge(bm, lambda b, sx=sx, sy=sy: (cyl(b, 0.022, -0.1, -0.04, 16),
                                                   bmesh.ops.translate(b, vec=(sx * 0.42, sy * 0.42, 0.0), verts=b.verts)))
    parts.append(obj(P + "__SCREW", C, M['dark'], screws, smooth=True, angle=40))
    return finish(P, x)


hq8 = mesh_cover_fanguard()
print("HQ8", [(o.name, tri_count([o])) for o in hq8])
