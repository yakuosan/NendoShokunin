"""主人公（A どっしり）に骨を入れ、動きのクリップを作って書き出す（T-102）。

Blender -b --factory-startup --python tools/blender/hero_rig.py -- <FBXの出力先> <確かめ画像のフォルダ>
- 体は「腕を少し開いた形（A ポーズ）」で作り、骨に合わせて曲がるようにする（自動の重み付け）。
- 各ポーズの関節の位置に骨を向けて記録し、動きのクリップ（Idle、Run、Swing、Throw、Knead、Hurt）にする。
- 目と頭のヘラは曲がらないよう、頭の骨だけについて動く。
"""
import copy
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
import clay_lib as C  # noqa: E402
import env  # noqa: E402
import figures as FG  # noqa: E402
import hero_designs as HD  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["/tmp", "/tmp"]
FBX_OUT, CHECK_OUT = args[0], args[1]
os.makedirs(FBX_OUT, exist_ok=True)
os.makedirs(CHECK_OUT, exist_ok=True)
D = HD.DESIGNS["a"]
P = FG.POSES

# ------------------------------------------------------------ ポーズを足す（今あるポーズから作る）


def pose_from(base, **over):
    p = copy.deepcopy(P[base])
    p.update(over)
    return p


def mirror_lr(p):
    """左右の前後を入れかえる（走る2コマ目）。"""
    q = copy.deepcopy(p)
    for k in ("sh", "el", "wr", "hp", "kn", "an"):
        a, b = q[k]
        q[k] = ((a[0], b[1], b[2]), (b[0], a[1], a[2]))
    return q


P["apose"] = pose_from("idle",
                       el=((-0.42, 0.03, 0.9), (0.42, 0.03, 0.9)),
                       wr=((-0.56, -0.02, 0.7), (0.56, -0.02, 0.7)),
                       kn=((-0.15, -0.04, 0.36), (0.15, -0.04, 0.36)),
                       an=((-0.16, 0, 0.1), (0.16, 0, 0.1)), head_tilt=0)
P["run_b"] = mirror_lr(P["run"])
P["swing_down"] = pose_from("swing", chest=(0, -0.08, 0.93), head=(0, -0.14, 1.3),
                            el=((-0.2, -0.3, 1.0), (0.24, -0.3, 1.0)),
                            wr=((-0.04, -0.55, 0.78), (0.1, -0.55, 0.8)))
P["throw_back"] = pose_from("idle", chest=(0, 0.06, 0.96), head=(0.02, 0.0, 1.35),
                            el=((-0.36, -0.1, 0.92), (0.34, 0.2, 1.18)),
                            wr=((-0.3, -0.25, 0.82), (0.3, 0.32, 1.42)))
P["throw_fwd"] = pose_from("idle", chest=(0, -0.08, 0.95), head=(0.02, -0.16, 1.32),
                           el=((-0.36, 0.1, 0.84), (0.3, -0.3, 1.12)),
                           wr=((-0.32, 0.2, 0.62), (0.2, -0.6, 1.15)))
P["knead_b"] = pose_from("knead", wr=((-0.08, -0.34, 0.95), (0.1, -0.3, 0.86)),
                         el=((-0.31, -0.14, 0.88), (0.36, -0.1, 0.82)))
P["hurt"] = pose_from("idle", chest=(0, 0.12, 0.94), head=(0.02, 0.12, 1.3), head_tilt=-10,
                      el=((-0.4, 0.12, 0.95), (0.42, 0.12, 0.95)),
                      wr=((-0.5, 0.2, 1.1), (0.5, 0.2, 1.1)),
                      kn=((-0.16, -0.14, 0.38), (0.16, -0.14, 0.38)))

# ------------------------------------------------------------ 体（A ポーズ）を1つのメッシュにする


def build_mesh():
    objs, J = HD.build(D, "apose")
    rigid = []
    keep = []
    for o in objs:
        if o.type != "MESH":
            continue
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.convert(target="MESH")   # でこぼこや角の丸めを形にする
        o = bpy.context.active_object
        kind = o.data.materials[0].get("nendo_kind") if o.data.materials else None
        (rigid if kind in ("gloss", "wood") else keep).append(o)
    for o in rigid:
        o["nendo_rigid"] = True
    bpy.ops.object.select_all(action="DESELECT")
    for o in keep + rigid:
        o.select_set(True)
    bpy.context.view_layer.objects.active = keep[0]
    bpy.ops.object.join()
    mesh = bpy.context.active_object
    mesh.name = "HeroMesh"
    return mesh, J


# ------------------------------------------------------------ 骨

BONES = [
    # 名前, 親, つなぐ, (根元の関節, 先の関節)
    ("Hips", None, False, "hips", "chest"),
    ("Chest", "Hips", True, "chest", "neck"),
    ("Head", "Chest", True, "neck", "headtop"),
    ("UpperArm.R", "Chest", False, "sh0", "el0"),
    ("LowerArm.R", "UpperArm.R", True, "el0", "wr0"),
    ("Hand.R", "LowerArm.R", True, "wr0", "hand0"),
    ("UpperArm.L", "Chest", False, "sh1", "el1"),
    ("LowerArm.L", "UpperArm.L", True, "el1", "wr1"),
    ("Hand.L", "LowerArm.L", True, "wr1", "hand1"),
    ("Thigh.R", "Hips", False, "hp0", "kn0"),
    ("Shin.R", "Thigh.R", True, "kn0", "an0"),
    ("Foot.R", "Shin.R", True, "an0", "toe0"),
    ("Thigh.L", "Hips", False, "hp1", "kn1"),
    ("Shin.L", "Thigh.L", True, "kn1", "an1"),
    ("Foot.L", "Shin.L", True, "an1", "toe1"),
]


def joint_points(J):
    """骨の根元と先の位置（ポーズの関節から）。添字 0 は −X（キャラの右手側）、1 は +X（左手側）。"""
    pts = {"hips": J["hips"], "chest": J["chest"]}
    pts["neck"] = J["head"] * 0.55 + J["chest"] * 0.45
    pts["headtop"] = J["head"] + Vector((0, 0, D["head"] * 1.0))
    for i in (0, 1):
        pts[f"sh{i}"], pts[f"el{i}"], pts[f"wr{i}"] = J["sh"][i], J["el"][i], J["wr"][i]
        pts[f"hand{i}"] = J["wr"][i] + (J["wr"][i] - J["el"][i]).normalized() * 0.15
        pts[f"hp{i}"], pts[f"kn{i}"], pts[f"an{i}"] = J["hp"][i], J["kn"][i], J["an"][i]
        pts[f"toe{i}"] = J["an"][i] + Vector((0, -0.16, -0.05))
    return pts


def build_armature(pts):
    data = bpy.data.armatures.new("HeroRig")
    arm = bpy.data.objects.new("HeroRig", data)
    bpy.context.collection.objects.link(arm)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, connect, a, b in BONES:
        eb = data.edit_bones.new(name)
        eb.head = pts[a]
        eb.tail = pts[b]
        if parent:
            eb.parent = data.edit_bones[parent]
            eb.use_connect = connect
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def _seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (p - (a + ab * t)).length


def skin(mesh, arm):
    """重み付け。熱の重み付けは、重なった粘土のかたまりではうまくいかないので、
    骨（線分）までの距離で決める。いちばん近い2本の骨を、距離に応じてなめらかにまぜる。"""
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_NAME")   # 骨の名前の空の重みグループを作る
    bones = [(b.name, arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) for b in arm.data.bones]
    groups = {name: mesh.vertex_groups.get(name) or mesh.vertex_groups.new(name=name) for name, _, _ in bones}
    rigid_mats = {i for i, m in enumerate(mesh.data.materials) if m and m.get("nendo_kind") in ("gloss", "wood")}
    rigid = set()
    for poly in mesh.data.polygons:
        if poly.material_index in rigid_mats:
            rigid.update(poly.vertices)
    mw = mesh.matrix_world
    for v in mesh.data.vertices:
        if v.index in rigid:
            groups["Head"].add([v.index], 1.0, "REPLACE")   # 目とヘラは頭について動く
            continue
        p = mw @ v.co
        ds = sorted((_seg_dist(p, a, b), name) for name, a, b in bones)
        (d1, n1), (d2, n2) = ds[0], ds[1]
        w1 = 1.0 / (d1 ** 4 + 1e-6)
        w2 = 1.0 / (d2 ** 4 + 1e-6)
        if d2 > d1 * 2.2:   # 2本目が遠ければ、1本だけ
            w2 = 0.0
        s = w1 + w2
        groups[n1].add([v.index], w1 / s, "REPLACE")
        if w2 > 0:
            groups[n2].add([v.index], w2 / s, "REPLACE")
    return []


# ------------------------------------------------------------ ポーズを記録する


def pose_to(arm, pose_name):
    """そのポーズの関節に、骨の向きを合わせる（目印に向ける → 見た目の形を確定 → 目印を消す）。"""
    J = HD.joints(P[pose_name], D)
    pts = joint_points(J)
    empties = {}
    for k, v in pts.items():
        e = bpy.data.objects.new("T_" + k, None)
        e.location = v
        bpy.context.collection.objects.link(e)
        empties[k] = e
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    for name, parent, connect, a, b in BONES:
        pb = arm.pose.bones[name]
        if parent is None or not connect:
            c = pb.constraints.new("COPY_LOCATION")
            c.target = empties[a]
        c = pb.constraints.new("DAMPED_TRACK")
        c.target = empties[b]
        c.track_axis = "TRACK_Y"
    bpy.context.view_layer.update()
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.pose.visual_transform_apply()
    for pb in arm.pose.bones:
        for c in list(pb.constraints):
            pb.constraints.remove(c)
    bpy.ops.object.mode_set(mode="OBJECT")
    for e in empties.values():
        bpy.data.objects.remove(e)


def key_all(arm, frame):
    for pb in arm.pose.bones:
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        pb.keyframe_insert("location", frame=frame)


CLIPS = {
    # クリップの名前: [(フレーム, ポーズ)]（24コマ/秒）
    "Idle": [(1, "idle"), (24, "idle")],
    "Run": [(1, "run"), (9, "run_b"), (17, "run")],
    "Swing": [(1, "swing"), (7, "swing"), (11, "swing_down"), (18, "swing_down")],
    "Throw": [(1, "throw_back"), (6, "throw_back"), (10, "throw_fwd"), (16, "throw_fwd")],
    "Knead": [(1, "knead"), (8, "knead_b"), (15, "knead")],
    "Hurt": [(1, "hurt"), (12, "hurt")],
}


def make_clips(arm):
    arm.animation_data_create()
    for clip, keys in CLIPS.items():
        act = bpy.data.actions.new(clip)
        act.use_fake_user = True
        arm.animation_data.action = act
        for frame, pose in keys:
            pose_to(arm, pose)
            key_all(arm, frame)
    arm.animation_data.action = bpy.data.actions["Idle"]


def rename_materials():
    for m in bpy.data.materials:
        kind, color = m.get("nendo_kind"), m.get("nendo_color")
        if kind and color:
            m.name = f"{kind}__{color}"


# ------------------------------------------------------------ 確かめの絵（ポーズごと）


def render_checks(arm):
    C.soft_world("#dcd8d0", 0.5)
    bpy.ops.mesh.primitive_plane_add(size=30)
    bpy.context.active_object.data.materials.append(env.stone("#bdb6a8", scale=0.8))
    C.sun("sun", (50, 0, 30), 3.5, "#fff0da", angle=3)
    cam = C.camera((1.6, -3.6, 1.3), (0, 0, 0.75), 50)
    C.setup_render(bpy.context.scene, 400, 500, samples=24)
    for clip, keys in CLIPS.items():
        arm.animation_data.action = bpy.data.actions[clip]
        for frame, pose in keys[:: max(1, len(keys) // 2)]:
            bpy.context.scene.frame_set(frame)
            C.render_to(os.path.join(CHECK_OUT, f"rig_{clip}_{frame:02d}.png"))


C.reset_scene()
mesh, J = build_mesh()
pts = joint_points(J)
arm = build_armature(pts)
loose = skin(mesh, arm)
make_clips(arm)
rename_materials()
bpy.ops.export_scene.fbx(
    filepath=os.path.join(FBX_OUT, "Hero_A_Rig.fbx"), use_selection=False, object_types={"MESH", "ARMATURE"},
    use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
    apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
    bake_anim_simplify_factor=0.0)
print("EXPORTED", len(mesh.data.vertices), "verts", "loose", len(loose))
render_checks(arm)
print("DONE")
