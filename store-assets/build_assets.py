#!/usr/bin/env python3
"""Build DataMeter by GrafiGrow Store visual assets (v1.0.0).

Same family pipeline as the sibling apps (see
~/workspace/tools-income-plan/batterymeter/store-assets/build_assets.py):
- Dark rounded square #0E141B, cyan #22D3EE border.
- DataMeter glyph: a large cyan down arrow (download) next to a smaller
  amber up arrow (upload), over three horizontal per-app usage bars
  (cyan / amber / muted grey, decreasing lengths). Reads as "which app
  is eating the internet" — distinct from NetSpeedMeter's speedometer,
  SysMeter's gauges and BatteryMeter's battery; still readable at 44px.
  Vector-style PIL drawing only — no photographic content, no text
  inside the icon glyph itself.
- Drawn at 2048 supersample, downscaled with LANCZOS.

Emits into ~/workspace/tools-income-plan/datameter/store-assets/:
  icon-512, icon-300, tile-310, tile-150, tile-71, tile-44, logo-50,
  tile-wide-310x150, splash-620x300, banner-1280x640.
Also emits into ~/workspace/tools-income-plan/datameter/assets/:
  icon-512.png and app.ico (16/32/48/64/128/256) for the exe.
"""
from PIL import Image, ImageDraw, ImageFont
import os

BASE = os.path.expanduser("~/workspace/tools-income-plan/datameter")
OUT = os.path.join(BASE, "store-assets")
APP_ASSETS = os.path.join(BASE, "assets")

SS = 2048  # supersample size

BODY = (0x0E, 0x14, 0x1B, 255)      # dark rounded-square body (family)
BORDER = (0x22, 0xD3, 0xEE, 255)    # cyan border
CYAN = (0x22, 0xD3, 0xEE, 255)      # download cyan
AMBER = (0xF5, 0x9E, 0x0B, 255)     # upload amber
WHITE = (255, 255, 255, 255)
GREY = (0x8A, 0x97, 0xA3, 255)      # third per-app bar, muted grey
BG = (0x0A, 0x0F, 0x14, 255)        # dark tile / splash / banner background
SUB = (0xC7, 0xD0, 0xD8, 255)       # muted subtitle grey

FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
FONT_REG = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"

TITLE = "DataMeter by GrafiGrow"
TAGLINE = "See which app is eating your internet"


def _down_arrow(d, cx, top, bottom, shaft_w, head_w, head_h, color):
    """Down arrow: shaft rect + triangular head, centred on cx."""
    shaft_bottom = bottom - head_h
    d.rectangle([cx - shaft_w / 2, top, cx + shaft_w / 2, shaft_bottom],
                fill=color)
    d.polygon([(cx - head_w / 2, shaft_bottom), (cx + head_w / 2, shaft_bottom),
               (cx, bottom)], fill=color)


def _up_arrow(d, cx, top, bottom, shaft_w, head_w, head_h, color):
    """Up arrow: triangular head + shaft rect, centred on cx."""
    head_bottom = top + head_h
    d.polygon([(cx - head_w / 2, head_bottom), (cx + head_w / 2, head_bottom),
               (cx, top)], fill=color)
    d.rectangle([cx - shaft_w / 2, head_bottom, cx + shaft_w / 2, bottom],
                fill=color)


def draw_datameter(size=SS):
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pad = size * 0.03
    r = size * 0.22
    bw = int(size * 0.045)
    # body: dark rounded square + cyan border (family style)
    d.rounded_rectangle([pad, pad, size - pad, size - pad], radius=r,
                        fill=BODY, outline=BORDER, width=bw)
    inner = size - 2 * pad
    ox, oy = pad, pad  # inner origin

    # --- arrows region: top ~55% of the inner square ---
    arr_top = oy + inner * 0.10
    arr_bottom = oy + inner * 0.60
    # large cyan DOWN arrow (download), left of centre
    _down_arrow(d, cx=ox + inner * 0.34, top=arr_top, bottom=arr_bottom,
                shaft_w=inner * 0.13, head_w=inner * 0.30,
                head_h=inner * 0.17, color=CYAN)
    # smaller amber UP arrow (upload), right of centre, shorter
    up_top = arr_top + inner * 0.10
    _up_arrow(d, cx=ox + inner * 0.70, top=up_top, bottom=arr_bottom,
              shaft_w=inner * 0.11, head_w=inner * 0.24,
              head_h=inner * 0.14, color=AMBER)

    # --- per-app bars region: three horizontal bars, decreasing lengths ---
    bar_h = inner * 0.055
    bar_gap = inner * 0.045
    bar_top = oy + inner * 0.70
    bars = [(inner * 0.72, CYAN), (inner * 0.54, AMBER), (inner * 0.36, GREY)]
    for i, (w, color) in enumerate(bars):
        y0 = int(bar_top + i * (bar_h + bar_gap))
        x0 = int(ox + (inner - w) / 2)
        d.rounded_rectangle([x0, y0, int(x0 + w), int(y0 + bar_h)],
                            radius=int(bar_h * 0.5), fill=color)
    return im


def save_tiles(master):
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(APP_ASSETS, exist_ok=True)
    # square tiles from the master
    for name, s in [("icon-512", 512), ("icon-300", 300), ("tile-310", 310),
                    ("tile-150", 150), ("tile-71", 71), ("tile-44", 44),
                    ("logo-50", 50)]:
        master.resize((s, s), Image.LANCZOS).save(os.path.join(OUT, f"{name}.png"))
    # app's own icon (used by the exe) + multi-size .ico
    master.save(os.path.join(APP_ASSETS, "icon-512.png"))
    master.save(os.path.join(APP_ASSETS, "app.ico"),
                sizes=[(16, 16), (32, 32), (48, 48), (64, 64), (128, 128),
                       (256, 256)])
    # wide tile 310x150: dark bg, icon left, name right on two lines
    # (same layout as the sibling wide tiles)
    wide = Image.new("RGBA", (310, 150), BG)
    wd = ImageDraw.Draw(wide)
    icon_small = master.resize((80, 80), Image.LANCZOS)
    wide.paste(icon_small, (14, 35), icon_small)
    f1 = ImageFont.truetype(FONT, 20)
    f2 = ImageFont.truetype(FONT, 20)
    wd.text((108, 49), "DataMeter", font=f1, fill=WHITE)
    wd.text((108, 75), "by GrafiGrow", font=f2, fill=WHITE)
    wide.save(os.path.join(OUT, "tile-wide-310x150.png"))
    # splash 620x300: dark bg, icon centred, full name + tagline below
    splash = Image.new("RGBA", (620, 300), BG)
    sd = ImageDraw.Draw(splash)
    icon_mid = master.resize((140, 140), Image.LANCZOS)
    splash.paste(icon_mid, (240, 30), icon_mid)
    f2_size = 44
    while f2_size > 20:
        f2 = ImageFont.truetype(FONT, f2_size)
        if sd.textlength(TITLE, font=f2) <= 560:
            break
        f2_size -= 1
    tw = sd.textlength(TITLE, font=f2)
    sd.text(((620 - tw) / 2, 190), TITLE, font=f2, fill=WHITE)
    f3 = ImageFont.truetype(FONT, 22)
    tw3 = sd.textlength(TAGLINE, font=f3)
    sd.text(((620 - tw3) / 2, 245), TAGLINE, font=f3, fill=SUB)
    splash.save(os.path.join(OUT, "splash-620x300.png"))
    # banner 1280x640: Store banner — dark bg, icon centred, full name + tagline
    banner = Image.new("RGBA", (1280, 640), BG)
    bd = ImageDraw.Draw(banner)
    icon_big = master.resize((220, 220), Image.LANCZOS)
    banner.paste(icon_big, ((1280 - 220) // 2, 70), icon_big)
    bsize = 64
    while bsize > 32:
        bf = ImageFont.truetype(FONT, bsize)
        if bd.textlength(TITLE, font=bf) <= 1180:
            break
        bsize -= 1
    btw = bd.textlength(TITLE, font=bf)
    bd.text(((1280 - btw) / 2, 330), TITLE, font=bf, fill=WHITE)
    bf2 = ImageFont.truetype(FONT_REG, 32)
    btw2 = bd.textlength(TAGLINE, font=bf2)
    bd.text(((1280 - btw2) / 2, 430), TAGLINE, font=bf2, fill=SUB)
    banner.save(os.path.join(OUT, "banner-1280x640.png"))


def main():
    master = draw_datameter().resize((512, 512), Image.LANCZOS)
    save_tiles(master)
    print("built datameter ->", OUT, "and", APP_ASSETS)


if __name__ == "__main__":
    main()
