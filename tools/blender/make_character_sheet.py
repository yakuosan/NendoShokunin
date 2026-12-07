"""キャラクター案の描画を1枚のシートにまとめる（Pillow）。

python3 tools/blender/make_character_sheet.py <描画のフォルダ> <出力PNG>
文字はモック用に macOS のヒラギノ丸ゴを使う（ゲームでは M PLUS Rounded 1c を使う）。
"""
import sys
from PIL import Image, ImageDraw, ImageFont

SRC, OUT = sys.argv[1], sys.argv[2]
FONT = "/System/Library/Fonts/ヒラギノ丸ゴ ProN W4.ttc"
f_title = ImageFont.truetype(FONT, 56)
f_name = ImageFont.truetype(FONT, 40)
f_body = ImageFont.truetype(FONT, 24)
f_small = ImageFont.truetype(FONT, 20)

CARDS = [
    ("a", "A　ねんどっこ", "小さな人の見習い職人",
     ["頭巾と前掛けの、いちばん王道の主人公", "手が大きく、道具を持つ姿が分かりやすい",
      "◎ 人の動き（振る・投げる）が自然", "△ 見た目の新しさは控えめ"]),
    ("b", "B　ケロ", "カエルの見習い職人",
     ["まんまるの体に、飛び出た目", "跳ねる・ぺたんとつぶれる動きが似合う",
      "◎ 色の付いた世界で目立つ緑", "△ 腕が短く、大きな道具は持ちにくい"]),
    ("c", "C　モチ", "頭に芽のある粘土の精",
     ["白い粘土のかたまりから生まれた精", "色を取り戻すほど、芽が育つ演出ができる",
      "◎ 物語（色を取り戻す）と結びつく", "△ 灰色の世界で白が埋もれやすい"]),
]

W, H = 1920, 1320
sheet = Image.new("RGB", (W, H), (247, 243, 236))
d = ImageDraw.Draw(sheet)
d.text((60, 40), "ねんど職人　主人公のデザイン案", font=f_title, fill=(60, 50, 45))
d.text((60, 112), "Blender で作った粘土の3Dモデル（ゲームでもこのモデルを使う）", font=f_small, fill=(120, 110, 100))

cw = (W - 60 * 2 - 40 * 2) // 3
for i, (cid, name, sub, lines) in enumerate(CARDS):
    x = 60 + i * (cw + 40)
    y = 160
    d.rounded_rectangle((x, y, x + cw, H - 40), radius=28, fill=(255, 255, 255))
    main = Image.open(f"{SRC}/char_{cid}_main.png").resize((cw - 40, cw - 40))
    sheet.paste(main, (x + 20, y + 20))
    sy = y + 20 + cw - 40 + 10
    small = (cw - 40 - 20) // 2
    for j, v in enumerate(("front", "side")):
        im = Image.open(f"{SRC}/char_{cid}_{v}.png").resize((small, small))
        im = im.crop((0, small // 6, small, small - small // 6))
        sheet.paste(im, (x + 20 + j * (small + 20), sy))
    ty = sy + small - small // 3 + 16
    d.text((x + 28, ty), name, font=f_name, fill=(60, 50, 45))
    d.text((x + 28, ty + 54), sub, font=f_body, fill=(130, 115, 100))
    for k, ln in enumerate(lines):
        col = (70, 60, 55) if not ln.startswith(("◎", "△")) else ((60, 130, 90) if ln[0] == "◎" else (190, 110, 60))
        d.text((x + 28, ty + 100 + k * 34), ln, font=f_body, fill=col)
sheet.save(OUT)
print("saved", OUT)
