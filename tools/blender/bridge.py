"""地方1の川にかかる木の橋。

世界の物なので、作りは本物らしく：両岸の石の土台、川底へ立つ橋脚（筋交い付き）、3本の桁、
すき間をあけて並べた床板（1枚ずつ少し高さと角度が違う）、柱と2段の手すり。
不思議な所は1つだけ：手すりの柱が、橋のまん中へ向かって波のように高くなり、上の手すりがうねる。
遊びの寸法（今の当たりと同じ）：長さ 13m、幅 2.6m、床の上面は原点から +0.1m、手すりは中心から ±1.3m・高さ 0.7m 以上。
原点：橋のまん中の、両岸の地面の高さ（床の上面のすぐ下）。橋は Blender の Y 方向（Unity の Z 方向）に渡る。

単独で：Blender -b --factory-startup --python tools/blender/bridge.py -- <出力フォルダ>
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector  # noqa: E402

import clay_lib as C  # noqa: E402
import env  # noqa: E402

LENGTH = 13.0
WIDTH = 2.6
DECK_TOP = 0.1
RAIL_X = 1.3
RIVER_BED = -2.4

PLANK = "#8a5a36"
BEAM = "#6b4a30"
STONE = "#8b8478"


def _r(i, k):
    return math.sin(i * 12.9898 + k * 78.233) * 43758.5453 % 1.0


def _box(bm, center, size, rot=(0, 0, 0), bevel=0.02):
    """面取りした箱を bm に足す。"""
    tmp = bmesh.new()
    bmesh.ops.create_cube(tmp, size=1.0)
    for v in tmp.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if bevel > 0:
        bmesh.ops.bevel(tmp, geom=tmp.edges[:], offset=min(bevel, min(size) * 0.3), segments=1, affect="EDGES",
                        profile=0.5)
    m = Matrix.Translation(center) @ Euler(rot).to_matrix().to_4x4()
    for v in tmp.verts:
        v.co = m @ v.co
    me = bpy.data.meshes.new("tmp")
    tmp.to_mesh(me)
    tmp.free()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)


def _obj(name, bm, mat):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat)
    return o


def post_height(y):
    """手すりの柱の高さ：両端 0.75m → まん中 1.1m（不思議な波）。"""
    t = 1 - abs(y) / (LENGTH * 0.5)
    return 0.75 + 0.35 * math.sin(t * math.pi * 0.5) ** 2


def build():
    plank_m = env.wood(PLANK)
    beam_m = env.wood(BEAM)
    stone_m = env.stone(STONE)
    parts = []

    # 床板（橋を横切る向き。すき間 1.5cm、1枚ずつ少し高さと傾きが違う）
    bm = bmesh.new()
    pw, gap = 0.26, 0.015
    n = int(LENGTH / (pw + gap))
    y0 = -n * (pw + gap) * 0.5 + (pw + gap) * 0.5
    for i in range(n):
        y = y0 + i * (pw + gap)
        dz = (_r(i, 1) - 0.5) * 0.012
        tilt = (_r(i, 2) - 0.5) * math.radians(1.5)
        w = WIDTH - 0.05 * _r(i, 3)
        _box(bm, (0.02 * (_r(i, 4) - 0.5), y, DECK_TOP - 0.035 + dz), (w, pw, 0.07), rot=(tilt, 0, 0), bevel=0.012)
    parts.append(_obj("Bridge_Planks", bm, plank_m))

    # 桁3本、橋脚（川の中に2組）と筋交い、柱と手すり
    bm = bmesh.new()
    for x in (-0.95, 0.0, 0.95):
        _box(bm, (x, 0, DECK_TOP - 0.07 - 0.13), (0.18, LENGTH - 0.2, 0.26), bevel=0.02)
    for y in (-2.3, 2.3):
        top = DECK_TOP - 0.33
        for x in (-1.05, 1.05):
            h = top - RIVER_BED
            _box(bm, (x, y, RIVER_BED + h * 0.5), (0.22, 0.22, h), bevel=0.025)
        _box(bm, (0, y, top - 0.08), (2.5, 0.2, 0.16), bevel=0.02)          # 橋脚の上の梁
        # 筋交い（X）
        span = 2.1
        hgt = 1.4
        ang = math.atan2(hgt, span)
        for s in (-1, 1):
            _box(bm, (0, y + 0.13 * s, top - 0.25 - hgt * 0.5), (math.hypot(span, hgt), 0.07, 0.12), rot=(0, s * ang, 0), bevel=0.01)
    posts = [-LENGTH * 0.5 + 0.25 + k * (LENGTH - 0.5) / 6 for k in range(7)]
    for side in (-1, 1):
        x = side * RAIL_X
        for y in posts:
            h = post_height(y)
            lean = (_r(int(y * 10) + side * 7, 5) - 0.5) * math.radians(3)
            _box(bm, (x, y, DECK_TOP + h * 0.5), (0.13, 0.13, h), rot=(lean, 0, 0), bevel=0.02)
        # 手すり（上はうねる、中は真っすぐ 0.42m）
        for a, b in zip(posts[:-1], posts[1:]):
            ha, hb = post_height(a), post_height(b)
            length = math.hypot(b - a, hb - ha)
            pitch = math.atan2(hb - ha, b - a)
            _box(bm, (x, (a + b) * 0.5, DECK_TOP + (ha + hb) * 0.5 - 0.02), (0.1, length + 0.06, 0.09), rot=(pitch, 0, 0), bevel=0.02)
            _box(bm, (x, (a + b) * 0.5, DECK_TOP + 0.42), (0.07, b - a, 0.07), bevel=0.012)
    parts.append(_obj("Bridge_Frame", bm, beam_m))

    # 両岸の石の土台（切り石を2段、すき間と欠け）
    bm = bmesh.new()
    for end in (-1, 1):
        yc = end * (LENGTH * 0.5 - 0.35)
        for row in range(2):
            z = -0.15 - row * 0.3
            k = 4 if row == 0 else 3
            wb = (WIDTH + 0.4) / k
            for j in range(k):
                xc = -(WIDTH + 0.4) * 0.5 + wb * (j + 0.5) + (0.0 if row == 0 else wb * 0.5 * (-1 if j % 2 else 1) * 0.0)
                hh = 0.28 - 0.03 * _r(j + row * 5, end + 3)
                _box(bm, (xc, yc + 0.02 * (_r(j, row) - 0.5), z), (wb - 0.03, 0.7 - 0.06 * _r(j, 9), hh), bevel=0.04)
    parts.append(_obj("Bridge_Stones", bm, stone_m))

    root = bpy.data.objects.new("Bridge", None)
    bpy.context.collection.objects.link(root)
    for p in parts:
        p.parent = root
    return root, parts


def tri_count(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for o in objs:
        e = o.evaluated_get(dg)
        e.data.calc_loop_triangles()
        n += len(e.data.loop_triangles)
    return n


if __name__ == "__main__" and "--" in sys.argv:
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    C.reset_scene()
    root, parts = build()
    bpy.context.view_layer.update()
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for p in parts:
        for c in p.bound_box:
            w = p.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    size = hi - lo
    # 主人公の大きさの箱（1.2m）を橋の上に
    bpy.ops.mesh.primitive_cube_add(location=(0.4, -3.0, DECK_TOP + 0.6))
    box = bpy.context.active_object
    box.scale = (0.35, 0.35, 0.6)
    box.data.materials.append(env.flat("#d9a27a"))
    # 地面（両岸）と、川の水面
    for end in (-1, 1):
        bpy.ops.mesh.primitive_cube_add(location=(0, end * (LENGTH * 0.5 + 6), -1.5))
        g = bpy.context.active_object
        g.scale = (12, 6.6, 1.5)
        g.data.materials.append(env.flat("#9aa07a", 0.9))
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, -0.9))
    bpy.context.active_object.data.materials.append(env.flat("#6f8a96", 0.2))
    scn = bpy.context.scene
    C.setup_render(scn, 1200, 800, samples=64)
    C.soft_world("#cfd8e2", 0.45)
    C.sun("Sun", (50, 0, 30), 3.2, angle=3)
    for name, cam, tgt, lens in (
        ("overview", (9.5, -9.0, 5.0), (0, 0, -0.3), 35),
        ("eye", (0.2, -8.2, 1.2 + 0.0), (0, 0, 0.6), 24),
    ):
        C.camera(cam, tgt, lens)
        C.render_to(os.path.join(out, f"bridge_{name}.png"))
    print(f"BRIDGE tris={tri_count(parts)} size=({size.x:.2f}, {size.y:.2f}, {size.z:.2f}) min_z={lo.z:.2f} max_z={hi.z:.2f}")
