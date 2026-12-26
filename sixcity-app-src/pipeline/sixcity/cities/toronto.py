"""Toronto: City of Toronto open data, the lake to the south, the King streetcar."""
import math
import numpy as np
import shapely
from ..config import BUILD, RAW
from ..layers import city_layer, polygons

# Real names are kept only for parks, squares, public libraries and these landmarks. Everything else is generic.
LANDMARKS = {"CN Tower", "Royal Ontario Museum", "Toronto Railway Museum", "Mackenzie House", "George Brown House", "Allan Gardens Conservatory", "Toronto City Hall",
             "Harbourfront Centre", "Nathan Phillips Square", "Distillery District", "Evergreen Brick Works", "Simcoe Wave Deck", "Rees Wave Deck",
             "Riverdale Farm", "Toronto Reference Library", "The Yorkville Rock", "St. Lawrence Market", "Aquarium", "Hart House Theatre"}
SPONSORED = {r"rogers centre": "Stadium", r"scotiabank arena": "Arena", r"meridian hall": "Concert Hall", r"roy thomson hall": "Concert Hall",
             r"ripley": "Aquarium", r"coca.?cola|budweiser|bmo|td |rbc|cibc|scotia|rogers|bell |sony|telus|manulife|ed mirvish|princess of wales|royal alexandra|elgin": None}
LIBRARY = "Toronto Public Library"
OVERHEAD_WIRE = True
# Hand-modelled landmarks: anchor in local metres, and the mapped outlines the model is built on.
LANDMARK_PARTS = {
    "city_hall": ((-289, 905), dict(east=55535088, east_glass=1927008684, west=55535086, west_glass=1927008682, saucer=55535090)),
    "union_columns": ((-6, 8), dict(loggia=1902656662)),
    "old_city_hall_clock": ((-108, 774), dict(tower=1939387196)),
    "flatiron_cone": ((498, 352), dict(body=601768428)),
}

TURN = math.radians(17)  # the street grid is turned 17 degrees from true north
# Passport pages as (west, south, east, north) in the turned street grid, read off the real street crossings.
# Spadina -1110, University -290, Bay 90, Yonge 320, Church 610, Jarvis 827, Sherbourne 1140, Parliament 1563, Cherry 1965.
HOODS = [
    ("Harbourfront", -1250, -1500, 2300, -70), ("Financial District", -290, -70, 330, 733), ("Entertainment District", -1250, -70, -290, 1190),
    ("St. Lawrence and Old Town", 330, -70, 1500, 733), ("Distillery District", 1500, -70, 2700, 560), ("Yonge–Dundas", -290, 733, 827, 1770),
    ("Queen’s Park and the university", -1250, 1190, 64, 2800), ("Church–Wellesley", 64, 1770, 1140, 2800), ("Yorkville", -1300, 2800, 420, 3420),
    ("Summerhill", -1300, 3420, 420, 4420), ("Yonge–St. Clair", -1300, 4420, 640, 5300), ("Davisville", -1300, 5300, 2700, 6480),
    ("Yonge–Eglinton", -1300, 6480, 2700, 7600), ("Regent Park", 827, 733, 2700, 1515), ("Cabbagetown", 827, 1515, 2700, 2800),
    ("Rosedale", 420, 2800, 2700, 4100), ("Moore Park", 420, 4100, 2700, 5300)]
PICTURE = (2048, 4096)
SEAWALL = False
FOG = False


def shapes():
    from ..gamemap import turned
    return [(n, shapely.Polygon([turned(*q) for q in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))])) for n, x0, y0, x1, y1 in HOODS]


def ground_points(area):
    """The city's 2023 LiDAR triangles, as points in metres above sea level."""
    tin = city_layer(BUILD / "raw/triangular-irregular-network/2023_TIN.shp", area, columns=["Avg_Elev"])
    return shapely.get_coordinates(tin.geometry.values, include_z=True)


def masses(area):
    """Measured building shapes: outlines, heights in metres, and which complex each belongs to."""
    mass = city_layer(BUILD / "raw/3dmassingshapefile_2026_wgs84/3DMassingShapefile_2026_WGS84.shp", area, columns=["buildingid", "bldgheight"])
    mass = mass[mass.bldgheight.astype(float) > 2]
    return shapely.force_2d(mass.geometry.values), mass.bldgheight.astype(float).values, mass.buildingid.values


def core(x, y):
    """Where the towers are glass and stone."""
    return -450 < x < 750 and -150 < y < 1100


def style(b):
    """The shared rules were written for Toronto."""
    return None


def bay(area):
    """The harbour is mapped as water already."""
    return []


def elevated(kind, p):
    """The Gardiner Expressway stands on columns here, with ground below."""
    return kind.startswith("Highway") and -1500 < p.centroid.y < 900


def layers(osm, area, blds, water):
    edge = city_layer(RAW / "edge-of-roadway-4326.gpkg", area)
    walk = city_layer(RAW / "sidewalks-4326.gpkg", area)
    tr = city_layer(BUILD / "raw/tree_wgs84/TOPO_TREE_WGS84.shp", area, columns=["DERIVED_HE"])
    bikes = city_layer(RAW / "street-furniture-bicycle-parking-data-4326.gpkg", area, columns=["ASSETTYPE"])
    xy = shapely.get_coordinates(tr.geometry.values)
    return dict(
        road_area=[(k, p) for k, g in zip(edge.SUBTYPE_DESC, edge.geometry.values) for p in polygons(shapely.force_2d(g))],
        walk_area=[p for g in walk.geometry.values for p in polygons(shapely.force_2d(g))],
        trees=np.column_stack([xy, np.nan_to_num(tr.DERIVED_HE.astype(float).values, nan=7)]).astype("f4"),
        bikes=shapely.get_coordinates(bikes.geometry.values).astype("f4"))


def tram(tracks, shortest, turnback):
    """The King streetcar, there and back."""
    a, b = (-1095, 20), (1500, 860)
    east = shortest([t["geom"] for t in tracks], a, b)
    return east, shortest([t["geom"] for t in tracks], (b[0], b[1] + 6), (a[0], a[1] + 6), set(east[8:-8]))


def guide(leg):
    """The first drive: from Union Station up Bay Street to City Hall."""
    return [(62.3, 60.8), (107, 75)] + leg("Bay Street", (114, 94), (-106, 730)) + leg("Queen Street West", (-106, 730), (-168, 712))[1:]
