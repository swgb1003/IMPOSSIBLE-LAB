import bpy, os
from mathutils import Vector
H=os.path.dirname(os.path.abspath(__file__)); F='D:/IMPOSSIBLE_LAB/Assets/_ImpossibleLab/Art/Characters/LabHuman/'
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; bpy.ops.import_scene.fbx(filepath=F+'LabHuman.fbx')
for o in bpy.data.objects:
    if o.type!='MESH': continue
    if o.name.split('.')[0]!='shoes05_l': o.hide_render=True; continue
    m=bpy.data.materials.new('s'); m.use_nodes=True; b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'); i=m.node_tree.nodes.new('ShaderNodeTexImage'); i.image=bpy.data.images.load(H+'/shoe_plain.png'); m.node_tree.links.new(i.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=.6; o.data.materials.clear(); o.data.materials.append(m)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True
for x in w.node_tree.nodes:
    if x.type=='BACKGROUND': x.inputs[0].default_value=(.8,.81,.83,1); x.inputs[1].default_value=.6
cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; cam.ortho_scale=.32; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co
sc.render.engine='CYCLES'; sc.cycles.samples=32; sc.cycles.use_denoising=True; sc.view_settings.view_transform='Standard'; sc.render.film_transparent=True; sc.render.resolution_x=sc.render.resolution_y=640
C=Vector((.197,-.0765,.08)); l=bpy.data.lights.new('l','AREA'); l.energy=6; l.size=.6; lo=bpy.data.objects.new('l',l); sc.collection.objects.link(lo); lo.location=C+Vector((.6,-.5,.9)); lo.rotation_euler=(-Vector((.6,-.5,.9))).to_track_quat('-Z','Y').to_euler()
for n,d,up in(('side',(1,0,0),'Y'),('top',(0,0,1),'Y'),('front',(0,-1,0),'Y'),('rear',(0,1,0),'Y')):
    co.location=C+Vector(d); co.rotation_euler=(-Vector(d)).to_track_quat('-Z',up).to_euler(); bpy.context.view_layer.update(); print('@@',n,[[round(x,2) for x in r] for r in co.matrix_world]); sc.render.filepath=f'{H}/bv/s_{n}.png'; bpy.ops.render.render(write_still=True)
