# 光：景色の写真（meadow_2）の空＋太陽、窓の入口、照明器具の光る面
SUN_AZ, SUN_EL, SUN_POWER = 100.0, 30.0, 11.0       # 太陽の向き（奥から右回り）・高さ
scene = bpy.context.scene
hdr = PH + "hdri/meadow_2_4k.hdr"
soft = HERE + "out/sky_soft.exr"


def sky():
    """太陽の円盤だけを抜いた空（太陽は別の灯で置く）。返り値は (画像, 太陽の u・v)。"""
    im = bpy.data.images.load(hdr)
    w, h = im.size
    px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    lum = px[..., :3].mean(2)
    j, i = np.unravel_index(lum.argmax(), lum.shape)
    top = np.percentile(lum[h // 2:], 99.5)
    k = np.minimum(1, top / np.maximum(lum, 1e-6))[..., None]
    px[..., :3] *= k
    s = bpy.data.images.new('sky_soft', w, h, float_buffer=True)
    s.pixels.foreach_set(px.reshape(-1))
    s.filepath_raw = soft; s.file_format = 'OPEN_EXR'; s.save()
    print('@@sky', w, h, 'sun u,v', i / w, j / h, 'clip', top, 'mean', lum.mean())
    json.dump({'u': i / w, 'v': j / h}, open(HERE + 'out/sun.json', 'w'))


if not os.path.exists(soft):
    sky()
sun_uv = json.load(open(HERE + 'out/sun.json'))
world = bpy.data.worlds.new('Sky')
scene.world = world
world.use_nodes = True
nt = world.node_tree
nt.nodes.clear()
tc = nt.nodes.new('ShaderNodeTexCoord'); mp = nt.nodes.new('ShaderNodeMapping'); en = nt.nodes.new('ShaderNodeTexEnvironment')
bg = nt.nodes.new('ShaderNodeBackground'); bg2 = nt.nodes.new('ShaderNodeBackground'); lp = nt.nodes.new('ShaderNodeLightPath'); mx = nt.nodes.new('ShaderNodeMixShader'); ow = nt.nodes.new('ShaderNodeOutputWorld')
en.image = bpy.data.images.load(soft, check_existing=True)
# 画像の太陽の方位を SUN_AZ に合わせて回す（Blender の全天球画像は、向き d の u = 0.5 − atan2(d.y, d.x) / 2π）
az = math.radians(SUN_AZ)
d = (math.sin(az), math.cos(az))
u_now = .5 - math.atan2(d[1], d[0]) / math.tau
turn = (u_now - sun_uv['u']) * math.tau            # 画像を回す角度
mp.inputs['Rotation'].default_value[2] = turn
nt.links.new(tc.outputs['Generated'], mp.inputs[0]); nt.links.new(mp.outputs[0], en.inputs[0])
nt.links.new(en.outputs[0], bg.inputs[0]); nt.links.new(en.outputs[0], bg2.inputs[0])
SKY = 1.6
bg.inputs[1].default_value = SKY                    # 部屋を照らす強さ
bg2.inputs[1].default_value = 1.5                   # カメラから見える景色の明るさ
nt.links.new(lp.outputs['Is Camera Ray'], mx.inputs[0]); nt.links.new(bg.outputs[0], mx.inputs[1]); nt.links.new(bg2.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], ow.inputs[0])

ld = bpy.data.lights.new('Sun', 'SUN'); ld.energy = SUN_POWER; ld.angle = math.radians(.8); ld.color = (1, .93, .82)
so = bpy.data.objects.new('Sun', ld); coll('Lights').objects.link(so)
el = math.radians(SUN_EL)
v = Vector((math.sin(az) * math.cos(el), math.cos(az) * math.cos(el), math.sin(el)))
so.rotation_euler = v.to_track_quat('Z', 'Y').to_euler()

# 線の灯・天井のくぼみの明かり（光る面だけでは弱いので、面の灯を重ねる。灯そのものは見えない）
def panel(m, w, h, power, col=(1, .90, .78)):
    a = bpy.data.lights.new('Panel', 'AREA'); a.shape = 'RECTANGLE'; a.size = w; a.size_y = h; a.energy = power * .30; a.color = col
    o = bpy.data.objects.new('Panel', a); coll('Lights').objects.link(o)
    o.matrix_world = m; o.visible_camera = False; o.visible_glossy = False


exec(open(HERE + ('light_rain.py' if RAIN else 'light_photo.py'), encoding='utf-8').read())

scene.render.engine = 'CYCLES'
cy = scene.cycles
cy.device = 'CPU'
cy.use_adaptive_sampling = True; cy.adaptive_threshold = .03
cy.max_bounces = 8; cy.diffuse_bounces = 5; cy.glossy_bounces = 4; cy.transparent_max_bounces = 16; cy.transmission_bounces = 4
cy.caustics_reflective = False; cy.caustics_refractive = False; cy.sample_clamp_indirect = 6
cy.use_denoising = True
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'
scene.view_settings.exposure = EXPOSURE
