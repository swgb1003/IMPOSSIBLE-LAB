# 確かめ用の絵：blender.exe -b out/room.blend -P view.py -- 名前 枚数の倍率 …
import bpy, sys, math
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
VIEWS = {   # 目の位置, 見る所, 縦の画角（Unity と同じ数え方）
    'overview': ((4.6, -5.7, 3.1), (0, 0, 1.5), 62), 'stand': ((0, -3.3, 1.6), (0, 0, 1.75), 72), 'concept': ((-3.4, -6.6, 1.6), (.9, 1.6, 2.25), 62),
    'left': ((-1.2, -1.9, 1.6), (-8.5, .4, 1.35), 60), 'right': ((-2.8, -4.4, 1.6), (4.8, 4.6, 2.3), 62), 'table': ((1.5, -3.1, 1.45), (.1, -.7, .75), 50),
    'arm': ((.2, -2.9, 1.5), (-1.9, .5, 1.2), 46), 'up': ((-1.0, -4.2, 1.6), (.2, .4, 5.0), 66),
    'gate': ((3.4, -1.2, 1.6), (8.0, 0, 1.9), 60), 'gate_open': ((3.4, -1.2, 1.6), (8.0, 0, 1.9), 60), 'sign': ((0, -3.3, 1.6), (-3.1, 6.9, 3.2), 36),
}
sys.path.insert(0, 'D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo')
from conf import W, RAIN
from kit import EXPOSURE
if RAIN:
    VIEWS = {   # 雨と風の実験場（start：移ったときの目の位置）
        'start': ((0, -4.5, 1.6), (0, 0, 1.55), 72), 'left': ((0, -4.5, 1.6), (-7, .6, 1.5), 66), 'right': ((0, -4.5, 1.6), (6.5, 1.2, 1.5), 66), 'back': ((0, -4.5, 1.6), (0, -12, 1.8), 72),
        'overview': ((7.4, -10.4, 3.4), (-1.5, 2.5, 1.4), 60), 'fan': ((-1.6, -2.4, 1.6), (-6.4, .2, 1.4), 52), 'up': ((0, -4.5, 1.6), (0, .6, 4.6), 70), 'tunnel': ((.6, 7.4, 1.6), (0, 19, 1.9), 64),
        'low': ((-2.6, -6.4, .7), (1.2, 4, 1.1), 58), 'control': ((-3.2, -2.2, 1.6), (-8.6, -4.2, 1.5), 60), 'gear': ((2.2, -3.4, 1.6), (7.4, 3.2, 1.4), 56),
    }
s = bpy.context.scene
s.view_settings.exposure = EXPOSURE
pct = int(a[1]) if len(a) > 1 else 50
spp = int(a[2]) if len(a) > 2 else 48
s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = 1600, 900, pct
s.cycles.samples = spp
for name in a[0].split(','):
    eye, look, fov = VIEWS[name]
    c = bpy.data.cameras.new(name); c.sensor_fit = 'VERTICAL'; c.angle = math.radians(fov); c.clip_start = .02
    o = bpy.data.objects.new(name, c); s.collection.objects.link(o)
    o.location = eye; o.rotation_euler = (Vector(eye) - Vector(look)).to_track_quat('Z', 'Y').to_euler()
    s.camera = o
    for q in bpy.data.objects:              # 扉を開いたところ
        if q.name == 'LM_door' or q.name.endswith(('.DL', '.DR')):
            q.hide_render = name == 'gate_open'
    s.render.filepath = W + f"v_{name}.png"
    bpy.ops.render.render(write_still=True)
    print('@@view', name)
