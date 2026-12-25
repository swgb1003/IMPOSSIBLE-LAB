# 実験場の画面の中身：python textures_rain.py（numpy と pillow）→ out/tex/screens_rain.png（4096×2048。下の段から 4 枚ずつ 2 段、その上に小さな画面 8 枚）
import json, math, re
import numpy as np
from conf import HERE, ROOT
src = open(HERE + 'textures.py', encoding='utf-8').read()
exec(src[:src.index("tex('floor'")])                                         # 道具（wire・fit・model・frame・spec）だけを使う
exec(src[src.index("W, H = 4096, 2048"):src.index("def dims(key)")])
tiles = []
p, d = frame('試験区画  平面図', '上から')
k = 52; cx, cy = 330, 282                                                   # 1 m = 52 画素
P = lambda x, y: (cx + x * k, cy - y * k)
R_ = lambda x0, y0, x1, y1: [P(x0, y1), P(x1, y0)]
d.rectangle(R_(-3.42, -3.42, 3.42, 3.42), outline=ORG, width=2)
d.rectangle(R_(-3.17, -3.17, 3.17, 3.17), outline=LINE, width=2)
for y in (-2.4, -1.2, 0, 1.2, 2.4):
    d.line([P(-3, y), P(3, y)], fill=LINE, width=2)
    for x in [a + b for a in (-2, 0, 2) for b in (-.75, -.25, .25, .75)]:
        q = P(x, y); d.ellipse([q[0] - 4, q[1] - 4, q[0] + 4, q[1] + 4], outline=TXT, width=2)
for r in (.75, 1.5):
    q = P(0, 0); d.ellipse([q[0] - r * k, q[1] - r * k, q[0] + r * k, q[1] + r * k], outline=(60, 130, 170), width=1)
for y in (-1.28, 1.28):
    d.rectangle(R_(-5.9, y - 1.05, -5.2, y + 1.05), outline=TXT, width=2)
    for t in (-.6, 0, .6):
        a, b = P(-5.0, y + t), P(-3.9, y + t); d.line([a, b], fill=ORG, width=2); d.line([b, (b[0] - 10, b[1] - 6)], fill=ORG, width=2); d.line([b, (b[0] - 10, b[1] + 6)], fill=ORG, width=2)
spec(d, 720, 100, [('散水の範囲', '6.0 × 6.0 m'), ('ノズル', '60'), ('ノズルの高さ', '3.57 m'), ('送風機', '2'), ('トンネル 内径', '9.2 m')])
tiles.append(p)
p, d = frame('送風機', 'FAN 01・02')
model(d, wire('lab', 'RAIN_fan', 28, 14, ['_|', 'BELL', 'BLADE', 'HUB', 'GUARD', 'FRAME']), (40, 66, 640, 440), LINE, 1)
spec(d, 720, 90, [('羽根の直径', '1,720 mm'), ('羽根', '7'), ('風の向き', '左 → 右')])
tiles.append(p)
p, d = frame('散水の配管', 'PUMP')
model(d, wire('lab', 'RAIN_pump', 30, 16, ['_|', 'PIPE', 'FLANGE', 'VALVE', 'BASE', 'GAUGE', 'BOX']), (40, 66, 640, 440), LINE, 1)
spec(d, 720, 90, [('配管', '114 mm'), ('立ち上がり', '3,700 mm'), ('弁', '1')])
tiles.append(p)
p, d = frame('高速度カメラ', 'CAM 1')
model(d, wire('lab', 'RAIN_camera', 40, 14), (40, 66, 640, 440), LINE, 1)
spec(d, 720, 90, [('レンズの高さ', '1,438 mm'), ('台数', '2')])
tiles.append(p)
for t in ('left', 'right'):                                                   # 上の段：操作室の大きな画面（2 枚続き）
    tiles.append(None)
big = Image.new('RGB', (2048, 512 * 1), BG); d = ImageDraw.Draw(big)
for x in range(0, 2048, 32):
    d.line([(x, 52), (x, 512)], fill=(10, 24, 38))
for y in range(52, 512, 32):
    d.line([(0, y), (2048, y)], fill=(10, 24, 38))
d.rectangle([0, 0, 2048, 50], fill=(12, 30, 46)); d.text((20, 7), '雨と風の実験場  側面図', font=ft(25, True), fill=TXT); d.line([(0, 51), (2048, 51)], fill=LINE, width=2)
k, ox, oz = 47, 640, 440
P = lambda y, z: (ox + y * k, oz - z * k)
d.line([P(-12, 0), P(26, 0)], fill=LINE, width=2)
d.line([P(-12, 0), P(-12, 7.5), P(8, 7.5)], fill=LINE, width=2)
for y in (-8, -4, 0, 4, 8):
    d.line([P(y, 0), P(y, 7.5)], fill=DIM, width=2)
for i in range(6):
    y = 8.27 + 2 * i
    d.line([P(y, 0), P(y, 6.8)], fill=TXT, width=5)
d.line([P(-3.17, 3.75), P(3.17, 3.75)], fill=LINE, width=3); d.line([P(-3.17, 4.1), P(3.17, 4.1)], fill=LINE, width=2)
for i in range(6):
    d.line([P(-3 + i * 1.2, 3.75), P(-3 + (i + 1) * 1.2 if i % 2 else -3 + i * 1.2 + 1.2, 4.1)], fill=DIM, width=2)
for y in (-2.4, -1.2, 0, 1.2, 2.4):
    a = P(y, 3.57)
    for t in (-.35, 0, .35):
        d.line([a, P(y + t, 2.5)], fill=ORG, width=1)
for a, b, s in ((-3.42, 3.42, '6.8 m'), (8, 18.5, '10.5 m')):
    d.line([P(a, -.45), P(b, -.45)], fill=(120, 160, 184), width=2); d.text((P((a + b) / 2, -.45)[0], P(0, -.62)[1]), s, font=ft(20, True), fill=TXT, anchor='ma')
q = P(0, 0); d.line([P(0, 0), P(0, 1.75)], fill=ORG, width=6)
for i, t in enumerate(tiles):
    if t is not None:
        im.paste(t, (i % 4 * 1024, H - 512 * (1 + i // 4)))
im.paste(big, (2048, H - 1024))
small = [('散水  待機中', LINE), ('送風  待機中', LINE), ('計測  準備完了', TXT), ('風速計', LINE), ('カメラ  待機', LINE), ('研究所  入口', LINE), ('排水', LINE), ('照明', TXT)]
d = ImageDraw.Draw(im)
for i, (s, c) in enumerate(small):
    x, y = i % 4 * 1024, H - 1024 - 256 * (1 + i // 4)
    d.rectangle([x, y, x + 1023, y + 255], fill=(8, 20, 32))
    d.text((x + 512, y + 118), s, font=ft(96, True), fill=c, anchor='mm')
    d.rectangle([x + 60, y + 212, x + 964, y + 222], fill=DIM); d.rectangle([x + 60, y + 212, x + 420, y + 222], fill=c)
im.save(OUT + 'screens_rain.png')
im.resize((1024, 512)).save(OUT + 'screens_rain_small.png')
