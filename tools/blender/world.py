"""モック用の世界（第3版）：本物に近い質感、高低差、川、にぎやかな村、不思議な物。

手前（y < GREY_Y）は色のある村、奥の高台は色を奪われた灰色の地方。
"""
import math
import random
import bpy
import bmesh
from mathutils import Vector, noise
import clay_lib as C
import env
import figures as FG

GREY_Y = 15.0
RIVER_Y = 7.0
CLIFF_Y = 16.5
rng = random.Random(7)


def smooth(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0.0), 1.0)
    return t * t * (3 - 2 * t)


def height(x, y):
    h = 0.35 * noise.noise(Vector((x * 0.08, y * 0.08, 0.3))) + 0.12 * noise.noise(Vector((x * 0.3, y * 0.3, 1.7)))
    # 川（少しくねる）
    ry = RIVER_Y + 0.8 * math.sin(x * 0.18)
    h -= 1.1 * math.exp(-((y - ry) / 1.3) ** 2)
    # 奥の高台（崖）
    cy = CLIFF_Y + 1.8 * math.sin(x * 0.15) + 1.4 * noise.noise(Vector((x * 0.25, 3.1, 0))) + 0.5 * noise.noise(Vector((x * 1.1, 7.3, 0)))
    h += 3.0 * smooth(cy - 0.7, cy + 0.7, y) + 0.5 * smooth(cy - 0.7, cy + 0.7, y) * noise.noise(Vector((x * 0.6, y * 0.6, 5.5)))
    # 左の小さな丘
    h += 1.6 * math.exp(-(((x + 11) / 4) ** 2 + ((y - 4) / 4) ** 2))
    return h


def terrain():
    bm = bmesh.new()
    n, size = 220, 90.0
    bmesh.ops.create_grid(bm, x_segments=n, y_segments=n, size=size / 2)
    for v in bm.verts:
        v.co.y += 15
        v.co.z = height(v.co.x, v.co.y)
    me = bpy.data.meshes.new("terrain")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("terrain", me)
    bpy.context.collection.objects.link(o)
    for p in me.polygons:
        p.use_smooth = True
    o.data.materials.append(env.terrain_material(GREY_Y))
    # 草（平らな所だけ）
    vg = o.vertex_groups.new(name="grass")
    me.update()
    for v in me.vertices:
        w = max(0.0, (v.normal.z - 0.85) / 0.15)
        ry = RIVER_Y + 0.8 * math.sin(v.co.x * 0.18)
        if abs(v.co.y - ry) < 1.4:
            w = 0.0
        vg.add([v.index], w, "REPLACE")
    ps = o.modifiers.new("grass", "PARTICLE_SYSTEM").particle_system
    st = ps.settings
    st.type = "HAIR"
    st.count = 160000
    st.hair_length = 0.09
    st.root_radius = 0.6
    st.tip_radius = 0.0
    st.radius_scale = 0.02
    st.material = 2
    ps.vertex_group_density = "grass"
    ps.vertex_group_length = "grass"
    ps.seed = 3
    o.data.materials.append(env.grass_hair_material(GREY_Y))
    # 水
    bpy.ops.mesh.primitive_plane_add(size=90, location=(0, 15, -0.45))
    w = bpy.context.active_object
    w.data.materials.append(env.water())
    return o


def gz(x, y):
    return height(x, y)


def grey(y):
    return y > GREY_Y


# ---------------------------------------------------------------- 部品
def rock(x, y, s=1.0, z=None, mat=None, seed=0):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=s, location=(x, y, (gz(x, y) if z is None else z)))
    r = bpy.context.active_object
    r.scale = (1.0, 0.8, 0.6)
    tex = bpy.data.textures.new("rk", "VORONOI")
    tex.noise_scale = 0.6
    d = r.modifiers.new("d", "DISPLACE")
    d.texture = tex
    d.strength = 0.35 * s
    r.rotation_euler = (0, 0, seed)
    for p in r.data.polygons:
        p.use_smooth = True
    r.data.materials.append(mat or env.stone("#8b8478", grey=grey(y)))
    return r


def house(x, y, rot=0, wall="#e8dcc4", roof="#b0523a", lean=0.0, tall=1.0):
    g = grey(y)
    before = set(bpy.data.objects)
    objs = []
    w, d, h = 2.4, 2.2, 2.0 * tall
    bpy.ops.mesh.primitive_cube_add(location=(0, 0, h / 2))
    b = bpy.context.active_object
    b.scale = (w / 2, d / 2, h / 2)
    bpy.ops.object.transform_apply(scale=True)
    b.data.materials.append(env.plaster(wall, grey=g))
    bv = b.modifiers.new("bv", "BEVEL")
    bv.width = 0.04
    objs.append(b)
    wd = env.wood("#6a4428", grey=g)
    # 木の柱と梁
    for sx in (-1, 1):
        for sy in (-1, 1):
            C.tube("post", (sx * w / 2, sy * d / 2 - 0.02 * sy, 0), (sx * w / 2, sy * d / 2, h), 0.08, wd)
    for z in (0.05, h):
        C.tube("beam", (-w / 2, -d / 2 - 0.03, z), (w / 2, -d / 2 - 0.03, z), 0.07, wd)
    C.tube("brace", (-w / 2, -d / 2 - 0.04, 0.1), (-w / 2 + 0.8, -d / 2 - 0.04, h - 0.1), 0.05, wd)
    # 屋根
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=2.1, depth=1.6 * tall, location=(0, 0, h + 0.8 * tall))
    r = bpy.context.active_object
    r.rotation_euler = (0, 0, math.radians(45))
    r.scale = (1.15, 1.05, 1.0)
    r.data.materials.append(env.tiles(roof, grey=g))
    objs.append(r)
    # 戸と窓
    bpy.ops.mesh.primitive_cube_add(location=(0.3, -d / 2 - 0.02, 0.6))
    dr = bpy.context.active_object
    dr.scale = (0.35, 0.04, 0.6)
    dr.data.materials.append(env.wood("#7a4a2a", grey=g))
    objs.append(dr)
    for sx in (-0.65,):
        bpy.ops.mesh.primitive_cube_add(location=(sx, -d / 2 - 0.02, 1.25 * tall))
        wn = bpy.context.active_object
        wn.scale = (0.3, 0.03, 0.3)
        wn.data.materials.append(env.flat("#2d3a44" if not g else "#55585a", 0.2))
        objs.append(wn)
    # 煙突
    bpy.ops.mesh.primitive_cube_add(location=(0.7, 0.4, h + 1.2 * tall))
    ch = bpy.context.active_object
    ch.scale = (0.2, 0.2, 0.5)
    ch.data.materials.append(env.stone("#8a7f72", grey=g))
    objs.append(ch)
    objs = [o for o in bpy.data.objects if o not in before]
    root = FG.group(objs, (x, y, gz(x, y) - 0.15), rot, name="house")
    root.rotation_euler = (lean, lean * 0.6, math.radians(rot))  # ゆがんだ家
    return root


def tree(x, y, s=1.0, z=None):
    g = grey(y)
    base = gz(x, y) if z is None else z
    objs = []
    trunk_top = Vector((0.15 * s, 0.05, 2.2 * s))
    C.tube("trunk", (0, 0, -0.2), trunk_top, 0.18 * s, env.wood("#5a3c26", grey=g, scale=3))
    objs.append(bpy.context.active_object)
    lf = env.leaves("#4f8a3a" if rng.random() > 0.4 else "#6a9a3a", grey=g)
    for i in range(7):
        a = i / 7 * math.tau
        p = trunk_top + Vector((math.cos(a) * 0.8 * s, math.sin(a) * 0.8 * s, (rng.random() - 0.3) * 0.7 * s))
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=(0.7 + rng.random() * 0.4) * s, location=p)
        c = bpy.context.active_object
        tex = bpy.data.textures.new("lf", "CLOUDS")
        tex.noise_scale = 0.3
        dm = c.modifiers.new("d", "DISPLACE")
        dm.texture = tex
        dm.strength = 0.3 * s
        for pp in c.data.polygons:
            pp.use_smooth = True
        c.data.materials.append(lf)
        objs.append(c)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1.0 * s, location=trunk_top + Vector((0, 0, 0.6 * s)))
    c = bpy.context.active_object
    c.data.materials.append(lf)
    objs.append(c)
    return FG.group(objs, (x, y, base), rng.random() * 360, name="tree")


def leaf_material(color="#5a8f3c"):
    """葉の板（T-104）。Unity では Nendo/Foliage（透かし・両面・風で揺れる）になる。"""
    m = bpy.data.materials.new("foliage")
    m["nendo_kind"] = "foliage"
    m["nendo_color"] = color.lstrip("#").lower()
    m.use_nodes = True
    return m


def tree_cards(x, y, s=1.0, z=None, seed=3, color="#5a8f3c"):
    """葉を板の束で表す木（設計 8.2、T-104）。幹と枝、葉のかたまり（板を十数枚）と、暗い芯。"""
    import random as _r
    r = _r.Random(seed)
    base = gz(x, y) if z is None else z
    before = set(bpy.data.objects)
    bark = env.wood("#5a3c26", scale=3)
    top = Vector((0.12 * s, 0.05 * s, 2.1 * s))
    C.tube("trunk", (0, 0, -0.2), top, 0.17 * s, bark)
    crowns = [top + Vector((0, 0, 0.55 * s))]
    for k in range(3):
        a = k / 3 * math.tau + r.uniform(-0.3, 0.3)
        tip = top + Vector((math.cos(a) * 0.8 * s, math.sin(a) * 0.8 * s, r.uniform(0.2, 0.6) * s))
        C.tube("branch", top - Vector((0, 0, 0.3 * s)), tip, 0.07 * s, bark)
        crowns.append(tip)
    leaf = leaf_material(color)
    core_mat = env.leaves("#36602a")
    verts, faces, normals, uvs = [], [], [], []
    for c in crowns:
        rad = (0.85 if c is crowns[0] else 0.65) * s
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=rad * 0.62, location=c)
        core = bpy.context.active_object
        core.data.materials.append(core_mat)
        for p in core.data.polygons:
            p.use_smooth = True
        for i in range(14):
            # かたまりの表面近くに、外を向いた板を置く
            u, v = r.uniform(-1, 1), r.uniform(0, math.tau)
            dirv = Vector((math.sqrt(1 - u * u) * math.cos(v), math.sqrt(1 - u * u) * math.sin(v), u * 0.8 + 0.2)).normalized()
            center = c + dirv * rad * r.uniform(0.35, 0.75)
            size = rad * r.uniform(0.9, 1.3)
            t1 = dirv.orthogonal().normalized()
            t1.rotate(__import__("mathutils").Quaternion(dirv, r.uniform(0, math.tau)))
            t2 = dirv.cross(t1).normalized()
            i0 = len(verts)
            for (a1, a2), uv in zip(((-1, -1), (1, -1), (1, 1), (-1, 1)), ((0, 0), (1, 0), (1, 1), (0, 1))):
                pv = center + t1 * a1 * size * 0.5 + t2 * a2 * size * 0.5
                verts.append(pv)
                normals.append((pv - c).normalized())   # 丸いかたまりのように光が当たる
                uvs.append(uv)
            faces.append((i0, i0 + 1, i0 + 2, i0 + 3))
    me = bpy.data.meshes.new("leafcards")
    me.from_pydata([tuple(v) for v in verts], [], faces)
    uvl = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            uvl.data[li].uv = uvs[me.loops[li].vertex_index]
    me.normals_split_custom_set_from_vertices([tuple(n) for n in normals])
    cards = bpy.data.objects.new("leafcards", me)
    bpy.context.collection.objects.link(cards)
    me.materials.append(leaf)
    objs = [o for o in bpy.data.objects if o not in before]
    return FG.group(objs, (x, y, base), r.uniform(0, 360), name="tree")


def fence(x0, y0, x1, y1, n):
    wd = env.wood("#9a7048", grey=grey(y0))
    for i in range(n):
        t = i / (n - 1)
        x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        z = gz(x, y)
        C.tube("post", (x, y, z - 0.2), (x + 0.03 * math.sin(i), y, z + 0.9), 0.07, wd)
    for hz in (0.45, 0.75):
        C.tube("rail", (x0, y0, gz(x0, y0) + hz), (x1, y1, gz(x1, y1) + hz), 0.045, wd)


def bridge(x, y0, y1, width=1.6):
    wd = env.wood("#8a6040")
    n = 12
    for i in range(n):
        t = i / (n - 1)
        y = y0 + (y1 - y0) * t
        z = max(gz(x, y0), gz(x, y1)) - 0.05 + 0.35 * math.sin(t * math.pi)
        bpy.ops.mesh.primitive_cube_add(location=(x, y, z))
        p = bpy.context.active_object
        p.scale = (width / 2, 0.16, 0.05)
        p.rotation_euler = (0.03 * math.sin(i * 3.1), 0.02 * math.cos(i), 0)
        p.data.materials.append(wd)
    for sx in (-1, 1):
        C.tube("rope", (x + sx * width / 2, y0, gz(x, y0) + 0.7), (x + sx * width / 2, y1, gz(x, y1) + 0.7), 0.03,
               env.flat("#c9b48a", 0.8))


def crate(x, y, s=0.6, rot=0):
    bpy.ops.mesh.primitive_cube_add(location=(x, y, gz(x, y) + s / 2 - 0.05))
    c = bpy.context.active_object
    c.scale = (s / 2,) * 3
    c.rotation_euler = (0, 0, math.radians(rot))
    bv = c.modifiers.new("bv", "BEVEL")
    bv.width = 0.03
    c.data.materials.append(env.wood("#a07a4a", grey=grey(y), scale=2))


def barrel(x, y):
    bpy.ops.mesh.primitive_cylinder_add(radius=0.35, depth=0.9, location=(x, y, gz(x, y) + 0.4))
    b = bpy.context.active_object
    b.data.materials.append(env.wood("#8a5a34", grey=grey(y), scale=4))
    for z in (0.15, 0.65):
        bpy.ops.mesh.primitive_torus_add(location=(x, y, gz(x, y) + z), major_radius=0.36, minor_radius=0.025)
        bpy.context.active_object.data.materials.append(env.flat("#3a3634", 0.4))


def flowers(x, y, n=14, colors=("#e8c64a", "#e0604a", "#f2f0ea", "#c46ab0")):
    for i in range(n):
        px, py = x + rng.uniform(-1.2, 1.2), y + rng.uniform(-0.8, 0.8)
        z = gz(px, py)
        C.tube("stem", (px, py, z - 0.05), (px, py, z + 0.25), 0.01, env.flat("#4a7a2a"))
        col = colors[i % len(colors)] if not grey(py) else "#b0aeaa"
        C.blob("flower", (px, py, z + 0.27), (0.05, 0.05, 0.03), env.flat(col, 0.5), subdiv=1)


def lantern(x, y):
    z = gz(x, y)
    C.tube("lpost", (x, y, z - 0.2), (x, y, z + 2.0), 0.06, env.flat("#3a3634", 0.4))
    C.blob("lamp", (x, y, z + 2.1), (0.15, 0.15, 0.2), FG.emissive("lamp", "#ffcf7a", 3.0))


def well(x, y):
    z = gz(x, y)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.8, depth=0.8, location=(x, y, z + 0.3))
    bpy.context.active_object.data.materials.append(env.stone("#8f877a", scale=5))
    for sx in (-1, 1):
        C.tube("wpost", (x + sx * 0.7, y, z), (x + sx * 0.7, y, z + 1.8), 0.06, env.wood("#6a4428"))
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=1.1, depth=0.6, location=(x, y, z + 2.1))
    r = bpy.context.active_object
    r.rotation_euler = (0, 0, math.radians(45))
    r.data.materials.append(env.tiles("#7a4a3a"))


def floating_rock(x, y, z, s=1.0, with_tree=True):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=4, radius=1.6 * s, location=(x, y, z))
    r = bpy.context.active_object
    r.scale = (1.0, 0.9, 1.3)
    tex = bpy.data.textures.new("fr", "VORONOI")
    tex.noise_scale = 0.5
    dm = r.modifiers.new("d", "DISPLACE")
    dm.texture = tex
    dm.strength = 0.5 * s
    for p in r.data.polygons:
        p.use_smooth = True
    r.data.materials.append(env.stone("#857a6c", grey=grey(y)))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=1.5 * s, location=(x, y, z + 1.05 * s))
    top = bpy.context.active_object
    top.scale = (1.0, 0.9, 0.18)
    for p in top.data.polygons:
        p.use_smooth = True
    top.data.materials.append(env.leaves("#6a9a3a", grey=grey(y)))
    if with_tree:
        tree(x + 0.3 * s, y, 0.5 * s, z=z + 1.2 * s)


def giant_spool(x, y, rot=20):
    """大きすぎる糸巻き（不思議さ）"""
    g = grey(y)
    z = gz(x, y)
    objs = []
    for sy in (-1, 1):
        bpy.ops.mesh.primitive_cylinder_add(radius=1.5, depth=0.3, location=(0, sy * 1.0, 0))
        o = bpy.context.active_object
        o.rotation_euler = (math.pi / 2, 0, 0)
        o.data.materials.append(env.plaster("#d9b48a", grey=g))
        objs.append(o)
    bpy.ops.mesh.primitive_cylinder_add(radius=1.1, depth=1.75, location=(0, 0, 0))
    th = bpy.context.active_object
    th.rotation_euler = (math.pi / 2, 0, 0)
    th.data.materials.append(env.tiles("#c0504a" if not g else "#9e9c98", grey=g))
    objs.append(th)
    FG.group(objs, (x, y, z + 1.35), rot, name="spool")


def giant_button(x, y):
    z = gz(x, y)
    bpy.ops.mesh.primitive_cylinder_add(radius=1.3, depth=0.35, location=(x, y, z + 1.0))
    b = bpy.context.active_object
    b.rotation_euler = (math.radians(70), 0, math.radians(20))
    b.data.materials.append(env.flat("#3a6fa8" if not grey(y) else "#8e8e8c", 0.3))


def clay_puddle(x, y):
    z = gz(x, y)
    c = FG.Clay("#a5785a", bump=0.9, rough=0.35)
    c.ellip((x, y, z + 0.02), (0.95, 0.75, 0.12), r=0.1)
    for dx, dy, r in [(0.3, 0.1, 0.16), (-0.25, 0.2, 0.12), (0.05, -0.25, 0.1), (-0.4, -0.2, 0.08)]:
        c.ball((x + dx, y + dy, z + 0.12), r)
    c.finish(0.02)


def color_fountain(x, y):
    z = gz(x, y)
    bpy.ops.mesh.primitive_torus_add(location=(x, y, z + 0.2), major_radius=1.4, minor_radius=0.32)
    t = bpy.context.active_object
    t.data.materials.append(env.stone("#9a958c", grey=True, scale=4))
    bpy.ops.mesh.primitive_cylinder_add(radius=1.3, depth=0.1, location=(x, y, z + 0.25))
    bpy.context.active_object.data.materials.append(env.water(grey=True))
    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.35, depth=1.6, location=(x, y, z + 1.2))
    cr = bpy.context.active_object
    cr.data.materials.append(env.flat("#c8c8c8", 0.1))


def ladder_on_cliff(x, y):
    z0 = gz(x, y - 0.8)
    wd = env.wood("#9a7048", grey=grey(y))
    top = (x, y + 0.6, gz(x, y + 1.6) + 0.4)
    for sx in (-0.3, 0.3):
        C.tube("lrail", (x + sx, y - 0.8, z0), (top[0] + sx, top[1], top[2]), 0.05, wd)
    for i in range(1, 9):
        t = i / 9
        p0 = Vector((x - 0.3, y - 0.8, z0)).lerp(Vector((top[0] - 0.3, top[1], top[2])), t)
        C.tube("rung", p0, p0 + Vector((0.6, 0, 0)), 0.035, wd)


# ---------------------------------------------------------------- 村全体
def build_world():
    terrain()
    env.sky(sun_elev=24, sun_rot=150, strength=0.35)
    sun = C.sun("sun", (66, 0, 150), 4.2, "#ffe2b8", angle=1.5)
    # 色のある村
    house(-6.5, 3.2, 12, lean=0.04)
    house(5.2, 2.8, -18, wall="#efe6d2", roof="#3f6f9a", lean=-0.05, tall=1.25)
    house(9.5, 10.5, -8, wall="#e6d2b0", roof="#9a4a32")
    house(-4.0, 11.5, 25, lean=0.08, tall=0.9)
    for x, y, s in [(-10, 0, 1.1), (7.5, -3.5, 0.9), (12, 4, 1.2), (-12, 9, 1.0), (-6.5, 12.8, 0.8), (14, 11, 1.1),
                    (-15, 4, 1.3)]:
        tree(x, y, s)
    fence(-3.5, -1.0, -0.5, 0.2, 6)
    bridge(1.2, RIVER_Y - 1.9, RIVER_Y + 1.6)
    well(-2.2, 4.8)
    for x, y, r in [(3.4, 0.6, 10), (3.9, 1.2, 40), (3.5, 1.0, 0)]:
        crate(x, y, 0.55, r)
    barrel(4.4, 0.0)
    flowers(-1.2, 2.0)
    flowers(7.0, 5.0)
    flowers(-8.0, 6.0, 10)
    lantern(-0.5, 3.8)
    lantern(2.6, 5.0)
    for x, y, s in [(-5, 7.5, 0.6), (6.5, 7.0, 0.5), (-9, 7, 0.8), (11, 7.5, 0.7), (0, -4, 0.4)]:
        rock(x, y, s, seed=x)
    giant_spool(-9.5, 13.0)
    # 住人
    FG.group(FG.villager("#7d9cc4", hat_hex="#c9a06a"), (-1.4, 4.4, gz(-1.4, 4.4) - 0.05), 200)
    FG.group(FG.villager("#c47d7d", height=0.85), (6.2, 1.4, gz(6.2, 1.4) - 0.05), 150)
    # 灰色の高台
    color_fountain(2.0, 22.0)
    house(-5.0, 21.0, 10, lean=0.1, tall=1.1)
    house(8.0, 23.5, -25, lean=-0.06)
    for x, y, s in [(-10, 20, 1.2), (12, 19, 1.1), (5, 27, 1.3), (-3, 27, 1.0)]:
        tree(x, y, s)
    giant_button(13.0, 24.0)
    ladder_on_cliff(-1.5, CLIFF_Y - 0.4)
    for x, y, s in [(-7, 18.5, 0.7), (9, 18.8, 0.6)]:
        rock(x, y, s, seed=y)
    # 崖のふもとの岩
    for i in range(16):
        x = -16 + i * 2.1 + rng.uniform(-0.6, 0.6)
        cy = CLIFF_Y + 1.8 * math.sin(x * 0.15) - 1.0
        rock(x, cy + rng.uniform(-0.4, 0.2), rng.uniform(0.35, 0.8), seed=i)
    # 空に浮かぶ岩
    floating_rock(-14, 30, 9, 1.4)
    floating_rock(11, 34, 12, 1.8)
    floating_rock(24, 26, 7, 1.0, False)
    return sun
