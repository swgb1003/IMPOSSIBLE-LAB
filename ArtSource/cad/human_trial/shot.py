import bpy, sys, math, os
from mathutils import Vector
name, mode = sys.argv[sys.argv.index('--') + 1:][:2]
H = os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.stl_import(filepath=os.path.join(H, 'out', 'head.stl'))
ob = bpy.context.object
print('verts', len(ob.data.vertices), 'dims', [round(x) for x in ob.dimensions])
for p in ob.data.polygons: p.use_smooth = True
m = bpy.data.materials.new('clay'); b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
b.inputs['Base Color'].default_value = (.55, .42, .36, 1); b.inputs['Roughness'].default_value = .55
ob.data.materials.clear(); ob.data.materials.append(m)
e = bpy.data.materials.new('eye'); nt = e.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = .06
co = nt.nodes.new('ShaderNodeTexCoord'); sx = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(co.outputs['Object'], sx.inputs[0])
cb = nt.nodes.new('ShaderNodeCombineXYZ'); nt.links.new(sx.outputs[0], cb.inputs[0]); nt.links.new(sx.outputs[2], cb.inputs[1])
ln = nt.nodes.new('ShaderNodeVectorMath'); ln.operation = 'LENGTH'; nt.links.new(cb.outputs[0], ln.inputs[0])
mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs[2].default_value = 12; nt.links.new(ln.outputs['Value'], mr.inputs[0])
rp = nt.nodes.new('ShaderNodeValToRGB'); nt.links.new(mr.outputs[0], rp.inputs[0]); nt.links.new(rp.outputs[0], b.inputs['Base Color']); el = rp.color_ramp.elements
el[0].position = .165; el[0].color = (.002, .002, .002, 1); el[1].position = .19; el[1].color = (.045, .02, .01, 1)
for q, c in ((.36, (.03, .013, .007, 1)), (.46, (.008, .005, .004, 1)), (.52, (.55, .5, .46, 1)), (.9, (.5, .36, .31, 1))): el.new(q).color = c
for s in (-1, 1):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=12.4, location=(31.5 * s, -73.5, 0), segments=64, ring_count=48); bpy.context.object.data.materials.append(e); bpy.ops.object.shade_smooth()
sc = bpy.context.scene
w = bpy.data.worlds.new('w'); sc.world = w; next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.32, .34, .37, 1)
def area(at, size, power, col=(1, 1, 1)):
    l = bpy.data.lights.new('a', 'AREA'); l.size = size; l.energy = power; l.color = col; o = bpy.data.objects.new('a', l); o.location = at
    o.rotation_euler = (Vector((0, -20, -10)) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)
area((-500, -650, 520), 350, 9e6, (1, .97, .93)); area((650, -350, 120), 500, 2.2e6, (.85, .92, 1)); area((250, 650, 400), 250, 4e6)
c = bpy.data.cameras.new('c'); c.lens = 85; c.clip_end = 1e5; co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co
sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.render.resolution_x = 480; sc.render.resolution_y = 600; sc.view_settings.view_transform = 'AgX'
for tag, yaw in (('front', 0), ('q', 38), ('side', 90)):
    a = math.radians(yaw); d = 1150
    co.location = Vector((d * math.sin(a), -d * math.cos(a), -10)); co.rotation_euler = (Vector((0, 0, -18)) - co.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(H, 'out', f'{name}_{tag}.png'); bpy.ops.render.render(write_still=True)
