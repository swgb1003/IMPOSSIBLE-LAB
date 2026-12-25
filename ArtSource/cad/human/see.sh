#!/bin/sh
# see.sh 名前 [face body hand]：描いて 1 枚に並べる → out/名前_face.jpg など
cd /d/IMPOSSIBLE_LAB/ArtSource/cad/human; export PYTHONUTF8=1; N=$1; shift; V="${*:-face body hand}"
"/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup -P lowlook.py -- $N $V 2>&1 | grep -E "Error|Traceback|File " | grep -v dynamic | grep -v CUEW
python - $N $V <<'P'
import sys; from PIL import Image
N = sys.argv[1]
for v in sys.argv[2:]:
    fs = {'face': ['f1', 'f2', 'f3', 'f4'], 'body': ['b1', 'b2', 'b3'], 'hand': ['h1', 'h2', 's1', 't1']}[v]; im = [Image.open(f'out/{N}_{f}.png').convert('RGB') for f in fs]; h = min(700, im[0].height); im = [i.resize((int(i.width * h / i.height), h), Image.LANCZOS) for i in im]; s = Image.new('RGB', (sum(i.width for i in im), h)); x = 0
    for i in im: s.paste(i, (x, 0)); x += i.width
    s.save(f'out/{N}_{v}.jpg', quality=90)
P
