# 実験で使う道具（2026-12-24、D-106）。発明の部品ではなく、実験場に置く物。CourseLabController.Dress が、決まった寸法の箱・円柱をこの形に替える
# 本体を部品の素材で塗る物（障害物・目標・印）は own を付けない（ぶつかったときに色を変えるため）
from pd import *

SIDES = {'f': ((0, -1, 0), (1, 0, 0)), 'b': ((0, 1, 0), (-1, 0, 0)), 'x': ((1, 0, 0), (0, 1, 0)), 'w': ((-1, 0, 0), (0, -1, 0))}


def printed(k, name, mat, side, at, shapes, thick=.4):
    """面に刷る（外から見て文字が裏返らない向き）。at は中心から面までの距離。"""
    z, x = SIDES[side]
    b = k.body(name, mat, sub=side, flat=side)
    b.raw(f"frame fp = place(origin: {pt([c * at for c in z])}, z: {pt(z)}, x: {pt(x)})").raw(f"sketch sp on fp {{ a = {' + '.join(shapes)} }}").raw(f"bp = extrude(sp, {n(thick)})")

# ---- 障害物（オレンジの安全ドラム） ----
k = Kit('KIT_prop_drum_cylinder', 240, 700, 240, 2600, u='xz', z=(-60, 60))
b = k.body('', 'orange', q=.5).rev('z', [(0, -322), (106, -322), (106, -196), (101, -188), (101, -68), (98, -60), (98, 60), (95, 68), (95, 196), (92, 204), (92, 316), (74, 346), (0, 346)], r=[0, 0, 3, 3, 3, 3, 3, 3, 3, 3, 14, 10, 0])
k.body('BAND', 'white', q=.5).rev('z', [(96, -176), (101.8, -176), (101.8, -82), (96, -82)]).rev('z', [(90, 82), (95.8, 82), (95.8, 182), (90, 182)])
k.body('BASE', 'rubber', q=.5).rev('z', [(0, -350), (120, -350), (120, -334), (110, -318), (0, -318)], r=[0, 2, 4, 3, 0])
k.body('GRIP', 'dark').tube([(-44, 0, 338), (-44, 0, 366), (44, 0, 366), (44, 0, 338)], 15, bend=12)

# ---- 目標の柱（頭の青い輪が目印） ----
k = Kit('KIT_prop_target_cylinder', 240, 1000, 240, 2600, u='xz', z=(-380, 200))
k.body('', 'blue', q=.6).rev('z', [(0, 330), (62, 330), (74, 342), (74, 486), (62, 500), (0, 500)], r=[0, 4, 6, 6, 6, 0])
k.body('POLE', 'metal', q=.6).cyl('z', 34, -486, 334)
k.body('BASE', 'dark', q=.6).rev('z', [(0, -500), (120, -500), (120, -490), (112, -482), (30, -480), (24, -452), (0, -452)], r=[0, 1.6, 3, 3, 6, 3, 0])
k.body('RING', 'white', q=.6).rev('z', [(70, 398), (75, 398), (75, 430), (70, 430)])
k.body('CLAMP', 'dark', q=.7).rev('z', [(16, 306), (30, 306), (40, 326), (40, 334), (16, 334)], r=[0, 2, 3, 0, 0])

# ---- 坂の板（すべり止めの付いた板と、黄色い端） ----
k = Kit('KIT_prop_ramp_box', 2000, 40, 1000, 2200, u='y', x=(-900, 900), y=(-440, 440), own=True)
k.body('', 'gray').add('z', -20, 15, R(2000, 1000, r=3), ec=1)
k.body('GRIP', 'rubber').add('z', 14.6, 17.6, rep(R(28, 900, r=8), [(-880 + 80 * i, 0) for i in range(23)]))
k.body('RAIL', 'metal').add('z', -20, 24, [R(2000, 22, 0, 489, 3), R(2000, 22, 0, -489, 3)], ec=2)
k.body('EDGE', 'yellow').add('z', 14.6, 18, [R(46, 950, 972, 0), R(46, 950, -972, 0)], ec=.8)
k.body('BOLT', 'metal').screws('z', 14.8, [(x, y) for x in (-930, 930) for y in (-400, 0, 400)], 16)

# ---- 荷物（段ボール箱。中に重り） ----
k = Kit('KIT_prop_crate_box', 300, 300, 300, 1100, own=True, x=(-60, 60), y=(-60, 60), z=(-60, 40))
b = k.body('', 'carton').add('z', -150, 150, R(300, 300, r=4), e=2.4, s=2.4).sub('z', 148.6, 151, R(310, 1.2)).sub('z', -151, -148.6, R(310, 1.2))
k.body('TAPE', 'tape').add('z', 149.4, 150.7, R(300.8, 50)).add('x', 149.4, 150.7, R(50, 84, 0, 108.5)).add('x', -150.7, -149.4, R(50, 84, 0, 108.5))
up = lambda x: P([(x - 15, 6), (x, 26), (x + 15, 6), (x + 6, 6), (x + 6, -24), (x - 6, -24), (x - 6, 6)])
for f in 'fbxw':
    printed(k, 'PRINT', 'dark', f, 150, [up(76), up(114), R(66, 2.4, 95, -32), T('TEST LOAD', 16, -52, 40 if f in 'xw' else 92), R(116, 1.6, -52, 32 if f in 'xw' else 84)])
for f in 'fw':
    printed(k, 'LABEL', 'white', f, 150, [R(96, 66, -72, -84, 1)], .5)
    printed(k, 'TEXT', 'dark', f, 150.2, [R(50, 7, -90, -64), R(80, 2, -72, -78), R(80, 2, -72, -85), R(56, 2, -84, -92), R(34, 14, -94, -106), R(20, 20, -40, -102)], .6)

# ---- 水たまり（浅いゴムのトレーに張った水） ----
k = Kit('KIT_prop_pool_cylinder', 1400, 40, 1100, 2400, u='y', own=True)
k.body('', 'rubber', q=.5).add('z', -20, 20, f"{EL(1400, 1100)} - {EL(1340, 1040)}", ec=5)
k.body('BED', 'dark', q=.5).add('z', -20, -14, EL(1344, 1044))
k.body('WATER', 'water', q=.5, flat='z').add('z', 6, 14, EL(1344, 1044))

# ---- 段差の台 ----
k = Kit('KIT_prop_platform_box', 1200, 200, 1200, 1600, u='xz', z=(-60, 50), own=True)
k.body('', 'wood').add('z', 76, 98, R(1192, 1192, r=5), ec=1)
k.body('SKIRT', 'gray').add('z', -96, 78, R(1168, 1168, r=4))
k.body('POST', 'metal').add('z', -100, 78, rep(R(44, 44, r=4), corners(577, 577)))
k.body('NOSE', 'yellow').add('z', 66, 100, f"{R(1200, 1200, r=6)} - {R(1150, 1150, r=2)}", ec=2)
k.body('GRIP', 'rubber').add('z', 97.4, 99.6, rep(R(1040, 16, r=7), [(0, y) for y in (-470, -430, 430, 470)]))

# ---- 床の印（始まり・終わり・落とす所）：輪の色が印の色 ----
k = Kit('KIT_prop_pad_cylinder', 900, 10, 900, 1700, u='xz')
k.body('', 'blue', q=.5).add('z', -5, 4.6, f"{C(900)} - {C(812)}", ec=2.4)
k.body('MAT', 'rubber', q=.5).add('z', -5, 3.4, C(816))
k.body('MARK', 'white', q=.6, flat='z').add('z', 2, 3.8, [f"{C(420)} - {C(404)}", R(150, 9, 0, 0), R(9, 150, 0, 0)])

# ---- 花壇の土と苗、縁の板 ----
k = Kit('KIT_prop_soil_box', 1000, 120, 600, 7000, u='y', own=True)
k.body('', 'soil').add('z', -60, 46, R(1000, 600), ec=6)
import random
rnd = random.Random(4)
k.body('CLOD', 'soil').add('z', 42, 53, rep(NG(6, 22), [(rnd.uniform(-480, 480), rnd.uniform(-280, 280)) for _ in range(46)]), ec=4)
lf = k.body('LEAF', 'leaf', q=2.4)
for i in range(15):
    x0, y0 = -400 + 200 * (i % 5) + rnd.uniform(-24, 24), -190 + 190 * (i // 5) + rnd.uniform(-22, 22)
    for j in range(6):
        a = math.radians(60 * j + rnd.uniform(-18, 18)); L, tilt = rnd.uniform(56, 92), rnd.uniform(34, 66)
        c, s, ct, st_ = math.cos(a), math.sin(a), math.cos(math.radians(tilt)), math.sin(math.radians(tilt)); f = f"lf{i}{j}"
        lf.raw(f"frame {f} = place(origin: [{n(x0)}, {n(y0)}, 44], z: {pt((-c * st_, -s * st_, ct))}, x: {pt((c * ct, s * ct, st_))})")
        lf.raw(f"sketch {f}s on {f} {{ a = path([4, 0], arc([{n(L)}, 0], through: [{n(L * .6)}, {n(L * .27)}]), arc([4, 0], through: [{n(L * .6)}, {n(-L * .27)}])) }}").raw(f"{f}e = extrude({f}s, 1.6)")
k = Kit('KIT_prop_board_box', 100, 100, 100, 200, x=(-40, 40), y=(-40, 40), z=(-40, 40), own=True)
k.body('', 'wood').add('z', -50, 50, R(100, 100, r=6), e=4, s=4)
# 床の縁の金具・床に貼った線・道しるべの丸い印
k = Kit('KIT_prop_strip_box', 100, 100, 100, 200, x=(-30, 30), y=(-30, 30), z=(-30, 30), own=True)
k.body('', 'metal').add('z', -50, 50, R(100, 100, r=12), e=16, s=2)
k = Kit('KIT_prop_tape_box', 100, 10, 100, 100, own=True)
k.body('', 'yellow').add('z', -5, -2, R(100, 100))
k = Kit('KIT_prop_dot_box', 60, 6, 60, 160, own=True)
k.body('', 'yellow').add('z', -3, -1.6, C(58))

# ---- 風の計器（回る 4 つの椀） ----
k = Kit('KIT_prop_windmeter_cylinder', 50, 1600, 50, 3000, u='xz', z=(-700, 600), own=True)
k.body('', 'metal', q=.8).cyl('z', 20, -790, 740)
k.body('BASE', 'dark', q=.7).rev('z', [(0, -800), (150, -800), (150, -792), (140, -786), (26, -784), (18, -760), (0, -760)], r=[0, 1.4, 3, 3, 5, 2, 0])
k.body('HEAD', 'white', q=.8).rev('z', [(0, 690), (24, 690), (24, 742), (15, 752), (0, 752)], r=[0, 3, 4, 3, 0])
hb = k.body('HUB', 'dark', q=.8).rev('z', [(0, 752), (12, 752), (12, 782), (7, 792), (0, 792)], r=[0, 1, 3, 2, 0])
hb.cyl('x', 5, -62, 62, (0, 772)).cyl('f', 5, -62, 62, (0, 772))
cup = lambda s: [(0, s * 26), (12, s * 23), (22, s * 14), (27, 0), (25, 0), (20.4, s * 13), (11, s * 21), (0, s * 24)]
k.body('CUP', 'dark', q=.9).rev('f', cup(1), at=(72, 772)).rev('f', cup(-1), at=(-72, 772)).rev('x', cup(1), at=(72, 772)).rev('x', cup(-1), at=(-72, 772))
k.body('ACC', 'blue', q=.8).rev('z', [(22, 712), (24.6, 712), (24.6, 722), (22, 722)])

# ---- 目の高さの印（画面を見る人の目の位置に置くカメラ） ----
k = Kit('KIT_prop_eyestand_cylinder', 40, 1600, 40, 2600, u='xz', z=(-700, 600), own=True)
k.body('', 'metal', q=.8).cyl('z', 20, -790, 742)
k.body('BASE', 'dark', q=.7).rev('z', [(0, -800), (150, -800), (150, -792), (140, -786), (26, -784), (18, -760), (0, -760)], r=[0, 1.4, 3, 3, 5, 2, 0])
k.body('BODY', 'white').add('f', -30, 26, R(96, 62, 0, 772, 14), e=6, s=6)
k.body('LENS', 'dark', q=.7).cyl('f', 46, -46, -28, (0, 772), sc=3)
k.body('GLASS', 'screen', q=.7).cyl('f', 34, -47, -44, (0, 772))
k.body('ACC', 'blue', q=.7).add('f', -34, -29, f"{C(54, 0, 772)} - {C(44, 0, 772)}")

# ---- 細い柱（スマホ・計器を載せる） ----
k = Kit('KIT_prop_pole_cylinder', 40, 1000, 40, 1400, u='xz', z=(-420, 420), own=True)
k.body('', 'metal', q=.8).cyl('z', 22, -490, 494)
k.body('BASE', 'dark', q=.7).rev('z', [(0, -500), (130, -500), (130, -492), (120, -486), (28, -484), (19, -458), (0, -458)], r=[0, 1.4, 3, 3, 5, 2, 0])
k.body('HEAD', 'dark', q=.8).rev('z', [(0, 474), (18, 474), (20, 480), (20, 500), (0, 500)], r=[0, 1, 2, 1.4, 0])

# ---- スマートフォン ----
k = Kit('KIT_prop_phone_box', 75, 150, 9, 1700, own=True)      # 画面は後ろ（操作パネルの側から見える向き）
k.body('', 'dark').add('f', -4.4, 4.5, R(75, 150, r=11), e=1.6, s=1.6)
k.body('SCREEN', 'screen').add('f', -4.6, -4.2, R(70, 145, r=9))
k.body('BACK', 'gray').add('f', 4.2, 4.6, R(70, 145, r=9))
printed(k, 'UI', 'light', 'b', 4.4, [T('10:00', 14, 0, 38), R(34, 2, 0, 28, 1)] + [R(11, 11, x, y, 3) for x in (-22.5, -7.5, 7.5, 22.5) for y in (-36, -54)], .35)
k.body('CAM', 'dark').add('f', 4.4, 6.4, R(28, 28, 17, 55, 7), e=1)
k.body('LENS', 'glass', q=.8).add('f', 6, 7, rep(C(10), [(11, 61), (23, 49)]))

# ---- 間の壁（布張りのついたて） ----
k = Kit('KIT_prop_partition_box', 1000, 800, 60, 1800, u='z', x=(-440, 440), z=(-300, 340), own=True)
k.body('', 'cloth').add('f', -13, 13, R(956, 716, 0, 20), e=3, s=3)
k.body('FRAME', 'metal').add('f', -17, 17, f"{R(1000, 760, 0, 20, 8)} - {R(948, 708, 0, 20, 3)}", ec=2, sc=2)
k.body('LEG', 'metal').add('z', -394, -350, rep(R(30, 24, r=3), [(-460, 0), (460, 0)]))
k.body('FOOT', 'dark').add('z', -400, -386, rep(R(56, 300, r=8), [(-460, 0), (460, 0)]), ec=2)
k.body('SEAM', 'dark').add('f', -13.6, 13.6, R(2, 706, 0, 20))

# ---- 掃除する床（木目の床板） ----
k = Kit('KIT_prop_floor_box', 1000, 6, 1000, 700, own=True)
b = k.body('', 'wood').add('z', -3, 3, R(1000, 1000), ec=.4)
b.sub('z', 2.2, 3.4, [R(1010, 1.6, 0, y) for y in range(-375, 400, 125)] + [R(1.6, 125, x, y) for x, y in ((-210, -437), (260, -312), (-60, -187), (340, -62), (-300, 62), (120, 187), (-160, 312), (300, 437))])
k = Kit('KIT_prop_crumb_box', 10, 10, 10, 90, own=True)
k.body('', 'soil', q=3).add('z', -5, 4, P([(-4.4, -1.6), (-1.4, -4.6), (3.4, -3.8), (4.8, .6), (1.8, 4.4), (-3.4, 3.4)]), ec=1.8, sc=1)
k = Kit('KIT_prop_stain_cylinder', 220, 3, 160, 900, own=True)
k.body('', 'stain', flat='z').add('z', -1.5, 1.2, [P([(-106, -8), (-92, 38), (-52, 58), (-20, 50), (18, 72), (62, 60), (84, 24), (104, 4), (88, -34), (52, -46), (30, -72), (-14, -62), (-44, -70), (-84, -46)], 22), EL(20, 14, 96, 60), EL(12, 9, -96, 62), EL(9, 9, 74, -68)], ec=.8)

# ---- 部屋の空気の計器（両面に小さな画面） ----
k = Kit('KIT_prop_airmeter_cylinder', 180, 40, 180, 1900, own=True)
k.body('', 'white').add('f', -24, 24, R(170, 116, 0, 38, 18), e=8, s=8)
for f, lo, hi in (('f', 23.4, 24.6), ('b', -24.6, -23.4)):
    k.body('SCREEN', 'screen', sub=f).add('f', lo, hi, R(126, 62, 0, 50, 5))
    printed(k, 'UI', 'light', f, 24.6, [R(7, h, -48 + 14 * i, 28 + h / 2, 1) for i, h in enumerate((12, 20, 16, 28, 34, 24, 30, 38))])
    k.body('GRILL', 'dark', sub=f).add('f', lo, hi - (.3 if f == 'f' else -.3), rep(S((-20, 0), (20, 0), 3), [(0, 4), (0, -3), (0, -10)]))
k.body('NECK', 'dark').cyl('z', 34, -22, -14, ec=2)

# ---- はかり・受け皿 ----
k = Kit('KIT_prop_scale_box', 260, 20, 260, 1300, own=True)
k.body('', 'white').add('z', -8, 8, R(260, 260, r=26), e=3, s=3)
k.body('PLATE', 'metal').add('z', 7, 10, R(236, 190, 0, -26, 18), ec=1)
k.body('SCREEN', 'screen').add('z', 7.6, 8.8, R(92, 30, 0, 100, 5))
k.body('UI', 'light', flat='z').add('z', 8.4, 9, [R(40, 4, 0, 94, 1), R(6, 6, 34, 103, 1)])
k.body('KEY', 'gray').add('z', 7.6, 9, rep(C(17), [(-86, 100), (86, 100)]), ec=.6)
k.body('FOOT', 'rubber').add('z', -10, -7, rep(C(24), corners(98, 98)))
k = Kit('KIT_prop_bowl_cylinder', 200, 50, 200, 1700, own=True)
k.body('', 'metal', q=.5).rev('z', [(0, -25), (52, -25), (64, -20), (94, 19), (104, 23), (104, 25), (93, 22), (62, -16.6), (51, -22), (0, -22)], r=[0, 2, 8, 6, .6, .6, 5, 7, 2, 0])

# ---- 棚（目標の高さの台） ----
k = Kit('KIT_prop_shelf_box', 800, 800, 500, 2400, u='xz', z=(-230, 340), own=True)
k.body('', 'wood').add('z', 374, 400, R(800, 500, r=6), e=2, s=2)
k.body('BOARD', 'wood').add('z', -300, -282, R(740, 440, r=4))
k.body('POST', 'metal').add('z', -392, 374, rep(f"{R(32, 32, r=3)}", corners(372, 222)))
k.body('BEAM', 'metal').add('f', 208, 236, [R(716, 28, 0, 358, 3), R(716, 24, 0, -314, 3)]).add('f', -236, -208, [R(716, 28, 0, 358, 3), R(716, 24, 0, -314, 3)]).add('x', 358, 386, [R(416, 28, 0, 358, 3), R(416, 24, 0, -314, 3)]).add('x', -386, -358, [R(416, 28, 0, 358, 3), R(416, 24, 0, -314, 3)])
k.body('FOOT', 'rubber').add('z', -400, -388, rep(R(36, 36, r=5), corners(372, 222)), sc=1.4)

# ---- 吊り上げの台の梁（左右に長い物と、前後に長い物） ----
sl = P([(-4.1, 21), (-4.1, 15.6), (-10, 15.6), (-10, 13), (-5.4, 8.4), (5.4, 8.4), (10, 13), (10, 15.6), (4.1, 15.6), (4.1, 21)])
k = Kit('KIT_prop_beam_box', 400, 40, 40, 900, u='yz', x=(-180, 180), own=True)
k.body('', 'metal', q=2).add('x', -197, 197, f"{R(40, 40, r=2.6)} - {spin(sl, 4)}")
k.body('CAP', 'dark', q=2).add('x', 197, 200, R(40, 40, r=2.6), ec=.8).add('x', -200, -197, R(40, 40, r=2.6), sc=.8)
k = Kit('KIT_prop_beamz_box', 40, 40, 400, 900, u='xy', y=(-180, 180), own=True)
k.body('', 'metal', q=2).add('f', -197, 197, f"{R(40, 40, r=2.6)} - {spin(sl, 4)}")
k.body('CAP', 'dark', q=2).add('f', 197, 200, R(40, 40, r=2.6), ec=.8).add('f', -200, -197, R(40, 40, r=2.6), sc=.8)
k = Kit('KIT_prop_column_cylinder', 60, 1000, 60, 1100, u='xz', z=(-440, 440), own=True)
k.body('', 'metal', q=2).add('z', -488, 500, f"{R(40, 40, r=2.6)} - {spin(sl, 4)}")
k.body('PLATE', 'dark').add('z', -500, -488, R(180, 180, r=10), ec=1.4)
k.body('BOLT', 'metal').screws('z', -488.2, corners(70, 70), 15)

# ---- 椅子（座面・背もたれ・脚） ----
k = Kit('KIT_prop_chairseat_box', 440, 40, 420, 1300, u='xz', own=True)
k.body('', 'wood').add('z', -4, 20, R(440, 420, r=46), e=7, s=5)
k.body('RAIL', 'metal').add('z', -20, -4, f"{R(388, 368, r=20)} - {R(340, 320, r=8)}", sc=1)
k = Kit('KIT_prop_chairback_box', 420, 480, 30, 1300, u='xz', z=(-60, 60), own=True)
k.body('', 'wood').add('f', -4, 12, R(420, 440, 0, 20, 46), e=5, s=5)
k.body('POST', 'metal').add('z', -240, 120, rep(R(26, 12, r=3), [(-150, 9), (150, 9)]), ec=1)
k.body('BOLT', 'metal').screws('f', 11.8, [(x, y) for x in (-150, 150) for y in (0, 90)], 15)
k = Kit('KIT_prop_chairleg_box', 35, 410, 35, 700, u='xz', z=(-150, 150), own=True)
k.body('', 'metal', q=.6).cyl('z', 26, -199, 205)
k.body('FOOT', 'rubber', q=.7).cyl('z', 33, -205, -186, s=2, e=3)

# ---- かばんの壁・丸めた紙くず ----
k = Kit('KIT_prop_bag_box', 100, 100, 100, 260, x=(-36, 36), y=(-36, 36), z=(-36, 36), own=True)
k.body('', 'cloth').add('z', -50, 50, R(100, 100, r=20), e=16, s=16)
k = Kit('KIT_prop_paper_sphere', 70, 70, 70, 700, own=True)
b = k.body('', 'white', q=3)
rnd = random.Random(11)
for i in range(7):
    u, v = rnd.uniform(-1, 1), rnd.uniform(0, 2 * math.pi); q = math.sqrt(1 - u * u); z = (q * math.cos(v), q * math.sin(v), u)
    a = (0, 0, 1) if abs(u) < .8 else (1, 0, 0); x = (a[1] * z[2] - a[2] * z[1], a[2] * z[0] - a[0] * z[2], a[0] * z[1] - a[1] * z[0]); l = math.sqrt(sum(c * c for c in x)); h = rnd.uniform(27, 33)
    b.raw(f"frame p{i} = place(origin: {pt([-c * h for c in z])}, z: {pt(z)}, x: {pt([c / l for c in x])})")
    b.raw(f"sketch q{i} on p{i} {{ a = {P([(rnd.uniform(17, 27) * math.cos(math.radians(60 * j + rnd.uniform(-14, 14))), rnd.uniform(17, 27) * math.sin(math.radians(60 * j + rnd.uniform(-14, 14)))) for j in range(6)])} }}").raw(f"e{i} = extrude(q{i}, {n(2 * h)}, draft: 9 deg)")
