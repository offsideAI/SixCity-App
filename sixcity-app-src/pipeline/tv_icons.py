"""The Apple TV icon and top shelf, made from the game's own night skyline: make tv-icons."""
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from .sixcity.config import ROOT

OUT = ROOT / "unity/Assets/SixCity/Art/Icons"
FONT = str(ROOT / "unity/Assets/SixCity/UI/Fonts/Fraunces-SemiBold.ttf")
CREAM = (255, 248, 234)


def name(size, at, points):
    """The game's name with a soft shadow, on nothing."""
    font = ImageFont.truetype(FONT, points)
    shadow = Image.new("RGBA", size); ImageDraw.Draw(shadow).text(at, "SixCity", (0, 0, 0, 200), font, anchor="mm")
    im = shadow.filter(ImageFilter.GaussianBlur(points // 14))
    ImageDraw.Draw(im).text(at, "SixCity", CREAM + (255,), font, anchor="mm")
    return im


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    sky = Image.open(ROOT / "qa/captures/night/shelf.png").convert("RGB")
    w, h = sky.size
    shelf = sky.convert("RGBA"); shelf.alpha_composite(name(sky.size, (w * .74, h * .2), h // 5))
    shelf.convert("RGB").save(OUT / "tv_shelf.png")
    cw = h * 5 // 3; x = max(int(w * .4) - cw // 2, 0)     # 5:3 round the tower
    sky.crop((x, 0, x + cw, h)).resize((1280, 768), Image.LANCZOS).save(OUT / "tv_back.png")
    name((1280, 768), (640, 630), 190).save(OUT / "tv_front.png")
    print("ICONS_OK", sky.size)


if __name__ == "__main__":
    main()
