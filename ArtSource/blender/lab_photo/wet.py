# 実験場の床の濡れ具合（0＝乾いている、.5 前後＝湿っている、1＝水がたまっている）：python wet.py（LAB=rain。numpy と pillow）→ out_rain/wet.png
#   範囲は床の光の画像と同じ（conf.py の FLOOR）。Unity では LM_floor の A に入れる
import os
os.environ['LAB'] = 'rain'
import numpy as np
from PIL import Image
from conf import W, FLOOR
w, h = 1024, 2048
x = FLOOR[0] + (np.arange(w) + .5) / w * FLOOR[2]; y = FLOOR[1] + (np.arange(h) + .5) / h * FLOOR[3]
X, Y = np.meshgrid(x, y)
r = np.random.default_rng(21)


def noise(size, oct=4, seed=0):
    """大きさ size（m）のむら（平均 0・標準偏差 1）。"""
    g, a, s = np.random.default_rng(seed), 0, 1.0
    for _ in range(oct):
        nx, ny = int(FLOOR[2] / size) + 4, int(FLOOR[3] / size) + 4
        t = Image.fromarray(g.standard_normal((ny, nx)).astype(np.float32)).resize((int(w * nx / (nx - 3)), int(h * ny / (ny - 3))), Image.BICUBIC)
        a = a + np.asarray(t)[:h, :w] * s
        size /= 2.1; s *= .55
    return (a - a.mean()) / a.std()


step = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1))
box = lambda x0, y0, x1, y1, s: step(-s, s, np.minimum(np.minimum(X - x0, x1 - X), np.minimum(Y - y0, y1 - Y)))
zone = box(-3.7, -3.7, 3.7, 3.7, .7)                        # 散水の下
flow = box(-2.6, 2.5, 2.6, 18.0, 1.0) * .62                # トンネルへ流れた跡
outside = step(17.6, 20.5, Y) * .72                       # 外の舗装は雨上がり
spread = np.exp(-((X / 5.6) ** 2 + ((Y - .3) / 5.2) ** 2) ** 2) * .55
base = np.maximum.reduce([zone * .95, flow, outside, spread])
n = noise(2.4, 5, 3); m = noise(.8, 4, 8)
damp = step(.02, .75, base + .16 * n + .07 * m - .12) * .60                 # 湿り
pool = step(.98, 1.30, base * 1.02 + .27 * n + .06 * m) * step(.25, .6, base)   # 水たまり
wet = np.clip(np.maximum(damp, pool), 0, 1)
for sx in (-1, 1):                                          # 排水の溝のふちは引いている
    wet *= 1 - .5 * np.exp(-((np.abs(X - sx * 3.85) / .28) ** 2)) * (np.abs(Y) < 3.9)
Image.fromarray((wet[::-1] * 255 + .5).astype(np.uint8)).save(W + 'wet.png')
print('濡れている割合', round(float((wet > .3).mean()), 3), '水たまり', round(float((wet > .85).mean()), 3), '試験区画の水たまり', round(float((wet > .85)[(np.abs(X) < 3.5) & (np.abs(Y) < 3.5)].mean()), 3))
