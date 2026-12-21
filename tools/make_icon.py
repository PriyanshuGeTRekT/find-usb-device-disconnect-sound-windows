"""Generates src/DingDetective.ico (16-256 px) and docs/icon.png.

Design: teal -> indigo rounded tile, white magnifying glass, USB trident inside the lens, and
two small "ding" sound arcs. Usage: python tools/make_icon.py  (needs Pillow)
"""
import os
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEAL, INDIGO = (20, 184, 166), (79, 70, 229)


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def render(s, small):
    S = s * 4  # supersample
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    m = 0 if small else int(S * 0.05)
    rad = int(S * 0.22)

    # gradient tile
    grad = Image.new("RGBA", (S, S))
    gd = ImageDraw.Draw(grad)
    for y in range(S):
        for_x = lerp(TEAL, INDIGO, y / S)
        gd.line([(0, y), (S, y)], fill=for_x + (255,))
    # diagonal feel: blend with horizontal ramp
    ramp = Image.linear_gradient("L").rotate(90).resize((S, S))
    grad2 = Image.new("RGBA", (S, S), INDIGO + (255,))
    grad = Image.composite(grad, grad2, ramp.point(lambda v: 255 - v // 3))
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle([m, m, S - m - 1, S - m - 1], rad, fill=255)
    if not small:
        sh = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        ImageDraw.Draw(sh).rounded_rectangle([m, m + S * 0.02, S - m - 1, S - m - 1 + S * 0.02], rad, fill=(0, 0, 0, 90))
        img = Image.alpha_composite(img, sh.filter(ImageFilter.GaussianBlur(S * 0.015)))
    img.paste(grad, (0, 0), mask)

    d = ImageDraw.Draw(img)
    white = (255, 255, 255, 255)
    k = 1.12 if small else 1.0
    # lens
    cx, cy, r = S * 0.44, S * 0.43, S * 0.235 * k
    lw = int(S * 0.065 * k)
    glass = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(glass).ellipse([cx - r, cy - r, cx + r, cy + r], fill=(255, 255, 255, 48))
    img = Image.alpha_composite(img, glass)
    d = ImageDraw.Draw(img)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=white, width=lw)
    # handle
    import math
    a = math.radians(45)
    x0, y0 = cx + (r - lw * 0.2) * math.cos(a), cy + (r - lw * 0.2) * math.sin(a)
    x1, y1 = cx + r * 1.95 * math.cos(a), cy + r * 1.95 * math.sin(a)
    hw = int(S * 0.095 * k)
    d.line([(x0, y0), (x1, y1)], fill=white, width=hw)
    d.ellipse([x1 - hw / 2, y1 - hw / 2, x1 + hw / 2, y1 + hw / 2], fill=white)

    if not small:
        # USB trident inside the lens
        ink = (255, 255, 255, 255)
        t = S * 0.012
        top, bot = cy - r * 0.62, cy + r * 0.55
        d.line([(cx, top + S * 0.03), (cx, bot)], fill=ink, width=int(t * 2.2))
        ah = S * 0.045
        d.polygon([(cx, top - ah * 0.3), (cx - ah * 0.75, top + ah), (cx + ah * 0.75, top + ah)], fill=ink)
        br = S * 0.028
        d.ellipse([cx - br, bot - br * 0.6, cx + br, bot + br * 1.4], fill=ink)
        # left branch -> circle
        lx, ly = cx - r * 0.45, cy - r * 0.12
        d.line([(cx, cy + r * 0.25), (lx, cy + r * 0.02), (lx, ly)], fill=ink, width=int(t * 2), joint="curve")
        cr = S * 0.022
        d.ellipse([lx - cr, ly - cr * 1.6, lx + cr, ly + cr * 0.4], fill=ink)
        # right branch -> square
        rx, ry = cx + r * 0.45, cy - r * 0.28
        d.line([(cx, cy + r * 0.05), (rx, cy - r * 0.15), (rx, ry)], fill=ink, width=int(t * 2), joint="curve")
        q = S * 0.02
        d.rectangle([rx - q, ry - q * 2, rx + q, ry], fill=ink)

        # "ding" arcs top-right
        ax, ay = S * 0.70, S * 0.20
        for i, rr in enumerate((S * 0.07, S * 0.12)):
            d.arc([ax - rr, ay - rr, ax + rr, ay + rr], -60, 30, fill=(255, 255, 255, 230 - i * 60), width=int(S * 0.022))

    return img.resize((s, s), Image.LANCZOS)


def main():
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    imgs = [render(n, n <= 32) for n in sizes]
    os.makedirs(os.path.join(ROOT, "docs"), exist_ok=True)
    imgs[-1].save(os.path.join(ROOT, "docs", "icon.png"))
    imgs[-1].save(os.path.join(ROOT, "src", "DingDetective.ico"), sizes=[(n, n) for n in sizes], append_images=imgs[:-1])
    print("wrote src/DingDetective.ico and docs/icon.png")


if __name__ == "__main__":
    main()
