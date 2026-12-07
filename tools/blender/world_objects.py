"""世界の物（地形の物）のモデルをまとめて作る。共通の決まりは CLAUDE.md の「3Dモデルを作るときの決まり」。

- 本物らしい作り（石の積み方、木の組み方、瓦の重なり）。段差・くぼみ・縁で、灰色でも影の線が出る。
- 不思議な所は、物ごとに1つだけ（各関数の説明に書く）。
- 原点は底面のまん中。前の面は Blender の −Y（Unity に置くとき +Z を向くので、置く側で向きを決める）。
- 質感は「種類__色」。水（water）は Unity で、動く水の質感に差しかえる。

単独で：Blender -b --factory-startup --python tools/blender/world_objects.py -- <出力フォルダ> [名前 ...]
（名前ごとに、主人公の大きさの箱と並べた斜めの全体図と、高さ 1.2m の目線の絵を1枚にまとめ、三角形の数と大きさを出す）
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


# ─────────────────────────── 道具 ───────────────────────────

class Rnd:
    def __init__(self, seed):
        self.s = seed

    def __call__(self, a=0.0, b=1.0):
        self.s = (self.s * 1103515245 + 12345) % 2147483648
        return a + (b - a) * self.s / 2147483648


def _material(kind, hexc):
    h = "#" + hexc
    if kind == "stone":
        return env.stone(h)
    if kind == "wood":
        return env.wood(h)
    if kind == "plaster":
        return env.plaster(h)
    if kind == "tiles":
        return env.tiles(h)
    if kind == "clay":
        return C.clay_material("clay", h)
    m, nt, b = env._new(kind, h)
    b.inputs["Base Color"].default_value = C.hex_rgba(h)
    rough = {"water": 0.05, "glow": 0.4, "jelly": 0.08, "candy": 0.2, "toy": 0.4, "cloud": 0.95,
             "cookie": 0.85, "choco": 0.35, "lava": 0.6}.get(kind, 0.6)
    b.inputs["Roughness"].default_value = rough
    if kind in ("glow", "lava"):
        for nm in ("Emission Color", "Emission"):
            if nm in b.inputs:
                b.inputs[nm].default_value = C.hex_rgba(h)
                break
        if "Emission Strength" in b.inputs:
            b.inputs["Emission Strength"].default_value = 4.0 if kind == "glow" else 3.0
    if kind in ("water", "jelly") and "Transmission Weight" in b.inputs:
        b.inputs["Transmission Weight"].default_value = 0.6 if kind == "water" else 0.35
    return m


class Kit:
    """質感ごとに形をためて、最後に質感ごとに1つのメッシュにする。"""

    def __init__(self, name):
        self.name = name
        self.bms = {}
        self.order = []

    def _bm(self, mk):
        if mk not in self.bms:
            self.bms[mk] = bmesh.new()
            self.order.append(mk)
        return self.bms[mk]

    def _merge(self, mk, tmp, center, rot, smooth, fn=None):
        m = Matrix.Translation(center) @ Euler(rot).to_matrix().to_4x4()
        for v in tmp.verts:
            if fn:
                v.co = fn(v.co.copy())
            v.co = m @ v.co
        for f in tmp.faces:
            f.smooth = smooth
        me = bpy.data.meshes.new("tmp")
        tmp.to_mesh(me)
        tmp.free()
        self._bm(mk).from_mesh(me)
        bpy.data.meshes.remove(me)

    def box(self, mk, center, size, rot=(0, 0, 0), bevel=0.0, fn=None):
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=1.0)
        for v in tmp.verts:
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        if bevel > 0:
            bmesh.ops.bevel(tmp, geom=tmp.edges[:], offset=min(bevel, min(size) * 0.3), segments=1,
                            affect="EDGES", profile=0.5)
        self._merge(mk, tmp, center, rot, False, fn)

    def cyl(self, mk, center, r1, r2, depth, seg=10, rot=(0, 0, 0), smooth=False, caps=True, fn=None):
        tmp = bmesh.new()
        bmesh.ops.create_cone(tmp, cap_ends=caps, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=depth)
        self._merge(mk, tmp, center, rot, smooth, fn)

    def sphere(self, mk, center, radius, scale=(1, 1, 1), u=10, v=6, rot=(0, 0, 0), fn=None, smooth=True):
        tmp = bmesh.new()
        bmesh.ops.create_uvsphere(tmp, u_segments=u, v_segments=v, radius=radius)
        for vv in tmp.verts:
            vv.co = Vector((vv.co.x * scale[0], vv.co.y * scale[1], vv.co.z * scale[2]))
        self._merge(mk, tmp, center, rot, smooth, fn)

    def poly(self, mk, verts, faces, smooth=False):
        tmp = bmesh.new()
        vs = [tmp.verts.new(v) for v in verts]
        for f in faces:
            tmp.faces.new([vs[i] for i in f])
        self._merge(mk, tmp, (0, 0, 0), (0, 0, 0), smooth)

    def ring_block(self, mk, a0, a1, r0, r1, z0, z1, segs=2, bevel=0.03):
        """輪の一部の切り石（上の内外の角を面取り）。"""
        rows = [(r0, z0), (r1, z0), (r1, z1 - bevel), (r1 - bevel, z1), (r0 + bevel, z1), (r0, z1 - bevel)]
        verts, faces = [], []
        for s in range(segs + 1):
            a = a0 + (a1 - a0) * s / segs
            for (r, z) in rows:
                verts.append((r * math.cos(a), r * math.sin(a), z))
        n = len(rows)
        for s in range(segs):
            for k in range(n):
                faces.append((s * n + k, s * n + (k + 1) % n, (s + 1) * n + (k + 1) % n, (s + 1) * n + k))
        faces.append(tuple(reversed(range(n))))
        faces.append(tuple(segs * n + k for k in range(n)))
        self.poly(mk, verts, faces)

    def rock(self, mk, center, radius, scale=(1, 1, 1), seed=1, u=9, v=6):
        """角の残った自然の石（球をでこぼこにする）。"""
        r = Rnd(seed)
        bumps = [(Vector((r(-1, 1), r(-1, 1), r(-1, 1))).normalized(), r(0.1, 0.25)) for _ in range(5)]

        def fn(co):
            d = co.normalized()
            k = 1.0
            for (b, s) in bumps:
                k -= s * max(0.0, d.dot(b)) ** 3
            return co * k
        self.sphere(mk, center, radius, scale, u, v, rot=(r(0, 3), r(0, 3), r(0, 3)), fn=fn, smooth=False)

    def finish(self):
        parts = []
        for mk in self.order:
            bm = self.bms[mk]
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            me = bpy.data.meshes.new(f"{self.name}_{mk[0]}")
            bm.to_mesh(me)
            bm.free()
            o = bpy.data.objects.new(f"{self.name}_{mk[0]}_{mk[1]}", me)
            bpy.context.collection.objects.link(o)
            o.data.materials.append(_material(*mk))
            parts.append(o)
        root = bpy.data.objects.new(self.name, None)
        bpy.context.collection.objects.link(root)
        for p in parts:
            p.parent = root
        return root, parts


STONE = ("stone", "8b8478")
STONE_L = ("stone", "9a9289")
STONE_D = ("stone", "6f685f")
WOOD = ("wood", "6a4428")
WOOD_L = ("wood", "8a5a36")
WATER = ("water", "8fb8c8")
GLOW = ("glow", "ffd36a")


# ─────────────────────────── 地方1 ───────────────────────────

def waterfall():
    """滝（崖のくぼみの入口、幅 3.5m・高さ 3m）。上の縁の石、張り出して落ちる水の幕と細い流れ、滝つぼの岩。
    不思議：滝の前で、水のしずくが7つ、空中に止まっている。
    原点：崖の前の面の足もと（くぼみのまん中）。水と岩は前（−Y）へ出る。"""
    k = Kit("Waterfall")
    r = Rnd(5)
    # 上の縁：張り出した平たい石
    x = -2.05
    while x < 2.05:
        w = r(0.7, 1.0)
        k.box(STONE_L, (x + w * 0.5, -0.15 - r(0, 0.1), 3.0 - r(0, 0.05)), (w - 0.03, 0.75, 0.22), rot=(0, r(-0.04, 0.04), 0), bevel=0.04)
        x += w
    # 水の幕：縁から前へ張り出して落ちる（曲がった帯）
    prof = [(-0.45, 2.95), (-0.62, 2.6), (-0.76, 2.0), (-0.86, 1.2), (-0.92, 0.4), (-0.95, -0.2)]

    def sheet(x0, x1, push, nx, th=0.04):
        """厚み 4cm の水の帯（閉じた形にして、面の向きを外へそろえる）。"""
        verts, faces = [], []
        nj = len(prof)
        for layer in (0, 1):
            for j, (y, z) in enumerate(prof):
                for i in range(nx + 1):
                    xx = x0 + (x1 - x0) * i / nx
                    verts.append((xx, y - push - 0.03 * math.sin(i * 1.7 + j) + layer * th, z))
        L1 = nj * (nx + 1)

        def vi(layer, j, i):
            return layer * L1 + j * (nx + 1) + i
        for j in range(nj - 1):
            for i in range(nx):
                faces.append((vi(0, j, i), vi(0, j, i + 1), vi(0, j + 1, i + 1), vi(0, j + 1, i)))
                faces.append((vi(1, j + 1, i), vi(1, j + 1, i + 1), vi(1, j, i + 1), vi(1, j, i)))
        for j in range(nj - 1):
            for i in (0, nx):
                faces.append((vi(0, j, i), vi(0, j + 1, i), vi(1, j + 1, i), vi(1, j, i)))
        for j in (0, nj - 1):
            for i in range(nx):
                faces.append((vi(0, j, i), vi(1, j, i), vi(1, j, i + 1), vi(0, j, i + 1)))
        k.poly(WATER, verts, faces, smooth=True)
    sheet(-1.6, 1.6, 0.0, 8)
    for (a, b) in ((-1.45, -0.95), (-0.5, -0.1), (0.35, 0.7), (1.05, 1.5)):
        sheet(a, b, 0.08, 2)
    # 滝つぼの岩と、両わきの大きな岩
    for i, (px, py, s) in enumerate(((-1.9, -1.0, 0.55), (2.0, -1.2, 0.6), (-1.1, -2.6, 0.35), (0.9, -2.9, 0.3), (1.9, -2.3, 0.4))):
        k.rock(STONE_D, (px, py, -0.15 + s * 0.3), s, (1.2, 1.0, 0.8), seed=i + 3)
    # 不思議：空中に止まったしずく
    for i in range(7):
        px, pz = r(-1.4, 1.4), r(0.8, 2.6)

        def drop(co, i=i):
            t = (co.z + 1) * 0.5
            w = math.sqrt(max(t, 0)) * (1 - t) ** 1.1 / 0.36
            s = math.sqrt(max(1 - co.z * co.z, 0))
            kk = w / s if s > 1e-4 else 0
            return Vector((co.x * kk, co.y * kk, co.z))
        sz = r(0.05, 0.09)
        k.sphere(WATER, (px, -1.2 - r(0, 0.8), pz), 1.0, (sz, sz, sz * 1.6), u=8, v=6, rot=(math.pi, 0, 0), fn=drop)
    return k.finish()


def stone_pedestal():
    """石の台（2m 四方、高さ 0.8m。ジャンプ 1.1m で上る）。切り石を2段積み、上に面取りした厚い板石。足もとに欠けた石。
    不思議：いちばん上の板石だけ、12° ねじれて置かれている。"""
    k = Kit("StonePedestal")
    r = Rnd(11)
    for i in range(2):
        for j in range(2):
            k.box(STONE, (-0.5 + i, -0.5 + j, 0.06), (0.97, 0.97, 0.5), rot=(0, 0, r(-0.02, 0.02)), bevel=0.05)
    for i, (cx, w) in enumerate(((-0.62, 0.72), (0.12, 0.74), (0.75, 0.46))):
        k.box(STONE_L, (cx, 0, 0.45), (w - 0.03, 1.86, 0.28), bevel=0.04)
    k.box(STONE_L, (0, 0, 0.695), (1.96, 1.96, 0.21), rot=(0, 0, math.radians(12)), bevel=0.06)
    k.cyl(STONE_D, (0, 0, 0.81), 0.42, 0.42, 0.03, seg=16)          # しずくの置き場の、浅い輪
    k.rock(STONE_D, (1.25, -0.7, 0.08), 0.18, (1.3, 1, 0.7), seed=4)
    k.rock(STONE_D, (-1.2, 0.9, 0.06), 0.14, (1.2, 1, 0.7), seed=8)
    return k.finish()


def color_fountain():
    """色の泉（地方の目的地）。八角の石の水盤（外の半径 1.2m、縁 0.45m）、3段の石の柱、上の皿、光る宝石。
    不思議：宝石のまわりを、小さな石が6つ、輪になって浮いている。
    主人公は縁に立てば、中心から 1.55m で「触れた」（1.6m 以内）になる。"""
    k = Kit("ColorFountain")
    r = Rnd(17)
    k.cyl(STONE_D, (0, 0, 0.04), 1.3, 1.27, 0.08, seg=8)
    n = 8
    for i in range(n):
        a0 = 2 * math.pi * i / n + 0.012
        a1 = 2 * math.pi * (i + 1) / n - 0.012
        k.ring_block(STONE, a0, a1, 0.95, 1.2 - r(0, 0.02), 0.08, 0.45 - r(0, 0.03), segs=1, bevel=0.035)
    k.cyl(WATER, (0, 0, 0.34), 0.96, 0.96, 0.02, seg=16)
    for i, (z0, z1, rr) in enumerate(((0.08, 0.5, 0.32), (0.5, 0.86, 0.27), (0.86, 1.12, 0.3))):
        k.cyl(STONE_L, (0, 0, (z0 + z1) * 0.5), rr, rr - 0.02, z1 - z0 - 0.02, seg=10, rot=(0, 0, i * 0.3))
    k.cyl(STONE_L, (0, 0, 1.2), 0.22, 0.6, 0.18, seg=12)            # 皿
    k.cyl(STONE_D, (0, 0, 1.3), 0.6, 0.6, 0.04, seg=12)             # 皿の縁
    k.cyl(WATER, (0, 0, 1.3), 0.55, 0.55, 0.03, seg=12)
    k.sphere(GLOW, (0, 0, 1.82), 0.3, (1, 1, 1.35), u=4, v=2, smooth=False)   # 八面体の宝石
    for i in range(6):
        a = 2 * math.pi * i / 6
        p = Vector((math.cos(a) * 0.62, math.sin(a) * 0.62, 0.0))
        p = Euler((0.35, 0, 0)).to_matrix() @ p
        k.rock(STONE, (p.x, p.y, 1.82 + p.z), 0.08, seed=20 + i, u=6, v=4)
    return k.finish()


# ─────────────────────────── 村 ───────────────────────────

def house():
    """家（壁 3.0×2.6m、高さ 2.1m、屋根の上まで 3.6m）。石の土台、しっくいの壁と木の骨組み（柱・梁・筋交い）、
    瓦を1段ずつ重ねた切妻の屋根、板の戸、窓わく。
    不思議：石の煙突が、やわらかい物のように大きく曲がっている。"""
    k = Kit("House")
    r = Rnd(31)
    W, D, H, P = 3.0, 2.6, 2.1, 0.25
    # 石の土台
    for (cx, cy, sx, sy) in ((0, -D / 2, W + 0.2, 0.32), (0, D / 2, W + 0.2, 0.32), (-W / 2, 0, 0.32, D - 0.3), (W / 2, 0, 0.32, D - 0.3)):
        k.box(STONE, (cx, cy, P * 0.5 - 0.05), (sx, sy, P + 0.1), bevel=0.04)
    # しっくいの壁
    k.box(("plaster", "e8dcc4"), (0, 0, P + H * 0.5), (W, D, H))
    # 切妻（三角の壁）：棟は x 方向
    rise = 1.1
    for s in (-1, 1):
        x = s * W / 2
        xi = x - s * 0.1
        k.poly(("plaster", "e8dcc4"), [(x, -D / 2, P + H), (x, D / 2, P + H), (x, 0, P + H + rise),
                                       (xi, -D / 2, P + H), (xi, D / 2, P + H), (xi, 0, P + H + rise)],
               [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)])
    # 木の骨組み
    t = 0.15
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.box(WOOD, (sx * (W / 2 - t * 0.3), sy * (D / 2 - t * 0.3), P + H * 0.5), (t, t, H), bevel=0.02)
    for sy in (-1, 1):
        for z in (P + 0.06, P + H - 0.06, P + 1.15):
            k.box(WOOD, (0, sy * (D / 2 + 0.02), z), (W + 0.04, 0.1, 0.12), bevel=0.015)
    for sx in (-1, 1):
        for z in (P + 0.06, P + H - 0.06):
            k.box(WOOD, (sx * (W / 2 + 0.02), 0, z), (0.1, D + 0.04, 0.12), bevel=0.015)
    # 筋交い（前の左と、横の2つ）
    ang = math.atan2(H - 0.2, 1.0)
    k.box(WOOD, (-W / 2 + 0.6, -D / 2 - 0.03, P + H * 0.5), (0.09, 0.08, math.hypot(1.0, H - 0.2)), rot=(0, math.atan2(1.0, H - 0.2), 0), bevel=0.01)
    for sx in (-1, 1):
        k.box(WOOD, (sx * (W / 2 + 0.03), 0.55 * sx, P + H * 0.5), (0.08, 0.09, math.hypot(1.0, H - 0.2)), rot=(sx * math.atan2(1.0, H - 0.2), 0, 0), bevel=0.01)
    # 屋根：下地の板と、瓦の段（重ねて、段ごとに影が出る）
    run = D / 2 + 0.4
    slope = math.atan2(rise, D / 2)
    L = math.hypot(run, run * math.tan(slope))
    rows = 7
    for s in (-1, 1):
        k.box(WOOD_L, (0, s * (run * 0.5 - 0.02), P + H + rise - run * 0.5 * math.tan(slope) - 0.06),
              (W + 0.7, L, 0.05), rot=(-s * slope, 0, 0))
        for i in range(rows):
            u = (i + 0.5) / rows
            y = s * run * u
            z = P + H + rise - run * u * math.tan(slope) + 0.02
            k.box(("tiles", "b0523a"), (r(-0.02, 0.02), y, z), (W + 0.75, L / rows + 0.1, 0.06),
                  rot=(-s * (slope + 0.05), 0, 0), bevel=0.012)
    k.cyl(("tiles", "8f4030"), (0, 0, P + H + rise + 0.07), 0.11, 0.11, W + 0.8, seg=8, rot=(0, math.pi / 2, 0))
    # 戸（板3枚）と枠、窓
    dx = 0.55
    for i in range(3):
        k.box(("wood", "7a4a2a"), (dx - 0.27 + i * 0.27, -D / 2 - 0.03, P + 0.75), (0.25, 0.05, 1.5), bevel=0.01)
    for (cx, cz, sx, sz) in ((dx, P + 1.55, 1.0, 0.1), (dx - 0.47, P + 0.75, 0.08, 1.6), (dx + 0.47, P + 0.75, 0.08, 1.6)):
        k.box(WOOD, (cx, -D / 2 - 0.05, cz), (sx, 0.08, sz), bevel=0.012)

    def window(cx, cy, cz, along_x):
        sx, sy = (0.7, 0.05) if along_x else (0.05, 0.7)
        k.box(("plaster", "3a4048"), (cx, cy, cz), (sx * 0.9 if along_x else sx, sy if along_x else sy * 0.9, 0.6))
        for dz in (-0.33, 0.33):
            k.box(WOOD, (cx, cy, cz + dz), (sx + 0.1 if along_x else 0.09, 0.09 if along_x else sy + 0.1, 0.08), bevel=0.01)
        for d in (-0.38, 0.38):
            k.box(WOOD, (cx + (d if along_x else 0), cy + (0 if along_x else d), cz), (0.08 if along_x else 0.09, 0.09 if along_x else 0.08, 0.74), bevel=0.01)
        k.box(WOOD, (cx, cy, cz), (sx if along_x else 0.07, 0.07 if along_x else sy, 0.05))
    window(-0.75, -D / 2 - 0.03, P + 1.25, True)
    window(-W / 2 - 0.03, 0.2, P + 1.25, False)
    window(W / 2 + 0.03, -0.2, P + 1.25, False)
    window(0.3, D / 2 + 0.03, P + 1.25, True)
    # 不思議：曲がった煙突（石を積んだまま、横へ曲がる）
    base = Vector((0.85, 0.45, P + H + 0.35))
    for i in range(7):
        ang2 = i * 0.13
        c = base + Vector((math.sin(ang2) * 0.32 * i * 0.6, 0, i * 0.26))
        k.box(STONE_D if i % 2 else STONE, (c.x, c.y, c.z), (0.42 - i * 0.01, 0.42 - i * 0.01, 0.25), rot=(0, ang2, r(-0.1, 0.1)), bevel=0.03)
    return k.finish()


def well():
    """井戸（石の輪 半径 0.8m・高さ 0.8m、木の柱2本と小さな屋根、巻き上げの棒と縄とつるべ）。
    不思議：縁に、大きすぎる木の桶が1つ置いてある。"""
    k = Kit("Well")
    r = Rnd(41)
    for course in range(2):
        n = 8
        off = (math.pi / n) * course
        for i in range(n):
            a0 = 2 * math.pi * i / n + off + 0.015
            a1 = 2 * math.pi * (i + 1) / n + off - 0.015
            k.ring_block(STONE if course == 0 else STONE_L, a0, a1, 0.58, 0.8 - r(0, 0.02), course * 0.4, course * 0.4 + 0.39, segs=2, bevel=0.03)
    k.cyl(WATER, (0, 0, 0.5), 0.58, 0.58, 0.02, seg=12)
    for sx in (-1, 1):
        k.box(WOOD, (sx * 0.72, 0, 1.15), (0.13, 0.13, 2.3), rot=(0, sx * 0.03, 0), bevel=0.02)
    k.cyl(WOOD_L, (0, 0, 1.6), 0.08, 0.08, 1.4, seg=8, rot=(0, math.pi / 2, 0))
    k.box(WOOD, (0.82, 0, 1.6), (0.05, 0.05, 0.3), bevel=0.01)          # 取っ手
    k.cyl(("wood", "c9b08a"), (0, 0, 1.25), 0.015, 0.015, 0.7, seg=5)   # 縄
    k.cyl(WOOD_L, (0, 0, 0.82), 0.14, 0.12, 0.2, seg=10)                # つるべ
    rise = 0.45
    for s in (-1, 1):
        k.box(WOOD_L, (0, s * 0.42, 2.25 + rise * 0.5), (1.9, 0.95, 0.05), rot=(-s * math.atan2(rise, 0.85), 0, 0), bevel=0.01)
    k.box(WOOD, (0, 0, 2.3 + rise), (1.95, 0.1, 0.1), bevel=0.015)
    # 不思議：大きすぎる桶（縁に置いた）
    k.cyl(WOOD_L, (0.55, -0.95, 0.35), 0.42, 0.36, 0.7, seg=14)
    for z in (0.12, 0.58):
        k.cyl(STONE_D, (0.55, -0.95, z), 0.425 - z * 0.08, 0.425 - z * 0.08, 0.05, seg=14)
    return k.finish()


# ─────────────────────────── 地方2 お菓子の丘 ───────────────────────────

def jelly_block():
    """ゼリーの台（2×2m、高さ 1.2m。跳ねる仕掛けに使う）。角の丸いゼリーが、自分の重さで少したわみ、
    上に果物、下にクッキーの皿。不思議：さくらんぼが1つ、ゼリーの上に浮いている。"""
    k = Kit("JellyBlock")

    def sag(co):
        # 上がまん中で少し下がり、横が少しふくらむ
        z = co.z
        bulge = 1 + 0.06 * (1 - (2 * z - 1) ** 2) if 0 <= z <= 1 else 1
        top = -0.08 * (1 - (co.x ** 2 + co.y ** 2) / 2.0) * max(0, z - 0.9) / 0.1
        return Vector((co.x * bulge, co.y * bulge, z * 1.2 + top))
    tmpk = bmesh.new()
    bmesh.ops.create_cube(tmpk, size=1.0)
    for v in tmpk.verts:
        v.co = Vector((v.co.x * 2.0, v.co.y * 2.0, v.co.z + 0.5))
    bmesh.ops.bevel(tmpk, geom=tmpk.edges[:], offset=0.25, segments=3, affect="EDGES", profile=0.5)
    bmesh.ops.subdivide_edges(tmpk, edges=[e for e in tmpk.edges if abs(e.verts[0].co.z - e.verts[1].co.z) > 0.5], cuts=3)
    k._merge(("jelly", "e0507a"), tmpk, (0, 0, 0.12), (0, 0, 0), True, sag)
    k.cyl(("cookie", "c8935a"), (0, 0, 0.06), 1.3, 1.25, 0.12, seg=20)
    for i, (px, py) in enumerate(((-0.5, -0.3), (0.4, 0.5), (0.55, -0.45))):
        k.sphere(("candy", "f2c24a"), (px, py, 1.3), 0.16, (1, 1, 0.7), u=10, v=6)
    k.sphere(("candy", "c8202e"), (0, 0, 1.85), 0.13, u=10, v=6)
    k.cyl(("wood", "4f6a2a"), (0.04, 0, 2.05), 0.012, 0.012, 0.3, seg=5, rot=(0, 0.3, 0))
    return k.finish()


def cookie_steps():
    """大きすぎるクッキーの段（直径 3m と 2.2m を2枚重ね、上の面が 0.4m と 0.8m）。チョコのつぶ、かじった跡。
    不思議：上のクッキーが少し宙に浮き、すき間からチョコが糸を引いている。"""
    k = Kit("CookieSteps")
    r = Rnd(51)

    def bite(cx, cy, rad):
        def fn(co):
            d = math.hypot(co.x - cx, co.y - cy)
            if d < rad:
                s = rad / max(d, 1e-4)
                return Vector((cx + (co.x - cx) * s, cy + (co.y - cy) * s, co.z))
            return co
        return fn
    k.cyl(("cookie", "c8935a"), (0, 0, 0.2), 1.5, 1.45, 0.4, seg=24, fn=bite(1.6, 0.6, 0.55))
    k.cyl(("cookie", "c8935a"), (0.35, -0.2, 0.68), 1.1, 1.06, 0.32, seg=20)
    for i in range(14):
        a, d = r(0, 6.28), r(0.2, 1.3)
        z = 0.4 if d > 1.05 or i % 2 else 0.84
        px, py = (math.cos(a) * d, math.sin(a) * d) if z == 0.4 else (0.35 + math.cos(a) * d * 0.75, -0.2 + math.sin(a) * d * 0.75)
        k.rock(("choco", "4a2a1a"), (px, py, z), r(0.07, 0.11), (1, 1, 0.6), seed=60 + i, u=6, v=4)
    for i in range(3):
        a = r(0, 6.28)
        k.cyl(("choco", "4a2a1a"), (0.35 + math.cos(a) * 0.6, -0.2 + math.sin(a) * 0.6, 0.46), 0.03, 0.05, 0.12, seg=6, smooth=True)
    return k.finish()


# ─────────────────────────── 地方3 おもちゃの町 ───────────────────────────

def toy_blocks():
    """積み木の山（高さ 2.5m）。面取りした木の積み木（四角、柱、アーチ、三角の屋根）を色を塗って積む。
    不思議：てっぺんの積み木が1つ、角だけで立っている。"""
    k = Kit("ToyBlocks")
    red, blue, yel, nat = ("toy", "d94a3a"), ("toy", "3a6ad9"), ("toy", "e8c64a"), ("wood", "c9a06a")
    k.box(nat, (0, 0, 0.3), (2.4, 1.2, 0.6), bevel=0.05)
    for sx in (-1, 1):
        k.cyl(red, (sx * 0.8, 0, 0.6 + 0.45), 0.22, 0.22, 0.9, seg=12)
    k.box(blue, (0, 0, 1.6), (2.2, 0.9, 0.3), bevel=0.04)
    # アーチ（中を半円にくりぬいた形）：前の面の形を、奥へ押し出す
    outline = [(-0.9, 0.0), (-0.9, 0.85), (0.9, 0.85), (0.9, 0.0), (0.55, 0.0)]
    for i in range(1, 8):
        a = math.pi * i / 8
        outline.append((0.55 * math.cos(a), 0.45 * math.sin(a)))
    outline.append((-0.55, 0.0))
    n = len(outline)
    verts = [(x, -0.45, z + 1.75) for (x, z) in outline] + [(x, 0.45, z + 1.75) for (x, z) in outline]
    faces = [tuple(range(n)), tuple(n + i for i in reversed(range(n)))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, n + i, n + j, j))
    k.poly(yel, verts, faces)
    k.poly(red, [(-1.0, -0.45, 2.6), (1.0, -0.45, 2.6), (0, -0.45, 3.2), (-1.0, 0.45, 2.6), (1.0, 0.45, 2.6), (0, 0.45, 3.2)],
           [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)])
    # 不思議：角で立つ積み木（てっぺん）
    k.box(blue, (0.0, 0, 3.2 + 0.3), (0.35, 0.35, 0.35), rot=(math.radians(35.26), math.radians(45), 0), bevel=0.03)
    # 足もとに転がった積み木
    k.box(nat, (1.5, -0.9, 0.17), (0.35, 0.35, 0.35), rot=(0, 0, 0.4), bevel=0.03)
    k.cyl(yel, (-1.6, -0.7, 0.12), 0.2, 0.2, 0.24, seg=10)
    return k.finish()


def clock_tower():
    """時計台（3m 四方、高さ 9m）。石の土台、木の骨組みと板の壁、4面の文字盤と針、瓦のとがり屋根。
    不思議：背中に、大きすぎるゼンマイのねじが刺さっている。"""
    k = Kit("ClockTower")
    r = Rnd(71)
    S, B = 3.0, 1.2
    for course in range(3):
        z = course * 0.4
        for i in range(4):
            k.box(STONE if (i + course) % 2 else STONE_L, (-S / 2 + S / 8 + i * S / 4 + (0.1 if course % 2 else 0), -S / 2 - 0.05, z + 0.2), (S / 4 - 0.03, 0.4, 0.38), bevel=0.04)
            k.box(STONE if (i + course) % 2 else STONE_L, (-S / 2 + S / 8 + i * S / 4, S / 2 + 0.05, z + 0.2), (S / 4 - 0.03, 0.4, 0.38), bevel=0.04)
        for side in (-1, 1):
            k.box(STONE, (side * (S / 2 + 0.05), 0, z + 0.2), (0.4, S - 0.4, 0.38), bevel=0.04)
    k.box(STONE_D, (0, 0, 0.6), (S - 0.3, S - 0.3, 1.2))
    # 板の壁と骨組み
    H = 6.0
    k.box(("plaster", "e9e1cf"), (0, 0, B + H * 0.5), (S - 0.4, S - 0.4, H))
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.box(WOOD, (sx * (S / 2 - 0.25), sy * (S / 2 - 0.25), B + H * 0.5), (0.22, 0.22, H), bevel=0.03)
    for z in (B + 0.1, B + 2.2, B + 4.2, B + H - 0.1):
        for sy in (-1, 1):
            k.box(WOOD, (0, sy * (S / 2 - 0.2), z), (S - 0.2, 0.12, 0.16), bevel=0.02)
        for sx in (-1, 1):
            k.box(WOOD, (sx * (S / 2 - 0.2), 0, z), (0.12, S - 0.2, 0.16), bevel=0.02)
    for sy in (-1, 1):
        for i in range(2):
            ang = math.atan2(2.0, S - 0.6)
            k.box(WOOD, (0, sy * (S / 2 - 0.19), B + 0.2 + i * 2.1 + 1.0), (math.hypot(S - 0.6, 2.0), 0.08, 0.1), rot=(0, (ang if i % 2 else -ang), 0), bevel=0.01)
    # 文字盤（4面）
    cz = B + 5.0
    for (nx, ny) in ((0, -1), (0, 1), (-1, 0), (1, 0)):
        rot = (math.pi / 2, 0, math.atan2(nx, -ny))
        c = Vector((nx * (S / 2 - 0.12), ny * (S / 2 - 0.12), cz))
        k.cyl(("plaster", "f4efe2"), c, 0.85, 0.85, 0.1, seg=20, rot=rot)
        k.cyl(WOOD, c - Vector((nx, ny, 0)) * 0.03, 0.95, 0.95, 0.08, seg=20, rot=rot)   # 文字盤の後ろの木の縁
        hand_c = c + Vector((nx, ny, 0)) * 0.08
        k.box(("toy", "2a2a2a"), hand_c + Vector((0, 0, 0.3)), (0.06 if ny else 0.03, 0.03 if ny else 0.06, 0.6))
        side = Vector((-ny, nx, 0))
        k.box(("toy", "2a2a2a"), hand_c + side * 0.2, (0.42 if ny else 0.03, 0.03 if ny else 0.42, 0.05))
    # とがり屋根（瓦の段）
    top = B + H
    k.cyl(("tiles", "3a5a8a"), (0, 0, top + 1.25), S * 0.78, 0.05, 2.5, seg=4, rot=(0, 0, math.pi / 4))
    for i in range(4):
        z = top + 0.25 + i * 0.5
        rr = S * 0.78 * (1 - (z - top) / 2.5) + 0.06
        k.cyl(("tiles", "2f4a74"), (0, 0, z), rr, rr - 0.12, 0.08, seg=4, rot=(0, 0, math.pi / 4))
    k.cyl(("toy", "e8c64a"), (0, 0, top + 2.7), 0.06, 0.0, 0.5, seg=6)
    # 不思議：大きすぎるゼンマイのねじ（背中）
    kc = Vector((0, S / 2 + 0.6, B + 3.2))
    k.cyl(("toy", "b08a3a"), kc + Vector((0, -0.3, 0)), 0.12, 0.12, 1.0, seg=10, rot=(math.pi / 2, 0, 0))
    for sx in (-1, 1):
        k.sphere(("toy", "b08a3a"), kc + Vector((sx * 0.55, 0.25, 0)), 0.5, (1.1, 0.25, 0.75), u=12, v=6)
    return k.finish()


# ─────────────────────────── 地方4 雲の上 ───────────────────────────

def cloud_platform():
    """浮かぶ雲の島（上の雲の足場 直径 3m、下は逆さの山の形の岩）。上の面は 0〜0.35m の高さで、歩ける。
    不思議：岩の底から、小さな木が下向きに生えている。"""
    k = Kit("CloudPlatform")
    r = Rnd(81)
    k.cyl(STONE, (0, 0, -0.9), 1.4, 0.15, 1.8, seg=12, rot=(math.pi, 0, 0),
          fn=lambda co: Vector((co.x * (1 + 0.15 * math.sin(co.z * 5 + co.x * 3)), co.y * (1 + 0.15 * math.cos(co.z * 4 + co.y * 2)), co.z)))
    k.cyl(("cloud", "f2f4f8"), (0, 0, 0.1), 1.55, 1.5, 0.2, seg=16, smooth=True)
    for i in range(9):
        a = 2 * math.pi * i / 9 + r(-0.2, 0.2)
        d = 1.2 + r(-0.1, 0.2)
        s = r(0.45, 0.65)
        k.sphere(("cloud", "f2f4f8"), (math.cos(a) * d, math.sin(a) * d, 0.12), s, (1, 1, 0.55), u=10, v=6)
    for i in range(4):
        a = r(0, 6.28)
        k.sphere(("cloud", "e6eaf0"), (math.cos(a) * 0.5, math.sin(a) * 0.5, 0.1), r(0.5, 0.7), (1, 1, 0.45), u=10, v=6)
    # 不思議：下向きの木
    k.cyl(WOOD, (0, 0, -1.95), 0.07, 0.03, 0.6, seg=6)
    k.sphere(("leaves", "5a8f3c"), (0, 0, -2.4), 0.38, (1, 1, 1.2), u=8, v=6)
    return k.finish()


def sky_rock():
    """浮かぶ飛び石（1.6m の岩の上に、縄で結んだ板の足場）。不思議：岩から小さな石が1つ、鎖のように連なって下へ浮いている。"""
    k = Kit("SkyRock")
    k.rock(STONE, (0, 0, -0.72), 0.85, (1.0, 0.9, 0.75), seed=91, u=10, v=7)
    for i in range(4):
        k.box(WOOD_L, (-0.45 + i * 0.3, 0, 0.04), (0.27, 1.3, 0.07), rot=(0, 0, 0.02 * (i - 1.5)), bevel=0.01)
    for sy in (-0.5, 0.5):
        k.box(("wood", "c9b08a"), (0, sy, 0.06), (1.25, 0.04, 0.03))
    for i in range(3):
        k.rock(STONE_D, (0.1 * i, 0.05, -1.45 - i * 0.35), 0.16 - i * 0.03, seed=95 + i, u=6, v=4)
    return k.finish()


# ─────────────────────────── 地方5 火山 ───────────────────────────

def basalt_columns():
    """玄武岩の柱の群れ（六角の柱 9本、高さ 0.5〜2.3m。段にして登れる）。柱の間のすき間に、溶岩が赤く光る。
    不思議：柱が1本だけ、ほかの柱の上に浮いている。"""
    k = Kit("BasaltColumns")
    r = Rnd(101)
    R = 0.42
    cells = [(0, 0), (1, 0), (-1, 0), (0, 1), (1, -1), (-1, 1), (0, -1), (2, -1), (-2, 1)]
    heights = [2.3, 1.7, 1.2, 1.9, 1.0, 0.8, 0.5, 0.6, 0.5]
    for (q, rr), h in zip(cells, heights):
        x = R * 1.5 * q * 1.03
        y = R * math.sqrt(3) * (rr + q / 2) * 1.03
        k.cyl(("stone", "3a3634"), (x, y, h * 0.5), R, R * 0.97, h, seg=6, rot=(0, 0, r(-0.05, 0.05)))
        k.cyl(("stone", "4a4542"), (x, y, h + 0.02), R * 0.93, R * 0.85, 0.05, seg=6)
    k.cyl(("lava", "ff6a1a"), (0, 0, 0.03), 1.9, 1.9, 0.06, seg=12)
    k.cyl(("stone", "3a3634"), (0.3, -0.3, 3.1), R * 0.9, R * 0.88, 0.7, seg=6, rot=(0.08, 0.05, 0.2))
    return k.finish()


ASSETS = {
    "Waterfall": waterfall,
    "StonePedestal": stone_pedestal,
    "ColorFountain": color_fountain,
    "House": house,
    "Well": well,
    "JellyBlock": jelly_block,
    "CookieSteps": cookie_steps,
    "ToyBlocks": toy_blocks,
    "ClockTower": clock_tower,
    "CloudPlatform": cloud_platform,
    "SkyRock": sky_rock,
    "BasaltColumns": basalt_columns,
}


def tri_count(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for o in objs:
        e = o.evaluated_get(dg)
        e.data.calc_loop_triangles()
        n += len(e.data.loop_triangles)
    return n


def preview(name, out):
    C.reset_scene()
    root, parts = ASSETS[name]()
    bpy.context.view_layer.update()
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for p in parts:
        for c in p.bound_box:
            w = p.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    size = hi - lo
    ctr = (lo + hi) * 0.5
    tris = tri_count(parts)
    floating = lo.z < -0.5      # 浮かぶ物：地面は下に置き、箱は足場の高さに浮かべて並べる
    bpy.ops.mesh.primitive_cube_add(location=(hi.x + 0.6, lo.y + 0.35, 0.6))
    box = bpy.context.active_object
    box.scale = (0.35, 0.35, 0.6)
    box.data.materials.append(env.flat("#d9a27a"))
    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, lo.z - 1.5 if floating else 0))
    bpy.context.active_object.data.materials.append(env.flat("#9aa07a", 0.9))
    scn = bpy.context.scene
    C.setup_render(scn, 900, 640, samples=40)
    C.soft_world("#cfd8e2", 0.45)
    C.sun("Sun", (52, 0, 30), 3.2, angle=3)
    span = max(size.x, size.y, size.z, 1.5)
    shots = []
    for tag, cam, tgt, lens in (
        ("a", ctr + Vector((0.8, -1.1, 0.7)).normalized() * (span * 1.5 + 2.5), ctr, 35),
        ("b", Vector((ctr.x - 0.4, lo.y - max(1.6, span * 0.45), 1.2)), Vector((ctr.x, ctr.y, max(ctr.z, 0.8))), 22),
    ):
        C.camera(tuple(cam), tuple(tgt), lens)
        path = os.path.join(out, f"{name}_{tag}.png")
        C.render_to(path)
        shots.append(path)
    print(f"ASSET {name} tris={tris} size=({size.x:.2f}, {size.y:.2f}, {size.z:.2f}) min_z={lo.z:.2f}")
    return shots


if __name__ == "__main__" and "--" in sys.argv:
    args = sys.argv[sys.argv.index("--") + 1:]
    out = args[0]
    os.makedirs(out, exist_ok=True)
    for n in (args[1:] or list(ASSETS)):
        preview(n, out)
