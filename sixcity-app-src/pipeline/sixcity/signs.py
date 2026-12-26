"""Paints one texture with every generic shop sign, shared by all cities. Cell order is Toronto's sorted list of names, kept in data/signs.json."""
import json, pickle
from PIL import Image, ImageDraw, ImageFont
from .city import seed
from .config import BUILD, HOME, ROOT

CW, CH, COLS, ROWS = 512, 96, 4, 21
LOOK = [((28, 44, 40), (240, 230, 208)), ((58, 24, 22), (240, 226, 200)), ((236, 228, 210), (40, 34, 30)), ((32, 34, 38), (238, 236, 230)),
        ((24, 38, 58), (240, 232, 214)), ((96, 62, 34), (244, 234, 214)), ((226, 178, 70), (36, 30, 24)), ((66, 84, 60), (242, 236, 218))]


def names():
    if not HOME:  # other cities pick from the signs there are
        return json.loads((ROOT / "data/signs.json").read_text())
    return sorted({p["name"] for p in pickle.load(open(BUILD / "city.pkl", "rb"))["places"] if not p["public"]})


def main():
    if not HOME:
        return print("SIGNS_OK shared")
    n = names()
    (ROOT / "data/signs.json").write_text(json.dumps(n, ensure_ascii=False, indent=0) + "\n")
    if len(n) > COLS * ROWS:
        raise SystemExit(f"{len(n)} signs do not fit")
    im = Image.new("RGB", (CW * COLS, CH * ROWS + 32), (30, 30, 30))
    d = ImageDraw.Draw(im)
    fonts = [ImageFont.truetype(str(ROOT / f"unity/Assets/SixCity/UI/Fonts/{f}.ttf"), 54) for f in ("HankenGrotesk-Bold", "Fraunces-SemiBold", "HankenGrotesk-Medium")]
    for i, t in enumerate(n):
        k = seed(t)
        bg, fg = LOOK[k % len(LOOK)]
        x, y = i % COLS * CW, i // COLS * CH
        d.rectangle([x, y, x + CW - 1, y + CH - 1], fill=bg)
        d.rectangle([x + 6, y + 6, x + CW - 7, y + CH - 7], outline=tuple((a * 2 + b) // 3 for a, b in zip(bg, fg)), width=2)
        d.text((x + CW / 2, y + CH / 2), t.upper() if k >> 8 & 1 and len(t) < 14 else t, fill=fg, font=fonts[(k >> 4) % 3], anchor="mm")
    im.save(ROOT / "unity/Assets/SixCity/Art/Textures/signs.png")
    print("SIGNS_OK", len(n))


def uv(i):
    h = CH * ROWS + 32
    x, y = i % COLS, i // COLS
    return x / COLS, 1 - (y + 1) * CH / h, (x + 1) / COLS, 1 - y * CH / h


if __name__ == "__main__":
    main()
