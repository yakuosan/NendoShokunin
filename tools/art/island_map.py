"""島の平面図（設計書の 7.1）を描く。

python3 tools/art/island_map.py <出力PNG>
1px = 0.25m（島は約 300m × 300m）。
"""
import math
import sys
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1]
FONT = "/System/Library/Fonts/ヒラギノ丸ゴ ProN W4.ttc"
F = lambda s: ImageFont.truetype(FONT, s)  # noqa: E731
INK, SUB = (74, 58, 48), (130, 115, 100)
W, H = 1600, 1400
img = Image.new("RGB", (W, H), (190, 222, 236))
d = ImageDraw.Draw(img)

cx, cy, S = 760, 740, 4.0  # 中心と、1m あたりの px


def m(x, y):
    return (cx + x * S, cy - y * S)


# 島の形
pts = []
for i in range(72):
    a = i / 72 * math.tau
    r = 150 + 12 * math.sin(a * 3) + 8 * math.cos(a * 5)
    pts.append(m(math.cos(a) * r, math.sin(a) * r))
d.polygon(pts, fill=(232, 222, 196), outline=(170, 150, 120), width=4)

# 地方（中心 x, y、半径、色、名前、番号）
regions = [
    (0, 0, 32, (156, 196, 110), "0 村（練習の広場）"),
    (0, -78, 46, (122, 178, 92), "1 村のまわり（緑）"),
    (-88, 10, 46, (232, 170, 190), "2 お菓子の丘（桃）"),
    (88, 10, 46, (236, 206, 98), "3 おもちゃの町（黄）"),
    (60, 92, 40, (150, 190, 230), "4 雲の上（青）"),
    (-40, 105, 36, (160, 110, 90), "5 火山"),
]
for x, y, r, col, name in regions:
    x0, y0 = m(x - r, y + r)
    x1, y1 = m(x + r, y - r)
    d.ellipse((x0, y0, x1, y1), fill=col, outline=(110, 90, 70), width=3)

# 道（行ける順番）
paths = [((0, -32), (0, -40), "はじめに"), ((-28, 10), (-48, 10), "1のあと"), ((28, 10), (48, 10), "1のあと"),
         ((14, 28), (38, 62), "1のあと・風に乗る"), ((-14, 30), (-28, 75), "泉が4つそろうと開く")]
for (a, b, lab) in paths:
    d.line((*m(*a), *m(*b)), fill=(120, 90, 60), width=10)
    mx, my = m((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
    w = d.textlength(lab, font=F(20))
    d.rounded_rectangle((mx - w / 2 - 8, my - 52, mx + w / 2 + 8, my - 20), radius=10, fill=(255, 250, 242))
    d.text((mx - w / 2, my - 48), lab, font=F(20), fill=INK)

# 色の泉（◆）と粘土の泉（●）
fount = [(0, -100), (-108, 24), (104, 30), (66, 110)]
for x, y in fount:
    px, py = m(x, y)
    d.polygon([(px, py - 18), (px + 14, py), (px, py + 18), (px - 14, py)], fill=(250, 250, 250), outline=INK, width=3)
springs = [(6, 10), (-20, -62), (22, -86), (-6, -112), (-70, -6), (-100, 40), (-80, -22), (70, -8), (100, 44), (84, 30),
           (40, 82), (76, 96), (58, 120), (-36, 82), (-50, 122)]
for x, y in springs:
    px, py = m(x, y)
    d.ellipse((px - 9, py - 9, px + 9, py + 9), fill=(165, 120, 90), outline=(255, 255, 255), width=2)
# 隠れた型（★）
for x, y, lab in [(-28, -96, "ばね"), (-104, -22, "おとり人形"), (100, -14, "ブーメラン")]:
    px, py = m(x, y)
    d.text((px - 12, py - 18), "★", font=F(30), fill=(220, 120, 40))
    d.text((px + 18, py - 12), lab, font=F(20), fill=(200, 100, 30))

# 地方の名前（印の上に重ねる）
for x, y, r, col, name in regions:
    tx, ty = m(x, y)
    w = d.textlength(name, font=F(28))
    d.rounded_rectangle((tx - w / 2 - 10, ty - 20, tx + w / 2 + 10, ty + 20), radius=12, fill=(255, 250, 242))
    d.text((tx - w / 2, ty - 16), name, font=F(28), fill=INK)

# 凡例と目盛り
d.text((40, 30), "ねんど職人　島の平面図（設計書 7.1）", font=F(44), fill=INK)
legend = [("◆", "色の泉（取り戻す）"), ("●", "粘土の泉（復活の場所・保存）"), ("★", "隠れた型"), ("━", "道と、行けるようになる順番")]
for i, (sym, lab) in enumerate(legend):
    d.text((40, 100 + i * 40), sym + "　" + lab, font=F(26), fill=INK)
x0, y0 = 60, H - 70
d.line((x0, y0, x0 + 50 * S, y0), fill=INK, width=6)
d.text((x0, y0 + 10), "50m", font=F(24), fill=INK)
d.text((W - 180, H - 60), "↑ 北", font=F(30), fill=INK)
img.save(OUT)
print("saved", OUT)
