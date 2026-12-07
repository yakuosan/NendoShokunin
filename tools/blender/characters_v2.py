"""主人公のデザイン案（第2版）：人の形、可愛さ控えめ、ふにゃふにゃの体、チャームポイント違いの3案。

Blender -b --factory-startup --python tools/blender/characters_v2.py -- <出力フォルダ>
出力：char2_<id>_main.png / _front.png / _side.png
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import clay_lib as C  # noqa: E402

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp"
os.makedirs(OUT, exist_ok=True)


def limb(points, r, mat):
    """関節で少し曲がった、だらんとした手足。"""
    for p0, p1 in zip(points, points[1:]):
        C.tube("limb", p0, p1, r, mat)
    for p in points[1:-1]:
        C.blob("joint", p, (r * 1.05,) * 3, mat, subdiv=1)


def base_body(skin_hex, cloth_hex, pants_hex, shoe_hex, head_tilt=8, big_right_hand=None):
    skin = C.clay_material("skin", skin_hex)
    cloth = C.clay_material("cloth", cloth_hex)
    pants = C.clay_material("pants", pants_hex)
    shoe = C.clay_material("shoe", shoe_hex)
    eye = C.glossy_material("eye", "#221d1b", 0.35)

    # 足：少し外向き、ひざがゆるく曲がる
    for s in (-1, 1):
        limb([(s * 0.1, 0, 0.64), (s * 0.16, -0.09, 0.37), (s * 0.14, 0.0, 0.11)], 0.078, pants)
        C.blob("foot", (s * 0.15, -0.06, 0.055), (0.085, 0.13, 0.055), shoe, rot=(0, 0, s * -12))
    C.blob("hips", (0, 0, 0.67), (0.23, 0.17, 0.15), pants)
    # 胴：少し前かがみ
    C.blob("torso", (0, 0.0, 0.93), (0.25, 0.19, 0.31), cloth, rot=(12, 0, 0))
    # 頭：首なしで胴にのる。少し傾ける
    C.blob("head", (0.02, -0.06, 1.33), (0.19, 0.18, 0.21), skin, rot=(0, head_tilt, 0))
    # 目：小さな点（ハイライトなし）
    for s in (-1, 1):
        C.blob("eye", (0.02 + s * 0.068, -0.225, 1.36 - s * 0.006), (0.022, 0.01, 0.016), eye, subdiv=1)
    # 腕：長く、だらんと下がる
    for s in (-1, 1):
        hand_r = big_right_hand if (s == 1 and big_right_hand) else 0.07
        wrist = (s * 0.31, -0.12, 0.6)
        limb([(s * 0.21, 0.0, 1.07), (s * 0.35, 0.0, 0.84), wrist], 0.066, cloth)
        hand_mat = C.clay_material("glove", "#7a4e33") if (s == 1 and big_right_hand) else skin
        C.blob("hand", (wrist[0] + s * 0.01, wrist[1] - 0.01, wrist[2] - hand_r * 0.8),
               (hand_r, hand_r * 0.85, hand_r * 1.1), hand_mat)
    return skin, cloth


def build_scarf():
    """A：長いマフラー（走るとなびく、ふにゃふにゃ感の見せ場）"""
    base_body("#d9b08a", "#7f8f6a", "#5b5148", "#4a3a30")
    scarf = C.clay_material("scarf", "#d2553f")
    C.blob("scarf_ring", (0, -0.03, 1.16), (0.22, 0.2, 0.08), scarf)
    # 後ろへ垂れて揺れる、長いしっぽ
    pts = [(0.08, 0.15, 1.18), (0.12, 0.26, 1.05), (0.15, 0.32, 0.88), (0.13, 0.36, 0.72), (0.18, 0.4, 0.58)]
    for i, p in enumerate(pts):
        C.blob("scarf_tail", p, (0.07, 0.035, 0.09), scarf, rot=(20 + i * 5, 0, 10))
    C.blob("scarf_end", (0.2, 0.42, 0.5), (0.08, 0.03, 0.05), scarf)


def build_thumb():
    """B：おでこの大きな指の跡と、耳にはさんだ木のヘラ"""
    base_body("#c98a5e", "#e2d6bf", "#6d7a86", "#3f3a36", head_tilt=-6)
    # 指の跡：おでこのへこみ（色を少し濃くし、輪の筋を強く）
    dent = C.clay_material("thumbprint", "#c48a62", bump=0.7, scale=90.0)
    C.blob("thumbprint", (0.03, -0.205, 1.44), (0.07, 0.02, 0.055), dent, rot=(-20, 0, 0))
    # 木のヘラ
    wood = C.clay_material("spatula", "#b98a55")
    C.tube("spatula_handle", (-0.19, 0.12, 1.38), (-0.2, -0.1, 1.43), 0.018, wood)
    C.blob("spatula_blade", (-0.2, -0.17, 1.44), (0.02, 0.08, 0.04), wood)
    # 職人の前掛け
    C.blob("apron", (0, -0.2, 0.8), (0.21, 0.04, 0.24), C.clay_material("apron", "#8a6a4f"), rot=(-6, 0, 0))


def build_glove():
    """C：片方だけ大きな職人の手袋と、おでこのゴーグル"""
    base_body("#d7a67c", "#c9a548", "#4f5a63", "#3a3330", head_tilt=4, big_right_hand=0.14)
    strap = C.clay_material("strap", "#3b3431")
    lens = C.glossy_material("lens", "#7fb7c9", 0.08)
    C.blob("goggle_strap", (0.02, -0.05, 1.43), (0.195, 0.185, 0.035), strap)
    for s in (-1, 1):
        C.blob("goggle_lens", (0.02 + s * 0.07, -0.215, 1.45), (0.05, 0.03, 0.045), lens)
        C.blob("goggle_rim", (0.02 + s * 0.07, -0.205, 1.45), (0.058, 0.025, 0.053), strap)


DESIGNS = [
    ("a", build_scarf, "#d5dde3"),
    ("b", build_thumb, "#e6dccd"),
    ("c", build_glove, "#dcdcd5"),
]


def stage(bg_hex):
    C.soft_world(bg_hex, 0.55)
    floor = C.clay_material("floor", bg_hex, bump=0.1, scale=2.0)
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0))
    bpy.context.active_object.data.materials.append(floor)
    C.area_light("key", (-2.6, -3.0, 3.6), (0, 0, 0.8), 1300, 3.0, "#fff1de")
    C.area_light("fill", (3.0, -2.0, 1.8), (0, 0, 0.8), 350, 3.0, "#dfe9ff")
    C.area_light("rim", (0.5, 3.0, 2.8), (0, 0, 1.0), 700, 1.8, "#ffffff")


VIEWS = {
    "main": ((1.7, -2.8, 1.35), 1000, 1000, 55, 0.78),
    "front": ((0.0, -3.6, 0.9), 500, 500, 55, 0.78),
    "side": ((3.6, 0.0, 0.9), 500, 500, 55, 0.78),
}

def main():
  for did, build, bg in DESIGNS:
    scn = C.reset_scene()
    stage(bg)
    build()
    for vname, (loc, w, h, lens, tz) in VIEWS.items():
        for o in [o for o in bpy.data.objects if o.type == "CAMERA"]:
            bpy.data.objects.remove(o)
        C.camera(loc, (0, 0, tz), lens)
        C.setup_render(scn, w, h, samples=64 if vname == "main" else 32)
        C.render_to(os.path.join(OUT, f"char2_{did}_{vname}.png"))
  print("DONE")


if __name__ == "__main__":
    main()
