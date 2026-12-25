# 実験場の消火器（Poly Haven、CC0）の表記を日本語にする。export.py が写した画像を、その場で描き直す
# 使い方：python signs_ja.py（make.sh rain が export.py の後に呼ぶ）
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '../../..'))
D = os.path.join(ROOT, 'Assets/_ImpossibleLab/Art/RainPhoto/Textures/Props/ph_korean_fire_extinguisher_01_')
FONTS = os.path.join(ROOT, 'Assets/_ImpossibleLab/Art/Fonts')
K = 3                                           # 文字は 3 倍で描いて縮める


def ft(size, bold=True):
    return ImageFont.truetype(os.path.join(FONTS, 'NotoSansJP-Bold.ttf' if bold else 'NotoSansJP-Regular.ttf'), int(size * K))


def load(n):
    return Image.open(D + n).convert('RGB')


def save(im, n):
    im.save(D + n, quality=95, subsampling=0)


def noise(w, h, step, seed):
    g = np.random.default_rng(seed).random((h // step + 2, w // step + 2)) * 255
    return np.asarray(Image.fromarray(g.astype(np.uint8)).resize((w, h), 3), np.float32) / 255


def flat(im, box, seed=1):
    """文字の跡を消す：範囲の中の値を中央の値にして、わずかなむらだけ残す。"""
    x0, y0, x1, y1 = box
    a = np.asarray(im, np.float32).copy()
    p = a[y0:y1, x0:x1]
    a[y0:y1, x0:x1] = np.clip(np.median(p.reshape(-1, 3), 0) + (noise(x1 - x0, y1 - y0, 3, seed)[..., None] - .5) * 5, 0, 255)
    return Image.fromarray(a.astype(np.uint8))


# ---- 台と本体 ----
PLATE, LABEL = (14, 14, 332, 118), (193, 598, 434, 690)
im = load('body_base.jpg')
x0, y0, x1, y1 = PLATE; w, h = x1 - x0, y1 - y0
soil = noise(w, h, 9, 3) * .6 + noise(w, h, 2, 4) * .4
q = np.asarray(im, np.float32)[y0:y1, x0:x1].reshape(-1, 3)
bg = np.median(q[q[:, 1] < 70], 0)                                             # 台の赤（白い字を除いた中央の値）
bg = bg * (.86 + .28 * soil[..., None])
m = Image.new('L', (w * K, h * K)); d = ImageDraw.Draw(m)
for y in (10, h - 14):
    d.rectangle([14 * K, y * K, (w - 14) * K, (y + 4) * K], fill=255)
for i, c in enumerate('消火器'):
    d.text(((w / 2 + (i - 1) * 92) * K, (h / 2 - 1) * K), c, font=ft(56), fill=255, anchor='mm')
ink = np.asarray(m.resize((w, h), 1), np.float32) / 255
ink *= np.clip((noise(w, h, 2, 7) * .55 + noise(w, h, 7, 8) * .45 - .26) * 9, 0, 1) * .94      # はげた所
a = np.asarray(im, np.float32).copy()
a[y0:y1, x0:x1] = bg * (1 - ink[..., None]) + np.array([205, 203, 198], np.float32) * ink[..., None]
im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))

x0, y0, x1, y1 = LABEL; w, h = x1 - x0, y1 - y0
L = Image.new('RGB', (w * K, h * K), (224, 223, 217)); d = ImageDraw.Draw(L)
d.rectangle([0, 0, w * K - 1, h * K - 1], outline=(150, 150, 146), width=K)
d.rectangle([80 * K, 5 * K, 161 * K, 44 * K], fill=(28, 52, 118))
d.text((120.5 * K, 18 * K), '消火器', font=ft(19), fill=(240, 240, 236), anchor='mm')
d.text((120.5 * K, 35 * K), '粉末 ABC', font=ft(11), fill=(240, 240, 236), anchor='mm')
for i, s in enumerate(('蓄圧式', '屋内・屋外用', '年に 1 回 点検')):
    d.text((120.5 * K, (53 + i * 13.5) * K), s, font=ft(9.5, False), fill=(40, 40, 44), anchor='mm')
d.rectangle([5 * K, 5 * K, 76 * K, 18 * K], fill=(196, 84, 40)); d.text((40 * K, 11 * K), '使い方', font=ft(10), fill=(244, 242, 236), anchor='mm')
for i, s in enumerate(('1 安全栓を抜く', '2 ホースを向ける', '3 レバーを握る')):
    d.text((8 * K, (30 + i * 20) * K), s, font=ft(8.6), fill=(40, 40, 44), anchor='lm')
d.rectangle([165 * K, 5 * K, (w - 5) * K, 18 * K], fill=(196, 84, 40)); d.text(((160 + w) / 2 * K, 11 * K), '使える火災', font=ft(9.5), fill=(244, 242, 236), anchor='mm')
for i, (s, c) in enumerate((('木', (52, 62, 68)), ('油', (196, 150, 24)), ('電', (30, 88, 160)))):
    cx, cy = (178 + i * 23.5) * K, 34 * K
    d.ellipse([cx - 10 * K, cy - 10 * K, cx + 10 * K, cy + 10 * K], fill=c); d.text((cx, cy), s, font=ft(12), fill=(244, 242, 236), anchor='mm')
for i, s in enumerate(('高温の所に', '置かないこと')):
    d.text((169 * K, (58 + i * 14) * K), s, font=ft(9, False), fill=(40, 40, 44), anchor='lm')
L = np.asarray(L.resize((w, h), 1), np.float32) * (.88 + .16 * noise(w, h, 11, 12)[..., None])
a = np.asarray(im, np.float32).copy(); a[y0:y1, x0:x1] = np.clip(L, 0, 255)
save(Image.fromarray(a.astype(np.uint8)), 'body_base.jpg')
for n in ('body_normal.jpg', 'body_arm.jpg'):
    q = load(n)
    for b in (PLATE, LABEL):
        q = flat(q, b)
    save(q, n)

# ---- 点検票：裏の無地の紙を写して、その上に刷る ----
im = load('paper_base.jpg'); W = im.width / 1024
front, back = (42, 60, 438, 634), (544, 390, 940, 964)
paper = im.crop(back).transpose(Image.FLIP_LEFT_RIGHT); w, h = paper.size
M = Image.new('RGB', (w * K, h * K), (255, 255, 255)); d = ImageDraw.Draw(M)
R, B = (196, 62, 58), (52, 50, 50)
d.rectangle([0, 0, w * K - 1, h * K - 1], outline=R, width=13 * K)
d.rectangle([0, 0, w * K, 66 * K], fill=R); d.text((w / 2 * K, 35 * K), '消火器 点検票', font=ft(38), fill=(238, 236, 230), anchor='mm')
xs, ys = [13, 128, 236, w - 13], [118 + i * 44 for i in range(11)]
for s, x in zip(('点検日', '結果', '点検項目'), ((13 + 128) / 2, 182, (236 + w - 13) / 2)):
    d.text((x * K, 94 * K), s, font=ft(22), fill=B, anchor='mm')
for x in xs[1:3]:
    d.line([x * K, 68 * K, x * K, (h - 13) * K], fill=B, width=2 * K)
for y in ys[:10]:
    d.line([13 * K, y * K, 236 * K, y * K], fill=B, width=2 * K)
d.line([236 * K, 118 * K, (w - 13) * K, 118 * K], fill=B, width=2 * K)
for i, s in enumerate(('4 / 2', '5 / 7', '6 / 4', '7 / 2', '8 / 6', '9 / 3')):
    j = (i * 37 % 7) - 3
    d.text(((70 + j) * K, (ys[i] + 22) * K), s, font=ft(23, False), fill=(44, 48, 78), anchor='mm')
    d.text(((182 - j) * K, (ys[i] + 22) * K), '良', font=ft(25, False), fill=(44, 48, 78), anchor='mm')
for i, s in enumerate(('置き場所', '安全栓', 'レバー', 'ホース', '圧力計', '本体のさび', '表示')):
    d.text((252 * K, (146 + i * 40) * K), '・' + s, font=ft(18), fill=B, anchor='lm')
ink = np.asarray(M.resize((w, h), 1), np.float32) / 255
fade = np.clip((noise(w, h, 3, 21) * .5 + noise(w, h, 13, 22) * .5 - .22) * 8, 0, 1)[..., None] * .92
pap = np.asarray(paper, np.float32).copy()
pap[pap.min(2) < 120] = np.median(pap.reshape(-1, 3), 0)                      # 裏の紙のひもの穴は埋める
out = pap * (1 - (1 - ink) * fade)
a = np.asarray(im, np.float32).copy(); a[front[1]:front[3], front[0]:front[2]] = out
save(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), 'paper_base.jpg')
for n in ('paper_normal.jpg', 'paper_arm.jpg'):
    if os.path.exists(D + n):
        save(flat(load(n), front), n)
print('消火器の表記を日本語にしました')
