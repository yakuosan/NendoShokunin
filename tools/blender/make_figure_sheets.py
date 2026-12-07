"""主人公のポーズ表と、敵の種類の表を作る（Pillow）。

python3 tools/blender/make_figure_sheets.py <描画のフォルダ> <出力フォルダ>
"""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

SRC, OUT = sys.argv[1], sys.argv[2]
FONT = "/System/Library/Fonts/ヒラギノ丸ゴ ProN W4.ttc"
F = lambda s: ImageFont.truetype(FONT, s)  # noqa: E731
INK, SUB, BG = (74, 58, 48), (130, 115, 100), (247, 243, 236)

# 主人公
poses = [("idle", "立ち（だらん）"), ("run", "走る"), ("swing", "ハンマーを振りかぶる"), ("knead", "こねる")]
cw, ch = 440, 566
W = 60 * 2 + cw * 4 + 30 * 3
H = 200 + ch * 2 + 40 + 120
s = Image.new("RGB", (W, H), BG)
d = ImageDraw.Draw(s)
d.text((60, 40), "ねんど職人　主人公（第3版：ふにゃふにゃの粘土）", font=F(52), fill=INK)
d.text((60, 112), "とけ合った粘土のかたまりで作った人の形。右手だけ大きな革の手袋と、おでこのゴーグル。上：前から　下：斜め後ろから",
       font=F(24), fill=SUB)
for i, (p, lab) in enumerate(poses):
    x = 60 + i * (cw + 30)
    for j, v in enumerate(("front", "back")):
        im = Image.open(os.path.join(SRC, f"hero3_{p}_{v}.png")).resize((cw, ch))
        s.paste(im, (x, 170 + j * (ch + 10)))
    d.text((x + 6, 170 + 2 * ch + 24), lab, font=F(32), fill=INK)
s.save(os.path.join(OUT, "キャラクター案_第3版.png"))
print("saved hero sheet")

# 敵
lineup = Image.open(os.path.join(SRC, "enemies_lineup.png"))
W = 1920
s = Image.new("RGB", (W, 200 + lineup.height + 300), BG)
d = ImageDraw.Draw(s)
d.text((60, 40), "ねんど職人　敵の種類（にごり団）", font=F(52), fill=INK)
d.text((60, 112), "とろけた灰色の泥。目が黄色く光る。倒すと、ぺたんとつぶれて粘土を落とす", font=F(24), fill=SUB)
s.paste(lineup, (0, 170))
cards = [(207, "にごり兵", ["近づいて殴る", "基本の敵", "どの道具も効く"]),
         (560, "どろっこ", ["跳ねて体当たり", "群れで来る", "ボール・ハンマー"]),
         (950, "かたぶつ", ["石の盾で正面を防ぐ", "大きいハンマーか", "後ろから"]),
         (1352, "どろなげ", ["離れて泥の玉を投げる", "盾で防いで近づく", "ボールで落とす"]),
         (1700, "いろすい", ["空に浮かび色を吸う", "ボールを投げて", "落とす"])]
y0 = 170 + lineup.height + 20
for x, name, lines in cards:
    w = d.textlength(name, font=F(36))
    d.text((x - w / 2, y0), name, font=F(36), fill=INK)
    for k, ln in enumerate(lines):
        w = d.textlength(ln, font=F(22))
        d.text((x - w / 2, y0 + 56 + k * 34), ln, font=F(22), fill=SUB)
s.save(os.path.join(OUT, "敵の種類.png"))
print("saved enemy sheet")
