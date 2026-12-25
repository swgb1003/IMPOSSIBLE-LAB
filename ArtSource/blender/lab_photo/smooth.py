# 光の画像の島ごとの仕上げ：python smooth.py <mask|finish> 名前…
#   mask：焼いた画像（lm_*.npy）の島の外を、まわりの色でなだらかに埋める → lmf_*.npy（denoise.py に渡す）
#   finish：ざらつきを取った画像（lmd_*.npy）を、同じ島の中だけでなじませ、島のふちを外へ 12 画素のばす。
#          そのあと、なめらかにつながる面が別の島に分かれている境目で、両側の明るさをそろえる（発明台の丸いふちがぎざぎざに見えないように）
import sys, numpy as np
from PIL import Image, ImageDraw
from conf import W
enc = lambda L: np.sqrt(np.maximum(L, 0) / (1 + np.maximum(L, 0)))
dec = lambda x: x * x / np.maximum(1e-3, 1 - x * x)


def ids(name, n):
    """画素ごとの島の番号（1 から。0 は島の外）。下の行から。中心が三角形に入る画素に限る（ふちの半端な画素は入れない）。"""
    z = np.load(W + f'uv_{name}.npz')
    im = Image.new('I', (n, n), 0); d = ImageDraw.Draw(im)
    p = z['uv'] * n - .5
    for t, i in zip(p.reshape(-1, 6).tolist(), z['isl'].tolist()):
        d.polygon(t, fill=i + 1)
    return np.asarray(im)


def shift(a, dy, dx):
    """端を 0 で埋めてずらす。"""
    o = np.zeros_like(a); h, w = a.shape[:2]
    o[max(0, -dy):h - max(0, dy), max(0, -dx):w - max(0, dx)] = a[max(0, dy):h - max(0, -dy), max(0, dx):w - max(0, -dx)]
    return o


def unbury(a, I, steps=4):
    """小さな部品（戸棚の札など）の下に埋まって光が 0 の画素を、同じ島のすぐ外の明るさで埋める（部品のまわりに黒くにじむのを防ぐ）。
    暗いすき間は、すぐ外も暗いので暗いまま。部品のふちにかかって半分だけ暗い画素も、外側の 6 割に届かなければ埋め直す。"""
    g = a.mean(2); bad = (I > 0) & (g <= 1e-6)
    near = np.zeros_like(bad)
    for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
        near |= shift(bad, dy, dx) & (shift(I, dy, dx) == I)
    s, w = np.zeros_like(g), np.zeros_like(g)
    for dy in range(-3, 4):
        for dx in range(-3, 4):
            k = (shift(I, dy, dx) == I) & (I > 0) & ~shift(bad | near, dy, dx); s += shift(g, dy, dx) * k; w += k
    bad |= near & ~bad & (w > 0) & (g < .6 * s / np.maximum(1, w))
    n0 = int(bad.sum())
    for _ in range(steps):
        s, w = np.zeros_like(a), np.zeros_like(g)
        for dy in range(-2, 3):
            for dx in range(-2, 3):
                k = (shift(I, dy, dx) == I) & bad & ~shift(bad, dy, dx) & (shift(I, dy, dx) > 0)
                s += shift(a, dy, dx) * k[..., None]; w += k
        new = w > 0
        a[new] = s[new] / w[new][:, None]; bad &= ~new
    print('埋まった画素', n0, '残り', int(bad.sum()), flush=True)


def stitch(x, name, m, steps=60):
    """島の境目の両側で明るさが同じになるように、境目のまわりの画素だけを少し動かす（最小二乗。共役勾配法）。
    x：詰めた値（この後 Unity が線形補間するのと同じ値で合わせる）。m：島の中の画素。"""
    n = x.shape[0]; s = np.load(W + f'uv_{name}.npz')['seam'] * n - .5
    L = np.linalg.norm(s[:, :, 1] - s[:, :, 0], axis=2).max(1)
    k = np.clip(np.ceil(L * 1.5).astype(int) + 1, 2, 400)
    e = np.repeat(np.arange(len(s)), k)
    t = (np.arange(len(e)) - np.repeat(np.cumsum(k) - k, k)) / np.repeat(k - 1, k)
    P = s[e, :, 0] + (s[e, :, 1] - s[e, :, 0]) * t[:, None, None].astype(np.float32)          # [点][両側][xy]
    P0 = np.floor(P).astype(np.int64); fr = P - P0
    ix, wt = [], []
    for side, sg in ((0, 1), (1, -1)):
        for dx in (0, 1):
            for dy in (0, 1):
                px, py = np.clip(P0[:, side, 0] + dx, 0, n - 1), np.clip(P0[:, side, 1] + dy, 0, n - 1)
                ix.append(py * n + px)
                wt.append(sg * (fr[:, side, 0] if dx else 1 - fr[:, side, 0]) * (fr[:, side, 1] if dy else 1 - fr[:, side, 1]))
    ix, wt = np.stack(ix, 1), np.stack(wt, 1).astype(np.float64)
    ids_, inv = np.unique(ix, return_inverse=True); inv = inv.reshape(ix.shape); N = len(ids_)
    keep = np.where(m.reshape(-1)[ids_], .06, .004)            # 島の中の画素は元の値に近く、島の外（ふちの半端な画素）は自由に
    v = x.reshape(-1, 3)
    for c in range(3):
        x0 = v[ids_, c].astype(np.float64)
        A = lambda q: np.bincount(inv.reshape(-1), (wt * (wt * q[inv]).sum(1)[:, None]).reshape(-1), N) + keep * q
        D = np.bincount(inv.reshape(-1), (wt * wt).reshape(-1), N) + keep
        q = x0.copy(); r = keep * x0 - A(q); z = r / D; d = z.copy(); rz = r @ z
        gap0 = np.abs((wt * q[inv]).sum(1))
        for _ in range(steps):
            Ad = A(d); al = rz / (d @ Ad); q += al * d; r -= al * Ad; z = r / D; new = r @ z; d = z + new / rz * d; rz = new
        gap1 = np.abs((wt * q[inv]).sum(1))
        v[ids_, c] = np.clip(q, 0, .998)
        if c == 1:
            print('stitch', name, len(s), '辺', len(e), '点', '境目の差（詰めた値。1/255 = .004）平均', round(gap0.mean(), 4), '→', round(gap1.mean(), 4), '上位 1%', round(np.percentile(gap0, 99), 3), '→', round(np.percentile(gap1, 99), 3), flush=True)
    return x


mode = sys.argv[1]
for name in sys.argv[2:]:
    if mode == 'mask':
        a = np.load(W + f'lm_{name}.npy'); n = a.shape[0]
        I = ids(name, n)
        if name == 'room':
            unbury(a, I)
        m = (I > 0)[..., None].astype(np.float32)
        pyr = [(a * m, m)]
        while pyr[-1][0].shape[0] > 4:
            q, k = pyr[-1]; h = q.shape[0] // 2
            pyr.append((q.reshape(h, 2, h, 2, 3).mean((1, 3)), k.reshape(h, 2, h, 2, 1).mean((1, 3))))
        f = pyr[-1][0] / np.maximum(1e-6, pyr[-1][1])
        for q, k in pyr[-2::-1]:
            up = f.repeat(2, 0).repeat(2, 1)
            c = np.clip(k * 1.0, 0, 1)
            f = np.where(k > 0, q / np.maximum(1e-6, k) * c + up * (1 - c), up)
        np.save(W + f'lmf_{name}.npy', f.astype(np.float32))
        print('mask', name, '島の画素', round(float(m.mean()), 3), flush=True)
        continue
    x = enc(np.load(W + f'lmd_{name}.npy')).astype(np.float32); n = x.shape[0]
    I = ids(name, n)
    for step, sig in ((1, .10), (2, .06), (3, .045)):
        # 目安の値：同じ島の 3×3 の平均（ざらつきに引きずられないように）
        g, w = np.zeros_like(x), np.zeros((n, n), np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                same = (shift(I, dy, dx) == I) & (I > 0)
                g += shift(x, dy, dx) * same[..., None]; w += same
        g = g / np.maximum(1, w)[..., None]
        gl = g.mean(2)
        s, w = np.zeros_like(x), np.full((n, n), 1e-6, np.float32)
        for dy in range(-2, 3):
            for dx in range(-2, 3):
                same = (shift(I, dy * step, dx * step) == I) & (I > 0)
                k = same * np.exp(-(dy * dy + dx * dx) / 4 - ((shift(gl, dy * step, dx * step) - gl) / sig) ** 2).astype(np.float32)
                s += shift(x, dy * step, dx * step) * k[..., None]; w += k
        x = np.where((I > 0)[..., None], s / w[..., None], x)
    m = I > 0
    x = x * m[..., None]
    for _ in range(12):                         # 島のふちを外へのばす
        s, w = np.zeros_like(x), np.zeros((n, n), np.float32)
        for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            k = shift(m, dy, dx); s += shift(x, dy, dx) * k[..., None]; w += k
        new = ~m & (w > 0)
        x[new] = s[new] / w[new][:, None]; m = m | new
    x = stitch(x, name, I > 0)
    np.save(W + f'lms_{name}.npy', dec(x).astype(np.float32))
    print('finish', name, flush=True)
