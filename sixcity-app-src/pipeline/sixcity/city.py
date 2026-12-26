"""Stages 2 to 4: join OSM with City of Toronto layers, give buildings heights and styles, and name places."""
import collections, hashlib, json, pickle, re, time
from concurrent.futures import ThreadPoolExecutor
import numpy as np
import pyogrio, shapely, shapely.affinity
from scipy.interpolate import LinearNDInterpolator
from scipy.ndimage import gaussian_filter
from shapely import STRtree
from .config import BUILD, CRS, DATA, OX, OY, OZ, RAW, region

DEM_STEP = 10
SENSITIVE_AMENITY = {"clinic", "hospital", "doctors", "dentist", "pharmacy", "place_of_worship", "social_facility", "shelter",
                     "nursing_home", "childcare", "kindergarten", "school", "courthouse", "police", "prison", "funeral_hall",
                     "social_centre", "stripclub", "brothel", "veterinary"}
SENSITIVE_SHOP = {"cannabis", "tobacco", "e-cigarette", "erotic", "medical_supply", "funeral_directors", "vacant", "weapons", "gambling", "chemist"}
GENERIC = {
    "cafe": ["Coffee", "Corner Café", "Espresso Bar", "Coffee House"], "restaurant": ["Kitchen", "Dining Room", "Noodle House", "Grill", "Bistro"],
    "fast_food": ["Lunch Counter", "Sandwiches", "Takeout"], "bar": ["Cocktail Bar", "Taproom"], "pub": ["Public House", "Alehouse"],
    "ice_cream": ["Ice Cream"], "bank": ["Bank"], "bureau_de_change": ["Currency Exchange"], "cinema": ["Cinema"], "library": ["Public Library"],
    "convenience": ["Corner Store", "Variety"], "supermarket": ["Grocery", "Market"], "bakery": ["Bakery"], "books": ["Bookshop"],
    "clothes": ["Clothing", "Tailor", "Outfitters"], "hairdresser": ["Hair Salon", "Barber"], "beauty": ["Beauty Studio"], "shoes": ["Shoes"],
    "jewelry": ["Jeweller"], "florist": ["Flowers"], "gift": ["Gifts"], "bicycle": ["Bicycles"], "alcohol": ["Wine Shop"], "deli": ["Delicatessen"],
    "optician": ["Eyewear"], "electronics": ["Electronics"], "furniture": ["Furniture"], "art": ["Art Gallery"], "gallery": ["Art Gallery"],
    "hotel": ["Hotel"], "hostel": ["Hostel"], "department_store": ["Department Store"], "mall": ["Shopping Centre"], "laundry": ["Laundry"],
    "dry_cleaning": ["Dry Cleaner"], "music": ["Record Shop"], "toys": ["Toy Shop"], "sports": ["Sporting Goods"], "nightclub": ["Dance Hall"],
    "fitness_centre": ["Gym"], "sports_centre": ["Sports Centre"], "marketplace": ["Market"], "confectionery": ["Sweets"], "tea": ["Tea House"],
    "greengrocer": ["Fruit Market"], "butcher": ["Butcher"], "copyshop": ["Print Shop"], "stationery": ["Stationery"], "pet": ["Pet Supplies"]}
PUBLIC = {"park", "garden", "museum", "theatre", "attraction", "viewpoint", "townhall", "square", "library", "aquarium", "zoo"}
# Real names are kept only for parks, squares, public libraries and these landmarks. Everything else is generic.
LANDMARKS = {"CN Tower", "Royal Ontario Museum", "Toronto Railway Museum", "Mackenzie House", "George Brown House", "Allan Gardens Conservatory", "Toronto City Hall",
             "Harbourfront Centre", "Nathan Phillips Square", "Distillery District", "Evergreen Brick Works", "Simcoe Wave Deck", "Rees Wave Deck",
             "Riverdale Farm", "Toronto Reference Library", "The Yorkville Rock", "St. Lawrence Market", "Aquarium", "Hart House Theatre"}
SPONSORED = {r"rogers centre": "Stadium", r"scotiabank arena": "Arena", r"meridian hall": "Concert Hall", r"roy thomson hall": "Concert Hall",
             r"ripley": "Aquarium", r"coca.?cola|budweiser|bmo|td |rbc|cibc|scotia|rogers|bell |sony|telus|manulife|ed mirvish|princess of wales|royal alexandra|elgin": None}


def seed(*a):
    return int.from_bytes(hashlib.blake2s(repr(a).encode(), digest_size=4).digest(), "big")


def num(v):
    m = re.match(r"\s*([\d.]+)\s*(m|ft|')?", v or "")
    try:
        return float(m[1]) * (0.3048 if m[2] in ("ft", "'") else 1) if m else None
    except ValueError:
        return None


def city_layer(path, area, **kw):
    crs = pyogrio.read_info(path)["crs"]
    d = shapely.transform(shapely.box(*area.buffer(250).bounds), lambda c: c + (OX, OY))
    import geopandas as gpd
    box = gpd.GeoSeries([d], crs=CRS).to_crs(crs).total_bounds
    g = pyogrio.read_dataframe(path, bbox=tuple(box), **kw).to_crs(CRS)
    g.geometry = shapely.transform(g.geometry.values, lambda c: c - (OX, OY, 0), include_z=True)
    return g


def elevation(area):
    """A regular 10 m ground grid from the city's 2023 LiDAR triangles, in game height."""
    f = BUILD / "dem.npz"
    if f.exists():
        z = np.load(f)
        return z["h"], tuple(z["origin"])
    tin = city_layer(BUILD / "raw/triangular-irregular-network/2023_TIN.shp", area, columns=["Avg_Elev"])
    pts = shapely.get_coordinates(tin.geometry.values, include_z=True)
    pts = np.unique(np.round(pts, 2), axis=0)
    x0, y0, x1, y1 = (int(np.floor(v / 250)) * 250 for v in area.buffer(260).bounds)
    x1, y1 = x1 + 250, y1 + 250
    gx, gy = np.meshgrid(np.arange(x0, x1 + 1, DEM_STEP), np.arange(y0, y1 + 1, DEM_STEP))
    h = LinearNDInterpolator(pts[:, :2], pts[:, 2])(gx, gy) - OZ
    h = np.where(np.isnan(h), 0.6, h)
    h = gaussian_filter(np.maximum(h, 0.6), 1.6).astype("f4")
    np.savez_compressed(f, h=h, origin=np.array([x0, y0]))
    return h, (x0, y0)


class Ground:
    def __init__(self, h, origin):
        self.h, self.o = h, origin

    def __call__(self, x, y):
        u = np.clip((np.asarray(x, float) - self.o[0]) / DEM_STEP, 0, self.h.shape[1] - 1.001)
        v = np.clip((np.asarray(y, float) - self.o[1]) / DEM_STEP, 0, self.h.shape[0] - 1.001)
        i, j = v.astype(int), u.astype(int)
        a, b = v - i, u - j
        h = self.h
        return h[i, j] * (1 - a) * (1 - b) + h[i, j + 1] * (1 - a) * b + h[i + 1, j] * a * (1 - b) + h[i + 1, j + 1] * a * b


def polygons(g):
    g = shapely.make_valid(g)
    return [p for p in shapely.get_parts(g) if p.geom_type == "Polygon" and p.area > 6] if g.geom_type != "Polygon" else ([g] if g.area > 6 else [])


SLOPED = ("skillion", "pyramidal", "hipped", "gabled", "dome", "round", "mansard")


def mapped_height(t):
    """The height a mapper gave, in metres, from the height or the floor count."""
    return num(t.get("height")) or (num(t.get("building:levels")) or 0) * 3.4 or None


def buildings(osm, area):
    """OSM footprints, or their mapped 3D parts where those exist, each with a height and where it came from."""
    outlines, parts = [], []
    for oid, t, g in osm["areas"]:
        if "building:part" in t and t["building:part"] != "no":
            parts += [(oid, t, p) for p in polygons(g)]
        # Some outlines are tagged as a part as well, so this is not an "else".
        if t.get("building", "no") != "no" and t.get("location") != "underground" and num(t.get("layer")) != -1:
            outlines += [(oid, t, p) for p in polygons(g)]
    ptree = STRtree([p[2] for p in parts])
    rows, used, towers = [], set(), 0
    for oid, t, g in outlines:
        idx = [i for i in ptree.query(g) if parts[i][2].representative_point().within(g)]
        used.update(idx)
        covered = shapely.union_all([parts[i][2] for i in idx]).area / g.area if idx else 0
        if covered > 0.6:
            rows += [(parts[i][0], {**{k: v for k, v in t.items() if k in ("name", "building", "start_date")}, **parts[i][1]}, parts[i][2], oid) for i in idx]
        else:
            rows.append((oid, t, g, oid))
            # Only some of it is mapped in parts, such as a tower on a plain podium: those that rise above it still stand.
            above = mapped_height(t) or 20
            risen = [i for i in idx if (mapped_height(parts[i][1]) or 0) > above + 3 and parts[i][2].area > 40]
            towers += len(risen)
            rows += [(parts[i][0], {**{k: v for k, v in t.items() if k in ("name", "building", "start_date")}, **parts[i][1]}, parts[i][2], oid) for i in risen]
    # Parts nobody outlined still stand, unless they lie under something already kept.
    lone = [i for i in range(len(parts)) if i not in used]
    if lone:
        kept = STRtree([r[2] for r in rows])
        hit = set(kept.query(np.array([parts[i][2].representative_point() for i in lone]), predicate="within")[0].tolist())
        lone = [i for k, i in enumerate(lone) if k not in hit and parts[i][2].area > 4]
        rows += [(parts[i][0], parts[i][1], parts[i][2], parts[i][0]) for i in lone]
    # A part inside two outlines would otherwise be built twice in the same spot, and the two copies flicker.
    seen, once = set(), []
    for r in rows:
        k = (r[0], shapely.normalize(r[2]).wkb)
        if k not in seen:
            seen.add(k)
            once.append(r)
    print("TWICE_REPORT parts listed twice, now built once:", len(rows) - len(once))
    rows = once
    print("PART_REPORT parts without an outline, now kept:", len(lone), "- parts rising above their podium:", towers)

    mass = city_layer(BUILD / "raw/3dmassingshapefile_2026_wgs84/3DMassingShapefile_2026_WGS84.shp", area, columns=["buildingid", "bldgheight"])
    mass = mass[mass.bldgheight.astype(float) > 2]
    geo = shapely.force_2d(mass.geometry.values)
    key = np.round(np.column_stack([shapely.get_coordinates(shapely.centroid(geo)), shapely.area(geo), mass.bldgheight.astype(float)]), 1)
    _, keep = np.unique(key, axis=0, return_index=True)
    geo, mh = shapely.make_valid(geo[keep]), mass.bldgheight.astype(float).values[keep]
    mid = mass.buildingid.values[keep]
    tree = STRtree(geo)
    foot = np.array([r[2] for r in rows], dtype=object)
    qi, mi = tree.query(foot, predicate="intersects")
    with ThreadPoolExecutor(12) as ex:
        chunks = np.array_split(np.arange(len(qi)), 48)
        inter = np.concatenate(list(ex.map(lambda c: shapely.area(shapely.intersection(foot[qi[c]], geo[mi[c]])), chunks)))
    order = np.argsort(qi, kind="stable")
    qi, mi, inter = qi[order], mi[order], inter[order]
    starts = np.searchsorted(qi, np.arange(len(rows) + 1))

    out = []
    over = json.loads((DATA / "overrides.json").read_text()) if (DATA / "overrides.json").exists() else {}
    for n, (oid, t, g, parent) in enumerate(rows):
        s = slice(starts[n], starts[n + 1])
        city, part = None, []
        if inter[s].sum() > 0.25 * g.area:
            # The city data overlaps itself; take the height that covers most of the footprint.
            hs = np.round(mh[mi[s]], 0)
            u, inv = np.unique(hs, return_inverse=True)
            w = np.bincount(inv, np.minimum(inter[s], g.area))
            city = float(u[np.argmax(w)]) if len(u) else None
            part = mi[s][hs == u[np.argmax(w)]]
        lv = num(t.get("building:levels"))
        if num(t.get("height")):
            h, src = num(t["height"]), "osm"
        elif city:
            h, src = city, "city"
        elif lv:
            h, src = lv * 3.4 + 1, "levels"
        else:
            h, src = (4.0 if g.area < 60 else 7.5 if g.area < 300 else 11.0), "estimate"
        b0 = num(t.get("min_height")) or (num(t.get("building:min_level")) or 0) * 3.4
        if h - b0 < 2:
            b0 = 0
        b = dict(id=int(oid), parent=int(parent), h=round(max(h, 2.6), 1), base=round(b0, 1), src=src, geom=shapely.normalize(g.simplify(0.25)),
                 use=t.get("building", "yes"), year=int((re.search(r"\d{4}", t.get("start_date", "")) or [0])[0]), name=t.get("name", ""),
                 roof=t.get("roof:shape", ""), material=t.get("building:material", ""), seed=seed(oid, round(g.centroid.x), round(g.centroid.y)))
        rh = num(t.get("roof:height"))
        if rh and b["roof"] in SLOPED and rh > 0.6 and h - b0 - rh > -0.5:
            b["rh"], b["rdir"] = round(min(rh, h - b0 - 0.1), 2), num(t.get("roof:direction"))
            if b["roof"] == "skillion" and b["rdir"] is None:
                del b["rh"], b["rdir"]
        b["copper"] = t.get("roof:material") == "copper"
        b["levels"] = lv
        if src == "city":
            b["complex"] = str(mid[part[0]])
            b["shapes"] = [geo[i] for i in part if 450 < shapely.area(geo[i]) < 2600] if h > 40 and g.area > 3400 else []
        elif len(part):
            b["complex"] = str(mid[part[0]])
        b["style"] = style(b)
        b.update({**over.get(f"parent:{parent}", {}), **over.get(str(oid), {})})
        if not b.get("skip"):
            b["fixed"] = b["style"] if {"style"} & {*over.get(f"parent:{parent}", {}), *over.get(str(oid), {})} else None
            out.append(b)
    return matched(podiums(out), over)


def matched(blds, over):
    """All mapped parts of one building share the style of its largest part, unless a material is mapped."""
    groups = {}
    for b in blds:
        groups.setdefault(b["parent"], []).append(b)
    for parent, g in groups.items():
        if len(g) > 1:
            st = over.get(f"parent:{parent}", {}).get("style") or max(g, key=lambda b: b["geom"].area * (b["h"] - b["base"]))["style"]
            tint = min(b["seed"] for b in g)
            for b in g:
                b["seed"] = b["seed"] & ~0xFFFF | tint & 0xFFFF
                if not b["material"] and not b.get("fixed"):
                    b["style"] = st
    for b in blds:
        b.pop("fixed", None)
    return blds


def low_rise(b):
    """Mapped with far fewer floors than the city height would need."""
    return bool(b["levels"]) and b["levels"] * 6 + 10 < b["h"]


def podiums(blds):
    """The city model gives every part of a complex the height of its tallest tower. Only tower-sized parts keep it."""
    groups, extra, low = {}, [], 0
    for b in blds:
        if b.get("complex"):
            groups.setdefault(b["complex"], []).append(b)
    for g in groups.values():
        mine = [b for b in g if b["src"] == "city" and b["h"] > 40]
        if not mine:
            continue
        top = max(b["h"] for b in mine)
        # A part mapped as starting high up is the tower itself, so it is never lowered.
        known = any((b["src"] == "osm" or b["base"] > 5) and b["h"] > 0.75 * top for b in g)
        mine = [b for b in mine if b["base"] <= 5]
        if not mine:
            continue
        towers = [b for b in mine if 350 < b["geom"].area < 3400 and not low_rise(b)] if not known else []
        for b in mine:
            if any(b is t for t in towers) or len(g) == 1 and b["geom"].area < 3400 and not low_rise(b):
                continue
            full, b["src"] = b["h"], "podium"
            b["h"] = round(min(b["levels"] * 4.0 + 1, full) if b["levels"] and b["levels"] < 12 else 13.0 + b["seed"] % 9, 1)
            low += 1
            if not known and not towers and (b["geom"].area > 3400 or b is max(mine, key=lambda b: b["geom"].area) and b["geom"].area > 1400):
                # Only the podium is outlined: stand the tower where the city model has a tower-sized part.
                inside = [q for q in b["shapes"] if q.geom_type == "Polygon" and q.intersection(b["geom"]).area > 0.85 * q.area and 4 * np.pi * q.area / q.length ** 2 > 0.45]
                t = max(inside, key=lambda q: q.area) if inside else b["geom"].minimum_rotated_rectangle
                if not inside:
                    k = (1300 / t.area) ** 0.5
                    c = b["geom"].representative_point()
                    t = shapely.affinity.translate(shapely.affinity.scale(t, k, k), c.x - t.centroid.x, c.y - t.centroid.y)
                n = {**b, "geom": shapely.normalize(shapely.geometry.Polygon(t.exterior).simplify(0.3)), "h": full, "base": b["h"] - 0.6, "id": b["id"] * 10 + 7, "src": "city", "seed": seed(b["id"], "tower")}
                n["style"] = style(n)
                extra.append(n)
                towers.append(n)
        for b in mine:
            b["style"] = style(b)
    for b in blds + extra:
        for k in ("shapes", "complex", "levels"):
            b.pop(k, None)
    print("PODIUM_REPORT lowered", low, "towers added", len(extra))
    return blds + extra


def style(b):
    """One of the facade styles listed in tile.FLOOR."""
    if b.get("fixed"):
        return b["fixed"]
    h, area, r = b["h"], b["geom"].area, b["seed"] % 100
    x, y = b["geom"].centroid.coords[0]
    m, use, old = b["material"], b["use"], 0 < b["year"] < 1945
    core = -450 < x < 750 and -150 < y < 1100
    if m in ("glass", "mirror"):
        return "glass"
    if m == "brick" and h < 130:
        return "brick" if area > 260 else "victorian"
    if m in ("stone", "limestone", "sandstone"):
        return "pier" if h > 60 else "limestone"
    if old:
        return "limestone" if core and h > 14 else "brick" if area > 350 else "victorian"
    if h > 60:
        if core:
            return next(s for k, s in ((44, "glass"), (56, "steel"), (68, "band"), (76, "white"), (84, "granite"), (93, "pier"), (100, "slab")) if r < k)
        return "condo" if r < 62 or y < 200 else "slab"
    if h > 24:
        return ("glass" if r < 45 else "limestone" if r < 70 else "slab") if core else ("condo" if r < 45 else "slab" if r < 80 else "brick")
    if use in ("house", "semidetached_house", "terrace", "residential", "detached") or (area < 260 and h < 15):
        return "victorian"
    if use in ("apartments",):
        return "slab" if r < 45 else "brick"
    return "brick" if r < 62 else "limestone" if core and r < 80 else "slab" if r < 88 else "condo"


def places(osm, area, blds, road):
    """Generic names for businesses, real names for parks and public landmarks, nothing sensitive."""
    out, seen = [], set()
    for oid, t, g in osm["nodes"] + osm["areas"]:
        shop, am = t.get("shop"), t.get("amenity")
        kind = shop or am or t.get("tourism") or t.get("leisure") or t.get("historic") or (t.get("place") if t.get("place") == "square" else None)
        if not kind or not t.get("name") or shop in SENSITIVE_SHOP or am in SENSITIVE_AMENITY or t.get("healthcare") or t.get("religion"):
            continue
        name, public = None, False
        if kind in GENERIC and kind not in ("library",):
            opts = GENERIC[kind]
            name = opts[seed(oid) % len(opts)]
        elif kind in PUBLIC:
            name, public = t["name"], True
            for pat, repl in SPONSORED.items():
                if re.search(pat, name, re.I):
                    name = repl
                    break
            keep = name in LANDMARKS or kind in ("park", "garden", "square") or kind == "library" and name.startswith("Toronto Public Library")
            if name and re.search(r"health|hospital|church|school", name, re.I):
                name = None
            elif not keep:
                name, public = {"theatre": "Theatre", "museum": "Museum", "library": "Library"}.get(kind), False
        elif shop:
            name = "Shop"
        if not name:
            continue
        p = g.representative_point()
        key = (name, round(p.x / 15), round(p.y / 15))
        if key in seen or not area.contains(p):
            continue
        seen.add(key)
        out.append(dict(id=int(oid), name=name, kind=kind.replace("_", " "), public=public, x=p.x, y=p.y,
                        street=t.get("addr:street", ""), number=t.get("addr:housenumber", "")))
    frontages([p for p in out if not p["public"]], blds, road)
    return out


def frontages(places, blds, road):
    """Give each business the nearest stretch of its building's wall that faces a street and is not hidden by a neighbour."""
    poly = np.array([b["geom"] for b in blds], dtype=object)
    bt, rt = STRtree(poly), STRtree(road)
    near = bt.nearest(shapely.points([p["x"] for p in places], [p["y"] for p in places]))
    spots, nrm = {}, {}
    for i in set(near.tolist()):
        xy = shapely.get_coordinates(shapely.geometry.polygon.orient(poly[i]).exterior)
        q, n = [], []
        for a, b in zip(xy, xy[1:]):
            L = np.hypot(*(b - a))
            if L < 3.2:
                continue
            k = max(int(L / 2.5), 1)
            t = (1.6 + (L - 3.2) * (np.arange(k) + .5) / k) / L
            q.append(a + np.outer(t, b - a))
            n.append(np.tile([(b - a)[1] / L, -(b - a)[0] / L], (k, 1)))
        if q:
            spots[i], nrm[i] = np.concatenate(q), np.concatenate(n)
    ids = list(spots)
    P, N = np.concatenate([spots[i] for i in ids]), np.concatenate([nrm[i] for i in ids])
    hidden, street = np.zeros(len(P), bool), np.zeros(len(P), bool)
    hidden[bt.query(shapely.points(P + N * 1.2), predicate="intersects")[0]] = True
    rays = shapely.linestrings(np.stack([P + N * .5, P + N * 20], 1))
    street[rt.query(rays, predicate="intersects")[0]] = True
    ok, at, k = ~hidden & street, {}, 0
    for i in ids:
        at[i] = slice(k, k + len(spots[i]))
        k += len(spots[i])
    placed = 0
    for p, i in zip(places, near):
        if i not in at or not ok[at[i]].any():
            continue
        q, n = P[at[i]][ok[at[i]]], N[at[i]][ok[at[i]]]
        d = np.hypot(q[:, 0] - p["x"], q[:, 1] - p["y"])
        j = int(d.argmin())
        if d[j] < 60:
            p.update(sx=float(q[j, 0]), sy=float(q[j, 1]), nx=float(n[j, 0]), ny=float(n[j, 1]), building=blds[i]["id"])
            placed += 1
    print("SIGN_REPORT street-facing", placed, "of", len(places))


def roads(osm):
    out = []
    kinds = {"motorway": 4, "trunk": 4, "primary": 4, "secondary": 4, "tertiary": 2, "unclassified": 2, "residential": 2, "living_street": 1, "service": 1,
             "primary_link": 1, "secondary_link": 1, "tertiary_link": 1, "motorway_link": 1, "trunk_link": 1, "pedestrian": 0, "footway": 0, "path": 0, "cycleway": 0, "steps": 0}
    for oid, t, g in osm["ways"]:
        k = t.get("highway")
        if k not in kinds or g.geom_type != "LineString" or t.get("indoor") == "yes" or t.get("tunnel") in ("yes", "building_passage") and kinds[k] == 0:
            continue
        lanes = int(num(t.get("lanes")) or kinds[k])
        out.append(dict(id=int(oid), kind=k, name=t.get("name", ""), lanes=lanes, oneway=t.get("oneway") == "yes", car=kinds[k] > 0,
                        bridge=t.get("bridge", "no") != "no", tunnel=t.get("tunnel", "no") != "no", layer=int(num(t.get("layer")) or 0) if not (t.get("layer") or "").startswith("-") else -1, geom=g))
    tracks = [dict(id=int(oid), name=t.get("name", ""), geom=g) for oid, t, g in osm["ways"]
              if t.get("railway") == "tram" and g.geom_type == "LineString" and t.get("tunnel", "no") == "no"]
    rail = [dict(id=int(oid), geom=g) for oid, t, g in osm["ways"] if t.get("railway") == "rail" and g.geom_type == "LineString" and t.get("tunnel", "no") == "no"]
    return out, tracks, rail


# Hand-modelled landmarks: anchor in local metres, and the mapped outlines the model is built on.
LANDMARK_PARTS = {
    "city_hall": ((-289, 905), dict(east=55535088, east_glass=1927008684, west=55535086, west_glass=1927008682, saucer=55535090)),
    "union_columns": ((-6, 8), dict(loggia=1902656662)),
    "old_city_hall_clock": ((-108, 774), dict(tower=1939387196)),
    "flatiron_cone": ((498, 352), dict(body=601768428)),
}


def landmarks(osm, ground):
    shapes = {oid: g for oid, _, g in osm["areas"]}
    out = {}
    for name, ((ax, ay), parts) in LANDMARK_PARTS.items():
        rings = {}
        for k, oid in parts.items():
            p = shapely.geometry.polygon.orient(max(polygons(shapes[oid]), key=lambda q: q.area).simplify(0.15))
            rings[k] = [[round(x - ax, 3), round(y - ay, 3)] for x, y in p.exterior.coords[:-1]]
        xy = np.array([q for r in rings.values() for q in r]) + (ax, ay)
        out[name] = dict(x=ax, y=round(float(ground(xy[:, 0], xy[:, 1]).min()), 2), z=ay, rings=rings)
    (BUILD / "landmarks.json").write_text(json.dumps(out, indent=1))
    print("LANDMARK_REPORT", {k: (v["x"], v["y"], v["z"]) for k, v in out.items()})


def main():
    t0 = time.time()
    osm = pickle.load(open(BUILD / "osm.pkl", "rb"))
    area = region("boundary")
    h, o = elevation(area)
    print(f"ground {h.shape} {h.min():.1f}..{h.max():.1f} m  {time.time() - t0:.0f}s", flush=True)
    blds = buildings(osm, area)
    print(f"buildings {len(blds)}  {time.time() - t0:.0f}s", flush=True)
    rd, tracks, rail = roads(osm)
    edge = city_layer(RAW / "edge-of-roadway-4326.gpkg", area)
    walk = city_layer(RAW / "sidewalks-4326.gpkg", area)
    tr = city_layer(BUILD / "raw/tree_wgs84/TOPO_TREE_WGS84.shp", area, columns=["DERIVED_HE"])
    bikes = city_layer(RAW / "street-furniture-bicycle-parking-data-4326.gpkg", area, columns=["ASSETTYPE"])
    green, water = [], []
    for oid, t, g in osm["areas"]:
        if t.get("leisure") in ("park", "garden", "pitch", "golf_course") or t.get("landuse") in ("grass", "cemetery", "recreation_ground", "forest") or t.get("natural") in ("wood", "scrub", "grassland"):
            green += polygons(g)
        elif t.get("natural") == "water" or t.get("waterway") == "riverbank":
            water += polygons(g)
    xy = shapely.get_coordinates(tr.geometry.values)
    road = [(k, p) for k, g in zip(edge.SUBTYPE_DESC, edge.geometry.values) for p in polygons(shapely.force_2d(g))]
    city = dict(
        buildings=blds, roads=rd, tracks=tracks, rail=rail, places=places(osm, area, blds, [p for _, p in road]),
        road_area=road,
        walk_area=[p for g in walk.geometry.values for p in polygons(shapely.force_2d(g))],
        green=green, water=water, trees=np.column_stack([xy, np.nan_to_num(tr.DERIVED_HE.astype(float).values, nan=7)]).astype("f4"),
        bikes=shapely.get_coordinates(bikes.geometry.values).astype("f4"))
    landmarks(osm, Ground(h, o))
    pickle.dump(city, open(BUILD / "city.pkl", "wb"))
    src = {s: sum(b["src"] == s for b in blds) for s in ("osm", "city", "podium", "levels", "estimate", "override")}
    st = dict(collections.Counter(b["style"] for b in blds))
    print("CITY_REPORT", {k: len(v) for k, v in city.items()}, "heights", src, "styles", st, f"{time.time() - t0:.0f}s")


if __name__ == "__main__":
    main()
