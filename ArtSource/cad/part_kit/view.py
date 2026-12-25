# 部品キットの形を、色を付けて 4 方向から描く（確かめる用。2026-12-25）
# blender -b --factory-startup -P view.py -- 出力フォルダ KIT_shoe_box [KIT_…] [body=#rrggbb] [tags=ac]（向きを絞る）
import bpy, json, math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
args = sys.argv[sys.argv.index('--') + 1:]
out, keys = args[0], [a for a in args[1:] if '=' not in a]
opt = dict(a.split('=') for a in args[1:] if '=' in a)
data = json.load(open(os.path.join(HERE, 'out/kits.json'), encoding='utf-8'))
gpu = 'CPU'      # 使える画像処理の装置があれば使う
pf = bpy.context.preferences.addons.get('cycles')
for kind in ('OPTIX', 'CUDA', 'HIP', 'ONEAPI'):
    try:
        pf.preferences.compute_device_type = kind; pf.preferences.get_devices()
        ds = [d for d in pf.preferences.devices if d.type == kind]
        for d in pf.preferences.devices: d.use = d.type == kind
        if ds: gpu = 'GPU'; break
    except (TypeError, AttributeError): pass
lin = lambda h: [(int(h[i:i + 2], 16) / 255) ** 2.2 for i in (1, 3, 5)] + [1]
for key in keys:
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for c in (bpy.data.meshes, bpy.data.materials, bpy.data.worlds, bpy.data.lights, bpy.data.cameras):
        for x in list(c): c.remove(x)
    info = data['kits'][key]; z = np.load(os.path.join(HERE, 'out', key.replace('@', '~'), 'mesh.npz'))
    lo, hi = np.full(3, 1e9), np.full(3, -1e9)
    for name, mk in info['mats'].items():
        p, n, t = (z[f"{name or '_'}|{c}"] for c in 'pnt')
        lo, hi = np.minimum(lo, p.min(0)), np.maximum(hi, p.max(0))
        me = bpy.data.meshes.new(name or 'body'); me.from_pydata(p.tolist(), [], t.tolist())
        me.polygons.foreach_set('use_smooth', [True] * len(t)); me.normals_split_custom_set([tuple(n[i]) for i in t.reshape(-1)])
        mname, hexc = data['mats'][mk]
        m = bpy.data.materials.new(mname); b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')
        b.inputs['Base Color'].default_value = lin(opt.get('body', hexc) if name == '' else opt.get('acc', hexc) if name.startswith('ACC') else hexc)
        b.inputs['Metallic'].default_value = .9 if mk in ('metal', 'steel', 'alu') else 0; b.inputs['Roughness'].default_value = .35 if mk in ('metal', 'steel', 'alu') else .6
        me.materials.append(m); bpy.context.scene.collection.objects.link(bpy.data.objects.new(me.name, me))
    mid, size = Vector(((lo + hi) / 2).tolist()), float(np.linalg.norm(hi - lo))
    sc = bpy.context.scene
    w = bpy.data.worlds.new('w'); sc.world = w; next(x for x in w.node_tree.nodes if x.type == 'BACKGROUND').inputs[0].default_value = (.42, .44, .47, 1)
    fl = bpy.data.meshes.new('f'); s = size * 20; fl.from_pydata([(-s, -s, lo[2]), (s, -s, lo[2]), (s, s, lo[2]), (-s, s, lo[2])], [], [(0, 1, 2, 3)]); sc.collection.objects.link(bpy.data.objects.new('f', fl))
    for at, sz, pw in (((-1.2, -1.4, 1.8), .8, 34), ((1.6, -.5, .8), 1.2, 12), ((.4, 1.6, 1.4), .7, 16)):
        l = bpy.data.lights.new('a', 'AREA'); l.size = sz * size; l.energy = pw * size * size; o = bpy.data.objects.new('a', l); o.location = mid + Vector(at) * size
        o.rotation_euler = (mid - o.location).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)
    c = bpy.data.cameras.new('c'); c.lens = 70; c.clip_end = 1e5; co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co
    sc.render.engine = 'CYCLES'; sc.cycles.device = gpu; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.render.resolution_x = 640; sc.render.resolution_y = 480; sc.view_settings.view_transform = 'AgX'
    for tag, yaw, up in (('a', -38, 24), ('b', 90, 6), ('c', 0, 62), ('d', 150, 30)):
        if tag not in opt.get('tags', 'abcd'): continue
        a, e = math.radians(yaw), math.radians(up); d = size * 2.35
        co.location = mid + Vector((d * math.sin(a) * math.cos(e), -d * math.cos(a) * math.cos(e), d * math.sin(e))); co.rotation_euler = (mid - co.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(os.path.abspath(out), f'{key}_{tag}.png'); bpy.ops.render.render(write_still=True)
