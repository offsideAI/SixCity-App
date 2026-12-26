"""Checks every built tile: file integrity, budgets, materials and matching edges. Saves a top-down contact sheet.

Usage: python -m pipeline.sixcity.validate    Exits 1 if anything fails.
"""
import json, struct, sys, time
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image, ImageDraw
from .config import BUILD, CITY, DATA, HOME, ROOT

TILES, META = BUILD / "tiles", DATA / "tiles"
MATERIALS = ROOT / "unity/Assets/SixCity/Art/Materials"
SIZE = 250.0
# PRD: 3 million triangles over 5 x 5 tiles, 1 million over 3 x 3. Props and distant tiles need part of that.
NEAR_MAX, FAR_ALL_MAX, GAP = 80_000, 1_000_000, 0.30
DOUBLE_MAX = 4  # square metres in one tile
FIELDS = (("p", "<f4", 3, 12), ("n", "i1", 4, 4), ("u", "<f4", 2, 8), ("w", "<f2", 2, 4), ("c", "u1", 4, 4))
COLOUR = dict(asphalt=(70, 72, 76), ground=(176, 170, 160), grass=(104, 138, 78), deck=(120, 120, 124), roof=(205, 200, 192))


def read(path):
    b = path.read_bytes()
    if b[:4] != b"SIXT":
        raise ValueError("bad magic")
    k = struct.unpack("<I", b[4:8])[0]
    head, at, out = json.loads(b[8:8 + k]), 8 + k, {}
    for m in head["meshes"]:
        d = {}
        for name, t, n, size in FIELDS:
            d[name] = np.frombuffer(b, t, m["vertices"] * n, at).reshape(-1, n)
            at += m["vertices"] * size
        d["i"] = np.frombuffer(b, "<u4", m["indices"], at).reshape(-1, 3)
        at += m["indices"] * 4
        d["sub"] = m["submeshes"]
        out[m["name"]] = d
    if at != len(b):
        raise ValueError(f"{len(b) - at} bytes left over")
    return head, out


def edge(mesh, axis, value):
    """Highest ground at each metre along one side of the tile; NaN where there is none."""
    p, other = mesh["p"], 2 - axis
    out = np.full(int(SIZE), np.nan)
    at = np.arange(len(out)) + 0.5
    on = np.abs(p[:, axis] - value) < 0.02
    e = np.concatenate([mesh["i"][:, [0, 1]], mesh["i"][:, [1, 2]], mesh["i"][:, [2, 0]]])
    for a, b in e[on[e].all(1)]:
        (s0, z0), (s1, z1) = sorted(((p[a, other], p[a, 1]), (p[b, other], p[b, 1])))
        if s1 - s0 < 1e-3:
            continue
        lo, hi = np.searchsorted(at, (s0, s1))
        out[lo:hi] = np.fmax(out[lo:hi], z0 + (at[lo:hi] - s0) / (s1 - s0) * (z1 - z0))
    return out


def doubles(mesh):
    """Square metres drawn twice: triangles with the same corners, to a centimetre, that face the same way. They flicker or waste time."""
    if not len(mesh["i"]):
        return 0, set()
    t = mesh["p"][mesh["i"]]
    c = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
    area = np.linalg.norm(c, axis=1) / 2
    big = np.nonzero(area > 0.05)[0]
    if not len(big):
        return 0, set()
    q = np.round(t[big] * 100).astype("i8")
    order = np.lexsort((q[:, :, 2], q[:, :, 1], q[:, :, 0]))
    q = np.take_along_axis(q, order[:, :, None], 1).reshape(-1, 9)
    key = np.c_[q, np.round(c[big] / area[big, None] / 2).astype("i8")]
    _, inv, n = np.unique(key, axis=0, return_inverse=True, return_counts=True)
    twice = big[n[inv.ravel()] > 1]
    names = {s["material"] for s in mesh["sub"] if ((twice >= s["start"] // 3) & (twice < (s["start"] + s["count"]) // 3)).any()}
    return float(area[twice].sum()), names


def check(path):
    bad, name = [], path.stem
    try:
        head, m = read(path)
    except Exception as e:
        return name, [f"unreadable: {e}"], {}, 0, 0, []
    for k, d in m.items():
        if not np.isfinite(d["p"]).all():
            bad.append(f"{k}: a position is not a number")
        if d["i"].size and d["i"].max() >= len(d["p"]):
            bad.append(f"{k}: an index is out of range")
        for s in d["sub"]:
            if k in ("near", "far") and not (MATERIALS / f"{s['material']}.mat").exists():
                bad.append(f"{k}: no material {s['material']}")
    near, far = (len(m[k]["i"]) if k in m else 0 for k in ("near", "far"))
    if near > NEAR_MAX:
        bad.append(f"near mesh has {near} triangles, over {NEAR_MAX}")
    for k in ("near", "far", "ground_collider"):
        twice, what = doubles(m[k]) if k in m else (0, ())
        if twice > DOUBLE_MAX:
            bad.append(f"{k}: {twice:.0f} square metres are drawn twice ({', '.join(sorted(what))})")
    if not (META / f"{name}.json").exists():
        bad.append("no description in data/tiles")
    g, sides = m.get("ground_collider"), {}
    if g:
        sides = dict(w=edge(g, 0, 0), e=edge(g, 0, SIZE), s=edge(g, 2, 0), n=edge(g, 2, SIZE))
    shapes = []
    if "far" in m:
        for s in m["far"]["sub"]:
            if s["material"] in COLOUR:
                t = m["far"]["p"][m["far"]["i"][s["start"] // 3:(s["start"] + s["count"]) // 3]]
                shapes.append((s["material"], t[:, :, [0, 2]].astype("f4")))
    return name, bad, sides, near, far, shapes


def gaps(a, b):
    """Metres of shared edge where the ground steps, or exists on one side only."""
    both = ~np.isnan(a) & ~np.isnan(b)
    return int((np.abs(a[both] - b[both]) > GAP).sum()), int((np.isnan(a) != np.isnan(b)).sum())


def main():
    t0 = time.time()
    paths = sorted(TILES.glob("*.tile"))
    if not paths:
        sys.exit("VALIDATE_FAILED no tiles; run make tiles")
    with ProcessPoolExecutor(10) as ex:
        res = {r[0]: r for r in ex.map(check, paths, chunksize=8)}
    bad = [f"{n}: {e}" for n, r in res.items() for e in r[1]]
    bad += [f"{p.stem}: described but never built" for p in META.glob("*.json") if p.stem not in res]
    step = hole = 0
    for n, r in res.items():
        x, y = map(int, n.split("_"))
        for q, mine, theirs in ((f"{x + 1}_{y}", "e", "w"), (f"{x}_{y + 1}", "n", "s")):
            if q in res and r[2] and res[q][2]:
                s, h = gaps(r[2][mine], res[q][2][theirs])
                step, hole = step + s, hole + h
                if s > 3 or h > 6:
                    bad.append(f"{n}|{q}: ground steps along {s} m and is missing on one side along {h} m")
    far = sum(r[4] for r in res.values())
    if far > FAR_ALL_MAX:
        bad.append(f"distant tiles total {far} triangles, over {FAR_ALL_MAX}")
    xy = np.array([list(map(int, n.split("_"))) for n in res])
    lo, hi, px = xy.min(0), xy.max(0) + 1, 100
    im = Image.new("RGB", tuple(((hi - lo) * px).tolist()), (58, 96, 122))
    dr = ImageDraw.Draw(im)
    for n, r in res.items():
        x, y = map(int, n.split("_"))
        for mat, t in r[5]:
            q = t * px / SIZE
            q[:, :, 0] += (x - lo[0]) * px
            q[:, :, 1] = (hi[1] - y) * px - q[:, :, 1]
            for tri in q.reshape(-1, 6).tolist():
                dr.polygon(tri, fill=COLOUR[mat])
    for n, r in res.items():
        x, y = map(int, n.split("_"))
        o = ((x - lo[0]) * px, (hi[1] - y - 1) * px)
        flagged = any(n in b.split(":")[0].split("|") for b in bad)
        dr.rectangle((*o, o[0] + px - 1, o[1] + px - 1), outline=(230, 60, 40) if flagged else (90, 90, 90))
    out = ROOT / f"qa/reports/tiles{'' if HOME else '-' + CITY}.jpg"
    out.parent.mkdir(parents=True, exist_ok=True)
    im.save(out, quality=85)
    print("\n".join(bad[:25]))
    print(f"VALIDATE_{'FAILED' if bad else 'OK'} tiles={len(res)} problems={len(bad)} near_max={max(r[3] for r in res.values())} far_total={far} edge_steps={step}m edge_holes={hole}m {time.time() - t0:.0f}s")
    sys.exit(bool(bad))


if __name__ == "__main__":
    main()
