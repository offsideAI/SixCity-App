"""Hand-proportioned landmarks. Usage: blender -b -P landmarks.py -- <out folder> [names]. Heights are metres above local ground."""
import json, math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import Model, export, lathe, reset, tube

OUT = pathlib.Path(sys.argv[sys.argv.index("--") + 1])
ONLY = sys.argv[sys.argv.index("--") + 2:]


def section(z):
    """Tower cross-section: a hexagonal core with three tapering legs, blending to the core alone at the pod."""
    t = min(z / 330, 1)
    leg = 9.5 + 24.0 * (1 - t) ** 2.1      # reach of each leg
    half = 3.6 + 1.6 * (1 - t)             # half thickness of a leg
    core = 6.2 + 2.4 * (1 - t)
    pts = []
    for k in range(3):
        a = math.radians(90 + 120 * k)
        d, n = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        for r, w in ((core * .86, -half * 1.05), (leg, -half * .72), (leg, half * .72), (core * .86, half * 1.05)):
            pts.append((d[0] * r + n[0] * w, d[1] * r + n[1] * w))
        b = a + math.radians(60)
        pts.append((math.cos(b) * core, math.sin(b) * core))
    return pts


def cn_tower():
    m = Model("cn_tower")
    zs = [-4, 0, 6, 14, 25, 40, 60, 85, 115, 150, 190, 230, 270, 305, 335]
    rings = [section(max(z, 0)) for z in zs]
    n = len(rings[0])
    v = [(*p, z) for r, z in zip(rings, zs) for p in r]
    m.add((v, [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(zs) - 1) for k in range(n)]), "lm_concrete")
    # Glass lift shafts run up the hollows between the legs.
    for k in range(3):
        a = math.radians(150 + 120 * k)
        for z0, z1 in zip(zs[1:-1], zs[2:]):
            c0, c1 = 6.2 + 2.4 * (1 - z0 / 330) + .5, 6.2 + 2.4 * (1 - min(z1 / 330, 1)) + .5
            m.add(tube([(math.cos(a) * c0, math.sin(a) * c0, z0), (math.cos(a) * c1, math.sin(a) * c1, z1)], 1.5, 4, False), "lm_dark")
    # Main pod.
    m.add(lathe([(8.5, 330), (13, 334), (18.5, 336.5), (21.4, 339.5), (22.2, 342.5), (21.2, 345.2), (18.6, 346.2)], 64), "lm_white", True)
    m.add(lathe([(18.6, 346.2), (18.9, 346.4), (19.4, 349.4)], 64), "lm_glass")
    m.add(lathe([(19.4, 349.4), (20, 349.5), (20, 350.5), (19.6, 350.6)], 64), "lm_white")
    m.add(lathe([(19.6, 350.6), (19.6, 353.6)], 64), "lm_glass")
    m.add(lathe([(19.6, 353.6), (20.2, 353.7), (20.2, 354.7), (18.4, 354.9)], 64), "lm_white")
    m.add(lathe([(18.4, 354.9), (18.4, 358.2)], 64), "lm_glass")
    m.add(lathe([(18.4, 358.2), (18.8, 358.3), (18.4, 359.4), (13.5, 360.4), (12.8, 366), (8.6, 367.2), (7.2, 371), (0, 371)], 64), "lm_white")
    for z, r in ((342.4, 22.3), (350, 20.1), (354.2, 20.3)):
        m.add(lathe([(r, z - .18), (r + .14, z), (r, z + .18)], 64), "lm_dark")
    for k in range(48):
        a = k * math.tau / 48
        for r, z0, z1 in ((19.15, 346.3, 349.4), (19.65, 350.6, 353.6), (18.45, 354.9, 358.2)):
            m.box((math.cos(a) * r, math.sin(a) * r, (z0 + z1) / 2), (.14, .14, z1 - z0), "lm_dark", 0, (0, 0, a))
    # Upper shaft, the small pod and the mast.
    m.add(lathe([(7.2, 371), (5.6, 380), (4.8, 443)], 6), "lm_concrete")
    m.add(lathe([(4.8, 441), (7.2, 443.5), (8.0, 446)], 40), "lm_white", True)
    m.add(lathe([(7.8, 446), (7.4, 449.2)], 40), "lm_glass")
    m.add(lathe([(7.4, 449.2), (7.9, 449.3), (7.2, 451.4), (3.6, 454), (3.2, 457)], 40), "lm_white")
    for r0, z0, r1, z1 in ((3.1, 457, 2.6, 486), (2.0, 486, 1.8, 503), (1.5, 503, 1.2, 525), (.85, 525, .7, 540), (.4, 540, .12, 553.3)):
        m.add(lathe([(r0 + .25, z0), (r0 + .25, z0 + .6), (r0, z0 + .7), (r1, z1), (0, z1)], 12), "lm_white")
    for z in (486, 525, 552.8):
        m.add(lathe([(0, z), (.55, z), (.55, z + .7), (0, z + .8)], 8), "lm_beacon")
    return m


def stadium():
    """Ring-shaped building with four nested roof panels, closed."""
    m = Model("stadium")
    R = 104
    m.add(lathe([(R, -4), (R, 9)], 96), "lm_concrete")
    m.add(lathe([(R, 9), (R + 1.2, 9.2), (R + 1.2, 10.4), (R - .5, 10.6)], 96), "lm_white")
    m.add(lathe([(R - .5, 10.6), (R - .5, 20)], 96), "lm_glass")
    m.add(lathe([(R - .5, 20), (R + 1.4, 20.2), (R + 1.4, 22), (R - 1, 22.2), (R - 1, 33), (R + .4, 33.2), (R + .4, 35), (R - 6, 35.6)], 96), "lm_concrete")
    for k in range(64):
        a = k * math.tau / 64
        m.box((math.cos(a) * (R + .3), math.sin(a) * (R + .3), 15), (1.2, .9, 38), "lm_concrete", 0, (0, 0, a))
    def dome(r, h, y0, y1, z, nx=40, ny=9):
        v, f = [], []
        for j in range(ny + 1):
            y = y0 + (y1 - y0) * j / ny
            for i in range(nx + 1):
                w = math.sqrt(max(r * r - y * y, 1))
                x = -w + 2 * w * i / nx
                d = min((x * x + y * y) / (r * r), 1)
                v.append((x, y, z + h * (1 - d) ** .62))
        for j in range(ny):
            for i in range(nx):
                q = j * (nx + 1) + i
                f.append((q, q + 1, q + nx + 2, q + nx + 1))
        m.add((v, f), "lm_white", True)
        for y in (y0, y1):  # raised panel edges
            pts = []
            for i in range(nx + 1):
                w = math.sqrt(max(r * r - y * y, 1))
                x = -w + 2 * w * i / nx
                pts.append((x, y, z + h * (1 - min((x * x + y * y) / (r * r), 1)) ** .62))
            m.add(tube(pts, .7, 6, False), "lm_white", True)
    dome(98, 46, -97, -46, 35.0)
    dome(99, 48, -48, 0, 35.8)
    dome(99, 50, -2, 48, 36.6)
    dome(98, 48, 46, 97, 35.4)
    return m


MAP = json.loads((pathlib.Path(__file__).parents[2] / "data/build/landmarks.json").read_text())


def prism(m, ring, z0, z1, mat, grow=0.0):
    """Extrude a mapped outline (counter-clockwise), optionally pushed outwards."""
    from mathutils.geometry import tessellate_polygon
    from mathutils import Vector
    n, pts = len(ring), []
    for i, (x, y) in enumerate(ring):
        (ax, ay), (bx, by) = ring[i - 1], ring[(i + 1) % n]
        d = math.hypot(bx - ax, by - ay) or 1
        pts.append((x + (by - ay) / d * grow, y - (bx - ax) / d * grow))
    tri = tessellate_polygon([[Vector((x, y, 0)) for x, y in pts]])
    v = [(x, y, z0) for x, y in pts] + [(x, y, z1) for x, y in pts]
    f = [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    m.add((v, f + [tuple(k + n for k in t) for t in tri] + [tuple(t[::-1]) for t in tri]), mat)


def walls(ring, step):
    """Evenly spaced points along an outline, with the wall's angle."""
    for (x0, y0), (x1, y1) in zip(ring, ring[1:] + ring[:1]):
        d = math.hypot(x1 - x0, y1 - y0)
        for k in range(int(d / step)):
            t = (k + .5) * step / d
            yield x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, math.atan2(y1 - y0, x1 - x0)


def city_hall():
    """Two curved towers, blank ribbed concrete outside and glass inside, around a saucer-shaped chamber."""
    m, r = Model("city_hall"), MAP["city_hall"]["rings"]
    for side, top, floors in (("east", 99.5, 27), ("west", 79.4, 20)):
        shell, glass = r[side], r[side + "_glass"]
        prism(m, shell, 7.5, top, "lm_concrete")
        prism(m, glass, 7.5, top - 1.2, "lm_glass", .05)
        for k in range(floors + 1):
            z = 8 + (top - 9) * k / floors
            prism(m, glass, z - .28, z + .28, "lm_concrete", .42)
        for x, y, a in walls(glass, 1.6):
            m.box((x, y, (7.5 + top) / 2), (.12, .5, top - 8), "lm_dark", 0, (0, 0, a))
        for x, y, a in walls(shell, 1.25):
            m.box((x, y, (7.5 + top) / 2), (.34, .5, top - 8), "lm_concrete", 0, (0, 0, a))
        prism(m, shell, top - .4, top + .9, "lm_concrete", .3)
    cx = sum(p[0] for p in r["saucer"]) / len(r["saucer"])
    cy = sum(p[1] for p in r["saucer"]) / len(r["saucer"])
    s = lathe([(5.5, 7.5), (5.2, 12.2), (9, 12.8), (17, 14.2), (22.6, 16.2), (23.6, 17.0), (23.6, 17.5)], 72)
    move = lambda q: ([(x + cx, y + cy, z) for x, y, z in q[0]], q[1])
    m.add(move(s), "lm_concrete", True)
    m.add(move(lathe([(23.1, 17.4), (22.7, 19.6)], 72)), "lm_glass")
    m.add(move(lathe([(23.5, 19.5), (23.5, 20.1), (20, 21.8), (14, 23.7), (7, 24.8), (0, 25.1)], 72)), "lm_white", True)
    for k in range(36):
        a = k * math.tau / 36
        m.box((cx + math.cos(a) * 22.95, cy + math.sin(a) * 22.95, 18.5), (.35, .22, 2.3), "lm_concrete", 0, (0, 0, a))
    return m


def union_columns():
    """The row of 22 stone columns under the entrance block."""
    m, r = Model("union_columns"), MAP["union_columns"]["rings"]["loggia"]
    w = max(((a, b) for a, b in zip(r, r[1:] + r[:1])), key=lambda e: math.dist(*e))
    lines = sorted(((a, b) for a, b in zip(r, r[1:] + r[:1]) if math.dist(a, b) > .6 * math.dist(*w)), key=lambda e: e[0][1] + e[1][1])
    a, b = lines[-1]
    if a[0] > b[0]:
        a, b = b, a
    L = math.dist(a, b)
    u = ((b[0] - a[0]) / L, (b[1] - a[1]) / L)
    yaw = math.atan2(u[1], u[0])
    for k in range(22):
        s = 1.6 + (L - 3.2) * k / 21
        x, y = a[0] + u[0] * s + u[1] * 1.35, a[1] + u[1] * s - u[0] * 1.35
        c = lathe([(1.05, .5), (1.05, .8), (.86, 1.1), (.86, 1.2), (.84, 5), (.72, 12.6), (.72, 12.8), (.95, 13.3)], 20)
        m.add(([(p[0] + x, p[1] + y, p[2]) for p in c[0]], c[1]), "lm_stone", True)
        for z, h, q in ((.2, .7, 2.2), (13.6, .8, 2.0)):
            m.box((x, y, z), (q, q, h), "lm_stone", 0, (0, 0, yaw))
    return m


def old_city_hall_clock():
    """Four clock faces on the tower."""
    m, r = Model("old_city_hall_clock"), MAP["old_city_hall_clock"]["rings"]["tower"]
    for (x0, y0), (x1, y1) in zip(r, r[1:] + r[:1]):
        d = math.hypot(x1 - x0, y1 - y0)
        if d < 5:
            continue
        ux, uy, z = (x1 - x0) / d, (y1 - y0) / d, 83.4
        nx, ny = uy, -ux
        at = lambda s, h, o: ((x0 + x1) / 2 + ux * s + nx * o, (y0 + y1) / 2 + uy * s + ny * o, z + h)
        for rad, o0, o1, mat in ((3.25, 0, .3, "lm_stone"), (2.85, .3, .36, "lm_white")):
            ring = [(math.cos(k * math.tau / 40) * rad, math.sin(k * math.tau / 40) * rad) for k in range(40)]
            v = [at(s, h, o0 - .1) for s, h in ring] + [at(s, h, o1) for s, h in ring]
            m.add((v, [(k, (k + 1) % 40, (k + 1) % 40 + 40, k + 40) for k in range(40)] + [tuple(range(40, 80))]), mat)
        bar = lambda s0, h0, s1, h1, w: m.add((lambda px, py: ([at(s0 - px, h0 - py, .37), at(s0 + px, h0 + py, .37), at(s1 + px, h1 + py, .37), at(s1 - px, h1 - py, .37),
                                                               at(s0 - px, h0 - py, .46), at(s0 + px, h0 + py, .46), at(s1 + px, h1 + py, .46), at(s1 - px, h1 - py, .46)],
                                                              [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]))(
            -(h1 - h0) / math.hypot(s1 - s0, h1 - h0) * w / 2, (s1 - s0) / math.hypot(s1 - s0, h1 - h0) * w / 2), "lm_dark")
        for k in range(12):
            a = k * math.tau / 12
            bar(math.sin(a) * 2.3, math.cos(a) * 2.3, math.sin(a) * 2.7, math.cos(a) * 2.7, .16)
        bar(0, 0, -1.25, 1.0, .26)
        bar(0, 0, .9, 2.0, .18)
    return m


def flatiron_cone():
    """Copper cone over the rounded corner at the narrow end."""
    m, r = Model("flatiron_cone"), MAP["flatiron_cone"]["rings"]["body"]
    x, y = max(r, key=lambda p: math.hypot(*p))
    d = math.hypot(x, y)
    x, y = x - x / d * 2.6, y - y / d * 2.6
    c = lathe([(2.7, 17.2), (3.2, 17.4), (3.2, 17.9), (2.9, 18), (2.9, 21.6), (3.5, 21.9), (3.5, 22.2), (1.6, 26.5), (.12, 30.4), (.12, 32.4), (0, 32.4)], 28)
    m.add(([(p[0] + x, p[1] + y, p[2]) for p in c[0]], c[1]), "roof_copper", True)
    return m


for name, fn in {"cn_tower": cn_tower, "stadium": stadium, "city_hall": city_hall, "union_columns": union_columns,
                 "old_city_hall_clock": old_city_hall_clock, "flatiron_cone": flatiron_cone}.items():
    if ONLY and name not in ONLY:
        continue
    reset()
    ob = fn().build()
    ob.name = name
    export(OUT / f"{name}.fbx")
print("LANDMARKS_OK")
