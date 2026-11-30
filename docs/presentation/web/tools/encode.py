# 1 コマずつの JPEG を、スライド用の動画（H.264・30 fps）にする。
# ループで繰り返すので、始まりは黒から 0.35 秒で明け、終わりは 0.5 秒で黒へ落とす。区切り（0, 1, …）は 0.5 秒で重ねてつなぐ。
#   python encode.py <コマのフォルダ> <出力フォルダ> <名前...>
import glob, os, subprocess, sys
src, out = sys.argv[1], sys.argv[2]
names = sys.argv[3:]
os.makedirs(out, exist_ok=True)
FPS, XF, FIN, FOUT = 30, 0.5, 0.35, 0.5
for name in names:
    segs = sorted(d for d in glob.glob(os.path.join(src, name, '*')) if os.path.isdir(d))
    durs = [len(glob.glob(os.path.join(d, 'f_*.jpg'))) / FPS for d in segs]
    args = ['ffmpeg', '-y', '-loglevel', 'error']
    for d in segs:
        args += ['-framerate', str(FPS), '-i', os.path.join(d, 'f_%05d.jpg')]
    total = sum(durs) - XF * (len(segs) - 1)
    chain, last = [], '[0:v]'
    off = 0.0
    for i in range(1, len(segs)):
        off += durs[i - 1] - XF
        chain.append(f'{last}[{i}:v]xfade=transition=fade:duration={XF}:offset={off:.3f}[x{i}]')
        last = f'[x{i}]'
    chain.append(f'{last}fade=t=in:st=0:d={FIN},fade=t=out:st={total - FOUT:.3f}:d={FOUT},format=yuv420p[v]')
    path = os.path.join(out, name + '.mp4')
    args += ['-filter_complex', ';'.join(chain), '-map', '[v]', '-r', str(FPS), '-c:v', 'libx264', '-preset', 'slow', '-crf', '19',
             '-profile:v', 'high', '-movflags', '+faststart', '-an', path]
    subprocess.run(args, check=True)
    print(name, 'segments', len(segs), 'seconds %.2f' % total, '%.1f MB' % (os.path.getsize(path) / 1e6))
