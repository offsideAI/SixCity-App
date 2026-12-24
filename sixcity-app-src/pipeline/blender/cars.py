"""Parked cars. Usage: blender -b -P cars.py -- <out folder> [names] [--preview file.png]

Each body is a smooth skin over a few drawn curves: the plan outline, the bonnet and boot line, the waist and the roof.
Wheel arches are cut out of it, and lamps, grilles, shut lines and handles are drawn on the skin so that they follow its shape.
Generic shapes only: no maker's design or badge. Faces +Y, wheels touch z = 0."""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from common import Model, export, lathe, lod, material, mesh_object, reset, tube


def curve(points, x):
    """Smooth line through (x, y) points that never overshoots them."""
    p = points
    if x <= p[0][0]:
        return p[0][1]
    for i in range(len(p) - 1):
        if x <= p[i + 1][0]:
            s = [(p[k + 1][1] - p[k][1]) / (p[k + 1][0] - p[k][0]) for k in range(len(p) - 1)]
            m = [s[0], *[0 if s[k - 1] * s[k] <= 0 else 2 * s[k - 1] * s[k] / (s[k - 1] + s[k]) for k in range(1, len(s))], s[-1]]
            h = p[i + 1][0] - p[i][0]
            t = (x - p[i][0]) / h
            return (2 * t**3 - 3 * t * t + 1) * p[i][1] + (t**3 - 2 * t * t + t) * h * m[i] + (3 * t * t - 2 * t**3) * p[i + 1][1] + (t**3 - t * t) * h * m[i + 1]
    return p[-1][1]


# All lengths in metres; y runs from the tail (negative) to the nose.
#   deck: height of the bonnet, waist and boot   roof: height of the cabin   bow: how far the ends curve back at the corners
SPEC = {
    "sedan": dict(L=4.72, W=1.84, wheel=.335, axles=(-1.36, 1.44), sill=.21, tail_z=.36, nose_z=.23,
                  deck=[(-2.36, .985), (-2.2, 1.045), (-1.7, 1.06), (-1.2, 1.0), (0, .95), (.95, .97), (1.6, .87), (2.1, .76), (2.36, .64)],
                  roof=[(-1.98, 1.03), (-1.55, 1.19), (-1.0, 1.37), (-.45, 1.445), (0, 1.455), (.35, 1.42), (.85, 1.2), (1.32, .93)],
                  doors=(.86, -.18, -1.08), glass=(-1.33, .93), pillar=-.2, bow=(.2, .34), lamp=(.60, .70), tail=(.77, .90), grille=(.44, .60, .56)),
    "hatch": dict(L=4.28, W=1.79, wheel=.32, axles=(-1.27, 1.33), sill=.21, tail_z=.38, nose_z=.23,
                  deck=[(-2.14, .955), (-2.06, .985), (-1.5, 1.0), (0, .95), (.9, .97), (1.45, .9), (1.9, .78), (2.14, .64)],
                  roof=[(-2.09, .97), (-1.86, 1.25), (-1.62, 1.41), (-.9, 1.475), (-.2, 1.485), (.25, 1.44), (.75, 1.23), (1.24, .95)],
                  doors=(.82, -.2, -1.02), glass=(-1.5, .84), pillar=-.22, bow=(.16, .32), lamp=(.62, .73), tail=(.72, .90), grille=(.38, .56, .5)),
    "suv": dict(L=4.66, W=1.88, wheel=.37, axles=(-1.36, 1.38), sill=.3, tail_z=.46, nose_z=.32,
                deck=[(-2.33, 1.05), (-2.25, 1.085), (-1.6, 1.1), (0, 1.06), (.95, 1.09), (1.55, 1.04), (2.05, .94), (2.33, .76)],
                roof=[(-2.27, 1.08), (-2.08, 1.42), (-1.9, 1.61), (-1.1, 1.685), (-.2, 1.695), (.25, 1.65), (.78, 1.38), (1.2, 1.08)],
                doors=(.86, -.18, -1.1), glass=(-1.82, .86), pillar=-.2, bow=(.15, .3), lamp=(.76, .87), tail=(.80, .985), grille=(.5, .74, .58), clad=True),
    "van": dict(L=5.1, W=1.98, wheel=.35, axles=(-1.5, 1.52), sill=.23, tail_z=.42, nose_z=.25,
                deck=[(-2.55, 1.02), (-2.49, 1.055), (-1.6, 1.07), (0, 1.02), (1.1, 1.06), (1.75, 1.0), (2.3, .86), (2.55, .7)],
                roof=[(-2.5, 1.05), (-2.38, 1.42), (-2.2, 1.68), (-1.2, 1.755), (-.1, 1.765), (.5, 1.7), (1.1, 1.4), (1.68, 1.02)],
                doors=(1.05, -.12, -1.12), glass=(-2.1, 1.06), pillar=-.14, bow=(.14, .36), lamp=(.7, .82), tail=(.74, .96), grille=(.42, .64, .54)),
    "pickup": dict(L=5.7, W=2.02, wheel=.4, axles=(-1.75, 1.8), sill=.36, tail_z=.52, nose_z=.36,
                   deck=[(-2.85, 1.18), (-2.8, 1.22), (-1.0, 1.22), (.2, 1.18), (1.1, 1.2), (1.9, 1.17), (2.6, 1.08), (2.85, .92)],
                   roof=[(-.98, 1.2), (-.9, 1.6), (-.78, 1.8), (-.3, 1.87), (.35, 1.875), (.7, 1.83), (1.15, 1.52), (1.48, 1.2)],
                   doors=(1.12, .14, -.78), glass=(-.72, 1.1), pillar=.12, bow=(.06, .22), lamp=(.88, 1.02), tail=(.86, 1.14), grille=(.60, .90, .56), clad=True, bed=True),
}


class Car:
    def __init__(self, kind, paint="paint_car"):
        self.s, self.kind, self.paint, self.m = SPEC[kind], kind, paint, Model("car")
        s = self.s
        self.L, self.W = s["L"], s["W"]

    # --- the body skin
    def half_width(self, y):
        e = abs(y) / (self.L / 2)
        return self.W / 2 * (1 - (.055 if y > 0 else .04) * e**2.2) * (1 - .1 * max(0, (e - .9) / .1) ** 2)

    def section(self, y):
        s, L = self.s, self.L
        w, top = self.half_width(y), curve(s["deck"], y)
        end = max(0, (abs(y) - (L / 2 - .5)) / .5)
        low = s["sill"] + ((s["nose_z"] if y > 0 else s["tail_z"]) - s["sill"]) * end**1.5
        r = min(.10, (top - low) * .3)
        zs, mid = top - r, low + (top - low) * .5
        pts = [(0, low), (w * .5, low), (w * .9, low)]
        for k in range(5):  # rocker, rolling under
            a = k / 4 * math.pi / 2
            pts.append((w * (.9 + .055 * math.sin(a)), low + .07 * (1 - math.cos(a))))
        crease = low + (zs - low) * .80  # shoulder line
        for k in range(1, 9):
            z = low + .07 + (zs - low - .07) * k / 8
            u = (z - mid) / (zs - mid) if z > mid else (mid - z) / (mid - low)
            x = w * (1 - (.03 if z > mid else .045) * abs(u) ** 2.2)
            x += .009 * math.exp(-((z - crease) / .035) ** 2) * (1 - end)
            pts.append((x, z))
        x0 = pts[-1][0]
        rx = r * 1.35
        for k in range(1, 6):
            a = k / 5 * math.pi / 2
            pts.append((x0 - rx * (1 - math.cos(a)), zs + r * math.sin(a) * .86))
        x1, z1 = pts[-1]
        crown = r * .14 + .03 * (1 - end)
        for k in range(1, 7):
            x = x1 * (1 - k / 6)
            ridge = .010 * math.exp(-((x - x1 * .72) / .05) ** 2) if y > 1.1 else 0  # two folds along the bonnet
            pts.append((x, z1 + crown * (1 - (x / x1) ** 2) + ridge * (1 - end)))
        return pts

    def bend(self, x, y):
        """Rounds the nose and tail in plan."""
        front, h = y > 0, self.L / 2
        reach = max(0, (abs(y) - (h - .95)) / .95)
        b = self.s["bow"][1 if front else 0] * abs(x / (self.W / 2)) ** 2.6 * reach**1.4
        return y - b if front else y + b

    def skin(self):
        h = self.L / 2
        ys = [-h + h * 2 * k / 74 for k in range(75)]
        ys = sorted({round(y, 4) for y in ys} | {round(q * (h - d), 4) for q in (1, -1) for d in (.008, .025, .05)})
        rows = [[(x, self.bend(x, y), z) for x, z in self.section(y)] for y in ys]
        # Close the ends with rounded edges rather than a flat cut.
        for front in (False, True):
            base = rows[-1] if front else rows[0]
            cz = sum(p[2] for p in base) / len(base)
            for f, out in ((.965, .022), (.88, .036), (.6, .042), (.25, .044)):
                ring = [(x * f, self.bend(x * f, h if front else -h) + (out if front else -out), cz + (z - cz) * f) for x, y, z in base]
                rows.append(ring) if front else rows.insert(0, ring)
        n = len(rows[0])
        v = [(sx * x, y, z) for r in rows for sx in (1, -1) for x, y, z in r]
        at = lambda i, sx, k: i * 2 * n + (0 if sx > 0 else n) + k
        f = []
        for i in range(len(rows) - 1):
            for sx in (1, -1):
                for k in range(n - 1):
                    q = (at(i, sx, k), at(i + 1, sx, k), at(i + 1, sx, k + 1), at(i, sx, k + 1))
                    f.append(q if sx > 0 else q[::-1])
        for i, flip in ((0, False), (len(rows) - 1, True)):
            q = [at(i, 1, k) for k in range(n)] + [at(i, -1, k) for k in range(n - 1, -1, -1)]
            f.append(tuple(q[::-1] if flip else q))
        ob = mesh_object("skin", v, f, [self.paint, "prop_black"], [0] * len(f), smooth=True)
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0004)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(ob.data)
        bm.free()
        # Cut the wheel arches; the cutter's black faces become the wells.
        r = self.s["wheel"]
        for y in self.s["axles"]:
            for sx in (1, -1):
                pr = [(0, -.01), (r + .058, -.01), (r + .058, .5), (0, .5)]
                cv, cf = lathe(pr, 40)
                cv = [(sx * (self.W / 2 - .33 + p[2]), y + p[0], r + .012 + p[1]) for p in cv]
                c = mesh_object("cut", cv, cf, ["prop_black"], [0] * len(cf))
                b = bmesh.new()
                b.from_mesh(c.data)
                bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-5)
                bmesh.ops.recalc_face_normals(b, faces=b.faces)
                b.to_mesh(c.data)
                b.free()
                mod = ob.modifiers.new("arch", "BOOLEAN")
                mod.operation, mod.solver, mod.object, mod.material_mode = "DIFFERENCE", "EXACT", c, "TRANSFER"
                bpy.context.view_layer.objects.active = ob
                bpy.ops.object.modifier_apply(modifier="arch")
                bpy.data.objects.remove(c)
        me = ob.data
        self.tree = BVHTree.FromPolygons([p.co.copy() for p in me.vertices], [tuple(p.vertices) for p in me.polygons])
        names = [m.name for m in me.materials]
        groups = {}
        for p in me.polygons:
            groups.setdefault(names[p.material_index], []).append(tuple(p.vertices))
        verts = [tuple(p.co) for p in me.vertices]
        for name, faces in groups.items():
            used = sorted({i for q in faces for i in q})
            to = {i: k for k, i in enumerate(used)}
            self.m.add(([verts[i] for i in used], [tuple(to[i] for i in q) for q in faces]), name.split(".")[0], True)
        bpy.data.objects.remove(ob)

    # --- the cabin
    def cabin(self):
        s = self.s
        y0, y1 = s["roof"][0][0], s["roof"][-1][0]
        g0, g1 = s["glass"]
        ys = sorted({round(y0 + (y1 - y0) * k / 56, 4) for k in range(57)} | {g0, g1, s["pillar"] - .045, s["pillar"] + .045})
        peak = max(z for _, z in s["roof"])
        rows, info = [], []
        for y in ys:
            waist, top = curve(s["deck"], y) - .02, curve(s["roof"], y)
            h = max(top - waist, .004)
            w0 = self.half_width(y) * .925
            lean = .235 * h / (peak - .95)       # the sides lean in towards the roof
            w1 = w0 - lean * (peak - .95) * .75
            r = min(.085, h * .45)
            pts = [(w0 - (w0 - w1) * k / 6 * 1.0, waist + (h - r) * k / 6) for k in range(7)]
            x, z = pts[-1]
            for k in range(1, 5):
                a = k / 4 * math.pi / 2
                pts.append((x - r * 1.5 * (1 - math.cos(a)), z + r * math.sin(a) * .8))
            x, z = pts[-1]
            pts += [(x * (1 - k / 5), z + (r * .2 + .012) * (1 - (1 - k / 5) ** 2)) for k in range(1, 6)]
            rows.append([(px, y, pz) for px, pz in pts])
            info.append(h)
        # Windscreens bulge forwards in the middle.
        for r, y in zip(rows, ys):
            for k, (px, py, pz) in enumerate(r):
                edge = 1 - min(1, abs(px) / (self.W * .42)) ** 2
                slope = .13 * edge * max(0, (y - g1 + .15) / (y1 - g1 + .15)) - .07 * edge * max(0, (g0 - y) / (g0 - y0 + 1e-6))
                r[k] = (px, py + slope, pz)
        n = len(rows[0])
        v = [(sx * x, y, z) for r in rows for sx in (1, -1) for x, y, z in r]
        at = lambda i, sx, k: i * 2 * n + (0 if sx > 0 else n) + k
        out = {self.paint: [], "prop_glass": [], "prop_black": []}
        roof_z = lambda y: curve(s["roof"], y)
        for i in range(len(rows) - 1):
            a, b = ys[i], ys[i + 1]
            mid = (a + b) / 2
            steep = abs(roof_z(b) - roof_z(a)) / (b - a)
            rear = mid < g0 and steep > .2
            for sx in (1, -1):
                for k in range(n - 1):
                    if k < 6:
                        if abs(mid - s["pillar"]) < .045 or k == 0:
                            mat = "prop_black"
                        elif g0 <= mid <= g1 and k < 6:
                            mat = "prop_glass" if info[i] > .09 else "prop_black"
                        else:
                            mat = self.paint
                    elif k < 10:
                        mat = self.paint
                    elif mid > g1 - .28 and steep > .3 and info[i] > .02 or rear and info[i] > .1:
                        mat = "prop_glass"
                    else:
                        mat = self.paint
                    q = (at(i, sx, k), at(i + 1, sx, k), at(i + 1, sx, k + 1), at(i, sx, k + 1))
                    out[mat].append(q if sx > 0 else q[::-1])
        for mat, faces in out.items():
            used = sorted({i for q in faces for i in q})
            to = {i: k for k, i in enumerate(used)}
            self.m.add(([v[i] for i in used], [tuple(to[i] for i in q) for q in faces]), mat, True)
        self.cab = BVHTree.FromPolygons([Vector(p) for p in v], [q for f in out.values() for q in f])

    # --- things drawn on the skin
    def patch(self, outline, mat, d, off=.004, step=.045, both=True, tree=None):
        """Lays a flat outline, given as (across, up) seen along direction d, onto the skin."""
        from mathutils.geometry import tessellate_polygon
        import bmesh
        d = Vector(d).normalized()
        right = d.cross(Vector((0, 0, 1))).normalized()
        bm = bmesh.new()
        ring = [bm.verts.new((a, b, 0)) for a, b in outline]
        bm.faces.new(ring)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        for _ in range(7):
            long = [e for e in bm.edges if e.calc_length() > step]
            if not long:
                break
            bmesh.ops.subdivide_edges(bm, edges=long, cuts=1)
            bmesh.ops.triangulate(bm, faces=bm.faces[:])
        pts, ok = [], True
        for q in bm.verts:
            start = right * q.co.x + Vector((0, 0, q.co.y)) - d * 6
            hit, nor, _, _ = (tree or self.tree).ray_cast(start, d)
            if hit is None:
                ok = False
                break
            pts.append(hit - d * off)
        bm.verts.index_update()
        faces = [tuple(q.index for q in f.verts) for f in bm.faces]
        bm.free()
        if not ok:
            return
        for sx in ((1, -1) if both else (1,)):
            self.m.add(([(p.x * sx, p.y, p.z) for p in pts], [f if sx > 0 else f[::-1] for f in faces]), mat, True)

    def line(self, pts, width=.009, mat="prop_black", tree=None):
        """A shut line: a thin dark strip on the side of the car through (y, z) points, or over the top through (x, y)."""
        for (a, b), (c, e) in zip(pts, pts[1:]):
            L = math.hypot(c - a, e - b)
            nx, ny = -(e - b) / L * width / 2, (c - a) / L * width / 2
            # Seen from the car's right, "across" runs along +y.
            self.patch([(a - nx, b - ny), (c - nx, e - ny), (c + nx, e + ny), (a + nx, b + ny)], mat, (-1, 0, 0), .0025, .09, tree=tree)

    def details(self):
        s, L, W, h = self.s, self.L, self.W, self.L / 2
        low = s["sill"]
        # Doors.
        for y in s["doors"]:
            z1 = curve(s["deck"], y) - .06
            self.line([(y, low + .1), (y + .012, (low + z1) / 2), (y, z1)])
        yf, yr = s["doors"][0], s["doors"][-1]
        self.line([(yr, low + .1), (yf, low + .1)])
        for y in (s["doors"][1] + .13, s["doors"][2] + .13):
            z = curve(s["deck"], y) - .17
            self.patch([(y, z), (y + .19, z), (y + .19, z + .032), (y, z + .032)], self.paint, (-1, 0, 0), .024)
            self.patch([(y + .01, z - .012), (y + .18, z - .012), (y + .18, z + .004), (y + .01, z + .004)], "prop_black", (-1, 0, 0), .003)
        fy = s["axles"][0] + .06
        fz = curve(s["deck"], fy) - .2
        self.line([(fy + .08 * math.cos(t), fz + .08 * math.sin(t)) for t in [k * math.tau / 12 for k in range(13)]], .006)
        # Black sills, and black arches on tall cars.
        self.patch([(s["axles"][0] + s["wheel"] + .06, low + .015), (s["axles"][1] - s["wheel"] - .06, low + .015), (s["axles"][1] - s["wheel"] - .06, low + (.13 if s.get("clad") else .07)), (s["axles"][0] + s["wheel"] + .06, low + (.13 if s.get("clad") else .07))], "prop_black", (-1, 0, 0), .005, .1)
        r = s["wheel"]
        for y in s["axles"]:
            R0, R1 = r + .054, r + (.115 if s.get("clad") else .068)
            c = (y, r + .012)
            A = [math.radians(a) for a in range(-8, 189, 7)]
            for a, b in zip(A, A[1:]):
                q = [(c[0] + math.cos(t) * R, c[1] + math.sin(t) * R) for t, R in ((a, R0), (b, R0), (b, R1), (a, R1))]
                self.patch(q, "prop_black" if s.get("clad") else self.paint, (-1, 0, 0), .009, .2)
        # Front: seen from ahead, "across" is x reversed.
        F, B = (0, -1, 0), (0, 1, 0)
        z0, z1 = s["lamp"]
        lamp = lambda g, i=0: [(-(W * .455 - i), z1 + .012 + g - i * .4), (-(W * .455 - i), z0 + .02 - g + i * .3), (-(W * .30), z0 - .005 - g + i * .4), (-(W * .215 + i), z0 + .025 - g + i * .4), (-(W * .225 + i), z1 - .03 + g - i * .4)]
        self.patch(lamp(.012), "prop_black", F, .003)
        self.patch(lamp(0, .018), "prop_lamp", F, .008)
        for cx in (.40, .315):  # projector lenses
            c = (-(W * cx), (z0 + z1) / 2 + .002)
            self.patch([(c[0] + .03 * math.cos(t), c[1] + .03 * math.sin(t)) for t in [k * math.tau / 14 for k in range(14)]], "prop_headlight", F, .013)
        self.patch([(-(W * .45), z1 + .004), (-(W * .45), z1 - .012), (-(W * .24), z1 - .036), (-(W * .24), z1 - .022)], "prop_headlight", F, .012)
        g0, g1, gw = s["grille"]
        gx = W * gw / 2
        self.patch([(-gx, g1), (-gx * .9, g0), (gx * .9, g0), (gx, g1)], "prop_black", F, .004, both=False)
        n = 6 if s.get("clad") else 4
        for k in range(1, n):
            z = g0 + (g1 - g0) * k / n
            self.patch([(-gx * .92, z - .006), (gx * .92, z - .006), (gx * .92, z + .006), (-gx * .92, z + .006)], "prop_dark", F, .012, both=False)
        self.patch([(-gx * 1.01, g1), (-gx * 1.01, g1 + .014), (gx * 1.01, g1 + .014), (gx * 1.01, g1)], "prop_steel", F, .010, both=False)
        lo = s["nose_z"] + .045
        self.patch([(-W * .34, lo + .085), (-W * .36, lo), (W * .36, lo), (W * .34, lo + .085)], "prop_black", F, .005, both=False)
        self.patch([(-W * .44, lo + .13), (-W * .445, lo + .03), (-W * .385, lo + .02), (-W * .385, lo + .1)], "prop_black", F, .005)
        zp = (g0 + lo + .085) / 2
        self.plate(zp if g0 - lo > .24 else lo + .1, h, 1)
        # Rear.
        z0, z1 = s["tail"]
        tall = z1 - z0 > .17
        rear = [(W * .468, z1), (W * .47, z0), (W * (.36 if tall else .27), z0 + .015), (W * (.375 if tall else .25), z1 - .015)]
        grow = lambda k: [(x + (.012 if x > W * .4 else -.012) * k, z + (.012 if z > (z0 + z1) / 2 else -.012) * k) for x, z in rear]
        self.patch(grow(1), "prop_black", B, .003)
        self.patch(rear, "prop_taillight", B, .009)
        cx = W * (.42 if tall else .36)
        self.patch([(cx - .05, z0 + .035), (cx + .05, z0 + .035), (cx + .05, z0 + .065), (cx - .05, z0 + .065)], "prop_lamp", B, .013)
        if not s.get("bed"):
            self.patch([(-W * .25, z1 - .035), (-W * .25, z1 - .05), (W * .25, z1 - .05), (W * .25, z1 - .035)], "prop_steel" if tall else "prop_taillight", B, .006, both=False)
        lo = s["tail_z"]
        self.patch([(-W * .43, lo + .13), (-W * .41, lo + .02), (W * .41, lo + .02), (W * .43, lo + .13)], "prop_black", B, .005, both=False)
        self.patch([(W * .43, lo + .19), (W * .43, lo + .165), (W * .33, lo + .165), (W * .33, lo + .19)], "prop_taillight", B, .008)
        # Boot or tailgate shut lines.
        zt = lo + .24
        for q in ([(-W * .37, z0 - .03), (W * .37, z0 - .03)],) if not tall else ([(-W * .355, zt), (W * .355, zt)], [(-W * .355, zt), (-W * .362, z1)], [(W * .355, zt), (W * .362, z1)]):
            (a, b), (c, e) = q
            t = .0045
            self.patch([(a - t, b - t), (c + t, e - t), (c + t, e + t), (a - t, b + t)] if b == e else [(a - t, b), (a + t, b), (c + t, e), (c - t, e)], "prop_black", B, .003, both=False)
        self.plate(z0 - (.12 if not tall else .0) if not tall else (z0 + zt) / 2 + .06, -h, -1)
        # Bonnet shut line, drawn from above.
        self.over([(W * .405, s["roof"][-1][0] - .02), (W * .40, h - .75), (W * .36, h - .42)])
        # Mirrors on short arms.
        my = s["glass"][1] - .02
        mz = curve(s["deck"], my) + .085
        mx = self.half_width(my) * .925
        for sx in (1, -1):
            self.m.box((sx * (mx + .03), my, mz - .045), (.12, .05, .03), "prop_black", .01)
            self.m.box((sx * (mx + .125), my + .01, mz + .01), (.19, .11, .135), self.paint, .045, (0, 0, sx * -.18))
            self.m.box((sx * (mx + .125), my - .052, mz + .01), (.155, .012, .1), "prop_glass", .004, (0, 0, sx * -.18))
        # Wipers, aerial, exhaust.
        if not s.get("bed"):
            top = curve(s["roof"], -.75)
            self.m.box((0, s["roof"][2][0] + .25, curve(s["roof"], s["roof"][2][0] + .25) + .05), (.035, .13, .05), "prop_black", .014, (.2, 0, 0))
        if s.get("clad") and not s.get("bed"):
            for sx in (1, -1):
                ys = [s["glass"][0] + .1 + k * (s["glass"][1] - .75 - s["glass"][0]) / 8 for k in range(9)]
                pts = []
                for y in ys:
                    hit = self.cab.ray_cast(Vector((sx * W * .335, y, 4)), Vector((0, 0, -1)))[0]
                    if hit:
                        pts.append((hit.x, hit.y, hit.z + (.035 if y not in (ys[0], ys[-1]) else .0)))
                if len(pts) > 3:
                    self.m.add(tube(pts, .014, 6), "prop_black", True)
        if s.get("bed"):  # an open load bed behind the cabin
            y0, y1, z = -h + .12, s["roof"][0][0] - .06, curve(s["deck"], -1.6)
            self.m.box((0, (y0 + y1) / 2, z + .045), (W * .84, y1 - y0, .03), "prop_black", .004)
            for sx in (1, -1):
                self.m.box((sx * W * .425, (y0 + y1) / 2, z + .04), (.07, y1 - y0 + .06, .055), "prop_black", .012)
            self.m.box((0, -h - .03, s["tail_z"] + .06), (W * .86, .16, .15), "prop_steel", .03)
        self.m.box((0, 0, low + .02), (W * .8, L * .8, .12), "prop_black")

    def over(self, pts, width=.009):
        for (a, b), (c, e) in zip(pts, pts[1:]):
            n = max(int(math.hypot(c - a, e - b) / .08), 1)
            for sx in (1, -1):
                row = []
                for k in range(n + 1):
                    x, y = a + (c - a) * k / n, b + (e - b) * k / n
                    hit = self.tree.ray_cast(Vector((sx * x, y, 4)), Vector((0, 0, -1)))[0]
                    if hit:
                        row += [(hit.x - width / 2, hit.y, hit.z + .0025), (hit.x + width / 2, hit.y, hit.z + .0025)]
                self.m.add((row, [(2 * k, 2 * k + 1, 2 * k + 3, 2 * k + 2) for k in range(len(row) // 2 - 1)]), "prop_black")

    def plate(self, z, y, way):
        hit = self.tree.ray_cast(Vector((0, y + way * 2, z)), Vector((0, -way, 0)))[0]
        yy = (hit.y if hit else y) + way * .014
        self.m.box((0, yy, z), (.32, .014, .165), "prop_black", .004)
        self.m.box((0, yy + way * .008, z), (.30, .008, .148), "prop_plate", .003)

    def wheels(self):
        s = self.s
        r, wide = s["wheel"], .215 if not s.get("clad") else .235
        rim = r * .70
        for i, y in enumerate(s["axles"]):
            for sx in (1, -1):
                cx = sx * (self.half_width(y) - wide / 2 - .022)
                put = lambda q: [(cx + p[2] * sx, y + p[0], r + p[1]) for p in q]
                hw = wide / 2
                tyre = [(rim, -hw * .8), (rim + .012, -hw * .93), (r * .9, -hw), (r * .972, -hw * .86), (r, -hw * .6), (r, hw * .6), (r * .972, hw * .86), (r * .9, hw), (rim + .02, hw * .95), (rim, hw * .84), (rim, hw * .3)]
                v, f = lathe(tyre, 36)
                self.m.add((put(v), f), "prop_tyre", True)
                v, f = lathe([(rim, hw * .84), (rim - .012, hw * .86), (rim - .022, hw * .7), (rim - .03, -hw * .2), (0, -hw * .25)], 36)
                self.m.add((put(v), f), "prop_dark", True)
                v, f = lathe([(rim + .001, hw * .85), (rim - .006, hw * .9), (rim - .016, hw * .84)], 36)
                self.m.add((put(v), f), "prop_rim", True)
                v, f = lathe([(0, .012), (rim * .7, .012), (rim * .7, -.012)], 28)  # brake disc
                self.m.add((put(v), f), "prop_steel", True)
                n = {"sedan": 10, "hatch": 5, "suv": 5, "van": 7, "pickup": 6}[self.kind]
                for k in range(n):
                    for side in ((-1, 1) if n < 7 else (0,)):  # pairs of spokes, or single thin ones
                        a = k * math.tau / n + .2
                        spread = side * .13
                        w0, w1 = (.020, .017) if n < 7 else (.022, .015)
                        P = []
                        for rad, x, w in ((r * .10, hw * .52, w0), (rim * .55, hw * .66, (w0 + w1) / 2), (rim - .012, hw * .76, w1)):
                            ang = a + spread * (.35 + .65 * rad / rim)
                            c, t = (math.cos(ang) * rad, math.sin(ang) * rad), (-math.sin(ang), math.cos(ang))
                            for q, dx in ((-1, 0), (1, 0), (1, -.03), (-1, -.03)):
                                P.append((c[0] + t[0] * w * q, c[1] + t[1] * w * q, x + dx))
                        F = [(j * 4 + q, j * 4 + (q + 1) % 4, j * 4 + 4 + (q + 1) % 4, j * 4 + 4 + q) for j in range(2) for q in range(4)]
                        self.m.add((put(P), F), "prop_rim", False)
                v, f = lathe([(0, hw * .62), (r * .10, hw * .6), (r * .15, hw * .5), (r * .15, hw * .3)], 20)
                self.m.add((put(v), f), "prop_rim", True)

    def make(self):
        self.skin()
        self.cabin()
        self.details()
        self.wheels()
        X, Y = self.W / 2 + .5, self.L / 2 + .5
        self.m.add(([(-X, -Y, .015), (X, -Y, .015), (X, Y, .015), (-X, Y, .015)], [(0, 1, 2, 3)]), "contact")
        return self.m


def preview(path, kinds, back=False):
    """A quick studio picture of every car from the front and the back."""
    reset()
    look = {"paint_car": ((.45, .02, .02), .3, .28), "prop_glass": ((.012, .015, .017), 0, .06), "prop_black": ((.02, .02, .021), 0, .5), "prop_dark": ((.05, .05, .055), .3, .45), "prop_tyre": ((.02, .02, .02), 0, .8),
            "prop_rim": ((.6, .61, .63), .9, .25), "prop_steel": ((.55, .56, .58), .9, .25), "prop_plate": ((.8, .8, .82), 0, .5), "prop_headlight": ((.9, .92, .95), 0, .1), "prop_lamp": ((.35, .37, .4), .6, .12), "prop_taillight": ((.4, .01, .01), 0, .12)}
    paints = [(.45, .015, .02), (.7, .71, .72), (.03, .035, .045), (.05, .12, .24), (.3, .31, .33)]
    for i, k in enumerate(kinds):
        ob = Car(k, f"paint_{list(SPEC).index(k)}").make().build()
        ob.location = (i * 3.4, 0, 0)
        ob.rotation_euler = (0, 0, math.pi * back)
    for m in bpy.data.materials:
        n = m.name.split(".")[0]
        m.use_nodes = True
        b = m.node_tree.nodes.get("Principled BSDF")
        c, metal, rough = look.get(n, ((.5, .5, .5), 0, .5)) if not n.startswith("paint_") else (paints[int(n[6:]) % 5], .35, .3)
        b.inputs["Base Color"].default_value, b.inputs["Metallic"].default_value, b.inputs["Roughness"].default_value = (*c, 1), metal, rough
        if n.startswith("paint_"):
            b.inputs["Coat Weight"].default_value, b.inputs["Coat Roughness"].default_value = 1, .03
        if n == "contact":
            b.inputs["Alpha"].default_value = 0
    bpy.ops.mesh.primitive_plane_add(size=200)
    g = material("floor")
    g.use_nodes = True
    g.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.12, .12, .12, 1)
    bpy.context.object.data.materials.append(g)
    sc = bpy.context.scene
    w = sc.world = bpy.data.worlds.new("w")
    w.use_nodes = True
    env = w.node_tree.nodes.new("ShaderNodeTexEnvironment")
    env.image = bpy.data.images.load(str(pathlib.Path(__file__).parents[2] / "unity/Assets/SixCity/Art/Textures/sky.hdr"))
    w.node_tree.links.new(env.outputs[0], w.node_tree.nodes["Background"].inputs[0])
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    mid = (len(kinds) - 1) * 1.7
    cam.location = (mid + 3.4 + len(kinds), 5 + len(kinds) * 2.1, 2.2)
    cam.rotation_euler = (Vector((mid, .3, .6)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 40
    sc.render.engine = "CYCLES"
    sc.cycles.samples, sc.cycles.use_denoising = 24, True
    try:
        p = bpy.context.preferences.addons["cycles"].preferences
        p.compute_device_type = "METAL"
        p.get_devices()
        for d in p.devices:
            d.use = True
        sc.cycles.device = "GPU"
    except Exception as e:
        print("CPU render:", e)
    sc.view_settings.view_transform = "AgX"
    sc.render.resolution_x, sc.render.resolution_y = 1500, 700
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


args = sys.argv[sys.argv.index("--") + 1:]
if "--preview" in args:
    i = args.index("--preview")
    preview(args[i + 1], [a for a in args[i + 2:] if a != "--back"] or list(SPEC), "--back" in args)
else:
    for i, kind in enumerate(SPEC):
        reset()
        ob = Car(kind).make().build()
        ob.name = f"car{i}_LOD0"
        lod(ob, f"car{i}_LOD1", .3)
        lod(ob, f"car{i}_LOD2", .07)
        export(pathlib.Path(args[0]) / f"car{i}.fbx")
print("CARS_OK")
