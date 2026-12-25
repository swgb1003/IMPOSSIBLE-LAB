# 調理と温度の部品、見る・読む部品（2026-12-25、部品 200 種類）
from pd import *

# ================= 調理・温度 =================
# ---- 電熱プレート ----
k = Kit('KIT_hot_plate_cylinder', 180, 40, 180, 2800, u='xz')
k.body('', 'white', q=.4).rev('z', [(0, -15), (84, -15), (90, -9), (90, 6), (86, 11), (0, 11)], r=[0, 4, 6, 3, 4, 0])
k.body('PLATE', 'dark', q=.4).rev('z', [(0, 10), (76, 10), (76, 18), (73, 20), (0, 20)], r=[0, 0, 1.4, 1.6, 0]).rev('z', [(60, 19.2), (61.4, 19.2), (61.4, 21), (60, 21)], cut=True).rev('z', [(42, 19.2), (43.4, 19.2), (43.4, 21), (42, 21)], cut=True).rev('z', [(24, 19.2), (25.4, 19.2), (25.4, 21), (24, 21)], cut=True)
k.body('RIM', 'metal', q=.4).rev('z', [(75.6, 10), (81, 10), (80, 14.6), (75.6, 14.6)], r=.8)
k.body('KNOB', 'dark').cyl('f', 17, 84, 90, (0, -3), ec=2)
k.body('MARK', 'paper').add('f', 89.6, 90.4, R(1.6, 6, 0, 1.6, .5))
k.body('LAMP', 'orange').cyl('f', 5, 85, 88.6, (19, -3), ec=1)
k.body('ACC', 'blue', q=.4).rev('z', [(89.4, -12 + 5), (90.5, -7), (90.5, -4.6), (89.4, -4.6)]).sub('f', 60, 100, R(66, 30, 0, -5))
k.body('FOOT', 'rubber').add('z', -20, -14, rep(C(17), ringp(4, 132, 45)), sc=1.6)

k = Kit('KIT_hot_plate_cylinder@hpl-usb', 100, 20, 100, 2200, u='xz')
k.body('', 'dark', q=.45).rev('z', [(0, -8), (46, -8), (50, -4), (50, 5), (48, 8), (0, 8)], r=[0, 3, 3, 2, 2, 0])
k.body('PLATE', 'glass', q=.45).rev('z', [(0, 7), (42, 7), (42, 10), (0, 10)], r=[0, 0, .8, 0])
k.body('ACC', 'blue', q=.45).add('z', 7.6, 8.5, f"{C(92)} - {C(88)}")
k.body('BUTTON', 'paper').add('z', 9.6, 10.3, f"{C(8, 0, -33)} - {C(6, 0, -33)}").add('z', 9.6, 10.3, R(1, 3, 0, -31))
k.body('CABLE', 'rubber').cyl('f', 5, -50, -46, (0, -1), sc=.8).cyl('f', 8, -49.6, -45, (0, -1), sc=1)
k.body('FOOT', 'rubber').add('z', -10, -7.6, rep(C(11), ringp(4, 74, 45)), sc=.8)

# ---- IH コイル ----
k = Kit('KIT_induction_coil_cylinder', 200, 45, 200, 4600, u='xz')
k.body('', 'dark', q=.4).add('z', -10, -5, f"{C(200)} - {C(44)} - {spin(R(34, 9, 72, 0, 4), 8, 45)}", ec=1, sc=1)
k.body('FERRITE', 'rubber').add('z', -18, -10, spin(R(62, 14, 62, 0, 1), 8), sc=1)
cw = k.body('COIL', 'copper', q=.8)
for i in range(13):
    r = 32 + 4.7 * i
    cw.rev('z', [(r, -5.2), (r + 4.1, -5.2), (r + 4.1, -1.4), (r, -1.4)], r=1.4)
k.body('GLASS', 'screen', q=.4).cyl('z', 194, 16, 22.5, ec=1)
k.body('POST', 'white').add('z', -6, 16.4, rep(C(9), ringp(4, 188, 45)), ec=.6, sc=.6)
k.body('ACC', 'blue', q=.4).add('z', 22.2, 22.9, [f"{C(168)} - {C(164)}", f"{C(60)} - {C(57)}"])
k.body('SENSOR', 'white').cyl('z', 22, -8, 14, ec=2)
k.body('LEAD', 'copper').curve([(33, 0, -3), (24, -12, -8), (20, -50, -20), (18, -84, -21), (18, -98, -20)], 5).curve([(93, 0, -3), (92, -24, -8), (70, -66, -20), (34, -86, -21), (28, -96, -20)], 5)

# ---- 蒸気発生器 ----
k = Kit('KIT_steam_maker_box', 120, 160, 120, 3200, z=(-40, 20))
k.body('', 'white', q=.6).add('z', -76, 34, R(118, 118, r=22), e=3, s=5)
k.body('TOP', 'dark').add('z', 34, 50, R(112, 112, r=20), e=7)
k.body('NOZZLE', 'metal', q=.7).rev('z', [(0, 46), (15, 46), (13, 56), (9, 66), (9, 78), (7, 80), (0, 80)], r=[0, 1, 4, 3, 1, .8, 0]).sub('z', 74, 81, C(10))
k.body('CAP', 'gray').cyl('z', 32, 48, 57, (32, -30), ec=2).add('z', 56, 59, R(22, 5, 32, -30, 2), ec=.8)
k.body('GAUGE', 'glass').add('f', 58, 60, S((-36, -56), (-36, 14), 12), ec=.6)
k.body('WATER', 'water').add('f', 57.6, 59.4, S((-36, -56), (-36, -14), 8))
k.body('MARK', 'dark', flat='f').add('f', 58.6, 59.3, [R(7, 1.4, -24, -52 + 16 * i) for i in range(5)])
k.body('KNOB', 'dark').cyl('f', 26, 57, 58.8, (24, -10), ec=.8).add('f', 58, 60, R(5, 21, 24, -10, 2), ec=.6)
k.body('LAMP', 'orange').cyl('f', 6, 58, 60, (24, 16), ec=1)
k.body('ACC', 'blue').add('z', 31.6, 34.4, f"{R(119, 119, r=22.4)} - {R(110, 110, r=18)}")
k.body('FOOT', 'rubber').add('z', -80, -74, rep(C(17), corners(44, 44)), sc=1.4)

# ---- かき混ぜる部品 ----
k = Kit('KIT_stirrer_cylinder', 180, 200, 180, 3600)
k.body('', 'dark', q=.6).rev('z', [(0, 46), (30, 46), (34, 52), (34, 82), (24, 98), (0, 100)], r=[0, 2, 4, 14, 14, 0])
k.body('BUTTON', 'paper', q=.8).cyl('z', 17, 96, 99.6, ec=1.4)
k.body('SHAFT', 'metal', q=.8).cyl('z', 12, -26, 47).cyl('z', 25, -36, -20, ec=3, sc=3)
arm3 = k.body('ARM', 'metal')
pad3 = k.body('PADDLE', 'gray')
for i in range(3):
    a = math.radians(90 + 120 * i)
    c, s = math.cos(a), math.sin(a)
    arm3.curve([(c * 8, s * 8, -28), (c * 40, s * 40, -36), (c * 68, s * 68, -64), (c * 74, s * 74, -88)], 7)
    pad3.raw(f"frame w{i} = place(origin: [{n(c * 72)}, {n(s * 72)}, -99.6], z: [0, 0, 1], x: [{n(-s * .8 + c * .6)}, {n(c * .8 + s * .6)}, 0])").raw(f"sketch ws{i} on w{i} {{ a = {S((-17, 0), (17, 0), 6)} }}").raw(f"wb{i} = extrude(ws{i}, 24)").raw(f"wr{i} = fillet(edges(wb{i}.end, wb{i}.sides), 2)")
k.body('ACC', 'blue', q=.6).rev('z', [(33, 56), (34.8, 56), (34.8, 61), (33, 61)])
k.body('SEAM', 'rubber', q=.6).rev('z', [(28, 44), (31, 44), (31, 47), (28, 47)])

k = Kit('KIT_stirrer_cylinder@stq-whisk', 45, 220, 45, 4400, z=(20, 80))
k.body('', 'white', q=.6).rev('z', [(0, 8), (10, 8), (15, 20), (17, 56), (16, 94), (11, 108), (0, 110)], r=[0, 2, 14, 40, 16, 7, 0])
k.body('SHAFT', 'metal').cyl('z', 7, -26, 9)
wr = k.body('WIRE', 'metal', q=1.2)
for i in range(4):
    a = math.radians(45 * i)
    c, s = math.cos(a), math.sin(a)
    wr.curve([(c * r, s * r, z + i * .9) for r, z in ((2.4, -20), (9, -44), (20.4, -78), (17, -98), (0, -108.6), (-17, -98), (-20.4, -78), (-9, -44), (-2.4, -20))], 1.7)
k.body('BAND', 'dark').cyl('z', 9.4, -32, -18, ec=1, sc=1)
k.body('BUTTON', 'dark').add('f', 13, 17.8, S((0, 58), (0, 72), 12), ec=1.4)
k.body('ACC', 'blue', q=.6).rev('z', [(11.6, 14), (14.6, 14), (15.4, 18), (12, 18)])

k = Kit('KIT_stirrer_cylinder@stq-mag', 110, 45, 110, 2800, u='xz')
k.body('', 'white', q=.6).rev('z', [(0, -20), (50, -20), (54.6, -16), (52, 8), (0, 8)], r=[0, 4, 4, 3, 0])
k.body('PLATE', 'metal', q=.45).rev('z', [(0, 7), (47, 7), (47, 12), (45, 14), (0, 14)], r=[0, 0, 1, 1, 0])
k.body('BAR', 'paper').add('x', -14, 14, C(7, 0, 17.6), ec=3, sc=3).add('x', -1.6, 1.6, C(8, 0, 17.6))
k.body('KNOB', 'dark').cyl('f', 17, 48, 55, (0, -5), ec=1.6)
k.body('MARK', 'paper').add('f', 54.6, 55.3, R(1.6, 6, 0, -1, .5))
k.body('ACC', 'blue', q=.45).add('z', 13.6, 14.4, f"{C(70)} - {C(67)}")
k.body('FOOT', 'rubber').add('z', -22.5, -19, rep(C(12), ringp(4, 78, 45)), sc=1)

# ---- 鍋・内鍋 ----
k = Kit('KIT_pot_cylinder', 190, 110, 190, 4000, u='xz', z=(-36, 26))
k.body('', 'metal', q=.32).rev('z', [(0, -55), (76, -55), (84, -46), (84, 48), (88, 52), (88, 54), (85, 55), (82.4, 52), (82.4, -45), (75, -52.6), (0, -52.6)], r=[0, 9, 9, 3, 1, .5, 1, 2, 8, 8, 0])
k.body('BASE', 'dark', q=.4).rev('z', [(0, -55.6), (68, -55.6), (70, -54), (0, -54)], r=[0, .6, 0, 0])
for i, s in enumerate((-1, 1)):
    k.body('HANDLE', 'metal', sub='lr'[i]).tube([(s * 82, -24, 24), (s * 94, -22, 26), (s * 94, 22, 26), (s * 82, 24, 24)], 7.4, bend=9)
    lo, hi = sorted((s * 83, s * 87))
    k.body('PLATE', 'metal', sub='lr'[i]).add('x', lo, hi, [R(16, 17, y, 24, 5) for y in (-24, 24)], ec=1, sc=1)
k.body('SCALE', 'dark').add('f', -82.9, -82, [R(12, 1.2, 0, -30 + 15 * i) for i in range(5)])
k.body('ACC', 'blue', q=.4).rev('z', [(83.6, 36), (84.5, 36), (84.5, 39), (83.6, 39)])

k = Kit('KIT_pot_cylinder@pot-inner', 170, 100, 170, 3000, u='xz', z=(-20, 30))
k.body('', 'dark', q=.32).rev('z', [(0, -50), (42, -50), (70, -34), (77, -8), (77, 45), (85, 48), (85, 50), (76, 50), (74.6, 45), (74.6, -7), (68, -32), (41, -47.6), (0, -47.6)], r=[0, 20, 24, 20, 3, .6, .8, 1.4, 6, 18, 22, 18, 0])
k.body('SCALE', 'paper').add('f', -75.4, -74.2, [R(14 if i % 2 == 0 else 8, 1.4, 0, -10 + 9 * i) for i in range(6)])
k.body('ACC', 'blue', q=.35).rev('z', [(76.6, 34), (77.5, 34), (77.5, 37), (76.6, 37)])
k.body('LIP', 'metal', q=.35).rev('z', [(84, 47.4), (85.4, 47.4), (85.4, 50), (84, 50)], r=.4)

# ---- 温度を保つ部品 ----
k = Kit('KIT_thermostat_box', 50, 50, 60, 2800)
k.body('', 'white').add('f', -28, 14, R(50, 50, r=7), e=2.4, s=1.6)
k.body('RING', 'metal', q=.7).rev('f', [(20.6, 13), (23, 13), (23, 16), (20.6, 16)], r=.6)
k.body('MARK', 'dark').add('f', 13.6, 14.6, [tn(R(1.2 if i % 2 else 1.8, 3.4 if i % 2 else 5, 0, 18), a) for i, a in enumerate(range(-120, 121, 24))])
k.body('KNOB', 'dark', q=.7).add('f', 13.6, 27, f"{C(29)} - {spin(R(2, 1.6, 14.8, 0), 20)}", ec=1.6).cyl('f', 23, 26, 30, ec=1.6)
k.body('ACC', 'blue').add('f', 29.6, 30.5, tn(R(2.6, 10, 0, 6, 1), 40))
k.body('TERM', 'copper').add('f', -30, -27.6, rep(R(5, 1), [(-13, 10), (13, 10), (-13, -10), (13, -10)]))
k.body('LAMP', 'orange').cyl('f', 4, 13, 15.2, (19.6, -19.6), ec=.8)

k = Kit('KIT_thermostat_box@tms-disc', 24, 16, 16, 2000)
k.body('', 'dark', q=.7).cyl('z', 15, -3, 5, ec=.6, sc=.4)
k.body('CAP', 'metal', q=.7).rev('z', [(0, -8), (7, -8), (8, -7), (8, -2.6), (0, -2.6)], r=[0, .8, .6, 0, 0])
k.body('FLANGE', 'metal').add('z', -4, -3, f"{S((-9, 0), (9, 0), 6)} + {C(15)} - {rep(C(2.6), [(-9.6, 0), (9.6, 0)])}")
k.body('TERM', 'copper').add('z', 4, 8, rep(R(.9, 4.6, r=.2), [(-4, 0), (4, 0)]), ec=.3).add('z', 4.6, 5.6, rep(R(4, 5, r=.6), [(-4, 0), (4, 0)]))
k.body('ACC', 'blue', q=.7).rev('z', [(7.2, 1), (7.8, 1), (7.8, 2.4), (7.2, 2.4)])
k.body('PRINT', 'paper', flat='f').add('f', 7, 7.7, R(6, .6, 0, -.6))

k = Kit('KIT_thermostat_box@tms-digital', 75, 35, 85, 2800)
k.body('', 'dark').add('f', -38, 34, R(70, 30, r=2.4), sc=1)
k.body('BEZEL', 'dark').add('f', 33.6, 42.5, R(75, 35, r=4), e=2.4)
k.body('SCREEN', 'screen').add('f', 42.2, 42.9, R(40, 21, -12, 0, 2))
seg = lambda x, z, on, h=12, w=6.4, t=1.4: [R(w, t, x, z + h / 2) if 'a' in on else '', R(w, t, x, z) if 'g' in on else '', R(w, t, x, z - h / 2) if 'd' in on else ''] + [R(t, h / 2 - .8, x + sx * w / 2, z + sz * h / 4) if c in on else '' for c, sx, sz in (('f', -1, 1), ('b', 1, 1), ('e', -1, -1), ('c', 1, -1))]
k.body('DIGIT', 'orange', flat='f').add('f', 42.8, 43.1, [x for x in seg(-22, 0, 'abc') + seg(-12, 0, 'afgcd') + seg(-2, 0, 'abcdef') if x])
k.body('KEY', 'gray').add('f', 42, 43.6, rep(R(9, 6, r=1.6), [(17, 7), (29, 7), (17, -5), (29, -5)]), ec=.6)
k.body('ACC', 'blue').add('f', 42.2, 43, R(22, 2, 23, 14, .8))
k.body('CLIP', 'white').add('x', 34.6, 37, R(44, 10, 4, 0, 2), ec=1).add('x', -37, -34.6, R(44, 10, 4, 0, 2), sc=1)
k.body('TERM', 'copper').add('f', -40, -37.6, rep(C(4), [(-28 + 8 * i, 5) for i in range(8)]))
k.body('BLOCK', 'leaf').add('f', -42.5, -37, R(66, 9, 0, -6, 1))

# ---- 蓄熱・保冷 ----
k = Kit('KIT_heat_store_box', 160, 24, 110, 2600)
k.body('', 'white').sculpt([melt([slab(R(146, 96, r=18), 17, round=8), ball([0, 0, 0], [142, 92, 22])])], tris=620)
k.body('SEAL', 'gray').add('z', -1, 1, f"{R(160, 110, r=9)} - {R(140, 90, r=14)}")
k.body('CRIMP', 'dark').add('z', -1.2, 1.2, [R(1, 104, s * (74.6 + 2.4 * i), 0) for s in (-1, 1) for i in range(2)])
k.body('LABEL', 'paper').sculpt([ball([0, 0, .3], [142, 92, 22.6]), "keep(" + slab(R(84, 46, 0, 0, 6), 30, at=[0, 0, 14]) + ", blend: 0.4)"], tris=160)
k.body('ACC', 'blue').add('z', 9.6, 11.6, [f"path([0, 15], spline([[-10, 1], [-11, -7], [0, -14], [11, -7], [10, 1], [0, 15]]))"], ec=.3)
k = Kit('KIT_heat_store_box@hst-brick', 200, 60, 100, 1800, own=True)
k.body('', 'tape').add('z', -30, 30, R(200, 100, r=3), e=2.4, s=2.4).sub('z', 25, 31, R(140, 56, 0, 0, 10)).sub('f', -60, 60, [C(13, -60, -6), C(13, 0, -6), C(13, 60, -6)])
k.body('CORE', 'dark').add('f', -46, 46, [C(13.2, x, -6) for x in (-60, 0, 60)])
k.body('ACC', 'blue').add('z', 24.6, 25.8, R(70, 7, 0, 0, 2))
k = Kit('KIT_heat_store_box@hst-28', 250, 12, 180, 3600)
k.body('', 'cloth').sculpt([slab(R(238, 168, r=10), 5, round=2)] + [ball([-98 + 39.2 * i, -63 + 42 * j, 0], [40, 43, 11.4]) for i in range(6) for j in range(4)], blend=3, tris=1500)
k.body('HEM', 'dark').add('z', -1.8, 1.8, f"{R(250, 180, r=14)} - {R(236, 166, r=9)}", ec=.8, sc=.8)
k.body('ACC', 'blue').add('z', 1.4, 2.6, R(34, 9, 100, -81, 2), ec=.4)

k = Kit('KIT_ice_pack_box', 170, 25, 120, 2600, own=True)
k.body('', 'blue').sculpt([melt([slab(R(150, 102, r=22), 17, round=8), ball([0, 0, 0], [148, 98, 24]), ball([-38, 18, 2], [60, 50, 23]), ball([42, -14, 1], [70, 60, 24])], blend=6)], tris=760)
k.body('SEAL', 'paper').add('z', -1, 1, f"{R(170, 120, r=10)} - {R(146, 98, r=18)}")
k.body('PRINT', 'paper').sculpt([ball([0, 0, .7], [149, 99, 25.4]), "keep(" + melt([slab(tn(R(4, 34, r=1.6), a), 30, at=[0, 0, 15]) for a in (0, 60, 120)] + [slab(tn(R(3, 11, -4.4, 12, 1.2), a), 30, at=[0, 0, 15]) for a in range(0, 360, 60)], blend=.2) + ", blend: 0.3)"], tris=420)
k.body('ACC', 'blue').add('z', .8, 1.6, R(60, 5, 0, -54, 1.6))
k = Kit('KIT_ice_pack_box@icp-hard', 260, 25, 200, 3000, own=True)
k.body('', 'blue').add('z', -12.5, 12.5, R(260, 200, r=16), e=4, s=4).sub('z', 9.6, 13, rep(R(44, 44, r=7), gridp(4, 3, 56, 56, -8, 0))).sub('z', -13, -9.6, rep(R(44, 44, r=7), gridp(4, 3, 56, 56, -8, 0)))
k.body('CAP', 'paper', q=.7).add('x', 124, 130, C(20, 62, 0), ec=2)
k.body('PRINT', 'paper').add('z', 9.4, 10.4, rep(f"({R(3, 26, r=1.2)} + {tn(R(3, 26, r=1.2), 60)} + {tn(R(3, 26, r=1.2), 120)})", gridp(4, 3, 56, 56, -8, 0)))
k.body('ACC', 'blue').add('f', 99.4, 100.6, R(80, 6, 0, 0, 2))

# ---- 換気フード ----
k = Kit('KIT_range_hood_box', 600, 250, 450, 2600, x=(-120, 120))
k.body('', 'metal', q=.6).loft([(-84, R(598, 448, r=4)), (10, R(270, 260, 0, 60, 4))]).add('z', -125, -83, R(600, 450, r=4), sc=1).add('z', 8, 118, R(268, 258, 0, 60, 4)).sub('z', -126, -96, R(570, 420, r=3))
k.body('FILTER', 'metal').add('z', -108, -100, [f"{R(270, 380, s * 142, 0, 6)} - {R(250, 360, s * 142, 0, 3)}" for s in (-1, 1)]).add('z', -106, -102, [R(5, 366, s * 142 - 114 + 19 * i, 0) for s in (-1, 1) for i in range(13)])
k.body('INNER', 'dark').add('z', -99, -96, R(568, 418))
k.body('PANEL', 'dark').add('f', 224, 226, R(180, 26, 0, -104, 6), ec=.6)
k.body('KEY', 'paper').add('f', 225.6, 226.6, [f"{C(13, -60 + 30 * i, -104)} - {C(10, -60 + 30 * i, -104)}" for i in range(5)])
k.body('ACC', 'blue').add('f', 224.4, 225.8, R(590, 3, 0, -86.6, 1))
k.body('DUCT', 'metal', q=.7).cyl('z', 150, 116, 125, (0, 60), ec=1)
k = Kit('KIT_range_hood_box@rhd-cone', 200, 150, 200, 2600, z=(-20, 40))
k.body('', 'white', q=.45).rev('z', [(98, -75), (100, -73), (96, -66), (62, -30), (42, 0), (35, 30), (35, 60), (32.6, 60), (32.6, 30), (39.6, -1), (59.6, -32), (93, -67)], r=[.6, 1, 6, 20, 20, 14, 0, 0, 14, 20, 20, 4])
k.body('MESH', 'dark', q=.7).add('z', -44, -41.6, [f"{C(d)} - {C(d - 4)}" for d in (150, 118, 86, 54, 22)] + [spin(R(76, 3, 38, 0), 8)])
k.body('CUFF', 'dark', q=.6).rev('z', [(32, 52), (38, 52), (38, 72), (36, 75), (32, 75)], r=[0, 1, 2, 1, 0])
k.body('JOINT', 'dark').cyl('x', 17, -46, 46, (0, 40), ec=2, sc=2)
k.body('ACC', 'blue', q=.45).rev('z', [(97, -71), (100, -71), (99.4, -68.4), (97, -68.4)])

# ================= 見る・読む =================
# ---- レンズ ----
LENSP = lambda r, e, m: [(0, -m)] + [(r * math.sin(a), -e - (m - e) * (1 - (math.sin(a)) ** 2)) for a in [math.pi / 2 * i / 6 for i in range(1, 7)]] + [(r * math.sin(a), e + (m - e) * (1 - (math.sin(a)) ** 2)) for a in [math.pi / 2 * i / 6 for i in range(6, 0, -1)]] + [(0, m)]
k = Kit('KIT_lens_cylinder', 75, 12, 75, 2600, u='xz')
k.body('GLASS', 'glass', q=.35).rev('z', LENSP(34.2, 1.4, 5.6))
k.body('', 'metal', q=.35).rev('z', [(33, -5), (36.4, -5), (37.5, -4), (37.5, 4), (36.4, 5), (33, 5), (34.4, 3), (34.4, -3)], r=[.4, .8, .8, .8, .8, .4, .3, .3])
k.body('RING', 'dark', q=.35).rev('z', [(31.8, 2.6), (33.6, 2.6), (33.6, 5.2), (32.6, 5.2)], r=.3)
k.body('ACC', 'blue', q=.35).rev('z', [(37, -1.2), (37.85, -1.2), (37.85, 1.2), (37, 1.2)])
k.body('SCREW', 'dark').cyl('f', 3, 36.6, 38.2, (0, 2.8), ec=.3)
k = Kit('KIT_lens_cylinder@lns-10', 25, 10, 25, 2200, u='xz')
k.body('GLASS', 'glass', q=.5).rev('z', LENSP(9, 1, 3.8))
k.body('', 'dark', q=.5).add('z', -5, 5, f"{C(24.6)} - {C(17.4)} - {spin(R(1.4, 1, 12.5, 0), 28)}", ec=.7, sc=.7)
k.body('RING', 'metal', q=.5).rev('z', [(8, 2.4), (9.6, 2.4), (9.6, 5.2), (8.8, 5.2)], r=.2)
k.body('ACC', 'blue', q=.5).add('z', 4.7, 5.3, f"{C(22.6)} - {C(20.8)}")

# ---- 鏡 ----
k = Kit('KIT_mirror_box', 150, 210, 4, 1700, own=True, u='xy', x=(-50, 50), z=(-80, 80))
k.body('', 'white').add('f', -2, 1.4, f"{R(150, 210, r=9)}", ec=.6, sc=.6)
k.body('MIRROR', 'metal').add('f', 1.2, 1.9, R(142, 202, r=6))
k.body('ACC', 'blue').add('f', 1.3, 2.05, R(20, 1.6, 0, -102.6, .6))
k.body('HOLE', 'dark').add('f', -2.2, -1.6, rep(C(6), [(-60, 90), (60, 90)]))
k = Kit('KIT_mirror_box@mir-round', 300, 300, 40, 2600, own=True, u='xy')
k.body('', 'orange', q=.35).rev('f', [(141, -6), (149, -6), (150, -2), (147, 6), (138, 9), (136, 7)], r=[2, 3, 3, 4, 2, 1])
k.body('MIRROR', 'metal', q=.3).rev('f', [(0, 20), (40, 19), (84, 15.4), (120, 10), (139, 6), (139, 2), (0, 2)], r=[0, 200, 200, 120, .4, 0, 0])
k.body('BACK', 'dark', q=.5).cyl('f', 280, -6, 3, sc=2).cyl('f', 60, -14, -5, sc=2)
k.body('CLAMP', 'metal').add('f', -20, -13, R(40, 40, r=8), sc=1.4).add('f', -20, -12, [f"{C(26, 0, 0)}"])
k.body('ACC', 'blue', q=.4).rev('f', [(148.4, -4), (150.4, -4), (150.4, -1), (149, -1)])

# ---- 光を広げる板 ----
k = Kit('KIT_diffuser_box', 297, 210, 3, 1700, u='xy', x=(-120, 120), z=(-76, 76))
k.body('', 'paper').add('f', -1.4, 1.2, R(291, 204, r=6), ec=.4, sc=.4)
k.body('EDGE', 'gray').add('f', -1.5, 1.5, f"{R(297, 210, r=8)} - {R(287, 200, r=5)}", ec=.4, sc=.4)
k.body('CLIP', 'metal').add('f', -1.6, 1.9, [R(20, 9, s * 100, t * 101, 2) for s in (-1, 1) for t in (-1, 1)], ec=.3)
k.body('SCREW', 'dark').add('f', 1.7, 2.3, [C(4, s * 100, t * 101) for s in (-1, 1) for t in (-1, 1)], ec=.2)
k.body('ACC', 'blue').add('f', 1.3, 1.7, R(60, 1.6, 0, -102.6, .6))
k = Kit('KIT_diffuser_box@dfs-strip', 300, 18, 12, 1500, u='yz', x=(-130, 130))
k.body('', 'paper', q=.7).add('x', -147, 147, f"({mv(EL(20, 17.4), 3.6, 0)} - {mv(EL(17, 14.6), 3.6, 0)}) & {R(12, 18)}")
k.body('BASE', 'metal').add('x', -147, 147, f"{R(3, 17.4, 4.4, 0, .6)}")
k.body('CAP', 'white').add('x', 146, 150, f"{mv(EL(20.4, 18), 3.6, 0)} & {R(12, 18)}", ec=.8).add('x', -150, -146, f"{mv(EL(20.4, 18), 3.6, 0)} & {R(12, 18)}", sc=.8)
k.body('ACC', 'blue').add('x', 143.4, 145, f"({mv(EL(20.4, 17.9), 3.6, 0)} - {mv(EL(17, 14.6), 3.6, 0)}) & {R(12, 18)}")
k = Kit('KIT_diffuser_box@dfs-film', 300, 200, 1, 900, own=True, u='xy', x=(-120, 120), z=(-70, 70))
k.body('', 'paper').add('f', -.4, .4, f"{R(300, 200, r=3)} - {P([(118, 101), (151, 101), (151, 72)])}")
k.body('CORNER', 'gray').add('f', .3, 1, P([(119, 99.4), (149, 73), (126, 78)], [1, 1, 5]))
k.body('ACC', 'blue').add('f', .38, .62, [R(292, 1.2, 0, -96), R(1.2, 170, -146, -12)])

# ---- 色フィルター ----
k = Kit('KIT_color_filter_cylinder', 60, 4, 60, 1800, u='xz')
k.body('GLASS', 'orange', q=.4).cyl('z', 55, -1, 1)
k.body('', 'dark', q=.4).add('z', -2, 1.4, f"{C(60)} - {C(54)} - {spin(R(1.4, 1.2, 30.2, 0), 48)}", ec=.3, sc=.3).add('z', 1.2, 2, f"{C(57)} - {C(53.4)}")
k.body('ACC', 'blue', q=.5).add('z', 1.3, 1.55, f"{C(59)} - {C(57.6)}")
k.body('PRINT', 'paper', flat='z').add('z', 1.9, 2.06, [mv(R(1.2, .8), 27.6 * math.cos(math.radians(a)), 27.6 * math.sin(math.radians(a))) for a in range(60, 121, 6)])
k = Kit('KIT_color_filter_cylinder@cfl-uv', 60, 4, 60, 1800, u='xz')
k.body('GLASS', 'glass', q=.4).cyl('z', 55, -1, 1)
k.body('', 'dark', q=.4).add('z', -2, 1.4, f"{C(60)} - {C(54)} - {spin(R(1.4, 1.2, 30.2, 0), 48)}", ec=.3, sc=.3).add('z', 1.2, 2, f"{C(57)} - {C(53.4)}")
k.body('ACC', 'blue', q=.5).add('z', 1.3, 1.55, f"{C(59)} - {C(57.6)}")
k = Kit('KIT_color_filter_cylinder@cfl-set', 80, 8, 80, 2800, u='xz')
k.body('', 'dark', q=.4).add('z', -1.8, 1.8, f"{C(80)} - {rep(C(22), ringp(6, 52))} - {C(5)}", ec=.5, sc=.5)
for i, m in enumerate(('red', 'orange', 'yellow', 'leaf', 'water', 'blue')):
    x, y = ringp(6, 52)[i]
    k.body('F' + str(i + 1), m).cyl('z', 22.4, -.7, .7, (x, y))
k.body('RIM', 'metal', q=.6).add('z', 1.4, 2.6, rep(f"({C(25)} - {C(21.6)})", ringp(6, 52)), ec=.3)
k.body('PIN', 'metal').cyl('z', 9, -4, 4, ec=.8, sc=.8)
k.body('ACC', 'blue', q=.5).add('z', 1.6, 2.1, f"{C(79)} - {C(76.6)}")

# ---- 光ファイバー ----
k = Kit('KIT_optical_fiber_cylinder', 90, 20, 90, 3400, u='xz')
k.body('', 'paper', q=.9).helix(80, 3.5, 4.6, 3, (0, 0, -8))
k.body('TIE', 'dark').add('f', -3, 3, rep(R(7, 19.6, 0, 0, 2.4), [(-40, 0), (40, 0)]))
k.body('END', 'metal').curve([(28, -28, 8), (18, -36, 8), (4, -40, 8)], 4.6)
k.body('LED', 'dark').tube([(4, -40, 8), (-9, -41, 8)], 7)
k.body('ACC', 'blue').tube([(-1, -40.4, 8), (-3.6, -40.6, 8)], 7.7)
k = Kit('KIT_optical_fiber_cylinder@ofb-star', 60, 300, 60, 4800)
fb = k.body('', 'clear', q=2.4)
tip = []
for i, (r, m) in enumerate(((0, 1), (9, 6), (18, 11), (27, 15))):
    for j in range(m):
        a = math.radians(360 / m * j + i * 21)
        h = 148 - r * r * .16 + (j * 37 % 13) - 9
        fb.curve([(r * .13 * math.cos(a), r * .13 * math.sin(a), -112), (r * .24 * math.cos(a), r * .24 * math.sin(a), -20), (r * .62 * math.cos(a), r * .62 * math.sin(a), h * .55), (r * math.cos(a), r * math.sin(a), h)], 1)
        tip.append([r * math.cos(a), r * math.sin(a), h])
k.body('TIP', 'light').sculpt([ball(p, 3) for p in tip], blend=.2, tris=700)
k.body('FERRULE', 'metal', q=.8).rev('z', [(0, -134), (6, -134), (6, -108), (4.6, -104), (0, -104)], r=[0, .6, 1, .8, 0])
k.body('BASE', 'dark', q=.6).rev('z', [(0, -150), (26, -150), (28, -146), (22, -134), (9, -128), (0, -128)], r=[0, 2, 2, 6, 3, 0])
k.body('ACC', 'blue', q=.6).rev('z', [(25.4, -143), (27.6, -143), (26, -140), (24, -140)])
k = Kit('KIT_optical_fiber_cylinder@ofb-guide', 10, 200, 10, 900, u='xz', z=(-80, 80))
k.body('', 'paper', q=.6).cyl('z', 10, -92, 100, ec=1)
k.body('CAP', 'metal', q=.7).rev('z', [(0, -100), (4.6, -100), (5.3, -99), (5.3, -84), (0, -84)], r=[0, .5, .5, .3, 0])
k.body('ACC', 'blue', q=.7).rev('z', [(4.9, -90), (5.5, -90), (5.5, -87), (4.9, -87)])


# ---- 点字表示 ----
def braille(key, w, h, d, cells, tris):
    k = Kit(key, w, h, d, tris)
    k.body('', 'dark').add('z', -h / 2, h / 2 - 2, R(w, d, r=min(5, w * .16)), e=min(2, h * .1), s=1)
    pw = min(w - 8, cells * 6.4 + 3)
    k.body('PANEL', 'white').add('z', h / 2 - 2.6, h / 2 - 1.2, R(pw, min(16, d * .5), 0, d * .16, 1.6), ec=.4)
    pat = ['110100', '100000', '111000', '101100', '100110', '011010', '110110', '010110', '101010', '110010']
    pins, down = [], []
    for c in range(cells):
        x0 = (c - (cells - 1) / 2) * (pw - 3) / max(1, cells)
        for q_ in range(6):
            p = (x0 + (-1.15 if q_ < 3 else 1.15), d * .16 + 2.4 - 2.4 * (q_ % 3))
            (pins if pat[c % 10][q_] == '1' else down).append(p)
    k.body('PIN', 'paper').add('z', h / 2 - 1.6, h / 2, rep(C(1.5), pins), ec=.35)
    k.body('HOLE', 'gray').add('z', h / 2 - 1.5, h / 2 - 1.05, rep(C(1.5), down))
    ks = max(1, cells // 4)
    k.body('KEY', 'gray').add('z', h / 2 - 2.4, h / 2 - .4, [R(min(12, w / (ks + 1) * .7), 6, (i - (ks - 1) / 2) * w / (ks + 1), -d * .2, 2) for i in range(ks)], ec=.7)
    k.body('ACC', 'blue').add('z', h / 2 - 2.2, h / 2 - 1.5, R(w * .7, 1.4, 0, -d * .38, .5))
    if cells > 1:
        k.body('USB', 'metal').add('f', -d / 2 - .1, -d / 2 + 2, R(9, 3.4, 0, -h * .1, 1.6))
    k.body('FOOT', 'rubber').add('z', -h / 2 - .1, -h / 2 + 1, [R(min(8, w * .2), 5, s * w * .34, t * d * .34, 1.4) for s in (-1, 1) for t in (-1, 1)])


braille('KIT_braille_display_box', 90, 18, 60, 8, 3600)
braille('KIT_braille_display_box@brl-1', 24, 20, 30, 1, 1800)
braille('KIT_braille_display_box@brl-20', 180, 20, 90, 20, 4600)

# ---- 調光フィルム ----
k = Kit('KIT_dimming_film_box', 297, 210, 2, 1200, own=True, u='xy', x=(-130, 100), z=(-90, 90))
k.body('', 'glass').add('f', -.5, .5, R(297, 210, r=3))
k.body('SMART', 'paper').add('f', -.62, .62, B(-146, -20, -98, 102, 2))
k.body('BUS', 'copper').add('f', -.8, .8, R(286, 3, 0, 101.4), ec=.1)
k.body('ACC', 'blue').add('f', -.85, .85, [R(12, 7, -130, 100, 1), R(12, 7, -108, 100, 1)])
k.body('WIRE', 'red').curve([(-130, 0, 99), (-131, -1, 92), (-138, -1, 84), (-148, -1, 82)], 1.4)
k.body('WIRE2', 'rubber').curve([(-108, 0, 99), (-110, -1, 86), (-124, -1, 76), (-148, -1, 75)], 1.4)

# ---- ランプシェード ----
k = Kit('KIT_lampshade_cone', 250, 180, 250, 2600)
k.body('', 'paper', q=.35).rev('z', [(124, -89), (125, -89), (81, 89), (80, 89)])
k.body('TRIM', 'gray', q=.35).rev('z', [(122.4, -90), (125.4, -90), (124, -83), (121.6, -83)], r=.6).rev('z', [(79, 83), (82.4, 83), (81, 90), (78.4, 90)], r=.6)
k.body('RING', 'metal').add('z', 70, 73, [f"{C(44)} - {C(32)}", spin(R(66, 3.4, 50, 0), 3)], ec=.4, sc=.4)
k.body('SOCKET', 'dark').cyl('z', 34, 48, 74, ec=2, sc=2)
k.body('BULB', 'light').sculpt([ball([0, 0, 6], [58, 58, 58]), limb([[0, 0, 20], [0, 0, 48]], [42, 26])], tris=360)
k.body('ACC', 'blue', q=.35).rev('z', [(121.4, -78), (122.9, -78), (121.5, -72), (120, -72)])
k = Kit('KIT_lampshade_cone@lsd-metal', 200, 140, 200, 2800)
k.body('', 'metal', q=.35).rev('z', [(98, -70), (100, -70), (99, -60), (84, -20), (50, 14), (26, 34), (24, 56), (0, 56), (0, 54), (22, 54), (24, 33), (48.6, 12), (82, -21), (97, -60)], r=[.4, .6, 10, 40, 26, 12, 4, 0, 0, 3, 11, 25, 38, 9])
k.body('INNER', 'paper', q=.35).rev('z', [(94, -62), (95.6, -62), (81, -22), (47, 10.6), (23, 32), (22, 31), (46, 9.4), (79.6, -23)], r=[0, 0, 36, 24, 0, 0, 23, 35])
k.body('CAP', 'dark', q=.6).rev('z', [(0, 54), (25.6, 54), (25.6, 60), (14, 66), (8, 70), (0, 70)], r=[0, 1, 2, 3, 2, 0])
k.body('SOCKET', 'dark').cyl('z', 36, 10, 40, sc=2)
k.body('BULB', 'light').sculpt([ball([0, 0, -22], [56, 56, 56]), limb([[0, 0, -8], [0, 0, 16]], [40, 26])], tris=360)
k.body('ACC', 'blue', q=.35).rev('z', [(98.6, -69), (100.6, -69), (100.4, -65), (98.6, -65)])
k = Kit('KIT_lampshade_cone@lsd-paper', 300, 260, 300, 3600)
R0 = lambda z: 62 + 87 * math.sqrt(max(0, 1 - (z / 138) ** 2)) * (1 if abs(z) < 130 else .98)
zs = [-126 + 14 * i for i in range(19)]
pp = []
for i, z in enumerate(zs):
    pp.append((R0(z), z))
    if i < 18:
        pp.append((R0(z + 7) - 3.4, z + 7))
k.body('', 'paper', q=.6).rev('z', pp + [(r - 1.4, z) for r, z in pp[::-1]])
k.body('RIB', 'wood', q=.8).rev('z', [(R0(-126) - 2, -130), (R0(-126) + 2, -130), (R0(-126) + 2, -124), (R0(-126) - 2, -124)], r=1).rev('z', [(R0(126) - 2, 124), (R0(126) + 2, 124), (R0(126) + 2, 130), (R0(126) - 2, 130)], r=1)
k.body('FRAME', 'metal').add('z', 120, 123, [spin(R(96, 4, 48, 0), 3), C(40)])
k.body('SOCKET', 'dark').cyl('z', 32, 92, 121, sc=2)
k.body('BULB', 'light').sculpt([ball([0, 0, 56], [60, 60, 60]), limb([[0, 0, 70], [0, 0, 94]], [42, 27])], tris=360)
k.body('ACC', 'blue', q=.7).rev('z', [(R0(126) + 1.6, 126), (R0(126) + 2.6, 126), (R0(126) + 2.6, 128), (R0(126) + 1.6, 128)])

# ---- 文字の表示プレート ----
k = Kit('KIT_sign_plate_box', 210, 148, 3, 2200, u='xy')
k.body('', 'white').add('f', -1.5, .9, R(210, 148, r=9), ec=.4, sc=.4)
k.body('ACC', 'blue').add('f', .8, 1.25, [R(56, 128, -67, 0, 7)])
k.body('ICON', 'paper').add('f', 1.2, 1.5, [C(17, -67, 36), R(34, 9, -67, 19, 4), R(19, 38, -67, 4, 2), R(7, 34, -80.5, 6, 3), R(7, 34, -53.5, 6, 3), R(8.4, 44, -72.3, -28, 3), R(8.4, 44, -61.7, -28, 3)])
k.body('PRINT', 'dark', flat='f').add('f', .85, 1.25, [R(100, 13, 28, 44, 1), R(118, 7, 35, 18, 1), R(118, 7, 35, 2, 1), R(88, 7, 20, -14, 1), P([(-20, -46), (54, -46), (54, -34), (90, -51), (54, -68), (54, -56), (-20, -56)], 1.4)])
k.body('SCREW', 'metal').add('f', .8, 1.9, rep(C(6), corners(98, 67)), ec=.4)
k = Kit('KIT_sign_plate_box@sgn-glow', 200, 100, 2, 2000, own=True, u='xy')
k.body('', 'leaf').add('f', -1, .5, R(200, 100, r=5), ec=.2, sc=.2)
k.body('GLOW', 'light').add('f', .45, .8, [f"{B(-90, -14, -40, 40, 4)}", P([(4, 16), (52, 16), (52, 32), (88, 0), (52, -32), (52, -16), (4, -16)], 2)])
k.body('ICON', 'leaf').add('f', .75, 1, [C(13, -44, 26), ST([(-50, 14), (-56, -4), (-44, -18), (-52, -34)], 8), ST([(-56, -4), (-70, -10), (-80, -26)], 8), ST([(-50, 13), (-34, 6), (-26, -4)], 6), ST([(-51, 12), (-66, 14), (-74, 2)], 6)])
k.body('ACC', 'blue').add('f', .45, .8, R(80, 2.4, 45, -43, 1))
k = Kit('KIT_sign_plate_box@sgn-tactile', 100, 60, 4, 2600, u='xy')
k.body('', 'dark').add('f', -2, .6, R(100, 60, r=5), ec=.5, sc=.5)
k.body('ICON', 'paper').add('f', .5, 2, [P([(-40, 0), (-26, 16), (-26, 7), (-6, 7), (-6, -7), (-26, -7), (-26, -16)], 1), f"{R(20, 26, 15, 6, 2)} - {R(13, 19, 15, 6, 1)}", R(3, 3, 20, 6)], ec=.3)
dots = [(x + dx, -20 + dz) for i, x in enumerate(range(-20, 43, 8)) for dx, dz, on in ((0, 2.6, 1), (0, 0, i % 2), (0, -2.6, (i + 1) % 3), (2.6, 2.6, i % 3), (2.6, 0, (i // 2) % 2), (2.6, -2.6, i % 4 == 1)) if on]
k.body('DOT', 'paper').add('f', .4, 1.7, rep(C(1.7), dots), ec=.5)
k.body('ACC', 'blue').add('f', .5, .9, R(92, 1.4, 0, 26, .5))
