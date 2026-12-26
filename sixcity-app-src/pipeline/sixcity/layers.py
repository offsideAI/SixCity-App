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


def polygons(g):
    g = shapely.make_valid(g)
    return [p for p in shapely.get_parts(g) if p.geom_type == "Polygon" and p.area > 6] if g.geom_type != "Polygon" else ([g] if g.area > 6 else [])
