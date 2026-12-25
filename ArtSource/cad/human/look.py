# 途中の形を粘土色で見る。blender -b --factory-startup -P look.py -- 出力名 部位=stl … [head]
import bpy, sys, math, os
from mathutils import Vector
H = os.path.dirname(os.path.abspath(__file__)); a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
col = {'shirt': (.045, .075, .115, 1), 'pants': (.36, .27, .15, 1), 'head': (.55, .36, .27, 1), 'hand': (.55, .36, .27, 1), 'hair': (.012, .01, .009, 1)}
for nm in a[1:]:
    if nm.startswith('@'): continue
    if nm.endswith('+'):
        import numpy as np
        nm = nm[:-1]; z = np.load(f'{H}/out/{nm}/sim.npz'); me = bpy.data.meshes.new(nm); me.from_pydata((z['p'] * 1000).tolist(), [], z['tri'].tolist()); o = bpy.data.objects.new(nm, me); bpy.context.scene.collection.objects.link(o)
        md = o.modifiers.new('s', 'SUBSURF'); md.levels = md.render_levels = 1
    else: bpy.ops.wm.stl_import(filepath=f'{H}/out/{nm}/{nm}.stl'); o = bpy.context.object
    for p in o.data.polygons: p.use_smooth = True
    m = bpy.data.materials.new(nm); b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = col.get(nm, (.6, .6, .6, 1)); b.inputs['Roughness'].default_value = .8
    o.data.materials.clear(); o.data.materials.append(m); o.scale = (.001,) * 3
    if nm == 'head': o.location = (0, -.055, 1.635)
    if nm == 'hand':
        c = o.copy(); c.scale.x = -.001; bpy.context.scene.collection.objects.link(c)
sc = bpy.context.scene; w = bpy.data.worlds.new('w'); sc.world = w; next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.35, .37, .4, 1)
f = next((x[1:].split(',') for x in a if x.startswith('@')), ['0', '1.0', '2.0']); cx, cz, wd = map(float, f)
for at, sz, pw in (((-2.2, -2.6, 3.4), 1.2, 260), ((2.8, -1.2, 1.6), 2, 70), ((1, 2.8, 2.4), 1, 130)):
    l = bpy.data.lights.new('a', 'AREA'); l.size = sz; l.energy = pw; o = bpy.data.objects.new('a', l); o.location = at; o.rotation_euler = (Vector((0, 0, 1.1)) - o.location).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)
c = bpy.data.cameras.new('c'); c.type = 'ORTHO'; c.ortho_scale = wd; co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co
sc.render.engine = 'CYCLES'; sc.cycles.samples = 20; sc.cycles.use_denoising = True; sc.render.resolution_x = 700; sc.render.resolution_y = 700; sc.view_settings.view_transform = 'AgX'
for tag, yaw in (('f', 0), ('q', 40), ('b', 180)):
    r = math.radians(yaw); t = Vector((cx, 0, cz)); co.location = t + Vector((5 * math.sin(r), -5 * math.cos(r), .3)); co.rotation_euler = (t - co.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = f'{H}/out/{a[0]}_{tag}.png'; bpy.ops.render.render(write_still=True)
