# 生活用品・身に着ける物・掃除の部品（2026-12-22）
from pd import *

SPH = lambda r: f"path([0, {n(-r)}], arc([0, {n(r)}], through: [{n(r)}, 0]), line([0, {n(-r)}]))"

# ---- スマートフォンの台（ばねの爪・下の受け・後ろの球の首） ----
k = Kit('KIT_holder_box', 90, 60, 40, 3200, x=(-13, 13), z=(-8, 12))
k.body('', 'dark').add('f', -7, 3, R(66, 54, 0, 2, 9), e=1.2, s=2).sub('f', 2.2, 4, R(40, 34, 0, 3, 5))
k.body('MAT', 'rubber').add('f', 1.6, 2.6, R(39, 33, 0, 3, 5))
k.body('JAW', 'dark').add('f', -5, 14, [B(33, 45, -12, 20, 4), B(-45, -33, -12, 20, 4)], e=1.4, s=1).add('f', 13, 19, [B(29, 45, -12, 20, 4), B(-45, -29, -12, 20, 4)], e=1.6)
k.body('PAD', 'rubber').add('x', 31.6, 33.6, R(8, 26, -8.6, 4, 2)).add('x', -33.6, -31.6, R(8, 26, -8.6, 4, 2))
k.body('LIP', 'dark').add('f', -5, 18, [B(-24, -14, -30, -25, 1.6), B(14, 24, -30, -25, 1.6)], e=1).add('f', 14, 18, [B(-24, -14, -30, -20, 1.6), B(14, 24, -30, -20, 1.6)], e=1)
k.body('BALL', 'metal').raw(f"sketch q1 on xy(2) {{ a = move({SPH(6.4)}, by: [0, 11.4]) }}").raw("q2 = revolve(q1, axis: y)")
k.body('ARM', 'dark', q=.8).rev('f', [(0, -20), (12, -20), (12, -17), (8.6, -14), (8.6, -10), (0, -10)], (0, 2), r=[0, 1, 1, 1, 1, 0])
k.body('ACC', 'blue', q=.8).rev('f', [(0, -8.6), (9.6, -8.6), (9.6, -6.6), (0, -6.6)], (0, 2)).add('f', 18.4, 19.5, [S((39, -2), (39, 8), 2.6), S((-39, -2), (-39, 8), 2.6)])
k = Kit('KIT_holder_box@hld-bottle', 80, 100, 80, 3200, z=(-34, 20))
k.body('', 'dark', q=.6).add('z', 28, 46, f"{C(80)} - {C(70)}", ec=2, sc=2).cyl('z', 76, -50, -45, ec=1.4, sc=1).add('z', -46, 29, f"({C(77)} - {C(71)}) & ({rep(R(15, 90), [(0, 0)])} + {R(90, 15)})")
k.body('PAD', 'rubber').add('z', 31, 43, spin(R(5, 13, 33.4, 0, 1.6), 4, 90))
k.body('MAT', 'rubber', q=.7).add('z', -45.4, -44.2, [f"{C(66)} - {C(52)}", f"{C(38)} - {C(24)}", C(10)])
k.body('ACC', 'blue', q=.6).rev('z', [(39.4, 35.6), (40.4, 35.6), (40.4, 38.4), (39.4, 38.4)])
k.body('BRACKET', 'metal').add('f', -40.4, -37.4, R(26, 34, 0, -8, 4)).add('f', -41, -37, rep(C(6), [(0, 2), (0, -18)]))

# ---- トレイ・棚板 ----
k = Kit('KIT_tray_box', 320, 30, 240, 2400, x=(-90, 90), y=(-60, 60))
b = k.body('', 'white').loft([(-14, R(292, 212, r=18)), (12, R(310, 230, r=24))]).add('z', 11, 15, R(320, 240, r=28), ec=1, sc=1).loftcut([(-11, R(286, 206, r=16)), (16, R(306, 226, r=22))])
k.body('MAT', 'rubber').add('z', -11.4, -10.2, R(280, 200, r=14)).add('z', -10.6, -9.7, [rep(R(2, 192, r=.8), [(-126 + 21 * i, 0) for i in range(13)])])
k.body('HANDLE', 'dark').add('z', 9.6, 16.4, rep(R(13, 92, r=6), [(-155, 0), (155, 0)]), ec=1.6, sc=1.6)
k.body('ACC', 'blue').add('f', 114, 116.6, R(60, 4, 0, 4, 1.6))
k.body('FOOT', 'rubber').add('z', -15, -12.4, rep(C(14), corners(126, 86)))
k = Kit('KIT_tray_box@tray-shelf60', 600, 18, 300, 1700, own=True)
k.body('', 'wood').add('z', -5, 9, R(596, 296, r=5), ec=1.6)
k.body('GRAIN', 'gray', flat='z').add('z', 8.9, 9.08, rep(R(588, .7), [(0, -122 + 35 * i) for i in range(8)]))
k.body('RAIL', 'metal').add('z', -9, 1, [f"{R(600, 300, r=6)} - {R(592, 292, r=3)}"]).add('z', -9, -4.6, rep(R(18, 294), [(-230, 0), (230, 0)]))
k.body('SCREW', 'dark').add('z', -10, -8.6, rep(C(9), corners(230, 120)))
k.body('ACC', 'blue').add('f', 149.6, 150.6, R(80, 4, -230, -4, 1.4))
k = Kit('KIT_tray_box@tray-div', 250, 40, 180, 2200)
b = k.body('', 'white').loft([(-20, R(232, 162, r=12)), (18, R(246, 176, r=16))]).add('z', 16, 20, R(250, 180, r=18), ec=.8, sc=.8).loftcut([(-17, R(227, 157, r=10)), (21, R(242, 172, r=14))])
b.add('z', -18, 13, [R(2.6, 158, -26, 0), R(2.6, 158, 56, 0), R(82, 2.6, 15, 14), R(58, 2.6, 85, -20), R(88, 2.6, -70, -8)])
k.body('LABEL', 'gray').add('f', 87, 89.6, R(60, 16, 0, 2, 3))
k.body('ACC', 'blue').add('f', 89.2, 90.2, R(20, 3, -16, 2, 1.2))
k.body('FOOT', 'rubber').add('z', -21, -19, rep(C(11), corners(98, 64)))

# ---- 引き出し ----
k = Kit('KIT_drawer_box', 240, 80, 320, 2600, x=(-56, 56), y=(-90, 120), z=(.5, 8))
b = k.body('', 'white').add('z', -37, 40, R(240, 312, 0, 4, 9), e=3, s=2).sub('f', 138, 158, B(-113, 113, -31, 34, 4))
k.body('FRONT', 'white').add('f', 140, 158, B(-111, 111, -29, 32, 3), e=2)
k.body('GAP', 'rubber').add('f', 137.4, 139, B(-113, 113, -31, 34, 4))
k.body('PULL', 'metal').tube([(-34, -156, 12), (-34, -168, 12), (34, -168, 12), (34, -156, 12)], 6, bend=5)
k.body('LABEL', 'gray').add('f', 157.4, 159.6, f"{R(66, 22, 0, -12, 3)} - {R(58, 15, 0, -12, 1)}", ec=.4)
k.body('CARD', 'light').add('f', 157, 158.6, R(60, 17, 0, -12))
k.body('ACC', 'blue').add('f', 157.4, 158.8, C(6, 96, 20))
k.body('FOOT', 'rubber').add('z', -40, -36, rep(C(20), corners(98, 132, 0, 4)), sc=1.4)

# ---- ブラシ ----
k = Kit('KIT_brush_box', 200, 40, 50, 2800, x=(-20, 20))
b = k.body('', 'white').add('z', -2, 9, R(200, 50, r=13), e=4, s=1).cyl('z', 27, 7, 14, ec=2)
k.body('GRIP', 'dark').tube([(0, 0, 8), (0, 6, 21)], 19).cyl('z', 24, 8, 13, ec=1)
k.body('BASE', 'dark').add('z', -5, -1.6, R(194, 44, r=11))
tf = [(-89 + 13.7 * i, y) for y in (-9.5, 0, 9.5) for i in range(14)]
br = k.body('BRISTLE', 'dark')
for i in range(0, len(tf), 14):
    br.add('z', -20, -4, rep(NG(5, 6.2), tf[i:i + 14]), draft=-2)
k.body('BRISTLE2', 'gray').add('z', -20, -4, rep(NG(5, 6.2), [(-89 + 13.7 * i, 17.4) for i in range(14)])).add('z', -20, -4, rep(NG(5, 6.2), [(-89 + 13.7 * i, -17.4) for i in range(14)]))
k.body('ACC', 'blue').add('z', 8.6, 9.7, rep(S((-20, 0), (20, 0), 5), [(-62, 0), (62, 0)]))
k = Kit('KIT_brush_box@brs-rotary', 200, 50, 50, 3300, x=(-80, 80))
k.body('', 'dark', q=.6).cyl('x', 22, -92, 92)
br = k.body('BRISTLE', 'gray')
for i in range(9):
    br.add('x', -88 + 19.7 * i, -70 + 19.7 * i, tn(spin(P([(9, -1.2), (24.6, -2.3), (24.6, 2.3), (9, 1.2)]), 14), 9 * i))
b2 = k.body('ACC', 'blue')
for i in range(9):
    b2.add('x', -87 + 19.7 * i, -71 + 19.7 * i, tn(spin(P([(9, -1), (24.8, -1.6), (24.8, 1.6), (9, 1)]), 2), 9 * i + 12.9))
k.body('CAP', 'dark', q=.7).cyl('x', 34, 90, 95, ec=1).cyl('x', 34, -95, -90, sc=1)
k.body('AXLE', 'metal').add('x', 94, 100, NG(6, 9), ec=.8).cyl('x', 9, -100, -94, sc=.8)
k = Kit('KIT_brush_box@brs-hand', 100, 40, 60, 2800)
k.body('', 'white').add('z', -3, 8, R(100, 60, r=24), e=5, s=1)
k.body('GRIP', 'dark').tube([(-36, 0, 4), (-26, 0, 14.4), (26, 0, 14.4), (36, 0, 4)], 10.4, bend=14)
k.body('PAD', 'rubber').cyl('x', 12, -17, 17, (0, 14.2), ec=1.4, sc=1.4)
tf = [(x, y) for y in (-20, -10, 0, 10, 20) for x in [-40 + 10 * i for i in range(9)] if math.hypot(max(0, abs(x) - 24), y) < 25]
br = k.body('BRISTLE', 'gray')
for i in range(0, len(tf), 14):
    br.add('z', -20, -2.6, rep(NG(5, 6.4), tf[i:i + 14]))
k.body('ACC', 'blue').add('z', -3.6, -1.4, R(100.6, 60.6, r=24.2))

# ---- ふき取り ----
k = Kit('KIT_wiper_box', 300, 30, 120, 2600, x=(-70, -30), y=(20, 34))
k.body('', 'cloth').add('z', -15, -7, R(300, 120, r=16), e=2, s=3)
fr = k.body('FRINGE', 'gray')
for s in (-1, 1):
    fr.add('z', -14.6, -8, rep(R(8, 11), [(-133 + 20.4 * i, s * 55) for i in range(14)]))
k.body('PLATE', 'dark').add('z', -7.6, -1, R(280, 94, r=12), ec=1.6).sub('z', -2, 0, rep(R(74, 5, r=2), [(-88, 0), (88, 0)]))
k.body('CLAMP', 'rubber').add('z', -2, .6, rep(R(24, 74, r=6), [(-122, 0), (122, 0)]), e=1)
k.body('JOINT', 'dark').add('z', -2, 2, R(52, 40, r=9), ec=1).add('x', -13, -7.6, P([(-12, 1), (12, 1), (6, 13), (-6, 13)], 3)).add('x', 7.6, 13, P([(-12, 1), (12, 1), (6, 13), (-6, 13)], 3))
k.body('POLE', 'metal').tube([(0, -1, 8), (0, 14, 15)], 13)
k.body('PIN', 'metal').cyl('x', 5, -14.6, 14.6, (0, 8))
k.body('ACC', 'blue').add('z', -1.4, -.4, rep(S((-26, 0), (26, 0), 5), [(-60, -32), (60, -32)]))
k = Kit('KIT_wiper_box@wip-squeegee', 250, 50, 20, 2000, x=(-90, -30))
k.body('', 'metal').add('x', -125, 125, f"{R(12, 11, 0, -9, 2)} - {R(4, 7, 0, -12.6)}", ec=.6, sc=.6)
k.body('BLADE', 'rubber').add('x', -124, 124, P([(-1.8, -9), (1.8, -9), (1.8, -20), (.7, -25), (-.7, -25), (-1.8, -20)]))
k.body('HOLDER', 'dark').add('z', -12, 2, R(56, 18, r=5), e=3, s=1).rev('z', [(0, 0), (9.4, 0), (8, 14), (9.6, 25), (0, 25)], r=[0, 1, 8, 1, 0])
k.body('RIB', 'rubber').rev('z', [(7, 12), (9.4, 12), (9.4, 14), (7, 14)], r=.4).rev('z', [(7, 16.4), (9.7, 16.4), (9.7, 18.4), (7, 18.4)], r=.4)
k.body('ACC', 'blue').add('f', 8.4, 9.6, S((-10, -5), (10, -5), 4))
k.body('CAP', 'dark').add('x', 124, 126.4, R(13.4, 12.4, 0, -9, 2.6)).add('x', -126.4, -124, R(13.4, 12.4, 0, -9, 2.6))
k = Kit('KIT_wiper_box@wip-pad', 180, 10, 100, 1900)
k.body('', 'cloth').add('z', -5, 1, R(180, 100, r=20), e=1.6, s=2.4)
k.body('BACK', 'gray').add('z', .4, 3, R(166, 86, r=14), ec=.8)
k.body('STITCH', 'white', flat='z').add('z', 2.9, 3.12, f"{R(158, 78, r=11)} - {R(156.6, 76.6, r=10.4)}")
k.body('HOOK', 'dark').add('z', 2.8, 4.6, rep(R(44, 60, r=5), [(-48, 0), (48, 0)])).add('z', 4.4, 5, rep(R(36, 1.6), [(x, -22 + 7.4 * i) for i in range(7) for x in (-48, 48)]))
k.body('ACC', 'blue').add('z', 2.8, 3.7, R(20, 8, 0, 0, 3))

# ---- ころ（粘着・スポンジ・ゴム） ----
k = Kit('KIT_roller_cylinder', 50, 160, 50, 2300, u='xz', z=(-50, 50))
k.body('', 'rubber', q=.5).rev('z', [(0, -72), (25, -72), (25, 72), (0, 72)], r=[0, 1.6, 1.6, 0])
k.body('CAP', 'white', q=.5).rev('z', [(0, 71), (21, 71), (21, 75.4), (9, 77), (0, 77)], r=[0, 0, 1.4, 1, 0]).rev('z', [(0, -77), (9, -77), (21, -75.4), (21, -71), (0, -71)], r=[0, 1, 1.4, 0, 0])
k.body('ACC', 'blue', q=.5).add('z', 71, 76, f"{C(23.4 * 2)} - {C(42)}", ec=.6).add('z', -76, -71, f"{C(23.4 * 2)} - {C(42)}", sc=.6)
k.body('AXLE', 'metal').cyl('z', 9, 76, 80, ec=.8).cyl('z', 9, -80, -76, sc=.8)
k.body('SEAM', 'dark', q=.6).add('z', 56, 57.4, f"{C(50.5)} - {C(48)}").add('z', -57.4, -56, f"{C(50.5)} - {C(48)}")

# ---- おもり（重ねた鋼板。重さの刻印は品番ごと） ----
def weight(key, w, h, d, text=''):
    s = d / 65
    k = Kit(key, w, h, d, 2200, x=(-14, 14) if not text else None)
    b = k.body('', 'dark').add('z', -h / 2 + 1, h / 2 - 5 * s, R(w, d, r=7 * s), e=1.6 * s, s=1 * s)
    b.sub('z', -h / 2 + (h - 5 * s) * .42, -h / 2 + (h - 5 * s) * .42 + 1.1 * s, f"{R(w + 9, d + 9)} - {R(w - 2.4 * s, d - 2.4 * s, r=6 * s)}")
    top = h / 2 - 5 * s
    b.sub('z', top - .8 * s, top + 1, R(w - 14 * s, 17 * s, 0, -d * .27, 3 * s))
    k.body('HANDLE', 'metal').tube([(-w * .3, 5 * s, top - 1), (-w * .3, 5 * s, h / 2 - 1.8 * s), (w * .3, 5 * s, h / 2 - 1.8 * s), (w * .3, 5 * s, top - 1)], 4.4 * s, bend=3 * s)
    k.body('BOLT', 'metal').add('z', top - .3, top + 2 * s, rep(NG(6, 7 * s), [(-w * .36, d * .33), (w * .36, d * .33)]), ec=.6 * s)
    if text:
        k.body('TEXT', 'white', flat='z').add('z', top - 1.2 * s, top - .55 * s, T(text, 9 * s, 0, -d * .27 - 4.4 * s))
    k.body('FOOT', 'rubber').add('z', -h / 2, -h / 2 + 1.4, rep(C(9 * s), corners(w * .36, d * .34)))


weight('KIT_weight_box', 80, 25, 65)
weight('KIT_weight_box@wt-0_5kg', 60, 20, 50, '0.5 kg')
weight('KIT_weight_box@wt-1kg', 80, 25, 65, '1 kg')
weight('KIT_weight_box@wt-2kg', 100, 30, 85, '2 kg')
weight('KIT_weight_box@wt-5kg', 140, 40, 115, '5 kg')

# ---- 座面・背もたれ ----
k = Kit('KIT_seat_box', 400, 60, 400, 2800, x=(-90, 90), y=(-90, 90))
b = k.body('', 'cloth').add('z', -14, 30, R(396, 396, r=70), e=18, s=4)
b.sub('z', 27.6, 32, [f"{R(300, 300, r=44)} - {R(295, 295, r=42)}", rep(R(4, 294), [(-54, 0), (54, 0)])])
k.body('PIPE', 'dark').add('z', -17, -11, R(402, 402, r=72), ec=2.4, sc=2.4)
k.body('BASE', 'dark').add('z', -30, -16, R(380, 380, r=62), s=8)
k.body('ACC', 'blue').add('f', 197, 199.4, R(26, 11, 130, 2, 2))
k = Kit('KIT_seat_box@seat-stool', 320, 30, 320, 2200, own=True)
k.body('', 'wood', q=.4).rev('z', [(0, -8), (157, -8), (160, 0), (156, 15), (100, 13), (0, 11)], r=[0, 2, 6, 6, 60, 0])
k.body('RING', 'metal', q=.5).add('z', -13, -7.6, f"{C(250)} - {C(206)}", sc=1)
k.body('BOLT', 'dark').add('z', -15, -12.4, rep(NG(6, 14), ringp(4, 228, 45)), sc=1)
k.body('GRAIN', 'gray', flat='z').add('z', 5, 12.9, rep(R(.9, 210), [(-90 + 30 * i, 0) for i in range(7)]))
k.body('ACC', 'blue', q=.4).rev('z', [(156, -6), (160.4, -6), (160.4, -3.4), (156, -3.4)])
k = Kit('KIT_seat_box@seat-mesh', 450, 40, 420, 2700)
b = k.body('', 'dark').add('z', -12, 14, f"{R(450, 420, r=80)} - {R(396, 366, r=58)}", e=9, s=5)
m = k.body('MESH', 'cloth')
m.add('z', 5, 8, R(400, 370, r=58))
k.body('RIB', 'gray').add('z', 7.6, 9.6, rep(R(4, 340, r=1.6), [(-168 + 28 * i, 0) for i in range(13)]))
k.body('ACC', 'blue').add('z', 7.6, 10.2, rep(R(340, 5, r=2), [(0, -130), (0, 130)]))
k.body('MOUNT', 'metal').add('z', -20, -11, [R(180, 200, r=16), R(420, 34, 0, 60, 8), R(420, 34, 0, -60, 8)], sc=1.6).add('z', -8, 6, rep(R(24, 380, r=6), [(-60, 0), (60, 0)]))
k.body('BOLT', 'dark').add('z', -21, -19, rep(C(16), corners(64, 74)))

arc_pad = lambda w, y0, y1, t, c: f"path([{n(-w)}, {n(y0)}], arc([{n(w)}, {n(y0)}], through: [0, {n(y0 + c)}]), line([{n(w)}, {n(y0 + t)}]), arc([{n(-w)}, {n(y0 + t)}], through: [0, {n(y0 + t + c)}]), line([{n(-w)}, {n(y0)}]))"
k = Kit('KIT_backrest_box', 400, 350, 60, 2800, z=(-90, 60))
b = k.body('', 'cloth').add('z', -170, 170, arc_pad(194, -26, 0, 30, 14), e=13, s=13)
b.sub('z', 72, 76, arc_pad(206, -31, 0, 8, 14)).sub('z', -76, -72, arc_pad(206, -31, 0, 8, 14))
k.body('SHELL', 'dark').add('z', -175, 175, arc_pad(200, 1, 0, 9, 14), e=3.6, s=3.6)
k.body('ACC', 'blue').add('z', 158, 175.8, R(26, 3, 140, 10.4, 1))
k.body('MOUNT', 'metal').add('f', -30, -20, R(120, 60, 0, -60, 10), sc=2).add('f', -31.4, -29.4, rep(NG(6, 13), corners(42, 16, 0, -60)))
k = Kit('KIT_backrest_box@back-mesh', 420, 450, 40, 2800)
k.body('', 'dark').add('f', -5, 13, f"{R(420, 450, r=90)} - {R(372, 402, r=68)}", e=6, s=6)
k.body('MESH', 'cloth').add('f', 3, 5, R(376, 406, r=68))
k.body('RIB', 'gray').add('f', 4.6, 6.4, rep(R(360, 3.4, r=1.4), [(0, -168 + 28 * i) for i in range(13)]))
k.body('LUMBAR', 'dark').add('f', -16, -7, R(360, 50, 0, -90, 20), e=3, s=3).add('f', -9, 0, rep(R(30, 30, r=6), [(-180, -90), (180, -90)]))
k.body('SPINE', 'metal').add('f', -20, -14, P([(-44, -225), (44, -225), (22, 40), (-22, 40)], 14), sc=1.6)
k.body('ACC', 'blue').add('f', 12.4, 13.8, R(50, 6, 0, 213, 2.6))
k = Kit('KIT_backrest_box@back-lumbar', 300, 200, 60, 2200)
b = k.body('', 'cloth').add('z', -98, 98, "path([-150, 18], arc([-128, -18], through: [-148, -4]), arc([128, -18], through: [0, -36]), arc([150, 18], through: [148, -4]), arc([-150, 18], through: [0, 34]))", e=9, s=9)
b.sub('z', -100, 100, rep(B(-1.4, 1.4, -34, -24.5), [(-46, 0), (46, 0)]))
k.body('STRAP', 'dark').add('z', -16, 16, "path([-150, 20], arc([150, 20], through: [0, 36]), line([150, 17]), arc([-150, 17], through: [0, 33]), line([-150, 20]))")
k.body('ACC', 'blue').add('f', 24, 28.4, R(24, 10, 0, -72, 2))

# ---- 植え木鉢（土と葉物） ----
k = Kit('KIT_planter_box', 650, 200, 220, 3900)
b = k.body('', 'white').loft([(-94, R(560, 150, r=26)), (52, R(626, 196, r=34))]).add('z', 46, 62, R(650, 220, r=42), ec=3, sc=3).loftcut([(20, R(596, 168, r=26)), (64, R(620, 190, r=30))])
k.body('SOIL', 'soil').add('z', 20, 38, R(612, 182, r=28), ec=4)
k.body('CLOD', 'soil').add('z', 36, 41, rep(NG(6, 15), [(-250, 50), (-190, -55), (-110, 56), (-60, -44), (40, 60), (100, -56), (170, 48), (236, -48), (270, 40), (-276, -30)]))
lf = k.body('LEAF', 'leaf', q=2.4)
k.body('STEM', 'leaf', q=2).add('z', 34, 46, rep(C(12), [(-228 + 114 * i, 10 * (-1) ** i) for i in range(5)]), ec=3)
for i in range(5):
    x0, y0 = -228 + 114 * i, 10 * (-1) ** i
    for j in range(5):
        a = math.radians(72 * j + 23 * i)
        L, tilt = (62, 42) if j % 2 else (50, 62)
        c, s, ct, st_ = math.cos(a), math.sin(a), math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
        nx = (-c * st_, -s * st_, ct)
        f = f"lf{i}{j}"
        lf.raw(f"frame {f} = place(origin: [{n(x0)}, {n(y0)}, 36], z: {pt(nx)}, x: {pt((c * ct, s * ct, st_))})")
        lf.raw(f"sketch {f}s on {f} {{ a = path([4, 0], arc([{n(L)}, 0], through: [{n(L * .6)}, {n(L * .3)}]), arc([4, 0], through: [{n(L * .6)}, {n(-L * .3)}])) }}").raw(f"{f}e = extrude({f}s, 1.6)")
k.body('FOOT', 'dark').add('z', -100, -90, rep(R(60, 130, r=10), [(-220, 0), (220, 0)]), ec=2)
k.body('ACC', 'blue').add('f', 96, 104, R(70, 13, 240, 20, 3))

# ---- クッション ----
k = Kit('KIT_cushion_box', 200, 50, 200, 1500, u='xz', x=(-50, 50), y=(-50, 50), z=(-1, 1))
k.body('', 'cloth').add('z', -24, 24, R(196, 196, r=34), e=20, s=20)
k.body('PIPE', 'dark').add('z', -2.6, 2.6, R(200, 200, r=36), ec=1.6, sc=1.6)
k = Kit('KIT_cushion_sphere', 100, 100, 100, 1500)
k.body('', 'rubber', q=.6).raw(f"sketch q1 on xz(0) {{ a = {SPH(50)} }}").raw("q2 = revolve(q1, axis: y)")
k.body('SEAM', 'dark', q=.6).rev('z', [(49, -1.4), (50.7, -1.4), (50.7, 1.4), (49, 1.4)])
k.body('BASE', 'dark', q=.8).cyl('z', 44, -50, -40, sc=2)

# ---- マッサージの玉 ----
k = Kit('KIT_massage_ball_sphere', 40, 40, 40, 3800)
k.body('', 'rubber', q=.8).raw(f"sketch q1 on xz(0) {{ a = {SPH(17.4)} }}").raw("q2 = revolve(q1, axis: y)")
g = (1 + 5 ** .5) / 2
dirs = [(0, a, b * g) for a in (-1, 1) for b in (-1, 1)] + [(a, b * g, 0) for a in (-1, 1) for b in (-1, 1)] + [(b * g, 0, a) for a in (-1, 1) for b in (-1, 1)]
dirs2 = [(a, b, c) for a in (-1, 1) for b in (-1, 1) for c in (-1, 1)] + [(0, b * g, a / g) for a in (-1, 1) for b in (-1, 1)] + [(b * g, a / g, 0) for a in (-1, 1) for b in (-1, 1)] + [(a / g, 0, b * g) for a in (-1, 1) for b in (-1, 1)]
for nm, mat, ds, r, h in (('KNOB', 'rubber', dirs2, 3, 20), ('ACC', 'blue', dirs, 2.6, 20)):
    kb = k.body(nm, mat, q=2.6)
    for i, d in enumerate(ds):
        L = math.sqrt(sum(c * c for c in d))
        u = tuple(c / L for c in d)
        t = (0, 0, 1) if abs(u[2]) < .9 else (1, 0, 0)
        kb.raw(f"frame m{i} = place(origin: {pt(tuple(c * 16 for c in u))}, z: {pt(u)}, x: {pt(t)})" if abs(sum(a * b for a, b in zip(u, t))) < 1e-6 else
               f"frame m{i} = place(origin: {pt(tuple(c * 16 for c in u))}, z: {pt(u)}, x: {pt((lambda v, m: tuple(c / m for c in v))(*(lambda v: (v, math.sqrt(sum(c * c for c in v))))(tuple(t[q] - u[q] * sum(a * b for a, b in zip(u, t)) for q in range(3)))))})")
        kb.raw(f"sketch ms{i} on m{i} {{ a = circle(d: {n(2 * r)}) }}").raw(f"me{i} = extrude(ms{i}, {n(h - 16)})").raw(f"mf{i} = fillet(edges(me{i}.end, me{i}.sides), {n(r * .7)})")

# ---- 空気でふくらむ袋 ----
k = Kit('KIT_airbag_box', 400, 150, 400, 3000)
b = k.body('', 'cloth').add('z', -72, 72, R(384, 384, r=90), e=56, s=56)
k.body('SEAM', 'dark').add('z', -2.4, 2.4, R(400, 400, r=94), ec=1, sc=1)
k.body('STITCH', 'white').add('z', 2, 3.2, [rep(R(12, 2), [(-108 + 24 * i, y) for i in range(10) for y in (-195, 195)])]).add('z', 2, 3.2, [rep(R(2, 12), [(x, -108 + 24 * i) for i in range(10) for x in (-195, 195)])])
k.body('VENT', 'rubber').add('z', 70, 73.4, rep(f"{C(30)} - {C(18)}", [(-70, 60), (70, 60)]))
k.body('VALVE', 'metal').cyl('z', 44, 70, 76, (0, -50), ec=2).cyl('z', 20, 75, 82, (0, -50), ec=2)
k.body('ACC', 'orange').add('z', 71, 73.2, f"{C(62, 0, -50)} - {C(52, 0, -50)}").add('z', 71, 73, S((-40, 4), (40, 4), 8))
k = Kit('KIT_airbag_box@bag-balloon', 300, 300, 300, 2800)
k.body('', 'light', q=.5).raw("sketch q1 on xz(0) { a = path([0, -136], line([14, -136]), arc([0, 150], through: [148, 12]), line([0, -136])) }").raw("q2 = revolve(q1, axis: y)")
k.body('NECK', 'rubber', q=.8).rev('z', [(0, -150), (11, -150), (13, -146), (9, -142), (17, -130), (0, -130)], r=[0, 1.5, 1.5, 3, 0, 0])
k.body('RIB', 'white').rev('z', [(146, 10), (149.4, 10), (149.4, 13), (146, 13)])
k.body('ACC', 'orange').rev('z', [(8, -146.6), (12.6, -146.6), (12.6, -141), (8, -141)])

# ---- 袋・ポーチ ----
k = Kit('KIT_pouch_box', 250, 130, 70, 3000)
b = k.body('', 'cloth').add('f', -30, 22, R(246, 126, r=30), e=12, s=9)
k.body('POCKET', 'cloth').add('f', 18, 32, R(206, 74, 0, -20, 18), e=7)
k.body('ZIP', 'dark').add('f', -9, -2, R(250, 130, r=32), ec=1.4, sc=1.4)
k.body('TEETH', 'metal').add('f', -6.4, -4.6, R(251.4, 131.4, r=32.6))
k.body('ZIP2', 'dark').add('f', 31, 33.4, R(170, 6, 0, 6, 2.6))
k.body('PULL', 'metal').add('f', 33, 35.6, [R(10, 7, -66, 6, 1.6)], ec=.6)
k.body('ACC', 'blue').add('f', 33.4, 35.2, S((-66, 1), (-66, -14), 5)).add('f', 31.4, 32.8, R(34, 12, 70, -36, 3))
k.body('LOOP', 'dark').add('f', -35, -29, rep(R(22, 74, r=4), [(-72, 0), (72, 0)]), ec=1, sc=1)
k.body('TAB', 'dark').add('z', 62, 74, f"{R(40, 7, 0, 5, 2)} - {R(26, 9, 0, 5)}")
k = Kit('KIT_pouch_box@pch-dry', 250, 300, 100, 3000)
b = k.body('', 'orange').add('z', -148, 96, R(240, 96, r=44), e=10, s=16)
b.loft([(80, R(228, 84, r=40)), (118, R(236, 16, r=7))])
k.body('ROLL', 'dark').add('x', -116, 116, C(27, 0, 128), ec=5, sc=5).add('x', -114, 114, R(30, 7, 0, 116, 3))
k.body('STRAP', 'dark').add('f', 46, 50, rep(R(24, 210, r=2), [(0, -20)])).add('f', 47.6, 50, R(150, 24, 0, -96, 2))
k.body('BUCKLE', 'dark').add('f', 12, 19, R(70, 26, 0, 129, 7), e=2)
k.body('PATCH', 'white').add('f', 47, 49.4, R(90, 60, 62, 20, 10))
k.body('ACC', 'blue').add('f', 48.6, 50.4, R(50, 8, 62, 30, 3)).add('f', 18, 20, R(18, 8, 0, 129, 3))
k.body('RING', 'metal').add('f', 47, 52, [f"{R(30, 16, 0, 40, 5)} - {R(22, 8, 0, 40, 2)}"], ec=1)

# ---- 布（中わた・雨よけ・網） ----
k = Kit('KIT_garment_box', 500, 500, 12, 3300)
b = k.body('', 'cloth', q=2.6).add('f', -4, 1, R(500, 500, r=16))
for i in range(5):
    b.add('f', .4, 6, rep(R(94, 94, r=20), [(-196 + 98 * i, -196 + 98 * j) for j in range(5)]), e=4.2)
k.body('BIND', 'dark').add('f', -6, 3, f"{R(500, 500, r=16)} - {R(486, 486, r=11)}", ec=1.4, sc=1.4)
k.body('ACC', 'blue').add('f', 2.4, 4, R(40, 16, 200, -236, 3))
k = Kit('KIT_garment_box@fab-rain', 500, 500, 2, 1800)
b = k.body('', 'cloth').add('f', -1, .3, R(500, 500, r=10))
k.body('TAPE', 'gray').add('f', .2, .7, [R(490, 14, 0, 60), R(14, 186, -90, 153), R(14, 304, 90, -95)])
k.body('HEM', 'dark').add('f', -1, 1, f"{R(500, 500, r=10)} - {R(478, 478, r=4)}", ec=.3)
k.body('SNAP', 'metal').add('f', .6, 1.7, rep(C(13), [(-238, -160 + 80 * i) for i in range(5)]), ec=.5)
k.body('BEAD', 'glass').add('f', .2, 2, rep(C(8), [(-30, 130), (40, 170), (150, 110), (-150, -40), (-40, -80), (10, 10), (160, -150), (-170, 190), (30, -170), (190, 190), (-140, -190), (150, 20)]), e=1.4)
k.body('ACC', 'blue').add('f', .6, 1.2, R(40, 16, 200, -226, 3))
k = Kit('KIT_garment_box@fab-mesh', 500, 500, 3, 2200)
k.body('', 'cloth').add('f', -1.5, 1.5, f"{R(500, 500, r=10)} - {R(470, 470, r=3)}", ec=.5, sc=.5)
for i in range(0, 34, 17):
    k.body('MESH', 'cloth', f'a{i}').add('f', 0, .9, rep(R(6, 472), [(-226.7 + 13.74 * (i + t), 0) for t in range(17)]))
    k.body('MESH', 'cloth', f'b{i}').add('f', -.9, 0, rep(R(472, 6), [(0, -226.7 + 13.74 * (i + t)) for t in range(17)]))
k.body('ACC', 'blue').add('f', 1.4, 2, R(40, 10, 200, -241, 3))

# ---- 手袋 ----
def glove(key, w, h, d, cuff='dark', tips=False, tris=3400):
    k = Kit(key, w, h, d, tris)
    sx, sz = w / 100, h / 30
    b = k.body('', 'cloth', q=1.5)
    b.add('z', -13 * sz, 13 * sz, R(80 * sx, 84, 6 * sx, 6, 24), e=10 * sz, s=10 * sz)
    fing = [(-22, -26, -84, 20), (-1, -28, -94, 21), (20, -26, -87, 20), (38.5, -20, -68, 17)]
    for x, y0, y1, fw in fing:
        b.add('z', -10 * sz, 10 * sz, S(((x + 2) * sx, y0), (x * sx, y1 + fw / 2), fw * sx), e=min(7.6 * sz, fw * sx * .4), s=min(7.6 * sz, fw * sx * .4))
    b.add('z', -10 * sz, 9 * sz, S((-14 * sx, 20), (-39 * sx, -20), 22 * sx, 19 * sx), e=7 * sz, s=7 * sz)
    b.add('z', -12 * sz, 12 * sz, R(70 * sx, 34, 6 * sx, 56, 10), e=8 * sz, s=8 * sz)
    k.body('CUFF', cuff).add('z', -14 * sz, 14 * sz, R(82 * sx, 34, 6 * sx, 83, 12), e=8 * sz, s=8 * sz)
    k.body('ACC', 'blue').add('z', -13 * sz, 13 * sz, R(73 * sx, 9, 6 * sx, 60, 4), e=7 * sz, s=7 * sz)
    k.body('KNUCKLE', 'rubber').add('z', 10 * sz, 14.6 * sz, [R(15, 24, x * sx, -13 if x < 30 else -8, 6) for x in (-20, 0, 20)] + [R(13, 20, 37 * sx, -6, 5)], e=1.8)
    if tips:
        k.body('TIP', 'metal').add('z', -10.4 * sz, 10.4 * sz, [S((-21.6 * sx, -70), (-22 * sx, -74.6), 20.6 * sx), S((-1 * sx, -80), (-1 * sx, -84), 21.6 * sx)], e=7.4 * sz, s=7.4 * sz)
    k.body('STITCH', 'gray').add('z', 12.2 * sz, 13.7 * sz, rep(R(1.4, 24, r=.5), [(-10 * sx, 22), (6 * sx, 24), (22 * sx, 22)]))
    return k


glove('KIT_glove_box', 100, 30, 200)
glove('KIT_glove_box@glv-touch', 100, 20, 190, tips=True)

# ---- ヘルメット ----
el = lambda w, d, y=0: EL(w, d, 0, y) if y else EL(w, d)
k = Kit('KIT_helmet_shell_box', 210, 150, 270, 4200)
sec = [(-60, 196, 254), (-34, 208, 268), (0, 206, 264), (32, 178, 230), (56, 130, 170), (70, 74, 98), (75, 16, 20)]
b = k.body('', 'white', q=.7).loft([(z, el(w, d)) for z, w, d in sec])
for x, w, y0, y1 in ((0, 15, -84, 70), (33, 14, -74, 60), (-33, 14, -74, 60), (64, 12, -52, 44), (-64, 12, -52, 44)):
    b.sub('z', 8 if abs(x) > 50 else 40 if abs(x) > 20 else 50, 80, [S((x, y0 + w), (x * .92, -12), w), S((x * .92, 12), (x, y1), w)])
k.body('VENT', 'rubber', q=.9).loft([(z - 4, el(w * .93, d * .93)) for z, w, d in sec[1:]])
k.body('FOAM', 'dark', q=.8).loft([(-68, el(186, 242)), (-56, el(197, 255))])
k.body('RIM', 'rubber', q=.8).add('z', -62, -57, f"{EL(202, 260)} - {EL(180, 236)}")
k.body('VISOR', 'dark').add('z', -48, -42, "path([-86, -84], arc([86, -84], through: [0, -152]), arc([-86, -84], through: [0, -118]))", ec=1.4, sc=1.4)
k.body('STRAP', 'dark').tube([(92, -34, -60), (60, -10, -75)], 8).tube([(-92, -34, -60), (-60, -10, -75)], 8).tube([(92, 34, -60), (60, 6, -75)], 8).tube([(-92, 34, -60), (-60, 6, -75)], 8)
k.body('ACC', 'blue', q=.7).loft([(-47, el(204.6, 264)), (-42, el(206.8, 266.6))])
k = Kit('KIT_helmet_shell_box@hel-work', 220, 160, 280, 4000)
sec = [(-52, 214, 250), (-24, 212, 248), (12, 198, 232), (44, 164, 192), (66, 112, 132), (76, 54, 64), (79, 14, 16)]
b = k.body('', 'white', q=.7).loft([(z, el(w, d, 6)) for z, w, d in sec])
b.add('z', -56, -50, "path([-107, 20], arc([-60, -112], through: [-104, -60]), arc([60, -112], through: [0, -140]), arc([107, 20], through: [104, -60]), arc([-107, 20], through: [0, 134]))", ec=1.6, sc=1.6)
for x, w in ((0, 20), (30, 11), (-30, 11)):
    s_ = 1 if x == 0 else .93
    b.raw(f"sketch rg{abs(x)}{'m' if x < 0 else 'p'} on yz({n(x - w / 2)}) {{ a = path([{n(-104 * s_)}, -10], arc([{n(116 * s_)}, -10], through: [6, {n(83.6 * s_ if x == 0 else 78)}]), line([{n(80 * s_)}, -10]), line([{n(-70 * s_)}, -10]), line([{n(-104 * s_)}, -10])) }}")
    b.raw(f"rh{abs(x)}{'m' if x < 0 else 'p'} = extrude(rg{abs(x)}{'m' if x < 0 else 'p'}, {n(w)})")
k.body('BAND', 'dark', q=.8).add('z', -74, -54, f"{EL(196, 230, 0, 6)} - {EL(186, 220, 0, 6)}")
k.body('KNOB', 'dark').cyl('f', 30, -132, -118, (0, -64), sc=2)
k.body('STRAP', 'dark').tube([(94, 0, -56), (56, -8, -79)], 8).tube([(-94, 0, -56), (-56, -8, -79)], 8)
k.body('ACC', 'blue', q=.7).loft([(-44, el(214.8, 251, 6)), (-34, el(214.4, 250.6, 6))])

# ---- 靴底 ----
sole = [(-30, 132), (30, 132), (40, 90), (31, 20), (48, -50), (47, -92), (18, -134), (-16, -134), (-47, -96), (-49, -54), (-36, 20), (-38, 90)]
sc_ = lambda f, g=None: P([(x * f, y * (g or f)) for x, y in sole], [n_ * 1 for n_ in (24, 24, 26, 40, 30, 26, 22, 22, 26, 30, 40, 26)])
k = Kit('KIT_shoe_sole_box', 100, 30, 270, 2800)
k.body('', 'white').add('z', -7, 10, sc_(1), e=2.6, s=1.6)
k.body('FOOTBED', 'cloth').add('z', 9, 15, sc_(.93, .965), e=3)
k.body('GROOVE', 'gray').add('z', -.6, 1, sc_(1.006, 1.002))
k.body('TREAD', 'rubber').add('z', -11, -6.6, sc_(.985, .994))
lug = [(x, y) for y in range(-116, 120, 17) for x in (-30, -10, 10, 30) if abs(x) < (22 if -6 < y < 50 else 31)]
lg = k.body('LUG', 'rubber')
for i in range(0, len(lug), 14):
    lg.add('z', -15, -10.6, rep(P([(-8, -4), (0, -7), (8, -4), (8, 2), (0, -1), (-8, 2)]), lug[i:i + 14]))
k.body('ACC', 'blue').add('f', 130, 135.4, R(24, 6, 1, 3, 2)).add('z', 14.8, 15.6, S((0, 70), (0, 96), 13))
