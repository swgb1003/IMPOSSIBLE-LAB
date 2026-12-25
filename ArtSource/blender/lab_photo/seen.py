# どこに立っても見えない三角形を探す：blender.exe -b out/room.blend -P seen.py  → out/seen.npz（物ごとに、0＝見えない、1＝1 階から見える、2＝2 階からだけ見える）
#   1 階の床と 2 階の通路に目を置き、三角形の中と 3 つの角の近くから目へ線を伸ばして、途中で何かに当たるかを調べる。
#   続けて、目から四方八方へ線を飛ばし、最初に当たった三角形も見えるとする（板の細いすき間から奥の大きな面が見える所。
#   三角形の側からの 4 点では見つからず、すき間から外の景色が透けていた）。
#   動かす物（アーム・扉）と透ける物（ガラス・葉）は、さえぎる物に入れない
import bpy, math, sys, time
import numpy as np
from mathutils.bvhtree import BVHTree
sys.path.insert(0, 'D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo')
from conf import W, RAIN
from kit import SETS, moving
rnd = np.random.default_rng(5)
eyes = []
for r, zs in ((1.25, (1.55, 1.95)), (1.8, (.4, 1.2, 1.65)), (2.7, (.35, 1.1, 1.6, 2.0)), (4.6, (.5, 1.2, 1.65)), (7.0, (.8, 1.65)), (9.7, (1.0, 1.7, 2.0)), (8.25, (4.7, 5.4, 5.75)), (9.6, (4.9, 5.5))):
    for j, z in enumerate(zs):
        n = 10 if r < 5 else 14
        for i in range(n):
            a = math.tau * (i + j / len(zs) + .13) / n
            if r > 7.8 and z < 3 and abs(math.degrees(a) % 360 - 90) < 16:      # ゲートの奥には入れない
                continue
            eyes.append((r * math.sin(a), r * math.cos(a), z))
if RAIN:                                # 実験場：床のほぼ全部を歩ける。トンネルは中ほどまで
    eyes = []
    for x, y in [(0, -4.5)] * 3 + [(x, y) for x in (-5.4, -2.7, 0, 2.7, 5.2, 7.6) for y in (-10, -7.4, -4.8, -2.2, .6, 3.2, 5.8)] + [(x, y) for x in (-2.4, 0, 2.4) for y in (9.5, 13, 16)]:
        for z in (.45, 1.15, 1.6, 1.95):
            eyes.append((x + rnd.uniform(-.7, .7), y + rnd.uniform(-.7, .7), z))
eyes = np.array(eyes)[rnd.permutation(len(eyes))]
eyes = eyes[np.argsort(eyes[:, 2] > 3, kind='stable')]      # 1 階を先に調べる
N1 = int((eyes[:, 2] < 3).sum())
objs, V, T, base = {}, [], [], 0
own = []                                                    # さえぎる三角形が、どの物の何番か
for o in bpy.data.objects:
    if o.type != 'MESH':
        continue
    me = o.data; me.calc_loop_triangles(); n = len(me.loop_triangles)
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3).astype(float)
    tri = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get('vertices', tri); tri = tri.reshape(-1, 3)
    mi = np.empty(n, np.int32); me.loop_triangles.foreach_get('material_index', mi)
    names = SETS.get(o.name, [o.name])
    alpha = o.name.startswith('ph_') and any(x.type == 'BSDF_PRINCIPLED' and x.inputs['Alpha'].links for x in o.data.materials[0].node_tree.nodes)
    block = np.ones(n, bool)
    if o.name in ('glass', 'window', 'sky') or alpha:
        block[:] = False
    if moving(o.name):
        block[:] = False
    if not (o.name in ('glass', 'window', 'sky') or alpha):
        objs[o.name] = (co, tri)
    V.append(co); T.append(tri[block] + base); base += len(co)
    own += [(o.name, k) for k in np.flatnonzero(block).tolist()]
tree = BVHTree.FromPolygons(np.concatenate(V).tolist(), np.concatenate(T).tolist(), all_triangles=True)
out = {}
for name, (co, tri) in objs.items():
    t0 = time.time()
    p = co[tri]; nrm = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]); ln = np.linalg.norm(nrm, axis=1); nrm /= np.maximum(ln, 1e-12)[:, None]
    c = p.mean(1)
    pts = np.stack([c] + [c * .15 + p[:, k] * .85 for k in range(3)], 1) + nrm[:, None] * 4e-4
    two = name.startswith('ph_')                 # 小物は面の向きを信用しない
    ok = np.zeros(len(tri), np.uint8)
    front = np.einsum('ij,kj->ik', nrm, eyes) - np.einsum('ij,ij->i', nrm, c)[:, None] > 1e-3
    cast = tree.ray_cast
    for i in range(len(tri)):
        if ln[i] < 1e-12:
            continue
        every = list(range(len(eyes))) if two else np.flatnonzero(front[i]).tolist()
        for floor in (1, 2):
            ks = [k for k in every if (k < N1) == (floor == 1)]
            for q in range(4):
                x = pts[i, q]
                if two:
                    x = x - nrm[i] * 4e-4
                for k in ks:
                    d = eyes[k] - x; L = math.sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]); d = d / L
                    if cast(x + d * 1e-3 if two else x, d, L)[0] is None:
                        ok[i] = floor
                        break
                if ok[i]:
                    break
            if ok[i]:
                break
    out[name] = ok
    print('@@seen', name, len(ok), '→ 1 階', int((ok == 1).sum()), '2 階だけ', int((ok == 2).sum()), f'{time.time() - t0:.0f} 秒', flush=True)
t0, new, RAYS = time.time(), {}, 24000
cast = tree.ray_cast
for k in range(len(eyes)):
    d = rnd.normal(size=(RAYS, 3)); d /= np.linalg.norm(d, axis=1)[:, None]
    e, v = eyes[k].tolist(), 1 if k < N1 else 2
    for q in d.tolist():
        i = cast(e, q, 60)[2]
        if i is not None:
            nm, j = own[i]
            if nm in out and not out[nm][j]:
                out[nm][j] = v; new[nm] = new.get(nm, 0) + 1
            elif nm in out and v < out[nm][j]:
                out[nm][j] = v
print('@@seen 目から飛ばした線で見つけた面', new, f'{time.time() - t0:.0f} 秒', flush=True)
np.savez_compressed(W + 'seen.npz', **out)
