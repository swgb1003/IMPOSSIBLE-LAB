# 服のしわ：長めに作った服を、袖口・すそを体の寸法まで押し縮めて布の計算（Blender の cloth）で寄せる
# blender -b --factory-startup -P sim.py -- shirt|pants [網目 m] [こま数]
import bpy, sys, os, math, time
import numpy as np
from mathutils import Vector
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H)
import cloth as C
a = sys.argv[sys.argv.index('--') + 1:]; what = a[0]; vox = float(a[1]) if len(a) > 1 else .010; frames = int(a[2]) if len(a) > 2 else 90
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def load(nm):
    bpy.ops.wm.stl_import(filepath=f'{H}/out/{nm}/{nm}.stl'); o = bpy.context.object; o.name = nm
    o.data.transform(__import__('mathutils').Matrix.Scale(.001, 4)); return o


def get(me):
    p = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', p); return p.reshape(-1, 3).astype(float)


g = load(what)
m = g.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = vox; m.use_smooth_shade = True
m = g.modifiers.new('s', 'SMOOTH'); m.factor = .5; m.iterations = 6
dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(g.evaluated_get(dg)); g.modifiers.clear(); g.data = me
p = get(me)
# 口（首・袖・すそ）の面を外して、布 1 枚の筒にする
if what == 'shirt':
    hemz = p[:, 2].min(); cuff = p[:, 0].max()
    neck = lambda q: q[2] > 1.486 + .32 * (q[1] - .0) and abs(q[0]) < .1                           # 前が低い首の口
    gone = lambda q: neck(q) or q[2] < hemz + .012 or abs(q[0]) > cuff - .012
else:
    hemz = p[:, 2].min(); top = p[:, 2].max()
    gone = lambda q: q[2] < hemz + .012 or q[2] > top - .012
import bmesh
bm = bmesh.new(); bm.from_mesh(me)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if gone(v.co)], context='VERTS')
isl = [];  seen = set()
for v in bm.verts:                                                             # いちばん大きい 1 つだけ残す
    if v in seen: continue
    st, grp = [v], []; seen.add(v)
    while st:
        q = st.pop(); grp.append(q)
        for e in q.link_edges:
            o = e.other_vert(q)
            if o not in seen: seen.add(o); st.append(o)
    isl.append(grp)
isl.sort(key=len); bmesh.ops.delete(bm, geom=[v for grp in isl[:-1] for v in grp], context='VERTS')
for _ in range(4):                                                             # 口の縁をなめらかに
    ed = {v: [e.other_vert(v).co.copy() for e in v.link_edges if e.is_boundary] for v in bm.verts if v.is_boundary}
    for v, q in ed.items():
        if len(q) == 2: v.co = v.co * .4 + (q[0] + q[1]) * .3
bm.to_mesh(me); bm.free()
p = get(me); N = len(p); print('verts', N)
t = p.copy(); pin = np.zeros(N)
smooth = lambda x: np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1))
if what == 'shirt':
    hz, cx = p[:, 2].min(), np.abs(p[:, 0]).max()
    hem = p[:, 2] < hz + .058; cuf = np.abs(p[:, 0]) > cx - .062; nk = (p[:, 2] > 1.486 + .32 * p[:, 1] - .034) & (np.abs(p[:, 0]) < .11)
    t[hem, 2] += C.HEM / 1000; t[cuf, 0] -= np.sign(p[cuf, 0]) * C.SLEEVE / 1000
    pin[hem | cuf | nk] = 1
else:
    hz, tz = p[:, 2].min(), p[:, 2].max()
    hem = p[:, 2] < hz + .022; w = p[:, 2] > tz - .07
    t[hem, 2] += C.LEG / 1000
    pin[hem | w] = 1
g.shape_key_add(name='Basis'); k = g.shape_key_add(name='In'); k.data.foreach_set('co', t.astype(np.float32).ravel())
k.value = 0; k.keyframe_insert('value', frame=1); k.value = 1; k.keyframe_insert('value', frame=int(frames * .55))
vg = g.vertex_groups.new(name='pin'); [vg.add([int(i)], 1.0, 'REPLACE') for i in np.nonzero(pin)[0]]
u = load('under'); u.modifiers.new('c', 'COLLISION'); u.collision.thickness_outer = .003; u.collision.cloth_friction = 8
c = g.modifiers.new('cloth', 'CLOTH'); s = c.settings
heavy = what == 'shirt'
s.quality = 8; s.mass = .35 if heavy else .4; s.tension_stiffness = s.compression_stiffness = 18 if heavy else 30; s.shear_stiffness = 6 if heavy else 12
s.bending_model = 'ANGULAR'; s.bending_stiffness = float(a[3]) if len(a) > 3 else 30; s.bending_damping = 2; s.tension_damping = s.compression_damping = 8; s.shear_damping = 6; s.air_damping = 2
s.vertex_group_mass = 'pin'; s.pin_stiffness = 1
q = c.collision_settings; q.use_collision = True; q.collision_quality = 3; q.distance_min = .003; q.use_self_collision = True; q.self_distance_min = .004
sc.gravity = (0, 0, -5); sc.frame_start = 1; sc.frame_end = frames; c.point_cache.frame_end = frames
t0 = time.time()
rng = np.random.default_rng(3)
for fr in range(1, frames + 1):
    sc.frame_set(fr)
    if fr % 15 == 0: print('frame', fr, round(time.time() - t0), 's', flush=True)
ev = g.evaluated_get(bpy.context.evaluated_depsgraph_get()); em = ev.to_mesh(); r = get(em)
em.calc_loop_triangles(); tri = np.empty(len(em.loop_triangles) * 3, np.int32); em.loop_triangles.foreach_get('vertices', tri)
print('moved', np.abs(r - t).max(), 'bounds', r.min(0), r.max(0))
# 細かすぎる ちぢれを ならす（大きなしわは残る。縮まないように、ならす・戻すを交互に）
E = np.empty(len(em.edges) * 2, np.int32); em.edges.foreach_get('vertices', E); E = E.reshape(-1, 2)
cnt = np.bincount(E.ravel(), minlength=N)[:, None]; raw = r.copy()
for it in range(2 * (5 if heavy else 9)):
    near = np.zeros_like(r); np.add.at(near, E[:, 0], r[E[:, 1]]); np.add.at(near, E[:, 1], r[E[:, 0]])
    r = r + (.55 if it % 2 == 0 else -.57) * (near / cnt - r) * (1 - pin)[:, None]
np.savez(f'{H}/out/{what}/sim.npz', p=r, raw=raw, rest=p, tri=tri.reshape(-1, 3), pin=pin)
