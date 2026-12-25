# 光の画像のざらつきを取る（OpenImageDenoise）：blender.exe -b --factory-startup -P denoise.py -- 名前…
#   1 回目は明るさそのもの、2 回目は x = sqrt(L / (1 + L)) に詰めた値で（暗い所・白い塗装に残る細かなむらを消す）
#   out/lmf_<名前>.npy（無ければ lm_<名前>.exr）→ out/lmd_<名前>.npy（下の行から）
import bpy, sys, os
import numpy as np
sys.path.insert(0, 'D:/IMPOSSIBLE_LAB/ArtSource/blender/lab_photo')
from conf import W
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.render.resolution_percentage = 100
if not sc.camera:
    c = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(c); sc.camera = c
sc.render.use_compositing = True
sc.render.image_settings.file_format = 'OPEN_EXR'; sc.render.image_settings.color_depth = '16'; sc.render.image_settings.color_mode = 'RGB'


def read(im):
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], 4)


def run(im, hdr):
    g = bpy.data.node_groups.new('dn', 'CompositorNodeTree')
    sc.compositing_node_group = g
    i = g.nodes.new('CompositorNodeImage'); i.image = im
    d = g.nodes.new('CompositorNodeDenoise')
    d.inputs['HDR'].default_value = hdr
    g.interface.new_socket('Image', in_out='OUTPUT', socket_type='NodeSocketColor')
    o = g.nodes.new('NodeGroupOutput')
    g.links.new(i.outputs[0], d.inputs[0]); g.links.new(d.outputs[0], o.inputs[0])
    sc.render.resolution_x, sc.render.resolution_y = im.size
    sc.render.filepath = W + 'dn_tmp.exr'
    bpy.ops.render.render(write_still=True)
    r = bpy.data.images.load(W + 'dn_tmp.exr'); a = read(r)[..., :3].copy(); bpy.data.images.remove(r)
    return a


for name in sys.argv[sys.argv.index('--') + 1:]:
    if os.path.exists(W + f'lmf_{name}.npy'):           # 島の外を埋めた版（smooth.py mask）
        f = np.load(W + f'lmf_{name}.npy'); im = bpy.data.images.new('f', f.shape[1], f.shape[0], float_buffer=True)
        im.pixels.foreach_set(np.concatenate([f, np.ones(f.shape[:2] + (1,), np.float32)], 2).reshape(-1)); im.filepath_raw = W + 'dn_f.exr'; im.file_format = 'OPEN_EXR'; im.save()
        im = bpy.data.images.load(W + 'dn_f.exr', check_existing=False)
    else:
        im = bpy.data.images.load(W + f'lm_{name}.exr')
    L = np.maximum(run(im, True), 0)
    x = np.sqrt(L / (1 + L))
    for k in range(2):
        t = bpy.data.images.new('t', *im.size, float_buffer=True)
        t.pixels.foreach_set(np.concatenate([x, np.ones(x.shape[:2] + (1,), np.float32)], 2).astype(np.float32).reshape(-1))
        t.filepath_raw = W + 'dn_in.exr'; t.file_format = 'OPEN_EXR'; t.save(); bpy.data.images.remove(t)
        t = bpy.data.images.load(W + 'dn_in.exr', check_existing=False)
        x = np.clip(run(t, False), 0, .998)
    np.save(W + f'lmd_{name}.npy', x * x / (1 - x * x))
    print('@@denoised', name, tuple(im.size), flush=True)
for f in ('dn_in.exr', 'dn_tmp.exr', 'dn_f.exr'):
    if os.path.exists(W + f):
        os.remove(W + f)
