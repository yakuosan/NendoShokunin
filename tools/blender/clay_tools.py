"""粘土の道具 9 種のモデル（ボール、ハンマー、はしご、板、盾、かさ、ばね、ブーメラン、おとり人形）。共通の決まりは CLAUDE.md。

- どれも「小・中・大」と「崩れかけ（90 秒たった、中をもとに）」を作る。持つ形と置いた形・使った形が違う物は両方作る。
  - かさ：閉じた形（持つ）と開いた形（使う）。ばね：縮めた形（持つ）と置いた形。おとり人形：杭だけ（持つ）と土の山に刺した形（置く）。
- 小は「ちゃちで可愛い」（細い・ずんぐり・丸い）、大は「粘土をたっぷり」（太い・どっしり・指の跡が深い）。
- 棒や板は、手で丸めたうねりと太さのむらを入れる。つなぎ目は粘土を押しつけたように太らせる（メタボールでとけ合う）。
- 質感の名前は clay__色。三角形は 1 モデル 600〜1,000。
- 原点：置く物は底面のまん中。手に持つ物は握る位置。前は −Y。

単独で：Blender -b --factory-startup --python tools/blender/clay_tools.py -- <絵の出力フォルダ> [<.blend の保存先>] [道具の英語名 ...]
（道具ごとに「正面斜め 45°」と「真横」の並べた絵、大きさと三角形の数の JSON を出す）
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
from bpy_extras.object_utils import world_to_camera_view  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import clay_lib as C  # noqa: E402
from figures import Clay  # noqa: E402

MB = 0.574       # ボール・カプセルの半径 → 見た目の半径
ME = 0.66        # ellip の大きさ → 見た目の半径
ROD = 1.17       # カプセルを短くつないだときの太りぐあい
SIZES = ("S", "M", "L")


class R:
    """決まった乱数（同じ種なら、毎回同じ形）。"""

    def __init__(self, seed):
        self.s = seed * 7919 + 13

    def __call__(self):
        self.s = (self.s * 1103515245 + 12345) % 2147483648
        return self.s / 2147483648

    def pm(self, a=1.0):
        return (self() * 2 - 1) * a


# ─────────────────────── 粘土の形の部品（大きさは見た目の半径） ───────────────────────

def ball(c, p, e, neg=False):
    el = c.ball(tuple(p), e / MB)
    el.use_negative = neg
    return el


def egg(c, p, semi, rot=(0, 0, 0), neg=False):
    el = c.ellip(tuple(p), tuple(max(s, 0.002) / ME for s in semi), rot=rot)
    el.use_negative = neg
    return el


def rod(c, rnd, p0, p1, e, wob=0.3, taper=(1.0, 1.0), ends=0.0):
    """手で丸めた棒：うねり（太さの wob 倍）と、太さのむら。両はしは少しだけ丸く太る（ends）。"""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    L = d.length
    n = max(2, int(L / (e * 1.5)) + 1)
    ax = d.normalized()
    a = ax.orthogonal().normalized()
    b = ax.cross(a)
    ph1, ph2, f = rnd() * 6.28, rnd() * 6.28, 1.5 + rnd()
    pts = []
    for i in range(n + 1):
        t = i / n
        s = math.sin(math.pi * t)
        off = (a * math.sin(t * math.pi * f + ph1) + b * math.sin(t * math.pi * (f + 1) + ph2)) * e * wob * s
        pts.append(p0 + d * t + off)
    lump = [1 + rnd.pm(0.08) for _ in range(4)]
    for i in range(n):
        t = (i + 0.5) / n
        k = lump[min(3, int(t * 4))]
        ee = e * (taper[0] + (taper[1] - taper[0]) * t) * k
        c.capsule(tuple(pts[i]), tuple(pts[i + 1]), ee / MB / ROD)
    if ends:
        ball(c, pts[0], e * taper[0] * ends)
        ball(c, pts[-1], e * taper[1] * ends)
    return pts


class Tool:
    """道具 1 つぶん：粘土のかたまり（メタボール）と、形を決めたメッシュを集め、最後に三角形の数をそろえる。"""

    def __init__(self, name, target=850, res=0.012, seed=1):
        self.name = name
        self.target = target
        self.res = res
        self.clays = []
        self.meshes = []
        self.eye_specs = []
        self.rnd = R(seed)

    def clay(self, hexc, bump=0.5, lumpy=0.004):
        c = Clay("#" + hexc, bump=bump)
        c.mb.resolution = self.res
        c.mb.render_resolution = self.res
        self.clays.append((c, lumpy))
        return c

    def mesh(self, hexc, bm, solidify=0.0, lumpy=0.0, subdiv=0):
        """形を決めたメッシュ（かさの布など）。"""
        mat = C.clay_material("clay#" + hexc, "#" + hexc, rough=0.6, bump=0.5, scale=30.0, sss=0.12)
        me = bpy.data.meshes.new("m")
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("m", me)
        bpy.context.collection.objects.link(o)
        o.data.materials.append(mat)
        if solidify:
            s = o.modifiers.new("solid", "SOLIDIFY")
            s.thickness = solidify
            s.offset = 0.0
        if subdiv:
            s = o.modifiers.new("sub", "SUBSURF")
            s.levels = subdiv
            s.render_levels = subdiv
        if lumpy:
            tex = bpy.data.textures.new("lump", "CLOUDS")
            tex.noise_scale = 0.12
            d = o.modifiers.new("lump", "DISPLACE")
            d.texture = tex
            d.strength = lumpy
        self.meshes.append(o)
        return o

    def eyes(self, center, gap, size, hexc="2a2420"):
        """目は、あとで顔の表面に貼りつける（前から線を飛ばして、当たった所）。"""
        self.eye_specs.append((Vector(center), gap, size, hexc))

    # ── 仕上げ ──
    def _bake(self, o):
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
        o.modifiers.clear()
        o.data = me
        return o

    def _place_eyes(self, soft):
        for (center, gap, size, hexc) in self.eye_specs:
            for s in (-1, 1):
                p = center + Vector((gap * s, 0, 0))
                best = None
                for o in soft:
                    ok, loc, nor, _ = o.ray_cast(Vector((p.x, p.y - 20, p.z)), Vector((0, 1, 0)))
                    if ok and (best is None or loc.y < best.y):
                        best = loc
                if best is not None:
                    p = Vector((p.x, best.y + size * 0.25, p.z))
                bm = bmesh.new()
                bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=1.0)
                for v in bm.verts:
                    v.co = Vector((v.co.x * size * 1.3, v.co.y * size * 0.5, v.co.z * size * 0.45))
                    v.co = Matrix.Rotation(math.radians(-s * 10), 3, "Y") @ v.co + p
                for f in bm.faces:
                    f.smooth = True
                o = self.mesh(hexc, bm)
                soft.append(o)

    def finish(self, grip=None, crumble=None):
        """grip：握る位置（None なら底面のまん中）。crumble：崩れかけにする決まり（dict）。"""
        soft = []
        for (c, lumpy) in self.clays:
            o = c.finish(lumpy)
            if len(o.data.vertices) == 0:
                continue
            soft.append(self._bake(o))
        for o in self.meshes:
            soft.append(self._bake(o))
        self.meshes = []
        self._place_eyes(soft)
        for o in self.meshes:
            self._bake(o)
        parts = soft
        target = self.target
        if crumble:
            for o in parts:
                _sag(o, crumble, parts)
            target = int(self.target * 0.74)
        _decimate(parts, target)
        if crumble:
            parts += _crumble_cuts(self, parts, crumble)
            over = sum(tris(o) for o in parts) - 990
            if over > 0:
                big = max(parts, key=tris)
                _decimate([big], tris(big) - over)
        for o in parts:
            bm = bmesh.new()
            bm.from_mesh(o.data)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            bm.to_mesh(o.data)
            bm.free()
            for p in o.data.polygons:
                p.use_smooth = True
        lo, hi = bounds(parts)
        if grip is None or crumble:
            org = Vector(((lo.x + hi.x) * 0.5, (lo.y + hi.y) * 0.5, lo.z))
        else:
            org = Vector(grip)
        root = bpy.data.objects.new(self.name, None)
        bpy.context.collection.objects.link(root)
        names = {}
        for o in parts:
            o.location -= org
            o.parent = root
            mat = o.data.materials[0]
            base = f"{self.name}_{mat.get('nendo_color', 'x')}"
            names[base] = names.get(base, 0) + 1
            o.name = base if names[base] == 1 else f"{base}_{names[base]}"
        root.empty_display_size = 0.1
        return root, parts


def tris(o):
    o.data.calc_loop_triangles()
    return len(o.data.loop_triangles)


def bounds(parts):
    bpy.context.view_layer.update()
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for p in parts:
        for c in p.bound_box:
            w = p.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    return lo, hi


def _decimate(parts, target):
    total = sum(tris(o) for o in parts)
    if total <= target:
        return
    small = [o for o in parts if tris(o) < 120]     # 目などの小さな部品は減らさない
    keep = sum(tris(o) for o in small)
    big = [o for o in parts if o not in small]
    btotal = sum(tris(o) for o in big)
    budget = max(target - keep, 200)
    for o in big:
        share = budget * tris(o) / max(btotal, 1)
        if tris(o) > share:
            m = o.modifiers.new("dec", "DECIMATE")
            m.ratio = share / tris(o)
            bpy.context.view_layer.update()
            dg = bpy.context.evaluated_depsgraph_get()
            me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
            o.modifiers.clear()
            o.data = me


# ─────────────────────── 崩れかけ（90 秒たった形） ───────────────────────

def _sag(o, cr, parts):
    """重力でぐにゃっと：上ほど下がり、下はふくらんで広がり、少し片側へ曲がる。平たい物は端がたれる。"""
    lo, hi = bounds(parts)
    H = max(hi.z - lo.z, 0.05)
    cx, cy = (lo.x + hi.x) * 0.5, (lo.y + hi.y) * 0.5
    span = max(hi.x - lo.x, hi.y - lo.y) * 0.5
    sag, bulge, lean, droop = cr.get("sag", 0.15), cr.get("bulge", 0.12), cr.get("lean", 0.08), cr.get("droop", 0.0)
    lean_dir = Vector(cr.get("lean_dir", (1, 0, 0)))
    for v in o.data.vertices:
        p = v.co.copy()
        h = (p.z - lo.z) / H
        rx, ry = p.x - cx, p.y - cy
        k = 1 + bulge * (1 - h) ** 3
        p.x, p.y = cx + rx * k, cy + ry * k
        p.z -= sag * H * h * h
        p += lean_dir * lean * H * h * h
        if droop:
            dd = math.hypot(rx, ry) / max(span, 0.01)
            p.z -= droop * span * dd * dd
        p.z = max(p.z, lo.z)
        v.co = p


def _cutter(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.hide_render = True
    return o


def _crumble_cuts(tool, parts, cr):
    """欠け（丸くえぐる）とひび（細い溝）を入れ、まわりに落ちたかけらを置く。"""
    rnd = R(cr.get("seed", 5))
    chip, crack = cr.get("chip", 0.05), cr.get("crack", 0.08)
    main = max(parts, key=lambda o: len(o.data.vertices))
    verts = [main.matrix_world @ v.co for v in main.data.vertices]
    norms = [v.normal.copy() for v in main.data.vertices]
    lo, hi = bounds(parts)
    # 欠けは上の方と角に、ひびは見える面（前と上）に
    order = sorted(range(len(verts)), key=lambda i: -(verts[i].z - lo.z) - 0.5 * abs(verts[i].x) + rnd() * 0.6)
    cutters = []
    used = []

    def far(p):
        return all((p - q).length > chip * 2.2 for q in used)

    n_chip = cr.get("n_chip", 3)
    for i in order:
        if len([c for c in cutters if c.name.startswith("chip")]) >= n_chip:
            break
        p = verts[i]
        if not far(p):
            continue
        used.append(p)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=chip * (0.8 + rnd() * 0.5))
        for v in bm.verts:
            v.co = Vector((v.co.x * (1 + rnd() * 0.4), v.co.y, v.co.z * 0.8)) + p + norms[i] * chip * 0.35
        cutters.append(_cutter("chip", bm))
    front = [i for i in range(len(verts)) if norms[i].y < -0.4 or norms[i].z > 0.6]
    for k in range(cr.get("n_crack", 2)):
        if not front:
            break
        i = front[int(rnd() * len(front))]
        p, nrm = verts[i], norms[i]
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        L = crack * (1.0 + rnd() * 0.6)
        for v in bm.verts:
            # 先へ行くほど細い、ぎざぎざの溝
            t = v.co.x + 0.5
            w = 0.012 * (1.2 - t)
            v.co = Vector((v.co.x * L, v.co.y * w * 2, v.co.z * crack * 0.7))
        rot = Matrix.Rotation(rnd() * math.pi, 4, Vector((0, 0, 1)) if nrm.z > 0.6 else Vector((0, 1, 0)))
        align = nrm.to_track_quat("Z", "Y").to_matrix().to_4x4() if nrm.z <= 0.6 else Matrix.Identity(4)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(p) @ align @ rot, verts=bm.verts)
        cutters.append(_cutter("crack", bm))
    for o in parts:
        if tris(o) < 120:
            continue
        for cu in cutters:
            m = o.modifiers.new("cut", "BOOLEAN")
            m.operation = "DIFFERENCE"
            m.object = cu
            m.solver = "EXACT" if "EXACT" in [i.identifier for i in m.bl_rna.properties["solver"].enum_items] else m.solver
        tool._bake(o)
    for cu in cutters:
        bpy.data.objects.remove(cu)
    # 落ちたかけら（体の色、地面の上）
    extra = []
    mat = main.data.materials[0]
    hexc = mat.get("nendo_color", "c9895f")
    for k in range(cr.get("n_bits", 3)):
        a = rnd() * math.tau
        ex = (hi.x - lo.x) * 0.5 + chip * (0.6 + rnd())
        ey = (hi.y - lo.y) * 0.5 + chip * (0.6 + rnd())
        p = Vector(((lo.x + hi.x) * 0.5 + math.cos(a) * ex, (lo.y + hi.y) * 0.5 + math.sin(a) * ey, lo.z))
        s = chip * (0.5 + rnd() * 0.5)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * s * 1.2, v.co.y * s, max(v.co.z, -0.3) * s * 0.6)) + p + Vector((0, 0, s * 0.18))
        for f in bm.faces:
            f.smooth = True
        extra.append(tool.mesh(hexc, bm))
    for o in extra:
        tool._bake(o)
    tool.meshes = []
    return extra


# ─────────────────────────── 道具 ───────────────────────────
# 色（すべて粘土）
BALL = "d9824f"
HAMMER_HEAD, HAMMER_HANDLE = "c98a5a", "6a4428"
LADDER = "c9a06a"
BOARD = "b98a5e"
SHIELD, SHIELD_BOSS = "8a96a8", "5f6b7a"
UMB_CLOTH, UMB_STICK, UMB_TIE = "d96a5a", "8a5a3a", "efe4cc"
SPRING, SPRING_PAD = "d9a23a", "b5532f"
BOOM, BOOM_BAND = "e0b050", "d96a3a"
DOLL, DOLL_STAKE, DOLL_SCARF, DOLL_MOUND = "d9a27a", "8a5a3a", "d9533a", "7a6a5e"


def tool_ball(s, form="held", crumble=None):
    """ボール：直径 0.30／0.40／0.50m。小はつるんと丸く、てっぺんに丸めたときのちょんとした出っぱり。
    大はずっしり重く、下がつぶれ、こぶと深い指の跡。握る位置＝まん中。"""
    D = (0.30, 0.40, 0.50)[s]
    t = Tool(f"Tool_Ball_{SIZES[s]}", target=(650, 750, 850)[s], res=(0.008, 0.01, 0.012)[s], seed=11 + s)
    c = t.clay(BALL, bump=0.6, lumpy=0.003 + 0.002 * s)
    r = D * 0.5
    z = r
    if s == 0:
        egg(c, (0, 0, z), (r, r * 0.97, r * 0.95))
        ball(c, (0.01, 0, z + r * 0.92), r * 0.22)                          # 丸めたときのちょんとした出っぱり
        ball(c, (-r * 0.35, -r * 0.95, z + r * 0.1), r * 0.12, neg=True)    # 小さな指の跡
    elif s == 1:
        egg(c, (0, 0, z), (r, r * 0.96, r * 0.92))
        ball(c, (r * 0.3, -r * 0.98, z + r * 0.2), r * 0.24, neg=True)      # 親指の跡
        ball(c, (-r * 0.6, -r * 0.5, z + r * 0.55), r * 0.18, neg=True)
        egg(c, (-r * 0.2, r * 0.3, z + r * 0.7), (r * 0.35, r * 0.3, r * 0.25))  # 押しつけたこぶ
    else:
        egg(c, (0, 0, z * 0.92), (r * 1.04, r, r * 0.86))                   # 重みで下がつぶれる
        egg(c, (0, 0, r * 0.25), (r * 0.95, r * 0.9, r * 0.3))
        for (a, h, k) in ((0.4, 0.5, 0.42), (2.3, 0.35, 0.38), (4.1, 0.65, 0.34)):
            egg(c, (math.cos(a) * r * 0.55, math.sin(a) * r * 0.55, z + r * h * 0.6), (r * k, r * k, r * k * 0.85))
        ball(c, (r * 0.25, -r * 1.0, z + r * 0.1), r * 0.3, neg=True)       # 深い指の跡
        ball(c, (-r * 0.45, -r * 0.85, z + r * 0.45), r * 0.24, neg=True)
        ball(c, (r * 0.1, -r * 0.4, z + r * 1.0), r * 0.26, neg=True)
    grip = (0, 0, z)
    return t.finish(grip, crumble)


def tool_hammer(s, form="held", crumble=None):
    """ハンマー：長さ 0.62／0.82／1.05m。小は細い柄に、まるい樽のような小さな頭（おもちゃの木づち）。
    大は太い柄に、こぶこぶの大きなかたまりの頭、たたく面は平たくつぶれている。握る位置＝柄の下から 2 割。"""
    L = (0.62, 0.82, 1.05)[s]
    t = Tool(f"Tool_Hammer_{SIZES[s]}", target=(700, 800, 900)[s], res=(0.009, 0.011, 0.014)[s], seed=21 + s)
    rnd = t.rnd
    head = t.clay(HAMMER_HEAD, bump=0.6, lumpy=0.004)
    stick = t.clay(HAMMER_HANDLE, bump=0.4, lumpy=0.002)
    hr = (0.022, 0.03, 0.045)[s]
    hz = L - (0.08, 0.11, 0.16)[s]
    rod(stick, rnd, (0, 0, 0.02), (0.006, 0, hz), hr, wob=0.35, taper=(1.15, 0.9), ends=1.25)   # 柄（下はにぎりの玉）
    if s == 0:
        hl, hh = 0.2, 0.075
        egg(head, (0, 0, hz), (hl * 0.5, hh, hh))
        for x in (-1, 1):
            egg(head, (x * hl * 0.42, 0, hz), (hh * 0.3, hh * 1.05, hh * 1.05))   # たたく面の少しふくらんだ縁
    elif s == 1:
        hl, hh = 0.32, 0.1
        egg(head, (0, 0, hz), (hl * 0.5, hh * 0.95, hh))
        for x in (-1, 1):
            egg(head, (x * hl * 0.44, 0, hz), (hh * 0.25, hh * 1.1, hh * 1.1))
        egg(head, (0.04, -0.02, hz + hh * 0.7), (hh * 0.6, hh * 0.5, hh * 0.35))
    else:
        hl, hh = 0.46, 0.16
        egg(head, (0, 0, hz), (hl * 0.5, hh * 0.95, hh * 1.05))
        for (x, y, z, k) in ((-0.12, -0.06, 0.1, 0.11), (0.1, 0.07, 0.12, 0.1), (0.02, -0.1, -0.08, 0.09), (-0.05, 0.1, -0.1, 0.09)):
            egg(head, (x, y, hz + z), (k, k * 0.9, k * 0.85))                     # 押しつけたこぶ
        for x in (-1, 1):
            egg(head, (x * hl * 0.47, 0, hz), (0.04, hh * 1.05, hh * 1.1))          # 平たくつぶれた、たたく面
        ball(head, (0.05, -hh * 1.0, hz + 0.03), 0.05, neg=True)                  # 指の跡
        ball(head, (-0.1, -hh * 0.95, hz - 0.05), 0.04, neg=True)
    egg(head, (0, 0, hz - hh * 0.85), (hr * 2.2, hr * 2.2, hr * 1.8))             # 柄と頭のつなぎ目（押しつけて太る）
    grip = (0, 0, L * 0.2)
    return t.finish(grip, crumble)


def tool_ladder(s, form="placed", crumble=None):
    """はしご：長さ 2／3／4m。小は細くてくねくね、段も少ないちゃちな形。大は太い柱と太い段、足もとにどっしりした粘土の足。
    置いた形（立てた向き、前は −Y）。原点＝底面のまん中。"""
    L = (2.0, 3.0, 4.0)[s]
    W = (0.42, 0.56, 0.72)[s]
    rr, sr = (0.03, 0.045, 0.065)[s], (0.022, 0.032, 0.048)[s]
    gap = (0.36, 0.37, 0.4)[s]
    t = Tool(f"Tool_Ladder_{SIZES[s]}", target=(800, 900, 1000)[s], res=(0.012, 0.016, 0.022)[s], seed=31 + s)
    rnd = t.rnd
    c = t.clay(LADDER, bump=0.5, lumpy=0.004)
    rails = []
    for side in (-1, 1):
        x0, x1 = side * W * 0.5, side * W * 0.44
        rails.append((x0, x1))
        rod(c, rnd, (x0, 0, rr), (x1, 0.0, L - rr), rr, wob=(0.9, 0.6, 0.45)[s], taper=(1.08, 0.95), ends=1.2)
        egg(c, (x0 + side * 0.01, -0.01, rr * 0.7), (rr * 1.7, rr * 1.9, rr * 1.0))   # 足（押しつぶした粘土）
    n = int((L - 0.3) / gap)
    for i in range(n):
        z = 0.25 + (L - 0.45) * (i + 0.5) / n + rnd.pm(0.025)
        f = z / L
        xa = rails[0][0] + (rails[0][1] - rails[0][0]) * f
        xb = rails[1][0] + (rails[1][1] - rails[1][0]) * f
        tilt = rnd.pm((0.03, 0.02, 0.015)[s])
        rod(c, rnd, (xa, -0.005, z - tilt), (xb, -0.005, z + tilt), sr, wob=0.4, taper=(1.0, 1.0))
        for (x, zz) in ((xa, z - tilt), (xb, z + tilt)):
            ball(c, (x, -0.005, zz), sr * 1.55)                                    # 段のつなぎ目（押しつけて太る）
    return t.finish(None, crumble)


def tool_board(s, form="placed", crumble=None):
    """板：長さ 2／3／4m（Y の向き）。小はうすく、両はしが少し反った、クッキーのような板。
    大はぶ厚く、両側の縁を丸めて巻き、手のひらで押した跡。置いた形（地面に寝かせる）。原点＝底面のまん中。"""
    L = (2.0, 3.0, 4.0)[s]
    W = (0.55, 0.75, 0.95)[s]
    T = (0.06, 0.09, 0.14)[s]
    t = Tool(f"Tool_Board_{SIZES[s]}", target=(650, 800, 950)[s], res=(0.014, 0.018, 0.024)[s], seed=41 + s)
    rnd = t.rnd
    c = t.clay(BOARD, bump=0.6, lumpy=0.005)
    n = int(L / (W * 0.45)) + 1
    for i in range(n + 1):
        y = -L * 0.5 + W * 0.25 + (L - W * 0.5) * i / n
        f = 2 * y / L
        curl = (0.08, 0.03, 0.0)[s] * f ** 4                     # 小ははしが反る
        egg(c, (rnd.pm(0.015), y, T * 0.5 + curl), (W * 0.5 * (1 + rnd.pm(0.04)), W * 0.32, T * 0.5 * (1 + rnd.pm(0.15))))
    if s >= 1:
        for side in (-1, 1):
            rod(c, rnd, (side * W * 0.46, -L * 0.5 + T, T * 0.55), (side * W * 0.46, L * 0.5 - T, T * 0.55),
                T * (0.55 if s == 1 else 0.62), wob=0.5)              # 丸めて巻いた縁
    for k in range((1, 3, 5)[s]):
        y = -L * 0.4 + L * 0.8 * (k + 0.5) / (1, 3, 5)[s] + rnd.pm(0.1)
        ball(c, (rnd.pm(W * 0.2), y, T * 1.05), W * (0.1, 0.13, 0.15)[s], neg=True)   # 手のひらで押した跡
    return t.finish(None, crumble)


def tool_shield(s, form="held", crumble=None):
    """盾：直径 0.50／0.70／0.95m。小はなべのふたのような丸に、まん中のつまみ。中は太い縁とまん中のこぶ。
    大は縦長で、ぶ厚い縁と、こぶのまわりに親指で押した跡の輪。後ろに持ち手。前は −Y。握る位置＝持ち手。"""
    D = (0.5, 0.7, 0.95)[s]
    rx, rz = D * 0.5, D * 0.5 * (1.0, 1.0, 1.18)[s]
    th = (0.035, 0.05, 0.07)[s]
    t = Tool(f"Tool_Shield_{SIZES[s]}", target=(650, 800, 950)[s], res=(0.01, 0.013, 0.017)[s], seed=51 + s)
    rnd = t.rnd
    body = t.clay(SHIELD, bump=0.6, lumpy=0.004)
    boss = t.clay(SHIELD_BOSS, bump=0.5, lumpy=0.003)
    zc = rz + 0.02
    egg(body, (0, 0, zc), (rx * 0.97, th, rz * 0.97))
    egg(body, (0, -th * 0.5, zc), (rx * 0.75, th * 1.1, rz * 0.75))                # 前へ少しふくらむ
    rim = th * (1.15, 1.35, 1.5)[s]
    n = int(math.tau * max(rx, rz) / (rim * 1.1))
    for i in range(n):
        a = i / n * math.tau
        p = (math.cos(a) * rx * 0.93, 0, zc + math.sin(a) * rz * 0.93)
        k = 1 + rnd.pm(0.05)
        egg(body, p, (rim * 1.25 * k, rim * 1.05, rim * 1.25 * k))              # 縁（押してまるめた、少しむら）
    if s == 0:
        ball(boss, (0, -th * 1.6, zc), rx * 0.18)                                   # つまみ
        egg(boss, (0, -th * 1.3, zc), (rx * 0.26, th * 0.5, rx * 0.26))
    elif s == 1:
        egg(boss, (0, -th * 1.5, zc), (rx * 0.3, rx * 0.2, rx * 0.3))
    else:
        egg(boss, (0, -th * 1.6, zc), (rx * 0.28, rx * 0.2, rx * 0.28))
        for q in range(6):
            a = q / 6 * math.tau + 0.4
            ball(body, (math.cos(a) * rx * 0.55, -th * 1.6, zc + math.sin(a) * rz * 0.55), rx * 0.1, neg=True)   # 親指で押した跡の輪
    # 後ろの持ち手（U の形）
    hz = zc
    hw = (0.07, 0.09, 0.11)[s]
    hrr = (0.018, 0.022, 0.03)[s]
    pts = [(-hw, th * 0.6, hz), (-hw, th + 0.06, hz), (hw, th + 0.06, hz), (hw, th * 0.6, hz)]
    for a, b in zip(pts[:-1], pts[1:]):
        rod(boss, rnd, a, b, hrr, wob=0.2)
    for p in (pts[1], pts[2]):
        ball(boss, p, hrr * 1.3)
    for p in (pts[0], pts[3]):
        ball(boss, p, hrr * 1.9)                                                    # 板とのつなぎ目
    grip = (0, th + 0.06, hz)
    return t.finish(grip, crumble)


def _canopy(R0, H, ribs, rnd, wave):
    """かさの布：ふちが骨の間で少し上がる、なみなみのドーム（片面。あとで厚みをつける）。"""
    bm = bmesh.new()
    nt, nr = ribs * 5, 7
    top = bm.verts.new((0, 0, 0))
    rings = []
    for i in range(1, nr + 1):
        rho = i / nr
        ring = []
        for j in range(nt):
            th = j / nt * math.tau
            sc = math.sin(th * ribs / 2) ** 2                    # 骨の間で 1
            r = R0 * math.sin(rho * math.pi * 0.5) ** 0.85 * (1 - 0.05 * sc * rho)
            z = -H * rho ** 1.8 - H * 0.12 * rho ** 8 + wave * R0 * sc * rho ** 3 + rnd.pm(0.004)
            ring.append(bm.verts.new((r * math.cos(th), r * math.sin(th), z)))
        rings.append(ring)
    for j in range(nt):
        bm.faces.new((top, rings[0][j], rings[0][(j + 1) % nt]))
    for i in range(nr - 1):
        for j in range(nt):
            a, b = rings[i][j], rings[i][(j + 1) % nt]
            c, d = rings[i + 1][(j + 1) % nt], rings[i + 1][j]
            bm.faces.new((a, d, c, b))
    for f in bm.faces:
        f.smooth = True
    return bm


def tool_umbrella(s, form="held", crumble=None):
    """かさ：長さ 0.70／0.90／1.15m。閉じた形（持つ）と開いた形（使う、布の直径 1.0／1.3／1.7m）。
    小はずんぐりした、きのこのような丸いかさ。大は骨 8 本の大きな布で、ふちが重く波打つ。握る位置＝持ち手の曲がりの上。"""
    L = (0.7, 0.9, 1.15)[s]
    open_ = form == "open"
    name = f"Tool_Umbrella_{SIZES[s]}_{'Open' if open_ else 'Closed'}"
    t = Tool(name, target=(750, 850, 950)[s], res=(0.008, 0.01, 0.013)[s], seed=61 + s + (7 if open_ else 0))
    rnd = t.rnd
    stick = t.clay(UMB_STICK, bump=0.4, lumpy=0.002)
    cloth = t.clay(UMB_CLOTH, bump=0.5, lumpy=0.003)
    sr = (0.016, 0.02, 0.026)[s]
    rc = (0.055, 0.065, 0.08)[s]
    # 持ち手の J（下で曲がる）
    base = 0.02 + rc * 2 + sr
    pts = []
    for k in range(7):
        a = math.pi + math.pi * k / 6
        pts.append(Vector((rc + rc * math.cos(a), 0, base - rc + rc * math.sin(a) + rc)))
    pts = [Vector((0, 0, base + 0.05))] + list(reversed(pts[:1])) + pts[1:]
    for a, b in zip(pts[:-1], pts[1:]):
        rod(stick, rnd, a, b, sr * 1.25, wob=0.1)
    ball(stick, pts[-1], sr * 1.4)
    top = L
    rod(stick, rnd, (0, 0, base + 0.04), (0, 0, top - 0.02), sr, wob=0.25)
    if not open_:
        # 閉じた布：細長いつぼみ。ひだを数本と、まん中の帯
        z0, z1 = L * 0.33, L * 0.95
        Rf = (0.07, 0.075, 0.085)[s] * (1.25 if s == 0 else 1.0)
        n = 7
        for i in range(n):
            f = (i + 0.5) / n
            r = Rf * math.sin(math.pi * (0.15 + 0.85 * f) ** 0.8) * (1 - 0.6 * f ** 2)
            egg(cloth, (0, 0, z0 + (z1 - z0) * f), (r + sr, r + sr, (z1 - z0) / n * 0.9))
        for k in range(5):
            a = k / 5 * math.tau + 0.3
            rod(cloth, rnd, (math.cos(a) * Rf * 0.5, math.sin(a) * Rf * 0.5, z0 + 0.06),
                (math.cos(a + 0.4) * Rf * 0.35, math.sin(a + 0.4) * Rf * 0.35, z1 - 0.12), Rf * 0.35, wob=0.4)
        tie = t.clay(UMB_TIE, bump=0.3, lumpy=0.002)
        egg(tie, (0, 0, z0 + (z1 - z0) * 0.48), (Rf * 1.12, Rf * 1.12, 0.022))
        ball(stick, (0, 0, top + 0.01), sr * 1.6)                                # 先の玉
    else:
        R0 = (0.5, 0.65, 0.85)[s]
        H = R0 * (0.62, 0.48, 0.42)[s]                                           # 小は丸いきのこ、大は平たく広い
        bm = _canopy(R0, H, 8, rnd, (0.05, 0.06, 0.08)[s])
        for v in bm.verts:
            v.co.z += top
        t.mesh(UMB_CLOTH, bm, solidify=(0.025, 0.03, 0.04)[s], lumpy=0.004)
        ball(cloth, (0, 0, top + 0.012), (0.04, 0.045, 0.055)[s])                 # てっぺんのつまみ（布を押さえる）
        ball(stick, (0, 0, top - H * 0.55), sr * 2.0)                            # 骨の集まる所
        for k in range(8):
            a = k / 8 * math.tau
            p1 = Vector((math.cos(a) * R0 * 0.55, math.sin(a) * R0 * 0.55, top - H * 0.32 - 0.03))
            rod(stick, rnd, (0, 0, top - H * 0.55), p1, sr * 0.55, wob=0.1)      # 受け骨
    grip = (0, 0, base + 0.03)
    return t.finish(grip, crumble)


def tool_spring(s, form="placed", crumble=None):
    """ばね：置いた形 高さ 0.45／0.60／0.80m、台の直径 0.35／0.45／0.60m。持つ形はぎゅっと縮めた形。
    小は 2 巻き半のばねに、ボタンのような丸い台（かわいい）。大は 3 巻き半の太い線と、こぶの付いたぶ厚い土台。
    原点：置いた形は底面のまん中、持つ形はまん中。"""
    H = (0.45, 0.6, 0.8)[s]
    Rr = (0.15, 0.2, 0.27)[s]
    wr = (0.026, 0.032, 0.042)[s]
    turns = (2.5, 3.0, 3.0)[s]
    held = form == "held"
    if held:
        H *= 0.72
    name = f"Tool_Spring_{SIZES[s]}_{'Held' if held else 'Placed'}"
    t = Tool(name, target=(750, 850, 950)[s], res=(0.01, 0.012, 0.015)[s], seed=71 + s)
    rnd = t.rnd
    coil = t.clay(SPRING, bump=0.5, lumpy=0.003)
    pad = t.clay(SPRING_PAD, bump=0.6, lumpy=0.004)
    pt = (0.045, 0.055, 0.075)[s]
    z0, z1 = pt + wr * 0.6, H - pt - wr * 0.6
    n = int(turns * 12)
    pts = []
    for i in range(n + 1):
        f = i / n
        a = f * turns * math.tau
        r = Rr * (1 + 0.04 * math.sin(f * 7 + 1))
        pts.append(Vector((math.cos(a) * r, math.sin(a) * r, z0 + (z1 - z0) * f)))
    for i in range(n):
        coil.capsule(tuple(pts[i]), tuple(pts[i + 1]), wr * (1 + 0.06 * math.sin(i * 0.9)) / MB / ROD)
    for p in (pts[0], pts[-1]):
        ball(coil, p, wr * 1.5)                                                 # 台とのつなぎ目
    # 土台（下）と、乗る台（上）
    egg(pad, (0, 0, pt * 0.5), (Rr * 1.12, Rr * 1.12, pt * 0.5))
    if s == 0:
        egg(pad, (0, 0, H - pt * 0.6), (Rr * 1.15, Rr * 1.15, pt * 0.65))      # ボタンのような丸い台
        ball(pad, (0, 0, H + pt * 0.05), Rr * 0.35)
    else:
        egg(pad, (0, 0, H - pt * 0.5), (Rr * 1.1, Rr * 1.1, pt * 0.55))
        ball(pad, (0, -Rr * 0.2, H + pt * 0.1), Rr * 0.3, neg=True)            # 足の跡のくぼみ
        if s == 2:
            for k in range(6):
                a = k / 6 * math.tau + 0.2
                egg(pad, (math.cos(a) * Rr * 1.05, math.sin(a) * Rr * 1.05, pt * 0.45), (pt * 0.7, pt * 0.7, pt * 0.55))  # どっしりした土台のこぶ
    grip = (0, 0, H * 0.5) if held else None
    return t.finish(grip, crumble)


def tool_boomerang(s, form="held", crumble=None):
    """ブーメラン：はしからはしまで 0.45／0.60／0.80m、くの字（110°）。小はずんぐり短い腕に、まるい先。
    大は長くうねる腕に、少しねじれと、ふくらんだ先。まん中に押しつけた帯。立てて置く（前は −Y）。握る位置＝曲がり角。"""
    A = (0.25, 0.33, 0.45)[s]
    w = (0.055, 0.06, 0.085)[s]
    th = (0.03, 0.03, 0.042)[s]
    t = Tool(f"Tool_Boomerang_{SIZES[s]}", target=(650, 750, 850)[s], res=(0.007, 0.009, 0.012)[s], seed=81 + s)
    rnd = t.rnd
    c = t.clay(BOOM, bump=0.5, lumpy=0.003)
    band = t.clay(BOOM_BAND, bump=0.4, lumpy=0.002)
    half = math.radians(55)
    elbow = Vector((0, 0, 0))
    for side in (-1, 1):
        n = 6
        prev = elbow
        for i in range(1, n + 1):
            f = i / n
            bend = 0.12 * math.sin(math.pi * f)                                 # 腕は少し弓なり
            a = -math.pi / 2 + side * (half + bend * side * 0.3)
            p = Vector((math.sin(side * half) * A * f, 0, -math.cos(half) * A * f + bend * A * 0.25))
            ww = w * (1 - 0.25 * f + (0.35 if s == 2 and f > 0.85 else 0) + (0.2 if s == 0 and f > 0.8 else 0))
            twist = (0, 0.15, 0.3)[s] * f * side
            mid = (prev + p) * 0.5
            d = p - prev
            ang = math.degrees(math.atan2(d.z, d.x))
            egg(c, mid, (d.length * 0.62 + ww * 0.4, th * (1 + twist), ww), rot=(0, -ang, 0))
            prev = p
        ball(c, prev, w * (0.62, 0.55, 0.7)[s])                                  # 先（まるい）
    egg(c, (0, 0, 0.0), (w * 1.0, th * 1.15, w * 1.0))                          # 曲がり角は少し太く
    egg(band, (0, 0, -w * 0.1), (w * 0.55, th * 1.9, w * 1.15))                # 押しつけた帯
    grip = (0, 0, 0)
    return t.finish(grip, crumble)


def tool_decoy(s, form="placed", crumble=None):
    """おとり人形：高さ 0.70／0.95／1.25m（置いた形）。主人公に似せた粘土の人形が杭に刺さり、両手を上げて「こっちだよ」。
    首に目立つ赤いスカーフ。小は頭の大きな、ちびの人形。大はがっしりした体で、腕を大きく広げる。
    置いた形は土の山に刺す（原点＝底面のまん中）。持つ形は杭だけで、とがった先（握る位置＝杭のまん中）。"""
    Hd = (0.7, 0.95, 1.25)[s]
    k = Hd / 1.1
    held = form == "held"
    name = f"Tool_Decoy_{SIZES[s]}_{'Held' if held else 'Placed'}"
    t = Tool(name, target=(800, 900, 1000)[s], res=(0.01, 0.012, 0.016)[s], seed=91 + s)
    rnd = t.rnd
    body = t.clay(DOLL, bump=0.5, lumpy=0.004)
    stake = t.clay(DOLL_STAKE, bump=0.4, lumpy=0.002)
    scarf = t.clay(DOLL_SCARF, bump=0.4, lumpy=0.002)
    sk = 0.42 * k                     # 杭の長さ（地面から体まで）
    zb = sk + 0.17 * k               # 体のまん中
    head_r = (0.15, 0.13, 0.15)[s] * (k if s != 0 else 1.0)
    bw = (0.15, 0.17, 0.24)[s] * (1 if s != 2 else 0.9)
    egg(body, (0, 0, zb), (bw, bw * 0.85, 0.18 * k))
    egg(body, (0, 0, zb - 0.1 * k), (bw * 1.08, bw * 0.92, 0.1 * k))           # 下はぽってり
    zh = zb + 0.18 * k + head_r * 0.8
    ball(body, (0.0, -0.005, zh), head_r)
    ball(body, (0, 0, zb + 0.16 * k), head_r * 0.6)                           # 首（頭と体をつなぐ）
    arm = (0.04, 0.045, 0.065)[s] * (1 if s != 0 else 1.0)
    spread = (0.55, 0.7, 0.95)[s]
    for side in (-1, 1):
        sh = Vector((side * bw * 0.85, 0, zb + 0.1 * k))
        hand = sh + Vector((side * math.cos(spread) * 0.26 * k, -0.02, math.sin(spread) * 0.3 * k))
        ball(body, sh, arm * 1.5)                                              # 肩
        rod(body, rnd, sh, hand, arm, wob=0.4)
        ball(body, hand, arm * 1.45)                                           # 手
    t.eyes((0, -head_r, zh + head_r * 0.08), head_r * 0.38, head_r * 0.2)
    # スカーフ（首に巻き、はしが風になびく）
    egg(scarf, (0, 0, zb + 0.17 * k), (bw * 1.0, bw * 0.9, 0.055 * k))
    rod(scarf, rnd, (bw * 0.45, -bw * 0.75, zb + 0.15 * k), (bw * 1.25, -bw * 0.85, zb - 0.06 * k), 0.04 * k, wob=0.6, taper=(1.1, 0.75))
    # 杭
    sr = (0.022, 0.026, 0.036)[s]
    bottom = 0.0 if not held else -0.0
    rod(stake, rnd, (0, 0, bottom + (0.0 if held else 0.05)), (0, 0, zb), sr, wob=0.25, taper=(0.55 if held else 1.0, 1.0))
    ball(stake, (0, 0, zb - 0.12 * k), sr * 1.6)                                # 体とのつなぎ目
    if not held:
        mound = t.clay(DOLL_MOUND, bump=0.7, lumpy=0.006)
        mr = (0.18, 0.22, 0.3)[s]
        egg(mound, (0, 0, 0.02), (mr, mr * 0.9, 0.06 * k))
        for q in range(4):
            a = q / 4 * math.tau + 0.5
            egg(mound, (math.cos(a) * mr * 0.7, math.sin(a) * mr * 0.7, 0.015), (mr * 0.35, mr * 0.3, 0.035 * k))
        grip = None
    else:
        grip = (0, 0, sk * 0.45)
    return t.finish(grip, crumble)


# 道具ごとの作る形：(作る関数, 英語名, 日本語名, 並べる形の一覧, 崩れかけのもとの形, 崩れかけの決まり)
TOOLS = {
    "Ball": (tool_ball, "ボール", ["held"], "held",
             dict(sag=0.25, bulge=0.25, lean=0.0, droop=0.05, chip=0.06, crack=0.08, n_chip=2, n_crack=2, n_bits=3, seed=3)),
    "Hammer": (tool_hammer, "ハンマー", ["held"], "held",
               dict(sag=0.12, bulge=0.15, lean=0.16, chip=0.06, crack=0.08, n_chip=3, n_crack=2, n_bits=3, seed=4)),
    "Ladder": (tool_ladder, "はしご", ["placed"], "placed",
               dict(sag=0.08, bulge=0.2, lean=0.12, chip=0.06, crack=0.1, n_chip=4, n_crack=3, n_bits=4, seed=5)),
    "Board": (tool_board, "板", ["placed"], "placed",
              dict(sag=0.3, bulge=0.05, lean=0.0, droop=0.07, chip=0.09, crack=0.16, n_chip=3, n_crack=3, n_bits=4, seed=6)),
    "Shield": (tool_shield, "盾", ["held"], "held",
               dict(sag=0.14, bulge=0.12, lean=0.08, chip=0.07, crack=0.14, n_chip=3, n_crack=3, n_bits=3, seed=7)),
    "Umbrella": (tool_umbrella, "かさ", ["held", "open"], "open",
                 dict(sag=0.18, bulge=0.1, lean=0.12, droop=0.12, chip=0.07, crack=0.12, n_chip=3, n_crack=2, n_bits=3, seed=8)),
    "Spring": (tool_spring, "ばね", ["held", "placed"], "placed",
               dict(sag=0.3, bulge=0.15, lean=0.1, chip=0.06, crack=0.1, n_chip=3, n_crack=2, n_bits=3, seed=9)),
    "Boomerang": (tool_boomerang, "ブーメラン", ["held"], "held",
                  dict(sag=0.15, bulge=0.1, lean=0.15, droop=0.06, chip=0.04, crack=0.06, n_chip=2, n_crack=2, n_bits=2, seed=10)),
    "Decoy": (tool_decoy, "おとり人形", ["held", "placed"], "placed",
              dict(sag=0.2, bulge=0.18, lean=0.14, chip=0.06, crack=0.1, n_chip=3, n_crack=2, n_bits=3, seed=11)),
}

FORM_JA = {"held": "持つ", "placed": "置いた", "open": "開いた"}


def export_assets():
    """Unity へ書き出す名前と、作る関数（tools/blender/export_assets.py から使う）。
    名前：Tool_<英語名>_<S|M|L>[_形]、崩れかけは Tool_<英語名>_Crumbled。"""
    out = {}
    for eng, (fn, ja, forms, cform, cr) in TOOLS.items():
        for form in forms:
            tag = ""
            if len(forms) > 1:
                tag = "_" + ("Closed" if (eng == "Umbrella" and form == "held") else form.capitalize())
            for s in range(3):
                out[f"Tool_{eng}_{SIZES[s]}{tag}"] = (lambda fn=fn, s=s, form=form: fn(s, form))
        out[f"Tool_{eng}_Crumbled"] = (lambda fn=fn, cform=cform, cr=cr: fn(1, cform, crumble=cr))
    return out


def build_tool(eng):
    """道具 1 種の全部の形を作って、コレクション Asset_Tool_<英語名> に入れる。並べる順：小・中・大（形ごと）→ 崩れかけ。"""
    fn, ja, forms, cform, cr = TOOLS[eng]
    col = bpy.data.collections.new(f"Asset_Tool_{eng}")
    bpy.context.scene.collection.children.link(col)
    lc = bpy.context.view_layer.layer_collection.children[col.name]
    bpy.context.view_layer.active_layer_collection = lc
    items = []
    for form in forms:
        for s in range(3):
            root, parts = fn(s, form)
            label = f"{'小中大'[s]}" + (f"・{FORM_JA[form]}" if len(forms) > 1 else "")
            items.append((root, parts, label))
    root, parts = fn(1, cform, crumble=cr)
    old = root.name
    root.name = f"Tool_{eng}_Crumbled"
    for o in parts:
        o.name = o.name.replace(old, root.name)
    items.append((root, parts, "崩れかけ"))
    return col, items


def info(root, parts):
    lo, hi = bounds(parts)
    size = hi - lo
    return dict(name=root.name, tris=sum(tris(o) for o in parts),
                size=[round(size.x, 2), round(size.y, 2), round(size.z, 2)],
                origin_from_bottom=round(root.location.z - lo.z, 3))


# ─────────────────────── 並べて撮る ───────────────────────

def _ref_box():
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * 0.7, v.co.y * 0.7, v.co.z * 1.2 + 0.6))
    me = bpy.data.meshes.new("Hero_Ref_1.2m")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("Hero_Ref_1.2m", me)
    o.data.materials.append(_flat("#9aa3ad", 0.7))
    return o


_FLAT = {}


def _flat(hexc, rough=0.6):
    if hexc not in _FLAT:
        m = bpy.data.materials.new("ref" + hexc)
        m.use_nodes = True
        b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        b.inputs["Base Color"].default_value = C.hex_rgba(hexc)
        b.inputs["Roughness"].default_value = rough
        _FLAT[hexc] = m
    return _FLAT[hexc]


def layout(items, box, yaw):
    """道具を X に並べて、地面（z=0）の上に置く。yaw：撮るために回す角度（度）。"""
    rot = Matrix.Rotation(math.radians(yaw), 4, "Z")
    entries = [(box, [box], "主人公 1.2m")] + [(r, p, lab) for (r, p, lab) in items]
    x = 0.0
    spots = []
    for (root, parts, lab) in entries:
        root.rotation_euler = (0, 0, math.radians(yaw))
        root.location = (0, 0, 0)
        bpy.context.view_layer.update()
        lo, hi = bounds(parts)
        w = hi.x - lo.x
        gap = max(0.25, 0.12 * max(w, hi.z - lo.z))
        x += gap
        root.location = (x - lo.x, -(lo.y + hi.y) * 0.5, -lo.z)
        spots.append((root, parts, lab))
        x += w
    bpy.context.view_layer.update()
    return spots, x + 0.25


def shoot(eng, items, out, tag, yaw, elev, ortho):
    box = bpy.data.objects.get("Hero_Ref_1.2m")
    spots, width = layout(items, box, yaw)
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for (_, parts, _) in spots:
        a, b = bounds(parts)
        lo = Vector(map(min, lo, a))
        hi = Vector(map(max, hi, b))
    ctr = (lo + hi) * 0.5
    W, H = hi.x - lo.x, hi.z - lo.z
    scn = bpy.context.scene
    aspect = scn.render.resolution_x / scn.render.resolution_y
    cam = bpy.data.objects.get("Cam")
    d = Vector((0, -math.cos(math.radians(elev)), math.sin(math.radians(elev))))
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = max(W * 1.12, H * 1.3 * aspect)
        cam.location = ctr + d * 30
    else:
        cam.data.type = "PERSP"
        cam.data.lens = 70
        hf = 2 * math.atan(18 / 70)
        vf = 2 * math.atan(18 / 70 / aspect)
        dist = max(W * 0.56 / math.tan(hf / 2), H * 0.7 / math.tan(vf / 2)) + (hi.y - lo.y)
        cam.location = ctr + d * dist
    C.look_at(cam, ctr)
    bpy.context.view_layer.update()
    path = os.path.join(out, f"{eng}_{tag}.png")
    C.render_to(path)
    labels = []
    for (root, parts, lab) in spots:
        a, b = bounds(parts)
        p = world_to_camera_view(scn, cam, Vector(((a.x + b.x) * 0.5, (a.y + b.y) * 0.5, a.z)))
        labels.append((lab, p.x, 1 - p.y))
    return path, labels


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out = args[0]
    blend = args[1] if len(args) > 1 and args[1].endswith(".blend") else None
    names = [a for a in args[1:] if not a.endswith(".blend")] or list(TOOLS)
    os.makedirs(out, exist_ok=True)
    C.reset_scene()
    scn = bpy.context.scene
    C.setup_render(scn, 1800, 760, samples=32)
    C.soft_world("#dde3ea", 0.55)
    C.sun("Sun", (52, 0, 28), 3.0, angle=4)
    ref = bpy.data.collections.new("比較用（主人公の箱・地面）")
    scn.collection.children.link(ref)
    box = _ref_box()
    ref.objects.link(box)
    bpy.ops.mesh.primitive_plane_add(size=200)
    g = bpy.context.active_object
    g.name = "Ground"
    for c in g.users_collection:
        c.objects.unlink(g)
    ref.objects.link(g)
    g.data.materials.append(_flat("#c9c4bc", 0.9))
    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    ref.objects.link(cam)
    scn.camera = cam
    report = {}
    built = []
    for eng in names:
        col, items = build_tool(eng)
        built.append((eng, col, items))
        report[eng] = [dict(info(r, p), label=lab) for (r, p, lab) in items]
        for e in report[eng]:
            print(f"TOOL {e['name']} tris={e['tris']} size={e['size']}")
    # 質感の名前を「clay__色」に
    for m in bpy.data.materials:
        if m.get("nendo_kind"):
            m.name = f"{m['nendo_kind']}__{m['nendo_color']}"
    shots = {}
    for i, (eng, col, items) in enumerate(built):
        for (_, c2, _) in built:
            c2.hide_render = c2 is not col
        high = 38 if eng == "Board" else 18
        for tag, yaw, elev, ortho in (("diag", -45, high, False), ("side", -90, 4, True)):
            path, labels = shoot(eng, items, out, tag, yaw, elev, ortho)
            shots[f"{eng}_{tag}"] = dict(path=path, labels=labels)
    # .blend には、道具ごとに奥へ 4m ずつずらして並べて保存（正面向き）
    for i, (eng, col, items) in enumerate(built):
        spots, _ = layout(items, box, 0)
        for (root, parts, lab) in items:
            root.location.y += i * 4.0
        col.hide_render = False
    box.location = (0, 0, 0)
    with open(os.path.join(out, "tools_report.json"), "w") as f:
        json.dump(dict(report=report, shots=shots), f, ensure_ascii=False, indent=1)
    if blend:
        bpy.ops.wm.save_as_mainfile(filepath=blend)


if __name__ == "__main__" and "--" in sys.argv:
    main()
