# EXR を numpy に写す（images.py が使う）：blender.exe -b --factory-startup -P dump.py -- 名前…
import bpy, sys, os
import numpy as np
sys.path.insert(0, 'D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo')
from conf import W
for n in sys.argv[sys.argv.index('--') + 1:]:
    im = bpy.data.images.load(W + n + '.exr'); w, h = im.size
    a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a)
    np.save(W + n + '.npy', a.reshape(h, w, 4)[..., :4 if n == 'pano' else 3])            # 下の行から
    print('@@', n, w, h, a.reshape(h, w, 4)[..., :3].mean((0, 1)))
