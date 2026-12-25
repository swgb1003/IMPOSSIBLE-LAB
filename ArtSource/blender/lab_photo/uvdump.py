# 光の画像の UV の三角形と、つながった島の番号、島の境目の辺を書き出す：blender.exe -b out/room_uv.blend -P uvdump.py → out/uv_<名前>.npz
import bpy, sys, numpy as np
sys.path.insert(0, 'D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo')
from conf import W, RES
for name in [n for n in RES if n != 'LM_floor']:
    me = bpy.data.objects[name].data
    n = len(me.loops)
    uv = np.empty(n * 2, np.float32); me.uv_layers['Lightmap'].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    vi = np.empty(n, np.int32); me.loops.foreach_get('vertex_index', vi)
    key = np.round(uv * 4096 * 8).astype(np.int64)
    _, k = np.unique(key[:, 0] * 10 ** 7 + key[:, 1], return_inverse=True)
    t = k.reshape(-1, 3)
    lab = np.arange(k.max() + 1)
    while True:                                 # 同じ点を分け合う三角形へ、小さい番号を広げる
        m = lab[t].min(1)
        new = lab.copy(); np.minimum.at(new, t.reshape(-1), np.repeat(m, 3)); new = new[new]
        if (new == lab).all():
            break
        lab = new
    _, isl = np.unique(lab[t[:, 0]], return_inverse=True)
    # 島の境目：隣り合う三角形で、向きがなめらかにつながっているのに島が分かれている辺（smooth.py stitch が明るさをそろえる）
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co)
    li = np.empty(n, np.int32); me.loops.foreach_get('vertex_index', li)
    _, li = np.unique(np.round(co.reshape(-1, 3)[li] * 20000).astype(np.int64), axis=0, return_inverse=True); li = li.reshape(-1, 3)   # 0.05 mm で同じ点とみなす
    no = np.empty(n * 3, np.float32); me.corner_normals.foreach_get('vector', no); no = no.reshape(-1, 3, 3)
    mi = np.empty(len(me.polygons), np.int32); me.polygons.foreach_get('material_index', mi)
    f = np.repeat(np.arange(len(li)), 3); a = np.tile([0, 1, 2], len(li)); b = (a + 1) % 3
    p, q = li[f, a], li[f, b]
    turn = p > q; a, b = np.where(turn, b, a), np.where(turn, a, b)
    key = np.minimum(p, q).astype(np.int64) * (li.max() + 1) + np.maximum(p, q)
    od = np.argsort(key, kind='stable'); i, j = od[:-1], od[1:]
    i, j = i[key[i] == key[j]], j[key[i] == key[j]]
    same = (np.einsum('ij,ij->i', no[f[i], a[i]], no[f[j], a[j]]) > .996) & (np.einsum('ij,ij->i', no[f[i], b[i]], no[f[j], b[j]]) > .996)
    used = lambda k: np.abs(uv.reshape(-1, 3, 2)[f[k]]).sum((1, 2)) > 0
    ok = same & (isl[f[i]] != isl[f[j]]) & (mi[f[i]] == mi[f[j]]) & used(i) & used(j)
    i, j = i[ok], j[ok]; U = uv.reshape(-1, 3, 2)
    seam = np.stack([np.stack([U[f[i], a[i]], U[f[i], b[i]]], 1), np.stack([U[f[j], a[j]], U[f[j], b[j]]], 1)], 1)      # [辺][両側][始点と終点][uv]
    print('@@seam', name, len(seam), '辺')
    np.savez_compressed(W + f'uv_{name[3:]}.npz', uv=U, isl=isl.astype(np.int32), seam=seam.astype(np.float32))
    print('@@uv', name, len(t), '三角形', isl.max() + 1, '島')
