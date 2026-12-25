# 電源（電池・充電・発電・無線、2026-12-22）
from pd import *

# ---- リチウムポリマーのパック（保護フィルム・太い線と黄色い端子・測定用の白い端子） ----
k = Kit('KIT_battery_box', 55, 33, 112, 3200, x=(-14, 14), y=(-26, 32), z=(-6, 6))
b = k.body('', 'white').add('f', -55, 42, R(55, 33, r=3.4), e=1.6, s=1.6)
b.sub('f', 41, 43, f"{R(47, 26, r=2.4)} - {R(45.4, 24.4, r=2)}")
k.body('LABEL', 'dark', flat='z').add('z', 16, 16.6, R(47, 76, 0, 6, 2.4))
k.body('ACC', 'blue', flat='z').add('z', 16.2, 16.75, [R(47, 5, 0, -23), R(20, 3.4, -10, 32, 1)])
k.body('TEXT', 'white', flat='z').add('z', 16.2, 16.8, [T('LiPo', 13, 0, 4, font='sans'), R(30, 1.4, 0, -4), R(22, 1.4, -4, -8), R(26, 1.4, -2, -12)])
k.body('SIDE', 'dark', flat='x').add('x', 27, 27.8, R(76, 18, 6, 0, 2))
k.body('TAPE', 'orange').add('f', 40.6, 42.6, R(43, 8, 0, 6, 1))
k.body('WIRE', 'red').tube([(-12, -40, 3), (-12, -47, 3), (-6, -51, -2)], 4.6, bend=4)
k.body('WIRE2', 'rubber').tube([(12, -40, 3), (12, -47, 3), (4, -51, -2)], 4.6, bend=4).add('f', 42, 47, rep(C(1.6), [(18 + 1.9 * i, -6) for i in range(4)]))
k.body('PLUG', 'orange').add('f', 47, 56, P([(-9, -9), (7, -9), (7, 1), (-6, 1), (-9, -2)], 1), ec=.8, sc=.8).sub('f', 52, 57, [C(4.6, -5, -4), C(4.6, 3, -4)])
k.body('PIN', 'brass').add('f', 48, 54.6, [f"{C(3.6, -5, -4)} - {C(2, -5, -4)}", f"{C(3.6, 3, -4)} - {C(2, 3, -4)}"])
k.body('BAL', 'white').add('f', 46, 54, R(10.6, 6, 20.8, -6, .8), ec=.4).sub('f', 50, 55, R(8.6, 3.6, 20.8, -6, .3))

# ---- リン酸鉄リチウム（据え置きの角形） ----
k = Kit('KIT_battery_box@bat-lfp', 150, 95, 65, 3400, x=(-30, 30), y=(-12, 12), z=(-20, 14))
b = k.body('', 'white').add('z', -47.5, 30, R(147, 62, r=5), sc=1).add('z', 29.4, 36, R(150, 65, r=6), e=1.4).add('z', 35, 39, R(134, 50, r=5), ec=1)
b.sub('f', 30, 33, rep(R(1.6, 40, r=.7), [(x, -20) for x in (-64, -58, 58, 64)]))
k.body('TERM', 'metal').add('z', 36, 44, rep(R(16, 14, r=1.6), [(-56, -14), (56, -14)]), ec=.8).cyl('z', 9, 43, 47.5, (-56, -14), ec=1).cyl('z', 9, 43, 47.5, (56, -14), ec=1)
k.body('POS', 'red').rev('z', [(8, 38.6), (11.4, 38.6), (11.4, 41), (8, 41)], (56, -14), r=.6)
k.body('NEG', 'rubber').rev('z', [(8, 38.6), (11.4, 38.6), (11.4, 41), (8, 41)], (-56, -14), r=.6)
k.body('HANDLE', 'rubber').tube([(-44, 8, 36), (-40, 8, 43.6), (40, 8, 43.6), (44, 8, 36)], 7, bend=5)
k.body('LABEL', 'dark', flat='f').add('f', 30.6, 31.6, R(104, 48, 0, -8, 3))
k.body('ACC', 'blue', flat='f').add('f', 31, 31.75, [R(104, 6, 0, -29), R(6, 14, -40, 4, 2)])
k.body('TEXT', 'white', flat='f').add('f', 31, 31.8, [T('LiFePO4', 11, 6, -1), R(60, 1.8, -10, -9), R(44, 1.8, -18, -14), R(52, 1.8, -14, -19)])

# ---- 電動アシスト用（握り・鍵・残量ランプ） ----
k = Kit('KIT_battery_box@bat-ebike', 90, 90, 370, 3600, y=(-80, 120))
b = k.body('', 'dark').add('f', -185, 128, P([(-37, -45), (37, -45), (45, -30), (45, 26), (30, 45), (-30, 45), (-45, 26), (-45, -30)], 9), s=5)
b.add('f', 126, 146, P([(-35, -43), (35, -43), (43, -29), (43, 25), (29, 43), (-29, 43), (-43, 25), (-43, -29)], 9), ec=2)
b.sub('x', 41, 47, [rep(R(210, 2, r=.8), [(30, -12), (30, 0), (30, 12)])]).sub('x', -47, -41, [rep(R(210, 2, r=.8), [(30, -12), (30, 0), (30, 12)])])
k.body('HANDLE', 'rubber').tube([(-26, -140, 20), (-26, -176, 20), (26, -176, 20), (26, -140, 20)], 15, bend=13)
k.body('PANEL', 'rubber').add('f', 145, 148, R(58, 40, 0, -16, 6), ec=1)
k.body('LOCK', 'metal').cyl('f', 17, 147, 151, (17, -16), ec=1).sub('f', 149, 152, R(2, 9, 17, -16, .5))
k.body('ACC', 'blue').add('f', 147, 149, rep(R(5, 5, r=1), [(-22 + 7.4 * i, -10) for i in range(4)]))
k.body('LED', 'light').cyl('f', 6, 147, 149.4, (-20, -23))
k.body('RAIL', 'metal').add('f', -176, 118, f"{R(36, 6, 0, -44)} - {R(16, 8, 0, -45)}")
k.body('LABEL', 'metal', flat='z').add('z', 45, 45.5, R(26, 120, 0, 60, 4))
k.body('MARK', 'dark', flat='z').add('z', 45.1, 45.7, P([(4, 92), (-8, 58), (-1, 58), (-4, 30), (8, 64), (1, 64)]))


# ---- 電池ボックス（単3・単4。本数ごとに作る） ----
def holder(key, w, h, d, cols, rows, dia, length, tris):
    k = Kit(key, w, h, d, tris)
    b = k.body('', 'dark')
    px, body_h = w / cols, h / rows
    hw, hd = w / 2, d / 2
    for r in range(rows):
        z0 = -h / 2 + r * body_h if rows == 1 else (-h / 2 if r == 0 else 0)
        up = rows == 1 or r == 1
        lo, hi = (z0, z0 + body_h * .62) if up else (z0 + body_h * .38, z0 + body_h)
        fl = (z0, z0 + 1.6) if up else (z0 + body_h - 1.6, z0 + body_h)
        b.add('z', *fl, R(w, d, r=1.4))
        b.add('z', lo, hi, f"{R(w, d, r=1.4)} - {R(w - 2.4, d - 2.4, r=.6)}")
        b.add('z', lo, lo + (hi - lo) * .5 if up else hi, rep(R(1, d - 1), [(-hw + px * (i + 1), 0) for i in range(cols - 1)])) if cols > 1 else None
    cell, tip, band, spr = k.body('CELL', 'white', q=1.1), k.body('TIP', 'metal', q=1.3), k.body('ACC', 'blue', q=1.1), k.body('SPRING', 'metal')
    for r in range(rows):
        z = 0 if rows == 1 else (r - .5) * body_h
        z += (.2 if rows == 1 or r == 1 else -.2)
        for i in range(cols):
            x, s = -hw + px * (i + .5), 1 if i % 2 else -1
            lim = lambda a, c: (min(s * a, s * c), max(s * a, s * c))
            cell.cyl('f', dia, *lim(-length / 2, length / 2 - length * .2), at=(x, z))
            band.cyl('f', dia, *lim(length * .3, length / 2 - .6), at=(x, z))
            tip.cyl('f', dia * .4, *lim(length / 2 - .8, length / 2 + 1.2), at=(x, z)).cyl('f', dia * .8, *lim(-length / 2 - .5, -length / 2 + .5), at=(x, z))
            spr.add('f', *lim(hd - 2.2, hd - 1), R(px * .62, body_h * .4, x, z * .96 - (.12 * body_h if rows == 1 or r == 1 else -.12 * body_h), .6))
    if cols > 1:
        k.body('WIRE', 'red').tube([(hw - 5, hd - 3, 0), (hw - 5, hd + .6, 0), (hw - 12, hd + 1.6, -2)], 1.6, bend=.5)
        k.body('WIRE2', 'rubber').tube([(-hw + 5, hd - 3, 0), (-hw + 5, hd + .6, 0), (-hw + 12, hd + 1.6, -2)], 1.6, bend=.5)


holder('KIT_battery_box-aa', 60, 16, 58, 4, 1, 14, 50, 2800)
holder('KIT_battery_box-aa@bat-aa2', 30, 16, 58, 2, 1, 14, 50, 2000)
holder('KIT_battery_box-aa@bat-aa6', 90, 16, 58, 6, 1, 14, 50, 3400)
holder('KIT_battery_box-aa@bat-aa8', 60, 32, 58, 4, 2, 14, 50, 4200)
holder('KIT_battery_box-aa@bat-aaa2', 24, 12, 48, 2, 1, 10.2, 43, 2000)
holder('KIT_battery_box-aa@bat-aaa4', 45, 12, 48, 4, 1, 10.2, 43, 2800)


# ---- 円筒形のリチウムイオン電池を組んだ電池（ニッケルの板・押さえの枠・保護基板） ----
def cells(key, w, h, d, cols, rows, tris):
    k = Kit(key, w, h, d, tris)
    px, py = w / cols, d / rows
    dia = min(px, py) - .6
    ps = gridp(cols, rows, px, py)
    k.body('', 'white', q=1.1).add('z', -h / 2 + 1, h / 2 - 1, rep(C(dia), ps), ec=1, sc=.6)
    f = k.body('FRAME', 'dark')
    for z0, z1 in ((-h / 2 + .6, -h / 2 + 7), (h / 2 - 7, h / 2 - .6)):
        f.add('z', z0, z1, f"{R(w, d, r=px * .42)} - {rep(C(dia - .02), ps)}")
    k.body('CAP', 'metal').add('z', h / 2 - 1.2, h / 2 - .5, rep(C(dia * .56), ps))
    st = k.body('STRIP', 'metal')
    st.add('z', h / 2 - .5, h / 2 - .1, [R(w * .8, 7, 0, (j - (rows - 1) / 2) * py, 1) for j in range(rows)])
    if rows > 1:
        st.add('z', h / 2 - .5, h / 2 - .1, R(7, d - py + 7, -px / 2, 0, 1))
    k.body('PCB', 'pcb').add('f', d / 2 - .4, d / 2 + .8, R(w * .52, h * .42, 0, 0, 1)) if rows > 1 else None
    k.body('CHIP', 'dark').add('f', d / 2 + .6, d / 2 + 1.7, [R(5, 4, -3, 6), R(4, 6, 4, -3), R(3, 2, -4, -6)]) if rows > 1 else None
    k.body('ACC', 'blue', q=1.1).add('z', h / 2 - 13, h / 2 - 9, rep(C(dia + .3), ps))
    k.body('WIRE', 'red').tube([(w * .2, -d / 2 + 3, h / 2 - .4), (w * .2, -d / 2 - .6, h / 2 - 2), (w * .2, -d / 2 - .6, h / 2 - 22)], 2, bend=1)
    k.body('WIRE2', 'rubber').tube([(-w * .2, -d / 2 + 3, h / 2 - .4), (-w * .2, -d / 2 - .6, h / 2 - 2), (-w * .2, -d / 2 - .6, h / 2 - 22)], 2, bend=1)


cells('KIT_battery_box-cell', 38, 66, 38, 2, 2, 2800)
cells('KIT_battery_box-cell@bat-18650x2', 38, 66, 19, 2, 1, 1900)
cells('KIT_battery_box-cell@bat-18650x8', 38, 66, 76, 2, 4, 4200)

# ---- 9V の角形電池 ----
k = Kit('KIT_battery_box-cell9v', 26, 48, 17, 2400)
k.body('', 'white').add('z', -23.4, 19, R(26, 17, r=2.4), sc=.6)
k.body('CAN', 'metal').add('z', 18.6, 20.6, R(26, 17, r=2.4), ec=.7).add('z', -24, -22.8, R(25.4, 16.4, r=2.2), sc=.5)
k.body('TOP', 'dark').add('z', 20, 21, R(22, 13.4, r=1.8))
s = k.body('SNAP', 'metal').cyl('z', 6, 20.6, 24, (6.4, 0), ec=.5).add('z', 20.6, 24, f"{NG(6, 8.4, -6.4, 0)} - {C(6, -6.4, 0)}").cyl('z', 8, 20.4, 21.4, (6.4, 0)).cyl('z', 9, 20.4, 21.4, (-6.4, 0))
k.body('ACC', 'blue').add('z', 8, 14, R(26.3, 17.3, r=2.5))
k.body('LABEL', 'dark').add('z', -20, 8, f"{R(26.24, 17.24, r=2.5)}")
k.body('TEXT', 'white', flat='f').add('f', 8.4, 8.9, [T('9 V', 12, 0, -10), R(14, 1.2, 0, 1)])

# ---- リチウムポリマーの単電池（銀の袋・上の保護基板・線） ----
k = Kit('KIT_battery_box-pouch', 34, 8, 50, 1700, own=True, x=(-10, 10), y=(-6, 16))
k.body('', 'metal').add('z', -4, 4, R(34, 44, 0, 3, 2.6), e=1.8, s=1.8)
k.body('SEAL', 'metal').add('z', -.4, .4, R(31, 49, 0, .4, 1))
k.body('TAPE', 'orange').add('z', -2.4, 2.6, R(30, 5, 0, -21.4, .8), ec=.6, sc=.6)
k.body('PCB', 'pcb').add('z', 2.4, 3.1, R(24, 3.4, 0, -21.4, .4))
k.body('CHIP', 'dark').add('z', 3, 4, [R(3.4, 2.2, -5, -21.4), R(2.4, 1.6, 2, -21.4)])
k.body('LABEL', 'white', flat='z').add('z', 3.9, 4.15, R(22, 20, 0, 6, 1))
k.body('TEXT', 'dark', flat='z').add('z', 4, 4.25, [R(15, 2.4, 0, 11.4), R(17, 1, 0, 7), R(12, 1, -2.5, 4.4), R(14, 1, -1.5, 1.8)])
k.body('ACC', 'blue', flat='z').add('z', 4, 4.22, R(22, 1.8, 0, -3))
k.body('WIRE', 'red').tube([(3, -21, 2.8), (3, -24, 2.8), (6, -26, 1)], 1.3, bend=.7)
k.body('WIRE2', 'rubber').tube([(-3, -21, 2.8), (-3, -24, 2.8), (0, -26, 1)], 1.3, bend=.7)

# ---- モバイルバッテリー ----
k = Kit('KIT_battery_box-power_bank', 70, 16, 140, 2600, x=(-8, 8), y=(-10, 40))
b = k.body('', 'white').add('f', -70, 70, R(70, 16, r=6.6), e=1.6, s=1.6).sub('f', 68.6, 71, R(56, 9, r=2.4))
k.body('PORT', 'dark').add('f', 67.6, 68.9, R(55.6, 8.6, r=2.2))
k.body('USB', 'metal').add('f', 68.4, 69.6, [f"{R(13, 5.6, -18, 0, .5)} - {R(11.8, 4.4, -18, 0, .3)}", f"{R(13, 5.6, 0, 0, .5)} - {R(11.8, 4.4, 0, 0, .3)}", f"{S((15, 0), (21.6, 0), 3.4)} - {S((15, 0), (21.6, 0), 2.2)}"])
k.body('TONGUE', 'blue').add('f', 68.4, 69.4, [R(11, 1.4, -18, 1), R(11, 1.4, 0, 1), R(6, .8, 18.3, 0)])
k.body('ACC', 'blue').add('z', 7.7, 8.25, rep(C(2.2), [(-6 + 4 * i, -52) for i in range(4)]))
k.body('BUTTON', 'metal').add('x', 34.4, 35.8, S((-50, 0), (-40, 0), 4), ec=.4)
k.body('TEXT', 'gray', flat='z').add('z', 7.7, 8.1, [T('POWER', 7, 0, 30, font='sans')])

# ---- 円筒形の電池（1本） ----
k = Kit('KIT_battery_cylinder-cell', 18, 65, 18, 1700, z=(-20, 10))
k.body('', 'white', q=.8).rev('z', [(0, -32), (8.6, -32), (9, -31.4), (9, 30.6), (8, 31.6), (0, 31.6)], r=[0, 0, .3, .6, 0, 0])
k.body('CAN', 'metal', q=.8).rev('z', [(0, -32.5), (8.2, -32.5), (8.4, -31.8), (0, -31.8)]).rev('z', [(0, 31), (5, 31), (5, 32.5), (0, 32.5)], r=[0, 0, .5, 0])
k.body('RING', 'dark', q=.8).rev('z', [(5, 31.4), (7.6, 31.4), (7.6, 31.9), (5, 31.9)])
k.body('ACC', 'blue', q=.8).rev('z', [(8.6, 20), (9.12, 20), (9.12, 26), (8.6, 26)])
k.body('TEXT', 'dark').rev('z', [(8.6, 13), (9.1, 13), (9.1, 14.4), (8.6, 14.4)]).rev('z', [(8.6, -20), (9.1, -20), (9.1, 8), (8.6, 8)]).sub('f', -12, 5, R(30, 80))

k = Kit('KIT_battery_cylinder-coin', 20, 3, 20, 1500, u='xz', own=True)
k.body('', 'metal', q=.6).rev('z', [(0, -1.5), (8.6, -1.5), (10, -.9), (10, 1), (9.5, 1.5), (0, 1.5)], r=[0, .3, .4, .3, .2, 0]).sub('z', 1.36, 2, f"{C(18)} - {C(17.4)}")
k.body('SEAL', 'dark', q=.6).rev('z', [(8.2, -1.4), (9.6, -1.4), (9.6, -1), (8.2, -1)])
k.body('TEXT', 'dark', flat='z').add('z', 1.4, 1.58, [T('3V', 3.4, 0, -3.8), R(4.6, .9, 0, 4.4), R(.9, 4.6, 0, 4.4), R(9, .6, 0, 0)])

# ---- マグネット充電端子・ワイヤレス充電コイル ----
k = Kit('KIT_charger_box', 15, 6, 8, 1800, u='xz', own=True)
k.body('', 'dark').add('f', -4, 3, S((-4.5, 0), (4.5, 0), 6), e=.5, s=.8)
k.body('MAG', 'metal').add('f', 2, 3.6, rep(C(3.4), [(-4.9, 0), (4.9, 0)]), ec=.2)
k.body('PIN', 'brass').add('f', 2, 4, rep(C(1.1), [(-1.9 + 1.27 * i, 0) for i in range(4)]), ec=.25)
k.body('ACC', 'blue').add('f', 1.2, 1.9, S((-4.5, 0), (4.5, 0), 6.14))
k.body('WIRE', 'rubber').add('f', -5, -3.4, C(2.8), sc=.3)
k = Kit('KIT_charger_cylinder', 50, 4, 50, 3400, u='xz', own=True)
k.body('', 'dark', q=.6).rev('z', [(0, -2), (25, -2), (25, .2), (0, .2)], r=[0, .3, .3, 0])
k.body('COIL', 'copper', q=.7).rev('z', [(9.6, 0)] + [(9.6 + 1.6 * i + dx, z) for i in range(8) for dx, z in ((.1, .6), (.8, 1.7), (1.5, .6))] + [(22.4, 0)])
k.body('CORE', 'gray').cyl('z', 16, 0, .8, ec=.2)
k.body('ACC', 'blue').add('z', .7, 1, f"{C(10)} - {C(8.4)}")
k.body('LEAD', 'copper').tube([(-3, -9, 1.7), (-3, -25.6, 1.8)], 1.4).tube([(3, -21, 1.4), (3, -25.6, 1.4)], 1.4)
k.body('TAPE', 'orange').add('z', 1.6, 2.4, R(11, 5, 0, -19.6, .6))

# ---- 電気二重層キャパシタ ----
k = Kit('KIT_capacitor_cylinder', 22, 45, 22, 2300, own=True, z=(-12, 10))
k.body('', 'dark', q=.7).rev('z', [(0, -18), (10.4, -18), (11, -17), (11, 19), (10, 21.4), (8.4, 21.8), (0, 21.8)], r=[0, .5, .5, 1.6, .6, 0, 0]).rev('z', [(10.2, -15), (12, -15), (12, -13.6), (10.2, -13.6)], cut=True)
k.body('TOP', 'metal', q=.7).add('z', 21.4, 22.3, C(17)).sub('z', 21.9, 23, spin(R(17, .7), 3))
k.body('BASE', 'rubber', q=.7).rev('z', [(0, -19), (9.8, -19), (9.8, -17.6), (0, -17.6)])
k.body('PIN', 'metal').add('z', -22.5, -18.4, rep(R(1.4, .9), [(-5, 0), (5, 0)]))
st = k.body('STRIPE', 'white').rev('z', [(10.8, -13), (11.16, -13), (11.16, 12.4), (10.8, 12.4)]).sub('f', -20, 20, B(-6, 30, -40, 40)).sub('f', -20, 0, R(40, 80))
k.body('ACC', 'blue').rev('z', [(10.8, 13), (11.24, 13), (11.24, 16), (10.8, 16)])

# ---- 電源アダプター ----
k = Kit('KIT_power_plug_box', 40, 35, 30, 2400)
b = k.body('', 'white').add('f', -8, 15, R(40, 35, r=6), e=1.6, s=1.2).sub('f', 14, 16, R(20, 12, 0, 0, 2))
k.body('PORT', 'dark').add('f', 13, 14.3, R(19.8, 11.8, 0, 0, 1.8))
k.body('USB', 'metal').add('f', 14, 15, f"{R(14, 6.4, 0, 0, .6)} - {R(12.6, 5, 0, 0, .3)}")
k.body('TONGUE', 'blue').add('f', 14, 14.9, R(11.6, 1.8, 0, .9))
k.body('BLADE', 'metal').add('f', -15, -7, rep(R(1.6, 6.4, r=.3), [(-6.35, 0), (6.35, 0)]), sc=.5).sub('x', -8, 8, C(2.4, 11.6, 0))
k.body('ACC', 'light').cyl('z', 2.4, 17.2, 17.8, (12, -9))
k.body('TEXT', 'gray', flat='x').add('x', 19.8, 20.2, [R(14, 1, 3, 6), R(10, 1, 1, 3), R(12, 1, 2, 0), R(6, 6, -1, -7, 1)])


def brick(key, w, h, d, tris):
    k = Kit(key, w, h, d, tris)
    b = k.body('', 'dark')
    b.add('z', -h / 2, -.3, R(w - 6, d, r=6), s=2).add('z', .3, h / 2, R(w - 6, d, r=6), e=2.6).add('z', -1, 1, R(w - 7, d - 1, r=5.6))
    b.sub('x', -w / 2 + 1, -w / 2 + 11, R(d * .46, h * .56, 0, 0, 2.4))
    k.body('INLET', 'rubber').add('x', -w / 2 + 10, -w / 2 + 11.4, R(d * .46, h * .56, 0, 0, 2.4)).add('x', -w / 2 + 4, -w / 2 + 11, R(d * .28, h * .28, 0, 0, 1.4))
    k.body('PIN', 'metal').add('x', -w / 2 + 3.4, -w / 2 + 12, rep(R(1.4, h * .13), [(-d * .19, 0), (d * .19, 0)]))
    k.body('BOOT', 'rubber').rev('x', [(0, w / 2 - 4), (5, w / 2 - 4), (4.4, w / 2 - 1), (2.6, w / 2), (0, w / 2)])
    k.body('CORD', 'rubber').tube([(w / 2 - 4, 0, 0), (w / 2 + 3, 0, -.6), (w / 2 + 3, d * .34, -h / 2 + 2)], 3.4, bend=3)
    k.body('ACC', 'blue').add('z', h / 2 - .4, h / 2 + .4, C(4, w * .36, d * .28))
    k.body('LABEL', 'gray', flat='z').add('z', h / 2 - .4, h / 2 + .25, f"{R(w * .56, d * .64, -w * .05, 0, 1.4)}")
    t = [R(w * .3, 2, -w * .16, d * .2), R(w * .44, 1.1, -w * .08, d * .1), R(w * .38, 1.1, -w * .11, d * .02), R(w * .42, 1.1, -w * .09, -d * .06), R(w * .2, 1.1, -w * .2, -d * .14)]
    k.body('TEXT', 'white', flat='z').add('z', h / 2 - .4, h / 2 + .35, t)


brick('KIT_power_plug_box@plug-12v', 80, 35, 50, 2400)
brick('KIT_power_plug_box@plug-24v', 150, 40, 70, 2400)


# ---- 太陽電池（枠・角を落としたセル・細い電極・裏の端子箱） ----
def solar(key, w, h, d, nx, ny, fr, tris):
    k = Kit(key, w, h, d, tris, u='xz', own=True)
    zt = h / 2
    k.body('', 'metal').add('z', -h / 2, zt, f"{R(w, d, r=fr * .5)} - {R(w - 2 * fr, d - 2 * fr)}", ec=min(.6, h * .15))
    k.body('BACK', 'white').add('z', -h * .1, zt - h * .22, R(w - 2 * fr + .4, d - 2 * fr + .4))
    cw, cd = (w - 2 * fr - 2) / nx, (d - 2 * fr - 2) / ny
    a, b, c = cw / 2 * .965, cd / 2 * .965, min(cw, cd) * .1
    cell = P([(-a + c, -b), (a - c, -b), (a, -b + c), (a, b - c), (a - c, b), (-a + c, b), (-a, b - c), (-a, -b + c)])
    ps = gridp(nx, ny, cw, cd)
    ce = k.body('CELL', 'cell', flat='z')
    for i in range(0, len(ps), 12):
        ce.add('z', zt - h * .25, zt - h * .2, rep(cell, ps[i:i + 12]))
    bus = max(.5, cw * .018)
    ln = k.body('BUS', 'metal', flat='z')
    ln.add('z', zt - h * .24, zt - h * .185, [R(bus, d - 2 * fr - 3, -w / 2 + fr + 1 + cw * (i + f), 0) for i in range(nx) for f in (.28, .72)])
    if min(cw, cd) > 18 and nx * ny <= 20:
        ln.add('z', zt - h * .24, zt - h * .188, [R(w - 2 * fr - 3, bus * .4, 0, -d / 2 + fr + 1 + cd * (j + f)) for j in range(ny) for f in (.25, .5, .75)])
    k.body('BOX', 'dark').add('z', -h / 2, -h * .05, R(min(60, w * .3), min(40, d * .2), 0, d * .3, 2))
    k.body('ACC', 'blue').add('z', zt - .3, zt + .06, R(w * .08, fr * .4, -w * .4, -d / 2 + fr * .5))


solar('KIT_solar_box', 150, 6, 130, 4, 3, 5, 1800)
solar('KIT_solar_box@sol-0_5w', 60, 6, 60, 2, 3, 2.4, 1000)
solar('KIT_solar_box@sol-1w', 100, 6, 70, 4, 2, 3, 1200)
solar('KIT_solar_box@sol-10w', 350, 6, 250, 6, 4, 9, 2000)
solar('KIT_solar_box@sol-20w', 550, 3, 320, 8, 4, 10, 2200)
solar('KIT_solar_box@sol-50w', 650, 6, 540, 6, 5, 14, 2200)

# ---- 手回し発電機（CRANK は左右の軸で部品の真ん中を通す） ----
k = Kit('KIT_hand_generator_box', 100, 70, 60, 4200)
b = k.body('', 'white').add('x', -50, 28, R(58, 66, 0, -1, 14), e=3, s=3).sub('f', 28, 31, R(46, 20, -11, -18, 3)).sub('z', 30.6, 33, rep(R(40, 1.8, r=.8), [(-11, -8), (-11, 0), (-11, 8)]))
k.body('SEAM', 'dark').add('x', -12, -11, R(58.4, 66.4, 0, -1, 14.2))
k.body('PORT', 'dark').add('f', 27.4, 28.4, R(45.6, 19.6, -11, -18, 2.8))
k.body('USB', 'metal').add('f', 28, 29, f"{R(13, 5.6, -22, -18, .5)} - {R(11.6, 4.2, -22, -18, .3)}")
k.body('TONGUE', 'blue').add('f', 28, 28.9, R(10.8, 1.5, -22, -17.2))
k.body('ACC', 'blue').add('f', 28, 29.2, [C(3.4, 0, -18), C(3.4, 6, -18)]).add('f', 28.8, 29.5, R(46, 4, -11, 8, 1.6))
k.body('BOSS', 'dark', q=.8).rev('x', [(0, 27), (17, 27), (15, 33), (0, 33)], r=[0, 0, 1.6, 0])
k.body('CRANK', 'metal').rev('x', [(0, 32), (9, 32), (9, 40), (0, 40)], r=[0, 0, 1.4, 0]).add('x', 34, 39, S((0, 0), (0, 26), 13, 9), ec=1, sc=1).cyl('x', 5, 38, 48, (0, 26))
k.body('CRANK_KNOB', 'rubber', q=.8).rev('x', [(2.6, 39.6), (5.4, 39.6), (7, 45), (5.6, 50), (0, 50), (0, 48), (2.6, 48)], (0, 26), r=[0, 1, 2, 1.6, 0, 0, 0])
k.body('FOOT', 'rubber').add('z', -35, -33, rep(C(9), corners(32, 18, -11, 0)))
k.body('SCREW', 'metal').add('x', 27.4, 28.8, rep(C(4), [(-20, -26), (20, -26), (-20, 24), (20, 24)]), ec=.5)

k = Kit('KIT_hand_generator_box@gen-pedal', 300, 250, 350, 4600)
b = k.body('', 'white').add('x', -34, 34, P([(-60, -100), (110, -100), (110, -20), (54, 50), (-54, 50), (-70, -10)], 22), e=8, s=8)
b.sub('x', 32, 36, rep(R(50, 5, r=2), [(66, -76), (66, -62), (66, -48)])).sub('x', -36, -32, rep(R(50, 5, r=2), [(66, -76), (66, -62), (66, -48)]))
k.body('BASE', 'dark').add('z', -119, -106, [R(300, 34, 0, -140, 14), R(300, 34, 0, 140, 14)], e=5).add('z', -117, -104, R(60, 290, 0, 0, 6), e=2).add('z', -106, -92, R(56, 160, 0, 26, 5))
k.body('FOOT', 'rubber').add('z', -125, -118, rep(C(26), corners(130, 140)))
k.body('PANEL', 'dark').add('z', 49, 52, R(48, 66, 0, 0, 8), ec=1)
k.body('ACC', 'blue').add('z', 51.4, 53, [R(26, 12, 0, 14, 3), C(9, -10, -14), C(9, 10, -14)])
k.body('CRANK', 'metal').cyl('x', 22, -52, 52, ec=2, sc=2).add('x', 42, 52, S((0, 0), (0, 86), 24, 16), ec=2, sc=2).add('x', -52, -42, S((0, 0), (0, -86), 24, 16), ec=2, sc=2).cyl('x', 10, 50, 140, (0, 86)).cyl('x', 10, -140, -50, (0, -86))
kn = k.body('CRANK_KNOB', 'rubber')
for s in (1, -1):
    lo, hi = sorted((s * 62, s * 146))
    kn.add('x', lo, hi, R(78, 20, 0, s * 86, 7), ec=3, sc=3).sub('x', lo + 10, hi - 10, rep(R(12, 30, r=3), [(-20, s * 86), (20, s * 86)]))

# ---- 圧電素子 ----
k = Kit('KIT_piezo_cylinder', 27, 0.6, 27, 1200, u='xz', own=True)
k.body('', 'brass', q=.5).add('z', -.3, 0, C(27))
k.body('CERAMIC', 'light', q=.5).add('z', -.02, .16, C(20))
k.body('SILVER', 'metal', q=.5).add('z', .1, .24, C(18.6))
k.body('SOLDER', 'metal').add('z', .1, .5, [C(2.4, 0, -6.4), C(2.4, 0, -11.6)], ec=.12)
k.body('WIRE', 'red').tube([(0, -6.4, .45), (2, -10, .6), (2, -14.6, .4)], .7, bend=1.5)
k.body('WIRE2', 'rubber').tube([(0, -11.6, .4), (-1, -14.6, .4)], .7)

# ---- 無線モジュール（基板・シールド・アンテナの線） ----
k = Kit('KIT_radio_box', 25, 4, 50, 3200, u='xz', own=True, y=(6, 16))
k.body('', 'pcb').add('z', -1.2, -.1, R(25, 50, r=.8))
k.body('SHIELD', 'metal').add('z', -.2, 2, R(19, 20, 0, 1.6, .7), ec=.3)
k.body('MARK', 'dark', flat='z').add('z', 1.9, 2.06, [R(9, 2, -2, 7), R(11, .7, -1, 4), R(11, .7, -1, 2.4), R(8, .7, -2.5, .8), C(1.2, 7.4, 9.6)])
k.body('ANT', 'brass').add('z', -.2, .06, ST([(-10.6, 13.4), (-10.6, 23.6), (-7.4, 23.6), (-7.4, 15.4), (-4.2, 15.4), (-4.2, 23.6), (-1, 23.6), (-1, 15.4), (2.2, 15.4), (2.2, 23.6), (5.4, 23.6), (5.4, 15.4), (8.6, 15.4), (8.6, 23.6), (11, 23.6)], 1))
k.body('PAD', 'brass').add('z', -1.3, .02, [rep(R(2, 1.3), [(sx * 11.6, -20 + 2.5 * i) for i in range(9)]) for sx in (-1, 1)])
k.body('CHIP', 'dark').add('z', -.2, .9, [R(6, 5, -3, -15), R(2.4, 1.4, 5, -13), R(2.4, 1.4, 5, -16.4), R(1.6, 1, -9, -20.6), R(1.6, 1, 8, -20.6)])
k.body('HEAD', 'dark').add('z', -2, -1.1, R(20, 2.4, 0, -22.6))
k.body('PIN', 'metal').add('z', -.2, .7, rep(R(.8, .8), [(-8.9 + 2.54 * i, -22.6) for i in range(8)]))
k.body('ACC', 'light').add('z', -.2, .7, R(1.8, 1, 5, -19.6))
k = Kit('KIT_radio_box@rf-ir', 10, 7, 6, 1500, own=True)
k.body('', 'dark').add('z', -1.4, 3.5, R(10, 4.6, 0, .4, .5), ec=.4)
k.body('LENS', 'dark', q=.8).cyl('f', 5.4, 1.6, 3, (0, 1), e=1.2)
k.body('PIN', 'metal').add('z', -3.5, -1.2, rep(R(.7, .5), [(-2.54, .4), (0, .4), (2.54, .4)]))
k.body('ACC', 'red').cyl('f', 3, 2.6, 3.06, (0, 1))
