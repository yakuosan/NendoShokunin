"""キャラクター（敵5、ボス5、村人、親方）の粘土のモデル。共通の決まりは CLAUDE.md。

- 体はメタボール（部品のつなぎ目がとけ合う）→ メッシュ → こねたでこぼこ → 目安の三角形の数まで減らす。
- パーツを分ける：体（clay__色）、目（敵は光る目 clay__ffffff、住人は黒い目）、持ち物・弱点（種類__色）。
  あとで「攻撃前の発光」「ぺたんとつぶれる」を作りやすくするため。
- 骨はまだ入れない。腕と足が重ならない基本のポーズ。原点は足もと（いちばん下）のまん中、前は −Y。

単独で：Blender -b --factory-startup --python tools/blender/cast.py -- <出力フォルダ> [名前 ...]
（キャラごとに 正面・真横・斜め後ろ の3枚と、影の絵を出す。三角形の数を出す）
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import clay_lib as C  # noqa: E402
import env  # noqa: E402
from figures import Clay  # noqa: E402
from world_objects import Kit  # noqa: E402

EYE_GLOW = ("clay", "ffffff")
EYE_DARK = ("clay", "2a2420")


class Char:
    """1体ぶんの部品（粘土のかたまりと、固い部品）を集めて、最後に三角形の数をそろえる。"""

    def __init__(self, name, target, res=0.03):
        self.name = name
        self.target = target
        self.res = res
        self.clays = []          # (Clay, lumpy)
        self.kit = Kit(name)
        self.eye_specs = []

    def clay(self, hexc, bump=0.6, lumpy=0.012):
        c = Clay("#" + hexc, bump=bump)
        c.mb.resolution = self.res
        c.mb.render_resolution = self.res
        self.clays.append((c, lumpy))
        return c

    def eyes(self, center, gap, size, mk=EYE_GLOW, tilt=15, look=(0, -1, 0)):
        """目は、あとで顔の表面に貼りつける（前から体へ線を飛ばして、当たった所）。"""
        self.eye_specs.append((Vector(center), gap, size, mk, tilt))

    def _place_eyes(self, soft):
        for (center, gap, size, mk, tilt) in self.eye_specs:
            for s in (-1, 1):
                p = center + Vector((gap * s, 0, 0))
                best = None
                for o in soft:
                    ok, loc, nor, _ = o.ray_cast(Vector((p.x, p.y - 20, p.z)), Vector((0, 1, 0)))
                    if ok and (best is None or loc.y < best.y):
                        best = loc
                if best is not None:
                    p = Vector((p.x, best.y + size * 0.2, p.z))
                self.kit.sphere(mk, tuple(p), 1.0, (size, size * 0.55, size * 0.7), u=10, v=6, rot=(0, math.radians(s * tilt), 0))

    def finish(self):
        dg = bpy.context.evaluated_depsgraph_get()
        soft = []
        for (c, lumpy) in self.clays:
            o = c.finish(lumpy)
            if len(o.data.vertices) == 0:
                continue
            bpy.context.view_layer.update()
            dg = bpy.context.evaluated_depsgraph_get()
            me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
            o.modifiers.clear()
            o.data = me
            soft.append(o)
        self._place_eyes(soft)
        kroot, hard = self.kit.finish()
        hard_tris = sum(tris(o) for o in hard)
        soft_tris = sum(tris(o) for o in soft)
        budget = max(self.target - hard_tris, 300)
        for o in soft:
            share = budget * tris(o) / max(soft_tris, 1)
            if tris(o) > share:
                m = o.modifiers.new("dec", "DECIMATE")
                m.ratio = share / tris(o)
                bpy.context.view_layer.update()
                dg = bpy.context.evaluated_depsgraph_get()
                me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
                o.modifiers.clear()
                o.data = me
            for p in o.data.polygons:
                p.use_smooth = True
        parts = soft + hard
        # 原点を足もとへ（いちばん下を 0、まん中を x=y=0 に）
        lo, hi = bounds(parts)
        shift = Vector((-(lo.x + hi.x) * 0.5, -(lo.y + hi.y) * 0.5, -lo.z))
        root = bpy.data.objects.new(self.name, None)
        bpy.context.collection.objects.link(root)
        for o in soft:
            o.location += shift
            o.parent = root
        # 固い部品も、体と同じ親の直下に付ける（空の親を重ねると、書き出しで向きがずれるため）
        for o in hard:
            o.parent = None
            o.location += shift
            o.parent = root
        bpy.data.objects.remove(kroot)
        for i, o in enumerate(soft):
            o.name = f"{self.name}_Body" if i == 0 else f"{self.name}_Soft{i}"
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


def drips(c, base, n, spread, length, r=0.05, seed=0):
    """体から垂れるしずく：根もとは太く体にとけ、先は細く、いちばん下に小さなしずくの玉。"""
    for i in range(n):
        a = i / n * math.tau + 0.3 + seed
        p = Vector(base) + Vector((math.cos(a) * spread * 0.8, math.sin(a) * spread * 0.8, 0))
        L = length * (0.6 + 0.4 * ((i * 7 + seed) % 5) / 4)
        rr = r * (0.75 + 0.25 * (i % 2))
        c.ball(p, rr * 1.4)
        c.capsule(p, p + Vector((0, 0, -L)), rr * 0.6)
        c.ball(p + Vector((0, 0, -L)), rr * 0.85)


# ─────────────────────────── 敵 ───────────────────────────

def nigori():
    """にごり兵（1.35m）：とろけた泥の人型。前かがみで、肩からしずくが垂れる。右手に石のこん棒（持ち物）。
    影：人の形＋右手から下がる、先の太いこん棒。"""
    ch = Char("Nigori", 2800)
    b = ch.clay("6f6a78", bump=0.8)
    b.ellip((0, 0, 0.62), (0.38, 0.33, 0.44), r=0.15)
    b.ellip((0, -0.05, 1.12), (0.23, 0.22, 0.22), r=0.13)
    for s in (-1, 1):
        b.capsule((s * 0.24, 0, 0.88), (s * 0.5, -0.06, 0.5), 0.11)       # 腕（体から離す）
        b.capsule((s * 0.14, 0, 0.4), (s * 0.2, 0, 0.06), 0.12)           # 足
        b.ellip((s * 0.21, -0.04, 0.05), (0.13, 0.17, 0.06), r=0.08)
    drips(b, (0, 0, 0.62), 7, 0.3, 0.22, 0.075)
    ch.eyes((0, -0.25, 1.14), 0.075, 0.045)
    k = ch.kit
    club = ("stone", "5d5964")
    k.cyl(club, (0.56, -0.12, 0.3), 0.045, 0.05, 0.55, seg=8, rot=(0.3, 0, 0))
    k.sphere(club, (0.56, -0.2, 0.02 + 0.1), 0.17, (1, 1, 1.25), u=10, v=7)
    return ch.finish()


def dorokko():
    """どろっこ（0.55m）：跳ねる小さな泥のしずく。てっぺんがくるんと巻き、短い足が2つ。
    影：小さな丸＋上のくるん。群れで出る（3〜5体）。"""
    ch = Char("Dorokko", 2200)
    b = ch.clay("7a6a5e", bump=0.8)
    b.ellip((0, 0, 0.24), (0.3, 0.28, 0.24), r=0.14)
    b.ellip((0, 0.02, 0.4), (0.2, 0.19, 0.12), r=0.1)
    b.capsule((0, 0.03, 0.48), (0.04, 0.05, 0.6), 0.06)                   # くるん
    b.capsule((0.04, 0.05, 0.6), (0.13, 0.06, 0.62), 0.045)
    b.capsule((0.13, 0.06, 0.62), (0.15, 0.04, 0.54), 0.035)
    for s in (-1, 1):
        b.ellip((s * 0.11, -0.04, 0.07), (0.09, 0.12, 0.06), r=0.06)       # 短い足（体にとける高さ）
    ch.eyes((0, -0.27, 0.3), 0.075, 0.04)
    return ch.finish()


def katabutsu():
    """かたぶつ（1.75m）：大きく四角い体、短い足、平たい頭。左手に大きな石の盾（持ち物。正面 120° を防ぐ）。
    影：横に広い体＋体の半分を隠す長い四角。"""
    ch = Char("Katabutsu", 3300)
    b = ch.clay("5f5b66", bump=0.8)
    b.ellip((0, 0.05, 0.9), (0.56, 0.46, 0.6), r=0.18)
    b.ellip((0, -0.08, 1.5), (0.27, 0.25, 0.18), r=0.13)
    b.ball((0, -0.04, 1.32), 0.24)                                           # 首（頭と体をつなぐ）
    for s in (-1, 1):
        b.capsule((s * 0.42, 0, 1.18), (s * 0.78, -0.2, 0.78), 0.16)
        b.capsule((s * 0.24, 0, 0.5), (s * 0.3, 0, 0.08), 0.18)
        b.ellip((s * 0.3, -0.06, 0.06), (0.2, 0.24, 0.08), r=0.1)
    drips(b, (0, 0.05, 0.62), 8, 0.45, 0.32, 0.07)
    ch.eyes((0, -0.33, 1.52), 0.09, 0.045, tilt=8)
    k = ch.kit
    sh = ("stone", "8a8680")
    k.box(sh, (-0.86, -0.42, 0.88), (0.12, 0.95, 1.25), rot=(0, 0, math.radians(-30)), bevel=0.05)
    k.box(("stone", "6f685f"), (-0.92, -0.46, 0.88), (0.06, 0.6, 0.85), rot=(0, 0, math.radians(-30)), bevel=0.02)
    return ch.finish()


def doronage():
    """どろなげ（2.1m）：細長い体。右手を高く上げ、泥の玉（持ち物）を持つ。左手は下に。
    影：細い棒＋高い所の玉。"""
    ch = Char("Doronage", 2600)
    b = ch.clay("736d7c", bump=0.8)
    b.capsule((0, 0, 0.35), (0.02, 0.02, 1.3), 0.16)
    b.ellip((0.03, -0.02, 1.5), (0.14, 0.13, 0.17), r=0.11)
    b.capsule((0.12, 0, 1.22), (0.4, 0.05, 1.55), 0.06)
    b.capsule((0.4, 0.05, 1.55), (0.44, 0.04, 1.9), 0.055)
    b.capsule((-0.12, 0, 1.15), (-0.36, -0.08, 0.78), 0.06)
    for s in (-1, 1):
        b.capsule((s * 0.08, 0, 0.45), (s * 0.15, 0, 0.05), 0.09)
        b.ellip((s * 0.15, -0.04, 0.04), (0.08, 0.12, 0.05), r=0.06)
    drips(b, (0, 0, 0.62), 5, 0.13, 0.25, 0.04)
    ch.eyes((0.03, -0.14, 1.53), 0.05, 0.032)
    ch.kit.sphere(("clay", "4f4a55"), (0.44, 0.04, 2.06), 0.16, u=12, v=8)
    return ch.finish()


def irosui():
    """いろすい（幅 1.5m、宙に浮く）：羽のある泥のかたまり、前へ長い吸い管、下へ垂れる尾。
    背中に吸った色をためる、ガラスの玉（弱点）。影：横に広い羽＋前の細い針。"""
    ch = Char("Irosui", 2800)
    b = ch.clay("7a7484", bump=0.8)
    b.ellip((0, 0, 0.9), (0.32, 0.28, 0.27), r=0.14)
    b.capsule((0, 0.02, 0.72), (0.04, 0.06, 0.35), 0.06)
    b.capsule((0.04, 0.06, 0.35), (0.0, 0.08, 0.1), 0.035)
    b.capsule((0, -0.2, 0.88), (0, -0.62, 0.8), 0.055)                     # 吸い管
    for s in (-1, 1):
        b.ellip((s * 0.42, 0.05, 1.0), (0.36, 0.08, 0.16), rot=(0, s * -25, 0), r=0.08)
        b.ellip((s * 0.64, 0.05, 0.93), (0.2, 0.08, 0.14), rot=(0, s * -40, 0), r=0.06)
    ch.eyes((0, -0.25, 0.97), 0.09, 0.04)
    ch.kit.sphere(("gloss", "7ad0a0"), (0, 0.24, 1.08), 0.15, u=12, v=8)
    ch.kit.cyl(("stone", "5d5964"), (0, 0.2, 0.97), 0.08, 0.1, 0.06, seg=10)
    return ch.finish()


# ─────────────────────────── ボス ───────────────────────────

def dekahei():
    """でか兵（4.6m）：大きなにごり兵。太い腕は地面まで届き、こぶしが大きい（地面をたたく）。
    頭のてっぺんに光るこぶ（弱点：はしごで登ってハンマーで3回）。影：肩幅の広い山形＋地面につく長い腕。"""
    ch = Char("Dekahei", 7000, res=0.05)
    b = ch.clay("66616f", bump=0.9)
    b.ellip((0, 0.1, 2.2), (1.3, 1.0, 1.3), r=0.4)
    b.ellip((0, -0.25, 3.55), (0.6, 0.55, 0.5), r=0.3)
    b.ball((0, -0.1, 3.05), 0.6)                                             # 首
    for s in (-1, 1):
        b.ball((s * 0.95, 0, 2.85), 0.55)                                    # 肩
        b.ball((s * 0.5, 0, 1.15), 0.5)                                      # 腰
        b.capsule((s * 1.0, 0, 3.0), (s * 1.85, -0.3, 1.6), 0.38)
        b.capsule((s * 1.85, -0.3, 1.6), (s * 2.0, -0.45, 0.45), 0.34)
        b.ellip((s * 2.0, -0.5, 0.35), (0.45, 0.45, 0.35), r=0.25)            # こぶし
        b.capsule((s * 0.55, 0, 1.0), (s * 0.65, 0, 0.15), 0.42)
        b.ellip((s * 0.66, -0.15, 0.12), (0.4, 0.5, 0.14), r=0.2)
    drips(b, (0, 0.1, 2.0), 10, 1.0, 0.6, 0.2)
    ch.eyes((0, -0.78, 3.6), 0.2, 0.1)
    ch.kit.sphere(("glow", "ff8a3a"), (0, -0.2, 3.95), 0.3, (1, 1, 0.7), u=14, v=8)
    return ch.finish()


def wataame():
    """綿あめ巨人（4.2m）：ふわふわの綿あめのかたまりの体、頭に刺さった割りばし、大きく開いた口（弱点：ボールを3回）。
    影：もこもこの雲の形＋頭の上の細い棒。"""
    ch = Char("Wataame", 7000, res=0.05)
    b = ch.clay("f0a8c8", bump=0.5)
    import random
    rnd = random.Random(3)
    for i in range(16):
        a = rnd.uniform(0, math.tau)
        z = rnd.uniform(1.2, 3.4)
        rr = 1.1 - abs(z - 2.3) * 0.35
        b.ball((math.cos(a) * rr * 0.75, math.sin(a) * rr * 0.6, z), rnd.uniform(0.55, 0.8))
    for s in (-1, 1):
        b.capsule((s * 1.1, 0, 2.6), (s * 1.9, -0.2, 1.9), 0.35)
        b.ball((s * 2.0, -0.25, 1.8), 0.45)
        b.capsule((s * 0.5, 0, 1.1), (s * 0.55, 0, 0.2), 0.38)
        b.ellip((s * 0.55, -0.1, 0.15), (0.38, 0.45, 0.16), r=0.2)
    ch.eyes((0, -0.95, 2.95), 0.32, 0.09, mk=EYE_GLOW)
    k = ch.kit
    k.sphere(("candy", "7a1a3a"), (0, -0.88, 2.35), 0.42, (1, 0.35, 0.7), u=14, v=8)   # 口（弱点）
    k.cyl(("wood", "c9a06a"), (0.25, 0.1, 4.0), 0.06, 0.05, 1.6, seg=8, rot=(0.15, 0.2, 0))
    return ch.finish()


def buriki():
    """ブリキ将軍（3.6m）：缶のような丸い胴、羽根かざりのかぶと、ひげ、足は車輪（突進する）。
    背中に大きなゼンマイのねじ（弱点：ハンマーで3回）。影：まっすぐな筒＋上の羽根＋背中の左右に張ったねじ。"""
    ch = Char("Buriki", 6500, res=0.045)
    b = ch.clay("7f8ea3", bump=0.4)
    b.capsule((0, 0, 1.2), (0, 0, 2.5), 0.85)
    b.ellip((0, -0.05, 3.25), (0.55, 0.5, 0.45), r=0.25)
    b.ball((0, -0.02, 3.0), 0.45)                                            # 首
    for s in (-1, 1):
        b.ball((s * 0.8, 0, 2.45), 0.32)                                     # 肩
        b.capsule((s * 0.95, 0, 2.5), (s * 1.45, -0.25, 1.6), 0.22)
        b.ball((s * 1.5, -0.3, 1.5), 0.25)
    m = ch.clay("3a3030", bump=0.3)
    for s in (-1, 1):
        m.capsule((s * 0.05, -0.55, 3.08), (s * 0.42, -0.45, 3.14), 0.07)       # ひげ
    ch.eyes((0, -0.5, 3.35), 0.18, 0.07)
    k = ch.kit
    toy_r, toy_g = ("toy", "d94a3a"), ("toy", "b08a3a")
    k.cyl(toy_r, (0, -0.05, 3.62), 0.5, 0.42, 0.25, seg=16)                      # かぶと
    k.sphere(toy_r, (0, 0.1, 4.05), 0.32, (0.35, 1.2, 1.0), u=10, v=8)           # 羽根かざり
    for s in (-1, 1):
        k.cyl(("stone", "3a3634"), (s * 0.45, 0, 0.38), 0.38, 0.38, 0.22, seg=16, rot=(0, math.pi / 2, 0))   # 車輪
        k.cyl(toy_g, (s * 0.58, 0, 0.38), 0.12, 0.12, 0.06, seg=10, rot=(0, math.pi / 2, 0))
    k.box(("stone", "3a3634"), (0, 0, 0.55), (0.8, 0.5, 0.25), bevel=0.05)
    # ゼンマイのねじ（背中）
    k.cyl(toy_g, (0, 1.05, 2.0), 0.1, 0.1, 0.6, seg=10, rot=(math.pi / 2, 0, 0))
    for s in (-1, 1):
        k.sphere(toy_g, (s * 0.5, 1.35, 2.0), 0.45, (1.1, 0.22, 0.7), u=12, v=6)
    return ch.finish()


def raiun():
    """雷雲（幅 5m、空に浮く）：黒い雲のかたまり、つり上がった目、下へ伸びる稲妻3本、腹の光る芯（弱点：ボールを5回）。
    影：横に長い雲＋下へ折れ曲がる稲妻。"""
    ch = Char("Raiun", 7000, res=0.06)
    b = ch.clay("4a4a5e", bump=0.5)
    import random
    rnd = random.Random(7)
    for i in range(14):
        x = rnd.uniform(-1.7, 1.7)
        b.ball((x, rnd.uniform(-0.4, 0.4), 3.0 + rnd.uniform(-0.2, 0.5) - abs(x) * 0.15), rnd.uniform(0.6, 0.95))
    b.ellip((0, 0, 3.0), (1.9, 0.6, 0.55), r=0.3)                           # 雲の芯（ばらばらにならない）
    ch.eyes((0, -0.95, 3.2), 0.4, 0.14, tilt=-25)
    k = ch.kit
    k.sphere(("glow", "fff07a"), (0, -0.55, 2.45), 0.38, u=14, v=8)
    bolt = ("glow", "ffe36a")
    for x, sgn in ((-1.3, 1), (0.2, -1), (1.5, 1)):
        pts = [(x, 2.3), (x + 0.3 * sgn, 1.6), (x - 0.1 * sgn, 1.55), (x + 0.25 * sgn, 0.5)]
        for (a, za), (bx, zb) in zip(pts[:-1], pts[1:]):
            L = math.hypot(bx - a, zb - za)
            k.box(bolt, ((a + bx) / 2, 0, (za + zb) / 2), (0.14, 0.1, L), rot=(0, math.atan2(bx - a, zb - za), 0))
    return ch.finish()


def nigori_ou():
    """にごり王（5m）：大きくとろけた王さま。泥のマント、王冠（光る宝石が弱点）、先に光る玉のついた杖。
    影：王冠のぎざぎざ＋広がるマント＋長い杖。"""
    ch = Char("NigoriOu", 7500, res=0.05)
    b = ch.clay("5a5466", bump=0.9)
    b.ellip((0, 0.05, 2.3), (1.1, 0.9, 1.4), r=0.35)
    b.ellip((0, -0.1, 3.85), (0.6, 0.55, 0.55), r=0.3)
    b.ellip((0, 0.35, 1.5), (1.45, 0.5, 1.5), r=0.35)                           # マント
    b.ball((0, -0.05, 3.35), 0.5)                                            # 首
    for s in (-1, 1):
        b.ball((s * 0.9, 0, 3.0), 0.45)                                      # 肩
    for s in (-1, 1):
        b.capsule((s * 0.95, 0, 3.1), (s * 1.75, -0.35, 2.2), 0.3)
        b.capsule((s * 1.75, -0.35, 2.2), (s * 1.9, -0.45, 1.55), 0.26)
        b.capsule((s * 0.5, 0, 1.0), (s * 0.6, 0, 0.12), 0.38)
    drips(b, (0, 0.05, 2.2), 8, 0.9, 0.5, 0.16, seed=2)
    ch.eyes((0, -0.62, 3.9), 0.22, 0.1)
    k = ch.kit
    gold = ("toy", "d4a63a")
    k.cyl(gold, (0, -0.1, 4.3), 0.5, 0.55, 0.3, seg=16)
    for i in range(6):
        a = math.tau * i / 6
        k.cyl(gold, (math.cos(a) * 0.48, -0.1 + math.sin(a) * 0.48, 4.6), 0.1, 0.0, 0.35, seg=6)
    k.sphere(("glow", "c04aff"), (0, -0.62, 4.32), 0.13, u=10, v=6)               # 弱点の宝石
    k.cyl(("wood", "4a3a2a"), (2.05, -0.5, 2.0), 0.07, 0.07, 4.0, seg=8)
    k.sphere(("glow", "c04aff"), (2.05, -0.5, 4.15), 0.25, u=12, v=8)
    return ch.finish()


# ─────────────────────────── 住人 ───────────────────────────

def villager():
    """村人（1.25m）：ずんぐりした粘土の住人。麦わら帽子と、白い前かけ。主人公（頭にヘラ）とは帽子のつばで見分ける。
    目は光らない黒い点（別の質感）。"""
    ch = Char("Villager", 2000)
    skin, cloth = ch.clay("e0b08c", bump=0.5), ch.clay("7d9cc4", bump=0.5)
    apron, hat = ch.clay("efe4cc", bump=0.4), ch.clay("c9a06a", bump=0.4)
    cloth.ellip((0, 0, 0.62), (0.26, 0.21, 0.32), r=0.14)
    cloth.ellip((0, 0, 0.34), (0.28, 0.22, 0.18), r=0.14)
    skin.ellip((0, -0.02, 0.97), (0.19, 0.18, 0.19), r=0.12)
    skin.ball((0, -0.01, 0.84), 0.11)                                        # 首
    for s in (-1, 1):
        cloth.ball((s * 0.2, 0, 0.8), 0.11)                                   # 肩
        cloth.capsule((s * 0.22, 0, 0.8), (s * 0.38, -0.04, 0.48), 0.075)
        skin.ball((s * 0.4, -0.05, 0.44), 0.07)
        cloth.capsule((s * 0.11, 0, 0.3), (s * 0.13, 0, 0.06), 0.08)
        skin.ellip((s * 0.13, -0.04, 0.04), (0.07, 0.1, 0.045), r=0.05)
    apron.ellip((0, -0.17, 0.5), (0.2, 0.06, 0.25), r=0.08)
    hat.ellip((0, -0.02, 1.08), (0.36, 0.36, 0.035), r=0.08)
    hat.ellip((0, -0.02, 1.14), (0.17, 0.17, 0.09), r=0.08)
    ch.eyes((0, -0.18, 0.99), 0.065, 0.022, mk=EYE_DARK, tilt=0)
    return ch.finish()


def oyakata():
    """親方（1.45m）：太った大きな職人。白いあごひげ、頭に青いはちまき、右手に大きな粘土のハンマー（持ち物）。
    影：横に広い体＋右下へ伸びるハンマーの柄と頭。"""
    ch = Char("Oyakata", 2300)
    skin, cloth = ch.clay("d6a27a", bump=0.5), ch.clay("b5532f", bump=0.5)
    beard, band = ch.clay("efe4cc", bump=0.4), ch.clay("3a6ad9", bump=0.3)
    cloth.ellip((0, 0.02, 0.72), (0.36, 0.3, 0.38), r=0.16)
    cloth.ellip((0, -0.06, 0.62), (0.3, 0.26, 0.26), r=0.14)                     # おなか
    skin.ellip((0, -0.02, 1.18), (0.2, 0.19, 0.2), r=0.12)
    skin.ball((0, -0.01, 1.03), 0.12)                                        # 首
    beard.ellip((0, -0.14, 1.06), (0.16, 0.1, 0.14), r=0.08)
    band.ellip((0, -0.02, 1.3), (0.21, 0.2, 0.05), r=0.06)
    for s in (-1, 1):
        cloth.ball((s * 0.27, 0, 0.98), 0.15)                                # 肩
        cloth.capsule((s * 0.3, 0, 0.98), (s * 0.5, -0.05, 0.6), 0.1)
        skin.ball((s * 0.52, -0.07, 0.55), 0.085)
        cloth.ball((s * 0.15, 0, 0.42), 0.15)                                # 腰
        cloth.capsule((s * 0.14, 0, 0.35), (s * 0.16, 0, 0.07), 0.11)
        skin.ellip((s * 0.16, -0.05, 0.05), (0.09, 0.12, 0.05), r=0.06)
    ch.eyes((0, -0.19, 1.24), 0.07, 0.022, mk=EYE_DARK, tilt=0)
    k = ch.kit
    k.cyl(("wood", "6a4428"), (0.58, -0.12, 0.3), 0.035, 0.035, 0.62, seg=8, rot=(0.25, 0, 0))
    k.box(("clay", "a5785a"), (0.58, -0.2, 0.0 + 0.06), (0.34, 0.2, 0.18), rot=(0.25, 0, 0), bevel=0.05)
    return ch.finish()


def villager_b():
    """村人 B（1.4m、門のそば）：ひょろ長い体に緑のセーター、赤いぼんぼんの毛糸の帽子（少し右に傾く）。
    影：細長い体＋頭の上の丸いぼんぼん。片手を上げて、手を振りかけている。"""
    ch = Char("Villager_B", 2000)
    skin, cloth = ch.clay("e2b48e", bump=0.5), ch.clay("5f8a5a", bump=0.5)
    pants, cap = ch.clay("56606b", bump=0.5), ch.clay("c8553d", bump=0.45)
    cloth.ellip((0, 0, 0.78), (0.24, 0.2, 0.32), r=0.14)
    cloth.ellip((0.01, -0.01, 0.56), (0.23, 0.19, 0.16), r=0.13)
    skin.ellip((0.01, -0.02, 1.15), (0.155, 0.15, 0.17), r=0.11)
    skin.ball((0, -0.01, 1.0), 0.08)                                         # 首
    cloth.ball((-0.17, 0, 0.95), 0.09)                                        # 肩（右）
    cloth.ball((0.17, 0, 0.96), 0.09)                                         # 肩（左）
    cloth.capsule((-0.19, 0, 0.95), (-0.31, -0.03, 0.62), 0.075)              # 右腕はだらり
    skin.ball((-0.32, -0.04, 0.57), 0.07)
    cloth.capsule((0.19, 0, 0.96), (0.32, -0.05, 1.08), 0.075)                # 左腕は上げて、手を振る
    skin.ball((0.34, -0.06, 1.14), 0.075)
    for sgn in (-1, 1):
        pants.capsule((sgn * 0.1, 0, 0.5), (sgn * 0.11, 0, 0.07), 0.085)
        skin.ellip((sgn * 0.1, -0.04, 0.04), (0.06, 0.09, 0.04), r=0.05)
    cap.ellip((0.02, -0.01, 1.27), (0.17, 0.165, 0.1), rot=(0, 0.18, 0), r=0.09)
    cap.ball((0.05, -0.01, 1.36), 0.085)                                      # ぼんぼん
    ch.eyes((0.01, -0.15, 1.16), 0.055, 0.02, mk=EYE_DARK, tilt=0)
    return ch.finish()


def villager_c():
    """村人 C（1.05m、地方1の橋のたもと）：小さくて丸いおばあさんの釣り人。大きな三角の笠と、背中の釣りざお。
    影：低く広い体＋横に大きく張り出した笠＋斜め上に伸びる細いさお。"""
    ch = Char("Villager_C", 2000)
    skin, cloth = ch.clay("d6a27a", bump=0.5), ch.clay("4d6f8f", bump=0.5)
    sash = ch.clay("efe4cc", bump=0.4)
    cloth.ellip((0, 0, 0.34), (0.3, 0.26, 0.28), r=0.15)
    cloth.ellip((0, 0.02, 0.56), (0.24, 0.21, 0.16), r=0.13)
    sash.ellip((0, -0.01, 0.42), (0.29, 0.25, 0.05), r=0.06)
    skin.ellip((-0.01, -0.03, 0.74), (0.17, 0.16, 0.16), r=0.11)
    for sgn in (-1, 1):
        cloth.ball((sgn * 0.21, 0, 0.6), 0.085)
        cloth.capsule((sgn * 0.22, 0, 0.6), (sgn * 0.27, -0.12, 0.4), 0.06)
        skin.ball((sgn * 0.22 - sgn * 0.02, -0.16, 0.38), 0.055)              # 手はおなかの前で組む
        cloth.capsule((sgn * 0.11, 0, 0.2), (sgn * 0.11, -0.02, 0.07), 0.08)    # 短い足
        skin.ellip((sgn * 0.11, -0.06, 0.04), (0.075, 0.1, 0.045), r=0.06)
    ch.eyes((-0.01, -0.17, 0.73), 0.055, 0.02, mk=EYE_DARK, tilt=0)
    k = ch.kit
    # 笠（かさ）：平たい円すい。少し前にかたむく
    k.cyl(("clay", "c9a06a"), (0, -0.02, 0.88), 0.36, 0.03, 0.17, seg=14, rot=(-0.1, 0.05, 0), smooth=True)
    # 釣りざお：背中（腰のうしろ）から、右うしろの上へ。笠には当たらない
    k.cyl(("wood", "6a4428"), (0.3, 0.365, 0.925), 0.018, 0.01, 1.2, seg=6, rot=(-0.142, 0.254, 0))
    return ch.finish()


CAST = {
    "Nigori": nigori, "Dorokko": dorokko, "Katabutsu": katabutsu, "Doronage": doronage, "Irosui": irosui,
    "Dekahei": dekahei, "Wataame": wataame, "Buriki": buriki, "Raiun": raiun, "NigoriOu": nigori_ou,
    "Villager": villager, "Oyakata": oyakata, "Villager_B": villager_b, "Villager_C": villager_c,
}


def render_views(name, out):
    C.reset_scene()
    root, parts = CAST[name]()
    lo, hi = bounds(parts)
    total = sum(tris(o) for o in parts)
    size = hi - lo
    ctr = (lo + hi) * 0.5
    scn = bpy.context.scene
    C.setup_render(scn, 560, 700, samples=24)
    scn.render.film_transparent = True
    C.soft_world("#d8dde4", 0.6)
    C.sun("Sun", (50, 0, 35), 3.0, angle=4)
    h = max(size.z, size.x * 0.8, 0.6)
    dist = h * 2.0 + 0.5
    for tag, d in (("front", (0, -1, 0.12)), ("side", (1, 0, 0.12)), ("back", (0.75, 0.75, 0.3))):
        cam = ctr + Vector(d).normalized() * dist
        C.camera(tuple(cam), tuple(ctr), 50)
        C.render_to(os.path.join(out, f"{name}_{tag}.png"))
    print(f"CHAR {name} tris={total} size=({size.x:.2f}, {size.y:.2f}, {size.z:.2f})")


if __name__ == "__main__" and "--" in sys.argv:
    args = sys.argv[sys.argv.index("--") + 1:]
    out = args[0]
    os.makedirs(out, exist_ok=True)
    for n in (args[1:] or list(CAST)):
        render_views(n, out)
