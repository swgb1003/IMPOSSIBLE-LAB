# 雨と風の実験場（写真のような見た目の版）を組み立てる（2026-12-24）
# 試験棟（20 × 20 m）の中央に散水の架台、左に送風機、右に操作の台と配管、奥に輪のトンネル。トンネルの先は草原（窓の外と同じ写真）。
# 座標は研究所と同じ（X 右、Y 奥、Z 上、m）。原点＝測定位置（人の立つ所）の床。使う人は (0, -4.5) に立って奥を向く
# 部材は 3D Builds の CAD（ArtSource/cad/lab/designs/g_rain.py・h_rain_gear.py と研究所の部材）、小物は Poly Haven（CC0）
# 実行：LAB=rain blender.exe -b --factory-startup -P ArtSource/blender/lab_photo/rain.py   → out_rain/room.blend
import sys, os
os.environ['LAB'] = 'rain'
sys.path.insert(0, "D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo")
bpy = __import__('bpy')
bpy.ops.wm.read_factory_settings(use_empty=True)
from kit import *

S = Soup()
X, Y0, Y1 = 10.0, -12.0, 8.0            # 試験棟の内側：左右、手前、奥
RCZ, RIN, ROUT = 2.2, 4.60, 5.20        # トンネルの輪：中心の高さ、内側と外側の半径
YT = 18.55                              # トンネルの口
AP1, APX = 31.7, 10.9                   # 外の舗装の端
RIG = 3.75                              # 散水の架台の下面
C2 = 2.7
PANEL, DARK, LIGHT, YEL, WHT = lin('#d3d6d6'), lin('#34383d'), lin('#aeb3b5'), lin('#e0a21c'), lin('#dcdeda')
ph = lambda *a, **k: ph_put(S, *a, **k)
wall = {'L': lambda y, z=0, d=0: mtx(-X + d, y, z, 90), 'R': lambda y, z=0, d=0: mtx(X - d, y, z, -90), 'F': lambda x, z=0, d=0: mtx(x, Y1 - d, z, 0), 'B': lambda x, z=0, d=0: mtx(x, Y0 + d, z, 180)}


def aim(x, y, tx, ty, z=0):
    """(x, y) に置き、前（-Y）を (tx, ty) へ向ける。"""
    return mtx(x, y, z, math.degrees(math.atan2(tx - x, -(ty - y))))


def tube(group, pts, d, col, mr, seg=14, weight=1.0):
    """まっすぐな管をつなぐ（曲がり角は球）。"""
    for p, q in zip(pts, pts[1:]):
        p, q = Vector(p), Vector(q); a = (q - p).normalized(); u = a.orthogonal().normalized(); w = a.cross(u)
        co = [tuple(c + (u * math.cos(t) + w * math.sin(t)) * d / 2) for c in (p, q) for t in [math.tau * i / seg for i in range(seg)]]
        solid(S, group, co, [(i, (i + 1) % seg, seg + (i + 1) % seg, seg + i) for i in range(seg)], col=col, mr=mr, smooth=True, weight=weight)
    for c in pts[1:-1]:
        co, f, n = [], [], 7
        for i in range(n + 1):
            for j in range(seg):
                a, b = math.pi * i / n, math.tau * j / seg
                co.append((c[0] + d * .52 * math.sin(a) * math.cos(b), c[1] + d * .52 * math.sin(a) * math.sin(b), c[2] + d * .52 * math.cos(a)))
        for i in range(n):
            for j in range(seg):
                f.append((i * seg + j, (i + 1) * seg + j, (i + 1) * seg + (j + 1) % seg, i * seg + (j + 1) % seg))
        solid(S, group, co, f, col=col, mr=mr, smooth=True, weight=weight)


def flat(x0, y0, x1, y1, col, z=.0025, turn=0.0, c=None):
    """床に塗った四角。"""
    p = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    if turn:
        c = c or ((x0 + x1) / 2, (y0 + y1) / 2); t = math.radians(turn)
        p = [(c[0] + (x - c[0]) * math.cos(t) - (y - c[1]) * math.sin(t), c[1] + (x - c[0]) * math.sin(t) + (y - c[1]) * math.cos(t)) for x, y in p]
    solid(S, 'paint.grate', [(x, y, z) for x, y in p], [(0, 1, 2, 3)], col=col, mr=(0, .42))


def flatring(r, w, col, a0=0, a1=360, seg=72):
    co, f = [], []
    for i in range(seg + 1):
        a = math.radians(a0 + (a1 - a0) * i / seg)
        co += [((r - w / 2) * math.sin(a), (r - w / 2) * math.cos(a), .0025), ((r + w / 2) * math.sin(a), (r + w / 2) * math.cos(a), .0025)]
    solid(S, 'paint.grate', co, [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(seg)], col=col, mr=(0, .42))


# ================= 床 =================
ZONE[0] = 'room'
for x0, y0, x1, y1 in ((-X, Y0, X, Y1), (-4.3, Y1, 4.3, YT), (-APX, YT, APX, AP1)):
    solid(S, 'floor', [(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], [(0, 1, 2, 3)], scale=4.0)
# 塗装の線：測定位置の輪、1 m ごとの目盛り、立入の線、トンネルの車線、送風口の前のしま
flatring(.75, .035, WHT); flatring(1.5, .035, WHT)
for i in range(-3, 4):
    for j in range(-3, 4):
        if (i, j) != (0, 0):
            flat(i - .07, j - .0125, i + .07, j + .0125, WHT); flat(i - .0125, j - .07, i + .0125, j - .0126, WHT); flat(i - .0125, j + .0126, i + .0125, j + .07, WHT)
for s in (-1, 1):
    flat(-3.46, s * 3.42 - .04, 3.46, s * 3.42 + .04, YEL); flat(s * 3.42 - .04, -3.379, s * 3.42 + .04, 3.379, YEL)
    flat(s * 2.0 - .05, 3.95, s * 2.0 + .05, YT, WHT)
for i in range(9):
    flat(-5.25, -2.35 + i * .56, -4.55, -2.35 + i * .56 + .13, YEL, turn=32)
flat(-4.42, -2.6, -4.34, 2.7, YEL)
lay = lambda x0, y, size=0: (lambda x: mtx(x0 + x, y, .0025) @ Matrix.Rotation(-math.pi / 2, 4, 'X'))
letters(S, 'paint.grate', '試験区画', .26, .0002, lay(-2.55, -3.12), col=WHT, mr=(0, .42))
for d in (4, 6, 8, 10, 12, 14, 16):
    letters(S, 'paint.grate', f'{d}', .34, .0002, lay(2.45, d), col=WHT, mr=(0, .42))
    flat(2.05, d - .02, 2.25, d + .02, WHT)
# 排水の溝：試験区画のまわりとトンネルの両わき
for i in range(8):
    c = -3.5 + i
    for s in (-1, 1):
        place(S, 'RAIN_drain', mtx(c, s * 3.85, .001), group='paint.grate'); place(S, 'RAIN_drain', mtx(s * 3.85 + 0, c * .925, .001, 90, scale=(.925, 1, 1)), group='paint.grate')
for i in range(10):
    for s in (-1, 1):
        place(S, 'RAIN_drain', mtx(s * 3.62, 8.56 + i, .001, 90), group='paint.grate')

# ================= 試験棟の壁・窓・柱・屋根 =================
BAY = [-12, -8, -4, 0, 4, 8]
WINB = [1, 2, 3]                        # 右の壁の、大きな窓の区画
ZH, ZW1, ZL0, ZL1 = 1.1, 3.6, 5.0, 6.8  # 腰壁の高さ、右の窓の上、左の高窓の下と上
TOP = 8.75


def sheet(side, c, z0, z1):
    """波形の壁板 1 枚（幅 1 m）。"""
    place(S, 'RAIN_wall', wall[side](c, z0) @ Matrix.Diagonal((1, 1, z1 - z0, 1)), weight=.45)


def dado(side, a, b, skip=()):
    """コンクリートの腰壁（a〜b、2 m ごとの板）。"""
    n = max(1, round((b - a) / 2)); w = (b - a) / n
    for i in range(n):
        c = a + (i + .5) * w
        if not any(p < c < q for p, q in skip):
            box(S, 'concrete', wall[side](c, ZH / 2, -.02) @ Matrix.Translation((0, 0, 0)), (w - .012, .20, ZH), bevel=.008, scale=C2, faces='xXyzZ', uvlocal=False, weight=.8)


for i in range(20):
    c = Y0 + .5 + i
    b = int((c - Y0) // 4)
    sheet('L', c, ZH, ZL0); sheet('L', c, ZL1, TOP)
    if b in WINB:
        sheet('R', c, ZW1, TOP)
    else:
        sheet('R', c, ZH, TOP)
    x = -X + .5 + i
    if abs(x) > 2.1:
        sheet('B', x, ZH, TOP)
    else:
        sheet('B', x, 3.3, TOP)
dado('L', Y0, Y1); dado('R', Y0, Y1); dado('B', -X, -2.05); dado('B', 2.05, X)
dado('F', -X, -5.0); dado('F', 5.0, X)


def framed(side, a, b, z0, z1, rows, group='window'):
    """方立・横桟・ガラスの窓（区画 a〜b）。"""
    c, w = (a + b) / 2, b - a - .34
    n = 4
    for i in range(n + 1):
        place(S, 'LAB_mullion', wall[side](c, 0, -.05) @ mtx((i / n - .5) * w, 0, z0) @ Matrix.Diagonal((1, 1, z1 - z0, 1)), weight=.6)
    for z in [z0 + .03] + [z0 + (z1 - z0) * (k + 1) / rows for k in range(rows - 1)] + [z1 - .03]:
        place(S, 'LAB_transom', wall[side](c, z, -.05) @ Matrix.Diagonal((w, 1, 1, 1)), weight=.6)
    g = wall[side](c, 0, -.06)
    solid(S, group, [tuple(g @ Vector(v)) for v in ((-w / 2 - .1, 0, z0), (w / 2 + .1, 0, z0), (w / 2 + .1, 0, z1), (-w / 2 - .1, 0, z1))], [(0, 1, 2, 3)])


for b in WINB:
    framed('R', BAY[b], BAY[b + 1], ZH, ZW1, 2)
for b in range(5):
    framed('L', BAY[b], BAY[b + 1], ZL0, ZL1, 1)
for b in range(6):
    y = (BAY[b] + (.22 if b == 0 else -.22 if b == 5 else 0))
    for s in (-1, 1):
        place(S, 'RAIN_column', mtx(s * (X - .26), y, 0, 90, scale=(1, 1, 7.5)), weight=.6)
        place(S, 'RAIN_colbase', mtx(s * (X - .33), y, 0, 90), weight=.5)
        ZONE[0] = 'top'
        place(S, 'RAIN_roof', mtx(-X, y, 7.5) if s < 0 else mtx(X, y, 7.5) @ Matrix.Diagonal((-1, 1, 1, 1)), weight=.5)
        ZONE[0] = 'room'
# 屋根の板とその下の横材
slope = math.atan2(.16, X)
ZONE[0] = 'top'
for i in range(20):
    for s in (-1, 1):
        m = Matrix.Translation((s * X, Y0 + .5 + i, 8.56)) @ Matrix(((0, 0, -s, 0), (1, 0, 0, 0), (0, 1, .016, 0), (0, 0, 0, 1))) @ Matrix.Diagonal((1, 1, X, 1))
        place(S, 'RAIN_wall', m, weight=.35)
for s in (-1, 1):
    for k in range(5):
        x = s * (1.0 + k * 2.1)
        box(S, 'paint', mtx(x, (Y0 + Y1) / 2, 8.49 + (X - abs(x)) * .016), (.07, 20, .14), col=DARK, mr=(0, .46), faces='xXz', weight=.35)

# ================= 奥の壁（丸い開口）とトンネル =================
ZONE[0] = 'room'
RO = 5.42


def gable():
    """波形の壁に、輪の開口をあける。"""
    prof = [(-X, 0)]
    for i in range(100):
        x = -X + .2 * i
        prof += [(x + .03, 0), (x + .046, .026), (x + .154, .026), (x + .17, 0)]
    prof += [(X, 0)]

    def cut(x):
        k = RO * RO - x * x
        return (RCZ - math.sqrt(k), RCZ + math.sqrt(k)) if k > 0 else None
    for (a, da), (b, db) in zip(prof, prof[1:]):
        A, B = cut(a), cut(b)
        for lo, hi in (((ZH, ZH), (TOP, TOP)),) if not A and not B else (((ZH, ZH), ((A or (RCZ, RCZ))[0], (B or (RCZ, RCZ))[0])), (((A or (RCZ, RCZ))[1], (B or (RCZ, RCZ))[1]), (TOP, TOP))):
            lo = (min(lo[0], hi[0]), min(lo[1], hi[1]))
            if hi[0] - lo[0] < 1e-3 and hi[1] - lo[1] < 1e-3:
                continue
            solid(S, 'paint', [(a, Y1 + da, lo[0]), (b, Y1 + db, lo[1]), (b, Y1 + db, hi[1]), (a, Y1 + da, hi[0])], [(0, 1, 2, 3)], col=PANEL, mr=(0, .4), weight=.5)


gable()
# 開口のふち（張り出した輪の枠）
seg, a0 = 72, math.radians(115.5)
ri, ro, y0, y1 = 4.62, 5.62, Y1 - .16, Y1 + .06
co, f = [], []
for i in range(seg + 1):
    a = -a0 + 2 * a0 * i / seg
    for r, y in ((ri, y1), (ri, y0 + .03), (ri + .03, y0), (ro - .03, y0), (ro, y0 + .03), (ro, y1)):
        co.append((r * math.sin(a), y, RCZ + r * math.cos(a)))
for i in range(seg):
    for k in range(5):
        f.append((6 * i + k + 1, 6 * i + k, 6 * (i + 1) + k, 6 * (i + 1) + k + 1))
solid(S, 'paint', co, f, col=lin('#c9ccca'), mr=(0, .38), weight=.9)
for i in range(27):                     # ボルト
    a = -a0 + 2 * a0 * (i + .5) / 27
    for r in (4.86, 5.44):
        m = Matrix.Translation((r * math.sin(a), y0 - .011, RCZ + r * math.cos(a))) @ Matrix.Rotation(math.pi / 2, 4, 'X')
        co = [tuple(m @ Vector((.026 * math.cos(math.tau * k / 6), .026 * math.sin(math.tau * k / 6), z))) for z in (.011, -.011) for k in range(6)]
        solid(S, 'paint', co, [tuple(range(6))] + [(k, k + 6, (k + 1) % 6 + 6, (k + 1) % 6) for k in range(6)], col=lin('#8e9297'), mr=(1, .36), weight=.4)
ZONE[0] = 'tun'
SEG = [22.5 * i for i in range(-5, 6)]
ringm = lambda y, a: Matrix.Translation((0, y, RCZ)) @ Matrix.Rotation(math.radians(a), 4, 'Y')
for i in range(6):
    for a in SEG:
        place(S, 'RAIN_ring', ringm(8.27 + 2 * i, a))
        if i < 5:
            place(S, 'RAIN_liner', ringm(9.27 + 2 * i, a), weight=.8)

# ================= 頭上：散水の架台・空調管・照明 =================
ZONE[0] = 'top'
E = 3.174
for s in (-1, 1):
    for c in (-2, 0, 2):
        place(S, 'RAIN_truss', mtx(c, s * E, RIG)); place(S, 'RAIN_truss', mtx(s * E, c, RIG, 90))
    for t in (-1, 1):                   # 角の箱と、屋根から吊るワイヤー・巻き上げ機
        box(S, 'paint', mtx(s * E, t * E, RIG + .174), (.35, .35, .35), bevel=.012, col=lin('#c0c3c6'), mr=(1, .3))
        for q in (-.13, .13):
            tube('paint', [(s * E + q * .6, t * E, RIG + .34), (s * E, t * E, RIG + .78)], .012, lin('#8e9297'), (1, .36), 6, .3)
        tube('paint', [(s * E, t * E, RIG + .78), (s * E, t * E, 6.95)], .014, lin('#8e9297'), (1, .36), 6, .3)
        box(S, 'paint', mtx(s * E, t * E, 7.12), (.20, .30, .34), bevel=.02, col=lin('#d9771c'), mr=(0, .42), weight=.6)
        box(S, 'paint', mtx(s * E, t * E, 7.33), (.10, .10, .10), col=DARK, mr=(0, .46), weight=.4)
    box(S, 'paint', mtx(s * E, 0, 7.44), (.16, 8.4, .12), col=DARK, mr=(0, .46), weight=.5)
ROWS = [-2.4, -1.2, 0, 1.2, 2.4]
for y in ROWS:
    for c in (-2, 0, 2):
        place(S, 'RAIN_spray', mtx(c, y, RIG))
    tube('paint', [(3.0, y, RIG - .07), (3.42, y, RIG - .07)], .06, lin('#2d6f9e'), (0, .4))
tube('paint', [(3.42, -2.42, RIG - .07), (3.42, 3.62, RIG - .07), (3.42, 3.62, 4.35), (3.42, 5.2, 4.35), (5.83, 5.2, 4.35), (5.83, 5.2, 3.70)], .10, lin('#8e9297'), (1, .36), 18)
for p, a in (((3.42, 3.42, RIG - .07), 'Y'), ((5.2, 5.2, 4.35), 'X'), ((3.42, 4.3, 4.35), 'Y')):
    d = Vector((1, 0, 0)) if a == 'X' else Vector((0, 1, 0))
    tube('paint', [tuple(Vector(p) - d * .03), tuple(Vector(p) + d * .03)], .19, lin('#8e9297'), (1, .36), 18)
for s in (-1, 1):
    for q in (-1.6, 1.6):
        place(S, 'LAB_spot', mtx(q, s * (E - .02), RIG, 0 if s > 0 else 180), weight=.8)
place(S, 'RAIN_sign', mtx(0, E, RIG - .46))
# 空調の丸い管（左）・ケーブルの棚（右）
place(S, 'RAIN_duct', mtx(-6.9, (Y0 + Y1) / 2, 6.72, 90, scale=(20, 1, 1)), weight=.6)
for i in range(10):
    place(S, 'RAIN_ductring', mtx(-6.9, Y0 + 1 + 2 * i, 6.72, 90), weight=.5)
for i in range(5):                      # 吹き出し口
    box(S, 'paint', mtx(-6.9 + .20, Y0 + 2 + 4 * i, 6.50, 0) @ Matrix.Rotation(math.radians(-38), 4, 'Y'), (.34, .80, .05), bevel=.008, col=DARK, mr=(0, .5), weight=.5)
for i in range(10):
    place(S, 'RAIN_tray', mtx(6.4, Y0 + 1 + 2 * i, 7.28, 90), weight=.5)
LAMPS = [(x, y) for x in (-3.4, 3.4) for y in (-10, -6, -2, 2, 6)]
for x, y in LAMPS:
    place(S, 'LAB_linear', mtx(x, y, 7.50, 90), weight=.4)

# ================= 機械と道具（床の上） =================
ZONE[0] = 'dev'
SC = lambda i: (i % 4 * .25, .5 + i // 4 * .125, i % 4 * .25 + .25, .625 + i // 4 * .125)      # 小さな画面（textures_rain.py）
FANS = [(-6.25, -1.28), (-6.25, 1.28)]
for x, y in FANS:
    place(S, 'RAIN_fan', mtx(x, y, 0, 90), screen=SC(1))
place(S, 'RAIN_pump', mtx(5.4, 5.2, 0, 0), screen=SC(0))
place(S, 'RAIN_console', mtx(5.35, -1.25, 0, -46), screen=(0, 0, .25, .25), only=('SCREEN',), weight=1.2)
place(S, 'RAIN_console', mtx(5.35, -1.25, 0, -46), screen=(.25, 0, .5, .25), only=('SCREENB',), weight=1.2)
place(S, 'RAIN_console', mtx(5.35, -1.25, 0, -46), screen=SC(2), skip=('SCREEN', 'SCREENB'), weight=1.2)
place(S, 'RAIN_anemo', mtx(-4.05, 3.0, 0, 20), screen=SC(3), weight=1.2)
place(S, 'RAIN_camera', aim(4.25, -3.55, 0, 0), screen=SC(4), weight=1.2)
place(S, 'RAIN_camera', aim(-4.3, -3.5, 0, 0), screen=SC(4), weight=1.2)
for x, y, z, r in ((7.1, -5.2, 0, 14), (7.05, -5.18, .548, 8), (8.0, -5.6, 0, -22)):
    place(S, 'RAIN_case', mtx(x, y, z, r), weight=.8)
for y in (3.1, 5.0):
    place(S, 'RAIN_rack', mtx(-9.42, y, 0, 90), weight=.7)
k = 0
for y in (3.1, 5.0):
    for j, z in enumerate((.244, .884, 1.524)):
        for t in ((-.55, .02, .56) if (j + k) % 2 else (-.42, .30)):
            place(S, 'RAIN_crate', mtx(-9.42 + .03 * math.sin(k * 5), y + t, z, 90 + 4 * math.sin(k * 7)), weight=.5)
            k += 1
for x, y in ((-4.5, -3.1), (-4.55, 3.75), (4.5, 4.2), (-2.55, 7.35), (2.55, 7.35)):
    place(S, 'RAIN_cone', mtx(x, y, 0, x * 40), weight=.8)
for s in (-1, 1):
    place(S, 'RAIN_barrier', mtx(s * 3.35, 7.3, 0, s * 6), weight=.8)
place(S, 'RAIN_reel', wall['R'](5.9, 1.42, .0), weight=.8)
def cable(pts, d, col=lin('#141518'), mr=(0, .55), z=None, step=.16, seg=7):
    """床をはうケーブル・ホース：通る点をなめらかにつなぐ（1 本の管）。"""
    p = np.array([(*q, d / 2 + .001) if len(q) == 2 else q for q in pts], float)
    p = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]])
    c = []
    for i in range(1, len(p) - 2):
        n = max(2, int(np.linalg.norm(p[i + 1] - p[i]) / step))
        for k in range(n):
            t = k / n
            c.append(.5 * (2 * p[i] + (p[i + 1] - p[i - 1]) * t + (2 * p[i - 1] - 5 * p[i] + 4 * p[i + 1] - p[i + 2]) * t * t + (3 * p[i] - p[i - 1] - 3 * p[i + 1] + p[i + 2]) * t ** 3))
    c = np.array(c + [p[-2]]); c[:, 2] = np.maximum(c[:, 2], d / 2 + .001)       # 曲線の行き過ぎで床にもぐらせない
    g = np.gradient(c, axis=0); g /= np.linalg.norm(g, axis=1)[:, None]
    co, f = [], []
    u = np.cross(g[0], (0, 0, 1) if abs(g[0][2]) < .9 else (1, 0, 0))
    for q, t in zip(c, g):
        u = u - t * (u @ t); u /= np.linalg.norm(u); v = np.cross(u, t)      # 前の輪の向きを引き継ぐ（ねじれさせない）
        co += [tuple(q + (u * math.cos(b) + v * math.sin(b)) * d / 2) for b in [math.tau * j / seg for j in range(seg)]]
    for i in range(len(c) - 1):
        f += [(i * seg + j, (i + 1) * seg + j, (i + 1) * seg + (j + 1) % seg, i * seg + (j + 1) % seg) for j in range(seg)]
    solid(S, 'paint', co, f, col=col, mr=mr, smooth=True, weight=.7)


# ケーブルとホース：送風機→左の壁、操作の台→右の壁、カメラ→操作の台、風速計→送風機のわき、配管→巻き取り機
for x, y in FANS:                               # 手前は消火器の台をよける
    cable([(-6.25, y - .98, .62), (-6.27, y - 1.13, .56), (-6.36, y - 1.17, .2), (-6.6, y - 1.12), (-7.0, y - (1.18 if y > 0 else .90)), (-8.2, y - .75 - .2 * y), (-9.1, .1), (-9.72, .12), (-9.76, .12, .5), (-9.76, .12, 1.4)], .036)
cable([(5.9, -.85, .1), (6.3, -.6), (7.0, -.9), (8.0, -.35), (9.2, .05), (9.5, .05, .3), (9.5, .03, 1.3)], .034)
cable([(5.95, -.95, .1), (6.5, -.85), (7.3, -.55), (8.4, -.1), (9.3, -.06), (9.52, -.05, .3), (9.52, -.05, 1.3)], .022)
cable([(4.3, -3.45, 1.1), (4.42, -3.3, .3), (4.7, -3.0), (5.3, -2.5), (5.75, -1.9), (5.6, -1.55, .1)], .014)
cable([(-4.35, -3.42, 1.1), (-4.55, -3.3, .3), (-4.9, -3.25), (-5.6, -3.0), (-6.6, -3.15), (-7.3, -3.0)], .014)
cable([(-4.05, 3.08, 1.1), (-4.12, 3.2, .3), (-4.4, 3.3), (-5.2, 2.75), (-6.0, 2.6), (-7.2, 2.2), (-9.2, 1.5), (-9.75, 1.45, .3)], .012)
cable([(5.95, 4.95, .08), (6.4, 4.7), (7.2, 4.3), (7.6, 4.8), (7.1, 5.3), (6.8, 4.9), (7.3, 4.55), (8.2, 4.9), (9.2, 5.5), (9.6, 5.85, .3), (9.62, 5.9, .9)], .05, lin('#2f4f6e'), (0, .45), step=.10, seg=9)
# 右の窓ぎわの作業台
for y in (-6.1, -2.6):
    b = mtx(9.36, y, 0, -90)
    place(S, 'LAB_bench', b, weight=.6)
place(S, 'LAB_monitor', mtx(9.36, -2.6, .90, -90) @ mtx(.45, .08, 0, -10), screen=(.5, 0, .75, .25))
place(S, 'LAB_keys', mtx(9.36, -2.6, .90, -90) @ mtx(.42, -.22, 0, 3))
place(S, 'LAB_stool', mtx(8.55, -2.9, 0, 40), weight=.7)
for x, y in ((8.1, 6.9),):
    place(S, 'LAB_cabinet', wall['F'](x, 0, .26), weight=.6); place(S, 'LAB_cabinet', wall['F'](x + .92, 0, .26), weight=.6)

# ================= 左：操作室 =================
ZONE[0] = 'room'
CX, CA, CB, CZ = -7.35, -8.3, -2.85, 2.72       # 前の面、手前と奥の端、天井の高さ
face = lambda y, z=0, d=0: mtx(CX + d, y, z, 90)      # 前（-Y）を +X へ
DOOR = -3.55
box(S, 'paint', face((CA + DOOR - .55) / 2, .48), (DOOR - .55 - CA, .10, .96), bevel=.006, col=PANEL, mr=(0, .4))
for a, b in ((CA, DOOR - .53),):
    n = 4; w = b - a
    for i in range(n + 1):
        place(S, 'LAB_mullion', face(a + w * i / n, .96, .03) @ Matrix.Diagonal((1, .6, 2.42 - .96, 1)))
    for z in (.98, 2.40):
        place(S, 'LAB_transom', face((a + b) / 2, z, .03) @ Matrix.Diagonal((w, .6, 1, 1)))
    solid(S, 'glass', [(CX, a, .96), (CX, b, .96), (CX, b, 2.42), (CX, a, 2.42)], [(0, 1, 2, 3)])
box(S, 'paint', face((CA + CB) / 2, 2.57), (CB - CA, .12, .30), bevel=.006, col=PANEL, mr=(0, .4))
place(S, 'RAIN_door', face(DOOR, 0, .0))
box(S, 'paint', face((DOOR + .52 + CB) / 2, 1.21), (CB - DOOR - .52, .10, 2.42), bevel=.006, col=PANEL, mr=(0, .4))
for y in (CA, CB):
    box(S, 'paint', mtx((-X + CX) / 2, y, CZ / 2), (X + CX + .06, .10, CZ), bevel=.006, col=PANEL, mr=(0, .4))
box(S, 'paint', mtx((-X + CX) / 2 + .08, (CA + CB) / 2, CZ + .07), (X + CX + .30, CB - CA + .24, .14), bevel=.01, col=lin('#5a6066'), mr=(0, .5))
solid(S, 'ceil', [(-X, CA, CZ - .004), (CX, CA, CZ - .004), (CX, CB, CZ - .004), (-X, CB, CZ - .004)], [(3, 2, 1, 0)], weight=.6)
place(S, 'LAB_linear', mtx(-8.7, -5.7, CZ, 90))
letters(S, 'paint', '操作室', .17, .008, lambda x: face(-5.9 + x, 2.57, .064), col=DARK, mr=(0, .46), weight=2)
ZONE[0] = 'dev'
for i, y in enumerate((-7.1, -4.86)):
    b = mtx(-8.05, y, 0, -90)
    place(S, 'LAB_bench', b, weight=.6)
    for j, x in enumerate((-.5, .22)):
        place(S, 'LAB_monitor', b @ mtx(x, .16, .90, 8 - 16 * j), screen=((i * 2 + j) * .25, 0, (i * 2 + j) * .25 + .25, .25), weight=.8)
    place(S, 'LAB_keys', b @ mtx(-.1, -.2, .90), weight=.8)
    place(S, 'LAB_stool', b @ mtx(-.1, -.8, 0, 60 * i), weight=.6)
ZONE[0] = 'room'
v = [(-X + .05, -7.55, 1.28), (-X + .05, -4.95, 1.28), (-X + .05, -4.95, 2.58), (-X + .05, -7.55, 2.58)]       # 奥の壁の大きな画面
box(S, 'paint', mtx(-X + .02, -6.25, 1.93), (.05, 2.72, 1.42), bevel=.008, col=lin('#17181b'), mr=(0, .5))
solid(S, 'screen', v, [(0, 1, 2, 3)], uv=lambda p: np.stack((.5 + (p[:, 1] + 7.55) / 2.6 * .5, .25 + (p[:, 2] - 1.28) / 1.3 * .25), 1))
solid(S, 'paint', [(-X + .03, CA, .0), (-X + .03, CB, .0), (-X + .03, CB, CZ), (-X + .03, CA, CZ)], [(0, 1, 2, 3)], col=lin('#c9ccca'), mr=(0, .5), weight=.6)

# ================= 手前の壁：実験ゲートと扉 =================
gt = mtx(0, -11.72, 0, 180)
place(S, 'LAB_gate', gt, screen=SC(5), weight=.8)
place(S, 'LAB_gate_door', gt @ Matrix.Translation((0, .30, 0)), weight=.8)
place(S, 'LAB_gate_door', gt @ Matrix.Translation((0, .30, 0)) @ Matrix.Diagonal((-1, 1, 1, 1)), skip=('TEXT',), weight=.8)
letters(S, 'paint', '研究所', .185, .012, lambda x: gt @ Matrix.Translation((x, -.040, 3.165)), col=DARK, mr=(0, .46), weight=2.5)
place(S, 'RAIN_door', wall['B'](6.2, 0, .12)); place(S, 'RAIN_exit', wall['B'](6.2, 2.42, .08))
place(S, 'RAIN_exit', wall['F'](6.9, 2.42, .08)); place(S, 'RAIN_door', wall['F'](6.9, 0, .12))
letters(S, 'paint', '雨と風の実験場', .56, .05, lambda x: wall['B'](0, 5.35, .055) @ Matrix.Translation((x, 0, 0)), col=DARK, mr=(0, .46), weight=1)
for i in range(9):                      # 壁ぞいのケーブルの棚と、下りる管
    place(S, 'RAIN_tray', mtx(-8 + 2 * i, Y0 + .30, 4.22), weight=.5)
for x in (-9.0, -4.7, 2.55):
    tube('paint', [(x, Y0 + .12, 4.2), (x, Y0 + .12, 1.15)], .042, lin('#8e9297'), (1, .36), 10, .5)
ZONE[0] = 'dev'
for x in (-7.8, -6.88, -5.96):
    place(S, 'LAB_cabinet', wall['B'](x, 0, .26), weight=.5)
place(S, 'RAIN_rack', wall['B'](4.2, 0, .55), weight=.7)
for j, z in enumerate((.244, .884, 1.524)):
    for t in ((-.55, .02, .56), (-.42, .30), (-.50, .08))[j]:
        place(S, 'RAIN_crate', mtx(4.2 + t, Y0 + .56, z, 180 + 5 * math.sin(j * 3 + t * 9)), weight=.5)
place(S, 'RAIN_reel', wall['B'](-3.9, 1.42, 0), weight=.7)
place(S, 'RAIN_case', mtx(-4.9, -11.2, 0, 172), weight=.7)

# ================= Poly Haven の小物 =================
bpy.context.view_layer.update()
UP = Matrix.Identity(4)
ph('korean_fire_extinguisher_01', [mtx(9.35, 4.45, 0, 200), mtx(-3.0, -11.6, 0, 20), mtx(-7.05, -2.55, 0, 90)], ratio=.35)
ph('ladder_sectioned_01', [mtx(-9.62, .95, 0, 90) @ Matrix.Rotation(math.radians(-9), 4, 'X') @ Matrix.Diagonal((1, 1, 1.35, 1))], pick=['section_01', 'section_02'], ratio=.3)
ph('metal_tool_chest', [mtx(9.36, -6.75, .90, -90)], ratio=.5)
ph('metal_toolbox', [mtx(9.3, -5.7, .90, -70), mtx(5.0, 4.0, 0, 30)], ratio=.35)
ph('WetFloorSign_01', [mtx(3.1, -6.6, 0, 200)])
ph('cardboard_box_01', [mtx(-9.42, 2.75, 2.124, 96), mtx(-9.4, 5.2, 2.124, 82), mtx(7.95, -7.0, 0, 12), mtx(7.9, -6.98, .345, 30), mtx(4.62, -11.44, 1.524, 176)], ratio=.12)
ph('fire_alarm', [mtx(9.44, 4.0, 1.5, -90), mtx(2.6, -11.86, 1.5, 180)], ratio=.6)
ph('security_camera_01', [mtx(-9.4, -8.0, 4.4, 40), mtx(9.4, -8.0, 4.4, -40)], ratio=.25)
ph('hand_truck', [mtx(8.7, 3.2, 0, 215)], ratio=.4)
ph('utility_box_01', [mtx(-9.6, 7.1, 0, 90)], ratio=.6)
ph('power_box_01', [mtx(-4.7, -11.88, 1.55, 180), mtx(9.47, -4.0, 1.55, -90), mtx(9.47, 0, 1.55, -90)], ratio=.2)
ph('metal_stool_02', [mtx(8.5, -6.2, 0, 30)], ratio=.6)
ph('modified_thermos', [mtx(9.3, -2.0, .90, 30)], ratio=.4)
ph('retro_multimeter', [mtx(9.25, -6.2, .90, -60)], ratio=.5)
ph('binder_notebook', [mtx(9.2, -3.3, .90, -80)], pick=['closed'], ratio=.4)
rnd = np.random.default_rng(11)
edge = [(rnd.uniform(-APX, APX), AP1 + rnd.uniform(-.1, .25)) for _ in range(34)] + [(s * (APX + rnd.uniform(-.1, .2)), rnd.uniform(20, AP1)) for s in (-1, 1) for _ in range(9)]
for q, pk in enumerate(('_a', '_b', '_c')):
    ph('shrub_03', [mtx(x, y, -.03, rnd.uniform(0, 360), scale=(k, k, k * rnd.uniform(.8, 1.2))) for x, y in edge[q::3] for k in [rnd.uniform(1.0, 2.1)]], pick=[pk], ratio=.22)
# 舗装のふち
ZONE[0] = 'room'
box(S, 'paint', mtx(0, AP1, .02), (2 * APX + .2, .16, .12), bevel=.02, col=lin('#8f8f88'), mr=(0, .8), weight=.4)
for s in (-1, 1):
    box(S, 'paint', mtx(s * APX, (YT + AP1) / 2, .02), (.16, AP1 - YT, .12), bevel=.02, col=lin('#8f8f88'), mr=(0, .8), weight=.4)
# 外の景色を描く面（光の計算には入れない）
a, b, c, d, h = -APX - .05, APX + .05, YT - .05, AP1 + .05, 16
solid(S, 'sky', [(a, c, -.2), (a, d, -.2), (b, d, -.2), (b, c, -.2), (a, c, h), (a, d, h), (b, d, h), (b, c, h)], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (4, 5, 6, 7)])
for x0, x1 in ((a, -5.3), (5.3, b)):        # トンネルの口のわき（外を向いたとき、壁の裏が見えないように）
    solid(S, 'paint', [(x0, YT + .02, 0), (x1, YT + .02, 0), (x1, YT + .02, 8), (x0, YT + .02, 8)], [(0, 1, 2, 3)], col=PANEL, mr=(0, .4), weight=.3)

# ================= 素材と光 =================
exec(open(HERE + "materials.py", encoding="utf-8").read())
CL = coll('Room')
used = {g for v in SETS.values() for g in v}
for g in list(SETS):
    SETS[g] = [k for k in SETS[g] if k in S.g]
for g in sorted(S.g):
    if g not in used:
        SETS[g] = [g]
tris = {}
for name, gs in SETS.items():
    S.build(name, gs, [material_for(g) for g in gs], CL)
    for g in gs:
        tris[g] = sum(len(t) for t in S.g[g]['tri'])
bpy.data.objects['sky'].hide_render = True
print('@@tris', sum(tris.values()), {k: v for k, v in sorted(tris.items(), key=lambda t: -t[1])})
exec(open(HERE + "light.py", encoding="utf-8").read())
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=WORK + "room.blend")
print('@@saved')
