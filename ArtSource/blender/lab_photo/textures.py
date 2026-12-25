# 部屋の画像を作る：床・コンクリート・木（Poly Haven の画像を色合わせ。A に粗さ）、画面の中身（CAD の部品の線画）
# 実行：python ArtSource/blender/lab_photo/textures.py（numpy と pillow）。書き出し先は out/tex/
import json, math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = "D:/IMPOSSIBLE_LAB/"
PH = ROOT + "ArtSource/polyhaven/textures/"
OUT = ROOT + "ArtSource/blender/lab_photo/out/tex/"
os.makedirs(OUT, exist_ok=True)
lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)


def load(p, size=None):
    im = Image.open(p)
    if size:
        im = im.resize((size, size), Image.LANCZOS)
    return np.asarray(im.convert('RGB'), np.float32) / 255


def clouds(n, seed, oct=5, base=2):
    """つなぎ目の無い、ゆるいむら（平均 0・標準偏差 1）。"""
    r = np.random.default_rng(seed)
    a = np.zeros((n, n), np.float32)
    for o in range(oct):
        k = base * 2 ** o
        g = r.standard_normal((k, k)).astype(np.float32)
        g = np.pad(g, 2, mode='wrap')
        im = Image.fromarray(g).resize((int(n * (k + 4) / k),) * 2, Image.BICUBIC)
        c = int(2 * n / k)
        a += np.asarray(im)[c:c + n, c:c + n] / 1.7 ** o
    return (a - a.mean()) / a.std()


def tex(name, src, res, mean, sat, tint, contrast, rough, cloud=0.0, cloud_r=0.0, joint=0, nsize=1024, seed=1):
    """mean は平均の明るさ（線形）、rough は (平均, 幅)。"""
    d = lin(load(f"{PH}{src}/{src}_diff_{res}.jpg"))
    n = d.shape[0]
    y = d.mean(2, keepdims=True)
    d = y + (d - y) * sat
    d = d / d.mean()
    d = np.maximum(.02, d) ** contrast
    c = clouds(n, seed)
    d = d / d.mean() * mean * np.array(tint, np.float32) * np.exp(cloud * c)[..., None]
    r = load(f"{PH}{src}/{src}_rough_{res}.jpg")[..., 0]
    r = (r - r.mean()) / max(1e-3, r.std()) * rough[1] + rough[0] + cloud_r * clouds(n, seed + 9)
    nm = load(f"{PH}{src}/{src}_nor_gl_{res}.jpg")
    if joint:                                   # 目地（画像の端 = 4 m ごと）
        e = np.minimum(np.arange(n), n - 1 - np.arange(n))
        m = np.minimum.outer(e, e)
        k = np.clip((joint - m) / 1.0, 0, 1)
        halo = np.exp(-np.maximum(0, m - joint) / 14.0) * .10
        d = d * (1 - .78 * k - halo)[..., None]
        r = r * (1 - k) + .85 * k + halo
    r = np.clip(r, .04, 1)
    a = np.concatenate([np.clip(srgb(d), 0, 1), r[..., None]], 2)
    Image.fromarray((a * 255 + .5).astype(np.uint8), 'RGBA').save(OUT + f"{name}_BR.png")
    Image.fromarray((np.asarray(Image.fromarray((nm * 255).astype(np.uint8)).resize((nsize, nsize), Image.LANCZOS)))).save(OUT + f"{name}_N.png")
    print(name, n, '明るさ', round(float(d.mean()), 3), '粗さ', round(float(r.mean()), 3), round(float(r.std()), 3))


tex('floor', 'painted_concrete_02', '2k', .165, .10, (.98, .99, 1.0), 1.30, (.23, .05), .07, .045, joint=2, nsize=2048)
tex('concrete', 'concrete_wall_008', '2k', .30, .16, (1.0, 1.0, .995), 1.25, (.72, .06), .05, .02, seed=4, nsize=2048)
tex('oak', 'oak_veneer_01', '1k', .22, .85, (1.0, .92, .84), 1.1, (.50, .05), .04, 0, seed=6)

# ================= 画面の中身 =================
W, H = 4096, 2048
FONT = ROOT + "Assets/_ImpossibleLab/Art/Fonts/NotoSansJP-"
ft = lambda s, b=False: ImageFont.truetype(FONT + ("Bold" if b else "Regular") + ".ttf", s)
BG, LINE, DIM, TXT, ORG = (6, 14, 24), (92, 200, 255), (24, 62, 92), (198, 228, 244), (255, 160, 70)
im = Image.new('RGB', (W, H), (0, 0, 0))


def wire(src, key, az, el, only=None):
    """CAD の形の、折れ目と輪郭の線。"""
    z = np.load(f"{ROOT}ArtSource/cad/{src}/out/{key}/mesh.npz")
    A = []
    a, e = math.radians(az), math.radians(el)
    R = np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a) * math.sin(e), math.cos(a) * math.sin(e), math.cos(e)]])
    view = np.array([-math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)])
    for f in z.files:
        if not f.endswith('|t') or (only and not any(o in f for o in only)):
            continue
        p, t = z[f[:-1] + 'p'], z[f]
        u, inv = np.unique(np.round(p, 2), axis=0, return_inverse=True)
        t = inv.reshape(-1)[t]
        fn = np.cross(u[t[:, 1]] - u[t[:, 0]], u[t[:, 2]] - u[t[:, 0]])
        fn /= np.maximum(1e-9, np.linalg.norm(fn, axis=1))[:, None]
        E = {}
        for i, tri in enumerate(t):
            for q in range(3):
                E.setdefault(tuple(sorted((tri[q], tri[(q + 1) % 3]))), []).append(i)
        for (i, j), fs in E.items():
            if len(fs) == 1 or fn[fs[0]] @ fn[fs[1]] < .86 or (fn[fs[0]] @ view) * (fn[fs[1]] @ view) < 0:
                A.append((R @ u[i], R @ u[j], max(fn[k] @ view for k in fs) > 0))
    return A


def fit(segs, x, y, w, h):
    q = np.array([s for a in segs for s in a[:2]])
    lo, hi = q.min(0), q.max(0)
    k = min(w / (hi - lo)[0], h / (hi - lo)[1])
    c = (lo + hi) / 2
    return lambda p: (x + w / 2 + (p[0] - c[0]) * k, y + h / 2 - (p[1] - c[1]) * k)


def model(d, segs, box, col=LINE, wd=2):
    f = fit(segs, *box)
    for a, b, front in sorted(segs, key=lambda s: s[2]):
        d.line([f(a), f(b)], fill=col if front else tuple(int(c * .30) for c in col), width=wd if front else 1)


def frame(title, code):
    p = Image.new('RGB', (1024, 512), BG)
    d = ImageDraw.Draw(p)
    for x in range(0, 1024, 32):
        d.line([(x, 52), (x, 512)], fill=(10, 24, 38))
    for y in range(52, 512, 32):
        d.line([(0, y), (1024, y)], fill=(10, 24, 38))
    d.rectangle([0, 0, 1024, 50], fill=(12, 30, 46))
    d.text((20, 7), title, font=ft(25, True), fill=TXT)
    d.text((1004, 12), code, font=ft(19), fill=LINE, anchor='ra')
    d.line([(0, 51), (1024, 51)], fill=LINE, width=2)
    return p, d


def spec(d, x, y, rows):
    for i, (a, b) in enumerate(rows):
        d.text((x, y + i * 38), a, font=ft(19), fill=(120, 160, 184))
        d.text((x + 264, y + i * 38), b, font=ft(20, True), fill=TXT, anchor='ra')
        d.line([(x, y + 30 + i * 38), (x + 264, y + 30 + i * 38)], fill=DIM)


def dims(key):
    return next(k for k in (json.load(open(ROOT + "ArtSource/cad/part_kit/out/kits.json", encoding='utf-8'))['kits'][key]['size'],))


tiles = []
MB = dims('KIT_motor_cylinder-brushless')
p, d = frame('ブラシレスモーター  外形', 'CAD')
m = wire('part_kit', 'KIT_motor_cylinder-brushless', 35, 28)
model(d, m, (40, 80, 600, 400))
spec(d, 720, 90, [('幅', f'{MB[0]} mm'), ('高さ', f'{MB[1]} mm'), ('奥行き', f'{MB[2]} mm'), ('線', f'{len(m)}')])
tiles.append(p)
p, d = frame('ロボットアーム  上腕', 'IL-R6')
m = wire('lab', 'LAB_arm_upper', 60, 18, ['_|', 'RIB', 'HUB', 'CLAMP', 'HOSE'])
model(d, m, (30, 66, 420, 430))
m = wire('lab', 'LAB_arm_fore', 40, 14)
model(d, m, (440, 80, 300, 400), ORG)
spec(d, 746, 90, [('肩 − 肘', '882.5 mm'), ('肘 − 手首', '672 mm')])
tiles.append(p)
p, d = frame('三面図', 'CAD')
for (a, e), bx in zip(((0, 0), (90, 0), (0, 90), (38, 26)), ((40, 80, 420, 190), (40, 300, 420, 190), (520, 80, 220, 190), (520, 290, 460, 210))):
    model(d, wire('part_kit', 'KIT_motor_cylinder-gear', a, e), bx, LINE, 1)
d.line([(500, 52), (500, 512)], fill=DIM); d.line([(0, 284), (1024, 284)], fill=DIM)
tiles.append(p)
p, d = frame('中央装置  発明台の区画', 'LAB')
model(d, wire('lab', 'LAB_table_tech', 24, 20, ['_|', 'PANEL', 'PLATE', 'CONN', 'FIN']), (40, 76, 640, 420), LINE, 1)
spec(d, 720, 90, [('直径', '3,156 mm'), ('天板', '900 mm'), ('区画', '12')])
tiles.append(p)
p, d = frame('実験ゲート  扉', 'GATE 01')
model(d, wire('lab', 'LAB_gate', 0, 0, ['FRAME', 'BOLT', 'GLOW']), (40, 76, 620, 420), LINE, 1)
spec(d, 720, 90, [('開口 幅', '3,000 mm'), ('開口 高さ', '2,750 mm')])
tiles.append(p)
p, d = frame('階段・手すり', 'LAB')
model(d, wire('lab', 'LAB_stair', 14, 10, ['_|', 'TREAD', 'TOPRAIL', 'POST']), (30, 70, 680, 430), LINE, 1)
spec(d, 730, 90, [('段数', '21'), ('高さ', '3,750 mm'), ('踏み面', '280 mm')])
tiles.append(p)
p, d = frame('天井の装置  胴', 'LAB')
model(d, wire('lab', 'LAB_drum_ring', 20, 24, ['_|', 'CONE', 'FLANGE', 'LENS']), (30, 70, 680, 430), LINE, 1)
spec(d, 730, 90, [('直径', '4,020 mm'), ('下面', '3,888 mm')])
tiles.append(p)
p, d = frame('展示台', 'LAB')
model(d, wire('lab', 'LAB_case', 20, 14), (60, 70, 500, 430), LINE, 1)
spec(d, 720, 90, [('直径', '956 mm'), ('高さ', '1,930 mm')])
tiles.append(p)
for i, t in enumerate(tiles):                 # 下の段（v 0〜0.25）に 4 枚、その上に 4 枚
    im.paste(t, (i % 4 * 1024, H - 512 * (1 + i // 4)))
# 小さな画面（v 0.5〜0.625）：機器・アーム・展示台・ゲート
small = [('装置  待機中', LINE), ('アーム  待機', LINE), ('発明品の展示', TXT), ('実験ゲート', LINE)]
d = ImageDraw.Draw(im)
for i, (s, c) in enumerate(small):
    x, y = i * 1024, H - 1024 - 256
    d.rectangle([x, y, x + 1023, y + 255], fill=(8, 20, 32))
    d.text((x + 512, y + 118), s, font=ft(96, True), fill=c, anchor='mm')
    d.rectangle([x + 60, y + 212, x + 964, y + 222], fill=DIM); d.rectangle([x + 60, y + 212, x + 420, y + 222], fill=c)
im.save(OUT + 'screens.png')
im.resize((1024, 512)).save(OUT + 'screens_small.png')
