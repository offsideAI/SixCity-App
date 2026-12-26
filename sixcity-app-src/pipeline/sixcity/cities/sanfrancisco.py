"""San Francisco: open data from data.sf.gov, the bay on three sides, steep hills and a cable car.

The city publishes curb lines but no road or sidewalk areas, so both are made here: a road is what lies between the curbs
on either side of a street's centre line, and a sidewalk is the strip of block beside it."""
import math
import numpy as np
import shapely
from shapely import STRtree
from shapely.geometry import LineString, Polygon, box
from ..config import RAW, local
from ..layers import city_layer, polygons

LANDMARKS = {"Coit Tower", "Ferry Building", "Palace of Fine Arts", "Cable Car Museum", "Golden Gate Bridge", "Fort Point National Historic Site", "Fort Point", "Lombard Street",
             "San Francisco City Hall", "San Francisco Maritime Museum", "San Francisco Museum of Modern Art", "Asian Art Museum", "Exploratorium", "Musée Mécanique", "USS Pampanito",
             "Dragon's Gate", "Sea Lions", "Aquatic Park", "Alta Plaza", "Union Square"}
SPONSORED = {r"oracle park|at&?t park": "Ballpark", r"chase center": "Arena", r"aquarium": "Aquarium",
             r"oracle|chase|salesforce|transamerica|wells fargo|bank|visa|uber|levi|ghirardelli|golden gate theat|orpheum|curran|warfield|madame|ripley|wax": None}
LIBRARY = "San Francisco Public Library"
OVERHEAD_WIRE = False
LANDMARK_PARTS = {}
SEAWALL = True
TURN = math.radians(9)  # the streets north of Market Street
PICTURE = (4096, 2816)

FOOT = 0.3048
DATUM = 2.6  # the city measures from a level this far above the bay
NOMINAL = {"motorway": 7.5, "trunk": 7.5, "primary": 7.5, "secondary": 7, "tertiary": 6, "residential": 5, "unclassified": 5, "living_street": 3.5, "service": 2.6}
REACH = 17

# Passport pages, as longitude and latitude. Earlier ones win where they overlap.
_VN = (-122.4256, 37.8041), (-122.4237, 37.7962), (-122.4192, 37.7751)  # Van Ness Avenue at Bay, Broadway and Market
_BAY_E, _FERRY = (-122.4045, 37.8067), (-122.3937, 37.7955)
HOODS = [
    ("Fisherman’s Wharf", [_VN[0], _BAY_E, (-122.4045, 37.8200), (-122.4256, 37.8200)]),
    ("Golden Gate", [(-122.4660, 37.7900), (-122.4660, 37.8300), (-122.5000, 37.8300), (-122.5000, 37.7900)]),
    ("Crissy Field", [(-122.4480, 37.7900), (-122.4480, 37.8300), (-122.4660, 37.8300), (-122.4660, 37.7900)]),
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
    """Freeway viaducts, and their ramps as separate shapes so that those can come down."""
    main, ramps = [], []
    for _, t, g in osm["ways"]:
        k = t.get("highway", "")
        if t.get("bridge", "no") == "no" or not k.startswith(("motorway", "trunk")) or g.geom_type != "LineString" or not g.intersects(area):
            continue
        lanes = int(t["lanes"]) if t.get("lanes", "").isdigit() else 1 if "_link" in k else 4
        (ramps if "_link" in k else main).append(g.buffer(lanes * 1.8 + 1.6, cap_style="flat", join_style="mitre", mitre_limit=2))
    main = shapely.union_all(main).buffer(2).buffer(-2)
    ramps = shapely.difference(shapely.union_all(ramps), main)
    return [("Highway deck", p) for p in polygons(main.intersection(area.buffer(250))) + polygons(ramps.intersection(area.buffer(250)))]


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

    t = city_layer(RAW / "sf-street-trees.geojson", area, columns=["mapdbh"])
    t = t[~(t.geometry.is_empty | t.geometry.isna())]
    trees = [np.column_stack([shapely.get_coordinates(t.geometry.values), np.clip(3.6 + .42 * np.nan_to_num(t.mapdbh.astype(float).values, nan=5), 4, 21)])]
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
    return dict(road_area=[("Road", p) for p in polygons(road)] + [(k, p.difference(sea)) for k, p in decks(osm, area) if p.difference(sea).geom_type == "Polygon"], walk_area=polygons(walk), trees=np.concatenate([np.asarray(a, "f8").reshape(-1, 3) for a in trees]).astype("f4"),
                bikes=shapely.get_coordinates(bikes.geometry.values).astype("f4"))
