# からくり・人工筋肉の部品（2026-12-25、部品 200 種類）
from pd import *


def spl(ps):
    return f"spline({pts(ps)})"


def polar(f, k=48):
    """中心からの距離 f(度) で決まる輪郭の点。"""
    return [(f(360 * i / k) * math.cos(math.radians(360 * i / k)), f(360 * i / k) * math.sin(math.radians(360 * i / k))) for i in range(k)]


def threads(d, depth, pitch, z0, z1):
    """ねじ山（輪を並べた形）の断面。"""
    out, z = [(0, z0)], z0
    while z + pitch <= z1 + .01:
        out += [(d / 2 - depth, z), (d / 2 - depth, z + pitch * .3), (d / 2, z + pitch * .45), (d / 2, z + pitch * .8), (d / 2 - depth, z + pitch * .95)]
        z += pitch
    return out + [(d / 2 - depth, z1), (0, z1)]


def teeth(k, r0, r1, top=.42, bot=.62):
    """平歯車の輪郭（歯の数・谷の半径・山の半径）。"""
    p, a = [], 360 / k
    for i in range(k):
        for r, t in ((r0, -bot / 2), (r1, -top / 2 * .8), (r1, top / 2 * .8), (r0, bot / 2)):
            g = math.radians(a * (i + t))
            p.append((r * math.cos(g), r * math.sin(g)))
    return P(p)


# ---- カム ----
k = Kit('KIT_cam_cylinder', 40, 8, 40, 2200, u='xz')
egg = [(x, y - 4) for x, y in polar(lambda a: 15.6 + 8.2 * max(0, math.cos(math.radians(a - 90))) ** 2.2)]
b = k.body('', 'metal', q=.5).add('z', -4, 1.4, f"{spl(egg)} - {C(8, 0, -4)}", ec=.5, sc=.5).add('z', 1, 4, f"{C(16, 0, -4)} - {C(8, 0, -4)} - {R(2.4, 4, 0, .4)}", ec=.5)
b.sub('z', -5, 1.6, rep(C(4.4), [(0, 9), (-7.6, 2.4), (7.6, 2.4)]))
k.body('ACC', 'blue').add('z', 1.2, 1.75, f"{C(20.6, 0, -4)} - {C(17.4, 0, -4)}")
k.body('SCREW', 'dark').cyl('f', 3, 10.6, 12.4, (0, 2.6), ec=.3)
k.body('MARK', 'white', flat='z').add('z', 1.2, 1.5, R(1.2, 3.4, 0, 15.6))

k = Kit('KIT_cam_cylinder@cam-snail', 50, 8, 50, 2200, u='xz')
sn = [(r * math.cos(math.radians(a)), r * math.sin(math.radians(a))) for a, r in ((i * 9, 13 + 11.8 * i / 38) for i in range(39))]
b = k.body('', 'metal', q=.5).add('z', -4, 1.4, f"{P(sn, .8)} - {C(9)}", ec=.4, sc=.4).add('z', 1, 4, f"{C(18)} - {C(9)}", ec=.5)
b.sub('z', -5, 1.6, rep(C(4), [(-14.6, 2), (-9, -13), (6, -15.6)]))
k.body('ACC', 'blue').add('z', 1.2, 1.75, f"{C(23)} - {C(19.6)}")
k.body('SCREW', 'dark').cyl('f', 3, 8, 9.8, (0, 2.6), ec=.3)

k = Kit('KIT_cam_cylinder@cam-groove', 60, 12, 60, 2800, u='xz')
gr = lambda w: f"({spl([(x + 2, y) for x, y in polar(lambda a: 19 + 3.6 * math.cos(math.radians(2 * a)) + w)])} - {spl([(x + 2, y) for x, y in polar(lambda a: 13 + 3.6 * math.cos(math.radians(2 * a)) - w)])})"
b = k.body('', 'metal', q=.5).add('z', -6, 3, f"{C(60)} - {C(10)}", ec=.8, sc=.8).sub('z', -1.4, 3.4, gr(0)).add('z', 2.6, 6, f"{C(17)} - {C(10)}", ec=.5)
k.body('GROOVE', 'dark').add('z', -1.5, -1, gr(-.05))
k.body('ROLLER', 'brass').cyl('z', 5.6, -1.2, 5, (20.4, 0), ec=.4)
k.body('PIN', 'dark').cyl('z', 2.6, 4, 5.8, (20.4, 0), ec=.3)
k.body('ACC', 'blue').add('z', 2.8, 3.4, f"{C(56)} - {C(53)}")
k.body('BOLT', 'dark').screws('z', 3, ringp(3, 50, 90), 3.4, slot=False)

# ---- クランク ----
k = Kit('KIT_crank_box', 100, 60, 24, 2600, x=(-14, 18))
arm = P([(-42, -12), (-30, -14), (36, -8), (44, -5), (44, 5), (36, 8), (-30, 14), (-42, 12)], [9, 6, 6, 4, 4, 6, 6, 9])
b = k.body('', 'metal').add('f', -6, 0, f"{arm} - {C(9, -34, 0)} - {S((-14, 0), (22, 0), 6)}", ec=.9, sc=.9).add('f', -12, 2, f"{C(20, -34, 0)} - {C(9, -34, 0)}", ec=.6, sc=.6)
k.body('AXLE', 'metal').cyl('f', 6, -6, 9, (38.6, 0)).cyl('f', 9, -.4, 2, (38.6, 0), ec=.4)
k.body('GRIP', 'dark').sculpt([limb([[38.6, -8.2, -27], [38.6, -8.6, -12], [38.6, -8.2, 0], [38.6, -8.6, 12], [38.6, -8.2, 27]], [[13, 7, 6], [20, 10.5, 12], [17, 9.5, 12], [20, 10.5, 12], [13, 7, 6]])], tris=420)
k.body('CAP', 'metal').cyl('f', 7, 11.2, 12, (38.6, 0), ec=.3)
k.body('ACC', 'blue').add('f', 1.6, 2.6, f"{C(17, -34, 0)} - {C(12, -34, 0)}")
k.body('SCREW', 'dark').cyl('z', 4, 8.6, 11, (-34, 5), ec=.4)

k = Kit('KIT_crank_box@crk-shaft', 120, 50, 40, 3400)
web = P([(-9, -17), (9, -17), (15, -11), (8, 18), (4, 23.6), (-4, 23.6), (-8, 18), (-15, -11)], [6, 6, 5, 3, 3, 3, 3, 5])
b = k.body('', 'metal', q=.7)
for x0, x1 in ((-32, -24), (-6, 2), (2, 10), (28, 36)):
    b.add('x', x0, x1, mv(web, 0, 0), ec=.7, sc=.7)
k.body('JOURNAL', 'metal', q=.6).cyl('x', 14, -60, -31, (0, -5), sc=1).cyl('x', 14, 35, 60, (0, -5), ec=1).cyl('x', 12, -25, -5, (0, 13)).cyl('x', 12, 9, 29, (0, 13))
k.body('ROD', 'dark').add('x', -19, -11, [f"{C(21, 0, 13)} - {C(12.2, 0, 13)}"], ec=.6, sc=.6).add('x', 15, 23, [f"{C(21, 0, 13)} - {C(12.2, 0, 13)}"], ec=.6, sc=.6)
k.body('BUSH', 'brass').add('x', -19.6, -10.4, f"{C(14.6, 0, 13)} - {C(12.1, 0, 13)}").add('x', 14.4, 23.6, f"{C(14.6, 0, 13)} - {C(12.1, 0, 13)}")
k.body('ACC', 'blue').cyl('x', 14.7, -46, -43, (0, -5)).cyl('x', 14.7, 45, 48, (0, -5))
k.body('KEY', 'dark').add('z', 1.2, 2.8, R(9, 3.4, 53, 0, 1.6))

k = Kit('KIT_crank_box@crk-disc', 140, 60, 16, 2600)
b = k.body('', 'metal', q=.6).add('f', -8, -2, f"{C(60, -40, 0)} - {C(8, -40, 0)} - {rep(C(11), ringp(5, 36, 36, -40, 0))}", ec=.8, sc=.6).add('f', -8, 2, f"{C(18, -40, 0)} - {C(8, -40, 0)}", ec=.5)
rod = P([(-20, -7), (56, -5), (56, 5), (-20, 7)], 3)
k.body('ROD', 'gray').add('f', -.6, 4.6, f"{rod} + {C(18, -20, 0)} + {C(15, 62, 0)} - {C(6, -20, 0)} - {C(6, 62, 0)}", ec=.7, sc=.7).sub('f', 3.8, 5, S((-6, 0), (46, 0), 4.6))
k.body('PIN', 'metal').cyl('f', 6, -6, 6.4, (-20, 0), ec=.5).cyl('f', 6, -4, 6.4, (62, 0), ec=.5, sc=.4)
k.body('BUSH', 'brass').add('f', -1, 5, [f"{C(9, -20, 0)} - {C(6, -20, 0)}", f"{C(9, 62, 0)} - {C(6, 62, 0)}"])
k.body('NUT', 'dark').add('f', 5.2, 8, rep(f"({NG(6, 8)} - {C(4)})", [(-20, 0), (62, 0)]), ec=.4)
k.body('ACC', 'blue', q=.6).add('f', -2.2, -1.5, f"{C(56.5, -40, 0)} - {C(53.5, -40, 0)}")

# ---- 送りねじ ----
k = Kit('KIT_lead_screw_cylinder', 22, 300, 22, 5000, u='xz', z=(-140, 40))
k.body('', 'metal', q=1.5).rev('z', threads(8, .9, 4, -138, 142)).cyl('z', 6.2, -150, -137, sc=.6).cyl('z', 6.2, 141, 150, ec=.6)
b = k.body('NUT', 'brass', q=.8).add('z', 62, 66, f"{C(22)} - {rep(C(3.4), ringp(4, 16, 45))} - {C(7)}", ec=.4, sc=.4).add('z', 52, 76, f"{C(10.6)} - {C(7)}", ec=.5, sc=.5)
k.body('ACC', 'blue').add('z', 65.8, 66.5, f"{C(13.6)} - {C(11)}")
k.body('SCREW', 'dark').screws('z', 66, ringp(4, 16, 45), 3, slot=False)

k = Kit('KIT_lead_screw_cylinder@lds-ball', 30, 400, 30, 5000, u='xz', z=(-160, 60))
k.body('', 'metal', q=1.3).rev('z', threads(12, .7, 5, -170, 176)).cyl('z', 8, -194, -169).cyl('z', 9, 175, 200, ec=.8)
k.body('NUT', 'metal', q=.7).add('z', 78, 84, f"{C(30)} & {R(24, 40)} - {rep(C(3.4), ringp(4, 24, 90)[:2] + [(0, 12), (0, -12)])}", ec=.5, sc=.5).add('z', 84, 118, C(21.6), ec=.8)
k.body('RETURN', 'dark').add('f', 9.4, 11.6, R(9, 24, 0, 101, 3), ec=.6).screws('f', 11.4, [(0, 92), (0, 110)], 3)
k.body('SEAL', 'rubber').cyl('z', 17, 117, 119.4, ec=.4).cyl('z', 17, 75.8, 78.4, sc=.4)
k.body('BLOCK', 'dark').add('z', -200, -184, f"{R(29, 21, 0, 0, 3)}", ec=.8, sc=.8)
k.body('BEAR', 'metal').add('z', -184.4, -182, f"{C(18)} - {C(8.4)}", ec=.4)
k.body('ACC', 'blue').rev('z', [(10.4, 86), (11.2, 86), (11.2, 88.6), (10.4, 88.6)])

k = Kit('KIT_lead_screw_cylinder@lds-mini', 12, 100, 12, 4000, u='xz', z=(-40, 10))
k.body('', 'metal', q=1.6).rev('z', threads(4, .45, 2, -44, 47)).cyl('z', 3, -50, -43).cyl('z', 3, 46, 50, ec=.3)
k.body('NUT', 'white').add('z', 16, 22, f"{R(12, 9, 0, 0, 1.6)} - {C(3.4)}", ec=.5, sc=.5).add('z', 14, 24, f"{C(7)} - {C(3.4)}", ec=.4, sc=.4)
k.body('ACC', 'blue').add('f', 4.3, 4.8, R(7, 1.6, 0, 19, .5))

# ---- ラチェット ----
k = Kit('KIT_ratchet_cylinder', 40, 10, 40, 2600, u='xz')
saw = []
for i in range(16):
    a = math.radians(22.5 * i)
    saw += [(13.4 * math.cos(a), 13.4 * math.sin(a)), (16.4 * math.cos(a + .03), 16.4 * math.sin(a + .03))]
b = k.body('', 'metal', q=.8).add('z', -3, 2, f"{mv(P(saw), -3, -3)} - {C(8, -3, -3)} - {rep(C(4), [(-3 + 8.6 * math.cos(math.radians(a)), -3 + 8.6 * math.sin(math.radians(a))) for a in range(30, 390, 60)])}", ec=.3, sc=.3).add('z', 1.6, 5, f"{C(14, -3, -3)} - {C(8, -3, -3)}", ec=.5)
k.body('PAWL', 'dark').add('z', -2.6, 2.4, P([(15.4, 11.6), (11.6, 15.4), (5, 11.6), (3.8, 14.6), (8, 19), (16, 17.8), (18.6, 13.4)], [1, 1.4, .4, .6, 2, 2, 2]), ec=.4)
k.body('PIN', 'metal').cyl('z', 4, -4, 4.4, (14, 15), ec=.4).add('z', 2.6, 3.2, f"{C(6.4, 14, 15)}")
k.body('SPRING', 'metal').curve([(18, 8, 0), (18.6, 12, 0), (15, 19, 0), (8, 18.6, 0)], .7)
k.body('PLATE', 'gray').add('z', -5, -3.4, C(39.6), ec=.4, sc=.4)
k.body('ACC', 'blue').add('z', 1.8, 2.5, f"{C(18, -3, -3)} - {C(15, -3, -3)}")

k = Kit('KIT_ratchet_cylinder@rat-silent', 30, 16, 30, 2600, u='xz')
k.body('', 'metal', q=.5).add('z', -8, 8, f"{C(30)} - {C(24)}", ec=.9, sc=.9)
k.body('INNER', 'metal', q=.6).add('z', -8, 8, f"{C(15)} - {C(10)} - {R(2.6, 3, 0, 5)}", ec=.6, sc=.6)
k.body('CAGE', 'brass').add('z', -6.4, 6.4, f"{C(23)} - {C(16)} - {rep(C(4.4), ringp(10, 19.6))}")
k.body('ROLLER', 'metal').add('z', -7, 7, rep(C(4), ringp(10, 19.6)), ec=.4, sc=.4)
k.body('ACC', 'blue').add('z', 7.8, 8.25, f"{C(28.6)} - {C(26.8)} & {P([(0, 0), (40, 14), (14, 40)])}")
k.body('ARROW', 'dark', flat='z').add('z', 7.8, 8.12, P([(-13.6, -3), (-12.4, -3), (-12.4, 1), (-11.6, 1), (-13, 3.6), (-14.4, 1), (-13.6, 1)]))


# ---- クラッチ ----
k = Kit('KIT_clutch_cylinder', 32, 30, 32, 3000, u='xz')
k.body('', 'metal', q=.6).rev('z', [(5, -15), (15.4, -15), (16, -14), (16, -5), (15.4, -4), (5, -4)], r=[0, .5, .5, .5, .5, 0])
k.body('PLATE', 'brass', q=.7).add('z', -4, -2, f"{C(29)} - {C(10)}").add('z', .4, 2.4, f"{C(29)} - {C(10)}")
k.body('DISC', 'dark', q=.7).add('z', -2, .4, f"{teeth(30, 14.6, 16)} - {C(10)}")
k.body('SPRING', 'metal').helix(18, 2.4, 3.2, 1.5, (0, 0, 2.8))
k.body('HUB', 'metal', q=.7).rev('z', [(5, -4), (7, -4), (7, 11), (5, 11)])
k.body('NUT', 'dark').add('z', 10.4, 15, f"{NG(6, 26)} - {C(10)}", ec=1, sc=.6)
k.body('ACC', 'blue', q=.6).rev('z', [(15.6, -10.6), (16.3, -10.6), (16.3, -8.2), (15.6, -8.2)])


def em_clutch(key, D_, H_):
    s, h = D_ / 63, H_ / 32
    k = Kit(key, D_, H_, D_, 3000, u='xz')
    k.body('', 'metal', q=.5).rev('z', [(8 * s, -16 * h), (30.8 * s, -16 * h), (31.5 * s, -15 * h), (31.5 * s, 3 * h), (8 * s, 3 * h)], r=[0, .8 * s, .8 * s, .4 * s, 0])
    k.body('COIL', 'copper', q=.7).rev('z', [(14 * s, 2 * h), (27 * s, 2 * h), (27 * s, 3.5 * h), (14 * s, 3.5 * h)])
    k.body('ROTOR', 'dark', q=.5).add('z', 4.2 * h, 8 * h, f"{C(61 * s)} - {C(16 * s)} - {spin(R(9 * s, 3 * s, 21 * s, 0, 1.4 * s), 8)}", ec=.6 * s)
    k.body('ARM', 'metal').add('z', 8.6 * h, 11 * h, f"{C(56 * s)} - {C(24 * s)}", ec=.5 * s).add('z', 11 * h, 12.4 * h, [f"{C(34 * s)} - {C(16 * s)}", spin(R(20 * s, 7 * s, 15 * s, 0, 2 * s), 3)])
    k.body('RIVET', 'brass').add('z', 12 * h, 13.6 * h, rep(C(5 * s), ringp(3, 46 * s)), ec=.6 * s)
    k.body('HUB', 'metal').add('z', 10 * h, 16 * h, f"{C(23 * s)} - {C(13 * s)} - {R(3.6 * s, 4 * s, 0, 7 * s)}", ec=.7 * s)
    k.body('ACC', 'blue', q=.5).rev('z', [(31 * s, -8 * h), (31.9 * s, -8 * h), (31.9 * s, -5.6 * h), (31 * s, -5.6 * h)])
    k.body('WIRE', 'red').tube([(6 * s, -29 * s, -10 * h), (6 * s, -31 * s, -10 * h), (10 * s, -30.4 * s, -15 * h)], 2.2 * s, bend=1.6 * s)
    k.body('LABEL', 'white', q=.7).rev('z', [(31.2 * s, -13 * h), (31.75 * s, -13 * h), (31.75 * s, -2 * h), (31.2 * s, -2 * h)]).sub('f', -40 * s, 24 * s, R(90 * s, 90 * s))


em_clutch('KIT_clutch_cylinder@clt-em', 63, 32)
em_clutch('KIT_clutch_cylinder@clt-mini', 28, 26)

# ---- ダンパー ----
k = Kit('KIT_damper_cylinder', 18, 250, 18, 2200, u='xz', z=(-90, 20))
k.body('', 'dark', q=.6).rev('z', [(0, -106), (8.4, -106), (9, -104), (9, 34), (7.6, 37), (0, 37)], r=[0, 1, 1, 1.4, .8, 0])
k.body('ROD', 'metal', q=.6).cyl('z', 6, 36, 106)
eye = lambda z: f"{C(14, 0, z)} - {C(6.4, 0, z)}"
k.body('EYE', 'metal').add('x', -4, 4, eye(-117.6), ec=.6, sc=.6).cyl('z', 8, -112, -105).add('x', -4, 4, eye(117.6), ec=.6, sc=.6).cyl('z', 8, 104, 112)
k.body('BUSH', 'rubber').add('x', -4.6, 4.6, [f"{C(6.4, 0, 117.6)} - {C(4, 0, 117.6)}", f"{C(6.4, 0, -117.6)} - {C(4, 0, -117.6)}"])
k.body('SEAL', 'rubber').rev('z', [(3, 36), (6, 36), (5, 39.6), (3, 39.6)])
k.body('ACC', 'blue', q=.6).rev('z', [(8.6, 24), (9.3, 24), (9.3, 28), (8.6, 28)])
k.body('LABEL', 'white', q=.7).rev('z', [(8.7, -60), (9.15, -60), (9.15, -4), (8.7, -4)]).sub('f', -10, 4, R(40, 200))

k = Kit('KIT_damper_cylinder@dmp-rotary', 20, 14, 20, 2400, u='xz')
b = k.body('', 'dark', q=.7).rev('z', [(0, -7), (8.4, -7), (8.8, -6.4), (8.8, -.6), (8, .6), (0, .6)], r=[0, .4, .4, .8, .4, 0])
b.add('z', -7, -4.6, f"{S((-7.8, 0), (7.8, 0), 4.4)} - {rep(C(2), [(-7.9, 0), (7.9, 0)])}", ec=.3)
k.body('GEAR', 'white').add('z', 1.4, 6.4, f"{teeth(11, 4, 5.9)} - {C(1.6)}", ec=.2, sc=.2).cyl('z', 6, .4, 1.6)
k.body('PIN', 'metal').cyl('z', 1.8, 6, 7, ec=.2)
k.body('ACC', 'blue', q=.7).add('z', .4, 1, f"{C(15)} - {C(12.6)}")

k = Kit('KIT_damper_cylinder@dmp-soft', 12, 130, 12, 1800, u='xz', z=(-50, 10))
k.body('', 'gray', q=.7).add('z', -62, 24, R(12, 12, r=2.4), ec=.8, sc=.8).sub('f', 5, 7, S((0, -50), (0, 12), 4))
k.body('TUBE', 'dark', q=.7).cyl('z', 7.4, -56, 22)
k.body('ROD', 'metal').cyl('z', 3, 22, 58)
k.body('HOOK', 'white').add('z', 56, 65, R(10, 11, r=2), ec=.8, sc=.6).sub('f', 2, 7, R(5, 4, 0, 60.4))
k.body('ACC', 'blue').add('f', 5.8, 6.3, R(8, 5, 0, 18.4, 1))
k.body('SCREW', 'metal').screws('f', 5.8, [(0, -57)], 4)

# ---- はずみ車 ----
k = Kit('KIT_flywheel_cylinder', 80, 14, 80, 2800, u='xz')
b = k.body('', 'metal', q=.45).rev('z', [(30, -7), (39.4, -7), (40, -6), (40, 6), (39.4, 7), (30, 7)], r=[1.4, .4, .4, .4, .4, 1.4]).rev('z', [(4, -7), (10, -7), (10, 7), (4, 7)], r=[0, 1, 1, 0])
b.add('z', -2.6, 2.6, spin(P([(9, -4.6), (31, -3), (31, 3), (9, 4.6)]), 5), ec=1, sc=1)
k.body('ACC', 'blue', q=.45).add('z', 6.8, 7.3, f"{C(74)} - {C(71)}")
k.body('KEY', 'dark').add('z', -6.6, 7.2, R(2.6, 2.6, 0, 4.8)).screws('z', 6.9, ringp(3, 14, 30), 2.6, slot=False)
k.body('MARK', 'white', flat='z').add('z', 6.8, 7.2, R(1.6, 5, 0, 33.4))

k = Kit('KIT_flywheel_cylinder@fly-toy', 30, 8, 30, 1700, u='xz')
k.body('', 'metal', q=.5).rev('z', [(0, -2.6), (9, -2.6), (10.4, -4), (14.4, -4), (15, -3.2), (15, 3.2), (14.4, 4), (10.4, 4), (9, 2.6), (0, 2.6)], r=[0, .6, .6, .4, .4, .4, .4, .6, .6, 0])
k.body('AXLE', 'metal').cyl('z', 2.4, -4, 4, ec=.3, sc=.3)
k.body('HUB', 'brass').cyl('z', 6.4, 2.4, 3.6, ec=.3).cyl('z', 6.4, -3.6, -2.4, sc=.3)
k.body('ACC', 'red', q=.5).add('z', 3.8, 4.15, f"({C(27.6)} - {C(22.6)}) & ({P([(0, 0), (20, 0), (20, 20), (0, 20)])} + {P([(0, 0), (-20, 0), (-20, -20), (0, -20)])})")

# ---- 自在継手 ----
k = Kit('KIT_universal_joint_cylinder', 16, 48, 16, 2600, u='xz')
b = k.body('', 'metal', q=.8)
b.add('z', -24, -9, f"{C(16)} - {C(8)}", sc=.8).add('z', -9.4, 4.6, f"{C(16)} & ({R(4, 8.6, -6, 0)} + {R(4, 8.6, 6, 0)})", ec=.8)
b2 = k.body('', 'metal', sub='top', q=.8).add('z', 9, 24, f"{C(16)} - {C(8)}", ec=.8).add('z', -4.6, 9.4, f"{C(16)} & ({R(8.6, 4, 0, -6)} + {R(8.6, 4, 0, 6)})", sc=.8)
k.body('CROSS', 'dark').add('z', -3.4, 3.4, R(7.4, 7.4, r=1), ec=.8, sc=.8).cyl('x', 4, -8, 8, ec=.4, sc=.4).cyl('f', 4, -8, 8, ec=.4, sc=.4)
k.body('SCREW', 'dark').cyl('f', 3.6, 7, 8.3, (0, 17), ec=.3).cyl('f', 3.6, 7, 8.3, (0, -17), ec=.3)
k.body('ACC', 'blue').rev('z', [(7.6, 20.4), (8.25, 20.4), (8.25, 21.8), (7.6, 21.8)])

k = Kit('KIT_universal_joint_cylinder@unj-flex', 19, 25, 19, 2800, u='xz')
bl = [(4, -5.4)] + [(r, -5.4 + 2.2 * i + d) for i in range(5) for r, d in ((6.4, 0), (9, .7), (9, 1.4), (6.4, 2.1))] + [(4, 5.6)]
k.body('', 'metal', q=.8).rev('z', bl)
k.body('HUB', 'metal', q=.7).add('z', -12.5, -5.2, f"{C(19)} - {C(6)} - {R(1.2, 8, 0, 7)}", sc=.6, ec=.4).add('z', 5.4, 12.5, f"{C(19)} - {C(6)} - {R(1.2, 8, 0, 7)}", ec=.6, sc=.4)
k.body('SCREW', 'dark').cyl('x', 3.6, 6.6, 8.6, (-6, 9), ec=.3).cyl('x', 3.6, 6.6, 8.6, (-6, -9), ec=.3)
k.body('ACC', 'blue', q=.7).rev('z', [(9.2, 7.6), (9.75, 7.6), (9.75, 8.8), (9.2, 8.8)])

# ---- 軸受け ----
SPH_ = lambda r: f"path([0, {n(-r)}], arc([0, {n(r)}], through: [{n(r)}, 0]), line([0, {n(-r)}]))"
k = Kit('KIT_bearing_ring', 22, 7, 22, 3000, u='xz')
k.body('', 'metal', q=.5).rev('z', [(8.8, -3.5), (10.7, -3.5), (11, -3.2), (11, 3.2), (10.7, 3.5), (8.8, 3.5)], r=[.2, .2, .2, .2, .2, .2])
k.body('INNER', 'metal', q=.5).rev('z', [(4, -3.5), (5.8, -3.5), (5.8, 3.5), (4, 3.5)], r=.25)
k.body('SHIELD', 'dark', q=.7).rev('z', [(5.9, -2.9), (8.7, -2.9), (8.7, -2.1), (5.9, -2.1)])
bb = k.body('BALL', 'metal', q=1.4)
for i in range(7):
    a = math.radians(360 / 7 * i)
    bb.raw(f"sketch q{i} on xy(0) {{ a = move({SPH_(1.9)}, by: [{n(7.3 * math.cos(a))}, {n(7.3 * math.sin(a))}]) }}").raw(f"w{i} = revolve(q{i}, axis: y, at: {n(7.3 * math.cos(a))})")
k.body('CAGE', 'brass').add('z', -.7, .7, f"{C(16.2)} - {C(13)} - {rep(C(4.2), ringp(7, 14.6))}")
k.body('ACC', 'blue', q=.6).add('z', 3.3, 3.62, f"{C(20.6)} - {C(19.6)}")

k = Kit('KIT_bearing_ring@brg-thrust', 120, 10, 120, 3600, u='xz')
k.body('', 'metal', q=.35).add('z', -5, -2.4, f"{C(120)} - {C(74)}", sc=.5)
k.body('TOP', 'metal', q=.35).add('z', 2.4, 5, f"{C(118)} - {C(74)} - {rep(C(5), ringp(6, 106))}", ec=.5)
k.body('CAGE', 'brass', q=.4).add('z', -1.1, 1.1, f"{C(108)} - {C(82)}")
k.body('BALL', 'metal', q=1.2).add('z', -2.6, 2.6, rep(C(6.4), ringp(20, 95)), ec=1.6, sc=1.6)
k.body('ACC', 'blue', q=.35).add('z', 4.8, 5.35, f"{C(82)} - {C(79)}")

# ---- ぜんまい（ふたの窓から渦巻きが見える入れ物と、巻く軸） ----
k = Kit('KIT_mainspring_cylinder', 45, 22, 45, 4200, u='xz')
k.body('', 'metal', q=.45).rev('z', [(0, -10), (21.6, -10), (22.5, -9), (22.5, 8.4), (20.6, 8.4), (20.6, -8), (0, -8)], r=[0, .8, .8, .3, .3, 0, 0]).add('z', -10.8, -9.4, teeth(36, 20, 22.4))
spr = [(r * math.cos(math.radians(a)), r * math.sin(math.radians(a))) for a, r in ((i * 13, 4.6 + 14.6 * i / 180) for i in range(181))]
k.body('SPRING', 'metal', q=2).add('z', -7.6, 6.6, ST(spr, .8))
k.body('BRIDGE', 'brass').add('z', 8, 9.6, f"({C(45)} & {R(46, 12)}) - {rep(C(3), [(-18, 0), (18, 0)])}", ec=.5)
k.body('ARBOR', 'metal').cyl('z', 8, -8, 8.4).cyl('z', 7, 9, 10, ec=.3).add('z', 9.6, 11, R(4, 4), ec=.3)
k.body('SCREW', 'dark').screws('z', 9.4, [(-18, 0), (18, 0)], 4)
k.body('ACC', 'blue', q=.45).rev('z', [(22, 3), (22.75, 3), (22.75, 5), (22, 5)])

# ---- 空気の人工筋肉（編んだ筒・両端の金具・空気の口） ----
k = Kit('KIT_air_muscle_cylinder', 24, 300, 24, 5000, u='xz', z=(-90, 90))
k.body('', 'rubber', q=.6).rev('z', [(0, -128), (8, -128), (10, -112), (11.2, -80), (11.4, 0), (11.2, 80), (10, 112), (8, 128), (0, 128)], r=[0, 0, 20, 60, 200, 60, 20, 0, 0])
for left in (False, True):      # 右巻きと左巻きは交わるので、別の形にする
    br = k.body('BRAID', 'gray', sub='l' if left else 'r', q=2.4)
    for i in range(5):
        a = math.radians(72 * i + 20)
        br.helix(22.4 if left else 23, 92, 2.4, 1.3, (0, 0, -110), x=(math.cos(a), math.sin(a), 0), left=left)
fit = lambda s: [(0, s * 124), (9, s * 124), (9.6, s * 126), (9.6, s * 138), (7, s * 141), (0, s * 141)]
k.body('END', 'metal', q=.8).rev('z', fit(1)).rev('z', fit(-1)[::-1]).add('x', -3, 3, [f"{C(11, 0, 144.4)} - {C(5, 0, 144.4)}", f"{C(11, 0, -144.4)} - {C(5, 0, -144.4)}"], ec=.6, sc=.6)
k.body('CRIMP', 'metal').rev('z', [(9, 128), (10.4, 128), (10.4, 130), (9, 130)]).rev('z', [(9, 133), (10.4, 133), (10.4, 135), (9, 135)]).rev('z', [(9, -130), (10.4, -130), (10.4, -128), (9, -128)]).rev('z', [(9, -135), (10.4, -135), (10.4, -133), (9, -133)])
k.body('PORT', 'dark').cyl('f', 6, 8, 12, (0, 131.4), ec=.6)
k.body('ACC', 'blue').rev('z', [(9.4, -124), (10.6, -124), (10.6, -121), (9.4, -121)]).rev('z', [(9.4, 121), (10.6, 121), (10.6, 124), (9.4, 124)])

k = Kit('KIT_air_muscle_cylinder@amu-thin', 14, 300, 14, 3600, u='xz', z=(-90, 90))
b = k.body('', 'gray', q=.8)
for i, (x, y) in enumerate([(0, 0)] + ringp(6, 8.4)):
    b.curve([(x * .55, y * .55, -140), (x * 1.0, y * 1.0, -105), (x * 1.12, y * 1.12, 0), (x * 1.0, y * 1.0, 105), (x * .55, y * .55, 140)], 3.6)
k.body('END', 'dark').cyl('z', 9.4, 132, 145, ec=1, sc=.6).cyl('z', 9.4, -145, -132, ec=.6, sc=1).cyl('z', 4, 144, 150, ec=.5).cyl('z', 4, -150, -144, sc=.5)
k.body('BAND', 'rubber').rev('z', [(5, -2), (6.9, -2), (6.9, 2), (5, 2)], r=.4)
k.body('ACC', 'blue').rev('z', [(4.4, 134), (5, 134), (5, 137), (4.4, 137)]).rev('z', [(4.4, -137), (5, -137), (5, -134), (4.4, -134)])

# ---- 形状記憶ワイヤー ----
k = Kit('KIT_sma_wire_cylinder', 60, 10, 60, 3800, u='xz')
k.body('', 'metal', q=1.2).helix(53, 1.25, 5, 1.05, (0, 0, -3.2))
k.body('TIE', 'dark').add('f', -2.6, 2.6, rep(R(6, 9, 0, 0, 2), [(-26.5, 0), (26.5, 0)])).add('x', -2.6, 2.6, R(6, 9, -26.5, 0, 2))
k.body('CRIMP', 'brass').tube([(25, -9, 3.4), (22, -19, 3.4)], 3).tube([(24, -9, -3.4), (17, -21, -3.4)], 3)
k.body('WIRE', 'red').curve([(22, -19, 3.4), (18, -24, 3.4), (12, -28.4, 3)], 1.9)
k.body('WIRE2', 'rubber').curve([(17, -21, -3.4), (12, -25, -3.4), (5, -28.6, -3)], 1.9)
k.body('ACC', 'blue').add('x', -2.9, 2.9, f"{R(6.8, 9.8, 26.5, 0, 2)}")

k = Kit('KIT_sma_wire_cylinder@sma-coil', 8, 100, 8, 3400, u='xz')
k.body('', 'metal', q=1.5).helix(6.9, 3.2, 22, 1.05, (0, 0, -35.2))
k.body('END', 'metal').tube([(3.4, 0, 35.2), (0, 0, 39), (0, 0, 44)], 1.05, bend=1.5).tube([(3.4, 0, -35.2), (0, 0, -39), (0, 0, -44)], 1.05, bend=1.5)
k.body('CRIMP', 'brass').cyl('z', 3, 40, 46, ec=.3, sc=.3).cyl('z', 3, -46, -40, ec=.3, sc=.3)
k.body('EYE', 'metal').add('x', -.6, .6, [f"{C(5, 0, 47.4)} - {C(3, 0, 47.4)}", f"{C(5, 0, -47.4)} - {C(3, 0, -47.4)}"])
k.body('ACC', 'blue').rev('z', [(1.2, 42), (1.75, 42), (1.75, 44), (1.2, 44)])

# ---- 空気シリンダー ----
k = Kit('KIT_air_cylinder_cylinder', 24, 220, 24, 2800, u='xz', z=(-70, 10))
k.body('', 'metal', q=.5).cyl('z', 20, -78, 24)
k.body('CAP', 'dark', q=.7).rev('z', [(0, -92), (10.6, -92), (11.4, -90.6), (11.4, -76), (0, -76)], r=[0, .8, .8, .5, 0]).rev('z', [(0, 22), (11.4, 22), (11.4, 34), (10.4, 36), (0, 36)], r=[0, .5, .8, .8, 0]).add('x', -4, 4, f"{S((0, -92), (0, -102), 14)} - {C(6, 0, -102)}", ec=.6, sc=.6)
k.body('ROD', 'metal', q=.7).cyl('z', 6, 36, 92)
k.body('THREAD', 'metal').rev('z', threads(6, .5, 2, 90, 100))
k.body('NUT', 'metal').add('z', 36, 41, NG(6, 17), ec=.8).add('z', 92, 96, NG(6, 10), ec=.6)
k.body('CLEVIS', 'metal').add('z', 98, 110, R(11, 11, r=2), ec=.8, sc=.8).sub('x', -7, 7, C(5, 0, 105)).sub('z', 101, 111, R(5, 14))
k.body('PORT', 'brass').cyl('f', 7, 10, 12, (0, -84), ec=.4).cyl('f', 7, 10, 12, (0, 28), ec=.4)
k.body('ACC', 'blue', q=.6).rev('z', [(9.8, 12), (10.5, 12), (10.5, 16), (9.8, 16)])
k.body('LABEL', 'white').rev('z', [(9.8, -50), (10.2, -50), (10.2, -8), (9.8, -8)]).sub('f', -12, 5, R(40, 200))

k = Kit('KIT_air_cylinder_cylinder@acy-40', 52, 320, 52, 3400, u='xz', z=(-110, 30))
k.body('', 'metal', q=.5).add('z', -126, 46, R(46, 46, r=6)).sub('z', -128, 48, spin(R(3, 3, 23, 9), 4)).sub('z', -128, 48, spin(R(3, 3, 23, -9), 4))
k.body('CAP', 'dark').add('z', -146, -126, R(52, 52, r=5), ec=.8, sc=1.4).add('z', 46, 66, R(52, 52, r=5), ec=1.4, sc=.8)
k.body('BOLT', 'metal').screws('z', 66, corners(18.6, 18.6), 7, slot=False)
k.body('BOSS', 'metal', q=.7).rev('z', [(0, 65), (14, 65), (14, 74), (0, 74)], r=[0, 0, 1.4, 0])
k.body('ROD', 'metal', q=.6).cyl('z', 16, 73, 138)
k.body('THREAD', 'metal').rev('z', threads(12, .9, 3, 136, 160))
k.body('NUT', 'metal').add('z', 136, 143, NG(6, 22), ec=1)
k.body('LUG', 'dark').add('x', -9, 9, f"{S((0, -144), (0, -148), 23)} - {C(11, 0, -148)}", ec=1, sc=1)
k.body('PORT', 'brass').add('f', 25, 29, [NG(6, 13, 0, -136), NG(6, 13, 0, 56)], ec=.6)
k.body('ACC', 'blue').add('f', 25.6, 26.5, rep(R(34, 3, r=1), [(0, 49.6), (0, -129.4)]))
k.body('LABEL', 'white').add('f', 22.6, 23.4, R(28, 60, 0, -30, 2))
k.body('PRINT', 'dark', flat='f').add('f', 23.2, 23.55, [R(20, 2, -1, -12), R(14, 1.4, -4, -18), R(20, 1.4, -1, -24), R(18, 14, 0, -44, 1)])

k = Kit('KIT_air_cylinder_cylinder@acy-gas', 50, 300, 50, 2400, u='xz', z=(-110, 0))
k.body('', 'dark', q=.4).rev('z', [(0, -150), (24, -150), (25, -148.6), (25, 40), (23, 42), (0, 42)], r=[0, 1, 1, 1.4, .6, 0])
k.body('TUBE', 'metal', q=.5).rev('z', [(0, 40), (14, 40), (14, 128), (12.6, 142), (0, 142)], r=[0, 0, 0, 1, 0])
k.body('RING', 'rubber', q=.6).rev('z', [(13, 40), (20, 40), (18, 46), (13, 46)], r=.8)
k.body('VALVE', 'white').cyl('z', 9, 141, 150, ec=1)
k.body('CLIP', 'metal').rev('z', [(8, -152), (12, -152), (12, -149.6), (8, -149.6)])
k.body('ACC', 'blue', q=.4).rev('z', [(24.6, 26), (25.5, 26), (25.5, 31), (24.6, 31)])
k.body('LABEL', 'white', q=.6).rev('z', [(24.7, -70), (25.2, -70), (25.2, -10), (24.7, -10)]).sub('f', -30, 14, R(90, 400))
