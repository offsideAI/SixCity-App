"""Hand-proportioned landmarks. Usage: blender -b -P landmarks.py -- <out folder> [names]. Heights are metres above local ground."""
import math, pathlib, sys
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


for name, fn in {"cn_tower": cn_tower, "stadium": stadium}.items():
    if ONLY and name not in ONLY:
        continue
    reset()
    ob = fn().build()
    ob.name = name
    export(OUT / f"{name}.fbx")
print("LANDMARKS_OK")
