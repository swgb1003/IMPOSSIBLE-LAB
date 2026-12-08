# IMPOSSIBLE LAB — 部品キット 第7段（2026-12-01、機能 第3弾で足す部品 20 種類）
# part_kit.py → part_kit_hq7.py（hq〜hq6 を含む）の順に実行する。
# 実行（MCP for Blender）：exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq7.py", encoding="utf-8").read())
# どの形も、よく使う品番の実寸の比率で作ってからキットの基準（箱 1、円柱 直径1・高さ2）へ縮める（bake_real）。
# Unity 側では帯の処理をしない（ProductLook.Fits）。ロープだけは、キットの基準のまま作る（両端の口金は帯の中）。
# 回す・動かす子（Unity で子の向き・位置を変える）：
#   KIT_winch_box__DRUM            ドラム（巻いたロープ・つば）。X 軸（原点を通る）のまわりに回す
#   KIT_turntable_cylinder__PLATTER・__PLATTER_MAT  回る皿と敷物。Z 軸（Unity の上）のまわりに回す
#   KIT_hand_generator_box__CRANK・__CRANK_KNOB     クランク。X 軸（原点を通る）のまわりに回す
#   KIT_solenoid_box__PLUNGER      プランジャー。Y（前）向きに動かす（いまは出た位置。引き込むのは −Y へ最大 0.15）
# 傘の骨は開いた形。閉じるときは Unity で x・z を縮める。
import bpy, bmesh, math
from mathutils import Vector, Matrix

exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/part_kit_hq6.py", encoding="utf-8").read())

# 植物の葉（研究室の鉢植えと同じマテリアル。PartKit.fbx の取り込みで MAT_PlantLeaves に結び付いている）
LEAF = bpy.data.materials.get('MAT_PlantLeaves') or mat('MAT_PlantLeaves', (0.25, 0.45, 0.2), 0.0, 0.5)
ROT_BACK = Matrix.Rotation(math.pi / 2, 4, 'X')                 # Z 向きの回転体を後ろ（−Y）向きに


def ring_x_(bm, *a, **k):
    """ring_x を別の bmesh で作って足す（ring_x は同じ bmesh の前の形のあとだと、頂点の表がずれて別の頂点を回すことがある）。"""
    merge(bm, lambda b: ring_x(b, *a, **k))


def ring_y_(bm, *a, **k):
    merge(bm, lambda b: ring_y(b, *a, **k))


def se(t, a, b, p):
    """超楕円 |u/a|^p + |v/b|^p = 1 の点（角度の媒介変数 t）。"""
    c, s = math.cos(t), math.sin(t)
    return (a * math.copysign(abs(c) ** (2.0 / p), c), b * math.copysign(abs(s) ** (2.0 / p), s))


def se_norm(u, v, a, b, p):
    return (abs(u / a) ** p + abs(v / b) ** p) ** (1.0 / p)


def se_normal(u, v, a, b, p):
    """超楕円の輪郭の外向きの法線（u, v）。"""
    gu = math.copysign(abs(u / a) ** (p - 1) / a, u)
    gv = math.copysign(abs(v / b) ** (p - 1) / b, v)
    n = math.hypot(gu, gv) or 1.0
    return gu / n, gv / n


class Pillow:
    """2枚の布を縫い合わせた枕の形（縁 w=0 でとがり、中心で厚み ±H）。輪郭は超楕円（a・b・p）。u・v・w は向きを変える前の座標。"""

    def __init__(self, a, b, H, p=4.0, k=2.4, pw=0.5):
        self.a, self.b, self.H, self.p, self.k, self.pw = a, b, H, p, k, pw

    def h(self, u, v):
        s = min(1.0, se_norm(u, v, self.a, self.b, self.p))
        return self.H * max(0.0, 1.0 - s ** self.k) ** self.pw

    def build(self, bm, rings=11, seg=64):
        top, bot = bm.verts.new((0, 0, self.H)), bm.verts.new((0, 0, -self.H))
        T, B = [], []
        for i in range(1, rings + 1):
            x = i / rings
            s = 2 * x - x * x                      # 縁の近くほど細かく
            rt, rb = [], []
            for j in range(seg):
                u, v = se(TAU * j / seg, self.a * s, self.b * s, self.p)
                if i == rings:
                    vv = bm.verts.new((u, v, 0.0))
                    rt.append(vv); rb.append(vv)
                else:
                    hh = self.h(u, v)
                    rt.append(bm.verts.new((u, v, hh))); rb.append(bm.verts.new((u, v, -hh)))
            T.append(rt); B.append(rb)
        for j in range(seg):
            jn = (j + 1) % seg
            bm.faces.new((top, T[0][j], T[0][jn]))
            bm.faces.new((bot, B[0][jn], B[0][j]))
            for i in range(rings - 1):
                bm.faces.new((T[i][j], T[i + 1][j], T[i + 1][jn], T[i][jn]))
                bm.faces.new((B[i][jn], B[i + 1][jn], B[i + 1][j], B[i][j]))

    def point(self, u, v, lift=0.0, side=1.0):
        """面の上の点と外向きの法線（向きを変える前の座標）。"""
        e = 1e-3
        w = side * self.h(u, v)
        du = side * (self.h(u + e, v) - self.h(u - e, v)) / (2 * e)
        dv = side * (self.h(u, v + e) - self.h(u, v - e)) / (2 * e)
        n = Vector((-du, -dv, side * 1.0)).normalized()
        return Vector((u, v, w)) + n * lift, n

    def rim(self, t):
        u, v = se(t, self.a, self.b, self.p)
        nu, nv = se_normal(u, v, self.a, self.b, self.p)
        return Vector((u, v, 0.0)), Vector((nu, nv, 0.0))


def strip(bm, pts, nrm, width, lift=0.002, depth=0.004):
    """面に沿った細い帯（縫い目・溝・テープ）。pts は面の上の点、nrm は外向きの法線。"""
    n = len(pts)
    rows = []
    for i in range(n):
        p, nv = Vector(pts[i]), Vector(nrm[i]).normalized()
        d = (Vector(pts[min(i + 1, n - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        s = d.cross(nv).normalized() * (width / 2)
        rows.append([bm.verts.new(p + s + nv * lift), bm.verts.new(p - s + nv * lift), bm.verts.new(p - s - nv * depth), bm.verts.new(p + s - nv * depth)])
    for i in range(n - 1):
        A, B = rows[i], rows[i + 1]
        for k in range(4):
            bm.faces.new((A[k], A[(k + 1) % 4], B[(k + 1) % 4], B[k]))
    bm.faces.new(list(reversed(rows[0])))
    bm.faces.new(rows[-1])


def oriented_box(bm, center, xdir, ydir, size):
    """向き（xdir・ydir、z はその外積）を決めた箱。"""
    x = Vector(xdir).normalized()
    y = Vector(ydir)
    y = (y - x * y.dot(x)).normalized()
    z = x.cross(y)
    m = Matrix(((x.x, y.x, z.x, center[0]), (x.y, y.y, z.y, center[1]), (x.z, y.z, z.z, center[2]), (0, 0, 0, 1)))
    bmesh.ops.create_cube(bm, size=1.0, matrix=m @ Matrix.Diagonal((size[0], size[1], size[2], 1.0)))


def rr_shell(bm, w, d, r, prof, seg=6):
    """角を丸めた長方形の輪を、prof [(内へのずれ, z)] の順につないだ殻（トレイ・鉢）。最初と最後の輪はふたで閉じる。"""
    loops = []
    for ins, z in prof:
        pts = rr(w - 2 * ins, d - 2 * ins, max(0.004, r - ins), seg)
        loops.append([bm.verts.new((x, y, z)) for x, y in pts])
    n = len(loops[0])
    for L0, L1 in zip(loops, loops[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((L0[i], L0[j], L1[j], L1[i]))
    caps = [bm.faces.new(list(reversed(loops[0]))), bm.faces.new(loops[-1])]
    bmesh.ops.triangulate(bm, faces=caps, quad_method='BEAUTY', ngon_method='EAR_CLIP')


def loop_band(bm, outer, inner, x0, x1):
    """YZ 面の輪郭 outer・inner（同じ点の数）の間を X の x0〜x1 に押し出した輪（ベルト）。"""
    L = [[bm.verts.new((x, y, z)) for y, z in pts] for x, pts in ((x0, outer), (x1, outer), (x1, inner), (x0, inner))]
    n = len(outer)
    for k in range(4):
        A, B = L[k], L[(k + 1) % 4]
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((A[i], A[j], B[j], B[i]))


def stadium_yz(y0, y1, zc, r, n=12):
    """YZ 面の陸上競技場の形（両端が半円）。反時計回り。"""
    pts = []
    for i in range(n + 1):
        a = -math.pi / 2 + math.pi * i / n
        pts.append((y1 + r * math.cos(a), zc + r * math.sin(a)))
    for i in range(n + 1):
        a = math.pi / 2 + math.pi * i / n
        pts.append((y0 + r * math.cos(a), zc + r * math.sin(a)))
    return pts


def capsule(bm, r, L, seg=20, cap=6):
    """Z 向きのカプセルの片側（下は平ら、上は半球）。長さ L。"""
    prof = [(0, 0.0), (r, 0.0), (r, L - r)]
    for i in range(1, cap + 1):
        a = (math.pi / 2) * i / cap
        prof.append((r * math.cos(a), L - r + r * math.sin(a)))
    prof[-1] = (0, L)
    lathe(bm, prof, seg)


def ell_band(bm, ao, co, ai, ci, y0, y1, seg=32):
    """XZ 面の楕円の輪（外 ao×co、内 ai×ci）を Y の y0〜y1 に押し出した帯（手首のベルト）。"""
    def L(a, c, y):
        return [bm.verts.new((a * math.cos(TAU * i / seg), y, c * math.sin(TAU * i / seg))) for i in range(seg)]
    R = [L(ao, co, y0), L(ao, co, y1), L(ai, ci, y1), L(ai, ci, y0)]
    for k in range(4):
        A, B = R[k], R[(k + 1) % 4]
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((A[i], A[j], B[j], B[i]))


# ---------------- 1. ウインチ（箱）：取付板・左右の支え・回るドラム・モーター・減速機（実寸 幅 1：奥行き 0.55：高さ 0.5） ----------------
def winch_box():
    P = "KIT_winch_box"
    x = kit_x(P, next_x())
    drop(P)
    plate = [(-0.235, -0.215), (0.235, -0.215), (0.235, 0.0)] + [(0.235 * math.cos(a), 0.235 * math.sin(a)) for a in [math.pi * i / 16 for i in range(1, 16)]] + [(-0.235, 0.0)]

    parts = [obj(P, C, M['white'], lambda bm: (rbox(bm, 0.98, 0.52, -0.25, -0.215, 0.04),
                                               [prism(bm, plate, sx * 0.205, sx * 0.235, 'YZ') for sx in (-1, 1)]), bevel=0.008, seg=2, angle=30)]

    def drum(bm):
        cyl_x(bm, 0.12, -0.2, 0.2, 40)
        cyl_x(bm, 0.04, -0.235, 0.235, 20)                     # 軸（左右の支えを通る）
        for sx in (-1, 1):
            cyl_x(bm, 0.2, sx * 0.17 - 0.01, sx * 0.17 + 0.01, 56)
            for i in range(4):
                a = math.tau * i / 4 + 0.4
                cyl_x(bm, 0.018, sx * 0.18, sx * 0.19, 12, y=0.14 * math.cos(a), z=0.14 * math.sin(a))
        N = 10
        prof = [(0.12, -0.16)]
        for i in range(N * 4 + 1):
            z = -0.16 + 0.32 * i / (N * 4)
            prof.append((0.150 + 0.012 * abs(math.sin(math.pi * i / 4)), z))
        prof.append((0.12, 0.16))
        side_disc(bm, prof, 40)
    parts.append(obj(P + "__DRUM", C, M['metal'], drum, smooth=True, angle=40))
    # ドラムの下から前へ出るロープと、前の導き口・端の輪
    parts.append(obj(P + "__LINE", C, M['metal'], lambda bm: (tube(bm, [(0.05, 0.0, -0.162), (0.05, 0.12, -0.162), (0.05, 0.245, -0.162)], 0.011, 10),
                                                             ring_y_(bm, 0.03, 0.018, 0.245, 0.27, 20, x=0.05, z=-0.162)), smooth=True, angle=40))
    parts.append(obj(P + "__LEAD", C, M['dark'], lambda bm: (rect_ring(bm, 0.12, 0.08, 0.07, 0.035, 0.2, 0.235, 0.05, -0.162),
                                                            box(bm, (0.12, 0.035, 0.015), (0.05, 0.2175, -0.2095))), bevel=0.004, seg=1))
    parts.append(obj(P + "__MOTOR", C, M['dark'], lambda bm: (side_disc(bm, [(0, 0.0), (0.135, 0.0), (0.14, 0.01), (0.14, 0.2), (0.12, 0.235), (0.05, 0.245), (0, 0.245)], 40, x=0.235),
                                                             [ring_x_(bm, 0.147, 0.13, 0.27 + 0.03 * k, 0.28 + 0.03 * k, 40) for k in (2, 3, 4)],
                                                             box(bm, (0.14, 0.16, 0.08), (0.36, 0.0, -0.178))), smooth=True, angle=35))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: ring_x_(bm, 0.146, 0.13, 0.26, 0.275, 40), smooth=True, angle=60))
    parts.append(obj(P + "__GEAR", C, M['white'], lambda bm: prism(bm, rr(0.32, 0.385, 0.07, 6, 0.0, -0.0225), -0.48, -0.235, 'YZ'), bevel=0.015, seg=2, angle=30))
    parts.append(obj(P + "__HOLE", C, M['dark'], lambda bm: [merge(bm, lambda b, sx=sx, sy=sy: (cyl(b, 0.025, -0.2155, -0.2135, 16), bmesh.ops.translate(b, verts=b.verts, vec=(sx, sy, 0))))
                                                             for sx in (-0.42, 0.42) for sy in (-0.19, 0.19)], smooth=True, angle=50))
    bake_real(parts, (1.0, 1.0 / 0.55, 1.0 / 0.5))
    return finish(P, x)


# ---------------- 2. ロープ・ワイヤー（円柱）：数本の撚りの膨らみと、両端の口金（キットの基準のまま） ----------------
def rope_cylinder():
    P = "KIT_rope_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    N, SEGS, RINGS, TW = 6, 48, 24, 1.4

    def strands(bm):
        L = []
        for i in range(RINGS + 1):
            z = -0.9 + 1.8 * i / RINGS
            ph = TW * i / RINGS
            row = []
            for j in range(SEGS):
                a = TAU * j / SEGS
                r = 0.39 + 0.095 * abs(math.cos(N / 2 * (a - ph))) ** 0.7
                row.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
            L.append(row)
        for i in range(RINGS):
            for j in range(SEGS):
                jn = (j + 1) % SEGS
                bm.faces.new((L[i][j], L[i][jn], L[i + 1][jn], L[i + 1][j]))
        caps = [bm.faces.new(list(reversed(L[0]))), bm.faces.new(L[-1])]
        bmesh.ops.triangulate(bm, faces=caps, quad_method='BEAUTY', ngon_method='EAR_CLIP')
    obj(P, C, M['white'], strands, smooth=True, angle=70)
    obj(P + "__END", C, M['metal'], lambda bm: [lathe(bm, [(0, s * 0.885), (0.47, s * 0.885), (0.5, s * 0.9), (0.5, s * 0.975), (0.47, s * 1.0), (0, s * 1.0)], 40) for s in (-1, 1)],
        smooth=True, angle=35)
    return finish(P, x)


# ---------------- 3. コンベア（箱）：前後に流れるベルト・両端のローラー・左右の枠・足・モーター（実寸 幅 0.45：長さ 1.2：高さ 0.22） ----------------
def conveyor_box():
    P = "KIT_conveyor_box"
    x = kit_x(P, next_x())
    drop(P)
    ZC, RO, RI = 0.053, 0.052, 0.044

    def frame(bm):
        for sx in (-1, 1):
            prism(bm, rr(1.2, 0.155, 0.05, 6, 0.0, 0.0175), sx * 0.15, sx * 0.175, 'YZ')
        for sy in (-0.42, 0.42):
            box(bm, (0.3, 0.035, 0.025), (0, sy, -0.045))
    parts = [obj(P, C, M['white'], frame, bevel=0.006, seg=2, angle=30)]

    def belt(bm):
        loop_band(bm, stadium_yz(-0.54, 0.54, ZC, RO), stadium_yz(-0.54, 0.54, ZC, RI), -0.145, 0.145)
        for k in range(27):
            box(bm, (0.29, 0.008, 0.004), (0, -0.52 + 1.04 * k / 26, ZC + RO + 0.0015))
    parts.append(obj(P + "__BELT", C, M['rubber'], belt, smooth=False))
    parts.append(obj(P + "__ROLLER", C, M['metal'], lambda bm: [(cyl_x(bm, 0.043, -0.15, 0.15, 28, y=sy, z=ZC),
                                                                 cyl_x(bm, 0.018, 0.175, 0.186, 16, y=sy, z=ZC), cyl_x(bm, 0.018, -0.186, -0.175, 16, y=sy, z=ZC)) for sy in (-0.54, 0.54)],
                     smooth=True, angle=40))
    parts.append(obj(P + "__MOTOR", C, M['white'], lambda bm: prism(bm, rr(0.17, 0.11, 0.03, 6, -0.49, -0.005), 0.186, 0.222, 'YZ'), bevel=0.006, seg=2, angle=30))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: box(bm, (0.003, 0.11, 0.01), (0.2235, -0.49, 0.025)), smooth=False))
    parts.append(obj(P + "__FOOT", C, M['rubber'], lambda bm: [rbox(bm, 0.04, 0.07, -0.11, -0.06, 0.012, cx=sx * 0.1625, cy=sy) for sx in (-1, 1) for sy in (-0.48, 0.48)],
                     bevel=0.004, seg=1))
    bake_real(parts, (1.0 / 0.45, 1.0 / 1.2, 1.0 / 0.22))
    return finish(P, x)


# ---------------- 4. ターンテーブル（円柱）：回転対称の台・ACC の輪・回る皿と敷物（実寸 直径 1：高さ 0.12） ----------------
def turntable_cylinder():
    P = "KIT_turntable_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    H = 0.06
    parts = [obj(P, C, M['white'], lambda bm: lathe(bm, [(0, -0.052), (0.48, -0.052), (0.5, -0.04), (0.5, -0.002), (0.488, 0.008), (0, 0.008)], 72), smooth=True, angle=35)]
    parts.append(obj(P + "__FOOT", C, M['rubber'], lambda bm: ring(bm, 0.44, 0.36, -H, -0.052, 64), smooth=True, angle=50))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: ring(bm, 0.5015, 0.49, -0.03, -0.021, 72), smooth=True, angle=60))

    def platter(bm):
        lathe(bm, [(0, 0.012), (0.455, 0.012), (0.47, 0.02), (0.47, 0.041), (0.458, 0.048), (0, 0.048)], 72)
        for i in range(24):                                   # 縁の目印の刻み
            a = math.tau * i / 24
            placed(bm, lambda b: box(b, (0.012, 0.014, 0.016), (0, 0, 0)), Matrix.Translation((0.47 * math.cos(a), 0.47 * math.sin(a), 0.03)) @ Matrix.Rotation(a, 4, 'Z'))
    parts.append(obj(P + "__PLATTER", C, M['metal'], platter, smooth=True, angle=35))

    def mat_(bm):
        lathe(bm, [(0, 0.048), (0.44, 0.048), (0.44, 0.053), (0.43, 0.054), (0, 0.054)], 72)
        for i in range(8):                                    # 回っているのが見える放射状の筋
            a = math.tau * i / 8
            placed(bm, lambda b: box(b, (0.34, 0.016, 0.008), (0, 0, 0)), Matrix.Translation((0.25 * math.cos(a), 0.25 * math.sin(a), 0.056)) @ Matrix.Rotation(a, 4, 'Z'))
        cyl(bm, 0.05, 0.053, 0.059, 32)
    parts.append(obj(P + "__PLATTER_MAT", C, M['rubber'], mat_, bevel=0.002, seg=1, angle=40))
    bake_real(parts, (1.0, 1.0, 1.0 / H))
    return finish(P, x)


# ---------------- 5. ブレーキ（箱）：立てた穴あきの円盤・ハブ・上後ろのキャリパー・取付金具（実寸 幅 0.35：1：1） ----------------
def brake_box():
    P = "KIT_brake_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['metal'], lambda bm: ring_x_(bm, 0.46, 0.14, -0.014, 0.014, 72), bevel=0.004, seg=1, angle=30)]
    parts.append(obj(P + "__HOLE", C, M['dark'], lambda bm: [cyl_x(bm, 0.022, -0.016, 0.016, 12, y=r * math.cos(a), z=r * math.sin(a))
                                                             for k, r in enumerate((0.29, 0.385)) for a in [math.tau * i / 12 + k * math.tau / 24 for i in range(12)]],
                     smooth=True, angle=50))

    def hub(bm):
        side_disc(bm, [(0, -0.06), (0.14, -0.06), (0.15, -0.05), (0.15, 0.05), (0.14, 0.06), (0, 0.06)], 40)
        for i in range(5):
            a = math.tau * i / 5
            cyl_x(bm, 0.022, 0.06, 0.09, 12, y=0.09 * math.cos(a), z=0.09 * math.sin(a))
    parts.append(obj(P + "__HUB", C, M['dark'], hub, bevel=0.004, seg=1, angle=35))
    parts.append(obj(P + "__AXLE", C, M['metal'], lambda bm: (cyl_x(bm, 0.045, 0.06, 0.175, 24), cyl_x(bm, 0.075, -0.18, -0.06, 32)), bevel=0.005, seg=1, angle=35))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: ring_x_(bm, 0.497, 0.32, -0.085, 0.085, 14, a0=1.08 * math.pi, a1=1.42 * math.pi), bevel=0.012, seg=2, angle=30))
    parts.append(obj(P + "__MOUNT", C, M['white'], lambda bm: (rod(bm, (-0.13, -0.28, 0.28), (-0.13, 0.0, 0.0), 0.04, 16),
                                                              cyl_x(bm, 0.09, -0.175, -0.1, 32)), bevel=0.004, seg=1, angle=35))
    bake_real(parts, (1.0 / 0.35, 1.0, 1.0))
    return finish(P, x)


# ---------------- 6. ソレノイド（箱）：鉄の枠・中のコイル・前へ出るプランジャーとばね・後ろの線（実寸 幅 0.6：1：0.6） ----------------
def solenoid_box():
    P = "KIT_solenoid_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: [box(bm, s, l) for s, l in (((0.54, 0.65, 0.05), (0, -0.095, 0.275)), ((0.54, 0.65, 0.05), (0, -0.095, -0.275)),
                                                                            ((0.54, 0.05, 0.6), (0, -0.395, 0)), ((0.54, 0.05, 0.6), (0, 0.205, 0)))],
                 bevel=0.006, seg=1, angle=30)]
    parts.append(obj(P + "__COIL", C, M['white'], lambda bm: (front_disc(bm, [(0, 0.0), (0.2, 0.0), (0.205, 0.01), (0.205, 0.54), (0.2, 0.55), (0, 0.55)], 40, y=-0.37),
                                                             [ring_y_(bm, 0.207, 0.19, -0.33 + 0.08 * k, -0.325 + 0.08 * k, 40) for k in range(1, 6)]), smooth=True, angle=40))
    parts.append(obj(P + "__BOBBIN", C, M['dark'], lambda bm: ([ring_y_(bm, 0.24, 0.06, y0, y0 + 0.02, 40) for y0 in (-0.37, 0.16)], ring_y_(bm, 0.1, 0.072, 0.229, 0.242, 32)),
                     smooth=True, angle=40))

    def plunger(bm):
        cyl_y(bm, 0.07, -0.02, 0.44, 28)
        front_disc(bm, [(0, 0.0), (0.09, 0.0), (0.095, 0.006), (0.095, 0.034), (0.09, 0.04), (0, 0.04)], 32, y=0.44)
        placed(bm, lambda b: helix(b, 0.105, 0.012, 0.0, 0.19, 5, 32, 6), Matrix.Translation((0, 0.24, 0)) @ ROT_FRONT)
    parts.append(obj(P + "__PLUNGER", C, M['metal'], plunger, smooth=True, angle=40))
    parts.append(obj(P + "__HOLE", C, M['dark'], lambda bm: [merge(bm, lambda b, sx=sx: (cyl(b, 0.035, 0.298, 0.302, 16), bmesh.ops.translate(b, verts=b.verts, vec=(sx, -0.1, 0))))
                                                             for sx in (-0.16, 0.16)], smooth=True, angle=50))
    parts.append(obj(P + "__WIRE", C, M['dark'], lambda bm: [tube(bm, [(sx, -0.42, 0.1), (sx, -0.46, 0.09), (sx * 1.3, -0.495, 0.05)], 0.018, 8) for sx in (-0.07, 0.07)],
                     smooth=True, angle=50))
    bake_real(parts, (1.0 / 0.6, 1.0, 1.0 / 0.6))
    return finish(P, x)


# ---------------- 7. はさみ型リフト（箱）：下の台枠・上の台・左右の X 字の腕・軸・真ん中の伸び縮みする筒（実寸 幅 1：奥行き 1.4：高さ 0.7） ----------------
def scissor_lift_box():
    P = "KIT_scissor_lift_box"
    x = kit_x(P, next_x())
    drop(P)

    def frames(bm):
        rbox(bm, 0.98, 1.38, 0.31, 0.35, 0.03)                                  # 上の台
        for sx in (-1, 1):
            box(bm, (0.09, 1.3, 0.035), (sx * 0.425, 0, 0.2925))                 # 上の台の下のレール
            box(bm, (0.09, 1.36, 0.05), (sx * 0.43, 0, -0.325))                  # 下の台枠
        for sy in (-0.655, 0.655):
            box(bm, (0.95, 0.05, 0.05), (0, sy, -0.325))
        box(bm, (0.78, 0.06, 0.035), (0, -0.5, -0.3175))                        # 筒の下の受け
        box(bm, (0.09, 0.07, 0.06), (0, -0.5, -0.27))
    parts = [obj(P, C, M['white'], frames, bevel=0.006, seg=1, angle=30)]
    L, ANG = math.hypot(1.2, 0.55), math.atan2(0.55, 1.2)

    def arms(bm):
        for sx in (-1, 1):
            for xo, sgn in ((0.395, 1), (0.455, -1)):
                bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((sx * xo, 0, -0.0)) @ Matrix.Rotation(sgn * ANG, 4, 'X') @ Matrix.Diagonal((0.03, L, 0.055, 1.0)))
    parts.append(obj(P + "__ARM", C, M['metal'], arms, bevel=0.006, seg=1, angle=30))
    parts.append(obj(P + "__PIN", C, M['dark'], lambda bm: [cyl_x(bm, r, -0.49, 0.49, 20, y=sy, z=sz) for r, sy, sz in ((0.03, 0.0, 0.0), (0.024, -0.6, 0.275), (0.024, 0.6, 0.275),
                                                                                                                         (0.024, -0.6, -0.275), (0.024, 0.6, -0.275))],
                     smooth=True, angle=40))
    A, B = Vector((0, -0.5, -0.255)), Vector((0, 0.0, 0.0))
    parts.append(obj(P + "__ACT", C, M['white'], lambda bm: rod(bm, A, A + (B - A) * 0.58, 0.055, 24), bevel=0.006, seg=1, angle=35))
    parts.append(obj(P + "__ROD", C, M['metal'], lambda bm: rod(bm, A + (B - A) * 0.5, B, 0.026, 16), smooth=True, angle=40))
    bake_real(parts, (1.0, 1.0 / 1.4, 1.0 / 0.7))
    return finish(P, x)


# ---------------- 8. おもり（箱）：面取りした鉄の塊・上の手をかけるくぼみ・底のゴム足（実寸 幅 1：奥行き 0.6：高さ 0.35） ----------------
def weight_box():
    P = "KIT_weight_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['metal'], lambda bm: rbox(bm, 1.0, 0.6, -0.15, 0.095, 0.03, 2), bevel=0.025, seg=1, angle=30)]
    parts.append(obj(P + "__LINE", C, M['dark'], lambda bm: [prism(bm, rr(1.004, 0.604, 0.031, 2), z, z + 0.006, 'XY') for z in (-0.07, 0.01)], smooth=False))
    parts.append(obj(P + "__HANDLE", C, M['rubber'], lambda bm: tube(bm, [(-0.22, 0, 0.09), (-0.22, 0, 0.13), (-0.205, 0, 0.152), (-0.17, 0, 0.16), (0.17, 0, 0.16),
                                                                          (0.205, 0, 0.152), (0.22, 0, 0.13), (0.22, 0, 0.09)], 0.016, 12), smooth=True, angle=50))
    parts.append(obj(P + "__BOLT", C, M['dark'], lambda bm: [merge(bm, lambda b, sx=sx: (lathe(b, [(0, 0.0), (0.04, 0.0), (0.04, 0.012), (0.03, 0.02), (0, 0.02)], 6),
                                                                                       bmesh.ops.translate(b, verts=b.verts, vec=(sx, 0, 0.094)))) for sx in (-0.22, 0.22)],
                     bevel=0.002, seg=1, angle=30))
    parts.append(obj(P + "__FOOT", C, M['rubber'], lambda bm: [rbox(bm, 0.1, 0.08, -0.175, -0.148, 0.02, cx=sx, cy=sy) for sx in (-0.38, 0.38) for sy in (-0.19, 0.19)],
                     bevel=0.004, seg=1))
    bake_real(parts, (1.0, 1.0 / 0.6, 1.0 / 0.35))
    return finish(P, x)


# ---------------- 9. トレイ・棚板（箱）：浅い皿・立ち上がった縁・底の足（実寸 幅 1：奥行き 0.7：高さ 0.08） ----------------
def tray_box():
    P = "KIT_tray_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: rr_shell(bm, 1.0, 0.7, 0.07, [(0.012, -0.03), (0.0, 0.03), (0.0, 0.04), (0.016, 0.04), (0.03, -0.017)], 8),
                 bevel=0.004, seg=2, angle=30)]
    parts.append(obj(P + "__FOOT", C, M['rubber'], lambda bm: [merge(bm, lambda b, sx=sx, sy=sy: (cyl(b, 0.03, -0.04, -0.029, 16), bmesh.ops.translate(b, verts=b.verts, vec=(sx, sy, 0))))
                                                             for sx in (-0.42, 0.42) for sy in (-0.27, 0.27)], bevel=0.003, seg=1))
    bake_real(parts, (1.0, 1.0 / 0.7, 1.0 / 0.08))
    return finish(P, x)


# ---------------- 10. 袋・ポーチ（箱）：前後2枚を縫ったふくらみ・上のファスナー・引き手・縫い目・横の輪（実寸 幅 1：厚み 0.35：高さ 0.65） ----------------
def pouch_box():
    P = "KIT_pouch_box"
    x = kit_x(P, next_x())
    drop(P)
    pl = Pillow(0.455, 0.32, 0.165, p=4.5, k=2.6, pw=0.45)
    TO = ROT_BACK                                         # (u, v, w) → (x, −w, v)。前（+Y）は w < 0 の面
    M3 = TO.to_3x3()

    def tr(v):
        return M3 @ Vector(v)
    parts = [obj(P, C, M['white'], lambda bm: placed(bm, lambda b: pl.build(b, 12, 72), TO), smooth=True, angle=60)]
    # 縁のうち上の部分（ファスナー）と、それ以外（縫い目）
    t1 = math.acos((0.4 / pl.a) ** (pl.p / 2))           # 上で x = 0.4 になる角度
    zip_ts = [t1 + (math.pi - 2 * t1) * i / 40 for i in range(41)]
    seam_ts = [math.pi - t1 + (math.pi + 2 * t1) * i / 80 for i in range(81)]

    def rimpts(ts, off=0.0):
        pts, ns = [], []
        for t in ts:
            p, n = pl.rim(t)
            pts.append(tr(p + n * off)); ns.append(tr(n))
        return pts, ns
    zp, zn = rimpts(zip_ts)
    parts.append(obj(P + "__TAPE", C, M['dark'], lambda bm: strip(bm, zp, zn, 0.05, lift=0.004, depth=0.01), smooth=False))

    def teeth(bm):
        for i in range(2, 39):
            p, n = zp[i], zn[i]
            d = (zp[i + 1] - zp[i - 1]).normalized()
            oriented_box(bm, p + n * 0.006, d, Vector((0, 1, 0)), (0.007, 0.03, 0.007))
        # 引き手の金具
        p, n = zp[14], zn[14]
        d = (zp[15] - zp[13]).normalized()
        oriented_box(bm, p + n * 0.016, d, Vector((0, 1, 0)), (0.05, 0.045, 0.02))
    parts.append(obj(P + "__ZIP", C, M['metal'], teeth, bevel=0.002, seg=1, angle=30))

    def tab(bm):
        p, n = zp[14], zn[14]
        top = p + n * 0.02 + Vector((0, 0.03, 0))
        # 前の面に沿って下へ垂れる
        c, _n = pl.point(p.x, p.z - 0.09, lift=0.008, side=-1.0)
        c = tr(c)
        oriented_box(bm, (top + c) * 0.5, c - top, Vector((1, 0, 0)), ((c - top).length, 0.035, 0.008))
    parts.append(obj(P + "__ACC", C, M['blue'], tab, bevel=0.003, seg=1, angle=30))
    sp, sn = rimpts(seam_ts)
    parts.append(obj(P + "__SEAM", C, M['dark'], lambda bm: tube(bm, sp, 0.011, 8), smooth=True, angle=60))
    pa, na = pl.rim(0.62)
    pb, nb = pl.rim(0.22)
    loop = [tr(pa), tr(pa + na * 0.03), tr((pa + pb) * 0.5 + ((na + nb) * 0.5).normalized() * 0.036), tr(pb + nb * 0.03), tr(pb)]
    parts.append(obj(P + "__LOOP", C, M['rubber'], lambda bm: tube(bm, loop, 0.012, 8), smooth=True, angle=50))
    bake_real(parts, (1.0, 1.0 / 0.35, 1.0 / 0.65))
    return finish(P, x)


# ---------------- 11. エアバッグ・風船（箱）：ふくらんだ枕・縁の縫い目・キルトの縫い目・通気穴・後ろの注入口（実寸 1：1：厚み 0.35） ----------------
def airbag_box():
    P = "KIT_airbag_box"
    x = kit_x(P, next_x())
    drop(P)
    pl = Pillow(0.495, 0.455, 0.168, p=3.4, k=2.2, pw=0.5)
    parts = [obj(P, C, M['white'], lambda bm: pl.build(bm, 12, 80), smooth=True, angle=60)]
    rim = [pl.rim(TAU * i / 96) for i in range(97)]
    parts.append(obj(P + "__SEAM", C, M['dark'], lambda bm: tube(bm, [p for p, n in rim], 0.012, 8), smooth=True, angle=60))

    def stitches(bm):
        for side in (1.0, -1.0):
            for vy in (-0.16, 0.16):
                pts, ns = [], []
                for i in range(25):
                    u = -0.36 + 0.72 * i / 24
                    p, n = pl.point(u, vy, side=side)
                    pts.append(p); ns.append(n)
                strip(bm, pts, ns, 0.008, lift=0.0015, depth=0.004)
    parts.append(obj(P + "__STITCH", C, M['dark'], stitches, smooth=False))
    vp, vn = pl.point(0.26, 0.22, lift=0.0)
    q = vn.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    parts.append(obj(P + "__VENT", C, M['metal'], lambda bm: placed(bm, lambda b: ring(b, 0.036, 0.021, -0.004, 0.006, 28), Matrix.Translation(vp) @ q), bevel=0.002, seg=1, angle=40))
    parts.append(obj(P + "__HOLE", C, M['dark'], lambda bm: placed(bm, lambda b: cyl(b, 0.022, -0.004, 0.003, 20), Matrix.Translation(vp) @ q), smooth=True, angle=50))
    parts.append(obj(P + "__VALVE", C, M['metal'], lambda bm: (cyl_y(bm, 0.032, -0.5, -0.43, 24), cyl_y(bm, 0.05, -0.475, -0.458, 28), ring_y_(bm, 0.04, 0.02, -0.5, -0.494, 24)),
                     smooth=True, angle=35))
    bake_real(parts, (1.0, 1.0, 1.0 / 0.35))
    return finish(P, x)


# ---------------- 12. 手回し発電機（箱）：筐体・歯車のふくらみ・回るクランク・出力の口・LED（実寸 幅 1：奥行き 0.6：高さ 0.7） ----------------
def hand_generator_box():
    P = "KIT_hand_generator_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: (prism(bm, rr(0.54, 0.62, 0.1), -0.48, 0.245, 'YZ'),
                                               side_disc(bm, [(0, 0.0), (0.225, 0.0), (0.245, 0.02), (0.245, 0.055), (0.21, 0.08), (0, 0.08)], 48, x=0.24)),
                 bevel=0.016, seg=2, angle=30)]
    parts.append(obj(P + "__GRIP", C, M['rubber'], lambda bm: prism(bm, rr(0.5, 0.58, 0.09), -0.5, -0.47, 'YZ'), bevel=0.006, seg=1, angle=30))

    def crank(bm):
        cyl_x(bm, 0.055, 0.315, 0.39, 28)
        bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((0.4, 0, 0.125)) @ Matrix.Diagonal((0.025, 0.07, 0.31, 1.0)))
        cyl_x(bm, 0.03, 0.39, 0.415, 20, y=0.0, z=0.25)
    parts.append(obj(P + "__CRANK", C, M['metal'], crank, bevel=0.006, seg=1, angle=30))
    parts.append(obj(P + "__CRANK_KNOB", C, M['rubber'], lambda bm: side_disc(bm, [(0, 0.0), (0.032, 0.0), (0.036, 0.01), (0.036, 0.07), (0.03, 0.085), (0, 0.09)], 24, x=0.408, y=0.0, z=0.25),
                     smooth=True, angle=40))
    parts.append(obj(P + "__PORT", C, M['dark'], lambda bm: prism(bm, rr(0.13, 0.045, 0.018, 4, -0.2, -0.14), 0.265, 0.277, 'XZ'), smooth=False))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: front_disc(bm, [(0, 0.012), (0.026, 0.009), (0.032, 0.0), (0, 0.0)], 20, 0.268, x=-0.33, z=0.17), smooth=True, angle=60))
    bake_real(parts, (1.0, 1.0 / 0.6, 1.0 / 0.7))
    return finish(P, x)


# ---------------- 13. 圧電板（円柱）：真ちゅうの円板・白いセラミック・銀の電極・2本の線（実寸 直径 1：厚み 0.05） ----------------
def piezo_cylinder():
    P = "KIT_piezo_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    H = 0.025
    parts = [obj(P, C, M['white'], lambda bm: lathe(bm, [(0, -0.008), (0.33, -0.008), (0.33, 0.003), (0.325, 0.004), (0, 0.004)], 64), smooth=True, angle=40)]
    parts.append(obj(P + "__DISC", C, M['metal'], lambda bm: lathe(bm, [(0, -0.022), (0.495, -0.022), (0.5, -0.019), (0.5, -0.011), (0.495, -0.008), (0, -0.008)], 72),
                     smooth=True, angle=40))
    parts.append(obj(P + "__ELEC", C, M['metal'], lambda bm: (lathe(bm, [(0, 0.004), (0.29, 0.004), (0.29, 0.007), (0, 0.007)], 64),
                                                             placed(bm, lambda b: lathe(b, [(0, 0.0), (0.035, 0.0), (0.03, 0.006), (0, 0.009)], 16), Matrix.Translation((0.0, 0.06, 0.007))),
                                                             placed(bm, lambda b: lathe(b, [(0, 0.0), (0.035, 0.0), (0.03, 0.006), (0, 0.009)], 16), Matrix.Translation((0.4, 0.14, -0.008)))),
                     smooth=True, angle=50))
    parts.append(obj(P + "__WIRE", C, M['dark'], lambda bm: tube(bm, [(0.0, 0.06, 0.013), (0.04, 0.2, 0.016), (0.08, 0.36, 0.017), (0.1, 0.495, 0.017)], 0.0065, 8), smooth=True, angle=50))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: tube(bm, [(0.4, 0.14, -0.0), (0.33, 0.3, 0.004), (0.26, 0.42, 0.006), (0.22, 0.48, 0.006)], 0.0065, 8), smooth=True, angle=50))
    bake_real(parts, (1.0, 1.0, 1.0 / H))
    return finish(P, x)


# ---------------- 14. 電源プラグ（箱）：AC アダプターの箱・前の2本の刃・後ろのコードの根元・LED（実寸 幅 1：奥行き 0.7：高さ 0.6） ----------------
def power_plug_box():
    P = "KIT_power_plug_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: prism(bm, rr(1.0, 0.6, 0.1), -0.25, 0.05, 'XZ'), bevel=0.03, seg=3, angle=30)]
    parts.append(obj(P + "__PRONG", C, M['metal'], lambda bm: [box(bm, (0.036, 0.3, 0.13), (sx, 0.2, 0.0)) for sx in (-0.25, 0.25)], bevel=0.008, seg=1, angle=30))
    parts.append(obj(P + "__SEAM", C, M['dark'], lambda bm: prism(bm, rr(1.004, 0.604, 0.1, 6), -0.105, -0.097, 'XZ'), smooth=False))

    def cord(bm):
        placed(bm, lambda b: lathe(b, [(0, 0.0), (0.095, 0.0), (0.09, 0.03), (0.065, 0.085), (0.055, 0.1), (0, 0.1)], 28), Matrix.Translation((0, -0.25, 0)) @ ROT_BACK)
        for k in range(3):
            ring_y_(bm, 0.083 - 0.008 * k, 0.05, -0.27 - 0.022 * k, -0.262 - 0.022 * k, 28)
    parts.append(obj(P + "__CORD", C, M['dark'], cord, smooth=True, angle=40))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: placed(bm, lambda b: lathe(b, [(0, 0.008), (0.022, 0.006), (0.028, 0.0), (0, 0.0)], 20), Matrix.Translation((0.32, -0.02, 0.299))),
                     smooth=True, angle=60))
    bake_real(parts, (1.0, 1.0 / 0.7, 1.0 / 0.6))
    return finish(P, x)


# ---------------- 15. ヘルメットの殻（箱）：下が開いた殻・通気の溝・内側の発泡の縁・前のつば・あごひも（実寸 幅 0.8：奥行き 1：高さ 0.6） ----------------
def helmet_shell_box():
    P = "KIT_helmet_shell_box"
    x = kit_x(P, next_x())
    drop(P)
    A, B, Cc, YC, Z0 = 0.395, 0.475, 0.52, -0.012, -0.22
    NP, NT = 48, 14

    def zrim(ph):
        return -0.212 + 0.042 * math.sin(ph)

    def th_max(ph):
        return math.acos(max(-0.3, min(1.0, (zrim(ph) - Z0) / Cc)))

    def P_(k, th, ph):
        return Vector((k * A * math.sin(th) * math.cos(ph), YC + k * B * math.sin(th) * math.sin(ph), Z0 + k * Cc * math.cos(th)))

    def shell(bm, k_out, k_in, extra=0.0):
        top_o, top_i = bm.verts.new(P_(k_out, 0, 0)), bm.verts.new(P_(k_in, 0, 0))
        O, I = [], []
        for i in range(1, NT + 1):
            ro, ri = [], []
            for j in range(NP):
                ph = TAU * j / NP
                th = (th_max(ph) + extra) * i / NT
                ro.append(bm.verts.new(P_(k_out, th, ph))); ri.append(bm.verts.new(P_(k_in, th, ph)))
            O.append(ro); I.append(ri)
        for j in range(NP):
            jn = (j + 1) % NP
            bm.faces.new((top_o, O[0][j], O[0][jn]))
            bm.faces.new((top_i, I[0][jn], I[0][j]))
            for i in range(NT - 1):
                bm.faces.new((O[i][j], O[i + 1][j], O[i + 1][jn], O[i][jn]))
                bm.faces.new((I[i][jn], I[i + 1][jn], I[i + 1][j], I[i][j]))
            bm.faces.new((O[-1][j], I[-1][j], I[-1][jn], O[-1][jn]))
    parts = [obj(P, C, M['white'], lambda bm: shell(bm, 1.0, 0.955), smooth=True, angle=50)]
    parts.append(obj(P + "__FOAM", C, M['rubber'], lambda bm: shell(bm, 0.952, 0.86, 0.045), smooth=True, angle=50))

    def surf(px, py):
        u, v = px / A, (py - YC) / B
        w = max(0.0, 1.0 - u * u - v * v)
        p = Vector((px, py, Z0 + Cc * math.sqrt(w)))
        n = Vector((px / A ** 2, (py - YC) / B ** 2, (p.z - Z0) / Cc ** 2)).normalized()
        return p, n

    def vents(bm):
        for vx, half in ((-0.2, 0.17), (-0.075, 0.26), (0.075, 0.26), (0.2, 0.17)):
            pts, ns = [], []
            for i in range(13):
                py = -half + 2 * half * i / 12
                p, n = surf(vx, py)
                pts.append(p); ns.append(n)
            strip(bm, pts, ns, 0.045, lift=0.002, depth=0.012)
    parts.append(obj(P + "__VENT", C, M['dark'], vents, smooth=False))

    def visor(bm):
        rows = []
        for i in range(15):
            ph = math.radians(55 + 70 * i / 14)
            p = P_(1.0, th_max(ph), ph)
            d = Vector((math.cos(ph), math.sin(ph), 0.0))
            out = p + d * 0.032 + Vector((0, 0, -0.012))
            rows.append([bm.verts.new(p + Vector((0, 0, 0.006)) - d * 0.006), bm.verts.new(out + Vector((0, 0, 0.006))),
                         bm.verts.new(out - Vector((0, 0, 0.006))), bm.verts.new(p - Vector((0, 0, 0.006)) - d * 0.006)])
        for i in range(14):
            A_, B_ = rows[i], rows[i + 1]
            for k in range(4):
                bm.faces.new((A_[k], A_[(k + 1) % 4], B_[(k + 1) % 4], B_[k]))
        bm.faces.new(list(reversed(rows[0]))); bm.faces.new(rows[-1])
    parts.append(obj(P + "__VISOR", C, M['dark'], visor, bevel=0.003, seg=1, angle=30))

    def strap(bm):
        for sx in (-1, 1):
            ph = 0.0 if sx > 0 else math.pi
            p = P_(0.97, th_max(ph), ph)
            oriented_box(bm, (p.x, p.y + 0.02, (p.z - 0.296) * 0.5 + 0.004), Vector((0, 0, 1)), Vector((0, 1, 0)), (abs(p.z + 0.296) + 0.02, 0.04, 0.008))
        rbox(bm, 0.05, 0.035, -0.3, -0.262, 0.01, cx=0.385, cy=0.008)          # 留め具
    parts.append(obj(P + "__STRAP", C, M['dark'], strap, bevel=0.002, seg=1, angle=30))
    bake_real(parts, (1.0 / 0.8, 1.0, 1.0 / 0.6))
    return finish(P, x)


# ---------------- 16. 手袋（箱）：平らに置いた手袋・4 本の指と横の親指・手首の筒・面ファスナーの帯・縫い目（実寸 幅 1：長さ 1.9：厚み 0.3） ----------------
def glove_box():
    P = "KIT_glove_box"
    x = kit_x(P, next_x())
    drop(P)
    pl = Pillow(0.42, 0.4, 0.105, p=3.0, k=2.2, pw=0.5)
    PY = -0.12

    def hand(bm):
        placed(bm, lambda b: pl.build(b, 10, 56), Matrix.Translation((0, PY, 0)))
        for fx, y0, L in ((-0.255, 0.08, 0.72), (-0.085, 0.1, 0.84), (0.085, 0.08, 0.78), (0.25, 0.04, 0.6)):
            placed(bm, lambda b, L=L: capsule(b, 0.082, L, 18, 5), Matrix.Translation((fx, y0, 0.0)) @ Matrix.Diagonal((1.0, 1.0, 0.82, 1.0)) @ ROT_FRONT)
        p0, p1 = Vector((-0.27, -0.22, -0.01)), Vector((-0.405, 0.08, -0.01))
        d = p1 - p0
        placed(bm, lambda b: capsule(b, 0.088, d.length, 18, 5), Matrix.Translation(p0) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4())
        # 手首の筒（少し広がる）
        rings = [(-0.48, 0.395, 0.105), (-0.6, 0.4, 0.112), (-0.78, 0.415, 0.12), (-0.93, 0.44, 0.13)]
        L_ = [[bm.verts.new((a * math.cos(TAU * i / 32), y, c * math.sin(TAU * i / 32))) for i in range(32)] for y, a, c in rings]
        for r0, r1 in zip(L_, L_[1:]):
            for i in range(32):
                j = (i + 1) % 32
                bm.faces.new((r0[i], r1[i], r1[j], r0[j]))
        caps = [bm.faces.new(L_[0]), bm.faces.new(list(reversed(L_[-1])))]
        bmesh.ops.triangulate(bm, faces=caps, quad_method='BEAUTY', ngon_method='EAR_CLIP')
    parts = [obj(P, C, M['white'], hand, smooth=True, angle=60)]
    parts.append(obj(P + "__OPEN", C, M['dark'], lambda bm: placed(bm, lambda b: cyl(b, 0.5, 0.0, 0.004, 32), Matrix.Translation((0, -0.934, 0)) @ ROT_BACK @ Matrix.Diagonal((0.84, 0.24, 1.0, 1.0))),
                     smooth=True, angle=50))
    parts.append(obj(P + "__ACC", C, M['blue'], lambda bm: ell_band(bm, 0.43, 0.13, 0.39, 0.1, -0.68, -0.58, 32), bevel=0.004, seg=1, angle=30))

    def seams(bm):
        for vx in (-0.17, 0.0, 0.17):
            pts, ns = [], []
            for i in range(10):
                py = -0.36 + 0.5 * i / 9
                p, n = pl.point(vx, py - PY)
                pts.append(p + Vector((0, PY, 0))); ns.append(n)
            strip(bm, pts, ns, 0.01, lift=0.0015, depth=0.004)
    parts.append(obj(P + "__SEAM", C, M['dark'], seams, smooth=False))
    bake_real(parts, (1.0, 1.0 / 1.9, 1.0 / 0.3))
    return finish(P, x)


# ---------------- 17. 靴底（箱）：足の形のゴムの底・厚いかかとの白い中底・溝の模様（実寸 幅 0.38：長さ 1：厚み 0.12） ----------------
def shoe_sole_box():
    P = "KIT_shoe_sole_box"
    x = kit_x(P, next_x())
    drop(P)
    keys = [(-0.385, 0.115, 0.115), (-0.15, 0.128, 0.088), (0.05, 0.158, 0.112), (0.22, 0.175, 0.17), (0.36, 0.142, 0.165), (0.42, 0.11, 0.15)]

    def width(y, side):
        for (y0, r0, l0), (y1, r1, l1) in zip(keys, keys[1:]):
            if y0 <= y <= y1:
                t = (y - y0) / (y1 - y0)
                t = t * t * (3 - 2 * t)
                return (r0 + (r1 - r0) * t) if side > 0 else (l0 + (l1 - l0) * t)
        return keys[-1][1] if side > 0 else keys[-1][2]
    out = []
    for i in range(24):                                        # 右（外）側：かかと → つま先
        y = -0.385 + (0.42 + 0.385) * i / 23
        out.append((width(y, 1), y))
    cx, hw = (0.11 - 0.15) / 2, (0.11 + 0.15) / 2
    for i in range(1, 12):                                     # つま先（親指の側へ寄った丸み）
        a = math.pi * i / 12
        out.append((cx + hw * math.cos(a), 0.42 + 0.08 * math.sin(a)))
    for i in range(23, -1, -1):                                # 左（内）側：つま先 → かかと
        y = -0.385 + (0.42 + 0.385) * i / 23
        out.append((-width(y, -1), y))
    for i in range(1, 12):                                     # かかとの丸み
        a = math.pi + math.pi * i / 12
        out.append((0.115 * math.cos(a), -0.385 + 0.115 * math.sin(a)))

    def ztop(y):
        if y < -0.3:
            return 0.055
        if y < 0.25:
            return 0.055 - 0.035 * (y + 0.3) / 0.55
        return 0.02 + 0.012 * ((y - 0.25) / 0.25) ** 2

    def mid(bm):
        B = [bm.verts.new((px * 0.99, py * 0.995, -0.036)) for px, py in out]   # 外底（〜-0.034）の内側から立ち上げる
        T = [bm.verts.new((px * 0.985, py * 0.99, ztop(py))) for px, py in out]
        n = len(out)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((B[i], B[j], T[j], T[i]))
        caps = [bm.faces.new(list(reversed(B))), bm.faces.new(T)]
        bmesh.ops.triangulate(bm, faces=caps, quad_method='BEAUTY', ngon_method='EAR_CLIP')
    parts = [obj(P, C, M['rubber'], lambda bm: prism(bm, out, -0.06, -0.034, 'XY'), bevel=0.004, seg=1, angle=30)]
    parts.append(obj(P + "__MID", C, M['white'], mid, bevel=0.004, seg=2, angle=30))

    def tread(bm):
        n = len(out)
        for i in range(0, n, 2):
            a, b = Vector((*out[i], 0)), Vector((*out[(i + 1) % n], 0))
            d = (b - a).normalized()
            nrm = Vector((d.y, -d.x, 0))
            c = (a + b) * 0.5
            oriented_box(bm, (c.x + nrm.x * 0.001, c.y + nrm.y * 0.001, -0.047), d, Vector((0, 0, 1)), (0.006, 0.02, 0.006))
        for k in range(12):                                       # 底の横溝
            y = -0.36 + 0.07 * k
            w = min(width(y, 1), width(y, -1)) * 0.8
            box(bm, (2 * w, 0.012, 0.004), (0.5 * (width(y, 1) - width(y, -1)), y, -0.0605))
    parts.append(obj(P + "__TREAD", C, M['dark'], tread, smooth=False))
    bake_real(parts, (1.0 / 0.38, 1.0, 1.0 / 0.12))
    return finish(P, x)


# ---------------- 18. 服の生地（箱）：縦に下がった布・キルトのふくらみと縫い目・縁のへり・わずかな波打ち（実寸 幅 1：厚み 0.06：高さ 1.2） ----------------
def garment_box():
    P = "KIT_garment_box"
    x = kit_x(P, next_x())
    drop(P)
    NX, NZ, X0, Z0 = 26, 34, 0.475, 0.575

    def wave(px, pz):
        return 0.006 * math.sin(TAU * px / 0.46 + 0.4) + 0.002 * math.sin(TAU * pz / 0.7)

    def puff(px, pz):
        u, v = (px + pz) / 0.2, (px - pz) / 0.2
        return abs(math.sin(math.pi * u) * math.sin(math.pi * v)) ** 0.6

    def yfront(px, pz, side):
        return wave(px, pz) + side * (0.011 + 0.0085 * puff(px, pz))

    def panel(bm):
        G = {}
        for side in (1, -1):
            for i in range(NX + 1):
                for k in range(NZ + 1):
                    px, pz = -X0 + 2 * X0 * i / NX, -Z0 + 2 * Z0 * k / NZ
                    G[side, i, k] = bm.verts.new((px, yfront(px, pz, side), pz))
            for i in range(NX):
                for k in range(NZ):
                    q = (G[side, i, k], G[side, i + 1, k], G[side, i + 1, k + 1], G[side, i, k + 1])
                    bm.faces.new(q if side > 0 else tuple(reversed(q)))
        edge = [(i, 0) for i in range(NX)] + [(NX, k) for k in range(NZ)] + [(i, NZ) for i in range(NX, 0, -1)] + [(0, k) for k in range(NZ, 0, -1)]
        for a, b in zip(edge, edge[1:] + edge[:1]):
            bm.faces.new((G[1, a[0], a[1]], G[-1, a[0], a[1]], G[-1, b[0], b[1]], G[1, b[0], b[1]]))
        # 縁のへり
        for s, l in (((1.0, 0.04, 0.05), (0, 0, 0.575)), ((1.0, 0.04, 0.05), (0, 0, -0.575)), ((0.05, 0.04, 1.1), (0.475, 0, 0)), ((0.05, 0.04, 1.1), (-0.475, 0, 0))):
            box(bm, s, l)
    parts = [obj(P, C, M['white'], panel, smooth=True, angle=50)]

    def stitches(bm):
        for c in [-0.9 + 0.2 * k for k in range(10)]:
            for sgn in (1, -1):
                pts, ns = [], []
                for i in range(41):
                    px = -0.45 + 0.9 * i / 40
                    pz = (c - px) if sgn > 0 else (px - c)
                    if abs(pz) > 0.548:
                        if len(pts) > 1:
                            strip(bm, pts, ns, 0.006, lift=0.0012, depth=0.003)
                        pts, ns = [], []
                        continue
                    pts.append(Vector((px, yfront(px, pz, 1), pz))); ns.append(Vector((0, 1, 0)))
                if len(pts) > 1:
                    strip(bm, pts, ns, 0.006, lift=0.0012, depth=0.003)
    parts.append(obj(P + "__STITCH", C, M['dark'], stitches, smooth=False))
    bake_real(parts, (1.0, 1.0 / 0.06, 1.0 / 1.2))
    return finish(P, x)


# ---------------- 19. プランター（箱）：下がすぼまる長方形の鉢・縁・土・芽・足（実寸 幅 1：奥行き 0.4：高さ 0.4） ----------------
def planter_box():
    P = "KIT_planter_box"
    x = kit_x(P, next_x())
    drop(P)
    parts = [obj(P, C, M['white'], lambda bm: rr_shell(bm, 1.0, 0.4, 0.06, [(0.05, -0.19), (0.012, 0.165), (0.0, 0.172), (0.0, 0.2), (0.022, 0.2), (0.03, 0.06)], 8),
                 bevel=0.006, seg=2, angle=30)]
    parts.append(obj(P + "__SOIL", C, M['dark'], lambda bm: rbox(bm, 0.94, 0.34, 0.06, 0.1, 0.03, 6), smooth=True, angle=40))

    def sprouts(bm):
        for i, sx in enumerate((-0.34, -0.17, 0.0, 0.17, 0.34)):
            h = 0.165 + 0.012 * ((i * 7) % 3)
            rod(bm, (sx, 0.0, 0.1), (sx, 0.0, h), 0.006, 8)
            for sgn in (-1, 1):
                placed(bm, lambda b: bmesh.ops.create_uvsphere(b, u_segments=12, v_segments=6, radius=1.0),
                       Matrix.Translation((sx + sgn * 0.028, 0.0, h + 0.006)) @ Matrix.Rotation(sgn * 0.45 + i * 0.3, 4, 'Z') @ Matrix.Rotation(-sgn * 0.5, 4, 'Y') @ Matrix.Diagonal((0.032, 0.014, 0.006, 1.0)))
    parts.append(obj(P + "__LEAF", C, LEAF, sprouts, smooth=True, angle=60))
    parts.append(obj(P + "__FOOT", C, M['dark'], lambda bm: [rbox(bm, 0.08, 0.06, -0.2, -0.188, 0.015, cx=sx, cy=sy) for sx in (-0.38, 0.38) for sy in (-0.1, 0.1)],
                     bevel=0.003, seg=1))
    bake_real(parts, (1.0, 1.0 / 0.4, 1.0 / 0.4))
    return finish(P, x)


# ---------------- 20. 傘の骨（円柱）：中心の軸・上のろくろと石突・8 本の親骨・受け骨・中ろくろ・はじき・持ち手（実寸 直径 1：高さ 0.8。開いた形） ----------------
def umbrella_frame_cylinder():
    P = "KIT_umbrella_frame_cylinder"
    x = kit_x(P, next_x())
    drop(P)
    H, NR = 0.4, 8

    def rib_pt(t, a):
        r = 0.035 + 0.455 * t
        return Vector((r * math.cos(a), r * math.sin(a), 0.318 - 0.2 * t ** 1.7))

    def frame(bm):
        cyl(bm, 0.011, -0.25, 0.34, 12)
        for i in range(NR):
            a = math.tau * i / NR
            tube(bm, [rib_pt(k / 10, a) for k in range(11)], 0.0065, 6)
            s0 = Vector((0.026 * math.cos(a), 0.026 * math.sin(a), 0.135))
            tube(bm, [s0, rib_pt(0.45, a) - Vector((0, 0, 0.004))], 0.0045, 6)
    parts = [obj(P, C, M['metal'], frame, smooth=True, angle=50)]

    def hubs(bm):
        cyl(bm, 0.034, 0.3, 0.338, 24)                                             # 上ろくろ
        cyl(bm, 0.027, 0.112, 0.158, 24)                                           # 中ろくろ
        for zb in (0.065, 0.255):                                                  # はじき
            box(bm, (0.012, 0.014, 0.022), (0.014, 0.0, zb))
        for i in range(NR):                                                        # 親骨の先の玉
            a = math.tau * i / NR
            placed(bm, lambda b: bmesh.ops.create_uvsphere(b, u_segments=10, v_segments=6, radius=0.012), Matrix.Translation(rib_pt(1.0, a)))
    parts.append(obj(P + "__HUB", C, M['dark'], hubs, smooth=True, angle=40))
    parts.append(obj(P + "__HANDLE", C, M['dark'], lambda bm: (lathe(bm, [(0, -0.4), (0.026, -0.4), (0.038, -0.39), (0.04, -0.37), (0.04, -0.27), (0.032, -0.25), (0.015, -0.243), (0, -0.243)], 28),
                                                              [ring(bm, 0.0415, 0.03, z, z + 0.006, 28) for z in (-0.355, -0.335, -0.315, -0.295)]), smooth=True, angle=40))
    parts.append(obj(P + "__TIP", C, M['white'], lambda bm: lathe(bm, [(0, 0.338), (0.014, 0.338), (0.012, 0.37), (0.007, 0.395), (0, 0.4)], 16), smooth=True, angle=40))
    bake_real(parts, (1.0, 1.0, 1.0 / H))
    return finish(P, x)


hq7 = (winch_box() + rope_cylinder() + conveyor_box() + turntable_cylinder() + brake_box() + solenoid_box() + scissor_lift_box() + weight_box()
       + tray_box() + pouch_box() + airbag_box() + hand_generator_box() + piezo_cylinder() + power_plug_box() + helmet_shell_box() + glove_box()
       + shoe_sole_box() + garment_box() + planter_box() + umbrella_frame_cylinder())
print("HQ7", [(o.name, tri_count([o])) for o in hq7 if "__" not in o.name])
