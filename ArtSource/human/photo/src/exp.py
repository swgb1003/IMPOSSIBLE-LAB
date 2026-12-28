import bpy, numpy as np, os
H=os.path.dirname(os.path.abspath(__file__)); bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='D:/IMPOSSIBLE_LAB/Assets/_ImpossibleLab/Art/Characters/LabHuman/LabHuman.fbx'); out={}
arm=next(o for o in bpy.data.objects if o.type=='ARMATURE'); B=[b.name for b in arm.data.bones]; out['bones']=np.array(B); out['bhead']=np.array([(arm.matrix_world@b.head_local)[:] for b in arm.data.bones])
for o in bpy.data.objects:
    if o.type!='MESH': continue
    m=o.data; m.calc_loop_triangles(); M=o.matrix_world; k=o.name
    out[k+'/v']=np.array([(M@v.co)[:] for v in m.vertices]); t=np.zeros(len(m.loop_triangles)*3,int); m.loop_triangles.foreach_get('vertices',t); l=np.zeros(len(t),int); m.loop_triangles.foreach_get('loops',l); uv=np.zeros(len(m.loops)*2); m.uv_layers[0].data.foreach_get('uv',uv); out[k+'/t']=t.reshape(-1,3); out[k+'/uv']=uv.reshape(-1,2)[l].reshape(-1,3,2)
    n={g.index:g.name for g in o.vertex_groups}; W=np.zeros((len(m.vertices),len(B)),np.float32)
    for v in m.vertices:
        for g in v.groups:
            if n[g.group] in B: W[v.index,B.index(n[g.group])]=g.weight
    out[k+'/w']=W
np.savez(H+'/rest.npz',**out)
