# 今の人と新しい人を並べて描く: person.py -- 画像の接頭 大きさ 何を（full/up/face）
import bpy, numpy as np, os, math, sys
from mathutils import Vector, Matrix
H=os.path.dirname(os.path.abspath(__file__)); F='D:/IMPOSSIBLE_LAB/Assets/_ImpossibleLab/Art/Characters/LabHuman/'; A=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; d=np.load(H+'/head_fin.npz')
def load():
    b=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=F+'LabHuman.fbx'); o=[x for x in bpy.data.objects if x not in b]
    for x in o:
        if x.type!='MESH': continue
        if 'feet' in x.name: x.hide_render=True
        for m in x.data.materials:
            for n in m.node_tree.nodes:
                if n.type=='TEX_IMAGE' and n.image:
                    f=F+'LabHuman_'+os.path.basename(n.image.filepath.replace(chr(92),'/')).replace('LabHuman_','')
                    if os.path.exists(f): n.image.filepath=f; n.image.reload()
            p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
            if p: p.inputs['Roughness'].default_value=.6; p.inputs['Specular IOR Level'].default_value=.3
    return o,next(x for x in o if x.type=='ARMATURE')
def mat(n,img,r,sss=0,spec=.3,nrm=None,ns=1.,alpha=False,rough=None):
    m=bpy.data.materials.new(n); m.use_nodes=True; t=m.node_tree; b=next(x for x in t.nodes if x.type=='BSDF_PRINCIPLED'); i=t.nodes.new('ShaderNodeTexImage'); i.image=bpy.data.images.load(img); t.links.new(i.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=r; b.inputs['Specular IOR Level'].default_value=spec; b.inputs['Subsurface Weight'].default_value=sss; b.inputs['Subsurface Scale'].default_value=.004; b.inputs['Subsurface Radius'].default_value=(1,.4,.25)
    if alpha: t.links.new(i.outputs[1],b.inputs['Alpha'])
    if nrm:
        q=t.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(nrm); q.image.colorspace_settings.name='Non-Color'; w=t.nodes.new('ShaderNodeNormalMap'); w.inputs[0].default_value=ns; t.links.new(q.outputs[0],w.inputs[1]); t.links.new(w.outputs[0],b.inputs['Normal'])
    if rough:
        q=t.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(rough); q.image.colorspace_settings.name='Non-Color'; t.links.new(q.outputs[0],b.inputs['Roughness'])
    return m
def add(arm,n,V,T,U,W,m):
    u,inv=np.unique(T,return_inverse=True); inv=inv.reshape(T.shape); me=bpy.data.meshes.new(n); me.from_pydata(V[u].tolist(),[],inv.tolist()); l=me.uv_layers.new(name='UV'); l.data.foreach_set('uv',U.reshape(-1)); me.materials.append(m); me.polygons.foreach_set('use_smooth',np.ones(len(T),bool)); o=bpy.data.objects.new(n,me); sc.collection.objects.link(o)
    bn=[str(x) for x in np.load(H+'/rest.npz')['bones']]
    for k in range(W.shape[1]):
        q=W[u,k]; nz=np.where(q>1e-4)[0]
        if len(nz):
            g=o.vertex_groups.new(name=bn[k])
            for x in nz: g.add([int(x)],float(q[x]),'REPLACE')
    o.parent=arm; md=o.modifiers.new('A','ARMATURE'); md.object=arm; return o
def pose(arm,x):
    bpy.context.view_layer.objects.active=arm
    def rot(n,ax,a):
        p=arm.pose.bones[n]; M=arm.matrix_world@p.matrix; l=M.to_translation(); R=Matrix.Translation(l)@Matrix.Rotation(math.radians(a),4,ax)@Matrix.Translation(-l); p.matrix=arm.matrix_world.inverted()@R@M; bpy.context.view_layer.update()
    for s,k in(('l',1),('r',-1)):
        rot('clavicle_'+s,'Y',6*k); rot('upperarm_'+s,'Y',68*k); rot('lowerarm_'+s,'X',-14); rot('lowerarm_'+s,'Y',5*k); rot('thigh_'+s,'Y',4.5*k)
        for f in('index','middle','ring','pinky'):
            for j,a in(('01',14),('02',20),('03',12)):
                b=f'{f}_{j}_{s}'
                if b in arm.pose.bones: rot(b,'Y',a*k*.8)
    arm.location.x=x
old,a0=load(); pose(a0,-.45)
new,a1=load(); pose(a1,.45) if 0 else None
o1={x.name.split('.')[0]:x for x in new}
for x in list(new):
    b=x.name.split('.')[0]
    if x.type=='MESH' and b in('eyebrow001','eyelashes01','low-poly','short04'): bpy.data.objects.remove(x,do_unlink=True)
body=o1['Body']; import bmesh; bm=bmesh.new(); bm.from_mesh(body.data); bmesh.ops.delete(bm,geom=[v for v in bm.verts if abs(v.co.x if abs((body.matrix_world@v.co).x-v.co.x)<1e-6 else (body.matrix_world@v.co).x)<.3],context='VERTS'); bm.to_mesh(body.data); bm.free()
E_=lambda f:H+'/'+f if os.path.exists(H+'/'+f) else None
add(a1,'Head',d['V'],d['T'],d['U'],d['W'],mat('h',H+'/head_alb.png',.55,.1,.3,E_('head_nrm.png'),.7,False,E_('head_rgh.png')))
add(a1,'EyeL',d['V'],d['TL'],d['UL'],d['W'],mat('el',H+'/eye_left.png',.12,0,.5)); add(a1,'EyeR',d['V'],d['TR'],d['UR'],d['W'],mat('er',H+'/eye_right.png',.12,0,.5))
if E_('cards.npz') and 'NOCARD' not in os.environ:
    q=np.load(H+'/cards.npz'); add(a1,'Cards',q['V'],q['T'],q['U'],q['W'],mat('cd',H+'/cards.png',.6,0,.25,None,1,True))
def swap(obj,img,nrm=None,r=.75,ns=1.):
    if E_(img): obj.data.materials.clear(); obj.data.materials.append(mat(img,H+'/'+img,r,0,.25,E_(nrm) if nrm else None,ns))
swap(o1['male_casualsuit01'],'suit_alb.png','suit_nrm.png'); swap(o1['shoes05_l'],'shoe_alb.png','shoe_nrm.png',.5); swap(o1['shoes05_r'],'shoe_alb.png','shoe_nrm.png',.5)
if E_('hand.npz') and E_('hand_alb.png'):
    q=np.load(H+'/hand.npz'); bpy.data.objects.remove(o1['Body'],do_unlink=True); add(a1,'Hands',q['V'],q['T'],q['U'],q['W'],mat('hd',H+'/hand_alb.png',.55,.1,.3,E_('hand_nrm.png'),.7))
pose(a1,.45); bpy.context.view_layer.update()
def simple(n,c,r):
    m=bpy.data.materials.new(n); m.use_nodes=True; b=next(x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=r; return m
me=bpy.data.meshes.new('fl'); n=24; pts=[]; R=2.2
prof=([(-9,0),(9,0)] if A[1]=='back' else [(-6,0)]+[(2.2+R*math.sin(t*math.pi/2/n),R-R*math.cos(t*math.pi/2/n)) for t in range(n+1)]+[(2.2+R,6)])
for x in(-9,9): pts+=[(x,y,z) for y,z in prof]
k=len(prof); me.from_pydata(pts,[],[(i,i+1,k+i+1,k+i) for i in range(k-1)]); me.polygons.foreach_set('use_smooth',[True]*(k-1)); f=bpy.data.objects.new('fl',me); me.materials.append(simple('fl',(.42,.43,.45),.8)); sc.collection.objects.link(f)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True
if A[1]=='back':
    q=bpy.data.meshes.new('b'); q.from_pydata([(-9,-3.2,0),(9,-3.2,0),(9,-3.2,7),(-9,-3.2,7)],[],[(0,1,2,3)]); q.materials.append(simple('bw',(.42,.43,.45),.8)); sc.collection.objects.link(bpy.data.objects.new('b',q))
for x in w.node_tree.nodes:
    if x.type=='BACKGROUND': x.inputs[0].default_value=(.75,.8,.9,1); x.inputs[1].default_value=.35
def area(loc,to,e,s):
    l=bpy.data.lights.new('l','AREA'); l.energy=e; l.size=s; o=bpy.data.objects.new('l',l); sc.collection.objects.link(o); o.location=loc; o.rotation_euler=(Vector(to)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
area((-2.9,-2.9,3.1),(0,0,1.1),185,1.6); area((3,-2.6,2.),(0,0,1.1),38,2.2); area((1.5,1.7,2.8),(0,0,1.3),90,1.)
if A[1]=='back': area((2.4,3.6,3.1),(0,0,1.0),120,1.6); area((-3,2.6,2.),(0,0,1.1),45,2.2)

if A[1]=='back':
    for l in list(bpy.data.objects):
        if l.type=='LIGHT' and l.location.y<2: l.data.energy*=.0 if l.location.y>0 else .25
sc.render.engine='CYCLES'; sc.cycles.samples=int(A[2]) if len(A)>2 else 32; sc.cycles.use_denoising=True; sc.view_settings.view_transform='Standard'
cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co
def shot(n,loc,to,lens,W,Hh):
    co.location=loc; co.rotation_euler=(Vector(to)-Vector(loc)).to_track_quat('-Z','Y').to_euler(); cam.lens=lens; sc.render.resolution_x=W; sc.render.resolution_y=Hh; sc.render.filepath=f'{H}/{A[0]}_{n}.png'; bpy.ops.render.render(write_still=True)
for v in A[1].split(','):
    if v=='full': shot(v,(0,-4.9,1.2),(0,0,.89),75,1200,1200)
    if v=='up': shot(v,(.15,-2.5,1.55),(0,0,1.38),70,1200,800)
    if v=='face': shot(v,(.45+.30,-1.25,1.62),(.45,-.04,1.585),80,800,900)
    if v=='facef': shot(v,(.45,-1.3,1.61),(.45,-.04,1.585),80,800,900)
    if v=='faceo': shot(v,(-.45+.30,-1.25,1.62),(-.45,-.04,1.585),80,800,900)
    if v=='ear': shot(v,(1.3,-.9,1.75),(.5,-.02,1.62),150,900,900)
    if v=='crown': shot(v,(.55,-.9,2.1),(.45,.0,1.71),190,900,700)
    if v=='nape': shot(v,(1.25,.75,1.68),(.45,.02,1.6),120,900,900)
    if v=='rear': shot(v,(.45,1.3,1.68),(.45,.02,1.6),110,900,900)
    if v=='belt': shot(v,(.45,-2.,1.15),(.45,0,1.05),80,900,900)
    if v=='top': shot(v,(.45,-1.1,2.35),(.45,.02,1.68),90,700,600)
    if v=='hand': shot(v,(1.05,-1.2,1.05),(.73,-.05,.86),110,900,900)
    if v=='shoe': shot(v,(1.5,-1.1,.55),(.5,-.05,.08),85,900,700)
    if v=='side': shot(v,(2.4,-.6,1.55),(.45,0,1.45),75,900,900)
    if v=='back': shot(v,(.7,4.1,1.35),(0,0,.89),62,1200,1200)
bpy.ops.wm.save_as_mainfile(filepath=H+'/person.blend')
