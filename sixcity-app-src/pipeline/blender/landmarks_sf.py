"""San Francisco's landmarks. Usage: blender -b -P landmarks_sf.py -- <out folder> [names].

Bridges run along +y with their south or west tower at the origin and heights above the water.
Everything else stands at the origin with heights above local ground."""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import Model, export, lathe, reset, tube

OUT = pathlib.Path(sys.argv[sys.argv.index("--") + 1])
ONLY = sys.argv[sys.argv.index("--") + 2:]


def beam(m, a, b, w, mat, h=None):
    """A straight member of rectangular section between two points."""
    d = [q - p for p, q in zip(a, b)]
    L = math.sqrt(sum(c * c for c in d))
    if L < .01:
        return
    d = [c / L for c in d]
    s = (-d[1], d[0], 0) if abs(d[2]) < .99 else (1, 0, 0)
    n = math.hypot(*s[:2]) or 1
    s = tuple(c / n for c in s)
    t = (d[1] * s[2] - d[2] * s[1], d[2] * s[0] - d[0] * s[2], d[0] * s[1] - d[1] * s[0])
    h = h or w
    v = [tuple(p[k] + s[k] * i * w / 2 + t[k] * j * h / 2 for k in range(3)) for p in (a, b) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    m.add((v, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (3, 2, 1, 0), (4, 5, 6, 7)]), mat)


def deck(m, ys, z, half, road, mat, rail):
    """Roadway, kerbs and railings. z(y) is the height of the road surface."""
    def ribbon(x0, x1, lift, mt, turn=False):
        v = [(x, y, z(y) + lift) for y in ys for x in (x0, x1)]
        f = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(ys) - 1)]
        m.add((v, [q[::-1] for q in f] if turn else f), mt)
    ribbon(-road, road, 0, "asphalt")
    for s in (-1, 1):
        a, b = sorted((s * road, s * half))
        ribbon(a, b, .2, "lm_concrete")
        v = [(s * road, y, z(y) + k) for y in ys for k in (0, .2)]
        m.add((v, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(ys) - 1)]), "lm_concrete")
    ribbon(-half, half, -.9, mat, True)
    for s in (-1, 1):
        v = [(s * half, y, z(y) + k) for y in ys for k in (-.9, .2)]
        m.add((v, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(ys) - 1)]), mat)
        for y0, y1 in zip(ys, ys[1:]):
            for x in (s * (half - .15), s * (road + .25)):
                beam(m, (x, y0, z(y0) + 1.35), (x, y1, z(y1) + 1.35), .14, rail)
                beam(m, (x, y0, z(y0) + .8), (x, y1, z(y1) + .8), .08, rail)
                beam(m, (x, y0, z(y0) + .2), (x, y0, z(y0) + 1.35), .12, rail)


def suspension(name, main, side, top, z, half, road, truss, mat, tower, before, after, light):
    """Two towers, two cables, hangers, a stiffening truss and the road, which runs on past both ends."""
    m = Model(name)
    step = 15.24
    n0, n1 = int(before / step), int((main + after) / step)
    ys = [i * step for i in range(-n0, n1 + 1)]
    deck(m, ys, z, half, road, mat, mat)
    for y in ys[::2]:  # lane marks
        for x in (-road / 3, 0, road / 3):
            m.add(([(x - .07, y, z(y) + .02), (x + .07, y, z(y) + .02), (x + .07, y + 6, z(y + 6) + .02), (x - .07, y + 6, z(y + 6) + .02)], [(0, 1, 2, 3)]), "lm_white")
    ends = (-side, main + side)
    low = z(main / 2) + 4
    def cable(y):
        if 0 <= y <= main:
            return low + (top - low) * (2 * y / main - 1) ** 2
        u = -y / side if y < 0 else (y - main) / side
        e = z(ends[0] if y < 0 else ends[1]) + 1.5
        return top + (e - top) * u - (top - e) * .28 * 4 * u * (1 - u) * .5
    for s in (-1, 1):
        x = s * (half - .1)
        k = 96
        m.add(tube([(x, ends[0] + (ends[1] - ends[0]) * i / k, cable(ends[0] + (ends[1] - ends[0]) * i / k)) for i in range(k + 1)], .5, 8), mat, True)
        for y in ys:
            if ends[0] < y < ends[1] and min(abs(y), abs(y - main)) > 5 and cable(y) - z(y) > 1.6:
                beam(m, (x, y, z(y)), (x, y, cable(y)), .16, mat)
        for i, (y0, y1) in enumerate(zip(ys, ys[1:])):
            if not ends[0] - 1 <= y0 < ends[1]:
                continue
            a, b = z(y0) - 1, z(y1) - 1
            beam(m, (x, y0, a), (x, y1, b), .8, mat)
            beam(m, (x, y0, a - truss), (x, y1, b - truss), .8, mat)
            ym, am = (y0 + y1) / 2, (a + b) / 2
            beam(m, (x, y0, a), (x, y0, a - truss), .42, mat)
            beam(m, (x, ym, am), (x, ym, am - truss), .36, mat)
            beam(m, (x, y0, a - truss), (x, ym, am), .4, mat)
            beam(m, (x, ym, am), (x, y1, b - truss), .4, mat)
    for y in ys:
        if ends[0] - 1 <= y <= ends[1] + 1:
            beam(m, (-half, y, z(y) - 1 - truss), (half, y, z(y) - 1 - truss), .5, mat)
            beam(m, (-half, y, z(y) - 1.4), (half, y, z(y) - 1.4), .6, mat, 1.2)
        elif y < 0 or y > main:  # approach viaduct on steel bents
            if int(round(y / step)) % 3 == 0:
                for s in (-1, 1):
                    beam(m, (s * half * .75, y, z(y) - 1), (s * half * .9, y, -3), 1.1, mat)
                    beam(m, (s * half * .82, y, z(y) * .5), (-s * half * .75, y, z(y) - 2), .4, mat)
                beam(m, (-half, y, z(y) - 1.6), (half, y, z(y) - 1.6), 1, mat, 1.6)
    for y in (0, main):
        tower(m, y, top, z(y), half, mat)
        m.add(lathe([(0, -3), (17, -3), (17, 9), (15.5, 10), (0, 10)], 24), "lm_concrete") if y == 0 else m.add(([(p[0], p[1] + y, p[2]) for p in lathe([(0, -3), (17, -3), (17, 9), (15.5, 10), (0, 10)], 24)[0]], lathe([(0, 0)] * 5, 24)[1]), "lm_concrete")
        m.add(([(p[0], p[1] + y, p[2]) for p in lathe([(0, top + 2), (.7, top + 2), (.7, top + 3.4), (0, top + 3.6)], 8)[0]], lathe([(0, 0)] * 4, 8)[1]), "lm_beacon")
    for i, y in enumerate(ys):
        if i % 3 == 0:
            for s in (-1, 1):
                x = s * (road + .6)
                beam(m, (x, y + 7, z(y)), (x, y + 7, z(y) + 8), .2, mat)
                beam(m, (x, y + 7, z(y) + 8), (x - s * 1.8, y + 7, z(y) + 8.2), .16, mat)
                m.box((x - s * 1.8, y + 7, z(y) + 8.0), (.8, .4, .24), light)
    return m


def deco_tower(m, y, top, road, half, mat):
    """Stepped legs that narrow as they rise, with ribbed portal struts above the road and cross-bracing below it."""
    x = half - .1
    stages = [(10, 58, 9.8, 16.4), (58, road + 38, 8.8, 14.6), (road + 38, road + 80, 7.9, 12.6), (road + 80, road + 118, 7.0, 10.8), (road + 118, top, 6.2, 9.2)]
    for s in (-1, 1):
        for z0, z1, w, d in stages:
            m.box((s * x, y, (z0 + z1) / 2), (w * .72, d * .72, z1 - z0), mat, .15)
            for kx in (-1, 0, 1):  # fluted corners
                m.box((s * x + kx * w * .26, y, (z0 + z1) / 2 - .6), (w * .2, d * .86, z1 - z0 - 1.2), mat)
            m.box((s * x, y, (z0 + z1) / 2 - .9), (w * .86, d * .5, z1 - z0 - 1.8), mat)
        m.box((s * x, y, top + .8), (5.4, 7.6, 1.8), mat, .3)
    inner = x - 2.6
    for zc, h in ((road + 36, 9.5), (road + 78, 8.5), (road + 116, 7.5), (top - 5.5, 9.5)):
        m.box((0, y, zc), (2 * inner, 4.4, h), mat)
        for k in range(-7, 8):
            m.box((k * inner / 8, y, zc), (.5, 5.2, h * .82), mat)
        m.box((0, y, zc + h / 2), (2 * inner, 5.6, .9), mat)
        m.box((0, y, zc - h / 2), (2 * inner, 5.6, .9), mat)
        for s in (-1, 1):  # stepped brackets
            for i in range(4):
                m.box((s * (inner - .7 - i * 1.1), y, zc - h / 2 - 2.6 + i * .75), (1.1, 4.4, 5.2 - i * 1.5), mat)
    zs = [12, 34, road - 11]
    for z0, z1 in zip(zs, zs[1:]):
        beam(m, (-x, y, z0), (x, y, z1), 2, mat)
        beam(m, (x, y, z0), (-x, y, z1), 2, mat)
        beam(m, (-x, y, z1), (x, y, z1), 2.6, mat)


def steel_tower(m, y, top, road, half, mat):
    """Plain tapering legs with X bracing all the way up."""
    x0, x1 = half + 1, half - 1
    at = lambda z: x0 + (x1 - x0) * z / top
    for s in (-1, 1):
        beam(m, (s * at(8), y, 8), (s * at(top), y, top), 4.2, mat, 6.4)
        m.box((s * at(top), y, top + .6), (5, 7, 1.6), mat, .2)
    zs = [12, road - 12]
    for z0, z1 in zip(zs, zs[1:]):
        beam(m, (-at(z0), y, z0), (at(z1), y, z1), 1.7, mat)
        beam(m, (at(z0), y, z0), (-at(z1), y, z1), 1.7, mat)
    zs = [road + 12 + (top - road - 15) * i / 3 for i in range(4)]
    for i, z0 in enumerate(zs):
        beam(m, (-at(z0), y, z0), (at(z0), y, z0), 2.4, mat, 3.2)
        if i < 3:
            z1 = zs[i + 1]
            beam(m, (-at(z0), y, z0), (at(z1), y, z1), 1.5, mat)
            beam(m, (at(z0), y, z0), (-at(z1), y, z1), 1.5, mat)


def golden_gate():
    # The road is highest in the middle. It leaves the south side span level with the bluff.
    def z(y):
        return 75.5 - 9.5 * ((y - 640) / 983) ** 2 if -343 <= y <= 1623 else 66 - min((-343 - y) if y < 0 else (y - 1623), 420) * .006
    return suspension("golden_gate", 1280, 343, 227, z, 13.7, 9.6, 7.6, "lm_orange", deco_tower, 700, 760, "lm_lamp")


def bay_bridge():
    """The nearer of the two suspension spans to the east, a double-deck road between grey steel towers."""
    z = lambda y: 72 - 8 * ((y - 352) / 704) ** 2 if y < 1056 else 64
    return suspension("bay_bridge", 704, 352, 158, z, 10.2, 8.8, 9.2, "lm_steel", steel_tower, 700, 1500, "lm_lamp")


def pyramid():
    """A slender four-sided tower with two wings near the top and a louvred spire."""
    m, H, base = Model("pyramid"), 260.0, 22.5
    r = lambda z: base * (1 - z / H * .985)
    for k in range(20):  # leaning legs round an open ground floor
        s, i = k // 5, k % 5
        a, u = s * math.pi / 2, (i - 2) / 2.25
        c, sn = math.cos(a), math.sin(a)
        pt = lambda out, along, z: (c * out - sn * along, sn * out + c * along, z)
        for d in (-1, 1):
            beam(m, pt(base + 1.8, u * base + d * 2.2, -1), pt(r(11) + .2, u * r(11), 11), 1.1, "lm_white")
    m.box((0, 0, 5), (base * 1.5, base * 1.5, 12), "lm_glass")
    floors = [11 + 4.0 * i for i in range(int((212 - 11) / 4) + 1)]
    for z0 in floors:
        z1 = z0 + 4
        for lo, hi, off, mat in ((z0, z0 + 2.15, .16, "lm_white"), (z0 + 2.15, z1, -.12, "lm_glass")):
            v = [(sx * (r(q) + off), sy * (r(q) + off), q) for q in (lo, hi) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            m.add((v, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7), (3, 2, 1, 0)]), mat)
        n = max(int(r(z0) / 1.7), 1)
        for i in range(-n, n + 1):
            for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                w = r(z0 + 3.1) + .02
                p = i / max(n, 1) * (w - .4)
                m.box((sx * w + (p if sy else 0), sy * w + (p if sx else 0), z0 + 3.07), (.5 if sy else .5, .5, 1.95), "lm_white")
    v = [(sx * r(q), sy * r(q), q) for q in (212, H) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    m.add((v, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)]), "lm_metal")
    for i in range(24):
        q = 213 + i * 1.9
        w = r(q) + .12
        m.box((0, 0, q), (2 * w, 2 * w, .35), "lm_white")
    for s in (-1, 1):  # wings: a lift shaft and a stair
        a, b = r(118), r(196)
        v = [(s * (a - 1), -3.4, 118), (s * (a - 1), 3.4, 118), (s * (r(196) - .5), 3.4, 196), (s * (r(196) - .5), -3.4, 196), (s * (a + .4), -3.4, 118), (s * (a + .4), 3.4, 118), (s * (b + 6.8), 3.4, 196), (s * (b + 6.8), -3.4, 196)]
        m.add((v, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]), "lm_white")
    m.add(lathe([(0, H - .5), (.8, H - .5), (.8, H + .8), (0, H + 1)], 8), "lm_beacon")
    return m


def coit_tower():
    """A fluted concrete column on a square base with an arcade at the top."""
    m = Model("coit_tower")
    m.box((0, 0, 3.2), (21, 21, 8.4), "lm_white", .1)
    m.box((0, 0, 7.8), (18.5, 18.5, 1.2), "lm_white", .1)
    for s, a in ((-1, 0), (1, 0), (-1, 1), (1, 1)):
        for i in range(-2, 3):
            c = (s * 10.52, i * 3.4) if a else (i * 3.4, s * 10.52)
            m.box((*c, 3.6), (.12, 1.5, 4.2) if a else (1.5, .12, 4.2), "lm_dark")
    n = 24
    ring = lambda q, r: [(math.cos((k + (.5 if e else 0)) * math.tau / n) * (r if not e else r - .42), math.sin((k + (.5 if e else 0)) * math.tau / n) * (r if not e else r - .42), q) for k in range(n) for e in (0, 1)]
    zs = [(8, 5.6), (46, 5.25)]
    v = [p for q, r in zs for p in ring(q, r)]
    m.add((v, [(i, (i + 1) % (2 * n), (i + 1) % (2 * n) + 2 * n, i + 2 * n) for i in range(2 * n)]), "lm_white")
    m.add(lathe([(5.25, 46), (5.7, 46.4), (5.7, 47.6), (4.7, 47.6)], 48), "lm_white")
    m.add(lathe([(4.3, 47.6), (4.3, 57.5)], 32), "lm_dark")
    for k in range(12):
        a = k * math.tau / 12
        m.box((math.cos(a) * 5.05, math.sin(a) * 5.05, 51.6), (1.1, 1.25, 8), "lm_white", 0, (0, 0, a))
    m.add(lathe([(4.6, 55), (5.6, 55), (5.6, 58), (5.1, 58.4), (5.1, 59.2), (4.4, 59.2), (4.4, 62.5), (4.0, 62.9), (4.0, 64), (0, 64)], 48), "lm_white")
    for k in range(16):
        a = k * math.tau / 16
        m.box((math.cos(a) * 4.42, math.sin(a) * 4.42, 61), (.12, .8, 1.9), "lm_dark", 0, (0, 0, a))
    return m


def ferry_clock():
    """The clock tower only; the long market hall below it is a mapped building."""
    m = Model("ferry_clock")
    m.box((0, 0, 18), (10.4, 10.4, 40), "lm_stone", .12)
    for s in (-1, 1):
        for i in (-1, 0, 1):
            for q in (22, 27, 32):
                m.box((i * 2.6, s * 5.22, q), (1.1, .12, 2.8), "lm_dark")
                m.box((s * 5.22, i * 2.6, q), (.12, 1.1, 2.8), "lm_dark")
    m.box((0, 0, 38.6), (11.6, 11.6, 1.2), "lm_stone", .1)
    m.box((0, 0, 43), (9.8, 9.8, 8), "lm_stone", .1)
    m.box((0, 0, 47.4), (11, 11, 1), "lm_stone", .1)
    for s, axis in ((-1, 0), (1, 0), (-1, 1), (1, 1)):
        def at(u, h, o):
            return (u, s * o, 43 + h) if not axis else (s * o, u, 43 + h)
        k = 40
        for rad, o, mat in ((3.45, 5.0, "lm_stone"), (3.1, 5.08, "lm_white")):
            m.add(([at(math.cos(i * math.tau / k) * rad, math.sin(i * math.tau / k) * rad, o) for i in range(k)], [tuple(range(k))]), mat)
        for i in range(12):
            a = i * math.tau / 12
            beam(m, at(math.cos(a) * 2.4, math.sin(a) * 2.4, 5.14), at(math.cos(a) * 2.9, math.sin(a) * 2.9, 5.14), .2, "lm_dark")
        beam(m, at(0, 0, 5.18), at(-1.3, 1.1, 5.18), .28, "lm_dark")
        beam(m, at(0, 0, 5.18), at(.9, 2.3, 5.18), .2, "lm_dark")
    for z0, w, h in ((48, 8.2, 8), (57, 6.4, 5.5)):  # open belfries
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.box((sx * w * .42, sy * w * .42, z0 + h / 2), (w * .16, w * .16, h), "lm_stone")
        for i in (-1, 1):
            m.box((i * w * .14, w * .42, z0 + h / 2), (.5, .5, h), "lm_stone")
            m.box((i * w * .14, -w * .42, z0 + h / 2), (.5, .5, h), "lm_stone")
            m.box((w * .42, i * w * .14, z0 + h / 2), (.5, .5, h), "lm_stone")
            m.box((-w * .42, i * w * .14, z0 + h / 2), (.5, .5, h), "lm_stone")
        m.box((0, 0, z0 + h / 2), (w * .5, w * .5, h), "lm_dark")
        m.box((0, 0, z0 + h + .5), (w * 1.1, w * 1.1, 1), "lm_stone", .1)
    m.add(lathe([(2.9, 63.4), (2.9, 66.4), (3.2, 66.6), (2.6, 68.4), (1.5, 69.8), (.8, 70.3), (.8, 72), (.12, 72.4), (.1, 80), (0, 80)], 24), "lm_stone", True)
    return m


def fine_arts():
    """An open domed rotunda with eight piers, paired columns and a curved colonnade behind it."""
    m = Model("fine_arts")
    R = 19.5
    for k in range(8):
        a = (k + .5) * math.tau / 8
        c, s = math.cos(a), math.sin(a)
        m.box((c * (R - 2.2), s * (R - 2.2), 11), (5.4, 6.2, 24), "lm_ochre", .1, (0, 0, a))
        for d in (-1, 1):
            x, y = c * (R + 1.9) - s * d * 2.6, s * (R + 1.9) + c * d * 2.6
            m.add(([(p[0] + x, p[1] + y, p[2]) for p in lathe([(1.25, -1), (1.25, 1), (1, 1.3), (.95, 8), (.8, 18.6), (1.25, 20.4), (1.25, 21)], 16)[0]], lathe([(0, 0)] * 7, 16)[1]), "lm_rose", True)
        m.box((c * (R + 1.2), s * (R + 1.2), 22.6), (5.6, 8.4, 3.2), "lm_ochre", .1, (0, 0, a))
        # arches between the piers
        b = k * math.tau / 8
        for i in range(9):
            t = math.pi * (i + .5) / 9
            u, h = math.cos(t) * 5.2, 15 + math.sin(t) * 5.2
            m.box((math.cos(b) * (R - 2.6) - math.sin(b) * u, math.sin(b) * (R - 2.6) + math.cos(b) * u, h + 1.2 + (22 - h) / 2), (3.6, 1.95, max(22 - h, .5) + 1), "lm_ochre", 0, (0, 0, b))
    m.add(lathe([(R - 5, 22), (R + 2.6, 22), (R + 3, 23.4), (R + 3, 25.4), (R + .6, 25.8), (R + .6, 31.6), (R + 1.4, 32), (R + 1.4, 33), (R - 1.4, 33.4), (R - 1.4, 35.4)], 8), "lm_ochre")
    dome = [(17.6 * math.cos(t), 35.2 + 13.6 * math.sin(t)) for t in [i * math.pi / 2 / 12 for i in range(13)]]
    m.add(lathe([(18.1, 34), *dome[:-1], (0, 48.8)], 48), "lm_terracotta", True)
    m.add(lathe([(16.6 * math.cos(t), 32 + 12 * math.sin(t)) for t in [i * math.pi / 2 / 8 for i in range(9)]], 32), "lm_ochre", True)
    for i in range(-15, 16):  # the colonnade curves round behind
        a = math.pi + i * .052
        for r in (62, 70):
            x, y = 14 + math.cos(a) * r, math.sin(a) * r
            if abs(i) > 2:
                m.add(([(p[0] + x, p[1] + y, p[2]) for p in lathe([(1.05, -1), (1.05, .8), (.82, 1.1), (.7, 13), (1.05, 14.2), (1.05, 14.8)], 12)[0]], lathe([(0, 0)] * 6, 12)[1]), "lm_rose", True)
        if abs(i) > 2:
            m.box((14 + math.cos(a) * 66, math.sin(a) * 66, 15.9), (10.6, 3.8, 2.2), "lm_ochre", 0, (0, 0, a))
        if abs(i) % 4 == 3:
            m.box((14 + math.cos(a) * 66, math.sin(a) * 66, 18.6), (6, 3.6, 3.6), "lm_ochre", .1, (0, 0, a))
    return m


def round_tower():
    """The tallest tower: a rounded glass shaft that narrows towards a perforated crown."""
    m, H = Model("round_tower"), 326.0
    def ring(z, off=0):
        t = max(z - 60, 0) / (H - 60)
        w = 25.5 - 8.5 * t ** 1.7 + off
        return [(math.copysign(abs(math.cos(a)) ** .62, math.cos(a)) * w, math.copysign(abs(math.sin(a)) ** .62, math.sin(a)) * w, z) for a in [k * math.tau / 56 for k in range(56)]]
    n, z = 56, 0.0
    band = lambda z0, z1, o, mat: m.add((ring(z0, o) + ring(z1, o), [(k, (k + 1) % n, (k + 1) % n + n, k + n) for k in range(n)]), mat, True)
    band(-2, 9, -2, "lm_glass")
    z = 9
    while z < H - 34:
        band(z, z + .9, .32, "lm_metal")
        m.add((ring(z + .9, .32) + ring(z + .9, 0), [(k, (k + 1) % n, (k + 1) % n + n, k + n) for k in range(n)]), "lm_metal")
        band(z + .9, z + 4.4, 0, "lm_glass")
        z += 4.4
    while z < H:
        band(z, z + 1.1, .2, "lm_metal")
        band(z + 1.1, z + 2.2, -.4, "lm_lamp")
        z += 2.2
    m.add((ring(H - 1, -.2), [tuple(range(n))]), "lm_metal")
    for k in range(0, n, 2):
        for a, b in ((9, 60), (60, 130), (130, 200), (200, 260), (260, H - 1)):
            beam(m, ring(a, .3)[k], ring(b, .3)[k], .22, "lm_metal")
    return m


def antenna():
    """The red and white mast on the hills to the south-west: three legs that pinch at the waist and end in prongs."""
    m, z = Model("antenna"), [0, 57, 100, 150, 187, 232, 298]
    r = [27, 17, 11, 9.5, 12, 15, 15]
    leg = lambda k, i: (math.cos(k * math.tau / 3) * r[i], math.sin(k * math.tau / 3) * r[i], z[i])
    for k in range(3):
        for i in range(6):
            a, b = leg(k, i), leg(k, i + 1)
            for q in range(4):  # painted in bands
                p0, p1 = (tuple(a[c] + (b[c] - a[c]) * t for c in range(3)) for t in (q / 4, (q + 1) / 4))
                beam(m, p0, p1, 2.4 if i < 5 else 1.4, "lm_orange" if (q + i) % 2 else "lm_white")
            if i < 5:
                beam(m, leg(k, i + 1), leg((k + 1) % 3, i + 1), 1.5, "lm_white", 2.4)
                beam(m, a, leg((k + 1) % 3, i + 1), .5, "lm_steel")
        m.add(([(p[0] + leg(k, 6)[0], p[1] + leg(k, 6)[1], p[2]) for p in lathe([(0, 298), (.7, 298), (.7, 299.4), (0, 299.6)], 8)[0]], lathe([(0, 0)] * 4, 8)[1]), "lm_beacon")
    return m


def island():
    """The rock in the bay with its old prison and lighthouse, mostly a shape in the fog."""
    m = Model("island")
    k = 40
    def ring(z, a, b, q):
        return [(math.cos(t) * a * (1 + .09 * math.sin(3 * t + q)), math.sin(t) * b * (1 + .12 * math.cos(2 * t + q)), z + .8 * math.sin(5 * t + q)) for t in [i * math.tau / k for i in range(k)]]
    rows = [ring(-3, 262, 86, 0), ring(9, 246, 74, .3), ring(22, 205, 58, .5), ring(33, 150, 42, .8), ring(38, 120, 32, 1)]
    m.add(([p for r in rows for p in r], [(j * k + i, j * k + (i + 1) % k, (j + 1) * k + (i + 1) % k, (j + 1) * k + i) for j in range(4) for i in range(k)] + [tuple(range(4 * k, 5 * k))]), "lm_rock")
    m.box((-8, 0, 45), (150, 34, 17), "lm_concrete", .1)
    m.box((-8, 0, 54.5), (120, 20, 4), "lm_concrete", .1)
    for i in range(-10, 11):
        for s in (-1, 1):
            m.box((-8 + i * 6.6, s * 17.05, 46), (2, .2, 9), "lm_dark")
    m.box((-165, 6, 26), (46, 20, 16), "lm_concrete", .1)
    m.box((150, -4, 24), (40, 22, 18), "lm_concrete", .1)
    m.add(([(p[0] + 92, p[1], p[2]) for p in lathe([(2.6, 36), (1.9, 60), (2.7, 60.3), (2.7, 61), (1.5, 61), (1.5, 63.6), (.2, 65)], 12)[0]], lathe([(0, 0)] * 7, 12)[1]), "lm_white")
    m.add(([(p[0] + 92, p[1], p[2]) for p in lathe([(1.6, 61.3), (1.6, 63.2)], 12)[0]], lathe([(0, 0)] * 2, 12)[1]), "lm_lamp")
    return m


for name, fn in dict(golden_gate=golden_gate, bay_bridge=bay_bridge, pyramid=pyramid, coit_tower=coit_tower, ferry_clock=ferry_clock, fine_arts=fine_arts,
                     round_tower=round_tower, antenna=antenna, island=island).items():
    if ONLY and name not in ONLY:
        continue
    reset()
    ob = fn().build()
    ob.name = name
    print("LANDMARK", name, "triangles", sum(len(p.vertices) - 2 for p in ob.data.polygons), "size", [round(d) for d in ob.dimensions])
    export(OUT / f"{name}.fbx")
print("LANDMARKS_OK")
