"""Stage 5 and 7: cut the city into 250 m tiles and build what is unique to each: ground, streets, buildings and placements."""
import json, math, pickle, sys, time
from concurrent.futures import ProcessPoolExecutor
import numpy as np
import shapely
from shapely import STRtree
from shapely.geometry import LineString, Point, Polygon, box
from .cities import current as here
from .city import Ground, elevation, seed
from .config import BUILD, DATA, TILE, region
from . import signs
from .meshio import Buf, write_tile

CURB = 0.15
CELL = getattr(here, "CELL", 25)  # the ground is drawn in squares of this many metres
BAYS = getattr(here, "BAYS", False)
OUT = BUILD / "tiles"
FLOOR = dict(glass=3.9, slab=3.2, brick=3.7, victorian=3.3, limestone=3.8, condo=3.0, steel=3.7, white=3.9, band=3.8, granite=3.8, pier=3.7, sandstone=3.8, painted=3.3, stucco=3.1)
CARS = 5
C = None  # per-process context


class Context:
    def __init__(self):
        c = pickle.load(open(BUILD / "city.pkl", "rb"))
        self.city, self.area = c, region("boundary")
        self.g = Ground(*elevation(self.area))
        flat = [p for k, p in c["road_area"] if not k.startswith("Highway")]
        self.high = [p for k, p in c["road_area"] if here.elevated(k, p)]
        flat += [p for k, p in c["road_area"] if k.startswith("Highway") and not here.elevated(k, p)]
        self.road, self.walk = shapely.buffer(flat, 0), shapely.buffer(c["walk_area"], 0)
        self.green = shapely.buffer(c["green"], 0) if c["green"] else np.array([])
        self.water = shapely.buffer(c["water"], 0) if c["water"] else np.array([])
        # Inland ponds and fountains sit well above the lake, so each gets its own flat surface.
        self.pond = {}
        self.sea = c.get("sea", len(self.water))  # from here on the list is open water
        for i, w in enumerate(self.water[:self.sea]):
            xy = shapely.get_coordinates(shapely.boundary(w))
            z = self.g(xy[:, 0], xy[:, 1])
            if np.median(z) > 2.5 and np.ptp(z) < 4.5:
                self.pond[i] = float(np.percentile(z, 10)) - .12
        self.t = {k: STRtree(getattr(self, k)) for k in ("road", "walk", "green", "water")}
        self.bg = np.array([b["geom"] for b in c["buildings"]], dtype=object)
        self.bt, self.cent = STRtree(self.bg), shapely.get_coordinates(shapely.centroid(self.bg))
        self.rg = np.array([r["geom"] for r in c["roads"]], dtype=object)
        self.rt = STRtree(self.rg)
        self.tg = np.array([r["geom"] for r in c["tracks"]], dtype=object)
        self.tt = STRtree(self.tg)
        self.deck_all = c["full"] if "full" in c else shapely.union_all([p for p in self.high if p.area > 20000]) if self.high else Polygon()

        m = pickle.load(open(BUILD / "map.pkl", "rb"))
        self.guide, self.pads = LineString(m["guide"]), m["pads"]
        self.sign_cell = {n: i for i, n in enumerate(signs.names())}
        self.signs = {}
        for p in c["places"]:
            if not p["public"] and "sx" in p:
                self.signs.setdefault(p["building"], []).append(p)

    def near(self, key, area):
        return getattr(self, key)[self.t[key].query(area, predicate="intersects")]


def deck(ctx, x, y):
    """Height of the elevated expressway deck above ground; ramps fall away with distance from it."""
    d = shapely.distance(ctx.deck_all, shapely.points(x, y))
    return 7.6 * np.clip(1 - d / 130, 0, 1)


def flat_polys(g):
    return [p for p in shapely.get_parts(g) if p.geom_type == "Polygon" and p.area > 0.02]


def roofs(ctx, x0, y0, path):
    """Style, tint and wall angle of the building on every 2 m cell. Unity adds heights and packs it for reflections."""
    n = TILE // 2
    out = np.zeros((3, n, n), "u1")
    c = np.arange(n) * 2 + 1.0
    names = list(FLOOR)
    ids = ctx.bt.query(box(x0, y0, x0 + TILE, y0 + TILE), predicate="intersects")
    for i in sorted(ids, key=lambda i: ctx.city["buildings"][i]["h"]):
        b, p = ctx.city["buildings"][i], ctx.bg[i]
        ax, ay, bx, by = p.bounds
        xs, ys = np.nonzero((x0 + c >= ax) & (x0 + c <= bx))[0], np.nonzero((y0 + c >= ay) & (y0 + c <= by))[0]
        if not len(xs) or not len(ys):
            continue
        X, Y = np.meshgrid(xs, ys)
        hit = shapely.contains_xy(p, x0 + c[X], y0 + c[Y])
        e = np.diff(shapely.get_coordinates(p.exterior if p.geom_type == "Polygon" else p.convex_hull.exterior), axis=0)
        L = np.hypot(*e.T)
        turn = np.angle(np.sum(L * np.exp(4j * np.arctan2(e[:, 1], e[:, 0])))) / 4 % (math.pi / 2)
        out[:, Y[hit], X[hit]] = np.array([names.index(b["style"]) + 1, b["seed"] >> 8 & 255, min(int(turn / (math.pi / 2) * 256), 255)])[:, None]
    path.write_bytes(out.tobytes())


def drape(buf, g, shape, cells, lift, col=None):
    """Triangulate a flat area in 25 m cells and lay it on the ground."""
    if shape.is_empty:
        return
    shapely.prepare(shape)
    for cell in cells:
        if not shape.intersects(cell):
            continue
        for p in flat_polys(shapely.intersection(shape, cell, grid_size=0.001)):
            tri = shapely.get_coordinates(shapely.constrained_delaunay_triangles(p)).reshape(-1, 4, 2)[:, :3]
            if not len(tri):
                continue
            cr = (tri[:, 1, 0] - tri[:, 0, 0]) * (tri[:, 2, 1] - tri[:, 0, 1]) - (tri[:, 1, 1] - tri[:, 0, 1]) * (tri[:, 2, 0] - tri[:, 0, 0])
            tri[cr < 0] = tri[cr < 0][:, ::-1]
            pts, inv = np.unique(np.round(tri.reshape(-1, 2), 3), axis=0, return_inverse=True)
            z = g(pts[:, 0], pts[:, 1])
            dzx, dzy = (g(pts[:, 0] + 4, pts[:, 1]) - z) / 4, (g(pts[:, 0], pts[:, 1] + 4) - z) / 4
            n = np.column_stack([-dzx, -dzy, np.ones(len(z))])
            n /= np.linalg.norm(n, axis=1)[:, None]
            buf.add(np.column_stack([pts, z + lift]), n, pts, inv.reshape(-1, 3), c=col)


class RoadSurface:
    """Height of the finished asphalt mesh, so that paint and rails lie on its triangles and not on the smooth terrain."""

    def __init__(self, buf, g):
        self.g, self.tree = g, None
        if buf.count:
            p = np.concatenate(buf.p)
            self.t = p[np.concatenate(buf.i)]
            self.tree = STRtree(shapely.polygons(self.t[:, :, :2]))

    def __call__(self, x, y):
        x, y = np.atleast_1d(np.asarray(x, float)), np.atleast_1d(np.asarray(y, float))
        z = np.array(self.g(x, y), float)
        if self.tree is not None:
            q, k = self.tree.query(shapely.points(x, y), predicate="intersects")
            a, b, c = self.t[k, 0], self.t[k, 1], self.t[k, 2]
            d = (b[:, 1] - c[:, 1]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 1] - c[:, 1])
            d = np.where(np.abs(d) < 1e-9, 1e-9, d)
            u = ((b[:, 1] - c[:, 1]) * (x[q] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (y[q] - c[:, 1])) / d
            v = ((c[:, 1] - a[:, 1]) * (x[q] - c[:, 0]) + (a[:, 0] - c[:, 0]) * (y[q] - c[:, 1])) / d
            z[q] = u * a[:, 2] + v * b[:, 2] + (1 - u - v) * c[:, 2]
        return z


def curbs(buf, g, line, cell):
    """Vertical curb faces with a 15 cm top, where the road meets raised ground."""
    for ls in shapely.get_parts(shapely.intersection(line, cell)):
        if ls.geom_type != "LineString":
            continue
        xy = shapely.get_coordinates(shapely.segmentize(ls, 12.5))
        z = g(xy[:, 0], xy[:, 1])
        d = np.diff(xy, axis=0)
        L = np.hypot(d[:, 0], d[:, 1])
        s = np.concatenate([[0], np.cumsum(L)])
        for i in range(len(L)):
            if L[i] < 0.02:
                continue
            n = np.array([-d[i, 1], d[i, 0]]) / L[i]  # the road is on the left of its own boundary
            a, b = xy[i], xy[i + 1]
            buf.quad((*b, z[i + 1] - 0.12), (*a, z[i] - 0.12), (*a, z[i] + CURB + .004), (*b, z[i + 1] + CURB + .004), (*n, 0), ((s[i + 1], 0), (s[i], 0), (s[i], CURB), (s[i + 1], CURB)))
            o = -n * 0.16
            buf.quad((*b, z[i + 1] + CURB + .004), (*a, z[i] + CURB + .004), (*(a + o), z[i] + CURB - .01), (*(b + o), z[i + 1] + CURB - .01), (0, 0, 1), ((s[i + 1], 0), (s[i], 0), (s[i], .16), (s[i + 1], .16)))


def strip(buf, g, xy, half, lift, col=None):
    """A flat ribbon along a polyline, draped on the ground."""
    xy = np.asarray(xy, float)
    if len(xy) < 2:
        return
    d = np.gradient(xy, axis=0)
    d /= np.maximum(np.hypot(d[:, 0], d[:, 1]), 1e-6)[:, None]
    n = np.column_stack([-d[:, 1], d[:, 0]]) * half
    zl, zr = (g((xy + o)[:, 0], (xy + o)[:, 1]) + lift for o in (-n, n))
    s = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(xy, axis=0).T))])
    k = len(xy)
    p = np.vstack([np.column_stack([xy - n, zl]), np.column_stack([xy + n, zr])])
    t = [t for i in range(k - 1) for t in ((i, i + 1, k + i + 1), (i, k + i + 1, k + i))]
    buf.add(p, (0, 0, 1), np.column_stack([np.concatenate([s, s]), np.repeat([0, 1], k)]), t, c=col)


def along(ls, s0, s1, step=3.0):
    n = max(int((s1 - s0) / step), 1) + 1
    return shapely.get_coordinates(shapely.line_interpolate_point(ls, np.linspace(s0, s1, n)))


def offset(xy, o):
    d = np.gradient(np.asarray(xy, float), axis=0)
    d /= np.maximum(np.hypot(d[:, 0], d[:, 1]), 1e-6)[:, None]
    return xy + np.column_stack([-d[:, 1], d[:, 0]]) * o


def runs(ring):
    """Split a ring into facades: consecutive edges that turn less than 22 degrees share one run."""
    xy = np.asarray(ring.coords)[:-1]
    e = np.roll(xy, -1, 0) - xy
    L = np.hypot(e[:, 0], e[:, 1])
    keep = L > 0.05
    xy, e, L = xy[keep], np.roll(xy[keep], -1, 0) - xy[keep], None
    L = np.hypot(e[:, 0], e[:, 1])
    a = np.arctan2(e[:, 1], e[:, 0])
    turn = np.abs((a - np.roll(a, 1) + np.pi) % (2 * np.pi) - np.pi)
    start = np.nonzero(turn > math.radians(22))[0]
    n = len(xy)
    if len(start) == 0:
        start = np.array([0])
    out = []
    for i, s in enumerate(start):
        t = start[(i + 1) % len(start)]
        idx = [(s + k) % n for k in range((t - s) % n or n)]
        out.append((idx, xy, e, L))
    return out


def top_at(b, x, y):
    """Height of the wall top above ground at a point; only a one-way slope varies."""
    e = b["h"] - b.get("rh", 0)
    if b.get("rh") and b["roof"] == "skillion":
        if "span" not in b:
            c, a = shapely.get_coordinates(b["geom"].exterior), math.radians(b["rdir"])
            q = c @ (math.sin(a), math.cos(a))
            b["span"] = (math.sin(a), math.cos(a), float(q.min()), max(float(np.ptp(q)), .01))
        dx, dy, lo, d = b["span"]
        return e + b["rh"] * (1 - np.clip((x * dx + y * dy - lo) / d, 0, 1))
    return e + 0 * x


def sloped(b, poly, ground, bufs):
    """Skillion, pyramid, dome, hipped and gabled roofs from their mapped height."""
    xy, kind, z = shapely.get_coordinates(poly.exterior)[:-1], b["roof"], ground + b["h"] - b["rh"]
    faces = []
    if kind == "skillion":
        t = shapely.get_coordinates(shapely.constrained_delaunay_triangles(poly)).reshape(-1, 4, 2)[:, :3]
        faces = [np.column_stack([q, ground + top_at(b, q[:, 0], q[:, 1])]) for q in t]
    else:
        c = np.array(poly.centroid.coords[0])
        if kind in ("hipped", "gabled", "round", "mansard"):
            r = shapely.get_coordinates(shapely.minimum_rotated_rectangle(poly))[:4]
            if np.hypot(*(r[1] - r[0])) < np.hypot(*(r[2] - r[1])):
                r = np.roll(r, -1, 0)
            a, half = r[1] - r[0], np.hypot(*(r[2] - r[1])) / 2
            L = np.hypot(*a)
            a, c = a / L, r.mean(0)
            reach = L / 2 if kind in ("gabled", "round") else max(L / 2 - half, 0)
            inner = c + np.outer(np.clip((xy - c) @ a, -reach, reach), a)
        else:
            inner = np.broadcast_to(c, xy.shape)
        steps = [(math.cos(k * math.pi / 12), math.sin(k * math.pi / 12)) for k in range(7)] if kind in ("dome", "round") else [(1, 0), (0, 1)]
        rings = [np.column_stack([inner + (xy - inner) * s, np.full(len(xy), z + b["rh"] * u)]) for s, u in steps]
        for p, q in zip(rings, rings[1:]):
            for i in range(len(xy)):
                j = (i + 1) % len(xy)
                faces += [np.array([p[i], p[j], q[j]]), np.array([p[i], q[j], q[i]])]
    for t in faces:
        n = np.cross(t[1] - t[0], t[2] - t[0])
        L = np.linalg.norm(n)
        if L < 1e-4:
            continue
        if n[2] < 0:
            t, n = t[::-1], -n
        n = n / L
        u = np.array([-n[1], n[0], 0]) if abs(n[2]) < .999 else np.array([1., 0, 0])
        u = u / np.linalg.norm(u)
        v = np.cross(n, u)
        for buf in bufs:
            buf.add(t, n, np.column_stack([t @ u, t @ v]), [(0, 1, 2)])


def rank(b):
    """Which of two buildings draws a wall or roof they share: the taller, then the larger."""
    return b["h"], round(b["geom"].area, 1), b["id"]


def span(ctx, b):
    """Bottom and top of a building in map heights, as building() draws it."""
    if "ground" not in b:
        xy = shapely.get_coordinates(b["geom"].exterior)
        b["ground"] = float(ctx.g(xy[:, 0], xy[:, 1]).min())
    return b["ground"] + (b["base"] if b["base"] > 0.5 else -0.6), b["ground"] + b["h"] - b.get("rh", 0)


SAME = 0.06  # walls closer than this, in metres, fight for the same pixels


def shared(ctx, b, rivals, p, q, n):
    """Parts of the wall p-q that a rival also draws, as (from, to, bottom, top)."""
    d = q - p
    L = float(np.hypot(*d))
    u, out = d / L, []
    for r in rivals:
        for ring in (r["geom"].exterior, *r["geom"].interiors):
            c = shapely.get_coordinates(ring)
            s, o = (c - p) @ u, (c - p) @ n
            for k in np.nonzero(np.abs(o) < SAME + .5)[0]:
                k2 = (k + 1) % len(c)
                s0, s1, o0, o1 = s[k], s[k2], o[k], o[k2]
                if abs(s1 - s0) < .05 or abs(o1 - o0) > .02 * abs(s1 - s0) + .02:
                    continue
                # Only a wall facing the same way counts: solid ground lies on the inner side of both.
                mid = c[k] + (c[k2] - c[k]) * .5 - n * .15
                a, e = max(min(s0, s1), 0), min(max(s0, s1), L)
                if e - a < .05 or abs(o0 + (o1 - o0) * ((a + e) / 2 - s0) / (s1 - s0)) > SAME or not r["geom"].contains(Point(mid)):
                    continue
                out.append((a, e, *span(ctx, r)))
    return out


def pieces(L, z0, z1, cuts):
    """What is left of a wall L wide from z0 to z1 (its lowest top) once the cuts are taken out: (from, to, bottom, top or None for the wall's own top)."""
    cuts = [c for c in cuts if min(c[3], z1) - max(c[2], z0) > .02]
    at = sorted({0.0, L, *(c[0] for c in cuts), *(c[1] for c in cuts)})
    out = []
    for a, e in zip(at, at[1:]):
        if e - a < .01:
            continue
        low = z0
        for c in sorted((c for c in cuts if c[0] < (a + e) / 2 < c[1]), key=lambda c: c[2]):
            if c[2] - low > .02:
                out.append((a, e, low, c[2]))
            low = max(low, c[3])
        if z1 - low > .02:
            out.append((a, e, low, None))
    joined = []
    for p in out:  # neighbours that match become one wall again
        if joined and joined[-1][1] == p[0] and joined[-1][2:] == p[2:]:
            joined[-1] = (joined[-1][0], *p[1:])
        else:
            joined.append(p)
    return joined


def building(ctx, b, near, far, col, places):
    g, poly = ctx.g, shapely.geometry.polygon.orient(b["geom"])
    if poly.geom_type != "Polygon" or poly.area < 8:
        return
    st, h, fh = b["style"], b["h"], FLOOR[b["style"]]
    ext = shapely.get_coordinates(poly.exterior)
    ground = float(g(ext[:, 0], ext[:, 1]).min())
    z0 = ground + (b["base"] if b["base"] > 0.5 else -0.6)
    z1 = ground + h
    tint = b["seed"] >> 8 & 255
    house = st in ("victorian", "painted") and h < 14 and poly.area < 420 and b["base"] == 0
    # In San Francisco a small apartment house has a shop only where the map has one.
    flats = BAYS and st in ("painted", "stucco", "victorian") and h < 17 and b["base"] < .5 and poly.area < 700 and b["id"] not in ctx.signs
    plain = house or flats
    pitched = house and not b.get("rh") and len(poly.exterior.coords) < 14
    neigh = [i for i in ctx.bt.query(poly.buffer(0.8)) if ctx.city["buildings"][i]["id"] != b["id"]]
    around = [ctx.city["buildings"][i] for i in ctx.bt.query(poly.buffer(SAME), predicate="intersects")]
    rivals = [r for r in around if r is not b and r["geom"].geom_type == "Polygon" and r["geom"].area >= 8 and rank(r) > rank(b)]
    W, F, T = near[f"facade_{st}"], far[f"facade_{st}"], near["trim_" + ("stone" if st in ("limestone", "brick", "victorian", "white", "granite", "pier", "sandstone", "painted", "stucco") else "dark" if st == "steel" else "metal")]
    for ring in [poly.exterior, *poly.interiors]:
        for idx, xy, e, L in runs(ring):
            total = float(L[idx].sum())
            if total < 0.3:
                continue
            m = idx[len(idx) // 2]
            nx, ny = e[m][1] / L[m], -e[m][0] / L[m]
            mid = xy[m] + e[m] / 2
            probe = Point(mid[0] + nx * 0.5, mid[1] + ny * 0.5)
            blocked = max((float(top_at(ctx.city["buildings"][i], probe.x, probe.y)) for i in neigh if ctx.city["buildings"][i]["base"] < b["base"] + 1 and ctx.bg[i].contains(probe)), default=0)
            tops = np.array([[top_at(b, *xy[k]), top_at(b, *(xy[k] + e[k]))] for k in idx], "f8")
            mine = float(tops.max())
            if blocked >= mine - 0.5 or mine - b["base"] < 0.1:
                continue
            front = 0
            if b["base"] < 0.5 and blocked == 0 and total > 3:
                far_pt = Point(mid[0] + nx * 16, mid[1] + ny * 16)
                front = 1 if len(ctx.t["road"].query(LineString([mid, far_pt.coords[0]]), predicate="intersects")) else 0
            flags = (b["seed"] & 255, tint, 255 if front and not plain else 0, int(255 * min(blocked / mine, 1)) if blocked > 3 else 0)
            s, left = 0.0, {}
            for k, (ta, tc) in zip(idx, tops):
                a, c = xy[k], xy[k] + e[k]
                n = (e[k][1] / L[k], -e[k][0] / L[k], 0)
                q = ((*a, z0), (*c, z0), (*c, ground + tc), (*a, ground + ta))
                uv = ((s, z0 - ground), (s + L[k], z0 - ground), (s + L[k], tc), (s, ta))
                col.quad(*q, n, uv)
                left[k] = pieces(float(L[k]), z0, ground + min(ta, tc), shared(ctx, b, rivals, a, c, np.array(n[:2]))) if rivals else [(0, float(L[k]), z0, None)]
                for s0, s1, low, high in left[k]:
                    t0, t1 = (ta + (tc - ta) * v / L[k] if high is None else high - ground for v in (s0, s1))
                    p0, p1 = a + e[k] * (s0 / L[k]), a + e[k] * (s1 / L[k])
                    for buf in (W, F):
                        buf.quad((*p0, low), (*p1, low), (*p1, ground + t1), (*p0, ground + t0), n, ((s + s0, low - ground), (s + s1, low - ground), (s + s1, t1), (s + s0, t0)), (total, mine), flags)
                s += L[k]
            if len(idx) > 1 and total / len(idx) < 4 or blocked:
                continue
            k = idx[0]
            ax, ay = e[k] / L[k], np.array([nx, ny])
            if len(idx) > 1:
                continue
            # Trim goes only where this building still draws the wall behind it.
            street = [(p[0], p[1]) for p in left[k] if p[2] < ground + 1 and (p[3] is None or p[3] > ground + 4.7)]
            crown = [(p[0], p[1]) for p in left[k] if p[3] is None]
            lap = .012 * (2 if k == len(xy) - 1 and k % 2 == 0 else k % 2)  # trims meet at corners; a hair of difference keeps their faces apart
            # Street-level depth: piers, a sign band and a base course.
            for f0, f1 in street if front and not plain and h > 5 else ():
                o, LL = xy[k] + ax * f0, f1 - f0
                if LL <= 4:
                    continue
                bay = 5.2 if st in ("glass", "condo", "band", "steel") else 4.4
                nb = max(int(round(LL / bay)), 1)
                for j in range(nb + 1):
                    c = min(max(j * LL / nb - 0.24, 0), LL - 0.48)
                    T.box(o + ax * c, ax, ay, 0.48, 0.22, ground - 0.4, ground + 4.15)
                T.box(o, ax, ay, LL, 0.34 + lap, ground + 4.15 - lap, ground + 4.75 + lap, bottom=True)
            for f0, f1 in crown if st in ("limestone", "sandstone", "brick", "victorian", "painted", "stucco") and h < 60 and not pitched and np.ptp(tops) < .05 else ():
                z1, o, LL = ground + mine, xy[k] + ax * f0, f1 - f0
                if LL <= 2:
                    continue
                T.box(o - ax * 0.25, ax, ay, LL + 0.5, 0.45 + lap, z1 - 0.7 - lap, z1 + 0.12 + lap, bottom=True)
                T.box(o - ax * 0.1, ax, ay, LL + 0.2, 0.2 + lap, z1 - 1.25 - lap, z1 - 0.7, bottom=True)
            if flats and front and h > 5:
                townhouse(b, g, ground, W, near, [(xy[k] + ax * f0, f1 - f0) for f0, f1 in street], ax, ay, flags, fh, z1 - (1.3 if pitched else .7))
            o, LL = xy[k], float(L[k])
            if len(crown) != 1 or crown[0][1] - crown[0][0] < LL - .1:
                continue
            if st == "condo" and LL > 9 and h - b["base"] > 12:
                R = near["balcony_glass"]
                for f in range(2 if b["base"] < 1 else 1, int((h - b["base"]) / fh)):
                    z = ground + b["base"] + (1.5 if b["base"] < 1 else 0) + f * fh
                    if z > z1 - 2:
                        break
                    inset = LL * (0.08 if b["seed"] & 1 else 0.22)
                    T.box(o + ax * inset, ax, ay, LL - 2 * inset, 1.5, z - 0.18, z, bottom=True)
                    p, q = o + ax * inset + ay * 1.46, o + ax * (LL - inset) + ay * 1.46
                    R.quad((*p, z), (*q, z), (*q, z + 1.07), (*p, z + 1.07), (*ay, 0), ((0, 0), (LL, 0), (LL, 1.07), (0, 1.07)))
    hang = []
    for p in ctx.signs.get(b["id"], []) if b["base"] < 0.5 and h > 3.2 else []:
        q, n = np.array([p["sx"], p["sy"]]), np.array([p["nx"], p["ny"]])
        if any(np.hypot(*(q - o)) < 3.3 for o in hang):
            continue
        hang.append(q)
        sign(near["signs"], q, n, max(ground, float(g(*q)) - .3) + (4.2 if h > 5.2 and not house else 2.75), ctx.sign_cell[p["name"]])
    if b.get("rh"):
        sloped(b, poly, ground, (near["roof_copper" if b["copper"] else "roof_shingle"], far["roof"], col))
        return
    z1 = ground + h
    lids = [r["geom"] for r in rivals if not r.get("rh") and abs(span(ctx, r)[1] - z1) < SAME]
    roof(b, poly, ground, z1, near, far, col, pitched, st, b["id"] in ctx.pads, lids)
    if b["id"] in ctx.pads:
        pad(near, ctx.pads[b["id"]])


def townhouse(b, g, ground, wall, near, fronts, ax, ay, flags, fh, top):
    """For each narrow lot of a street front: a bay window with slanted sides over a garage door, and a front door beside it."""
    out, slant, wide = .85, .6, {"painted": 2.3, "stucco": 2.8, "victorian": 2.6}[b["style"]]
    trim = near["trim_stone"]
    for o, L in fronts:
        lots = max(int(round(L / 7.6)), 1)
        if L < 4.6:
            continue
        for i in range(lots):
            r = seed(b["id"], i)
            mid = L * (i + .5) / lots + (.5 if r & 1 else -.5) * min(L / lots - 4.6, 1)
            street = float(g(*(o + ax * mid + ay * .5)))
            half = wide / 2 + slant
            first = max(math.ceil((street + 2.6 - ground) / fh), 1)
            z0, z1 = ground + first * fh - .25, top
            if z1 - z0 > fh * .8 and r % 9:
                a, c = o + ax * (mid - half), o + ax * (mid + half)
                p, q = o + ax * (mid - wide / 2) + ay * out, o + ax * (mid + wide / 2) + ay * out
                side = math.hypot(slant, out)
                for u, v, s in ((a, p, side), (p, q, wide), (q, c, side)):
                    e = (v - u) / s
                    n = np.array([e[1], -e[0]])
                    n = n if n @ ay > 0 else -n
                    wall.quad((*u, z0), (*v, z0), (*v, z1), (*u, z1), (*n, 0), ((0, z0 - ground), (s, z0 - ground), (s, z1 - ground), (0, z1 - ground)), (s, b["h"]), flags)
                trim.quad((*a, z1), (*p, z1), (*q, z1), (*c, z1), (0, 0, 1))
                trim.quad((*c, z0), (*q, z0), (*p, z0), (*a, z0), (0, 0, -1))
                trim.box(p - ax * .08, ax, ay, wide + .16, .07, z0 - .02, z0 + .2, bottom=True)
                trim.box(p - ax * .1, ax, ay, wide + .2, .12, z1 - .24, z1 + .02, bottom=True)
            # Doors stand on the sidewalk, which may be metres above the lowest corner of the house.
            left = r >> 3 & 1
            g0, d0 = (mid - 1.9, mid + 1.0) if left else (mid - .5, mid - 1.9)
            if r % 5:
                trim.box(o + ax * g0, ax, ay, 2.4, .07, street - .5, street + 2.2)
            near["trim_dark"].box(o + ax * d0, ax, ay, .95, .06, street - .5, street + 2.25)
            trim.box(o + ax * (d0 - .15), ax, ay, 1.25, .3, street + 2.3, street + 2.45, bottom=True)


def sign(buf, q, n, z, cell, w=2.9, h=0.52, d=0.1, out=0.36):
    """A lettered board standing just proud of the sign band. Its sides use the board's own edge colour."""
    u0, v0, u1, v1 = signs.uv(cell)
    t = np.array([-n[1], n[0]])  # to the reader's right, facing the wall
    a, b = q + n * (out + d) - t * w / 2, q + n * (out + d) + t * w / 2
    A, B = a - n * d, b - n * d
    e = (u0 + .002, v0 + .001)
    edge = (e, e, e, e)
    buf.quad((*a, z), (*b, z), (*b, z + h), (*a, z + h), (*n, 0), ((u0, v0), (u1, v0), (u1, v1), (u0, v1)))
    buf.quad((*b, z), (*B, z), (*B, z + h), (*b, z + h), (*t, 0), edge)
    buf.quad((*A, z), (*a, z), (*a, z + h), (*A, z + h), (*-t, 0), edge)
    buf.quad((*a, z + h), (*b, z + h), (*B, z + h), (*A, z + h), (0, 0, 1), edge)
    buf.quad((*A, z), (*B, z), (*b, z), (*a, z), (0, 0, -1), edge)


def pad(near, p):
    """A painted landing circle with a cross of four corner marks."""
    x, y, z = p
    c, buf = np.array([x, y]), near["paint"]
    up, white, amber = (0, 0, 1), (236, 236, 228, 255), (242, 179, 61, 255)
    ang = np.linspace(0, 2 * np.pi, 49)
    for r0, r1, col in ((6.4, 7.0, white), (3.0, 3.3, amber)):
        for a, b in zip(ang, ang[1:]):
            q = [(*(c + r * np.array([math.cos(t), math.sin(t)])), z + .03) for r, t in ((r0, a), (r1, a), (r1, b), (r0, b))]
            buf.quad(*q, up, ((0, 0), (1, 0), (1, 1), (0, 1)), col=col)
    for sx, sy, w, h in ((-1.3, 0, .5, 3.2), (1.3, 0, .5, 3.2), (0, 0, 2.2, .5)):
        q = [(x + sx + i * w / 2, y + sy + j * h / 2, z + .03) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        buf.quad(*q, up, col=white)


def roof(b, poly, ground, z1, near, far, col, pitched, st, clear=False, lids=()):
    if pitched:
        r = shapely.minimum_rotated_rectangle(poly)
        c = shapely.get_coordinates(r)[:4]
        if np.hypot(*(c[1] - c[0])) < np.hypot(*(c[2] - c[1])):
            c = np.roll(c, -1, 0)
        rise = min(np.hypot(*(c[2] - c[1])) * 0.42, 4.5)
        a, d = (c[0] + c[3]) / 2, (c[1] + c[2]) / 2
        if shapely.geometry.Polygon(c).exterior.is_ccw is False:
            c, a, d = c[[1, 0, 3, 2]], d, a
        for buf in (near["roof_shingle"], far["roof"], col):
            for p, q, u, v in ((c[0], c[1], d, a), (c[2], c[3], a, d)):
                n = np.cross((*(q - p), 0), (*(v - p), rise))
                n = n / np.linalg.norm(n)
                L, S = np.hypot(*(q - p)), np.hypot(np.hypot(*(v - p)), rise)
                buf.quad((*p, z1), (*q, z1), (*u, z1 + rise), (*v, z1 + rise), n, ((0, 0), (L, 0), (L, S), (0, S)))
            for p, q, t in ((c[1], c[2], d), (c[3], c[0], a)):
                e = q - p
                buf.add([(*p, z1), (*q, z1), (*t, z1 + rise)], (e[1] / np.hypot(*e), -e[0] / np.hypot(*e), 0), ((0, 0), (1, 0), (.5, 1)), [(0, 1, 2)])
        return
    # Where a rival's roof lies at the same height, only the rival draws it.
    top = [p for p in shapely.get_parts(shapely.difference(poly, shapely.union_all(lids))) if p.geom_type == "Polygon" and p.area > .05] if lids else [poly]
    tri = np.concatenate([shapely.get_coordinates(shapely.constrained_delaunay_triangles(p)).reshape(-1, 4, 2)[:, :3] for p in top]) if top else ()
    if len(tri):
        cr = (tri[:, 1, 0] - tri[:, 0, 0]) * (tri[:, 2, 1] - tri[:, 0, 1]) - (tri[:, 1, 1] - tri[:, 0, 1]) * (tri[:, 2, 0] - tri[:, 0, 0])
        tri[cr < 0] = tri[cr < 0][:, ::-1]
        pts, inv = np.unique(np.round(tri.reshape(-1, 2), 3), axis=0, return_inverse=True)
        for buf, z in ((near["roof"], z1), (far["roof"], z1), (col, z1)):
            buf.add(np.column_stack([pts, np.full(len(pts), z)]), (0, 0, 1), pts, inv.reshape(-1, 3))
    # Rooftop plant: a penthouse and a few units, so roofs do not read as blank lids from the air.
    rng = np.random.default_rng(b["seed"])
    inner = poly.buffer(-4)
    if poly.area > 220 and not inner.is_empty and not clear and len(top) and sum(p.area for p in top) > .5 * poly.area:
        r = shapely.get_coordinates(shapely.minimum_rotated_rectangle(poly))[:4]
        ax = (r[1] - r[0]) / max(np.hypot(*(r[1] - r[0])), 1e-6)
        ay = np.array([-ax[1], ax[0]])
        c = np.array(inner.representative_point().coords[0])
        w, d = np.hypot(*(r[1] - r[0])) * 0.34, np.hypot(*(r[2] - r[1])) * 0.34
        if h_ok(z1 - ground) and Polygon([c - ax * w / 2 - ay * d / 2, c + ax * w / 2 - ay * d / 2, c + ax * w / 2 + ay * d / 2, c - ax * w / 2 + ay * d / 2]).within(poly):
            for buf in (near["trim_metal"], far["roof"]):
                buf.box(c - ax * w / 2 - ay * d / 2, ax, ay, w, d, z1, z1 + (4.5 if z1 - ground > 40 else 2.6))
        minx, miny, maxx, maxy = inner.bounds
        for _ in range(min(int(poly.area / 160), 9)):
            p = np.array([rng.uniform(minx, maxx), rng.uniform(miny, maxy)])
            if inner.contains(Point(p)):
                s = rng.uniform(1.2, 3.0)
                near["trim_metal"].box(p, ax, ay, s, s * rng.uniform(.6, 1.2), z1, z1 + rng.uniform(.8, 1.9))


def h_ok(h):
    return h > 9


def streets(ctx, area, core, near, place, rng, surf):
    """Lane paint, crossings, tracks, wires, and everything that stands on the sidewalk."""
    g, paint = ctx.g, near["paint"]
    road_u = shapely.union_all(ctx.near("road", area.buffer(30)))
    ridx = ctx.rt.query(area.buffer(40), predicate="intersects")
    rds = [ctx.city["roads"][i] for i in ridx if ctx.city["roads"][i]["car"] and ctx.city["roads"][i]["kind"] != "service" and not ctx.city["roads"][i]["tunnel"]
           and not ctx.city["roads"][i]["kind"].startswith(("motorway",))]
    ends = {}
    for r in rds:
        for q in (r["geom"].coords[0], r["geom"].coords[-1]):
            ends.setdefault((round(q[0], 1), round(q[1], 1)), []).append(r)
        for q in r["geom"].coords[1:-1]:
            ends.setdefault((round(q[0], 1), round(q[1], 1)), []).extend([r, r])
    junction = [k for k, v in ends.items() if len({x["name"] for x in v}) > 1 or len(v) > 2 and len({x["id"] for x in v}) > 2]
    jt = STRtree(shapely.points(junction)) if junction else None
    zebras = []
    white, yellow = (236, 236, 228, 255), (232, 178, 60, 255)

    for r in rds:
        L = r["geom"].length
        if L < 8 or not r["geom"].intersects(area):
            continue
        cut = []
        if jt is not None:
            for j in jt.query(r["geom"].buffer(1.5), predicate="intersects"):
                cut.append(r["geom"].project(Point(junction[j])))
        cut = sorted(cut)
        free = []
        prev, had = 0.0, False
        for c in cut + [None]:
            e = L if c is None else c - 13
            s = prev + (13 if had else 0)
            if e - s > 6:
                free.append((s, e))
            if c is not None:
                prev, had = c, True
        lanes, two = max(r["lanes"], 1), not r["oneway"]
        for s, e in free:
            xy = along(r["geom"], s, e)
            keep = [i for i in range(len(xy) - 1) if core(Point((xy[i] + xy[i + 1]) / 2))]
            if two and lanes >= 2:
                for o in ((-0.14, 0.14) if lanes >= 3 or r["kind"] in ("primary", "secondary") else (0,)):
                    ln = offset(xy, o)
                    for i in keep:
                        strip(paint, surf, ln[i:i + 2], 0.06, 0.012, yellow)
            for k in range(1, lanes):
                o = (k - lanes / 2) * 3.3
                if two and abs(o) < 0.5:
                    continue
                for d0 in np.arange(s + 1, e - 3, 9):
                    p = shapely.get_coordinates(shapely.line_interpolate_point(r["geom"], [d0, d0 + 3]))
                    if core(Point(p.mean(0))):
                        strip(paint, surf, offset(p, o), 0.05, 0.012, white)
        # Zebra crossings and stop bars at named junctions. Divided roads meet several times, so close ones count once.
        for c in cut:
            for sign in (-1, 1):
                d = c + sign * 9.5
                if 0 < d < L and lanes >= 2 and r["name"]:
                    p, q = shapely.get_coordinates(shapely.line_interpolate_point(r["geom"], [d, min(d + 1, L)]))
                    if not core(Point(p)):
                        continue
                    if any(np.hypot(*(p - z)) < 8 for z in zebras) or any(np.hypot(p[0] - z[0], p[1] - z[1]) < 7.5 for z in junction):
                        continue
                    zebras.append(p)
                    t = (q - p) / max(np.hypot(*(q - p)), 1e-6)
                    n = np.array([-t[1], t[0]])
                    w = min(lanes * 3.3 / 2 + 1.5, 9)
                    for o in np.arange(-w, w, 1.2):
                        a = p + n * (o + .3)
                        if road_u.contains(Point(a)):
                            strip(paint, surf, [a - t * 1.5, a + t * 1.5], 0.3, 0.012, white)
                    bar = p + t * sign * 2.6
                    for o in (np.arange(-w + .4, w - .4, 1.0)):
                        a = bar + n * o
                        if road_u.contains(Point(a)):
                            strip(paint, surf, [a, a + n], 0.2, 0.012, white)
        if r["kind"] in ("primary", "secondary", "tertiary", "residential", "unclassified") and L > 40:
            furniture(ctx, r, free, core, road_u, place, rng, lanes)

    for j in junction:
        p = Point(j)
        if core(p) and any(x["kind"] in ("primary", "secondary", "tertiary") for x in ends[j]):
            dirs = []
            for x in ends[j]:
                s = x["geom"].project(p)
                q = x["geom"].interpolate(min(s + 8, x["geom"].length)) if s < x["geom"].length / 2 else x["geom"].interpolate(max(s - 8, 0))
                dirs.append(math.atan2(q.y - p.y, q.x - p.x))
            a0 = dirs[0]
            for k in range(4):
                a = a0 + math.pi / 4 + k * math.pi / 2
                for d in np.arange(6, 22, .8):
                    q = Point(j[0] + math.cos(a) * d, j[1] + math.sin(a) * d)
                    if not road_u.contains(q):
                        q = Point(j[0] + math.cos(a) * (d + .9), j[1] + math.sin(a) * (d + .9))
                        put(place, g, "signal", q.x, q.y, a0 + k * math.pi / 2 + math.pi)
                        break

    for i in ctx.tt.query(area, predicate="intersects"):
        tr = ctx.city["tracks"][i]["geom"]
        for ls in shapely.get_parts(shapely.intersection(tr, area)):
            if ls.geom_type != "LineString" or ls.length < 0.5:
                continue
            xy = shapely.get_coordinates(shapely.segmentize(ls, 4))
            strip(near["trackbed"], surf, xy, 1.28, 0.006)
            for o in (-0.7475, 0.7475):
                strip(near["rail"], surf, offset(xy, o), 0.036, 0.012)
                strip(near["rail_gap"], surf, offset(xy, o - math.copysign(.075, o)), 0.03, 0.013)
            if not here.OVERHEAD_WIRE:  # cable cars are pulled from below the street
                continue
            z = g(xy[:, 0], xy[:, 1]) + 5.6
            for k in range(len(xy) - 1):
                a, c = (*xy[k], z[k]), (*xy[k + 1], z[k + 1])
                for dz, dn in ((.018, 0), (0, .018)):
                    t = xy[k + 1] - xy[k]
                    n = np.array([-t[1], t[0]]) / max(np.hypot(*t), 1e-6) * dn
                    near["wire"].quad((a[0] - n[0], a[1] - n[1], a[2] - dz), (c[0] - n[0], c[1] - n[1], c[2] - dz), (c[0] + n[0], c[1] + n[1], c[2] + dz), (a[0] + n[0], a[1] + n[1], a[2] + dz), (0, 0, 1))


def put(place, g, kind, x, y, yaw, scale=1.0, lift=None):
    """Yaw is the compass-free map angle in radians; Unity needs degrees clockwise from north."""
    if C.guide.distance(Point(x, y)) < 4.2:
        return  # the first drive is always clear
    z = float(g(x, y)) + (CURB if lift is None else lift)
    place.setdefault(kind, []).append([round(x, 2), round(z, 2), round(y, 2), round((90 - math.degrees(yaw)) % 360, 1), round(scale, 2)])
    if kind.startswith("car") and hasattr(here, "HILLS"):
        c, s = math.cos(yaw), math.sin(yaw)
        rise = lambda dx, dy, r: math.degrees(math.atan2(float(g(x + dx * r, y + dy * r)) - float(g(x - dx * r, y - dy * r)), 2 * r))
        place.setdefault("tilt " + kind, []).extend([round(-rise(c, s, 1.4), 1), round(rise(s, -c, .8), 1)])  # as Unity turns: nose down, right side up


def furniture(ctx, r, free, core, road_u, place, rng, lanes):
    g = ctx.g
    for s, e in free:
        for side in (-1, 1):
            k = 0
            for d in np.arange(s + 3, e - 3, 7.0):
                p, q = shapely.get_coordinates(shapely.line_interpolate_point(r["geom"], [d, d + .5]))
                if not core(Point(p)):
                    k += 1
                    continue
                t = (q - p) / .5
                n = np.array([-t[1], t[0]]) * side
                w = next((o for o in np.arange(2, 16, .5) if not road_u.contains(Point(p + n * o))), None)
                k += 1
                if w is None:
                    continue
                yaw = math.atan2(t[1], t[0])
                edge = p + n * (w + 0.7)
                if len(ctx.bt.query(Point(edge), predicate="intersects")):
                    continue
                out = math.atan2(-n[1], -n[0])
                if k % 5 == 0:
                    put(place, g, "lamp", *edge, out)
                elif rng.random() < .10:
                    put(place, g, ("bin", "bench", "planter", "hydrant", "bin")[int(rng.integers(5))], *edge, out)
                # Parked cars leave the driving lanes clear.
                if r["kind"] in ("residential", "tertiary", "unclassified", "secondary") and w > lanes * 1.55 + 1.6 and rng.random() < .5:
                    c = p + n * (w - 1.25)
                    put(place, g, f"car{int(rng.integers(CARS))}", *c, yaw + (0 if side < 0 else math.pi), lift=0.0)


def faces(g):
    """Only the surfaces: a cut along an edge can leave stray lines and points, which the next cut would refuse."""
    return shapely.union_all([p for p in shapely.get_parts(g) if p.geom_type == "Polygon"]) if g.geom_type == "GeometryCollection" else g


def build(key):
    ctx, (tx, ty) = C, key
    x0, y0 = tx * TILE, ty * TILE
    area = box(x0, y0, x0 + TILE, y0 + TILE)
    shapely.prepare(area)
    rng = np.random.default_rng(seed("tile", tx, ty))
    core = lambda p: x0 <= p.x < x0 + TILE and y0 <= p.y < y0 + TILE
    cells = [box(x0 + i, y0 + j, x0 + i + CELL, y0 + j + CELL) for i in np.arange(0, TILE, CELL) for j in np.arange(0, TILE, CELL)]
    mats = lambda *k: {m: Buf() for m in k}
    near = mats("asphalt", "sidewalk", "ground", "grass", "curb", "paint", "rail", "rail_gap", "trackbed", "wire", "deck", *[f"facade_{s}" for s in FLOOR],
                "trim_stone", "trim_metal", "trim_dark", "balcony_glass", "pond", "roof", "roof_shingle", "roof_copper", "signs", "guide")
    far = mats("asphalt", "ground", "grass", "pond", "deck", "roof", *[f"facade_{s}" for s in FLOOR])
    col_g, col_b, place = Buf(), Buf(), {}
    g = ctx.g

    u = lambda key: shapely.union_all(ctx.near(key, area), grid_size=0.001)
    road = faces(shapely.intersection(u("road"), area, grid_size=0.001))
    water = faces(shapely.intersection(u("water"), area, grid_size=0.001))
    walk = faces(shapely.difference(faces(shapely.intersection(u("walk"), area, grid_size=0.001)), road, grid_size=0.001))
    green = faces(shapely.difference(faces(shapely.intersection(u("green"), area, grid_size=0.001)), shapely.union_all([road, walk, water]), grid_size=0.001))
    rest = shapely.difference(area, shapely.union_all([road, walk, green, water], grid_size=0.001), grid_size=0.001)
    for name, shape, lift in (("asphalt", road, 0), ("sidewalk", walk, CURB), ("grass", green, CURB), ("ground", rest, CURB)):
        drape(near[name], g, shape, cells, lift)
        drape(col_g, g, shape, cells, lift)
    wide = CELL * 5
    coarse = [box(x0 + i, y0 + j, x0 + i + wide, y0 + j + wide) for i in np.arange(0, TILE, wide) for j in np.arange(0, TILE, wide)]
    for name, shape, lift in (("asphalt", road, -.05), ("grass", green, 0), ("ground", shapely.union_all([walk, rest]), -.02)):
        drape(far[name], g, shapely.make_valid(shape.simplify(1.2)).buffer(0), coarse, lift)
    for i in ctx.t["water"].query(area, predicate="intersects"):
        if i in ctx.pond:
            s, level = shapely.intersection(ctx.water[i].buffer(.7), area, grid_size=0.001), ctx.pond[i]  # tucked under the bank
            flat = lambda x, y, z=level: np.full(np.shape(x), z, "f8")
            drape(near["pond"], flat, s, cells, 0)
            drape(far["pond"], flat, s, coarse, 0)
            drape(col_g, flat, s, cells, -.25)
            for ls in shapely.get_parts(shapely.intersection(shapely.boundary(ctx.water[i]), area)):  # the bank
                xy = shapely.get_coordinates(shapely.segmentize(ls, 8))
                top = g(xy[:, 0], xy[:, 1]) + CURB if len(xy) > 1 else []
                for k in range(len(xy) - 1):
                    e = xy[k + 1] - xy[k]
                    L = float(np.hypot(*e))
                    if L < .02:
                        continue
                    q = [(*xy[k], level - .3), (*xy[k + 1], level - .3), (*xy[k + 1], top[k + 1]), (*xy[k], top[k])]
                    for sgn in (1, -1):
                        near["curb"].quad(*(q if sgn > 0 else q[::-1]), (sgn * e[1] / L, -sgn * e[0] / L, 0), ((0, 0), (L, 0), (L, .4), (0, .4)))
    if here.SEAWALL:  # the edge of the land, down to the water
        near_sea = [ctx.water[i] for i in ctx.t["water"].query(area.buffer(1), predicate="intersects") if i >= ctx.sea]
        for ls in shapely.get_parts(shapely.intersection(shapely.boundary(shapely.union_all(near_sea, grid_size=.001)), area)):
            xy = shapely.get_coordinates(shapely.segmentize(ls, 12))
            mid = (xy[:-1] + xy[1:]) / 2
            if ls.geom_type != "LineString" or len(xy) < 2:
                continue
            top = g(xy[:, 0], xy[:, 1]) + CURB
            for k in range(len(xy) - 1):
                e = xy[k + 1] - xy[k]
                L = float(np.hypot(*e))
                # Lines on the rim of the cells that were looked up are not a shore.
                if L < .02 or min(abs(mid[k] - (x0, y0)).min(), abs(mid[k] - (x0 + TILE, y0 + TILE)).min()) < .003:
                    continue
                q = [(*xy[k + 1], -1.2), (*xy[k], -1.2), (*xy[k], top[k]), (*xy[k + 1], top[k + 1])]
                for buf in (near["curb"], far["deck"], col_g):
                    for sgn in (1, -1):
                        buf.quad(*(q if sgn > 0 else q[::-1]), (-sgn * e[1] / L, sgn * e[0] / L, 0), ((L, 0), (0, 0), (0, 3), (L, 3)))
    roofs(ctx, x0, y0, OUT / f"{tx}_{ty}.roofs")
    full = u("road")
    lines = [shapely.LineString(r.coords) for p in flat_polys(full) for r in [shapely.geometry.polygon.orient(p).exterior, *shapely.geometry.polygon.orient(p).interiors]]
    for ls in lines:
        if ls.intersects(area):
            curbs(near["curb"], g, ls, area)

    for p in ctx.high:
        if not p.intersects(area):
            continue
        s = shapely.intersection(p, area)
        lifted = lambda x, y: g(x, y) + deck(ctx, x, y)
        for m in (near, far):
            drape(m["deck"], lifted, s, cells if m is near else coarse, 0.1)
        drape(col_g, lifted, s, cells, 0.1)
        # Walls stand on the outer edge only. Where two pieces of deck meet, the road goes on.
        beside = [q for q in ctx.high if q is not p and q.distance(p) < .3]
        whole = p.buffer(.05, join_style="mitre").buffer(-.05, join_style="mitre")  # closes slits, which would get a wall on each side
        outer = shapely.union_all([q.exterior for q in shapely.get_parts(whole)])
        outer = shapely.difference(outer, shapely.union_all(beside).buffer(.3)) if beside else outer
        for ls in shapely.get_parts(shapely.intersection(outer, area)):
            if ls.geom_type != "LineString":
                continue
            xy = shapely.get_coordinates(shapely.segmentize(ls, 12))
            z = lifted(xy[:, 0], xy[:, 1])
            for i in range(len(xy) - 1):
                e = xy[i + 1] - xy[i]
                L = np.hypot(*e)
                if L < .1:
                    continue
                n = (e[1] / L, -e[0] / L, 0)
                for m in (near, far):
                    for sgn in (1, -1):
                        q = [(*xy[i], z[i] - 1.1), (*xy[i + 1], z[i + 1] - 1.1), (*xy[i + 1], z[i + 1] + 1.0), (*xy[i], z[i] + 1.0)]
                        m["deck"].quad(*(q if sgn > 0 else q[::-1]), tuple(sgn * c for c in n), ((0, 0), (L, 0), (L, 2.1), (0, 2.1)))

    bidx = np.nonzero((ctx.cent[:, 0] >= x0) & (ctx.cent[:, 0] < x0 + TILE) & (ctx.cent[:, 1] >= y0) & (ctx.cent[:, 1] < y0 + TILE))[0]
    src = {}
    for i in bidx:
        b = ctx.city["buildings"][i]
        src[b["src"]] = src.get(b["src"], 0) + 1
        building(ctx, b, near, far, col_b, place)
    surf = RoadSurface(near["asphalt"], g)
    streets(ctx, area, core, near, place, rng, surf)
    if ctx.guide.intersects(area):
        xy = offset(along(ctx.guide, 0, ctx.guide.length, 2.0), -1.7)
        for i in range(len(xy) - 1):
            if core(Point((xy[i] + xy[i + 1]) / 2)):
                strip(near["guide"], surf, xy[i:i + 2], 0.16, 0.022)

    tr = ctx.city["trees"]
    sel = tr[(tr[:, 0] >= x0) & (tr[:, 0] < x0 + TILE) & (tr[:, 1] >= y0) & (tr[:, 1] < y0 + TILE)]
    sel = sel[(sel[:, 2] > 2.5) & (sel[:, 2] < 32)]
    if len(sel):
        pts = shapely.points(sel[:, :2])
        bad = np.zeros(len(sel), bool)
        bad[ctx.bt.query(pts, predicate="intersects")[0]] = True
        shapely.prepare(road)
        bad |= shapely.contains(road.buffer(-0.4) if not road.is_empty else road, pts) | shapely.contains(water, pts)
        last = []
        for (x, y, h), b in zip(sel, bad):
            if b or any((x - a) ** 2 + (y - c) ** 2 < 9 for a, c in last[-60:]):
                continue
            last.append((x, y))
            s = seed(round(float(x)), round(float(y)))
            put(place, g, here.tree(ctx, float(x), float(y), s) if hasattr(here, "tree") else f"tree{s % 5}", float(x), float(y), rng.uniform(0, 6.28), float(h))
    if hasattr(here, "extras"):
        here.extras(ctx, area, place)
    bk = ctx.city["bikes"]
    for x, y in bk[(bk[:, 0] >= x0) & (bk[:, 0] < x0 + TILE) & (bk[:, 1] >= y0) & (bk[:, 1] < y0 + TILE)]:
        put(place, g, "bikering", float(x), float(y), 0)
    pl = [p for p in ctx.city["places"] if x0 <= p["x"] < x0 + TILE and y0 <= p["y"] < y0 + TILE]
    for p in pl:
        p["z"] = round(float(g(p["x"], p["y"])), 2)
    name = f"{tx}_{ty}"
    meshes = write_tile(OUT / f"{name}.tile", dict(x=tx, y=ty, version=1), dict(near=near, far=far, ground_collider={"c": col_g}, building_collider={"c": col_b}), x0, y0)
    info = dict(version=1, x=tx, y=ty, buildings=int(len(bidx)), heights=src, water=round(water.area / area.area, 3), triangles={m["name"]: m["indices"] // 3 for m in meshes},
                props=[dict(kind=k, items=v, **(dict(tilt=place["tilt " + k]) if "tilt " + k in place else {})) for k, v in sorted(place.items()) if not k.startswith("tilt ")],
                places=[{k: (round(v, 2) if isinstance(v, float) else v) for k, v in p.items()} for p in pl])
    (DATA / "tiles" / f"{name}.json").write_text(json.dumps(info, separators=(",", ":")))
    return name, info["triangles"], len(bidx), (OUT / f"{name}.tile").stat().st_size


def init():
    global C
    C = Context()


def keys(area):
    x0, y0, x1, y1 = (int(math.floor(v / TILE)) for v in area.bounds)
    return [(x, y) for x in range(x0, x1 + 1) for y in range(y0, y1 + 1) if area.intersects(box(x * TILE, y * TILE, (x + 1) * TILE, (y + 1) * TILE))]


def main():
    t0 = time.time()
    OUT.mkdir(parents=True, exist_ok=True)
    (DATA / "tiles").mkdir(parents=True, exist_ok=True)
    arg = sys.argv[1] if len(sys.argv) > 1 else "slice"
    todo = [tuple(map(int, a.split("_"))) for a in arg.split(",")] if "_" in arg else keys(region(arg))
    if len(todo) == 1:
        init()
        res = [build(todo[0])]
    else:
        with ProcessPoolExecutor(min(12, len(todo)), initializer=init) as ex:
            res = list(ex.map(build, todo, chunksize=1))
    tri = [r[1].get("near", 0) for r in res]
    print(f"TILE_REPORT tiles={len(res)} buildings={sum(r[2] for r in res)} near_tris_max={max(tri)} mean={sum(tri) // len(tri)} MB={sum(r[3] for r in res) / 1e6:.0f} {time.time() - t0:.0f}s")


if __name__ == "__main__":
    main()
