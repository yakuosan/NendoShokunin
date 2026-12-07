"""粘土の泉（復活の場所）のモデル。

世界の物なので、石の作りは本物らしく：切り石を輪に組み、石のすき間・欠けた角・面取りで、灰色でも影の線が出る。
中には粘土がたまり、まん中が少し盛り上がる。
不思議な所は1つだけ：泉の上に、粘土のしずくが「上向きに」浮いている（逆さに落ちるしずく）。
遊びの寸法：外の半径 0.9m、縁の高さ 0.24m。主人公（半径 0.35m）が縁に立てば、中心から 1.25m で「触れた」（1.3m 以内）になる。

単独で：Blender -b --factory-startup --python tools/blender/clay_spring.py -- <出力フォルダ>
（大きさの確かめの絵を2枚と、三角形の数を出す）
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

STONE = "#9a9086"
STONE_DARK = "#7f776e"
CLAY = "#a5785a"
DROP = "#c98a5e"

OUTER_R = 0.9     # 外の半径（遊びの寸法）
INNER_R = 0.6
RIM_H = 0.24      # 縁の高さ（ひざより低い）
BLOCKS = 9


def _rand(i, k):
    """決まった乱れ（毎回同じ形）。"""
    return math.sin(i * 12.9898 + k * 78.233) * 0.5 + 0.5


def _mesh_obj(name, bm, mat):
    # 面の向きを外向きにそろえる（Unity は裏の面を描かない）
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat)
    return o


def _ring_block(bm, a0, a1, r0, r1, z0, z1, chip, i):
    """輪の一部の切り石。上の外側の角を面取りし、角を1つ欠く。"""
    segs = 2
    verts = []
    bev = 0.035
    rows = [(r0, z0), (r1, z0), (r1, z1 - bev), (r1 - bev, z1), (r0 + bev * 0.6, z1), (r0, z1 - bev * 0.6)]
    for s in range(segs + 1):
        a = a0 + (a1 - a0) * s / segs
        ca, sa = math.cos(a), math.sin(a)
        ring = []
        for (r, z) in rows:
            # 欠け：片方の端の、上の外側を少し削る
            if chip and s == segs and z >= z1 - bev - 1e-6:
                r -= 0.045
                z -= 0.04
            ring.append(bm.verts.new((r * ca, r * sa, z)))
        verts.append(ring)
    n = len(rows)
    for s in range(segs):
        for k in range(n):
            a, b = verts[s][k], verts[s][(k + 1) % n]
            c, d = verts[s + 1][(k + 1) % n], verts[s + 1][k]
            bm.faces.new((a, b, c, d))
    bm.faces.new(list(reversed(verts[0])))
    bm.faces.new(verts[segs])


def build():
    stone = env.stone(STONE)
    stone_d = env.stone(STONE_DARK)
    parts = []

    # 1) 下の敷石（低い八角形の段。輪より少し内側から外へ 0.9m まで）
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=OUTER_R, radius2=OUTER_R - 0.03, depth=0.06,
                          matrix=Matrix.Translation((0, 0, 0.03)))
    parts.append(_mesh_obj("Spring_Base", bm, stone_d))

    # 2) 切り石の輪（すき間 2cm、高さを少しずつ変える）
    bm = bmesh.new()
    gap = 0.022 / ((OUTER_R + INNER_R) * 0.5)
    for i in range(BLOCKS):
        a0 = 2 * math.pi * i / BLOCKS + gap * 0.5
        a1 = 2 * math.pi * (i + 1) / BLOCKS - gap * 0.5
        h = RIM_H - 0.025 * _rand(i, 1)
        ro = OUTER_R - 0.02 * _rand(i, 2)
        _ring_block(bm, a0, a1, INNER_R, ro, 0.05, h, chip=(i % 3 == 1), i=i)
    o = _mesh_obj("Spring_Ring", bm, stone)
    parts.append(o)

    # 3) 中の粘土（縁より少し低く、まん中が盛り上がる）
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=18, v_segments=6, radius=1.0)
    for v in bm.verts:
        x, y, z = v.co
        z = max(z, -0.05)
        r = math.hypot(x, y)
        bulge = 0.09 * (1 - r) ** 2
        v.co = Vector((x * (INNER_R + 0.02), y * (INNER_R + 0.02), 0.13 + z * 0.06 + bulge))
    for f in bm.faces:
        f.smooth = True
    parts.append(_mesh_obj("Spring_Clay", bm, C.clay_material("clay", CLAY, bump=0.9, rough=0.4)))

    # 4) 不思議：上向きに浮かぶ粘土のしずく（とがった方が上）
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=10, radius=1.0)
    for v in bm.verts:
        x, y, z = v.co
        t = (z + 1) * 0.5                     # 0 下 → 1 上
        w = math.sqrt(t) * (1 - t) ** 1.15 / 0.42   # 下は丸く、上へ細くとがる（いちばん太い所で 1）
        s = math.sqrt(max(1 - z * z, 0.0))
        k = 0.12 * w / s if s > 1e-4 else 0.0
        v.co = Vector((x * k, y * k,
                       0.64 + z * 0.2))
    for f in bm.faces:
        f.smooth = True
    drop = _mesh_obj("Spring_Drop", bm, C.clay_material("clay", DROP, bump=0.5, rough=0.35))
    drop.rotation_euler = (math.radians(6), math.radians(-4), 0)   # 手づくりの傾き
    parts.append(drop)

    # 5) しずくの真下、粘土から伸びる小さな糸（落ちる途中の「逆さのしたたり」）
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=False, segments=8, radius1=0.06, radius2=0.008, depth=0.24,
                          matrix=Matrix.Translation((0, 0, 0.3)))
    for f in bm.faces:
        f.smooth = True
    parts.append(_mesh_obj("Spring_Thread", bm, C.clay_material("clay", DROP, bump=0.5, rough=0.35)))

    root = bpy.data.objects.new("ClaySpring", None)
    bpy.context.collection.objects.link(root)
    for p in parts:
        p.parent = root
    return root, parts


def tri_count(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for o in objs:
        if o.type == "MESH":
            e = o.evaluated_get(dg)
            e.data.calc_loop_triangles()
            n += len(e.data.loop_triangles)
    return n


if __name__ == "__main__" and "--" in sys.argv:
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    C.reset_scene()
    root, parts = build()
    tris = tri_count(parts)
    bpy.context.view_layer.update()
    lo = Vector((1e9,) * 3)
    hi = Vector((-1e9,) * 3)
    for p in parts:
        for c in p.bound_box:
            w = p.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    size = hi - lo
    # 主人公の大きさの箱（1.2m、幅 0.7m）
    bpy.ops.mesh.primitive_cube_add(location=(1.5, -0.2, 0.6))
    box = bpy.context.active_object
    box.scale = (0.35, 0.35, 0.6)
    box.data.materials.append(env.flat("#d9a27a"))
    # 地面と光
    bpy.ops.mesh.primitive_plane_add(size=30)
    bpy.context.active_object.data.materials.append(env.flat("#b9b2a6", 0.9))
    scn = bpy.context.scene
    C.setup_render(scn, 1200, 800, samples=64)
    C.soft_world("#cfd8e2", 0.45)
    C.sun("Sun", (52, 0, 35), 3.2, angle=3)
    for name, cam, tgt, lens in (
        ("overview", (3.2, -3.6, 2.6), (0.3, 0, 0.35), 45),
        ("eye", (0.6, -2.3, 1.2), (0, 0.2, 0.5), 28),
    ):
        C.camera(cam, tgt, lens)
        C.render_to(os.path.join(out, f"clay_spring_{name}.png"))
    print(f"CLAY_SPRING tris={tris} size=({size.x:.2f}, {size.y:.2f}, {size.z:.2f}) min_z={lo.z:.3f}")
