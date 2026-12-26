"""Compares brightness and colour of matched captures and photos: dark, middle and bright parts, and how blue or warm."""
import json, pathlib
import numpy as np
from PIL import Image

ROOT = pathlib.Path(__file__).parents[1]
print("view              photo p10/p50/p90  warm |  game p10/p50/p90  warm")
for s in json.loads((ROOT / "qa/cameras.json").read_text())["shots"]:
    if s.get("photo"):
        r = []
        for f in (ROOT / "art/reference" / s["photo"], ROOT / "qa/captures/latest" / f"{s['name']}.png"):
            a = np.asarray(Image.open(f).convert("RGB").resize((400, 300)), float)
            y = a @ (.299, .587, .114)
            dark = a[y < np.median(y)].mean(0)
            r.append("%3d /%3d /%3d   %+.2f" % (*np.percentile(y, (10, 50, 90)), (dark[0] - dark[2]) / dark.mean()))
        print(f"{s['name']:16}  {r[0]}  |  {r[1]}")
