# 雨と風の実験場の灯（light.py から読む。rain.py の変数を使う）
def face_to(o, c, d):
    o.location = c; o.rotation_euler = Vector(d).to_track_quat('-Z', 'Y').to_euler()


def portal(c, d, w, h):
    """空の光が入ってくる口（d の向きへ入る）。"""
    a = bpy.data.lights.new('Portal', 'AREA'); a.shape = 'RECTANGLE'; a.size = w; a.size_y = h; a.cycles.is_portal = True
    o = bpy.data.objects.new('Portal', a); coll('Lights').objects.link(o); face_to(o, c, d)


for b in WINB:
    portal((X + .1, (BAY[b] + BAY[b + 1]) / 2, (ZH + ZW1) / 2), (-1, 0, 0), 3.7, ZW1 - ZH)
for b in range(5):
    portal((-X - .1, (BAY[b] + BAY[b + 1]) / 2, (ZL0 + ZL1) / 2), (1, 0, 0), 3.7, ZL1 - ZL0)
portal((0, YT + .1, 3.4), (0, -1, 0), 9.3, 6.9)

COOL = (1, .95, .88)
for x, y in LAMPS:                      # 天井の線の灯（下向き）
    panel(mtx(x, y, 7.38, 90), 2.36, .06, 330, COOL)
for i in range(6):                      # トンネルの輪の灯（内側へ）
    for a in SEG:
        t = math.radians(a); r = RIN - .02
        l = bpy.data.lights.new('Panel', 'AREA'); l.shape = 'RECTANGLE'; l.size = 1.75; l.size_y = .06; l.energy = 9; l.color = COOL
        o = bpy.data.objects.new('Panel', l); coll('Lights').objects.link(o)
        o.location = (r * math.sin(t), 8.27 + 2 * i, RCZ + r * math.cos(t)); o.rotation_euler = (0, t, 0)
        o.visible_camera = False; o.visible_glossy = False
for s in (-1, 1):                       # 架台のスポット（測定位置へ）
    for q in (-1.6, 1.6):
        l = bpy.data.lights.new('Spot', 'SPOT'); l.energy = 260; l.spot_size = math.radians(58); l.spot_blend = .8; l.color = COOL; l.shadow_soft_size = .05
        o = bpy.data.objects.new('Spot', l); coll('Lights').objects.link(o); c = Vector((q, s * (E - .06), RIG - .20)); face_to(o, c, Vector((q * .25, -s * .1, .6)) - c)
panel(mtx(-8.7, -5.7, CZ - .11, 90), 2.36, .05, 60, COOL)       # 操作室
