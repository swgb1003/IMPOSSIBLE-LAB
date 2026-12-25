# 水・風・熱の部品（2026-12-22）
from pd import *


def barb(b, ax, at, z0, z1, d, n_=3):
    """ホースをさす口（段のついた筒）。z0 から z1 へ細くなる。"""
    s = 1 if z1 > z0 else -1
    L = abs(z1 - z0)
    st = L * .72 / n_
    prof = [(d * .22, z0), (d * .4, z0), (d * .4, z0 + s * L * .28)]
    for i in range(n_):
        z = z0 + s * (L * .28 + st * i)
        prof += [(d * .5, z), (d * .4, z + s * st * .96)]
    prof += [(d * .22, z1)]
    b.rev(ax, prof if s > 0 else prof[::-1], at)


# ---- ポンプ（ダイヤフラム式：四角い頭・2つの口・後ろにモーター） ----
k = Kit('KIT_pump_box', 40, 35, 90, 4000, y=(12, 30))
b = k.body('', 'dark').add('f', 8, 34, R(40, 35, r=5), e=1.6, s=1).sub('f', 20, 21, f"{R(44, 40)} - {R(38.6, 33.6, r=4.6)}")
k.body('HEAD', 'dark').add('f', 33.6, 37, R(33, 28, r=5), ec=1)
bb = k.body('PORT', 'white')
barb(bb, 'f', (-9, 5), 36, 45, 9)
barb(bb, 'f', (9, 5), 36, 45, 9)
k.body('SCREW', 'metal').screws('f', 33.8, corners(16.2, 13.6), 4)
k.body('MOTOR', 'metal', q=.8).rev('f', [(0, -40), (13, -40), (13.8, -39), (13.8, 9), (0, 9)], r=[0, 1, .4, 0, 0])
k.body('CAP', 'dark').rev('f', [(0, -43), (12.6, -43), (13.2, -39.4), (0, -39.4)], r=[0, 1, 0, 0]).rev('f', [(0, -45), (4, -45), (4, -42.6), (0, -42.6)])
k.body('FOOT', 'rubber').add('z', -17.5, -13.6, f"{R(38, 14, 0, -3, 3)} - {rep(C(4), [(-15, -3), (15, -3)])}", ec=.6)
k.body('LABEL', 'white').rev('f', [(13.6, -30), (14.05, -30), (14.05, -2), (13.6, -2)]).sub('z', -20, 5, R(80, 200))
k.body('ACC', 'blue').rev('f', [(13.6, 1), (14.2, 1), (14.2, 4), (13.6, 4)]).add('f', 36.6, 37.5, [P([(-10.6, -6), (-7.4, -6), (-9, -2.6)]), P([(10.6, -2.6), (7.4, -2.6), (9, -6)])])
k.body('TERM', 'copper').add('f', -45, -41, rep(R(3, .8, r=.2), [(0, 8), (0, -8)]))

# ---- チューブポンプ（ローラーが管をしごく） ----
k = Kit('KIT_pump_box@pump-peri', 40, 40, 50, 4200)
k.body('', 'white', q=.8).add('f', 4, 20, R(40, 40, r=9), e=1.2, s=1).sub('f', 8, 21, C(32))
k.body('COVER', 'clear', q=.8).add('f', 20, 21.4, C(33), ec=.4)
k.body('ROTOR', 'dark').add('f', 8.4, 17, spin(S((0, 0), (9.4, 0), 7.4), 3), ec=.6)
k.body('ROLLER', 'metal').add('f', 9, 19, rep(C(6.8), ringp(3, 19.4)), ec=.5)
k.body('ACC', 'blue').cyl('f', 6, 16.6, 19.4, ec=.6)
arc_ = [(13.4 * math.cos(math.radians(a)), -13.4 - .2, 13.4 * math.sin(math.radians(a))) for a in range(-40, 221, 20)]
k.body('TUBE', 'orange', q=1.1).curve([(arc_[0][0] - .2, -13.6, -19)] + arc_ + [(arc_[-1][0] + .2, -13.6, -19)], 4.4)
k.body('SCREW', 'metal').screws('f', 20, corners(16, 16), 3.4)
k.body('MOTOR', 'metal', q=.8).rev('f', [(0, -24), (13, -24), (14, -23), (14, 5), (0, 5)], r=[0, .6, .4, 0, 0])
k.body('CAP', 'dark').cyl('f', 25, -26.4, -23.6, sc=1)

# ---- エアーポンプ（小さい円筒の頭と1つの口） ----
k = Kit('KIT_pump_box@pump-air', 30, 25, 50, 3000)
b = k.body('', 'dark', q=.8).add('f', -2, 17, R(30, 25, r=9), e=1.4, s=1)
b.add('f', 16, 18.6, C(21), ec=.8)
barb(k.body('PORT', 'white'), 'f', (0, 0), 18, 25.4, 6)
k.body('SEAM', 'white').add('f', 7, 8.4, R(30.3, 25.3, r=9.1))
k.body('SCREW', 'metal').screws('f', 17, [(-11.4, 0), (11.4, 0)], 3)
k.body('MOTOR', 'metal', q=.8).rev('f', [(0, -22), (10, -22), (10.6, -21), (10.6, -1), (0, -1)], r=[0, .6, .3, 0, 0])
k.body('CAP', 'dark').cyl('f', 18.6, -24, -21.6, sc=.8)
k.body('ACC', 'blue').rev('f', [(10.4, -6), (10.95, -6), (10.95, -3.6), (10.4, -3.6)])
k.body('TERM', 'copper').add('f', -26, -23.4, rep(R(2.4, .7), [(0, 6), (0, -6)]))

# ---- 縦置きのポンプ（水に沈める。吸い込みの格子と横の口） ----
k = Kit('KIT_pump_cylinder', 50, 90, 50, 3600, z=(2, 22))
b = k.body('', 'dark', q=.7).rev('z', [(0, -32), (22, -32), (22, 30), (19, 35), (0, 35)], r=[0, 0, 2, 3, 0]).cyl('f', 13, 18, 23, (0, -14), ec=.8)
b.rev('z', [(21, -2), (23, -2), (23, -.8), (21, -.8)], cut=True)
gr = k.body('INTAKE', 'white', q=.8).rev('z', [(0, -45), (23, -45), (24, -43.6), (24, -31), (0, -31)], r=[0, .8, .8, 1, 0]).sub('z', -42, -34, spin(R(6, 2.6, 23, 0), 14))
k.body('CORE', 'dark').cyl('z', 38, -43, -33)
barb(k.body('PORT', 'white'), 'f', (0, -14), 22, 31, 11)
k.body('CAP', 'metal', q=.8).rev('z', [(0, 34), (14, 34), (14, 37), (0, 37)], r=[0, 0, 1, 0])
k.body('CABLE', 'rubber').rev('z', [(0, 36), (5, 36), (3.6, 42), (0, 42)]).cyl('z', 5, 40, 45)
k.body('ACC', 'blue', q=.7).rev('z', [(21.4, 24), (22.3, 24), (22.3, 27), (21.4, 27)])
k.body('LABEL', 'white').rev('z', [(21.6, 2), (22.15, 2), (22.15, 20), (21.6, 20)]).sub('f', -30, 14, R(80, 200))

# ---- 電磁弁（黄銅の本体と樹脂のコイル） ----
k = Kit('KIT_valve_box', 40, 50, 30, 3600)
b = k.body('', 'metal').add('z', -25, -8, R(24, 26, r=3), e=.8, s=.8)
b.add('x', -17, 17, NG(6, 16.6, 0, -16.4), ec=.8, sc=.8).add('x', -20, 20, C(14, 0, -16.4), ec=.6, sc=.6).sub('x', -21, 21, C(9.6, 0, -16.4))
k.body('THREAD', 'metal').add('x', 17, 19.6, f"{C(14.8, 0, -16.4)} - {C(10, 0, -16.4)}").add('x', -19.6, -17, f"{C(14.8, 0, -16.4)} - {C(10, 0, -16.4)}")
k.body('PLATE', 'metal').add('z', -8, -5.4, R(27, 27, r=2), ec=.4)
k.body('BOLT', 'dark').screws('z', -5.4, corners(10.6, 10.6), 4)
k.body('COIL', 'dark').add('z', -4.4, 19, R(24, 29, 0, 0, 5), e=1.6, s=1)
k.body('FRAME', 'metal').add('x', -13.4, 13.4, f"{B(-9, 9, -5, 20.6, 1)} - {B(-10, 10, -3.6, 19.2)}")
k.body('NUT', 'metal').add('z', 20, 23, NG(6, 13), ec=.8).cyl('z', 6, 22, 25, ec=.6)
k.body('ACC', 'blue').add('f', 14.2, 15, R(15, 9, 0, 9, 1.4))
k.body('CONN', 'dark').add('f', -19, -13, R(17, 15, 0, 6, 2), sc=1)
k.body('ARROW', 'dark', flat='f').add('f', 12.8, 13.2, P([(-7, -17.4), (2, -17.4), (2, -19.4), (7, -16.4), (2, -13.4), (2, -15.4), (-7, -15.4)]))

# ---- 電動ボールバルブ ----
k = Kit('KIT_valve_box@valve-ball', 50, 40, 40, 3600)
b = k.body('', 'metal').add('x', -12, 12, NG(8, 21, 0, -9), ec=1, sc=1).add('x', -19, -9, NG(6, 17, 0, -9), sc=.8).add('x', 9, 19, NG(6, 17, 0, -9), ec=.8).cyl('x', 14, -25, 25, (0, -9), ec=.6, sc=.6).sub('x', -26, 26, C(10, 0, -9))
b.cyl('z', 11, -4, 5)
k.body('THREAD', 'metal').rev('x', [(5.2, 19)] + [(r, 19.4 + 1.6 * i + d) for i in range(3) for r, d in ((7, 0), (7.8, .8))] + [(5.2, 24.6)], (0, -9))
k.body('THREAD2', 'metal').rev('x', [(5.2, -24.6)] + [(r, -24.2 + 1.6 * i + d) for i in range(3) for r, d in ((7, 0), (7.8, .8))] + [(5.2, -19)], (0, -9))
k.body('BOX', 'dark').add('z', 3.6, 20, R(38, 40, r=7), e=1.8, s=1)
k.body('SEAM', 'rubber').add('z', 8, 8.8, R(38.3, 40.3, r=7.1))
k.body('ACC', 'blue').add('z', 19.8, 20.7, f"{S((-6, 0), (6, 0), 4)}")
k.body('RING', 'white').add('z', 19.7, 20.2, f"{C(20)} - {C(18)}")
k.body('SCREW', 'metal').screws('z', 19.6, corners(14.6, 15.6), 3.4)
k.body('CABLE', 'rubber').cyl('f', 7, -24, -19, (0, 13), sc=.8)

# ---- 逆止弁 ----
k = Kit('KIT_valve_cylinder', 15, 30, 15, 2600)
k.body('', 'metal', q=.8).rev('z', [(3, -8.6), (6.4, -8.6), (7.4, -6), (7.4, 6), (6.4, 8.6), (3, 8.6)], r=[0, .4, .6, .6, .4, 0])
k.body('HEX', 'metal').add('z', -2.6, 2.6, f"{NG(6, 15.4)} - {C(12)}", ec=.7, sc=.7)
bb = k.body('PORT', 'metal', q=1.1)
barb(bb, 'z', (0, 0), 8, 15, 8.4)
barb(bb, 'z', (0, 0), -8, -15, 8.4)
k.body('ACC', 'blue').rev('z', [(7, 3.6), (7.55, 3.6), (7.55, 5), (7, 5)])
k.body('ARROW', 'dark').add('f', 7.1, 7.35, P([(-.7, -2), (.7, -2), (.7, .2), (1.8, .2), (0, 2.2), (-1.8, .2), (-.7, .2)]))

# ---- タンク（ねじのふた・目盛り・下の口。中の水が見える） ----
k = Kit('KIT_tank_cylinder', 75, 140, 75, 3600, z=(-46, 26))
k.body('', 'white', q=.6).rev('z', [(0, -68), (33, -68), (37.5, -63), (37.5, 34), (30, 49), (17, 54), (17, 58), (0, 58)], r=[0, 3, 5, 9, 8, 1, 0, 0]).rev('z', [(36.4, -50), (39, -50), (39, -48), (36.4, -48)], cut=True).rev('z', [(36.4, 27), (39, 27), (39, 29), (36.4, 29)], cut=True)
k.body('CAP', 'dark', q=.8).add('z', 55, 69, f"{C(43)} - {spin(R(2.4, 2.6, 21.6, 0), 18)}", ec=1.6).rev('z', [(0, 53), (22.4, 53), (22.4, 55.6), (0, 55.6)], r=[0, .6, .6, 0])
k.body('VENT', 'blue').cyl('z', 9, 68, 70, ec=.6)
k.body('GAUGE', 'glass').add('f', 36.4, 38, S((0, -38), (0, 18), 8), ec=.4)
k.body('ACC', 'blue').add('f', 37, 38.2, S((0, -38), (0, -4), 5))
k.body('MARK', 'dark', flat='f').add('f', 36.4, 37.45, [R(4, .9, 8.6, -36 + 11 * i) for i in range(6)])
k.body('PORT', 'dark').add('f', 34, 39, NG(6, 14, 0, -56), ec=.8).cyl('f', 8, 38, 43, (0, -56), ec=.6)
k.body('FOOT', 'rubber').rev('z', [(26, -70), (32, -70), (32, -67.6), (26, -67.6)], r=.6)

# ---- ホース・ダクト ----
k = Kit('KIT_hose_cylinder', 8, 1000, 8, 900, u='xz', z=(-470, 470))
k.body('', 'dark', q=.3).add('z', -500, 500, f"{C(8)} - {C(5)}", ec=.3, sc=.3)
k.body('ACC', 'blue').add('f', 3.7, 4.06, R(.9, 996))
k.body('INNER', 'white', q=.3).add('z', -500.1, -499, f"{C(5.6)} - {C(5)}").add('z', 499, 500.1, f"{C(5.6)} - {C(5)}")
k = Kit('KIT_duct_cylinder', 50, 1000, 50, 4600, u='xz')
rb = [(23, -478)] + [(r, -476 + 28 * i + d) for i in range(34) for r, d in ((21.6, 1.5), (24.6, 14.5))] + [(23, 476)]
k.body('', 'metal', q=.8).rev('z', [(0, -478)] + rb + [(0, 478)])
k.body('INNER', 'rubber', q=.4).add('z', -480, 480, C(42.4))
k.body('CUFF', 'dark', q=.1).rev('z', [(21, -500), (25, -500), (25, -470), (21, -470)], r=.8).rev('z', [(21, 470), (25, 470), (25, 500), (21, 500)], r=.8)
k.body('ACC', 'blue', q=.1).rev('z', [(24.6, -478), (25.4, -478), (25.4, -474), (24.6, -474)]).rev('z', [(24.6, 474), (25.4, 474), (25.4, 478), (24.6, 478)])
k = Kit('KIT_duct_cylinder@duct-pipe75', 75, 500, 75, 1800, u='xz', z=(-190, 150))
k.body('', 'gray', q=.3).rev('z', [(34, -250), (36, -250), (36, 196), (37.5, 200), (37.5, 250), (34, 250)], r=[0, 1, 1, 1, .8, 0])
k.body('RING', 'rubber', q=.3).rev('z', [(36, 238), (38.2, 238), (38.2, 244), (36, 244)], r=.8)
k.body('ACC', 'blue', q=.3).rev('z', [(35.6, -200), (36.3, -200), (36.3, -194), (35.6, -194)])
k.body('MARK', 'dark', flat='f').add('f', 34, 36.35, [R(1.6, 60, 0, 60), R(1.6, 40, 3.4, 70)])

# ---- ファン（羽根は上下の軸で部品の真ん中を通す） ----
def fan_blades(k, nb, r0, r1, z0, z1, mat='dark', name='BLADE', q=1.0):
    b = k.body(name, mat, q=q)
    for i in range(nb):
        a = math.radians(360 / nb * i)
        c, s = math.cos(a), math.sin(a)
        secs = []
        for j, (r, tilt, ch, sw) in enumerate(((r0, 46, .62, 0), ((r0 + r1) / 2, 36, .8, .06), (r1, 27, .86, .16))):
            f = f"p{i}{j}"
            chord = ch * 2 * math.pi * (r0 + r1) / 2 / nb * (.72 + .5 * j / 2)
            t = max(.5, .03 * r1)
            e = (-s * sw * r1, c * sw * r1)
            b.raw(f"frame {f}f = place(origin: [{n(r * c + e[0])}, {n(r * s + e[1])}, {n((z0 + z1) / 2)}], z: [{n(c)}, {n(s)}, 0], x: [{n(-s)}, {n(c)}, 0])")
            b.raw(f"sketch {f} on {f}f {{ a = turn({R(chord, t, 0, 0, t * .45)}, {n(tilt)} deg) }}")
            secs.append(f)
        b.raw(f"bl{i} = loft([{', '.join(secs)}])")
    return b


k = Kit('KIT_fan_box', 80, 30, 80, 4400, u='xz')
b = k.body('', 'dark', q=.6).add('z', -15, 15, f"{R(80, 80, r=6)} - {C(76)}", ec=.8, sc=.8).sub('z', -20, 20, [rep(C(4.4), corners(35, 35))])
b.sub('z', -9.4, 9.4, [f"{R(84, 84)} - {R(74, 74, r=14)} - {C(78.4)}"])
k.body('STRUT', 'dark').add('z', -15, -11.6, [spin(R(24, 3, 28, 0), 4), C(36)])
fan_blades(k, 7, 15, 36.6, -4, 8)
k.body('HUB', 'dark', q=.8).rev('z', [(0, -8), (16.4, -8), (16.4, 9), (14, 11.6), (0, 11.6)], r=[0, 0, 1, 2, 0])
k.body('FAN', 'white', flat='z').add('z', 11.3, 11.8, C(24)).add('z', 11.3, 11.9, C(4))
k.body('ACC', 'blue').add('z', 11.3, 12, f"{C(24)} - {C(20.6)}")
k.body('PAD', 'rubber').add('z', 14.6, 15.2, [f"{R(7, 7, *p, 2)} - {C(4.6, *p)}" for p in corners(35, 35)])

k = Kit('KIT_fan_box-blower', 50, 15, 50, 3800)
vol = "path([-20, -25], line([4, -25]), line([4, -21]), arc([22, -2], through: [17, -15]), arc([0, 20], through: [16, 13.6]), arc([-24, -4], through: [-17.4, 13]), line([-25, -20]), line([-25, -25]), line([-20, -25]))"
k.body('', 'dark').add('z', -7.5, 7.5, f"{vol} - {C(35, -1.5, -1)} - {R(22, 24, -11, -16)}", ec=.7, sc=.7).add('z', -7.5, -6, vol).add('z', 6, 7.5, f"{vol} - {C(24, -1.5, -1)}", ec=.4) \
    .add('z', -7.5, 7.5, [f"{C(8, 20, 17)} - {C(3.6, 20, 17)}", f"{C(8, -20, 17)} - {C(3.6, -20, 17)}"])
k.body('BLADE', 'gray').add('z', -5, 5.4, mv(spin(tn(R(4.6, .8, 13.6, 0), 0), 24), -1.5, -1)).add('z', -5, -4, C(32, -1.5, -1))
k.body('HUB', 'dark').cyl('z', 17, -5, 6.4, (-1.5, -1), ec=1.4)
k.body('ACC', 'blue').add('z', 6.2, 6.8, f"{C(12, -1.5, -1)} - {C(9.4, -1.5, -1)}")
k.body('MOUTH', 'rubber').add('f', 20, 20.4, R(24, 11, -11, 0))
k.body('WIRE', 'red').tube([(16, -14, -4), (22, -18, -6), (22, -25, -6)], 1.6, bend=1.6)
k.body('WIRE2', 'rubber').tube([(14, -16, -4), (19, -20, -6), (19, -25, -6)], 1.6, bend=1.6)

k = Kit('KIT_fan_cylinder', 40, 20, 40, 3800, u='xz')
k.body('', 'white', q=.5).rev('z', [(17.4, -10), (19.4, -10), (20, -8), (20, 8), (19, 10), (17.8, 10), (17.4, 8)], r=[0, .6, 1, 1.4, .5, .4, .6])
k.body('GRILL', 'dark', q=.8).add('z', 7.4, 8.8, [f"{C(35.6)} - {C(33.6)}", f"{C(24)} - {C(22.6)}", spin(R(9, 1.1, 13.4, 0), 8), C(15)]).add('z', -9, -7.4, [spin(R(12, 1.6, 12, 0), 3), C(15)])
fan_blades(k, 5, 6.6, 16.6, -2, 5)
k.body('HUB', 'dark').rev('z', [(0, -7.6), (7, -7.6), (7, 5), (6, 6.4), (0, 6.4)], r=[0, 0, .6, 1, 0])
k.body('ACC', 'blue', q=.5).rev('z', [(19.4, -2.6), (20.25, -2.6), (20.25, -.6), (19.4, -.6)]).cyl('z', 6, 8.6, 9.3, ec=.3)

# ---- フィルター（ひだ・活性炭のハニカム・目の粗い網）。上下に抜ける向き ----
k = Kit('KIT_filter_box', 250, 40, 250, 1900, own=True, u='xz')
k.body('', 'white').add('z', -20, 20, f"{R(250, 250, r=4)} - {R(232, 232)}", ec=1.2, sc=1.2)
N = 26
zz = [(-116 + 232 * i / N, 13 if i % 2 else -13) for i in range(N + 1)]
k.body('PLEAT', 'foam').add('f', -116.4, 116.4, P(zz + [(x, z - 1.4) for x, z in zz[::-1]]))
k.body('GLUE', 'metal').add('z', 9, 12.6, rep(R(232, 1.6), [(0, -78), (0, -26), (0, 26), (0, 78)]))
k.body('SEAL', 'rubber').add('z', 19.6, 21, f"{R(247, 247, r=4)} - {R(236, 236)}")
k.body('ACC', 'blue').add('f', 124.6, 125.4, [R(60, 14, -70, 0, 3), P([(94, -7), (106, -7), (100, 7)])])
k = Kit('KIT_filter_box@flt-carbon', 250, 15, 250, 4600, own=True, u='xz')
k.body('', 'dark').add('z', -7.5, 7.5, f"{R(250, 250, r=4)} - {R(236, 236)}", ec=.8, sc=.8)
hexs = [(-104.4 + 23.2 * i + (11.6 if j % 2 else 0), -100.4 + 20.1 * j) for j in range(11) for i in range(10) if -104.4 + 23.2 * i + (11.6 if j % 2 else 0) < 106]
cb = k.body('CORE', 'rubber')
for j in range(11):
    row = [p for p in hexs if abs(p[1] - (-100.4 + 20.1 * j)) < 1]
    cb.add('z', -5, 5, f"{R(236.4, 20.12 if 0 < j < 10 else 27.6, 0, -100.4 + 20.1 * j + (0 if 0 < j < 10 else -3.7 if j == 0 else 3.7))} - {rep(tn(NG(6, 19.6), 30), row)}")
k.body('ACC', 'blue').add('f', 124.6, 125.4, R(60, 7, -70, 0, 2))
k = Kit('KIT_filter_box@flt-pre', 250, 5, 250, 2600, own=True, u='xz')
k.body('', 'white').add('z', -2.5, 2.5, [f"{R(250, 250, r=4)} - {R(236, 236)}", R(236, 5), R(5, 236)], ec=.6, sc=.6)
m = k.body('MESH', 'gray')
for i in range(0, 20, 10):
    m.add('z', .5, 1, rep(R(237, 1.6), [(0, -112 + 11.8 * (i + t)) for t in range(10)]))
m2 = k.body('MESH2', 'gray')
for i in range(0, 20, 10):
    m2.add('z', -.2, .3, rep(R(1.6, 237), [(-112 + 11.8 * (i + t), 0) for t in range(10)]))
k.body('ACC', 'blue').add('f', 123, 126, R(36, 4, 0, 0, 1))

# ---- 霧 ----
k = Kit('KIT_atomizer_cylinder', 50, 40, 50, 3000, z=(-12, -4))
k.body('', 'white', q=.7).rev('z', [(0, -20), (22, -20), (25, -15), (25, 6), (21, 14), (0, 14)], r=[0, 2, 4, 6, 4, 0])
k.body('RING', 'metal', q=.7).rev('z', [(8.4, 12), (15, 12), (15, 17), (13.4, 18.6), (10, 18.6), (8.4, 16.6)], r=[0, 0, .8, .6, .4, 0])
k.body('DISC', 'brass', q=.7).add('z', 13.6, 15.2, C(17))
k.body('HOLES', 'dark', flat='z').add('z', 15, 15.35, [rep(C(.9), ringp(m, d)) for m, d in ((6, 3), (10, 5.6))] + [C(.9)])
k.body('ACC', 'blue', q=.7).rev('z', [(24.4, -3), (25.4, -3), (25.4, -.6), (24.4, -.6)])
k.body('BUTTON', 'dark').cyl('f', 7, 23.6, 25.8, (0, -10), ec=.6)
k.body('NOZZLE', 'dark').add('z', 18, 20, f"{C(21)} - {C(18.4)}")
k.body('FOOT', 'rubber').rev('z', [(14, -20.8), (19, -20.8), (19, -19.6), (14, -19.6)])

# ---- スプリンクラー（HEAD・ARM・TIP・ACC が上下の軸で回る） ----
k = Kit('KIT_sprinkler_cylinder', 180, 120, 180, 4200)
b = k.body('', 'dark', q=.7)
b.add('z', -60, -51, [S((0, 0), (90 * math.cos(math.radians(a)), 90 * math.sin(math.radians(a))), 26, 22) for a in (90, 210, 330)], ec=2, sc=1).rev('z', [(0, -56), (22, -56), (16, -36), (14, -8), (0, -8)], r=[0, 0, 6, 2, 0])
k.body('INLET', 'brass').cyl('f', 17, 0, 30, (0, -42), ec=1).add('f', 18, 26, NG(6, 24, 0, -42), ec=1.4, sc=1.4)
k.body('GEAR', 'white').rev('z', [(0, -9), (19, -9), (19, 7), (0, 7)], r=[0, 1.6, 1.6, 0]).sub('z', -7, 5, spin(R(2, 1.6, 19, 0), 16))
k.body('HEAD', 'dark', q=.8).rev('z', [(0, 6.4), (15, 6.4), (17, 11), (15, 27), (8, 34), (0, 34)], r=[0, 1, 2, 5, 4, 0])
k.body('ARM', 'dark').tube([(0, 0, 18), (52, 0, 18), (78, 8, 26)], 11, bend=16).tube([(0, 0, 18), (-26, -45.03, 18), (-32.07, -71.55, 26)], 11, bend=16).tube([(0, 0, 18), (-26, 45.03, 18), (-45.93, 63.55, 26)], 11, bend=16)
tip = k.body('TIP', 'brass')
for a in (0, 120, 240):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    p = lambda x, y, z: (x * c - y * s, x * s + y * c, z)
    tip.tube([p(74, 6.7, 24.7), p(86, 10.7, 28.7)], 14)
k.body('ACC', 'blue').rev('z', [(0, 33), (7, 33), (6, 38), (0, 38)], r=[0, 0, 1.6, 0]).rev('z', [(16, 12), (17.4, 12), (17.2, 15), (15.6, 15)])
k = Kit('KIT_sprinkler_cylinder@sprinkler-popup', 50, 120, 50, 3400)
k.body('', 'dark', q=.7).rev('z', [(0, -52), (15, -52), (18, -48), (18, 6), (0, 6)], r=[0, 2, 3, 0, 0]).sub('z', -44, 2, spin(R(2, 3, 18.4, 0), 12))
k.body('COLLAR', 'dark', q=.7).add('z', 5, 17, f"{C(50)} - {spin(R(2.4, 3.4, 25, 0), 20)}", ec=2)
k.body('STEM', 'gray', q=.8).cyl('z', 21, 16, 48)
k.body('HEAD', 'dark', q=.8).rev('z', [(0, 44), (12.4, 44), (12.4, 57), (10, 60), (0, 60)], r=[0, .6, 1.4, 1.6, 0])
k.body('TIP', 'brass').add('f', 9, 13.4, R(7, 5, 0, 51.6, 1), ec=.6).sub('f', 12, 14, C(2.6, 0, 51.6))
k.body('ACC', 'blue').cyl('z', 9, 59.4, 60.6, ec=.4).rev('z', [(12, 46), (12.8, 46), (12.8, 48), (12, 48)])
k.body('THREAD', 'dark').rev('z', [(0, -60)] + [(r, -59.6 + 2.2 * i + d) for i in range(4) for r, d in ((9, 0), (10.4, 1.1))] + [(9, -51), (0, -51)])
k = Kit('KIT_sprinkler_cylinder@sprinkler-mini', 30, 60, 30, 2600)
b = k.body('', 'dark').rev('z', [(0, -30), (1, -30), (3.6, -4), (3.6, 2), (0, 2)]).add('z', -26, 0, spin(R(5, 1.2, 2.4, 0), 4)).cyl('z', 13, 0, 5, ec=1, sc=.6)
barb(k.body('INLET', 'dark'), 'f', (0, 2.6), 5, 14, 6)
k.body('FRAME', 'dark').add('f', -1.8, 1.8, f"{P([(-9, 4), (9, 4), (9, 20), (4, 27), (-4, 27), (-9, 20)], 2)} - {P([(-7, 6), (7, 6), (7, 19.4), (3, 25), (-3, 25), (-7, 19.4)], 1)}", ec=.5, sc=.5)
k.body('HEAD', 'white').rev('z', [(0, 11), (1.6, 11), (4, 17), (15, 19), (15, 20), (3.4, 20.4), (1.6, 24.6), (0, 24.6)], r=[0, 0, 0, 0, 0, .8, 0, 0])
k.body('ACC', 'blue').cyl('z', 6.4, 26.6, 30, ec=1)
k.body('TIP', 'brass').cyl('z', 4, 5, 8.4, ec=.8)

# ---- 掃除の吸い込み口・すき間ノズル・吸盤 ----
k = Kit('KIT_suction_inlet_box', 250, 40, 70, 3200, x=(-90, -20))
b = k.body('', 'dark').add('z', -17, -2, P([(-125, -35), (125, -35), (125, 4), (95, 30), (-95, 30), (-125, 4)], 8), e=3, s=1)
b.add('z', -3, 6, P([(-46, -18), (46, -18), (34, 28), (-34, 28)], 8), e=3)
k.body('PIPE', 'gray').tube([(0, 14, 0), (0, 35, 12)], 30).tube([(0, 26, 6.8), (0, 34, 11.4)], 34)
k.body('LIP', 'rubber').add('z', -19.4, -8, R(246, 4, 0, -34.6, 1.6))
k.body('WINDOW', 'glass').add('z', -2.6, -1.4, R(180, 14, 0, -24, 5))
k.body('ACC', 'blue').add('z', -2.4, -1.1, [R(180, 1.6, 0, -15.4, .7)]).add('z', 5.6, 6.8, R(20, 5, 0, -8, 2))
k.body('WHEEL', 'rubber').cyl('x', 15, 84, 92, (18, -12.5), ec=1, sc=1).cyl('x', 15, -92, -84, (18, -12.5), ec=1, sc=1)
k.body('BUMPER', 'rubber').add('z', -11, -7, f"{P([(-126, -36), (126, -36), (126, 5), (95.6, 31), (-95.6, 31), (-126, 5)], 8)} - {P([(-124, -34), (124, -34), (124, 3), (94, 29), (-94, 29), (-124, 3)], 8)}")
k = Kit('KIT_suction_inlet_box@inlet-crevice', 30, 20, 200, 1600, y=(-60, 20))
b = k.body('', 'dark')
b.add('f', -100, -48, C(20), sc=.6).add('f', -52, -36, R(28, 18, r=7), ec=2.4, sc=2.4).add('f', -40, 100, R(24, 10, r=4))
b.sub('x', -20, 20, P([(-101, 5.1), (-101, -1), (-88, 5.1)])).sub('f', 60, 101, R(20, 6.4, r=2.4))
k.body('DARK', 'rubber').add('f', 59, 60.4, R(20.4, 6.8, r=2.6))
k.body('ACC', 'blue').add('f', -47, -43, R(28.5, 18.5, r=7.2))
k.body('RIB', 'dark').add('f', -96, -56, [spin(R(1.2, 1.2, 10, 0), 8)])
k = Kit('KIT_suction_cup_cylinder', 60, 20, 60, 2400, u='xz')
k.body('', 'glass', q=.5).rev('z', [(0, -5), (12, -6), (24, -8.6), (30, -10), (29, -8.4), (20, -4), (11, 0), (9, 6), (0, 6)], r=[0, 0, 0, 0, .3, 6, 3, 1, 0])
k.body('KNOB', 'dark', q=.8).rev('z', [(0, 1), (10, 1), (10, 4), (7, 5), (7, 8), (9, 10), (0, 10)], r=[0, .6, .6, .5, .5, .8, 0])
k.body('ACC', 'blue').cyl('z', 9, 9.4, 10.4, ec=.4)
k.body('TAB', 'rubber').add('z', -9.6, -8.4, S((26, 0), (32.6, 0), 9))

# ---- 冷やす部品 ----
k = Kit('KIT_cooler_box', 50, 20, 40, 3000, x=(-2, 2))
k.body('', 'white').add('z', -7, 6, R(50, 40, r=9), e=2, s=1).sub('z', 4.6, 7, [rep(R(1.6, 20, r=.7), [(-12 + 4 * i, 0) for i in range(7)])])
k.body('PLATE', 'metal').add('z', -10, -6.6, R(42, 32, r=6), s=1)
k.body('FIN', 'dark').add('z', 2, 4.8, R(30, 23, r=2))
k.body('ACC', 'blue').add('z', -5.4, -4, R(50.4, 40.4, r=9.1)).add('z', 5.6, 6.6, S((-4, -15), (4, -15), 2.4))
k.body('HINGE', 'dark').cyl('f', 6, -12, 12, (-25, -1), ec=.8, sc=.8).cyl('f', 6, -12, 12, (25, -1), ec=.8, sc=.8)
k.body('CAPRING', 'metal').add('z', 5.6, 6.5, f"{R(34, 27, r=4)} - {R(31.4, 24.4, r=3)}")
k.body('TOP', 'dark').add('z', 5.4, 10, f"{R(33, 26, r=3.6)} - {R(29, 22, r=2.4)}", ec=.8)
k = Kit('KIT_cooler_box-peltier', 40, 4, 40, 2200, own=True, u='xz')
k.body('', 'white').add('z', .9, 2, R(40, 40, r=.6), ec=.15)
k.body('HOT', 'white').add('z', -2, -.9, R(40, 40, r=.6))
leg = k.body('LEG', 'metal')
xs = [-16.9 + 4.2 * i for i in range(9)]
leg.add('z', -1, 1, [rep(R(2, 2), [(x, y) for x in xs for y in (-18, 18)])]).add('z', -1, 1, [rep(R(2, 2), [(x, y) for y in xs[1:-1] for x in (-18, 18)])])
k.body('CU', 'copper').add('z', .5, .95, rep(R(5, 2.2), [(-14.8 + 8.4 * i, y) for i in range(4) for y in (-18, 18)]))
k.body('TEXT', 'dark', flat='z').add('z', 1.9, 2.12, [T('TEC1', 5, 0, 1, font='sans'), R(16, .8, 0, -3), R(3, .7, -15, 15), R(.7, 3, -15, 15)])
k.body('WIRE', 'red').tube([(17, -18, 0), (17, -23, 0)], 1.8)
k.body('WIRE2', 'rubber').tube([(-17, -18, 0), (-17, -23, 0)], 1.8)
k.body('ACC', 'blue', flat='z').add('z', 1.9, 2.1, R(8, 1, 13, 15, .4))

# ---- 温める部品 ----
k = Kit('KIT_heater_box', 80, 30, 60, 3000, x=(-6, 6))
b = k.body('', 'dark').add('z', -15, -4, R(80, 60, r=6), e=1.6, s=1)
k.body('ELEM', 'metal').tube([(-32, 18, 2), (28, 18, 2), (28, 9, 2), (-28, 9, 2), (-28, 0, 2), (28, 0, 2), (28, -9, 2), (-28, -9, 2), (-28, -18, 2), (32, -18, 2)], 4.4, bend=3.6)
k.body('FIN', 'metal').add('x', -25, -23.6, R(50, 13, 0, 3, 2)).add('x', -.7, .7, R(50, 13, 0, 3, 2)).add('x', 23.6, 25, R(50, 13, 0, 3, 2))
k.body('REFLECT', 'metal').add('z', -4.6, -3, R(70, 50, r=4))
k.body('CER', 'white').cyl('x', 8, -36, -29, (18, 2), sc=.8).cyl('x', 8, 29, 36, (-18, 2), ec=.8)
k.body('GUARD', 'dark').tube([(-36, 26, -6), (-36, 26, 13), (36, 26, 13), (36, 26, -6)], 3, bend=5).tube([(-36, -26, -6), (-36, -26, 13), (36, -26, 13), (36, -26, -6)], 3, bend=5).add('z', 11.6, 14.4, rep(R(2.4, 52), [(-24 + 12 * i, 0) for i in range(5)]))
k.body('ACC', 'orange').add('f', 29.4, 30.6, R(26, 4, 0, -10, 1.6))
k = Kit('KIT_heater_box-film', 80, 1, 100, 1500, u='xz', own=True)
k.body('', 'orange').add('z', -.5, .1, R(80, 100, r=3))
ys = [-38 + 6.6 * i for i in range(13)]
path_ = []
for i, y in enumerate(ys):
    path_ += [(-33 if i % 2 == 0 else 33, y), (33 if i % 2 == 0 else -33, y)]
k.body('TRACE', 'copper', flat='z').add('z', 0, .28, ST(path_, 2.6))
k.body('PAD', 'metal').add('z', 0, .5, rep(R(6, 4, r=.6), [(-6, -45.6), (6, -45.6)]))
k.body('WIRE', 'red').tube([(6, -45, .8), (6, -53, .8)], 1.6)
k.body('WIRE2', 'rubber').tube([(-6, -45, .8), (-6, -53, .8)], 1.6)
k = Kit('KIT_heater_box-film@heat-pad-usb', 150, 6, 120, 2600, u='xz')
k.body('', 'cloth').add('z', -3, 3, R(150, 120, r=14), e=2.4, s=2.4).sub('z', 2.2, 4, [f"{R(134, 104, r=9)} - {R(132, 102, r=8)}"] + [R(1.4, 88, x, 0, .6) for x in (-36, 0, 36)] + [R(116, 1.4, 0, y, .6) for y in (-22, 22)])
k.body('CONN', 'dark').add('z', -2.4, 3.4, R(22, 16, 0, -58, 4), ec=1, sc=1)
k.body('ACC', 'orange').add('z', 3, 3.9, C(5, 0, -58))
k.body('CABLE', 'rubber').tube([(0, -60, .4), (0, -70, .4)], 4)
k = Kit('KIT_heater_box-ptc', 40, 25, 60, 3200)
k.body('', 'white').add('z', -12.5, 12.5, f"{R(40, 60, r=3)} - {R(34, 48, r=1)}", ec=.8, sc=.8)
fins = k.body('FIN', 'metal')
zig = [(-23.6 + 47.2 * i / 24, 1) for i in range(25)]
for xa, xb in ((-16.4, -9), (-5.6, 5.6), (9, 16.4)):
    line = [(xa if i % 2 else xb, y) for i, (y, _) in enumerate(zig)]
    fins.add('z', -10, 10, ST(line, .7))
k.body('CERAMIC', 'dark').add('z', -10.4, 10.4, rep(R(2.4, 47.4), [(-7.3, 0), (7.3, 0)]))
k.body('BAR', 'metal').add('z', -10.6, 10.6, rep(R(.6, 47.6), [(-16.8, 0), (16.8, 0), (-9, 0), (-5.7, 0), (5.7, 0), (9, 0)]))
k.body('ACC', 'orange').add('z', 12.2, 13, [R(26, 2, 0, -27, .8)])
k.body('TERM', 'brass').add('f', 29, 33, rep(R(1, 6, r=.3), [(-7.3, 0), (7.3, 0)]))

# ---- 放熱・断熱 ----
k = Kit('KIT_heat_sink_box', 40, 8, 40, 1200, own=True, u='xz')
k.body('', 'metal').add('f', -20, 20, f"{B(-20, 20, -4, -1.6)} + {rep(R(1.4, 6), [(-19.3 + 38.6 * i / 9, 1) for i in range(10)])}").sub('x', -25, 25, rep(R(2.4, 5), [(-6.6, 2), (6.6, 2)]))
k.body('TAPE', 'light').add('z', -4.2, -3.9, R(37, 37))
k = Kit('KIT_heat_sink_box@hs-pipe', 50, 60, 30, 3400, own=True)
k.body('', 'metal').add('z', -30, -23, R(40, 28, r=2), ec=.6, sc=.4)
f = k.body('FIN', 'metal')
f.add('f', -14.6, 14.6, rep(R(50, .7), [(0, -14 + 3.3 * i) for i in range(13)]))
k.body('PIPE', 'copper').tube([(-12, 7, -26.4), (-18, 7, -26.4), (-18, 7, 29)], 5, bend=5).tube([(12, 7, -26.4), (18, 7, -26.4), (18, 7, 29)], 5, bend=5).tube([(-12, -7, -26.4), (-8.6, -7, -26.4), (-8.6, -7, 29)], 5, bend=3.2).tube([(12, -7, -26.4), (8.6, -7, -26.4), (8.6, -7, 29)], 5, bend=3.2)
k.body('CLIP', 'dark').add('z', -23.2, -21.6, S((-23, 0), (23, 0), 6)).add('z', -22, -19, rep(C(4), [(-23, 0), (23, 0)]), ec=.5)
k = Kit('KIT_insulation_box', 300, 10, 300, 900, own=True, u='xz')
k.body('', 'foam').add('z', -5, 4, R(300, 300, r=1.5))
k.body('SKIN', 'metal').add('z', 4, 5, R(300, 300, r=1.5), ec=.4)
k.body('GRID', 'gray', flat='z').add('z', 4.9, 5.08, [rep(R(296, .8), [(0, -100 + 50 * i) for i in range(5)]), rep(R(.8, 296), [(-100 + 50 * i, 0) for i in range(5)])])
k.body('ACC', 'blue', flat='z').add('z', 4.9, 5.12, R(60, 8, -108, 134, 2))
k = Kit('KIT_insulation_box@ins-aerogel', 300, 3, 300, 1200, own=True, u='xz')
k.body('', 'white').add('z', -1.5, 1.3, R(300, 300, r=5), ec=.6)
k.body('STITCH', 'gray', flat='z').add('z', 1.2, 1.5, [tn(R(330, .9, 0, -120 + 40 * i), 45) for i in range(7)] + [tn(R(330, .9, 0, -120 + 40 * i), -45) for i in range(7)]).sub('z', 0, 4, f"{R(700, 700)} - {R(292, 292)}")
k.body('ACC', 'blue').add('z', 1.2, 1.7, R(26, 14, -128, -138, 2))
k = Kit('KIT_insulation_box@ins-vacuum', 300, 10, 300, 1600, own=True, u='xz')
k.body('', 'metal').add('z', -5, 5, R(276, 276, r=5), e=3.4, s=3.4).add('z', -.7, .7, R(300, 300, r=4))
k.body('SEAL', 'gray', flat='z').add('z', .6, .82, f"{R(292, 292, r=3)} - {R(288, 288, r=3)}")
k.body('LABEL', 'white', flat='z').add('z', 4.9, 5.12, R(80, 40, -70, -90, 3))
k.body('TEXT', 'dark', flat='z').add('z', 4.9, 5.2, [T('VACUUM', 10, -70, -88, font='sans'), R(50, 2, -76, -98), R(36, 2, -83, -103)])
k.body('ACC', 'blue', flat='z').add('z', 4.9, 5.2, R(80, 4, -70, -74))

# ---- 粒をためる・出す ----
k = Kit('KIT_hopper_box', 180, 200, 180, 2600)
b = k.body('', 'glass')
b.loft([(-50, R(56, 56)), (6, R(172, 172))]).add('z', 6, 90, R(172, 172, r=1))
k.body('LID', 'white').add('z', 88, 98, R(180, 180, r=10), e=3, s=1).add('z', 97, 100, S((-22, 0), (22, 0), 18), ec=1)
k.body('ACC', 'blue').add('z', 82, 88, R(174, 174, r=2)).add('f', 85.4, 86.6, [R(5, 44, 60, 40, 2)])
k.body('MARK', 'dark', flat='f').add('f', 85, 86.3, [R(10, 1.4, 48, 20 + 10 * i) for i in range(5)])
k.body('NECK', 'white').add('z', -72, -48, R(62, 62, r=8), e=2).add('z', -76, -70, R(74, 74, r=8), e=1)
k.body('OUT', 'dark').add('z', -100, -74, f"{C(48)} - {C(40)}", sc=1)
k.body('SCREW', 'metal').screws('z', -70, corners(30, 30), 7)
k.body('LEG', 'metal').tube([(-80, -80, 0), (-80, -80, -98)], 7).tube([(80, -80, 0), (80, -80, -98)], 7).tube([(-80, 80, 0), (-80, 80, -98)], 7).tube([(80, 80, 0), (80, 80, -98)], 7)
k.body('BRACE', 'metal').add('z', -4, 2, f"{R(166, 166, r=4)} - {R(150, 150)}")
k.body('FOOT', 'rubber').add('z', -100, -94, rep(C(14), corners(80, 80)), ec=1.5)

k = Kit('KIT_dispenser_box', 100, 120, 100, 3600)
b = k.body('', 'white').add('z', -60, 6, R(100, 100, r=12), e=2, s=2).sub('f', 34, 52, R(46, 36, 0, -40, 6))
k.body('JAR', 'glass', q=.7).rev('z', [(0, 4), (38, 4), (42, 12), (42, 50), (0, 50)], r=[0, 0, 4, 2, 0])
k.body('LID', 'white', q=.7).rev('z', [(0, 49), (44, 49), (44, 57), (0, 57)], r=[0, .6, 3, 0]).cyl('z', 18, 56, 60, ec=1.4)
k.body('WHEEL', 'white').add('z', 5.4, 14, [spin(R(36, 3, 20, 0), 6), C(16)])
k.body('ACC', 'blue', q=.7).rev('z', [(41, 7), (43, 7), (43, 10), (41, 10)]).add('f', 49.6, 50.8, R(30, 4, 0, -8, 2))
k.body('CHUTE', 'metal').add('x', -22, 22, P([(-36, -26), (-49, -52), (-49, -57), (-34, -28)]))
k.body('INSIDE', 'dark').add('f', 33, 34.6, R(46.4, 36.4, 0, -40, 6))
k.body('FOOT', 'rubber').add('z', -61.4, -59, rep(C(12), corners(36, 36)))
k = Kit('KIT_dispenser_box@dsp-auger', 80, 100, 180, 4000)
b = k.body('', 'glass')
b.loft([(-8, R(44, 60, 0, 40)), (30, R(76, 92, 0, 40))]).add('z', 30, 46, R(76, 92, 0, 40, 1))
k.body('LID', 'white').add('z', 45, 50, R(80, 96, 0, 40, 5), e=1.6)
k.body('BASE', 'white').add('z', -50, -42, R(76, 176, r=8), e=1.4)
k.body('BASE', 'white', 'post').add('z', -43, -30, R(30, 120, 0, 10, 4))
k.body('BASE', 'white', 'gear').add('f', -87, -52, R(60, 54, 0, -14, 7), e=1.6, s=1.6)
scr = k.body('SCREW', 'metal')
scr.cyl('f', 9, -54, 82, (0, -16))
for i in range(9):
    y = 48 - 14.6 * i
    scr.raw(f"frame sf{i} = place(origin: [0, {n(y)}, -16], z: [0, -0.975, {n(.222 if i % 1 == 0 else 0)}], x: [1, 0, 0])").raw(f"sketch ss{i} on sf{i} {{ a = circle(d: 34) }}").raw(f"se{i} = extrude(ss{i}, 1.6)")
k.body('SHELL', 'white', q=.7).add('f', -54, 80, f"{C(44, 0, -16)} - {C(38, 0, -16)} - {B(-30, 30, -16, 20)}")
k.body('ACC', 'blue').add('f', 80, 84, f"{C(47, 0, -16)} - {C(38, 0, -16)}", ec=1).add('z', 13.4, 14.6, R(26, 6, 0, 76, 2))
k.body('FOOT', 'rubber').add('z', -51.4, -49, rep(C(12), corners(28, 76)))
k = Kit('KIT_dispenser_box@dsp-gate', 80, 60, 80, 3000)
b = k.body('', 'white').add('z', -14, 30, f"{R(80, 80, r=6)} - {R(52, 52, r=4)}", e=1.6, s=1)
k.body('CONE', 'gray').add('z', 6, 26, f"{R(53, 53, r=4)} - {R(47, 47, r=3)}")
k.body('GATE', 'metal').add('z', -18.6, -16.4, R(62, 70, 6, 0, 3)).add('x', 37, 40, B(-14, 14, -20, -8, 2))
k.body('RAIL', 'dark').add('z', -21, -14, rep(R(74, 7, r=1.6), [(0, -34), (0, 34)]), sc=.8)
k.body('OUT', 'white').add('z', -30, -20, f"{R(60, 60, r=5)} - {R(50, 50, r=4)}", sc=1).add('z', -22, -19, f"{R(74, 76, r=5)} - {R(50, 50, r=4)}")
k.body('MOTOR', 'dark').add('f', 39.4, 44, R(28, 24, -16, 8, 4), e=1.6)
k.body('ACC', 'blue').add('f', 43.6, 44.6, R(14, 3, -16, 13, 1.2)).add('f', 39.6, 40.6, R(4, 28, 28, 8, 1.6))
k.body('SCREW', 'metal').screws('z', 29.6, corners(33, 33), 5)

# ---- ノズル（円すい）：先は上 ----
k = Kit('KIT_nozzle_cone', 20, 25, 20, 2800)
k.body('', 'metal', q=.8).rev('z', [(0, -7), (8.6, -7), (8.6, -2), (4.6, 9), (3.4, 11), (0, 11)], r=[0, .5, 2, 1, .4, 0])
k.body('TIP', 'brass', q=.8).rev('z', [(1.2, 10), (3.2, 10), (3.2, 12), (2.4, 12.5), (1.6, 12.5), (1.2, 11.6)], r=[0, .3, .4, .1, .1, 0])
k.body('THREAD', 'metal').rev('z', [(3, -12.5)] + [(r, -12.3 + 1.3 * i + d) for i in range(3) for r, d in ((6.4, 0), (7.4, .65))] + [(6.4, -8.4), (3, -8.4)])
k.body('HEX', 'metal').add('z', -9, -5.4, NG(6, 17.4), ec=1, sc=1)
k.body('ACC', 'blue').rev('z', [(8, -4.4), (8.9, -4.4), (8.9, -3), (8, -3)])
