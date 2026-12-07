"""主人公の4ポーズと、敵5種類を描く（確かめ用と、資料用）。

Blender -b --factory-startup --python tools/blender/figures_sheet.py -- <出力フォルダ>
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import clay_lib as C  # noqa: E402
import env  # noqa: E402
import figures as FG  # noqa: E402

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp"
os.makedirs(OUT, exist_ok=True)


def studio(bg="#d9d6cf"):
    C.soft_world(bg, 0.5)
    bpy.ops.mesh.primitive_plane_add(size=40)
    bpy.context.active_object.data.materials.append(env.stone("#b8b2a6", scale=0.8))
    C.sun("sun", (50, 0, 30), 3.5, "#fff0da", angle=3)
    C.area_light("fill", (3, -3, 2), (0, 0, 0.8), 400, 4, "#dfe9ff")


def shot(name, w, h, cam, tgt, lens=50, samples=48):
    for o in [o for o in bpy.data.objects if o.type == "CAMERA"]:
        bpy.data.objects.remove(o)
    C.camera(cam, tgt, lens)
    C.setup_render(bpy.context.scene, w, h, samples=samples)
    C.render_to(os.path.join(OUT, name))


# 主人公の4ポーズ（斜め後ろ＝手袋が見える側から1枚、前から1枚）
for pose in ("idle", "run", "swing", "knead"):
    C.reset_scene()
    studio()
    objs = FG.hero(pose)
    if pose == "swing":
        objs += FG.hammer_in_hands(pose)
    if pose == "knead":
        objs += FG.clay_lump((0.01, -0.42, 0.93), 0.1)
    FG.group(objs, (0, 0, 0), 0)
    shot(f"hero3_{pose}_front.png", 700, 900, (1.4, -3.4, 1.35), (0, 0, 0.85), 55)
    shot(f"hero3_{pose}_back.png", 700, 900, (2.6, 2.2, 1.6), (0, 0, 0.9), 55)

# 敵5種類（横に並べて1枚）
C.reset_scene()
studio("#cfcbd2")
xs = [-3.6, -1.9, 0.0, 2.0, 3.8]
for (eid, name, fn), x in zip(FG.ENEMIES, xs):
    objs = fn()
    z = 1.2 if eid == "irosui" else 0
    FG.group(objs, (x, 0, z), 0)
shot("enemies_lineup.png", 1920, 800, (0, -9.5, 1.8), (0.1, 0, 1.0), 36, 64)
print("DONE")
