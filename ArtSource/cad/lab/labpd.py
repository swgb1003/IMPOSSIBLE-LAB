# IMPOSSIBLE LAB — 研究所の部屋の設計で使う形（2026-12-23）
# 座標は部品キットと同じ：X 右、Y 奥（前は -Y）、Z 上、mm。円い装置の部分は、中心を装置の軸に置き、正面（-Y）の向きに 1 つ作って Blender で並べる。
import math
import pd
from pd import *

pd.MATS.update({
    'warm': ('LAB_LightWarm', '#ffb35c'), 'cyan': ('LAB_LightBlue', '#57c8ff'), 'lamp': ('LAB_LightWhite', '#fff6e8'),
    'black': ('LAB_Black', '#15171a'), 'steel': ('LAB_Steel', '#8f959b'), 'alu': ('LAB_Alu', '#c3c7ca'), 'oak': ('LAB_Oak', '#b08a5e'),
    'casting': ('LAB_Casting', '#dcdedd'), 'glas': ('LAB_Glass', '#bcd6de'), 'dglass': ('LAB_DarkGlass', '#0b1116'),
    'monitor': ('LAB_Monitor', '#1f3b55'), 'amber': ('LAB_Amber', '#e08a2c'), 'concrete': ('LAB_Concrete', '#a7a49e'),
})


def LK(key, w, h, d, fine=(0.6, 0.45), tris=60000):
    k = Kit(key, w, h, d, tris)
    k.fine = fine
    return k


def pol(r, a):
    """正面（-Y）を 0 度、右回り（上から見て左 → 右が +）の角度。"""
    t = math.radians(a - 90)
    return (r * math.cos(t), r * math.sin(t))


def sector(r0, r1, a0, a1, c=0):
    """環の一部（内径・外径の半径、角度の範囲）。c は外側の角の面取り。"""
    m = (a0 + a1) / 2
    if not c:
        a, b, e, f = pol(r1, a0), pol(r1, a1), pol(r0, a1), pol(r0, a0)
        return f"path({pt(a)}, arc({pt(b)}, through: {pt(pol(r1, m))}), line({pt(e)}), arc({pt(f)}, through: {pt(pol(r0, m))}))"
    da = math.degrees(c / r1)
    p = [pol(r1 - c, a0), pol(r1, a0 + da), pol(r1, a1 - da), pol(r1 - c, a1), pol(r0, a1), pol(r0, a0)]
    return (f"path({pt(p[0])}, line({pt(p[1])}), arc({pt(p[2])}, through: {pt(pol(r1, m))}), line({pt(p[3])}), line({pt(p[4])}), "
            f"arc({pt(p[5])}, through: {pt(pol(r0, m))}))")


def ringface(r0, r1):
    return f"circle(r: {n(r1)}) - circle(r: {n(r0)})" if r0 else f"circle(r: {n(r1)})"


def keep_sector(b, r0, r1, a0, a1):
    """環の一部だけを残す（丸ごと回した形を 1 区画に切る）。"""
    sk = b._sketch('z', 0, sector(r0, r1, a0, a1))
    b.raw(f"{b._id('c')} = cut({sk}, outside: true)")
    return b


def on_arc(r, angs):
    return [pol(r, a) for a in angs]
