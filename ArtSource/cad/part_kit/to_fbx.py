# IMPOSSIBLE LAB — CAD で作った形を部品キット（PartKit.fbx）に入れる（2026-12-22、D-103）
# out/<キット>/mesh.npz（mm、Z 上、前は -Y）を読み、キットの基準（箱 1×1×1、円柱 直径1・高さ2、球 直径1）へ縮めて、同じ名前の形と置き換える。
# まだ CAD で作っていない形は、元の PartKit.blend の形のまま残す。
# 実行：blender.exe -b --factory-startup -P ArtSource/cad/part_kit/to_fbx.py [-- --no-copy]
import bpy, json, math, os, shutil, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ao
from mathutils import Vector

ROOT = r"D:/IMPOSSIBLE_LAB/"
HERE = ROOT + "ArtSource/cad/part_kit/"
BASE = ROOT + "ArtSource/blender/PartKit_before_cad.blend"        # 移行する前のキット（PartKit.blend の写し）
OUT = ROOT + "Assets/_ImpossibleLab/Art/Models/PartKit.fbx"
FIT = ROOT + "Assets/_ImpossibleLab/Data/Catalog/Resources/ImpossibleLabCatalog/part_kit_fit.json"

bpy.ops.wm.open_mainfile(filepath=BASE)
src = open(ROOT + "ArtSource/blender/lab_common.py", encoding="utf-8").read()
exec(src)
M0 = materials()
data = json.load(open(HERE + "out/kits.json", encoding="utf-8"))
C = bpy.data.collections["PartKit"]


def material(key):
    name, hexc = data['mats'][key]
    m = bpy.data.materials.get(name)
    if m is None:
        rgb = [int(hexc[i:i + 2], 16) / 255 for i in (1, 3, 5)]
        m = mat(name, tuple(c ** 2.2 for c in rgb))
    return m


def q(a, bits):
    """2 の bits 乗分の 1 の刻みにそろえる。見た目は変わらず、FBX（倍精度を圧縮して持つ）が小さくなる（GitHub は 100 MB まで。2026-12-25）"""
    return np.round(a * 2.0 ** bits) / 2.0 ** bits


def turn(p, lie):
    x, y, z = p[:, 0], p[:, 1], p[:, 2]
    return np.stack((x, z, -y) if lie else (-x, -y, z), 1)


done, total, rays, t0 = [], 0, 0, time.time()
for key, info in data['kits'].items():
    f = HERE + f"out/{key.replace('@', '~')}/mesh.npz"
    if not os.path.exists(f):
        print("無い:", key)
        continue
    for o in [o for o in bpy.data.objects if o.name == key or o.name.startswith(key + "__")]:
        bpy.data.objects.remove(o, do_unlink=True)
    z = np.load(f)
    shape = key.split('@')[0].split('-')[0].rsplit('_', 1)[1]
    w, h, d = info['size']
    scale = np.array([1 / w, 1 / d, (2 if shape in ('cylinder', 'capsule') else 1) / h])
    groups = {}
    for name in info['mats']:
        groups.setdefault(name.split('.')[0], []).append(name)
    kit_tris = 0
    # すき間の陰り：全部の素材を 1 つの形として計算し、素材ごとに分けて使う（中の計算は計画の形＝mm のまま）
    every = [n for v in groups.values() for n in v]
    P, T, at = [], [], {}
    base = 0
    for n in every:
        at[n] = base
        P.append(z[f"{n or '_'}|p"].astype(float)); T.append(z[f"{n or '_'}|t"].astype(int) + base)
        base += len(P[-1])
    # 陰りは形ごとに時間がかかるので、形が変わっていなければ前の計算を使う（2026-12-25）
    cache = os.path.dirname(f) + "/ao.npy"
    if os.path.exists(cache) and os.path.getmtime(cache) > max(os.path.getmtime(f), os.path.getmtime(ao.__file__)) and len(np.load(cache)) == base:
        shade = np.load(cache)
    else:
        shade, pts = ao.solve(np.concatenate(P), np.concatenate(T))
        rays += pts * ao.RAYS
        np.save(cache, shade)
    for child, names in groups.items():
        co, no, tr, mi, mats, sh = [], [], [], [], [], []
        base = 0
        for nme in names:
            p, nn, t = (z[f"{nme or '_'}|{c}"] for c in 'pnt')
            m = info['mats'][nme]
            if m not in mats:
                mats.append(m)
            co.append(turn(p.astype(float), info['lie']) * scale)
            no.append(turn(nn.astype(float), info['lie']) / scale)
            tr.append(t + base)
            sh.append(shade[at[nme]:at[nme] + len(p)])
            mi += [mats.index(m)] * len(t)
            base += len(p)
        if len(mats) > 1:
            raise SystemExit(f"{key}__{child}: 1つの子に素材が2つあります {mats}")
        co, no, tr = np.concatenate(co), np.concatenate(no), np.concatenate(tr)
        no /= np.maximum(1e-9, np.linalg.norm(no, axis=1))[:, None]
        nme = key + (f"__{child}" if child else "")
        co, no = q(co, 17), q(no, 10)
        me = bpy.data.meshes.new(nme)
        me.from_pydata(co.tolist(), [], tr.tolist())
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        me.normals_split_custom_set([tuple(no[i]) for i in tr.reshape(-1)])
        # 質感の画像用の UV：面の向きごとに平面へ投影（部品 1 つ分 = 1）
        fn = np.abs(np.cross(co[tr[:, 1]] - co[tr[:, 0]], co[tr[:, 2]] - co[tr[:, 0]]))
        ax = fn.argmax(1)
        uv = np.empty((len(tr), 3, 2))
        for a, (i, j) in enumerate(((1, 2), (0, 2), (0, 1))):
            uv[ax == a] = co[tr[ax == a]][:, :, [i, j]]
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", q(uv, 12).reshape(-1).tolist())
        col = np.ones((len(co), 4), np.float32)
        col[:, :3] = q(np.concatenate(sh), 8)[:, None]
        me.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT').data.foreach_set("color", col.reshape(-1))
        me.materials.append(material(mats[0]))
        o = bpy.data.objects.new(nme, me)
        C.objects.link(o)
        kit_tris += len(tr)
    total += kit_tris
    done.append(key)

objs = [o for o in C.objects if o.type == 'MESH' and o.name.startswith('KIT_')]
bpy.ops.object.select_all(action='DESELECT')
for o in objs:
    o.location = (0, 0, 0)
    o.hide_set(False)
    o.select_set(True)
TMP = HERE + "out/PartKit.fbx"        # いったん外に書いてから写す（Assets の側は、ほかのプログラムが読んでいる間は書けないことがある）
bpy.ops.export_scene.fbx(filepath=TMP, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=True,
                         mesh_smooth_type='OFF', object_types={'MESH'}, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', colors_type='LINEAR')
if '--no-copy' in sys.argv:        # 大きさだけを見る（Unity が動いていて Assets に書けないとき）
    raise SystemExit(f"写さずに終わる：{os.path.getsize(TMP) / 1e6:.1f} MB")
for i in range(60):
    try:
        shutil.copyfile(TMP, OUT)
        break
    except OSError as e:
        print("写し直す:", e)
        time.sleep(2)
else:
    raise SystemExit("PartKit.fbx を Assets に写せませんでした")
json.dump({k: data['kits'][k]['fit'] for k in done}, open(FIT, 'w', encoding='utf-8', newline='\n'), indent=0, separators=(',', ':'))
print(f"CAD {len(done)} キット {total} 三角形、残り {len({o.name.split('__')[0] for o in objs}) - len(done)} キット、書き出し {os.path.getsize(OUT) / 1e6:.1f} MB、陰りの線 {rays / 1e6:.1f} 百万本 {time.time() - t0:.0f} 秒")
