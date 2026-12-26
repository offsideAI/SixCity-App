"""Stage 9: every light the night needs, for the whole city in one small file: lamp heads, signals, rooftop beacons, and the lie of the land.

lights.bytes, little-endian: b"SIXL", int32 version, then the land grid (float32 x0, z0, step; int32 width, height; float16 heights),
then int32 counts of lamps, signals and beacons, then float32 x, y, z for each. Unity axes: x east, y up, z north.
"""
import glob, json, math, pickle, struct
import numpy as np
import shapely
from .cities import current as here
from .city import Ground, elevation
from .config import BUILD, DATA, GENERATED, TILE, region

STEP = 16
LAMP = (2.28, 7.8)     # how far a lamp's head reaches over the road, and how high
SIGNAL = (3.45, 5.43)
BEACON = 95             # buildings taller than this carry a red light


def heads(items, reach, up):
    """Where the lit end of each prop is. Yaw is degrees clockwise from north."""
    a = np.asarray(items, "f8").reshape(-1, 5)
    yaw = np.radians(a[:, 3])
    return np.column_stack([a[:, 0] + np.sin(yaw) * reach, a[:, 1] + up, a[:, 2] + np.cos(yaw) * reach])


def fog(area):
    """fog.bytes: b"SIXF", int32 version, float32 x0, z0, step, int32 width, height, then a byte per cell: 0 clear, 255 deep in the bank."""
    city = pickle.load(open(BUILD / "city.pkl", "rb"))
    step, reach = 40, 4200
    x0, y0, x1, y1 = area.bounds
    x0, y0 = x0 - reach, y0 - reach
    w, h = int((x1 + reach - x0) / step), int((y1 + reach - y0) / step)
    X, Y = np.meshgrid(x0 + (np.arange(w) + .5) * step, y0 + (np.arange(h) + .5) * step)
    at = shapely.points(X, Y)
    # The bank stands farther off over open water, so that the waterfront keeps its view.
    sea = shapely.union_all(city["water"][city["sea"]:])
    shapely.prepare(sea)
    over = np.clip(shapely.distance(area, at) / 400, 0, 1) * np.maximum(shapely.contains(sea, at), (X < x0 + 40) | (Y > area.bounds[3] + 900))
    u = np.clip((shapely.distance(area, at) - 40 - 420 * over) / 620, 0, 1)
    out = GENERATED / "Map/fog.bytes"
    out.write_bytes(b"SIXF" + struct.pack("<ifffii", 1, x0, y0, step, w, h) + np.round(u * u * (3 - 2 * u) * 255).astype("u1").tobytes())
    print(f"FOG_REPORT {w} x {h} cells, clear share {(u == 0).mean():.2f}")


def main():
    area = region("boundary")
    g = Ground(*elevation(area))
    x0, y0, x1, y1 = area.bounds
    # Whole tiles, with a street's width to spare: edge tiles reach past the boundary.
    x0, y0, x1, y1 = (math.floor(x0 / TILE) - .25) * TILE, (math.floor(y0 / TILE) - .25) * TILE, (math.ceil(x1 / TILE) + .25) * TILE, (math.ceil(y1 / TILE) + .25) * TILE
    w, h = int(math.ceil((x1 - x0) / STEP)) + 2, int(math.ceil((y1 - y0) / STEP)) + 2
    X, Y = np.meshgrid(x0 + (np.arange(w) + .5) * STEP, y0 + (np.arange(h) + .5) * STEP)
    land = g(X, Y).astype("<f2")

    kinds = {"lamp": [], "signal": []}
    for f in sorted(glob.glob(str(DATA / "tiles/*.json"))):
        for p in json.load(open(f))["props"]:
            if p["kind"] in kinds:
                kinds[p["kind"]] += p["items"]
    tall = {}
    for b in pickle.load(open(BUILD / "city.pkl", "rb"))["buildings"]:
        if b["h"] > BEACON and b["geom"].area > 90:
            c = b["geom"].representative_point()
            # One light for a building in many parts: the highest.
            k = b["parent"]
            top = float(g(c.x, c.y)) + b["h"] + 1.2
            if k not in tall or top > tall[k][1]:
                tall[k] = (c.x, top, c.y)
    sets = [heads(kinds["lamp"], *LAMP), heads(kinds["signal"], *SIGNAL), np.array(list(tall.values())).reshape(-1, 3)]
    out = GENERATED / "Map/lights.bytes"
    with open(out, "wb") as f:
        f.write(b"SIXL" + struct.pack("<ifffii", 1, x0, y0, STEP, w, h) + land.tobytes() + struct.pack("<iii", *map(len, sets)))
        for s in sets:
            f.write(s.astype("<f4").tobytes())
    if here.FOG:
        fog(area)
    print(f"LIGHTS_REPORT lamps={len(sets[0])} signals={len(sets[1])} beacons={len(sets[2])} KB={out.stat().st_size // 1024}")


if __name__ == "__main__":
    main()
