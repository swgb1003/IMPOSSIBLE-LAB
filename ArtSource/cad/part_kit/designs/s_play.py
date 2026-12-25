# 楽しむ・遊ぶ・操作する部品（2026-12-25、部品 200 種類）
from pd import *

cs = lambda a: math.cos(math.radians(a))
sn = lambda a: math.sin(math.radians(a))


# ---- 弦（巻いた形） ----
def coil(key, d, h, wire, turns, mat, tris, own=True, wound=False):
    k = Kit(key, d, h, d, tris, own=own, u='xz')
    D = d - wire * 1.4
    k.body('', mat, q=1.3).helix(D, wire * 1.12, turns, wire, (0, 0, -wire * 1.12 * turns / 2))
    k.body('IN', mat, sub='', q=1.3).helix(D - wire * 3.4, wire * 1.12, max(1.2, turns - 1), wire, (0, 0, -wire * 1.12 * (turns - 1) / 2))
    k.body('BALL', 'brass').cyl('z', wire * 2.4 + 2.6, -h * .34, h * .34, (D / 2 - wire * 2 - 5, 0), ec=h * .1, sc=h * .1)
    m = D / 2 - wire * 1.7
    k.body('ACC', 'blue').add('z', -h / 2, h / 2, [mv(tn(R(wire * 4 + 5, 7, r=1), a), m * cs(a), m * sn(a)) for a in (90, 210, 330)], ec=h * .1, sc=h * .1)
    return k


coil('KIT_music_string_cylinder', 110, 8, 1.7, 3.2, 'paper', 4200)
coil('KIT_music_string_cylinder@str-steel', 90, 6, 1.2, 3.2, 'metal', 4200)
coil('KIT_music_string_cylinder@str-bass', 140, 14, 3.2, 3.2, 'copper', 4600)


# ---- 鍵盤 ----
def keybed(key, w, h, d, whites, tris, first=0, controls=False, big=False):
    """白鍵 whites 本。first は左端の音（0 = ド）。"""
    k = Kit(key, w, h, d, tris, x=None)
    t, bt = h / 2, -h / 2
    side = w * .02 if not big else w * .03
    back = d * (.36 if controls else .22)
    k.body('').add('z', bt, t - h * .42, R(w, d, r=5), sc=1).add('z', t - h * .5, t, [B(-w / 2, w / 2, d / 2 - back, d / 2, 4), B(-w / 2, -w / 2 + side, -d / 2, d / 2, 2), B(w / 2 - side, w / 2, -d / 2, d / 2, 2)], ec=1.2)
    x0, x1 = -w / 2 + side + .6, w / 2 - side - .6
    p = (x1 - x0) / whites
    y0, y1 = -d / 2 + 1, d / 2 - back - .8
    k.body('WHITE', 'paper').add('z', t - h * .44, t - h * .1, [R(p - .9, y1 - y0, x0 + p * (i + .5), (y0 + y1) / 2, 1.2) for i in range(whites)], ec=.7)
    bl = [i for i in range(whites - 1) if (i + first) % 7 in (0, 1, 3, 4, 5)]
    L = (y1 - y0) * .62
    k.body('BLACK', 'dark').add('z', t - h * .14, t + (h * .02 if not controls else 0), [R(p * .56, L, x0 + p * (i + 1), y1 - L / 2, .8) for i in bl], ec=1.2 if not big else 2)
    k.body('FELT', 'red').add('z', t - h * .3, t - h * .02, B(-w / 2 + side, w / 2 - side, y1, y1 + 1.4))
    yb = d / 2 - back / 2
    if controls:
        k.body('SCREEN', 'screen').add('z', t - .3, t + .5, R(w * .11, back * .5, 0, yb, 1.6), ec=.2)
        k.body('KNOB', 'dark').add('z', t - .3, t + h * .18, rep(C(back * .3), [(w * (.13 + .07 * i), yb) for i in range(4)]), ec=1.2)
        k.body('PAD', 'gray').add('z', t - .3, t + 1, [R(back * .32, back * .32, -w * (.12 + .06 * i), yb, 1.6) for i in range(4)], ec=.4)
        k.body('WHEEL', 'rubber').cyl('x', back * .56, -w * .43, -w * .43 + 7, (yb, t - back * .16), ec=1, sc=1).cyl('x', back * .56, -w * .40, -w * .40 + 7, (yb, t - back * .16), ec=1, sc=1)
    else:
        k.body('GRILL', 'dark').add('z', t - .3, t + .25, [R(w * .16, 1.4, sx * w * .36, yb + 2.6 * j, .6) for sx in (-1, 1) for j in range(-2, 3)])
        k.body('BTN', 'gray').add('z', t - .3, t + .8, [R(back * .3, back * .26, w * .06 * i, yb, 1.4) for i in (-2, -1, 1, 2)], ec=.3)
        k.body('LED', 'red').cyl('z', 2.6, t - .2, t + .5, (0, yb))
    k.body('ACC', 'blue').add('z', t - .3, t + .35, B(-w * .47, w * .47, d / 2 - 3.6, d / 2 - 2, .7))
    k.body('FOOT', 'rubber').add('z', bt - .6, bt + .4, rep(C(9), corners(w / 2 - 14, d / 2 - 12)))
    return k


keybed('KIT_keyboard_keys_box', 350, 25, 110, 15, 4200)
keybed('KIT_keyboard_keys_box@kbk-37', 520, 45, 130, 22, 4800, controls=True)
k = Kit('KIT_keyboard_keys_box@kbk-8', 240, 30, 120, 3000)
k.body('').add('z', -15, 6, R(240, 120, r=12), e=1.4, s=2).add('z', 5, 13, B(-120, 120, 34, 60, 9), e=2)
for i, c in enumerate(('red', 'orange', 'yellow', 'leaf', 'blue', 'cell', 'gray', 'paper')):
    k.body('KEY' + 'ABCDEFGH'[i], c).add('z', 4, 14, R(26, 84, -99.4 + 28.4 * i, -13, 5), e=2)
k.body('PRINT', 'paper', flat='z').add('z', 13.9, 14.3, [C(9, -99.4 + 28.4 * i, -40) for i in range(7)])
k.body('PRINTB', 'dark', flat='z').add('z', 13.9, 14.3, C(9, -99.4 + 28.4 * 7, -40))
k.body('GRILL', 'dark').add('z', 12.6, 13.3, [R(50, 2, sx * 74, 47 + 4.6 * j, .9) for sx in (-1, 1) for j in (-1, 0, 1)])
k.body('ACC', 'blue').add('z', 12.6, 14, C(15, 0, 47), ec=.7)

# ---- 太鼓の皮 ----
k = Kit('KIT_drum_skin_cylinder', 250, 60, 250, 4400, u='xz')
k.body('', 'wood', q=.5).add('z', -30, 22, f"{C(230)} - {C(214)}", ec=.8, sc=.8)
k.body('SKIN', 'paper', q=.5).rev('z', [(0, 25.4), (112, 25.4), (117, 22), (117, 14), (115.6, 14), (115.6, 21), (111, 24), (0, 24)], r=[0, 3, 3, .3, .3, 3, 3, 0])
k.body('HOOP', 'metal', q=.5).add('z', 10, 30, f"{C(244)} - {C(235.4)}", ec=1.4, sc=1)
L6 = ringp(6, 242, 30)
k.body('LUG', 'metal').add('z', -22, 0, [mv(tn(R(9, 15, r=3), 30 + 60 * i), 118.4 * cs(30 + 60 * i), 118.4 * sn(30 + 60 * i)) for i in range(6)], ec=2, sc=2).add('z', 8, 18, [mv(tn(R(8, 17, r=3), 30 + 60 * i), 121 * cs(30 + 60 * i), 121 * sn(30 + 60 * i)) for i in range(6)], ec=1, sc=1)
k.body('ROD', 'metal').add('z', -4, 22, rep(C(4.4), L6)).add('z', 17.6, 24, rep(NG(4, 6.4), L6), ec=.8)
k.body('RING', 'gray', q=.6).add('z', 25.2, 25.9, f"{C(120)} - {C(117)}")
k.body('ACC', 'blue', q=.6).add('z', -20, -13, f"{C(231.4)} - {C(229)}")

k = Kit('KIT_drum_skin_cylinder@drm-pad', 200, 25, 200, 2200, u='xz')
k.body('', 'rubber', q=.5).rev('z', [(0, 3), (90, 3), (91, 5), (91, 11), (89, 12.5), (0, 12.5)], r=[0, 0, .6, 1, 1.4, 0])
k.body('BASE', 'wood', q=.5).add('z', -9.5, 3, C(200), ec=1.4, sc=1)
k.body('FOOT', 'rubber').add('z', -12.5, -9.4, rep(C(20), ringp(6, 160)), sc=1)
k.body('RING', 'gray', q=.6).add('z', 12.4, 12.8, f"{C(100)} - {C(97)}")
k.body('ACC', 'blue', q=.5).rev('z', [(91.5, 2.6), (95, 2.6), (95, 4), (91.5, 4)], r=.4)

k = Kit('KIT_drum_skin_cylinder@drm-sensor', 160, 30, 160, 2800, u='xz')
k.body('', 'rubber', q=.5).rev('z', [(0, 4), (72, 4), (73, 6), (72, 12), (68, 14.4), (0, 15)], r=[0, 0, .6, 2, 3, 0])
k.body('BASE', 'dark', q=.5).rev('z', [(0, -15), (76, -15), (80, -11), (80, 2), (76, 6), (0, 6)], r=[0, 3, 4, 4, 2, 0])
k.body('JACK', 'metal').add('f', 74, 80.4, f"{C(13, 0, -4)} - {C(7, 0, -4)}", ec=.6)
k.body('HOLE', 'rubber').cyl('f', 7, 74, 77, (0, -4))
k.body('LED', 'orange').cyl('f', 4, 77, 79.4, (18, -4), ec=.6)
k.body('ACC', 'blue', q=.5).add('z', 14.6, 15, f"{C(60)} - {C(55)}")


# ---- 鈴 ----
def bell(key, d, mat='brass', tris=2200):
    s = d / 25
    k = Kit(key, d, d, d, tris, own=True, u='xyz')
    r = 10.4 * s
    c = -2 * s
    k.body('', mat, q=.7).sculpt([ball([0, 0, c], 2 * r), carve(ball([0, 0, c], 2 * r - 2.2 * s), .1), carve(slab(R(2 * r + 4, 2 * s), r * 1.05, at=[0, 0, c - r * .62]), .2 * s), carve(slab(R(2 * s, 2 * r + 4), r * 1.05, at=[0, 0, c - r * .62]), .2 * s), carve(limb([[8.6 * s, 0, c - 3.6 * s], [8.6 * s, 0, c - 3.6 * s + .1]], [2.8 * s, 2.8 * s]), .1)], blend=.3 * s, tris=1300)
    k.body('BAND', mat, q=.7).rev('z', [(r - .4 * s, c - .9 * s), (r + 1 * s, c - .9 * s), (r + 1 * s, c + .9 * s), (r - .4 * s, c + .9 * s)], r=.5 * s)
    k.body('LOOP', mat).add('f', -1.1 * s, 1.1 * s, f"{C(7.4 * s, 0, 8.8 * s)} - {C(4 * s, 0, 9 * s)}", ec=.4 * s, sc=.4 * s)
    k.body('PEA', 'dark').sculpt([ball([0, 0, c - 5.6 * s], 5.4 * s)], tris=180)
    k.body('ACC', 'blue').cyl('f', 1.6 * s, -3 * s, 3 * s, (0, 9 * s), ec=.3 * s, sc=.3 * s)
    return k


bell('KIT_bell_sphere', 25)
bell('KIT_bell_sphere@bel-60', 60, 'metal')

# ---- 積み木 ----
k = Kit('KIT_toy_block_box', 40, 40, 40, 1800, own=True, u='xyz')
k.body('', 'wood').add('z', -19.6, 19.6, R(39.2, 39.2, r=2.4), e=2, s=2).sub('f', 18.9, 21, f"{R(31, 31, r=3)} - {R(28.4, 28.4, r=2)}").sub('x', 18.9, 21, f"{R(31, 31, r=3)} - {R(28.4, 28.4, r=2)}").sub('z', 18.9, 21, f"{R(31, 31, r=3)} - {R(28.4, 28.4, r=2)}")
k.body('STAR', 'orange').add('f', 19.2, 20.1, P([(11 * cs(90 + 36 * i) * (1 if i % 2 == 0 else .45), 11 * sn(90 + 36 * i) * (1 if i % 2 == 0 else .45)) for i in range(10)]))
k.body('DISC', 'red').cyl('x', 19, 19.2, 20.1)
k.body('ACC', 'blue').add('z', 19.2, 20.1, P([(-10, -8), (10, -8), (0, 10)], 1))
k = Kit('KIT_toy_block_box@tbk-snap', 32, 11, 16, 2400, own=True)
k.body('', 'red', q=.7).add('z', -5.5, 3.8, R(31.8, 15.8, r=.4), ec=.3).sub('z', -5.6, 2.4, R(28.8, 12.8, r=.3))
k.body('STUD', 'red', q=.8).add('z', 3.7, 5.5, rep(C(4.8), gridp(4, 2, 8, 8)), ec=.25)
k.body('TUBE', 'red').add('z', -5.5, 2.6, rep(f"({C(6.4)} - {C(4.8)})", [(-8, 0), (0, 0), (8, 0)]))
k.body('ACC', 'red').add('z', 5.45, 5.5, rep(R(2.6, .7), gridp(4, 2, 8, 8)))
k = Kit('KIT_toy_block_box@tbk-big', 200, 200, 200, 1800, u='xyz')
k.body('', 'foam').add('z', -99, 99, R(198, 198, r=14), e=12, s=12)
k.body('DOT', 'orange', q=.7).add('f', 98.4, 100, C(90)).add('f', -100, -98.4, C(90))
k.body('SQUARE', 'leaf').add('x', 98.4, 100, R(80, 80, r=9)).add('x', -100, -98.4, R(80, 80, r=9))
k.body('ACC', 'blue').add('z', 98.4, 100, P([(-50, -40), (50, -40), (0, 50)], 7))

# ---- ボール ----
k = Kit('KIT_ball_sphere', 200, 200, 200, 3200, u='xyz')
k.body('', 'rubber', q=.6).sculpt([ball([0, 0, 0], 199)] + [carve(limb([[100.4 * cs(a) * u[0] + 100.4 * sn(a) * v[0], 100.4 * cs(a) * u[1] + 100.4 * sn(a) * v[1], 100.4 * cs(a) * u[2] + 100.4 * sn(a) * v[2]] for a in range(0, 361, 15)], [3.4] * 25), .6) for u, v in (((1, 0, 0), (0, 1, 0)), ((1, 0, 0), (0, 0, 1)), ((0, 1, 0), (0, 0, 1)))], blend=.6, tris=2600)
k.body('VALVE', 'dark').sculpt([ball([57.4, -57.4, 57.4], 5)], tris=80)
k.body('ACC', 'blue').sculpt([ball([0, 0, 0], 199.8), "keep(" + limb([[-66, -66, 34], [-60, -60, 54], [-50, -50, 71]], [9, 9, 9]) + ", blend: 0.3)"], blend=.1, tris=160)
k = Kit('KIT_ball_sphere@bal-6', 67, 67, 67, 3000, own=True, u='xyz')
seam = [(33.4 * (.77 * cs(t) + .23 * cs(3 * t)), 33.4 * (.77 * sn(t) - .23 * sn(3 * t)), 33.4 * .842 * sn(2 * t)) for t in range(0, 361, 10)]
k.body('', 'yellow').sculpt([ball([0, 0, 0], 66), carve(limb([list(p) for p in seam], [3] * 37), .5)], blend=.5, tris=1500)
k.body('SEAM', 'paper').sculpt([limb([[c * .968 for c in p] for p in seam], [2.2] * 37)], blend=.1, tris=1000)
k.body('ACC', 'blue').sculpt([ball([0, 0, 0], 67.2), "keep(" + limb([[-14, -31, 0], [0, -33.4, 0], [14, -31, 0]], [5, 5, 5]) + ", blend: 0.1)"], blend=.1, tris=120)
k = Kit('KIT_ball_sphere@bal-bell', 150, 150, 150, 4200, own=True, u='xyz')
P20 = []
g = (1 + 5 ** .5) / 2
for a in (-1, 1):
    for b in (-1, 1):
        P20 += [(0, a, b * g), (a, b * g, 0), (b * g, 0, a)]
q_ = (1 + g * g) ** .5
k.body('', 'orange').sculpt([ball([0, 0, 0], 149), carve(ball([0, 0, 0], 141), .1)] + [carve(ball([75 * x / q_, 75 * y / q_, 75 * z / q_], 45), 1.6) for x, y, z in P20], blend=1, tris=3000)
k.body('BELL', 'metal').sculpt([ball([0, 0, 0], 48), carve(slab(R(60, 5), 26, at=[0, 0, -20]), .6)], blend=.4, tris=500)
k.body('CORE', 'dark').cyl('z', 5, -73, -20).cyl('z', 5, 20, 73)
k.body('ACC', 'blue', q=.8).rev('z', [(23.6, -2.4), (25.4, -2.4), (25.4, 2.4), (23.6, 2.4)], r=.5)

# ---- ブランコの座面 ----
k = Kit('KIT_swing_seat_box', 450, 30, 180, 3000, x=(-120, 120))
k.body('', 'wood').add('z', -12, 10, R(450, 180, r=20), e=5, s=5)
k.body('GRIP', 'rubber').add('z', 9.6, 11.4, [R(300, 7, 0, -54 + 18 * i, 3) for i in range(7)], ec=.8)
k.body('PLATE', 'metal').add('z', 9.4, 12.4, [R(34, 130, s * 198, 0, 8) for s in (-1, 1)], ec=.8)
k.body('EYE', 'metal').add('x', -202, -194, [f"({R(26, 12, s * 48, 9, 5)} - {R(14, 5, s * 48, 11, 2)})" for s in (-1, 1)], ec=1.4, sc=1.4).add('x', 194, 202, [f"({R(26, 12, s * 48, 9, 5)} - {R(14, 5, s * 48, 11, 2)})" for s in (-1, 1)], ec=1.4, sc=1.4)
k.body('BOLT', 'metal').add('z', 12, 14.6, [NG(6, 11, s * 198, y) for s in (-1, 1) for y in (-22, 0, 22)], ec=.8).add('z', -15, -11.6, [NG(6, 11, s * 198, y) for s in (-1, 1) for y in (-48, 48)], sc=.8)
k.body('ACC', 'blue').add('f', 89.4, 90, R(330, 4, 0, -1, 1.8))

k = Kit('KIT_swing_seat_box@swg-baby', 330, 300, 330, 4600)
b = k.body('').loft([(-150, R(210, 200, 0, 0, 60)), (-110, R(280, 270, 0, 0, 90)), (30, R(322, 316, 0, 0, 110))])
b.loftcut([(-138, R(186, 176, 0, 0, 52)), (-100, R(260, 250, 0, 0, 82)), (30.1, R(302, 296, 0, 0, 101))])
b.sub('f', 0, 200, [R(74, 108, s * 64, -60, 30) for s in (-1, 1)])
k.body('BACK', 'white').add('f', -160, -146, f"{R(230, 150, 0, 68, 60)} - {S((-50, 100), (50, 100), 22)}", e=5, s=5)
k.body('RIM', 'gray', q=.8).add('z', 24, 40, f"{R(330, 324, r=112)} - {R(300, 294, r=99)}", e=6, s=5)
k.body('BAR', 'orange', q=.8).cyl('x', 26, -120, 120, (-134, 50), ec=6, sc=6)
k.body('STRAP', 'cloth').add('f', 128, 140, R(34, 92, 0, 0, 8), ec=2, sc=2)
k.body('HANG', 'metal').add('x', -165, -155, [f"({C(40, y, 58)} - {C(22, y, 60)})" for y in (-90, 90)], ec=2, sc=2).add('x', 155, 165, [f"({C(40, y, 58)} - {C(22, y, 60)})" for y in (-90, 90)], ec=2, sc=2)
k.body('ROPE', 'paper', q=1.4).cyl('z', 13, 62, 150, (-160, -90)).cyl('z', 13, 62, 150, (-160, 90)).cyl('z', 13, 62, 150, (160, -90)).cyl('z', 13, 62, 150, (160, 90))
k.body('ACC', 'blue', q=.8).add('z', 14, 22, f"{R(327, 321, r=111)} - {R(316, 310, r=108)}")

k = Kit('KIT_swing_seat_box@swg-wide', 900, 40, 300, 3400, x=(-300, 300))
k.body('', 'wood').add('x', -440, 440, [R(38, 20, -128 + 51.2 * i, 8, 5) for i in range(6)], ec=3, sc=3)
k.body('FRAME', 'metal').add('f', -146, 146, [R(30, 18, x, -10, 3) for x in (-360, 0, 360)], ec=2, sc=2)
k.body('END', 'metal').add('x', -450, -440, R(300, 30, 0, 3, 8), ec=1, sc=2).add('x', 440, 450, R(300, 30, 0, 3, 8), ec=2, sc=1)
k.body('BOLT', 'metal').add('z', 17.6, 20, rep(C(9), [(x, -128 + 51.2 * i) for x in (-360, 0, 360) for i in range(6)]), ec=1)
k.body('HOOK', 'metal').add('f', 112, 124, [f"({C(26, s * 450 - s * 14, 6)} - {C(13, s * 450 - s * 14, 6)})" for s in (-1, 1)], ec=2, sc=2).add('f', -124, -112, [f"({C(26, s * 450 - s * 14, 6)} - {C(13, s * 450 - s * 14, 6)})" for s in (-1, 1)], ec=2, sc=2)
k.body('ACC', 'blue').add('f', 146.6, 147.6, R(500, 5, 0, 8, 2))

# ---- ジョイスティック ----
k = Kit('KIT_joystick_box', 34, 32, 26, 3800)
k.body('', 'dark', q=.7).rev('z', [(0, 10.6), (6.6, 10.6), (9.4, 12), (9, 15), (6, 16), (0, 14.8)], r=[0, 1, 1.2, 1, 1.6, 0])
k.body('STEM', 'dark').cyl('z', 6, 0, 11)
k.body('DOME', 'rubber', q=.7).rev('z', [(0, 6), (4, 5.6), (9, 2), (11, -3), (0, -3)], r=[0, 2, 5, 2, 0])
k.body('BODY', 'gray').add('z', -11.4, -1.6, f"{R(18, 18, r=1.4)}", ec=.8).add('z', -2, -.6, f"{C(24)} - {C(20)}")
k.body('POT', 'leaf').add('x', -13, -8.8, R(11, 9, 0, -6.4, 1), ec=.4, sc=.4).add('f', -13, -8.8, R(11, 9, 0, -6.4, 1), ec=.4, sc=.4)
k.body('PCB', 'pcb').add('z', -13, -11.4, f"{R(34, 26, r=.8)} - {rep(C(3), corners(14, 10))}")
k.body('PIN', 'metal').add('z', -16, -9.6, rep(R(.8, .8), [(-5 + 2.54 * i, -11.8) for i in range(5)]))
k.body('HEAD', 'dark').add('z', -11.5, -10, R(13, 2.4, .1, -11.8))
k.body('ACC', 'blue', q=.7).rev('z', [(8.6, 12.4), (9.7, 12.4), (9.7, 13.4), (8.6, 13.4)], r=.3)

k = Kit('KIT_joystick_box@joy-arcade', 100, 140, 65, 3200)
k.body('', 'red', q=.6).sculpt([ball([0, 0, 52], 35)], tris=620)
k.body('SHAFT', 'metal').cyl('z', 9.6, -30, 38)
k.body('COLLAR', 'dark', q=.7).rev('z', [(0, 8), (19, 8), (19, 10), (8, 13), (0, 13)], r=[0, .6, .6, 2, 0])
k.body('PLATE', 'metal').add('z', 0, 3, f"{R(100, 65, r=6)} - {rep(S((-2, 0), (2, 0), 5), corners(42, 25))}", ec=.6)
k.body('BOX', 'dark').add('z', -34, 0, R(60, 58, r=4), sc=2).add('z', -40, -33, R(48, 46, r=4), sc=2)
k.body('SWITCH', 'gray').add('z', -56, -40, [R(28, 9, 0, 24, 1), R(28, 9, 0, -24, 1), R(9, 28, 25, 0, 1), R(9, 28, -25, 0, 1)], ec=.8, sc=.8)
k.body('ACT', 'paper').cyl('z', 26, -60, -42, sc=2)
k.body('TIP', 'metal').cyl('z', 9.6, -70, -60, sc=1)
k.body('TERM', 'brass').add('z', -63, -55, rep(R(3, .8), [(x, y) for x in (-8, 0, 8) for y in (-24, 24)]))
k.body('ACC', 'blue', q=.7).add('z', 2.8, 4, f"{C(56)} - {C(50)}")

k = Kit('KIT_joystick_box@joy-chair', 70, 110, 90, 3800)
k.body('', 'dark').add('z', -55, -10, R(70, 90, r=12), e=5, s=3)
k.body('FACE', 'gray').add('z', -10.4, -8.6, R(56, 76, r=8), ec=.6)
k.body('BELLOWS', 'rubber', q=.8).rev('z', [(0, -9), (19, -9), (19, -4), (15, -2), (16.4, 1), (12, 3.6), (13, 6.4), (8, 10), (0, 10)], at=(0, 12), r=[0, 1, 1, 1, 1, 1, 1, 1, 0])
k.body('STICK', 'dark', q=.8).rev('z', [(0, 8), (6, 8), (6, 24), (11, 34), (12.4, 46), (9, 54), (0, 55)], at=(0, 12), r=[0, .6, 4, 8, 6, 4, 0])
k.body('SCREEN', 'screen').add('z', -8.8, -8, R(34, 9, 0, -14, 2), ec=.2)
k.body('BAR', 'leaf').add('z', -8.1, -7.7, rep(R(4, 5, r=.6), [(-12 + 6 * i, -14) for i in range(4)]))
k.body('KEY', 'paper').add('z', -8.8, -7, [R(12, 9, x, -28, 2.4) for x in (-17, 0, 17)], ec=.5)
k.body('SOCKET', 'metal').cyl('f', 14, 43, 45, (0, -40), ec=.6)
k.body('ACC', 'blue', q=.8).add('z', -8.8, -7.9, f"{C(47, 0, 12)} - {C(42, 0, 12)}")
