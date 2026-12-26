"""Paints the leaf-cluster atlas (2 x 2: maple, locust, linden, elm) that the tree cards use."""
import math, random
from PIL import Image, ImageDraw, ImageFilter
from .config import ROOT

S = 1024


def leaf_shape(kind):
    if kind == "maple":
        r = [(0, 1), (12, .62), (24, .72), (34, .88), (44, .55), (62, .62), (78, .78), (92, .5), (118, .5), (138, .42), (165, .22), (180, .12)]
    elif kind == "linden":
        r = [(0, 1), (12, .78), (35, .68), (65, .62), (95, .6), (125, .58), (150, .5), (170, .36), (180, .26)]
    else:
        r = [(0, 1), (10, .72), (25, .52), (50, .4), (90, .35), (130, .38), (160, .5), (180, .55)]
    p = r + [(360 - a, q) for a, q in r[-2:0:-1]]
    return [(math.sin(math.radians(a)) * q, math.cos(math.radians(a)) * q) for a, q in p]


def leaf(img, x, y, size, ang, shape, col):
    d = ImageDraw.Draw(img)
    c, s = math.cos(ang), math.sin(ang)
    pts = [(x + (u * c - v * s) * size, y + (u * s + v * c) * size) for u, v in shape]
    d.polygon(pts, fill=col + (255,))
    tip = (x - s * size * .95, y + c * size * .95)
    base = (x + s * size * .3, y - c * size * .3)
    light = tuple(min(255, int(k * 1.22 + 8)) for k in col)
    d.line([base, tip], fill=light + (255,), width=max(2, int(size / 18)))
    half = [p for u, p in zip(shape, pts) if u[0] >= -.01]
    d.polygon(half + [base], fill=tuple(int(k * .88) for k in col) + (255,)) if len(half) > 2 else None


def cluster(kind, base, seed):
    rnd, big = random.Random(seed), Image.new("RGBA", (S, S), tuple(base) + (0,))
    shape, n, size = leaf_shape(kind if kind in ("maple", "linden") else "small"), {"maple": 70, "linden": 95, "locust": 300, "elm": 170}[kind], {"maple": 118, "linden": 92, "locust": 44, "elm": 66}[kind]
    d = ImageDraw.Draw(big)
    twigs = []
    for k in range(7):
        a = -math.pi / 2 + (k - 3) * .42 + rnd.uniform(-.1, .1)
        L = rnd.uniform(.36, .46) * S
        e = (S / 2 + math.cos(a) * L, S * .62 + math.sin(a) * L)
        twigs.append(e)
        d.line([(S / 2, S * .96), (S / 2, S * .62), e], fill=(72, 60, 46, 255), width=7)
    for i in range(n):
        e = rnd.choice(twigs)
        t = rnd.uniform(.12, 1.05)
        x = S / 2 + (e[0] - S / 2) * t + rnd.gauss(0, 58)
        y = S * .62 + (e[1] - S * .62) * t + rnd.gauss(0, 58)
        x, y = min(max(x, size), S - size), min(max(y, size), S - size)
        shade = (.62 + .5 * i / n) * rnd.uniform(.86, 1.14)
        hue = rnd.uniform(-10, 12)
        col = tuple(int(min(255, max(0, c * shade + h))) for c, h in zip(base, (hue, hue * .6, 0)))
        leaf(big, x, y, size * rnd.uniform(.72, 1.1), rnd.uniform(0, math.tau), shape, col)
    return big


def main():
    atlas = Image.new("RGBA", (S * 2, S * 2))
    for i, (k, c) in enumerate((("maple", (74, 104, 40)), ("locust", (108, 134, 56)), ("linden", (72, 108, 46)), ("elm", (82, 112, 48)))):
        atlas.paste(cluster(k, c, i + 3), (i % 2 * S, i // 2 * S))
    # Spread leaf colour under the transparent parts so mip levels do not pick up dark fringes.
    rgb = atlas.convert("RGB")
    blur, a = atlas.copy(), atlas.getchannel("A")
    solid = Image.composite(rgb, Image.new("RGB", rgb.size, (78, 108, 46)), a)
    solid = Image.composite(rgb, solid.filter(ImageFilter.GaussianBlur(24)), a)
    solid.putalpha(a)
    solid.save(ROOT / "unity/Assets/SixCity/Art/Textures/leaves.png")


if __name__ == "__main__":
    main()
