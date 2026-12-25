# IMPOSSIBLE LAB — 部品キットの CAD 設計を立体にして、部品キット用のメッシュにする（2026-12-22、D-103）
# 1. designs/*.py の設計を Partdown のファイルに書き出す（out/<キット>/）
# 2. 3D Builds の CAD（cli.mjs）で組み立て、STEP に書き出す（変えたキットだけ。並列）
# 3. STEP の面を、三角形の上限に収まる細かさで三角形にする。法線は CAD の面から取る（out/<キット>/mesh.npz）
# 実行：python build.py --cli <3D Builds の cli.mjs> [--only 名前の一部,…] [--force]（cadquery-ocp と numpy が要る）
import argparse, concurrent.futures as cf, glob, hashlib, importlib.util, json, math, os, re, subprocess, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pd as D

ap = argparse.ArgumentParser()
ap.add_argument('--cli', default=os.environ.get('CAD_CLI', ''))
ap.add_argument('--only', default='')
ap.add_argument('--force', action='store_true')
ap.add_argument('--jobs', type=int, default=6)
ap.add_argument('--root', default=HERE)      # 設計と out を置くフォルダ（研究所の部屋の設計は ArtSource/cad/lab）
A = ap.parse_args()
ROOT = os.path.abspath(A.root)
OUT = os.path.join(ROOT, 'out')
MORE = 1.8 if ROOT == HERE else 1        # 部品キットは、設計に書いた三角形の上限の 1.8 倍まで使う（丸い縁の角ばりを無くす。D-106）
sys.path.insert(0, ROOT)

for f in sorted(glob.glob(os.path.join(ROOT, 'designs', '*.py'))):
    spec = importlib.util.spec_from_file_location(os.path.basename(f)[:-3], f)
    spec.loader.exec_module(importlib.util.module_from_spec(spec))


def unity(kit):
    """Unity の座標（X 右・Y 上・Z 前）での大きさと、伸ばしてよい範囲（mm）。"""
    neg = lambda r: [-r[1], -r[0]] if r else None
    pos = lambda r: list(r) if r else None
    ax = {'x': pos(kit.sx), 'y': neg(kit.sy), 'z': pos(kit.sz)} if kit.lie else {'x': neg(kit.sx), 'y': pos(kit.sz), 'z': neg(kit.sy)}
    e = {'d': list(kit.size), 'u': kit.u}
    e.update({k: v for k, v in ax.items() if v})
    if kit.own:
        e['own'] = True
    return e


def cad(kit):
    """設計を書き出し、変わっていれば CAD で STEP を作る。返り値は (キット, 注意, 失敗)。"""
    d = os.path.join(OUT, kit.folder)
    os.makedirs(d, exist_ok=True)
    files = kit.files()
    mark = hashlib.sha256(json.dumps([files, kit.tris, [(b.flat, b.q) for b in kit.bodies]] + ([MORE] if MORE > 1 else []) + ([[b.organic for b in kit.bodies]] if any(b.organic for b in kit.bodies) else []), sort_keys=True).encode()).hexdigest()
    stamp = os.path.join(d, 'stamp.txt')
    if not A.force and os.path.exists(stamp) and open(stamp).read() == mark and os.path.exists(os.path.join(d, 'mesh.npz')):
        return kit, [], None, False
    step = os.path.join(d, 'kit.step')
    same = lambda name, text: os.path.exists(os.path.join(d, name)) and open(os.path.join(d, name), encoding='utf-8').read() == text
    if not A.force and os.path.exists(step) and len(glob.glob(os.path.join(d, 'k_*.txt'))) == len(kit.bodies) and all(same(n, t) for n, t in files.items()):
        return kit, [], None, mark                              # 形は同じで、三角形の細かさだけが変わった
    for f in glob.glob(os.path.join(d, '*.txt')):
        os.remove(f)
    for name, text in files.items():
        open(os.path.join(d, name), 'w', encoding='utf-8', newline='\n').write(text)
    if os.path.exists(step):
        os.remove(step)
    log, run = '', lambda *a: subprocess.run(['node', A.cli, d, *a], capture_output=True, text=True, encoding='utf-8', errors='replace')
    soft = [b for b in kit.bodies if b.organic]
    if len(soft) < len(kit.bodies):
        r = run('--step', step)
        log = r.stdout + r.stderr
    else:
        open(step, 'w').write('')                               # 全部が sculpt の形
    def carve_out(b):                                           # sculpt の形は 1 つずつ STL で取り出し、三角形を減らす
        stl = os.path.join(d, kit.fname(b) + '.stl')
        if os.path.exists(stl):
            os.remove(stl)
        r = run('--only', kit.fname(b) + '.part.txt', '--stl', stl)
        ok = os.path.exists(stl)
        if ok:
            thin(stl, os.path.join(d, kit.fname(b) + '.npz'), int(b.organic * MORE))
        return r.stdout + r.stderr, None if ok else b.name
    with cf.ThreadPoolExecutor(4) as pool:
        for text, bad in pool.map(carve_out, soft):
            log += text
            if bad is not None:
                open(os.path.join(d, 'cad.log'), 'w', encoding='utf-8').write(log)
                return kit, [], f'STL なし {bad or "本体"}（cad.log を見る）', True
    notes = [l for l in log.splitlines() if re.match(r'(ERROR|WARNING|Error|FAULT)', l) and not re.search(
        r'qualified check|exports your copy|Sizes may have changed|separate pieces|disconnected|not touching|separate solids|^Errors: 0', l)]
    open(os.path.join(d, 'cad.log'), 'w', encoding='utf-8').write(log)
    if not os.path.exists(step):
        return kit, notes, 'STEP なし（cad.log を見る）', True
    return kit, notes, None, mark


BLENDER = os.environ.get('BLENDER', r'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe')


def thin(stl, out, tris):
    """sculpt の細かい三角形を tris まで減らす（法線は減らす前の面から取る）。"""
    r = subprocess.run([BLENDER, '-b', '--factory-startup', '--python-exit-code', '1', '-P', os.path.join(HERE, 'thin.py'), '--', stl, out, str(tris)],
                       capture_output=True, text=True, encoding='utf-8', errors='replace')
    if r.returncode:
        raise RuntimeError('三角形を減らせません：' + r.stdout[-400:] + r.stderr[-400:])


# ---- 三角形にする ----
def tessellate(kit):
    d = os.path.join(OUT, kit.folder)
    soft = {b.name: tuple(np.load(os.path.join(d, kit.fname(b) + '.npz'))[c] for c in 'pnt') for b in kit.bodies if b.organic}
    if len(soft) == len(kit.bodies):
        return save(kit, soft, 0, 0)
    from OCP.STEPCAFControl import STEPCAFControl_Reader
    from OCP.TDocStd import TDocStd_Document
    from OCP.TCollection import TCollection_ExtendedString
    from OCP.XCAFDoc import XCAFDoc_DocumentTool, XCAFDoc_ShapeTool
    from OCP.TDF import TDF_Label
    from OCP.OCP.collections import Sequence_TDF_Label as TDF_LabelSequence
    from OCP.TDataStd import TDataStd_Name
    from OCP.TopLoc import TopLoc_Location
    from OCP.IFSelect import IFSelect_RetDone
    d = os.path.join(OUT, kit.folder)
    doc = TDocStd_Document(TCollection_ExtendedString("x"))
    rd = STEPCAFControl_Reader()
    rd.SetNameMode(True)
    if rd.ReadFile(os.path.join(d, 'kit.step')) != IFSelect_RetDone:
        raise RuntimeError('STEP を読めません')
    rd.Transfer(doc)
    tool = XCAFDoc_DocumentTool.ShapeTool_s(doc.Main())
    found = {}

    def name(lab):
        a = TDataStd_Name()
        return a.Get().ToExtString() if lab.FindAttribute(TDataStd_Name.GetID_s(), a) else ''

    def walk(lab, loc):
        ref = TDF_Label()
        real = lab
        if XCAFDoc_ShapeTool.GetReferredShape_s(lab, ref):
            loc = loc.Multiplied(XCAFDoc_ShapeTool.GetLocation_s(lab))
            real = ref
        t = name(real)
        if t in titles:
            found[titles[t]] = XCAFDoc_ShapeTool.GetShape_s(real).Located(loc)
            return
        kids = TDF_LabelSequence()
        XCAFDoc_ShapeTool.GetComponents_s(real, kids)
        for i in range(1, kids.Length() + 1):
            walk(kids.Value(i), loc)

    titles = {f"{kit.key}{'__' + b.name if b.name else ''}": b.name for b in kit.bodies}
    roots = TDF_LabelSequence()
    tool.GetFreeShapes(roots)
    for i in range(1, roots.Length() + 1):
        walk(roots.Value(i), TopLoc_Location())
    miss = [b.name for b in kit.bodies if b.name not in found and not b.organic]
    if miss:
        raise RuntimeError('STEP に無い部位：' + ', '.join(miss) + ' / ' + str(list(found)))
    size = max(kit.size)
    flat = {b.name: b.flat for b in kit.bodies if b.flat}
    lift = {k: (i + 1) * .0007 * size for i, k in enumerate(flat)} if MORE > 1 else {}      # 印刷は、下の面とちらつかないだけ浮かせる（後に書いたものほど上）
    q = {b.name: b.q for b in kit.bodies}
    most = int(kit.tris * MORE) - sum(len(m[2]) for m in soft.values())
    tol, ang, tries = (0.0010, 0.30, []) if MORE > 1 else (0.0016, 0.42, [])
    if getattr(kit, 'fine', None):                             # 大きな物は、許すずれ（mm）と角度をじかに決める
        tol, ang = kit.fine[0] / size, kit.fine[1]
    for step in range(20 if MORE > 1 else 12):
        meshes = {k: facing(mesh(s, tol * size * q[k], ang * q[k] ** 0.5), flat.get(k), lift.get(k, 0)) for k, s in found.items()}
        total = sum(len(m[2]) for m in meshes.values())
        tries.append((total, tol, ang, meshes))
        if total <= most:
            break
        if MORE > 1:                                           # 小さな丸み（角度で決まる）から先に粗くして、大きな輪郭の丸さを残す
            tol *= 1.08 if ang < 0.95 else 1.25
            ang = min(1.0, ang * 1.16)
        else:
            tol *= 1.3
            ang = min(0.9, ang * 1.12)
    if total > most:                                       # 上限に収まらないときは、減らなくなった手前の細かさで止める
        total, tol, ang, meshes = next(t for t in tries if t[0] <= 1.1 * total)
    return save(kit, {**meshes, **soft}, tol, ang)


def save(kit, meshes, tol, ang):
    d = os.path.join(OUT, kit.folder)
    total = sum(len(m[2]) for m in meshes.values())
    if kit.dz:
        meshes = {k: (m[0] + np.array((0, 0, kit.dz), np.float32), m[1], m[2]) for k, m in meshes.items()}
    np.savez_compressed(os.path.join(d, 'mesh.npz'), **{f"{k or '_'}|{c}": v for k, m in meshes.items() for c, v in zip(('p', 'n', 't'), m)})
    return total, sum(len(m[0]) for m in meshes.values()), tol, ang, meshes


def facing(m, axis, up=0):
    """薄い印刷・銘板の文字は、見える向きの面だけ残す（'f' 前、'b' 後ろ、'z' 上、'x' 右、'w' 左）。"""
    if not axis:
        return m
    p, nn, t = m
    v = {'f': (0, -1, 0), 'z': (0, 0, 1), 'x': (1, 0, 0), 'b': (0, 1, 0), 'w': (-1, 0, 0)}[axis]
    keep = nn[t[:, 0]] @ np.array(v, np.float32) > 0.9
    t = t[keep]
    ids, inv = np.unique(t, return_inverse=True)
    return p[ids] + np.array(v, np.float32) * up, nn[ids], inv.reshape(-1, 3).astype(np.int32)


def mesh(shape, tol, ang):
    """面ごとに三角形と CAD の面の法線を取り、同じ点・同じ法線の頂点をまとめる。"""
    from OCP.BRepMesh import BRepMesh_IncrementalMesh
    from OCP.BRepTools import BRepTools
    from OCP.BRepLib import BRepLib_ToolTriangulatedShape
    from OCP.TopExp import TopExp_Explorer
    from OCP.TopAbs import TopAbs_FACE, TopAbs_REVERSED
    from OCP.TopoDS import TopoDS
    from OCP.BRep import BRep_Tool
    from OCP.TopLoc import TopLoc_Location
    BRepTools.Clean_s(shape)
    BRepMesh_IncrementalMesh(shape, tol, False, ang, True)
    key, P, N, F = {}, [], [], []
    ex = TopExp_Explorer(shape, TopAbs_FACE)
    while ex.More():
        face = TopoDS.Face(ex.Current())
        loc = TopLoc_Location()
        tr = BRep_Tool.Triangulation_s(face, loc)
        ex.Next()
        if tr is None:
            continue
        BRepLib_ToolTriangulatedShape.ComputeNormals_s(face, tr)
        trsf = loc.Transformation()
        flip = face.Orientation() == TopAbs_REVERSED
        ids = []
        for i in range(1, tr.NbNodes() + 1):
            q = tr.Node(i).Transformed(trsf)
            v = tr.Normal(i).Transformed(trsf)
            s = -1.0 if flip else 1.0
            c = (q.X(), q.Y(), q.Z())
            m = (v.X() * s, v.Y() * s, v.Z() * s)
            k = (round(c[0], 3), round(c[1], 3), round(c[2], 3), round(m[0], 2), round(m[1], 2), round(m[2], 2))
            j = key.get(k)
            if j is None:
                j = key[k] = len(P)
                P.append(c)
                N.append(m)
            ids.append(j)
        for i in range(1, tr.NbTriangles() + 1):
            a, b, c = tr.Triangle(i).Get()
            t = (ids[a - 1], ids[c - 1], ids[b - 1]) if flip else (ids[a - 1], ids[b - 1], ids[c - 1])
            if len(set(t)) == 3:
                F.append(t)
    return np.array(P, np.float32), np.array(N, np.float32), np.array(F, np.int32)


if __name__ == '__main__':
    keys = [k.key for k in D.KITS]
    dup = {k for k in keys if keys.count(k) > 1}
    if dup:
        sys.exit('同じ名前のキット：' + ', '.join(dup))
    todo = [k for k in D.KITS if not A.only or any(o in k.key for o in A.only.split(','))]
    bad = 0
    with cf.ThreadPoolExecutor(A.jobs) as ex:
        for kit, notes, err, mark in ex.map(cad, todo):
            if err is None and mark is False:
                continue
            for l in notes:
                print(f"  {kit.key}: {l[:260]}")
            if err:
                bad += 1
                print(f"NG {kit.key}: {err}")
                continue
            try:
                total, verts, tol, ang, ms = tessellate(kit)
            except Exception as e:
                bad += 1
                print(f"NG {kit.key}: {e}")
                continue
            allp = np.concatenate([m[0] for m in ms.values()])
            lo, hi = allp.min(0), allp.max(0)
            w, h, dd = kit.size
            over = '' if all(abs(a - b) <= 0.06 * s + 0.3 for a, b, s in zip(np.r_[lo, hi], (-w / 2, -dd / 2, -h / 2, w / 2, dd / 2, h / 2), (w, dd, h) * 2)) else '  外形が大きさと違う'
            print(f"OK {kit.key}: {total} 三角形（{' '.join((k or '本体') + ' ' + str(len(m[2])) for k, m in ms.items())}） {verts} 頂点 粗さ {tol:.4f} 外形 x {lo[0]:.1f}..{hi[0]:.1f} z {lo[2]:.1f}..{hi[2]:.1f} y {lo[1]:.1f}..{hi[1]:.1f}{over}{'  上限 %d を超えた' % (kit.tris * MORE) if total > kit.tris * MORE else ''}")
            open(os.path.join(OUT, kit.folder, 'stamp.txt'), 'w').write(mark)
    info = {k.key: {'size': k.size, 'lie': k.lie, 'mats': {b.name: b.mat for b in k.bodies}, 'fit': unity(k)} for k in D.KITS}
    json.dump({'mats': D.MATS, 'kits': info}, open(os.path.join(OUT, 'kits.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print(f"{len(todo)} キット、失敗 {bad}")
