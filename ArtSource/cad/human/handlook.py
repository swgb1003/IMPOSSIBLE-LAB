import bpy, sys, math, os
from mathutils import Vector
H = os.path.dirname(os.path.abspath(__file__)); bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.stl_import(filepath=f'{H}/out/hand/hand.stl'); o = bpy.context.object; o.location = (-780, 10, -1385)
for p in o.data.polygons: p.use_smooth = True
m = bpy.data.materials.new('s'); b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (.55, .36, .27, 1); b.inputs['Roughness'].default_value = .5; o.data.materials.clear(); o.data.materials.append(m)
sc = bpy.context.scene; w = bpy.data.worlds.new('w'); sc.world = w; next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.3, .32, .35, 1)
for at, pw in (((-300, -350, 400), 5e6), ((400, 200, 250), 2e6), ((0, -300, -400), 2.4e6)):
    l = bpy.data.lights.new('a', 'AREA'); l.size = 200; l.energy = pw; q = bpy.data.objects.new('a', l); q.location = at; q.rotation_euler = (-q.location).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(q)
c = bpy.data.cameras.new('c'); c.type = 'ORTHO'; c.ortho_scale = 290; c.clip_end = 1e5; co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co
sc.render.engine = 'CYCLES'; sc.cycles.samples = 20; sc.cycles.use_denoising = True; sc.render.resolution_x = 640; sc.render.resolution_y = 520; sc.view_settings.view_transform = 'AgX'
for tag, d in (('t', (0, -.05, 1)), ('b', (0, -.05, -1)), ('s', (.35, -1, .35))):
    co.location = Vector(d).normalized() * 900; co.rotation_euler = (-co.location).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{H}/out/hand_{tag}.png'; bpy.ops.render.render(write_still=True)
