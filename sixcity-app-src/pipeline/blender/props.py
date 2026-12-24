"""Street furniture, parked cars, the streetcar and a walker. Usage: blender -b -P props.py -- <out folder> [names]"""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import Model, export, lathe, lod, reset, tube

OUT = pathlib.Path(sys.argv[sys.argv.index("--") + 1])
ONLY = sys.argv[sys.argv.index("--") + 2:]


def save(name, model, r1=.35, r2=.1):
    ob = model.build()
    ob.name = f"{name}_LOD0"
    lod(ob, f"{name}_LOD1", r1)
    lod(ob, f"{name}_LOD2", r2)
    export(OUT / f"{name}.fbx")


def lamp():
    m = Model("lamp")
    m.add(lathe([(0, 0), (.2, 0), (.2, .12), (.13, .2), (.12, .9), (.085, 1.0), (.06, 7.6), (0, 7.62)], 12), "prop_dark", True)
    m.add(tube([(0, 0, 7.4), (0, .5, 7.75), (0, 1.3, 7.9), (0, 2.0, 7.92)], [.045, .04, .035, .035]), "prop_dark", True)
    m.box((0, 2.25, 7.92), (.3, .72, .1), "prop_dark", .03)
    m.box((0, 2.28, 7.86), (.2, .5, .03), "prop_lens")
    return m


def signal():
    m = Model("signal")
    m.add(lathe([(0, 0), (.18, 0), (.18, .1), (.09, .18), (.075, 5.9), (0, 5.92)], 12), "prop_steel", True)
    m.add(tube([(0, 0, 5.3), (0, 1.4, 5.55), (0, 3.4, 5.65)], .045), "prop_steel", True)
    for y, z in ((3.3, 5.1), (.32, 3.3)):
        m.box((0, y, z), (.34, .24, 1.05), "prop_yellow", .025)
        m.box((0, y, z), (.52, .03, 1.24), "prop_yellow", .0)
        for k, c in enumerate(("light_green", "light_amber", "light_red")):
            zz = z - .33 + k * .33
            m.add(([(math.cos(a) * .105, y + .128, zz + math.sin(a) * .105) for a in [i * math.pi / 6 for i in range(12)]], [tuple(range(12))]), c)
            m.add(tube([(0, y + .12, zz), (0, y + .3, zz)], .125, 10, False), "prop_dark", True)
    m.box((.0, .16, 2.4), (.34, .2, .36), "prop_yellow", .02)
    m.box((.0, .27, 2.4), (.26, .01, .28), "prop_dark")
    return m


def bench():
    m = Model("bench")
    for i in range(5):
        m.box((0, -.18 + i * .1, .45), (1.7, .075, .035), "prop_wood", .008)
    for i in range(3):
        m.box((0, -.27 - i * .03, .6 + i * .12), (1.7, .03, .085), "prop_wood", .008)
    for x in (-.7, .7):
        m.box((x, -.02, .22), (.05, .42, .44), "prop_dark", .01)
        m.box((x, -.3, .62), (.05, .05, .5), "prop_dark", .01, (.22, 0, 0))
    return m


def bin_():
    m = Model("bin")
    m.box((0, 0, .62), (.95, .55, 1.2), "prop_grey", .05)
    for x in (-.22, .22):
        m.box((x, .28, .92), (.3, .03, .14), "prop_dark", .01)
    m.box((0, 0, 1.24), (1.0, .6, .06), "prop_dark", .02)
    return m


def planter():
    m = Model("planter")
    m.add(lathe([(0, 0), (.42, 0), (.55, .55), (.6, .6), (.52, .6), (.5, .5), (0, .5)], 20), "prop_concrete", True)
    import random
    r = random.Random(4)
    for i in range(34):
        a, d, h = r.random() * 6.3, r.random() * .42, r.uniform(.5, .82)
        m.box((math.cos(a) * d, math.sin(a) * d, h), (.17, .17, .1), ("prop_leaf", "prop_flower")[i % 4 == 0], .03, (r.random(), r.random(), r.random()))
    return m


def hydrant():
    m = Model("hydrant")
    m.add(lathe([(0, 0), (.16, 0), (.16, .05), (.1, .08), (.1, .55), (.13, .57), (.13, .62), (.09, .74), (.03, .78), (.03, .83), (0, .83)], 14), "prop_yellow", True)
    m.add(tube([(-.2, 0, .45), (.2, 0, .45)], .06, 10), "prop_yellow", True)
    return m


def bikering():
    m = Model("bikering")
    m.add(tube([(0, 0, 0), (0, 0, .95)], .032, 10), "prop_steel", True)
    m.add(tube([(math.cos(t) * .26, 0, .72 + math.sin(t) * .26) for t in [k * math.pi / 8 for k in range(17)]], .02, 8, False), "prop_steel", True)
    return m


def wheel(m, x, y, r, w=.21):
    s = 1 if x > 0 else -1
    pr = [(r * .62, -w / 2), (r * .93, -w / 2), (r, -w * .3), (r, w * .3), (r * .93, w / 2), (r * .62, w / 2)]
    v, f = lathe(pr, 22)
    m.add(([(x + p[2] * s, y + p[0], r + p[1]) for p in v], f), "prop_tyre", True)
    v, f = lathe([(0, .06), (r * .2, .07), (r * .55, .05), (r * .64, w / 2 - .005)], 22)
    m.add(([(x + p[2] * s, y + p[0], r + p[1]) for p in v], f), "prop_rim", True)
    for k in range(5):
        a = k * math.tau / 5
        m.box((x + s * .085, y + math.cos(a) * r * .34, r + math.sin(a) * r * .34), (.03, r * .16, r * .5), "prop_rim", .01, (a - math.pi / 2, 0, 0))


def car(paint, L, W, H, kind):
    """Lofted body: a ring of points at each station from tail to nose."""
    m = Model("car")
    belt = {"sedan": .93, "hatch": .98, "suv": 1.1, "van": 1.12, "wagon": .95}[kind]
    # station: y share, belt height share, roof height share (of H; 0 means no cabin), width share
    st = {"sedan": [(0, .72, 0, .84), (.03, .95, 0, .95), (.16, 1.0, 0, 1), (.21, 1, .55, 1), (.33, 1, .97, 1), (.5, 1, 1, 1), (.6, 1, .97, 1), (.73, .98, .5, 1), (.78, .96, 0, 1), (.93, .86, 0, .98), (.985, .74, 0, .9), (1, .6, 0, .78)],
          "hatch": [(0, .8, 0, .9), (.02, 1, .5, .95), (.09, 1, .93, .98), (.3, 1, 1, 1), (.52, 1, .98, 1), (.62, 1, .92, 1), (.76, .98, .4, 1), (.8, .95, 0, 1), (.93, .85, 0, .97), (.985, .72, 0, .9), (1, .58, 0, .78)],
          "suv": [(0, .85, 0, .92), (.015, 1, .5, .96), (.06, 1, .95, .98), (.3, 1, 1, 1), (.55, 1, .985, 1), (.62, 1, .93, 1), (.74, .98, .45, 1), (.78, .96, 0, 1), (.94, .88, 0, .98), (.985, .78, 0, .92), (1, .62, 0, .82)],
          "van": [(0, .9, 0, .95), (.01, 1, .6, .98), (.03, 1, .97, .99), (.4, 1, 1, 1), (.7, 1, .97, 1), (.75, 1, .9, 1), (.88, .96, .3, .99), (.9, .92, 0, .99), (.96, .82, 0, .97), (.99, .7, 0, .92), (1, .58, 0, .82)],
          "wagon": [(0, .8, 0, .9), (.015, 1, .4, .95), (.07, 1, .9, .98), (.3, 1, .98, 1), (.5, 1, 1, 1), (.61, 1, .95, 1), (.74, .98, .45, 1), (.78, .96, 0, 1), (.93, .86, 0, .98), (.985, .74, 0, .9), (1, .6, 0, .78)]}[kind]
    fine, src = [], []  # smooth curves through the stations; each strip remembers which stations it came from
    for i in range(len(st) - 1):
        a, b, c, d = st[max(i - 1, 0)], st[i], st[i + 1], st[min(i + 2, len(st) - 1)]
        steps = 3 if c[0] - b[0] > .05 else 2 if c[0] - b[0] > .02 else 1
        for k in range(steps):
            u, row = k / steps, [b[0] + (c[0] - b[0]) * k / steps]
            for q in (1, 2, 3):
                h, lo, hi = c[q] - b[q], (b[q] - a[q]) / max(b[0] - a[0], 1e-6), (d[q] - c[q]) / max(d[0] - c[0], 1e-6)
                g = h / (c[0] - b[0])
                m0 = 0 if i == 0 or lo * g <= 0 else 2 * lo * g / (lo + g)
                m1 = 0 if i == len(st) - 2 or hi * g <= 0 else 2 * hi * g / (hi + g)
                w = c[0] - b[0]
                row.append((2 * u**3 - 3 * u**2 + 1) * b[q] + (u**3 - 2 * u**2 + u) * w * m0 + (3 * u**2 - 2 * u**3) * c[q] + (u**3 - u**2) * w * m1)
            fine.append(tuple(row))
            src.append(i)
    fine.append(st[-1])
    ring, z0 = [], .2
    for y, b, r, w in fine:
        hw, zb = W / 2 * w, belt * b
        zr = max(r * H, zb + .012)
        cabin = max((zr - zb) / (H - belt), 0)
        rw = hw * (1 - .2 * cabin) - .02
        lift = .1 if y in (0, 1) else 0
        mid = z0 + (zb - z0) * .6
        ring.append([(0, z0 + lift), (hw * .86, z0 + lift), (hw * .965, z0 + .07 + lift), (hw * .975, z0 + (zb - z0) * .3), (hw, mid), (hw * .996, mid + (zb - mid) * .45), (hw * .972, zb - .05), (hw * .95, zb),
                     (rw, zb + (zr - zb) * .93), (rw * .93, zb + (zr - zb) * .985), (rw * .6, zr + .012 * cabin), (0, zr + .02)])
    n, G = len(ring[0]), 7  # the side glass runs from ring point G to G + 1
    v = [(s * p[0], (fine[i][0] - .5) * L, p[1]) for i, q in enumerate(ring) for s in (1, -1) for p in q]
    idx = lambda i, s, k: i * 2 * n + (0 if s > 0 else n) + k
    body, glass, cabin = [], [], []
    for i in range(len(fine) - 1):
        r0, r1 = st[src[i]][2], st[src[i] + 1][2]
        if max(r0, r1) > .3:
            cabin.append(i)
        for s in (1, -1):
            for k in range(n - 1):
                q = (idx(i, s, k), idx(i + 1, s, k), idx(i + 1, s, k + 1), idx(i, s, k + 1))
                q = q if s > 0 else q[::-1]
                side = k == G and min(r0, r1) > .3 and not (kind == "van" and fine[i][0] < .5)
                screen = k > G and abs(r0 - r1) > .3 and max(r0, r1) > .3
                corner = k == G and abs(r0 - r1) > .3
                (glass if side or screen or corner else body).append(q)
    body += [tuple(idx(0, 1, k) for k in range(n)) + tuple(idx(0, -1, k) for k in range(n - 1, -1, -1)), tuple(idx(len(fine) - 1, -1, k) for k in range(n)) + tuple(idx(len(fine) - 1, 1, k) for k in range(n - 1, -1, -1))]
    m.add((v, body), paint, True).add((v, glass), "prop_glass", True)
    at = lambda i, k: ((fine[i][0] - .5) * L, *ring[i][k])
    span = range(cabin[0], cabin[-1] + 2)
    for s in (1, -1):
        # Roof edge running down into the front and rear pillars, and the black strip under the windows.
        m.add(tube([(s * at(i, G + 1)[1], at(i, G + 1)[0], at(i, G + 1)[2]) for i in span], .042, 8), paint, True)
        m.add(tube([(s * (at(i, G)[1] + .002), at(i, G)[0], at(i, G)[2] + .004) for i in span], .02, 6), "prop_black", True)
        for share in (.46, .27) if kind in ("suv", "wagon", "sedan") else (.44,):  # pillars between the windows
            i = min(span, key=lambda i: abs(fine[i][0] - share))
            y, x0, h0 = at(i, G)
            _, x1, h1 = at(i, G + 1)
            m.add(([(s * (x0 + .006), y - .045, h0), (s * (x0 + .006), y + .045, h0), (s * (x1 + .006), y + .035, h1), (s * (x1 + .006), y - .035, h1)], [(0, 1, 2, 3)]), "prop_black")
        m.box((s * W * .482, 0, .235), (.05, L * .4, .1), "prop_black", .015)
    r = .33 if kind in ("sedan", "hatch", "wagon") else .37
    for y in (-L * .29, L * .3):
        for s in (1, -1):
            a = [(s * (W / 2 + .004), y + math.cos(t) * (r + .055), r + math.sin(t) * (r + .055)) for t in [k * math.pi / 11 for k in range(-1, 13)]]
            m.add((a, [tuple(range(len(a)))]), "prop_black")
            m.add(tube([(s * (W / 2 - .004), y + math.cos(t) * (r + .06), r + math.sin(t) * (r + .06)) for t in [k * math.pi / 11 for k in range(0, 12)]], .032, 6), "prop_black" if kind == "suv" else paint, True)
            wheel(m, s * (W / 2 - .075), y, r)
    for s in (1, -1):
        m.box((s * W * .345, L * .486, belt * .7), (W * .25, .1, .15), "prop_black", .03, (0, 0, -s * .3))
        for k in (0, 1):
            m.box((s * W * (.3 + .085 * k), L * (.4965 - .008 * k), belt * .7), (W * .075, .08, .085), "prop_headlight", .025, (0, 0, -s * .3))
        m.box((s * W * .38, -L * .49, belt * .8), (W * .2, .07, .15), "prop_taillight", .02, (0, 0, s * .15))
        m.box((s * (W / 2 + .06), L * .17, belt + .06), (.16, .09, .12), paint, .03)
        for y in (-.04, -.24 if kind != "van" else -.2):
            m.box((s * W * .497, L * y, belt - .16), (.02, .17, .025), "prop_dark", .006)
        for y in (.13, -.09, -.27):  # door gaps
            m.box((s * W * .4985, L * y, belt * .66), (.006, .008, belt * .62), "prop_black")
    m.box((0, L * .4985, .42), (W * .5, .05, .15), "prop_black", .02)
    m.box((0, L * .4985 + .03, .47), (.31, .012, .15), "prop_plate")
    m.box((0, L * .497, belt * .68), (W * .44, .05, .13), "prop_black", .02)
    m.box((0, L * .5, belt * .68), (W * .45, .05, .014), "prop_steel")
    X, Y = W / 2 + .5, L / 2 + .5
    m.add(([(-X, -Y, .015), (X, -Y, .015), (X, Y, .015), (-X, Y, .015)], [(0, 1, 2, 3)]), "contact")
    m.box((0, L * .497, .3), (W * .8, .05, .07), "prop_black", .02)
    m.box((0, -L * .497, .55), (.5, .02, .13), "prop_plate")
    m.box((0, -L * .49, .33), (W * .82, .06, .12), "prop_black", .02)
    return m


def streetcar(front):
    m = Model("streetcar")
    L, W, zf, zt = 6.0, 2.54, .35, 3.35
    if front:
        prof = [(-3, 1), (1.6, 1), (2.5, .97), (3.0, .86), (3.25, .68)]
    else:
        prof = [(-3, 1), (3, 1)]
    def ring(w, y, t):
        hw = W / 2 * w
        return [(hw * .92, y, zf), (hw, y, .75), (hw, y, 1.25), (hw, y, 2.55 - t), (hw * .985, y, 2.95 - t), (hw * .8, y, zt - t * 1.6), (-hw * .8, y, zt - t * 1.6), (-hw * .985, y, 2.95 - t), (-hw, y, 2.55 - t), (-hw, y, 1.25), (-hw, y, .75), (-hw * .92, y, zf)]
    rs = [ring(w, y, (0, 0, .03, .1, .22)[i] if front else 0) for i, (y, w) in enumerate(prof)]
    v, n = [p for r in rs for p in r], 12
    groups = {"tram_red": [], "tram_white": [], "prop_glass": [], "prop_dark": []}
    for i in range(len(rs) - 1):
        for k in range(n):
            j = (k + 1) % n
            f = (i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k)
            mat = {0: "prop_dark", 1: "tram_red", 2: "prop_glass", 3: "tram_white", 4: "tram_white", 5: "tram_white", 6: "tram_white", 7: "tram_white", 8: "prop_glass", 9: "tram_red", 10: "prop_dark", 11: "prop_dark"}[k]
            groups[mat].append(f)
    for mat, f in groups.items():
        m.add((v, f), mat, front)
    e = (len(rs) - 1) * n
    if front:
        m.add((v, [(e + 0, e + 1, e + 2, e + 9, e + 10, e + 11)]), "tram_red").add((v, [(e + 2, e + 3, e + 4, e + 7, e + 8, e + 9)]), "prop_glass").add((v, [(e + 4, e + 5, e + 6, e + 7)]), "tram_white")
        for s in (1, -1):
            m.box((s * .62, 3.24, .95), (.3, .06, .13), "prop_headlight", .02)
        m.box((0, 3.1, 2.82), (1.3, .12, .26), "prop_black", .02)
    else:
        m.add((v, [tuple(range(n)), tuple(range(e, e + n))]), "prop_black")
    for s in (1, -1):
        for y in ((-2.0, -.6, .8) if front else (-2.2, -1.1, 0, 1.1, 2.2)):
            m.box((s * W / 2, y, 1.9), (.03, .07, 1.32), "prop_black", .0)
        if not front:
            m.box((s * W / 2, 0, 1.45), (.035, 1.35, 2.1), "prop_glass", .0)
            m.box((s * W / 2, 0, 1.45), (.045, .04, 2.1), "prop_black", .0)
    m.box((0, -.6, 3.42), (1.7, 2.6, .3), "tram_white", .06)
    for y in (-1.6, 1.4):
        m.box((0, y, .3), (2.1, 1.5, .34), "prop_black", .05)
    return m


def walker():
    """Separate limbs with pivots at their joints; the game swings them. Everything faces +Y."""
    import bpy
    S = lambda name, prof, mat, loc, sx=1, sy=1, n=12: _limb(name, prof, mat, loc, sx, sy, n)
    def _limb(name, prof, mat, loc, sx, sy, n):
        m = Model(name)
        for mt, pr in ((mat, prof),) if not isinstance(mat, list) else zip(mat, prof):
            v, f = lathe(pr, n)
            m.add(([(p[0] * sx, p[1] * sy, p[2]) for p in v], f), mt, True)
        return m.build(loc)
    torso = S("torso", [[(0, -.02), (.13, -.02), (.165, .05), (.15, .2), (.17, .38), (.185, .47), (.12, .56), (.055, .585), (0, .59)], [(0, .56), (.05, .56), (.048, .66), (0, .66)]], ["cloth_a", "skin"], (0, 0, .95), 1.12, .68)
    head = Model("head")
    v, f = lathe([(0, -.13), (.04, -.12), (.068, -.07), (.08, 0), (.078, .06), (.05, .115), (0, .13)], 14)
    head.add(([(p[0] * .95, p[1] * 1.15 + .012, p[2]) for p in v], f), "skin", True)
    v, f = lathe([(.088, -.05), (.093, .03), (.075, .1), (.04, .14), (0, .15)], 14)
    head.add(([(p[0], p[1] * 1.16 - .012, p[2] + (.028 if p[1] > .03 else 0)) for p in v], f), "hair", True)
    head.build((0, 0, 1.68))
    for s, side in ((1, "R"), (-1, "L")):
        S(f"thigh{side}", [(.0, .04), (.085, .02), (.088, -.05), (.068, -.3), (.056, -.44), (0, -.46)], "cloth_b", (s * .09, 0, .93))
        sh = Model(f"shin{side}")
        sh.add(lathe([(0, .03), (.056, 0), (.058, -.1), (.043, -.34), (.045, -.4), (0, -.4)], 10), "cloth_b", True)
        sh.box((0, .055, -.435), (.09, .26, .08), "shoe", .03)
        sh.build((s * .09, 0, .48))
        S(f"arm{side}", [[(0, .03), (.05, .01), (.052, -.06), (.042, -.27), (0, -.28)]], ["cloth_a"], (s * .205, 0, 1.4))
        S(f"fore{side}", [[(0, .02), (.04, 0), (.038, -.08), (.03, -.22), (0, -.23)], [(0, -.2), (.032, -.22), (.034, -.29), (.015, -.36), (0, -.37)]], ["cloth_a", "skin"], (s * .205, 0, 1.13))
    export(OUT / "walker.fbx")


JOBS = {"lamp": lamp, "signal": signal, "bench": bench, "bin": bin_, "planter": planter, "hydrant": hydrant, "bikering": bikering,
        "car0": lambda: car("paint_black", 4.75, 1.9, 1.68, "suv"), "car1": lambda: car("paint_white", 4.7, 1.82, 1.44, "sedan"),
        "car2": lambda: car("paint_grey", 4.25, 1.78, 1.47, "hatch"), "car3": lambda: car("paint_blue", 4.6, 1.86, 1.66, "suv"),
        "car4": lambda: car("paint_red", 4.65, 1.82, 1.46, "wagon"), "tram_front": lambda: streetcar(True), "tram_mid": lambda: streetcar(False)}
for name, fn in JOBS.items():
    if ONLY and name not in ONLY:
        continue
    reset()
    save(name, fn())
if not ONLY or "walker" in ONLY:
    reset()
    walker()
print("PROPS_OK")
