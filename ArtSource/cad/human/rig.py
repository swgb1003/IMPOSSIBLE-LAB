# 人の組み立て 4：骨と重みを付けて FBX に書き出す。骨の名前と位置は、前の人（LabHuman）と同じにして、動きの作り方をそのまま使う
# blender -b --factory-startup -P rig.py [-- 書き出し先の .fbx]
import bpy, sys, os, json, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H)
import assemble, hand
a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = a[0] if a else os.path.abspath(f'{H}/../../../Assets/_ImpossibleLab/Art/Characters/LabPerson/LabPerson.fbx'); os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.unit_settings.system = 'METRIC'
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))

# ---- 骨（指は、新しい手の指の真ん中へ合わせる） ----
B = json.load(open(f'{H}/bones.json'))
for nm, (y, z, xs, ds) in hand.F.items():
    e = xs + [xs[3] + ds[3] * .5]; e = [e[0], e[1], e[2], e[4]]
    for i in range(3):
        for sd, s in (('l', 1), ('r', -1)): b = B[f'{nm}_0{i + 1}_{sd}']; b['h'] = [s * e[i], y, z]; b['t'] = [s * e[i + 1], y, z]
arm = bpy.data.objects.new('Armature', bpy.data.armatures.new('Armature')); sc.collection.objects.link(arm); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
for n, b in B.items():
    e = arm.data.edit_bones.new(n); e.head = Vector(b['h']) / 1000; e.tail = Vector(b['t']) / 1000; e.align_roll(Vector(b['z']))
    if b['p']: e.parent = arm.data.edit_bones[b['p']]
bpy.ops.object.mode_set(mode='OBJECT'); NAMES = list(B)


def mesh(nm, p, t):
    me = bpy.data.meshes.new(nm); me.from_pydata((p / 1000).tolist(), [], np.asarray(t).tolist()); o = bpy.data.objects.new(nm, me); sc.collection.objects.link(o); return o


def heat(p, t, bones):
    """骨からの熱の伝わり方で決める重み（Blender の自動の重み）。"""
    o = mesh('heat', p, t); only = set(bones)
    for b in arm.data.bones: b.use_deform = b.name in only
    for x in bpy.data.objects: x.select_set(False)
    o.select_set(True); arm.select_set(True); bpy.context.view_layer.objects.active = arm; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    W = np.zeros((len(p), len(NAMES)), np.float32); gi = {g.index: NAMES.index(g.name) for g in o.vertex_groups}
    for v in o.data.vertices:
        for g in v.groups: W[v.index, gi[g.group]] = g.weight
    bad = W.sum(1) < 1e-3; print('自動の重み', len(p), '頂点、付かなかった', int(bad.sum())); bpy.data.objects.remove(o)
    for b in arm.data.bones: b.use_deform = True
    if bad.any(): q = p[~bad]; W[bad] = W[~bad][[np.argmin(((q - x) ** 2).sum(1)) for x in p[bad]]]
    return W / W.sum(1, keepdims=True)


def smooth(W, t, k):
    E = np.unique(np.sort(np.concatenate((t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]])), 1), axis=0); c = np.bincount(E.ravel(), minlength=len(W))[:, None]
    for _ in range(k): q = W.copy(); np.add.at(q, E[:, 0], W[E[:, 1]]); np.add.at(q, E[:, 1], W[E[:, 0]]); W = q / (c + 1)
    return W


# ---- 体（服の下に隠れている、見えない体）に重みを付けて、服へ写す ----
bpy.ops.wm.stl_import(filepath=f'{H}/out/under/under.stl'); u = bpy.context.object; md = u.modifiers.new('d', 'DECIMATE'); md.ratio = 9000 / len(u.data.polygons); me = bpy.data.meshes.new_from_object(u.evaluated_get(bpy.context.evaluated_depsgraph_get())); me.calc_loop_triangles()
up = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', up); up = up.reshape(-1, 3).astype(float); ut = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('vertices', ut); ut = ut.reshape(-1, 3); bpy.data.objects.remove(u)
body = ['pelvis', 'spine_01', 'spine_02', 'spine_03', 'neck_01'] + [f'{b}_{s}' for b in ('clavicle', 'upperarm', 'lowerarm', 'hand', 'thigh', 'calf', 'foot') for s in 'lr']
UW = smooth(heat(up, ut, body), ut, 4); bv = BVHTree.FromPolygons([Vector(x) for x in up], [tuple(x) for x in ut.tolist()]); I = {n: i for i, n in enumerate(NAMES)}


def from_body(p):
    W = np.empty((len(p), len(NAMES)), np.float32)
    for i, q in enumerate(p):
        loc, _, f, _ = bv.find_nearest(Vector(q)); v = up[ut[f]]; T = np.stack((v[1] - v[0], v[2] - v[0]), 1); w = np.linalg.lstsq(T, np.array(loc) - v[0], rcond=None)[0]; w = np.clip((1 - w.sum(), *w), 0, 1); W[i] = (w / w.sum()) @ UW[ut[f]]
    return W


def move(W, a, b, w=1.):
    """骨 a の重みを、w の割合だけ骨 b へ移す。"""
    k = W[:, I[a]] * w; W[:, I[a]] -= k; W[:, I[b]] += k


def weights(nm, p, t):
    W = np.zeros((len(p), len(NAMES)), np.float32); x, y, z = p.T; s = nm[-1]
    if nm in ('hair', 'cards') or nm.startswith('eye'): W[:, I['head']] = 1
    elif nm == 'head':
        h = sm(-45, 25, z - 1535 - .30 * y); n_ = sm(-35, 25, z - 1480 - .32 * (y + 25)); W[:, I['head']] = h; W[:, I['neck_01']] = (1 - h) * n_; W[:, I['spine_03']] = (1 - h) * (1 - n_)
    elif nm.startswith('hand'):
        W = heat(p, t, [f'hand_{s}'] + [f'{f}_0{i}_{s}' for f in ('thumb', 'index', 'middle', 'ring', 'pinky') for i in (1, 2, 3)]); W = smooth(W, t, 1); k = sm(716, 690, np.abs(x)); W *= (1 - k)[:, None]; W[:, I[f'lowerarm_{s}']] += k
    elif nm.startswith(('shoe', 'foot')):
        k = sm(-112, -158, y) * sm(95, 60, z); c = sm(84, 128, z); W[:, I[f'ball_{s}']] = k * (1 - c); W[:, I[f'foot_{s}']] = (1 - k) * (1 - c); W[:, I[f'calf_{s}']] = c
    else:
        W = from_body(p); W = smooth(W, t, 3)
        for s in 'lr':
            if nm == 'pants': move(W, f'foot_{s}', f'calf_{s}')
            else: move(W, f'hand_{s}', f'lowerarm_{s}')                                       # そで口は、手首を曲げても腕に付いていく
        if nm == 'shirt':
            for b in ('thigh_l', 'thigh_r'): move(W, b, 'pelvis', .45)
    W[W < .015] = 0; k = np.argsort(-W, 1)[:, 4:]; np.put_along_axis(W, k, 0, 1); return W / W.sum(1, keepdims=True)


# ---- 素材ごとに 1 つのメッシュへ ----
G = {}
for nm, mt, p, n, uv, t, ao in assemble.parts(): G.setdefault((mt, nm[-2:] if mt in ('Shoes', 'Feet') else ''), []).append((nm, p, n, uv, t, weights(nm, p, t), ao))   # 靴と素足は、片足ずつ見せられるように左右で分ける
objs = []; tot = 0
for (mt, sd), L in G.items():
    P = np.concatenate([l[1] for l in L]); N = np.concatenate([l[2] for l in L]); UV = np.concatenate([l[3] for l in L]); W = np.concatenate([l[5] for l in L]); b = np.cumsum([0] + [len(l[1]) for l in L]); T = np.concatenate([l[4] + k for l, k in zip(L, b)])
    o = mesh(f'LabPerson_{mt.lower()}{sd}', P, T); me = o.data; q = me.uv_layers.new(name='UVMap'); q.data.foreach_set('uv', UV.astype(np.float32).ravel()); me.polygons.foreach_set('use_smooth', [True] * len(T)); N = N / np.linalg.norm(N, axis=1, keepdims=True); me.normals_split_custom_set_from_vertices(N.tolist()); me.materials.append(bpy.data.materials.get(mn := f"LabPerson_{'Skin' if mt == 'Feet' else mt}") or bpy.data.materials.new(mn))
    A = np.concatenate([l[6] for l in L]); me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', np.stack((A, A, A, np.ones_like(A)), 1).astype(np.float32).ravel())          # 服の口の奥の陰り（PartLit が頂点の色から読む）
    if mt == 'Clothes':                                                              # ズボンのすそを長ぐつの中に入れる変形（左右別）
        leg = np.concatenate([np.full(len(l[1]), l[0] == 'pants') for l in L]); o.shape_key_add(name='Basis'); ax = np.array([(193, -11, 88), (152.7, -21.7, 506.6)])
        for nm_, s in (('TuckL', 1), ('TuckR', -1)):
            key = o.shape_key_add(name=nm_); f = (P[:, 2] - 88) / 418.6; c = np.stack((s * (ax[0, 0] + (ax[1, 0] - ax[0, 0]) * f), ax[0, 1] + (ax[1, 1] - ax[0, 1]) * f), 1); v = P[:, :2] - c; r = np.linalg.norm(v, axis=1); w = sm(345, 285, P[:, 2]) * leg * (P[:, 0] * s > 0); r2 = r * (1 - w) + np.minimum(r, 36 + .10 * r) * w; Q = P.copy(); Q[:, :2] = c + v * (r2 / np.maximum(r, 1e-6))[:, None]; key.data.foreach_set('co', (Q / 1000).astype(np.float32).ravel())
    for j in np.where(W.sum(0) > 0)[0]:
        g = o.vertex_groups.new(name=NAMES[j])
        for v in np.where(W[:, j] > 0)[0]: g.add([int(v)], float(W[v, j]), 'REPLACE')
    m = o.modifiers.new('Armature', 'ARMATURE'); m.object = arm; o.parent = arm; objs.append(o); tot += len(T); print(o.name, len(P), '頂点', len(T), '三角形、いちばん下', round(P[:, 2].min(), 1), 'いちばん上', round(P[:, 2].max(), 1))
print('合計', tot, '三角形')
for x in bpy.data.objects: x.select_set(x in objs or x is arm)
bpy.context.view_layer.objects.active = arm; bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, path_mode='STRIP', embed_textures=False, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', mesh_smooth_type='OFF', add_leaf_bones=False, use_armature_deform_only=False, bake_anim=False, use_tspace=False)
bpy.ops.wm.save_as_mainfile(filepath=f'{H}/out/rig.blend'); print('書き出し', OUT, os.path.getsize(OUT))
