# 光を計算して画像と頂点に焼き込む：blender.exe -b out/room_uv.blend -P bake.py -- <LM_floor,LM_room,LM_dev,LM_top,LM_arm,LM_door,verts,pano,table,lut> <枚数>
#   アームの動く所は、LM_arm を焼くとき以外は隠す（動かしたとき、床や台に影が残らないように）
# 書き出し：out/lm_<名前>.exr（光の強さそのもの）、out/pano.exr（映り込み用の全天球）、out/lut.png（色の仕上げの表）、頂点の光は out/verts.npz
import bpy, bmesh, sys, time, math
import numpy as np
sys.path.insert(0, 'D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo')
from conf import W, RAIN, FLOOR, PANO, SPP
a = sys.argv[sys.argv.index('--') + 1:]
what, spp = a[0].split(','), int(a[1]) if len(a) > 1 else 64
from kit import EXPOSURE, of_arm
sc = bpy.context.scene
sc.view_settings.exposure = EXPOSURE
sc.cycles.samples = spp
sc.cycles.use_adaptive_sampling = False
sc.cycles.use_denoising = False
sc.cycles.max_bounces = 8
sc.cycles.diffuse_bounces = 6


def rough_metals(on):
    """金属は拡散の光を持たないので、焼き込みのときだけ塗装として扱う。"""
    for m in bpy.data.materials:
        b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m.node_tree else None
        if b and on:
            for l in list(b.inputs['Metallic'].links):
                m.node_tree.links.remove(l)
            b.inputs['Metallic'].default_value = 0
            for l in list(b.inputs['Normal'].links):        # 細かな凹凸は光の画像に入れない
                m.node_tree.links.remove(l)


def arms(show):
    for q in bpy.data.objects:
        if of_arm(q.name):
            q.hide_render = not show


arms(False)
for q in bpy.data.objects:                  # 丸い面のふちに、面の粗さのせいで出る黒い影を防ぐ
    if q.type == 'MESH':
        q.shadow_terminator_geometry_offset = .1; q.shadow_terminator_shading_offset = .06


def bake(o, target, uv='', margin=16):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True); bpy.context.view_layer.objects.active = o
    t = time.time()
    r = bpy.ops.object.bake(type='DIFFUSE', pass_filter={'DIRECT', 'INDIRECT'}, margin=margin, margin_type='EXTEND', use_clear=True, target=target, uv_layer=uv)
    print('@@bake', o.name, r, round(time.time() - t), '秒', flush=True)


if 'pano' in what:
    # 中央の装置とアームは、床の映り込みでずれて見えるので除いて写す（実験場は、中央に物が無いのでそのまま）
    o = bpy.data.objects['LM_dev']
    c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c)
    bm = bmesh.new(); bm.from_mesh(c.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not RAIN and f.material_index < 2 and f.calc_center_median().z < 3], context='FACES'); bm.to_mesh(c.data)
    o.visible_camera = False
    for g in () if RAIN else ('glow_warm', 'glow_cyan', 'screen'):          # 発明台の光る線も除く（pano は 1 回の実行で単独に）
        q = bpy.data.objects[g].data
        bm = bmesh.new(); bm.from_mesh(q)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < 3 and f.calc_center_median().xy.length < 1.62], context='FACES'); bm.to_mesh(q)
    c.visible_diffuse = c.visible_glossy = c.visible_shadow = c.visible_transmission = False
    cam = bpy.data.cameras.new('pano'); cam.type = 'PANO'; cam.panorama_type = 'EQUIRECTANGULAR'
    co = bpy.data.objects.new('pano', cam); sc.collection.objects.link(co)
    co.location = PANO; co.rotation_euler = (math.pi / 2, 0, 0)     # 画像の中央が奥（+Y）
    sc.camera = co
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 2048, 1024, 100
    sc.cycles.use_denoising = True
    sc.render.image_settings.file_format = 'OPEN_EXR'
    sc.render.image_settings.color_depth = '16'
    sc.render.film_transparent = True; sc.render.image_settings.color_mode = 'RGBA'      # 外の景色は A に抜いておき、Unity で別に引く（遠くにあるため）
    sc.render.filepath = W + 'pano.exr'
    t = time.time(); bpy.ops.render.render(write_still=True); print('@@pano', round(time.time() - t), '秒')
if 'lut' in what:
    n = 32
    im = bpy.data.images.new('lut', n * n, n, float_buffer=True)
    ax = 2.0 ** (np.arange(n) / (n - 1) * 16 - 10) - 2.0 ** -10
    px = np.ones((n, n * n, 4), np.float32)
    px[..., 0] = np.tile(ax, n)[None, :]
    px[..., 1] = ax[:, None]
    px[..., 2] = np.repeat(ax, n)[None, :]
    im.pixels.foreach_set(px.reshape(-1))
    sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGB'; sc.render.image_settings.color_depth = '8'
    im.save_render(W + 'lut.png', scene=sc)
    print('@@lut')
if 'table' in what:
    # 床に映る発明台：側面を外から筒の画像に写す（u は奥を 0 とする右回り、v は高さ 0〜0.94 m）
    n, H, R = 192, .94, 1.62
    co = [(R * math.sin(math.tau * i / n), R * math.cos(math.tau * i / n), z) for i in range(n + 1) for z in (0.0, H)]
    me = bpy.data.meshes.new('side'); me.from_pydata(co, [], [(2 * i + 2, 2 * i, 2 * i + 1, 2 * i + 3) for i in range(n)])
    uv = me.uv_layers.new(name='UVMap')
    for f in me.polygons:
        for li in f.loop_indices:
            v = me.loops[li].vertex_index
            uv.data[li].uv = (v // 2 / n, v % 2)
    print('@@side 外向き', me.polygons[0].normal.y > 0)
    m = bpy.data.materials.new('side'); m.use_nodes = True
    t = m.node_tree.nodes.new('ShaderNodeTexImage'); im = bpy.data.images.new('side', 1024, 128, float_buffer=True); t.image = im; m.node_tree.nodes.active = t
    me.materials.append(m)
    o = bpy.data.objects.new('side', me); sc.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT')
    for q in ('LM_dev', 'glow_warm', 'glow_cyan', 'screen'):
        bpy.data.objects[q].select_set(True)
    o.select_set(True); bpy.context.view_layer.objects.active = o
    t0 = time.time()
    print('@@table', bpy.ops.object.bake(type='COMBINED', use_selected_to_active=True, cage_extrusion=.03, max_ray_distance=.6, margin=0), round(time.time() - t0), '秒')
    im.filepath_raw = W + 'table.exr'; im.file_format = 'OPEN_EXR'; im.save()
    bpy.data.objects.remove(o, do_unlink=True)
from conf import RES
if len(a) > 2:                              # 試し：枚数をじかに決める
    SPP = {k: int(a[2]) for k in SPP}
rough_metals(True)
for name in what:
    if not name.startswith('LM_'):
        continue
    o = bpy.data.objects[name]
    spp = SPP[name]; sc.cycles.samples = spp
    if name == 'LM_floor':
        # 床と格子は、すぐ上の見えない円板で受けた光を分け合う（格子の細い桟に 1 本ずつ焼かない）
        R, n = 11.71, 96
        me = bpy.data.meshes.new('floorlight')
        ring = [(R * math.cos(math.tau * i / n), R * math.sin(math.tau * i / n), .004) for i in range(n)]
        if RAIN:                        # 壁の外と、トンネルのわきは除く
            ring = [(x, y, .004) for x, y in ((-9.99, -11.99), (9.99, -11.99), (9.99, 7.99), (4.55, 7.99), (4.55, 18.5), (10.9, 18.6), (10.9, 31.7), (-10.9, 31.7), (-10.9, 18.6), (-4.55, 18.5), (-4.55, 7.99), (-9.99, 7.99))]
        n = len(ring); me.from_pydata(ring, [], [tuple(range(n))])
        me.uv_layers.new(name='Lightmap')
        for l in me.loops:
            p = me.vertices[l.vertex_index].co
            me.uv_layers['Lightmap'].data[l.index].uv = ((p.x - FLOOR[0]) / FLOOR[2], (p.y - FLOOR[1]) / FLOOR[3])
        me.materials.append(bpy.data.materials.new('floorlight')); me.materials[0].use_nodes = True
        o = bpy.data.objects.new('floorlight', me); sc.collection.objects.link(o)
        o.visible_camera = o.visible_diffuse = o.visible_glossy = o.visible_shadow = o.visible_transmission = False
    size = RES[name]
    arms(name == 'LM_arm')
    im = bpy.data.images.new(name, size, size, float_buffer=True, alpha=True)
    for m in o.data.materials:
        nt = m.node_tree
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = im
        for n in nt.nodes:
            n.select = False
        t.select = True; nt.nodes.active = t
    o.data.uv_layers.active = o.data.uv_layers['Lightmap']
    bake(o, 'IMAGE_TEXTURES', 'Lightmap')
    im.filepath_raw = W + f'lm_{name[3:]}.exr'; im.file_format = 'OPEN_EXR'; im.save()
arms(False)
if 'verts' in what:
    out = {}
    sc.cycles.samples = SPP['verts']
    for o in [o for o in bpy.data.objects if o.name.startswith('ph_')]:
        me = o.data
        c = me.color_attributes.new('Light', 'FLOAT_COLOR', 'POINT')
        me.color_attributes.active_color = c
        bake(o, 'VERTEX_COLORS')
        v = np.empty(len(me.vertices) * 4, np.float32); me.color_attributes['Light'].data.foreach_get('color', v)
        out[o.name] = v.reshape(-1, 4)[:, :3]
        print('@@v', o.name, len(me.vertices), out[o.name].mean(0))
    np.savez_compressed(W + 'verts.npz', **out)
