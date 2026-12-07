"""本物に近い質感の、世界の部品（石、木、草、水、しっくい、かわら）。

grey=True にすると、色を奪われた灰色版になる（形と質感はそのまま、色だけ抜く）。
"""
import math
import bpy
from mathutils import Vector
import clay_lib as C

_CACHE = {}


def _darker(h, f):
    h = h.lstrip("#")
    return "#" + "".join(f"{int(int(h[i:i + 2], 16) * f):02x}" for i in (0, 2, 4))


def _new(name, color=None):
    m = bpy.data.materials.new(name)
    m["nendo_kind"] = name
    if color:
        m["nendo_color"] = color.lstrip("#").lower()
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    return m, nt, b


def _grey_out(nt, color_socket, grey):
    """色の出口に、色を抜くノードをはさむ。"""
    if not grey:
        return color_socket
    hs = nt.nodes.new("ShaderNodeHueSaturation")
    hs.inputs["Saturation"].default_value = 0.06
    hs.inputs["Value"].default_value = 1.05
    nt.links.new(color_socket, hs.inputs["Color"])
    return hs.outputs["Color"]


def _ramp(nt, fac, c0, c1):
    r = nt.nodes.new("ShaderNodeValToRGB")
    r.color_ramp.elements[0].color = C.hex_rgba(c0)
    r.color_ramp.elements[1].color = C.hex_rgba(c1)
    nt.links.new(fac, r.inputs["Fac"])
    return r.outputs["Color"]


def _bump(nt, b, height, strength, distance=0.05):
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = strength
    if "Distance" in bp.inputs:
        bp.inputs["Distance"].default_value = distance
    nt.links.new(height, bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])


def cached(fn):
    def w(*a, **k):
        key = (fn.__name__, a, tuple(sorted(k.items())))
        m = _CACHE.get(key)
        try:
            if m is not None:
                m.name  # 場面を作り直したあとは消えている
        except ReferenceError:
            m = None
        if m is None:
            m = _CACHE[key] = fn(*a, **k)
        return m
    return w


@cached
def stone(base="#8b8478", grey=False, scale=3.0):
    m, nt, b = _new("stone", base)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = scale
    noi = nt.nodes.new("ShaderNodeTexNoise")
    noi.inputs["Scale"].default_value = scale * 4
    noi.inputs["Detail"].default_value = 8
    nt.links.new(tc.outputs["Object"], vor.inputs["Vector"])
    nt.links.new(tc.outputs["Object"], noi.inputs["Vector"])
    col = _ramp(nt, noi.outputs["Fac"], "#5f5a52", base)
    nt.links.new(_grey_out(nt, col, grey), b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.85
    mix = nt.nodes.new("ShaderNodeMath")
    mix.operation = "ADD"
    nt.links.new(vor.outputs["Distance"], mix.inputs[0])
    nt.links.new(noi.outputs["Fac"], mix.inputs[1])
    _bump(nt, b, mix.outputs[0], 0.8, 0.1)
    return m


@cached
def wood(base="#8a5a36", grey=False, scale=1.0):
    m, nt, b = _new("wood", base)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.inputs["Scale"].default_value = 1.2 * scale
    wave.inputs["Distortion"].default_value = 4
    wave.inputs["Detail"].default_value = 6
    wave.bands_direction = "Z"
    nt.links.new(tc.outputs["Object"], wave.inputs["Vector"])
    col = _ramp(nt, wave.outputs["Fac"], _darker(base, 0.7), base)
    nt.links.new(_grey_out(nt, col, grey), b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.7
    _bump(nt, b, wave.outputs["Fac"], 0.35, 0.02)
    return m


@cached
def plaster(base="#e8dcc4", grey=False):
    m, nt, b = _new("plaster", base)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    noi = nt.nodes.new("ShaderNodeTexNoise")
    noi.inputs["Scale"].default_value = 8
    noi.inputs["Detail"].default_value = 10
    nt.links.new(tc.outputs["Object"], noi.inputs["Vector"])
    col = _ramp(nt, noi.outputs["Fac"], "#bfae94", base)
    nt.links.new(_grey_out(nt, col, grey), b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.9
    _bump(nt, b, noi.outputs["Fac"], 0.3, 0.02)
    return m


@cached
def tiles(base="#b0523a", grey=False):
    m, nt, b = _new("tiles", base)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.inputs["Scale"].default_value = 6
    br.inputs["Color1"].default_value = C.hex_rgba(base)
    br.inputs["Color2"].default_value = C.hex_rgba(_darker(base, 0.78))
    br.inputs["Mortar"].default_value = C.hex_rgba("#4a2a20")
    br.inputs["Mortar Size"].default_value = 0.015
    nt.links.new(tc.outputs["Object"], br.inputs["Vector"])
    nt.links.new(_grey_out(nt, br.outputs["Color"], grey), b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.6
    _bump(nt, b, br.outputs["Fac"], 0.5, 0.03)
    return m


@cached
def leaves(base="#4f8a3a", grey=False):
    m, nt, b = _new("leaves", base)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    vor = nt.nodes.new("ShaderNodeTexNoise")
    vor.inputs["Scale"].default_value = 45
    vor.inputs["Detail"].default_value = 6
    noi = nt.nodes.new("ShaderNodeTexNoise")
    noi.inputs["Scale"].default_value = 3
    nt.links.new(tc.outputs["Object"], vor.inputs["Vector"])
    nt.links.new(tc.outputs["Object"], noi.inputs["Vector"])
    col = _ramp(nt, noi.outputs["Fac"], "#2f5a24", base)
    nt.links.new(_grey_out(nt, col, grey), b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.55
    if "Subsurface Weight" in b.inputs:
        b.inputs["Subsurface Weight"].default_value = 0.15
    _bump(nt, b, vor.outputs["Fac"], 0.6, 0.05)
    return m


@cached
def water(grey=False):
    m, nt, b = _new("water", "#9a9c9e" if grey else "#3f7f99")
    b.inputs["Base Color"].default_value = C.hex_rgba("#9a9c9e" if grey else "#3f7f99")
    b.inputs["Roughness"].default_value = 0.04
    if "Transmission Weight" in b.inputs:
        b.inputs["Transmission Weight"].default_value = 0.6
    b.inputs["IOR"].default_value = 1.33
    noi = nt.nodes.new("ShaderNodeTexNoise")
    noi.inputs["Scale"].default_value = 6
    _bump(nt, b, noi.outputs["Fac"], 0.15, 0.02)
    return m


@cached
def flat(color, rough=0.6):
    m, nt, b = _new("flat", color)
    b.inputs["Base Color"].default_value = C.hex_rgba(color)
    b.inputs["Roughness"].default_value = rough
    return m


def terrain_material(grey_y):
    """草と土と岩。坂は岩、奥（grey_y より先）は灰色。"""
    m, nt, b = _new("terrain")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    noi = nt.nodes.new("ShaderNodeTexNoise")
    noi.inputs["Scale"].default_value = 0.6
    noi.inputs["Detail"].default_value = 8
    nt.links.new(tc.outputs["Object"], noi.inputs["Vector"])
    grass = _ramp(nt, noi.outputs["Fac"], "#4e7a2f", "#93b04e")
    # 岩（坂）
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = 3.5
    nt.links.new(tc.outputs["Object"], vor.inputs["Vector"])
    rn = nt.nodes.new("ShaderNodeTexNoise")
    rn.inputs["Scale"].default_value = 9
    rn.inputs["Detail"].default_value = 10
    nt.links.new(tc.outputs["Object"], rn.inputs["Vector"])
    rmix = nt.nodes.new("ShaderNodeMath")
    rmix.operation = "MULTIPLY_ADD"
    rmix.inputs[1].default_value = 0.6
    nt.links.new(rn.outputs["Fac"], rmix.inputs[0])
    nt.links.new(vor.outputs["Distance"], rmix.inputs[2])
    rock = _ramp(nt, rmix.outputs[0], "#544d44", "#a39888")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Normal"], sep.inputs[0])
    slope = nt.nodes.new("ShaderNodeMapRange")
    slope.inputs["From Min"].default_value = 0.8
    slope.inputs["From Max"].default_value = 0.62
    nt.links.new(sep.outputs["Z"], slope.inputs["Value"])
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    nt.links.new(slope.outputs["Result"], mix.inputs["Factor"])
    nt.links.new(grass, mix.inputs["A"])
    nt.links.new(rock, mix.inputs["B"])
    # 灰色の境目
    sepp = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sepp.inputs[0])
    gmr = nt.nodes.new("ShaderNodeMapRange")
    gmr.inputs["From Min"].default_value = grey_y - 1.0
    gmr.inputs["From Max"].default_value = grey_y + 1.0
    nt.links.new(sepp.outputs["Y"], gmr.inputs["Value"])
    hs = nt.nodes.new("ShaderNodeHueSaturation")
    nt.links.new(mix.outputs["Result"], hs.inputs["Color"])
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(gmr.outputs["Result"], inv.inputs[1])
    satm = nt.nodes.new("ShaderNodeMath")
    satm.operation = "MULTIPLY_ADD"
    satm.inputs[1].default_value = 0.94
    satm.inputs[2].default_value = 0.06
    nt.links.new(inv.outputs[0], satm.inputs[0])
    nt.links.new(satm.outputs[0], hs.inputs["Saturation"])
    nt.links.new(hs.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.92
    add = nt.nodes.new("ShaderNodeMath")
    add.operation = "ADD"
    nt.links.new(noi.outputs["Fac"], add.inputs[0])
    nt.links.new(vor.outputs["Distance"], add.inputs[1])
    _bump(nt, b, add.outputs[0], 0.6, 0.15)
    return m


def grass_hair_material(grey_y):
    m, nt, b = _new("grass_hair")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sep.inputs[0])
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = grey_y - 1.0
    mr.inputs["From Max"].default_value = grey_y + 1.0
    nt.links.new(sep.outputs["Y"], mr.inputs["Value"])
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.inputs["A"].default_value = C.hex_rgba("#6f9a3a")
    mix.inputs["B"].default_value = C.hex_rgba("#a4a29c")
    nt.links.new(mr.outputs["Result"], mix.inputs["Factor"])
    nt.links.new(mix.outputs["Result"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.6
    return m


def sky(sun_elev=22, sun_rot=140, strength=0.35):
    w = bpy.data.worlds.new("Sky")
    bpy.context.scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes.get("Background")
    try:
        sk = nt.nodes.new("ShaderNodeTexSky")
        types = [i.identifier for i in sk.bl_rna.properties["sky_type"].enum_items]
        for t in ("NISHITA", "MULTIPLE_SCATTERING", "SINGLE_SCATTERING"):
            if t in types:
                sk.sky_type = t
                break
        if hasattr(sk, "sun_elevation"):
            sk.sun_elevation = math.radians(sun_elev)
            sk.sun_rotation = math.radians(sun_rot)
        if hasattr(sk, "sun_disc"):
            sk.sun_disc = False
        nt.links.new(sk.outputs["Color"], bg.inputs["Color"])
        bg.inputs["Strength"].default_value = strength
    except Exception as e:  # 空の部品がないとき
        print("sky fallback", e)
        bg.inputs["Color"].default_value = C.hex_rgba("#bcd8ea")
        bg.inputs["Strength"].default_value = 0.8
    return w
