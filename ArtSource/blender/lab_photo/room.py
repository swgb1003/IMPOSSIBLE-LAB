# 研究所の部屋（写真のような見た目の版）を組み立てる（2026-12-23）
# 中央の装置・アーム・家具・建物の部材は 3D Builds の CAD（ArtSource/cad/lab）、質感・植物・小物・景色は Poly Haven（CC0）。
# 実行：blender.exe -b --factory-startup -P ArtSource/blender/lab_photo/room.py   → out/room.blend
import sys, os, re
sys.path.insert(0, "D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo")
bpy = __import__('bpy')
bpy.ops.wm.read_factory_settings(use_empty=True)
from kit import *

S = Soup()
N = 16
AP = 11.0                                   # 外壁の内側までの距離
HW = AP * math.tan(math.pi / N)             # 1 面の半分の幅（2.188 m）
Z1, ZS, ZC = 3.75, 3.40, 8.0                # 2 階の床、その下面、天井
RE = 7.60                                   # 2 階の通路の縁
WIN = [-2, -1, 0, 1, 2, 3]                  # 上から下まで窓の面（奥〜右奥）
UPWIN = [4, 5, 6]                           # 上だけ窓の面（右）
rnd = np.random.default_rng(7)


def at(phi, r, z=0, extra=0):
    """phi の向き・距離 r に、前（-Y）を中央へ向けて置く。"""
    a = math.radians(phi)
    return mtx(r * math.sin(a), r * math.cos(a), z, -phi + extra)


def out(phi, r=0, z=0):
    """前（-Y）を外へ向けて回す（中央の装置の区画）。"""
    a = math.radians(phi)
    return mtx(r * math.sin(a), r * math.cos(a), z, 180 - phi)


def P(phi, r):
    a = math.radians(phi)
    return (r * math.sin(a), r * math.cos(a))


def ringsurf(group, r0, r1, z0, z1, seg=96, up=True, scale=1.0, **k):
    """平らな輪（r0〜r1、高さ z0・z1）。上向き or 下向き。"""
    co, f = [], []
    if r0 == 0:                 # 円：中心は 1 点（光の画像で扇が細切れにならない）
        co = [(r1 * math.sin(math.tau * i / seg), r1 * math.cos(math.tau * i / seg), z1) for i in range(seg)] + [(0, 0, z0)]
        f = [(seg, i, (i + 1) % seg) if not up else (seg, (i + 1) % seg, i) for i in range(seg)]
        solid(S, group, co, f, scale=scale, **k)
        return
    for i in range(seg):
        a = math.tau * i / seg
        co += [(r0 * math.sin(a), r0 * math.cos(a), z0), (r1 * math.sin(a), r1 * math.cos(a), z1)]
    for i in range(seg):
        a, b, c, d = 2 * i, 2 * i + 1, 2 * ((i + 1) % seg) + 1, 2 * ((i + 1) % seg)
        f.append((a, b, c, d) if not up else (d, c, b, a))
    solid(S, group, co, f, scale=scale, **k)


def wallsurf(group, r, z0, z1, seg=96, inward=True, **k):
    """円筒の面。"""
    co, f = [], []
    for i in range(seg):
        a = math.tau * i / seg
        co += [(r * math.sin(a), r * math.cos(a), z0), (r * math.sin(a), r * math.cos(a), z1)]
    for i in range(seg):
        a, b, c, d = 2 * i, 2 * i + 1, 2 * ((i + 1) % seg) + 1, 2 * ((i + 1) % seg)
        f.append((d, c, b, a) if inward else (a, b, c, d))
    circ = math.tau * r

    def uv(p):
        t = np.arctan2(p[:, 0], p[:, 1]).reshape(-1, 3)
        t = np.where(t - t[:, :1] > math.pi, t - math.tau, np.where(t - t[:, :1] < -math.pi, t + math.tau, t)).reshape(-1)
        return np.stack((t / math.tau * circ, p[:, 2]), 1) / k.get('scale', 1.0)
    solid(S, group, co, f, smooth=True, uv=uv, **k)


# ================= 中央の装置 =================
ZONE[0] = 'dev'
order = ['LAB_table_vent', 'LAB_table_drawer', 'LAB_table_tech', 'LAB_table_drawer']
for i in range(12):
    place(S, order[i % 4], out(180 + i * 30), screen=(0, .5, .25, .625), weight=2.0)      # 発明台は目の前にあるので、光の画像を細かくする
place(S, 'LAB_table_top', out(180), weight=2.0)
for i in range(24):
    place(S, 'LAB_grate', out(i * 15), group='paint.grate')
place(S, 'LAB_floor_line', out(180))
ZONE[0] = 'top'
for i in range(16):
    place(S, 'LAB_drum_hatch' if i % 2 else 'LAB_drum_fin', out(i * 22.5), weight=.6)
place(S, 'LAB_drum_ring', out(180), weight=.6)
place(S, 'LAB_drum_light', out(180))
for i in range(8):
    place(S, 'LAB_drum_top', out(i * 45 + 11.25), weight=.6)
    place(S, 'LAB_hanger', out(i * 45 + 22.5), weight=.4)
    place(S, 'LAB_halo', out(i * 45), weight=.6)

# ================= ロボットアーム（前のアームと同じ位置・同じ関節） =================
ZONE[0] = 'arm'
for side in (-1, 1):
    base = Vector((2.1 * side, 0.6, 0))
    yaw = math.degrees(math.atan2(-base.x, base.y))      # 前（-Y）を装置の中心へ
    R0 = Matrix.Translation(base) @ Matrix.Rotation(math.radians(yaw), 4, 'Z')
    ZONE[0] = 'arm'
    place(S, 'LAB_arm_base', R0, screen=(.25, .5, .5, .625), weight=1.4)
    ZONE[0] = 'LU' if side < 0 else 'RU'
    sh = R0 @ Matrix.Translation((0, 0, .95))
    d1, d2 = Vector((0, -.30, .83)), Vector((0, -.62, -.26))
    up = sh @ Matrix.Rotation(math.atan2(.30, .83), 4, 'X')
    place(S, 'LAB_arm_upper', up, weight=1.4)
    ZONE[0] = 'LF' if side < 0 else 'RF'
    el = sh @ Matrix.Translation(d1)
    fo = el @ Matrix.Rotation(math.atan2(.62, -.26), 4, 'X')
    place(S, 'LAB_arm_fore', fo, weight=1.4)
    place(S, 'LAB_arm_tool', el @ Matrix.Translation(d2), weight=1.4)

# ================= 床 =================
ZONE[0] = 'dev'
verts = [(0, 0)]
FR = 2.545
seg = 96
co, f = [], []
for i in range(seg):
    a = math.tau * i / seg
    # 外側は 16 角形の壁の線まで
    b = (a + math.pi / N) % (math.tau / N) - math.pi / N
    ro = (AP + .30) / math.cos(b)
    co += [(FR * math.sin(a), FR * math.cos(a), 0), (ro * math.sin(a), ro * math.cos(a), 0)]
for i in range(seg):
    a, b, c, d = 2 * i, 2 * i + 1, 2 * ((i + 1) % seg) + 1, 2 * ((i + 1) % seg)
    f.append((d, c, b, a))
solid(S, 'floor', co, f, scale=4.0)
ringsurf('paint', 1.30, 2.56, -.06, -.06, col=lin('#0b0c0e'), mr=(0, .9), weight=.3)

# ================= 外まわりの壁・窓・柱 =================
ZONE[0] = 'room'
C2 = 2.7        # コンクリートの画像 1 枚の幅
for k in range(N):
    phi = 22.5 * k
    kk = k if k <= 8 else k - 16
    full, upw = kk in WIN, kk in UPWIN
    # コンクリートの壁（目地で区切ったパネル）
    spans = [] if full else [(0.0, ZS)] if upw else [(0.0, ZS), (Z1, ZC)]
    for z0, z1 in spans:
        rows = 2 if z1 - z0 < 4 else 3
        h = (z1 - z0) / rows
        for r in range(rows):
            for c in range(3):
                w = 2 * HW / 3
                box(S, 'concrete', at(phi, AP) @ Matrix.Translation(((c - 1) * w, .1, z0 + (r + .5) * h)), (w - .014, .2, h - .014), bevel=.006, scale=C2, faces='xXyzZ',
                    uvlocal=False)
                for sx in (-1, 1):          # 型枠の穴
                    for sz in (-1, 1):
                        m = at(phi, AP - .0015) @ Matrix.Translation(((c - 1) * w + sx * .42, 0, z0 + (r + .5) * h + sz * h * .27)) @ Matrix.Rotation(math.pi / 2, 4, 'X')
                        a = [math.tau * i / 10 for i in range(10)]
                        v = [tuple(m @ Vector((.014 * math.cos(t), .014 * math.sin(t), 0))) for t in a]
                        solid(S, 'paint', v, [tuple(range(10))], col=lin('#4a4743'), mr=(0, .9), weight=.2)
        box(S, 'paint', at(phi, AP + .02) @ Matrix.Translation((0, .1, (z0 + z1) / 2)), (2 * HW + .1, .02, z1 - z0), col=lin('#2a2927'), mr=(0, .9), faces='y', weight=.2)
        if z0 == 0:
            box(S, 'paint', at(phi, AP - .012) @ Matrix.Translation((0, 0, .06)), (2 * HW - .4, .024, .12), bevel=.004, col=lin('#2b2e32'), mr=(0, .5), weight=.5)
    # 窓：方立・横桟・ガラス
    for z0, z1 in ([(0.0, ZS - .02), (Z1 + .02, ZC)] if full else [(Z1 + .02, ZC)] if upw else []):
        for x in (-1.90, -.95, 0, .95, 1.90):
            place(S, 'LAB_mullion', at(phi, AP + .10) @ Matrix.Translation((x, 0, z0)) @ Matrix.Diagonal((1, 1, z1 - z0, 1)), weight=.4)
        for z in ([.05, 1.05, ZS - .06] if z0 == 0 else [Z1 + .07, Z1 + 1.15, 6.35, ZC - .05]):
            place(S, 'LAB_transom', at(phi, AP + .095) @ Matrix.Translation((0, 0, z)) @ Matrix.Diagonal((3.9, 1, 1, 1)), weight=.4)
        g, gw = at(phi, AP + .16), (AP + .16) * math.tan(math.pi / N)       # 隣の面のガラスと接する幅（狭いと、柱のわきから外の空白が見える）
        solid(S, 'window', [tuple(g @ Vector(v)) for v in ((-gw, 0, z0), (gw, 0, z0), (gw, 0, z1), (-gw, 0, z1))], [(0, 1, 2, 3)])
    # 柱（面の境目）
    pv = phi + 11.25
    box(S, 'concrete', at(pv, 10.86) @ Matrix.Translation((0, 0, ZC / 2)), (.52, .56, ZC), bevel=.025, scale=C2, faces='xXyY')
    box(S, 'paint', at(pv, 10.86) @ Matrix.Translation((0, 0, .09)), (.545, .585, .18), bevel=.006, col=lin('#2b2e32'), mr=(0, .5), faces='xXyYZ', weight=.4)
    place(S, 'LAB_bracket', at(pv, RE + .02, ZS), weight=.5)
    place(S, 'LAB_rbeam', at(pv, 8.0, ZC), weight=.4)

# ================= 2 階の通路 =================
ringsurf('slabtop', RE, AP + .3, Z1, Z1, seg=96, scale=4.0, weight=.5)
ringsurf('concrete', RE + .06, AP + .3, ZS, ZS, seg=96, up=False, scale=C2, weight=.7)
wallsurf('concrete', RE, ZS + .045, Z1, seg=128, scale=C2)
ringsurf('paint', RE, RE + .06, ZS + .045, ZS + .045, seg=128, up=False, col=lin('#c0c3c6'), mr=(1, .4), weight=.4)
wallsurf('paint', RE + .06, ZS, ZS + .045, seg=128, col=lin('#c0c3c6'), mr=(1, .4), weight=.4)
ringsurf('glow_warm', RE + .012, RE + .040, ZS + .043, ZS + .043, seg=128, up=False, col=GLOW['warm'][0], mr=(0, .5))
STAIR = 47.0
gap = lambda p: 12 < p < 32
for i in range(32):
    p = i * 11.25 + 5.625
    if gap(p):
        continue
    place(S, 'LAB_rail', at(p, RE * math.cos(math.radians(5.625)) + .055, Z1), glass='glass', weight=.4)

# ================= 階段（右奥。登りは奥へ） =================
sa = math.radians(STAIR)
cx, cy = 6.45 * math.sin(sa), 6.45 * math.cos(sa)
dx, dy = -math.cos(sa), math.sin(sa)                      # 登る向き
ang = math.degrees(math.atan2(dy, dx))
st = Matrix.Translation((cx - dx * 2.94, cy - dy * 2.94, 0)) @ Matrix.Rotation(math.radians(ang), 4, 'Z')
place(S, 'LAB_stair', st, weight=.7)
# 上がりきった所の踊り場（階段の端 → 通路の縁）
m = st @ Matrix.Translation((5.92 + .45, -.10, Z1 - .06))
box(S, 'slabtop', m, (.98, 1.45, .12), bevel=.004, scale=4.0, faces='xXyYZ')
box(S, 'paint', m @ Matrix.Translation((0, 0, -.12)), (.98, 1.45, .12), bevel=.004, col=lin('#34383d'), mr=(0, .46), weight=.5)

# ================= 天井 =================
ringsurf('concrete', 5.25, AP + .3, ZC, ZC, seg=96, up=False, scale=C2, weight=.5)
wallsurf('ceil', 5.25, ZC, ZC + .75, seg=96, inward=True, weight=.5)
ringsurf('ceil', 0, 5.25, ZC + .75, ZC + .75, seg=96, up=False, weight=.3)
ringsurf('ceil', 0, 3.98, 7.90, 7.90, seg=96, up=False, weight=.5)
wallsurf('ceil', 3.98, 7.90, 8.06, seg=96, inward=False, weight=.4)
ringsurf('ceil', 0, 3.98, 8.06, 8.06, seg=96, up=True, weight=.2)
wallsurf('glow_lamp', 3.90, 8.07, 8.12, seg=96, inward=False, col=GLOW['lamp'][0], mr=(0, .5))
ringsurf('paint', 5.16, 5.30, 7.985, 7.985, seg=96, up=False, col=lin('#34383d'), mr=(0, .46), weight=.4)
wallsurf('paint', 5.16, 7.985, 8.10, seg=96, inward=True, col=lin('#34383d'), mr=(0, .46), weight=.4)

# ================= 実験ゲート（右。前のゲートと同じ位置） =================
gt = at(90, 7.90)
place(S, 'LAB_gate', gt, screen=(.75, .5, 1, .625), weight=.9)
ZONE[0] = 'DR'
place(S, 'LAB_gate_door', gt @ Matrix.Translation((0, .30, 0)), weight=.9)
ZONE[0] = 'DL'
place(S, 'LAB_gate_door', gt @ Matrix.Translation((0, .30, 0)) @ Matrix.Diagonal((-1, 1, 1, 1)), skip=('TEXT',), weight=.9)
ZONE[0] = 'room'
letters(S, 'paint', '実験ゲート', .185, .012, lambda x: gt @ Matrix.Translation((x, -.040, 3.165)), col=lin('#34383d'), mr=(0, .46), weight=2.5)
# ゲートの奥（扉が開いたときに見える小部屋）：奥の壁に、もう 1 組の扉
for r in (9.15, 10.25):
    place(S, 'LAB_linear', at(90, r, ZS), weight=.4)
iw = gt @ Matrix.Translation((0, 2.80, 0))
v = [(-1.9, 0), (1.9, 0), (1.9, ZS), (-1.9, ZS), (-1.5, 0), (-1.5, 2.35), (-1.1, 2.75), (1.1, 2.75), (1.5, 2.35), (1.5, 0)]
solid(S, 'paint', [tuple(iw @ Vector((x, 0, z))) for x, z in v], [(0, 4, 5, 3), (5, 6, 3), (6, 7, 2, 3), (7, 8, 2), (8, 9, 1, 2)], col=lin('#d6d7d4'), mr=(0, .4), weight=.7)
place(S, 'LAB_gate_door', iw @ Matrix.Translation((0, .06, 0)), skip=('TEXT',), weight=.6)
place(S, 'LAB_gate_door', iw @ Matrix.Translation((0, .06, 0)) @ Matrix.Diagonal((-1, 1, 1, 1)), skip=('TEXT',), weight=.6)
letters(S, 'paint', '雨と風の実験場', .17, .012, lambda x: iw @ Matrix.Translation((x, -.008, 3.02)), col=lin('#34383d'), mr=(0, .46), weight=2)
for sx in (-1, 1):              # ゲートの両わきの壁（奥の外壁まで）
    for q in range(2):
        box(S, 'concrete', gt @ Matrix.Translation((sx * 2.0, .50 + (q + .5) * 1.29, ZS / 2)), (.2, 1.276, ZS), bevel=.006, scale=C2, faces='xXyYz', uvlocal=False)

# ================= 照明器具 =================
for k in range(N):
    kk = k if k <= 8 else k - 16
    phi = 22.5 * k
    if kk not in (-2, -1, 0, 4):
        place(S, 'LAB_linear', at(phi, 9.1, ZS), weight=.4)
    if kk not in WIN:                   # 2 階の壁を照らす線の灯
        place(S, 'LAB_linear', at(phi, 10.55, 7.50), weight=.4)
CASES = [-44, -24, -4]
letters(S, 'glow_sign', '発明品展示室', .21, .014, lambda x: at(-22.5 + math.degrees(x / RE), RE - .010, 3.60), col=GLOW['sign'][0])     # 手すりの支柱（5.625 度おき）のちょうど間
for p in CASES:
    for d in (-3.4, 3.4):
        place(S, 'LAB_spot', at(p + d, 8.0, ZS), weight=.6)

# ================= 展示台（奥の左） =================
ZONE[0] = 'work'
for p in CASES:
    place(S, 'LAB_case', at(p, 6.75), screen=(.5, .5, .75, .625), weight=1.1)

# ================= 作業場所（左） =================
items = []
for i, p in enumerate((-105, -83, -61)):
    b = at(p, 8.95)
    place(S, 'LAB_bench', b, weight=.9)
    for j, x in enumerate((-.36, .33)):
        place(S, 'LAB_monitor', b @ mtx(x, .10, .90, 14 if x < 0 else -12), screen=((i * 2 + j) % 4 * .25, 0 if (i * 2 + j) < 4 else .25, (i * 2 + j) % 4 * .25 + .25, .25 if (i * 2 + j) < 4 else .5), weight=1.3)
    place(S, 'LAB_keys', b @ mtx(.06, -.20, .90, 2), weight=1.3)
    place(S, 'LAB_stool', b @ mtx(-.12 + i * .1, -.78, 0, 20 * i))
for p in (-112.5, -90, -67.5, -135):
    for x in (-1.36, -.455, .455, 1.36):
        place(S, 'LAB_cabinet', at(p, AP - .245) @ mtx(x, 0, 0), group='paint.room', weight=.7)

# ================= Poly Haven の小物・植物 =================
bpy.context.view_layer.update()


ph = lambda *a, **k: ph_put(S, *a, **k)
b0, b1, b2 = (at(p, 8.95) for p in (-105, -83, -61))
ph('industrial_microscope', [b0 @ mtx(.82, .02, .90, 200)], ratio=.6)
ph('desk_lamp_arm_01', [b1 @ mtx(-.92, .16, .90, 120)], ratio=.35)
ph('circuit_board', [b1 @ mtx(.84, -.05, .90, 12, scale=(.6, .6, .6))], ratio=.6)
ph('modified_thermos', [b0 @ mtx(-.86, -.05, .90, 40), b2 @ mtx(.92, .05, .90, 160)], ratio=.4)
ph('retro_multimeter', [b2 @ mtx(-.86, .02, .90, 24)], ratio=.6)
ph('binder_notebook', [b2 @ mtx(.72, -.18, .90, 14)], pick=['closed'], ratio=.4)
ph('office_notepads', [b0 @ mtx(-.62, -.2, .90, 8)], pick=['a4_stack'])
ph('stationery_supplies', [b1 @ mtx(-.66, -.02, .90, 0)], pick=['pencilcup'])

LOUNGE = Vector((-5.35, -2.35, 0))
ph('mid_century_lounge_chair', [mtx(LOUNGE.x - .75, LOUNGE.y + .85, 0, 180 + 128), mtx(LOUNGE.x - .55, LOUNGE.y - 1.0, 0, 180 + 62)])
ph('modern_coffee_table_01', [mtx(LOUNGE.x + .55, LOUNGE.y, 0, 8)])
ph('potted_plant_04', [mtx(LOUNGE.x + .55, LOUNGE.y + .28, .39, 0)], ratio=.6)
ph('binder_notebook', [mtx(LOUNGE.x + .58, LOUNGE.y - .28, .39, 70)], pick=['closed'], ratio=.4)

big = [(-6.55, -3.55, 0, 0, 1.12), (6.75, 6.15, 0, 140, 1.15), (-3.0, 9.6, 0, 60, 1.2), (8.0, 3.6, 0, 210, 1.0)]
small = [(-7.0, -.55, 0, 30, 1.0), (3.9, 9.35, 0, 200, 1.1), (6.05, 6.75, 0, 80, .9)]
for x, y, z, r, s in big + small:
    place(S, 'LAB_planter', mtx(x, y, z, r, scale=(s, s, s)), weight=.8)
ph('pachira_aquatica_01', [mtx(x, y, z + .45 * s, r, scale=(s * 1.15,) * 3) for x, y, z, r, s in big], pick=['_d'], ratio=.38)
ph('pachira_aquatica_01', [mtx(x, y, z + .45 * s, r, scale=(s,) * 3) for x, y, z, r, s in small], pick=['_c'], ratio=.38)
# 2 階の手すりぎわの植栽（浅い箱）
for p in (-78, -56, 62):
    q = at(p, RE + .62, Z1)
    box(S, 'paint', q @ Matrix.Translation((0, 0, .21)), (1.5, .42, .42), bevel=.01, col=lin('#d6d7d4'), mr=(0, .4), weight=.5)
    box(S, 'paint', q @ Matrix.Translation((0, 0, .424)), (1.44, .36, .01), col=lin('#3a2d24'), mr=(0, .95), faces='Z', weight=.4)
ph('anthurium_botany_01', [at(p, RE + .62, Z1 + .42) @ mtx(x, 0, 0, 70 * i, scale=(1.05, 1.05, 1.25)) for p in (-78, -56, 62) for i, x in enumerate((-.45, .1, .52))], pick=['_a'], ratio=.22)

# ================= 素材 =================
exec(open(ROOT + "ArtSource/blender/lab_photo/materials.py", encoding="utf-8").read())
CL = coll('Room')
used = {g for v in SETS.values() for g in v}
for g in sorted(S.g):
    if g not in used:
        SETS[g] = [g]
tris = {}
for name, gs in SETS.items():
    S.build(name, gs, [material_for(g) for g in gs], CL)
    for g in gs:
        tris[g] = sum(len(t) for t in S.g[g]['tri'])
print('@@tris', sum(tris.values()), {k: v for k, v in sorted(tris.items(), key=lambda t: -t[1])})
exec(open(ROOT + "ArtSource/blender/lab_photo/light.py", encoding="utf-8").read())
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=WORK + "room.blend")
print('@@saved')
