# sculpt（3D Builds のやわらかい形）の STL を、決めた数の三角形まで減らす（2026-12-25）。法線は、減らす前の形のいちばん近い所から取る
# blender -b --factory-startup -P thin.py -- 入力.stl 出力.npz 三角形の数
import bpy, sys
import numpy as np
from mathutils.kdtree import KDTree
src, out, tris = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.stl_import(filepath=src)
ob = bpy.context.object
me = ob.data
v = len(me.vertices); P = np.empty(v * 3, np.float32); N = P.copy()
me.vertices.foreach_get('co', P); me.vertex_normals.foreach_get('vector', N)
P, N = P.reshape(-1, 3), N.reshape(-1, 3)
many = sum(len(p.vertices) - 2 for p in me.polygons)
if many > int(tris):
    m = ob.modifiers.new('d', 'DECIMATE'); m.ratio = int(tris) / many; m.use_collapse_triangulate = True
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh()
me.calc_loop_triangles()
p = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', p); p = p.reshape(-1, 3)
t = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('vertices', t); t = t.reshape(-1, 3)
kd = KDTree(v)
for i, c in enumerate(P): kd.insert(c, i)
kd.balance()
n = np.zeros_like(p)
for i, c in enumerate(p):
    for _, j, d in kd.find_n(c, 4): n[i] += N[j] / (d + .05)
n /= np.maximum(1e-9, np.linalg.norm(n, axis=1))[:, None]
np.savez(out, p=p, n=n, t=t)
print(f'{many} → {len(t)} 三角形')
