# 髪（短い自然な髪型。頭の座標：mm、原点は耳の穴・目の高さ、顔は −y）。つむじから外へ流れる毛束を、頭の丸みに沿わせて並べる
import math, os, random, sys
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'part_kit'))
from pd import ball, limb, slab, melt, lift, carve, n, P
import cloth
C0 = np.array((0., 12., 38.))
ELL = [(np.array((0., 4., 39.)), np.array((75., 93., 75.))), (np.array((0., 34., 38.)), np.array((76., 62., 64.)))]
CROWN = np.array((9., 66., 92.))


def scalp(d, off=0.):
    """頭の中から d の向きに見た、頭皮の点（off だけ外）。"""
    d = np.asarray(d, float); d = d / np.linalg.norm(d); best = 0
    for c, r in ELL:
        o = (C0 - c) / r; v = d / r
        A, B, C = v @ v, o @ v, o @ o - 1
        best = max(best, (-B + math.sqrt(max(0, B * B - A * C))) / A)
    return C0 + d * (best + off)


def normal(p):
    return (p - C0) / np.linalg.norm(p - C0)


def flow(p):
    """毛の流れ（頭皮に沿う向き）。つむじから外へ。前は額へ下り、少し左へ流す。横と後ろは下へ。"""
    m = normal(p); v = p - CROWN; v = v - m * (v @ m); r = np.linalg.norm(v); v = v / max(r, 1e-6)
    sw = np.cross(m, v) * .55 * math.exp(-r / 34)                                     # つむじの渦
    front = max(0., min(1., (-p[1] + 10) / 60)) * max(0., min(1., (p[2] - 20) / 50))
    down = max(0., min(1., (62 - p[2]) / 50))
    v = v + sw + np.array((.42, -.1, 0)) * front + np.array((0, .12 if p[1] < 30 else 0, -1.)) * down
    v = v - m * (v @ m)
    return v / np.linalg.norm(v)


# 生え際（横から見た形。y, z）
LINE = [(-120, 60), (-84, 60), (-66, 52), (-55, 40), (-50, 22), (-50, 2), (-44, -12), (-34, -14), (-29, -2), (-20, 12), (-4, 21), (12, 20), (24, 8), (28, -14), (34, -36), (50, -58), (74, -66), (140, -66), (140, 150), (-120, 150)]


def inside(p, grow=0.):
    y, z = p[1], p[2]; w = False; k = len(LINE)
    for i in range(k):
        (y0, z0), (y1, z1) = LINE[i], LINE[(i + 1) % k]
        if (z0 > z) != (z1 > z) and y < (y1 - y0) * (z - z0) / (z1 - z0) + y0: w = not w
    return w


def top(p):
    """上ほど長い（1＝てっぺん・前髪、0＝横とえり足）。"""
    return max(0., min(1., (p[2] - 48) / 42))


def locks(seed=5):
    R = random.Random(seed); out = []; pts = []
    k = 420; ga = math.pi * (3 - math.sqrt(5))
    for i in range(k):                                                                 # 頭の丸みに均等に
        z = 1 - 2 * (i + .5) / k; r = math.sqrt(1 - z * z); a = i * ga
        p = scalp((r * math.cos(a), r * math.sin(a), z))
        if inside(p): pts.append(p)
    for p in pts:
        t = top(p); L = 16 + 34 * t + R.uniform(-4, 6); s = L / 5; q = p.copy(); path = []; tw = R.uniform(-.38, .38)
        for j in range(6):
            f = j / 5; rise = (2.6 + 8.5 * t) * (.55 + .9 * math.sin(math.pi * min(1, f * .8 + .12))) + R.uniform(-.4, .4)
            path.append(scalp(q - C0, rise * (1 - .35 * f * (1 - t))))
            d = flow(q); m = normal(q); d = d * math.cos(tw * f) + np.cross(m, d) * math.sin(tw * f)
            q = scalp(q + d * s - C0)
        w = (7.5 + 6 * t) * R.uniform(.8, 1.2)
        ds = [w * .7, w, w * 1.02, w * .85, w * .55, w * .16]
        out.append((path, ds))
    return out


def hair(detail=1.25):
    grow = 3.0
    base = melt([ball([0, 4, 39], [150 + 2 * grow, 186 + 2 * grow, 150 + 2 * grow]), ball([0, 34, 38], [152 + 2 * grow, 124 + 2 * grow, 128 + 2 * grow], blend=30),
                 limb([[0, 24, -30], [0, 22, -92]], [[104 + 2 * grow, 104 + 2 * grow, 40], [104 + 2 * grow, 108 + 2 * grow, 40]], blend=24),
                 f"keep({slab(P(LINE, 5), 300, on='yz')}, blend: 2)", carve(ball([0, 6, 30], [146, 178, 146]))], blend=8)
    L = [base]
    for path, ds in locks():
        L.append(limb([[round(float(c), 2) for c in p] for p in path], [[d, d, d * .8] for d in ds], blend=2.2))
    return cloth.part('HAIR', L, 3, detail, '#1b1613')


if __name__ == '__main__':
    os.makedirs('out/hair', exist_ok=True); open('out/hair/main.part.txt', 'w', encoding='utf-8', newline='\n').write(hair())
