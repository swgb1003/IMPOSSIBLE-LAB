# 人の組み立て 1：細かい形（3D Builds と布の計算）から、Quest 用の軽い形・UV・焼き込みの画像を作る（2026-12-25）
# blender -b --factory-startup -P prep.py -- [skin cloth hair shoes]   → out/low/*.npz（頂点・UV・三角形）と out/bake/*.npy
import bpy, bmesh, sys, os, math, time
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H)
PK = os.path.join(H, '..', 'part_kit')
import hair as HR
want = sys.argv[sys.argv.index('--') + 1:] or ['skin', 'cloth', 'hair', 'cards', 'shoes']
for d in ('low', 'bake'): os.makedirs(f'{H}/out/{d}', exist_ok=True)
HEAD = np.array((0, -55, 1635.))                  # 頭の原点（目の高さ）の、体の中での位置（mm）
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 16
prefs = bpy.context.preferences.addons['cycles'].preferences
for t in ('OPTIX', 'CUDA', 'HIP', 'ONEAPI'):
    try:
        prefs.compute_device_type = t; prefs.get_devices()
        if any(d.type == t for d in prefs.devices):
            for d in prefs.devices: d.use = d.type == t
            sc.cycles.device = 'GPU'; print('GPU', t); break
    except TypeError: pass
t0 = time.time()


def arr(me, what='co'):
    p = np.empty(len(me.vertices) * 3, np.float32); (me.vertices if what == 'co' else me.vertex_normals).foreach_get('co' if what == 'co' else 'vector', p); return p.reshape(-1, 3).astype(float)


def mesh(name, p, tri):
    me = bpy.data.meshes.new(name); me.from_pydata(np.asarray(p).tolist(), [], np.asarray(tri).tolist()); me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); me.update()
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); return o


def stl(nm, off=(0, 0, 0)):
    bpy.ops.wm.stl_import(filepath=f'{H}/out/{nm}/{nm}.stl'); o = bpy.context.object; o.name = nm + '_high'
    o.data.transform(Matrix.Translation(Vector(off))); o.data.polygons.foreach_set('use_smooth', [True] * len(o.data.polygons)); return o


def reduce(o, tris, name, sym=False):
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, tris / sum(len(p.vertices) - 2 for p in o.data.polygons)); m.use_collapse_triangulate = True
    if sym: m.use_symmetry = True; m.symmetry_axis = 'X'
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear()
    me.name = name; q = bpy.data.objects.new(name, me); sc.collection.objects.link(q); me.materials.clear(); me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); return q


def only(o):
    for x in bpy.data.objects: x.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active = o


def drop(o, keep):
    """keep(面の中心) が偽の面を外す。"""
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if not keep(f.calc_center_median())], context='FACES'); bm.to_mesh(o.data); bm.free()


def smart(o, margin=.004, angle=66):
    only(o); o.data.uv_layers.new(name='UVMap') if not o.data.uv_layers else None
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=margin, area_weight=.2); bpy.ops.object.mode_set(mode='OBJECT')


def pack(objs, margin=.004, scales=None):
    for x in bpy.data.objects: x.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.average_islands_scale()
    if scales:                                                                  # あまり見えない部位は、画像の中で小さくする
        bpy.ops.object.mode_set(mode='OBJECT')
        for o, k in zip(objs, scales): scale_uv(o, k)
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, rotate_method='ANY', shape_method='CONCAVE', margin=margin); bpy.ops.object.mode_set(mode='OBJECT')


def uvs(o):
    u = np.empty(len(o.data.loops) * 2, np.float32); o.data.uv_layers[0].data.foreach_get('uv', u); return u.reshape(-1, 2)


def scale_uv(o, k):
    u = uvs(o); o.data.uv_layers[0].data.foreach_set('uv', (u * k).ravel())


def emit(o, attr):
    """色の代わりに、面ごとの値（位置など）を光として出す材質。"""
    m = bpy.data.materials.new('emit'); nt = m.node_tree; nt.nodes.clear(); out = nt.nodes.new('ShaderNodeOutputMaterial'); e = nt.nodes.new('ShaderNodeEmission'); a = nt.nodes.new('ShaderNodeAttribute'); a.attribute_name = attr
    nt.links.new(a.outputs['Color'], e.inputs['Color']); nt.links.new(e.outputs[0], out.inputs[0]); o.data.materials.clear(); o.data.materials.append(m)


def plain(o):
    m = bpy.data.materials.new('plain'); o.data.materials.clear(); o.data.materials.append(m)


def attr(o, name, v):
    c = o.data.attributes.new(name, 'FLOAT_COLOR', 'POINT'); q = np.ones((len(v), 4), np.float32); q[:, :3] = v; c.data.foreach_set('color', q.ravel())


def cavity(p, n, tri, its, k):
    """出っ張り（+）とへこみ（−）。ならした面からのずれを k mm で割った値を 0〜1 に（0.5 が平ら）。"""
    E = np.unique(np.sort(np.concatenate([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]]), 1), axis=0); q = p.copy(); c = np.bincount(E.ravel(), minlength=len(p))[:, None]
    for _ in range(its):
        a = np.zeros_like(q); np.add.at(a, E[:, 0], q[E[:, 1]]); np.add.at(a, E[:, 1], q[E[:, 0]]); q = a / np.maximum(1, c)
    return np.clip(.5 + np.einsum('ij,ij->i', p - q, n) / k, 0, 1)


def tris_of(me):
    me.calc_loop_triangles(); t = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('vertices', t); return t.reshape(-1, 3)


def bake(lows, highs, size, kind, name, ext=4., samples=16, margin=0):
    img = bpy.data.images.new(name, size, size, float_buffer=True, alpha=True); img.colorspace_settings.name = 'Non-Color'; img.generated_color = (0, 0, 0, 0)
    px = np.zeros(size * size * 4, np.float32)
    for lo in lows:
        m = bpy.data.materials.new('t'); nt = m.node_tree; n = nt.nodes.new('ShaderNodeTexImage'); n.image = img; nt.nodes.active = n
        old = [s for s in lo.data.materials]; 
        if kind == 'EMIT' and not highs:
            m = lo.data.materials[0]; n = m.node_tree.nodes.new('ShaderNodeTexImage'); n.image = img; m.node_tree.nodes.active = n
        else: lo.data.materials.clear(); lo.data.materials.append(m)
        for x in bpy.data.objects: x.select_set(False)
        hs = highs[lo.name] if isinstance(highs, dict) else highs
        for x in bpy.data.objects: x.hide_render = x not in hs and x is not lo
        for h in hs: h.select_set(True)
        lo.select_set(True); bpy.context.view_layer.objects.active = lo
        sc.cycles.samples = samples
        bpy.ops.object.bake(type=kind, use_selected_to_active=bool(hs), cage_extrusion=ext, max_ray_distance=ext * 2.5, margin=margin, margin_type='EXTEND', use_clear=False, normal_space='TANGENT')
    img.pixels.foreach_get(px); a = px.reshape(size, size, 4)[::-1].copy(); np.save(f'{H}/out/bake/{name}.npy', a.astype(np.float32)); bpy.data.images.remove(img)
    print('bake', name, size, round(time.time() - t0), 's', flush=True)


def save(o, **extra):
    me = o.data; me.calc_loop_triangles(); t = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('loops', t)
    li = np.empty(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', li)
    np.savez(f'{H}/out/low/{o.name}.npz', p=arr(me), n=arr(me, 'n'), loopv=li, uv=uvs(o), tri=t.reshape(-1, 3), **extra); print('low', o.name, len(t) // 3, '三角形', flush=True)


def bary(o_rest, p_from, tri, vals, q):
    """q に一番近い面の、vals の補間。"""
    b = BVHTree.FromPolygons([Vector(x) for x in p_from], [tuple(x) for x in tri.tolist()]); out = np.empty((len(q), vals.shape[1]))
    for i, c in enumerate(q):
        loc, _, f, _ = b.find_nearest(Vector(c)); A, B, C = (p_from[k] for k in tri[f]); v0, v1, v2 = B - A, C - A, np.array(loc) - A
        d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1; dn = d00 * d11 - d01 * d01 or 1e-12; w1 = (d11 * d20 - d01 * d21) / dn; w2 = (d00 * d21 - d01 * d20) / dn
        out[i] = vals[tri[f][0]] * (1 - w1 - w2) + vals[tri[f][1]] * w1 + vals[tri[f][2]] * w2
    return out


# ================= 肌（頭・首・手・素足） =================
if 'skin' in want:
    hd = stl('head', HEAD); hl = stl('hand'); hf = stl('foot', (194, -85, 55))
    lo_h = reduce(hd, 6400, 'Head'); lo_l = reduce(hl, 1900, 'HandL'); lo_f = reduce(hf, 1300, 'FootL'); drop(lo_f, lambda c: c.z < 178)
    # 髪の下に深く入った頭皮・服の中の首は外す
    drop(lo_h, lambda c: c.z > 1418 and not all(HR.inside(np.array((c.x, c.y + dy, c.z)) - HEAD) for dy in (-16, 0, 16)) or (c.z - HEAD[2]) < 0 and c.z > 1418)
    drop(lo_l, lambda c: c.x > 652)
    smart(lo_h); smart(lo_l); smart(lo_f)
    pack([lo_h, lo_l, lo_f], .003, (1, 1, .55)); LS = [lo_h, lo_l, lo_f]
    for o in (hd, hl, hf): attr(o, 'pos', arr(o.data) / 1000); attr(o, 'cav', np.tile(cavity(arr(o.data), arr(o.data, 'n'), tris_of(o.data), 14, 1.6)[:, None], (1, 3))); emit(o, 'pos')
    HS = {'Head': [hd], 'HandL': [hl], 'FootL': [hf]}
    for o in LS: save(o)
    bake(LS, HS, 2048, 'EMIT', 'skin_pos', 3, 1)
    for o in (hd, hl, hf): emit(o, 'cav')
    bake(LS, HS, 2048, 'EMIT', 'skin_cav', 3, 4)
    bake(LS, HS, 2048, 'NORMAL', 'skin_nrm', 3, 8)
    bake(LS, HS, 2048, 'AO', 'skin_ao', 3, 48)
    for o in [hd, hl, hf] + LS: bpy.data.objects.remove(o)

# ================= 服 =================
if 'cloth' in want:
    lows, HS = [], {}
    for nm, name, tris in (('shirt', 'Shirt', 5200), ('pants', 'Pants', 3600)):
        z = np.load(f'{H}/out/{nm}/sim.npz'); p, rest, tri = z['p'] * 1000, z['rest'] * 1000, z['tri']
        hi = mesh(nm + '_high', p, tri); attr(hi, 'rest', rest / 1000); attr(hi, 'cav', np.tile(cavity(p, arr(hi.data, 'n'), tri, 12, 30)[:, None], (1, 3))); hi.modifiers.new('s', 'SUBSURF').render_levels = 1; hi.modifiers['s'].levels = 1
        base = mesh('tmp', p, tri); lo = reduce(base, tris, name); bpy.data.objects.remove(base)
        if nm == 'pants': drop(lo, lambda c: c.z < 936)
        q = arr(lo.data); r = bary(None, p, tri, rest, q)
        # 前と後ろの 2 枚に分けて、しわの無い形のまま開く（本物の服の型紙と同じ）
        me = lo.data; me.vertices.foreach_set('co', r.astype(np.float32).ravel()); me.update()
        cy = lambda c: (-13 if abs(c[0]) > 230 else 4 - 17 * max(0, (abs(c[0]) - 150) / 80)) if nm == 'shirt' else (np.interp(c[2], (100, 240, 530, 740, 900), (-9, -6, -16, 0, 8)))
        front = [f.center[1] < cy(f.center) for f in me.polygons]
        me.uv_layers.new(name='UVMap'); bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
        for _ in range(3):                                                    # 境目のぎざぎざを減らす
            front = [sum(front[g.index] for e in f.edges for g in e.link_faces if g != f) >= 2 if sum(1 for e in f.edges for g in e.link_faces if g != f) == 3 else front[f.index] for f in bm.faces]
        def sheet(f):                                                         # 型紙：前・後ろ × 左右の袖・胴（ズボンは左右の脚）
            c = f.calc_center_median(); s_ = (2 if c.x > 176 else 1 if c.x < -176 else 0) if nm == 'shirt' else int(c.x > 0); return s_ * 2 + int(bool(front[f.index]))
        for e in bm.edges: e.seam = len(e.link_faces) == 2 and sheet(e.link_faces[0]) != sheet(e.link_faces[1])
        bm.to_mesh(me); bm.free(); only(lo)
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=.003); bpy.ops.object.mode_set(mode='OBJECT')
        me.vertices.foreach_set('co', q.astype(np.float32).ravel()); me.update()
        lows.append((lo, r)); HS[name] = [hi]; emit(hi, 'rest')
    pack([o for o, _ in lows], .003)
    for o, r in lows: save(o, rest=r)
    L = [o for o, _ in lows]
    bake(L, HS, 2048, 'EMIT', 'cloth_rest', 14, 1)
    for v in HS.values(): emit(v[0], 'cav')
    bake(L, HS, 2048, 'EMIT', 'cloth_cav', 14, 4)
    bake(L, HS, 2048, 'NORMAL', 'cloth_nrm', 14, 8)
    bake(L, HS, 2048, 'AO', 'cloth_ao', 14, 48)
    for o in L + [h for v in HS.values() for h in v]: bpy.data.objects.remove(o)

# ================= 靴（部品のスニーカーと同じ形。片方だけ焼き、左右で使う） =================
if 'shoes' in want:
    import json
    kits = json.load(open(f'{PK}/out/kits.json', encoding='utf-8')); info = kits['kits']['KIT_shoe_box']; z = np.load(f'{PK}/out/KIT_shoe_box/mesh.npz')
    col = {'white': (.80, .80, .78), 'gray': (.34, .36, .39), 'cloth': (.045, .055, .075), 'metal': (.6, .6, .6), 'rubber': (.05, .05, .055), 'blue': (.045, .075, .12), 'dark': (.05, .06, .07)}
    P_, T_, K_, b = [], [], [], 0
    for name, mk in info['mats'].items():
        p, t = z[f"{name or '_'}|p"], z[f"{name or '_'}|t"]; P_.append(p); T_.append(t + b); K_.append(np.tile(col[mk], (len(p), 1))); b += len(p)
    hi = mesh('shoe_high', np.concatenate(P_), np.concatenate(T_)); attr(hi, 'col', np.concatenate(K_)); attr(hi, 'pos', np.concatenate(P_) / 1000)
    hi.data.normals_split_custom_set_from_vertices(np.concatenate([z[f"{n or '_'}|n"] for n in info['mats']]).tolist())
    lo = reduce(hi, 3400, 'Shoe'); drop(lo, lambda c: not (abs(c.x) < 30 and -60 < c.y < 112 and c.z < 8 and c.z > -42)); smart(lo, .006); pack([lo], .005); save(lo)
    emit(hi, 'col'); bake([lo], [hi], 1024, 'EMIT', 'shoe_col', 2.5, 4)
    emit(hi, 'pos'); bake([lo], [hi], 1024, 'EMIT', 'shoe_pos', 2.5, 1)
    bake([lo], [hi], 1024, 'NORMAL', 'shoe_nrm', 2.5, 8); bake([lo], [hi], 1024, 'AO', 'shoe_ao', 2.5, 48)
    bpy.data.objects.remove(hi); bpy.data.objects.remove(lo)

# ================= 髪（毛束の形の上に、毛の筋を 1 本ずつ立てて焼く） =================
if 'hair' in want:
    cap = stl('hair', HEAD); p = arr(cap.data); nn = arr(cap.data, 'n'); me = cap.data
    me.calc_loop_triangles(); tri = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('vertices', tri); tri = tri.reshape(-1, 3)
    bv = BVHTree.FromPolygons([Vector(x) for x in p], [tuple(x) for x in tri.tolist()])
    A, B, C = (p[tri[:, k]] for k in range(3)); fn = np.cross(B - A, C - A); ar = np.linalg.norm(fn, axis=1) / 2; ctr = (A + B + C) / 3
    out = np.einsum('ij,ij->i', fn, ctr - (HR.C0 + HEAD)) > 0                    # 外を向く面だけ
    rng = np.random.default_rng(4); w = ar * out; K = 26000; f = rng.choice(len(tri), K, p=w / w.sum()); r1, r2 = np.sqrt(rng.random(K)), rng.random(K)
    S = A[f] * (1 - r1)[:, None] + B[f] * (r1 * (1 - r2))[:, None] + C[f] * (r1 * r2)[:, None]
    PV, PT, PC, b = [], [], [], 0
    for i, s0 in enumerate(S):
        q = s0.copy(); path, nrm = [], []; t = HR.top(q - HEAD); Ln = (9 + 17 * t) * rng.uniform(.7, 1.25); lift_ = rng.uniform(.1, .9) * (1 + t); wig = rng.uniform(-.16, .16)
        for j in range(6):
            loc, m, _, _ = bv.find_nearest(Vector(q)); m = np.array(m); loc = np.array(loc)
            loc = loc if j < 3 else loc * (1 - .3 * (j - 2)) + q * (.3 * (j - 2))
            path.append(loc + m * (lift_ * (.35 + .65 * j / 5))); nrm.append(m); d = HR.flow(HR.scalp(loc - HEAD - HR.C0)); d = d - m * (d @ m); d /= max(1e-6, np.linalg.norm(d)); d = d * math.cos(wig) + np.cross(m, d) * math.sin(wig); q = loc + d * Ln / 5
        path = np.array(path); tan = np.gradient(path, axis=0); tan /= np.maximum(1e-6, np.linalg.norm(tan, axis=1))[:, None]; sd = np.cross(tan, np.array(nrm)); sd /= np.maximum(1e-6, np.linalg.norm(sd, axis=1))[:, None]; up = np.cross(sd, tan)
        rad = rng.uniform(.16, .3) * np.array((1, 1.1, 1.1, 1, .8, .15)); ring = [path + sd * (rad * 1.0)[:, None], path + up * (rad * .9)[:, None], path - sd * (rad * 1.0)[:, None]]
        PV.append(np.stack(ring, 1).reshape(-1, 3)); PC.append(np.full((18, 3), rng.uniform(.55, 1.5)))
        for j in range(5):
            for k in range(2): a0 = b + j * 3 + k; PT += [(a0, a0 + 4, a0 + 1), (a0, a0 + 3, a0 + 4)]
        b += 18
    st = mesh('strands', np.concatenate(PV), PT); attr(st, 'col', np.concatenate(PC)); attr(cap, 'col', np.full((len(p), 3), .5)); print('strands', K, round(time.time() - t0), 's', flush=True)
    ax = (HR.CROWN - HR.C0) / np.linalg.norm(HR.CROWN - HR.C0); e1 = np.array((1., 0, 0)); e1 = e1 - ax * (e1 @ ax); e1 /= np.linalg.norm(e1); e2 = np.cross(ax, e1)
    NT, NF, TM = 46, 108, math.radians(142); V, UVv, ok = [], [], []; O = Vector(HR.C0 + HEAD)
    for a_ in range(NT + 1):
        for b_ in range(NF):
            th, ph = TM * a_ / NT, 2 * math.pi * (b_ + .5 * (a_ % 2)) / NF; d = ax * math.cos(th) + (e1 * math.cos(ph) + e2 * math.sin(ph)) * math.sin(th)
            sk = np.linalg.norm(HR.scalp(d) - HR.C0); hit = bv.ray_cast(O + Vector(d) * 170, -Vector(d), 170 - sk - .5); h_ = hit[0] is not None
            r_ = (hit[0] - O).length if h_ else sk + 2.; V.append(d * r_); ok.append(h_); UVv.append((.5 + .49 * th / TM * math.cos(ph), .5 + .49 * th / TM * math.sin(ph)))
    V, UVv, ok = np.array(V), np.array(UVv), np.array(ok); R_ = np.linalg.norm(V, axis=1).reshape(NT + 1, NF); okg = ok.reshape(NT + 1, NF)
    for _ in range(3):                                                            # 髪の外側は、隣の髪の高さへ寄せる（毛先が急に落ちないように）
        nb = (np.roll(R_, 1, 1) + np.roll(R_, -1, 1) + np.vstack((R_[:1], R_[:-1])) + np.vstack((R_[1:], R_[-1:]))) / 4; R_ = np.where(okg, R_ * .75 + nb * .25, np.maximum(R_, nb - .4))
    V = V / np.linalg.norm(V, axis=1)[:, None] * R_.reshape(-1, 1) + np.array(O); F = []
    near = okg | np.roll(okg, 1, 1) | np.roll(okg, -1, 1) | np.vstack((okg[:1], okg[:-1])) | np.vstack((okg[1:], okg[-1:])); near = near.ravel()
    for a_ in range(NT):
        for b_ in range(NF):
            p0, p1, q0, q1 = a_ * NF + b_, a_ * NF + (b_ + 1) % NF, (a_ + 1) * NF + b_, (a_ + 1) * NF + (b_ + 1) % NF
            for f_ in (((p0, q0, p1), (p1, q0, q1)) if a_ % 2 == 0 else ((p0, q0, q1), (p0, q1, p1))):
                if all(near[list(f_)]) and any(ok[list(f_)]): F.append(f_)
    F = np.array(F); g_ = mesh('grid', V, F); ul = g_.data.uv_layers.new(name='UVMap'); ul.data.foreach_set('uv', UVv[F.ravel()].astype(np.float32).ravel())
    bmd = g_.data; nz = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); 
    if np.mean(np.einsum('ij,ij->i', nz, V[F[:, 0]] - np.array(O)) > 0) < .5: bmd.flip_normals()
    only(g_); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.delete_loose(); bpy.ops.object.mode_set(mode='OBJECT')
    lo = reduce(g_, 3000, 'Hair'); bpy.data.objects.remove(g_); save(lo)
    attr(cap, 'cav', np.tile(cavity(p, nn, tri, 20, 5)[:, None], (1, 3))); emit(cap, 'cav'); bake([lo], [cap], 1024, 'EMIT', 'hair_cav', 5, 8)
    emit(cap, 'col'); emit(st, 'col'); bake([lo], [cap, st], 1024, 'EMIT', 'hair_col', 5, 16); bake([lo], [cap, st], 1024, 'EMIT', 'hair_alpha', 5, 16)
    plain(cap); plain(st); bake([lo], [cap, st], 1024, 'NORMAL', 'hair_nrm', 5, 16); bake([lo], [cap, st], 1024, 'AO', 'hair_ao', 5, 48)
    attr(cap, 'pos', p / 1000); emit(cap, 'pos'); bake([lo], [cap], 1024, 'EMIT', 'hair_pos', 5, 1)

# ================= 毛束の板（髪のかたまりの上に重ねる、毛先が 1 本ずつ見える薄い板）と、まつげ =================
if 'cards' in want:
    cap = stl('hair', HEAD); p = arr(cap.data); me = cap.data; me.calc_loop_triangles(); tri = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('vertices', tri); tri = tri.reshape(-1, 3)
    bv = BVHTree.FromPolygons([Vector(x) for x in p], [tuple(x) for x in tri.tolist()]); O = Vector(HR.C0 + HEAD); R = np.random.default_rng(9)

    def surf(q):                                                                  # q の向きの、髪の表面までの距離（髪が無ければ None）と頭皮までの距離
        d = q - HR.C0; d = d / np.linalg.norm(d); sk = np.linalg.norm(HR.scalp(d) - HR.C0); hit = bv.ray_cast(O + Vector(d) * 170, -Vector(d), 170 - sk - .5); return d, ((hit[0] - O).length if hit[0] is not None else None), sk

    k = 900; ga = math.pi * (3 - math.sqrt(5)); V, N_, UV, F, b, cnt = [], [], [], [], 0, 0
    for i in range(k):
        z = 1 - 2 * (i + .5) / k; r = math.sqrt(1 - z * z); q0 = HR.scalp((r * math.cos(i * ga), r * math.sin(i * ga), z)) + R.normal(0, 2.2, 3); t = HR.top(q0)
        if not HR.inside(q0) or t < .10: continue
        front = max(0, min(1, (-q0[1] + 5) / 70)) * t
        L = (17 + 27 * t + 8 * front) * R.uniform(.82, 1.2) + front * R.uniform(-9, 11); W = (7.6 + 4.4 * t) * R.uniform(.8, 1.2); tw = R.uniform(-.34, .34); q = q0.copy(); path, nr = [], []; last = None; roll = R.uniform(-.35, .35)
        lift_ = R.uniform(.6, 2.6) * (.45 + .8 * t); n_ = 6; vel = None
        for j in range(n_):
            f = j / (n_ - 1); d, h, sk = surf(q)
            if h is None: h = max(sk + 3.2, (last or sk + 5) - 1.2)
            last = h if last is None else max(h, last - 2.4) if h < last else min(h, last + 2.6)
            c = HR.C0 + d * (last + (-1.6 + (1.6 + lift_) * math.sin(math.pi * min(.62, .1 + f * .62)))); path.append(c); nr.append(d)
            m = d; g = HR.flow(HR.scalp(d)); g = g * math.cos(tw * f) + np.cross(m, g) * math.sin(tw * f); q = c + g * L / (n_ - 1)
        path, nr = np.array(path), np.array(nr); tan = np.gradient(path, axis=0); tan /= np.linalg.norm(tan, axis=1)[:, None]; sd = np.cross(tan, nr); sd /= np.linalg.norm(sd, axis=1)[:, None]; up = np.cross(sd, tan)
        cell = int(R.integers(0, 16)); u0, v0 = (cell % 8) / 8, .125 + .4375 * (cell // 8); flip = R.random() < .5
        for j in range(n_):
            f = j / (n_ - 1); s_ = sd[j] * math.cos(roll) + up[j] * math.sin(roll); hw = W / 2 * (.8 + .35 * math.sin(math.pi * f))
            for e in (-1, 1):
                V.append(path[j] + s_ * hw * e - nr[j] * .5 + HEAD); m = nr[j] + s_ * e * .13 - tan[j] * .1; N_.append(m / np.linalg.norm(m)); UV.append((u0 + (.5 + .47 * e * (-1 if flip else 1)) / 8, v0 + .4375 * (.985 - .97 * f)))
        for j in range(n_ - 1): a0 = b + j * 2; F += [(a0, a0 + 1, a0 + 3), (a0, a0 + 3, a0 + 2)]
        b += n_ * 2; cnt += 1
    V, N_, F = np.array(V), np.array(N_), np.array(F); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); bad = np.einsum('ij,ij->i', fn, N_[F[:, 0]]) < 0; F[bad] = F[bad][:, ::-1]
    print('毛束の板', cnt, '枚', len(F), '三角形')
    # まつげ：まぶたのふちに沿った細い板（上は長く反らせ、下は短い）
    for s_ in (-1, 1):
        for hi_, es, zs_, ln, dz_, v0 in ((1, (-13.6, -10.5, -7, -4, 0, 3, 6.5, 9.5, 12.5, 14.9), (-1.0, 2, 3.5, 4.4, 4.7, 4.5, 3.7, 2.6, 1.0, -.6), 6.4, .62, 0.), (0, (-9, -6, -3, 0, 3, 6, 9, 11.5, 14), (-4.5, -4.9, -5.2, -5.4, -5.2, -4.7, -3.6, -2.4, -.8), 3.2, -.55, .0625)):
            Q = []
            for e, z_ in zip(es, zs_):
                y_ = -math.sqrt(max(4, 13.9 ** 2 - (e * .93) ** 2 - z_ ** 2)); o_ = np.array((e * .035, -1, 0)) if hi_ else np.array((e * .02, -1, 0)); o_ = np.array((e * .045, -.8, dz_)); o_ /= np.linalg.norm(o_); l_ = ln * (1 if hi_ else .8) * (.62 + .38 * math.sin(math.pi * (e + 15) / 34 + .25)); r0 = np.array((e, y_, z_ + (.25 if hi_ else -.2))); Q.append((r0, r0 + o_ * l_ * .55, r0 + o_ * l_ + np.array((0, 0, (1.3 if hi_ else -.3)))))
            V2, U2, F2 = [], [], []
            for j, row in enumerate(Q):
                for g in range(3): V2.append(row[g] * (s_, 1, 1) + HEAD + np.array((31.5 * s_, -73.5, 0))); U2.append((.004 + .992 * j / (len(Q) - 1), v0 + .0625 * (.04 + .92 * g / 2)))
            for j in range(len(Q) - 1):
                for g in range(2): a0 = j * 3 + g; F2 += [(a0, a0 + 3, a0 + 4), (a0, a0 + 4, a0 + 1)]
            V2 = np.array(V2); F2 = np.array(F2); F2 = F2 if (s_ > 0) == bool(hi_) else F2[:, ::-1]; V = np.concatenate((V, V2)); N_ = np.concatenate((N_, np.tile((0, -.86, .5), (len(V2), 1)))); UV += U2; F = np.concatenate((F, F2 + b)); b += len(V2)
    np.savez(f'{H}/out/low/Cards.npz', p=V, n=N_, loopv=np.arange(len(V)), uv=np.array(UV), tri=F); print('low Cards', len(F), '三角形')
print('終わり', round(time.time() - t0), 's')
