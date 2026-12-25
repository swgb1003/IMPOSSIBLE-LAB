# 部品の表面の質感（2026-12-24）：成形樹脂・粉体塗装・ヘアライン・梨地アルミ・ゴム・ナイロンの布・発泡材・基板・太陽電池・木・土・透明ビニール・段ボール
# 1 枚にまとめる：RG＝面の傾き（法線 xy）、B＝色の濃淡（.5＝そのまま、0〜1 → 0〜2 倍）、A＝つや（.5＝そのまま、±1）
# 実寸で貼る（1 枚＝TILE m。PartLit.shader が部品の実寸から位置を決める）。すべてつなぎ目なし
# 実行：python ArtSource/textures/part_surfaces.py（numpy と pillow。木だけ Poly Haven の oak_veneer_01（CC0）を使う）
import os
import numpy as np
from PIL import Image
ROOT = "D:/IMPOSSIBLE_LAB/"
OUT = ROOT + "Assets/_ImpossibleLab/Art/Textures/Parts/"
os.makedirs(OUT, exist_ok=True)
N, TILE = 512, .16            # 0.31 mm / 画素
MM = N / (TILE * 1000)        # 1 mm の画素数


def noise(lo, hi, seed, ax=1.0, ay=1.0):
    """波の長さ lo〜hi（mm）のむら（平均 0・標準偏差 1、つなぎ目なし）。ax・ay を小さくすると横・縦に長く伸びる。"""
    r = np.random.default_rng(seed)
    f = np.fft.fft2(r.standard_normal((N, N)))
    ky, kx = np.meshgrid(np.fft.fftfreq(N), np.fft.fftfreq(N), indexing='ij')
    k = np.hypot(kx / ax, ky / ay) * MM                                # 1 mm あたりの波の数
    a, b = 1 / hi, 1 / lo
    w = np.where(k > 0, np.exp(-np.maximum(0, np.log(np.maximum(k, 1e-9) / b)) ** 2 * 6) * np.exp(-np.maximum(0, np.log(a / np.maximum(k, 1e-9))) ** 2 * 6), 0) / np.maximum(k, a) ** .5
    q = np.real(np.fft.ifft2(f * w))
    return (q - q.mean()) / q.std()


def scratches(count, seed, length=(6, 40), depth=1.0, angle=None, spread=.5):
    """細い擦り傷（つなぎ目なし）。"""
    r = np.random.default_rng(seed); a = np.zeros((N, N), np.float32)
    for _ in range(count):
        L = r.uniform(*length) * MM; t = r.uniform(0, np.pi) if angle is None else angle + r.normal(0, spread)
        n = int(L * 1.5); s = np.linspace(-.5, .5, n); c = r.uniform(-.15, .15)
        x = r.uniform(0, N) + s * L * np.cos(t) - c * L * s * s * np.sin(t); y = r.uniform(0, N) + s * L * np.sin(t) + c * L * s * s * np.cos(t)
        w = r.uniform(.25, 1) * depth * np.sin((s + .5) * np.pi)
        np.maximum.at(a, (y.astype(int) % N, x.astype(int) % N), w)
    return a


def blur(a, s):
    f = np.fft.fft2(a); ky, kx = np.meshgrid(np.fft.fftfreq(N), np.fft.fftfreq(N), indexing='ij')
    return np.real(np.fft.ifft2(f * np.exp(-2 * (np.pi * s) ** 2 * (kx ** 2 + ky ** 2))))


def save(name, h, col, gloss, slope=1.0):
    """h：高さ（画素の単位）、col：色の倍率（1 が基準）、gloss：つやの足し引き。"""
    nx = -(np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2 * slope; ny = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2 * slope      # 行は上から。Unity の V は下から
    k = np.sqrt(nx * nx + ny * ny + 1)
    a = np.stack([nx / k * .5 + .5, ny / k * .5 + .5, np.broadcast_to(col, h.shape) * .5, np.broadcast_to(gloss, h.shape) * .5 + .5], -1)
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA').save(OUT + f'Surf_{name}.png')
    print(name, '傾きの幅', round(float(np.hypot(nx, ny).std()), 3), '色', round(float(np.std(col)), 3), 'つや', round(float(np.mean(gloss)), 3), round(float(np.std(gloss)), 3))


smudge = lambda s: np.clip(noise(14, 60, s) * .6 + noise(5, 20, s + 1) * .4, -2.2, 2.2)            # 手の跡・拭き跡（つやのむら）
wipe = lambda s: noise(1.2, 9, s, ax=.18) * .5                                                       # 拭いた筋
scr = blur(scratches(70, 5), .5) * 2

# 成形樹脂（白い筐体）：ゆるい梨地、手の跡、かすかな擦り傷
save('molded', noise(.7, 1.3, 1) * .028 + noise(8, 30, 2) * .03 - scr * .10, 1 + .012 * noise(20, 90, 3) - .03 * scr, .035 * smudge(11) - .08 * scr + .02 * wipe(12))
# 粉体塗装（暗い金属）：ゆず肌
save('powder', noise(1.6, 3.6, 21) * .055 + noise(.8, 1.4, 22) * .02, 1 + .035 * noise(2.0, 4.5, 21) + .02 * noise(20, 80, 23), .03 * smudge(24) - .02 * noise(2, 4, 25) - .12 * scr)
# ヘアライン（磨いた金属・鋼）
hair = noise(.7, 1.6, 31, ax=.035) * .55 + noise(1.4, 4, 32, ax=.05) * .45
save('brushed', hair * .05 - scr * .08, 1 + .022 * hair + .008 * noise(20, 80, 33), .028 * hair + .022 * smudge(34) - .08 * scr)
# 梨地のアルミ（アルマイト）・銅・真鍮
save('blasted', noise(.7, 1.3, 41) * .045 + noise(8, 30, 42) * .02, 1 + .02 * noise(.8, 1.5, 41) + .018 * noise(25, 90, 43), .022 * smudge(44) + .02 * noise(1, 3, 45) - .08 * scr)
# ゴム：細かなしぼと、うっすら白い粉
save('rubber', noise(.8, 1.7, 51) * .07, 1 + .06 * noise(8, 40, 52) + .03 * noise(1, 2.2, 51), .05 * smudge(53) - .02)

# ナイロンの布（リップストップ）：たて糸とよこ糸、5 mm ごとの太い糸、ゆるいしわ
y, x = np.mgrid[0:N, 0:N].astype(float)
P = N / 128                                                                    # 1.25 mm で 1 組
wx, wy = np.sin(2 * np.pi * x / P), np.sin(2 * np.pi * y / P)
chk = np.sign(np.sin(np.pi * x / P) * np.sin(np.pi * y / P))
weave = np.where(chk > 0, np.abs(np.cos(np.pi * x / P)), np.abs(np.cos(np.pi * y / P)))
G = N / 32
rip = np.maximum(np.exp(-((x % G - G / 2) / 1.0) ** 2), np.exp(-((y % G - G / 2) / 1.0) ** 2))
save('nylon', weave * .08 + rip * .28 + noise(14, 60, 61) * .6, 1 + .05 * (weave - .6) + .10 * rip + .02 * noise(10, 50, 62), .03 * noise(10, 60, 63) - .05 * rip)
# 発泡材：気泡
c = noise(1.2, 3.2, 71); cell = np.clip(np.abs(c), 0, 1.2)
save('foam', cell * .5, .90 + .13 * cell + .02 * noise(10, 60, 72), -.02 + 0 * c)

# 基板：配線・ビア・部品の置き場（色の濃淡だけ。金メッキは明るい所で表す）
r = np.random.default_rng(8); tr, pad = np.zeros((N, N)), np.zeros((N, N))
for _ in range(120):
    q = r.integers(0, 64, 2) * 8 + 4; w = int(r.choice([1, 1, 2]))
    for _ in range(int(r.integers(2, 5))):
        d = [(8, 0), (0, 8), (8, 8), (8, -8), (-8, 0), (0, -8)][int(r.integers(0, 6))]; L = int(r.integers(2, 11))
        for k in range(L * 8):
            i, j = int(q[0] + d[0] * k / 8) % N, int(q[1] + d[1] * k / 8) % N
            tr[np.ix_([(i + t) % N for t in range(-w, w + 1)], [(j + t) % N for t in range(-w, w + 1)])] = 1
        q = q + np.array(d) * L
    i, j = int(q[0]) % N, int(q[1]) % N
    for a in range(-5, 6):
        for b in range(-5, 6):
            if a * a + b * b <= 22:
                pad[(i + a) % N, (j + b) % N] = 0 if a * a + b * b < 4 else 1
for _ in range(26):                                                            # 半田付けの列
    i, j = r.integers(0, 60, 2) * 8 + 8
    for k in range(int(r.integers(4, 9))):
        pad[np.ix_([(i + t) % N for t in range(9)], [(j + k * 8 + t) % N for t in range(5)])] = 1
save('pcb', blur(tr, .7) * .5 + blur(pad, .6) * .8, 1 + .34 * blur(tr, .5) + .95 * blur(pad, .4), .12 * pad + .03 * noise(10, 50, 82))
# 太陽電池：細い電極と太い電極、結晶のむら
bus = np.exp(-((x % (N / 4) - N / 8) / 2.2) ** 2); fin = np.exp(-((y % (N / 64) - 4) / .8) ** 2)
save('solar', bus * .5, 1 + .9 * bus + .28 * fin + .035 * noise(8, 40, 92), .03 * noise(20, 60, 93) - .10 * bus)
# 土・葉
save('soil', noise(1.2, 9, 101) * .9, 1 + .22 * noise(1.2, 6, 102), 0 * c)
save('leaf', noise(3, 12, 111) * .5, 1 + .08 * noise(5, 30, 112), .06 * noise(4, 20, 113))
# 透明ビニール（傘・カバー）：折りじわと、ゆるい波
fold = np.abs(noise(24, 90, 121)); crease = blur(scratches(16, 122, (30, 130), 1, .4, .9), 1.2) * 4
save('vinyl', noise(9, 40, 123) * .45 + np.minimum(fold, .5) * 1.2 + crease * .8, 1 + .02 * noise(10, 60, 124) + .05 * crease, .03 * noise(10, 50, 125) - .06 * crease)
# 木（Poly Haven oak_veneer_01、CC0）：明るさのむらだけを使う
d = np.asarray(Image.open(ROOT + 'ArtSource/polyhaven/textures/oak_veneer_01/oak_veneer_01_diff_1k.jpg').convert('L').resize((N, N), Image.LANCZOS), np.float32) / 255
d = d / d.mean()
save('wood', (d - 1) * .3, 1 + (d - 1) * 1.3, (d - 1) * .3)
# 段ボール（実験の荷物）：中の波（6 mm おき）がうっすら出た紙と、紙の繊維
flute = np.sin(2 * np.pi * x / (N / 26)); fib = noise(.7, 6, 131, ax=.5)
save('carton', flute * .05 + noise(.7, 1.6, 132) * .05 + noise(20, 80, 133) * .25 - scr * .2, 1 + .022 * flute + .035 * fib + .03 * noise(12, 70, 134) + .03 * scr, .01 * flute - .02 * fib)
