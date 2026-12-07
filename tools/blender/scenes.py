"""ゲーム画面のモック用の3D場面を描く（村と、色を奪われた灰色の地方の境目）。

Blender -b --factory-startup --python tools/blender/scenes.py -- <出力フォルダ>
出力：scene_explore.png、scene_combat.png、scene_title.png と、画面上の位置の scene_points.json
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from bpy_extras.object_utils import world_to_camera_view  # noqa: E402
from mathutils import Vector  # noqa: E402
import clay_lib as C  # noqa: E402
import characters_v2 as CH  # noqa: E402

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp"
os.makedirs(OUT, exist_ok=True)
GREY_Y = 13.0  # この奥から灰色になる


def grouped(builder, loc, rot_z=0.0, scale=1.0, name="group"):
    """builder が作った物をまとめて動かす。"""
    before = set(bpy.data.objects)
    builder()
    new = [o for o in bpy.data.objects if o not in before]
    bpy.ops.object.empty_add(location=(0, 0, 0))
    root = bpy.context.active_object
    root.name = name
    for o in new:
        if o.parent is None:
            o.parent = root
    root.location = loc
    root.rotation_euler = (0, 0, math.radians(rot_z))
    root.scale = (scale,) * 3
    return root


def ground():
    m = C.clay_material("ground", "#8cc46a", bump=0.25, scale=3.0)
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = GREY_Y - 1.5
    mr.inputs["From Max"].default_value = GREY_Y + 1.5
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.inputs["A"].default_value = C.hex_rgba("#8cc46a")
    mix.inputs["B"].default_value = C.hex_rgba("#a9a8a4")
    nt.links.new(geo.outputs["Position"], sep.inputs[0])
    nt.links.new(sep.outputs["Y"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], mix.inputs["Factor"])
    nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=160, y_subdivisions=160, size=90, location=(0, 12, 0))
    g = bpy.context.active_object
    tex = bpy.data.textures.new("hills", "CLOUDS")
    tex.noise_scale = 6.0
    d = g.modifiers.new("disp", "DISPLACE")
    d.texture = tex
    d.strength = 1.0
    d.mid_level = 0.6
    for p in g.data.polygons:
        p.use_smooth = True
    g.data.materials.append(m)
    # 島のふちの海
    bpy.ops.mesh.primitive_plane_add(size=400, location=(0, 0, -2.5))
    bpy.context.active_object.data.materials.append(C.clay_material("sea", "#7cc0d8", rough=0.35, bump=0.1, scale=1.0))
    # 遠くの灰色の丘
    grey = C.clay_material("hill_grey", "#a9a8a4", bump=0.2, scale=2.0)
    for x, y, s in [(-14, 34, 9), (6, 40, 12), (22, 30, 8), (-28, 26, 7)]:
        C.blob("far_hill", (x, y, -1), (s, s * 0.7, s * 0.55), grey, subdiv=1)


def gz(x, y):
    """地面の高さ（上から光線を当てて調べる）。"""
    g = bpy.data.objects["Grid"]
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    inv = g.matrix_world.inverted()
    o = inv @ Vector((x, y, 60))
    d = (inv.to_3x3() @ Vector((0, 0, -1))).normalized()
    hit, loc, *_ = g.ray_cast(o, d, depsgraph=dg)
    return (g.matrix_world @ loc).z if hit else 0.0


def tint(hex_color, y):
    return "#aaa9a5" if y > GREY_Y else hex_color


def house(x, y, rot=0, body="#efe2c8", roof="#d0654a"):
    def b():
        C.lump_box("house_body", (0, 0, 0.75), (1.7, 1.6, 1.5), C.clay_material("hb" + tint(body, y), tint(body, y)), bevel=0.15)
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=1.45, depth=1.0, location=(0, 0, 1.95))
        r = bpy.context.active_object
        r.rotation_euler = (0, 0, math.radians(45))
        r.scale = (1.0, 0.95, 1.0)
        bv = r.modifiers.new("bv", "BEVEL")
        bv.width = 0.15
        bv.segments = 3
        C._finish(r, C.clay_material("hr" + tint(roof, y), tint(roof, y)), 1)
        C.blob("door", (0, -0.79, 0.45), (0.25, 0.05, 0.4), C.clay_material("hd" + tint("#8a5a3c", y), tint("#8a5a3c", y)))
        for sx in (-0.5, 0.5):
            C.blob("win", (sx, -0.79, 0.95), (0.14, 0.04, 0.14), C.clay_material("hw" + tint("#5a7fa0", y), tint("#5a7fa0", y)))
    grouped(b, (x, y, gz(x, y) - 0.1), rot, name="house")


def tree(x, y, s=1.0):
    def b():
        C.tube("trunk", (0, 0, 0), (0, 0, 1.1), 0.12, C.clay_material("tt" + tint("#8a5f3e", y), tint("#8a5f3e", y)))
        leaf = C.clay_material("tl" + tint("#5fa84a", y), tint("#5fa84a", y))
        for dx, dy, dz, r in [(0, 0, 1.5, 0.6), (0.35, 0.1, 1.25, 0.42), (-0.3, -0.1, 1.3, 0.45)]:
            C.blob("crown", (dx, dy, dz), (r, r, r * 0.9), leaf, subdiv=1)
    grouped(b, (x, y, gz(x, y) - 0.1), 0, s, name="tree")


def fence(x0, y0, x1, y1, n):
    wood = C.clay_material("fence", "#b48a5e")
    z0, z1 = gz(x0, y0), gz(x1, y1)
    for i in range(n):
        t = i / (n - 1)
        x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        z = gz(x, y)
        C.tube("post", (x, y, z - 0.1), (x, y, z + 0.65), 0.06, wood)
    C.tube("rail", (x0, y0, z0 + 0.45), (x1, y1, z1 + 0.45), 0.04, wood)


def clay_puddle(x, y):
    m = C.clay_material("puddle", "#a5785a", rough=0.45, bump=0.6, scale=12.0)
    z = gz(x, y)
    C.blob("puddle", (x, y, z), (0.95, 0.75, 0.12), m, subdiv=2)
    for dx, dy, r in [(0.3, 0.1, 0.13), (-0.25, 0.2, 0.1), (0.05, -0.25, 0.08)]:
        C.blob("lump", (x + dx, y + dy, z + 0.1), (r, r, r * 0.7), m, subdiv=1)


def fountain(x, y):
    stone = C.clay_material("stone_grey", "#9d9c98")
    z = gz(x, y)
    bpy.ops.mesh.primitive_torus_add(location=(x, y, z + 0.15), major_radius=1.2, minor_radius=0.25)
    t = bpy.context.active_object
    C._finish(t, stone, 1)
    C.blob("water", (x, y, z + 0.18), (1.1, 1.1, 0.06), C.clay_material("water_dull", "#b4b6b8", rough=0.3, bump=0.1))
    C.blob("crystal", (x, y, z + 0.8), (0.22, 0.22, 0.5), C.glossy_material("crystal", "#c2c4c8", 0.2))


def enemy(club=True, squashed=False):
    body = C.clay_material("enemy", "#7f7b8a", bump=0.5)
    if squashed:
        C.blob("splat", (0, 0, 0.07), (0.55, 0.5, 0.06), body)
        for dx, dy in [(0.6, 0.2), (-0.5, 0.35), (0.2, -0.6)]:
            C.blob("bit", (dx, dy, 0.06), (0.08, 0.08, 0.05), body, subdiv=1)
        return

    def b():
        for s in (-1, 1):
            C.blob("efoot", (s * 0.14, -0.02, 0.08), (0.1, 0.13, 0.08), body)
        C.blob("ebody", (0, 0, 0.55), (0.36, 0.3, 0.45), body)
        C.blob("ehead", (0, -0.02, 1.08), (0.22, 0.2, 0.2), body)
        eye = C.glossy_material("eeye", "#2a2430", 0.3)
        for s in (-1, 1):
            C.blob("eeye", (s * 0.08, -0.2, 1.1), (0.035, 0.012, 0.018), eye, rot=(0, s * 25, 0), subdiv=1)
        for s in (-1, 1):
            C.blob("earm", (s * 0.38, -0.05, 0.6), (0.1, 0.1, 0.2), body, rot=(0, s * 20, 0))
        if club:
            wood = C.clay_material("club", "#6f6a72")
            C.tube("club_h", (0.42, -0.1, 0.45), (0.5, -0.25, 1.05), 0.04, wood)
            C.blob("club_head", (0.52, -0.28, 1.15), (0.13, 0.13, 0.2), wood)
    return b


def hero(hammer=False):
    def b():
        CH.build_glove()
        if hammer:
            head = C.clay_material("hammer", "#9b8f84")
            wood = C.clay_material("hammer_h", "#a8744a")
            C.tube("hh", (0.33, -0.18, 0.5), (0.42, -0.42, 1.25), 0.035, wood)
            C.lump_box("hhead", (0.43, -0.45, 1.33), (0.5, 0.3, 0.3), head, rot=(25, 0, 0))
    return b


def sky():
    C.soft_world("#c4e2f4", 0.7)
    C.sun("sun", (48, 0, 35), 4.5, "#fff2dc", angle=5)
    cloud = C.clay_material("cloud", "#ffffff", bump=0.1, sss=0.3)
    for x, y, z, s in [(-12, 40, 12, 3), (10, 46, 15, 4), (26, 38, 10, 2.5), (-30, 44, 16, 3.5)]:
        for i in range(3):
            C.blob("cloud", (x + i * s * 0.8, y, z + (i % 2) * 0.6), (s, s * 0.6, s * 0.5), cloud, subdiv=1)


def village():
    ground()
    sky()
    house(-5.5, 6.5, 15)
    house(5.0, 9.0, -20, body="#e9d3b2", roof="#4f8fb8")
    house(-2.5, 16.5, 5)
    house(7.5, 19.0, -10)
    for x, y, s in [(-8, 3, 1.1), (3.5, 4.0, 0.9), (8, 13, 1.2), (-6, 12, 1.0), (-9, 20, 1.2), (4, 24, 1.3), (-4, 25, 1.0)]:
        tree(x, y, s)
    fence(-3.8, 2.0, -1.4, 3.2, 6)
    fountain(1.5, 21.0)


def project(cam, pts):
    bpy.context.view_layer.update()
    scn = bpy.context.scene
    res = {}
    for k, p in pts.items():
        v = world_to_camera_view(scn, cam, Vector(p))
        res[k] = [round(v.x * scn.render.resolution_x), round((1 - v.y) * scn.render.resolution_y)]
    return res


points = {}

# 1. 探検中
scn = C.reset_scene()
village()
clay_puddle(1.8, 3.2)
grouped(hero(), (0, 0, gz(0, 0) - 0.05), 165, name="hero")
cam = C.camera((-1.3, -4.6, 2.6), (0.6, 4.0, 1.0), 32)
C.setup_render(scn, 1920, 1080, samples=64)
points["explore"] = project(cam, {"hero": (0, 0, gz(0, 0) + 1.0), "puddle": (1.8, 3.2, gz(1.8, 3.2) + 0.2), "fountain": (1.5, 21, gz(1.5, 21) + 1.0)})
C.render_to(os.path.join(OUT, "scene_explore.png"))

# 2. 戦闘中
scn = C.reset_scene()
village()
grouped(hero(hammer=True), (-1.0, 9.3, gz(-1.0, 9.3) - 0.05), 160, name="hero")
grouped(enemy(), (0.7, 12.2, gz(0.7, 12.2) - 0.05), 170, name="enemy_main")
grouped(enemy(), (-1.8, 13.4, gz(-1.8, 13.4) - 0.05), 200, name="enemy2")
grouped(enemy(), (2.6, 14.0, gz(2.6, 14.0) - 0.05), 150, name="enemy3")
grouped(lambda: enemy(squashed=True), (-1.4, 11.0, gz(-1.4, 11.0) - 0.02), 0, name="enemy_squashed")
cam = C.camera((-2.6, 5.3, 2.5), (0.5, 12.2, 0.9), 34)
C.setup_render(scn, 1920, 1080, samples=64)
g = gz(0.7, 12.2)
points["combat"] = project(cam, {"target": (0.7, 12.2, g + 0.7), "target_head": (0.7, 12.2, g + 1.4),
                                  "hero": (-1.0, 9.3, gz(-1.0, 9.3) + 1.0), "e2": (-1.8, 13.4, gz(-1.8, 13.4) + 0.7),
                                  "e3": (2.6, 14.0, gz(2.6, 14.0) + 0.7)})
C.render_to(os.path.join(OUT, "scene_combat.png"))

# 3. タイトル（村を見下ろす景色）
scn = C.reset_scene()
village()
grouped(hero(), (1.2, 2.0, gz(1.2, 2.0) - 0.05), 200, name="hero")
cam = C.camera((5.5, -6.5, 4.2), (-0.5, 8.0, 1.2), 28)
C.setup_render(scn, 1920, 1080, samples=64)
C.render_to(os.path.join(OUT, "scene_title.png"))

with open(os.path.join(OUT, "scene_points.json"), "w") as f:
    json.dump(points, f, indent=1)
print("DONE", points)
