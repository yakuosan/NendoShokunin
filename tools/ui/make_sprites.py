# -*- coding: utf-8 -*-
"""UI の画像（アイコンと粘土の板）を、モックと同じ SVG／CSS から PNG にする（T-112）。

決まり：Docs/UI_SPEC.md の「A 粘土プレート風」。アイコンの形は Docs/mockups/UI_型アイコン_たたき台.html と
UI_部品カタログ_たたき台.html の SVG をそのまま使う（同じ形を2回描かない）。
使い方：python3 tools/ui/make_sprites.py <出力フォルダ>
  1. アイコンと板を並べた HTML を作る（透明な背景）
  2. Chrome（ヘッドレス）で写す
  3. 1つずつ切り出して <名前>.png にする
"""
import json, os, re, subprocess, sys, tempfile
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MOCK = os.path.join(ROOT, "Docs", "mockups")
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
INK = "#3A2A20"

def js_block(path, start, end_mark):
    s = open(path, encoding="utf-8").read()
    a = s.index(start); b = s.index(end_mark, a) + len(end_mark)
    return s[a:b]

def subst(t):
    return (t.replace("${INK_}", INK).replace("${INK}", INK).replace("${W * 2 + 1}", "10").replace("${W * 2}", "9")
             .replace("${W + 3}", "7.5").replace("${W}", "4.5"))

def molds():
    s = open(os.path.join(MOCK, "UI_型アイコン_たたき台.html"), encoding="utf-8").read()
    out = {}
    for mid in ["ball", "hammer", "ladder", "board", "shield", "umbrella", "spring", "boomerang", "decoy"]:
        a = s.index('{ id: "%s"' % mid); a = s.index("svg: `", a) + 6; b = s.index("` }", a)
        out["mold_" + mid] = subst(s[a:b])
    return out

def ui_icons(names):
    s = open(os.path.join(MOCK, "UI_部品カタログ_たたき台.html"), encoding="utf-8").read()
    out = {}
    for n in names:
        key = "    %s: `" % n
        a = s.index(key) + len(key); b = s.index("`,", a)
        out["ui_" + n] = subst(s[a:b])
    return out

PLATE = "#FFF3E2"
SHADOW = "inset 0 5px 0 rgba(255,255,255,.7), inset 0 -6px 0 rgba(58,42,32,.12), 0 6px 0 rgba(58,42,32,.55), 0 10px 22px rgba(0,0,0,.30)"

def main(out):
    os.makedirs(out, exist_ok=True)
    icons = {}
    icons.update(molds())
    icons.update(ui_icons(["heart", "knead", "jump", "menu", "warn", "flag", "drop", "save", "fountainOn", "close", "molds", "pie"]))
    icons["ui_heart_empty"] = f'<path d="M32 56 C 9 40, 5 27, 9 18 C 14 7, 28 8, 32 18 C 36 8, 50 7, 55 18 C 59 27, 55 40, 32 56 Z" fill="rgba(255,243,226,.55)" stroke="{INK}" stroke-width="4.5" stroke-linejoin="round"/>'
    icons["ui_blob"] = f'<path d="M8 38 C 2 22, 20 9, 34 15 C 50 7, 64 25, 54 38 C 50 54, 14 56, 8 38 Z" transform="translate(-1 -2)" fill="#C98A5E" stroke="{INK}" stroke-width="5" stroke-linejoin="round"/><path d="M16 24 q5 -6 12 -5" stroke="#fff" stroke-width="4" fill="none" stroke-linecap="round" opacity=".7"/>'
    icons["ui_crack"] = f'<path d="M14 6 L 24 21 L 18 29 L 29 43 L 25 50 M51 59 L 43 46 L 50 38 L 44 31" stroke="{INK}" stroke-width="4.5" fill="none" stroke-linecap="round" stroke-linejoin="round"/>'
    icons["ui_star"] = f'<path d="M32 2 L 38 24 L 60 32 L 38 40 L 32 62 L 26 40 L 4 32 L 26 24 Z" fill="#FFD36A" stroke="{INK}" stroke-width="5" stroke-linejoin="round"/>'
    # 板（CSS で描く）：名前 → (幅, 高さ, CSS)
    plates = {
        "plate_round": (256, 256, f"left:28px;top:22px;width:200px;height:200px;background:{PLATE};border:12px solid {INK};border-radius:51% 49% 47% 53% / 52% 47% 53% 48%;box-shadow:{SHADOW.replace('5px','10px').replace('6px 0 rgba(58,42,32,.55)','12px 0 rgba(58,42,32,.55)')}"),
        "plate_round_sel": (256, 256, f"left:28px;top:22px;width:200px;height:200px;background:#FFD36A;border:12px solid {INK};border-radius:51% 49% 47% 53% / 52% 47% 53% 48%;box-shadow:{SHADOW.replace('5px','10px').replace('6px 0 rgba(58,42,32,.55)','12px 0 rgba(58,42,32,.55)')}"),
        "plate_round_use": (256, 256, f"left:28px;top:22px;width:200px;height:200px;background:#FFE2A8;border:12px solid {INK};border-radius:51% 49% 47% 53% / 52% 47% 53% 48%;box-shadow:{SHADOW.replace('5px','10px').replace('6px 0 rgba(58,42,32,.55)','12px 0 rgba(58,42,32,.55)')}"),
        "plate_round_empty": (256, 256, f"left:28px;top:22px;width:200px;height:200px;background:rgba(255,243,226,.45);border:12px dashed {INK};border-radius:50%"),
        "plate_round_missing": (256, 256, f"left:28px;top:22px;width:200px;height:200px;background:#D9D1C6;border:10px dashed #9E8C7A;border-radius:50%;box-shadow:inset 0 6px 0 rgba(255,255,255,.35), 0 4px 0 rgba(58,42,32,.25)"),
        # 横長の板（9つに切ってのばす。左右 96px、上下 70px はのばさない）
        "plate_pill": (384, 192, f"left:24px;top:22px;width:336px;height:136px;background:{PLATE};border:12px solid {INK};border-radius:68px 72px 66px 74px / 68px 70px 66px 68px;box-shadow:{SHADOW.replace('5px','10px').replace('6px 0 rgba(58,42,32,.55)','12px 0 rgba(58,42,32,.55)')}"),
        "plate_pill_sel": (384, 192, f"left:24px;top:22px;width:336px;height:136px;background:#FFD36A;border:12px solid {INK};border-radius:68px 72px 66px 74px / 68px 70px 66px 68px;box-shadow:{SHADOW.replace('5px','10px').replace('6px 0 rgba(58,42,32,.55)','12px 0 rgba(58,42,32,.55)')}"),
        # ゲージの中の塗り（粘土色、9つに切ってのばす）と、減る分の斜線（くり返す）
        "gauge_fill": (192, 96, "left:8px;top:8px;width:176px;height:80px;border-radius:40px;background:linear-gradient(#E7B78F, #D9A27A 55%, #B97A50);box-shadow:inset 0 8px 0 rgba(255,255,255,.4)"),
        "gauge_hatch": (64, 64, "left:0;top:0;width:64px;height:64px;background:repeating-linear-gradient(45deg, #E5482B 0 11.3px, #FFF3E2 11.3px 22.6px)"),
        "dot_off": (128, 128, f"left:14px;top:10px;width:100px;height:100px;box-sizing:border-box;border-radius:50%;background:#D9D1C6;border:12px solid {INK};box-shadow:0 7px 0 rgba(58,42,32,.45)"),
        "dot_on": (128, 128, f"left:14px;top:10px;width:100px;height:100px;box-sizing:border-box;border-radius:50%;background:#D9A27A;border:12px solid {INK};box-shadow:0 0 0 10px #fff, 0 7px 0 10px rgba(58,42,32,.45)"),
        "ring_soft": (256, 256, "left:8px;top:8px;width:240px;height:240px;border-radius:50%;background:radial-gradient(rgba(58,42,32,0) 30%, rgba(58,42,32,.45) 31%, rgba(58,42,32,.45) 70%, rgba(58,42,32,0) 71%)"),
        "stick_hint": (256, 256, "left:14px;top:14px;width:228px;height:228px;border-radius:50%;border:8px dashed rgba(255,255,255,.85)"),
    }
    cells = []
    for name, inner in icons.items():
        cells.append((name, 256, 256, f'<svg viewBox="0 0 64 64" width="232" height="232" style="position:absolute;left:12px;top:12px">{inner}</svg>'))
    for name, (w, h, css) in plates.items():
        cells.append((name, w, h, f'<div style="position:absolute;{css}"></div>'))
    # 1列に並べて写す（それぞれの左上の位置を覚える）
    x = 0; layout = []
    html = ['<html><head><style>body{margin:0;background:transparent}.c{position:absolute;overflow:hidden}</style></head><body>']
    W = 4096; y = 0; rowh = 0
    for name, w, h, inner in cells:
        if x + w > W: x = 0; y += rowh + 8; rowh = 0
        html.append(f'<div class="c" style="left:{x}px;top:{y}px;width:{w}px;height:{h}px">{inner}</div>')
        layout.append((name, x, y, w, h)); x += w + 8; rowh = max(rowh, h)
    H = y + rowh + 8
    html.append("</body></html>")
    tmp = tempfile.mkdtemp()
    page = os.path.join(tmp, "sheet.html"); open(page, "w", encoding="utf-8").write("".join(html))
    shot = os.path.join(tmp, "sheet.png")
    subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                    "--default-background-color=00000000", f"--window-size={W},{H}", f"--screenshot={shot}", "file://" + page],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)
    sheet = Image.open(shot).convert("RGBA")
    for name, x, y, w, h in layout:
        sheet.crop((x, y, x + w, y + h)).save(os.path.join(out, name + ".png"))
    print(len(layout), "sprites ->", out)

if __name__ == "__main__":
    main(sys.argv[1])
