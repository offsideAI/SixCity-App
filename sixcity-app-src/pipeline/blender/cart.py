"""The golf cart, its folding rotors, and the rental kiosk. Usage: blender -b -P cart.py -- <out folder>. Faces +Y, wheels touch z = 0."""
import math, pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import bpy
from common import Model, export, lathe, reset, tube

OUT = pathlib.Path(sys.argv[sys.argv.index("--") + 1])


def shell(m, sections, mat, close=True):
    """Loft half-profiles (x, z), mirrored, along y."""
    v, f, n = [], [], len(sections[0][1])
    for y, half in sections:
        v += [(x, y, z) for x, z in half] + [(-x, y, z) for x, z in reversed(half)]
    k = 2 * n
    for i in range(len(sections) - 1):
        for j in range(k):
            a = (j + 1) % k
            f.append((i * k + j, i * k + a, (i + 1) * k + a, (i + 1) * k + j))
    if close:
        f += [tuple(range(k)), tuple((len(sections) - 1) * k + j for j in range(k))[::-1]]
    m.add((v, f), mat, True)


def body():
    m = Model("body")
    # Front cowl, then the floor, then the rear box: one painted shell each, with rounded shoulders.
    shell(m, [(.62, [(.52, .3), (.57, .5), (.56, .78), (.5, .9), (.3, .95)]), (.8, [(.54, .29), (.6, .48), (.59, .76), (.52, .88), (.3, .93)]), (1.0, [(.52, .3), (.59, .45), (.57, .69), (.49, .8), (.28, .84)]),
              (1.15, [(.46, .33), (.52, .45), (.49, .6), (.42, .69), (.24, .72)]), (1.22, [(.36, .38), (.4, .46), (.38, .55), (.32, .6), (.18, .62)])], "cart_paint")
    shell(m, [(-1.2, [(.42, .4), (.5, .48), (.5, .66), (.44, .72), (.2, .73)]), (-1.12, [(.5, .34), (.58, .45), (.58, .7), (.52, .77), (.24, .78)]), (-.7, [(.54, .3), (.6, .44), (.6, .72), (.54, .79), (.25, .8)]), (-.28, [(.53, .3), (.59, .42), (.59, .62), (.53, .68), (.25, .69)])], "cart_paint")
    m.box((0, .2, .3), (1.1, 1.0, .08), "cart_floor", .02)
    m.box((0, .2, .345), (.98, .86, .012), "cart_mat")
    for s in (1, -1):
        m.box((s * .575, .18, .3), (.07, 1.0, .12), "cart_paint", .025)
        m.box((s * .43, 1.13, .6), (.17, .12, .1), "prop_headlight", .035, (0, 0, -s * .3))
        m.box((s * .45, -1.19, .6), (.1, .05, .12), "prop_taillight", .015)
        for y in (.86, -.76):  # wheel arches
            a = [(s * .607, y + math.cos(t) * .3, .24 + math.sin(t) * .3) for t in [k * math.pi / 11 for k in range(-1, 13)]]
            m.add((a, [tuple(range(len(a)))]), "prop_black")
            m.add(tube([(s * .612, y + math.cos(t) * .3, .24 + math.sin(t) * .3) for t in [k * math.pi / 14 for k in range(-1, 16)]], .016, 6), "cart_floor", True)
    m.box((0, 1.215, .42), (.8, .09, .1), "cart_floor", .035)
    m.box((0, -1.225, .4), (.95, .09, .1), "cart_floor", .035)
    m.box((0, 1.205, .52), (.28, .02, .1), "prop_plate", .008)
    m.box((0, -1.215, .55), (.28, .02, .13), "prop_plate", .008)
    # Bench: cushion, back and piping.
    m.box((0, -.3, .77), (1.04, .52, .15), "cart_seat", .055)
    m.box((0, -.6, 1.12), (1.04, .13, .46), "cart_seat", .05, (.2, 0, 0))
    m.add(tube([(-.5, -.045, .8), (.5, -.045, .8)], .012, 6), "cart_paint", True)
    for s in (1, -1):
        m.add(tube([(s * .56, -.1, .72), (s * .57, -.12, .96), (s * .57, -.5, .98), (s * .55, -.58, .9)], .018, 8), "prop_steel", True)
    # Dash with a screen, cup holders and pedals.
    m.box((0, .56, .92), (1.02, .24, .12), "cart_floor", .04)
    m.box((.02, .47, .99), (.24, .03, .14), "cart_screen", .012, (-.35, 0, 0))
    for x in (.36, .47):
        m.add(lathe([(.034, .98), (.042, .98), (.042, .985), (.034, .985)], 12, (x, .53)), "prop_steel")
    for x in (-.32, -.18):
        m.box((x, .52, .42), (.07, .02, .12), "prop_steel", .008, (-.5, 0, 0))
    # Roof on four posts, windscreen with a thin frame.
    front, back = .72, -.78
    for s in (1, -1):
        m.add(tube([(s * .52, front, .86), (s * .5, front - .12, 1.86)], .021, 8), "prop_dark", True)
        m.add(tube([(s * .52, back, .78), (s * .5, back + .02, 1.86)], .021, 8), "prop_dark", True)
    m.add(tube([(-.5, .7, .97), (.5, .7, .97)], .014, 6), "prop_dark", True)
    m.add(([(-.5, .7, .97), (.5, .7, .97), (.485, .605, 1.83), (-.485, .605, 1.83)], [(0, 1, 2, 3)]), "cart_glass")
    shell(m, [(-1.02, [(.5, 1.87), (.54, 1.89), (.5, 1.925), (.2, 1.945)]), (-.9, [(.58, 1.86), (.625, 1.885), (.58, 1.935), (.25, 1.965)]), (0, [(.59, 1.86), (.635, 1.885), (.59, 1.945), (.25, 1.98)]), (.72, [(.58, 1.86), (.625, 1.885), (.58, 1.935), (.25, 1.965)]), (.86, [(.5, 1.87), (.54, 1.89), (.5, 1.925), (.2, 1.945)])], "cart_roof")
    # Mirror and rental tag.
    m.box((0, .56, 1.76), (.24, .03, .07), "prop_dark", .012)
    m.box((-.3, .69, 1.02), (.12, .004, .16), "cart_tag", 0, (-.12, 0, 0))
    m.build()


def wheels():
    for name, x, y in (("wheel_FL", -.52, .86), ("wheel_FR", .52, .86), ("wheel_RL", -.52, -.76), ("wheel_RR", .52, -.76)):
        m, s, r = Model(name), 1 if x > 0 else -1, .23
        turn = lambda vf: ([(p[2] * s, p[0], p[1]) for p in vf[0]], vf[1])
        m.add(turn(lathe([(.12, -.085), (.2, -.09), (.228, -.06), (r, 0), (.228, .06), (.2, .09), (.12, .085)], 26)), "prop_tyre", True)
        m.add(turn(lathe([(0, .055), (.03, .06), (.05, .045), (.105, .05), (.128, .08)], 26)), "prop_rim", True)
        for k in range(6):
            a = k * math.tau / 6
            m.box((s * .055, math.cos(a) * .075, math.sin(a) * .075), (.02, .028, .07), "prop_rim", .006, (a - math.pi / 2, 0, 0))
        m.build((x, y, r))
    m = Model("steering")
    m.add(tube([(math.cos(t) * .165, math.sin(t) * .165, 0) for t in [k * math.tau / 28 for k in range(29)]], .014, 8, False), "prop_black", True)
    for a in (math.pi / 2, math.pi * 7 / 6, math.pi * 11 / 6):
        m.add(tube([(0, 0, -.02), (math.cos(a) * .16, math.sin(a) * .16, 0)], .011, 6), "prop_dark", True)
    m.add(tube([(0, 0, 0), (0, 0, -.3)], .02, 8), "prop_dark", True)
    ob = m.build((-.25, .36, 1.08))
    ob.rotation_euler = (math.radians(38), 0, 0)
    bpy.context.view_layer.update()


def rotors():
    """Four ducted fans on arms that fold along the roof. Each arm pivots at its roof corner."""
    for i, (sx, sy) in enumerate(((-1, 1), (1, 1), (-1, -1), (1, -1))):
        px, py = sx * .5, sy * .62
        arm = Model(f"arm_{i}")
        dx, dy = sx * .62, sy * .34
        arm.add(tube([(0, 0, 0), (dx * .5, dy * .5, .045), (dx, dy, .05)], [.035, .03, .03], 10), "prop_dark", True)
        arm.add(lathe([(.40, 0), (.43, .015), (.44, .06), (.43, .12), (.40, .13), (.385, .06), (.40, 0)], 36, (dx, dy)), "cart_paint", True)
        arm.add(lathe([(0, .0), (.06, .0), (.07, .06), (.05, .11), (0, .13)], 14, (dx, dy)), "prop_dark", True)
        for k in range(3):
            a = k * math.tau / 3 + .4
            arm.add(tube([(dx, dy, .02), (dx + math.cos(a) * .39, dy + math.sin(a) * .39, .03)], .009, 6), "prop_dark", True)
        arm.build((px, py, 1.95))
        fan = Model(f"fan_{i}")
        for k in range(5):
            a = k * math.tau / 5
            fan.box((math.cos(a) * .21, math.sin(a) * .21, 0), (.32, .06, .008), "prop_black", 0, (.35, 0, a))
        fan.build((px + dx, py + dy, 2.03))


def kiosk():
    m = Model("kiosk")
    m.box((0, 0, .06), (3.4, 2.4, .12), "prop_concrete", .02)
    m.box((0, -.2, .62), (2.6, 1.5, 1.0), "cart_paint", .04)
    m.box((0, -.05, 1.15), (2.9, 1.95, .06), "prop_wood", .015)
    for x in (-1.2, 1.2):
        for y in (-.85, .5):
            m.box((x, y, 1.9), (.09, .09, 1.55), "prop_wood", .01)
    m.box((0, -.88, 1.85), (2.4, .05, 1.3), "prop_wood", .01)
    m.box((0, 0, 2.78), (3.5, 2.6, .12), "cart_roof", .03, (.06, 0, 0))
    m.box((0, 1.32, 2.6), (3.0, .06, .42), "kiosk_sign", .01)
    for x in (-1.0, -.5):
        m.box((x, -.1, 1.27), (.3, .22, .18), "prop_wood", .01)
    m.box((.7, 0, 1.36), (.34, .05, .26), "cart_screen", .015, (.3, 0, 0))
    m.build()


reset()
body(); wheels(); rotors()
export(OUT / "cart.fbx")
reset()
kiosk()
export(OUT / "kiosk.fbx")
print("CART_OK")
