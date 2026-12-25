# 光の画像の UV（Lightmap）を作る：blender.exe -b out/room.blend -P uv.py → out/room_uv.blend
#   どこに立っても見えない三角形（seen.py）には、光の画像の場所を割り当てない（見える所を細かくする）。
#   形は面のつながりで分ける：平らな面はそのまま写し、丸い面（ふちの丸み・筒）は切り開いて伸ばす。
#   中央の軸のまわりに丸い面（発明台と頭上の装置のふち）は、角度と断面の長さでまっすぐな帯に広げる（画素の並びが、ふちに沿う）。
#   （三角形ごとの向きで分けると、丸いふちの途中で島が斜めに切れて、明るさの境目がぎざぎざに見える）
import bpy, numpy as np, heapq, math, sys, time
sys.path.insert(0, 'D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo')
from conf import W, RES, GUESS, AXIS, FLOOR
seen = np.load(W + 'seen.npz')


def area2(q):
    a, b = q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]
    return np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]) / 2


def union(n, i, j):
    """つながった組の番号（0 から）。"""
    lab = np.arange(n)
    while True:
        m = np.minimum(lab[i], lab[j]); new = lab.copy()
        np.minimum.at(new, i, m); np.minimum.at(new, j, m)
        new = new[new]
        while (new[new] != new).any():
            new = new[new]
        if (new == lab).all():
            return np.unique(lab, return_inverse=True)[1]
        lab = new


def spread(c, n, N):
    """組ごとの、向きの平均と、そこからいちばん離れた向き（cos）。"""
    m = np.zeros((n, 3)); np.add.at(m, c, N); m /= np.maximum(1e-9, np.linalg.norm(m, axis=1))[:, None]
    lo = np.ones(n); np.minimum.at(lo, c, np.einsum('ij,ij->i', N, m[c]))
    return m, lo


def stretch(P, q):
    """三角形ごとの伸び（いちばん長く伸びた向き／短い向き）と、裏返っているか。"""
    e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]
    L = np.maximum(1e-9, np.linalg.norm(e1, axis=1)); x2 = np.einsum('ij,ij->i', e1, e2) / L
    y2 = np.sqrt(np.maximum(1e-18, np.einsum('ij,ij->i', e2, e2) - x2 * x2))
    a, b = (q[:, 1] - q[:, 0]) / L[:, None], None
    b = (q[:, 2] - q[:, 0] - a * x2[:, None]) / y2[:, None]
    s, d = (a * a).sum(1) + (b * b).sum(1), a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]
    r = np.sqrt(np.maximum(0, s * s - 4 * d * d))
    return np.sqrt((s + r) / np.maximum(1e-12, s - r)), d


def wrap(a):
    return (a + np.pi) % math.tau - np.pi


def lathe(P, no, g, n):
    """中央の軸のまわりに丸い面の組（g：三角形ごとの番号）を、まっすぐな帯にする。
    横＝角度 × 平均の半径、縦＝断面（半径と高さ）に沿った長さ。返り値：UV（m）、帯の番号、使えるか。"""
    q, use = np.zeros((len(P), 3, 2)), np.zeros(n, bool)
    r, th, ce = np.hypot(P[..., 0], P[..., 1]), np.arctan2(P[..., 1], P[..., 0]), P.mean(1)
    tc = np.arctan2(ce[:, 1], ce[:, 0]); lab = np.zeros(len(P), np.int64)
    od = np.argsort(g, kind='stable'); st = np.searchsorted(g[od], np.arange(n + 1))
    for k in range(n):
        t = od[st[k]:st[k + 1]]
        key = np.round(np.stack([r[t].reshape(-1), P[t][..., 2].reshape(-1)], 1) * 1e4).astype(np.int64)
        u, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.reshape(-1, 3); pt = u * 1e-4
        ed = np.unique(np.sort(np.concatenate([inv[:, [0, 1]], inv[:, [1, 2]], inv[:, [0, 2]]]), 1), axis=0); ed = ed[ed[:, 0] != ed[:, 1]]
        if not len(ed):
            continue
        # 断面でなめらかに続く点どうし（つなぐ向きが、両方の面の向きと垂直に近い）もつなぐ
        nr = np.stack([(no[t][..., 0] * P[t][..., 0] + no[t][..., 1] * P[t][..., 1]) / r[t], no[t][..., 2]], -1).reshape(-1, 2)
        m = np.zeros((len(u), 2)); np.add.at(m, inv.reshape(-1), nr); m /= np.maximum(1e-9, np.linalg.norm(m, axis=1))[:, None]
        if len(u) < 900:
            v = pt[None] - pt[:, None]; L = np.linalg.norm(v, axis=2); a = np.abs(np.einsum('ijk,ik->ij', v, m)); b = np.abs(np.einsum('ijk,jk->ij', v, m))
            i, j = np.nonzero((L > 0) & (a < .3 * L) & (b < .3 * L) & (np.einsum('ik,jk->ij', m, m) > .75)); k_ = i < j
            ed = np.unique(np.concatenate([ed, np.stack([i[k_], j[k_]], 1)]), axis=0)
        near = [[] for _ in u]
        for (i, j), d in zip(ed.tolist(), np.linalg.norm(pt[ed[:, 0]] - pt[ed[:, 1]], axis=1).tolist()):
            near[i].append((j, d)); near[j].append((i, d))

        def walk(a):
            D = np.full(len(u), np.inf); D[a] = 0; h = [(0., a)]
            while h:
                d, i = heapq.heappop(h)
                if d > D[i]:
                    continue
                for j, w in near[i]:
                    if d + w < D[j]:
                        D[j] = d + w; heapq.heappush(h, (d + w, j))
            return D

        s = walk(int(np.argmax(np.where(np.isfinite(walk(0)), walk(0), -1))))
        if not np.isfinite(s).all():
            continue
        o = np.argsort(s); step = np.linalg.norm(np.diff(pt[o], axis=0), axis=1)
        if (step > np.diff(s[o]) * 1.6 + 6e-4).any():       # 断面が輪になっている（折り重なる）
            continue
        z = np.exp(1j * tc[t]).mean(); base = np.angle(z); d = wrap(tc[t] - base)
        if np.abs(d).max() > .95:                       # 長い輪は 90 度ずつに分ける
            lab[t] = np.floor((d + np.pi) / (math.pi / 2 + 1e-9)).astype(np.int64)
        q[t, :, 0] = (d[:, None] + wrap(th[t] - tc[t][:, None])) * r[t].mean(); q[t, :, 1] = s[inv]
        use[k] = True
    return q, lab, use


for name, res in RES.items():
    t0 = time.time()
    o = bpy.data.objects[name]
    me = o.data
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True); bpy.context.view_layer.objects.active = o
    uv = me.uv_layers.get('Lightmap') or me.uv_layers.new(name='Lightmap')
    me.uv_layers.active = uv
    n = len(me.loops)
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3).astype(float)
    li = np.empty(n, np.int32); me.loops.foreach_get('vertex_index', li)
    if name == 'LM_floor':          # 床と床の格子は上から写すだけ（1 画素 1.1 cm）
        uv.data.foreach_set('uv', ((co[li][:, :2] - FLOOR[:2]) / FLOOR[2:]).astype(np.float32).reshape(-1))
        print('@@uv', name, round(res / FLOOR[2], 1), 'px/m')
        continue
    tri = li.reshape(-1, 3); T = len(tri)
    vis = seen[name] > 0
    w = np.empty(T, np.float32); me.attributes['lm_weight'].data.foreach_get('value', w)
    no = np.empty(n * 3, np.float32); me.corner_normals.foreach_get('vector', no); no = no.reshape(-1, 3, 3).astype(float)
    P = co[tri]; fn = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); ar = np.linalg.norm(fn, axis=1); fn /= np.maximum(1e-15, ar)[:, None]; ar /= 2
    flat = (np.abs(no - no[:, [1, 2, 0]]).max((1, 2)) < 2e-3)
    # ---- 隣り合う三角形
    f = np.repeat(np.arange(T), 3); a = np.tile([0, 1, 2], T); b = (a + 1) % 3
    p, q = tri[f, a], tri[f, b]; turn = p > q; a, b = np.where(turn, b, a), np.where(turn, a, b)
    key = np.minimum(p, q).astype(np.int64) * len(co) + np.maximum(p, q)
    od = np.argsort(key, kind='stable'); i, j = od[:-1], od[1:]; k = key[i] == key[j]; i, j = i[k], j[k]
    fi, fj = f[i], f[j]
    ok = vis[fi] & vis[fj]
    smooth = ok & (np.einsum('ij,ij->i', no[fi, a[i]], no[fj, a[j]]) > .9995) & (np.einsum('ij,ij->i', no[fi, b[i]], no[fj, b[j]]) > .9995)
    link = smooth & (flat[fi] == flat[fj])
    # ---- 中央の軸のまわりに丸い面
    q3 = np.zeros((T, 3, 2)); band = np.zeros(T, bool); blab = np.zeros(T, np.int64)
    if name in AXIS:
        rr = np.hypot(P[..., 0], P[..., 1])
        rev = vis & ~flat & (rr.min(1) > .3) & (np.abs((P[..., 0] * no[..., 1] - P[..., 1] * no[..., 0]) / np.maximum(1e-6, rr)).max(1) < .03)
        ri = np.flatnonzero(rev); inv = np.full(T, -1); inv[ri] = np.arange(len(ri))
        k = link & rev[fi] & rev[fj]; g = union(len(ri), inv[fi[k]], inv[fj[k]]); n_ = g.max() + 1
        qq, lab, use = lathe(P[ri], no[ri], g, n_)
        st, _ = stretch(P[ri], qq); worst = np.bincount(g, ar[ri] * (st > 1.8), n_) / np.bincount(g, ar[ri], n_); use &= worst < .02
        k = use[g]; q3[ri[k]] = qq[k]; band[ri[k]] = True; blab[ri[k]] = g[k] * 8 + lab[k]
        link &= ~band[fi] & ~band[fj]
        print('@@bands', name, '丸い面', len(ri), '組', n_, '使える組', int(use.sum()), '帯にした三角形', int(band.sum()))
    # 小さな段（面取りなど）は、向きが近ければ隣の平らな面とまとめる（島を増やさない）
    near = ok & ~link & (np.einsum('ij,ij->i', fn[fi], fn[fj]) > .82) & flat[fi] & flat[fj]
    c = union(T, fi[link | near], fj[link | near])
    c = np.where(band, c.max() + 1 + blab, c); c = np.unique(c, return_inverse=True)[1]
    m, lo = spread(c[vis], c.max() + 1, fn[vis])
    # ---- 平らに写せる組（いちばん離れた向きが 35 度まで）と、切り開く組
    def project(sel, c, m):
        """向きの平均に垂直な面へ写す（長さは実寸 m のまま）。"""
        z = m[c[sel]]
        u = np.cross(np.where(np.abs(z[:, 2:]) < .9, [[0, 0, 1.]], [[1., 0, 0]]), z); u /= np.maximum(1e-9, np.linalg.norm(u, axis=1))[:, None]
        v = np.cross(z, u)
        q3[sel, :, 0] = np.einsum('ijk,ik->ij', P[sel], u); q3[sel, :, 1] = np.einsum('ijk,ik->ij', P[sel], v)

    curved = vis & ~band & (lo[c] < math.cos(math.radians(35)))
    project(np.flatnonzero(vis & ~curved & ~band), c, m)
    seams = np.empty(len(me.edges), bool); ev = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get('vertices', ev); ev = np.sort(ev.reshape(-1, 2), 1)
    ekey = ev[:, 0].astype(np.int64) * len(co) + ev[:, 1]; eo = np.argsort(ekey)
    todo = curved.copy(); done_c = 0
    for rnd in range(9):
        if not todo.any():
            break
        ids, cc = np.unique(c[todo], return_inverse=True); K = len(ids)
        # 切り開けない組（穴が残る・筒のまま）を先に半分ずつにする：点 − 辺 ＋ 面 ＝ 1 になるまで
        tt = np.flatnonzero(todo)
        vv = np.unique(np.stack([np.repeat(cc, 3), tri[tt].reshape(-1)], 1), axis=0)[:, 0]
        ee = np.sort(np.stack([tri[tt], tri[tt][:, [1, 2, 0]]], 2).reshape(-1, 2), 1)
        ee = np.unique(np.concatenate([np.repeat(cc, 3)[:, None], ee], 1), axis=0)[:, 0]
        chi = np.bincount(vv, minlength=K) - np.bincount(ee, minlength=K) + np.bincount(cc, minlength=K)
        bad = chi != 1
        good = ~bad[cc]
        if good.any():
            sel = np.zeros(T, bool); sel[tt[good]] = True
            cut = np.ones(len(ekey), bool)
            s2 = sel[fi] & sel[fj] & (c[fi] == c[fj])
            pos = eo[np.searchsorted(ekey[eo], key[i][s2])]; cut[pos] = False
            me.edges.foreach_set('use_seam', cut)
            # 組の間は点を分け合わないように、切れ目を入れて伸ばす
            bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='DESELECT'); bpy.ops.object.mode_set(mode='OBJECT')
            me.polygons.foreach_set('select', sel)
            bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.uv.select_all(action='SELECT')
            bpy.ops.uv.unwrap(method='ANGLE_BASED', fill_holes=True, correct_aspect=False, margin=0)
            bpy.ops.object.mode_set(mode='OBJECT')
            g = np.empty(n * 2, np.float32); me.uv_layers['Lightmap'].data.foreach_get('uv', g); g = g.reshape(-1, 3, 2).astype(float)
            si = np.flatnonzero(sel); st, d = stretch(P[si], g[si])
            A3 = np.bincount(cc[good], ar[si], K); A2 = np.bincount(cc[good], area2(g[si]), K)
            sc = np.sqrt(A3 / np.maximum(1e-15, A2)); g[si] *= sc[cc[good]][:, None, None]
            worst = np.zeros(K); sig = np.sign(np.bincount(cc[good], d * ar[si], K))
            np.maximum.at(worst, cc[good], np.where(ar[si] > 2e-7, np.where(d * sig[cc[good]] <= 0, 99, np.maximum(st, np.maximum(area2(g[si]) / np.maximum(1e-12, ar[si]), ar[si] / np.maximum(1e-12, area2(g[si]))))), 0))
            few = np.bincount(cc, minlength=K) <= 2
            fine = (worst < 2.2) | few
            take = si[fine[cc[good]]]; q3[take] = g[take]; todo[take] = False
            bad = bad | ~fine
        # 残りは、向きの散らばりがいちばん大きい方向で 2 つに分ける
        tt = np.flatnonzero(todo)
        if not len(tt):
            break
        ids, cc = np.unique(c[tt], return_inverse=True); K = len(ids)
        F = np.concatenate([fn[tt] * .5, P[tt].mean(1) * .0], 1)[:, :3]
        mean = np.zeros((K, 3)); np.add.at(mean, cc, F); cnt = np.bincount(cc, minlength=K); mean /= cnt[:, None]
        D = F - mean[cc]; C = np.zeros((K, 3, 3)); np.add.at(C, cc, D[:, :, None] * D[:, None, :])
        axis = np.linalg.eigh(C)[1][:, :, 2]
        side = np.einsum('ij,ij->i', D, axis[cc]) > 0
        lab = c.max() + 1 + cc * 2 + side; c = c.copy(); c[tt] = lab
        s2 = link & todo[fi] & todo[fj] & (c[fi] == c[fj])
        inv = np.full(T, -1); inv[tt] = np.arange(len(tt))
        c[tt] = c.max() + 1 + union(len(tt), inv[fi[s2]], inv[fj[s2]])
    if todo.any():                      # それでも残った小さな所は、そのまま写す
        c = np.unique(c, return_inverse=True)[1]; m, lo = spread(c[vis], c.max() + 1, fn[vis]); project(np.flatnonzero(todo), c, m)
    c = np.unique(np.where(vis, c, -1), return_inverse=True)[1]; K = c.max() + 1
    # ---- 細長い組は、短い向きを 1.3 画素まで太らせる（画素の中心が入るように）
    vt = np.flatnonzero(vis); cc = np.repeat(c[vt], 3); X = q3[vt].reshape(-1, 2)
    cnt = np.maximum(1, np.bincount(cc, minlength=K)); mu = np.stack([np.bincount(cc, X[:, k], K) for k in (0, 1)], 1) / cnt[:, None]; X = X - mu[cc]
    sxx, syy, sxy = (np.bincount(cc, X[:, a_] * X[:, b_], K) for a_, b_ in ((0, 0), (1, 1), (0, 1)))
    th = .5 * np.arctan2(2 * sxy, sxx - syy); cs, sn = np.cos(th)[cc], np.sin(th)[cc]
    X = np.stack([X[:, 0] * cs + X[:, 1] * sn, -X[:, 0] * sn + X[:, 1] * cs], 1)
    lo2, hi2 = np.full((K, 2), 1e9), np.full((K, 2), -1e9); np.minimum.at(lo2, cc, X); np.maximum.at(hi2, cc, X); ext = np.maximum(1e-6, hi2 - lo2)
    cw = np.zeros(K); np.maximum.at(cw, c[vt], w[vt])
    fat = np.maximum(1, np.minimum(1.3 / GUESS[name] / np.maximum(.05, cw)[:, None], np.maximum(ext, ext[:, ::-1])) / ext)
    X = X * fat[cc] * cw[cc][:, None] * .01
    out = np.zeros((T, 3, 2)); out[vt] = X.reshape(-1, 3, 2)
    out[vt] += (np.random.default_rng(1).random((K, 2)) * .5)[c[vt]][:, None]          # 組どうしの点が重ならないように散らす
    me.uv_layers['Lightmap'].data.foreach_set('uv', out.astype(np.float32).reshape(-1))
    print('@@charts', name, '組', K, '切り開いた三角形', int(curved.sum()), '残り', int(todo.sum()), round(time.time() - t0), '秒')
    me.edges.foreach_set('use_seam', np.zeros(len(me.edges), bool))
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='DESELECT'); bpy.ops.object.mode_set(mode='OBJECT')
    me.polygons.foreach_set('select', vis)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(udim_source='CLOSEST_UDIM', rotate=True, rotate_method='AXIS_ALIGNED', scale=True, margin_method='FRACTION', margin=2.6 / res, shape_method='CONCAVE')
    bpy.ops.object.mode_set(mode='OBJECT')
    q = np.empty(n * 2, np.float32); me.uv_layers['Lightmap'].data.foreach_get('uv', q)
    q = q.reshape(-1, 3, 2)
    q[~vis] = 0; me.uv_layers['Lightmap'].data.foreach_set('uv', q.reshape(-1))
    ua = area2(q)
    full = (w > .5) & vis & (fat.max(1)[c] < 1.01)
    print('@@uv', name, '見える面', int(vis.sum()), '/', T, '使っている割合', round(float(ua[vis].sum()), 3), '細かさ', round(math.sqrt(np.median((ua / np.maximum(1e-12, ar) / w / w)[full])) * res, 1), 'px/m', '範囲', q.min(), q.max(), round(time.time() - t0), '秒', flush=True)
bpy.ops.wm.save_as_mainfile(filepath=W + 'room_uv.blend')
