"""Finds walls drawn twice in one place. Two such walls fight for the same pixels and flicker as the camera moves.

python -m pipeline.overlap [folder of .tile files]
"""
import collections, glob, pathlib, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
import shapely
from pipeline.sixcity import validate
from pipeline.sixcity.config import BUILD

NEAR = 0.03  # metres between two planes that count as one


def triangles(path, mesh):
    """Upright building triangles: material group, plane angle and offset, and their outline within the plane."""
    head, meshes = validate.read(pathlib.Path(path))
    m = next((m for m in head["meshes"] if m["name"] == mesh), None)
    kinds, tris = [], []
    if not m:
        return None
    p, idx = meshes[mesh]["p"].astype("f8"), meshes[mesh]["i"].reshape(-1)
    for s in m["submeshes"]:
        if s["material"].startswith(("facade", "trim", "balcony", "signs")):
            t = p[idx[s["start"]:s["start"] + s["count"]].reshape(-1, 3)]
            tris.append(t)
            kinds += [s["material"].split("_")[0]] * len(t)
    if not tris:
        return None
    t = np.concatenate(tris)
    n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
    a = np.linalg.norm(n, axis=1)
    ok = (a > .02) & (np.abs(n[:, 1]) < .01 * a)
    t, n, kinds = t[ok], n[ok] / a[ok][:, None], np.array(kinds)[ok]
    along = np.stack([-n[:, 2], n[:, 0]], 1)
    flat = np.stack([np.einsum("ijk,ik->ij", t[:, :, [0, 2]], along), t[:, :, 1]], 2)
    return kinds, np.arctan2(n[:, 2], n[:, 0]), (t[:, 0] * n).sum(1), flat, t.mean(1)


def scan(args):
    """Square metres drawn twice in one tile, by kind of surface, and the worst places."""
    path, mesh = args
    r = triangles(path, mesh)
    total, worst = collections.Counter(), []
    if r is None:
        return pathlib.Path(path).stem, total, worst
    kinds, angle, off, flat, mid = r
    shape = shapely.polygons(flat)
    tree = shapely.STRtree(shape)
    i, j = tree.query(shape, predicate="intersects")
    turn = np.abs((angle[i] - angle[j] + np.pi) % (2 * np.pi) - np.pi)
    k = (i < j) & (turn < .004) & (np.abs(off[i] - off[j]) < NEAR)
    i, j = i[k], j[k]
    area = shapely.area(shapely.intersection(shape[i], shape[j]))
    for a, b, s in zip(i, j, area):
        if s > .05:
            total["/".join(sorted((kinds[a], kinds[b])))] += s
            worst.append((round(float(s), 1), kinds[a], kinds[b], [round(float(v), 1) for v in mid[a]]))
    return pathlib.Path(path).stem, total, sorted(worst, reverse=True)[:5]


def main():
    folder = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else BUILD / "tiles"
    files = sorted(glob.glob(str(folder / "*.tile")))
    with ProcessPoolExecutor(10) as ex:
        for mesh in ("near", "far"):
            res = list(ex.map(scan, [(f, mesh) for f in files], chunksize=8))
            total = sum((r[1] for r in res), collections.Counter())
            print(f"OVERLAP_REPORT {mesh} tiles={len(res)} m2:", {k: round(v) for k, v in total.items()})
            for name, t, w in sorted(res, key=lambda r: -sum(r[1].values()))[:6]:
                print("  ", name, round(sum(t.values())), w[:3])


if __name__ == "__main__":
    main()
