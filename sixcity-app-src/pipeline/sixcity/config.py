"""Shared constants. One unit is one metre. Each city has its own origin and UTM zone; SIXCITY_CITY picks the city, Toronto by default."""
import json, os, pathlib
from pyproj import Transformer
from shapely.geometry import shape
from shapely.ops import transform

ROOT = pathlib.Path(__file__).resolve().parents[2]
CITY, TILE = (os.environ.get("SIXCITY_CITY") or "toronto"), 250
# crs, origin (lon, lat), metres above sea level at game height zero, OSM extract, OSM window (west, south, east, north)
CITIES = {
    "toronto": ("EPSG:32617", (-79.38060, 43.64530), 76.0, "ontario-261223.osm.pbf", (-79.425, 43.622, -79.340, 43.722)),
    # Beside the piers at Fisherman's Wharf, at Jefferson and Taylor Street. Height zero is just above the bay.
    "sanfrancisco": ("EPSG:32610", (-122.41560, 37.80830), 0.0, "norcal-261225.osm.pbf", (-122.500, 37.745, -122.365, 37.845)),
}
CRS, ORIGIN_LONLAT, OZ, EXTRACT, WINDOW = CITIES[CITY]
HOME = CITY == "toronto"
# Toronto came first and keeps its folders; every other city has its own inside them.
DATA = ROOT / "data" if HOME else ROOT / "data" / CITY
BUILD = ROOT / "data/build" if HOME else ROOT / "data/build" / CITY
RAW = ROOT / "data/raw" if HOME else ROOT / "data/raw" / CITY
GENERATED = ROOT / "unity/Assets/Generated" if HOME else ROOT / "unity/Assets/Generated" / CITY
TO_UTM = Transformer.from_crs(4326, CRS, always_xy=True)
OX, OY = (round(c) for c in TO_UTM.transform(*ORIGIN_LONLAT))


def local(lon, lat):
    x, y = TO_UTM.transform(lon, lat)
    return x - OX, y - OY


def region(name):
    """A polygon from data/<name>.geojson in local metres."""
    g = shape(json.loads((DATA / f"{name}.geojson").read_text())["features"][0]["geometry"])
    return transform(lambda x, y: local(x, y), g)
