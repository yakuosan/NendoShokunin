"""主人公のデザイン案（第4版・5案）。体型、顔、服と色、チャームポイントを案ごとに変える。

Blender -b --factory-startup --python tools/blender/hero_designs.py -- <出力フォルダ>
出力：hero4_<id>_front.png / hero4_<id>_action.png / hero4_<id>_back.png
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
import clay_lib as C  # noqa: E402
import env  # noqa: E402
import figures as FG  # noqa: E402
from figures import Clay, POSES  # noqa: E402

DESIGNS = {
    "a": dict(name="どっしり", sx=1.25, leg=0.75, torso=0.9, arm=0.85, head=0.24, head_shape="round",
              skin="#d9a27a", top="#efe4cc", bottom="#b5532f", shoes="#4a3a30", outfit="overalls",
              eyes="sleepy", charm="spatula"),
    "b": dict(name="ひょろなが", sx=0.85, leg=1.25, torso=1.15, arm=1.3, head=0.17, head_shape="round",
              skin="#e2b48e", top="#5f8a5a", bottom="#3f4a58", shoes="#3a3330", outfit="sweater",
              eyes="mismatch", charm="scarf_cap"),
    "c": dict(name="てぶくろ", sx=1.05, leg=1.0, torso=1.0, arm=1.0, head=0.2, head_shape="round",
              skin="#d6a27a", top="#c99a2e", bottom="#56626b", shoes="#3d3430", outfit="jacket",
              eyes="lids", charm="glove_goggles"),
    "d": dict(name="ずきん", sx=1.0, leg=0.95, torso=1.0, arm=1.05, head=0.21, head_shape="sack",
              skin="#c9ab86", top="#a8553a", bottom="#5a5048", shoes="#3a302a", outfit="poncho",
              eyes="holes", charm="sack_back"),
    "e": dict(name="おやゆび", sx=1.1, leg=0.9, torso=0.95, arm=0.95, head=0.2, head_shape="thumb",
              skin="#d49870", top="#e6dccb", bottom="#4d6f8f", shoes="#3a3330", outfit="overalls",
              eyes="dots", charm="thumb_bandana"),
}


def joints(P, D):
    """ポーズの関節を、体型（幅・足・胴・腕・頭）に合わせて動かす。"""
    sx, leg, torso, arm = D["sx"], D["leg"], D["torso"], D["arm"]
    J = {}
    for k in ("hp", "kn", "an"):
        J[k] = [Vector((v[0] * sx, v[1], v[2] * leg if k != "an" else 0.1 + (v[2] - 0.1) * leg)) for v in P[k]]
    hips0 = Vector(P["hips"])
    J["hips"] = Vector((hips0.x, hips0.y, J["hp"][0].z + 0.04))
    rel = lambda v: J["hips"] + Vector(((v[0] - hips0.x) * sx, v[1] - hips0.y, (v[2] - hips0.z) * torso))  # noqa: E731
    J["chest"] = rel(P["chest"])
    J["sh"] = [rel(v) for v in P["sh"]]
    J["el"] = [J["sh"][i] + (Vector(P["el"][i]) - Vector(P["sh"][i])) * arm for i in (0, 1)]
    J["wr"] = [J["el"][i] + (Vector(P["wr"][i]) - Vector(P["el"][i])) * arm for i in (0, 1)]
    J["head"] = rel(P["head"]) + Vector((0, 0, (D["head"] - 0.2) * 1.0 - 0.07))
    return J


def build(D, pose="idle"):
    P = POSES[pose]
    J = joints(P, D)
    sx = D["sx"]
    skin, top, bottom, shoes = Clay(D["skin"]), Clay(D["top"]), Clay(D["bottom"]), Clay(D["shoes"], bump=0.4)
    hips, chest, head = J["hips"], J["chest"], J["head"]
    hr = D["head"]
    objs = []
    # 胴
    top.ellip(chest, (0.24 * sx, 0.19, 0.24 * D["torso"]), r=0.13)
    top.ellip(chest + Vector((0, -0.02, -0.17 * D["torso"])), (0.27 * sx, 0.21, 0.17), r=0.13)
    for i in (0, 1):
        top.ball(J["sh"][i] * 0.85 + chest * 0.15, 0.13)
    bottom.ellip(hips, (0.23 * sx, 0.18, 0.13), r=0.12)
    if D["outfit"] == "overalls":  # 胸当てとつり紐
        for dz in (0.02, -0.08, -0.18):
            bottom.capsule(chest + Vector((-0.1 * sx, -0.18, dz)), chest + Vector((0.1 * sx, -0.18, dz)), 0.075)
        for s in (-1, 1):
            bottom.capsule(chest + Vector((s * 0.1 * sx, -0.18, 0.1)), J["sh"][(s + 1) // 2] + Vector((0, -0.02, 0.06)), 0.03)
    if D["outfit"] == "jacket":  # ポケット
        for s in (-1, 1):
            bottom.ellip(chest + Vector((s * 0.12 * sx, -0.21, -0.2)), (0.07, 0.03, 0.06), r=0.05)
    if D["outfit"] == "poncho":  # 肩から広がるポンチョ
        top.ellip(chest + Vector((0, 0, 0.0)), (0.36 * sx, 0.28, 0.28), r=0.15)
        top.ellip(chest + Vector((0, 0, -0.2)), (0.4 * sx, 0.3, 0.14), r=0.12)
    if D["outfit"] == "sweater":  # 首のタートル
        top.ellip(chest + Vector((0, -0.01, 0.24 * D["torso"])), (0.12, 0.11, 0.07), r=0.08)
    # 頭
    neck = head * 0.55 + chest * 0.45
    if D["head_shape"] == "thumb":
        skin.ellip(head + Vector((0, 0, 0.06)), (hr * 0.85, hr * 0.8, hr * 1.35), r=0.12)
    elif D["head_shape"] == "sack":
        hood = Clay("#b9a27e", bump=1.2)
        hood.ellip(head, (hr, hr * 0.95, hr * 1.05), r=0.12)
        hood.ball(head + Vector((0, 0.05, hr * 1.05)), 0.07)  # 上の結び目
        hood.capsule(head + Vector((0, 0.05, hr * 1.1)), head + Vector((0.06, 0.12, hr * 1.4)), 0.025)
        hood.ellip(neck + Vector((0, 0, 0.02)), (0.15, 0.14, 0.06), r=0.08)  # しぼった首元
        hood_obj = hood.finish(0.02)
        objs.append(hood_obj)
    else:
        skin.ellip(head, (hr * 0.95, hr * 0.9, hr), r=0.12)
    if D["head_shape"] != "sack":
        skin.ball(neck, 0.15)
    # 腕
    for i in (0, 1):
        sh, el, wr = J["sh"][i], J["el"][i], J["wr"][i]
        r_arm = 0.1 if D["outfit"] != "poncho" else 0.09
        top.capsule(sh, el, r_arm * (1.1 if sx > 1.1 else 1.0))
        top.capsule(el, wr, r_arm * 0.9)
        d = (wr - el).normalized()
        if i == 1 and D["charm"] == "glove_goggles":
            g = Clay("#7a4b31", bump=0.8)
            g.ball(wr + d * 0.03, 0.1)
            g.ellip(wr + d * 0.14, (0.13, 0.11, 0.13), r=0.12)
            g.ball(wr + d * 0.12 + Vector((0.07, -0.05, 0.02)), 0.06)
            objs.append(g.finish())
        else:
            hs = 1.15 if D["sx"] > 1.1 else 1.0
            skin.ellip(wr + d * 0.09, (0.085 * hs, 0.075 * hs, 0.095 * hs), r=0.08)
    # 足
    for i in (0, 1):
        hp, kn, an = J["hp"][i], J["kn"][i], J["an"][i]
        rl = 0.12 * (1.1 if sx > 1.1 else (0.9 if sx < 0.9 else 1.0))
        bottom.capsule(hp, kn, rl)
        bottom.capsule(kn, an, rl * 0.92)
        shoes.ellip(an + Vector((0, -0.06, -0.03)), (0.11, 0.16, 0.075), r=0.08)
    skin_obj = skin.finish()
    objs += [skin_obj] + [m.finish() for m in (top, bottom, shoes)]
    head_obj = hood_obj if D["head_shape"] == "sack" else skin_obj

    def surf(p, out, inset=0.0):
        """p を通る out 向きの線が、頭の表面に当たる点。"""
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        o = Vector(p) + out * 1.0
        hit, loc, nrm, _ = head_obj.ray_cast(o, -out, depsgraph=dg)
        return (loc - out * inset) if hit else Vector(p)

    # 顔
    look = Vector(P["look"]).normalized()
    lookh = Vector((look.x, look.y, 0)).normalized()
    side, up = Vector((1, 0, 0)), Vector((0, 0, 1))
    eye_m = C.glossy_material("eye", "#211c1a", 0.35)
    fz = 0.06 if D["head_shape"] == "thumb" else 0.0
    face = head + look * (hr * 0.8 if D["head_shape"] != "thumb" else hr * 0.72) + up * (fz + 0.015)
    if D["head_shape"] == "sack":
        face = head + look * hr * 0.98
    gap = hr * 0.3
    ez = face.z
    # 目は頭の表面に置く
    eyepos = {s: surf(Vector((head.x + gap * s, head.y, ez)), look, 0.004) for s in (-1, 1)}
    if D["eyes"] == "sleepy":
        for s in (-1, 1):
            objs.append(C.blob("eye", eyepos[s], (0.035, 0.01, 0.008), eye_m, subdiv=1))
    elif D["eyes"] == "mismatch":
        objs.append(C.blob("eye", eyepos[-1], (0.022, 0.012, 0.022), eye_m, subdiv=1))
        objs.append(C.blob("eye", eyepos[1] + up * 0.01, (0.014, 0.01, 0.014), eye_m, subdiv=1))
    elif D["eyes"] == "lids":
        lid = Clay(D["skin"])
        for s in (-1, 1):
            objs.append(C.blob("eye", eyepos[s], (0.022, 0.012, 0.02), eye_m, subdiv=1))
            lid.ellip(eyepos[s] + up * 0.016 - look * 0.006, (0.034, 0.02, 0.014), r=0.03)
        objs.append(lid.finish(0.004))
    elif D["eyes"] == "holes":
        hole = C.glossy_material("hole", "#140f0d", 0.8)
        for s in (-1, 1):
            objs.append(C.blob("eye", eyepos[s], (0.034, 0.012, 0.042), hole, subdiv=1))
    else:
        for s in (-1, 1):
            objs.append(C.blob("eye", eyepos[s], (0.02, 0.012, 0.017), eye_m, subdiv=1))

    # チャームポイント
    ch = D["charm"]
    if ch == "glove_goggles":
        strap = C.clay_material("strap", "#3b3431", bump=0.3)
        lens = C.glossy_material("lens", "#8fc3d2", 0.06)
        gpos = head + up * hr * 0.42
        half = (surf(gpos, side) - gpos).length
        bpy.ops.mesh.primitive_torus_add(location=gpos, major_radius=half + 0.01, minor_radius=0.024)
        t = bpy.context.active_object
        C._finish(t, strap, 1)
        objs.append(t)
        for s in (-1, 1):
            p = surf(gpos + side * (0.06 * s), lookh, -0.02)
            objs.append(C.blob("lens", p, (0.045, 0.03, 0.04), lens))
            objs.append(C.blob("rim", p - lookh * 0.01, (0.053, 0.026, 0.048), strap))
    elif ch == "spatula":  # 頭に刺さった木のヘラ
        wood = env.wood("#c09060", scale=2)
        base = head + up * hr * 0.8 + side * hr * 0.2
        C.tube("sp_h", base - up * 0.05, base + Vector((0.1, 0.04, 0.16)), 0.03, wood)
        objs.append(bpy.context.active_object)
        objs.append(C.blob("sp_b", base + Vector((0.15, 0.06, 0.26)), (0.035, 0.09, 0.12), wood, rot=(0, 30, 0)))
    elif ch == "scarf_cap":  # ニット帽と長いマフラー
        cap = Clay("#d9a43a", bump=1.0)
        cap.ellip(head + up * hr * 0.55, (hr * 1.0, hr * 0.95, hr * 0.6), r=0.1)
        cap.ball(head + up * hr * 1.25 + Vector((0.03, 0.05, 0)), 0.06)
        objs.append(cap.finish(0.01))
        sc = Clay("#c2453a", bump=0.9)
        sc.ellip(neck + Vector((0, -0.01, 0.0)), (0.17, 0.15, 0.06), r=0.08)
        p = neck + Vector((0.06, 0.12, -0.02))
        for k in range(5):
            q = p + Vector((0.02 * math.sin(k), 0.06 + 0.04 * k, -0.11))
            sc.capsule(p, q, 0.045)
            p = q
        objs.append(sc.finish(0.01))
    elif ch == "sack_back":  # 背中の粘土袋
        sack = Clay("#9c8a68", bump=1.2)
        sack.ellip(chest + Vector((0.05, 0.3, 0.0)), (0.2, 0.15, 0.24), r=0.12)
        sack.ball(chest + Vector((0.05, 0.3, 0.26)), 0.06)
        sack.capsule(J["sh"][0] + Vector((0, 0.05, 0.02)), chest + Vector((0.2, 0.28, -0.15)), 0.025)
        objs.append(sack.finish(0.02))
        clay = Clay("#a5785a")
        clay.ball(chest + Vector((0.05, 0.3, 0.3)), 0.05)
        objs.append(clay.finish())
    elif ch == "thumb_bandana":  # おでこの大きな指紋と、赤いバンダナ
        dent = C.clay_material("thumbprint", "#c08860", bump=1.4, scale=90.0)
        objs.append(C.blob("print", surf(head + up * (fz + hr * 0.6), look, 0.01), (0.08, 0.02, 0.07), dent,
                           rot=(-30, 0, 0)))
        bd = Clay("#c23a32", bump=0.9)
        bd.ellip(neck + Vector((0, 0, 0.02)), (0.18, 0.16, 0.06), r=0.08)
        bd.ellip(neck + Vector((0, -0.16, -0.06)), (0.09, 0.03, 0.09), r=0.06)
        objs.append(bd.finish(0.01))
    return objs, J


def hammer(J):
    """振りかぶったハンマー（両手の間から後ろ上へ）。"""
    hand = (J["wr"][0] + J["wr"][1]) / 2
    tip = hand + Vector((0.0, 0.5, 0.42))
    h = Clay("#8f8a84")
    h.capsule(hand + Vector((0, -0.05, -0.05)), tip, 0.055)
    h.ellip(tip + Vector((0, 0.04, 0.06)), (0.34, 0.2, 0.2), r=0.14)
    return [h.finish(0.006)]


def lump(J):
    """こねている粘土のかたまり（両手の間）。"""
    p = (J["wr"][0] + J["wr"][1]) / 2 + Vector((0, -0.1, 0.02))
    c = Clay("#a5785a")
    c.ball(p, 0.1)
    c.ball(p + Vector((0.04, 0, 0.03)), 0.07)
    return [c.finish()]


def hero(did="a", pose="idle"):
    """決まった主人公を作る（場面用）。"""
    objs, J = build(DESIGNS[did], pose)
    if pose == "swing":
        objs += hammer(J)
    if pose == "knead":
        objs += lump(J)
    return objs


def studio():
    C.soft_world("#dcd8d0", 0.5)
    bpy.ops.mesh.primitive_plane_add(size=40)
    bpy.context.active_object.data.materials.append(env.stone("#bdb6a8", scale=0.8))
    C.sun("sun", (50, 0, 30), 3.5, "#fff0da", angle=3)
    C.area_light("fill", (3, -3, 2), (0, 0, 0.8), 400, 4, "#dfe9ff")


def shot(path, cam, tgt, w=700, h=900, lens=50):
    for o in [o for o in bpy.data.objects if o.type == "CAMERA"]:
        bpy.data.objects.remove(o)
    C.camera(cam, tgt, lens)
    C.setup_render(bpy.context.scene, w, h, samples=48)
    C.render_to(path)


if __name__ == "__main__":
    OUT = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(OUT, exist_ok=True)
    only = sys.argv[sys.argv.index("--") + 2:] or list(DESIGNS)
    for did in only:
        D = DESIGNS[did]
        for view, pose in (("front", "idle"), ("action", "run"), ("back", "idle")):
            C.reset_scene()
            studio()
            objs, J = build(D, pose)
            FG.group(objs)
            tall = J["head"].z + 0.3
            tz = tall * 0.48
            dist = 2.0 + tall * 1.2
            if view == "front":
                shot(os.path.join(OUT, f"hero4_{did}_front.png"), (dist * 0.38, -dist, tz + 0.5), (0, 0, tz))
            elif view == "action":
                shot(os.path.join(OUT, f"hero4_{did}_action.png"), (-dist * 0.7, -dist * 0.75, tz + 0.5), (0, 0, tz))
            else:
                shot(os.path.join(OUT, f"hero4_{did}_back.png"), (dist * 0.6, dist * 0.8, tz + 0.6), (0, 0, tz))
    print("DONE")
