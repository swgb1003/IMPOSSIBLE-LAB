# 左手（mm。T ポーズ：腕は +x、手のひらは下、親指は前＝−y）。関節の位置は LabHuman の骨と同じ
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'part_kit'))
from pd import ball, limb, slab, melt, lift, carve, n, P
import cloth
F = {'index': (-30.5, 1393, [812, 846, 871, 893], [19.5, 18.2, 16.6, 14.6]), 'middle': (-6.5, 1395.5, [812, 850, 878, 901], [20, 18.6, 17, 14.8]),
     'ring': (15.5, 1394.5, [806, 838, 865, 888], [18.8, 17.4, 16, 14]), 'pinky': (36, 1390, [794, 818, 837, 856], [16.8, 15.4, 14.2, 12.6])}


def hand(detail=1.05):
    L = [limb([[660, -13, 1389], [700, -13, 1389], [724, -12, 1390]], [[30, 56, 42], [30, 54, 38], [32, 62, 36]], blend=8),
         limb([[732, -8, 1390], [765, -3, 1391], [800, 0, 1392]], [[44, 68, 34], [44, 80, 31], [32, 80, 26]], blend=22),
         ball([752, -34, 1382], [66, 40, 34], turn=[0, 0, -28], blend=18),                 # 親指のつけ根のふくらみ
         ball([758, 20, 1383], [78, 26, 26], blend=18),                                    # 小指側のふくらみ
         carve(ball([776, -2, 1364], [70, 48, 20]), 16)]                                    # 手のひらのくぼみ
    for nm, (y, z, xs, ds) in F.items():
        y0 = y * .82 - 1
        L.append(limb([[xs[0] - 18, y0, z - 2], [xs[0], y, z], [xs[1], y, z + .6], [xs[2], y, z], [xs[3], y, z - 1.4]],
                      [[ds[0], ds[0] + 1, ds[0]], [ds[0], ds[0], ds[0]], [ds[1], ds[1], ds[1]], [ds[2], ds[2], ds[2] - .6], [ds[3], ds[3], ds[3] - 2]], blend=4))
        for i in (1, 2):                                                                    # 関節のふくらみ
            L.append(ball([xs[i], y, z + .8], [13, ds[i] + .5, ds[i] - .4], blend=6))
        L.append(ball([xs[0] + 1, y, z + 4], [18, 16, 13], blend=9))                        # こぶし
        L.append(ball([xs[3] - 1, y, z - 3.2], [16, ds[3] - 1, 10], blend=4))               # 指の腹
    L += [limb([[738, -34, 1385], [762, -56, 1370], [792, -74, 1354], [817, -82, 1342]], [[28, 28, 28], [23, 23, 23], [20, 19, 19], [16, 16, 14]], blend=10),
          ball([793, -75, 1354.5], [17, 21, 20], blend=5), ball([812, -80, 1343], [19, 17, 14], blend=4)]
    # 手の甲のすじ・関節のしわ・指と指の間・つめ
    for nm, (y, z, xs, ds) in F.items():
        L.append(lift(limb([[742, y * .45 - 4, 1408], [775, y * .72 - 2, 1408], [xs[0] - 8, y * .9 - 1, 1406]], [[5, 5, 9]] * 3), .9, 4))
        for i in (1, 2):
            for k in (-2.6, 0, 2.6):
                L.append(lift(limb([[xs[i] + k, y - ds[i] * .32, z + ds[i] * .5], [xs[i] + k * 1.3, y, z + ds[i] * .56], [xs[i] + k, y + ds[i] * .32, z + ds[i] * .5]], [1.8] * 3), -.45, 1))
            L.append(lift(limb([[xs[i] - 1, y - ds[i] * .4, z - ds[i] * .42], [xs[i] - 1, y, z - ds[i] * .54], [xs[i] - 1, y + ds[i] * .4, z - ds[i] * .42]], [2] * 3), -.5, 1.6))
        x1, w = xs[3] + ds[3] * .5 - .4, ds[3] * .72                                       # つめ
        L.append(lift(slab(P([(x1 - 12.4, y - w * .46), (x1, y - w * .44), (x1 + .8, y), (x1, y + w * .44), (x1 - 12.4, y + w * .46), (x1 - 13.6, y)], 2.4), 20, on='xy', at=[0, 0, z + 9]), -.5, .6))
        L.append(lift(slab(P([(x1 - 11.6, y - w * .38), (x1, y - w * .37), (x1, y + w * .37), (x1 - 11.6, y + w * .38), (x1 - 12.6, y)], 2), 20, on='xy', at=[0, 0, z + 9]), .75, .6))
    return cloth.part('HAND', L, 6, detail, '#c99a7c')


if __name__ == '__main__':
    os.makedirs('out/hand', exist_ok=True); open('out/hand/main.part.txt', 'w', encoding='utf-8', newline='\n').write(hand())
