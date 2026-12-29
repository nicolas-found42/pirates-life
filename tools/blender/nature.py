"""Plants, outcrops and the marks a sailor can steer by."""
import math

from mathutils import Vector

from craft import Work, barrel, corner, crown, limb, slab, tuft

PARTS = """palm palm_clump tree_clump grove_far banana mangrove bush cactus grass sea_grape stack driftwood
rock_arch skull_rock waterfall idol cabin dead_tree gull dolphin
horseshoe anvil knife monolith geyser totem gibbet inca_temple old_temple small_temple temple_stair temple_wall bare_tree
boarded_shack painted_rock""".split()
UP = Vector((0, 0, 1))


def radial(a):
    return Vector((math.cos(a), math.sin(a), 0))


def palm(b, at, height, lean, turn, banana=False):
    at, out = Vector(at), radial(turn)
    knots = [at + out * lean * t ** 1.7 + UP * height * t for t in (0, .15, .35, .6, .8, 1)]
    knots[0].z -= 1.4
    limb(b, knots, [.68, .45, .38, .34, .32, .42], "leaf" if banana else "bark")
    top = knots[-1]
    for i in range(11 if banana else 17):
        angle = turn + i * 2.4 + b.random.uniform(-.2, .2)
        direction = radial(angle)
        width = 1.04 if banana else 1.37
        side = UP.cross(direction) * width
        length = b.random.uniform(3, 4.1) if banana else b.random.uniform(5.1, 6.4)
        elevation = 1.6 - i * (.14 if banana else .085)
        kind = "banana" if banana else "palm_dry" if i >= 15 else "palm"
        def point(t, u):
            reach = length * (1 - .32 * elevation)
            return top + direction * reach * t + UP * (length * t * (elevation - .83 * t) - abs(u) * .36 * t) + side * u
        for j in range(4):
            for s in (-1, 1):
                uv = [(j / 4, 0), (j / 4, s), ((j + 1) / 4, s), ((j + 1) / 4, 0)]
                b.face([point(t, u) for t, u in uv], "leaves", 1.05 - .018 * i, out=UP,
                       uv=[corner(kind, .5 + u / 2, t) for t, u in uv])
    for j in range(5):
        b.lump(top + radial(j * 1.26) * .44 - UP * .38, .34, "leafdark" if banana else "wood", detail=0)


def grove(b, mangrove=False):
    for i, (x, y, h) in enumerate([(-3, 0, 7), (2, -2, 9.4), (2, 3, 5.8)]):
        foot = Vector((x, y, 0))
        high = h * (.56 if mangrove else 1)
        head = foot + radial(i * 2.3) + UP * high
        size = 3.6 if mangrove else 4.5
        limb(b, [foot - UP * 2, foot + UP * high * .48, head], [.66, .45, .21], "bark", 5)
        if b.far:
            b.lump(head, (size, size, size * .85), "leaf" if i else "leafdark", .13, 0)
            continue
        for j in range(4):
            out = radial(j * 1.58 + i)
            limb(b, [foot + UP * high * .44, head + out * 2 - UP], [.28, .1], "bark", 4)
            if mangrove:
                limb(b, [foot + UP * 2.8, foot + out * 1.7 + UP * 1.26, foot + out * 2.2 - UP],
                     [.24, .16, .1], "bark", 4)
        crown(b, head, (size, size, size * .74), "broad2" if i else "broad", 29, size * 1.13)
        crown(b, head + UP * size * .58 + radial(i) * 1.2, (2.5, 2.7, 2.1), "broad2", 12, 3.1, heart=False)


def snag(b, fallen, single=False):
    for s in ((1,) if single else (-1, 1)):
        p = Vector((-.7, -.45, .26)) if single else Vector((s * 2.1, s * .8, .26))
        way = Vector((1, .2, .04)) if fallen else Vector((.18 * s, .15, 1))
        a = p - way * 2.2
        limb(b, [a, p, p + way * 3, p + way * 7], [.6, .48, .31, .06], "bark")
        for j in range(5):
            start = p + way * (j + 1)
            end = start + radial(j * 2.4) * 2 + UP
            limb(b, [start, end, end + way * 1.4], [.19, .1, .028], "bark", 4)


def cliff(b, name):
    for side in (-1, 1):
        x = side * (10 if name == "rock_arch" else 6)
        for j in range(4):
            h = b.random.uniform(14, 24) - j * 2
            b.lathe((x + side * j * 1.8, j * 2 - 4, 0), [(6, -3), (5.6, 4), (4, h * .75), (3.7, h), (2.1, h + 1)],
                    "rock", sides=7, per_side=.13, twist=j * .79)
            tuft(b, (x + side * j * 1.8, j * 2 - 4, h + .68), "fern", 2.8, 5.2)
    if name == "rock_arch":
        for i in range(9):
            p = radial(math.pi * i / 8)
            b.lump((p.x * 10, 0, 16 + p.y * 6), (4.6, 5.3, 3.7), "rock", .13)
    elif name == "waterfall":
        b.box((0, -3, 9.2), (14, 9, 20.2), "rock", bevel=1.6)
        b.lump((0, -2, 19.4), (5, 3.9, .5), "water", .05)
        for j in range(17):
            x = j * .57 - 4.56
            b.sweep([(x, -2, 19.5), (x, 1.82, 19.3), (x, 3.4, 17.5), (x, b.random.uniform(4.4, 6.2), .3)],
                    .69, .36, "foam" if j % 4 == 0 else "water", b.vary(.08))
            b.lump((x, 6.2, .56), (1.25, 1.42, b.random.uniform(.7, 2.2)), "foam", detail=0)
    elif name in ("idol", "skull_rock"):
        skull = name == "skull_rock"
        b.box((0, 3, 12), (17, 12, 25), "rubble", bevel=3, taper=1.11)
        for s in (-1, 1):
            b.lump((s * 4, 9, 14), (3, .72, 3.2 if skull else 1.4), "dark", .06)
            b.box((s * 4.1, 9.15, 17.34), (7.85, 3.1, 2.6), "rock", turn=s * 7, bevel=.55)
            b.lump((s * 6, 8.6, 9.1), (2.94, 2, 2), "rubble", .06)
        b.lathe((0, 9.28, 7.9), [(2.1, 0), (.47, 4.5)], "dark" if skull else "rock", sides=5)
        b.box((0, 9, 4.3), (11, 1.8, 4), "dark")
        if skull:
            for k in range(-3, 4):
                b.box((k * 1.58, 9.66, 4.7), (1.38, 2.4, b.random.uniform(3, 4.6)), "wall", bevel=.24)
        else:
            b.box((0, 4, 23.4), (21, 15, 4), "stone", bevel=.85)
            for j in range(7):
                b.box((j * 3 - 9, 11.5, 23.4), (2, .5, 2), "rock", turn=15)
            for j in range(4):
                b.box((0, 13 + j * 2, 2 - j * .68), (24 + j * 2, 3, 1), "rubble")
    for i in range(8):
        tuft(b, (b.random.choice([-1, 1]) * b.random.uniform(7, 12), 6, -.27), "grape", 3.5, 5)


def remains(b, name):
    # Dressed stone over a low mound, with open stairs and breaks in the parapet.
    levels = {"temple_stair": 4, "temple_wall": 1, "old_temple": 3, "small_temple": 2, "inca_temple": 6}[name]
    span = 5 + levels * 2.5
    for i in range(levels):
        side = span - i * 2.5
        b.box((0, 0, i * 1.9 + .32), (side, side, 2.8), "rubble", taper=.91, bevel=.13)
        b.box((0, 0, i * 1.9 + 1.73), (side + .18, side + .18, .38), "stone", bevel=.08)
    for i in range(levels * 5):
        b.box((0, span / 2 + 2.1 - i * .33, i * .38), (3.6, .74, .6), "stone", bevel=.07)
    h = levels * 1.9
    if name == "temple_wall":
        for j in range(5):
            for i in range(9 - j):
                b.box(((i - 4 + .5 * (j % 2)) * 2.1, 0, h + j * 1.4), (2.07, 2.2, 1.39),
                      "rubble", b.vary(.16), bevel=.1)
    elif name != "temple_stair":
        for x in (-2.6, 2.6):
            for y in (-2.45, 2.45):
                broken = name == "old_temple" and x < 0
                b.box((x, y, h + (1 if broken else 2.5)), (1.8, 1.9, 2 if broken else 5.2), "stone", bevel=.14)
                if not broken:
                    b.box((x, y, h + 4.9), (2.2, 2.2, .8), "rubble", bevel=.14)
        if name != "old_temple":
            b.box((0, 0, h + 5.9), (8.6, 8.5, 1.4), "stone", bevel=.2)
            for x in range(-3, 4):
                b.box((x, 4.18, h + 5.98), (.75, .5, .9), "rock", turn=16)
    for i in range(16):
        p = radial(i * 2.4) * (span * .61 + b.random.random() * 2)
        b.lump(p, (1.1, .9, .68), "rubble", detail=0)
        if i % 3 == 0:
            tuft(b, p, "fern", 2.4, 3.2)


def beacon(b, name):
    if name == "horseshoe":
        for i in range(17):
            p = radial(math.pi * (i / 13.5 - .08))
            z = 12 - p.y * 9
            b.lump((p.x * 9, 0, z), (3.9, 5.3, 4.1), "rock", .11)
    elif name == "geyser":
        for i in range(10):
            p = radial(i * math.tau / 10) * 4
            b.lump(p, (2.6, 2.6, 2.2), "rock")
        b.lump((0, 0, .95), (4, 4, .56), "water")
        for i in range(23):
            p = radial(i * 2.4)
            top = 8 + b.random.random() * 10
            b.sweep([p * 1.7, UP * top * .61 + p, UP * top + p * 1.9, p * 4 + UP * (top - 2)],
                    .44, .31, "water" if i % 4 else "foam", b.vary(.1))
            b.lump(p * b.random.uniform(2, 5) + UP * top, (.32, .31, .41), "foam", detail=0)
    elif name == "totem":
        b.stick((0, 0, -1), (0, 0, 12), 1.15, 1.05, "timber")
        for level in range(3):
            z = 1 + level * 4
            b.box((0, .58, z + 1.1), (2.7, 1.8, 3.2), "wood", bevel=.33, taper=1.2)
            for side in (-1, 1):
                b.lump((side * .72, 1.54, z + 1.5), (.48, .24, .46), "dark")
                b.lump((side * .72, 1.78, z + 1.5), (.18, .1, .18), "wall")
            b.box((0, 1.58, z + .56), (1.7, .28, .28), "dark")
            b.box((0, 1.58, z + 2.47), (3.2, .65, .51), "bark")
        tuft(b, (0, 0, 11.3), "reed", 4, 6)
    elif name == "painted_rock":
        # The cross is visible from the deck as well as from above the ship.
        b.box((0, 0, 2.8), (10, 7, 7.8), "rubble", bevel=1.1, taper=.9)
        for s in (-1, 1):
            b.stick((-3.3 * s, 3.49, .77), (3.15 * s, 3.17, 6.4), .35, .54, "cloth_red")
            b.stick((-3 * s, -2.25, 6.72), (3.25 * s, 2.2, 6.72), .38, .51, "cloth_red")
            b.lump((5 * s, .7, .85), (2, 2.7, 2.5), "rock")
        b.stick((0, -2.6, 6), (.3, -2.6, 13.8), .23, .14, "timber")
        b.stick((-3.2, -2.6, 10.8), (3.5, -2.6, 11.7), .2, .14, "wood")
        for i in range(5):
            b.lathe((.17, -2.6, 10.92 + i * .16), [(.33, 0), (.33, .14)], "cord")
        for x, z in ((-3, 10.8), (3.35, 11.7), (.3, 14.1)):
            b.lump((x, -2.6, z), (.67, .58, .74), "wall", .04)
            for s in (-1, 1):
                b.lump((x + .26 * s, -2.08, z), (.16, .08, .19), "dark", detail=0)
    elif name == "gibbet":
        b.box((-1.7, 0, 3.4), (.56, .63, 8.7), "timber")
        b.box((0, 0, 7.1), (5.8, .54, .59), "timber")
        b.stick((-1.7, 0, 5), (.3, 0, 7), .21, .21, "wood")
        b.stick((1.4, 0, 7), (1.4, 0, 5.6), .08, .08, "bark")
        b.lump((1.4, 0, 5.45), (.38, .34, .42), "wall")
        b.stick((1.4, 0, 5.3), (1.4, 0, 3.54), .11, .12, "wall")
        for i in range(5):
            b.lump((1.4, 0, 4.84 - i * .22), (.54 - i * .041, .25, .074), "wall", detail=0)
        for s in (-1, 1):
            b.stick((1.4 + s * .52, 0, 4.8), (1.4 + s * .72, 0, 3.32), .09, .066, "wall")
            b.stick((1.4 + s * .18, 0, 3.54), (1.4 + s * .31, 0, 1.9), .12, .073, "wall")
    else:
        shapes = {"anvil": [(9, -2), (8.1, 3), (4.4, 6), (5.1, 12), (11.8, 16), (12.7, 21), (11.4, 22)],
                  "knife": [(10, -2), (11, 5), (7.5, 11), (3.1, 23), (.61, 31)],
                  "monolith": [(6.3, -2), (5.6, 4), (4.9, 23), (4.2, 25)]}
        b.lathe((0, 0, 0), shapes[name], "rock", sides=8, per_side=.11, squash=(1, .56))
    for i in range(12):
        p = radial(i * 2.4) * (3 + b.random.random() * 5)
        b.lump(p, (1.75, 1.4, 1.2), "rubble", detail=0)
        if i % 3 == 1:
            tuft(b, p, "fern", 2.7, 3.2)


def build(name, root):
    b = Work(sum(map(ord, name)), far=name == "grove_far")
    if name in ("horseshoe", "anvil", "knife", "monolith", "geyser", "totem", "gibbet", "painted_rock"):
        beacon(b, name)
    elif name in ("inca_temple", "old_temple", "small_temple", "temple_stair", "temple_wall"):
        remains(b, name)
    elif name == "bare_tree":
        snag(b, False, True)
    elif name in ("palm", "palm_clump", "banana"):
        palm(b, (0, 0, 0), 3.8 if name == "banana" else 10.5, 1.7, .4, name == "banana")
        if name == "palm_clump":
            palm(b, (-3, 0, 0), 8.7, 3.6, 3)
            palm(b, (1, 3, 0), 6.2, 2.1, 1.5)
    elif name in ("tree_clump", "grove_far", "mangrove"):
        grove(b, name == "mangrove")
    elif name in ("grass", "bush", "sea_grape", "cactus"):
        for i in range(11):
            p = radial(i * 2.4) * math.sqrt(i) - UP * .26
            tuft(b, p, b.random.choice(["reed", "grass", "fern"]) if name == "grass" else "agave", 1.4, 2.2, 2)
        if name == "cactus":
            for s in (-1, 1):
                p = Vector((s * 1.15, 0, 0))
                limb(b, [p - UP, p + UP * 4, p + UP * 4.4], [.4, .34, .07], "leafdark")
                for k in (-1, 1):
                    a = p + UP * (1.4 + k * .4)
                    limb(b, [a, a + radial(k * 1.5), a + radial(k * 1.5) + UP * 1.6], [.3, .26, .16], "leaf")
        elif name != "grass":
            crown(b, (0, 0, 1.1), (3.4, 3, 1.85), "grape" if name == "sea_grape" else "flower", 20, 3.2)
    elif name in ("driftwood", "dead_tree"):
        snag(b, name == "driftwood")
    elif name == "boarded_shack":
        b.box((0, 0, .18), (12.8, 9.6, 1.7), "rubble", bevel=.35)
        for i in range(9):
            b.box((0, 0, 1.25 + i * .57), (12, 8, .56), "wood", bevel=.08, shade=b.vary(.16))
        for s in (-1, 1):
            for x in (-5.8, 5.8):
                b.box((x, s * 4, 3.55), (.45, .52, 6.5), "timber")
            for i in range(17):
                b.box((i * .8 - 6.4, 2.3 * s, 7.22), (.79, 5.64, .29), "shingle", tilt=-s * 29, shade=b.vary(.16))
            for i in range(5):
                b.box((s * 5.86, 0, 6.21 + i * .49), (.4, 8.2 - i * 1.7, .52), "wood")
            b.box((s * 3.88, 4.1, 4.09), (2.18, .34, 1.77), "dark")
            for i in range(5):
                b.box((s * 3.88 - .84 + .42 * i, 4.34, 4.09), (.12, .14, 1.92), "ironwork")
            tuft(b, (s * 6.2, 2, .12), "vine", 3.8, 5)
        b.box((0, 4.1, 3.17), (3.25, .47, 4.36), "door")
        for i in range(3):
            b.box((0, 4.45, 1.55 + i * 1.57), (4.15, .3, .41), "timber", turn=i - 1)
        b.stick((-2, 4.64, 1.39), (1.87, 4.64, 5.19), .23, .25, "bark")
        barrel(b, (-4.58, 5.71, 0), 1.85)
        barrel(b, (-3.09, 6.42, 0), 1.31)
    elif name == "cabin":
        b.box((0, 0, 0), (10, 7, 1.4), "rubble")
        for s in (-1, 1):
            for j in range(12):
                if s > 0 and j in (4, 5, 6):
                    continue
                b.box((j * .79 - 4.35, s * 3, 2.4), (.75, .28, b.random.uniform(3.8, 4.8)), "wood")
            for j in range(10):
                if s == 1 and j in (2, 3):
                    continue
                b.box((j * 1.08 - 4.86, 1.72 * s, 5.24), (1.04, 4.72, .37), "thatch", tilt=-s * 34)
            b.box((4.6 * s, 0, 2.2), (.36, 6, 4.1), "wood")
            beam = (4.6 * s, 0, 6.5)
            for y in (-3, 3):
                b.stick(beam, (4.6 * s, y, 4.2), .22, .19, "timber")
            tuft(b, (s * 3, 4, -.3), "vine", 3.8, 5)
    elif name == "gull":
        b.lump((0, 0, .78), (.14, .48, .17), "feather", .04)
        b.lump((0, .37, .88), (.13, .18, .15), "feather", .04)
        b.stick((0, .47, .86), (0, .7, .84), .064, .018, "gold")
        b.solid(slab([(-.1, -.27, .81), (.1, -.27, .81), (.23, -.69, .88), (-.23, -.69, .88)], (0, 0, .04)), "feather")
        for s in (-1, 1):
            b.lump((s * .11, .42, .92), .026, "dark", detail=0)
            wing = [(0, .8, -.21, .24), (.64, 1.08, -.13, .32), (1.13, .95, -.26, .09), (1.57, .68, -.39, -.31)]
            for j, ((x, z, a, c), (outer, high, d, e)) in enumerate(zip(wing, wing[1:])):
                b.solid(slab([(s*x, a, z), (s*outer, d, high), (s*outer, e, high), (s*x, c, z)], (0, 0, .035)),
                        "fin" if j == 2 else "feather", 1 - .17 * j)
    elif name == "dolphin":
        rings = []
        for y, w, z in [(-1.8, .08, .1), (-1.1, .21, .02), (.15, .43, .14), (.92, .3, .13), (1.2, .14, .06), (1.58, .07, .08)]:
            rings.append([(w * radial(a).x, y, z + w * radial(a).y) for a in (j * math.pi / 6 for j in range(12))])
        for lo, hi in zip(rings, rings[1:]):
            for j in range(12):
                b.face([lo[j-1], hi[j-1], hi[j], lo[j]], "feather" if 8 <= j <= 11 else "fin", smooth=True)
        for ring in (rings[0], rings[-1]):
            b.face(ring, "fin", out=(0, ring[0][1], 0))
        for s in (-1, 1):
            b.lump((s * .22, 1.02, .2), .056, "dark", detail=0)
            b.solid(slab([(s*.01, -1.44, .12), (s*.83, -2.01, .08), (s*.16, -1.88, .08), (s*.01, -1.78, .1)], (0, 0, .065)), "fin")
            b.solid(slab([(s*.31, .56, .06), (s*.93, -.16, -.18), (s*.34, .09, .02)], (0, 0, .06)), "fin")
        b.solid(slab([(-.06, .17, .5), (-.06, -.63, .99), (-.06, -.5, .42)], (.12, 0, 0)), "fin")
    else:
        cliff(b, name)
    b.build("Scenery", root, hem=False)
