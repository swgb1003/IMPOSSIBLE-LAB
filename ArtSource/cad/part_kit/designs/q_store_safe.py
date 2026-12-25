# しまう・分ける・守る部品（2026-12-25、部品 200 種類）
from pd import *

# ---- 曜日の字（線だけで描く。単位の升は 6×6） ----
KANJI = {
    '月': [[(-2, 3), (-2, -1.4), (-3, -3)], [(-2, 3), (2, 3), (2, -3), (1, -2.8)], [(-2, 1), (2, 1)], [(-2, -.9), (2, -.9)]],
    '火': [[(0, 3), (0, .4), (-1.1, -1.6), (-3, -3)], [(0, .4), (1.1, -1.6), (3, -3)], [(-2.3, 1.4), (-1.7, -.1)], [(2.3, 1.4), (1.5, .2)]],
    '水': [[(0, 3), (0, -3), (-1, -2.4)], [(-2.7, 1.3), (-.9, 1.3), (-1.5, -.8), (-2.9, -2.3)], [(2.4, 1.9), (.7, .5), (1.5, -1), (2.9, -2.3)]],
    '木': [[(-2.9, 1.3), (2.9, 1.3)], [(0, 3), (0, -3)], [(0, 1.3), (-1.2, -.8), (-2.9, -2.3)], [(0, 1.3), (1.2, -.8), (2.9, -2.3)]],
    '金': [[(0, 3), (-3, .6)], [(0, 3), (3, .6)], [(-1.5, .9), (1.5, .9)], [(-2.2, -.7), (2.2, -.7)], [(0, .9), (0, -2.8)], [(-1.6, -1.3), (-1.1, -2)], [(1.6, -1.3), (1.1, -2)], [(-2.9, -2.8), (2.9, -2.8)]],
    '土': [[(-2, .7), (2, .7)], [(0, 3), (0, -2.8)], [(-2.9, -2.8), (2.9, -2.8)]],
    '日': [[(-1.8, 3), (-1.8, -3)], [(1.8, 3), (1.8, -3)], [(-2.1, 2.7), (2.1, 2.7)], [(-1.8, 0), (1.8, 0)], [(-1.8, -2.6), (1.8, -2.6)]],
}
WEEK = '月火水木金土日'


def kan(c, x, y, h, w=.62):
    """曜日の字。h は字の高さ。"""
    s = h / 6
    return ' + '.join(ST([(x + a * s, y + b * s) for a, b in l], w * s) for l in KANJI[c])


# ---- ふた ----
k = Kit('KIT_lid_box', 200, 15, 150, 2800, x=(-60, 60), y=(-40, 40))
k.body('').add('z', -3, 2.6, R(200, 139, 0, -5.5, 7), e=1.6, s=.8)
k.body('LIP', 'rubber').add('z', -7.5, -2.8, f"{R(186, 124, 0, -6, 5)} - {R(180, 118, 0, -6, 3)}", sc=.6)
k.body('HINGE', 'metal').cyl('x', 7, -84, -68, (71.4, .4)).cyl('x', 7, -46, -30, (71.4, .4)).cyl('x', 7, 30, 46, (71.4, .4)).cyl('x', 7, 68, 84, (71.4, .4)).add('z', 2.4, 3.8, [R(54, 17, -57, 60.5, 2), R(54, 17, 57, 60.5, 2)], ec=.4)
k.body('LEAF', 'metal').cyl('x', 7, -67, -47, (71.4, .4)).cyl('x', 7, 47, 67, (71.4, .4))
k.body('SCREW', 'metal').screws('z', 3.7, [(s * 57 + d, 59) for s in (-1, 1) for d in (-18, 0, 18)], 6)
k.body('GRIP', 'dark').add('z', 2.4, 7.5, R(64, 11, 0, -64, 5), e=2.2)
k.body('ACC', 'blue').add('z', 2.4, 3.1, R(150, 2.4, 0, -50, 1))

k = Kit('KIT_lid_box@lid-seal', 150, 22, 150, 4000, x=(-30, 30), y=(-30, 30))
b = k.body('').add('z', -4, 7.5, R(142, 142, r=20), e=3, s=1.4).sub('z', 5, 8, R(112, 112, r=12))
k.body('WINDOW', 'clear').add('z', 4.6, 6, R(110, 110, r=11), ec=.4)
k.body('PACK', 'blue').add('z', -8.6, -3.8, f"{R(132, 132, r=16)} - {R(124, 124, r=12)}", sc=1).add('z', -6.8, -5.4, f"{R(135, 135, r=17)} - {R(130, 130, r=15)}")
lt = k.body('LATCH', 'gray')
for s in (-1, 1):
    lt.add('f', *sorted((s * 71, s * 74.6)), R(62, 20, 0, -1, 4), ec=.7).add('x', *sorted((s * 71, s * 74.6)), R(62, 20, 0, -1, 4), ec=.7)
hg = k.body('PIN', 'metal')
for s in (-1, 1):
    hg.cyl('x', 3, -26, 26, (s * 70.6, 6.8)).cyl('f', 3, -26, 26, (s * 70.6, 6.8))
k.body('VENT', 'gray').rev('z', [(0, 5.4), (11, 5.4), (11, 9), (8, 11), (0, 11)], r=[0, 0, 1.4, 1.6, 0])
k.body('ACC', 'blue').add('z', 10.8, 11, R(13, 2.6, r=1.2))

k = Kit('KIT_lid_box@lid-round', 90, 20, 90, 4200)
k.body('', q=.7).rev('z', [(0, 8.4), (40, 8.4), (43, 5.6), (43, -10), (40, -10), (40, 5), (0, 5)], r=[0, 3, 3, .8, .6, 1, 0]).add('z', -8.4, 5, spin(R(2.6, 3.2, 43.4, 0, .9), 44))
k.body('THREAD', 'gray', q=2).helix(79.4, 5.4, 1.8, 2, (0, 0, -7.4))
k.body('LINER', 'foam').add('z', 3.6, 5.2, f"{C(79)} - {C(60)}")
k.body('ACC', 'blue', q=.7).add('z', 8.2, 8.9, f"{C(58)} - {C(54)}")
k.body('ARROW', 'gray', flat='z').add('z', 8.3, 8.6, [ST([(18 * math.cos(math.radians(a)), 18 * math.sin(math.radians(a))) for a in range(30, 151, 15)], 2), P([(-21.5, 12.5), (-12, 13.4), (-17.6, 4)])])

k = Kit('KIT_lid_cylinder', 190, 14, 190, 3200, own=True, u='xz')
k.body('', 'glass', q=.6).rev('z', [(8, 5.2), (40, 4.4), (70, 1), (91, -5), (91, -6.6), (70, -.8), (40, 2.6), (8, 3.4)], r=[0, 60, 60, 0, 0, 60, 60, 0])
k.body('RIM', 'metal', q=.6).rev('z', [(89, -7), (95, -7), (95, -3.6), (91, -2.6), (89, -4)], r=[.5, 1.4, 1.4, 1, .5])
k.body('RING', 'metal', q=.7).rev('z', [(5, 2.4), (13, 2.4), (13, 6), (10.6, 7), (5, 7)], r=[.4, .4, 1, 1, .4])
k.body('VENT', 'metal').add('z', -.6, 4.4, f"{C(9, 52, 0)} - {C(5, 52, 0)}", ec=.5)
k.body('ACC', 'blue', q=.7).rev('z', [(12.8, 3), (14.4, 3), (14.4, 4.8), (12.8, 4.8)], r=.4)

# ---- 引き戸 ----
k = Kit('KIT_sliding_door_box', 300, 300, 20, 2600, x=(-20, 20), z=(-90, 90))
k.body('').add('f', 1.6, 6.6, R(158, 276, -70, 0, 2), ec=.7, sc=.5).add('f', -6.6, -1.6, R(158, 276, 70, 0, 2), ec=.7, sc=.5).sub('f', 5.4, 7, S((-134, -22), (-134, 22), 13)).sub('f', -3, -1, S((134, -22), (134, 22), 13))
k.body('RAIL', 'metal').add('x', -150, 150, [B(-10, 10, 147, 150), B(-10, 10, -150, -147)] + [B(y - .9, y + .9, z0, z1) for y in (-9.1, 0, 9.1) for z0, z1 in ((136, 147.2), (-147.2, -140))])
k.body('JAMB', 'dark').add('z', -147, 147, [R(5, 20, -147.5, 0, .6), R(5, 20, 147.5, 0, .6)], ec=.4, sc=.4)
k.body('GRIP', 'metal').add('f', 4.6, 7.2, f"{S((-134, -22), (-134, 22), 15.4)} - {S((-134, -22), (-134, 22), 11.6)}", ec=.5).add('f', -1.8, -1.2, f"{S((134, -22), (134, 22), 15.4)} - {S((134, -22), (134, 22), 11.6)}")
k.body('CUP', 'dark').add('f', 5, 5.6, S((-134, -22), (-134, 22), 12)).add('f', -3.4, -2.8, S((134, -22), (134, 22), 12))
k.body('ACC', 'blue').add('f', 6.4, 7.1, R(2.4, 250, -118, 0, 1))

k = Kit('KIT_sliding_door_box@sld-80', 800, 1800, 35, 3200, x=(-100, 200), z=(-500, 500))
pane = lambda x, g=0: [R(330 - g, 760 - g, x, 420, 4), R(330 - g, 760 - g, x, -370, 4)]
k.body('').add('f', -8, 12, f"{R(780, 1700, 0, -36, 3)} - {' - '.join(pane(-180) + pane(180))}", ec=2, sc=1.4)
k.body('PANE', 'glass').add('f', -1, 4, pane(-180, -8) + pane(180, -8))
k.body('BEAD', 'gray').add('f', 3.6, 9, [f"({a} - {b})" for a, b in zip(pane(-180) + pane(180), pane(-180, 12) + pane(180, 12))], ec=.8)
k.body('RAIL', 'metal').add('x', -400, 400, f"{B(-17.5, 17.5, 850, 900, 3)} - {B(-13, 13, 855, 895)} - {B(-5, 5, 840, 860)}").add('x', -400, 400, B(-3, 3, -900, -893))
k.body('CAP', 'dark').add('x', -400, -396, B(-16, 16, 851, 899)).add('x', 396, 400, B(-16, 16, 851, 899))
k.body('HANGER', 'metal').cyl('z', 9, 812, 862, (-300, 0)).cyl('z', 9, 812, 862, (300, 0))
k.body('ROLLER', 'dark').cyl('f', 30, -8, 8, (-300, 874), ec=1, sc=1).cyl('f', 30, -8, 8, (300, 874), ec=1, sc=1)
k.body('HANDLE', 'metal').add('f', 11.4, 17.2, S((-366, -190), (-366, 190), 15), e=3)
k.body('SHOE', 'rubber').add('x', -388, 388, [B(-7, -3.2, -899, -884), B(3.2, 6, -899, -884)])
k.body('ACC', 'blue').add('f', 11.6, 13, R(6, 380, -346, 0, 2))

k = Kit('KIT_sliding_door_box@sld-mini', 100, 80, 8, 2200, x=(-10, 6), z=(-16, 16))
k.body('').add('f', -4, 1.6, f"{R(100, 80, r=6)} - {R(38, 54, 22, 0, 3)}", ec=.8, sc=.6).add('f', 1.4, 4, [B(-47, 47, 30, 36, 1), B(-47, 47, -36, -30, 1)], ec=.6)
k.body('DOOR', 'gray').add('f', 1.8, 3.4, R(50, 59, -14, 0, 1.6), ec=.4)
k.body('GRIP', 'dark').add('f', 3.2, 4, rep(R(2, 26, r=.9), [(-28 + 4.6 * i, 0) for i in range(5)]), ec=.3)
k.body('ACC', 'blue').add('f', 3.2, 3.8, R(2.4, 50, 7, 0, 1))
k.body('SCREW', 'metal').screws('f', 1.4, [(-44, 0), (45.4, 0)], 4)


# ---- シャッター ----
def shutter(key, w, h, d, box, slat, open_=.0, tris=3600, strap=False, **kw):
    k = Kit(key, w, h, d, tris, **kw)
    t, bt = h / 2, -h / 2
    gw = d * .3
    n_ = int((h - box - slat) / slat)
    z0 = t - box - slat * .5
    k.body('').add('x', -w / 2 + gw * .55, w / 2 - gw * .55, rep(P([(-d * .06, slat * .2), (-d * .012, slat * .485), (d * .035, slat * .485), (0, slat * .2), (0, -slat * .2), (d * .035, -slat * .45), (-d * .012, -slat * .45), (-d * .06, -slat * .2)]), [(0, z0 - i * slat) for i in range(n_)]))
    c = d * .22
    k.body('CASE', 'white').add('x', -w / 2 + 3, w / 2 - 3, P([(-d / 2 + 1, t - c), (-d / 2 + c + 1, t - 1), (d / 2 - 1, t - 1), (d / 2 - 1, t - box), (-d / 2 + 1, t - box)], 2))
    k.body('END', 'dark').add('x', -w / 2, -w / 2 + 4, P([(-d / 2, t - c), (-d / 2 + c, t), (d / 2, t), (d / 2, t - box - 2), (-d / 2, t - box - 2)], 2.4), sc=.8).add('x', w / 2 - 4, w / 2, P([(-d / 2, t - c), (-d / 2 + c, t), (d / 2, t), (d / 2, t - box - 2), (-d / 2, t - box - 2)], 2.4), ec=.8)
    g = k.body('GUIDE', 'metal')
    for s in (-1, 1):
        x = s * (w / 2 - gw / 2)
        g.add('z', bt, t - box, f"{R(gw, d * .42, x, 0, 1)} - {R(gw * .8, d * .2, x - s * gw * .32, 0)}")
    zb = z0 - n_ * slat + slat * .5
    hb = zb - bt
    k.body('BAR', 'metal').add('x', -w / 2 + gw * .55, w / 2 - gw * .55, B(-d * .09, d * .08, zb - max(hb, slat * .7), zb, 2))
    k.body('SEAL', 'rubber').add('x', -w / 2 + gw, w / 2 - gw, B(-d * .05, d * .05, bt, bt + max(3, hb * .16)))
    hh = max(hb, slat * .7)
    k.body('HANDLE', 'dark').add('f', d * .08, d * .19, [R(w * .16, hh * .34, 0, zb - hh * .5, hh * .12)], ec=d * .02)
    k.body('ACC', 'blue').add('f', d / 2 - 1.4, d / 2 - .3, R(w * .5, max(2.4, box * .05), 0, t - box * .72, 1))
    k.body('SCREW', 'metal').screws('x', w / 2 - .4, [(-d * .3, t - box * .8), (d * .3, t - box * .8), (d * .3, t - box * .2)], d * .07)
    return k


shutter('KIT_shutter_box', 400, 400, 70, 78, 21, x=(-120, 120), z=(-120, 80))
shutter('KIT_shutter_box@shu-90', 900, 1000, 120, 150, 46, x=(-300, 300), z=(-350, 300))

k = Kit('KIT_shutter_box@shu-roll', 600, 900, 45, 2600, x=(-200, 200), z=(-300, 300))
k.body('', 'cloth').add('f', 14, 15, R(556, 830, 0, -4))
k.body('ROLL', 'cloth').cyl('x', 34, -278, 278, (-3, 428))
k.body('CORE', 'metal').cyl('x', 24, -292, 292, (-3, 428))
k.body('BRACKET', 'white').add('x', -300, -292, R(44, 44, 0, 427.6, 5), ec=1, sc=1).add('x', 292, 300, R(44, 44, 0, 427.6, 5), ec=1, sc=1).add('f', -22, -19, [R(20, 44, -288, 427.6, 2), R(20, 44, 288, 427.6, 2)])
k.body('BAR', 'white').add('x', -280, 280, B(-21, -8, -446, -418, 5), ec=1, sc=1)
k.body('CHAIN', 'paper', q=2.4).curve([(287, -20, 428), (287, -21, 200), (287, -17, 0), (287, -13, -90), (287, 0, -104), (287, 10, -90), (287, 14, 0), (287, 16, 200), (287, 14, 428)], 3)
k.body('PULLEY', 'dark').cyl('x', 38, 283, 292, (-3, 428), ec=2, sc=2)
k.body('ACC', 'blue').add('f', 20.4, 21.4, R(90, 5, 0, -432, 2))

# ---- ファスナー ----
def zipper(key, w, h, d, teeth=True, tris=3000):
    k = Kit(key, w, h, d, tris, z=(-h * .3, h * .1))
    q = h / 2
    k.body('', 'cloth').add('f', -.5, .5, [B(-w / 2, -1.3, -q, q, .6), B(1.3, w / 2, -q, q, .6)])
    k.body('STITCH', 'paper').add('f', .4, .62, rep(R(.5, 3.4), [(s * w * .36, -q + 7 + 6 * i) for s in (-1, 1) for i in range(int((h - 10) / 6))]))
    if teeth:
        m = int((h - 14) / 3)
        k.body('TEETH', 'metal').add('f', -1.3, 1.3, [rep(R(3.8, 1.5), [(-1.3, -q + 7 + 3 * i) for i in range(m)]), rep(R(3.8, 1.5), [(1.3, -q + 8.5 + 3 * i) for i in range(m)])])
    z = q - 24
    k.body('SLIDER', 'metal').add('f', -1.5, 1.5, f"{P([(-4.6, z - 7), (4.6, z - 7), (6.2, z + 6), (4, z + 8), (-4, z + 8), (-6.2, z + 6)], .8)}", ec=.4, sc=.4)
    k.body('PULL', 'metal').add('f', 1.2, d * .5, f"{P([(-2, z + 3), (2, z + 3), (3.4, z - 20), (-3.4, z - 20)], .8)} - {R(3, 5, 0, z - 15.6, 1)}", ec=.2)
    k.body('STOP', 'metal').add('f', -1.4, 1.4, [R(9, 3.6, 0, -q + 4, .8), R(3.6, 3, -4, q - 4, .6), R(3.6, 3, 4, q - 4, .6)], ec=.3)
    k.body('ACC', 'blue').add('f', 1.1, d * .5, R(5, 15, 0, z - 25.4, 1.6), ec=.2)
    return k


zipper('KIT_zipper_box', 30, 300, 3.4)
k = zipper('KIT_zipper_box@zip-water', 32, 400, 4, False, 2400)
k.body('LIP', 'rubber').add('f', .3, 1.2, [B(-6.6, -.25, -196, 196, .4), B(.25, 6.6, -196, 196, .4)], ec=.4).add('f', -1.6, -.3, B(-2.6, 2.6, -192, 192, .6))
k = Kit('KIT_zipper_box@zip-magnet', 30, 200, 8, 3400, z=(-40, 40))
k.body('', 'cloth').add('f', -.5, .5, [B(-15, -1.4, -86, 100, .6), B(1.4, 15, -86, 100, .6)])
k.body('TEETH', 'paper').add('f', -1.4, 1.4, [rep(R(4, 1.6), [(-1.4, -78 + 3.2 * i) for i in range(54)]), rep(R(4, 1.6), [(1.4, -76.4 + 3.2 * i) for i in range(54)])])
k.body('BASE', 'dark').add('f', -4, 3, R(26, 24, 0, -88, 6), e=1.6, s=1.6)
k.body('MAGNET', 'metal').cyl('f', 14, 2.6, 3.5, (0, -88), ec=.3)
k.body('SLIDER', 'dark').add('f', -3.2, 3.2, R(17, 20, 0, -62, 4), ec=.8, sc=.8)
k.body('ACC', 'blue').add('f', 2.8, 4, R(9, 30, 0, -45, 3.4), ec=.6).add('f', 3.3, 3.8, f"{C(20, 0, -88)} - {C(17, 0, -88)}")

# ---- 仕切り ----
k = Kit('KIT_divider_box', 200, 80, 200, 2200, x=(10, 60), y=(10, 60), z=(-30, 30))
k.body('').add('z', -40, 39, [R(196, 3), R(3, 196)], ec=.6)
k.body('EDGE', 'gray').add('z', 37.6, 40, [R(196, 4.6, r=2), R(4.6, 196, r=2)], ec=.8)
k.body('CLIP', 'rubber').add('z', -40, 40, [R(9, 12, s * 95.5, 0, 2) for s in (-1, 1)] + [R(12, 9, 0, s * 95.5, 2) for s in (-1, 1)], ec=1, sc=1)
k.body('HUB', 'metal').cyl('z', 12, -39.6, 39.8, ec=1, sc=1)
k.body('ACC', 'blue').add('z', 39.4, 40, C(7))
k = Kit('KIT_divider_box@dvd-6', 300, 60, 220, 3200, x=(-150, 150), y=(-110, 110), z=(-20, 20))
pk = [R(92, 101, x, y, 5) for x in (-97.5, 0, 97.5) for y in (-53, 53)]
k.body('').add('z', -30, 29, R(300, 220, r=9), s=1).sub('z', -27, 30, pk)
k.body('EDGE', 'gray').add('z', 28.8, 30, [R(296, 2, 0, s * 108) for s in (-1, 0, 1)] + [R(2, 214, x, 0) for x in (-147.4, -48.8, 48.8, 147.4)])
k.body('PAD', 'cloth').add('z', -27.1, -26.2, [R(88, 97, x, y, 4) for x in (-97.5, 0, 97.5) for y in (-53, 53)])
k.body('ACC', 'blue').add('f', 109.8, 110.6, R(120, 4, 0, 18, 1.6))
k = Kit('KIT_divider_box@dvd-12', 200, 45, 150, 4400, x=(-100, 100), y=(-75, 75), z=(-10, 14))
G = [(x, y) for x in (-72.6, -24.2, 24.2, 72.6) for y in (-47.4, 0, 47.4)]
k.body('').add('z', -22.5, 20, R(200, 150, r=7), s=1).sub('z', -19, 21, rep(R(45, 44, r=6), G))
k.body('LIDF', 'clear').add('z', 20, 22.4, R(197, 147, r=6), ec=.6)
k.body('HINGE', 'gray').cyl('x', 4.6, -70, -40, (73, 19.6)).cyl('x', 4.6, 40, 70, (73, 19.6))
k.body('LATCH', 'gray').add('f', 74, 75.6, [R(20, 15, -50, 14, 2), R(20, 15, 50, 14, 2)], ec=.4)
k.body('ACC', 'blue').add('f', 74.6, 75.4, R(50, 3, 0, 10, 1.2))

# ---- 薬ケース ----
k = Kit('KIT_pill_case_box', 180, 25, 45, 4200)
XS = [-75.6 + 25.2 * i for i in range(7)]
k.body('').add('z', -12.5, 6, R(180, 45, r=6), s=2).sub('z', -9, 7, rep(R(21.6, 33, 0, 0, 5), [(x, -1) for x in XS]))
k.body('LIDS', 'clear').add('z', 6, 10.6, rep(R(23.4, 38.6, 0, 0, 3), [(x, -1) for x in XS]), e=1)
k.body('TAB', 'blue').add('z', 6.4, 9, rep(R(12, 4, 0, 0, 1.4), [(x, -20.6) for x in XS]), ec=.5)
k.body('HINGE', 'white').cyl('x', 5, -88, 88, (19.4, 8.6))
k.body('PRINT', 'dark', flat='z').add('z', 10.5, 10.9, [kan(c, x, 1, 12, .85) for c, x in zip(WEEK, XS)])
k.body('PILL', 'orange').add('z', -9.1, -5.4, [C(7.4, XS[0] - 3, 4), C(7.4, XS[2] + 3, 2), C(7.4, XS[5] - 2, -5)], ec=1).add('z', -9.1, -4.6, [S((XS[1] - 3, 2), (XS[1] + 4, 5), 6), S((XS[4] - 4, -4), (XS[4] + 3, -2), 6)], ec=1.6)
k.body('PILL2', 'paper').add('z', -9.1, -5.6, [C(8, XS[0] + 4, -6), C(8, XS[3], 4), C(8, XS[6] + 1, -2)], ec=1)

k = Kit('KIT_pill_case_box@pil-28', 210, 40, 130, 4800)
XS = [-86.4 + 28.8 * i for i in range(7)]
YS = [36 - 27.6 * i for i in range(4)]
k.body('').add('z', -20, 12, R(210, 130, r=8), s=3).sub('z', -15, 13, rep(R(25.4, 24.4, 0, 0, 4), [(x, y) for x in XS for y in YS]))
k.body('LIDS', 'clear').add('z', 12, 16.4, rep(R(27, 26, 0, 0, 2.6), [(x, y) for x in XS for y in YS]), ec=.9)
k.body('HEAD', 'paper').add('z', 11.8, 16, R(204, 11, 0, 57.6, 3), ec=.8)
k.body('PRINT', 'dark', flat='z').add('z', 15.9, 16.3, [kan(c, x, 57.6, 7.6, .85) for c, x in zip(WEEK, XS)])
k.body('ACC', 'blue').add('z', 16.2, 17, [R(9, 2, x, y - 10, .9) for x in XS for y in YS])
k.body('SUN', 'orange').add('z', 16.2, 17, [f"{C(6, -86.4, 38)}", f"{C(6, -86.4, 10.4)} & {R(10, 3.6, -86.4, 12.2)}"])
k.body('PILL', 'orange').add('z', -15.1, -11, [C(8, XS[i % 7] + 3, YS[i % 4] - 2) for i in (0, 5, 6, 11, 16, 25)], ec=1)
k.body('PILL2', 'paper').add('z', -15.1, -11, [C(8.6, XS[i % 7] - 4, YS[i % 4] + 3) for i in (1, 3, 9, 14, 18, 24)], ec=1)
k.body('SCREEN', 'screen').add('f', 64.2, 65, R(44, 13, 0, -3, 2))

k = Kit('KIT_pill_case_box@pil-round', 190, 45, 190, 4800)
A = [360 / 14 * i + 90 for i in range(14)]
wedge = lambda a, r0, r1, g: P([(r0 * math.cos(math.radians(a - g * 1.3)), r0 * math.sin(math.radians(a - g * 1.3))), (r1 * math.cos(math.radians(a - g)), r1 * math.sin(math.radians(a - g))), (r1 * 1.03 * math.cos(math.radians(a)), r1 * 1.03 * math.sin(math.radians(a))), (r1 * math.cos(math.radians(a + g)), r1 * math.sin(math.radians(a + g))), (r0 * math.cos(math.radians(a + g * 1.3)), r0 * math.sin(math.radians(a + g * 1.3)))])
k.body('', q=.6).rev('z', [(0, -22.5), (92, -22.5), (95, -19), (95, 6), (92, 9), (0, 9)], r=[0, 3, 3, 2, 2, 0]).sub('z', -16, 10, [wedge(a, 40, 83, 9.6) for a in A])
k.body('COVER', 'clear', q=.6).add('z', 9, 13, f"{C(180)} - {C(60)} - {wedge(90, 38, 85, 10.6)}", ec=1)
k.body('DIAL', 'gray', q=.6).rev('z', [(0, 8.8), (31, 8.8), (31, 14), (24, 17), (22, 22), (0, 22.5)], r=[0, 0, 2, 5, 3, 0])
k.body('RIB', 'gray').add('z', 16, 21, spin(R(2, 3, 23, 0, .8), 24))
pr = k.body('PRINT', 'dark', flat='z')
for i, a in enumerate(A):
    if i:
        pr.add('z', 12.9, 13.3, kan(WEEK[(14 - i) % 14 % 7], 73 * math.cos(math.radians(a)), 73 * math.sin(math.radians(a)), 8, .85))
k.body('ACC', 'blue', q=.6).add('z', 12.8, 13.8, f"{wedge(90, 35, 88, 12.4)} - {wedge(90, 38.4, 84.6, 10.4)}", ec=.3)
k.body('PILL', 'orange').add('z', -16.1, -12, [C(7.6, 52 * math.cos(math.radians(a)), 52 * math.sin(math.radians(a))) for a in A[::2]], ec=1)
k.body('PILL2', 'paper').add('z', -16.1, -12, [C(8, 68 * math.cos(math.radians(a + 4)), 68 * math.sin(math.radians(a + 4))) for a in A[::3]], ec=1)

# ---- 暗証番号の錠 ----
KEYS = [str(i) for i in range(1, 10)] + ['C', '0', 'E']


def keys(kit, x0, z0, sx, sz, d, y, h, ring=True):
    ps = [(x0 + (i % 3 - 1) * sx, z0 - (i // 3) * sz) for i in range(12)]
    kit.body('KEY', 'paper').add('f', y - .4, y + 1.6, rep(C(d) if ring else R(d * 1.06, d * .8, r=d * .18), ps), e=.5)
    kit.body('PRINT', 'dark', flat='f').add('f', y + 1.5, y + 1.75, [T(c, d * .46, a, b - d * .23) for c, (a, b) in zip(KEYS, ps)])
    return ps


k = Kit('KIT_code_lock_box', 70, 130, 28, 4600)
k.body('').add('f', -14, 6, R(70, 130, r=10), e=3)
k.body('FACE', 'dark').add('f', 5.8, 7, R(58, 82, 0, 17, 7), ec=.5)
keys(k, 0, 45, 17.5, 18, 13.4, 6.8, 1.6)
k.body('KNOB', 'metal').cyl('f', 26, 5.8, 9, (0, -42), ec=1).add('f', 8.8, 14, S((-10, -42), (10, -42), 9), ec=1.4)
k.body('LED', 'red').cyl('f', 3, 6.6, 7.6, (-6, 55.4), ec=.3)
k.body('ACC', 'blue').cyl('f', 3, 6.6, 7.6, (6, 55.4), ec=.3).add('f', 5.8, 6.5, R(40, 1.8, 0, -61, .8))
k.body('BOLT', 'metal').add('f', -13, -1, R(8, 22, 31, -42, 1))

k = Kit('KIT_code_lock_box@clk-dial', 50, 80, 20, 3600)
k.body('').add('f', -10, 10, R(50, 48, 0, -16, 7), e=2.4, s=2.4).sub('f', 5, 11, R(35, 14, 0, -16, 2))
k.body('SHACKLE', 'metal', q=.8).tube([(-16, 0, 5), (-16, 0, 36), (16, 0, 36), (16, 0, 5)], 7.4, bend=15)
k.body('COLLAR', 'metal').add('z', 7.4, 9.6, rep(f"({C(11)} - {C(7.4)})", [(-16, 0), (16, 0)]), ec=.4)
d = k.body('DIAL', 'dark', q=.8)
for x in (-11.4, 0, 11.4):
    d.cyl('x', 17, x - 4.8, x + 4.8, (0, -16), ec=.8, sc=.8)
k.body('DIGIT', 'paper', flat='f').add('f', 8.4, 8.62, [T(c, 5, x, -18.5) for c, x in zip('385', (-11.4, 0, 11.4))])
k.body('MARK', 'red').add('f', 9.8, 10.3, [P([(-22.6, -13.4), (-19.4, -16), (-22.6, -18.6)])])
k.body('ACC', 'blue').add('f', 9.8, 10.4, R(26, 2.4, 0, -31, 1))

k = Kit('KIT_code_lock_box@clk-6', 75, 160, 32, 4800, own=False)
k.body('').add('f', -16, 4, R(75, 160, r=14), e=4)
k.body('FACE', 'screen').add('f', 3.8, 5.4, R(63, 96, 0, 22, 8), ec=.5)
ps = [((i % 3 - 1) * 18.4, 44 - (i // 3) * 18.6) for i in range(12)]
k.body('PRINT', 'light', flat='f').add('f', 5.3, 5.55, [T(c, 7.4, a, b - 3.7) for c, (a, b) in zip(KEYS, ps)] + [R(3.6, .9, -11 + 4.4 * i, 60) for i in range(6)])
k.body('HANDLE', 'metal').cyl('f', 40, 3.8, 8, (0, -50), ec=1.6).add('f', 7.6, 16, S((0, -50), (27, -50), 14, 11), e=3)
k.body('KEYHOLE', 'dark').add('f', 3.8, 4.6, [C(5, -27, -50), R(2.2, 7, -27, -53.4, .5)])
k.body('ACC', 'blue').add('f', 3.8, 5.8, f"{R(66, 99, 0, 22, 9.4)} - {R(63.4, 96.4, 0, 22, 8.2)}", ec=.4)
k.body('BOLT', 'metal').add('f', -14, -2, R(9, 26, 33.5, -50, 1.4))


# ---- かご ----
def wire_basket(key, w, h, d, wx, wz, wire, tris, handle=False, **kw):
    """針金のかご。"""
    k = Kit(key, w, h, d, tris, **kw)
    b = k.body('', 'metal', q=2.6)
    X, Y, Z = w / 2 - 3, d / 2 - 3, h / 2
    nx, ny = max(2, round(2 * X / wx)), max(2, round(2 * Y / wx))
    xs = [-X + 2 * X * i / nx for i in range(1, nx)]
    ys = [-Y + 2 * Y * i / ny for i in range(1, ny)]
    b.add('z', -Z + 2, Z - 4, rep(C(wire), [(x, s * Y) for x in xs for s in (-1, 1)] + [(s * X, y) for y in ys for s in (-1, 1)]))
    fl = k.body('', 'metal', sub='floor', q=2.6)
    fl.add('x', -X, X, rep(C(wire), [(y, -Z + wire / 2 + 1) for y in ys]))
    fl2 = k.body('', 'metal', sub='floor2', q=2.6)
    fl2.add('f', -Y, Y, rep(C(wire), [(x, -Z + wire * 1.5 + 1) for x in xs]))
    rg = k.body('RING', 'metal', q=2)
    nz = max(1, round((h - 12) / wz))
    for i in range(1, nz):
        z = -Z + 4 + (h - 12) * i / nz
        rg.add('z', z - wire * .5, z + wire * .5, f"{R(2 * X + wire * 2.4, 2 * Y + wire * 2.4, r=12)} - {R(2 * X + wire * .8, 2 * Y + wire * .8, r=11)}")
    t = wire * 2
    k.body('RIM', 'metal').add('z', Z - t - 1, Z, f"{R(w, d, r=15)} - {R(w - 2 * t, d - 2 * t, r=13)}", ec=t * .3, sc=t * .3).add('z', -Z + .4, -Z + .4 + t, f"{R(2 * X + t, 2 * Y + t, r=13)} - {R(2 * X - t, 2 * Y - t, r=12)}", ec=t * .3, sc=t * .3)
    return k


k = wire_basket('KIT_basket_box', 350, 180, 260, 32, 34, 3, 4200, z=(-40, 40))
k.body('GRIP', 'rubber').cyl('f', 11, -45, 45, (-170, 82), ec=2, sc=2).cyl('f', 11, -45, 45, (170, 82), ec=2, sc=2)
k.body('ACC', 'blue').add('f', 126.6, 129.6, R(70, 26, 0, 40, 4), ec=.8)
k = wire_basket('KIT_basket_box@bsk-bike', 400, 260, 300, 40, 50, 3.6, 4400, z=(-60, 60))
k.body('MOUNT', 'dark').add('f', -150, -144, [R(26, 150, -50, -20, 6), R(26, 150, 50, -20, 6)], ec=1).add('f', -149, -143, R(140, 20, 0, -40, 6), ec=1)
k.body('REFLECT', 'red').add('f', 146, 149.6, R(60, 30, 0, 20, 5), ec=1)
k.body('ACC', 'blue').add('f', 149.2, 150, R(44, 4, 0, 20, 1.6))

k = Kit('KIT_basket_box@bsk-small', 220, 120, 150, 3800)
b = k.body('').add('z', -60, 34, R(196, 126, r=16), draft=-5, s=3).sub('z', -57, 35, R(190, 120, r=14), draft=0)
b.sub('f', -90, 90, rep(S((0, -9), (0, 9), 6), [(-75 + 15 * i, z) for i in range(11) for z in (-32, 4)])).sub('x', -120, 120, rep(S((0, -9), (0, 9), 6), [(-37.5 + 15 * i, z) for i in range(6) for z in (-32, 4)]))
k.body('RIM', 'white').add('z', 30, 36, f"{R(220, 150, r=22)} - {R(188, 118, r=14)}", ec=1.6, sc=1.6)
k.body('HANDLE', 'gray', q=.9).tube([(-104, 0, 32), (-104, 0, 55), (104, 0, 55), (104, 0, 32)], 8, bend=20)
k.body('GRIP', 'rubber').cyl('x', 12, -34, 34, (0, 54), ec=2, sc=2)
k.body('PIVOT', 'metal').cyl('x', 9, -110, -99, (0, 33), sc=1).cyl('x', 9, 99, 110, (0, 33), ec=1)
k.body('ACC', 'blue').add('z', 35.8, 36.5, f"{R(207, 137, r=18)} - {R(203, 133, r=16)}")

# ---- IC タグ ----
k = Kit('KIT_ic_tag_box', 86, 2, 54, 2200)
k.body('').add('z', -.6, .5, R(86, 54, r=3.2), ec=.2, sc=.2)
k.body('ANT', 'copper').add('z', .4, .66, [f"({R(78 - 5 * i, 46 - 5 * i, r=3)} - {R(76.4 - 5 * i, 44.4 - 5 * i, r=2.4)})" for i in range(4)])
k.body('CHIP', 'brass').add('z', .4, .9, R(12.4, 11, -22, 1, 2), ec=.15).sub('z', .75, 1, [R(12.4, .5, -22, 3.6), R(12.4, .5, -22, -1.6), R(.5, 11, -22, 1)])
k.body('ACC', 'blue').add('z', .4, .86, [ST([(14 + r * math.cos(math.radians(a)), 1 + r * math.sin(math.radians(a))) for a in range(-50, 51, 20)], 1.8) for r in (5, 10, 15)] + [C(3.4, 12, 1)])
k = Kit('KIT_ic_tag_box@ict-coin', 25, 3, 25, 2000)
k.body('', q=.6).rev('z', [(0, -1.4), (12, -1.4), (12.5, -.8), (12.5, .6), (11.6, 1.2), (0, 1.2)], r=[0, .3, .3, .5, .5, 0])
k.body('ANT', 'copper', q=.8).add('z', 1.1, 1.36, [f"({C(20 - 3 * i)} - {C(18.8 - 3 * i)})" for i in range(3)])
k.body('CHIP', 'dark').add('z', 1.1, 1.5, R(3, 3, r=.3))
k.body('ACC', 'blue', q=.6).add('z', 1.1, 1.45, f"{C(23)} - {C(21.6)}")
k.body('TAPE', 'red').cyl('z', 23, -1.5, -1.3)
k = Kit('KIT_ic_tag_box@ict-uhf', 95, 2, 25, 1800)
k.body('').add('z', -.6, .2, R(95, 25, r=1.6))
mz = [(8, 0)]
for i in range(7):
    x = 12 + 4.6 * i
    mz += [(x, 8 if i % 2 else -8), (x + 4.6, 8 if i % 2 else -8)]
k.body('ANT', 'copper').add('z', .1, .4, [ST(mz, 1.4), ST([(-x, y) for x, y in mz], 1.4), f"{R(20, 11, r=2)} - {R(17, 8, r=1)}"])
k.body('CHIP', 'dark').add('z', .1, .8, R(2.6, 2.2, 0, -4.8, .3))
k.body('ACC', 'blue').add('z', .1, .5, [R(1.6, 20, -45.6, 0, .6), R(1.6, 20, 45.6, 0, .6)])
k.body('LINER', 'yellow').add('z', -.95, -.55, R(95, 25, r=1.6))

# ---- 滑り止め ----
k = Kit('KIT_anti_slip_sheet_box', 400, 4, 300, 4600)
hole = [(x, y) for x in (-150, -90, -30, 30, 90, 150) for y in (-100, -33, 33, 100)]
bump = [(-180 + 20 * i, -130 + 20 * j) for i in range(19) for j in range(14)]
bump = [p for p in bump if min(math.dist(p, q) for q in hole) > 11.5]
k.body('', q=1.2).add('z', -1, .4, f"{R(400, 300, r=26)} - {rep(C(13), hole)}", ec=.4)
k.body('BUMP', 'paper', q=2).add('z', .3, 1.9, rep(NG(6, 8), bump), ec=.4)
k.body('CUP', 'gray', q=2).add('z', -2, -.9, rep(NG(8, 14), [(-160 + 40 * i, -120 + 40 * j) for i in range(9) for j in range(7)]))
k.body('ACC', 'blue').add('z', .3, .9, f"{R(384, 284, r=20)} - {R(379, 279, r=18)}")
k = Kit('KIT_anti_slip_sheet_box@asl-tape', 600, 2, 50, 1800, x=(-200, 200))
k.body('', 'rubber').add('z', -.9, .6, R(600, 50, r=5))
k.body('GRIT', 'rubber').add('z', .5, 1, rep(P([(-6, -17), (-2, -17), (6, 17), (2, 17)]), [(-280 + 14 * i, 0) for i in range(41)]))
k.body('EDGE', 'yellow').add('z', .5, .9, [R(586, 3, 0, 21.4, 1.4), R(586, 3, 0, -21.4, 1.4)])
k.body('ACC', 'blue').add('z', .5, .95, [R(3, 32, -292, 0, 1.2), R(3, 32, 292, 0, 1.2)])
k = Kit('KIT_anti_slip_sheet_box@asl-net', 300, 2, 450, 4600)
k.body('').add('z', -1, .7, f"{R(300, 450, r=3)} - {rep(R(16, 16), [(-137.5 + 25 * i / 1.0 * .99, -211.8 + 23.5 * j) for i in range(12) for j in range(19)])}")
k.body('KNOT', 'paper').add('z', .5, 1, rep(NG(6, 5), [(-125 + 24.75 * i, -200 + 23.5 * j) for i in range(11) for j in range(18)]))
k.body('ACC', 'blue').add('z', .6, .95, [R(292, 3, 0, 222, 1), R(292, 3, 0, -222, 1)])


# ---- 手すり ----
def flange(k, x, z, y_wall, y_bar, d_bar, d=78, sub=''):
    """壁の座と、棒まで伸びる首。"""
    m = -y_wall
    k.body('FLANGE', 'white', sub=sub).rev('f', [(0, m), (d / 2, m), (d / 2, m + 4), (d / 2 - 6, m + 8), (15, m + 10), (12, -y_bar), (0, -y_bar)], at=(x, z), r=[0, .5, 2, 4, 6, 0, 0])
    k.body('SCREW', 'metal', sub=sub).screws('f', m + 6.6, [(x + a, z + b) for a, b in ringp(3, d * .72, 90)], 8)


k = Kit('KIT_handrail_box', 600, 90, 70, 4200, x=(-180, 180))
k.body('', q=.8).cyl('x', 34, -300 + 12, 300 - 12, (-18, 0))
k.body('RIB', 'rubber').add('x', -190, 190, [mv(tn(R(3, 5, 0, 17.2, 1.2), a), -18, 0) for a in range(0, 360, 30)])
k.body('CAP', 'gray').rev('x', [(0, -300), (14, -300), (18, -295), (18, -284), (0, -284)], at=(-18, 0), r=[0, 5, 4, 1, 0]).rev('x', [(0, 284), (18, 284), (18, 295), (14, 300), (0, 300)], at=(-18, 0), r=[0, 1, 4, 5, 0])
flange(k, -240, 0, 35, -18, 34, 88, 'a')
flange(k, 240, 0, 35, -18, 34, 88, 'b')
k.body('ACC', 'blue').rev('x', [(16.6, -205), (18.4, -205), (18.4, -199), (16.6, -199)], at=(-18, 0)).rev('x', [(16.6, 199), (18.4, 199), (18.4, 205), (16.6, 205)], at=(-18, 0))

k = Kit('KIT_handrail_box@hrl-l', 600, 600, 80, 4600)
k.body('', q=.8).tube([(-260, -22, 262), (-260, -22, -260), (262, -22, -260)], 34, bend=70)
k.body('RIB', 'rubber').add('z', -110, 170, [mv(tn(R(5, 3, 17.2, 0, 1.2), a), -260, -22) for a in range(0, 360, 30)]).add('x', -110, 170, [mv(tn(R(3, 5, 0, 17.2, 1.2), a), -22, -260) for a in range(0, 360, 30)])
k.body('CAP', 'gray').rev('z', [(0, 260), (18, 260), (18, 272), (13, 278), (0, 278)], at=(-260, -22), r=[0, 1, 4, 4, 0]).rev('x', [(0, 260), (18, 260), (18, 272), (13, 278), (0, 278)], at=(-22, -260), r=[0, 1, 4, 4, 0])
flange(k, -260, 220, 40, -22, 34, 80, 'a')
flange(k, 220, -260, 40, -22, 34, 80, 'c')
flange(k, -180, -260, 40, -22, 34, 80, 'd')
k.body('ACC', 'blue').rev('z', [(16.6, 176), (18.4, 176), (18.4, 182), (16.6, 182)], at=(-260, -22)).rev('x', [(16.6, 176), (18.4, 176), (18.4, 182), (16.6, 182)], at=(-22, -260))

k = Kit('KIT_handrail_box@hrl-stand', 650, 800, 550, 4600)
k.body('', 'metal', q=.8).tube([(-250, 0, -376), (-250, 0, 380), (250, 0, 380), (250, 0, -376)], 38, bend=90).cyl('x', 28, -250, 250, (0, 60))
k.body('PLATE', 'dark').add('z', -400, -382, R(650, 550, r=44), ec=6, sc=1)
k.body('MAT', 'rubber').add('z', -382.4, -379.4, [R(560, 14, 0, -230 + 38 * i, 5) for i in range(13) if abs(-230 + 38 * i) > 30])
k.body('SOCKET', 'metal').rev('z', [(0, -383), (46, -383), (46, -376), (27, -366), (27, -330), (0, -330)], at=(-250, 0), r=[0, 1, 3, 6, 2, 0]).rev('z', [(0, -383), (46, -383), (46, -376), (27, -366), (27, -330), (0, -330)], at=(250, 0), r=[0, 1, 3, 6, 2, 0])
k.body('GRIP', 'rubber', q=.8).cyl('x', 45, -150, 150, (0, 380), ec=5, sc=5).add('x', -140, 140, [mv(tn(R(3, 6, 0, 22.4, 1.4), a), 0, 380) for a in range(0, 360, 30)])
k.body('ACC', 'blue').add('x', -158, -151, f"{C(43, 0, 380)}", sc=1).add('x', 151, 158, f"{C(43, 0, 380)}", ec=1)
k.body('KNOB', 'dark').rev('x', [(0, 268), (10, 268), (16, 276), (16, 286), (0, 288)], at=(0, 0), r=[0, 1, 3, 3, 0])

# ---- 柵 ----
k = Kit('KIT_fence_box', 800, 750, 40, 4400)
k.body('').add('f', -12, 12, f"{R(796, 740, 0, 4, 18)} - {B(-372, -212, -340, 344, 6)} - {B(-186, 372, -340, 344, 6)}", ec=4, sc=4)
k.body('BAR', 'white', q=1.4).add('z', -346, 350, rep(C(16), [(-332 + 40 * i, 0) for i in range(3)] + [(-140 + 51.5 * i, 0) for i in range(10)]))
k.body('SEAM', 'dark').add('f', -12.4, 12.4, B(-201.4, -196.8, -350, 372))
k.body('LATCH', 'dark').add('f', -18, 18, R(74, 46, -199, 352, 10), e=5, s=5)
k.body('BUTTON', 'orange').add('f', 17.4, 19.6, S((-210, 352), (-188, 352), 15), ec=1)
k.body('FOOT', 'rubber').add('x', -400, -396, [C(38, 0, 300), C(38, 0, -330)], sc=1).add('x', 396, 400, [C(38, 0, 300), C(38, 0, -330)], ec=1)
k.body('HINGE', 'metal').cyl('z', 16, -330, -280, (372 + 8, -14)).cyl('z', 16, 280, 330, (380, -14))
k.body('ACC', 'blue').add('f', 11.8, 13, R(300, 7, 93, 358, 3))

k = Kit('KIT_fence_box@fnc-pet', 600, 600, 20, 3000)
k.body('', 'metal').add('f', -7, 7, f"{R(598, 596, 0, 2, 14)} - {R(570, 568, 0, 2, 5)}", ec=3, sc=3)
k.body('WIRE', 'metal', q=2.4).add('z', -284, 288, rep(C(4.4), [(-256 + 32 * i, 0) for i in range(17)]))
k.body('WIREH', 'metal', q=2.4).add('x', -287, 287, rep(C(4.4), [(4.2, -160), (4.2, 0), (4.2, 160)]))
k.body('JOINT', 'dark').add('f', -10, 10, rep(R(22, 40, r=5), [(-289, 200), (289, 200), (-289, -200), (289, -200)]), ec=2, sc=2)
k.body('FOOT', 'rubber').add('f', -9, 9, [R(60, 14, -220, -293, 5), R(60, 14, 220, -293, 5)], ec=1, sc=1)
k.body('ACC', 'blue').add('f', 6.8, 7.8, R(120, 5, 0, 293, 2))

k = Kit('KIT_fence_box@fnc-bed', 950, 500, 60, 4400)
k.body('', 'metal', q=.8).tube([(-440, 0, -236), (-440, 0, 232), (440, 0, 232), (440, 0, -236)], 30, bend=80).cyl('x', 24, -440, 440, (0, -40))
k.body('CLOTH', 'cloth').add('f', -3, 3, R(790, 232, 0, 94, 16), ec=1, sc=1).add('f', -17, 17, B(-370, 370, 214, 250, 15), e=8, s=8)
k.body('STITCH', 'paper').add('f', 2.8, 3.5, f"{R(760, 178, 0, 88, 12)} - {R(757, 175, 0, 88, 11)}")
k.body('LEG', 'metal').add('f', -30, 30, [R(26, 26, -440, -236, 6), R(26, 26, 440, -236, 6)], ec=4, sc=4)
k.body('JOINT', 'dark').add('f', -17, 17, [R(44, 60, -440, -40, 10), R(44, 60, 440, -40, 10)], e=5, s=5)
k.body('KNOB', 'orange').cyl('f', 20, 16.6, 21, (-440, -40), ec=2).cyl('f', 20, 16.6, 21, (440, -40), ec=2)
k.body('ACC', 'blue').add('f', 2.8, 4, R(160, 9, 0, 30, 4))

# ---- 安全ベルト ----
k = Kit('KIT_safety_belt_box', 500, 50, 12, 3400, x=(60, 180))
k.body('', 'cloth').add('f', -1.6, 1.6, [B(-250, -34, -23, 23, 2), B(34, 250, -23, 23, 2)], ec=.5, sc=.5).add('f', -4.6, -1.4, [B(-150, -34, -23, 23, 2)], sc=.5)
k.body('STITCH', 'paper').add('f', 1.4, 1.8, rep(R(7, .9), [(s * (60 + 13 * i), z) for s in (-1, 1) for i in range(14) for z in (-19.6, 19.6)]))
k.body('LOOP', 'dark').add('f', -5.4, 3.2, f"{R(12, 50, -140, 0, 2)}", ec=.8, sc=.8)
k.body('BUCKLE', 'metal').add('f', -2, 5, f"{R(74, 50, 0, 0, 7)} - {R(9, 40, -28, 0, 2)} - {R(9, 40, 28, 0, 2)}", e=1.4, s=1)
k.body('BUTTON', 'red').add('f', 4.8, 6, R(26, 20, 0, 0, 4), ec=.6)
k.body('BAR', 'metal').cyl('z', 4, -22, 22, (-31, 0)).cyl('z', 4, -22, 22, (31, 0))
k.body('ACC', 'blue').add('f', 1.4, 2, [B(180, 222, -4, 4, 2), B(-222, -180, -4, 4, 2)])

k = Kit('KIT_safety_belt_box@sbt-harness', 400, 600, 30, 4800)
sx = lambda z: 78 + (z - 40) * .06
k.body('', 'cloth').add('f', -4, 0, [P([(s * 60, 296), (s * 108, 296), (s * 104, 120), (s * 88, -150), (s * 44, -150), (s * 58, 120)], [3, 3, 40, 3, 3, 40]) for s in (-1, 1)], ec=1, sc=1)
k.body('WAIST', 'cloth').add('f', -9, -4, R(400, 52, 0, -150, 6), ec=1, sc=1)
k.body('PAD', 'rubber').add('f', -.4, 7, [P([(s * 62, 270), (s * 106, 270), (s * 101, 120), (s * 96, 60), (s * 54, 60), (s * 57, 120)], [10, 10, 30, 8, 8, 30]) for s in (-1, 1)], e=2.4)
k.body('PADW', 'rubber').add('f', -4.4, 1.6, [R(100, 60, s * 142, -150, 12) for s in (-1, 1)], e=2)
k.body('CROTCH', 'cloth').add('f', -9, -5, R(44, 146, 0, -226, 4), ec=1, sc=1)
k.body('CHEST', 'cloth').add('f', 2, 5, R(130, 26, 0, 30, 2), ec=.6, sc=.6)
k.body('CLIP', 'dark').add('f', 4.4, 10, R(46, 32, 0, 30, 6), e=2).add('f', -.6, 6, [R(52, 16, s * 71, -20, 3) for s in (-1, 1)], ec=1)
k.body('BUCKLE', 'metal').rev('f', [(0, -5), (34, -5), (34, 6), (29, 11), (0, 11)], at=(0, -150), r=[0, 1, 3, 4, 0])
k.body('BUTTON', 'red').rev('f', [(0, 10), (18, 10), (18, 14), (14, 15), (0, 15)], at=(0, -150), r=[0, 0, 1.6, 1.4, 0])
k.body('TONGUE', 'metal').add('f', -4, 2, [R(24, 34, s * 42, -150, 3) for s in (-1, 1)] + [R(30, 22, 0, -188, 3)], ec=.8)
k.body('STITCH', 'paper').add('f', 6.8, 7.4, [ST([(s * 68, 262), (s * 63, 120), (s * 60, 68)], 1.2) for s in (-1, 1)] + [ST([(s * 100, 262), (s * 95, 120), (s * 90, 68)], 1.2) for s in (-1, 1)])
k.body('ACC', 'blue').add('f', 6.8, 7.8, [R(26, 5, s * 83, 240, 2) for s in (-1, 1)] + [R(26, 5, s * 82, 228, 2) for s in (-1, 1)])

k = Kit('KIT_safety_belt_box@sbt-child', 300, 350, 25, 3800)
k.body('', 'cloth').add('f', -10, 2, P([(-60, 60), (60, 60), (76, -20), (150, -48), (150, -86), (60, -100), (-60, -100), (-150, -86), (-150, -48), (-76, -20)], [18, 18, 30, 6, 6, 20, 20, 6, 6, 30]), e=4, s=3)
k.body('STRAP', 'cloth').add('f', -5, -2, [P([(s * 28, 40), (s * 58, 40), (s * 74, 175), (s * 44, 175)], 2) for s in (-1, 1)], ec=.6, sc=.6)
k.body('PAD', 'orange').add('f', -2.4, 4, [P([(s * 35, 82), (s * 64, 82), (s * 72, 154), (s * 43, 154)], 7) for s in (-1, 1)], e=2)
k.body('STITCH', 'paper').add('f', 1.8, 2.5, f"{R(112, 130, 0, -20, 14)} - {R(109, 127, 0, -20, 13)}")
k.body('BUCKLE', 'dark').add('f', 1.6, 9, R(54, 40, 0, -58, 8), e=3)
k.body('BUTTON', 'red').add('f', 8.6, 10.6, R(24, 18, 0, -58, 5), ec=.8)
k.body('CROTCH', 'cloth').add('f', -6, -2, R(40, 90, 0, -130, 5), ec=.8, sc=.8)
k.body('ACC', 'blue').add('f', 1.6, 3.2, [C(26, 0, 14)], ec=.8)
k.body('FACE', 'paper', flat='f').add('f', 3, 3.4, [C(3.4, -5, 17), C(3.4, 5, 17), ST([(-6, 11), (-3, 8.4), (3, 8.4), (6, 11)], 1.6)])

# ---- 音を吸う板 ----
k = Kit('KIT_sound_panel_box', 500, 500, 50, 3200)
teeth = lambda a, b, m: [(9, a)] + [p for i in range(m) for p in ((-25 + 4, a + (b - a) * (i + .32) / m), (-25, a + (b - a) * (i + .5) / m), (-25 + 4, a + (b - a) * (i + .68) / m), (5, a + (b - a) * (i + 1) / m))]
b = k.body('', 'foam').add('f', -25, -4, R(500, 500, r=3))
for (x0, x1), (z0, z1), hor in (((-249, 0), (0, 249), True), ((0, 249), (0, 249), False), ((-249, 0), (-249, 0), False), ((0, 249), (-249, 0), True)):
    m = 6
    pr = [(9, z0 if hor else x0)] + [p for i in range(m) for p in ((-21, (z0 if hor else x0) + 249 * (i + .34) / m), (-25, (z0 if hor else x0) + 249 * (i + .5) / m), (-21, (z0 if hor else x0) + 249 * (i + .66) / m), (0, (z0 if hor else x0) + 249 * (i + 1) / m))][:-1] + [(0, z1 if hor else x1), (9, z1 if hor else x1)]
    if hor:
        k.body('', 'foam', sub='h' + ('a' if x0 < 0 else 'b')).add('x', x0, x1, P(pr))
    else:
        k.body('', 'foam', sub='v' + ('a' if x0 < 0 else 'b')).add('z', z0, z1, P([(b_, a_) for a_, b_ in pr]))
k.body('ACC', 'blue').add('x', -250, -248.6, R(6, 120, 18, 190, 2)).add('x', 248.6, 250, R(6, 120, 18, -190, 2))

k = Kit('KIT_sound_panel_box@snd-heavy', 500, 1000, 4, 2200, z=(-300, 300))
k.body('', 'rubber').add('f', -1.6, 1, R(500, 1000, r=5), ec=.5)
k.body('EDGE', 'cloth').add('f', -1.9, 1.5, f"{R(500, 1000, r=5)} - {R(476, 976, r=3)}", ec=.4)
k.body('EYE', 'metal').add('f', -2, 2, rep(f"({C(26)} - {C(13)})", [(-200 + 100 * i, 472) for i in range(5)]), ec=.6, sc=.6)
k.body('DOT', 'gray').add('f', .9, 1.5, rep(R(40, 2.4), [(-160 + 80 * i, -400 + 80 * j) for i in range(5) for j in range(11)]))
k.body('ACC', 'blue').add('f', .9, 1.8, R(180, 9, 0, 424, 3))

k = Kit('KIT_sound_panel_box@snd-felt', 600, 600, 25, 1800, x=(-250, 250), z=(-250, 250))
k.body('', 'cloth').add('f', -12.5, 12, R(600, 600, r=3), ec=9).sub('f', 9.4, 13, [R(600, 2.6, 0, 100), R(600, 2.6, 0, -100), R(2.6, 600, -100, 0), R(2.6, 600, 100, 0)])
k.body('ACC', 'blue').add('f', 11.8, 12.5, R(150, 5, 200, -276, 2))
k.body('BACK', 'gray').add('f', -12.5, -11.5, R(560, 560, r=3))

# ---- 非常ベル ----
k = Kit('KIT_emergency_bell_cylinder', 150, 55, 150, 3400, own=True, u='xz')
k.body('', 'red', q=.5).rev('z', [(0, 20), (30, 20), (54, 13), (68, -2), (74, -13), (75.2, -13), (75.2, -16), (71, -16), (50, 8), (0, 14)], r=[0, 24, 24, 10, .3, .4, .4, .8, 20, 0])
k.body('BASE', 'dark', q=.8).rev('z', [(0, -27.5), (44, -27.5), (46, -25), (46, -13), (40, -8), (0, -8)], r=[0, 1.6, 2, 3, 3, 0])
k.body('NUT', 'metal').rev('z', [(0, 19), (11, 19), (11, 22), (0, 22)], r=[0, 0, .8, 0]).add('z', 21.6, 27.5, NG(6, 14), ec=1.4)
k.body('HAMMER', 'metal').cyl('x', 5, 40, 66, (0, -20)).rev('x', [(0, 64), (5, 64), (6.4, 67), (6.4, 71), (0, 72)], at=(0, -20), r=[0, 1, 2, 2, 0])
k.body('ACC', 'blue', q=.6).rev('z', [(43, -20), (46.8, -20), (46.8, -17), (43, -17)], r=.4)

k = Kit('KIT_emergency_bell_cylinder@ebl-siren', 85, 75, 85, 3600, own=True, u='xz')
k.body('', 'red', q=.6).rev('z', [(0, 37.5), (18, 37), (32, 28), (35, 14), (36, -12), (0, -12)], r=[0, 14, 16, 20, 0, 0])
k.body('RIB', 'red').add('z', -11, 16, spin(R(2.4, 4, 35.6, 0, 1), 30))
k.body('BASE', 'dark', q=.6).rev('z', [(0, -37.5), (42.5, -37.5), (42.5, -33), (39.6, -30), (39.6, -14), (37, -11.4), (0, -11.4)], r=[0, .8, 1.6, 2, 2, 1, 0])
k.body('SLOT', 'paper').add('f', 38.4, 39.9, R(30, 7, 0, -22, 2))
k.body('SCREW', 'metal').screws('f', 38.6, [(-22, -22), (22, -22)], 5)
k.body('ACC', 'blue', q=.6).rev('z', [(39, -29.6), (40.4, -29.6), (40.4, -27), (39, -27)], r=.3)

k = Kit('KIT_emergency_bell_cylinder@ebl-hand', 50, 60, 50, 3200, own=True, u='xz')
k.body('', 'yellow', q=.6).rev('z', [(0, 30), (12, 29), (21, 22), (24, 12), (24, 4), (0, 4)], r=[0, 8, 9, 6, 1, 0])
k.body('LOW', 'white', q=.6).rev('z', [(0, 3.2), (24, 3.2), (25, -2), (22, -13), (14, -17), (0, -17.4)], r=[0, 1, 6, 8, 6, 0])
k.body('GRILL', 'dark').add('z', 28.4, 30, [C(3)] + [C(2.6, *p) for p in ringp(6, 12)])
k.body('CORD', 'dark').cyl('z', 3, -22, -16.6)
k.body('RING', 'dark', q=1.4).add('f', -1.6, 1.6, f"{EL(20, 9, 0, -25.4)} - {EL(14, 4.4, 0, -25.4)}", ec=.5, sc=.5)
k.body('PIN', 'metal').add('z', -19.4, -16.4, R(9, 4, r=1), ec=.4)
k.body('ACC', 'blue', q=.6).rev('z', [(23, 3), (25, 3), (25, 4.4), (23, 4.4)], r=.3)
