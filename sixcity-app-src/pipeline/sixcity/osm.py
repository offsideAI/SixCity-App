"""Stage 2a: read the regional extract once; write data/build/osm.pkl with geometry in local metres."""
import pickle, time
import numpy as np
import osmium, shapely
from shapely import wkb
from .config import BUILD, EXTRACT, RAW, WINDOW, local, region

KEYS = ("building", "building:part", "highway", "railway", "natural", "waterway", "landuse", "leisure", "amenity",
        "shop", "tourism", "historic", "man_made", "public_transport")


def main():
    t0 = time.time()
    BUILD.mkdir(parents=True, exist_ok=True)
    lon0, lat0, lon1, lat1 = WINDOW
    area = region("boundary").buffer(300)
    shapely.prepare(area)
    fab, out = osmium.geom.WKBFactory(), {"nodes": [], "ways": [], "areas": []}
    src = str(RAW / EXTRACT)

    cut = BUILD / "clip.osm.pbf"
    if not cut.exists():
        nodes, ways = osmium.IdTracker(), set()
        with osmium.BackReferenceWriter(str(cut), ref_src=src, overwrite=True, remove_tags=False) as w:
            for n in osmium.FileProcessor(src, osmium.osm.NODE):
                if lon0 < n.lon < lon1 and lat0 < n.lat < lat1:
                    nodes.add_node(n.id)
                    w.add(n)
            for o in osmium.FileProcessor(src, osmium.osm.WAY).with_filter(nodes.contains_filter()):
                ways.add(o.id)
                w.add(o)
            for o in osmium.FileProcessor(src, osmium.osm.RELATION).with_filter(osmium.filter.TagFilter(("type", "multipolygon"))):
                if any(m.type == "w" and m.ref in ways for m in o.members):
                    w.add(o)
        print(f"clipped {time.time() - t0:.0f}s", flush=True)

    to_local = lambda g: shapely.transform(g, lambda xy: np.column_stack(local(xy[:, 0], xy[:, 1])))
    fp = osmium.FileProcessor(str(cut)).with_areas().with_filter(osmium.filter.KeyFilter(*KEYS))
    for o in fp:
        kind = o.type_str()
        if kind == "r":
            continue
        try:
            if kind == "n":
                raw = fab.create_point(o)
            elif kind == "a":
                raw = fab.create_multipolygon(o)
            elif not o.is_closed() or "highway" in o.tags or "railway" in o.tags:
                raw = fab.create_linestring(o)
            else:
                continue
        except RuntimeError:
            continue
        g = to_local(wkb.loads(raw, hex=True))
        if area.intersects(g):
            key = {"n": "nodes", "w": "ways", "a": "areas"}[kind]
            out[key].append((o.id, dict(o.tags), g))
    pickle.dump(out, open(BUILD / "osm.pkl", "wb"))
    print({k: len(v) for k, v in out.items()}, f"{time.time() - t0:.0f}s")


if __name__ == "__main__":
    main()
