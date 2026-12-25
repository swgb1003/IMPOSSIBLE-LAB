# 研究所の部屋（写真のような見た目の版）— 共通の道具（2026-12-23）
# 座標は Unity と同じ見え方：X 右、Y 奥（Unity の Z）、Z 上、単位 m。原点は中央の装置の軸の床。
# 向き：phi は奥（+Y）を 0 度とする時計回り（右が 90 度）。
import bpy, bmesh, json, math, os, re
import numpy as np
from mathutils import Matrix, Vector

from conf import ROOT, HERE, RAIN, W as WORK, TEXDIR, SETS, MOVE
CAD = ROOT + "ArtSource/cad/lab/out/"
PH = ROOT + "ArtSource/polyhaven/"
EXPOSURE = .55            # 絵の明るさ（AgX の前に掛ける。2 の何乗か）
KITS = json.load(open(CAD + "kits.json", encoding="utf-8"))["kits"]

# 塗装・金属などの素材：頂点の色と（金属らしさ・粗さ）で描き分ける（1 つの素材にまとめて描く回数を減らす）
PAINT = {   # 色 sRGB, 金属, 粗さ
    'casting': ('#d6d7d4', 0, .40), 'white': ('#e2e3e1', 0, .34), 'dark': ('#34383d', 0, .46), 'black': ('#17181b', 0, .52),
    'steel': ('#8e9297', 1, .36), 'alu': ('#c0c3c6', 1, .30), 'copper': ('#b0704a', 1, .38), 'brass': ('#c3a055', 1, .32), 'red': ('#b3261c', 0, .35),
    'amber': ('#d9771c', 0, .42), 'blue': ('#2d6f9e', 0, .40), 'dglass': ('#0a0e12', 0, .07), 'soil': ('#3a2d24', 0, .95), 'gray': ('#84898e', 0, .5),
    'foam': ('#cfcabb', 0, .9),
}
GLOW = {'warm': ((1.0, .50, .17), 7.0), 'cyan': ((.16, .62, 1.0), 6.0), 'lamp': ((1.0, .90, .77), 4.5), 'sign': ((1.0, .93, .84), 1.7)}


moving = lambda name: name in ('LM_arm', 'LM_door') or name.split('.')[-1] in MOVE       # 動く物か（物の名前で）
of_arm = lambda name: name == 'LM_arm' or name.split('.')[-1] in MOVE[:4]


def lin(h):
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def coll(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
    return c


_cache = {}
ZONE = ['room']       # いま置いている物の区画（dev 発明台・top 頭上の装置・arm アームの台座・work 家具・room 建物・下の MOVE）
FONT = ROOT + "Assets/_ImpossibleLab/Art/Fonts/NotoSansJP-Bold.ttf"


def kit_parts(key):
    """CAD の形：{体の名前: (点 m, 三角形, 角ごとの法線, 素材)}。同じ場所の点は 1 つにまとめる。"""
    if key in _cache:
        return _cache[key]
    z = np.load(CAD + key + "/mesh.npz")
    out = {}
    for name, mat in KITS[key]['mats'].items():
        p, nn, t = (z[f"{name or '_'}|{c}"] for c in 'pnt')
        q = np.round(p, 3)
        u, inv = np.unique(q, axis=0, return_inverse=True)
        tt = inv.reshape(-1)[t]
        ok = (tt[:, 0] != tt[:, 1]) & (tt[:, 1] != tt[:, 2]) & (tt[:, 0] != tt[:, 2])
        out[name] = (u.astype(float) / 1000, tt[ok], nn[t][ok].reshape(-1, 3), mat)
    _cache[key] = out
    return out


class Soup:
    """同じ素材・同じ光の画像にまとめる形をためておき、最後に 1 つのメッシュにする。"""

    def __init__(self):
        self.g = {}

    def put(self, group, co, tri, no, uv, col, mr, weight=1.0):
        if group == 'paint':
            group = 'paint.' + ZONE[0]
        self._put(group, co, tri, no, uv, col, mr, weight)

    def _put(self, group, co, tri, no, uv, col, mr, weight):
        """col は線形の RGB、mr は (金属, 粗さ)。uv は角ごと。weight は光の画像での細かさ。"""
        g = self.g.setdefault(group, dict(co=[], tri=[], no=[], uv=[], col=[], mr=[], w=[], n=0))
        k = len(tri)
        g['co'].append(co)
        g['tri'].append(tri + g['n'])
        g['no'].append(no)
        g['uv'].append(uv)
        g['col'].append(np.broadcast_to(np.asarray(col, float), (k * 3, 3)) if np.ndim(col) == 1 else col)
        g['mr'].append(np.broadcast_to(np.asarray(mr, float), (k * 3, 2)))
        g['w'].append(np.full(k, weight, np.float32))
        g['n'] += len(co)

    def build(self, name, groups, mats, collection):
        """まとまりを 1 つ以上集めて 1 つのメッシュにする（素材はまとまりごと）。"""
        co, tri, no, uv, col, mr, w, mi, n = [], [], [], [], [], [], [], [], 0
        for k, g in enumerate(groups):
            d = self.g[g]
            co += d['co']
            tri += [t + n for t in d['tri']]
            no += d['no']; uv += d['uv']; col += d['col']; mr += d['mr']; w += d['w']
            mi.append(np.full(sum(len(t) for t in d['tri']), k, np.int32))
            n += d['n']
        co, tri = np.concatenate(co), np.concatenate(tri)
        me = bpy.data.meshes.new(name)
        me.from_pydata(co.tolist(), [], tri.tolist())
        me.polygons.foreach_set("use_smooth", [True] * len(tri))
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.concatenate(uv).astype(np.float32).reshape(-1))
        c = np.concatenate(col)
        a = me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER')
        a.data.foreach_set("color", np.concatenate([c, np.ones((len(c), 1))], 1).astype(np.float32).reshape(-1))
        me.uv_layers.new(name="MetalRough").data.foreach_set("uv", np.concatenate(mr).astype(np.float32).reshape(-1))
        me.attributes.new("lm_weight", 'FLOAT', 'FACE').data.foreach_set("value", np.concatenate(w))
        for m in mats:
            me.materials.append(m)
        me.polygons.foreach_set("material_index", np.concatenate(mi))
        no = np.concatenate(no)
        no = no / np.maximum(1e-9, np.linalg.norm(no, axis=1))[:, None]
        me.normals_split_custom_set(no.astype(np.float32).tolist())
        me.uv_layers.active_index = 0
        o = bpy.data.objects.new(name, me)
        collection.objects.link(o)
        return o


def boxuv(co, tri, scale=1.0):
    """面の向きごとに平面へ写す UV（1 m = 1 / scale）。角ごと。"""
    a, b, c = co[tri[:, 0]], co[tri[:, 1]], co[tri[:, 2]]
    ax = np.abs(np.cross(b - a, c - a)).argmax(1)
    uv = np.empty((len(tri), 3, 2))
    for k, (i, j) in enumerate(((1, 2), (0, 2), (0, 1))):
        m = ax == k
        uv[m] = co[tri[m]][:, :, [i, j]]
    return (uv / scale).reshape(-1, 2)


def mtx(x=0, y=0, z=0, rot=0, tilt=None, scale=None):
    m = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rot), 4, 'Z')
    if tilt is not None:
        m = m @ Matrix.Rotation(math.radians(tilt), 4, 'X')
    if scale is not None:
        m = m @ Matrix.Diagonal((*scale, 1))
    return m


def place(soup, key, m, group=None, only=None, skip=(), screen=(0, 0, 1, 1), weight=1.0, glass='glass', back=None):
    """CAD の部品を置く。素材ごとに、塗装・光る面・画面・ガラス・木 のまとまりへ分ける。"""
    group = group or 'paint.' + ZONE[0]
    M = np.array(m)
    N = np.linalg.inv(M[:3, :3]).T
    flip = np.linalg.det(M[:3, :3]) < 0
    for name, (co, tri, no, mat) in kit_parts(key).items():
        base = name.split('.')[0]
        if (only and base not in only) or base in skip:
            continue
        p = co @ M[:3, :3].T + M[:3, 3]
        q = no @ N.T
        t = tri
        if flip:
            t = tri[:, ::-1]
            q = q.reshape(-1, 3, 3)[:, ::-1].reshape(-1, 3)
        if mat in GLOW:
            soup.put('glow_' + mat + ('.' + ZONE[0] if ZONE[0] in MOVE else ''), p, t, q, boxuv(co, t), GLOW[mat][0], (0, .5))
        elif mat == 'monitor':
            c = co[t].reshape(-1, 3)
            lo, hi = co.min(0), co.max(0)
            i, j = (0, 2) if (hi - lo)[1] < (hi - lo)[2] else (0, 1)
            s = (c[:, [i, j]] - lo[[i, j]]) / np.maximum(1e-6, (hi - lo)[[i, j]])
            u0, v0, u1, v1 = screen
            soup.put('screen', p, t, q, np.stack((u0 + s[:, 0] * (u1 - u0), v0 + s[:, 1] * (v1 - v0)), 1), (1, 1, 1), (0, .2))
        elif mat == 'glas':
            soup.put(glass, p, t, q, boxuv(co, t), (1, 1, 1), (0, .05))
        elif mat == 'oak':
            soup.put('oak', p, t, q, boxuv(co, t, 1.2)[:, ::-1], (1, 1, 1), (0, .5), weight)
        else:
            c, me, ro = PAINT[mat]
            soup.put(group, p, t, q, boxuv(co, t), lin(c), (me, ro), weight * (.35 if base in ('SCREW', 'BOLT', 'PIN', 'TEXT', 'CORE') else 1))


def solid(soup, group, co, faces, col=(1, 1, 1), mr=(0, .6), scale=1.0, weight=1.0, smooth=False, uv=None):
    """多角形の面の並びから平らな面の形を入れる（建物の床・壁・柱）。faces は点の番号（外から見て左回り）。"""
    co = np.asarray(co, float)
    tri = []
    for f in faces:
        for i in range(1, len(f) - 1):
            tri.append((f[0], f[i], f[i + 1]))
    tri = np.array(tri)
    e = np.cross(co[tri[:, 1]] - co[tri[:, 0]], co[tri[:, 2]] - co[tri[:, 0]])
    keep = np.linalg.norm(e, axis=1) > 1e-9
    tri, e = tri[keep], e[keep]
    e /= np.linalg.norm(e, axis=1)[:, None]
    if smooth:
        acc = np.zeros_like(co)
        for k in range(3):
            np.add.at(acc, tri[:, k], e)
        no = acc[tri].reshape(-1, 3)
    else:
        no = np.repeat(e, 3, 0)
    soup.put(group, co, tri, no, boxuv(co, tri, scale) if uv is None else uv(co[tri].reshape(-1, 3)), col, mr, weight)


def box(soup, group, m, size, lo=None, bevel=0.0, col=(1, 1, 1), mr=(0, .6), scale=1.0, weight=1.0, uvlocal=True, faces='xXyYzZ'):
    """箱（中心 or lo から）。bevel は面取りの幅（1 段。法線はなめらかに）。UV は置く前の座標で取る。"""
    sx, sy, sz = size
    c = np.array([-sx / 2, -sy / 2, -sz / 2]) if lo is None else np.asarray(lo, float)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation(Vector(c) + Vector(size) / 2) @ Matrix.Diagonal((sx, sy, sz, 1)))
    d = {'x': (-1, 0, 0), 'X': (1, 0, 0), 'y': (0, -1, 0), 'Y': (0, 1, 0), 'z': (0, 0, -1), 'Z': (0, 0, 1)}
    drop = [f for f in bm.faces if not any(f.normal.dot(Vector(d[k])) > .9 for k in faces)]
    if bevel:
        r = bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect='EDGES', profile=.5)
    bm.faces.ensure_lookup_table()
    if faces != 'xXyYzZ':
        kill = [f for f in bm.faces if any(f.normal.dot(Vector(v)) > .9 for k, v in d.items() if k not in faces)]
        bmesh.ops.delete(bm, geom=kill, context='FACES')
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.verts.index_update()
    co = np.array([v.co for v in bm.verts])
    tri = np.array([[v.index for v in f.verts] for f in bm.faces])
    if bevel:       # 面取りの面だけ法線を混ぜる（大きな面は平らなまま）
        big = {}
        no = np.empty((len(tri), 3, 3))
        fn = np.array([f.normal for f in bm.faces])
        flat = np.abs(fn).max(1) > .99
        acc = {}
        for i, t in enumerate(tri):
            if flat[i]:
                for v in t:
                    acc.setdefault(v, fn[i])
        for i, t in enumerate(tri):
            for k, v in enumerate(t):
                no[i, k] = fn[i] if flat[i] else acc.get(v, fn[i])
        no = no.reshape(-1, 3)
    else:
        no = np.repeat(np.array([f.normal for f in bm.faces]), 3, 0)
    bm.free()
    M = np.array(m)
    p = co @ M[:3, :3].T + M[:3, 3]
    soup.put(group, p, tri, no @ np.linalg.inv(M[:3, :3]), boxuv(co if uvlocal else p, tri, scale), col, mr, weight)


def letters(soup, group, text, size, depth, spot, **k):
    """日本語の切り文字：1 文字ずつ、前（-Y）を向けて spot(文字の中央までの横の長さ) に置く。size は文字の枠の高さ。"""
    font = bpy.data.fonts.load(FONT, check_existing=True)
    pitch = size * 1.12
    t = bpy.data.curves.new('t', 'FONT'); t.body, t.font, t.size = '国', font, 1
    q = bpy.data.objects.new('t', t); bpy.context.scene.collection.objects.link(q); bpy.context.view_layer.update()
    full = q.dimensions.y / .90                             # 漢字の高さを、文字の枠の 9 割に合わせる
    bpy.data.objects.remove(q, do_unlink=True)
    for i, ch in enumerate(text):
        cu = bpy.data.curves.new('t', 'FONT')
        cu.body, cu.font, cu.size, cu.extrude, cu.resolution_u = ch, font, size / full, depth / 2, 3
        cu.align_x, cu.align_y = 'CENTER', 'CENTER'
        o = bpy.data.objects.new('t', cu)
        bpy.context.scene.collection.objects.link(o)
        bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        me.calc_loop_triangles()
        co = np.array([v.co for v in me.vertices]); tri = np.array([t.vertices[:] for t in me.loop_triangles]); nn = np.array([t.normal for t in me.loop_triangles])
        keep = nn[:, 2] > -.9                               # 壁の側の面は要らない
        tri, nn = tri[keep], np.repeat(nn[keep], 3, 0)
        M = np.array(spot((i - (len(text) - 1) / 2) * pitch) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
        soup.put(group, co @ M[:3, :3].T + M[:3, 3], tri, nn @ np.linalg.inv(M[:3, :3]), boxuv(co, tri), k.get('col', (1, 1, 1)), k.get('mr', (0, .5)), k.get('weight', 1.0))
        bpy.data.objects.remove(o, do_unlink=True); bpy.data.meshes.remove(me); bpy.data.curves.remove(cu)


def ph_model(name):
    """Poly Haven の模型を読み込む（glTF）。返り値は最上位の物。"""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=PH + f"models/{name}/{name}_1k.gltf")
    new = [o for o in bpy.data.objects if o not in before]
    return new


def ph_put(S, name, spots, pick=None, ratio=1.0, center=True):
    """模型を読み、置く場所ごとに入れる。pick は物の名前の一部。"""
    new = ph_model(name)
    bpy.context.view_layer.update()
    use = [o for o in new if o.type == 'MESH' and (pick is None or any(q in o.name for q in pick))]
    got = []
    for o in use:
        if ratio < 1:
            md = o.modifiers.new('d', 'DECIMATE')
            md.ratio = ratio
        ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        me = ev.to_mesh()
        me.calc_loop_triangles()
        M = np.array(o.matrix_world)
        co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co)
        tri = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('vertices', tri)
        lp = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('loops', lp)
        no = np.empty(len(me.loops) * 3, np.float32); me.corner_normals.foreach_get('vector', no)
        uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv)
        mi = np.empty(len(me.loop_triangles), np.int32); me.loop_triangles.foreach_get('material_index', mi)
        co = co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
        no = no.reshape(-1, 3)[lp] @ np.linalg.inv(M[:3, :3])
        got.append((co, tri.reshape(-1, 3), no, uv.reshape(-1, 2)[lp], [m.name for m in o.data.materials], mi))
        ev.to_mesh_clear()
    lo = np.min([g[0].min(0) for g in got], 0); hi = np.max([g[0].max(0) for g in got], 0)
    off = np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]]) if center else np.zeros(3)
    for m in spots:
        M = np.array(m)
        for co, tri, no, uv, mats, mi in got:
            p = (co - off) @ M[:3, :3].T + M[:3, 3]
            for k, nm in enumerate(mats):
                q = mi == k
                if q.any():
                    ids, inv = np.unique(tri[q], return_inverse=True)
                    S.put('ph_' + re.sub(r'\.\d+$', '', nm), p[ids], inv.reshape(-1, 3), (no @ np.linalg.inv(M[:3, :3])).reshape(-1, 3, 3)[q].reshape(-1, 3), uv.reshape(-1, 3, 2)[q].reshape(-1, 2),
                          (1, 1, 1), (0, .6), 1.0)
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
