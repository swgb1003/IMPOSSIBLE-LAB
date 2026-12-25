# Unity へ渡す形を書き出す：blender.exe -b out/room_uv.blend -P export.py
#   Assets/_ImpossibleLab/Art/LabPhoto/Models/LabPhoto_{Room,Props}.fbx と LabPhoto.json（素材の割り当て）。LAB=rain のときは RainPhoto
#   名前の終わり：U＝2 階からだけ見える面、G＝実験ゲートの奥（扉が開いている間だけ描く）、__m＝動く物、glow_lamp__ring＝天井の装置の光の輪
#   1 つの物 = 1 つの素材。見えない所を描かずに済むよう、方位で 8 つに分ける。点の色は、塗装＝色、小物＝焼いた光
import bpy, sys, os, json, math, shutil
import numpy as np
sys.path.insert(0, 'D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo')
from conf import W, A, RAIN, NAME
from kit import GLOW, SETS, moving
os.makedirs(A + 'Models', exist_ok=True); os.makedirs(A + 'Textures/Props', exist_ok=True)
light = np.load(W + 'verts.npz') if os.path.exists(W + 'verts.npz') else {}
seen = np.load(W + 'seen.npz') if os.path.exists(W + 'seen.npz') else {}     # どこに立っても見えない三角形は渡さない（seen.py）
enc = lambda L: np.sqrt(np.maximum(L, 0) / (1 + np.maximum(L, 0)))
room, props, mats = [], [], {}


def arrays(o):
    me = o.data
    me.calc_loop_triangles()
    n = len(me.loop_triangles)
    g = lambda c, a, k, t=np.float32: (lambda x: (c.foreach_get(a, x), x.reshape(-1, k) if k > 1 else x)[1])(np.empty(len(c) * k, t))
    lp = g(me.loop_triangles, 'loops', 3, np.int32)
    d = dict(co=g(me.vertices, 'co', 3), tri=g(me.loop_triangles, 'vertices', 3, np.int32), no=g(me.corner_normals, 'vector', 3)[lp],
             uv=g(me.uv_layers['UVMap'].data, 'uv', 2)[lp], mr=g(me.uv_layers['MetalRough'].data, 'uv', 2)[lp],
             col=g(me.color_attributes['Col'].data, 'color', 4)[lp], mi=g(me.loop_triangles, 'material_index', 1, np.int32))
    d['lm'] = g(me.uv_layers['Lightmap'].data, 'uv', 2)[lp] if 'Lightmap' in me.uv_layers else None
    return d


def cut(d, mask, name, into, ratio=1.0):
    for key, end in (('up', 'U'), ('gate', 'G')):          # PhotoLab が、目の高さと扉の開きで切り替える
        q = d[key] & mask
        piece(d, q, name + end, into, ratio)
        mask = mask & ~q
    piece(d, mask, name, into, ratio)


def piece(d, mask, name, into, ratio):
    if not mask.any():
        return
    t = d['tri'][mask]
    ids, inv = np.unique(t, return_inverse=True)
    co = d['co'][ids] * (-1, -1, 1)             # FBX にすると左右・前後が逆になるので、先に半回転しておく
    me = bpy.data.meshes.new(name)
    me.from_pydata(co.tolist(), [], inv.reshape(-1, 3).tolist())
    me.polygons.foreach_set('use_smooth', [True] * len(t))
    for nm, key in (('UVMap', 'uv'), ('MetalRough', 'mr'), ('Lightmap', 'lm')):
        if d[key] is not None:
            me.uv_layers.new(name=nm).data.foreach_set('uv', d[key][mask].reshape(-1))
    c = me.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER')
    c.data.foreach_set('color', d['col'][mask].reshape(-1))
    if ratio == 1:
        me.normals_split_custom_set((d['no'][mask].reshape(-1, 3) * (-1, -1, 1)).tolist())
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    if ratio < 1:                               # 葉：面を間引く（法線は計算し直す）
        md = o.modifiers.new('d', 'DECIMATE'); md.ratio = ratio
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        o.modifiers.clear(); o.data = me
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    into.append(o)


def tex_of(sock):
    """差し込み口につながる画像（法線・分ける節の先もたどる）。"""
    todo = [l.from_node for l in sock.links]
    while todo:
        n = todo.pop()
        if n.type == 'TEX_IMAGE':
            return n.image
        todo += [l.from_node for s in n.inputs for l in s.links]


for o in list(bpy.data.objects):
    if o.type != 'MESH':
        continue
    d = arrays(o)
    if o.name in seen and len(seen[o.name]) == len(d['tri']):
        keep = seen[o.name] > 0
        d['up'] = seen[o.name] == 2             # 2 階からだけ見える（1 階にいるときは描かない）
        for k in d:
            if k != 'co' and d[k] is not None:
                d[k] = d[k][keep]
    else:
        d['up'] = np.zeros(len(d['tri']), bool)
    cen = d['co'][d['tri']].mean(1)
    d['gate'] = np.zeros(len(cen), bool) if RAIN else (d['co'][d['tri']][..., 0].min(1) > 8.21) & (cen[:, 0] < 11.05) & (np.abs(cen[:, 1]) < 1.95) & (cen[:, 2] < 3.4) & (o.name not in ('LM_floor', 'window')) & (not moving(o.name))
    sec = (np.floor((np.degrees(np.arctan2(cen[:, 0], cen[:, 1])) + 22.5) / 45).astype(int)) % 8
    if o.name.startswith('ph_'):
        m = o.data.materials[0]
        b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        info = {'kind': 'prop', 'alpha': bool(b.inputs['Alpha'].links), 'color': list(b.inputs['Base Color'].default_value)[:3], 'rough': b.inputs['Roughness'].default_value, 'metal': b.inputs['Metallic'].default_value}
        for key, s in (('base', 'Base Color'), ('normal', 'Normal'), ('arm', 'Roughness')):
            im = tex_of(b.inputs[s])
            if im:
                src = bpy.path.abspath(im.filepath)
                dst = f"{o.name}_{key}{os.path.splitext(src)[1]}"
                if os.path.exists(src):
                    shutil.copyfile(src, A + 'Textures/Props/' + dst)
                else:
                    im.filepath_raw = A + 'Textures/Props/' + dst; im.save()
                info[key] = dst
        mats[o.name] = info
        if o.name in light:
            L = enc(light[o.name])[d['tri']]
            d['col'] = np.concatenate([L, np.ones(L.shape[:2] + (1,), np.float32)], 2)
        big = len(d['tri']) > 9000              # 植物はあちこちにあるので方位で分ける
        ratio = {'ph_pachira_aquatica_01_leaves': .5, 'ph_anthurium_botany_01': .55}.get(o.name, 1.0)
        for s in (range(8) if big else [None]):
            cut(d, (sec == s) if big else np.ones(len(sec), bool), f'{o.name}__{s if big else "a"}', props, ratio)
        continue
    names = SETS.get(o.name, [o.name])
    for k, g in enumerate(names):
        q = d['mi'] == k
        if g == 'paint.grate':                  # 格子の奥は暗い（光は床の高さの分しか焼いていない）
            z = d['co'][d['tri'][q]][..., 2:3]
            t = np.clip((z + .034) / .028, 0, 1)
            c = d['col'][q]; c[..., :3] *= .18 + .82 * t * t * (3 - 2 * t); d['col'][q] = c
        info = {'kind': 'paint' if g.startswith('paint') else {'glass': 'glass', 'window': 'window', 'sky': 'sky', 'screen': 'screen', 'floor': 'tex', 'slabtop': 'tex', 'concrete': 'tex', 'oak': 'tex', 'ceil': 'flat'}.get(g, 'glow')}
        if o.name in SETS:
            info['lm'] = o.name
        if g.startswith('glow_'):
            info['power'] = GLOW[g[5:].split('.')[0]][1]
        mats[g] = info
        if moving(o.name):
            cut(d, q, g + '__m', room)
        elif g == 'glow_lamp' and not RAIN:     # 天井の装置の下面の輪は、アプリが明るさを変える
            ring = (np.hypot(cen[:, 0], cen[:, 1]) < 1.7) & (cen[:, 2] < 3.92) & (cen[:, 2] > 3.86)
            cut(d, q & ring, g + '__ring', room); cut(d, q & ~ring, g + '__a', room)
        elif g in ('paint.dev', 'paint.top') and not RAIN:
            cut(d, q, g + ('__table' if g == 'paint.dev' else '__drum'), room)
        elif g == 'paint.arm':
            cut(d, q & (cen[:, 0] < 0), g + '__left', room); cut(d, q & (cen[:, 0] > 0), g + '__right', room)
        elif g == 'floor' or q.sum() < 1500:
            cut(d, q, g + '__a', room)
        else:
            for s in range(8):
                cut(d, q & (sec == s), f'{g}__{s}', room)
for name, obs, col in (('Room', room, 'SRGB'), ('Props', props, 'LINEAR')):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    p = A + f'Models/{NAME}_{name}.fbx'
    bpy.ops.export_scene.fbx(filepath=p, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True, mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type=col, bake_anim=False, path_mode='STRIP', add_leaf_bones=False)
    print('@@fbx', name, len(obs), '個', sum(len(o.data.polygons) for o in obs), '三角形', round(os.path.getsize(p) / 1e6, 1), 'MB')
json.dump(mats, open(A + NAME + '.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('@@mats', len(mats), '点の光', len(light))
