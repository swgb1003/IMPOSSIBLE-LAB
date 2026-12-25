# 計算した光から Unity に渡す画像を作る：python images.py [light,cube,sky,lut,tex]（numpy と pillow。省くと全部）
#   Assets/_ImpossibleLab/Art/LabPhoto/Textures/ へ書き出す
#   光は x = sqrt(L / (1 + L)) で 8 bit に詰める（シェーダーで L = x² / (1 − x²) に戻す）
import json, math, os, shutil, sys
import numpy as np
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
from conf import ROOT, W, A, RAIN, RES, PANO, TEXDIR
OUT = A + 'Textures/'
os.makedirs(OUT, exist_ok=True)
DO = sys.argv[1].split(',') if len(sys.argv) > 1 else ['light', 'cube', 'tex'] if RAIN else ['light', 'cube', 'sky', 'lut', 'tex']       # 空・色の仕上げ・景色は研究所の画像を使い回す
rng = np.random.default_rng(3)
enc = lambda L: np.sqrt(np.maximum(L, 0) / (1 + np.maximum(L, 0)))


def save8(a, path, dither=True):
    n = rng.random(a.shape[:2] + (1,)) - .5 if dither else 0
    Image.fromarray(np.clip(a * 255 + .5 + n, 0, 255).astype(np.uint8)).save(path)


# ---- 光の画像
for n in [k[3:] for k in RES] if 'light' in DO else ():
    p = W + (f'lmd_{n}.npy' if n == 'floor' else f'lms_{n}.npy')      # 島に分かれたものは smooth.py の仕上げ済み
    if os.path.exists(p):
        a = np.load(p)[::-1]
        rgb = enc(a)
        if n == 'floor' and RAIN:            # A：床の濡れ具合（wet.py）
            rgb = np.dstack([rgb, np.asarray(Image.open(W + 'wet.png').resize(a.shape[1::-1], Image.BICUBIC), np.float32) / 255])
        save8(rgb, OUT + f'LM_{n}.png')
        print('LM', n, '明るさの中央', np.round(np.median(a[a.max(2) > 1e-4], 0), 3), '上位 1%', np.round(np.percentile(a, 99, (0, 1)), 2))
if 'light' in DO and os.path.exists(W + 'table.npy'):
    save8(enc(np.load(W + 'table.npy')[::-1]), OUT + 'TableSide.png')


# ---- 映り込みのキューブマップ（粗さごとにぼかす。GGX）
def face_dirs(n):
    """D3D の並び：+X −X +Y −Y +Z −Z、上の行から。Unity の座標（X 右・Y 上・Z 奥）。"""
    c = (np.arange(n) + .5) / n * 2 - 1
    u, v = np.meshgrid(c, c)
    o = np.ones_like(u)
    f = [(o, -v, -u), (-o, -v, u), (u, o, v), (u, -o, -v), (u, -v, o), (-u, -v, -o)]
    d = np.stack([np.stack(x, -1) for x in f])
    return d / np.linalg.norm(d, axis=-1, keepdims=True)


def sample_eq(im, d):
    """全天球（中央が奥、右が X+、下の行から）を向き d で引く。"""
    h, w = im.shape[:2]
    x = (np.arctan2(d[..., 0], d[..., 2]) / (2 * np.pi) + .5) * w - .5
    y = (np.arcsin(np.clip(d[..., 1], -1, 1)) / np.pi + .5) * h - .5
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = (x - x0)[..., None], (y - y0)[..., None]
    y1 = np.clip(y0 + 1, 0, h - 1); y0 = np.clip(y0, 0, h - 1)
    a, b = im[y0, x0 % w], im[y0, (x0 + 1) % w]
    c, e = im[y1, x0 % w], im[y1, (x0 + 1) % w]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + e * fx) * fy


def halve(a):
    h, w = a.shape[0] // 2, a.shape[1] // 2
    return a[:2 * h, :2 * w].reshape(h, 2, w, 2, a.shape[2]).mean((1, 3))


def prefilter(im, N0, mips, pick, name):
    """全天球の画像から、段ごとに粗さ分ぼかしたキューブマップ（4 列目があれば A）。"""
    pyr, blob = [im], []
    while pyr[-1].shape[0] > 4:
        pyr.append(halve(pyr[-1]))
    for mip in range(mips):
        n = N0 >> mip
        d = face_dirs(n)
        if mip == 0:
            c = pick(pyr[min(len(pyr) - 1, max(0, round(math.log2(im.shape[1] / 4 / n))))], d)
        else:
            # Unity と同じ割り当て：mip = 6 · r(1.7 − 0.7 r) の逆（見た目の粗さ）
            m = min(mip, 6) / 6
            r = 1.7 / 1.4 - math.sqrt(max(0, (1.7 / 1.4) ** 2 - m / .7))
            al = max(1e-3, r * r)
            S = 256 if n <= 64 else 96
            i = np.arange(S)
            u1 = (i + .5) / S
            u2 = np.array([int(f'{k:032b}'[::-1], 2) / 2 ** 32 for k in i])
            ct = np.sqrt((1 - u1) / (1 + (al * al - 1) * u1)); st = np.sqrt(1 - ct * ct)
            hx, hy = st * np.cos(2 * np.pi * u2), st * np.sin(2 * np.pi * u2)
            up = np.where(np.abs(d[..., 1:2]) < .99, [[0, 1, 0]], [[1, 0, 0]])
            tx = np.cross(up, d); tx /= np.linalg.norm(tx, axis=-1, keepdims=True)
            ty = np.cross(d, tx)
            acc, wsum = 0, 0
            for k in range(S):
                hv = tx * hx[k] + ty * hy[k] + d * ct[k]
                l = 2 * ct[k] * hv - d
                nl = np.maximum(0, (l * d).sum(-1, keepdims=True))
                D = al * al / (math.pi * (ct[k] ** 2 * (al * al - 1) + 1) ** 2)
                om = 1 / (S * max(1e-6, D / 4))
                pix = 4 * math.pi / (im.shape[0] * im.shape[1] / 1.5)
                lv = int(np.clip(round(.5 * math.log2(om / pix) + .5), 0, len(pyr) - 1))
                acc = acc + pick(pyr[lv], l) * nl; wsum = wsum + nl
            c = acc / np.maximum(1e-6, wsum)
        e8 = np.clip(enc(c[..., :3]) * 255 + rng.random(c.shape[:-1] + (1,)), 0, 255).astype(np.uint8)
        al8 = np.clip(c[..., 3:4] * 255 + .5, 0, 255).astype(np.uint8) if c.shape[-1] > 3 else np.full(e8.shape[:-1] + (1,), 255, np.uint8)
        blob.append(np.concatenate([e8, al8], -1))
        print(name, mip, n, np.round(c.mean((0, 1, 2)), 3), flush=True)
        if mip in (0, 3):
            Image.fromarray(np.concatenate(list(e8), 1)).save(W + f'{name}{mip}.png')
    # 面ごと・段ごとに並べる（Unity の SetPixelData の順）
    open(OUT + name + '.bytes', 'wb').write(b''.join(blob[m][f].tobytes() for f in range(6) for m in range(mips)))


if 'cube' in DO and os.path.exists(W + 'pano.npy'):
    im = np.load(W + 'pano.npy')
    im[..., 3] = 1 - im[..., 3]                 # A：外の景色が見えている割合（色には外が入っていない）
    # 写すときに除いた発明台の所は、床の穴なので天板の明るさで埋める
    h, w = im.shape[:2]
    az = ((np.arange(w) + .5) / w - .5) * 2 * np.pi; el = ((np.arange(h) + .5) / h - .5) * np.pi
    el, az = np.meshgrid(el, az, indexing='ij')
    t = np.where(el < -.01, PANO[2] / np.maximum(1e-3, np.tan(-el)), 1e3)
    rr = np.hypot(t * np.sin(az), t * np.cos(az) - 1.6)
    if not RAIN:
        im[rr < 1.60] = (.34, .34, .35, 0)
    N0 = 512 if RAIN else 256                   # 濡れた床に部屋がくっきり映るので、実験場は細かく（LabPhotoBuilder.cs の Site.Cube と同じ値）
    prefilter(im, N0, 10 if RAIN else 9, sample_eq, 'EnvCube')
    # 面の向きから来る光のおおよそ（2 次の式）。シェーダーでキューブマップを引く回数を減らす
    n = 4
    at = sum((N0 >> m) ** 2 * 4 for m in range(int(math.log2(N0 // n))))
    raw = np.frombuffer(open(OUT + 'EnvCube.bytes', 'rb').read(), np.uint8).reshape(6, -1)[:, at:at + n * n * 4].reshape(6, n, n, 4) / 255
    L = raw[..., :3] ** 2
    L = L / np.maximum(1 / 255, 1 - L) + raw[..., 3:] * [.30, .45, .55]
    l = (L @ [.3, .6, .1]).ravel()
    x, y, z = face_dirs(n).reshape(-1, 3).T
    A = np.stack([x, y, z, np.ones_like(x), x * y, y * z, z * z, z * x, x * x - y * y], 1)
    c = np.linalg.lstsq(A, l, rcond=None)[0]
    json.dump([round(float(v), 5) for v in c], open(OUT + 'Ambient.json', 'w'))
    print('まわりの明るさ', l.min(), l.max(), '式との差の最大', np.abs(A @ c - l).max())
if 'sky' in DO:
    sky = np.load(W + 'sky_soft.npy') * 1.5 * np.array([.93, .965, .96], np.float32)
    turn = (json.load(open(W + 'sun.json'))['u'] - 100 / 360 - .5) * 2 * math.pi     # 太陽を方位 100 度に合わせる

    def pick(p, d):
        c, s_ = math.cos(turn), math.sin(turn)
        return sample_eq(p, np.stack([d[..., 0] * c + d[..., 2] * s_, d[..., 1], -d[..., 0] * s_ + d[..., 2] * c], -1))
    prefilter(sky, 128, 8, pick, 'SkyCube')

# ---- 色の仕上げの表
if 'lut' in DO and os.path.exists(W + 'lut.png'):
    a = np.asarray(Image.open(W + 'lut.png').convert('RGB'))[::-1]        # 行 = G（下から）、列 = B の段 × R
    cube = a.reshape(32, 32, 32, 3).transpose(1, 0, 2, 3)                 # [B][G][R]
    open(OUT + 'Lut.bytes', 'wb').write(np.concatenate([cube, np.full((32, 32, 32, 1), 255, np.uint8)], -1).tobytes())

    def tone(c):
        t = np.clip((np.log2(np.maximum(c, 0) + 2 ** -10) + 10) / 16, 0, 1) * 31
        i = np.floor(t).astype(int); f = t - i; j = np.minimum(i + 1, 31)
        out = 0
        for q in range(8):
            s = [(q >> k) & 1 for k in range(3)]
            w = np.prod([f[..., k] if s[k] else 1 - f[..., k] for k in range(3)], 0)[..., None]
            ix = [j[..., k] if s[k] else i[..., k] for k in range(3)]
            out = out + w * cube[ix[2], ix[1], ix[0]]
        return out / 255

    # ---- 窓の外の景色：8K の写真を、計算画の景色と同じ色に合わせて切り出す（方位 −95〜+170 度、高さ −25〜+65 度）
    sky = np.load(W + 'sky_soft.npy')                                    # 4096×2048、下の行から
    sun = json.load(open(W + 'sun.json'))['u']
    AZ, P0, P1, E0, E1 = 100 / 360, -95, 170, -25, 65
    big = np.asarray(Image.open(ROOT + 'ArtSource/polyhaven/hdri/meadow_2_tonemapped.jpg').convert('RGB'), np.float32)[::-1] / 255
    bh, bw = big.shape[:2]
    ww, hh = 6144, 2048
    phi = (P0 + (np.arange(ww) + .5) / ww * (P1 - P0)) / 360
    ele = (E0 + (np.arange(hh) + .5) / hh * (E1 - E0)) / 180 + .5

    def cut(im):
        h, w = im.shape[:2]
        x = ((phi - AZ + sun) % 1) * w - .5; y = ele * h - .5
        x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int); fx, fy = (x - x0)[None, :, None], (y - y0)[:, None, None]
        r0, r1 = im[np.clip(y0, 0, h - 1)], im[np.clip(y0 + 1, 0, h - 1)]
        g = lambda r: r[:, x0 % w] * (1 - fx) + r[:, (x0 + 1) % w] * fx
        return (g(r0) * (1 - fy) + g(r1) * fy).astype(np.float32)
    want = tone(cut(sky) * 1.5 * np.array([.93, .965, .96]))
    have = cut(big)
    out = np.empty_like(have)
    for k in range(3):                      # 明るさの分布を合わせる
        q = np.linspace(0, 100, 257)
        out[..., k] = np.interp(have[..., k], np.maximum.accumulate(np.percentile(have[::4, ::4, k], q) + np.arange(257) * 1e-6), np.percentile(want[::4, ::4, k], q))
    save8(out[::-1], OUT + 'Backdrop.png', False)
    save8(np.concatenate([want[::-4, ::4], out[::-4, ::4]]), W + 'backdrop_check.png', False)
    print('backdrop', want.mean((0, 1)), out.mean((0, 1)))
for n in ('floor', 'concrete', 'oak') if 'tex' in DO and not RAIN else ():
    for s in ('BR', 'N'):
        shutil.copyfile(TEXDIR + f'{n}_{s}.png', OUT + f'{n}_{s}.png')
if 'tex' in DO:
    Image.open(TEXDIR + ('screens_rain.png' if RAIN else 'screens.png')).resize((2048, 1024), Image.LANCZOS).save(OUT + 'Screens.png')
