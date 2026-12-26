"""Puts each matched capture beside its reference photo. Usage: python -m pipeline.compare [captures folder]"""
import json, pathlib, sys
from PIL import Image

ROOT = pathlib.Path(__file__).parents[1]
src = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "qa/captures/latest"
H, tiles = 760, []
for s in json.loads((ROOT / "qa/cameras.json").read_text())["shots"]:
    a = src / f"{s['name']}.png"
    if s.get("photo") and a.exists():
        for f in (ROOT / "art/reference" / s["photo"], a):
            im = Image.open(f).convert("RGB")
            tiles.append(im.resize((round(im.width * H / im.height), H), Image.LANCZOS))
rows = [tiles[i:i + 4] for i in range(0, len(tiles), 4)]
out = Image.new("RGB", (max(sum(t.width + 6 for t in r) for r in rows), len(rows) * (H + 6)))
for j, r in enumerate(rows):
    x = 0
    for t in r:
        out.paste(t, (x, j * (H + 6)))
        x += t.width + 6
out.save(src / "compare.jpg", quality=88)
print("COMPARE_OK", src / "compare.jpg", out.size)
