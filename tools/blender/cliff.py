"""地方1の崖（3m の石垣）の部品。幅 4m の区切りを並べて、長い崖にする。

世界の物なので、作りは本物らしく：切り石を段ごとに積み（目地をずらす）、上は少し張り出した笠石。
段が上がるごとに少しずつ奥へ下がり（石垣の勾配）、石ごとに少し出っぱり・面取り・欠けがある。目地の奥は暗い裏込め。
不思議な所は1つだけ（B だけ）：石垣の中に、まん丸い大きすぎる石が1つ、ぴったりはまっている。
遊びの寸法：前の面は原点の Y=0（Unity の当たりの面と同じ）、高さは地面から 3.0m（はしご 中 3m で登れ、ジャンプ 1.1m では届かない）。
出っぱりは最大 4cm で、足をかける段はない（当たりは Unity の箱）。
原点：前の面の下（地面の高さ）のまん中。前の面は Blender の −Y（Unity の −Z、北）を向く。地面の下へ 0.8m 埋まる。

単独で：Blender -b --factory-startup --python tools/blender/cliff.py -- <出力フォルダ>
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import clay_lib as C  # noqa: E402
import env  # noqa: E402

WIDTH = 4.0
HEIGHT = 3.0
BURY = 0.8
DEPTH = 1.0
STONE = "#8b8478"
STONE_TOP = "#9a9289"
FILL = "#4f4a44"


class R:
    """決まった乱数（同じ種なら、毎回同じ形）。"""

    def __init__(self, seed):
        self.s = seed

    def __call__(self):
        self.s = (self.s * 1103515245 + 12345) % 2147483648
        return self.s / 2147483648


def _box(bm, lo, hi, bevel, chip=None):
    tmp = bmesh.new()
    bmesh.ops.create_cube(tmp, size=1.0)
    size = Vector(hi) - Vector(lo)
    ctr = (Vector(hi) + Vector(lo)) * 0.5
    for v in tmp.verts:
        v.co = Vector((ctr.x + v.co.x * size.x, ctr.y + v.co.y * size.y, ctr.z + v.co.z * size.z))
    if bevel > 0:
        bmesh.ops.bevel(tmp, geom=tmp.edges[:], offset=min(bevel, min(size) * 0.3), segments=1, affect="EDGES", profile=0.5)
    if chip:
        # 角の欠け：前の面の、ある角の頂点を奥と内側へ寄せる
        cx, cz = chip
        best = max(tmp.verts, key=lambda v: (v.co.x - ctr.x) * cx + (v.co.z - ctr.z) * cz - v.co.y * 2)
        best.co += Vector((-cx * 0.06, 0.05, -cz * 0.05))
    me = bpy.data.meshes.new("tmp")
    tmp.to_mesh(me)
    tmp.free()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)


def _hits(big, x0, x1, z0, z1, margin):
    """箱（x0..x1, z0..z1）が丸い石（中心 big[0], big[1]、半径 big[2]）に重なるか。"""
    qx = min(max(big[0], x0), x1)
    qz = min(max(big[1], z0), z1)
    return math.hypot(qx - big[0], qz - big[1]) < big[2] + margin


def _obj(name, bm, mat):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat)
    return o


def build(variant="A"):
    rnd = R(7 if variant == "A" else 23)
    stone_m = env.stone(STONE)
    top_m = env.stone(STONE_TOP)
    fill_m = env.stone(FILL)
    parts = []
    half = WIDTH * 0.5
    gap = 0.025
    batter = 0.015     # 1段ごとに奥へ下がる

    # 裏込め（目地の奥の暗い面）
    bm = bmesh.new()
    _box(bm, (-half, 0.17, -BURY), (half, DEPTH, HEIGHT - 0.2), 0)   # どの段の石よりも奥
    parts.append(_obj(f"Cliff{variant}_Fill", bm, fill_m))

    # 積んだ切り石（段の高さ 0.45〜0.65m、目地をずらす）
    bm = bmesh.new()
    big = None
    if variant == "B":
        big = (0.5 + rnd() * 0.4, 1.15, 0.78)   # 大きすぎる丸い石（中心 x、高さ z、半径）
    z = -BURY
    row = 0
    top_courses = HEIGHT - 0.24
    while z < top_courses - 0.05:
        h = 0.45 + rnd() * 0.2
        if top_courses - (z + h) < 0.3:
            h = top_courses - z
        setback = batter * row
        x = -half - (rnd() * 0.6 if row % 2 else 0.0)
        while x < half - 0.01:
            w = 0.7 + rnd() * 0.6
            x0, x1 = max(x, -half), min(x + w, half)
            if x1 - x0 > 0.12:
                cx = (x0 + x1) * 0.5
                # 丸い石に重なる石は小さく割り、重ならないかけらだけを置く（丸い石のまわりを小石で埋める）
                if big and _hits(big, x0, x1, z, z + h, 0.0):
                    nx = max(2, int((x1 - x0) / 0.28))
                    for a in range(nx):
                        for b in range(2):
                            px0, px1 = x0 + (x1 - x0) * a / nx, x0 + (x1 - x0) * (a + 1) / nx
                            pz0, pz1 = z + h * b / 2, z + h * (b + 1) / 2
                            if _hits(big, px0, px1, pz0, pz1, 0.02):
                                continue
                            _box(bm, (px0 + gap * 0.5, setback - rnd() * 0.03, pz0 + gap * 0.5), (px1 - gap * 0.5, DEPTH, pz1 - gap * 0.5), 0.02)
                    x += w
                    continue
                out = rnd() * 0.04
                chip = None
                if rnd() < 0.25:
                    chip = (1 if rnd() < 0.5 else -1, 1)
                _box(bm, (x0 + gap * 0.5, setback - out, z + gap * 0.5), (x1 - gap * 0.5, DEPTH, z + h - gap * 0.5), 0.03, chip)
            x += w
        z += h
        row += 1
    parts.append(_obj(f"Cliff{variant}_Stones", bm, stone_m))

    # 笠石（上の段。少し前へ張り出し、上の面は高さ 3.0m）
    bm = bmesh.new()
    x = -half
    while x < half - 0.01:
        w = 0.9 + rnd() * 0.5
        x0, x1 = x, min(x + w, half)
        if x1 - x0 > 0.12:
            _box(bm, (x0 + gap * 0.5, -0.05 + batter * row, HEIGHT - 0.24), (x1 - gap * 0.5, DEPTH, HEIGHT), 0.035)
        x += w
    parts.append(_obj(f"Cliff{variant}_Top", bm, top_m))

    if big:
        # まん丸い大きすぎる石（前の面は石垣とそろえ、後ろは裏込めの中へ）
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=big[2],
                                  matrix=Matrix.Translation((big[0], 0.0, big[1])))
        # 奥行きをつぶした丸い石（前の面は石垣より 5cm 出るだけ。足をかけられるほどは出ない）
        for v in bm.verts:
            v.co.y = 0.22 + (v.co.y) * 0.34
        for f in bm.faces:
            f.smooth = True
        parts.append(_obj(f"Cliff{variant}_Boulder", bm, stone_m))

    root = bpy.data.objects.new(f"Cliff_{variant}", None)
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
    report = []
    all_parts = []
    for i, v in enumerate(("A", "B", "A")):
        root, parts = build(v)
        root.location.x = (i - 1) * WIDTH
        if i < 2:
            report.append((v, tri_count(parts)))
        all_parts += parts
    bpy.context.view_layer.update()
    # 主人公の大きさの箱（1.2m）を崖の前に
    bpy.ops.mesh.primitive_cube_add(location=(1.0, -1.2, 0.6))
    box = bpy.context.active_object
    box.scale = (0.35, 0.35, 0.6)
    box.data.materials.append(env.flat("#d9a27a"))
    # 地面（手前は低い、奥は崖の上の高さ）
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, -14.0, 0))
    bpy.context.active_object.data.materials.append(env.flat("#9aa07a", 0.9))
    bpy.ops.mesh.primitive_cube_add(location=(0, 8.0 + DEPTH + 0.02, HEIGHT - 1.0))
    g = bpy.context.active_object
    g.scale = (15, 8, 1.0)
    g.data.materials.append(env.flat("#9aa07a", 0.9))
    scn = bpy.context.scene
    C.setup_render(scn, 1200, 800, samples=64)
    C.soft_world("#cfd8e2", 0.45)
    C.sun("Sun", (55, 0, 25), 3.2, angle=3)
    for name, cam, tgt, lens in (
        ("overview", (7.5, -9.5, 5.0), (0, 0, 1.2), 32),
        ("eye", (-0.6, -2.6, 1.2), (0.6, 0, 2.6), 20),
    ):
        C.camera(cam, tgt, lens)
        C.render_to(os.path.join(out, f"cliff_{name}.png"))
    for v, n in report:
        print(f"CLIFF {v} tris={n} size=({WIDTH:.2f}, {DEPTH:.2f}, {HEIGHT + BURY:.2f})")
