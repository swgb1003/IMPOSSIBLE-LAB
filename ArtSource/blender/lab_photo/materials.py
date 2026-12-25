# 素材（光の計算で使う。Unity の側の見え方もこの値に合わせる）
TEX = PH + "textures/"


def nodes(m):
    m.use_nodes = True
    nt = m.node_tree
    b = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None) or nt.nodes.new('ShaderNodeBsdfPrincipled')
    out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None) or nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(b.outputs['BSDF'], out.inputs['Surface'])
    return nt, b


def img(nt, path, linear=False):
    t = nt.nodes.new('ShaderNodeTexImage')
    t.image = bpy.data.images.load(path, check_existing=True)
    if linear:
        t.image.colorspace_settings.name = 'Non-Color'
    u = nt.nodes.new('ShaderNodeUVMap')
    u.uv_map = 'UVMap'
    nt.links.new(u.outputs[0], t.inputs[0])
    return t


# 画像の素材（textures.py が作る。RGB＝色、A＝粗さ）：画像の名前, 粗さの足し, 法線の強さ
TEXMAT = {'floor': ('floor', 0, .35), 'slabtop': ('floor', .25, .35), 'concrete': ('concrete', 0, .8), 'oak': ('oak', 0, .5)}


def wet_floor(nt, b, color, rough):
    """実験場の床：濡れ具合の画像（wet.py。0＝乾いている、1＝水がたまっている）で、色を暗く、面をなめらかにする。"""
    from conf import FLOOR
    ge = nt.nodes.new('ShaderNodeNewGeometry'); mp = nt.nodes.new('ShaderNodeMapping'); t = nt.nodes.new('ShaderNodeTexImage')
    t.image = bpy.data.images.load(WORK + 'wet.png', check_existing=True); t.image.colorspace_settings.name = 'Non-Color'; t.extension = 'EXTEND'
    mp.inputs['Location'].default_value = (-FLOOR[0] / FLOOR[2], -FLOOR[1] / FLOOR[3], 0); mp.inputs['Scale'].default_value = (1 / FLOOR[2], 1 / FLOOR[3], 1)
    nt.links.new(ge.outputs['Position'], mp.inputs[0]); nt.links.new(mp.outputs[0], t.inputs[0])
    dark = nt.nodes.new('ShaderNodeMapRange'); dark.inputs[1].default_value = 0; dark.inputs[2].default_value = .6; dark.inputs[3].default_value = 1; dark.inputs[4].default_value = .5
    nt.links.new(t.outputs[0], dark.inputs[0])
    mul = nt.nodes.new('ShaderNodeVectorMath'); mul.operation = 'SCALE'
    nt.links.new(color, mul.inputs[0]); nt.links.new(dark.outputs[0], mul.inputs['Scale']); nt.links.new(mul.outputs[0], b.inputs['Base Color'])
    mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'FLOAT'
    nt.links.new(t.outputs[0], mix.inputs[0]); nt.links.new(rough.outputs[0], mix.inputs[2]); mix.inputs[3].default_value = .03
    rough.inputs[1].default_value = .20
    nt.links.new(mix.outputs[0], b.inputs['Roughness'])


def material_for(g):
    if g.startswith('ph_'):
        return bpy.data.materials[g[3:]]
    m = bpy.data.materials.new('M_' + g)
    nt, b = nodes(m)
    if g.startswith('paint'):
        a = nt.nodes.new('ShaderNodeVertexColor'); a.layer_name = 'Col'
        nt.links.new(a.outputs[0], b.inputs['Base Color'])
        u = nt.nodes.new('ShaderNodeUVMap'); u.uv_map = 'MetalRough'
        s = nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(u.outputs[0], s.inputs[0])
        nt.links.new(s.outputs[0], b.inputs['Metallic'])
        nt.links.new(s.outputs[1], b.inputs['Roughness'])
    elif g in TEXMAT:
        name, add, bump = TEXMAT[g]
        t = img(nt, TEXDIR + f'{name}_BR.png')
        t.image.alpha_mode = 'CHANNEL_PACKED'
        nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
        ma = nt.nodes.new('ShaderNodeMath'); ma.operation = 'ADD'; ma.inputs[1].default_value = add
        nt.links.new(t.outputs['Alpha'], ma.inputs[0])
        nt.links.new(ma.outputs[0], b.inputs['Roughness'])
        if RAIN and g == 'floor':
            wet_floor(nt, b, t.outputs['Color'], ma)
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.uv_map = 'UVMap'; nm.inputs['Strength'].default_value = bump
        nt.links.new(img(nt, TEXDIR + f'{name}_N.png', True).outputs[0], nm.inputs['Color'])
        nt.links.new(nm.outputs[0], b.inputs['Normal'])
    elif g == 'ceil':
        b.inputs['Base Color'].default_value = (*lin('#dcdbd7'), 1); b.inputs['Roughness'].default_value = .8
    elif g.startswith('glow_'):
        c, k = GLOW[g[5:].split('.')[0]]
        b.inputs['Base Color'].default_value = (0, 0, 0, 1)
        b.inputs['Emission Color'].default_value = (*c, 1); b.inputs['Emission Strength'].default_value = k
    elif g == 'screen':
        p = TEXDIR + ('screens_rain.png' if RAIN else 'screens.png')
        b.inputs['Base Color'].default_value = (.01, .012, .015, 1); b.inputs['Roughness'].default_value = .18
        if os.path.exists(p):
            nt.links.new(img(nt, p).outputs[0], b.inputs['Emission Color'])
        else:
            b.inputs['Emission Color'].default_value = (.05, .3, .5, 1)
        b.inputs['Emission Strength'].default_value = 1.9
    elif g in ('glass', 'window', 'sky'):
        # 影の計算が遅くならないよう、屈折させない薄いガラスにする
        tr = nt.nodes.new('ShaderNodeBsdfTransparent'); tr.inputs[0].default_value = (.93, .965, .96, 1)
        gl = nt.nodes.new('ShaderNodeBsdfGlossy'); gl.inputs['Roughness'].default_value = .02
        fr = nt.nodes.new('ShaderNodeFresnel'); fr.inputs[0].default_value = 1.45
        lp = nt.nodes.new('ShaderNodeLightPath')
        mu = nt.nodes.new('ShaderNodeMath'); mu.operation = 'MULTIPLY'
        nt.links.new(fr.outputs[0], mu.inputs[0]); nt.links.new(lp.outputs['Is Camera Ray'], mu.inputs[1])
        mx = nt.nodes.new('ShaderNodeMixShader')
        nt.links.new(mu.outputs[0], mx.inputs[0]); nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(gl.outputs[0], mx.inputs[2])
        out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
        nt.links.new(mx.outputs[0], out.inputs['Surface'])
    return m
