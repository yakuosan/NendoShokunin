"""3D場面の描画（第3版）に HUD を重ねて、ゲーム画面のモックを作る（Pillow）。

python3 tools/blender/make_screens_v3.py <描画のフォルダ> <出力フォルダ>
文字はモック用に macOS のヒラギノ丸ゴを使う（ゲームでは M PLUS Rounded 1c を使う）。
"""
import json
import math
import os
import sys
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
FONT = "/System/Library/Fonts/ヒラギノ丸ゴ ProN W4.ttc"
PTS = json.load(open(os.path.join(SRC, "scene3_points.json")))


def F(size):
    return ImageFont.truetype(FONT, size)


INK = (74, 58, 48)
PANEL = (255, 250, 242, 215)
CLAY = (165, 120, 90)
HEART = (226, 92, 80)
ACCENT = (232, 160, 60)


def layer(base):
    return Image.new("RGBA", base.size, (0, 0, 0, 0))


def center_text(d, xy, text, font, fill=INK):
    w = d.textlength(text, font=font)
    d.text((xy[0] - w / 2, xy[1]), text, font=font, fill=fill)


def heart(d, cx, cy, s, fill):
    r = s * 0.3
    d.ellipse((cx - s * 0.5, cy - s * 0.35, cx - s * 0.5 + 2 * r, cy - s * 0.35 + 2 * r), fill=fill)
    d.ellipse((cx + s * 0.5 - 2 * r, cy - s * 0.35, cx + s * 0.5, cy - s * 0.35 + 2 * r), fill=fill)
    d.polygon([(cx - s * 0.5, cy - s * 0.1), (cx + s * 0.5, cy - s * 0.1), (cx, cy + s * 0.5)], fill=fill)


def icon(d, kind, cx, cy, s, col=(120, 110, 104), wood=(176, 124, 80)):
    """型のアイコン（簡単な形で描く）。"""
    if kind == "ball":
        d.ellipse((cx - s * 0.35, cy - s * 0.35, cx + s * 0.35, cy + s * 0.35), fill=col)
    elif kind == "hammer":
        d.rounded_rectangle((cx - s * 0.06, cy - s * 0.1, cx + s * 0.06, cy + s * 0.45), radius=4, fill=wood)
        d.rounded_rectangle((cx - s * 0.38, cy - s * 0.42, cx + s * 0.38, cy - s * 0.08), radius=10, fill=col)
    elif kind == "ladder":
        for x in (-0.22, 0.22):
            d.rounded_rectangle((cx + x * s - 5, cy - s * 0.45, cx + x * s + 5, cy + s * 0.45), radius=4, fill=col)
        for y in (-0.28, 0, 0.28):
            d.rounded_rectangle((cx - s * 0.22, cy + y * s - 4, cx + s * 0.22, cy + y * s + 4), radius=3, fill=col)
    elif kind == "board":
        d.rounded_rectangle((cx - s * 0.45, cy - s * 0.12, cx + s * 0.45, cy + s * 0.12), radius=10, fill=col)
    elif kind == "shield":
        d.rounded_rectangle((cx - s * 0.32, cy - s * 0.4, cx + s * 0.32, cy + s * 0.2), radius=12, fill=col)
        d.polygon([(cx - s * 0.32, cy + s * 0.1), (cx + s * 0.32, cy + s * 0.1), (cx, cy + s * 0.45)], fill=col)
    elif kind == "umbrella":
        d.pieslice((cx - s * 0.42, cy - s * 0.42, cx + s * 0.42, cy + s * 0.3), 180, 360, fill=col)
        d.rounded_rectangle((cx - 4, cy - s * 0.06, cx + 4, cy + s * 0.42), radius=3, fill=wood)
    elif kind == "lock":
        d.rounded_rectangle((cx - s * 0.25, cy - s * 0.05, cx + s * 0.25, cy + s * 0.35), radius=8, fill=col)
        d.arc((cx - s * 0.17, cy - s * 0.32, cx + s * 0.17, cy + s * 0.05), 180, 360, fill=col, width=8)


def common_hud(img, tool="hammer", size="中", clay=72, scale=1.0, objective=None, toast=None, menu_key=True):
    """常に出すのは3つだけ（R-UX-06）：左上のハートと粘土、左下の道具、右上のメニュー。
    objective と toast は、出てすぐ消える表示（R-UX-07）。"""
    L = layer(img)
    d = ImageDraw.Draw(L)
    k = scale
    # 左上：ハートと粘土ゲージ（1つのまとまり）
    d.rounded_rectangle((30, 28, 30 + 360 * k, 28 + 108 * k), radius=int(26 * k), fill=PANEL)
    for i in range(3):
        heart(d, 30 + (52 + i * 56) * k, 28 + 40 * k, 42 * k, HEART if i < 2 else (210, 200, 192))
    bx0, by0, bw, bh = 30 + 30 * k, 28 + 72 * k, 240 * k, 22 * k
    d.rounded_rectangle((bx0, by0, bx0 + bw, by0 + bh), radius=int(11 * k), fill=(226, 214, 200))
    d.rounded_rectangle((bx0, by0, bx0 + bw * clay / 100, by0 + bh), radius=int(11 * k), fill=CLAY)
    d.text((bx0 + bw + 14 * k, 28 + 62 * k), str(clay), font=F(int(30 * k)), fill=INK)
    # 右上：メニュー1つ
    x = img.width - 70 * k
    d.ellipse((x - 46 * k, 30, x + 46 * k, 30 + 92 * k), fill=PANEL)
    for j in range(3):
        yy = 30 + (32 + j * 14) * k
        d.rounded_rectangle((x - 22 * k, yy, x + 22 * k, yy + 6 * k), radius=3, fill=INK)
    if menu_key:
        center_text(d, (x, 30 + 98 * k), "Esc", F(int(20 * k)), (255, 250, 242))
    # 左下：持っている道具（アイコンと大きさ、のこり回数）
    r = 78 * k
    cx, cy = 30 + r + 10, img.height - 30 - r - 10
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=PANEL)
    icon(d, tool, cx, cy - 6 * k, 92 * k)
    d.ellipse((cx + r * 0.45, cy - r * 1.05, cx + r * 1.1, cy - r * 0.4), fill=ACCENT)
    center_text(d, (cx + r * 0.775, cy - r * 0.98), size, F(int(30 * k)), (255, 255, 255))
    for i in range(5):
        px = cx - 48 * k + i * 24 * k
        d.ellipse((px, cy + r * 0.62, px + 16 * k, cy + r * 0.62 + 16 * k), fill=CLAY if i < 3 else (220, 208, 196))
    # 出てすぐ消える：次の目的（上）
    if objective:
        f = F(int(30 * k))
        tw = d.textlength(objective, font=f)
        mx = img.width / 2
        d.rounded_rectangle((mx - tw / 2 - 34, 34, mx + tw / 2 + 34, 34 + 60 * k), radius=int(30 * k), fill=PANEL)
        d.text((mx - tw / 2, 34 + 12 * k), objective, font=f, fill=INK)
    # 出てすぐ消える：はじめての操作の説明（下に1行）
    if toast:
        f = F(int(30 * k))
        tw = d.textlength(toast, font=f)
        mx = img.width / 2
        y1 = img.height - 60
        d.rounded_rectangle((mx - tw / 2 - 34, y1 - 64 * k, mx + tw / 2 + 34, y1), radius=int(32 * k), fill=(74, 58, 48, 200))
        d.text((mx - tw / 2, y1 - 52 * k), toast, font=f, fill=(255, 250, 242))
    return Image.alpha_composite(img, L)


def fading_note(img, text, xy):
    """モックの説明（ゲームの画面には出ない注記）。"""
    L = layer(img)
    d = ImageDraw.Draw(L)
    f = F(22)
    w = d.textlength(text, font=f) + 24
    d.rounded_rectangle((xy[0], xy[1], xy[0] + w, xy[1] + 38), radius=8, fill=(40, 90, 160, 200))
    d.text((xy[0] + 12, xy[1] + 6), text, font=f, fill=(255, 255, 255))
    return Image.alpha_composite(img, L)


def tag(img, xy, text, sub=None, arrow=True):
    L = layer(img)
    d = ImageDraw.Draw(L)
    f = F(26)
    w = max(d.textlength(text, font=f), d.textlength(sub, font=F(20)) if sub else 0) + 36
    x, y = xy
    h = 50 if not sub else 82
    d.rounded_rectangle((x - w / 2, y - h - 24, x + w / 2, y - 24), radius=18, fill=PANEL)
    center_text(d, (x, y - h - 14), text, f)
    if sub:
        center_text(d, (x, y - h + 22), sub, F(20), (140, 125, 112))
    if arrow:
        d.polygon([(x - 12, y - 25), (x + 12, y - 25), (x, y - 8)], fill=PANEL)
    return Image.alpha_composite(img, L)


def save(img, name):
    p = os.path.join(OUT, name)
    img.convert("RGB").save(p)
    print("saved", p)


# 1. 探検中 ---------------------------------------------------------------
ex = Image.open(os.path.join(SRC, "scene3_explore.png")).convert("RGBA")
pe = PTS["explore"]
ex = tag(ex, (pe["fountain"][0], pe["fountain"][1] - 40), "◆ 38m")
ex = common_hud(ex, objective="色の泉を取り戻そう")
ex = fading_note(ex, "注：上の目的は、変わったときだけ数秒出て消える", (560, 110))
save(ex, "画面_探検中.png")

# 2. 戦闘中 ---------------------------------------------------------------
cb = Image.open(os.path.join(SRC, "scene3_combat.png")).convert("RGBA")
pc = PTS["combat"]
L = layer(cb)
d = ImageDraw.Draw(L)
hx, hy = pc["target_head"]
d.polygon([(hx - 22, hy - 70), (hx + 22, hy - 70), (hx, hy - 38)], fill=(255, 214, 120, 255))  # 自動の狙いの印
cb = Image.alpha_composite(cb, L)
sx_, sy_ = pc["squash"]
L = layer(cb)
d = ImageDraw.Draw(L)
center_text(d, (sx_, sy_ - 90), "+10", F(44), (255, 236, 196, 255))
cb = Image.alpha_composite(cb, L)
cb = common_hud(cb, clay=54, toast="左クリック：振る　（敵は自動で狙う）")
cb = fading_note(cb, "注：下の説明は、はじめて使う場面で1回だけ出る", (1100, 880))
save(cb, "画面_戦闘中.png")

# 3. こねる（時間がゆっくり） ------------------------------------------------
kn = Image.open(os.path.join(SRC, "scene3_combat.png")).convert("RGB")
kn = ImageEnhance.Color(kn).enhance(0.35)
kn = ImageEnhance.Brightness(kn).enhance(0.7).filter(ImageFilter.GaussianBlur(3)).convert("RGBA")
L = layer(kn)
d = ImageDraw.Draw(L)
cx, cy, R = kn.width / 2, kn.height / 2 + 20, 300
d.ellipse((cx - R - 70, cy - R - 70, cx + R + 70, cy + R + 70), fill=(255, 250, 242, 70))
items = [("ball", "ボール"), ("hammer", "ハンマー"), ("ladder", "はしご"), ("board", "板"),
         ("shield", "盾"), ("umbrella", "かさ"), ("lock", "？"), ("lock", "？")]
for i, (kk, name) in enumerate(items):
    ang = math.radians(-90 + i * 45)
    x, y = cx + math.cos(ang) * R, cy + math.sin(ang) * R
    sel = kk == "hammer"
    lock = kk == "lock"
    rr = 82 if sel else 70
    d.ellipse((x - rr, y - rr, x + rr, y + rr), fill=(255, 236, 196, 250) if sel else ((235, 228, 220, 200) if lock else PANEL))
    if sel:
        d.ellipse((x - rr, y - rr, x + rr, y + rr), outline=ACCENT + (255,), width=7)
    icon(d, kk, x, y - 10, 80, col=(170, 160, 152) if lock else (120, 110, 104))
    center_text(d, (x, y + 34), name, F(24), (150, 140, 132) if lock else INK)
# 選んでいる方向の矢印（マウス・指を動かした向き）
ang = math.radians(-45)
d.line((cx + math.cos(ang) * 160, cy + math.sin(ang) * 160, cx + math.cos(ang) * 205, cy + math.sin(ang) * 205),
       fill=ACCENT + (255,), width=10)
d.ellipse((cx - 150, cy - 150, cx + 150, cy + 150), fill=(255, 250, 242, 240))
d.arc((cx - 128, cy - 128, cx + 128, cy + 128), -90, 270, fill=(226, 214, 200, 255), width=22)
d.arc((cx - 128, cy - 128, cx + 128, cy + 128), -90, -90 + 360 * 0.55, fill=CLAY + (255,), width=22)
for j, (lab, frac) in enumerate((("小", 0.0), ("中", 1 / 3), ("大", 2 / 3))):
    a2 = math.radians(-90 + 360 * frac)
    x, y = cx + math.cos(a2) * 128, cy + math.sin(a2) * 128
    d.ellipse((x - 22, y - 22, x + 22, y + 22), fill=ACCENT + (255,) if j <= 1 else (210, 200, 190, 255))
    center_text(d, (x, y - 14), lab, F(22), (255, 255, 255))
center_text(d, (cx, cy - 58), "ハンマー", F(30))
center_text(d, (cx, cy - 14), "中", F(64))
center_text(d, (cx, cy + 56), "粘土 40", F(26), (140, 125, 112))
kn = Image.alpha_composite(kn, L)
kn = common_hud(kn, clay=72, toast="押したまま動かして型を選ぶ　押し続けると大きく　離すと完成")
save(kn, "画面_こねる.png")

# 4. タイトル -------------------------------------------------------------
tt = Image.open(os.path.join(SRC, "scene3_title.png")).convert("RGBA")
L = layer(tt)
d = ImageDraw.Draw(L)
d.rectangle((0, 0, 820, tt.height), fill=(255, 250, 242, 150))
logo = "ねんど職人"
f = F(150)
for dx in range(-7, 8, 2):
    for dy in range(-7, 8, 2):
        d.text((90 + dx, 150 + dy), logo, font=f, fill=(120, 80, 55, 255))
d.text((90, 150), logo, font=f, fill=(244, 196, 110, 255))
d.text((96, 340), "Clay Hands（仮）", font=F(36), fill=INK + (255,))
menu = ["続きから", "はじめから", "設定"]
for i, m in enumerate(menu):
    y = 480 + i * 116
    sel = i == 0
    d.rounded_rectangle((90, y, 560, y + 92), radius=46, fill=(255, 236, 196, 255) if sel else (255, 250, 242, 230))
    if sel:
        d.rounded_rectangle((90, y, 560, y + 92), radius=46, outline=ACCENT + (255,), width=5)
    d.text((140, y + 22), m, font=F(42), fill=INK + (255,))
    if sel:
        d.text((340, y + 32), "色 35%・型 3/9", font=F(26), fill=(140, 125, 112, 255))
d.text((96, 1000), "画面のロゴは仮の文字。本番は tools で描いた絵にする", font=F(20), fill=(140, 125, 112, 255))
tt = Image.alpha_composite(tt, L)
save(tt, "画面_タイトル.png")

# 5. スマホ（探検中） ------------------------------------------------------
sp = Image.open(os.path.join(SRC, "scene3_explore.png")).convert("RGBA")
sp = common_hud(sp, scale=0.9, menu_key=False)
L = layer(sp)
d = ImageDraw.Draw(L)
sx, sy = 330, 700
d.ellipse((sx - 150, sy - 150, sx + 150, sy + 150), fill=(255, 250, 242, 90), outline=(255, 250, 242, 200), width=5)
d.ellipse((sx - 60 + 30, sy - 60 - 20, sx + 60 + 30, sy + 60 - 20), fill=(255, 250, 242, 220))
btns = [("使う", 1720, 870, 112), ("こねる", 1480, 950, 84), ("ジャンプ", 1770, 630, 80)]
for lab, x, y, r in btns:
    d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 250, 242, 215), outline=(165, 120, 90, 230), width=5)
    center_text(d, (x, y - r * 0.2), lab, F(int(max(30, r * 0.36))))
sp = Image.alpha_composite(sp, L)
sp = fading_note(sp, "注：右半分をドラッグで視点。ボタンは3つ＋メニューだけ", (1060, 420))
save(sp, "画面_スマホ.png")

# 一覧 -------------------------------------------------------------------
names = [("画面_タイトル.png", "タイトル（3つだけ）"), ("画面_探検中.png", "探検中（常に出すのは3つ）"),
         ("画面_戦闘中.png", "戦闘中（自動で狙う）"), ("画面_こねる.png", "こねる（押したまま型を選ぶ）"),
         ("画面_スマホ.png", "スマホ（ボタン3つ＋メニュー）")]
W = 1920
tw, th = 900, 506
sheet = Image.new("RGB", (W, 120 + 3 * (th + 80)), (247, 243, 236))
d = ImageDraw.Draw(sheet)
d.text((60, 36), "ねんど職人　ゲーム画面のモック（ボタンを減らした版）", font=F(52), fill=INK)
for i, (fn, cap) in enumerate(names):
    col, row = i % 2, i // 2
    x = 60 + col * (tw + 60)
    y = 120 + row * (th + 80)
    sheet.paste(Image.open(os.path.join(OUT, fn)).convert("RGB").resize((tw, th)), (x, y))
    d.text((x, y + th + 12), cap, font=F(30), fill=INK)
# 右下の空きに、UI/UX の決まり
rx, ry = 60 + tw + 60, 120 + 2 * (th + 80)
d.rounded_rectangle((rx, ry, rx + tw, ry + th), radius=24, fill=(255, 255, 255))
d.text((rx + 36, ry + 30), "UI/UX の決まり", font=F(40), fill=INK)
rules = ["操作は「使う・こねる・ジャンプ」の3つだけ", "スマホのボタンは3つ＋メニュー1つ",
         "型は、こねるを押したまま動かして選ぶ", "すくう・拾う・狙う・話すは自動",
         "常に出す表示は3つ（体力と粘土／道具／メニュー）", "目的と説明は、必要なときだけ出て消える",
         "説明は、はじめての場面で1回だけ", "文字は28px以上、ボタンは直径140px以上"]
for i, rl in enumerate(rules):
    d.text((rx + 40, ry + 100 + i * 48), "・" + rl, font=F(28), fill=INK)
sheet.save(os.path.join(OUT, "画面モック一覧.png"))
print("saved overview")
