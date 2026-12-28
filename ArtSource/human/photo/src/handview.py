import bpy, os
from mathutils import Vector
H=os.path.dirname(os.path.abspath(__file__)); F='D:/IMPOSSIBLE_LAB/Assets/_ImpossibleLab/Art/Characters/LabHuman/'
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; bpy.ops.import_scene.fbx(filepath=F+'LabHuman.fbx')
for o in bpy.data.objects:
    if o.type!='MESH': continue
    if o.name.split('.')[0] not in('Body','male_casualsuit01'): o.hide_render=True
    for m in o.data.materials:
        for n in m.node_tree.nodes:
            if n.type=='TEX_IMAGE' and n.image:
                f=F+'LabHuman_'+os.path.basename(n.image.filepath.replace(chr(92),'/')).replace('LabHuman_','')
                if os.path.exists(f): n.image.filepath=f; n.image.reload()
        p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
        if p: p.inputs['Roughness'].default_value=.55; p.inputs['Specular IOR Level'].default_value=.35
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True
for x in w.node_tree.nodes:
    if x.type=='BACKGROUND': x.inputs[0].default_value=(.8,.81,.83,1); x.inputs[1].default_value=.85
cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; cam.ortho_scale=.28; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co
sc.render.engine='CYCLES'; sc.cycles.samples=48; sc.cycles.use_denoising=True; sc.view_settings.view_transform='Standard'; sc.render.film_transparent=True; sc.render.resolution_x=sc.render.resolution_y=768
def light(loc,e):
    l=bpy.data.lights.new('l','AREA'); l.energy=e; l.size=.5; o=bpy.data.objects.new('l',l); sc.collection.objects.link(o); o.location=loc; o.rotation_euler=(Vector((.79,-.015,1.39))-Vector(loc)).to_track_quat('-Z','Y').to_euler()
C=Vector((.79,-.015,1.39))
for n,s in(('back',1),('palm',-1)):
    for o in [o for o in bpy.data.objects if o.type=='LIGHT']: bpy.data.objects.remove(o)
    light((.79-.5,-.5,1.39+s*.8),7); co.location=C+Vector((0,0,s)); co.rotation_euler=(-Vector((0,0,s))).to_track_quat('-Z','Y').to_euler(); bpy.context.view_layer.update(); print('@@',n,[list(r) for r in co.matrix_world])
    sc.render.filepath=f'{H}/bv/h_{n}.png'; bpy.ops.render.render(write_still=True)
