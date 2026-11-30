# IMPOSSIBLE LAB — 部品キットの見た目を確かめる撮影（作り直しの前後で見比べる）。
# part_kit.py（と part_kit_hq.py）を実行したあとに使う。キットそのものは変えない（撮り終えたら大きさと場所を戻す）。
# 実行（MCP for Blender）：
#   exec(open(r"D:/IMPOSSIBLE_LAB/ArtSource/blender/kit_preview.py", encoding="utf-8").read())
#   shoot([("KIT_strap_box", (0.05, 0.12, 0.02)), ...], r"D:/.../out")   # 大きさは DNA の scale（m, x=幅 y=高さ z=奥行き）
import bpy, math, os
from mathutils import Vector


def _setup():
    sc = bpy.context.scene
    try:
        sc.render.engine = 'BLENDER_EEVEE_NEXT'
    except TypeError:
        sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x, sc.render.resolution_y = 520, 400
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = 'PNG'
    w = sc.world or bpy.data.worlds.new("World")
    sc.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (0.32, 0.34, 0.36, 1)
    bg.inputs[1].default_value = 0.9
    cam = bpy.data.objects.get("KITPREV_Cam")
    if cam is None:
        cam = bpy.data.objects.new("KITPREV_Cam", bpy.data.cameras.new("KITPREV_Cam"))
        sc.collection.objects.link(cam)
    cam.data.lens = 60
    sc.camera = cam
    lights = []
    for name, loc, power, size in (("KITPREV_Key", (-2, 3, 3), 900, 2.5), ("KITPREV_Rim", (2.5, -2.5, 2.5), 500, 2.0), ("KITPREV_Fill", (3, 2, 0.5), 200, 3.0)):
        li = bpy.data.objects.get(name)
        if li is None:
            li = bpy.data.objects.new(name, bpy.data.lights.new(name, 'AREA'))
            sc.collection.objects.link(li)
        li.data.energy = power
        li.data.size = size
        li.location = loc
        lights.append(li)
    return cam, lights


def _members(base):
    return [o for o in bpy.data.objects if o.name == base or o.name.startswith(base + "__")]


def shoot(items, out_dir):
    """items: [(キットの名前, DNA の scale)]。1つずつ、ほかを隠して撮る。"""
    os.makedirs(out_dir, exist_ok=True)
    cam, lights = _setup()
    kit = [o for o in bpy.data.objects if o.name.startswith("KIT_")]
    saved = {o.name: (o.location.copy(), o.scale.copy(), o.hide_render) for o in kit}
    coll = bpy.data.collections.get("PartKit")
    coll_hidden = coll.hide_render if coll else False
    if coll:
        coll.hide_render = False      # キットは研究室の撮影に写らないよう、ふだんは描画から外してある
    try:
        for base, s in items:
            ms = _members(base)
            for o in kit:
                o.hide_render = o not in ms
            # DNA の scale（x=幅, y=高さ, z=奥行き）を Blender の (x, y=奥行き, z=高さ) に。円柱・カプセルは高さ 2 が基準
            for o in ms:
                o.location = (0, 0, 0)
                o.scale = (s[0], s[2], s[1])
                if o.name.endswith("_U"):
                    # Unity と同じく、細部の真ん中を基準に比率を保つ（正面の幅と高さの小さい方を 1 とする）
                    bb = [Vector(c) for c in o.bound_box]
                    c = sum(bb, Vector()) / 8
                    k = min(s[0], s[1])
                    o.scale = (k, k, k)
                    o.location = Vector((c.x * s[0], c.y * s[2], c.z * s[1])) - c * k
            bpy.context.view_layer.update()
            pts = [o.matrix_world @ Vector(c) for o in ms for c in o.bound_box]
            lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
            hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
            c = (lo + hi) / 2
            r = max((hi - lo).length / 2, 0.005)
            d = Vector((0.75, 1.25, 0.7)).normalized()             # 右前の上から（前は +Y）
            cam.location = c + d * r * 3.6
            cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
            cam.data.clip_start = r * 0.05
            cam.data.clip_end = r * 50
            for li in lights:
                li.data.energy = {"KITPREV_Key": 900, "KITPREV_Rim": 500, "KITPREV_Fill": 200}[li.name] * (r / 0.6) ** 2
                li.location = c + Vector(li.location - c).normalized() * r * 6 if (li.location - c).length > 0 else li.location
                li.data.size = r * 4
            bpy.context.scene.render.filepath = os.path.join(out_dir, base + ".png")
            bpy.ops.render.render(write_still=True)
    finally:
        for o in kit:
            loc, sca, hid = saved[o.name]
            o.location, o.scale, o.hide_render = loc, sca, hid
        if coll:
            coll.hide_render = coll_hidden
    return out_dir
