"""Shared constants. One unit is one metre; the origin is Union Station in EPSG:32617."""
import json, pathlib
from pyproj import Transformer
from shapely.geometry import shape
from shapely.ops import transform

ROOT = pathlib.Path(__file__).resolve().parents[2]
RAW, BUILD, DATA = ROOT / "data/raw", ROOT / "data/build", ROOT / "data"
CRS, TILE = "EPSG:32617", 250
ORIGIN_LONLAT = (-79.38060, 43.64530)
TO_UTM = Transformer.from_crs(4326, CRS, always_xy=True)
OX, OY = (round(c) for c in TO_UTM.transform(*ORIGIN_LONLAT))
OZ = 76.0  # metres above sea level at game height zero: just above the lake


def local(lon, lat):
    x, y = TO_UTM.transform(lon, lat)
    return x - OX, y - OY


def region(name):
    """A polygon from data/<name>.geojson in local metres."""
    g = shape(json.loads((DATA / f"{name}.geojson").read_text())["features"][0]["geometry"])
    return transform(lambda x, y: local(x, y), g)
