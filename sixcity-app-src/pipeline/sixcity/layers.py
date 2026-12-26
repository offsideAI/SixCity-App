"""Small helpers for reading map layers, shared by every city."""
import re
import pyogrio, shapely
from .config import CRS, OX, OY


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


def celled(shapes, size=125):
    """Cut large shapes along a grid that the tiles share, so that looking up one place does not search the whole city."""
    import numpy as np
    out = []
    for g in shapes:
        x0, y0, x1, y1 = (int(np.floor(v / size)) for v in g.bounds)
        if (x1 - x0 + 1) * (y1 - y0 + 1) == 1:
            out.append(g)
            continue
        # Halve it first: clipping a small piece is far quicker than clipping the whole every time.
        def cut(q, a, b, c, d):
            if q.is_empty:
                return
            if a == c and b == d:
                out.extend(p for p in shapely.get_parts(q) if p.geom_type == "Polygon" and p.area > .01)
                return
            if c - a >= d - b:
                m = (a + c) // 2
                cut(shapely.clip_by_rect(q, a * size, b * size, (m + 1) * size, (d + 1) * size), a, b, m, d)
                cut(shapely.clip_by_rect(q, (m + 1) * size, b * size, (c + 1) * size, (d + 1) * size), m + 1, b, c, d)
            else:
                m = (b + d) // 2
                cut(shapely.clip_by_rect(q, a * size, b * size, (c + 1) * size, (m + 1) * size), a, b, c, m)
                cut(shapely.clip_by_rect(q, a * size, (m + 1) * size, (c + 1) * size, (d + 1) * size), a, m + 1, c, d)
        cut(g, x0, y0, x1, y1)
    return out


def polygons(g):
    g = shapely.make_valid(g)
    return [p for p in shapely.get_parts(g) if p.geom_type == "Polygon" and p.area > 6] if g.geom_type != "Polygon" else ([g] if g.area > 6 else [])
