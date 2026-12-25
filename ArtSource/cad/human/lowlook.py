# 軽い形に画像を貼って描き、出来を確かめる。blender -b --factory-startup -P lowlook.py -- 名前 [face body hand]  → out/名前_*.png
import bpy, sys, math, os
import numpy as np
from mathutils import Vector
H = os.path.dirname(os.path.abspath(__file__)); a = sys.argv[sys.argv.index('--') + 1:]; views = a[1:] or ['face', 'body', 'hand']
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene


def mat(n, tex, nrm=None, rough=.7, rtex=None, alpha=False, bump=1.):
    m = bpy.data.materials.new(n); nt = m.node_tree; b = next(x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = rough
    def im(f, data):
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f'{H}/out/tex/{f}.png'); t.image.colorspace_settings.name = 'Non-Color' if data else 'sRGB'; return t
    t = im(tex, False); nt.links.new(t.outputs[0], b.inputs['Base Color'])
    if alpha:
        g = nt.nodes.new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = .5; nt.links.new(t.outputs[1], g.inputs[0]); nt.links.new(g.outputs[0], b.inputs['Alpha'])
    if nrm: q = nt.nodes.new('ShaderNodeNormalMap'); q.inputs[0].default_value = bump; nt.links.new(im(nrm, True).outputs[0], q.inputs[1]); nt.links.new(q.outputs[0], b.inputs['Normal'])
    if rtex: i = nt.nodes.new('ShaderNodeInvert'); nt.links.new(im(rtex, True).outputs[0], i.inputs[1]); nt.links.new(i.outputs[0], b.inputs['Roughness'])
    return m


sys.path.insert(0, H); import assemble
M = {'Skin': mat('skin', 'Skin', 'Skin_n', .6, 'Skin_s'), 'Clothes': mat('cloth', 'Clothes', 'Clothes_n', .92), 'Hair': mat('hair', 'Hair', 'Hair_n', .55, None, True), 'Shoes': mat('shoe', 'Shoes', 'Shoes_n', .7), 'Eyes': mat('eye', 'Eye', None, .12)}
for nm, mt, p, n, uv, t, _ in assemble.parts():
    bare = 'foot' in views
    if mt == ('Shoes' if bare else 'Feet'): continue
    mt = 'Skin' if mt == 'Feet' else mt
    me = bpy.data.meshes.new(nm); me.from_pydata(p.tolist(), [], t.tolist()); u = me.uv_layers.new(name='UVMap'); u.data.foreach_set('uv', uv.astype(np.float32).ravel())
    me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); me.normals_split_custom_set_from_vertices(n.tolist()); me.materials.append(M[mt]); sc.collection.objects.link(bpy.data.objects.new(nm, me))
w = bpy.data.worlds.new('w'); sc.world = w; next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.42, .44, .47, 1)
def light(at, to, size, power):
    l = bpy.data.lights.new('a', 'AREA'); l.size = size; l.energy = power; o = bpy.data.objects.new('a', l); o.location = at; o.rotation_euler = (Vector(to) - o.location).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)
light((-1400, -2200, 2900), (0, 0, 1100), 1100, 9e7); light((1900, -1300, 1500), (0, 0, 1100), 1600, 2.4e7); light((700, 1900, 2600), (0, 0, 1200), 900, 5e7)
c = bpy.data.cameras.new('c'); c.clip_end = 1e5; co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co
sc.render.engine = 'CYCLES'; sc.cycles.samples = 40; sc.cycles.use_denoising = True; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'
try:
    pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices()
    for d in pr.devices: d.use = d.type == 'OPTIX'
    sc.cycles.device = 'GPU'
except TypeError: pass
def shot(tag, t, d, yaw, up, lens, res):
    r, e = math.radians(yaw), math.radians(up); t = Vector(t); c.lens = lens; sc.render.resolution_x, sc.render.resolution_y = res
    co.location = t + Vector((d * math.sin(r) * math.cos(e), -d * math.cos(r) * math.cos(e), d * math.sin(e))); co.rotation_euler = (t - co.location).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{H}/out/{a[0]}_{tag}.png'; bpy.ops.render.render(write_still=True)
if 'face' in views:
    for g, y, e in (('f1', 0, 2), ('f2', 38, 5), ('f3', 90, 3), ('f4', 160, 18)): shot(g, (0, -55, 1640), 1050, y, e, 85, (700, 800))
if 'body' in views:
    for g, y, e in (('b1', 0, 4), ('b2', 35, 8), ('b3', 180, 6)): shot(g, (0, 0, 900), 4300, y, e, 62, (1000, 1000))
if 'foot' in views: shot('s2', (194, -90, 60), 900, 35, 28, 85, (700, 700))
if 'hand' in views: shot('h1', (800, 0, 1395), 700, 40, 55, 70, (700, 700)); shot('h2', (800, 0, 1395), 700, 40, -55, 70, (700, 700)); shot('s1', (194, -60, 80), 1100, 40, 20, 85, (700, 700)); shot('t1', (0, -20, 1250), 1700, 12, 4, 75, (800, 800))
