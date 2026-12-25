import bpy, sys, math, os
from mathutils import Vector
H = os.path.dirname(os.path.abspath(__file__)); a = sys.argv[sys.argv.index('--') + 1:]
src = open(os.path.join(H, '../human_trial/shot.py'), encoding='utf-8').read().split("name, mode =")[0]
bpy.ops.wm.read_factory_settings(use_empty=True)
def mat(n, c, r):
    m = bpy.data.materials.new(n); b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = c; b.inputs['Roughness'].default_value = r; return m
for nm, c, r in (('head', (.5, .31, .22, 1), .5), ('hair', (.014, .011, .01, 1), .42)):
    bpy.ops.wm.stl_import(filepath=f'{H}/out/{nm}/{nm}.stl'); o = bpy.context.object
    for p in o.data.polygons: p.use_smooth = True
    o.data.materials.clear(); o.data.materials.append(mat(nm, c, r))
for s in (-1, 1):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=12.4, location=(31.5 * s, -73.5, 0), segments=48, ring_count=32); bpy.context.object.data.materials.append(mat('e', (.6, .57, .53, 1), .1)); bpy.ops.object.shade_smooth()
    bpy.ops.mesh.primitive_uv_sphere_add(radius=6.6, location=(31.5 * s, -79.8, 0), segments=32, ring_count=16); bpy.context.object.data.materials.append(mat('i', (.02, .01, .006, 1), .05)); bpy.ops.object.shade_smooth()
sc = bpy.context.scene; w = bpy.data.worlds.new('w'); sc.world = w; next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.32, .34, .37, 1)
for at, size, power in (((-500, -650, 520), 350, 9e6), ((650, -350, 120), 500, 2.2e6), ((250, 650, 400), 250, 5e6)):
    l = bpy.data.lights.new('a', 'AREA'); l.size = size; l.energy = power; o = bpy.data.objects.new('a', l); o.location = at; o.rotation_euler = (Vector((0, -20, 20)) - o.location).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)
c = bpy.data.cameras.new('c'); c.lens = 85; c.clip_end = 1e5; co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co
sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.render.resolution_x = 520; sc.render.resolution_y = 600; sc.view_settings.view_transform = 'AgX'
for tag, yaw, up in (('f', 0, 3), ('q', 38, 6), ('s', 90, 4), ('b', 160, 22)):
    r, e = math.radians(yaw), math.radians(up); t = Vector((0, 0, 14)); d = 980
    co.location = t + Vector((d * math.sin(r) * math.cos(e), -d * math.cos(r) * math.cos(e), d * math.sin(e))); co.rotation_euler = (t - co.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = f'{H}/out/{a[0]}_{tag}.png'; bpy.ops.render.render(write_still=True)
