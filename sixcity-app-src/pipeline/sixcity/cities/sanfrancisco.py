"""San Francisco: open data from data.sf.gov, the bay on three sides, steep hills and a cable car.

The city publishes curb lines but no road or sidewalk areas, so both are made here: a road is what lies between the curbs
on either side of a street's centre line, and a sidewalk is the strip of block beside it."""
import hashlib, heapq, inspect, math, pickle
import numpy as np
import pyogrio, shapely
from shapely import STRtree
from shapely.geometry import LineString, Point, Polygon, box
from ..config import BUILD, RAW, local
from ..layers import celled, city_layer, polygons

LANDMARKS = {"Coit Tower", "Ferry Building", "Palace of Fine Arts", "Cable Car Museum", "Golden Gate Bridge", "Fort Point National Historic Site", "Fort Point", "Lombard Street",
             "San Francisco City Hall", "San Francisco Maritime Museum", "San Francisco Museum of Modern Art", "Asian Art Museum", "Exploratorium", "USS Pampanito",
             "Dragon's Gate", "Sea Lions", "Aquatic Park", "Alta Plaza", "Union Square"}
SPONSORED = {r"oracle park|at&?t park": "Ballpark", r"chase center": "Arena", r"aquarium": "Aquarium", r"pg&?e": "Plaza", r"parklab": "Garden", r"urban alchemy|oasis at": "Garden", r"ucsf": "Park",
             r"oracle|chase|salesforce|transamerica|wells fargo|bank|visa|uber|levi|ghirardelli|golden gate theat|orpheum|curran|warfield|madame|ripley|wax": None}
LIBRARY = "San Francisco Public Library"
OVERHEAD_WIRE = False
LANDMARK_PARTS = {}
SEAWALL = True
HILLS = True  # parked cars lean with the street
CELL = 12.5  # steep streets need a finer ground than flat ones
BAYS = True  # bay windows and garage doors on the houses
FOG = True  # a bank of sea fog hides everything beyond the edge
TURN = math.radians(9)  # the streets north of Market Street
PICTURE = (4096, 2816)

FOOT = 0.3048
WATER = .25  # metres; the height of the bay in the game
DATUM = 2.6  # the city measures from a level this far above the bay
NOMINAL = {"motorway": 7.5, "trunk": 7.5, "primary": 7.5, "secondary": 7, "tertiary": 6, "residential": 5, "unclassified": 5, "living_street": 3.5, "service": 2.6}
REACH = 17

# Passport pages, as longitude and latitude. Earlier ones win where they overlap.
_VN = (-122.4256, 37.8041), (-122.4237, 37.7962), (-122.4192, 37.7751)  # Van Ness Avenue at Bay, Broadway and Market
_BAY_E, _FERRY = (-122.4045, 37.8067), (-122.3937, 37.7955)
HOODS = [
    ("Fisherman’s Wharf", [_VN[0], _BAY_E, (-122.4045, 37.8200), (-122.4256, 37.8200)]),
    ("Golden Gate and Crissy Field", [(-122.4480, 37.7900), (-122.4480, 37.8300), (-122.5000, 37.8300), (-122.5000, 37.7900)]),
    ("Marina", [_VN[1], _VN[0], (-122.4256, 37.8300), (-122.4480, 37.8300), (-122.4480, 37.7900), (-122.4225, 37.7900)]),
    ("Chinatown", [(-122.4082, 37.7907), (-122.4102, 37.7977), (-122.4063, 37.7982), (-122.4042, 37.7911)]),
    ("North Beach and Telegraph Hill", [(-122.4143, 37.7972), (-122.4195, 37.8050), _BAY_E, (-122.3950, 37.8067), (-122.3950, 37.7994)]),
    ("Russian Hill", [_VN[0], _VN[1], (-122.4143, 37.7972), (-122.4195, 37.8050)]),
    ("Nob Hill", [_VN[1], (-122.4102, 37.7977), (-122.4080, 37.7895), (-122.4224, 37.7877)]),
    ("Financial District", [(-122.4063, 37.7982), (-122.3850, 37.8010), _FERRY, (-122.4035, 37.7877), (-122.4042, 37.7911)]),
    ("Union Square", [(-122.4117, 37.7892), (-122.4042, 37.7911), (-122.4035, 37.7877), (-122.4100, 37.7825)]),
    ("Civic Center", [(-122.4224, 37.7877), (-122.4117, 37.7892), (-122.4100, 37.7825), (-122.4192, 37.7751), (-122.4245, 37.7710), (-122.4300, 37.7710), (-122.4300, 37.7877)]),
    ("South Beach", [_FERRY, (-122.4000, 37.7905), (-122.3900, 37.7825), (-122.3935, 37.7770), (-122.3800, 37.7770), (-122.3800, 37.7955)]),
    ("South of Market", [(-122.4000, 37.7905), (-122.4192, 37.7751), (-122.4150, 37.7700), (-122.4050, 37.7695), (-122.3935, 37.7770), (-122.3900, 37.7825)]),
    ("Mission Bay", [(-122.4020, 37.7720), (-122.3935, 37.7770), (-122.3700, 37.7770), (-122.3700, 37.7500), (-122.3935, 37.7500), (-122.3950, 37.7665)]),
    ("Potrero Hill", [(-122.4050, 37.7720), (-122.3935, 37.7720), (-122.3935, 37.7500), (-122.4065, 37.7500)]),
    ("Mission District", [(-122.4350, 37.7751), (-122.4040, 37.7751), (-122.4040, 37.7500), (-122.4350, 37.7500)]),
]


def shapes():
    return [(n, Polygon([local(*q) for q in p])) for n, p in HOODS]


def ground_points(area):
    """The city's five-foot contours, thinned to a point every few metres."""
    c = city_layer(RAW / "sf-elevation-contours.geojson", area, columns=["elevation"])
    g = shapely.segmentize(shapely.simplify(shapely.force_2d(c.geometry.values), 0.6), 12)
    xy, i = shapely.get_coordinates(g, return_index=True)
    return np.column_stack([xy, np.maximum(c.elevation.astype(float).values[i], 0) * FOOT + DATUM])


def masses(area):
    c = city_layer(RAW / "sf-building-footprints.geojson", area, columns=["hgt_median_m", "sf16_bldgid"])
    h = np.nan_to_num(c.hgt_median_m.astype(float).values)
    c, h = c[h > 2], h[h > 2]
    return shapely.force_2d(c.geometry.values), h, c.sf16_bldgid.values


def core(x, y):
    """Downtown: from Union Square to the Embarcadero, and Rincon Hill."""
    return 350 < x < 2300 and -3000 < y < -1150


def style(b):
    """Wooden houses painted in light colours and stucco flats, where Toronto has brick. None leaves the choice to the shared rules."""
    h, r, x, y = b["h"], b["seed"] % 100, *b["geom"].centroid.coords[0]
    if b["material"] or core(x, y) and h > 14 or h > 24:
        return None
    if b["use"] in ("warehouse", "industrial") or x > 700 and y < -2300:
        return "brick" if r < 50 else "stucco"
    return "painted" if h < 13 and r < 62 else "stucco" if r < 90 else "limestone"


def elevated(kind, p):
    """Every freeway here that is not on the ground stands on columns."""
    return kind == "Highway deck"


def decks(osm, area):
    """Freeway viaducts with their ramps, and the part of them that is at full height: they come down over 130 m to every place where the road goes on along the ground."""
    main, ramps, ends, ground = [], [], [], set()
    for _, t, g in osm["ways"]:
        k = t.get("highway", "")
        if g.geom_type == "LineString" and t.get("bridge", "no") == "no" and k and k not in ("footway", "path", "steps", "cycleway", "pedestrian"):
            ground |= {(round(x, 1), round(y, 1)) for x, y, *_ in g.coords}
        if "Golden Gate Bridge" in t.get("name", "") or "Bay Bridge" in t.get("name", ""):
            continue  # modelled in Blender
        if t.get("bridge", "no") == "no" or not k.startswith(("motorway", "trunk")) or g.geom_type != "LineString" or not g.intersects(area):
            continue
        if "_link" not in k:
            ends += [(round(q[0], 1), round(q[1], 1)) for q in (g.coords[0], g.coords[-1])]
        lanes = int(t["lanes"]) if t.get("lanes", "").isdigit() else 1 if "_link" in k else 4
        (ramps if "_link" in k else main).append(g.buffer(lanes * 1.8 + 1.6, cap_style="flat", join_style="mitre", mitre_limit=2))
    main = shapely.union_all(main).buffer(2).buffer(-2)
    ramps = shapely.difference(shapely.union_all(ramps), main)
    full = shapely.difference(main, shapely.union_all([Point(e).buffer(130) for e in set(ends) & ground]))
    near = area.buffer(250)
    return [("Highway deck", p) for p in polygons(main.intersection(near)) + polygons(ramps.intersection(near))], full.intersection(near)


def shore(area):
    """Land and piers, without the finger docks of the marinas, which are too thin to stand on."""
    s = city_layer(RAW / "sf-shoreline.geojson", area)
    land = shapely.union_all(shapely.make_valid(shapely.force_2d(s.geometry.values)))
    land = land.intersection(box(*area.buffer(1600).bounds))
    return land.buffer(-2.2, join_style="mitre").buffer(2.2, join_style="mitre").intersection(land).simplify(.3)


def bay(area):
    return [p for p in polygons(shapely.difference(box(*area.buffer(1500).bounds), shore(area))) if p.area > 60]


def closed(lines):
    """Join loose curb ends that belong together, such as the two sides of an alley that stops, so that every block is a closed shape."""
    ends = np.array([c for g in lines if not g.is_closed for c in (g.coords[0], g.coords[-1])])
    if not len(ends):
        return []
    a, b = STRtree(shapely.points(ends)).query(shapely.points(ends), predicate="dwithin", distance=13)
    keep = a < b
    a, b = a[keep], b[keep]
    d, used, out = np.hypot(*(ends[a] - ends[b]).T), set(), []
    for k in np.argsort(d, kind="stable"):
        if a[k] in used or b[k] in used or a[k] // 2 == b[k] // 2 and d[k] > 9:
            continue
        used.update((a[k], b[k]))
        if d[k] > 0:
            out.append(LineString([ends[a[k]], ends[b[k]]]))
    return out


def streets(osm, area, lines, blocks):
    """Asphalt between the curbs: a strip along each centre line, as wide as the curbs allow on each side."""
    tree, strips = STRtree(lines), []
    for _, t, g in osm["ways"]:
        k = t.get("highway", "").replace("_link", "")
        if k not in NOMINAL or g.geom_type != "LineString" or t.get("tunnel", "no") != "no" or t.get("bridge", "no") != "no" and k in ("motorway", "trunk") \
                or t.get("service") in ("parking_aisle", "driveway", "drive-through", "emergency_access") or t.get("indoor") == "yes" or g.length < 4 or not g.intersects(area):
            continue
        lanes = t.get("lanes", "")
        half = max(NOMINAL[k], int(lanes) * 1.75 + .6 if lanes.isdigit() else 0)
        n = max(int(g.length / 5), 1) + 1
        p = shapely.get_coordinates(shapely.line_interpolate_point(g, np.linspace(0, g.length, n)))
        d = np.gradient(p, axis=0)
        d /= np.maximum(np.hypot(*d.T), 1e-6)[:, None]
        side = np.column_stack([-d[:, 1], d[:, 0]])
        edge = []
        for s in (1, -1):
            rays = shapely.linestrings(np.stack([p + side * s * .4, p + side * s * REACH], 1))
            w = np.full(n, np.nan)
            q, j = tree.query(rays, predicate="intersects")
            if len(q):
                hit = shapely.distance(shapely.points(p[q]), shapely.intersection(rays[q], np.asarray(lines, dtype=object)[j]))
                np.fmin.at(w, q, hit)
            if np.isnan(w).all():
                w[:] = half
            else:  # junctions have no curb beside them: carry on from the nearest place that has
                ok = np.nonzero(~np.isnan(w))[0]
                w = np.where(np.isnan(w), np.minimum(w[ok[np.abs(np.arange(n)[:, None] - ok).argmin(1)]], half + 4), w)
                pad = np.pad(w, 2, mode="edge")
                w = np.minimum(w, np.median(np.lib.stride_tricks.sliding_window_view(pad, 5), axis=1) + 1.5)
            edge.append(p + side * s * w[:, None])
        strips += [Polygon(q) for q in np.stack([edge[0][:-1], edge[0][1:], edge[1][1:], edge[1][:-1]], 1)]
        strips.append(LineString(p).buffer(min(half, 3), cap_style="flat"))
    road = shapely.union_all(shapely.buffer(strips, .05), grid_size=.01)
    road = road.buffer(4.5, join_style="mitre", mitre_limit=2).buffer(-4.5, join_style="mitre", mitre_limit=2)  # fills the rounded corners
    return shapely.difference(road, blocks, grid_size=.01).buffer(-.25, join_style="mitre").buffer(.25, join_style="mitre")


def layers(osm, area, blds, water):
    v = kept_paving(osm, area, blds, water)
    high, full = decks(osm, area)
    v = crooked(osm, v)
    return dict(v, road_area=v["road_area"] + high, full=full)


def crooked(osm, v):
    """The block of Lombard Street with eight bends: a narrow road that winds down between planted beds. The survey only has the outer curbs."""
    hyde, leavenworth = (-351.5, -694.0), (-207.5, -669.0)
    block = LineString([hyde, leavenworth])
    inside = shapely.intersection(block.buffer(15, cap_style="flat"), box(hyde[0] + 13, -760, leavenworth[0] - 11, -600))
    near = [(t, g) for _, t, g in osm["ways"] if g.geom_type == "LineString" and "highway" in t and g.intersects(inside)]
    lane = shapely.union_all([g for t, g in near if t.get("name") == "Lombard Street"])
    drives = shapely.union_all([g.buffer(1.7 if t["highway"] == "service" else 4.2) for t, g in near if t["highway"] in ("service", "residential") and t.get("name") != "Lombard Street"])
    roads = [p for _, p in v["road_area"]]
    hit = [i for i, p in enumerate(roads) if p.intersects(inside)]
    paved = shapely.union_all([roads[i] for i in hit])
    beds = shapely.difference(shapely.intersection(paved, inside), shapely.union_all([lane.buffer(2.7), drives])).buffer(-.3).buffer(.3)
    out = [r for i, r in enumerate(v["road_area"]) if i not in set(hit)] + [("Road", p) for p in polygons(shapely.difference(paved, beds))]
    beds = [p for p in polygons(beds) if p.area > 4]
    # Bushes and small trees in the beds, clear of the road.
    b = shapely.union_all(beds)
    x, y = (a.ravel() for a in np.meshgrid(np.arange(-340, -218, 4.5), np.arange(-705, -655, 4.5)))
    keep = shapely.contains_xy(b.buffer(-1.4), x, y)
    bushes = np.column_stack([x[keep], y[keep], np.full(keep.sum(), 2.6)]).astype("f4")
    return dict(v, road_area=out, green=v.get("green", []) + beds, trees=np.concatenate([v["trees"], bushes]))


def kept_paving(osm, area, blds, water):
    """Two minutes of geometry, kept until the rules or the map change."""
    rules = "".join(inspect.getsource(f) for f in (closed, streets, paving, shore)) + repr((NOMINAL, REACH, len(blds), (BUILD / "osm.pkl").stat().st_mtime))
    key, kept = hashlib.sha1(rules.encode()).hexdigest(), BUILD / "layers.pkl"
    if kept.exists():
        k, v = pickle.load(open(kept, "rb"))
        if k == key:
            return v
    v = paving(osm, area, blds, water)
    pickle.dump((key, v), open(kept, "wb"))
    return v


def paving(osm, area, blds, water):
    wide = area.buffer(260)
    c = city_layer(RAW / "sf-curbs-and-islands.geojson", area, columns=["layer"])
    lines = [p for g in shapely.force_2d(c.geometry.values) for p in shapely.get_parts(g) if p.length > .5]
    lines += closed(lines)
    faces = shapely.get_parts(shapely.polygonize([shapely.union_all(lines, grid_size=.01)]))
    centre = [g for _, t, g in osm["ways"] if t.get("highway", "").replace("_link", "") in ("primary", "secondary", "tertiary", "residential", "unclassified") and t.get("tunnel", "no") == "no" and g.geom_type == "LineString"]
    q, j = STRtree(centre).query(faces, predicate="intersects")
    inside = np.bincount(q, shapely.length(shapely.intersection(faces[q], np.array(centre, dtype=object)[j])), len(faces))
    # A street that is closed off by curbs is not a block: a centre line runs along most of it.
    blocks = shapely.union_all(faces[inside < .9 * np.sqrt(shapely.area(faces))])
    sea = shapely.union_all(water)
    road = shapely.difference(streets(osm, wide, lines, blocks), sea)
    print(f"STREET_REPORT curbs {len(lines)} faces {len(faces)} blocks km2 {blocks.area / 1e6:.2f} road km2 {road.area / 1e6:.2f}")

    foot = shapely.union_all(shapely.buffer([b["geom"] for b in blds if b["base"] < 2], .05), grid_size=.01)
    paved = [g for _, t, g in osm["areas"] if t.get("highway") in ("pedestrian", "footway") or t.get("place") == "square" or t.get("man_made") == "pier"]
    walk = shapely.union_all([road.buffer(3.7), *shapely.make_valid(paved)], grid_size=.01).intersection(wide)
    walk = shapely.difference(shapely.difference(shapely.difference(walk, road), foot), sea)

    # The tree list gives latitude and longitude as plain columns, and trunk width in inches but no height.
    t = pyogrio.read_dataframe(RAW / "sf-street-trees.geojson", columns=["mapdbh", "latitude", "longitude"], read_geometry=False).dropna(subset=["latitude", "longitude"]).astype(float)
    x, y = local(t.longitude.values, t.latitude.values)
    trees = [np.column_stack([x, y, np.clip(3.6 + .42 * np.nan_to_num(t.mapdbh.values, nan=5), 4, 21)])]
    trees[0] = trees[0][shapely.contains_xy(box(*wide.bounds), x, y)]
    trees += [[(g.x, g.y, 9)] for _, k, g in osm["nodes"] if k.get("natural") == "tree"]
    # The woods of the Presidio and Telegraph Hill are mapped only as areas, so they are planted here.
    rng = np.random.default_rng(1906)
    for _, k, g in osm["areas"]:
        if (k.get("natural") == "wood" or k.get("landuse") == "forest") and g.intersects(area):
            for p in polygons(g.intersection(wide)):
                x0, y0, x1, y1 = p.bounds
                n = int((x1 - x0) * (y1 - y0) / 70)
                at = np.column_stack([rng.uniform(x0, x1, n), rng.uniform(y0, y1, n), rng.uniform(9, 20, n)])
                trees.append(at[shapely.contains_xy(p, at[:, 0], at[:, 1])])
    bikes = city_layer(RAW / "sf-bicycle-parking.geojson", area, columns=["objectid"])
    bikes = bikes[~(bikes.geometry.is_empty | bikes.geometry.isna())]
    return dict(road_area=[("Road", p) for p in celled(polygons(road))], walk_area=polygons(walk), trees=np.concatenate([np.asarray(a, "f8").reshape(-1, 3) for a in trees]).astype("f4"),
                bikes=shapely.get_coordinates(bikes.geometry.values).astype("f4"))


def tram(tracks, shortest, turnback):
    """The cable car over Russian Hill and Nob Hill, from the turntable by the wharf to the one at Market Street, and back.
    Tracks are mapped in the direction of travel: down Washington Street, up Jackson Street."""
    net = {}
    for t in tracks:
        q = [(round(c[0], 1), round(c[1], 1)) for c in t["geom"].coords]
        for a, b in zip(q, q[1:]):
            net.setdefault(a, []).append(b)
            net.setdefault(b, [])

    def ride(a, b):
        best = (1e18, None)
        for start in [n for n in net if math.dist(n, a) < 25]:
            dist, prev, heap = {start: 0}, {}, [(0, start)]
            while heap:
                d, n = heapq.heappop(heap)
                if d > dist[n]:
                    continue
                for m in net[n]:
                    if d + math.dist(n, m) < dist.get(m, 1e18):
                        dist[m], prev[m] = d + math.dist(n, m), n
                        heapq.heappush(heap, (dist[m], m))
            for e in dist:
                # As close to both turntables as the rails go, then as short as possible.
                if math.dist(e, b) < 25 and (score := dist[e] + 20 * (math.dist(start, a) + math.dist(e, b))) < best[0]:
                    path = [e]
                    while path[-1] != start:
                        path.append(prev[path[-1]])
                    best = score, path[::-1]
        if best[1] is None:
            raise SystemExit(f"no cable car track from {a} to {b}")
        return best[1]

    wharf, market = (-491.5, -141), (711.3, -2610.7)
    return ride(wharf, market), ride(market, wharf)


def guide(leg):
    """The first drive: along the wharf, then up Hyde Street to the top of the crooked street."""
    taylor, hyde, top = local(-122.41545, 37.80835), local(-122.42085, 37.80765), local(-122.41935, 37.80210)
    return leg("Jefferson Street", taylor, hyde) + leg("Hyde Street", hyde, top)[1:]


# The headlands across the strait, where the city's survey ends: x, y, height, width. Rough shapes, meant to be seen through fog.
FAR_HILLS = [(-5950, 3050, 175, 520), (-6350, 3900, 285, 900), (-7500, 2900, 290, 850), (-5500, 4300, 150, 700), (-8900, 3000, 230, 900), (-4300, 5200, 160, 900)]
SOUTH_TOWER = 606  # metres north of the wharf


def tree(ctx, x, y, s):
    """Palms along the Embarcadero, wind-bent cypresses in the Presidio, street trees elsewhere."""
    if not hasattr(ctx, "palms"):
        ctx.palms = shapely.union_all([r["geom"] for r in ctx.city["roads"] if r["car"] and "Embarcadero" in (r["name"] or "")]).buffer(17)
        shapely.prepare(ctx.palms)
    if shapely.contains_xy(ctx.palms, x, y):
        return "tree5"
    return "tree6" if x < -3000 and s % 10 < 7 else f"tree{s % 5}"


HARBOUR = box(-330, 20, 60, 330)  # where the fishing boats lie
DOCKS = box(230, 150, 420, 420)  # the floats that sea lions took over
BEDS = box(-345, -712, -205, -650)  # the flower beds of Lombard Street


def extras(ctx, area, place):
    """What only this city has: fishing boats at the wharf, sea lions on their floats and flowers in the crooked street."""
    def put(kind, x, y, z, yaw, scale=1.0):
        place.setdefault(kind, []).append([round(float(x), 2), round(float(z), 2), round(float(y), 2), round(math.degrees(yaw) % 360, 1), round(scale, 2)])
    def inside(x, y):
        x0, y0, x1, y1 = area.bounds
        return x0 <= x < x1 and y0 <= y < y1
    if area.intersects(HARBOUR):
        sea = shapely.union_all(ctx.near("water", HARBOUR.buffer(40)), grid_size=.01)
        for ls in shapely.get_parts(shapely.boundary(sea.buffer(-6.2))):
            for d in np.arange(3, ls.length - 3, 6.4):
                p, q = shapely.get_coordinates(shapely.line_interpolate_point(ls, [d, d + .5]))
                s = int(hashlib.sha1(f"{p[0]:.0f},{p[1]:.0f}".encode()).hexdigest()[:6], 16)
                if inside(*p) and HARBOUR.contains(Point(p)) and s % 10 < 6 and sea.boundary.distance(Point(p)) > 5.9:
                    along = (q - p) / np.hypot(*(q - p))
                    put(f"boat{s % 2}", *p, WATER, math.atan2(-along[1], along[0]) + (math.pi if s % 3 == 0 else 0), .85 + s % 7 * .05)  # bow to the quay
    if area.intersects(DOCKS):
        sea = shapely.union_all(ctx.near("water", DOCKS.buffer(40)), grid_size=.01).buffer(-7)
        c = np.array(DOCKS.centroid.coords[0])
        for i in range(4):
            for j in range(5):
                p = c + np.array([i * 7.5 - 11, j * 5.2 - 10])
                if inside(*p) and sea.contains(Point(p)):
                    put(f"sealions{(i * 2 + j) % 2}", *p, WATER, (i + j) % 2 * math.pi + .1)
    if area.intersects(BEDS):
        for bed in ctx.near("green", BEDS):
            if not bed.within(BEDS.buffer(3)):
                continue
            core, b = bed.buffer(-.75), bed.bounds
            for x in np.arange(b[0], b[2], 1.7):
                for y in np.arange(b[1], b[3], 1.7):
                    if inside(x, y) and core.contains(Point(x, y)):
                        put("hydrangea", x, y, ctx.g(x, y) + .1, (x * 7 + y * 3) % 6.28, .8 + (x * 13 + y * 5) % 1 * .5)


def spots(osm, ground):
    """Where each landmark stands: name, position and compass heading."""
    shapes = {oid: g for oid, _, g in osm["areas"]}
    def on(oid, inset=0):
        r = shapely.get_coordinates(shapely.minimum_rotated_rectangle(shapes[oid]))[:4]
        a, b = r[1] - r[0], r[2] - r[1]
        if np.hypot(*a) < np.hypot(*b):
            a, b = b, a
        return r.mean(0), a / np.hypot(*a), b / np.hypot(*b), np.hypot(*b)
    def heading(v):
        return math.degrees(math.atan2(v[0], v[1])) % 360
    out = []
    def put(name, x, y, yaw, z=None):
        out.append(dict(name=name, x=round(float(x), 2), y=round(float(ground(x, y)) if z is None else z, 2), z=round(float(y), 2), yaw=round(yaw, 2)))
    for name, oid in (("pyramid", 48445946), ("coit_tower", 57649700), ("round_tower", 863944372)):
        c, u, _, _ = on(oid)
        put(name, *c, heading(u) % 90)
    c, u, v, w = on(1117463868)
    v = v if v[0] < 0 else -v  # the clock tower stands on the side of the city
    put("ferry_clock", *(c + v * (w / 2 - 6.5)), heading(u) % 90)
    c, _, _, _ = on(576742590)
    put("fine_arts", *c, 0)  # its colonnade curves round to the west, the lagoon is to the east
    # The bridge follows the mapped roadway. Its south tower is one side span out from the anchorage.
    way = shapely.union_all([g for _, t, g in osm["ways"] if t.get("name") == "Golden Gate Bridge" and t.get("bridge") == "yes"])
    xy = shapely.get_coordinates(way)
    k, m = np.polyfit(xy[:, 1], xy[:, 0], 1)
    put("golden_gate", k * SOUTH_TOWER + m, SOUTH_TOWER, heading((k, 1)), .25)
    span = shapes[2023137636]
    r = shapely.get_coordinates(shapely.minimum_rotated_rectangle(span))[:4]
    a, b = r[1] - r[0], r[2] - r[1]
    if np.hypot(*a) < np.hypot(*b):
        a, b, r = b, -a, np.roll(r, -1, 0)
    p, q = (r[0] + r[3]) / 2, (r[1] + r[2]) / 2
    if p[0] > q[0]:
        p, q = q, p
    d = (q - p) / np.hypot(*(q - p))
    put("bay_bridge", *(p + d * 372), heading(d), .25)
    put("antenna", *local(-122.4528, 37.7552), 20, 254)
    put("island", *local(-122.4230, 37.8267), 302, .25)
    return out
