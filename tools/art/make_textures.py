"""つなぎ目のない質感の画像を作る（T-101）。外の画像は使わず、すべて計算で作る。

python3 tools/art/make_textures.py [出力フォルダ]
出力：<名前>_d.png（濃淡。色は Unity の質感で付ける）と <名前>_n.png（凹凸の向き＝ノーマルマップ）
どれも 512×512 で、上下左右がつながる（タイル状に並べても境目が出ない）。
"""
import os
import sys
import numpy as np
from PIL import Image

OUT = sys.argv[1] if len(sys.argv) > 1 else "unity/Assets/_Project/Art/Textures"
N = 512
rng = np.random.default_rng(20261208)
os.makedirs(OUT, exist_ok=True)

yy, xx = np.mgrid[0:N, 0:N] / N  # 0〜1


def fractal(scale_lo, scale_hi, power=1.0):
    """つながるノイズ（周波数の空間で作るので、自然に上下左右がつながる）。"""
    f = np.fft.fftfreq(N) * N
    fx, fy = np.meshgrid(f, f)
    r = np.sqrt(fx ** 2 + fy ** 2)
    band = (r >= scale_lo) & (r <= scale_hi)
    amp = np.where(band, 1.0 / np.maximum(r, 1) ** power, 0)
    phase = rng.uniform(0, 2 * np.pi, (N, N))
    spec = amp * np.exp(1j * phase)
    img = np.real(np.fft.ifft2(spec))
    img -= img.min()
    return img / max(img.max(), 1e-9)


def worley(n_points, seed_shift=0.0):
    """つながるセル（石の割れ目）。点を周りの8マスにも写して距離を測る。"""
    pts = rng.uniform(0, 1, (n_points, 2))
    d1 = np.full((N, N), 9.0)
    d2 = np.full((N, N), 9.0)
    for ox in (-1, 0, 1):
        for oy in (-1, 0, 1):
            for px, py in pts:
                d = np.sqrt((xx - (px + ox)) ** 2 + (yy - (py + oy)) ** 2)
                d2 = np.where(d < d1, d1, np.minimum(d2, d))
                d1 = np.minimum(d1, d)
    return d1, d2


def normal_map(h, strength):
    """高さから、凹凸の向き（つながる差分）。"""
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * strength
    nz = np.ones_like(h)
    l = np.sqrt(dx ** 2 + dy ** 2 + nz ** 2)
    n = np.stack([-dx / l, dy / l, nz / l], axis=-1)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)


def save(name, detail, height, strength):
    d = (np.clip(detail, 0, 1) * 255).astype(np.uint8)
    Image.fromarray(d, "L").convert("RGB").save(os.path.join(OUT, f"{name}_d.png"))
    Image.fromarray(normal_map(height, strength), "RGB").save(os.path.join(OUT, f"{name}_n.png"))
    print("saved", name)


# 粘土：手でこねたうねり＋指の跡（輪の筋）
lumps = fractal(2, 10, 1.2)
fine = fractal(20, 90, 0.8)
rings = np.zeros((N, N))
for _ in range(9):
    cx, cy = rng.uniform(0, 1, 2)
    for ox in (-1, 0, 1):
        for oy in (-1, 0, 1):
            d = np.sqrt((xx - cx - ox) ** 2 + (yy - cy - oy) ** 2)
            w = np.exp(-(d / 0.13) ** 2)
            rings += w * (0.5 + 0.5 * np.sin(d * 260))
rings /= rings.max()
h = lumps * 0.6 + rings * 0.25 + fine * 0.15
save("clay", 0.86 + 0.14 * (lumps * 0.7 + fine * 0.3), h, 6.0)

# 石：割れ目のあるかたまり
d1, d2 = worley(22)
crack = np.clip((d2 - d1) * 18, 0, 1)
grain = fractal(30, 160, 0.6)
h = crack * 0.7 + fractal(3, 14, 1.0) * 0.2 + grain * 0.1
save("stone", 0.55 + 0.35 * crack * (0.7 + 0.3 * grain) + 0.1 * fractal(4, 20), h, 9.0)

# 木：たての木目
warp = fractal(2, 8, 1.0)
lines = 0.5 + 0.5 * np.sin((xx * 34 + warp * 3.0) * 2 * np.pi)
knots = fractal(6, 24, 1.0)
h = lines * 0.6 + knots * 0.4
save("wood", 0.55 + 0.35 * lines * (0.6 + 0.4 * knots) + 0.1 * fractal(40, 160, 0.5), h, 5.0)

# しっくい：こまかいざらざら
h = fractal(8, 60, 0.9) * 0.6 + fractal(60, 200, 0.5) * 0.4
save("plaster", 0.85 + 0.15 * fractal(3, 18, 1.0), h, 4.0)

# かわら：ずらして並べた横長の板
rows = 8
ry = yy * rows
rowi = np.floor(ry)
cols = 4
rx = xx * cols + (rowi % 2) * 0.5
tile_u = rx - np.floor(rx)
tile_v = ry - rowi
edge = np.minimum(np.minimum(tile_u, 1 - tile_u) * 6, np.minimum(tile_v, 1 - tile_v) * 10)
edge = np.clip(edge, 0, 1)
curve = np.sin(tile_v * np.pi) * 0.5
h = edge * 0.6 + curve * 0.3 + fractal(20, 80, 0.7) * 0.1
save("tiles", 0.35 + 0.65 * edge * (0.8 + 0.2 * fractal(4, 16)), h, 8.0)

# 葉：ふさふさしたかたまり
blob = fractal(10, 40, 1.0)
fine = fractal(40, 180, 0.6)
h = blob * 0.7 + fine * 0.3
save("leaves", 0.45 + 0.55 * (blob * 0.8 + fine * 0.2), h, 7.0)

# 地面（草と土）：まだらと細かい筋
patch = fractal(2, 8, 1.0)
blades = fractal(80, 240, 0.4)
h = patch * 0.3 + blades * 0.7
save("ground", 0.6 + 0.4 * (patch * 0.6 + blades * 0.4), h, 5.0)
