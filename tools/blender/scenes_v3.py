"""ゲーム画面のモック（第3版）の3D場面を描く。

Blender -b --factory-startup --python tools/blender/scenes_v3.py -- <出力フォルダ> [shot ...]
出力：scene3_<shot>.png と scene3_points.json
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from bpy_extras.object_utils import world_to_camera_view  # noqa: E402
from mathutils import Vector  # noqa: E402
import clay_lib as C  # noqa: E402
import figures as FG  # noqa: E402
import world as W  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["/tmp"]
OUT = args[0]
SHOTS = args[1:] or ["explore", "combat", "title"]
os.makedirs(OUT, exist_ok=True)
pts_path = os.path.join(OUT, "scene3_points.json")
points = json.load(open(pts_path)) if os.path.exists(pts_path) else {}


def project(cam, pts):
    bpy.context.view_layer.update()
    scn = bpy.context.scene
    res = {}
    for k, p in pts.items():
        v = world_to_camera_view(scn, cam, Vector(p))
        res[k] = [round(v.x * scn.render.resolution_x), round((1 - v.y) * scn.render.resolution_y)]
    return res


def hero_at(x, y, rot, pose, extra=None):
    objs = FG.hero(pose)
    if pose == "swing":
        objs += FG.hammer_in_hands(pose)
    if extra:
        objs += extra
    return FG.group(objs, (x, y, W.gz(x, y) - 0.04), rot, name="hero")


def render(name, cam_loc, tgt, lens, samples=96):
    cam = C.camera(cam_loc, tgt, lens)
    C.setup_render(bpy.context.scene, 1920, 1080, samples=samples)
    bpy.context.scene.view_settings.exposure = -0.2
    return cam


for shot in SHOTS:
    C.reset_scene()
    W.build_world()
    if shot == "explore":
        # 走っている主人公を、手袋（体の +X）側の斜め後ろから
        hero_at(0.6, -1.0, 168, "run")
        W.clay_puddle(2.6, 1.6)
        cam = render(shot, (-2.0, -6.2, 2.4), (1.6, 6.0, 0.9), 30)
        points[shot] = project(cam, {"hero": (0.6, -1.0, W.gz(0.6, -1) + 1.0), "puddle": (2.6, 1.6, W.gz(2.6, 1.6) + 0.2),
                                     "fountain": (2.0, 22.0, W.gz(2, 22) + 1.5), "ladder": (-1.5, 16.2, W.gz(-1.5, 16.2)),
                                     "bridge": (1.2, 7.0, W.gz(1.2, 5.5) + 0.5)})
    elif shot == "combat":
        hx, hy = 0.4, 9.6
        hero_at(hx, hy, 160, "swing")
        e = [("nigori", 1.6, 12.0, 200), ("katabutsu", -1.6, 13.0, 170), ("dorokko", 2.6, 10.9, 230),
             ("dorokko", 3.2, 11.7, 210), ("doronage", 4.2, 14.2, 200)]
        fns = {k: f for k, _, f in FG.ENEMIES}
        for k, x, y, r in e:
            FG.group(fns[k](), (x, y, W.gz(x, y) - 0.05), r, name=k)
        FG.group(FG.irosui(), (0.2, 14.0, W.gz(0.2, 14.0) + 2.4), 190, name="irosui")
        # 倒した敵：ぺたんとつぶれた粘土
        c = FG.Clay("#6f6a78", bump=0.8, rough=0.35)
        z = W.gz(-0.6, 11.0)
        c.ellip((-0.6, 11.0, z + 0.02), (0.6, 0.5, 0.07), r=0.1)
        for dx, dy in [(0.7, 0.2), (-0.6, 0.4), (0.2, -0.65)]:
            c.ball((-0.6 + dx, 11.0 + dy, z + 0.05), 0.08)
        c.finish(0.02)
        cam = render(shot, (2.9, 5.6, 2.6), (0.6, 12.4, 1.0), 30)
        points[shot] = project(cam, {"target": (1.6, 12.0, W.gz(1.6, 12) + 0.7), "target_head": (1.6, 12.0, W.gz(1.6, 12) + 1.45),
                                     "hero": (hx, hy, W.gz(hx, hy) + 1.0), "squash": (-0.6, 11.0, W.gz(-0.6, 11.0)),
                                     "irosui": (0.2, 14.0, W.gz(0.2, 14.0) + 2.4)})
    elif shot == "title":
        lump = FG.clay_lump((0.01, -0.42, 0.93), 0.1)
        hero_at(0.8, -2.2, 30, "knead", lump)
        cam = render(shot, (2.9, -7.0, 1.6), (-2.6, 2.0, 1.5), 30)
    C.render_to(os.path.join(OUT, f"scene3_{shot}.png"))

json.dump(points, open(pts_path, "w"), indent=1)
print("DONE", points)
