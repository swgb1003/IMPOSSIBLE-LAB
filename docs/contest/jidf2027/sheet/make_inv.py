# 「その他の発明品」の 2 枚（inv_lift.png・inv_conv.png）を、アプリが書き出した 3D（GLB）から作る。
#   python make_inv.py <リフト.glb> <コンベア.glb> [出力フォルダ]
# render/run.mjs で透明の PNG に描き、絵の入っている範囲だけに切り取って、PDF に入れる大きさに縮める。
import json, os, subprocess, sys, tempfile
from pathlib import Path
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = sys.argv[3] if len(sys.argv) > 3 else os.path.join(HERE, '..', 'images')
tmp = tempfile.mkdtemp(prefix='ilab_inv_')
JOBS = [('inv_lift', sys.argv[1], {'az': -32, 'el': 14, 'w': 1200, 'h': 1600, 'shadow': 0.16, 'blur': 30}, 1383),
        ('inv_conv', sys.argv[2], {'az': 40, 'el': 16, 'w': 1800, 'h': 1200, 'shadow': 0.16, 'blur': 30}, 918)]
jobs = [{'glb': Path(g).resolve().as_posix(), 'out': (Path(tmp) / (n + '.png')).as_posix(), 'opts': o} for n, g, o, _ in JOBS]
subprocess.run(['node', os.path.join(HERE, 'render', 'run.mjs'), json.dumps(jobs)], check=True)
for (name, _, _, height), j in zip(JOBS, jobs):
    im = Image.open(j['out']).convert('RGBA')
    im = im.crop(im.split()[3].point(lambda a: 255 if a > 3 else 0).getbbox())
    im = im.resize((round(im.size[0] * height / im.size[1]), height), Image.LANCZOS)
    im.save(os.path.join(OUT, name + '.png'), optimize=True)
    print(name, im.size)
