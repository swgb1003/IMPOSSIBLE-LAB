# モーター（2026-12-22）
import os
from pd import *
TRIAL = os.path.join(os.path.dirname(__file__), '..', '..', 'part_kit_trial', 'design') + os.sep

# ---- DC モーター（缶・前のボス・軸・樹脂の後ろぶた・端子） ----
k = Kit('KIT_motor_cylinder', 28, 38, 28, 3200, z=(-8, 6))
b = k.body('', 'dark')
b.rev('z', [(0, -13.5), (13.7, -13.5), (13.7, 11.2), (0, 11.2)], r=[0, 0.4, 1.8, 0])
b.sub('x', -20, 20, [B(-4.2, 4.2, -11.5, -8.6, 1)])                                    # 後ろ寄りの風抜き
b.sub('z', 10.4, 12, [rep(S((-2.6, 0), (2.6, 0), 2.2), [(0, 9.3), (0, -9.3)])])
k.body('CAP', 'metal').rev('z', [(0, 11), (6.4, 11), (6.4, 12.7), (3.2, 12.7), (3.2, 13.4), (0, 13.4)], r=[0, 0, .4, 0, .2, 0])
k.body('CAP', 'metal', 'ring').rev('z', [(12.6, -9.6), (13.95, -9.6), (13.95, 5.2), (12.6, 5.2)])  # 磁束を通す外の輪
k.body('PLATE', 'dark').rev('z', [(0, -16.6), (12.9, -16.6), (13.3, -13.2), (0, -13.2)], r=[0, 1, 0, 0]) \
    .rev('z', [(0, -18.2), (4.6, -18.2), (4.6, -16), (0, -16)], r=[0, .4, 0, 0])
k.body('SHAFT', 'metal').cyl('z', 2.6, 13, 19, ec=.3).sub('z', 14.2, 19.2, B(-2, 2, .85, 2))
k.body('TERM', 'copper').add('z', -19, -16, rep(R(.8, 3.2, r=.3), [(-9.6, 0), (9.6, 0)]))
k.body('SCREW', 'dark').add('z', 11, 11.35, rep(C(2.5), [(7.8, 0), (-7.8, 0)]))
lb = k.body('LABEL', 'white')
lb.rev('z', [(13.7, -6.6), (14.0, -6.6), (14.0, 2.4), (13.7, 2.4)]).sub('f', -20, 6, R(40, 40)).sub('x', 9.6, 20, R(40, 40)).sub('x', -20, -9.6, R(40, 40))
k.body('TEXT', 'dark').rev('z', [(13.7, -5), (14.12, -5), (14.12, -4.2), (13.7, -4.2)]).rev('z', [(13.7, -3), (14.12, -3), (14.12, -.6), (13.7, -.6)]) \
    .sub('f', -20, 6, R(40, 40)).sub('x', 7.6, 20, R(40, 40)).sub('x', -20, -7.6, R(40, 40)).sub('f', 0, 20, B(-1.4, 20, -3.6, 1))

# ---- ギア付きモーター（細長い歯車箱＋モーター） ----
k = Kit('KIT_motor_cylinder-gear', 25, 60, 25, 3600, z=(-20, -8))
b = k.body('', 'dark').rev('z', [(0, -24), (11.9, -24), (11.9, 1), (0, 1)], r=[0, 1.4, .3, 0])
b.sub('x', -20, 20, B(-3.6, 3.6, -21.8, -19.4, 1))
g = k.body('GEAR', 'metal').rev('z', [(0, 1), (12.4, 1), (12.4, 21), (0, 21)], r=[0, .2, .9, 0])
g.rev('z', [(12.05, 5.6), (14, 5.6), (14, 6.1), (12.05, 6.1)], cut=True).rev('z', [(12.05, 15.2), (14, 15.2), (14, 15.7), (12.05, 15.7)], cut=True)
g.cyl('z', 7, 20, 23.4, (3.4, 0), e=.5).sub('z', 18.5, 21.5, rep(C(2.6), ringp(4, 17, 45)))
k.body('SHAFT', 'metal').cyl('z', 4, 22, 30, (3.4, 0), ec=.4).sub('z', 24, 31, B(1, 6, 1.35, 4))
k.body('CAP', 'dark').rev('z', [(0, -26.6), (11.2, -26.6), (11.5, -23.8), (0, -23.8)], r=[0, 1, 0, 0]).cyl('z', 7, -28, -26, s=.5)
k.body('TERM', 'copper').add('z', -30, -26, rep(R(.9, 3.4, r=.3), [(-7.6, 0), (7.6, 0)])).sub('x', -20, 20, C(1.2, 0, -28.6))
k.body('HOLE', 'dark').add('z', 20.6, 21.25, rep(C(2.3), ringp(3, 18.4, 90)))

# ---- ブラシレス（外側が回る。放射の肋と磁石の輪） ----
k = Kit('KIT_motor_cylinder-brushless', 30, 24, 30, 4200)
b = k.body('', 'dark')                                                                # 回る釣り鐘
b.rev('z', [(10.6, -4.6), (15, -4.6), (15, 7.2), (12.4, 9), (4.2, 9), (4.2, 7), (10.6, 7)], r=[0, .5, 1, .8, 0, 0, 0])
b.sub('z', 5, 12, spin(P([(5.6, -1.1), (12.2, -2.9), (12.2, 2.9), (5.6, 1.1)], .7), 8))
b.cyl('z', 9.4, 5.4, 9.6, ec=.4)
k.body('ACC', 'blue').rev('z', [(14.6, 1.6), (15.12, 1.6), (15.12, 2.9), (14.6, 2.9)])
k.body('BASE', 'dark').rev('z', [(0, -9.6), (13.2, -9.6), (13.2, -7.4), (9, -5), (0, -5)], r=[0, .5, .8, 0, 0]) \
    .add('z', -9.6, -7.2, spin(S((8, 0), (13.4, 0), 4.6), 4)).sub('z', -10, -6, [rep(C(2.6), ringp(4, 24.4))]).sub('z', -10, -8.2, rep(C(6.4), [(0, 0)]))
k.body('COIL', 'copper').add('z', -4.4, 4, spin(R(3.4, 2.6, 8.4, 0, .9), 12))
k.body('CORE', 'metal').rev('z', [(0, -5), (6.6, -5), (6.6, 4), (0, 4)]).add('z', -3.4, 3.2, spin(R(2, 3.9, 10, 0), 12))
k.body('SHAFT', 'metal').cyl('z', 4, 8, 12, ec=.5).cyl('z', 3, -12, -8, sc=.3).add('z', 9.4, 10.4, NG(6, 6.6))
k.body('WIRE', 'dark').tube([(8, 0, -8.6), (15, 0, -8.6)], 1.5).tube([(8, 2.2, -8.6), (14.8, 2.2, -8.6)], 1.5).tube([(8, -2.2, -8.6), (14.8, -2.2, -8.6)], 1.5)

# ---- 車輪の中に入るモーター（ハブモーター） ----
k = Kit('KIT_motor_cylinder-hub', 165, 60, 165, 4200)
t = k.body('', 'dark', q=.6).rev('z', [(66, -21), (76, -21), (80, -19), (82.5, -13), (82.5, 13), (80, 19), (76, 21), (66, 21)])
t.sub('z', -19, 19, spin(R(3, 2.4, 82.8, 0), 20))
h = k.body('HUB', 'metal', q=.7).rev('z', [(0, -17), (66.4, -17), (69, -13), (69, 13), (66.4, 17), (0, 17)])
h.rev('z', [(0, 16), (40, 16), (36, 21.5), (0, 21.5)], r=[0, 0, 2.5, 0]).rev('z', [(0, -16), (40, -16), (36, -21.5), (0, -21.5)], r=[0, 0, 2.5, 0])
h.sub('z', 15.6, 18, spin(S((46, 0), (60, 0), 8), 7)).sub('z', -18, -15.6, spin(S((46, 0), (60, 0), 8), 7))
k.body('SCREW', 'dark').add('z', 21, 22.6, rep(C(5.6), ringp(6, 56, 20))).add('z', -22.6, -21, rep(C(5.6), ringp(6, 56, 20)))
k.body('SHAFT', 'metal').cyl('z', 12, -30, 30, ec=1, sc=1).sub('z', 23, 31, [B(-7, 7, 4.6, 7), B(-7, 7, -7, -4.6)]).sub('z', -31, -23, [B(-7, 7, 4.6, 7), B(-7, 7, -7, -4.6)])
k.body('SHAFT', 'metal', 'nut').add('z', 21, 24.5, NG(6, 19), ec=.8).add('z', -24.5, -21, NG(6, 19), sc=.8)

# ---- 電動シリンダー ----
k = Kit('KIT_motor_cylinder-linear', 40, 220, 40, 3600, z=(-40, 35))
b = k.body('', 'dark')                                                                # 外筒（溝の入った押し出し材）
b.add('z', -78, 48, f"({C(23, 0, 5)} - {rep(R(2.6, 2.4, r=.6), [(11.6, 5), (-11.6, 5), (0, 16.6)])})")
b.add('z', 44, 54, C(26, 0, 5), ec=1.4).add('z', -92, -70, R(30, 36, 0, 0, 8), e=1.5, s=1.5)
b.add('x', -5, 5, C(14, 5, -98.4), ec=.6, sc=.6).add('z', -99, -90, R(9, 13, 0, 5)).sub('x', -9, 9, C(6.2, 5, -100))
k.body('ROD', 'metal').cyl('z', 11, 50, 101, (0, 5)).add('x', -5.4, 5.4, C(14, 5, 101), ec=.6, sc=.6).sub('x', -9, 9, C(6.2, 5, 102))
k.body('MOTOR', 'dark').rev('z', [(0, -74), (9.6, -74), (9.6, -24), (0, -24)], at=(0, -9.6), r=[0, .4, 2, 0])
k.body('RING', 'metal').rev('z', [(0, -70), (9.95, -70), (9.95, -44), (0, -44)], at=(0, -9.6))
k.body('SEAL', 'rubber').rev('z', [(5, 53), (8.6, 53), (7.2, 56.4), (5, 56.4)], at=(0, 5))
k.body('SCREW', 'metal').screws('z', -91.6 + 21.4, corners(11.2, 14.2), 4.4)
k.body('WIRE', 'dark').tube([(0, -12, -90), (0, -16, -98), (0, -16, -106)], 3.4, bend=3)

# ---- 四角いモーター（歯車箱つきの角形） ----
k = Kit('KIT_motor_box', 60, 60, 60, 3600, z=(-14, -6))
b = k.body('', 'white').add('z', -2, 18, R(54, 54, r=8), e=2.4, sc=.6)
b.sub('z', 16, 19, f"{R(46, 46, r=5)} - {R(43.6, 43.6, r=4)}")
b.add('z', 17, 21, C(24), ec=1)
k.body('CAN', 'dark').rev('z', [(0, -27), (22, -27), (22, -2), (0, -2)], r=[0, 2.4, 0, 0]).sub('x', -30, 30, rep(R(9, 2, r=.9), [(0, -22), (0, -18.6)]))
k.body('CAN', 'dark', 'cap').cyl('z', 12, -29, -26, s=.8)
k.body('SHAFT', 'metal').cyl('z', 8, 20, 30, ec=.8).sub('z', 23, 31, B(-5, 5, 2.8, 5)).rev('z', [(4, 20.6), (8, 20.6), (8, 21.6), (4, 21.6)])
k.body('HOLE', 'metal').screws('z', 17.8, corners(20, 20), 5.6)
k.body('TERM', 'copper').add('z', -30, -26, rep(R(1.2, 5, r=.4), [(-13, 0), (13, 0)]))
k.body('RING', 'metal').rev('z', [(0, -13), (22.5, -13), (22.5, -6), (0, -6)])

# ---- サーボ・ステッピング（試作で決めた形） ----
k = Kit('KIT_motor_box-servo', 40, 42, 20, 4700)
k.body('', 'dark').paste(TRIAL + 'servo_case.part.txt')
k.body('METAL', 'brass').paste(TRIAL + 'servo_metal.part.txt')
k.body('WHITE', 'white', 'horn').paste(TRIAL + 'servo_horn.part.txt')
k.body('WHITE', 'white', 'label', 'f').paste(TRIAL + 'servo_label.part.txt')
k.body('DARK', 'dark', 'print', 'f').paste(TRIAL + 'servo_print.part.txt')
k.body('DARK', 'dark', 'wire').paste(TRIAL + 'servo_wire_black.part.txt')
k.body('RED', 'red').paste(TRIAL + 'servo_wire_red.part.txt')
k.body('WHITE', 'white', 'wire').paste(TRIAL + 'servo_wire_white.part.txt')
k = Kit('KIT_motor_box-stepper', 42, 42, 48, 4600, z=(-4, 4), lie=True)
k.body('', 'dark').paste(TRIAL + 'step_stator.part.txt')
for p, m, c in (('cap_front', 'METAL', 'metal'), ('cap_rear', 'METAL', 'metal'), ('shaft', 'METAL', 'metal'), ('pins', 'BRASS', 'brass'), ('screws', 'DARK', 'dark'),
                ('print', 'DARK', 'dark'), ('connector', 'WHITE', 'white'), ('label', 'WHITE', 'white')):
    k.body(m, c, p, 'f' if p in ('print', 'label') else '').paste(TRIAL + f'step_{p}.part.txt')
