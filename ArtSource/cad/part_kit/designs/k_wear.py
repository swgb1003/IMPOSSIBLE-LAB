# 身に付ける物：靴（2026-12-25）。甲は 3D Builds の sculpt（足の形を作り、横から見た型紙で切り分ける＝本物の靴と同じ考え方）、靴底は CAD
from pd import *

ALL = lambda t: lift(ball([0, 0, 0], 900), t, .1)                       # 全体を t だけ太らせる


def smooth(ps):
    return f"spline({pts(ps)})"


def region(ps, r=8):
    """横から見た型紙 (y, z)。左右の両方に効く。"""
    return slab(P(ps, r), 300, on='yz')


def rows(rs, w=0., h=0., squeeze=1.0):
    """足の断面 (y, 幅, 下, 上) の並びを limb にする。w・h だけ細くする（内側の空洞用）。"""
    at = [[0, y * squeeze, (a + b) / 2] for y, _, a, b in rs]
    step = [abs(rs[min(i + 1, len(rs) - 1)][0] - rs[max(i - 1, 0)][0]) / (2 if 0 < i < len(rs) - 1 else 1) for i in range(len(rs))]
    return limb(at, [[max(4, r[1] - w), max(8, min(44, s * 1.05)), max(4, r[3] - r[2] - h)] for r, s in zip(rs, step)])


HALF = [(0, -142), (19, -137), (34, -122), (44, -95), (48, -60), (45.5, -18), (40, 25), (37.5, 68), (35.5, 104), (26, 131), (0, 141)]


def foot(g=0., k=1.0, half=HALF):
    """靴底の輪郭（左右対称。どちらの足にも使えるように）。g だけ外へ。"""
    q = [(x * k + (g if x else 0), y * k + (g if y > 0 else -g) * (abs(y) / 142)) for x, y in half]
    return smooth(q + [(-x, y) for x, y in reversed(q[1:-1])])


def side(ps, z):
    """横から見た曲線より上（下）の範囲。z はどこまでか。"""
    return f"path({pt(ps[0])}, spline({pts(ps[1:])}), line({pt((ps[-1][0], z))}), line({pt((ps[0][0], z))}))"


def shift(ps, d):
    return [(y, z + d) for y, z in ps]


# ---- スニーカー ----
UP = [(-117, 58, -58, -5), (-90, 86, -62, 4), (-55, 94, -62, 14), (-18, 87, -62, 31), (22, 78, -62, 47), (70, 71, -62, 51), (112, 62, -60, 50)]
FLOOR = carve(slab('rect(300, 400)', 80, at=[0, 0, -76]))
throat = limb([[0, -52, 17], [0, -18, 37], [0, 16, 56]], [[17, 18, 22], [23, 30, 24], [30, 34, 28]])
mouth = ball([0, 66, 58], [52, 104, 62])
last = melt([rows(UP), FLOOR], blend=2)
panel = lambda t, *r: ['last()', ALL(t), f"keep({r[0]}, blend: 0.4)", carve(rows(UP, 5, 5)), *r[1:]]
TOP = [(-150, -13), (-128, -20), (-90, -28), (-40, -31), (10, -29), (60, -24), (110, -18), (150, -14)]
LOW = [(-150, -38), (-125, -46.5), (-95, -51), (-55, -52), (20, -52), (90, -52), (125, -49), (150, -44)]

k = Kit('KIT_shoe_box', 100, 110, 285, 5600)
k.body('', 'white').sculpt([melt(['last()', carve(rows(UP, 11, 11, .955), 1), carve(ball([0, 66, 56], [62, 118, 72]), 2), carve(throat, 2)])], detail=1.0, tris=1200, lets=[('last', last)])
tr = k.body('TRIM', 'gray')
tr.sculpt(panel(1.5, region([(-170, -60), (-170, 30), (-112, 30), (-106, 6), (-92, -13), (-62, -22), (-20, -27), (-20, -60)], 9)), detail=1.0, tris=420, lets=[('last', last)])
k.body('TRIM', 'gray', sub='heel').sculpt(panel(1.5, region([(170, -60), (170, 26), (116, 26), (103, 6), (80, -10), (48, -20), (30, -27), (30, -60)], 9), carve(mouth, 2)), detail=1.0, tris=360, lets=[('last', last)])
k.body('TRIM', 'gray', sub='eyestay').sculpt(panel(1.6, region([(-69, 0), (-52, 6), (-10, 17), (10, 23), (22, 34), (22, 70), (-69, 70)], 7), carve(throat, 1), carve(mouth, 2)), detail=1.0, tris=460, lets=[('last', last)])
k.body('COLLAR', 'cloth').sculpt(['last()', ALL(2.2), f"keep({region([(14, 80), (14, 43), (26, 31), (55, 27), (92, 31), (140, 39), (140, 80)], 8)}, blend: 3)", carve(rows(UP, 17, 17, .93), 2), carve(mouth, 4), carve(throat, 2)],
                                 detail=1.0, tris=620, lets=[('last', last)])
k.body('COLLAR', 'cloth', sub='tongue').sculpt([limb([[0, -54, 12], [0, -18, 30], [0, 10, 46], [0, 19, 54]], [[30, 12, 6], [38, 12, 8], [46, 11, 8], [44, 8, 7]])], detail=1.1, tris=200)
k.body('COLLAR', 'cloth', sub='vents').sculpt(['last()', melt([ball([x, y, 16 + (y + 74) * .3 - x * x * .02], [3.6, 3.6, 1.2]) for y, xs in ((-74, (-21, -7, 7, 21)), (-84, (-14, 0, 14)), (-94, (-20, -7, 7, 20))) for x in xs], on_surface=0), carve('last()', 0.05)],
                                              blend=.1, detail=.7, tris=200, lets=[('last', last)])
top = lambda y: 21 + (y + 40) * .56
eyes = [-43, -30, -17, -4, 9]
lace = []
for i, y in enumerate(eyes):
    w = 16 + i * 1.6
    if i < len(eyes) - 1:
        for s in (-1, 1):
            z0, z1 = top(y), top(eyes[i + 1])
            lace.append(limb([[s * (w + 3), y, z0 - 1.2], [s * w * .5, y + 3.2, z0 + 5.4], [0, y + 6.5, (z0 + z1) / 2 + (6.5 if s > 0 else 4.4)], [-s * w * .5, y + 9.8, z1 + 5.2], [-s * (w + 4.4), eyes[i + 1], z1 - 1.2]], [[5.4, 5.4, 2.6]] * 5, blend=.4))
lace.append(limb([[-19, eyes[0], 18.8], [0, eyes[0] - 1, 25.5], [19, eyes[0], 18.8]], [[5.4, 5.4, 2.6]] * 3, blend=.4))
z = top(9)
for s in (-1, 1):
    lace += [limb([[0, 7, z + 4], [s * 15, -2, z + 4.6], [s * 30, -5, z - 6], [s * 33, 6, z - 9], [s * 19, 11, z], [0, 8, z + 4]], [[4.6, 4.6, 3]] * 6, blend=.6),
             limb([[0, 7, z + 3.4], [s * 10, -12, z + .6], [s * 19, -30, z - 11], [s * 28, -38, z - 21]], [[4, 4, 3]] * 4, blend=.6)]
lace.append(ball([0, 7, z + 4], [10, 8, 7], blend=.8))
k.body('TRIM', 'gray', sub='lace').sculpt(lace, blend=.5, detail=.7, tris=900)
k.body('EYE', 'metal').sculpt([ball([19 + i * 1.6, y, top(y) - .4], [6.6, 6.6, 4.6], pair=True, turn=[0, 26, 0]) for i, y in enumerate(eyes)], blend=.1, detail=.7, tris=160)
k.body('SOLE', 'white', sub='mid', q=.8).loft([(-56, foot(-4)), (-46, foot(0)), (-30, foot(0)), (-8, foot(-4.5))]).sub('x', -80, 80, side(TOP, 40)).sub('x', -80, 80, side(shift(LOW, 0), -90))
k.body('TRIM', 'gray', sub='line').add('z', -60, 0, foot(1.1)).sub('x', -80, 80, side(shift(LOW, 8.6), 40)).sub('x', -80, 80, side(shift(LOW, 6.6), -90))
t = k.body('TREAD', 'rubber', q=.8).add('z', -60, -20, foot(-1.2)).sub('x', -80, 80, side(shift(LOW, 1), 40)).sub('x', -80, 80, side(shift(LOW, -3), -90))
t.sub('z', -70, -53, [rep(R(120, 3), [(0, y) for y in range(-98, 100, 12)]), R(3, 230)])
k.body('ACC', 'blue').sculpt(panel(1.2, region([(-22, -60), (-11, -60), (30, 16), (19, 16)], 1.5)), detail=.9, tris=130, lets=[('last', last)])
k.body('ACC', 'blue', sub='2').sculpt(panel(1.2, region([(-4, -60), (7, -60), (48, 16), (37, 16)], 1.5)), detail=.9, tris=130, lets=[('last', last)])

# ---- 安全靴（くるぶしまでの革靴。つま先に硬い先芯） ----
SF = [(-122, 64, -64, 4), (-92, 92, -64, 14), (-55, 98, -64, 24), (-16, 90, -64, 42), (24, 80, -64, 55), (72, 74, -64, 54), (116, 66, -62, 46)]
SK = [([0, 62, 4], [70, 108, 60]), ([0, 66, 34], [70, 104, 50]), ([0, 70, 58], [76, 108, 30])]
shaft = lambda w=0.: limb([a for a, _ in SK], [[d[0] - w, d[1] - w, d[2]] for _, d in SK], blend=10)
FL2 = carve(slab('rect(300, 400)', 80, at=[0, 0, -74]))
boot = melt([rows(SF), shaft(), FL2, carve(slab('rect(300, 400)', 60, at=[0, 0, 88]), 1)], blend=3)
th2 = limb([[0, -44, 34], [0, -10, 53], [0, 8, 76]], [[17, 18, 20], [24, 34, 26], [30, 40, 40]])
hole = [carve(shaft(12), 1), carve(rows(SF, 12, 12, .95), 1)]
pan2 = lambda t, r, *c: ['boot()', ALL(t), f"keep({r}, blend: 0.4)", carve(rows(SF, 5, 5)), carve(shaft(5)), *c]
TP = [(-155, -16), (-128, -24), (-90, -30), (-40, -32), (10, -31), (60, -29), (110, -26), (155, -22)]
LW = [(-155, -44), (-128, -53), (-98, -57), (-55, -57.5), (20, -57.5), (90, -57.5), (128, -55.5), (155, -51)]
k = Kit('KIT_shoe_box@shoe-safety', 105, 130, 300, 5600)
k.dz = -6.6
k.body('', 'yellow').sculpt(['boot()', *hole, carve(th2, 2)], detail=1.05, tris=1300, lets=[('boot', boot)])
k.body('TRIM', 'dark').sculpt(pan2(2.0, region([(-175, -70), (-175, 40), (-104, 40), (-98, 22), (-88, -8), (-70, -24), (-20, -33), (-20, -70)], 9)), detail=1.05, tris=420, lets=[('boot', boot)])
k.body('TRIM', 'dark', sub='heel').sculpt(pan2(1.6, region([(175, -70), (175, 22), (108, 22), (88, 0), (52, -18), (34, -28), (34, -70)], 9)), detail=1.05, tris=360, lets=[('boot', boot)])
k.body('TRIM', 'dark', sub='eyestay').sculpt(pan2(1.6, region([(-66, 14), (-48, 19), (-6, 32), (12, 40), (28, 50), (38, 62), (38, 90), (-66, 90)], 7), carve(th2, 1)), detail=1.05, tris=460, lets=[('boot', boot)])
k.body('COLLAR', 'cloth').sculpt(['boot()', ALL(2.6), f"keep({region([(24, 90), (24, 54), (44, 44), (90, 42), (150, 46), (150, 90)], 8)}, blend: 3)", carve(shaft(18), 3), carve(rows(SF, 18, 18, .93)), carve(th2, 2)],
                                 detail=1.1, tris=520, lets=[('boot', boot)])
k.body('COLLAR', 'cloth', sub='tongue').sculpt([limb([[0, -46, 27], [0, -14, 46], [0, 6, 58], [0, 14, 64]], [[30, 12, 7], [40, 12, 9], [50, 13, 12], [48, 9, 9]])], detail=1.2, tris=200)
eyes = [-38, -25, -12, 1, 13]
hts = [30, 37.6, 45.6, 53.4, 62]
lace = []
for i in range(4):
    w = 16.5 + i * 1.8
    y, y1, z0, z1 = eyes[i], eyes[i + 1], hts[i], hts[i + 1]
    for q in (-1, 1):
        lace.append(limb([[q * (w + 3.5), y, z0 - 1], [q * w * .5, y + 3.2, z0 + 7.4], [0, (y + y1) / 2, (z0 + z1) / 2 + (10.4 if q > 0 else 8.2)], [-q * w * .5, y1 - 3.2, z1 + 7.2], [-q * (w + 5), y1, z1 - 1]], [[4.6, 4.6, 3.4]] * 5, blend=.4))
lace.append(limb([[-20, eyes[0], hts[0] - 1], [0, eyes[0] - 1, hts[0] + 8], [20, eyes[0], hts[0] - 1]], [[4.6, 4.6, 3.4]] * 3, blend=.4))
for q in (-1, 1):
    lace += [limb([[0, 10, 67], [q * 16, 2, 67], [q * 31, -2, 56], [q * 34, 9, 52], [q * 20, 14, 62], [0, 11, 67]], [[4.2, 4.2, 3.4]] * 6, blend=.6),
             limb([[0, 10, 66.6], [q * 12, -8, 63], [q * 22, -26, 50], [q * 31, -34, 40]], [[4, 4, 3.4]] * 4, blend=.6)]
lace.append(ball([0, 10, 67], [10, 8, 7], blend=.8))
k.body('LACE', 'gray').sculpt(lace, blend=.5, detail=.75, tris=820)
k.body('EYE', 'metal').sculpt([ball([20 + i * 1.8, y, h - .6], [7, 7, 5], pair=True, turn=[0, 28, 0]) for i, (y, h) in enumerate(zip(eyes, hts))], blend=.1, detail=.75, tris=160)
kf = 1.055
s_ = k.body('SOLE', 'rubber', q=.8).loft([(-62, foot(-3, kf)), (-50, foot(0, kf)), (-32, foot(0, kf)), (-10, foot(-3, kf))]).sub('x', -80, 80, side(TP, 60)).sub('x', -80, 80, side(LW, -90))
s_.sub('z', -70, -52.5, [rep(R(120, 5), [(0, y) for y in range(-108, 116, 14)]), R(4, 236, -16), R(4, 236, 16)])
k.body('ACC', 'orange').sculpt(pan2(1.3, region([(58, 20), (150, 20), (150, 31), (58, 31)], 1.5)), detail=1, tris=240, lets=[('boot', boot)])

# ---- 長靴（ゴム。つま先と かかとは補強、口に太い縁） ----
RF = [(-116, 64, -152, -106), (-86, 86, -152, -88), (-50, 92, -152, -74), (-12, 86, -152, -58), (26, 82, -152, -40), (70, 80, -152, -30), (106, 70, -152, -40)]
RS = [([0, 56, -92], [80, 104, 60]), ([0, 58, -40], [84, 106, 60]), ([0, 62, 30], [94, 116, 70]), ([0, 60, 100], [102, 126, 60]), ([0, 59, 146], [103, 127, 40])]
leg = lambda w=0., up=0.: limb([[a[0], a[1], a[2] + up * i / 4] for i, (a, _) in enumerate(RS)], [[d[0] - w, d[1] - w, d[2]] for _, d in RS], blend=18)
FL3 = carve(slab('rect(300, 400)', 80, at=[0, 0, -164]))
wel = melt([rows(RF), leg(), FL3, carve(slab('rect(300, 400)', 60, at=[0, 0, 178]), 1)], blend=4)
pan3 = lambda t, r, *c: ['wel()', ALL(t), f"keep({r}, blend: 0.6)", carve(rows(RF, 5, 5)), carve(leg(5, 30)), *c]
T3 = [(-150, -110), (-124, -117), (-90, -122), (-40, -124), (10, -122), (60, -118), (110, -114), (150, -111)]
L3 = [(-150, -136), (-124, -144), (-94, -147.5), (-55, -148), (20, -148), (90, -148), (124, -146), (150, -142)]
k = Kit('KIT_shoe_box@shoe-boots', 105, 300, 290, 4600)
k.body('', 'yellow').sculpt(['wel()', carve(leg(8, 30), .6), carve(rows(RF, 10, 10, .95), 2)], detail=1.4, tris=1500, lets=[('wel', wel)])
k.body('TRIM', 'dark').sculpt(pan3(2.2, region([(-175, -160), (-175, -80), (-112, -80), (-100, -98), (-74, -112), (-30, -121), (-30, -160)], 10)), detail=1.3, tris=360, lets=[('wel', wel)])
k.body('TRIM', 'dark', sub='heel').sculpt(pan3(2.0, region([(175, -160), (175, -72), (100, -72), (84, -92), (56, -106), (36, -116), (36, -160)], 10)), detail=1.3, tris=320, lets=[('wel', wel)])
k.body('TRIM', 'dark', sub='rim').sculpt([limb([[51.5 * math.cos(a), 59 + 63.5 * math.sin(a), 146] for a in [i * math.pi / 8 for i in range(17)]], [[7, 7, 9]] * 17)], detail=1.2, tris=520)
k.body('TRIM', 'dark', sub='tab').sculpt([limb([[49, 48, 120], [56, 50, 138], [57, 59, 143], [56, 68, 138], [49, 70, 120]], [[4, 9, 9]] * 5, pair=True)], detail=1.0, tris=220)
b_ = k.body('SOLE', 'rubber', q=.8).loft([(-153, foot(-3)), (-141, foot(0)), (-128, foot(0)), (-104, foot(-3.5))]).sub('x', -80, 80, side(T3, -60)).sub('x', -80, 80, side(L3, -190))
b_.sub('z', -165, -143.5, [f"{R(120, 5, 0, y)}" for y in range(-102, 112, 13)] + [R(4, 226)])
k.body('ACC', 'orange').sculpt(pan3(1.4, region([(-40, 98), (150, 98), (150, 116), (-40, 116)], 1.5)), detail=1.2, tris=420, lets=[('wel', wel)])
k.body('ACC', 'orange', sub='low').sculpt(pan3(1.4, region([(-40, 88), (150, 88), (150, 92), (-40, 92)], .8)), detail=1.0, tris=300, lets=[('wel', wel)])

# ---- サンダル（足の形に沿う帯 2 本と、かかとの帯。中敷きは足の形にくぼませる） ----
FT = [(-112, 66, -34, 2), (-84, 82, -34, 9), (-48, 86, -34, 18), (-10, 78, -34, 26), (30, 66, -34, 29), (72, 62, -34, 30), (106, 56, -34, 30)]
ft = melt([rows(FT)], blend=2)
CUTB = carve(slab('rect(300, 400)', 40, at=[0, 0, -40]))
band = lambda t, r, *c: ['ft()', ALL(t), f"keep({r}, blend: 1)", *c, carve('ft()', .3), CUTB]
ks = .945
T4 = [(-145, -8), (-120, -13), (-85, -16), (-40, -16.5), (10, -15), (60, -12), (105, -9), (145, -5)]
L4 = [(-145, -21), (-120, -26.5), (-90, -29.4), (-50, -30), (20, -30), (90, -30), (120, -28.5), (145, -25)]
k = Kit('KIT_shoe_box@shoe-sandal', 100, 60, 270, 4600)
k.body('', 'dark').sculpt(band(3.4, region([(-104, -60), (-68, -60), (-54, 60), (-84, 60)], 2)), detail=.9, tris=460, lets=[('ft', ft)])
k.body('', 'dark', sub='2').sculpt(band(3.4, region([(-6, -60), (26, -60), (10, 60), (-18, 60)], 2)), detail=.9, tris=460, lets=[('ft', ft)])
k.body('', 'dark', sub='3').sculpt(band(3.0, region([(14, -8), (90, 2), (150, 6), (150, 23), (90, 18), (10, 8)], 2)), detail=.9, tris=420, lets=[('ft', ft)])
k.body('LINING', 'gray').sculpt(['ft()', ALL(.8), f"keep({region([(-107, -60), (-65, -60), (-51, 60), (-87, 60)], 2)}, blend: 0.6)", carve(rows(FT, 3, 3), .3), CUTB], detail=.9, tris=300, lets=[('ft', ft)])
k.body('LINING', 'gray', sub='2').sculpt(['ft()', ALL(.8), f"keep({region([(-9, -60), (29, -60), (13, 60), (-21, 60)], 2)}, blend: 0.6)", carve(rows(FT, 3, 3), .3), CUTB], detail=.9, tris=300, lets=[('ft', ft)])
for i, (y, z_) in enumerate(((-77, -3), (7, 9), (60, 9))):
    s_ = [(y - 9, z_ - 9), (y + 9, z_ - 9), (y + 9, z_ + 9), (y - 9, z_ + 9)]
    q = [(y - 5.5, z_ - 5.5), (y + 5.5, z_ - 5.5), (y + 5.5, z_ + 5.5), (y - 5.5, z_ + 5.5)]
    k.body('EYE', 'metal', sub=str(i)).sculpt(['ft()', ALL(5.2), f"keep({region(s_, 2)}, blend: 0.6)", carve(region(q, 1), .4), carve('ft()', .1), carve(ball([0, y, z_ + 40], [50, 60, 60]))], detail=.8, tris=150, lets=[('ft', ft)])
k.body('FOOTBED', 'foam', q=.8).loft([(-24, foot(-2, ks)), (-14, foot(-1.2, ks)), (-2, foot(-3, ks))]).sub('x', -80, 80, side(T4, 40))
k.body('SOLE', 'rubber', sub='mid', q=.8).loft([(-34, foot(-2.5, ks)), (-24, foot(0, ks)), (-6, foot(-.6, ks))]).sub('x', -80, 80, side(shift(T4, -5), 40)).sub('x', -80, 80, side(L4, -90)).sub('z', -50, -27.4, [rep(R(120, 3.4), [(0, y) for y in range(-100, 104, 11)]), R(3.4, 214, -13), R(3.4, 214, 13)])
k.body('ACC', 'orange').add('z', -40, 0, foot(.7, ks)).sub('x', -80, 80, side(shift(T4, -7.4), 40)).sub('x', -80, 80, side(shift(T4, -9.6), -90))
