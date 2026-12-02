# 技術者の机まわり：机・椅子・モニター（画面はスライドの側で絵を貼る）・キーボード・マウス・はんだごて（台と本体）・基板。
# 座標は vr_human.py の DESK（人は原点で -Y を向いて座る）。はんだごての本体（Iron）は、持つ所を原点にした別の物にする。
#   blender --background --factory-startup --python desk.py
import bpy, bmesh, math, os, importlib.util
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "media", "models", "desk.glb"))
spec = importlib.util.spec_from_file_location("vr_human", os.path.join(HERE, "vr_human.py"))
vh = importlib.util.module_from_spec(spec); spec.loader.exec_module(vh)
D = vh.DESK


def mat(name, color, rough=0.5, metal=0.0, emit=None):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs["Base Color"].default_value = (*color, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1); b.inputs["Emission Strength"].default_value = 1.0
    return m


M = {}


def rbox(name, center, size, m, bevel=0.004, segs=3, parent=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    o = bpy.context.object; o.name = name; o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        md = o.modifiers.new("b", 'BEVEL'); md.width = bevel; md.segments = segs; md.limit_method = 'ANGLE'
        bpy.ops.object.modifier_apply(modifier=md.name)
    o.data.materials.append(m)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    if parent: o.parent = parent
    return o


def cyl(name, center, r, depth, m, rot=(0, 0, 0), segs=32, r2=None, bevel=0.0):
    bpy.ops.mesh.primitive_cone_add(vertices=segs, radius1=r, radius2=r if r2 is None else r2, depth=depth, location=center, rotation=rot)
    o = bpy.context.object; o.name = name
    if bevel > 0:
        md = o.modifiers.new("b", 'BEVEL'); md.width = bevel; md.segments = 2; md.limit_method = 'ANGLE'
        bpy.ops.object.modifier_apply(modifier=md.name)
    o.data.materials.append(m)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    return o


def join(objs, name):
    for o in bpy.context.selected_objects: o.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.object; o.name = name
    return o


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    M.update({
        "top": mat("Desk_Top", (0.20, 0.20, 0.21), 0.55), "leg": mat("Desk_Leg", (0.55, 0.57, 0.60), 0.35, 0.8),
        "black": mat("Desk_Black", (0.02, 0.02, 0.025), 0.4), "dark": mat("Desk_Dark", (0.07, 0.075, 0.08), 0.55),
        "key": mat("Desk_Key", (0.13, 0.135, 0.14), 0.6), "screen": mat("Desk_Screen", (0.02, 0.03, 0.04), 0.2),
        "pcb": mat("Desk_PCB", (0.04, 0.30, 0.14), 0.45), "chip": mat("Desk_Chip", (0.03, 0.03, 0.03), 0.4),
        "copper": mat("Desk_Copper", (0.75, 0.55, 0.30), 0.3, 1.0), "steel": mat("Desk_Steel", (0.70, 0.72, 0.75), 0.25, 1.0),
        "fabric": mat("Desk_Fabric", (0.09, 0.10, 0.11), 0.85), "station": mat("Desk_Station", (0.16, 0.17, 0.19), 0.45),
})
    top = D["top"]; fy, by = D["front"], D["back"]; hw = D["half"]
    cy = (fy + by) / 2; depth = by - fy
    # 机：天板と、左右の金属の脚（コの字）
    parts = [rbox("top", (0, cy, top - 0.015), (hw * 2, -depth, 0.03), M["top"], 0.006)]
    for sx in (-1, 1):
        x = sx * (hw - 0.06)
        parts += [rbox("legA", (x, fy - 0.06, (top - 0.03) / 2), (0.04, 0.04, top - 0.03), M["leg"], 0.008),
                  rbox("legB", (x, by + 0.06, (top - 0.03) / 2), (0.04, 0.04, top - 0.03), M["leg"], 0.008),
                  rbox("foot", (x, cy, 0.015), (0.05, -depth + 0.06, 0.03), M["leg"], 0.008)]
    desk = join(parts, "Desk")
    # モニター：画面（Screen は別の物。スライドで絵を貼る）・枠・首・台
    mx, my, mz = D["monitor"]
    bezel = rbox("bezel", (mx, my - 0.012, mz), (0.64, 0.024, 0.39), M["black"], 0.006)
    neck = rbox("neck", (mx, my - 0.06, (top + mz) / 2 - 0.05), (0.05, 0.03, mz - top - 0.05), M["dark"], 0.006)
    base = rbox("base", (mx, my - 0.06, top + 0.008), (0.24, 0.17, 0.016), M["dark"], 0.006)
    monitor = join([bezel, neck, base], "Monitor")
    bpy.ops.mesh.primitive_plane_add(size=1, location=(mx, my + 0.0005, mz), rotation=(math.radians(90), 0, math.radians(180)))
    scr = bpy.context.object; scr.name = "Screen"; scr.scale = (0.60, 0.35, 1)
    bpy.ops.object.transform_apply(scale=True)
    scr.data.materials.append(M["screen"])
    # キーボード：台とキー（5 列）
    kx, ky, kz = D["keyboard"]
    kb = [rbox("kb", (kx, ky, kz - 0.002), (0.44, 0.14, 0.016), M["dark"], 0.004)]
    for r in range(4):
        for c in range(14):
            x = kx - 0.196 + c * 0.0295 + 0.006 * r
            kb.append(rbox("k", (x, ky + 0.05 - r * 0.025, kz + 0.008), (0.026, 0.022, 0.008), M["key"], 0.002, 2))
    for x, w in ((kx - 0.17, 0.05), (kx - 0.11, 0.05), (kx, 0.15), (kx + 0.11, 0.05), (kx + 0.17, 0.05)):
        kb.append(rbox("k", (x, ky + 0.05 - 4 * 0.025, kz + 0.008), (w, 0.022, 0.008), M["key"], 0.002, 2))
    keyboard = join(kb, "Keyboard")
    # マウス
    mox, moy, moz = D["mouse"]
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=0.03, location=(mox, moy, moz + 0.01))
    mouse = bpy.context.object; mouse.name = "Mouse"; mouse.scale = (0.9, 1.6, 0.6)
    bpy.ops.object.transform_apply(scale=True); mouse.data.materials.append(M["dark"])
    bpy.ops.object.shade_smooth()
    # 基板（緑の板・チップ・部品）
    bx, byy, bz = D["board"]
    pcb = [rbox("pcb", (bx, byy, bz), (0.13, 0.09, 0.004), M["pcb"], 0.001, 1),
           rbox("chip1", (bx - 0.02, byy + 0.01, bz + 0.004), (0.03, 0.03, 0.004), M["chip"], 0.001, 1),
           rbox("chip2", (bx + 0.035, byy - 0.02, bz + 0.004), (0.02, 0.012, 0.004), M["chip"], 0.001, 1),
           cyl("cap", (bx + 0.04, byy + 0.025, bz + 0.01), 0.006, 0.014, M["steel"], segs=16),
           rbox("pins", (bx - 0.055, byy, bz + 0.005), (0.006, 0.06, 0.006), M["copper"], 0.0)]
    board = join(pcb, "Board")
    # はんだごての台（箱・こて置きの筒）
    sx_, sy_, sz_ = D["stand"]
    station = [rbox("box", (sx_ + 0.07, sy_ - 0.03, sz_ + 0.045), (0.12, 0.13, 0.09), M["station"], 0.006),
               cyl("holder", (sx_, sy_ + 0.01, sz_ + 0.07), 0.018, 0.10, M["steel"], rot=(math.radians(-35), 0, 0), segs=24),
               cyl("holderBase", (sx_, sy_ + 0.01, sz_ + 0.01), 0.04, 0.02, M["station"], segs=32, bevel=0.004)]
    stand = join(station, "SolderStation")
    # はんだごて：持つ所（手首の少し先）を原点に。柄は手前上へ、こて先は台の筒へ
    grip = Vector(D["stand"]) + Vector((0.02, 0.06, 0.14))
    tip_dir = (Vector((sx_, sy_ - 0.02, sz_ + 0.05)) - grip).normalized()
    iron = [cyl("handle", (0, 0, 0), 0.011, 0.11, M["black"], segs=24, bevel=0.002),
            cyl("collar", (0, 0, -0.065), 0.008, 0.03, M["steel"], segs=20),
            cyl("tip", (0, 0, -0.10), 0.004, 0.045, M["steel"], segs=16, r2=0.0008)]
    iron_o = join(iron, "Iron")
    q = Vector((0, 0, -1)).rotation_difference(tip_dir)
    iron_o.matrix_world = Matrix.Translation(grip + tip_dir * 0.05) @ q.to_matrix().to_4x4()
    # 椅子：座面・背もたれ・柱・5 本脚
    sxc, syc, szc = D["seat"]
    chair = [rbox("seat", (sxc, syc + 0.02, szc - 0.03), (0.48, 0.46, 0.07), M["fabric"], 0.02, 3),
             rbox("back", (sxc, syc + 0.27, szc + 0.30), (0.44, 0.06, 0.48), M["fabric"], 0.025, 3),
             rbox("backArm", (sxc, syc + 0.25, szc + 0.03), (0.06, 0.03, 0.12), M["dark"], 0.006),
             cyl("post", (sxc, syc + 0.02, (szc - 0.07) / 2 + 0.04), 0.022, szc - 0.12, M["steel"], segs=20)]
    for k in range(5):
        a = math.radians(90 + 72 * k)
        c = Vector((sxc + math.cos(a) * 0.15, syc + 0.02 + math.sin(a) * 0.15, 0.07))
        leg = rbox("leg", c, (0.30, 0.035, 0.025), M["dark"], 0.006)
        leg.rotation_euler = (0, 0, a); chair.append(leg)
        chair.append(cyl("caster", (sxc + math.cos(a) * 0.29, syc + 0.02 + math.sin(a) * 0.29, 0.025), 0.025, 0.02, M["black"], rot=(math.radians(90), 0, a), segs=16))
    for o in chair:
        bpy.context.view_layer.objects.active = o
    chair_o = join(chair, "Chair")
    print("ILAB_DESK objects", [o.name for o in bpy.context.scene.objects])
    vh.export_glb(OUT)
    print("ILAB_DESK exported", OUT, os.path.getsize(OUT))


if __name__ == "__main__":
    build()
