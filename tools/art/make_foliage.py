"""葉と草の、透けるところのある模様（T-104）。外の画像は使わず、計算で作る。

python3 tools/art/make_foliage.py [出力フォルダ]
leafcard.png：葉のかたまりを1枚の板に描いたもの（色は白っぽい濃淡。Unity で緑を掛ける）。まわりは透明。
grass.png   ：草の葉の束（下が濃く、先が明るい）。まわりは透明。
"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "unity/Assets/_Project/Art/Textures"
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(1208)

# 葉のかたまり：小さな葉（とがった楕円）をたくさん重ねる。外側ほど少なく、透ける
S = 512
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
for i in range(420):
    r = abs(rng.normal(0, 0.27))
    if r > 0.46:
        continue
    a = rng.uniform(0, 2 * np.pi)
    cx, cy = S / 2 + np.cos(a) * r * S, S / 2 + np.sin(a) * r * S * 0.9
    L = rng.uniform(26, 44)
    W = L * rng.uniform(0.38, 0.5)
    ang = rng.uniform(0, 2 * np.pi)
    shade = int(rng.uniform(150, 255) * (1.0 - 0.35 * r))
    pts = []
    for t in np.linspace(0, 2 * np.pi, 14):
        x = np.cos(t) * L * 0.5
        y = np.sin(t) * W * 0.5 * (1 - 0.35 * np.cos(t))  # 先がとがる
        pts.append((cx + x * np.cos(ang) - y * np.sin(ang), cy + x * np.sin(ang) + y * np.cos(ang)))
    d.polygon(pts, fill=(shade, shade, shade, 255))
    # 葉の筋
    d.line([pts[0], pts[7]], fill=(int(shade * 0.75),) * 3 + (255,), width=2)
img = img.filter(ImageFilter.SMOOTH)
img.save(os.path.join(OUT, "leafcard.png"))
print("saved leafcard")

# 草の束：根もとから少しずつ傾いた細い葉
G = 256
g = Image.new("RGBA", (G, G), (0, 0, 0, 0))
d = ImageDraw.Draw(g)
for i in range(26):
    x0 = G / 2 + rng.normal(0, 22)
    lean = rng.normal(0, 30)
    h = rng.uniform(0.55, 0.98) * G
    w = rng.uniform(5, 9)
    for k in range(24):
        t0, t1 = k / 24, (k + 1) / 24
        y0, y1 = G - t0 * h, G - t1 * h
        xa, xb = x0 + lean * t0 ** 2, x0 + lean * t1 ** 2
        ww0, ww1 = w * (1 - t0), w * (1 - t1)
        c = int(110 + 145 * t1)
        d.polygon([(xa - ww0, y0), (xa + ww0, y0), (xb + ww1, y1), (xb - ww1, y1)], fill=(c, c, c, 255))
g.save(os.path.join(OUT, "grass.png"))
print("saved grass")
