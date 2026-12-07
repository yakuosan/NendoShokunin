"""粘土の見た目を作るための共通部品（Blender 5.2 をコマンドラインで動かす）。

使い方：Blender -b --factory-startup --python <script>.py -- <出力先>
ここにある関数は、キャラクターと画面のモックの両方で使う。
"""
import math
import bpy
from mathutils import Vector

_MATS = {}


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _MATS.clear()
    scn = bpy.context.scene
    return scn


def hex_rgba(h):
    h = h.lstrip("#")
    r, g, b = (int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))
    # sRGB → 線形
    f = lambda c: c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), 1.0)


def _set_input(node, names, value):
    for n in names:
        if n in node.inputs:
            node.inputs[n].default_value = value
            return


def clay_material(name, color_hex, rough=0.62, bump=0.45, scale=22.0, sss=0.08):
    """指の跡のような凹凸と、少しだけ光が透ける粘土の質感。"""
    key = (name, color_hex)
    if key in _MATS:
        return _MATS[key]
    m = bpy.data.materials.new(name)
    m["nendo_kind"] = "clay"
    m["nendo_color"] = color_hex.lstrip("#").lower()
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    col = hex_rgba(color_hex)
    bsdf.inputs["Base Color"].default_value = col
    _set_input(bsdf, ["Roughness"], rough)
    _set_input(bsdf, ["Subsurface Weight", "Subsurface"], sss)
    _set_input(bsdf, ["Subsurface Radius"], (0.08, 0.05, 0.04))
    _set_input(bsdf, ["Specular IOR Level", "Specular"], 0.35)

    tc = nt.nodes.new("ShaderNodeTexCoord")
    # 大きなうねり（手でこねたむら）
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = scale
    _set_input(noise, ["Detail"], 3.0)
    # 細かい指紋のような筋
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.wave_type = "RINGS"
    wave.inputs["Scale"].default_value = scale * 4.0
    _set_input(wave, ["Distortion"], 6.0)
    _set_input(wave, ["Detail"], 1.0)
    mix = nt.nodes.new("ShaderNodeMath")
    mix.operation = "MULTIPLY_ADD"
    mix.inputs[1].default_value = 0.12
    nt.links.new(tc.outputs["Object"], noise.inputs["Vector"])
    nt.links.new(tc.outputs["Object"], wave.inputs["Vector"])
    nt.links.new(wave.outputs["Fac"], mix.inputs[0])
    nt.links.new(noise.outputs["Fac"], mix.inputs[2])
    bmp = nt.nodes.new("ShaderNodeBump")
    bmp.inputs["Strength"].default_value = bump
    _set_input(bmp, ["Distance"], 0.06)
    nt.links.new(mix.outputs[0], bmp.inputs["Height"])
    nt.links.new(bmp.outputs["Normal"], bsdf.inputs["Normal"])
    _MATS[key] = m
    return m


def glossy_material(name, color_hex, rough=0.15):
    """目など、つるっとした部分。"""
    m = bpy.data.materials.new(name)
    m["nendo_kind"] = "gloss"
    m["nendo_color"] = color_hex.lstrip("#").lower()
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = hex_rgba(color_hex)
    _set_input(bsdf, ["Roughness"], rough)
    return m


def _finish(obj, mat, subdiv=2, smooth=True):
    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True
    if subdiv:
        mod = obj.modifiers.new("subd", "SUBSURF")
        mod.levels = subdiv
        mod.render_levels = subdiv
    if mat:
        obj.data.materials.append(mat)
    return obj


def blob(name, loc, scale, mat, rot=(0, 0, 0), subdiv=2, parent=None):
    """粘土のかたまり（つぶした球）。"""
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=16, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    o.rotation_euler = [math.radians(a) for a in rot]
    _finish(o, mat, subdiv)
    if parent:
        o.parent = parent
    return o


def lump_box(name, loc, size, mat, rot=(0, 0, 0), bevel=0.3, parent=None):
    """角の丸い粘土の箱。"""
    bpy.ops.mesh.primitive_cube_add(location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = (size[0] / 2, size[1] / 2, size[2] / 2)
    o.rotation_euler = [math.radians(a) for a in rot]
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bv = o.modifiers.new("bevel", "BEVEL")
    bv.width = min(size) * bevel
    bv.segments = 4
    _finish(o, mat, 1)
    if parent:
        o.parent = parent
    return o


def tube(name, p0, p1, radius, mat, parent=None):
    """2点を結ぶ、粘土のひも（腕、足、柄）。"""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=radius, depth=d.length,
                                        location=(p0 + p1) / 2)
    o = bpy.context.active_object
    o.name = name
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bv = o.modifiers.new("bevel", "BEVEL")
    bv.width = radius * 0.8
    bv.segments = 4
    _finish(o, mat, 1)
    if parent:
        o.parent = parent
    return o


def look_at(obj, target):
    d = Vector(target) - obj.location
    obj.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def setup_render(scn, w, h, samples=48, engine="CYCLES"):
    try:
        scn.render.engine = engine
    except TypeError:
        scn.render.engine = "BLENDER_EEVEE_NEXT"
    scn.render.resolution_x = w
    scn.render.resolution_y = h
    scn.render.resolution_percentage = 100
    scn.render.film_transparent = False
    if scn.render.engine == "CYCLES":
        scn.cycles.samples = samples
        scn.cycles.use_denoising = True
        prefs = bpy.context.preferences.addons.get("cycles")
        if prefs:
            try:
                prefs.preferences.compute_device_type = "METAL"
                prefs.preferences.get_devices()
                for d in prefs.preferences.devices:
                    d.use = True
                scn.cycles.device = "GPU"
            except Exception:
                pass
    scn.view_settings.view_transform = "AgX" if "AgX" in [
        i.identifier for i in type(scn.view_settings).bl_rna.properties["view_transform"].enum_items
    ] else "Filmic"
    scn.view_settings.exposure = -0.35
    try:
        scn.view_settings.look = "AgX - Medium High Contrast"
    except TypeError:
        pass


def soft_world(color_hex="#dfe6ee", strength=0.6):
    w = bpy.data.worlds.new("World")
    bpy.context.scene.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_rgba(color_hex)
    bg.inputs["Strength"].default_value = strength


def area_light(name, loc, target, power, size, color_hex="#ffffff"):
    bpy.ops.object.light_add(type="AREA", location=loc)
    l = bpy.context.active_object
    l.name = name
    l.data.energy = power
    l.data.size = size
    l.data.color = hex_rgba(color_hex)[:3]
    look_at(l, target)
    return l


def sun(name, rot_deg, strength, color_hex="#fff4e0", angle=8.0):
    bpy.ops.object.light_add(type="SUN")
    l = bpy.context.active_object
    l.name = name
    l.rotation_euler = [math.radians(a) for a in rot_deg]
    l.data.energy = strength
    l.data.angle = math.radians(angle)
    l.data.color = hex_rgba(color_hex)[:3]
    return l


def camera(loc, target, lens=50):
    bpy.ops.object.camera_add(location=loc)
    c = bpy.context.active_object
    c.data.lens = lens
    look_at(c, target)
    bpy.context.scene.camera = c
    return c


def render_to(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
