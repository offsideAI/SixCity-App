"""Five street trees with bark, leaf cards and three levels of detail. Vertex colour: R light, G wind, B hue."""
import math, pathlib, random, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import bpy
from mathutils import Vector
from common import Model, export, material, reset, tube

OUT = pathlib.Path(sys.argv[sys.argv.index("--") + 1])
ONLY = sys.argv[sys.argv.index("--") + 2:]
# name, height, crown radius, crown base share, crown shape power, atlas cell, card size, branches
KINDS = [("tree0", 12, 4.6, .26, 2.2, (0, 1), 1.5, 13), ("tree1", 11, 4.4, .3, 1.7, (1, 1), 1.45, 12), ("tree2", 12, 3.8, .2, 2.0, (0, 0), 1.4, 13),
         ("tree3", 14, 5.4, .32, 2.6, (0, 1), 1.7, 14), ("tree4", 13, 5.0, .34, 1.8, (1, 0), 1.5, 14),
         ("tree6", 14, 6.6, .42, 1.5, (0, 0), 1.35, 13)]  # a Monterey cypress: dark, wide and flat-topped


def tree(name, H, R, base, power, cell, card, branches, lod, seed):
    rnd = random.Random(seed)
    v, f, mats, col, nor, uv = [], [], [], [], [], []
    z0, zc = H * base, H * (base + 1) / 2
    hz = (H - z0) / 2

    def add(vf, smooth_center=None):
        k = len(v)
        v.extend(vf[0])
        n = 10 if lod == 0 else 6
        for q in vf[1]:
            f.append(tuple(i + k for i in q))
            mats.append(0)
            for i in q:
                a = (i % n) / n * 2
                uv.append((a if not (i % n == 0 and q.index(i) in (1, 2)) else 2, vf[0][i][2] * .5))
                col.append((.8, 0, .5, 1))
                nor.append(None)

    def envelope(p):
        u = abs((p.z - zc) / hz)
        return (Vector((p.x, p.y, 0)).length / R) ** power + u ** power

    tips = []
    lean = Vector((rnd.uniform(-.3, .3), rnd.uniform(-.3, .3), 0))
    r0 = H * .0165
    trunk = [Vector((0, 0, -.2)), Vector((0, 0, .4)), Vector((0, 0, z0 * .6)) + lean * .2, Vector((0, 0, z0)) + lean * .5, Vector((0, 0, H * .62)) + lean, Vector((0, 0, H * .86)) + lean]
    if lod < 2:
        add(tube([tuple(p) for p in trunk], [r0 * 1.7, r0 * 1.1, r0 * .92, r0 * .8, r0 * .42, r0 * .1], 10 if lod == 0 else 6))
    else:
        add(tube([tuple(trunk[0]), tuple(trunk[3]), tuple(trunk[4])], [r0 * 1.3, r0 * .8, r0 * .2], 6))
    for b in range(branches):
        t = b / branches
        s = trunk[3].lerp(trunk[5], t * .9)
        a = b * 2.4 + rnd.uniform(-.3, .3)
        reach = R * (.95 - .5 * t) * rnd.uniform(.75, 1)
        e = s + Vector((math.cos(a) * reach, math.sin(a) * reach, reach * rnd.uniform(.35, .75)))
        m = s.lerp(e, .5) + Vector((0, 0, -reach * .08))
        if lod < 2:
            add(tube([tuple(s), tuple(m), tuple(e)], [r0 * .42, r0 * .26, r0 * .07], 10 if lod == 0 else 6, False))
        tips += [e, m.lerp(e, .5)]

    n = {0: 620, 1: 210, 2: 46}[lod]
    size = card * {0: 1, 1: 1.6, 2: 3.0}[lod]
    count = tries = 0
    while count < n and tries < n * 30:
        tries += 1
        if rnd.random() < .5 and lod < 2:
            p = rnd.choice(tips) + Vector((rnd.gauss(0, .9), rnd.gauss(0, .9), rnd.gauss(0, .7)))
        else:
            d = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized() * rnd.uniform(.55, 1) ** .5
            p = Vector((d.x * R, d.y * R, zc + d.z * hz))
        q = envelope(p)
        if q > 1.05 or p.z < z0 * .9:
            continue
        count += 1
        out = (p - Vector((0, 0, zc - hz * .35))).normalized()
        side = out.cross(Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1)))).normalized()
        up = (side.cross(out) + out * rnd.uniform(-.2, .9)).normalized()
        w = size * rnd.uniform(.75, 1.2) / 2
        k = len(v)
        for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            v.append(tuple(p + side * sx * w + up * sy * w))
        f.append((k, k + 1, k + 2, k + 3))
        mats.append(1)
        light = (.45 if name == "tree6" else 1) * min(1, max(0, .15 + .85 * q)) * (.7 + .3 * (p.z - z0) / (H - z0))
        hue = rnd.random()
        for sx, sy in ((0, 0), (1, 0), (1, 1), (0, 1)):
            uv.append(((cell[0] + .01 + sx * .98) / 2, (cell[1] + .01 + sy * .98) / 2))
            col.append((light, .35 + .65 * min(q, 1), hue, 1))
            nor.append(tuple((out + Vector((0, 0, .25))).normalized()))

    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in v], [], f)
    me.materials.append(material("bark"))
    me.materials.append(material("leaves"))
    me.polygons.foreach_set("material_index", mats)
    me.polygons.foreach_set("use_smooth", [True] * len(f))
    lay = me.uv_layers.new(name="UVMap")
    lay.data.foreach_set("uv", [c for p in uv for c in p])
    ca = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    ca.data.foreach_set("color", [c for p in col for c in p])
    me.update()
    base_n = [tuple(c.vector) for c in me.corner_normals]
    me.normals_split_custom_set([n or b for n, b in zip(nor, base_n)])
    ob = bpy.data.objects.new(f"{name}_LOD{lod}", me)
    bpy.context.collection.objects.link(ob)


def palm(lod):
    """A date palm: a thick scarred trunk under a crown of arching fronds."""
    rnd = random.Random(5)
    m = Model("tree5")
    H = 9.0
    rings = {0: 26, 1: 10, 2: 3}[lod]
    pts = [(0, 0, -.2)] + [(0, 0, H * (i + .5) / rings) for i in range(rings)] + [(0, 0, H + .3)]
    m.add(tube(pts, [.46] + [.36 + .035 * (i % 2) for i in range(rings)] + [.5], {0: 12, 1: 8, 2: 5}[lod]), "bark", True)
    count, parts = {0: (54, 13), 1: (34, 6), 2: (16, 3)}[lod]
    for i in range(count):
        a, tier = i * 2.39996, i / count
        rise, reach = 1.35 - 1.75 * tier, rnd.uniform(3.0, 3.7)
        c, s = math.cos(a), math.sin(a)
        def at(t):
            r = reach * t
            return Vector((c * r * math.cos(rise * .6) + c * .2, s * r * math.cos(rise * .6) + s * .2, H + .2 + r * math.sin(rise) * .85 - 1.15 * t * t * reach * .5))
        side = Vector((-s, c, 0))
        v, f = [], []
        for k in range(parts):
            t0, t1 = .1 + .9 * k / parts, .1 + .9 * (k + 1) / parts
            p, q = at(t0), at(t1)
            w = .55 * math.sin(math.pi * min(.12 + t0 * .95, 1)) ** .6 + .05
            for d in (-1, 1):
                j = len(v)
                if lod == 0:  # leaflets, with gaps that let the sky through
                    v += [tuple(p), tuple(p.lerp(q, .62)), tuple(p.lerp(q, 1.3) + side * d * w + Vector((0, 0, -.32 * w)))]
                    f.append((j, j + 1, j + 2))
                else:
                    v += [tuple(p), tuple(q), tuple(q + side * d * w * .75 + Vector((0, 0, -.25 * w))), tuple(p + side * d * w * .75 + Vector((0, 0, -.25 * w)))]
                    f.append((j, j + 1, j + 2, j + 3))
        n = len(v)  # seen from below as well
        m.add((v + v, f + [tuple(x + n for x in q[::-1]) for q in f]), "palm_leaf")
    ob = m.build(recalc=False)
    ob.name = f"tree5_LOD{lod}"


if not ONLY or "tree5" in ONLY:
    reset()
    for l in range(3):
        palm(l)
    export(OUT / "tree5.fbx")
for i, k in enumerate(KINDS):
    if ONLY and k[0] not in ONLY:
        continue
    reset()
    for l in range(3):
        tree(*k, l, 11 + i)
    export(OUT / f"{k[0]}.fbx")
print("TREES_OK")
