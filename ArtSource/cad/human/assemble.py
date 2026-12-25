# 人の組み立て 3：軽い形を 1 体分に並べる（numpy だけ）。parts() → [(名前, 素材, 頂点, 法線, 三角形ごとの UV (T,3,2), 三角形, 陰り)]。単位は mm、T ポーズ、床が 0
import numpy as np, os, math
H = os.path.dirname(os.path.abspath(__file__)); EYE = np.array((31.5, -128.5, 1635.)); SHOE = np.array((194., -85, 55))
unit = lambda v: v / np.maximum(1e-9, np.linalg.norm(v, axis=-1, keepdims=True))


def load(nm):
    z = np.load(f'{H}/out/low/{nm}.npz'); return z['p'].astype(float), z['n'].astype(float), z['uv'][z['tri']].astype(float), z['loopv'][z['tri']], (z['rest'] if 'rest' in z.files else None)


def flip(p, n, uv, t): return p * (-1, 1, 1), n * (-1, 1, 1), uv[:, ::-1], t[:, ::-1]


def edges(t):
    """ふち（片側にしか面が無い辺）を、向き付きで返す：[(面, 角 i, 角 j)]。"""
    d = {}
    for f in range(len(t)):
        for k in range(3): d.setdefault(tuple(sorted((t[f][k], t[f][(k + 1) % 3]))), []).append((f, k, (k + 1) % 3))
    return [v[0] for v in d.values() if len(v) == 1]


def dist_from(p, t, src, far):
    """ふちからの道のり（mm）。"""
    E = np.unique(np.sort(np.concatenate((t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]])), 1), axis=0); l = np.linalg.norm(p[E[:, 0]] - p[E[:, 1]], axis=1); d = np.full(len(p), 1e9); d[src] = 0
    for _ in range(60): np.minimum.at(d, E[:, 0], d[E[:, 1]] + l); np.minimum.at(d, E[:, 1], d[E[:, 0]] + l)
    return d


def lining(p, n, uv, t, depth, thick):
    """服の口（えり・そで・すそ）を折り返して、布の厚みと裏側を付ける。"""
    ed = edges(t); src = np.unique([t[f][k] for f, i, j in ed for k in (i, j)]); d = dist_from(p, t, src, depth); fs = np.where((d[t] < depth).all(1))[0]; use = np.unique(np.concatenate((t[fs].ravel(), src))); idx = np.full(len(p), -1); idx[use] = np.arange(len(use)) + len(p)
    q = p[use] - n[use] * thick; T = [t]; U = [uv]; T.append(idx[t[fs]][:, ::-1]); U.append(uv[fs][:, ::-1])
    a = np.array([(t[f][i], t[f][j]) for f, i, j in ed]); ua = np.array([(uv[f][i], uv[f][j]) for f, i, j in ed])
    T.append(np.stack((a[:, 1], a[:, 0], idx[a[:, 0]]), 1)); U.append(np.stack((ua[:, 1], ua[:, 0], ua[:, 0]), 1)); T.append(np.stack((a[:, 1], idx[a[:, 0]], idx[a[:, 1]]), 1)); U.append(np.stack((ua[:, 1], ua[:, 0], ua[:, 1]), 1))
    # 奥をふさぐ（中の空洞が見えて、向こう側が透けないように）：裏地の奥のふちを、口ごとに 1 点へ集める
    P2, N2 = np.concatenate((p, q)), np.concatenate((n, -n[use])); A = np.concatenate((np.ones(len(p)), np.clip(1 - d[use] / depth, 0, 1) * .55 + .08)); de = [(idx[t[fs][f][i]], idx[t[fs][f][j]]) for f, i, j in edges(t[fs]) if d[t[fs][f][i]] > 1e-6 or d[t[fs][f][j]] > 1e-6]
    nb = {}
    for a_, b_ in de: nb.setdefault(a_, []).append(b_); nb.setdefault(b_, []).append(a_)
    seen = set()
    for s in list(nb):
        if s in seen: continue
        st, loop = [s], []
        while st:
            x = st.pop()
            if x in seen: continue
            seen.add(x); loop.append(x); st += nb[x]
        L = set(loop); es = [e for e in de if e[0] in L]
        if len(es) < 5: continue
        c = P2[loop].mean(0); k = len(P2); m = N2[loop].mean(0); P2 = np.vstack((P2, c)); N2 = np.vstack((N2, m / max(1e-6, np.linalg.norm(m)))); A = np.append(A, .06); v = uv[fs][0][0]
        T.append(np.array([(a_, b_, k) for a_, b_ in es])); U.append(np.tile(v, (len(es), 3, 1)))
    return P2, N2, np.concatenate(U), np.concatenate(T), A


def collar(p, n, t):
    """えりを首に沿わせる（首とのすき間を 6 mm ほどに）。"""
    hp, _, _, ht, _ = load('Head'); c = np.array((0., -25)); th = lambda q: np.arctan2(q[:, 1] - c[1], q[:, 0]); src = np.unique([t[f][k] for f, i, j in edges(t) for k in (i, j)]); src = src[(np.abs(p[src, 0]) < 200) & (p[src, 2] > 1380)]; d = dist_from(p, t, src, 90)
    B = lambda a: np.stack([np.ones_like(a)] + [f(k * a) for k in (1, 2, 3) for f in (np.cos, np.sin)], -1); fit = lambda a, v: (lambda c_: lambda q: B(q) @ c_)(np.linalg.lstsq(B(a), v, rcond=None)[0])
    pl = 1486 + .32 * hp[:, 1]; nk = hp[(np.abs(hp[:, 2] - pl) < 14) & (np.hypot(hp[:, 0], hp[:, 1] + 25) < 95)]; rn = fit(th(nk), np.hypot(nk[:, 0], nk[:, 1] - c[1])); R = np.hypot(p[:, 0], p[:, 1] - c[1]); a = th(p); re, ze = fit(a[src], R[src]), fit(a[src], p[src, 2]); sel = d < 95; w = np.clip(1 - d[sel] / 95, 0, 1); w = w * w * (3 - 2 * w)
    mv = np.maximum(0, re(a[sel]) - rn(a[sel]) - 6.5); r2 = R[sel] - mv * w; dz = mv * w * .30; e = d[sel] == 0; r2[e] = rn(a[sel][e]) + 6.5; q = p.copy(); q[sel, 2] += dz; q[np.where(sel)[0][e], 2] = ze(a[sel][e]) + mv[e] * .30; q[sel, 0] = np.cos(a[sel]) * r2; q[sel, 1] = c[1] + np.sin(a[sel]) * r2
    print('えり：寄せた量', mv.min().round(), '〜', mv.max().round(), 'mm'); return q


def cuffs(p, t):
    """そで口を手首に沿わせる（すき間を 7 mm ほどに）。"""
    hp, _, _, ht, _ = load('HandL'); q = p.copy(); src = np.unique([t[f][k] for f, i, j in edges(t) for k in (i, j)]); rw = lambda x: np.interp(x, (650, 700, 730), (23, 24.5, 27))
    for s in (1, -1):
        e = src[p[src, 0] * s > 500]; d = dist_from(p, t, e, 80); c = np.array((-13., 1389.)); v = p[:, 1:] - c; r = np.linalg.norm(v, axis=1); w = np.clip(1 - d / 75, 0, 1); w = w * w * (3 - 2 * w); hx = p[e, 0].mean(); re = r[e].mean(); g = max(0, re - (26 + 7)); q[:, 1:] = c + v * ((r - g * w) / np.maximum(r, 1e-6))[:, None]; print('そで口：', round(re, 1), '→', round(re - g, 1), 'mm、x =', round(hx))
    return q


def normals(p, t):
    f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); n = np.zeros_like(p)
    for k in range(3): np.add.at(n, t[:, k], f)
    return unit(n)


def full(a):
    return a if len(a) == 7 else (*a, np.ones(len(a[2])))


def eye(s):
    P, N, T, U = [], [], [], []; c = EYE * (s, 1, 1); K, M = 6, 18
    for i in range(K + 1):
        for j in range(M):
            h, a = math.radians(78) * i / K, 2 * math.pi * j / M; r = math.sin(h); d = np.array((r * math.cos(a), -math.cos(h), r * math.sin(a))); P.append(c + 12.4 * d); N.append(d); U.append((.5 + .5 * r * d[0] / max(r, 1e-6) / 1.0 if r else .5, .5 + .5 * d[2]))
    U = [(.5 + .5 * n_[0], .5 + .5 * n_[2]) for n_ in N]
    for i in range(K):
        for j in range(M):
            k = (j + 1) % M
            if i: T.append((i * M + j, i * M + k, i * M + M + k))
            T.append((i * M + j, i * M + M + k, i * M + M + j))
    T = np.array(T)[:, ::-1]; return np.array(P), np.array(N), np.array(U)[T], T


def parts():
    out = []; p, n, uv, t, _ = load('Head'); out.append(('head', 'Skin', p, n, uv, t)); p, n, uv, t, _ = load('HandL'); out += [('hand_l', 'Skin', p, n, uv, t), ('hand_r', 'Skin', *flip(p, n, uv, t))]; p, n, uv, t, _ = load('FootL'); out += [('foot_l', 'Feet', p, n, uv, t), ('foot_r', 'Feet', *flip(p, n, uv, t))]
    p, n, uv, t, r = load('Shirt'); q = cuffs(collar(p, n, t), t); m = normals(q, t); ch = np.linalg.norm(q - p, axis=1) > .1; n[ch] = m[ch]; out.append(('shirt', 'Clothes', *lining(q, n, uv, t, 62, 2.6))); p, n, uv, t, r = load('Pants'); out.append(('pants', 'Clothes', *lining(p, n, uv, t, 26, 2.2)))
    for nm in ('Hair', 'Cards'): p, n, uv, t, _ = load(nm); out.append((nm.lower(), 'Hair', p, n, uv * (.5, 1) + ((0, 0) if nm == 'Hair' else (.5, 0)), t))
    p, n, uv, t, _ = load('Shoe'); a = (p + SHOE, n, uv, t); out += [('shoe_l', 'Shoes', *a), ('shoe_r', 'Shoes', *flip(*a)), ('eye_l', 'Eyes', *eye(1)), ('eye_r', 'Eyes', *eye(-1))]; return [full(a) for a in out]


if __name__ == '__main__':
    for a in parts(): print(a[0], a[1], len(a[2]), '頂点', len(a[5]), '三角形')
