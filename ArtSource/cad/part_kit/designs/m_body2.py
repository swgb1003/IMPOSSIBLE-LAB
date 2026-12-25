# 体を助ける部品と、体を守る部品（2026-12-25、部品 200 種類）。背中は +Y、前は -Y
from pd import *

ELR = lambda a, b, t: f"({EL(a, b)} - {EL(a - 2 * t, b - 2 * t)})"        # 楕円の輪


# ---- ゴムバンド（織りの面・両端の輪・縫い目） ----
k = Kit('KIT_power_band_box', 40, 500, 4, 2200, u='xy', z=(-190, 190))
k.body('', 'cloth').add('f', -1.4, 1.4, R(40, 420), ec=.4, sc=.4)
k.body('WEAVE', 'dark').add('f', 1.2, 1.75, rep(R(1.2, 418), [(-13.4 + 5.4 * i, 0) for i in range(6)])).add('f', -1.75, -1.2, rep(R(1.2, 418), [(-13.4 + 5.4 * i, 0) for i in range(6)]))
k.body('LOOP', 'dark').add('f', -2, 2, [f"{R(40, 46, 0, 227, 4)} - {S((-9, 229), (9, 229), 18)}", f"{R(40, 46, 0, -227, 4)} - {S((-9, -229), (9, -229), 18)}"], ec=.6, sc=.6)
k.body('STITCH', 'paper').add('f', 1.8, 2.12, rep(f"({R(33, 1)} + {tn(R(1, 20), 58)} + {tn(R(1, 20), -58)})", [(0, 208), (0, -208)]))
k.body('ACC', 'blue').add('f', 1.3, 1.95, rep(R(2.6, 418), [(-18, 0), (18, 0)]))

k = Kit('KIT_power_band_box@pwb-light', 8, 500, 8, 2200, u='xy', z=(-190, 190))
k.body('', 'cloth', q=.8).cyl('z', 7, -205, 205)
k.body('SPIRAL', 'paper', q=1.6).helix(6.8, 34, 12, .8, (0, 0, -204))
k.body('END', 'metal').cyl('z', 8, 200, 216, ec=.8, sc=.8).cyl('z', 8, -216, -200, ec=.8, sc=.8)
k.body('HOOK', 'metal').add('f', -1.1, 1.1, [f"({R(8, 34, 0, s * 232.6, 3.8)} - {R(4.6, 30, 0, s * 232.6, 2.2)})" for s in (-1, 1)], ec=.5, sc=.5)
k.body('ACC', 'blue').rev('z', [(3.6, 206), (4.15, 206), (4.15, 210), (3.6, 210)]).rev('z', [(3.6, -210), (4.15, -210), (4.15, -206), (3.6, -206)])

# ---- 関節のサポーター（布の筒・横の支えの板・留めるベルト） ----
k = Kit('KIT_joint_brace_box', 150, 320, 150, 4600)
k.body('', 'cloth', q=.7).loft([(-156, EL(108, 112)), (-70, EL(116, 122)), (0, EL(118, 126)), (70, EL(126, 132)), (156, EL(138, 142))]).loftcut([(-158, EL(98, 102)), (-70, EL(106, 112)), (0, EL(108, 116)), (70, EL(116, 122)), (158, EL(128, 132))]).sub('f', 20, 80, EL(52, 62, 0, 2))
k.body('TRIM', 'dark', q=.7).add('z', 150, 157, ELR(139.6, 143.6, 7.4), ec=1.4, sc=1).add('z', -157, -150, ELR(110.6, 114.6, 7.4), sc=1.4, ec=1)
k.body('PAD', 'rubber', q=.8).sculpt([limb([[29 * math.cos(math.radians(a)), -59 + abs(math.cos(math.radians(a))) * 5.5, 2 + 34 * math.sin(math.radians(a))] for a in range(0, 361, 30)], [7] * 13)], tris=520)
for i, s in enumerate((-1, 1)):
    lo, hi = sorted((s * 59, s * 64.5))
    k.body('SPLINT', 'metal', sub='lr'[i]).add('x', lo, hi, [S((0, 14), (0, 118), 19), S((0, -14), (0, -118), 17)], ec=1.4, sc=1.4)
    lo, hi = sorted((s * 60, s * 69))
    k.body('HINGE', 'dark', sub='lr'[i]).cyl('x', 38, lo, hi, (0, 0), ec=1.6, sc=1.6)
    lo, hi = sorted((s * 66, s * 70.4))
    k.body('ACC', 'blue', sub='lr'[i]).add('x', lo, hi, f"{C(29)} - {C(22)}")
    lo, hi = sorted((s * 67, s * 71))
    k.body('PIN', 'metal', sub='lr'[i]).cyl('x', 11, lo, hi, ec=.8, sc=.8)
k.body('BELT', 'dark', q=.7).add('z', 84, 112, ELR(139, 143, 4), ec=.8, sc=.8).add('z', -112, -84, ELR(126, 131, 5), ec=.8, sc=.8)
k.body('BUCKLE', 'metal').add('f', 69, 73.4, f"{R(34, 34, 22, 98, 4)} - {R(24, 23, 22, 98, 2)}", ec=.8).add('f', 63, 67.8, f"{R(34, 34, 22, -98, 4)} - {R(24, 23, 22, -98, 2)}", ec=.8)

k = Kit('KIT_joint_brace_box@jbr-wrist', 80, 100, 65, 3200)
k.body('', 'cloth', q=.7).loft([(-50, EL(64, 48)), (-10, EL(62, 47)), (20, EL(70, 52)), (50, EL(76, 56))]).loftcut([(-52, EL(56, 40)), (-10, EL(54, 39)), (20, EL(62, 44)), (52, EL(68, 48))]).sub('x', 10, 60, EL(24, 30, -2, 24))
k.body('TRIM', 'dark', q=.7).add('z', 45, 50, ELR(77.6, 57.6, 5.6), ec=1).add('z', -50, -45, ELR(65.6, 49.6, 5.6), sc=1)
k.body('STAY', 'metal').add('f', 21, 25.6, S((0, -34), (0, 34), 15), ec=1, sc=.6)
k.body('BELT', 'dark', q=.7).add('z', -34, -8, ELR(68, 53, 4), ec=.8, sc=.8)
k.body('VELCRO', 'gray').add('f', 24.6, 28, R(26, 22, -14, -21, 3), ec=.8)
k.body('RING', 'metal').add('f', 24.6, 29.4, f"{R(11, 30, 10, -21, 3)} - {R(5, 24, 10, -21, 1.6)}", ec=.7)
k.body('ACC', 'blue').add('f', 27.6, 28.5, R(12, 3, -14, -21, 1.2))

# ---- 外骨格（背中・脚・腕） ----
k = Kit('KIT_exo_frame_box', 360, 560, 120, 4800)
sp = [(0, 40, -230), (0, 46, -130), (0, 36, 0), (0, 46, 130), (0, 38, 220)]
k.body('', 'metal', q=.8).curve([(x - 26, y, z) for x, y, z in sp], 15).curve([(x + 26, y, z) for x, y, z in sp], 15)
k.body('CROSS', 'dark').add('f', -48, -34, [R(76, 26, 0, z, 6) for z in (-150, -40, 60, 160)], ec=2, sc=2)
k.body('SHOULDER', 'dark').curve([(-24, 40, 222), (-70, 44, 250), (-104, 20, 268), (-112, -30, 258), (-112, -52, 210)], 17).curve([(24, 40, 222), (70, 44, 250), (104, 20, 268), (112, -30, 258), (112, -52, 210)], 17)
k.body('PAD', 'cloth').sculpt([slab(R(150, 210, 0, 40, 40), 16, on='xz', round=6, at=[0, 22, 0]), limb([[-108, 22, 246], [-112, -24, 236], [-112, -46, 190]], [[34, 12, 14]] * 3), limb([[108, 22, 246], [112, -24, 236], [112, -46, 190]], [[34, 12, 14]] * 3)], tris=900)
k.body('BELT', 'dark', q=.6).add('z', -262, -200, f"{ELR(354, 116, 10)} - {R(130, 80, 0, -60)}", ec=3, sc=3)
k.body('HIP', 'metal').cyl('x', 56, 166, 180, (0, -231), ec=2, sc=2).cyl('x', 56, -180, -166, (0, -231), ec=2, sc=2)
k.body('ACC', 'blue').add('x', 179, 180.6, f"{C(44, 0, -231)} - {C(35, 0, -231)}").add('x', -180.6, -179, f"{C(44, 0, -231)} - {C(35, 0, -231)}").add('f', -48.9, -47.5, [R(40, 4, 0, z, 1.5) for z in (-150, -40, 60, 160)])
k.body('SPRING', 'metal', q=2.4).helix(20, 9, 8, 3.6, (0, 42, -128))
k.body('BOLT', 'dark').add('f', -50, -46, [rep(C(9), [(-26, z), (26, z)]) for z in (-150, 60, 160)], sc=1)

k = Kit('KIT_exo_frame_box@exo-leg', 120, 820, 140, 4800)
k.body('', 'metal').add('x', 34, 46, [S((0, 60), (0, 340), 34), S((0, -56), (-4, -350), 30)], ec=2, sc=2).sub('x', 42, 48, [S((0, 100), (0, 290), 13), S((-1, -100), (-3, -300), 11)])
k.body('HIPJ', 'dark', q=.7).cyl('x', 74, 28, 50, (0, 366), ec=2.4, sc=2.4)
k.body('KNEE', 'dark', q=.7).cyl('x', 66, 28, 54, (0, 4), ec=2.4, sc=2.4)
k.body('CAPS', 'metal').cyl('x', 34, 49, 54, (0, 366), ec=1.4).cyl('x', 30, 53, 58, (0, 4), ec=1.4)
k.body('ACC', 'blue').add('x', 49.4, 50.8, f"{C(60, 0, 366)} - {C(50, 0, 366)}").add('x', 53.4, 54.8, f"{C(54, 0, 4)} - {C(44, 0, 4)}")
for i, (z, a, b, h) in enumerate(((210, 104, 132, 60), (-150, 92, 112, 52))):
    k.body('CUFF', 'dark', sub='ab'[i], q=.7).add('z', z - h / 2, z + h / 2, f"({mv(EL(a, b), -14, 0)} - {mv(EL(a - 12, b - 12), -14, 0)}) & {R(200, b * .74, 0, b * .2)}", ec=2, sc=2)
    k.body('PAD', 'cloth', sub='ab'[i], q=.7).add('z', z - h / 2 + 5, z + h / 2 - 5, f"({mv(EL(a - 11, b - 11), -14, 0)} - {mv(EL(a - 28, b - 28), -14, 0)}) & {R(200, b * .72, 0, b * .2)}", ec=3, sc=3)
    k.body('STRAP', 'dark', sub='ab'[i], q=.8).add('z', z - 13, z + 13, f"({mv(EL(a + 1, b + 1), -14, 0)} - {mv(EL(a - 6, b - 6), -14, 0)}) & {R(200, b, 0, -b * .4)}", ec=.8, sc=.8)
k.body('FOOT', 'metal').add('z', -408, -400, S((-14, -44), (-14, 40), 70), ec=2, sc=2).add('x', 28, 44, P([(-24, -404), (24, -404), (10, -336), (-16, -336)], [4, 4, 8, 8]), ec=2, sc=2)
k.body('MAT', 'rubber').add('z', -400.4, -397, S((-14, -44), (-14, 40), 60)).add('z', -410, -407.6, S((-14, -44), (-14, 40), 66))
k.body('MOTOR', 'dark').cyl('x', 44, 8, 29, (0, 4), sc=1.6)

k = Kit('KIT_exo_frame_box@exo-arm', 90, 560, 90, 4200)
k.body('', 'metal').add('x', 24, 33, [S((0, 34), (0, 234), 25), S((0, -34), (0, -224), 22)], ec=1.6, sc=1.6).sub('x', 30, 34, [S((0, 74), (0, 200), 9), S((0, -74), (0, -190), 8)])
k.body('ELBOW', 'dark', q=.7).cyl('x', 50, 18, 39, (0, 0), ec=2, sc=2)
k.body('SHOULDER', 'dark', q=.7).cyl('x', 56, 16, 37, (0, 250), ec=2, sc=2)
k.body('CAPS', 'metal').cyl('x', 24, 38, 43, ec=1.2).cyl('x', 26, 36, 41, (0, 250), ec=1.2)
k.body('ACC', 'blue').add('x', 38.4, 39.8, f"{C(42)} - {C(33)}").add('x', 36.4, 37.8, f"{C(46, 0, 250)} - {C(37, 0, 250)}")
for i, (z, a, b, h) in enumerate(((130, 76, 84, 46), (-110, 68, 74, 42))):
    k.body('CUFF', 'dark', sub='ab'[i], q=.7).add('z', z - h / 2, z + h / 2, f"({mv(EL(a, b), -9, 0)} - {mv(EL(a - 9, b - 9), -9, 0)}) & {R(200, b * .76, 0, b * .18)}", ec=1.6, sc=1.6)
    k.body('PAD', 'cloth', sub='ab'[i], q=.7).add('z', z - h / 2 + 4, z + h / 2 - 4, f"({mv(EL(a - 8, b - 8), -9, 0)} - {mv(EL(a - 22, b - 22), -9, 0)}) & {R(200, b * .74, 0, b * .18)}", ec=2, sc=2)
    k.body('STRAP', 'dark', sub='ab'[i], q=.8).add('z', z - 10, z + 10, f"({mv(EL(a + 1, b + 1), -9, 0)} - {mv(EL(a - 5, b - 5), -9, 0)}) & {R(200, b, 0, -b * .4)}", ec=.7, sc=.7)
k.body('GRIP', 'rubber', q=.7).cyl('x', 24, -36, 22, (0, -246), ec=3, sc=2)
k.body('LINK', 'metal').add('x', 20, 30, S((0, -216), (0, -246), 22), ec=1.4, sc=1.4).cyl('x', 10, -40, 24, (0, -246), sc=1)
k.body('SPRING', 'metal', q=2.4).helix(13, 7, 11, 2.6, (12, 0, 40))

# ---- 腰のベルト（背中が高く、前は細い。支えの板・面ファスナー） ----
def lumbar(key, w, h, d, t, front=.55, stays=4, tris=3600):
    k = Kit(key, w, h, d, tris)
    b = k.body('', 'cloth', q=.6).add('z', -h / 2, h / 2, ELR(w, d, t), ec=1.4, sc=1.4)
    cut = h * (1 - front) / 2
    for s in (-1, 1):       # 前へ行くほど細くする
        b.sub('x', -w, w, P([(-d, s * (h / 2 + 5)), (d * .1, s * (h / 2 + 5)), (-d * .25, s * (h / 2 - cut)), (-d, s * (h / 2 - cut))][::s], [0, 14, 14, 0][::s]))
    k.body('STAY', 'dark').add('f', -d / 2 - .3, -d / 2 + t + 1, [S((x, -h / 2 + 16), (x, h / 2 - 16), 11) for x in ([-54, -20, 20, 54] if stays == 4 else [-24, 24])], sc=1)
    k.body('MESH', 'dark').add('f', -d / 2 - .1, -d / 2 + 2, [R(7, h - 40, x, 0, 2) for x in (-37, 0, 37)])
    fh = h * front
    k.body('FLAP', 'dark').add('z', -fh / 2 + 3, fh / 2 - 3, f"{ELR(w + 1.4, d + 1.4, t)} & {R(w * .42, d * .5, w * .06, -d * .5)}", ec=1, sc=1)
    k.body('VELCRO', 'gray').add('f', d / 2 - 3, d / 2 + .9, R(w * .1, fh - 16, -w * .1, 0, 4), ec=.5)
    k.body('ACC', 'blue').add('f', d / 2 - 2, d / 2 + 1.5, R(w * .07, 9, w * .08, 0, 2), ec=.4)
    k.body('SIDE', 'dark', q=.7).add('z', -8, 8, f"{ELR(w + .8, d + .8, t)} - {R(w * .46, d * 2)}", ec=.8, sc=.8)
    return k


lumbar('KIT_lumbar_belt_box', 340, 160, 260, 8)
lumbar('KIT_lumbar_belt_box@lmb-thin', 320, 200, 240, 4, front=.5, stays=2, tris=3000)
k = Kit('KIT_lumbar_belt_box@lmb-tool', 350, 120, 270, 4600)
k.body('', 'cloth', q=.6).add('z', -8, 42, mv(ELR(330, 236, 6), 0, 12), ec=1.4, sc=1.4)
k.body('EDGE', 'paper', q=.7).add('z', 37, 38.4, mv(ELR(330.8, 236.8, 3), 0, 12)).add('z', -4.4, -3, mv(ELR(330.8, 236.8, 3), 0, 12))
k.body('BUCKLE', 'metal').add('f', 105, 112, f"{R(58, 58, 0, 17, 7)} - {R(40, 42, 0, 17, 3)}", ec=1.4).add('f', 106, 110.4, R(5, 46, -6, 17, 2))
for i, s in enumerate((-1, 1)):
    x = s * 118
    k.body('POUCH', 'dark', sub='lr'[i]).sculpt([slab(R(78, 92, x, -14, 12), 40, on='xz', round=9, at=[0, -72 - 18, 0])], tris=360)
    k.body('LID', 'cloth', sub='lr'[i]).add('f', 90, 113.4, R(82, 34, x, 18, 7), e=5)
    k.body('ACC', 'blue', sub='lr'[i]).add('f', 113, 114.4, R(20, 6, x, 6, 2), ec=.4)
    k.body('SNAP', 'metal', sub='lr'[i]).cyl('f', 9, 113, 115, (x, 16), ec=.6)
k.body('LOOP', 'metal').tube([(-166, 12, 0), (-171, 12, -34), (-171, -14, -34), (-166, -14, 0)], 5, bend=9).tube([(166, 12, 0), (171, 12, -34), (171, -14, -34), (166, -14, 0)], 5, bend=9)
k.body('BACK', 'dark').add('f', -134, -121, R(150, 74, 0, 17, 20), s=5, e=2)

# ---- つえの先 ----
k = Kit('KIT_cane_tip_cylinder', 42, 50, 42, 2600, u='xz')
b = k.body('', 'rubber', q=.6).rev('z', [(9.6, -14), (0, -14), (0, -25), (19.6, -25), (21, -23), (21, -17), (15, -11), (14, 22), (13, 25), (9.6, 25)], r=[0, 0, 0, 1.4, 1, 2, 5, 1.4, .8, .4])
b.rev('z', [(13.4, 2), (16, 2), (16, 4), (13.4, 4)], cut=True).rev('z', [(13.4, 9), (16, 9), (16, 11), (13.4, 11)], cut=True).rev('z', [(8, -26), (10, -26), (10, -23.6), (8, -23.6)], cut=True).rev('z', [(14, -26), (16, -26), (16, -23.6), (14, -23.6)], cut=True)
k.body('RING', 'metal', q=.6).rev('z', [(9.6, 18), (14.7, 18), (14.7, 20.6), (9.6, 20.6)], r=.4)
k.body('ACC', 'blue', q=.6).rev('z', [(20.4, -20.8), (21.15, -20.8), (21.15, -19), (20.4, -19)])

k = Kit('KIT_cane_tip_cylinder@cnt-quad', 170, 90, 170, 4000, u='xz')
k.body('', 'metal', q=.8).rev('z', [(11, -10), (16, -10), (16, 45), (11, 45)], r=1.2).add('z', -16, -6, [f"{C(56)}"], ec=2, sc=2)
lg = k.body('LEG', 'metal')
for s, t in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
    lg.tube([(s * 12, t * 12, -11), (s * 40, t * 40, -11), (s * 58, t * 58, -34)], 13, bend=22)
k.body('FOOT', 'rubber', q=.8).add('z', -45, -26, rep(C(26), corners(62, 62)), ec=3, sc=1.6)
k.body('CLAMP', 'dark').add('z', 24, 38, f"{C(42)} + {R(20, 22, 0, -20, 4)} - {C(31)}", ec=1.4, sc=1.4).screws('f', 30.6, [(0, 31)], 8)
k.body('ACC', 'blue', q=.7).rev('z', [(15.4, 10), (16.7, 10), (16.7, 15), (15.4, 15)])

k = Kit('KIT_cane_tip_cylinder@cnt-ice', 50, 70, 50, 2600, u='xz')
k.body('', 'rubber', q=.6).rev('z', [(10, 8), (10, -18), (0, -18), (0, -24), (22, -24), (25, -21), (25, -14), (17, -8), (16, 35), (10, 35)], r=[0, 0, 0, 0, 2, 2, 3, 6, 1.6, .6])
k.body('SPIKE', 'metal').add('z', -35, -23, rep(NG(8, 4.6), ringp(5, 32)), draft=-9).add('z', -35, -23, NG(8, 6), draft=-9)
k.body('PLATE', 'metal', q=.6).cyl('z', 42, -26, -23.4, sc=.6)
k.body('LEVER', 'dark').add('f', 15, 21, R(12, 34, 0, 10, 4), ec=1.4).add('f', 20, 23.6, R(12, 8, 0, 24, 2), ec=1)
k.body('ACC', 'blue', q=.6).rev('z', [(15.6, 28), (16.8, 28), (16.8, 31), (15.6, 31)])

# ---- 肩当て（長い向きは奥行き） ----
k = Kit('KIT_shoulder_pad_box', 70, 20, 300, 2600, x=(-8, 8), y=(-90, 90))
k.body('', 'cloth').sculpt([limb([[0, -104, -3], [0, -50, 2.6], [0, 0, 3.6], [0, 50, 2.6], [0, 104, -3]], [[56, 60, 11], [66, 70, 12.4], [68, 70, 12.6], [66, 70, 12.4], [56, 60, 11]])], tris=760)
k.body('PIPE', 'dark').sculpt([limb([[x, y, z] for x, y, z in [(28, -110, -3), (33.4, -50, 2.4), (34, 0, 3.4), (33.4, 50, 2.4), (28, 110, -3), (0, 137, -4.4), (-28, 110, -3), (-33.4, 50, 2.4), (-34, 0, 3.4), (-33.4, -50, 2.4), (-28, -110, -3), (0, -137, -4.4), (28, -110, -3)]], [3.4] * 13)], tris=700)
k.body('GRIP', 'rubber').add('z', -7.6, -2, rep(R(34, 4, r=1.8), [(0, -60 + 12 * i) for i in range(11)]))
k.body('TAB', 'dark').add('z', -8, -4, [f"{R(46, 26, 0, y, 5)} - {R(34, 5, 0, y + s * 4, 1.6)}" for y, s in ((136, 1), (-136, -1))], ec=.8, sc=.8)
k.body('ACC', 'blue').add('z', 8.6, 9.9, S((0, -34), (0, 34), 5), ec=.4)
k = Kit('KIT_shoulder_pad_box@shp-gel', 70, 18, 280, 3200, x=(-8, 8), y=(-90, 90))
k.body('', 'cloth').sculpt([limb([[0, -96, -3], [0, -48, 0], [0, 0, 1], [0, 48, 0], [0, 96, -3]], [[56, 58, 9], [66, 66, 10], [68, 66, 10], [66, 66, 10], [56, 58, 9]])], tris=640)
k.body('GEL', 'blue').sculpt([ball([x, y, 5.2 - abs(y) * .014 - abs(x) * .03], [17, 17, 6.4]) for j, y in enumerate(range(-84, 85, 21)) for x in ((-18, 0, 18) if j % 2 else (-9, 9))], blend=1, tris=900)
k.body('TAB', 'dark').add('z', -7, -3.4, [f"{R(46, 26, 0, y, 5)} - {R(34, 5, 0, y + s * 4, 1.6)}" for y, s in ((126, 1), (-126, -1))], ec=.8, sc=.8)
k.body('ACC', 'paper').add('z', 5.4, 6.9, S((-20, 0), (20, 0), 3), ec=.3)

# ---- ひざ当て・ひじ当て・腰のパッド ----
k = Kit('KIT_joint_pad_box', 140, 180, 70, 4200)
k.body('', 'cloth').sculpt([melt([slab(R(126, 172, 0, 0, 44), 30, on='xz', round=13, at=[0, 14, 0]), ball([0, -2, 4], [112, 50, 134])]), carve(ball([0, 60, 0], [104, 104, 230]), 4)], tris=1000)
k.body('SHELL', 'dark').sculpt([ball([0, -8, 8], [98, 52, 108]), "keep(" + slab(R(96, 108, 0, 8, 34), 60, on='xz', at=[0, -30, 0]) + ", blend: 3)"], tris=640)
k.body('RIB', 'rubber').sculpt([ball([0, -8.6, 8], [98.6, 54, 108.6]), "keep(" + melt([slab(R(58, 5, 0, z, 2), 60, on='xz', at=[0, -34, 0]) for z in (-14, 0, 14, 28)]) + ", blend: 1)"], tris=420)
k.body('STRAP', 'dark').add('f', -28, -24.6, [R(138, 26, 0, 52, 4), R(138, 26, 0, -52, 4)], ec=.6, sc=.6)
k.body('BUCKLE', 'metal').add('f', -24, -18, rep(f"({R(12, 32, r=3)} - {R(5.4, 24, r=1.4)})", [(-61, 52), (61, 52), (-61, -52), (61, -52)]), ec=.8, sc=.8)
k.body('ACC', 'blue').sculpt([ball([0, -9, 8], [99, 54.4, 109]), "keep(" + slab(R(8, 26, 0, -34, 3), 60, on='xz', at=[0, -30, 0]) + ", blend: 1)"], tris=120)
k = Kit('KIT_joint_pad_box@jpd-hip', 190, 220, 25, 2600)
k.body('', 'cloth').sculpt([ball([0, 4, 0], [184, 24, 214]), carve(slab(R(260, 260), 60, on='xz', at=[0, 36, 0]), 2)], tris=700)
k.body('CELL', 'foam').sculpt([ball([0, 2, 0], [186, 27, 216]), "keep(" + melt([slab(NG(6, 26, x + (17 if j % 2 else 0), z, 30), 60, on='xz', at=[0, -30, 0], round=2) for j, z in enumerate(range(-58, 59, 29)) for x in range(-51 if j % 2 else -34, 35, 34)]) + ", blend: 1.5)"], tris=1100)
k.body('EDGE', 'dark').sculpt([limb([[91 * math.cos(math.radians(a)), 5, 106 * math.sin(math.radians(a))] for a in range(0, 361, 24)], [6] * 16)], tris=480)
k.body('ACC', 'blue').add('f', 1.4, 4.6, S((-12, -88), (12, -88), 6), ec=.5)

# ---- ゴーグル（目は -Y を向く。顔は +Y 側） ----
def arc_band(a, b, t, y0):
    """前へ丸く張り出した帯（上から見た形）。"""
    return f"(({mv(EL(a, b), 0, y0)} - {mv(EL(a - 2 * t, b - 2 * t), 0, y0)}) & {R(a * 1.2, b * .56, 0, y0 - b * .3)})"


k = Kit('KIT_goggles_box', 170, 85, 90, 4200)
face = [(-62, 30), (-40, 38), (-16, 36), (-9, 12), (0, 4), (9, 12), (16, 36), (40, 38), (62, 30), (68, 0), (58, -30), (30, -38), (12, -30), (0, -20), (-12, -30), (-30, -38), (-58, -30), (-68, 0)]
lens_ = lambda g: P([(x * (1 - g / 70), (z - 0) * (1 - g / 42)) for x, z in [(-70, 28), (-46, 38), (46, 38), (70, 28), (74, 0), (64, -28), (34, -38), (14, -28), (0, -14), (-14, -28), (-34, -38), (-64, -28), (-74, 0)]], 9)
b = k.body('', 'dark', q=.8).add('z', -42, 42, arc_band(168, 150, 11, 38), ec=1, sc=1).sub('f', -60, 60, f"{R(400, 200)} - {lens_(0)}").sub('f', 14, 60, lens_(9))
k.body('LENS', 'glass', q=.6).add('z', -34, 34, arc_band(164, 146, 2.4, 38)).sub('f', -60, 60, f"{R(400, 200)} - {lens_(6)}")
k.body('SEAL', 'rubber', q=.8).add('z', -40, 40, arc_band(150, 132, 6, 40)).sub('f', -60, 60, f"{R(400, 200)} - {lens_(2)}").sub('f', -60, 60, lens_(12))
k.body('VENT', 'dark').add('z', 37, 41, [R(10, 6, x, -24 + abs(x) * .28, 2) for x in (-45, -27, -9, 9, 27, 45)], ec=.8)
k.body('ACC', 'blue').add('x', 70, 80.6, R(20, 20, 16, 0, 5), ec=1.2).add('x', -80.6, -70, R(20, 20, 16, 0, 5), sc=1.2)
k.body('STRAP', 'cloth', q=.7).add('z', -13, 13, f"({mv(EL(160, 72), 0, 9)} - {mv(EL(155, 67), 0, 9)}) & {R(200, 60, 0, 48)}", ec=.5, sc=.5)

k = Kit('KIT_goggles_box@ggl-swim', 160, 45, 60, 4000)
cup = lambda x, w, d_, h, y=0, z=0: ball([x, y, z], [w, d_, h])
for i, s in enumerate((-1, 1)):
    k.body('LENS', 'glass', sub='lr'[i]).sculpt([cup(s * 34, 50, 26, 34, -12), "keep(" + slab(R(80, 60, s * 34, 0), 20, on='xz', at=[0, -20, 0]) + ")"], tris=220)
    k.body('', 'dark', sub='' if i == 0 else 'r').sculpt([cup(s * 34, 58, 30, 41, -8), carve(cup(s * 34, 49, 60, 33, -8), 1), "keep(" + slab(R(90, 70, s * 34, 0), 24, on='xz', at=[0, -8, 0]) + ")"], tris=420)
    k.body('SEAL', 'rubber', sub='lr'[i]).sculpt([limb([[s * 34 + 25 * math.cos(math.radians(a)), 2.4 + 5 * max(0, s * math.cos(math.radians(a))), 17 * math.sin(math.radians(a))] for a in range(0, 361, 30)], [[6.4, 8, 6.4]] * 13)], tris=300)
k.body('NOSE', 'rubber').curve([(-11, -9, 2), (-5, -13, 5), (5, -13, 5), (11, -9, 2)], 4.6)
k.body('STRAP', 'rubber', q=.7).add('z', -4.6, 6.4, f"({mv(EL(156, 74), 0, -8)} - {mv(EL(151, 69), 0, -8)}) & {R(200, 60, 0, 22)}", ec=.6, sc=.6)
k.body('ACC', 'blue').add('x', 61, 72, R(12, 13, 2, 1, 3), ec=1).add('x', -72, -61, R(12, 13, 2, 1, 3), sc=1)

k = Kit('KIT_goggles_box@ggl-snow', 180, 100, 100, 4200)
sn_ = lambda g: P([(x * (1 - g / 78), z * (1 - g / 50)) for x, z in [(-74, 32), (-48, 46), (48, 46), (74, 32), (80, 0), (72, -32), (40, -46), (18, -38), (0, -22), (-18, -38), (-40, -46), (-72, -32), (-80, 0)]], 13)
k.body('', 'dark', q=.8).add('z', -50, 50, arc_band(178, 176, 12, 46), ec=1.4, sc=1.4).sub('f', -70, 70, f"{R(400, 220)} - {sn_(0)}").sub('f', 20, 70, sn_(7))
k.body('LENS', 'screen', q=.5).add('z', -44, 44, arc_band(177, 175, 2.6, 46)).sub('f', -70, 70, f"{R(400, 220)} - {sn_(5)}")
k.body('FOAM', 'foam', q=.8).add('z', -47, 47, arc_band(158, 154, 9, 49)).sub('f', -70, 70, f"{R(400, 220)} - {sn_(3)}").sub('f', -70, 70, sn_(14))
k.body('STRAP', 'cloth', q=.7).add('z', -20, 20, f"({mv(EL(174, 86), 0, 7)} - {mv(EL(169, 81), 0, 7)}) & {R(200, 60, 0, 50)}", ec=.5, sc=.5)
k.body('ACC', 'orange').add('z', -20.4, 20.4, f"({mv(EL(174.8, 86.8), 0, 7)} - {mv(EL(170, 82), 0, 7)}) & {R(60, 60, 0, 50)}")

# ---- 耳当て・耳栓 ----
def earmuff(key, w, h, d, small=False):
    s = w / 170
    k = Kit(key, w, h, d, 4400)
    for i, g in enumerate((-1, 1)):
        x = g * 62 * s
        k.body('', 'dark', sub='' if i == 0 else 'r').sculpt([ball([x + g * 1 * s, 0, -44 * s], [40 * s, 86 * s, 108 * s]), carve(slab(R(200 * s, 240 * s, 0, 0), 80 * s, on='yz', at=[x - g * 48 * s, 0, 0]), 2)], tris=520)
        k.body('PAD', 'cloth', sub='lr'[i]).sculpt([limb([[x - g * 15 * s, 27 * s * math.cos(math.radians(a)), (-44 + 37 * math.sin(math.radians(a))) * s] for a in range(0, 361, 30)], [[17 * s, 17 * s, 17 * s]] * 13)], tris=520)
        lo, hi = sorted((g * 80 * s, g * 84.6 * s))
        k.body('ACC', 'blue', sub='lr'[i]).sculpt([ball([x + g * 1.6 * s, 0, -44 * s], [41.6 * s, 88 * s, 110 * s]), "keep(" + slab(EL(44 * s, 58 * s, 0, -44 * s), 90 * s, on='yz', at=[g * 100 * s, 0, 0]) + ", blend: 1)"], tris=200)
        k.body('YOKE', 'metal', sub='lr'[i]).curve([(g * 82 * s, 0, 34 * s), (g * 84.4 * s, 0, 14 * s), (g * 84.6 * s, 0, -8 * s)], 5 * s).add('z', 18 * s, 40 * s, R(9 * s, 20 * s, g * 80.6 * s, 0, 3 * s), ec=1 * s, sc=1 * s)
    k.body('BAND', 'dark').sculpt([limb([[79 * s * math.cos(math.radians(a)), 0, (32 + 62 * math.sin(math.radians(a))) * s] for a in range(0, 181, 15)], [[7 * s, 26 * s, 7 * s]] * 13)], tris=460)
    k.body('CUSHION', 'cloth').sculpt([limb([[73 * s * math.cos(math.radians(a)), 0, (32 + 57 * math.sin(math.radians(a))) * s] for a in range(35, 146, 11)], [[9 * s, 30 * s, 9 * s]] * 11)], tris=360)
    return k


earmuff('KIT_earmuff_box', 170, 200, 90)
k = Kit('KIT_earmuff_box@emf-plug', 60, 20, 14, 2400, own=True)
for i, g in enumerate((-1, 1)):
    a = g * 24
    k.body('', 'orange', sub='' if i == 0 else 'r').rev('z', [(0, -7), (4, -7), (6.6, -3.6), (6.6, -1.6), (3.6, 0), (5.4, 1.4), (5.4, 3.2), (3, 4.4), (4, 5.4), (4, 7), (2.6, 9.6), (0, 9.8)], (a, 0), r=[0, 1, 1.4, .8, .8, .6, .6, .6, .5, .8, 1, 0])
    k.body('STEM', 'white', sub='lr'[i]).cyl('z', 4.6, -9.8, -6, (a, 0), sc=.8)
k.body('CORD', 'blue').curve([(-24, 0, -9), (-20, -5, -8.4), (-8, -4.4, -8), (0, 2, -8), (8, -4.4, -8), (20, -5, -8.4), (24, 0, -9)], 1.7)
earmuff('KIT_earmuff_box@emf-kids', 140, 170, 75)

# ---- マスク ----
k = Kit('KIT_face_mask_box', 130, 110, 60, 3400, own=True)
k.body('', 'paper').sculpt([melt([ball([0, 24, -4], [120, 100, 96]), ball([0, 2, 24], [40, 56, 46]), ball([0, 4, -30], [70, 50, 36])]), carve(slab(R(300, 300), 100, on='xz', at=[0, 79, 0]), 1), carve(melt([ball([0, 28, -4], [114, 100, 90]), ball([0, 6, 24], [34, 54, 40]), ball([0, 8, -30], [64, 50, 30])]), 1)], blend=14, tris=1300)
k.body('EDGE', 'gray').sculpt([limb([[60 * math.cos(math.radians(a)), 27, (-4 + 48 * math.sin(math.radians(a))) + (9 * max(0, math.sin(math.radians(a))) ** 12)] for a in range(0, 361, 18)], [[4, 4, 4]] * 21)], tris=420)
k.body('NOSE', 'metal').curve([(-24, 12, 38), (-13, -4, 39), (0, -12.6, 39.6), (13, -4, 39), (24, 12, 38)], 3.6)
k.body('VALVE', 'gray').cyl('f', 30, 22, 29.4, (0, -12), ec=2).add('f', 29, 30, [R(20, 2, 0, z, .8) for z in (-18, -12, -6)])
k.body('ACC', 'blue').add('f', 28.6, 29.9, f"{C(27, 0, -12)} - {C(24, 0, -12)}")
k.body('STRAP', 'yellow').curve([(-58, 24, 16), (-50, 30, 34), (-20, 30, 51), (20, 30, 51), (50, 30, 34), (58, 24, 16)], 2.4).curve([(-58, 24, -20), (-46, 30, -40), (-16, 30, -53), (16, 30, -53), (46, 30, -40), (58, 24, -20)], 2.4)

k = Kit('KIT_face_mask_box@msk-cloth', 170, 100, 40, 3000)
fold = lambda t: [limb([[-56, 12, z + .4 * t], [-30, -4, z], [0, -12, z - 2], [30, -4, z], [56, 12, z + .4 * t]], [[10, 5, 25]] + [[34, 6, 25]] * 3 + [[10, 5, 25]]) for z in (-34, -17, 0, 17, 34)]
k.body('', 'cloth').sculpt(fold(1), blend=3, tris=1100)
k.body('HEM', 'paper').curve([(-56, 12, 43), (-30, -4.6, 46), (0, -13, 46.4), (30, -4.6, 46), (56, 12, 43)], 3.4).curve([(-56, 12, -43), (-30, -4.6, -46), (0, -13, -46.4), (30, -4.6, -46), (56, 12, -43)], 3.4)
k.body('EAR', 'paper').curve([(-57, 13, 40), (-76, 17, 34), (-83, 18, 0), (-76, 17, -34), (-57, 13, -40)], 3).curve([(57, 13, 40), (76, 17, 34), (83, 18, 0), (76, 17, -34), (57, 13, -40)], 3)
k.body('ACC', 'blue').add('x', 76, 86, R(8, 10, 18, 0, 3), ec=1, sc=1).add('x', -86, -76, R(8, 10, 18, 0, 3), ec=1, sc=1)

k = Kit('KIT_face_mask_box@msk-cart', 160, 120, 110, 4800)
k.body('', 'rubber').sculpt([melt([ball([0, 30, -6], [96, 84, 88]), ball([0, 14, 26], [40, 60, 54]), ball([0, 14, -34], [56, 56, 36])]), carve(slab(R(300, 300), 100, on='xz', at=[0, 101, 0]), 2), carve(ball([0, 48, -4], [82, 84, 84]), 2)], blend=16, tris=1100)
for i, g in enumerate((-1, 1)):
    k.body('CART', 'gray', sub='lr'[i]).raw(f"frame f{i} = place(origin: [{n(g * 40)}, -8, -14], z: [{n(g * .72)}, -0.69, 0], x: [0, 0, 1])").raw(f"sketch c{i} on f{i} {{ a = {C(56)} }}").raw(f"x{i} = extrude(c{i}, 24)").raw(f"y{i} = fillet(edges(x{i}.end, x{i}.sides), 4)")
    k.body('ACC', 'blue', sub='lr'[i]).raw(f"frame f{i} = place(origin: [{n(g * (40 + .72 * 8))}, {n(-8 - .69 * 8)}, -14], z: [{n(g * .72)}, -0.69, 0], x: [0, 0, 1])").raw(f"sketch c{i} on f{i} {{ a = {C(57)} - {C(50)} }}").raw(f"x{i} = extrude(c{i}, 5)")
    k.body('GRILL', 'dark', sub='lr'[i]).raw(f"frame f{i} = place(origin: [{n(g * (40 + .72 * 23.6))}, {n(-8 - .69 * 23.6)}, -14], z: [{n(g * .72)}, -0.69, 0], x: [0, 0, 1])").raw(f"sketch c{i} on f{i} {{ a = {C(40)} - {C(36)} + {C(28)} - {C(24)} + {C(16)} - {C(12)} + {C(5)} }}").raw(f"x{i} = extrude(c{i}, 1.4)")
for i, g in enumerate((-1, 1)):
    k.body('NECK', 'dark', sub='lr'[i]).raw(f"frame f{i} = place(origin: [{n(g * (40 - .72 * 24))}, {n(-8 + .69 * 24)}, -14], z: [{n(g * .72)}, -0.69, 0], x: [0, 0, 1])").raw(f"sketch c{i} on f{i} {{ a = {C(36)} }}").raw(f"x{i} = extrude(c{i}, 25)")
k.body('VALVE', 'dark').cyl('f', 28, 14, 27, (0, -34), ec=2).add('f', 26.6, 27.8, [mv(spin(R(8, 2, 7, 0), 5), 0, -34)])
k.body('STRAP', 'cloth').add('z', -8, 8, f"({mv(EL(156, 64), 0, 22)} - {mv(EL(152, 60), 0, 22)}) & {R(200, 60, 0, 50)}", ec=.5, sc=.5)
