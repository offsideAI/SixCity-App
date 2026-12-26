"""What lies beyond the edge of a city with a fog bank: hills, and rows of houses that fade into the fog. One light mesh for everything.

Writes data/build/<city>/outer.tile in the format of the tiles, with a mesh to look at and one to stand on."""
import pickle, time
import numpy as np
import shapely
from scipy.interpolate import LinearNDInterpolator
from scipy.ndimage import gaussian_filter
from shapely.geometry import box
from .cities import current as here
from .config import BUILD, OZ, TILE, region
from .meshio import Buf, write_tile
from .tile import keys

STEP, REACH, HOUSES = 62.5, 3800, 650


def ground(area, x0, y0, nx, ny):
    """Heights every STEP metres: the city's contours, and rough shapes for the hills across the strait."""
    pts = here.ground_points(box(*area.buffer(REACH).bounds))
    X, Y = np.meshgrid(x0 + np.arange(nx) * STEP, y0 + np.arange(ny) * STEP)
    far = pts[:: max(len(pts) // 400_000, 1)]
    h = LinearNDInterpolator(far[:, :2], far[:, 2])(X, Y) - OZ
    h = gaussian_filter(np.nan_to_num(h, nan=0.6), .7)
    land = shapely.contains_xy(here.shore(area.buffer(REACH)), X.ravel(), Y.ravel()).reshape(X.shape)
    h = np.where(land, np.maximum(h, .8), -6)
    for x, y, top, wide in here.FAR_HILLS:
        d = np.hypot((X - x), (Y - y) * 1.15) / wide
        h = np.maximum(h, top * np.exp(-d * d) * (1 + .12 * np.sin(X / 170 + Y / 230)) - 14)
    return X, Y, h


def main():
    if not here.FOG:
        return
    t0 = time.time()
    area = region("boundary")
    ax0, ay0, ax1, ay1 = area.buffer(REACH).bounds
    x0, y0 = np.floor(ax0 / TILE) * TILE, np.floor(ay0 / TILE) * TILE
    nx, ny = int((ax1 - x0) / STEP) + 1, int((ay1 - y0) / STEP) + 1
    X, Y, h = ground(area, x0, y0, nx, ny)
    tiles = set(keys(area))
    inside = np.array([[(int((x + 1) // TILE), int((y + 1) // TILE)) in tiles for x in X[0, :-1]] for y in Y[:-1, 0]])
    gy, gx = np.gradient(h, STEP)
    n = np.dstack([-gx, -gy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2)[:, :, None]
    wild = np.maximum(np.hypot(gx, gy) > .3, h > 150)
    look = {k: Buf() for k in ("ground", "grass", "facade_painted", "facade_stucco", "roof")}
    solid = Buf()
    wet = np.maximum.reduce([h[:-1, :-1], h[1:, :-1], h[:-1, 1:], h[1:, 1:]]) < 0
    P = np.dstack([X, Y, h - .35]).reshape(-1, 3)
    for name, pick in (("grass", wild[:-1, :-1]), ("ground", ~wild[:-1, :-1])):
        j, i = np.nonzero(pick & ~inside & ~wet)
        a = j * nx + i
        quad = np.stack([a, a + 1, a + nx + 1, a, a + nx + 1, a + nx], 1).reshape(-1, 3)
        used, tri = np.unique(quad, return_inverse=True)
        for buf in (look[name], solid):
            buf.add(P[used], n.reshape(-1, 3)[used], P[used, :2], tri.reshape(-1, 3))

    cover = shapely.union_all([box(x * TILE, y * TILE, (x + 1) * TILE, (y + 1) * TILE) for x, y in tiles])
    ring = area.buffer(HOUSES).difference(cover)
    shapely.prepare(ring)
    geo, mh, _ = here.masses(area.buffer(HOUSES))
    keep = shapely.contains(ring, shapely.centroid(geo))
    geo, mh = shapely.make_valid(geo[keep]), mh[keep]
    # Houses that stand wall to wall become one block of about their height, so a street costs a few dozen triangles.
    rows = [p for p in shapely.get_parts(shapely.union_all(shapely.buffer(geo, .8, join_style="mitre"))) if p.area > 90]
    tree = shapely.STRtree(shapely.centroid(geo))
    count = 0
    for k, p in enumerate(rows):
        idx = tree.query(p, predicate="contains")
        if not len(idx):
            continue
        q = shapely.geometry.polygon.orient(shapely.Polygon(p.exterior).simplify(2.4))
        if q.is_empty or q.geom_type != "Polygon" or q.area < 60:
            continue
        xy = shapely.get_coordinates(q.exterior)[:-1]
        at = h[np.clip(((xy[:, 1] - y0) / STEP).astype(int), 0, ny - 1), np.clip(((xy[:, 0] - x0) / STEP).astype(int), 0, nx - 1)]
        lo, top = float(at.min()) - 4, float(at.mean()) + float(np.median(mh[idx]))
        wall, seed = look["facade_painted" if k % 3 else "facade_stucco"], k * 37 % 256
        for a, b in zip(xy, np.roll(xy, -1, 0)):
            L = float(np.hypot(*(b - a)))
            if L < .5:
                continue
            m = ((b - a)[1] / L, -(b - a)[0] / L, 0)
            wall.quad((*a, lo), (*b, lo), (*b, top), (*a, top), m, ((0, 0), (L, 0), (L, top - lo), (0, top - lo)), (L, top - lo), (seed, seed * 7 % 256, 0, 0))
        tri = shapely.get_coordinates(shapely.constrained_delaunay_triangles(q)).reshape(-1, 4, 2)[:, :3]
        e, f = tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]
        cr = e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]
        tri[cr < 0] = tri[cr < 0][:, ::-1]
        pts = tri.reshape(-1, 2)
        look["roof"].add(np.column_stack([pts, np.full(len(pts), top)]), (0, 0, 1), pts, np.arange(len(pts)).reshape(-1, 3))
        count += 1
    meshes = write_tile(BUILD / "outer.tile", dict(x=0, y=0, version=1), dict(outer=look, outer_collider={"c": solid}), 0, 0)
    print("OUTER_REPORT rows", count, "houses", int(keep.sum()), {m["name"]: m["indices"] // 3 for m in meshes}, f"{time.time() - t0:.0f}s")


if __name__ == "__main__":
    main()
