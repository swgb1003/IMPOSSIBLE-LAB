# 1 コマずつの JPEG を、スライド用の動画（H.264・30 fps）にする。
# 区切り（00, 01, …：場所やカメラが飛ぶ所）は 0.5 秒で重ねてつなぐ。始まりと終わりは暗転しない（スライドで工程ごとに止めるため）。
# 録画が書いた工程の終わり（<名前>-chapters.json の区切りとコマ）を、動画の中の秒に直して <名前>.chapters.json に書く。
# 工程の終わりが区切りの重なりの中や直前（0.3 秒以内）に入るときは、重なりの 0.3 秒前にずらす（止めるのが少し遅れても、2 つの場面の混ざった絵にならないように）。
#   python encode.py <コマのフォルダ> <出力フォルダ> <名前...> [--chapters-only] [--crf=22]（--chapters-only は動画を作り直さず、止める秒だけ書く）
# 写真のような研究所は細かい模様が多く、crf 19 では 92 MB になる（1 ファイル 100 MB までの GitHub に近い）。LAB は --crf=22 で作る。
import glob, json, os, subprocess, sys
src, out = sys.argv[1], sys.argv[2]
names = [a for a in sys.argv[3:] if not a.startswith('--')]
only_chapters = '--chapters-only' in sys.argv
crf = next((a[6:] for a in sys.argv[3:] if a.startswith('--crf=')), '19')
os.makedirs(out, exist_ok=True)
FPS, XF, GUARD = 30, 0.5, 0.3
for name in names:
    segs = sorted(d for d in glob.glob(os.path.join(src, name, '*')) if os.path.isdir(d))
    durs = [len(glob.glob(os.path.join(d, 'f_*.jpg'))) / FPS for d in segs]
    args = ['ffmpeg', '-y', '-loglevel', 'error']
    for d in segs:
        args += ['-framerate', str(FPS), '-i', os.path.join(d, 'f_%05d.jpg')]
    total = sum(durs) - XF * (len(segs) - 1)
    # どの区切りも 2100×844 にそろえる（サイトの写真は、画面の倍率の端数で 1 px ずれることがある）
    chain = [f'[{i}:v]scale=2100:844,setsar=1[s{i}]' for i in range(len(segs))]
    last = '[s0]'
    offs = [0.0]
    for i in range(1, len(segs)):
        offs.append(offs[-1] + durs[i - 1] - XF)
        chain.append(f'{last}[s{i}]xfade=transition=fade:duration={XF}:offset={offs[i]:.3f}[x{i}]')
        last = f'[x{i}]'
    chain.append(f'{last}format=yuv420p[v]')
    path = os.path.join(out, name + '.mp4')
    args += ['-filter_complex', ';'.join(chain), '-map', '[v]', '-r', str(FPS), '-c:v', 'libx264', '-preset', 'slow', '-crf', crf,
             '-profile:v', 'high', '-movflags', '+faststart', '-an', path]
    if not only_chapters:
        subprocess.run(args, check=True)
    # 工程の終わり（秒）
    seg_ids = [int(os.path.basename(d)) for d in segs]
    marks = json.load(open(os.path.join(src, name + '-chapters.json'), encoding='utf-8'))['marks']
    chapters = []
    for m in marks:
        k = seg_ids.index(m['seg'])
        t = offs[k] + m['frame'] / FPS
        if k < len(segs) - 1:
            t = min(t, offs[k] + durs[k] - XF - GUARD)
        chapters.append({'key': m['key'], 'end': round(t, 3)})
    json.dump({'duration': round(total, 3), 'chapters': chapters}, open(os.path.join(out, name + '.chapters.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print(name, 'segments', len(segs), 'seconds %.2f' % total, '%.1f MB' % (os.path.getsize(path) / 1e6), 'chapters', [(c['key'], c['end']) for c in chapters])
