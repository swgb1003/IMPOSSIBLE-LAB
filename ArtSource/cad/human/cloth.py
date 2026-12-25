# 服（トレーナー・ズボン）と、その中の体を 3D Builds の sculpt で作る（mm。x＝本人の左、前は −y、z＝上、床が 0、腕は水平の T ポーズ）
# ここで作るのは、しわの無い形。袖と すそは EXTRA だけ長くしておき、sim.py で縮めて本物の布と同じようにしわを寄せる
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'part_kit'))
from pd import ball, limb, slab, melt, lift, carve, n, P

SLEEVE, HEM, LEG = 50, 34, 32          # 縮める長さ（袖・トレーナーのすそ・ズボンのすそ）


def tube(axis, st, thin=0., over=40, **k):
    """断面の並び st = [(中心, 半径A, 半径B)]。axis='z' なら A=x・B=y、'x' なら A=y・B=z。"""
    q = lambda a, b: [2 * (a - thin), 2 * (b - thin)]
    return limb([list(c) for c, _, _ in st], [q(a, b) + [over] if axis == 'z' else [over] + q(a, b) for _, a, b in st], **k)


def part(name, items, blend, detail, color):
    return f'partdown 2\npart "{name}" {{\n  color "{color}"\n  m = sculpt([\n  ' + ',\n  '.join(items) + f'\n  ], blend: {n(blend)}, detail: {n(detail)})\n}}\n'


TORSO = [((0, 2, 905), 170, 118), ((0, 0, 950), 178, 124), ((0, 0, 1020), 178, 124), ((0, 2, 1100), 180, 126), ((0, 4, 1200), 188, 132),
         ((0, 6, 1290), 194, 134), ((0, 8, 1360), 186, 127), ((0, 10, 1410), 160, 108), ((0, 6, 1450), 112, 88), ((0, 0, 1486), 74, 74)]
ARM = [(130, 0, 1374, 78, 82), (190, -8, 1385, 76, 78), (260, -12, 1387, 69, 71), (340, -13, 1387, 64, 66), (440, -13, 1387, 60, 61),
       (530, -13, 1387, 56, 56), (610, -13, 1387, 51, 51), (650, -13, 1387, 45, 45), (680, -13, 1387, 38, 38), (708, -13, 1387, 34, 34)]


def longer(v, at, span, extra):
    """at から先の span の間で、だんだん extra だけ長くする。"""
    t = max(0, min(1, (v - at) / span))
    return v + extra * t


def shirt(detail=4):
    st = [((x, y, 1410 - longer(1410 - z, 60, 420, HEM) if z < 1350 else z), a, b) for (x, y, z), a, b in TORSO]
    z0 = st[0][0][2]
    L = [tube('z', st, over=50), tube('z', [((0, 2, z0 - 26), 171, 120), ((0, 2, z0 + 6), 173, 121)], over=30, blend=8)]
    for s in (1, -1):
        L.append(tube('x', [((s * longer(x, 300, 350, SLEEVE), y, z), a, b) for x, y, z, a, b in ARM], over=50, blend=70))
        L.append(ball([s * 118, 20, 1420], [150, 118, 76], blend=50))
    L += [ball([0, 58, 1330], [280, 150, 260], blend=60), ball([0, -46, 1310], [300, 120, 200], blend=60)]
    return part('SHIRT', L, 12, detail, '#3b4a5c')


LEGS = [(84, 9, 900, 88, 108), (97, 6, 840, 93, 107), (111, 0, 740, 89, 98), (127, -8, 640, 79, 87), (146, -16, 530, 71, 77), (156, -14, 460, 68, 74),
        (166, -6, 360, 68, 76), (178, -6, 240, 65, 72), (188, -8, 130, 62, 69), (193, -10, 78, 62, 70)]


def pants(detail=4):
    L = [tube('z', [((0, 6, 905), 163, 112), ((0, 6, 950), 158, 107), ((0, 6, 1000), 154, 104)], over=50)]
    for s in (1, -1):
        L.append(tube('z', [((s * x, y, 840 - longer(840 - z, 0, 760, LEG)), a, b) for x, y, z, a, b in LEGS], over=50, blend=30))
    L.append(ball([0, 64, 900], [260, 132, 170], blend=50))
    return part('PANTS', L, 12, detail, '#a08c6c')


def under(detail=5):
    """服の中の体（布の当たり判定用。見えない）。"""
    L = [tube('z', TORSO, 13, 40), ball([0, 52, 1330], [262, 136, 240], blend=60), ball([0, -36, 1310], [280, 116, 190], blend=60),
         tube('z', [((0, 6, 860), 158, 110), ((0, 6, 950), 154, 106), ((0, 6, 1010), 148, 102)], over=40), ball([0, 60, 895], [246, 122, 170], blend=50),
         limb([[0, 0, 1460], [0, -14, 1560]], [[108, 112, 40], [106, 112, 40]], blend=30)]
    for s in (1, -1):
        L.append(limb([[s * 130, 0, 1378], [s * 190, -8, 1387], [s * 300, -13, 1387], [s * 440, -13, 1387], [s * 520, -13, 1387], [s * 700, -13, 1387], [s * 830, -13, 1387]],
                      [[40, 132, 136], [40, 126, 128], [40, 100, 102], [40, 84, 86], [40, 88, 88], [40, 54, 50], [40, 52, 46]], blend=60))
        L.append(ball([s * 118, 20, 1416], [140, 106, 66], blend=50))
        L.append(limb([[s * 92, 10, 880], [s * 104, 6, 800], [s * 122, -5, 670], [s * 146, -16, 530], [s * 152, -20, 490], [s * 168, 2, 360], [s * 190, -8, 130], [s * 194, -10, 20]],
                      [[164, 200, 40], [164, 194, 40], [142, 160, 40], [112, 122, 40], [108, 116, 40], [108, 122, 40], [76, 88, 40], [80, 96, 40]], blend=30))
    return part('UNDER', L, 12, detail, '#c99a7c')


if __name__ == '__main__':
    out = sys.argv[1]
    for nm, fn in (('shirt', shirt), ('pants', pants), ('under', under)):
        if len(sys.argv) < 3 or nm in sys.argv[2:]:
            os.makedirs(f'{out}/{nm}', exist_ok=True)
            open(f'{out}/{nm}/main.part.txt', 'w', encoding='utf-8', newline='\n').write(fn())
