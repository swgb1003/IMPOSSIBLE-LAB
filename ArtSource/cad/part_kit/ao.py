# 部品の中のすき間の陰り（2026-12-24、D-106）。点の色の R に入れ、PartLit.shader が読む。
# 面に点を打ち（面積に応じて）、半球へ線を飛ばして、近くにふさぐ物があるほど暗くする。その値にいちばん合う「頂点の値」を最小二乗で求める。
# 他の形の中に埋まった点（裏側の面に当たる）は、見えないので計算に入れない。
import numpy as np
from mathutils.bvhtree import BVHTree

RAYS, REACH = 20, .30             # 1 点あたりの線の数、線の長さ（部品の大きさに対する割合）


def rays(n, rng):
    """面の向き n のまわりの、cos に比例した向き（n：点 × 3）。"""
    k = np.arange(RAYS); u = ((k[None] + rng.random((len(n), 1))) / RAYS) % 1; ph = 2 * np.pi * ((k * .6180339887)[None] + rng.random((len(n), 1)))
    r = np.sqrt(u); z = np.sqrt(np.maximum(0, 1 - u))
    a = np.where(np.abs(n[:, :1]) > .9, [[0., 1, 0]], [[1., 0, 0]])
    t = np.cross(a, n); t /= np.linalg.norm(t, axis=1)[:, None]; b = np.cross(n, t)
    return (r * np.cos(ph))[..., None] * t[:, None] + (r * np.sin(ph))[..., None] * b[:, None] + z[..., None] * n[:, None]


def solve(co, tri, seed=1):
    """co：頂点（mm）、tri：三角形。返り値：頂点ごとの明るさ（1＝陰りなし）。"""
    rng = np.random.default_rng(seed)
    a, b, c = co[tri[:, 0]], co[tri[:, 1]], co[tri[:, 2]]
    fn = np.cross(b - a, c - a); area = np.linalg.norm(fn, axis=1) / 2; ok = area > 1e-9; fn = fn / np.maximum(2 * area, 1e-12)[:, None]
    size = float((co.max(0) - co.min(0)).max()); reach = size * REACH
    tree = BVHTree.FromPolygons(co.tolist(), tri.tolist(), all_triangles=True)
    cell = (size / 26) ** 2                                             # これより広い三角形には点を増やす
    cnt = np.where(ok, np.clip(np.ceil(area / cell), 1, 24), 0).astype(int)
    f = np.repeat(np.arange(len(tri)), cnt); m = len(f)
    r1, r2 = np.sqrt(rng.random(m)), rng.random(m); one = cnt[f] == 1
    w = np.stack([1 - r1, r1 * (1 - r2), r1 * r2], 1); w[one] = 1 / 3
    p = (co[tri[f]] * w[..., None]).sum(1); n = fn[f]
    d = rays(n, rng); o = p + n * size * 2e-5
    val, use = np.ones(m), np.ones(m)
    cast = tree.ray_cast
    for i in range(m):
        occ = 0.; back = 0; oi = o[i].tolist()
        for q in d[i].tolist():
            hit, hn, _, t = cast(oi, q, reach)
            if hit is None: continue
            if hn[0] * q[0] + hn[1] * q[1] + hn[2] * q[2] > 0: back += 1
            occ += (1 - t / reach) ** 1.5
        val[i] = 1 - occ / RAYS; use[i] = 0 if back > RAYS * .45 else 1
    # 重ね合わせ：同じ所の頂点（向きの違いで分かれたもの）は、面ごとに別の値でよいので、つながない
    nv = len(co); g = area[f] / np.maximum(cnt[f], 1) * use + 1e-9 * (use > 0); ti = tri[f]
    e = np.concatenate([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]])
    diag = np.zeros(nv); rhs = np.zeros(nv)
    for k in range(3):
        diag += np.bincount(ti[:, k], g * w[:, k] ** 2, nv); rhs += np.bincount(ti[:, k], g * w[:, k] * val, nv)
    lam = .06 * np.bincount(tri.reshape(-1), np.repeat(area, 3) / 3, nv) + 1e-6 * size * size
    le = np.minimum(lam[e[:, 0]], lam[e[:, 1]]) * .5
    deg = np.bincount(e[:, 0], le, nv) + np.bincount(e[:, 1], le, nv)

    def mul(x):
        s = g * (x[ti] * w).sum(1); y = deg * x
        for k in range(3): y += np.bincount(ti[:, k], s * w[:, k], nv)
        return y - np.bincount(e[:, 0], le * x[e[:, 1]], nv) - np.bincount(e[:, 1], le * x[e[:, 0]], nv) + 1e-7 * size * size * x
    x = np.full(nv, .9); inv = 1 / np.maximum(diag + deg + 1e-7 * size * size, 1e-12)
    r = rhs + 1e-7 * size * size * .9 - mul(x); z = inv * r; q = z.copy(); rz = r @ z
    for _ in range(60):
        Aq = mul(q); al = rz / max(q @ Aq, 1e-30); x += al * q; r -= al * Aq
        z = inv * r; rn = r @ z
        if rn < 1e-10 * max(rz, 1e-30): break
        q = z + rn / rz * q; rz = rn
    return np.clip(x, .08, 1), m
