# 実験ゲート（開口 幅 3.0 m・高さ 2.75 m、2 階の通路の下に収まる）（2026-12-23）
# 原点＝床・手前の面の中央。前（-Y）が部屋の側
from labpd import *

O = 'polygon([[-1500, -10], [1500, -10], [1500, 2350], [1100, 2750], [-1100, 2750], [-1500, 2350]])'
k = LK('LAB_gate', 4200, 3390, 900, fine=(0.8, 0.5), tris=9000)
w = k.body('', 'casting')
w.add('f', -500, -40, B(-2100, 2100, 0, 3385, 10) + ' - offset(' + O + ', 150)', e=6)
f = k.body('FRAME', 'dark')
f.add('f', -700, 0, 'offset(' + O + ', 145) - offset(' + O + ', 0)', ec=10)
f.sub('f', -30, 10, 'offset(' + O + ', 92) - offset(' + O + ', 60)')
for z in (300, 900, 1500, 2100):                    # 枠の補強
    f.add('f', -20, 26, [B(-1650, -1590, z, z + 200, 6), B(1590, 1650, z, z + 200, 6)], ec=4)
k.body('GLOW', 'warm').add('f', -30, -14, 'offset(' + O + ', 90) - offset(' + O + ', 62)')
k.body('GLOWIN', 'cyan').add('f', -260, -240, 'offset(' + O + ', 1) - offset(' + O + ', -12)')
b = k.body('BOLT', 'steel')
b.add('f', 25, 36, rep(NG(6, 22), [(sx * 1620, z + d) for sx in (-1, 1) for z in (300, 900, 1500, 2100) for d in (45, 155)]), ec=1.5)
v = k.body('VENT', 'black')
v.add('f', -42, -38.6, rep(S((-120, 0), (120, 0), 9), [(sx * 1870, 420 + i * 24) for sx in (-1, 1) for i in range(12)]))
k.body('PAD', 'black').add('f', -41, -14, R(150, 260, -1870, 1280, 12), e=6)
k.body('SCREEN', 'monitor').add('f', -15, -13.4, R(120, 120, -1870, 1330, 4))
k.body('KEYS', 'alu').add('f', -15, -10, rep(R(30, 22, r=4), gridp(3, 2, 40, 32, -1870, 1212)), ec=1)
k.body('STRIPE', 'amber').add('f', -41, -38.4, [P([(1700 + i * 60, 150), (1730 + i * 60, 150), (1790 + i * 60, 210), (1760 + i * 60, 210)]) for i in range(5)] + [P([(-2090 + i * 60, 150), (-2060 + i * 60, 150), (-2000 + i * 60, 210), (-2030 + i * 60, 210)]) for i in range(5)])
k.body('TEXT', 'dark', flat='f').add('f', -41, -38.2, T('EXPERIMENT GATE', 54, 0, 2976, font='bold'))

k = LK('LAB_gate_door', 1500, 2760, 160, fine=(0.6, 0.5), tris=2600)      # 右の扉（左は裏返す）。x=0 が合わせ目
HALF = 'polygon([[3, 0], [1500, 0], [1500, 2350], [1100, 2750], [3, 2750]])'
d = k.body('', 'dark')
d.add('f', -60, 40, HALF, ec=5)
d.sub('f', 26, 60, ['polygon([[90, 1500], [1380, 1500], [1380, 2300], [1050, 2630], [90, 2630]], corner: 14)', B(90, 1380, 130, 620, 14)])
p = k.body('PLATE', 'casting')
p.add('f', 39, 52, 'polygon([[60, 700], [1420, 700], [1420, 1420], [420, 1420], [60, 1060]], corner: 8)', ec=4)
k.body('RIBS', 'black').add('f', 20, 34, [B(130 + i * 78, 160 + i * 78, 170, 580, 4) for i in range(16)])
k.body('GLOW', 'cyan').add('f', 25, 31, ST([(150, 2200), (700, 2200), (930, 1970), (1330, 1970)], 10))
k.body('SEAL', 'black').add('f', -50, 44, B(-3, 6, 0, 2750))
k.body('SCREW', 'steel').screws('f', 51, [(110, 760), (1370, 760), (1370, 1360), (470, 1360), (110, 1040)], 22, slot=False)
k.body('TEXT', 'dark', flat='f').add('f', 51, 53.4, T('01', 330, 1100, 880, font='bold'))
