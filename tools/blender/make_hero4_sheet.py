"""主人公のデザイン5案（第4版）のシートを作る（Pillow）。

python3 tools/blender/make_hero4_sheet.py <描画のフォルダ> <出力PNG>
"""
import sys
from PIL import Image, ImageDraw, ImageFont

SRC, OUT = sys.argv[1], sys.argv[2]
FONT = "/System/Library/Fonts/ヒラギノ丸ゴ ProN W4.ttc"
F = lambda s: ImageFont.truetype(FONT, s)  # noqa: E731
INK, SUB, BG, GOOD, BAD = (74, 58, 48), (130, 115, 100), (247, 243, 236), (60, 130, 90), (190, 110, 60)

CARDS = [
    ("a", "A　どっしり", ["ずんぐり・短い足（約3頭身）", "眠そうな線の目", "白いシャツ＋さび色のつなぎ", "頭に刺さった木のヘラ"],
     "◎ 重くてよろける動きが似合う", "△ 走る動きは遅く見える"),
    ("b", "B　ひょろなが", ["細長い体・長い腕（約5頭身）", "大きさの違う左右の目", "緑のセーター＋紺のズボン", "ニット帽と、なびく長いマフラー"],
     "◎ ぶらぶら揺れる、ふにゃふにゃ感", "△ 細くて遠くから見えにくい"),
    ("c", "C　てぶくろ", ["ふつうの体型（約4頭身）", "まぶたのある点の目", "黄色い作業着＋灰青のズボン", "右手だけ大きな革の手袋とゴーグル"],
     "◎ こねる手が目立ち、遊びと合う", "△ 第3版から大きくは変わらない"),
    ("d", "D　ずきん", ["ふつうの体型", "布の頭巾、穴だけの目", "さび色のポンチョ", "背中に粘土の袋"],
     "◎ ふしぎで謎めいた雰囲気", "△ 表情が読めず、少し怖い"),
    ("e", "E　おやゆび", ["少しずんぐり（約3.5頭身）", "親指の形の頭と、点の目", "生成りのシャツ＋青いつなぎ", "おでこの大きな指紋と赤いバンダナ"],
     "◎ 粘土の人形らしさが一番出る", "△ 頭の形の好みが分かれる"),
]

cw = 352
W = 60 * 2 + cw * 5 + 24 * 4
H = 1150
s = Image.new("RGB", (W, H), BG)
d = ImageDraw.Draw(s)
d.text((60, 36), "ねんど職人　主人公のデザイン案（第4版・5案）", font=F(52), fill=INK)
d.text((60, 106), "どれも人の形で、とけ合った粘土の体。上：前から　中：走る　下：斜め後ろから", font=F(24), fill=SUB)
for i, (cid, name, lines, good, bad) in enumerate(CARDS):
    x = 60 + i * (cw + 24)
    y = 160
    d.rounded_rectangle((x, y, x + cw, H - 30), radius=24, fill=(255, 255, 255))
    big = Image.open(f"{SRC}/hero4_{cid}_front.png").crop((110, 40, 590, 640)).resize((cw - 24, 450))
    s.paste(big, (x + 12, y + 12))
    small = (cw - 36) // 2
    for j, v in enumerate(("action", "back")):
        im = Image.open(f"{SRC}/hero4_{cid}_{v}.png").crop((110, 120, 590, 760)).resize((small, int(small * 640 / 480)))
        s.paste(im, (x + 12 + j * (small + 12), y + 472))
    ty = y + 472 + int(small * 640 / 480) + 16
    d.text((x + 18, ty), name, font=F(34), fill=INK)
    for k, ln in enumerate(lines):
        d.text((x + 18, ty + 54 + k * 32), "・" + ln, font=F(20), fill=INK)
    d.text((x + 18, ty + 54 + 4 * 32 + 10), good, font=F(20), fill=GOOD)
    d.text((x + 18, ty + 54 + 5 * 32 + 10), bad, font=F(20), fill=BAD)
s.save(OUT)
print("saved", OUT)
