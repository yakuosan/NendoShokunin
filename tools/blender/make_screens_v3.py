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


def common_hud(img, tool="hammer", tool_name="ハンマー　中", clay=72, objective="村のまわりの「色の泉」を取り戻そう",
               hints=None, scale=1.0, keys=True):
    L = layer(img)
    d = ImageDraw.Draw(L)
    k = scale
    # 左上：ハートと粘土ゲージ
    d.rounded_rectangle((30, 28, 30 + 420 * k, 28 + 128 * k), radius=int(26 * k), fill=PANEL)
    for i in range(3):
        heart(d, 30 + (58 + i * 62) * k, 28 + 46 * k, 46 * k, HEART if i < 2 else (210, 200, 192))
    d.text((30 + 30 * k, 28 + 80 * k), "粘土", font=F(int(26 * k)), fill=INK)
    bx0, by0, bw, bh = 30 + 100 * k, 28 + 84 * k, 250 * k, 26 * k
    d.rounded_rectangle((bx0, by0, bx0 + bw, by0 + bh), radius=int(13 * k), fill=(226, 214, 200))
    d.rounded_rectangle((bx0, by0, bx0 + bw * clay / 100, by0 + bh), radius=int(13 * k), fill=CLAY)
    for t in (20, 40, 60):
        x = bx0 + bw * t / 100
        d.line((x, by0 + 4, x, by0 + bh - 4), fill=(255, 250, 242), width=2)
    d.text((bx0 + bw + 14 * k, 28 + 78 * k), str(clay), font=F(int(30 * k)), fill=INK)
    # 上：次の目的
    f = F(int(30 * k))
    tw = d.textlength("▶ " + objective, font=f)
    cx = img.width / 2
    d.rounded_rectangle((cx - tw / 2 - 30, 34, cx + tw / 2 + 30, 34 + 58 * k), radius=int(29 * k), fill=PANEL)
    d.text((cx - tw / 2, 34 + 12 * k), "▶ " + objective, font=f, fill=INK)
    # 右上：地図と一時停止
    for i, (lab, key) in enumerate((("地図", "M"), ("‖", "Esc"))):
        x = img.width - 60 - i * 110 * k
        d.ellipse((x - 44 * k, 30, x + 44 * k, 30 + 88 * k), fill=PANEL)
        center_text(d, (x, 30 + 18 * k), lab, F(int(28 * k)))
        if keys:
            center_text(d, (x, 30 + 54 * k), key, F(int(18 * k)), (140, 125, 112))
    # 左下：持っている道具
    y0 = img.height - 30 - 190 * k
    d.rounded_rectangle((30, y0, 30 + 330 * k, img.height - 30), radius=int(26 * k), fill=PANEL)
    d.rounded_rectangle((50, y0 + 20 * k, 50 + 150 * k, y0 + 170 * k), radius=int(22 * k), fill=(240, 230, 216))
    icon(d, tool, 50 + 75 * k, y0 + 95 * k, 110 * k)
    d.text((50 + 170 * k, y0 + 30 * k), tool_name, font=F(int(28 * k)), fill=INK)
    d.text((50 + 170 * k, y0 + 76 * k), "のこり", font=F(int(20 * k)), fill=(140, 125, 112))
    for i in range(5):
        x = 50 + 175 * k + i * 26 * k
        d.ellipse((x, y0 + 110 * k, x + 18 * k, y0 + 128 * k), fill=CLAY if i < 3 else (220, 208, 196))
    if keys:
        d.text((50 + 170 * k, y0 + 140 * k), "ホイール：型", font=F(int(18 * k)), fill=(140, 125, 112))
    # 右下：操作の表示
    if hints:
        fh = F(int(24 * k))
        w = max(d.textlength(a + "　" + b, font=fh) for a, b in hints) + 60
        h = len(hints) * 40 * k + 30
        x0, y1 = img.width - 30 - w, img.height - 30
        d.rounded_rectangle((x0, y1 - h, x0 + w, y1), radius=int(22 * k), fill=PANEL)
        for i, (a, b) in enumerate(hints):
            yy = y1 - h + 15 + i * 40 * k
            d.rounded_rectangle((x0 + 20, yy, x0 + 20 + d.textlength(a, font=fh) + 16, yy + 32 * k), radius=8,
                                fill=(236, 224, 208))
            d.text((x0 + 28, yy + 3), a, font=fh, fill=INK)
            d.text((x0 + 44 + d.textlength(a, font=fh) + 4, yy + 3), b, font=fh, fill=INK)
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
ex = tag(ex, (pe["puddle"][0], pe["puddle"][1] - 10), "粘土だまり", "近づくと自動ですくう　+20")
ex = tag(ex, (pe["fountain"][0], pe["fountain"][1] - 40), "◆ 色の泉　38m")
ex = tag(ex, (pe["ladder"][0], pe["ladder"][1] + 10), "崖", "はしごの型で登れる")
ex = common_hud(ex, hints=[("WASD", "移動"), ("Space", "ジャンプ"), ("右クリック長押し", "こねる"), ("左クリック", "使う")])
save(ex, "画面_探検中.png")

# 2. 戦闘中 ---------------------------------------------------------------
cb = Image.open(os.path.join(SRC, "scene3_combat.png")).convert("RGBA")
pc = PTS["combat"]
L = layer(cb)
d = ImageDraw.Draw(L)
tx, ty = pc["target"]
r = 120
d.ellipse((tx - r, ty - r, tx + r, ty + r), outline=(255, 214, 120, 255), width=6)
for a in range(4):
    ang = math.radians(45 + a * 90)
    x0, y0 = tx + math.cos(ang) * (r - 10), ty + math.sin(ang) * (r - 10)
    x1, y1 = tx + math.cos(ang) * (r + 26), ty + math.sin(ang) * (r + 26)
    d.line((x0, y0, x1, y1), fill=(255, 214, 120, 255), width=8)
hx, hy = pc["target_head"]
for i in range(3):
    d.ellipse((hx - 46 + i * 34, hy - 70, hx - 22 + i * 34, hy - 46), fill=(120, 110, 130, 255) if i < 2 else (200, 196, 204, 255))
cb = Image.alpha_composite(cb, L)
cb = tag(cb, (tx + 200, ty - 150), "ロックオン中", arrow=False)
cb = tag(cb, (pc["squash"][0], pc["squash"][1] + 40), "ぺたん！ 粘土を落とした", arrow=False)
cb = tag(cb, (pc["irosui"][0] + 260, pc["irosui"][1] + 60), "いろすい", "空から色を吸う", arrow=False)
cb = common_hud(cb, clay=44, objective="にごり兵をたおして、色の泉へ進もう",
                hints=[("左クリック", "振る"), ("Tab", "ロックオン"), ("右クリック長押し", "こねる"), ("Q", "捨てる")])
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
for i, (k, name) in enumerate(items):
    ang = math.radians(-90 + i * 45)
    x, y = cx + math.cos(ang) * R, cy + math.sin(ang) * R
    sel = k == "hammer"
    lock = k == "lock"
    rr = 82 if sel else 70
    d.ellipse((x - rr, y - rr, x + rr, y + rr), fill=(255, 236, 196, 250) if sel else ((235, 228, 220, 200) if lock else PANEL))
    if sel:
        d.ellipse((x - rr, y - rr, x + rr, y + rr), outline=ACCENT + (255,), width=7)
    icon(d, k, x, y - 10, 80, col=(170, 160, 152) if lock else (120, 110, 104))
    center_text(d, (x, y + 34), name, F(22), (150, 140, 132) if lock else INK)
# 中央：大きさの3段階
d.ellipse((cx - 150, cy - 150, cx + 150, cy + 150), fill=(255, 250, 242, 240))
d.arc((cx - 128, cy - 128, cx + 128, cy + 128), -90, 270, fill=(226, 214, 200, 255), width=22)
d.arc((cx - 128, cy - 128, cx + 128, cy + 128), -90, -90 + 360 * 0.55, fill=CLAY + (255,), width=22)
for j, (lab, frac) in enumerate((("小", 0.0), ("中", 1 / 3), ("大", 2 / 3))):
    ang = math.radians(-90 + 360 * frac)
    x, y = cx + math.cos(ang) * 128, cy + math.sin(ang) * 128
    d.ellipse((x - 22, y - 22, x + 22, y + 22), fill=ACCENT + (255,) if j <= 1 else (210, 200, 190, 255))
    center_text(d, (x, y - 14), lab, F(22), (255, 255, 255))
center_text(d, (cx, cy - 58), "ハンマー", F(30))
center_text(d, (cx, cy - 14), "中", F(64))
center_text(d, (cx, cy + 56), "粘土 40", F(24), (140, 125, 112))
# 上の説明
msg = "こねている間は、時間がゆっくりになる"
f = F(34)
tw = d.textlength(msg, font=f)
d.rounded_rectangle((cx - tw / 2 - 34, 36, cx + tw / 2 + 34, 100), radius=32, fill=PANEL)
d.text((cx - tw / 2, 49), msg, font=f, fill=INK)
sub = "右クリックを押し続けると　小 → 中 → 大　／　ホイールで型を選ぶ　／　離すと完成"
center_text(d, (cx, kn.height - 86), sub, F(28), (255, 250, 242))
kn = Image.alpha_composite(kn, L)
# 粘土ゲージ（使う量の予告）
L = layer(kn)
d = ImageDraw.Draw(L)
d.rounded_rectangle((30, 28, 450, 156), radius=26, fill=PANEL)
d.text((60, 44), "粘土", font=F(26), fill=INK)
bx0, by0, bw, bh = 60, 92, 300, 28
d.rounded_rectangle((bx0, by0, bx0 + bw, by0 + bh), radius=14, fill=(226, 214, 200))
d.rounded_rectangle((bx0, by0, bx0 + bw * 0.72, by0 + bh), radius=14, fill=(214, 190, 170))
d.rounded_rectangle((bx0, by0, bx0 + bw * 0.32, by0 + bh), radius=14, fill=CLAY)
d.text((140, 44), "72 → 32", font=F(28), fill=INK)
kn = Image.alpha_composite(kn, L)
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
menu = ["続きから", "はじめから", "記録", "設定"]
for i, m in enumerate(menu):
    y = 470 + i * 104
    sel = i == 0
    d.rounded_rectangle((90, y, 520, y + 80), radius=40, fill=(255, 236, 196, 255) if sel else (255, 250, 242, 230))
    if sel:
        d.rounded_rectangle((90, y, 520, y + 80), radius=40, outline=ACCENT + (255,), width=5)
    d.text((130, y + 18), ("▶ " if sel else "　 ") + m, font=F(38), fill=INK + (255,))
d.text((96, 900), "色 35%　　型 3／8　　たおした敵 42", font=F(28), fill=INK + (255,))
d.text((96, 1000), "画面のロゴは仮の文字。本番は tools で描いた絵にする", font=F(20), fill=(140, 125, 112, 255))
tt = Image.alpha_composite(tt, L)
save(tt, "画面_タイトル.png")

# 5. スマホ（探検中） ------------------------------------------------------
sp = Image.open(os.path.join(SRC, "scene3_explore.png")).convert("RGBA")
sp = common_hud(sp, hints=None, scale=0.85, keys=False)
L = layer(sp)
d = ImageDraw.Draw(L)
# 左のスティック
sx, sy = 330, 690
d.ellipse((sx - 150, sy - 150, sx + 150, sy + 150), fill=(255, 250, 242, 90), outline=(255, 250, 242, 200), width=5)
d.ellipse((sx - 60 + 30, sy - 60 - 20, sx + 60 + 30, sy + 60 - 20), fill=(255, 250, 242, 220))
# 右のボタン5個
btns = [("使う", 1720, 870, 105), ("こねる", 1520, 950, 82), ("ジャンプ", 1780, 650, 78),
        ("型", 1560, 750, 66), ("ロック", 1370, 870, 62)]
for lab, x, y, r in btns:
    d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 250, 242, 210), outline=(165, 120, 90, 230), width=5)
    center_text(d, (x, y - 18), lab, F(int(r * 0.38)))
center_text(d, (1500, 470), "右側をドラッグで視点", F(26), (255, 250, 242, 255))
sp = Image.alpha_composite(sp, L)
save(sp, "画面_スマホ.png")

# 一覧 -------------------------------------------------------------------
names = [("画面_タイトル.png", "タイトル"), ("画面_探検中.png", "探検中（PC）"), ("画面_戦闘中.png", "戦闘中（ロックオン）"),
         ("画面_こねる.png", "こねる（時間がゆっくり）"), ("画面_スマホ.png", "スマホ（ボタン5個）")]
W = 1920
tw, th = 900, 506
sheet = Image.new("RGB", (W, 120 + 3 * (th + 80)), (247, 243, 236))
d = ImageDraw.Draw(sheet)
d.text((60, 36), "ねんど職人　ゲーム画面のモック", font=F(52), fill=INK)
for i, (fn, cap) in enumerate(names):
    col, row = i % 2, i // 2
    x = 60 + col * (tw + 60)
    y = 120 + row * (th + 80)
    sheet.paste(Image.open(os.path.join(OUT, fn)).convert("RGB").resize((tw, th)), (x, y))
    d.text((x, y + th + 12), cap, font=F(30), fill=INK)
sheet.save(os.path.join(OUT, "画面モック一覧.png"))
print("saved overview")
