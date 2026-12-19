"""モデルを Unity 用に書き出す（T-101）。

Blender -b --factory-startup --python tools/blender/export_assets.py -- <出力フォルダ> [名前 ...]
出力：<名前>.fbx。質感の名前は「種類__色」（例：clay__d9a27a、stone__8b8478）にする。
Unity 側（NendoModelPostprocessor）が、この名前を見て、同じ見た目の質感を付ける。
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import clay_lib as C  # noqa: E402
import figures as FG  # noqa: E402
import hero_designs as HD  # noqa: E402
import world as W  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["/tmp"]
OUT = args[0]
os.makedirs(OUT, exist_ok=True)

W.gz = lambda x, y: 0.0  # 書き出すときは、地面の高さを 0 にする（原点に置く）


def hero_a():
    HD.hero("a", "idle")


def enemy_nigori():
    FG.nigori_hei()


def rock():
    W.rock(0, 0, 0.8, z=0.0, seed=1)


def house():
    W.house(0, 0, 0)


def tree():
    W.tree(0, 0, 1.0, z=0.0)


def tree_cards():
    W.tree_cards(0, 0, 1.0, z=0.0, seed=3)


def tree_cards_b():
    W.tree_cards(0, 0, 1.25, z=0.0, seed=11, color="#6a9a3a")


def fence():
    W.fence(-1.5, 0, 1.5, 0, 5)


def crate():
    W.crate(0, 0, 0.6)


def barrel():
    W.barrel(0, 0)


def clay_puddle():
    W.clay_puddle(0, 0)


def clay_spring():
    # 粘土の泉（復活の場所）：切り石の輪、中の粘土、上向きに浮かぶしずく（tools/blender/clay_spring.py）
    import clay_spring as CS
    CS.build()


def bridge():
    # 地方1の川にかかる木の橋（tools/blender/bridge.py）
    import bridge as BR
    BR.build()


def cliff_a():
    # 地方1の崖（石垣の幅 4m の部品。tools/blender/cliff.py）
    import cliff as CL
    CL.build("A")


def cliff_b():
    # 同じ部品の別の積み方（大きすぎる丸い石が1つはまっている）
    import cliff as CL
    CL.build("B")


ASSETS = {
    "Hero_A": hero_a,
    "Enemy_Nigori": enemy_nigori,
    "Rock": rock,
    "House": house,
    "Tree": tree,
    "Tree_Cards": tree_cards,
    "Tree_Cards_B": tree_cards_b,
    "Fence": fence,
    "Crate": crate,
    "Barrel": barrel,
    "ClayPuddle": clay_puddle,
    "ClaySpring": clay_spring,
    "Bridge": bridge,
    "Cliff_A": cliff_a,
    "Cliff_B": cliff_b,
}


# 世界の物（tools/blender/world_objects.py）：滝、石の台、色の泉、家、井戸、地方2〜5の地形の物
import world_objects as WO  # noqa: E402
for _n, _f in WO.ASSETS.items():
    ASSETS[_n] = _f

# キャラクター（tools/blender/cast.py）：敵5、ボス5、村人、親方。骨はまだない
import cast as CA  # noqa: E402
CHARACTERS = {
    "Enemy_Nigori": "Nigori", "Enemy_Dorokko": "Dorokko", "Enemy_Katabutsu": "Katabutsu",
    "Enemy_Doronage": "Doronage", "Enemy_Irosui": "Irosui",
    "Boss_Dekahei": "Dekahei", "Boss_Wataame": "Wataame", "Boss_Buriki": "Buriki", "Boss_Raiun": "Raiun",
    "Boss_NigoriOu": "NigoriOu", "NPC_Villager": "Villager", "NPC_Oyakata": "Oyakata",
    "NPC_Villager_B": "Villager_B", "NPC_Villager_C": "Villager_C",
}
for _n, _c in CHARACTERS.items():
    ASSETS[_n] = (lambda c=_c: CA.CAST[c]())


# 粘土の道具 9 種（tools/blender/clay_tools.py）：小・中・大・崩れかけ、持つ形／置いた形
import clay_tools as CT  # noqa: E402
TOOL_NAMES = list(CT.export_assets())
ASSETS.update(CT.export_assets())

def rename_materials():
    for m in bpy.data.materials:
        kind = m.get("nendo_kind")
        color = m.get("nendo_color")
        if kind and color:
            m.name = f"{kind}__{color}"


def export(name):
    C.reset_scene()
    ASSETS[name]()
    bpy.context.view_layer.update()
    rename_materials()
    for o in list(bpy.data.objects):
        if o.type not in ("MESH", "EMPTY"):
            bpy.data.objects.remove(o)
    # 親のない形は、大きさと向きを形に焼き込む（大きさの書き出し方の違いで、Unity で大きさが変わらないように）
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        if o.type == "MESH" and o.parent is None:
            o.select_set(True)
    if bpy.context.selected_objects:
        bpy.context.view_layer.objects.active = bpy.context.selected_objects[0]
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    path = os.path.join(OUT, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=False, object_types={"MESH", "EMPTY"},
        use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False,
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True)
    tris = sum(len(o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.loop_triangles)
               for o in bpy.data.objects if o.type == "MESH" and hasattr(o.data, "loop_triangles"))
    print(f"EXPORTED {name} -> {path}")


names = args[1:] or list(ASSETS)
for n in names:
    export(n)
print("DONE")
