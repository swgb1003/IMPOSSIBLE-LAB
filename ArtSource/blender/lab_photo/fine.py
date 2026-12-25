# 低い机の天板を細かく割る：blender.exe -b out/room_uv.blend -P fine.py（uv.py の後、bake.py の前）
# 小物の光は頂点に持たせる。天板が長さ 1.2 m の三角形のままだと、上に置いた本の真下の暗さが机じゅうに広がって見えるため。
import os, sys, bpy, bmesh, numpy as np
if os.environ.get('LAB') == 'rain':
    sys.exit(0)                 # 実験場には机と本が無い
SEEN = os.path.join(os.path.dirname(bpy.data.filepath), 'seen.npz')        # 見える面の仕分け（seen.py）も、割った後の面に合わせて書き直す
o = bpy.data.objects['ph_modern_coffee_table_01']; me = o.data
b = bpy.data.objects['ph_binder_notebook'].data
B = np.array([v.co for v in b.vertices]); B = B[B[:, 2] < .6]              # 机の上の本（もう 1 冊は作業机の上）
mid, half = (B.min(0) + B.max(0)) / 2, (B.max(0) - B.min(0)) / 2
n0 = len(me.polygons)
N = np.empty(len(me.loops) * 3, np.float32); me.corner_normals.foreach_get('vector', N)
me.attributes.new('nn', 'FLOAT_VECTOR', 'CORNER').data.foreach_set('vector', N)
seen = dict(np.load(SEEN)); assert len(seen[o.name]) == n0, (len(seen[o.name]), n0)
me.attributes.new('seen', 'INT', 'FACE').data.foreach_set('value', seen[o.name].astype(np.int32))
bm = bmesh.new(); bm.from_mesh(me)
for _ in range(9):
    es = set()
    for f in bm.faces:
        if f.normal.z < .9 or f.calc_center_median().z < .3:
            continue
        for e in f.edges:
            m = (e.verts[0].co + e.verts[1].co) / 2; L = e.calc_length()
            # 辺がどれだけ本に近いか（辺の半分の長さを引いて、長い辺を見落とさない）
            d = max(abs(m.x - mid[0]) - half[0], abs(m.y - mid[1]) - half[1], 0) - L / 2
            if L > (.04 if d < .08 else .15):
                es.add(e)
    if not es:
        break
    bmesh.ops.subdivide_edges(bm, edges=list(es), cuts=1)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
bm.to_mesh(me); bm.free()
N = np.empty(len(me.loops) * 3, np.float32); me.attributes['nn'].data.foreach_get('vector', N)
N = N.reshape(-1, 3); N /= np.maximum(1e-6, np.linalg.norm(N, axis=1))[:, None]
q = np.empty(len(me.polygons), np.int32); me.attributes['seen'].data.foreach_get('value', q)
seen[o.name] = q.astype(seen[o.name].dtype); np.savez_compressed(SEEN, **seen)
for k in ('nn', 'seen'):
    me.attributes.remove(me.attributes[k])
me.normals_split_custom_set(N.tolist())
print('@@fine', '面', n0, '→', len(me.polygons), '点', len(me.vertices), '見える面', int((q > 0).sum()), '残りの長い辺', len(es))
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
