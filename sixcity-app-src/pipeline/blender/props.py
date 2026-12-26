"""Street furniture, the streetcar and a walker. Usage: blender -b -P props.py -- <out folder> [names]"""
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


def cable_car():
    """A small open-ended car: a closed cabin in the middle, outward-facing benches and running boards at both ends. Faces +Y, rides on y = 0."""
    m = Model("tram_cable")
    L, W = 8.2, 2.3
    m.box((0, 0, .52), (W * .8, L - .5, .2), "prop_black", .02)
    m.box((0, 0, .72), (W - .1, L - .1, .2), "cable_red", .03)
    for s in (-1, 1):
        m.box((s * (W / 2 + .1), 0, .42), (.3, L - .9, .06), "prop_wood", .01)       # running boards
        m.box((s * W / 2 * .96, 0, .84), (.05, L - .2, .1), "cable_cream", .01)
        for y in (-1.45, 1.45):                                                     # wheels
            for dy in (-.6, .6):
                m.add(([(s * .56 + (p[2] - .05), y + dy + p[0], .33 + p[1]) for p in lathe([(0, 0), (.33, 0), (.33, .1), (0, .1)], 16)[0]], lathe([(0, 0)] * 4, 16)[1]), "prop_dark")
    # Cabin.
    m.box((0, 0, 1.24), (W - .16, 3.9, .86), "cable_red", .03)
    m.box((0, 0, 1.72), (W - .12, 3.94, .08), "cable_cream", .01)
    m.box((0, 0, 2.2), (W - .26, 3.8, .92), "prop_glass")
    for s in (-1, 1):
        for i in range(6):
            m.box((s * (W / 2 - .1), -1.9 + i * .76, 2.2), (.09, .1, .94), "cable_cream", .01)
        for i in range(5):
            m.box((s * (W / 2 - .07), -1.52 + i * .76, 1.24), (.03, .52, .56), "cable_cream", .01)
        for e in (-1, 1):
            m.box((s * .75, e * 1.94, 1.95), (.6, .07, 1.5), "cable_red", .01)
            m.box((s * .75, e * 1.945, 2.2), (.42, .09, .8), "prop_glass")
            # Open ends: benches back to back, and posts to hold on to.
            m.box((s * .62, e * 2.95, 1.06), (.72, 1.7, .08), "prop_wood", .02)
            m.box((s * .24, e * 2.95, 1.42), (.07, 1.7, .68), "prop_wood", .02)
            m.box((s * .62, e * 2.95, .92), (.62, 1.6, .24), "cable_red", .02)
            for y in (2.12, 2.95, 3.85):
                m.add(tube([(s * (W / 2 - .06), e * y, .82), (s * (W / 2 - .06), e * y, 2.72)], .024, 8), "prop_rim", True)
    for e in (-1, 1):
        m.box((0, e * 3.96, 1.16), (W - .3, .08, .72), "cable_red", .03)
        m.box((0, e * 4.0, 1.2), (1.2, .04, .4), "cable_cream", .01)
        m.add(([(p[0], e * (4.0 + p[2]), 1.72 + p[1]) for p in lathe([(0, 0), (.17, 0), (.17, .1), (.13, .13), (0, .13)], 18)[0]], lathe([(0, 0)] * 5, 18)[1]), "prop_headlight")
        for s in (-1, 1):
            m.box((s * (W / 2 - .1), e * 3.92, 1.9), (.08, .08, 1.7), "cable_cream", .01)
    m.box((.3, 2.35, 1.3), (.06, .06, 1.2), "prop_steel", .01)                       # grip and brake levers
    m.box((-.12, 2.35, 1.25), (.06, .06, 1.1), "prop_steel", .01)
    # Roof with a raised clerestory, rounded at the ends.
    m.box((0, 0, 2.78), (W + .1, L - .1, .1), "cable_cream", .04)
    m.box((0, 0, 2.86), (W - .2, L - .5, .1), "prop_grey", .04)
    m.box((0, 0, 3.0), (1.1, L - 1.5, .26), "cable_red", .03)
    m.box((0, 0, 3.0), (1.13, L - 1.9, .13), "prop_glass")
    m.box((0, 0, 3.15), (1.3, L - 1.3, .07), "prop_grey", .03)
    m.add(([(p[0], 1.2 + p[1], p[2]) for p in lathe([(0, 3.18), (.05, 3.18), (.05, 3.26), (.16, 3.28), (.12, 3.42), (0, 3.45)], 14)[0]], lathe([(0, 0)] * 6, 14)[1]), "prop_yellow", True)
    return m


def boat(kind):
    """A small fishing boat, 9 m long, bow to +y. The water line is at zero."""
    m = Model("boat")
    n = 14
    def ring(y, half, keel, rail):
        return [(-half, y, rail), (-half * .96, y, rail * .45), (-half * .72, y, -.25), (0, y, keel), (half * .72, y, -.25), (half * .96, y, rail * .45), (half, y, rail)]
    def shell(lo, hi, mat):
        v, f = [], []
        for i in range(n + 1):
            t = i / n
            half = 1.45 * (1 - max(t - .45, 0) ** 2.2 * 3.6) * (.86 + .14 * min(t * 5, 1))
            r = ring(-4.5 + 9 * t, max(half, .05), -.6 * (1 - t ** 4), .85 + .75 * t * t)
            v += r[lo:hi]
        k = hi - lo
        for i in range(n):
            f += [(i * k + j, i * k + j + 1, (i + 1) * k + j + 1, (i + 1) * k + j) for j in range(k - 1)]
        m.add((v, f), mat, True)
        return v, k
    shell(0, 2, "boat_blue" if kind else "cable_red")
    shell(5, 7, "boat_blue" if kind else "cable_red")
    shell(1, 6, "tram_white")
    deck = [(-1.45 * (1 - max(i / n - .45, 0) ** 2.2 * 3.6) * (.86 + .14 * min(i / n * 5, 1)) * .97, -4.5 + 9 * i / n, .62 + .7 * (i / n) ** 2) for i in range(n + 1)]
    deck = [(min(x, -.05), y, z) for x, y, z in deck]
    v = deck + [(-x, y, z) for x, y, z in deck]
    m.add((v, [(i, i + 1, n + 2 + i, n + 1 + i) for i in range(n)]), "dock_wood")
    m.add(([(-1.25, -4.49, -.2), (1.25, -4.49, -.2), (1.25, -4.49, .85), (-1.25, -4.49, .85)], [(0, 1, 2, 3)]), "tram_white")
    y = .9 if kind else -1.2
    m.box((0, y, 1.75), (1.7, 2.1, 2.0), "tram_white", .06)
    m.box((0, y, 2.15), (1.74, 1.8, .62), "prop_glass")
    m.box((0, y, 2.82), (2.0, 2.5, .1), "boat_blue" if kind else "cable_cream", .03)
    m.add(tube([(0, y - 1.3, .7), (0, y - 1.3, 5.6)], [.07, .035], 8), "dock_wood", True)
    for x in (-1, 1):
        m.add(tube([(x * .1, y - 1.3, 1.6), (x * 1.9, y - 1.6, 5.2)], .03, 6), "prop_steel", True)
        m.add(tube([(x * 1.35, -4.3, .9), (x * 1.35, -4.3, 1.45), (x * 1.38, -1.5, 1.5), (x * 1.3, .5, 1.65)], .02, 6), "prop_steel", True)
    m.add(tube([(0, y - 1.3, 5.5), (0, 4.3, 1.65)], .012, 4), "prop_dark")
    m.add(tube([(0, y - 1.3, 5.5), (0, -4.4, .95)], .012, 4), "prop_dark")
    for i in range(3):
        m.box((-.7 + i * .7, -3.4 + (1.2 if kind else 0) * 0, .85), (.6, .6, .4), "prop_yellow" if i == 1 else "prop_grey", .04)
    return m


def sealions(kind):
    """A wooden float with sea lions asleep on it, one of them with its head up."""
    m = Model("sealions")
    m.box((0, 0, .22), (6.6, 4.2, .3), "dock_wood", .02)
    for x in (-2.6, 0, 2.6):
        m.box((x, 0, -.05), (.8, 4.0, .35), "prop_dark", .03)
    spots = [(-2.1, .6, .3), (-.9, -.7, 2.6), (.6, .7, .1), (1.9, -.5, 3.3), (2.2, 1.1, 1.2)][kind:]
    for i, (x, y, a) in enumerate(spots):
        up = i == 1 + kind
        c, s = math.cos(a), math.sin(a)
        put = lambda u, w, z: (x + c * u - s * w, y + s * u + c * w, z)
        mat = "sealion_dark" if i % 2 else "sealion"
        head = [(.95, 0, 1.15), (1.2, 0, 1.3)] if up else [(1.1, 0, .55), (1.38, 0, .5)]
        line = [(-1.15, 0, .43), (-.75, 0, .52), (-.1, 0, .66), (.5, 0, .72 if up else .62), (.85, 0, .95 if up else .58), *head]
        m.add(tube([put(*p) for p in line], [.05, .17, .31, .33, .21, .15, .06], 12), mat, True)
        for w in (-1, 1):
            m.add(tube([put(.45, w * .25, .55), put(.4, w * .6, .42), put(.15, w * .85, .39)], [.1, .09, .03], 6), mat, True)
            m.add(tube([put(-1.05, w * .05, .42), put(-1.35, w * .22, .4)], [.07, .03], 6), mat, True)
    return m


def hydrangea():
    """A round bush covered in flower heads."""
    import random
    r = random.Random(9)
    m = Model("hydrangea")
    for i in range(46):
        a, d = i * 2.39996, .74 * (i / 46) ** .5
        m.box((math.cos(a) * d, math.sin(a) * d, .58 - d * d * .7), (.24, .24, .2), "prop_leaf", .05, (r.random(), r.random(), r.random()))
    m.add(lathe([(.45, 0), (.72, .25), (.55, .5), (0, .68)], 12), "prop_leaf", True)
    for i in range(44):
        a, d = i * 2.39996, .74 * ((i + .5) / 44) ** .5
        z = .82 - d * d * .85
        v, f = lathe([(0, z + .06), (.05, z + .045), (.078, z - .01), (.04, z - .06)], 8, (math.cos(a) * d, math.sin(a) * d))
        m.add((v, f), ("flower_pink", "flower_white", "flower_pink", "flower_blue", "flower_pink")[i % 5], True)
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
        "tram_front": lambda: streetcar(True), "tram_mid": lambda: streetcar(False), "tram_cable": cable_car, "boat0": lambda: boat(0), "boat1": lambda: boat(1), "sealions0": lambda: sealions(0), "sealions1": lambda: sealions(1), "hydrangea": hydrangea}
for name, fn in JOBS.items():
    if ONLY and name not in ONLY:
        continue
    reset()
    save(name, fn())
if not ONLY or "walker" in ONLY:
    reset()
    walker()
print("PROPS_OK")
