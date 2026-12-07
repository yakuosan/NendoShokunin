"""粘土のキャラクター（主人公、住人、敵）を、メタボールで作る。

メタボールは近い部品どうしがとけ合うので、粘土をくっつけて作った形になる。
最後にメッシュへ変え、手でこねたようなでこぼこを足す。
"""
import math
import bpy
from mathutils import Vector, Quaternion
import clay_lib as C

_UID = [0]


def _family(prefix):
    _UID[0] += 1
    return f"{prefix}{_UID[0]}"


class Clay:
    """同じ色の粘土のかたまり（1つのメタボール）。"""

    def __init__(self, color_hex, bump=0.55, sss=0.12, rough=0.6):
        name = _family("mb")
        self.mb = bpy.data.metaballs.new(name)
        self.mb.resolution = 0.03
        self.mb.render_resolution = 0.02
        self.mb.threshold = 0.6
        self.obj = bpy.data.objects.new(name, self.mb)
        bpy.context.collection.objects.link(self.obj)
        self.mat = C.clay_material("clay" + color_hex, color_hex, rough=rough, bump=bump, scale=30.0, sss=sss)
        self.mb.materials.append(self.mat)

    def ball(self, p, r, stiff=2.0):
        e = self.mb.elements.new(type="BALL")
        e.co = p
        e.radius = r
        e.stiffness = stiff
        return e

    def ellip(self, p, size, rot=(0, 0, 0), r=0.12, stiff=2.0):
        # size は半径にかける倍率なので、いちばん長い軸を半径にして、残りを比で表す
        e = self.mb.elements.new(type="ELLIPSOID")
        e.co = p
        big = max(size)
        e.radius = big * 1.15
        e.size_x, e.size_y, e.size_z = (s / big for s in size)
        e.rotation = Quaternion(Vector((1, 0, 0)), math.radians(rot[0])) @ \
            Quaternion(Vector((0, 1, 0)), math.radians(rot[1])) @ Quaternion(Vector((0, 0, 1)), math.radians(rot[2]))
        e.stiffness = stiff
        return e

    def capsule(self, p0, p1, r, stiff=2.0):
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        e = self.mb.elements.new(type="CAPSULE")
        e.co = (p0 + p1) / 2
        e.radius = r
        e.size_x = max(d.length / 2, 0.001)
        e.rotation = Vector((1, 0, 0)).rotation_difference(d.normalized())
        e.stiffness = stiff
        return e

    def finish(self, lumpy=0.012):
        """メッシュに変えて、こねたでこぼこを足す。"""
        bpy.context.view_layer.update()
        for o in bpy.context.selected_objects:
            o.select_set(False)
        self.obj.select_set(True)
        bpy.context.view_layer.objects.active = self.obj
        bpy.ops.object.convert(target="MESH")
        o = bpy.context.active_object
        if len(o.data.vertices) == 0:
            return o
        for p in o.data.polygons:
            p.use_smooth = True
        tex = bpy.data.textures.new("lump", "CLOUDS")
        tex.noise_scale = 0.12
        d = o.modifiers.new("lump", "DISPLACE")
        d.texture = tex
        d.strength = lumpy
        sm = o.modifiers.new("smooth", "SMOOTH")
        sm.iterations = 2
        sm.factor = 0.4
        return o


def emissive(name, color_hex, strength=6.0):
    m = bpy.data.materials.new(name)
    m["nendo_kind"] = "glow"
    m["nendo_color"] = color_hex.lstrip("#").lower()
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = C.hex_rgba(color_hex)
    for k in ("Emission Color", "Emission"):
        if k in b.inputs:
            b.inputs[k].default_value = C.hex_rgba(color_hex)
    if "Emission Strength" in b.inputs:
        b.inputs["Emission Strength"].default_value = strength
    return m


# ---------------------------------------------------------------- 主人公
POSES = {
    # 体の前は -Y。+X の手が大きな手袋。
    "idle": dict(
        hips=(0, 0, 0.66), chest=(0, 0.02, 0.97), head=(0.02, -0.05, 1.36), head_tilt=6,
        sh=((-0.22, 0.03, 1.1), (0.22, 0.03, 1.1)), el=((-0.35, 0.03, 0.84), (0.37, 0.03, 0.84)),
        wr=((-0.31, -0.1, 0.6), (0.33, -0.1, 0.62)),
        hp=((-0.11, 0, 0.62), (0.11, 0, 0.62)), kn=((-0.16, -0.08, 0.36), (0.16, -0.08, 0.36)),
        an=((-0.15, 0, 0.1), (0.15, 0, 0.1)), look=(0, -1, -0.05)),
    "run": dict(
        hips=(0, 0, 0.66), chest=(0, -0.07, 0.95), head=(0.0, -0.17, 1.31), head_tilt=-4,
        sh=((-0.22, -0.03, 1.07), (0.22, -0.05, 1.07)), el=((-0.33, 0.2, 0.86), (0.35, -0.22, 0.86)),
        wr=((-0.28, 0.32, 0.7), (0.3, -0.4, 0.84)),
        hp=((-0.11, 0, 0.62), (0.11, 0, 0.62)), kn=((-0.13, -0.27, 0.44), (0.14, 0.14, 0.36)),
        an=((-0.13, -0.33, 0.12), (0.14, 0.36, 0.26)), look=(0, -1, 0.05)),
    "swing": dict(
        hips=(0, 0, 0.62), chest=(0, 0.06, 0.94), head=(0.0, 0.0, 1.33), head_tilt=0,
        sh=((-0.22, 0.05, 1.08), (0.22, 0.05, 1.08)), el=((-0.24, 0.02, 1.34), (0.33, 0.1, 1.36)),
        wr=((-0.02, 0.1, 1.6), (0.12, 0.14, 1.62)),
        hp=((-0.12, 0, 0.58), (0.12, 0, 0.58)), kn=((-0.24, -0.1, 0.34), (0.24, -0.04, 0.34)),
        an=((-0.27, -0.04, 0.1), (0.27, 0.06, 0.1)), look=(0, -1, 0.1)),
    "knead": dict(
        hips=(0, 0, 0.64), chest=(0, -0.03, 0.95), head=(0.0, -0.12, 1.32), head_tilt=0,
        sh=((-0.22, 0.0, 1.07), (0.22, 0.0, 1.07)), el=((-0.33, -0.12, 0.85), (0.35, -0.12, 0.85)),
        wr=((-0.12, -0.32, 0.9), (0.14, -0.33, 0.92)),
        hp=((-0.11, 0, 0.6), (0.11, 0, 0.6)), kn=((-0.16, -0.1, 0.35), (0.16, -0.1, 0.35)),
        an=((-0.16, 0, 0.1), (0.16, 0, 0.1)), look=(0, -0.7, -0.6)),
}


def hero(pose="idle"):
    """大きな手袋の見習い職人。作った物のリストを返す。"""
    P = POSES[pose]
    skin = Clay("#d6a27a")
    shirt = Clay("#d4ac3a")
    pants = Clay("#56626b")
    shoes = Clay("#3d3430", bump=0.4)
    glove = Clay("#7a4b31", bump=0.8)
    hips, chest, head = Vector(P["hips"]), Vector(P["chest"]), Vector(P["head"])
    # 胴：おなかが少したれた洋なし形
    shirt.ellip(chest, (0.24, 0.19, 0.24), r=0.13)
    shirt.ellip(chest + Vector((0, -0.02, -0.17)), (0.26, 0.21, 0.17), r=0.13)
    for i in (0, 1):
        shirt.ball(Vector(P["sh"][i]) * 0.85 + chest * 0.15, 0.13)
    pants.ellip(hips, (0.22, 0.18, 0.13), r=0.12)
    # 頭（首はなく、胴にめりこむ）
    skin.ellip(head, (0.19, 0.18, 0.2), rot=(0, P["head_tilt"], 0), r=0.12)
    skin.ball(head * 0.7 + chest * 0.3, 0.14)
    # 腕
    for i in (0, 1):
        sh, el, wr = Vector(P["sh"][i]), Vector(P["el"][i]), Vector(P["wr"][i])
        shirt.capsule(sh, el, 0.105)
        shirt.capsule(el, wr, 0.095)
        d = (wr - el).normalized()
        if i == 1:
            glove.ball(wr + d * 0.03, 0.1)
            glove.ellip(wr + d * 0.14, (0.13, 0.11, 0.13), r=0.12)
            glove.ball(wr + d * 0.12 + Vector((0.07, -0.05, 0.02)), 0.06)  # 親指
        else:
            skin.ellip(wr + d * 0.09, (0.085, 0.075, 0.095), r=0.08)
    # 足
    for i in (0, 1):
        hp, kn, an = Vector(P["hp"][i]), Vector(P["kn"][i]), Vector(P["an"][i])
        pants.capsule(hp, kn, 0.12)
        pants.capsule(kn, an, 0.11)
        shoes.ellip(an + Vector((0, -0.06, -0.03)), (0.11, 0.16, 0.075), r=0.08)
    objs = [m.finish() for m in (skin, shirt, pants, shoes, glove)]
    # 目とゴーグル（つるっとした部品）
    look = Vector(P["look"]).normalized()
    side = Vector((1, 0, 0))
    up = look.cross(side).normalized()
    eye = C.glossy_material("eye", "#211c1a", 0.35)
    face = head + look * 0.165
    for s in (-1, 1):
        objs.append(C.blob("eye", face + side * (0.065 * s) + up * 0.0, (0.02, 0.012, 0.016), eye, subdiv=1))
    strap = C.clay_material("strap", "#3b3431", bump=0.3)
    lens = C.glossy_material("lens", "#8fc3d2", 0.06)
    lookh = Vector((look.x, look.y, 0)).normalized()
    up = Vector((0, 0, 1))
    gpos = head + up * 0.09
    bpy.ops.mesh.primitive_torus_add(location=gpos, major_radius=0.175, minor_radius=0.024)
    t = bpy.context.active_object
    t.rotation_mode = "QUATERNION"
    t.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(up)
    C._finish(t, strap, 1)
    objs.append(t)
    for s in (-1, 1):
        p = gpos + lookh * 0.165 + side * (0.068 * s)
        objs.append(C.blob("lens", p, (0.045, 0.03, 0.04), lens))
        objs.append(C.blob("rim", p - lookh * 0.01, (0.053, 0.026, 0.048), strap))
    return objs


def hammer_in_hands(pose):
    """swing のポーズで持つ粘土のハンマー。"""
    P = POSES[pose]
    hand = (Vector(P["wr"][0]) + Vector(P["wr"][1])) / 2
    tip = hand + Vector((0.0, 0.5, 0.42))
    h = Clay("#8f8a84")
    h.capsule(hand + Vector((0, -0.05, -0.05)), tip, 0.055)
    h.ellip(tip + Vector((0, 0.04, 0.06)), (0.34, 0.2, 0.2), r=0.14)
    return [h.finish(0.006)]


def clay_lump(p, r=0.09):
    c = Clay("#a5785a")
    c.ball(p, r)
    c.ball(Vector(p) + Vector((0.04, 0, 0.03)), r * 0.7)
    return [c.finish()]


# ---------------------------------------------------------------- 住人
def villager(body_hex="#7d9cc4", skin_hex="#e0b08c", hat_hex=None, height=1.0):
    s = height
    skin, body = Clay(skin_hex), Clay(body_hex)
    body.ellip((0, 0, 0.62 * s), (0.22, 0.18, 0.34 * s), r=0.14)
    body.ellip((0, 0, 0.3 * s), (0.26, 0.2, 0.2 * s), r=0.14)
    skin.ellip((0, -0.02, 1.08 * s), (0.17, 0.16, 0.17), r=0.12)
    for x in (-1, 1):
        body.capsule((x * 0.2, 0, 0.82 * s), (x * 0.3, -0.05, 0.45 * s), 0.07)
        skin.ball((x * 0.31, -0.07, 0.4 * s), 0.065)
    objs = [skin.finish(), body.finish()]
    if hat_hex:
        hat = Clay(hat_hex)
        hat.ellip((0, -0.02, 1.24 * s), (0.22, 0.22, 0.05), r=0.1)
        hat.ellip((0, -0.02, 1.3 * s), (0.13, 0.13, 0.1), r=0.1)
        objs.append(hat.finish())
    eye = C.glossy_material("eye", "#211c1a", 0.35)
    for x in (-1, 1):
        objs.append(C.blob("eye", (x * 0.06, -0.175, 1.1 * s), (0.018, 0.01, 0.015), eye, subdiv=1))
    return objs


# ---------------------------------------------------------------- 敵
MUD = "#6f6a78"
EYE = "#ffd36a"


def _drips(c, base, n, spread, length, r=0.05):
    for i in range(n):
        a = i / n * math.tau + 0.3
        p = Vector(base) + Vector((math.cos(a) * spread * 0.85, math.sin(a) * spread * 0.85, 0))
        c.capsule(p, p + Vector((0, 0, -length * (0.6 + 0.4 * ((i * 7) % 5) / 4))), r * (0.7 + 0.3 * (i % 2)))


def _glow_eyes(center, look, gap, size, tilt=20):
    m = emissive("enemy_eye", EYE, 8.0)
    objs = []
    side = Vector((1, 0, 0))
    for s in (-1, 1):
        objs.append(C.blob("eeye", Vector(center) + Vector(look) * 0.01 + side * gap * s, (size, size * 0.5, size * 0.6), m,
                           rot=(0, s * tilt, 0), subdiv=1))
    return objs


def nigori_hei():
    """にごり兵：とろけた泥の人型、こん棒"""
    c = Clay(MUD, bump=0.8, rough=0.35)
    c.ellip((0, 0, 0.62), (0.38, 0.33, 0.44), r=0.15)
    c.ellip((0, -0.03, 1.12), (0.23, 0.22, 0.22), r=0.13)
    for s in (-1, 1):
        c.capsule((s * 0.22, 0, 0.85), (s * 0.44, -0.1, 0.48), 0.11)
        c.capsule((s * 0.13, 0, 0.4), (s * 0.16, 0, 0.06), 0.12)
    _drips(c, (0, 0, 0.55), 7, 0.33, 0.32, 0.06)
    c.capsule((0.08, -0.1, 1.2), (0.12, -0.2, 0.98), 0.04)
    objs = [c.finish(0.02)]
    objs += _glow_eyes((0, -0.23, 1.14), (0, -1, 0), 0.075, 0.035)
    club = Clay("#5d5964", bump=1.0)
    club.capsule((0.46, -0.14, 0.42), (0.56, -0.32, 1.05), 0.05)
    club.ellip((0.58, -0.35, 1.18), (0.15, 0.15, 0.22), r=0.12)
    objs.append(club.finish(0.02))
    return objs


def dorokko():
    """どろっこ：跳ねる小さな泥のかたまり"""
    c = Clay(MUD, bump=0.8, rough=0.3)
    c.ellip((0, 0, 0.26), (0.32, 0.3, 0.26), r=0.14)
    c.ball((0.06, 0.02, 0.5), 0.11)
    _drips(c, (0, 0, 0.2), 6, 0.26, 0.14, 0.05)
    return [c.finish(0.015)] + _glow_eyes((0, -0.27, 0.32), (0, -1, 0), 0.07, 0.032)


def katabutsu():
    """かたぶつ：大きな体と石の盾"""
    c = Clay("#5f5b66", bump=0.8, rough=0.4)
    c.ellip((0, 0.05, 0.85), (0.56, 0.46, 0.62), r=0.18)
    c.ellip((0, -0.12, 1.45), (0.25, 0.24, 0.23), r=0.14)
    for s in (-1, 1):
        c.capsule((s * 0.35, 0, 1.12), (s * 0.62, -0.28, 0.72), 0.16)
        c.capsule((s * 0.22, 0, 0.5), (s * 0.26, 0, 0.08), 0.17)
    _drips(c, (0, 0.05, 0.6), 8, 0.45, 0.35, 0.07)
    objs = [c.finish(0.025)] + _glow_eyes((0, -0.36, 1.47), (0, -1, 0), 0.09, 0.037, 10)
    import env  # 石の質感
    bpy.ops.mesh.primitive_cube_add(location=(0.62, -0.42, 0.85))
    sh = bpy.context.active_object
    sh.scale = (0.45, 0.08, 0.55)
    bpy.ops.object.transform_apply(scale=True)
    bv = sh.modifiers.new("bv", "BEVEL")
    bv.width = 0.06
    bv.segments = 3
    sh.rotation_euler = (math.radians(-8), 0, math.radians(35))
    sh.data.materials.append(env.stone("#8a8680"))
    objs.append(sh)
    return objs


def doronage():
    """どろなげ：細長い体、泥の玉を投げる"""
    c = Clay("#736d7c", bump=0.8, rough=0.35)
    c.capsule((0, 0, 0.3), (0.02, 0.02, 1.3), 0.16)
    c.ellip((0.03, 0.0, 1.5), (0.14, 0.13, 0.16), r=0.11)
    c.capsule((0.1, 0, 1.2), (0.35, 0.1, 1.6), 0.06)
    c.capsule((0.35, 0.1, 1.6), (0.38, 0.05, 1.95), 0.055)
    c.capsule((-0.1, 0, 1.15), (-0.3, -0.1, 0.8), 0.06)
    for s in (-1, 1):
        c.capsule((s * 0.07, 0, 0.45), (s * 0.12, 0, 0.05), 0.09)
    _drips(c, (0, 0, 0.6), 5, 0.12, 0.25, 0.04)
    ball = Clay("#4f4a55", bump=1.0, rough=0.2)
    ball.ball((0.38, 0.05, 2.08), 0.14)
    return [c.finish(0.02), ball.finish(0.01)] + _glow_eyes((0.03, -0.14, 1.52), (0, -1, 0), 0.05, 0.03)


def irosui():
    """いろすい：宙に浮く、羽のある泥。色を吸う"""
    c = Clay("#7a7484", bump=0.8, rough=0.3)
    c.ellip((0, 0, 0), (0.32, 0.28, 0.27), r=0.14)
    c.capsule((0, 0, -0.15), (0.05, 0.05, -0.55), 0.06)
    c.capsule((0.05, 0.05, -0.55), (0.0, 0.1, -0.75), 0.035)
    c.capsule((0, -0.2, 0.0), (0, -0.42, -0.05), 0.035)  # 色を吸う管
    for s in (-1, 1):
        c.ellip((s * 0.4, 0.05, 0.1), (0.34, 0.08, 0.15), rot=(0, s * -25, 0), r=0.08)
        c.ellip((s * 0.68, 0.05, -0.02), (0.16, 0.07, 0.12), rot=(0, s * -40, 0), r=0.06)
    return [c.finish(0.015)] + _glow_eyes((0, -0.26, 0.08), (0, -1, 0), 0.09, 0.036)


ENEMIES = [("nigori", "にごり兵", nigori_hei), ("dorokko", "どろっこ", dorokko), ("katabutsu", "かたぶつ", katabutsu),
           ("doronage", "どろなげ", doronage), ("irosui", "いろすい", irosui)]


def group(objs, loc=(0, 0, 0), rot_z=0.0, scale=1.0, name="group"):
    bpy.ops.object.empty_add(location=(0, 0, 0))
    root = bpy.context.active_object
    root.name = name
    for o in objs:
        if o.parent is None:
            o.parent = root
    root.location = loc
    root.rotation_euler = (0, 0, math.radians(rot_z))
    root.scale = (scale,) * 3
    return root
