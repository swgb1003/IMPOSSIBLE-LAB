# 左の素足（靴の部品をはくときだけ見せる）。靴と同じ座標（mm。前＝−y、床が −55。親指は体の内側＝−x）
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'part_kit'))
from pd import ball, limb, slab, melt, lift, carve, n, P
import cloth
TOES = [(-25, -121, 22), (-6.5, -119, 15.5), (7.5, -112, 14.5), (20, -103, 13.5), (31, -92, 12.5)]          # x、先の y、太さ


def foot(detail=1.3):
    S = [(96, 46, -27, 14), (76, 58, -28, 34), (48, 59, -28, 46), (18, 60, -25, 39), (-14, 67, -23, 23), (-50, 78, -26, 7), (-76, 79, -28, -2), (-90, 70, -27, -7)]
    L = [limb([[0 if y > 0 else y * -.02, y, (a + b) / 2] for y, _, a, b in S], [[w, 34, b - a] for _, w, a, b in S], blend=12),
         limb([[0, 66, 18], [0, 70, 52], [-1, 74, 92], [-2, 76, 150]], [[60, 76, 40], [56, 68, 40], [60, 70, 40], [64, 74, 40]], blend=16),
         ball([0, 82, -8], [56, 52, 40], blend=14), ball([-32, 62, 30], [15, 20, 20], blend=9), ball([31, 70, 25], [15, 18, 20], blend=9),
         ball([-31, -78, -14], [21, 34, 22], blend=13), ball([36, -62, -16], [18, 34, 20], blend=12), carve(ball([-34, 6, -34], [40, 88, 22]), 14)]
    for i, (x, y, d) in enumerate(TOES):
        z = -28 + d / 2; L.append(limb([[x * .86, y + 44, z + 6], [x, y + 24, z + 4 + (3 if i else 1)], [x, y + 11, z + 2.4], [x, y, z]], [[d * 1.0, d * 1.05, d * 1.0], [d * .92] * 3, [d * .98] * 3, [d, d, d * .92]], blend=3.6))
        L.append(lift(slab(P([(x - d * .32, y + 5), (x - d * .30, y - d * .30), (x + d * .30, y - d * .30), (x + d * .32, y + 5)], 2), 30, on='xy', at=[0, 0, z + d * .5]), .5, .5))
        L.append(lift(limb([[0, 60, 30], [x * .5, -10, 30], [x * .9, y + 40, 4]], [[5, 5, 8]] * 3), .7, 5))
    return cloth.part('FOOT', L, 5, detail, '#c99a7c')


if __name__ == '__main__':
    os.makedirs('out/foot', exist_ok=True); open('out/foot/main.part.txt', 'w', encoding='utf-8', newline='\n').write(foot())
