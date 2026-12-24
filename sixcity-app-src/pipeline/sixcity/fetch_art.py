"""Downloads the CC0 scans once and writes art/LICENSES.md."""
import io, json, ssl, urllib.request
from concurrent.futures import ThreadPoolExecutor
import certifi
from PIL import Image
from .config import ROOT

OUT = ROOT / "unity/Assets/SixCity/Art/Textures"
SCANS = {"asphalt": "asphalt_04", "asphalt_worn": "asphalt_02", "sidewalk": "concrete_pavement_02", "brick": "red_brick", "brick_dark": "brick_wall_001",
         "brick_orange": "brick_wall_006", "stone": "concrete_wall_008", "granite": "granite_tile", "grass": "leafy_grass",
         "roof": "gravel_concrete", "bark": "trident_maple_bark", "metal": "metal_plate"}
SKY = "kloofendal_38d_partly_cloudy_puresky"
TLS = ssl.create_default_context(cafile=certifi.where())
UA = {"User-Agent": "asset-fetch/1.0"}


def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=90, context=TLS).read()


def scan(item):
    name, pid = item
    files = json.loads(get(f"https://api.polyhaven.com/files/{pid}"))
    for key, suffix in (("Diffuse", "d"), ("nor_gl", "n"), ("arm", "m")):
        p = OUT / f"{name}_{suffix}.jpg"
        if p.exists():
            continue
        if key in files:
            p.write_bytes(get(files[key]["2k"]["jpg"]["url"]))
        else:  # no packed map: build one from the separate roughness and occlusion maps
            grey = lambda k: Image.open(io.BytesIO(get(files[k]["2k"]["jpg"]["url"]))).convert("L")
            rough = grey("Rough")
            Image.merge("RGB", (grey("AO") if "AO" in files else Image.new("L", rough.size, 255), rough, Image.new("L", rough.size, 0))).save(p, quality=92)
    return name


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    with ThreadPoolExecutor(6) as ex:
        print(list(ex.map(scan, SCANS.items())))
    sky = OUT / "sky.hdr"
    if not sky.exists():
        sky.write_bytes(get(json.loads(get(f"https://api.polyhaven.com/files/{SKY}"))["hdri"]["4k"]["hdr"]["url"]))
    rows = [f"| `Textures/{n}_*.jpg` | [{p}](https://polyhaven.com/a/{p}) | CC0 1.0 |" for n, p in SCANS.items()]
    rows.append(f"| `Textures/sky.hdr` | [{SKY}](https://polyhaven.com/a/{SKY}) | CC0 1.0 |")
    (ROOT / "art/LICENSES.md").write_text("# Third-party assets\n\nWritten by `pipeline/sixcity/fetch_art.py`. Everything not listed here is made by OffsideAI's own scripts.\n\n"
        "| File | Source | Licence |\n| --- | --- | --- |\n" + "\n".join(rows) + "\n\n## Data\n\nSee `data/sources.json`. Credits shown in the game: “© OpenStreetMap contributors” and "
        "“Contains information licensed under the Open Government Licence – Toronto.”\n")


if __name__ == "__main__":
    main()
