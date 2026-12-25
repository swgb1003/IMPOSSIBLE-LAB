# 外装・骨組み・固定の部品（2026-12-22）
from pd import *

# ---- 外装の箱（合わせ目・前のくぼみ・横の通気口・後ろのふた） ----
k = Kit('KIT_body_box', 160, 100, 100, 3400, x=(-50, 50), y=(-20, 20), z=(-28, 14))
b = k.body('', 'white').add('z', -47, 50, R(160, 100, r=14), e=7, s=4)
b.sub('z', 26.8, 28.4, f"{R(180, 120)} - {R(155.6, 95.6, r=11.8)}").sub('f', 48.9, 52, B(-62, 62, -36, 21, 6))
b.sub('x', 78, 82, rep(R(2.2, 36, r=.4), [(y, -7) for y in (23, 27.4, 31.8)])).sub('x', -82, -78, rep(R(2.2, 36, r=.4), [(y, -7) for y in (23, 27.4, 31.8)]))
k.body('VENT', 'rubber').add('x', 77.6, 78.3, R(12, 36.4, 27.4, -7)).add('x', -78.3, -77.6, R(12, 36.4, 27.4, -7))
k.body('ACC', 'blue').add('f', 48.6, 49.5, S((-54, -29.5), (54, -29.5), 2.2))
k.body('PLATE', 'dark').add('f', -50.7, -48, B(-62, 62, -36, 21, 6), sc=.5)
k.body('SCREW', 'metal').add('f', -51.4, -50.4, rep(C(4.4), corners(56.4, 23, 0, -7.4)), sc=.4)
k.body('FOOT', 'rubber').add('z', -50, -46, rep(C(14), corners(63, 34)), sc=1.2)
# 合わせ目の奥のパッキン、上ぶたの止めねじ、後ろの銘板（2026-12-24）
k.body('SEAM', 'rubber').add('z', 26.6, 28.6, f"{R(156.4, 96.4, r=12.2)} - {R(150, 90, r=9)}")
b.sub('z', 48.6, 51, rep(C(6.4), corners(67, 37)))
k.body('SCREW2', 'dark', q=.8).add('z', 48.2, 49.5, rep(C(5), corners(67, 37)), ec=.5).sub('z', 49, 50, rep(NG(6, 2.6), corners(67, 37)))
k.body('LABEL', 'white').add('f', -51.05, -50.6, R(50, 25, -24, -7, 2))
k.body('PRINT', 'dark', flat='b').add('f', -51.25, -50.9, [R(44, 1, -24, -3.4), R(20, .8, -12, -13.4), R(27, .8, -15.5, -16.2), R(5.6, 5.6, -43.2, -14.4), R(1.6, 1.6, -36, -13), R(1.6, 1.6, -36, -16)])
k.body('LED', 'light', q=.7).cyl('f', 3.4, 48.6, 49.7, (55, 15), ec=.5)

# ---- 外装の円筒 ----
k = Kit('KIT_body_cylinder', 100, 120, 100, 3400, z=(-34, 28))
b = k.body('', 'white', q=.36).rev('z', [(0, -56), (47, -56), (50, -52), (50, 53), (43, 60), (0, 60)], r=[0, 2, 3, 6, 6, 0])
b.rev('z', [(47.8, 38), (52, 38), (52, 39.6), (47.8, 39.6)], cut=True).rev('z', [(35, 59.2), (36, 59.2), (36, 62), (35, 62)], cut=True)
k.body('SEAM', 'rubber', q=.4).rev('z', [(46, 37.6), (48.3, 37.6), (48.3, 40), (46, 40)])
k.body('ACC', 'blue', q=.36).rev('z', [(49, 34), (50.35, 34), (50.35, 35.4), (49, 35.4)])
k.body('LID', 'dark', q=.8).cyl('z', 17, 59, 60.6, ec=.6).sub('z', 60.1, 61, f"{C(9)} - {C(7.6)}")
k.body('VENT', 'rubber').add('z', -47, -38, spin(R(3, 3.4, 49, 0), 36))
k.body('FOOT', 'rubber', q=.7).rev('z', [(34, -60), (43, -60), (44, -55.4), (33, -55.4)], r=[1, 1, 0, 0])

# ---- 形だけの箱・円筒（専用の形が無い部品） ----
k = Kit('KIT_any_box', 100, 100, 100, 1700, x=(-30, 30), y=(-30, 30), z=(-30, 22))
b = k.body('', 'white').add('z', -48, 50, R(100, 100, r=10), e=5, s=3).sub('z', 27.4, 28.8, f"{R(120, 120)} - {R(95.8, 95.8, r=8)}")
b.sub('z', 48.6, 51, rep(C(7), corners(39, 39)))
k.body('SEAM', 'rubber').add('z', 27, 29.2, f"{R(96.6, 96.6, r=8.4)} - {R(91, 91, r=6)}")
k.body('SCREW', 'dark', q=.8).add('z', 48.2, 49.5, rep(C(5.4), corners(39, 39)), ec=.5).sub('z', 49, 50, rep(NG(6, 2.8), corners(39, 39)))
k.body('FOOT', 'rubber').add('z', -50, -46, rep(C(13), corners(37, 37)), sc=1)
k = Kit('KIT_any_cylinder', 100, 100, 100, 1900, z=(-30, 22))
b = k.body('', 'white', q=.36).rev('z', [(0, -48), (47, -48), (50, -45), (50, 50), (0, 50)], r=[0, 1.6, 1.6, 6, 0]).rev('z', [(47.9, 27.4), (52, 27.4), (52, 28.8), (47.9, 28.8)], cut=True)
k.body('SEAM', 'rubber', q=.4).rev('z', [(46, 27), (48.3, 27), (48.3, 29.2), (46, 29.2)])
k.body('FOOT', 'rubber', q=.6).rev('z', [(34, -50), (43, -50), (43, -47.4), (34, -47.4)], r=[.8, .8, 0, 0])

# ---- 骨組み：アルミの溝付きの角材（長い向きは組み立てるときに合わせる） ----
k = Kit('KIT_frame_box', 40, 400, 40, 900, u='xz', x=(-2, 2), y=(-2, 2), z=(-180, 180))
slot_ = P([(-4.1, 21), (-4.1, 15.6), (-10, 15.6), (-10, 13), (-5.4, 8.4), (5.4, 8.4), (10, 13), (10, 15.6), (4.1, 15.6), (4.1, 21)])
k.body('', 'metal', q=2).add('z', -197, 197, f"{R(40, 40, r=2.6)} - {spin(slot_, 4)}")
k.body('CAP', 'dark', q=2).add('z', 197, 200, R(40, 40, r=2.6), ec=.8).add('z', -200, -197, R(40, 40, r=2.6), sc=.8)
k = Kit('KIT_frame_cylinder', 40, 400, 40, 1500, u='xz', z=(-150, 150))
k.body('', 'metal', q=.3).cyl('z', 35, -196, 196)
k.body('CLAMP', 'dark', q=.5).rev('z', [(17, 170), (20, 170), (20, 190), (17, 190)], r=[0, .8, .8, 0]).rev('z', [(17, -190), (20, -190), (20, -170), (17, -170)], r=[0, .8, .8, 0])
k.body('CLAMP2', 'dark').add('f', 14, 20.4, rep(R(13, 14, r=2), [(0, 180), (0, -180)]), e=.8)
k.body('BOLT', 'metal').screws('f', 20.2, [(0, 180), (0, -180)], 7)
k.body('CAP', 'rubber', q=.5).rev('z', [(0, 195), (17.6, 195), (17.6, 200), (0, 200)], r=[0, 0, 2, 0]).rev('z', [(0, -200), (17.6, -200), (17.6, -195), (0, -195)], r=[0, 2, 0, 0])

# ---- 板（いちばん薄い向きを上下に回して使う） ----
k = Kit('KIT_panel_box', 200, 6, 100, 1300, u='xz', x=(-78, 78), y=(-28, 28), z=(-1, 1))
b = k.body('', 'metal').add('z', -3, 3, R(200, 100, r=8), ec=.8, sc=.8)
for lo, hi in ((2.5, 4), (-4, -2.5)):
    b.sub('z', lo, hi, f"{R(180, 80, r=5)} - {R(178.4, 78.4, r=4.2)}")
k.body('SCREW', 'dark').screws('z', 2.9, corners(94, 44), 6.4, 1).add('z', -3.9, -2.9, rep(C(6.4), corners(94, 44)), sc=.4)

# ---- 収納の箱（ふた・留め具・横の持ち手） ----
k = Kit('KIT_container_box', 200, 160, 160, 3000, x=(-56, 56), y=(-40, 40), z=(-56, 14))
b = k.body('', 'white').add('z', -76, 44, R(188, 148, r=14), s=6).add('z', 36, 45, R(197, 157, r=18), ec=1, sc=2)
b.sub('f', 72.6, 80, B(-72, 72, -62, 20, 9))
k.body('LID', 'gray').add('z', 47, 72, R(200, 160, r=20), e=6).sub('z', 69.6, 74, R(156, 116, r=12)).add('z', 69, 75.4, f"{R(150, 110, r=10)} - {R(146, 106, r=8)}")
k.body('ACC', 'blue').add('z', 44.6, 47.4, R(196, 156, r=18))
k.body('LATCH', 'dark').add('f', 76, 82, rep(R(20, 34, r=3), [(-74, 44), (74, 44)]), e=1.4)
k.body('PIN', 'metal').add('f', 81, 82.8, rep(R(12, 3, r=1), [(-74, 53), (74, 53)]))
k.body('HANDLE', 'dark').add('x', 93, 101, R(104, 20, 0, 24, 5), e=2).sub('x', 97.6, 102, R(92, 7, 0, 21, 2)).add('x', -101, -93, R(104, 20, 0, 24, 5), s=2).sub('x', -102, -97.6, R(92, 7, 0, 21, 2))
k.body('FOOT', 'rubber').add('z', -80, -75, rep(C(20), corners(76, 56)), sc=1.6)

# ---- 傘の布（8枚の布。中骨の間がへこむ） ----
def gores(r, sag):
    s = f"path({pt((r, 0))}"
    for i in range(8):
        a, m = math.radians(45 * (i + 1)), math.radians(45 * i + 22.5)
        s += f", arc({pt((r * math.cos(a), r * math.sin(a)))}, through: {pt((r * sag * math.cos(m), r * sag * math.sin(m)))})"
    return s + ")"


dome = [(-58, 500, .885), (-20, 436, .9), (18, 356, .915), (52, 258, .93), (76, 150, .945), (88, 44, .95)]
for key in ('KIT_canopy_cylinder', 'KIT_canopy_dome'):      # 形は同じ。円柱は高さ 2、ドームは高さ 1 を基準にした座標で入る
  k = Kit(key, 1000, 200, 1000, 3400)
  k.body('', 'cloth', q=.6).loft([(z, gores(r, s)) for z, r, s in dome]).loftcut([(-60, gores(496, .885))] + [(z - 7, gores(r - 5, s)) for z, r, s in dome[1:]])
  k.body('EDGE', 'white').add('z', -60, -50, f"{gores(500, .885)} - {gores(491, .885)}")
  rb = k.body('RIB', 'metal', q=1.6)
  for i in range(8):
    c, s = math.cos(math.radians(45 * i)), math.sin(math.radians(45 * i))
    rb.tube([(c * (r - 6), s * (r - 6), z - 10) for z, r, _ in dome[::-1]], 5, bend=40)
  k.body('TIP', 'dark').add('z', -72, -56, rep(C(13), ringp(8, 990)), ec=3, sc=3)
  k.body('HUB', 'dark').rev('z', [(0, 82), (34, 82), (28, 90), (11, 93), (8, 100), (0, 100)], r=[0, 1, 3, 3, 2, 0]).rev('z', [(0, 50), (30, 50), (30, 66), (0, 66)], r=[0, 3, 3, 0])

# ---- 傘の中棒（布と、下の本体をつなぐ。ProductForm.AddMast が置く。布と同じ座標＝同じ伸び縮み） ----
k = Kit('KIT_canopy_mast', 1000, 200, 1000, 3600)
st = k.body('', 'metal', q=1.5)
jt = k.body('JOINT', 'dark', q=1.4)
for i in range(8):
    c, s = math.cos(math.radians(45 * i)), math.sin(math.radians(45 * i))
    st.tube([(26 * c, 26 * s, -24), (250 * c, 250 * s, 38)], 5)
    jt.raw(f"jt{i} = tube(along: [{pt((250 * c - 8 * s, 250 * s + 8 * c, 41))}, {pt((250 * c + 8 * s, 250 * s - 8 * c, 41))}], d: 12)")
k.body('RUNNER', 'dark', q=.7).rev('z', [(9.6, -46), (25, -46), (31, -38), (31, -18), (20, -10), (16, 10), (9.6, 10)], r=[0, 2, 3, 3, 4, 2, 0])
k.body('ACC', 'blue', q=.7).rev('z', [(16, -8), (19.4, -8), (18.4, -1), (16, -1)], r=[0, .6, .6, 0])
# 台座で本体の上に立つ中棒。長さは真ん中だけを伸ばす
k = Kit('KIT_canopy_pole', 110, 160, 110, 2600, u='xz', z=(-20, 50))
k.body('', 'metal', q=.6).cyl('z', 18, -76, 78)
k.body('FLANGE', 'dark', q=.7).rev('z', [(0, -78.4), (54, -78.4), (54, -72), (27, -72), (15.5, -60), (15.5, -40), (0, -40)], r=[0, 1, 2, 7, 5, 1.4, 0]).sub('x', 7, 16, C(6.4, 0, -48))
k.body('PAD', 'rubber', q=.7).rev('z', [(0, -80), (55, -80), (55, -78.2), (0, -78.2)], r=[0, .5, .5, 0])
k.body('BOLT', 'metal').screws('z', -72.2, ringp(4, 80, 45), 10).cyl('x', 5.6, 8, 15.2, (0, -48), ec=.4)
k.body('RING', 'dark', q=.7).rev('z', [(8.8, 56), (15, 56), (15, 66), (22, 74), (22, 80), (0, 80), (0, 76), (8.8, 76)], r=[0, 1.4, 3, 2, 1, 0, 0, 0])
k.body('ACC', 'blue', q=.7).rev('z', [(8.8, -38), (11, -38), (11, -33), (8.8, -33)], r=[0, .6, .6, 0])
# 細い柱の先に継ぎ足す中棒（太さは下の柱に合わせる）
k = Kit('KIT_canopy_rod', 28, 160, 28, 1700, u='xz', z=(-10, 50))
k.body('', 'metal', q=.6).cyl('z', 17, -76, 78)
b = k.body('SLEEVE', 'dark', q=.7).rev('z', [(0, -80), (14, -80), (14, -26), (0, -26)], r=[0, 1.6, 1.6, 0])
b.sub('f', 11.4, 15, rep(C(6), [(0, -38), (0, -68)]))
k.body('BOLT', 'metal').add('f', 9, 12.8, rep(C(5.4), [(0, -38), (0, -68)]), ec=.5).sub('f', 11.6, 14, rep(NG(6, 2.8), [(0, -38), (0, -68)]))
k.body('RING', 'dark', q=.7).rev('z', [(0, 60), (12, 60), (14, 74), (14, 80), (0, 80)], r=[0, 1.4, 2, 1, 0])

# ---- 傘の縁から下がる横の覆い（雨よけの側面カバー。上下の帯はそのまま、真ん中だけを長さに合わせて伸ばす。上の面＝傘の縁） ----
k = Kit('KIT_canopy_skirt', 1000, 200, 1000, 3000, z=(-70, 70))
k.body('', 'cloth', q=.6).loft([(-100, gores(503, .905)), (100, gores(499, .885))]).loftcut([(-101, gores(500, .905)), (101, gores(496, .885))])
k.body('HEM', 'white', q=.6).add('z', -100, -90, f"{gores(505, .905)} - {gores(498, .905)}", ec=1)
k.body('BAND', 'white', q=.6).add('z', 90, 97, f"{gores(501.5, .885)} - {gores(494, .885)}")
k.body('CLIP', 'dark', q=.8).add('z', 78, 100, rep(C(15), ringp(8, 996)), ec=2, sc=2).add('z', -100, -86, rep(C(12), ringp(8, 1004)), ec=2, sc=2)

# ---- つなぎの金具 ----
k = Kit('KIT_connector_box', 60, 40, 40, 1900, x=(-5, 5), y=(-5, 5), z=(-3, 3))
b = k.body('', 'metal').add('z', -20, 20, R(60, 40, r=5), e=2, s=2).sub('f', -21, 21, [R(1.4, 50)])
k.body('CORE', 'dark').add('z', -18.6, 18.6, R(8, 37.4))
k.body('BOLT', 'dark').add('f', 19, 22, rep(C(10), corners(18, 10.4)), e=.8).sub('f', 20.4, 23, rep(NG(6, 5), corners(18, 10.4))).add('z', 19, 21, rep(C(8), corners(18, 11)), e=.6).sub('z', 20, 22, rep(NG(6, 4), corners(18, 11)))
k.body('ACC', 'blue').add('x', 29.4, 30.5, f"{R(24, 24, r=3)} - {R(20, 20, r=2)}").add('x', -30.5, -29.4, f"{R(24, 24, r=3)} - {R(20, 20, r=2)}")
k = Kit('KIT_connector_cylinder', 30, 100, 30, 2000, z=(-20, 20))
b = k.body('', 'metal', q=.6).rev('z', [(8, -50), (15, -50), (15, 50), (8, 50)], r=[0, 1.4, 1.4, 0]).rev('z', [(14, -25), (16, -25), (16, -23.4), (14, -23.4)], cut=True).rev('z', [(14, 23.4), (16, 23.4), (16, 25), (14, 25)], cut=True)
b.sub('f', 10.6, 16, rep(C(8.4), [(0, 36), (0, -36)]))
k.body('BORE', 'rubber', q=.6).cyl('z', 16.6, -48, 48)
k.body('BOLT', 'dark').add('f', 10, 13.6, rep(C(7.4), [(0, 36), (0, -36)]), e=.6).sub('f', 12.4, 14, rep(NG(6, 3.8), [(0, 36), (0, -36)]))
k.body('ACC', 'blue', q=.6).rev('z', [(14.4, 26.6), (15.25, 26.6), (15.25, 28.4), (14.4, 28.4)])

# ---- 持ち手 ----
k = Kit('KIT_handle_box', 120, 40, 30, 2800, x=(-26, 26))
k.body('', 'metal', q=.9).tube([(-48, 0, -17), (-48, 0, 10.5), (48, 0, 10.5), (48, 0, -17)], 15, bend=17)
g = k.body('GRIP', 'rubber', q=.9).rev('x', [(0, -30)] + [(r, -30 + 12 * i + d) for i in range(5) for r, d in ((8.6, 0), (9.5, 3), (9.5, 9), (8.6, 12))] + [(0, 30)], (0, 10.5))
k.body('SEAT', 'dark').add('z', -20, -15.4, rep(R(23, 30, r=6), [(-48, 0), (48, 0)]), e=1.4)
k.body('SCREW', 'metal').screws('z', -15.6, [(-48, -10.6), (-48, 10.6), (48, -10.6), (48, 10.6)], 5)
k.body('ACC', 'blue').cyl('x', 18, -32.6, -30, (0, 10.5), sc=.5).cyl('x', 18, 30, 32.6, (0, 10.5), ec=.5)
k = Kit('KIT_handle_box@hdl-trolley', 250, 500, 30, 2600, x=(-60, 60), z=(-180, -20))
k.body('', 'metal', q=.5).add('z', -240, 0, rep(C(21), [(-102, 0), (102, 0)])).add('z', -2, 222, rep(C(15), [(-102, 0), (102, 0)]))
k.body('COLLAR', 'dark', q=.7).add('z', -8, 10, rep(C(26), [(-102, 0), (102, 0)]), ec=1.6, sc=1.6)
k.body('GRIP', 'dark').add('f', -12, 12, R(250, 40, 0, 230, 15), e=8, s=8)
k.body('PAD', 'rubber').add('z', 218, 251, rep(R(66, 27, r=9), [(-62, 0), (62, 0)]), ec=2, sc=2)
k.body('ACC', 'blue').add('z', 248, 252, S((-14, 0), (14, 0), 13), ec=1)
k.body('SOCKET', 'dark').add('z', -250, -206, rep(R(38, 30, r=6), [(-102, 0), (102, 0)]), e=2, s=1)
k.body('BOLT', 'metal').screws('f', 14.8, [(-102, -240), (-102, -216), (102, -240), (102, -216)], 7)

# ---- クリップ ----
k = Kit('KIT_clip_box', 30, 60, 12, 1500, x=(-5, 5), z=(-10, 8))
k.body('', 'dark').add('f', -6, -3.2, R(30, 60, r=6), e=.8, s=.6)
k.body('TONGUE', 'metal').add('x', -11, 11, ST([(4, 25), (-1.4, 28), (-4.2, 22), (-2.6, -15), (-4.8, -23), (-4.2, -28)], 1.5))
k.body('RIB', 'rubber').add('f', 3.6, 5.2, rep(R(16, 1.3, r=.6), [(0, 12), (0, 15.6), (0, 19.2)]))
k.body('SCREW', 'metal').add('f', -3.4, -2.2, rep(C(4.4), [(-11, 24.4), (11, 24.4)]), ec=.4)
k.body('ACC', 'blue').add('f', 2.4, 3.9, S((0, -13), (0, -9), 5))
k = Kit('KIT_clip_box@clip-binder', 32, 20, 12, 1500, own=True)
k.body('', 'dark').add('x', -15.4, 15.4, f"{P([(-6, -10), (6, -10), (1.1, 2.4), (-1.1, 2.4)], .5)} - {P([(-5, -9.2), (5, -9.2), (.4, 1.9), (-.4, 1.9)])}")
k.body('ROLL', 'dark').cyl('x', 2, -16, 16, (-1.2, 2.2), ec=.3, sc=.3).cyl('x', 2, -16, 16, (1.2, 2.2), ec=.3, sc=.3)
k.body('WIRE', 'metal').tube([(-10, -1.2, 2.2), (-7, -1.7, 9.2), (7, -1.7, 9.2), (10, -1.2, 2.2)], 1.3, bend=2.4).tube([(-10, 1.2, 2.2), (-7, 1.7, 9.2), (7, 1.7, 9.2), (10, 1.2, 2.2)], 1.3, bend=2.4)
k = Kit('KIT_clip_box@clip-cable', 15, 12, 15, 1400)
b = k.body('', 'metal').add('f', -5, 5, f"{C(12, -1.5, 0)} + {B(-1.5, 7.5, -6, -4.6)} + {B(-1.5, 7.5, -4.4, -3)} - {C(9.6, -1.5, 0)}", ec=.2, sc=.2)
k.body('ACC', 'rubber').add('f', -5.6, 5.6, f"{C(10.4, -1.5, 0)} - {C(7.4, -1.5, 0)}", ec=.4, sc=.4)
k.body('BOLT', 'metal').screws('z', -3, [(5, 0)], 4.4)

# ---- フック ----
sx = [(18.5 * math.cos(math.radians(a)), 0, 18.5 + 18.5 * math.sin(math.radians(a))) for a in range(200, -91, -29)] + [(18.5 * math.cos(math.radians(a)), 0, -18.5 + 18.5 * math.sin(math.radians(a))) for a in range(119, 381, 29)]
k = Kit('KIT_hook_box', 40, 80, 6, 1700)
k.body('', 'metal').curve(sx, 6)
k.body('TIP', 'rubber').curve([sx[0], ((sx[0][0] + sx[1][0]) / 2 - .5, 0, (sx[0][2] + sx[1][2]) / 2), sx[1]], 7.2).curve([sx[-1], ((sx[-1][0] + sx[-2][0]) / 2 + .5, 0, (sx[-1][2] + sx[-2][2]) / 2), sx[-2]], 7.2)
k = Kit('KIT_hook_box@hook-wall', 20, 40, 30, 1900)
k.body('', 'metal').add('f', -15, -11.6, R(20, 40, r=6), e=1).curve([(0, 13, 1), (0, 4, -3), (0, -4, -11), (0, -11, -9.4), (0, -12.4, 1)], 6)
k.body('TIP', 'rubber', q=.8).raw("sketch t1 on xz(12.4) { a = path([0, -3], line([3.4, -3]), arc([0, 6], through: [3.9, 3]), line([0, -3])) }").raw("t2 = revolve(t1, axis: y)")
k.body('SCREW', 'dark').screws('f', -11.8, [(0, 14.4), (0, -14.4)], 6)
k = Kit('KIT_hook_box@hook-carabiner', 40, 80, 8, 2000)
k.body('', 'metal').tube([(15, 0, 15), (15.6, 0, 36), (-15.6, 0, 36), (-15.6, 0, -36), (12, 0, -36), (12, 0, -17)], 8, bend=13)
k.body('GATE', 'dark').tube([(15, 0, 16), (12, 0, -18)], 5.6)
k.body('ACC', 'blue').tube([(14.3, 0, 7), (12.7, 0, -10)], 8.8)
k.body('PIN', 'metal').cyl('f', 2.6, -4.6, 4.6, (12.1, -20))

# ---- ベルト（長い向き・薄い向きは組み立てるときに合わせる） ----
k = Kit('KIT_strap_box', 200, 8, 40, 2000, u='xz', x=(-92, 32))
k.body('', 'cloth').add('z', -1.6, 1.6, R(200, 36, r=1), ec=.6, sc=.6)
k.body('STITCH', 'gray').add('z', 1.4, 1.95, rep(R(3.6, .8), [(-94 + 6.4 * i, y) for i in range(20) for y in (-14.6, 14.6)]))
b = k.body('BUCKLE', 'dark').add('z', -4, 4, R(50, 40, 64, 0, 8), e=2, s=2).sub('z', 1.6, 5, [R(1.4, 50, 58, 0)]).sub('z', -5, 5, rep(R(9, 7, r=2), [(66, -18.6), (66, 18.6)]))
k.body('PRONG', 'gray').add('z', -2, 2, rep(R(12, 5, r=1.6), [(66, -16.4), (66, 16.4)]), ec=.6)
k.body('ACC', 'blue').add('z', 3.6, 4.5, R(12, 5, 76, 0, 2))

# ---- 面ファスナー ----
k = Kit('KIT_velcro_box', 100, 4, 20, 2800)
k.body('', 'cloth').add('z', -2, -.9, R(100, 20, r=1))
k.body('HOOKS', 'dark').add('z', -1, .3, rep(R(1.1, 1.1), gridp(10, 7, 2.9, 2.6, 31.6, 0)), ec=.35)
k.body('LOOP', 'gray').add('f', -9.7, 9.7, ST([(-49.4, .1), (6, .1), (12, .6), (17, 1.7)], 1.1))
k.body('STITCH', 'white').add('z', .5, .82, [rep(R(2.4, .5), [(-46 + 4.2 * i, y) for i in range(12) for y in (-7.6, 7.6)])])

# ---- 磁石 ----
k = Kit('KIT_magnet_cylinder', 20, 4, 20, 1200, u='xz')
k.body('', 'metal', q=.5).rev('z', [(0, -2), (10, -2), (10, 2), (0, 2)], r=[0, .5, .5, 0])
k.body('POLE', 'red', flat='z').add('z', 1.9, 2.05, f"{C(17)} - {C(15.6)}").add('z', 1.9, 2.05, T('N', 7, 0, -3.5))
k = Kit('KIT_magnet_cylinder@mag-pot40', 40, 10, 40, 1700)
k.body('', 'metal', q=.5).rev('z', [(0, -5), (20, -5), (20, 5), (18, 5), (18, 1), (0, 1)], r=[0, 1.2, .6, .4, 0, 0])
k.body('CORE', 'dark', q=.5).add('z', 0, 4.8, f"{C(35.6)} - {C(9)}", ec=.4)
k.body('RING', 'brass').rev('z', [(3, 0), (5, 0), (5, 4.6), (4.4, 5), (3, 3.4)])
k.body('POLE', 'red', flat='z').add('z', 4.7, 4.95, f"{C(29)} - {C(27.4)}")

# ---- すき間のゴム ----
k = Kit('KIT_gasket_box', 1000, 5, 10, 700, u='yz')
k.body('', 'rubber', q=.02).add('x', -500, 500, f"{R(10, 1.6, 0, -1.7, .4)} + {C(5, .4, 0)} - {C(3, .4, 0)}")
k.body('TAPE', 'orange').add('z', -2.5, -2.3, R(1000, 7))

# ---- 網・ファンの覆い・窓（上下に抜ける向き） ----
k = Kit('KIT_mesh_cover_box', 200, 2, 200, 1100, u='xz')
k.body('', 'dark').add('z', -1, 1, f"{R(200, 200, r=9)} - {R(186, 186, r=5)}", ec=.4, sc=.4)
m = k.body('MESH', 'metal')
m.add('z', -.1, .6, rep(R(1.2, 187), [(-81.2 + 11.6 * i, 0) for i in range(15)]))
k.body('MESH2', 'metal').add('z', -.6, .1, rep(R(187, 1.2), [(0, -81.2 + 11.6 * i) for i in range(15)]))
k.body('SCREW', 'metal').screws('z', .9, corners(94, 94), 5, .8, slot=False)
k = Kit('KIT_mesh_cover_box-fanguard', 100, 8, 100, 3300, u='xz')
w_ = lambda r, z, d=2: [(r - d / 2, z - d / 2), (r + d / 2, z - d / 2), (r + d / 2, z + d / 2), (r - d / 2, z + d / 2)]
b = k.body('', 'metal', q=.9)
for r, z in ((47, -2.6), (39.4, .2), (31.8, 1.8), (24.2, 2.6), (16.6, 2.8)):
    b.rev('z', w_(r, z))
k.body('SPOKE', 'metal').tube([(-48, 0, -3), (-36, 0, -.4), (-14, 0, 1.4), (14, 0, 1.4), (36, 0, -.4), (48, 0, -3)], 2.4, bend=12).tube([(0, -48, -3), (0, -36, -.4), (0, -14, 1.4), (0, 14, 1.4), (0, 36, -.4), (0, 48, -3)], 2.4, bend=12)
k.body('LUG', 'metal').add('z', -4, -1.6, [f"{tn(S((44, 0), (60, 0), 9), a)} - {C(4.4, 60 * math.cos(math.radians(a)), 60 * math.sin(math.radians(a)))}" for a in (45, 135, 225, 315)])
k.body('BADGE', 'dark').cyl('z', 21, 1.4, 4, ec=.8)
k.body('ACC', 'blue').add('z', 3.8, 4.4, f"{C(15)} - {C(12.6)}")
k.body('SCREW', 'dark').screws('z', -1.8, [(60 * math.cos(math.radians(a)), 60 * math.sin(math.radians(a))) for a in (45, 135, 225, 315)], 6.4)
k = Kit('KIT_window_box', 100, 2, 100, 900, u='xz', x=(-36, 36), y=(-36, 36))
k.body('', 'glass').add('z', -.8, .8, R(98, 98, r=4), ec=.3, sc=.3)
k.body('FRAME', 'dark').add('z', -1, 1, f"{R(100, 100, r=5)} - {R(93, 93, r=3)}", ec=.4, sc=.4)
k.body('SCREW', 'metal').screws('z', .7, corners(43, 43), 4.6, .8)

# ---- 反射材 ----
k = Kit('KIT_reflector_box', 300, 1, 20, 1500, own=True)
k.body('', 'light').add('z', -.5, .1, R(300, 20, r=1))
k.body('STRIPE', 'red').add('z', 0, .32, rep(P([(-19, -9.4), (0, -9.4), (19, 9.4), (0, 9.4)]), [(-120 + 60 * i, 0) for i in range(5)]))
k.body('GRID', 'gray', flat='z').add('z', .2, .5, rep(tn(R(26.6, .35), 45), [(-141 + 9.4 * i, 0) for i in range(16)]) ).add('z', .2, .5, rep(tn(R(26.6, .35), -45), [(-141 + 9.4 * i, 0) for i in range(16)]))
k = Kit('KIT_reflector_box@ref-panel', 210, 2, 150, 2600, own=True)
k.body('', 'white').add('z', -1, .4, f"{R(210, 150, r=9)} - {rep(C(6), corners(95, 65))}", ec=.3)
hx = [(-84 + 14 * i + (7 if j % 2 else 0), -48.5 + 12.13 * j) for j in range(9) for i in range(13) if -84 + 14 * i + (7 if j % 2 else 0) < 90]
pr = k.body('PRISM', 'light')
for i in range(0, len(hx), 14):
    pr.add('z', .3, .9, rep(tn(NG(6, 12.6), 30), hx[i:i + 14]))
k.body('ACC', 'orange').add('z', .3, .8, f"{R(204, 144, r=7)} - {R(186, 126, r=4)} - {rep(C(9), corners(95, 65))}")
k = Kit('KIT_reflector_cylinder', 70, 5, 70, 2600, own=True, u='xz')
k.body('', 'dark', q=.4).rev('z', [(0, -2.5), (35, -2.5), (35, 1.6), (33, 2.5), (31, 2.5), (31, 1), (0, 1)], r=[0, .6, .6, .4, .3, 0, 0])
k.body('BASE', 'red', q=.5).cyl('z', 62.4, .6, 1.4)
hc = [(8 * i + (4 if j % 2 else 0), 6.93 * j) for j in range(-4, 5) for i in range(-4, 5) if math.hypot(8 * i + (4 if j % 2 else 0), 6.93 * j) < 27.6]
pr = k.body('PRISM', 'orange')
for i in range(0, len(hc), 14):
    pr.add('z', 1.2, 2.3, rep(tn(NG(6, 7.1), 30), hc[i:i + 14]), ec=.5)
k.body('BOLT', 'metal').cyl('z', 8, -3, -2.4)

# ---- ロープ（3本よりと両端の金具） ----
k = Kit('KIT_rope_cylinder', 6, 1000, 6, 2700, u='xz', z=(-470, 470))
for i in range(3):
    a = math.radians(120 * i)
    k.body('', 'cloth', f's{i}' if i else '', q=3).helix(2.9, 90, 10.6, 3.1, at=(0, 0, -477), x=(math.cos(a), math.sin(a), 0))
k.body('END', 'metal').rev('z', [(0, 474), (3.4, 474), (3.4, 500), (0, 500)], r=[0, .6, .8, 0]).rev('z', [(0, -500), (3.4, -500), (3.4, -474), (0, -474)], r=[0, .8, .6, 0])

# ---- つかむ手（前へ2本の指） ----
k = Kit('KIT_gripper_box', 100, 80, 100, 2800, x=(-6, 6), y=(-34, 4), z=(-8, 8))
k.body('', 'white').add('f', -50, -14, R(100, 80, r=12), e=3, s=4)
k.body('RAIL', 'metal').add('f', -15, -10, R(92, 30, r=2), ec=1).sub('f', -11.6, -9, rep(R(100, 3), [(0, -9), (0, 9)]))
for s, nm in ((1, 'FINGER'), (-1, 'FINGER.l')):
    f = k.body('FINGER', 'dark', '' if s > 0 else 'l')
    f.add('z', -20, 20, P([(s * 16, 13), (s * 46, 13), (s * 46, -4), (s * 38, -46), (s * 34, -50), (s * 27, -50), (s * 27, -6), (s * 16, -2)][::s], 2), ec=1.4, sc=1.4)
    p = k.body('PAD', 'rubber', '' if s > 0 else 'l').add('x', *((23.6, 27.6) if s > 0 else (-27.6, -23.6)), R(38, 34, -28, 0, 3))
    p.sub('x', *((22, 24.6) if s > 0 else (-24.6, -22)), rep(R(1.6, 40), [(-42 + 5.4 * i, 0) for i in range(6)]))
k.body('BOLT', 'metal').screws('f', 4, [(-41, 13), (-41, -13), (41, 13), (41, -13)], 6)
k.body('ACC', 'blue').add('z', 39.4, 40.6, S((-14, 32), (14, 32), 5))
k.body('PORT', 'rubber').add('f', -51, -49.4, C(18))

# ---- 円筒のセンサー（回る測距・筒のセンサー） ----
k = Kit('KIT_sensor_cylinder', 50, 40, 50, 2800, z=(-12, -7))
k.body('', 'white', q=.6).rev('z', [(0, -20), (24, -20), (25, -18), (25, -4), (23, -2), (0, -2)], r=[0, 1, 1.4, 1, .6, 0])
k.body('WINDOW', 'screen', q=.6).cyl('z', 45, -3, 11)
k.body('CAP', 'white', q=.6).rev('z', [(0, 10.6), (24, 10.6), (24, 15), (20, 20), (0, 20)], r=[0, .6, 3, 3, 0])
k.body('ACC', 'blue', q=.6).rev('z', [(22, -3), (23.6, -3), (23.6, -1.4), (22, -1.4)])
k.body('LENS', 'dark').add('f', 21.6, 22.9, rep(C(6), [(-4.4, 4), (4.4, 4)]))
k.body('MARK', 'dark').add('z', 19.7, 20.3, P([(-3, -13), (3, -13), (0, -18)]))
k.body('CABLE', 'rubber').cyl('f', 6, -28, -23, (0, -13), sc=.8)
