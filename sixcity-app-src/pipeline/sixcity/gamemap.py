"""The map the game reads at run time: named roads, places, passport pages, the King streetcar, the first-drive line and landing pads.

Writes Map/map.bytes in the city's Generated folder, data/neighbourhoods.geojson and data/build/map.pkl (used by the tile stage)."""
import heapq, json, math, pickle, struct
import numpy as np
import shapely
from pyproj import Transformer
from shapely import STRtree
from shapely.geometry import LineString, Point, Polygon
from .cities import current as here
from .city import Ground, elevation
from .config import BUILD, CRS, DATA, GENERATED, OX, OY, region

RANK = {"primary": 0, "primary_link": 0, "secondary": 1, "secondary_link": 1, "trunk": 0, "trunk_link": 0, "tertiary": 2, "tertiary_link": 2, "unclassified": 3, "residential": 3, "living_street": 4, "service": 5}

def turned(x, y):
    c, s = math.cos(here.TURN), math.sin(here.TURN)
    return x * c - y * s, x * s + y * c


def hoods(area):
    out, used = [], Polygon()
    for name, p in here.shapes():
        p = p.intersection(area.buffer(60)).difference(used)
        used = used.union(p)
        p = max(shapely.get_parts(p), key=lambda q: q.area).simplify(2)
        out.append((name, p))
    back = Transformer.from_crs(CRS, 4326, always_xy=True)
    feats = [dict(type="Feature", properties=dict(name=n), geometry=json.loads(shapely.to_geojson(shapely.transform(p, lambda c: np.round(np.column_stack(back.transform(c[:, 0] + OX, c[:, 1] + OY)), 6))))) for n, p in out]
    (DATA / "neighbourhoods.geojson").write_text(json.dumps(dict(type="FeatureCollection", features=feats), ensure_ascii=False))
    return out


def shortest(lines, a, b, avoid=()):
    """Shortest path between the nodes nearest a and b through a set of polylines."""
    adj = {}
    key = lambda q: (round(q[0], 1), round(q[1], 1))
    for g in lines:
        q = [key(c) for c in g.coords]
        for p, r in zip(q, q[1:]):
            d = math.dist(p, r)
            adj.setdefault(p, []).append((r, d))
            adj.setdefault(r, []).append((p, d))
    nodes = [n for n in adj if n not in avoid]
    near = lambda t: min(nodes, key=lambda n: math.dist(n, t))
    s, e = near(a), near(b)
    dist, prev, heap = {s: 0}, {}, [(0, s)]
    while heap:
        d, n = heapq.heappop(heap)
        if n == e:
            break
        if d > dist[n]:
            continue
        for m, w in adj[n]:
            if m in avoid:
                continue
            if d + w < dist.get(m, 1e18):
                dist[m], prev[m] = d + w, n
                heapq.heappush(heap, (d + w, m))
    if e not in dist:
        raise SystemExit(f"no route from {a} to {b}")
    path = [e]
    while path[-1] != s:
        path.append(prev[path[-1]])
    return path[::-1]


def curb_distance(roads, polys):
    """How far the curb is from each centre line, taken as the median of six probes."""
    tree, d = STRtree(polys), np.arange(2, 16, 0.5)
    owner, pts = [], []
    for i, g in enumerate(roads):
        for f in (0.25, 0.5, 0.75):
            p, q = (np.array(g.interpolate(min(f + e, 1), normalized=True).coords[0]) for e in (0, 0.01))
            t = (q - p) / max(np.hypot(*(q - p)), 1e-6)
            for side in (-1, 1):
                pts.append(p + np.outer(d, (-t[1] * side, t[0] * side)))
                owner.append(i)
    allp = shapely.points(np.concatenate(pts))
    on = np.zeros(len(allp), bool)
    on[tree.query(allp, predicate="intersects")[0]] = True
    off = ~on.reshape(-1, len(d))
    w = np.where(off.any(1), d[off.argmax(1)], 16.0)
    owner, out = np.array(owner), np.zeros(len(roads))
    for i, v in enumerate(np.median(w.reshape(-1, 6), axis=1)):
        out[i] = v
    return out


INSET = .75  # metres between a walking path and the nearest edge of its sidewalk


def sidewalk_area(city, area):
    """Everywhere a person may walk: the city's sidewalks without roads, buildings and water."""
    road = [p for k, p in city["road_area"] if not here.elevated(k, p)]
    off = shapely.union_all([shapely.union_all(shapely.buffer(road, 0)), shapely.union_all(shapely.buffer([b["geom"] for b in city["buildings"]], .2)), shapely.union_all(shapely.buffer(city["water"], 0))])
    return shapely.union_all(shapely.buffer(city["walk_area"], 0), grid_size=.001).intersection(area.buffer(-5)).difference(off)


def walks(ground):
    """Closed paths that keep INSET inside the sidewalk, so nobody on one can step onto a road."""
    out = []
    for p in shapely.get_parts(ground.buffer(-INSET)):
        for ring in [p.exterior, *p.interiors]:
            ring = LineString(ring.coords).simplify(.08)
            if ring.length > 40:
                out.append(ring)
    return out


def pads(blds, area):
    """Flat roofs with room for a 7 m landing circle, spread out across the map."""
    good = []
    for b in blds:
        if not b.get("rh") and b["base"] < 0.5 and 18 < b["h"] < 240 and b["geom"].area > 700 and area.contains(b["geom"].centroid):
            core = b["geom"].buffer(-9.5)
            if not core.is_empty:
                p = core.representative_point()
                good.append((b["h"], b["id"], p.x, p.y, b))
    good.sort(key=lambda g: (-g[0], g[1]))
    out = []
    for h, i, x, y, b in good:
        if len(out) < 48 and all(math.dist((x, y), o[1:3]) > 430 for o in out):
            out.append((i, x, y, h, b))
    return out


def main():
    city, area = pickle.load(open(BUILD / "city.pkl", "rb")), region("boundary")
    g = Ground(*elevation(area))
    lift = lambda xy: [(float(x), float(z), float(y)) for (x, y), z in zip(xy, g(np.array(xy)[:, 0], np.array(xy)[:, 1]))]
    H = hoods(area)
    cars = [r for r in city["roads"] if r["car"] and r["kind"] in RANK and not r["tunnel"] and r["geom"].length > 4 and (r["name"] or r["kind"] != "service")]
    w = curb_distance([r["geom"] for r in cars], shapely.buffer([p for _, p in city["road_area"]], 0))

    east, west = here.tram(city["tracks"], shortest, turnback)
    print("tram", round(LineString(east).length), round(LineString(west).length), "gap", round(LineString(east).hausdorff_distance(LineString(west)), 1))
    leg = lambda street, a, b: shortest([r["geom"] for r in cars if r["name"] == street], a, b)
    guide = here.guide(leg)
    print("guide", round(LineString(guide).length), guide[0], guide[-1])
    P = pads(city["buildings"], area)

    (GENERATED / "Map").mkdir(parents=True, exist_ok=True)
    names, index = [], {}
    def s(t):
        if t not in index:
            index[t] = len(names)
            names.append(t)
        return index[t]
    body, f = bytearray(), struct.pack
    def line(q):
        nonlocal body
        body += f("<H", len(q))
        for p in q:
            body += f("<3f", *p)
    body += f("<I", len(cars))
    for r, cw in zip(cars, w):
        xy = [c[:2] for c in r["geom"].simplify(0.4).coords]
        body += f("<iBBf", s(r["name"]), RANK[r["kind"]], min(int(r["lanes"]), 255), float(cw))
        line(lift(xy))
    polys, count = [p for _, p in H], [0] * len(H)
    body += f("<I", len(H))
    for n, p in H:
        body += f("<i", s(n))
        line([(x, 0, y) for x, y in p.exterior.coords[:-1]])
    body += f("<I", len(city["places"]))
    for p in city["places"]:
        h = next((i for i, q in enumerate(polys) if q.contains(Point(p["x"], p["y"]))), 255)
        p["hood"] = h
        if h < 255:
            count[h] += 1
        # Drivers stop beside the sign, so the sign position is what counts.
        x, y = p.get("sx", p["x"]), p.get("sy", p["y"])
        body += f("<qiiiBB3f", p["id"], s(p["name"]), s(p["kind"]), s(f"{p['number']} {p['street']}".strip()), h, p["public"], x, float(g(x, y)), y)
    line(lift(east)); line(lift(west)); line(lift(guide))
    body += f("<I", len(P))
    gb = {}
    for i, x, y, h, b in P:
        e = shapely.get_coordinates(b["geom"].exterior)
        gb[i] = (x, y, float(g(e[:, 0], e[:, 1]).min()) + b["h"])
        body += f("<3f", x, gb[i][2], y)
    body += f("<3f", *picture(city, area))
    W = walks(sidewalk_area(city, area))
    body += f("<I", len(W))
    for q in W:
        line(lift(shapely.get_coordinates(q)))
    table = b"".join(f("<H", len(n.encode())) + n.encode() for n in names)
    out = GENERATED / "Map"
    out.mkdir(parents=True, exist_ok=True)
    (out / "map.bytes").write_bytes(b"SIXM" + f("<II", 2, len(names)) + table + bytes(body))
    pickle.dump(dict(guide=guide, pads=gb), open(BUILD / "map.pkl", "wb"))
    print("MAP_REPORT roads", len(cars), "places", len(city["places"]), "pads", len(P), "KB", (out / "map.bytes").stat().st_size // 1024, "curb median", np.median(w))
    print("WALK_REPORT paths", len(W), "km", round(sum(q.length for q in W) / 1000), "points", sum(len(q.coords) for q in W))
    print("pages", {n: c for (n, _), c in zip(H, count)}, "outside", sum(p["hood"] == 255 for p in city["places"]))


def picture(city, area):
    """The mini-map and full-map image. Its size and corner are stored in map.bytes."""
    from PIL import Image, ImageDraw
    x0, y0, x1, y1 = (round(v) for v in area.buffer(150).bounds)
    (W, H), k = here.PICTURE, 2
    sx = min(W / (x1 - x0), H / (y1 - y0)) * k
    im = Image.new("RGB", (W * k, H * k), (33, 52, 58))
    d = ImageDraw.Draw(im)
    pt = lambda c: [((x - x0) * sx, H * k - (y - y0) * sx) for x, y in c]
    def fill(geoms, col, hole=None):
        for g in geoms:
            for p in shapely.get_parts(g):
                if p.geom_type == "Polygon":
                    d.polygon(pt(shapely.get_coordinates(p.exterior)), fill=col)
                    for r in p.interiors if hole else []:
                        d.polygon(pt(shapely.get_coordinates(r)), fill=hole)
    land = area.difference(shapely.union_all(shapely.buffer(city["water"], 0)))
    if here.FOG:  # what lies beyond the edge is land too, only paler and empty
        fill([here.shore(area)], (38, 48, 50), (33, 52, 58))
    fill([land], (44, 46, 45), (33, 52, 58))
    fill(city["green"], (52, 74, 50))
    fill([b["geom"] for b in city["buildings"] if b["geom"].area > 60], (62, 63, 61))
    for rank in (5, 4, 3, 2, 1, 0):
        for r in city["roads"]:
            if r["car"] and not r["tunnel"] and RANK.get(r["kind"], 0 if r["kind"].startswith("motorway") else 9) == rank:
                d.line(pt(shapely.get_coordinates(r["geom"])), fill=[(214, 200, 168), (190, 180, 154), (156, 150, 134), (124, 121, 112), (100, 98, 92), (80, 80, 77)][rank], width=round((9, 8, 6, 5, 4, 2)[rank] * sx), joint="curve")
    im.resize((W, H), Image.LANCZOS).save(GENERATED / "Map/map.png")
    return x0, y0, sx / k


def turnback(p):
    c, s = math.cos(here.TURN), math.sin(here.TURN)
    return p.x * c + p.y * s, -p.x * s + p.y * c


if __name__ == "__main__":
    main()
