# 人の組み立て 2：焼き込んだ画像から、色と凹凸の画像を描く（すべて計算で描く。写真や出来合いの画像は使わない）
# python paint.py [skin cloth hair shoes eye]  → out/tex/*.png
import numpy as np, os, sys, math, random
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import gaussian_filter, map_coordinates, distance_transform_edt
H = os.path.dirname(os.path.abspath(__file__)); os.makedirs(f'{H}/out/tex', exist_ok=True)
want = sys.argv[1:] or ['skin', 'cloth', 'hair', 'shoes', 'eye']
load = lambda n: np.load(f'{H}/out/bake/{n}.npy').astype(np.float32)
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
rgb = lambda *c: np.array(c, np.float32) / 255
rng = np.random.default_rng(12); LAT = [rng.random((64, 64, 64), dtype=np.float32) for _ in range(4)]


def noise(P, scale, k=0):
    """位置（mm）で決まる なめらかな乱数（−1〜1）。scale＝粒の大きさ（mm）。"""
    s = P.shape[:-1]; q = (P.reshape(-1, 3) / scale + 7.3 * k + 100).T; return (map_coordinates(LAT[k % 4], q, order=1, mode='grid-wrap').reshape(s) * 2 - 1).astype(np.float32)


def fbm(P, scale, n=4, k=0):
    return sum(noise(P, scale / 2 ** i, k + i) * .5 ** i for i in range(n)) / sum(.5 ** i for i in range(n))


def fill(a, m):
    """塗られていない所を、いちばん近い色で埋める（縮めたときに境目が出ないように）。"""
    i = distance_transform_edt(~m, return_distances=False, return_indices=True); return a[tuple(i)]


def highpass(a, m, s):
    w = gaussian_filter(m.astype(np.float32), s) + 1e-4; return a - gaussian_filter(np.where(m, a, 0), s) / w


def height_normal(N, h, m, strength):
    """高さの図（画素あたり）を、焼いた凹凸に足す。"""
    gx = np.gradient(h, axis=1) * strength; gy = -np.gradient(h, axis=0) * strength; q = N * 2 - 1; q = np.stack((q[..., 0] - gx, q[..., 1] - gy, np.maximum(.2, q[..., 2])), -1)
    q /= np.linalg.norm(q, axis=-1, keepdims=True); return q * .5 + .5


def out(name, c, a=None):
    c = np.clip(c, 0, 1); d = c if a is None else np.dstack((c, np.clip(a, 0, 1))); Image.fromarray((d * 255 + .5).astype(np.uint8)).save(f'{H}/out/tex/{name}.png'); print(name, d.shape)


def mix(c, d, w):
    return c * (1 - w[..., None]) + np.asarray(d, np.float32) * w[..., None]


# ================= 肌 =================
if 'skin' in want:
    A = load('skin_pos'); m = A[..., 3] > 0; P = fill(A[..., :3], m) * 1000; cav = fill(load('skin_cav')[..., 0], m); ao = fill(load('skin_ao')[..., 0], m); N = fill(load('skin_nrm')[..., :3], m)
    hand = P[..., 0] > 500; Q = P - np.array((0, -55, 1635), np.float32); x, y, z = np.abs(Q[..., 0]), Q[..., 1], Q[..., 2]; sx = Q[..., 0]; face = ~hand
    c = np.empty(P.shape, np.float32); c[:] = rgb(205, 160, 133)
    f1, f2, f3 = fbm(P, 46, 4), fbm(P, 9, 3, 1), noise(P, 1.1, 2)
    c = c * (1 + .02 * f1 + .025 * f2 + .02 * f3)[..., None]; c = mix(c, rgb(208, 142, 118), .10 * np.clip(f1 + .2, 0, 1)); c = mix(c, rgb(190, 150, 112), .08 * np.clip(-f1, 0, 1))
    B = lambda cx, cy, cz, r, s=1.: np.exp(-(((x - cx) / r) ** 2 + ((y - cy) / r) ** 2 + ((z - cz) / (r * s)) ** 2)) * face
    red = rgb(206, 118, 98)
    for w in (.22 * B(40, -70, -24, 22), .30 * B(0, -112, -36, 13), .18 * B(13, -100, -41, 9), .16 * B(0, -98, -98, 16), .4 * sm(70, 80, x) * (np.abs(z + 8) < 40) * face, .08 * B(0, -88, 40, 34), .18 * B(17, -80, -3, 6)): c = mix(c, red, w)
    c = mix(c, rgb(172, 128, 112), .18 * B(31.5, -84, -10.5, 11, .55) + .18 * B(31.5, -84, 9, 13, .6))                                       # 目の下のくま・まぶた
    # ひげのそり跡：口のまわり・あご・ほおの下
    beard = face * np.clip(sm(-46, -58, z) * sm(62, 40, x) * sm(-30, -62, y) * (z > -130) * (1 - .55 * B(0, -100, -52, 5)) + .7 * sm(-34, -62, z) * sm(36, 52, x) * sm(8, -30, y) * (z > -118) * sm(-125, -108, z), 0, 1)
    dots = (rng.random(P.shape[:2], dtype=np.float32) > .84).astype(np.float32); dots = gaussian_filter(dots, .6) * 1.9
    beard *= .75 + .25 * f2; c = mix(c, rgb(150, 122, 110), .20 * beard); c = mix(c, rgb(84, 66, 60), np.clip(.20 * beard * dots, 0, .5))
    # くちびる
    X = np.abs(sx); up = np.interp(X, (0, 2.4, 5, 10, 18, 25.4), (-58.6, -57.6, -57.2, -59.4, -63.4, -67.4)); lo_ = np.interp(X, (0, 6, 12, 19, 25.4), (-80.2, -79.6, -77.6, -73.6, -68.6))
    lip = face * (y < -78) * sm(1.0, -.9, z - up) * sm(-1.4, 1.2, z - lo_) * sm(26, 23.6, X); lipn = noise(np.stack((sx * 1.0, z * .16, y * .16), -1), 1.5, 3)
    c = mix(c, rgb(178, 104, 95) * (1 + .07 * lipn[..., None]), .80 * lip); mouth = face * (y < -80) * np.exp(-((z + 68.1) / 1.1) ** 2) * sm(27, 23, X); c = mix(c, rgb(86, 40, 36), .35 * mouth)
    c = mix(c, rgb(84, 42, 36), .55 * face * (y < -88) * np.exp(-(((x - 6.8) / 3.6) ** 2 + ((z + 48.5) / 3.) ** 2)) * sm(-46, -47.5, z))              # 鼻の穴
    # まゆ・まつげ：正面から見た図に毛を 1 本ずつ描いて写す
    K = 12; W = 160; im = Image.new('L', (W * K, 70 * K), 0); d = ImageDraw.Draw(im); R = random.Random(2); px = lambda a, b: ((a + W / 2) * K, (40 - b) * K)
    for s_ in (-1, 1):
        for _ in range(400):
            u = R.random() ** 1.15; bx = 13.5 + 38 * u; ctr = np.interp(u, (0, .3, .62, 1), (16.4, 19.2, 21.2, 17.4)); hw = np.interp(u, (0, .15, .6, 1), (3.2, 4.0, 3.2, 1.6)); bz = ctr + R.uniform(-hw, hw)
            an = math.radians(np.interp(u, (0, .2, .6, 1), (74, 42, 14, -20)) + R.uniform(-13, 13) - 22 * (bz - ctr) / max(hw, .5)); L = R.uniform(4.4, 7.2) * np.interp(u, (0, .5, 1), (.8, 1, .5)); p0 = (bx, bz); pts_ = [p0]
            for k_ in range(4): an -= .07; p0 = (p0[0] + L / 4 * math.cos(an), p0[1] + L / 4 * math.sin(an)); pts_.append(p0)
            d.line([px(s_ * a, b) for a, b in pts_], fill=R.randint(120, 215), width=R.choice((3, 4, 4)))
    brow = np.asarray(im.filter(ImageFilter.GaussianBlur(1.6)), np.float32) / 255
    smp = lambda I, X_, Z_: map_coordinates(I, ((40 - Z_) * K, (X_ + W / 2) * K), order=1, mode='constant')
    bw = smp(brow, sx, z) * (y < -40) * face; soft = face * (y < -40) * smp(np.asarray(im.filter(ImageFilter.GaussianBlur(14)), np.float32) / 255, sx, z); c = mix(c, rgb(66, 50, 44), np.clip(.55 * soft, 0, 1)); c = mix(c, rgb(26, 20, 18), np.clip(1.15 * bw, 0, .95))
    e = x - 31.5; upl = np.interp(e, (-15, -10.5, -4, 3, 9.5, 14.6), (-2.2, 2, 4.4, 4.5, 2.6, -.2)); lol = np.interp(e, (-15, -10.5, -8, 0, 8, 14.6), (-2.2, -4, -4.8, -5.4, -4, -.2)); near = face * (y < -66) * (np.abs(e) < 17)
    c = mix(c, rgb(200, 132, 118), .5 * near * np.exp(-((z - lol + .2) / 1.1) ** 2)); c = mix(c, rgb(30, 20, 18), .92 * near * np.exp(-((z - upl - .5) / .95) ** 2) * sm(17, 14, np.abs(e))); c = mix(c, rgb(60, 40, 34), .38 * near * np.exp(-((z - lol + .7) / .6) ** 2))
    c = mix(c, rgb(120, 78, 66), .34 * near * np.exp(-((z - np.interp(e, (-14, -7, 2, 10, 16), (3.2, 7.4, 8.6, 6.6, 1.6))) / .9) ** 2))                         # 二重の線
    for mx, my, mz, r in ((-46, -70, -36, 1.0), (-12, -60, -125, 1.1)): c = mix(c, rgb(92, 58, 46), .75 * np.exp(-(((sx - mx) ** 2 + (z - mz) ** 2) / r ** 2)) * (y < my + 22) * face)
    # 手：関節・指先・手のひらの赤み、つめ
    hz = P[..., 2] - 1392; hx = P[..., 0]; hy = P[..., 1]; palm = hand * sm(-2, -12, hz)
    c = mix(c, rgb(216, 142, 120), .45 * palm); fy = {'i': (-30.5, (846, 871), 893, 14.6, 1393), 'm': (-6.5, (850, 878), 901, 14.8, 1395.5), 'r': (15.5, (838, 865), 888, 14, 1394.5), 'p': (36, (818, 837), 856, 12.6, 1390)}
    for cy, js, tip, dd, cz in fy.values():
        on = hand * (np.abs(hy - cy) < dd * .75)
        for j in js: c = mix(c, rgb(196, 124, 102), .38 * on * np.exp(-((hx - j) / 5.5) ** 2) * (P[..., 2] > cz)); c = mix(c, rgb(150, 98, 82), .35 * on * (P[..., 2] > cz + 3) * np.clip(np.cos((hx - j) * 2.4), 0, 1) * np.exp(-((hx - j) / 4) ** 2))
        x1, w = tip + dd * .5 - .4, dd * .72; nail = on * (P[..., 2] > cz + dd * .18) * sm(.8, -.4, np.hypot(np.maximum(0, np.abs(hy - cy) - w * .22) / (w * .20), np.maximum(0, np.abs(hx - x1 + 5.8) - 3.6) / 2.6) - 1)
        c = mix(c, rgb(222, 164, 148), .85 * nail); c = mix(c, rgb(238, 214, 200), .7 * nail * sm(x1 - 1.6, x1 - .6, hx)); c = mix(c, rgb(208, 134, 112), .3 * on * sm(tip - 8, tip + 6, hx) * (1 - nail))
    for a_ in (((740, -8), (757, -30), (775, -36)), ((770, -34), (787, -14), (790, 8), (782, 30)), ((784, -32), (797, -14), (800, 12), (792, 40))):       # 手のひらのすじ
        t = np.linspace(0, 1, 40); q = np.array([np.interp(t, np.linspace(0, 1, len(a_)), [v[k] for v in a_]) for k in (0, 1)]).T; dd_ = np.full(P.shape[:2], 1e9, np.float32); sel = palm > .3
        dd_[sel] = np.min([np.hypot(hx[sel] - a0, hy[sel] - a1) for a0, a1 in q], 0); c = mix(c, rgb(168, 92, 76), .28 * palm * np.exp(-(dd_ / 1.3) ** 2))
    v = np.clip(1 - np.abs(noise(P * np.array((.35, 1, 1), np.float32), 17, 1)) * 7, 0, 1) * hand * (hz > 3) * sm(812, 790, hx); c = mix(c, rgb(150, 142, 138), .16 * v)      # 手の甲の血管
    # 素足：かかと・つま先・くるぶしの赤み、つめ
    import foot as FT
    ft = P[..., 2] < 260; fx, fy_, fz = P[..., 0] - 194, P[..., 1] + 85, P[..., 2] - 55; c = mix(c, rgb(214, 136, 114), ft * np.clip(.35 * sm(70, 110, fy_) * sm(20, -10, fz) + .3 * sm(-70, -105, fy_) + .3 * sm(-22, -28, fz) + .3 * np.exp(-((np.abs(fx) - 32) ** 2 + (fy_ - 66) ** 2 + (fz - 28) ** 2) / 200), 0, .6))
    for tx, ty, td in FT.TOES:
        nl = ft * (fz > -28 + td * .55) * sm(1.1, .8, np.hypot((fx - tx) / (td * .32), (fy_ - ty - .8) / (td * .34))); c = mix(c, rgb(226, 172, 154), .8 * nl)
    # 陰り：肌は、暗くなるほど赤みが残る
    cv = np.clip((cav - .5) * 2, -1, 1); c *= 1 + .08 * cv[..., None] * np.array((.75, 1, 1.1), np.float32); c *= np.clip(ao, .05, 1)[..., None] ** np.array((.32, .47, .52), np.float32)
    pore = fbm(P, 1.0, 2, 2) * (1 - lip * .5) + .8 * fbm(P, 2.6, 2, 1); hgt = pore * .5 + lip * lipn * .8 - bw * .8; out('Skin', np.where(m[..., None], c, fill(c, m))); out('Skin_n', height_normal(N, hgt, m, .22))
    out('Skin_s', np.dstack([np.clip(.36 + .16 * B(0, -110, -30, 26) + .10 * B(0, -88, 50, 40) + .22 * lip - .06 * f2 - .1 * beard - .1 * hand, 0, 1)] * 3))

# ================= 服 =================
if 'cloth' in want:
    A = load('cloth_rest'); m = A[..., 3] > 0; P = fill(A[..., :3], m) * 1000; cv = load('cloth_cav')[..., 0]; cv = highpass(cv, m, 42); cv /= max(1e-3, np.percentile(np.abs(cv[m]), 95)); cv = fill(np.clip(cv, -1.3, 1.3), m); ao = fill(load('cloth_ao')[..., 0], m); N = fill(load('cloth_nrm')[..., :3], m)
    sys.path.insert(0, H); import cloth as CL
    zs, zp = np.load(f'{H}/out/shirt/sim.npz')['rest'] * 1000, np.load(f'{H}/out/pants/sim.npz')['rest'] * 1000
    cz = cv; x, y, z = P[..., 0], P[..., 1], P[..., 2]; ax_ = np.abs(x)
    lows = [np.load(f'{H}/out/low/{n}.npz') for n in ('Shirt', 'Pants')]; S = m.shape[0]; ids = Image.new('L', (S, S), 0); d = ImageDraw.Draw(ids)
    for k_, L in enumerate(lows):                                                       # どの画素が上着か・ズボンか
        for t in L['tri']: d.polygon([(u * S, (1 - v) * S) for u, v in L['uv'][t]], fill=k_ + 1, outline=k_ + 1)
    ids = np.asarray(ids); ids = ids[tuple(distance_transform_edt(ids == 0, return_distances=False, return_indices=True))]; sh, pa = ids == 1, ids == 2
    fine = rng.normal(0, 1, m.shape).astype(np.float32); g1 = gaussian_filter(fine, .7) * 2.2; f1, f2 = fbm(P, 60, 4), fbm(P, 7, 3, 1); h = np.zeros(m.shape, np.float32)
    # トレーナー：杢調の紺。編み目の粒と毛羽
    c = np.empty(P.shape, np.float32); c[:] = rgb(56, 70, 90); c = c * (1 + .02 * f1 + .04 * f2)[..., None]; c = mix(c, rgb(104, 118, 138), .26 * np.clip(g1, 0, 1)); c = mix(c, rgb(34, 44, 60), .30 * np.clip(-g1, 0, 1))
    hz, cx = zs[:, 2].min(), np.abs(zs[:, 0]).max(); nk = np.full(m.shape, 99., np.float32)
    import assemble as AS; from scipy.spatial import cKDTree
    _, _, _, t_, r_ = AS.load('Shirt'); sg = [(r_[t_[f][i]], r_[t_[f][j]]) for f, i, j in AS.edges(t_)]; sg = [s for s in sg if s[0][2] > 1380 and abs(s[0][0]) < 200]; on_ = sh & (z > 1380) & (ax_ < 200); nk[on_] = cKDTree(np.array([a + (b - a) * k / 8 for a, b in sg for k in range(8)])).query(P[on_])[0]      # えりのふちからの距離
    rib = np.zeros(m.shape, np.float32); edge = np.zeros(m.shape, np.float32)
    ang = np.arctan2(z - 1387, y + 13); torso = ax_ < 260
    for on, u, q in ((sh & (ax_ > cx - 62), ang * 38, ax_ - (cx - 62)), (sh & (z < hz + 58) & torso, np.arctan2(y / .7, x) * 172, (hz + 58) - z), (nk < 25, np.arctan2(y, x) * 84, nk - 25)):
        rib = np.where(on, .5 + .5 * np.cos(u * 2 * math.pi / 5.2), rib); edge = np.maximum(edge, np.where(sh & (np.abs(q) < 12) & (np.abs(q) < 3.2) & (torso | (ax_ > 300)), 1 - np.abs(q) / 3.2, 0)); h += np.where(on, rib * 1.5, 0)
    ribon = sh & (rib > 0); c = np.where(ribon[..., None], c * (.70 + .34 * rib[..., None]), c); arm = sh & (np.abs(ax_ - 176 - .10 * (z - 1300)) < 2.0) & (z > 1240); c = np.where(arm[..., None], c * .70, c); h -= arm * 1.6; c = c * (1 - .42 * edge[..., None]); h -= edge * 1.6
    # ズボン：綿のあや織り。少し色が落ちた ひざ・もも、縫い目
    q = np.empty(P.shape, np.float32); q[:] = rgb(158, 137, 106); q = q * (1 + .025 * f1 + .03 * f2 + .035 * g1)[..., None]; tw = np.sin((x * .6 + z + y * .4) * 2 * math.pi / 2.6); q *= (1 + .035 * tw)[..., None]
    s_ = np.sign(x); lx = np.interp(z, (78, 130, 240, 360, 460, 530, 640, 740, 840, 900), (193, 188, 178, 166, 156, 146, 127, 111, 97, 84)); lyc = np.interp(z, (78, 130, 240, 360, 460, 530, 640, 740, 840, 900), (-10, -8, -6, -6, -14, -16, -8, 0, 6, 9)); a_ = np.degrees(np.arctan2(y - lyc, ax_ - lx))
    q = mix(q, rgb(186, 168, 138), .34 * pa * np.exp(-((a_ + 90) / 34) ** 2) * (np.exp(-((z - 500) / 90) ** 2) + .7 * np.exp(-((z - 720) / 120) ** 2)))
    def seam(dist, wd=1.2, on=True, dark=.5, up=1.4):
        global q, h
        w = np.exp(-(dist / wd) ** 2) * pa * on; q = q * (1 - dark * w[..., None]); h = h - up * w; b = np.exp(-((dist - 3.4) / 1.3) ** 2) * pa * on; st = b * (np.sin((z + x * .5) * 2 * math.pi / 3.4) > -.2); q = mix(q, rgb(200, 184, 154), .30 * st); h = h + .5 * b
    rad = 70.; seam(np.abs(a_) / 57.3 * rad, on=z < 905); seam(np.abs(np.abs(a_) - 180) / 57.3 * rad, on=z < 800); seam(ax_, on=(z > 800)); hp = zp[:, 2].min(); seam(np.abs(z - hp - 22), 1.0, z < hp + 60, .3)
    line = lambda p0, p1: np.abs((ax_ - p0[0]) * (p1[1] - p0[1]) - (z - p0[1]) * (p1[0] - p0[0])) / math.hypot(p1[0] - p0[0], p1[1] - p0[1])
    seam(line((104, 985), (164, 868)), 1.6, (y < -10) & (z > 868), .4, 1.6)
    for z_ in (838, ): seam(np.abs(z - 905), 1.4, (y > 40) & (ax_ > 48) & (ax_ < 140), .6, 2)
    c = np.where(pa[..., None], q, c); fold = np.clip(cz, -1.2, 1.2); c = c * (1 + fold * np.where(sh, .075, .055))[..., None]; c = c * np.clip(ao, .3, 1)[..., None] ** .8
    h += (g1 * .38 + f2 * .5) * np.where(sh, 1., .55) + np.where(pa, tw * .16, 0); out('Clothes', np.where(m[..., None], c, fill(c, m))); out('Clothes_n', height_normal(N, h, m, .30))

# ================= 髪 =================
if 'hair' in want:
    A = load('hair_col'); m = A[..., 3] > 0; t = fill(A[..., 0], m); al = load('hair_alpha')[..., 3]; ao = fill(load('hair_ao')[..., 0], m); cv = fill(load('hair_cav')[..., 0], load('hair_cav')[..., 3] > 0); N = fill(load('hair_nrm')[..., :3], m); P = fill(load('hair_pos')[..., :3], load('hair_pos')[..., 3] > 0) * 1000 - np.array((0, -55, 1635), np.float32)
    c = rgb(27, 22, 20) * (.35 + .75 * t[..., None]); c = mix(c, rgb(66, 50, 42), .30 * np.clip(t - .9, 0, 1)); c = c * (.55 + .9 * np.clip(cv, 0, 1))[..., None] * np.clip(ao, .15, 1)[..., None] ** .7
    fade = sm(-64, -18, P[..., 2]) * .55 + .45; fade = np.where((P[..., 1] > -30) & (P[..., 2] < 20), fade, 1); sk = rgb(150, 116, 98); c = mix(c, sk, (1 - fade) * .5)                       # えり足は地肌が少し透ける
    q = N * 2 - 1; q[..., 2] = np.maximum(.35, np.abs(q[..., 2])); q[..., :2] *= .8; q /= np.linalg.norm(q, axis=-1, keepdims=True); capc, capn = np.where(m[..., None], c, fill(c, m)), np.where(m[..., None], q * .5 + .5, rgb(127.5, 127.5, 255))
    # 毛束の板の図（右半分）：毛を 1 本ずつ描く。上が根元、下が毛先
    SS = 2; G = 1024 * SS; ca = Image.new('L', (G, G), 0); cb = Image.new('F', (G, G), .8); hh = Image.new('F', (G, G), 0.); da, db_, dh = ImageDraw.Draw(ca), ImageDraw.Draw(cb), ImageDraw.Draw(hh); R = random.Random(8); cw, ch = G / 8, G * .4375
    for cell in range(16):
        x0, y0 = (cell % 8) * cw, G * (1 - .125) - ch * (cell // 8 + 1); grp = [(R.uniform(.3, .7), R.uniform(.80, 1.)) for _ in range(R.choice((2, 3, 3)))]; bend = R.uniform(-.10, .10); knot = [((k_ + R.uniform(.2, .8)) / 7, R.uniform(.55, 1.4)) for k_ in range(7)]          # 毛のまとまり：離れて見ても筋が残るように、まとまりごとに明るさを変える
        for i in range(135):
            r_ = min(.93, max(.07, R.gauss(.5, .22))); tipx, tl = min(grp, key=lambda g: abs(g[0] - r_) + R.uniform(0, .25)); tl *= R.uniform(.72, 1) if R.random() < .75 else R.uniform(.45, .8); tx = tipx + (r_ - tipx) * R.uniform(.12, .5); st_ = R.uniform(0, .10); w0 = R.uniform(2.4, 4.6) * SS / 2; kx, kb = min(knot, key=lambda g: abs(g[0] - r_)); br = kb * R.uniform(.72, 1.25) * (1 - 4.5 * min(.08, abs(kx - r_))); pts = []
            for k_ in range(15):
                f = k_ / 14; xx = r_ + (tx - r_) * f ** 1.5 + bend * math.sin(math.pi * f) * .8; pts.append((x0 + min(.985, max(.015, xx)) * cw, y0 + (st_ + (tl - st_) * f) * ch))
            for k_ in range(14):
                f = k_ / 14; w_ = max(1, w0 * (1 - .72 * max(0, f - .45) / .55)); da.line(pts[k_:k_ + 2], fill=255, width=int(round(w_))); db_.line(pts[k_:k_ + 2], fill=br * (.80 + .28 * f), width=int(round(w_))); dh.line(pts[k_:k_ + 2], fill=R.uniform(.6, 1) if k_ == 0 else br, width=int(round(w_)))
    for row, (cnt_, lo_, hi_) in enumerate(((120, .55, 1.), (52, .45, .9))):                      # まつげ（下の 1/8。上まつげが下の段）
        y1 = G * (1 - .0625 * row); hl = G * .0625
        for i in range(cnt_):
            u = (i + R.uniform(-.3, .3)) / cnt_; ln = R.uniform(lo_, hi_); sl = (u - .42) * .05 + R.uniform(-.006, .006); w_ = R.uniform(5, 7.5) if row == 0 else R.uniform(3.5, 5)
            for k_ in range(6):
                f = k_ / 6; g_ = (k_ + 1) / 6; q_ = [((u + sl * f ** 1.6) * G, y1 - hl * (.02 + .95 * ln * f)), ((u + sl * g_ ** 1.6) * G, y1 - hl * (.02 + .95 * ln * g_))]; da.line(q_, fill=255, width=max(1, int(round(w_ * (1 - .75 * f))))); db_.line(q_, fill=.35, width=9)
        if row == 0: da.rectangle((0, y1 - hl * .10, G, y1), fill=255); db_.rectangle((0, y1 - hl * .12, G, y1), fill=.25)
    sml = lambda I: np.asarray(I, np.float32).reshape(1024, SS, 1024, SS).mean((1, 3)); a2 = sml(ca) / 255; b2 = np.asarray(cb, np.float32); on = np.asarray(ca) > 0; b2 = fill(b2, on).reshape(1024, SS, 1024, SS).mean((1, 3)); h2 = gaussian_filter(sml(hh), .6)
    c2 = rgb(27, 22, 20) * b2[..., None]; c2 = mix(c2, rgb(70, 52, 43), .35 * np.clip(b2 - .9, 0, 1)); g2 = np.gradient(h2, axis=1) * 1.5; n2 = np.stack((-g2, np.full_like(g2, 0.), np.ones_like(g2)), -1); n2 /= np.linalg.norm(n2, axis=-1, keepdims=True)
    out('Hair', np.concatenate((capc, c2), 1), np.concatenate((al, np.clip(a2 * 1.25, 0, 1)), 1)); out('Hair_n', np.concatenate((capn, n2 * .5 + .5), 1))

# ================= 靴 =================
if 'shoes' in want:
    A = load('shoe_col'); m = A[..., 3] > 0; c = fill(A[..., :3], m); P = fill(load('shoe_pos')[..., :3], load('shoe_pos')[..., 3] > 0) * 1000; ao = fill(load('shoe_ao')[..., 0], m); N = fill(load('shoe_nrm')[..., :3], m); c = np.clip(c, 0, 1) ** (1 / 2.2)
    f1, f2 = fbm(P, 30, 4), fbm(P, 3, 3, 1); g = gaussian_filter(rng.normal(0, 1, m.shape).astype(np.float32), .7) * 2; c = c * (1 + .03 * f1 + .025 * f2 + .02 * g)[..., None]; low_ = sm(-28, -50, P[..., 2]); c = mix(c, rgb(120, 108, 92), .30 * low_ * np.clip(.5 + f1, 0, 1)); c = mix(c, rgb(150, 142, 128), .10 * np.clip(f2, 0, 1)); c *= np.clip(ao, .1, 1)[..., None] ** .8
    out('Shoes', np.where(m[..., None], c, fill(c, m))); out('Shoes_n', height_normal(N, g * .3 + f2 * .3, m, .3))

# ================= 目（正面から見た図。中心が黒目） =================
if 'eye' in want:
    S = 512; yy, xx = np.mgrid[0:S, 0:S].astype(np.float32); xx, yy = (xx - S / 2) / (S / 2) * 12.4, (yy - S / 2) / (S / 2) * 12.4; r = np.hypot(xx, yy); a = np.arctan2(yy, xx); c = np.empty((S, S, 3), np.float32); c[:] = rgb(208, 199, 191); c = mix(c, rgb(196, 150, 137), .55 * sm(7.5, 12, r))
    fz = sum(np.sin(a * k + p_) * w for k, p_, w in ((23, 1, .4), (37, 2, .3), (61, .4, .3), (97, 3, .25))); vein = np.clip(1 - np.abs(np.sin(a * 9 + 2.2 * np.sin(r * 1.1) + .5 * np.sin(r * 3.1))) * 16, 0, 1); c = mix(c, rgb(190, 90, 80), .28 * vein * sm(7.4, 10.5, r))
    iris = mix(np.broadcast_to(rgb(74, 46, 30), c.shape), rgb(116, 76, 46), np.clip(.45 + .5 * fz, 0, 1) * sm(5.4, 2.6, r)); iris = mix(iris, rgb(22, 14, 12), sm(4.7, 5.9, r)); c = mix(c, iris, sm(6.15, 5.6, r)); c = mix(c, rgb(6, 5, 5), sm(2.35, 1.95, r)); c = c * (1 - .38 * sm(-1, -6, yy)[..., None]); c = mix(c, rgb(255, 255, 255), .85 * np.exp(-(((xx + 1.9) / .75) ** 2 + ((yy + 2.2) / .95) ** 2)))
    out('Eye', c)
