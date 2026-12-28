# 体（A の姿勢）を 前後左右×上下 で平行投影にして描く。写真づくりの下敷きと、あとで貼るための点の位置
import bpy, os, math, numpy as np
from mathutils import Vector
H=os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.open_mainfile(filepath=H+'/../ph/base.blend'); sc=bpy.context.scene
for o in sc.objects:
    if o.type=='LIGHT': bpy.data.objects.remove(o)
w=sc.world
for n in w.node_tree.nodes:
    if n.type=='BACKGROUND': n.inputs[0].default_value=(.72,.74,.78,1); n.inputs[1].default_value=.75
def area(loc,to,e,s):
    l=bpy.data.lights.new('l','AREA'); l.energy=e; l.size=s; o=bpy.data.objects.new('l',l); sc.collection.objects.link(o); o.location=loc; o.rotation_euler=(Vector(to)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
area((0,0,4),(0,0,0),170,2.5)
sc.render.film_transparent=True; sc.cycles.samples=40
cam=sc.camera
D={'front':(0,-1,0),'back':(0,1,0),'left':(1,0,0),'right':(-1,0,0)}
dg=bpy.context.evaluated_depsgraph_get(); out={}
for o in sc.objects:
    if o.type!='MESH' or 'feet' in o.name: continue
    e=o.evaluated_get(dg); m=e.to_mesh(); m.calc_loop_triangles(); n=len(m.vertices); co=np.zeros(n*3); m.vertices.foreach_get('co',co); M=np.array(o.matrix_world); co=co.reshape(-1,3)@M[:3,:3].T+M[:3,3]
    t=np.zeros(len(m.loop_triangles)*3,int); m.loop_triangles.foreach_get('vertices',t); l=np.zeros(len(t),int); m.loop_triangles.foreach_get('loops',l); uv=np.zeros(len(m.loops)*2); m.uv_layers[0].data.foreach_get('uv',uv)
    out[o.name+'/v']=co; out[o.name+'/t']=t.reshape(-1,3); out[o.name+'/uv']=uv.reshape(-1,2)[l].reshape(-1,3,2)
    print('@@',o.name,co.min(0).round(3),co.max(0).round(3))
np.savez(H+'/bv/pose.npz',**out)
# 上：z 0.80〜1.80 と腕（横幅 1.9 m が要るので、腕は別）
V={'up':(0,1.34,1.0),'lo':(0,.46,1.0),'armL':(.62,1.17,.62),'armR':(-.62,1.17,.62)}
import json; meta={}
for k,d in D.items():
    for p,(x,z,s) in V.items():
        if p[:3]=='arm' and k not in('front','back'): continue
        v=Vector(d); c=Vector((x,0,z)); cam.location=c+v*4; cam.rotation_euler=(-v).to_track_quat('-Z','Y').to_euler(); cam.data.ortho_scale=s
        sc.render.resolution_x=sc.render.resolution_y=1024; sc.render.filepath=f'{H}/bv/r_{k}_{p}.png'; bpy.ops.render.render(write_still=True); meta[k+'_'+p]=dict(d=d,c=(x,0,z),s=s)
json.dump(meta,open(H+'/bv/meta.json','w'))
