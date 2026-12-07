"""主人公のデザイン案3つを、粘土の3Dで作って描く。

Blender -b --factory-startup --python tools/blender/characters.py -- <出力フォルダ>
出力：char_<id>_main.png（斜め前）、char_<id>_front.png、char_<id>_side.png
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import clay_lib as C  # noqa: E402

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp"
os.makedirs(OUT, exist_ok=True)


def eyes(x, y, z, r=0.035, parent=None):
    black = C.glossy_material("eye", "#1d1a1a", 0.12)
    for s in (-1, 1):
        C.blob("eye", (s * x, y, z), (r, r * 0.7, r * 1.2), black, parent=parent)
        hl = C.glossy_material("eye_hl", "#ffffff", 0.2)
        C.blob("eye_hl", (s * x + 0.01, y - r * 0.6, z + r * 0.5), (r * 0.3,) * 3, hl, subdiv=1)


def cheeks(x, y, z, parent=None):
    pink = C.clay_material("cheek", "#f39a9a", bump=0.15)
    for s in (-1, 1):
        C.blob("cheek", (s * x, y, z), (0.05, 0.015, 0.035), pink, rot=(0, 0, s * 20))


def hammer(hand, small=False):
    wood = C.clay_material("handle", "#a8744a")
    head = C.clay_material("hammerhead", "#8f8a84")
    hx, hy, hz = hand
    C.tube("handle", (hx, hy, hz - 0.08), (hx, hy - 0.05, hz + 0.32), 0.03, wood)
    C.lump_box("hammer_head", (hx, hy - 0.06, hz + 0.36), (0.3, 0.16, 0.16), head, rot=(10, 0, 0))


def ball(pos, r=0.12):
    C.blob("clay_ball", pos, (r, r, r * 0.95), C.clay_material("ball", "#8f8a84"))


def build_hito():
    """A：ねんどっこ（小さな人の職人）"""
    body = C.clay_material("body_a", "#d96a3a")
    skin = C.clay_material("skin_a", "#eda070")
    apron = C.clay_material("apron_a", "#f2e3c4")
    band = C.clay_material("band_a", "#3aa6a0")
    shoe = C.clay_material("shoe_a", "#6b4a35")
    for s in (-1, 1):
        C.blob("leg", (s * 0.12, 0, 0.1), (0.11, 0.13, 0.12), shoe)
    C.blob("body", (0, 0, 0.42), (0.28, 0.25, 0.3), body)
    C.blob("apron", (0, -0.2, 0.4), (0.22, 0.07, 0.25), apron, rot=(-8, 0, 0))
    C.blob("pocket", (0.06, -0.265, 0.35), (0.07, 0.02, 0.05), C.clay_material("pocket", "#e3cfa7"))
    C.blob("head", (0, 0, 0.92), (0.31, 0.29, 0.28), skin)
    C.blob("band", (0, 0.01, 1.1), (0.31, 0.29, 0.1), band)
    C.blob("band_knot", (0.24, 0.2, 1.12), (0.07, 0.05, 0.05), band)
    eyes(0.1, -0.265, 0.95)
    cheeks(0.18, -0.24, 0.87)
    for s in (-1, 1):
        sh = (s * 0.25, 0, 0.58)
        hand = (s * 0.4, -0.12, 0.36)
        C.tube("arm", sh, hand, 0.055, body)
        C.blob("hand", hand, (0.09, 0.09, 0.08), skin)
    hammer((0.4, -0.12, 0.36))


def build_kaeru():
    """B：ケロ（カエルの職人）"""
    green = C.clay_material("green_b", "#5fb84a")
    belly = C.clay_material("belly_b", "#d8ecb0")
    white = C.glossy_material("white_b", "#fbfbf5", 0.3)
    scarf = C.clay_material("scarf_b", "#f29a3c")
    for s in (-1, 1):
        C.blob("foot", (s * 0.2, -0.1, 0.05), (0.14, 0.18, 0.055), green)
    C.blob("body", (0, 0, 0.4), (0.38, 0.33, 0.36), green)
    C.blob("belly", (0, -0.25, 0.3), (0.26, 0.08, 0.2), belly)
    C.blob("apron", (0, -0.3, 0.26), (0.2, 0.05, 0.15), scarf, rot=(-10, 0, 0))
    for s in (-1, 1):
        C.blob("eye_bump", (s * 0.17, -0.05, 0.76), (0.13, 0.13, 0.12), green)
        C.blob("eye_white", (s * 0.17, -0.14, 0.79), (0.085, 0.06, 0.085), white)
    eyes(0.17, -0.2, 0.79, r=0.04)
    C.blob("mouth", (0, -0.31, 0.56), (0.13, 0.012, 0.012), C.glossy_material("mouth", "#3a2a25", 0.4))
    cheeks(0.22, -0.27, 0.6)
    for s in (-1, 1):
        sh = (s * 0.3, -0.05, 0.45)
        hand = (s * 0.42, -0.2, 0.3)
        C.tube("arm", sh, hand, 0.05, green)
        C.blob("hand", hand, (0.08, 0.08, 0.06), green)
    ball((0.44, -0.28, 0.42), 0.12)


def build_mochi():
    """C：モチ（粘土の精）"""
    cream = C.clay_material("cream_c", "#f4ede0", sss=0.2)
    leaf = C.clay_material("leaf_c", "#7cc46a")
    stem = C.clay_material("stem_c", "#5a9a48")
    for s in (-1, 1):
        C.blob("foot", (s * 0.13, -0.04, 0.05), (0.09, 0.11, 0.06), cream)
    C.blob("body", (0, 0, 0.42), (0.36, 0.34, 0.4), cream)
    C.blob("top", (0, 0.02, 0.78), (0.16, 0.16, 0.16), cream)
    C.tube("stem", (0, 0.02, 0.9), (0.02, 0.02, 1.06), 0.018, stem)
    C.blob("leaf_l", (-0.1, 0.02, 1.08), (0.11, 0.05, 0.03), leaf, rot=(0, -25, 10))
    C.blob("leaf_r", (0.11, 0.02, 1.1), (0.12, 0.05, 0.03), leaf, rot=(0, 25, -10))
    eyes(0.1, -0.33, 0.52, r=0.038)
    cheeks(0.19, -0.3, 0.44)
    C.blob("mouth", (0, -0.345, 0.45), (0.025, 0.01, 0.015), C.glossy_material("mouth", "#3a2a25", 0.4))
    for s in (-1, 1):
        C.blob("arm", (s * 0.36, -0.08, 0.38), (0.07, 0.07, 0.11), cream, rot=(0, s * 30, 0))
    # 板の型を持つ
    C.lump_box("board", (0.42, -0.2, 0.42), (0.08, 0.36, 0.5), C.clay_material("board", "#8f8a84"),
               rot=(0, 0, 15), bevel=0.25)


DESIGNS = [
    ("a", build_hito, "#cfe3e8"),
    ("b", build_kaeru, "#f2e2cf"),
    ("c", build_mochi, "#e2dcef"),
]


def stage(bg_hex):
    C.soft_world(bg_hex, 0.55)
    floor = C.clay_material("floor", bg_hex, bump=0.1, scale=2.0)
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0))
    f = bpy.context.active_object
    f.data.materials.append(floor)
    C.area_light("key", (-2.2, -2.6, 3.0), (0, 0, 0.5), 900, 2.5, "#fff1de")
    C.area_light("fill", (2.6, -1.6, 1.4), (0, 0, 0.5), 250, 3.0, "#dfe9ff")
    C.area_light("rim", (0.5, 2.6, 2.4), (0, 0, 0.7), 500, 1.5, "#ffffff")


VIEWS = {
    "main": ((1.5, -2.3, 1.15), 1000, 1000, 55),
    "front": ((0.0, -3.1, 0.7), 500, 500, 55),
    "side": ((3.1, 0.0, 0.7), 500, 500, 55),
}

for did, build, bg in DESIGNS:
    scn = C.reset_scene()
    stage(bg)
    build()
    for vname, (loc, w, h, lens) in VIEWS.items():
        for o in [o for o in bpy.data.objects if o.type == "CAMERA"]:
            bpy.data.objects.remove(o)
        C.camera(loc, (0, 0, 0.55), lens)
        C.setup_render(scn, w, h, samples=64 if vname == "main" else 32)
        C.render_to(os.path.join(OUT, f"char_{did}_{vname}.png"))
print("DONE")
