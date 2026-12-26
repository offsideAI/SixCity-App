import json, pathlib, pickle
import numpy as np
import pytest
from pipeline.sixcity import config, meshio, validate

ROOT = pathlib.Path(__file__).parents[2]


@pytest.fixture(scope="module")
def city():
    p = ROOT / "data/build/city.pkl"
    if not p.exists():
        pytest.skip("run make data first")
    return pickle.load(open(p, "rb"))


def test_union_station_is_the_origin():
    x, y = config.local(-79.3806, 43.6453)
    assert abs(x) < 60 and abs(y) < 60


def test_one_unit_is_one_metre():
    (x0, y0), (x1, y1) = config.local(-79.38, 43.65), config.local(-79.38, 43.66)
    assert np.hypot(x1 - x0, y1 - y0) == pytest.approx(1111, abs=2)


def test_tile_file_round_trip(tmp_path):
    b = meshio.Buf()
    b.quad((250, 0, 5), (260, 0, 5), (260, 10, 5), (250, 10, 5), (0, 0, 1))
    meshio.write_tile(tmp_path / "a.tile", dict(x=1, y=0), dict(near={"roof": b}), 250, 0)
    _, m = validate.read(tmp_path / "a.tile")
    p, t = m["near"]["p"], m["near"]["i"][0]
    assert p[:, 0].max() == 10 and (p[:, 1] == 5).all()      # local to the tile, y up
    assert np.cross(p[t[1]] - p[t[0]], p[t[2]] - p[t[0]])[1] > 0   # faces up in Unity's left-handed axes


def test_gap_check_sees_steps_and_holes():
    a = np.zeros(250)
    b = a.copy()
    b[:10], b[20:25] = 1, np.nan
    assert validate.gaps(a, b) == (10, 5) and validate.gaps(a, a) == (0, 0)


def test_mapped_buildings_survive(city):
    """Every sizeable building in the source map must stand in the city, or be skipped on purpose."""
    import shapely
    osm = pickle.load(open(ROOT / "data/build/osm.pkl", "rb"))
    over = json.loads((ROOT / "data/overrides.json").read_text())
    skip = {int(k) for k, v in json.loads((ROOT / "data/overrides.json").read_text()).items() if v.get("skip") and not k.startswith("parent:")}
    tree = shapely.STRtree([b["geom"] for b in city["buildings"]])
    area = config.region("boundary")
    lost = []
    for oid, t, g in osm["areas"]:
        if t.get("building", "no") == "no" or t.get("location") == "underground" or str(t.get("layer", "0")).startswith("-") or g.area < 400 or oid in skip or f"parent:{oid}" in over:
            continue
        if area.contains(g) and not len(tree.query(g, predicate="intersects")):
            lost.append((oid, t.get("name"), round(g.area)))
    assert not lost


def test_towers_stand_on_their_podiums(city):
    """A tower mapped as a small part of a wide podium was once dropped, leaving only the podium."""
    from shapely.geometry import Point
    for x, y, least in ((40, 428, 90), (120, 368, 100)):   # two stone towers at King and Bay
        assert max(b["h"] for b in city["buildings"] if b["geom"].distance(Point(x, y)) < 12) > least


def test_corrected_styles_are_kept(city):
    over = json.loads((ROOT / "data/overrides.json").read_text())
    want = {int(k): v["style"] for k, v in over.items() if v.get("style") and ":" not in k}
    wrong = {b["id"]: b["style"] for b in city["buildings"] if want.get(b["id"], b["style"]) != b["style"]}
    assert not wrong


def test_heights_are_plausible(city):
    h = np.array([b["h"] for b in city["buildings"]])
    assert h.min() > 2 and h.max() < 360
    assert all(b["base"] < b["h"] for b in city["buildings"])


def test_signs_are_generic():
    from pipeline.sixcity import signs
    assert len(signs.names()) >= 40 and len(signs.names()) <= 84


def test_parts_of_one_building_match(city):
    hall = {b["style"] for b in city["buildings"] if b["parent"] == 6233}
    assert hall == {"sandstone"}


def test_sloped_roof_follows_its_direction():
    from shapely.geometry import box
    from pipeline.sixcity.tile import top_at
    b = dict(h=10, rh=4, roof="skillion", rdir=90, geom=box(0, 0, 8, 8))   # faces east, so low in the east
    assert top_at(b, 0, 4) == 10 and top_at(b, 8, 4) == 6


def test_every_sound_the_game_plays_has_a_prompt():
    import re
    from pipeline.sixcity import sounds
    used = set()
    for f in (ROOT / "unity/Assets/SixCity/Runtime").rglob("*.cs"):
        for call in re.findall(r"\b(?:Play|Loop|Clip)\(([^;]*)\);", f.read_text()):
            used |= set(re.findall(r'"([a-z_]+)"', call))
    assert used == set(sounds.SOUNDS)
    assert all(0.5 <= s <= 30 for s, _, _ in sounds.SOUNDS.values())


def test_sound_is_saved_as_mono_wav(tmp_path, monkeypatch):
    import subprocess, wave
    from pipeline.sixcity import sounds
    monkeypatch.setattr(sounds, "OUT", tmp_path)
    tone = subprocess.run(["ffmpeg", "-v", "error", "-f", "lavfi", "-i", "sine=duration=1", "-c:a", "libopus", "-f", "ogg", "pipe:1"], capture_output=True, check=True).stdout
    sounds.save("horn", tone)
    with wave.open(str(tmp_path / "horn.wav")) as w:
        assert w.getnchannels() == 1 and w.getframerate() == 48000 and abs(w.getnframes() / 48000 - 1) < 0.05


def test_reflection_colours_match_the_styles():
    """Unity's palette is indexed by the order of FLOOR; a new style without a colour would reflect as plain grey."""
    from pipeline.sixcity.tile import FLOOR
    src = (ROOT / "unity/Assets/SixCity/Runtime/World/LightGrid.cs").read_text()
    block = src[src.index("palette ="):src.index("};", src.index("palette ="))]
    assert block.count("new(") == 16 and block.count("new(.5f, .5f, .5f, .3f)") == 15 - len(FLOOR)


def test_ponds_have_water():
    """Ponds above lake level were once holes that showed the lake far below."""
    for name in ("-1_3", "4_17"):
        mats = (ROOT / f"data/build/tiles/{name}_near.mats")
        if mats.exists():
            assert "pond" in mats.read_text().split(",")


def read_walks():
    """Walking paths as the game reads them from map.bytes, as (n, 2) arrays."""
    import struct
    b, at = (ROOT / "unity/Assets/Generated/Map/map.bytes").read_bytes(), 4
    def get(f):
        nonlocal at
        v = struct.unpack_from("<" + f, b, at)
        at += struct.calcsize("<" + f)
        return v
    def line():
        nonlocal at
        n = get("H")[0]
        q = np.frombuffer(b, "<f4", n * 3, at).reshape(-1, 3)
        at += n * 12
        return q[:, [0, 2]]
    assert get("I")[0] == 2
    for _ in range(get("I")[0]):
        n = get("H")[0]
        at += n
    for _ in range(get("I")[0]):
        get("iBBf"), line()
    for _ in range(get("I")[0]):
        get("i"), line()
    n = get("I")[0]
    at += n * struct.calcsize("<qiiiBB3f")
    line(), line(), line()
    n = get("I")[0]
    at += n * 12 + 12
    out = [line() for _ in range(get("I")[0])]
    assert at == len(b)
    return out


def test_people_can_only_walk_on_sidewalks(city):
    """People once cut across intersections. Every path must stay clear of every road and lie on a sidewalk."""
    import shapely
    if not (ROOT / "unity/Assets/Generated/Map/map.bytes").exists():
        pytest.skip("run make data first")
    walks = read_walks()
    assert sum(np.hypot(*np.diff(w, axis=0).T).sum() for w in walks) > 500_000
    assert all(np.allclose(w[0], w[-1]) for w in walks)
    segs = shapely.linestrings(np.concatenate([np.stack([w[:-1], w[1:]], 1) for w in walks]))
    road = shapely.buffer([p for k, p in city["road_area"] if not k.startswith("Highway")], 0)
    assert len(shapely.STRtree(road).query(segs, predicate="dwithin", distance=0.6)[0]) == 0
    walk = shapely.STRtree(shapely.buffer(city["walk_area"], .01))
    mid = shapely.centroid(segs)
    assert len(np.unique(walk.query(mid, predicate="intersects")[0])) == len(segs)


def test_a_surface_drawn_twice_is_found():
    from pipeline.sixcity.validate import doubles
    p = np.array([(0, 0, 0), (0, 0, 4), (4, 0, 0), (4, 0, 4)], "f4")
    sub = [dict(material="deck", start=0, count=9)]
    once, front, back = (0, 1, 2), (1, 2, 0), (0, 2, 1)
    assert doubles(dict(p=p, i=np.array([once, (1, 3, 2), back]), sub=sub)) == (0, set())
    assert doubles(dict(p=p, i=np.array([once, front, back]), sub=sub)) == (16, {"deck"})


def test_a_shared_wall_is_drawn_once():
    """A 30 m building inside a taller one, flush along the street, keeps only the wall the other does not draw."""
    from pipeline.sixcity import tile
    assert tile.pieces(10, 0, 30, [(0, 10, -.6, 50)]) == []
    assert tile.pieces(10, 0, 30, [(4, 10, -.6, 50)]) == [(0.0, 4, 0, None)]          # covered on one side
    assert tile.pieces(10, 0, 30, [(0, 10, 12, 50)]) == [(0.0, 10, 0, 12)]            # covered above 12 m
    assert tile.pieces(10, 0, 30, [(0, 10, 5, 12)]) == [(0.0, 10, 0, 5), (0.0, 10, 12, None)]
    assert tile.pieces(10, 0, 30, []) == [(0, 10, 0, None)]


def test_buildings_do_not_flicker(city):
    """Two walls in one place fight for the same pixels. Downtown must have next to none, and no building may be listed twice."""
    from pipeline import overlap
    ids = [(b["id"], b["geom"].wkb) for b in city["buildings"]]
    assert len(ids) == len(set(ids))
    for x in range(-3, 3):
        for y in range(-2, 4):
            p = ROOT / f"data/build/tiles/{x}_{y}.tile"
            if p.exists():
                _, total, worst = overlap.scan((p, "far"))
                assert sum(total.values()) < 120, (p.stem, worst)


def test_night_lights_sit_on_their_poles():
    """The night file holds one head for every lamp in the tiles, reaching over the road from its pole."""
    import struct
    from pipeline.sixcity import lights
    b = (ROOT / "unity/Assets/Generated/Map/lights.bytes").read_bytes()
    _, x0, z0, step, w, h = struct.unpack_from("<ifffii", b, 4)
    at = 28 + w * h * 2
    lamps, signals, beacons = struct.unpack_from("<iii", b, at)
    heads = np.frombuffer(b, "<f4", offset=at + 12).reshape(-1, 3)
    assert len(heads) == lamps + signals + beacons and lamps > 13000 and beacons > 100
    poles = [i for f in sorted((ROOT / "data/tiles").glob("*.json")) for p in json.loads(f.read_text())["props"] if p["kind"] == "lamp" for i in p["items"]]
    assert len(poles) == lamps
    d = heads[:lamps] - np.array(poles)[:, :3]
    assert np.allclose(np.hypot(d[:, 0], d[:, 2]), lights.LAMP[0], atol=.01) and np.allclose(d[:, 1], lights.LAMP[1], atol=.01)
    land = np.frombuffer(b, "<f2", w * h, 28).reshape(h, w)
    under = land[((heads[:lamps, 2] - z0) / step).astype(int), ((heads[:lamps, 0] - x0) / step).astype(int)]
    assert np.median(np.abs(heads[:lamps, 1] - under - lights.LAMP[1])) < .5
