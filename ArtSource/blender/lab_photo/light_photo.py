# 研究所の灯（light.py から読む）
# 窓の入口（空の光をここから拾う）
for k in range(N):
    kk = k if k <= 8 else k - 16
    for z0, z1 in ([(0, ZS), (Z1, ZC)] if kk in WIN else [(Z1, ZC)] if kk in UPWIN else []):
        a = bpy.data.lights.new(f'Portal{k}', 'AREA'); a.shape = 'RECTANGLE'; a.size = 3.9; a.size_y = z1 - z0
        a.cycles.is_portal = True
        o = bpy.data.objects.new(a.name, a); coll('Lights').objects.link(o)
        o.matrix_world = at(22.5 * k, AP + .2, (z0 + z1) / 2) @ Matrix.Rotation(math.radians(90), 4, 'X') @ Matrix.Rotation(math.pi, 4, 'X') @ Matrix.Rotation(math.pi, 4, 'X')
# 展示台のスポット・天井の下向きの灯
for p in CASES:
    for dd in (-3.4, 3.4):
        s = bpy.data.lights.new('Spot', 'SPOT'); s.energy = 90; s.spot_size = math.radians(42); s.spot_blend = .6; s.color = (1, .88, .72); s.shadow_soft_size = .04
        o = bpy.data.objects.new('Spot', s); coll('Lights').objects.link(o)
        q = at(p + dd, 8.0, ZS - .22); t = at(p, 6.75, .75)
        o.location = q.translation; o.rotation_euler = (q.translation - t.translation).to_track_quat('Z', 'Y').to_euler()

for k in range(N):
    kk = k if k <= 8 else k - 16
    if kk not in (-2, -1, 0, 4):
        panel(at(22.5 * k, 9.1, ZS - .11), 2.36, .05, 42)
    if kk not in WIN:
        panel(at(22.5 * k, 10.5, 7.38) @ Matrix.Rotation(math.radians(-18), 4, 'X'), 2.36, .05, 60)
for k in range(8):
    panel(at(45 * k, 4.6, 8.02) @ Matrix.Rotation(math.pi, 4, 'X'), 2.6, .3, 70)
    panel(at(45 * k + 22.5, 3.6, 6.28), 2.2, .5, 55)
for r in (9.15, 10.25):                 # ゲートの奥の小部屋
    panel(at(90, r, ZS - .11), 2.36, .05, 42)
for i in (-105, -83, -61):
    panel(at(i, 8.95 + .10, 1.385), 2.0, .03, 9)
