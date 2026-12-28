"""Carves the ships from shared parts: hull, trim, cabins, guns, masts, yards, sails, flag and wreckage.

Run through tools/blender/build. See docs/art.md for the names the game relies on.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).parent))

from mathutils import Matrix, Vector

from kit import Block, curve, cut, export, fresh, lerp, pivot

SIDES = (1, -1)


class Hull:
    """The shape of a hull. `s` runs from 0 at the stern to 1 at the bow; `z` is height above the water."""

    def __init__(self, length, beam, sheer, draught, plan, waterline, bow_rake, stern_rake, castles, bulwark, rows, band,
                 tumble=0.0, stations=16, lap=0.13):
        self.length, self.beam, self.sheer_points, self.draught = length, beam, sheer, draught
        self.plan, self.waterline = plan, waterline
        self.bow_rake, self.stern_rake = bow_rake, stern_rake
        self.castles, self.bulwark, self.rows, self.band = castles, bulwark, rows, band
        self.tumble, self.stations, self.lap = tumble, stations, lap

    def sheer(self, s):
        return curve(self.sheer_points, s)

    def raised(self, s, ahead=False):
        """Height added to the sides by a castle or quarterdeck."""
        for a, b, extra in self.castles:
            if (a <= s < b) if ahead else (a < s <= b or a == s == 0):
                return extra
        return 0

    def half(self, s, z):
        rail = self.sheer(s)
        wide, low = curve(self.plan, s) * self.beam / 2, curve(self.waterline, s) * self.beam / 2
        if z < 0:
            x = low * math.sqrt(max(0, 1 - (z / self.draught) ** 2))
        elif z <= rail:
            x = lerp(low, wide, math.sin(z / rail * math.pi / 2))
        else:
            x = wide - self.tumble * (z - rail) * min(1, 2 * wide / self.beam)
        return max(x, 0.12)

    def stern_y(self, z):
        top = self.sheer(0) + self.raised(0)
        return -self.length / 2 + 0.25 + self.stern_rake * (1 - z / top)

    def bow_y(self, z):
        top = self.sheer(1)
        return self.length / 2 - 0.7 - self.bow_rake * max(0, 1 - z / top) ** 1.5

    def at(self, s, z, side=1, out=0.0):
        """A point on the planking, moved `out` from the side."""
        def point(s):
            return Vector((self.half(s, z), lerp(self.stern_y(z), self.bow_y(z), s), z))
        p = point(s)
        if out:
            along = point(min(1, s + 0.01)) - point(max(0, s - 0.01))
            normal = Vector((along.y, -along.x, 0)).normalized()
            p = p + normal * out
        return Vector((p.x * side, p.y, p.z))

    def s_at(self, y, z):
        return (y - self.stern_y(z)) / (self.bow_y(z) - self.stern_y(z))

    def top(self, s, ahead=False):
        return self.sheer(s) + self.raised(s, ahead)

    def deck(self, s, ahead=False):
        return self.top(s, ahead) - self.bulwark

    def spans(self):
        """Lengths of deck at one level, from the stern forward."""
        cuts = sorted({0.0, 1.0, *(c for a, b, _ in self.castles for c in (a, b))})
        return list(zip(cuts, cuts[1:]))

    def steps(self, a, b):
        """Places to bend the planking between a and b. Every part bends at the same ones, so none gape."""
        if (a, b) == (0, 1):
            return [0.0] + [s for span in self.spans() for s in self.steps(*span)[1:]]
        n = max(1, round((b - a) * self.stations))
        return [lerp(a, b, i / n) for i in range(n + 1)]


def planking(hull, block):
    """The sides, lapped like clapboard so each plank throws a line of shade."""
    r = block.random
    far = block.far
    levels = [lambda s: -hull.draught * 0.92, lambda s: -hull.draught * 0.4] if not far else [lambda s: -hull.draught * 0.7]
    levels += [lambda s, q=i / hull.rows: hull.sheer(s) * q for i in range(hull.rows + 1)]
    under = 1 if far else 2
    lap = 0 if far else hull.lap
    stations = hull.steps(0, 1)
    for side in SIDES:
        for row in range(len(levels) - 1):
            paint = "band" if row - under == hull.band else "planks"
            tint = 1.0
            for j, (a, b) in enumerate(zip(stations, stations[1:])):
                if j == 0 or (j + row * 2) % 4 == 0:
                    tint = 1 - r.random() * (0.05 if paint == "band" else 0.24)
                shade = tint * (0.62 if row < under else 0.86 if row == under else 1)
                low, high = levels[row], levels[row + 1]
                quad = [hull.at(a, low(a), side, lap), hull.at(b, low(b), side, lap), hull.at(b, high(b), side), hull.at(a, high(a), side)]
                block.face(quad, paint, shade, out=(side, 0, 0.01))
                if lap and row < len(levels) - 2:
                    block.face([hull.at(a, high(a), side), hull.at(b, high(b), side), hull.at(b, high(b), side, lap), hull.at(a, high(a), side, lap)],
                               "planks", shade * 0.5, out=(0, 0, -1))
        # The raised sides at the ends of the ship.
        for a0, b0, extra in hull.castles:
            rows = min(2, max(1, round(extra / 0.75))) if far else max(1, round(extra / 0.75))
            for row in range(rows):
                steps = hull.steps(a0, b0)
                tint = 1.0
                for j, (a, b) in enumerate(zip(steps, steps[1:])):
                    if j % 3 == 0:
                        tint = 1 - r.random() * 0.16
                    def z(s, q):
                        return hull.sheer(s) + extra * q
                    lo, hi = row / rows, (row + 1) / rows
                    block.face([hull.at(a, z(a, lo), side, lap), hull.at(b, z(b, lo), side, lap), hull.at(b, z(b, hi), side), hull.at(a, z(a, hi), side)],
                               "band" if row == rows - 1 and rows > 1 else "planks", tint, out=(side, 0, 0))
                    if lap:
                        block.face([hull.at(a, z(a, lo), side), hull.at(b, z(b, lo), side), hull.at(b, z(b, lo), side, lap), hull.at(a, z(a, lo), side, lap)],
                                   "planks", 0.5, out=(0, 0, -1))
    # The flat stern.
    top = hull.top(0)
    heights = [-hull.draught * 0.6, 0] + [top * i / 5 for i in range(1, 6)] if not far else [-hull.draught * 0.6, 0, top]
    for low, high in zip(heights, heights[1:]):
        a, b = hull.at(0, low), hull.at(0, high)
        block.face([a, (-a.x, a.y, a.z), (-b.x, b.y, b.z), b], "planks", (0.75 if low < 0 else 0.92) * (1 if far else block.vary(0.05)), out=(0, -1, 0))


def decking(hull, block):
    planks = 3 if block.far else 8
    for a0, b0 in hull.spans():
        steps = hull.steps(a0, b0)
        extra = hull.raised(b0)

        def deck(s):
            return hull.sheer(s) + extra - hull.bulwark

        def inner(s, z):
            return max(0, hull.half(s, z) - 0.32)
        tints = [block.vary(0.09) for _ in range(planks)]
        for a, b in zip(steps, steps[1:]):
            za, zb = deck(a), deck(b)
            wa, wb = inner(a, za), inner(b, zb)
            ya, yb = hull.at(a, za).y, hull.at(b, zb).y
            for i in range(planks):
                u0, u1 = 2 * i / planks - 1, 2 * (i + 1) / planks - 1
                block.face([(wa * u0, ya, za), (wa * u1, ya, za), (wb * u1, yb, zb), (wb * u0, yb, zb)], "deck", tints[i], out=(0, 0, 1))
            for side in SIDES:
                ta, tb = za + hull.bulwark, zb + hull.bulwark
                block.face([(side * inner(a, ta), hull.at(a, ta).y, ta), (side * inner(b, tb), hull.at(b, tb).y, tb), (side * wb, yb, zb), (side * wa, ya, za)],
                           "planks", 0.78, out=(-side, 0, 0))
        # A rounded cap on the rail.
        if block.far:
            steps = [steps[0], *steps[2:-1:3], steps[-1]]
        for side in SIDES:
            path = []
            for s in steps:
                p = hull.at(s, deck(s) + hull.bulwark, side)
                path.append((p.x - side * 0.14, p.y, p.z + 0.1))
            block.sweep(path, 0.72, 0.4, "trim", chamfer=0.14, vary=0.03)
    # Bulkheads where the deck steps up, with a door between windows.
    for a0, b0, extra in hull.castles:
        for s, facing, open_end in ((b0, 1, b0 < 1), (a0, -1, a0 > 0)):
            if not open_end:
                continue
            here = hull.sheer(s) + extra
            beyond = hull.sheer(s) + hull.raised(s, ahead=facing > 0)
            if beyond >= here:
                continue
            low, high = beyond - hull.bulwark, here - hull.bulwark
            y = hull.at(s, high).y
            w0, w1 = hull.half(s, low) - 0.3, hull.half(s, high) - 0.3
            block.face([(-w0, y, low), (w0, y, low), (w1, y, high), (-w1, y, high)], "planks", 0.88, out=(0, facing, 0))
            edge = hull.at(s, low).y  # the lower deck stops short where the hull leans, so carry it on to the bulkhead
            block.face([(-w0, edge, low - 0.02), (w0, edge, low - 0.02), (w0, y, low - 0.02), (-w0, y, low - 0.02)], "deck", 0.9, out=(0, 0, 1))
            # The solid ends of the raised sides.
            for side in SIDES:
                o, i = hull.at(s, here, side), hull.at(s, beyond, side)
                block.face([(i.x, y, beyond), (o.x, y, here), (o.x - side * 0.34, y, here), (i.x - side * 0.34, y, beyond)], "planks", 0.95, out=(0, facing, 0))
            tall = high - low
            block.box((0, y + facing * 0.1, high - 0.02), (2 * w1, 0.4, 0.34), "trim")
            if not block.far:
                rail(block, [(x * w1, y - facing * 0.1, high) for x in (-0.95, 0.95)], 0.95, max(3, round(w1 * 1.1)))
            door_w, door_h = min(1.3, w1 * 0.4), min(1.9, tall * 0.8)
            if tall > 1.2:
                block.box((0, y + facing * 0.08, low + door_h / 2), (door_w, 0.2, door_h), "iron", 0.9)
                if not block.far:
                    block.box((0, y + facing * 0.08, low + door_h + 0.08), (door_w + 0.4, 0.34, 0.2), "trim")
                for x in (-0.6, 0.6):
                    block.box((x * w1, y + facing * 0.06, low + tall * 0.55), (w1 * 0.3, 0.16, tall * 0.36), "glass")
                    if not block.far:
                        block.box((x * w1, y + facing * 0.06, low + tall * 0.33), (w1 * 0.3 + 0.3, 0.3, 0.16), "trim")
            if not block.far and tall > 0.7:
                treads = max(2, round(tall / 0.45))
                for i in range(treads):
                    h = tall * (i + 1) / (treads + 1)
                    block.box((-w1 * 0.28 if tall > 1.2 else 0, y + facing * (0.25 + 0.34 * (treads - i - 1)), low + h / 2), (1.0, 0.36, h), "deck", 0.9)


def rail(block, path, high, posts, paint="trim"):
    """An open rail on chunky posts."""
    path = [Vector(p) for p in path]
    lengths = [0]
    for p, q in zip(path, path[1:]):
        lengths.append(lengths[-1] + (q - p).length)

    def along(t):
        d = t * lengths[-1]
        for i in range(len(path) - 1):
            if d <= lengths[i + 1] + 1e-6:
                return path[i].lerp(path[i + 1], (d - lengths[i]) / (lengths[i + 1] - lengths[i]))
        return path[-1]
    for i in range(posts):
        p = along(i / (posts - 1))
        block.stick(p, p + Vector((0, 0, high)), 0.13, 0.13, paint, sides=4, caps=False)
    block.sweep([p + Vector((0, 0, high)) for p in path], 0.36, 0.24, paint, chamfer=0.08)


def timbers(hull, block, wales, head="scroll", windows=3, gallery=False, lanterns=1):
    """Keel, stem, rubbing strakes, rudder, head and the stern's carved front."""
    far = block.far
    L = hull.length
    steps = hull.steps(0, 1) if not far else [0, 0.3, 0.6, 0.85, 1]
    for q, paint, thick in wales[:0 if far else None]:
        for side in SIDES:
            block.sweep([hull.at(s, hull.sheer(s) * q, side, 0.1) for s in steps], 0.34, thick, paint, chamfer=0.1, vary=0.04)
    # Stem, curling forward into the figurehead.
    top = hull.sheer(1)
    path = [Vector((0, hull.bow_y(z) + 0.1, z)) for z in ([-hull.draught, 0, top * 0.6, top + 0.5] if far else [lerp(-hull.draught, top + 0.5, i / 7) for i in range(8)])]
    block.sweep(path, 0.5, 0.7, "trim", 0.9, up=(0, 1, 0), chamfer=0.1)
    if not far:
        block.sweep([(0, hull.stern_y(-1) + 0.4, -hull.draught * 0.95), (0, hull.bow_y(-hull.draught), -hull.draught * 0.95)], 0.5, 0.6, "planks", 0.55)
    if head == "scroll":
        c = Vector((0, L / 2 - 0.55, top + 0.35))
        block.stick(c - Vector((0.3, 0, 0)), c + Vector((0.3, 0, 0)), 0.55, 0.55, "trim", sides=5 if far else 8)
    else:
        # A carved bird under the bowsprit: breast, head, beak and swept wings.
        c = Vector((0, L / 2 - 1.0, top - 0.25))
        block.stick(c + Vector((0, -1.5, -0.9)), c + Vector((0, 0.0, 0.3)), 0.35, 0.62, "trim", sides=5 if far else 7)
        block.stick(c + Vector((0, 0.0, 0.3)), c + Vector((0, 0.45, 0.95)), 0.62, 0.34, "trim", sides=5 if far else 7)
        block.stick(c + Vector((0, 0.45, 0.85)), c + Vector((0, 1.0, 0.7)), 0.2, 0.03, "iron", sides=4)
        if not far:
            for side in SIDES:
                block.solid(slab([c + Vector((side * 0.45, 0.1, 0.4)), c + Vector((side * 1.0, -1.7, 0.95)), c + Vector((side * 1.05, -2.2, 0.2)), c + Vector((side * 0.4, -0.9, -0.5))], (side * 0.16, 0, 0)), "trim", 0.92)
    # Rudder.
    zr = hull.sheer(0) * 0.62
    y0, y1 = hull.stern_y(zr), hull.stern_y(-hull.draught * 0.6)
    block.solid(slab([(0, y0 - 0.05, zr), (0, y0 - 0.65, zr), (0, y1 - 1.3, -hull.draught * 0.9), (0, y1 + 0.2, -hull.draught * 0.9)], (0.34, 0, 0), middle=True), "planks", 0.72)
    stern(hull, block, windows, lanterns)
    if gallery:
        for side in SIDES:
            quarter_gallery(hull, block, side)


def slab(corners, thick, middle=False):
    """Faces of a flat plate cut to any outline."""
    corners, thick = [Vector(c) for c in corners], Vector(thick)
    if middle:
        corners = [c - thick / 2 for c in corners]
    back = [c + thick for c in corners]
    n = len(corners)
    return [list(reversed(corners)), back] + [[corners[i], corners[(i + 1) % n], back[(i + 1) % n], back[i]] for i in range(n)]


def stern(hull, block, windows, lanterns):
    far = block.far
    top = hull.top(0)

    def at(x, z, out):
        """A point on the flat stern: x from -1 to 1 across it."""
        return Vector((hull.half(0, z) * x, hull.stern_y(z) - out, z))
    # Moulded frame up both sides and an arched board across the top.
    for side in SIDES:
        heights = [0.3, top * 0.5, top] if not far else [0.3, top]
        block.sweep([at(side * 0.97, z, 0.08) for z in heights], 0.4, 0.4, "trim", up=(0, 1, 0), chamfer=0.1)
    wide = hull.half(0, top)
    n = 2 if far else 8
    arch = [Vector((lerp(-1, 1, i / n) * (wide + 0.15), 0, 0)) for i in range(n + 1)]
    high = 0.35 + wide * 0.16
    crown = [at(0, top, 0.02) + p + Vector((0, 0, high * math.cos(p.x / (wide + 0.15) * math.pi / 2) + 0.1)) for p in arch]
    base = [at(0, top, 0.02) + p + Vector((0, 0, -0.35)) for p in arch]
    block.solid(slab(base + crown[::-1], (0, 0.34, 0)), "band")
    block.sweep(crown, 0.44, 0.26, "trim", chamfer=0.08)
    # Windows in a row, or two rows on a tall stern.
    rows = [0.74] if top < 7 else [0.52, 0.77]
    for q in rows:
        z = top * q
        tall = min(1.35, top * 0.2)
        span = hull.half(0, z) * 1.7
        block.box(at(0, z - tall * 0.72, 0.12), (span + 0.3, 0.36, 0.24), "trim")
        block.box(at(0, z + tall * 0.72, 0.12), (span + 0.3, 0.36, 0.24), "trim")
        if far:
            block.box(at(0, z, 0.02), (span * 0.9, 0.2, tall), "glass")
            continue
        for i in range(windows):
            x = (i + 0.5) / windows * 2 - 1
            block.box(at(0, z, 0.02) + Vector((x * span / 2, 0, 0)), (span / windows * 0.68, 0.2, tall), "glass")
            block.box(at(0, z, 0.06) + Vector((x * span / 2, 0, 0)), (0.1, 0.24, tall), "trim", 0.85)
        for i in range(windows + 1):
            x = i / windows * 2 - 1
            block.box(at(0, z, 0.08) + Vector((x * span / 2, 0, 0)), (0.24, 0.3, tall * 1.3), "trim")
    for i in range(lanterns):
        x = 0 if lanterns == 1 else lerp(-0.72, 0.72, i / (lanterns - 1))
        lantern(block, at(x, top, -0.35) + Vector((0, 0, 0.1 + (high if x == 0 else high * 0.4))), 0.8 if lanterns == 1 or x == 0 else 0.65)


def lantern(block, at, size=1.0, post=True):
    at = Vector(at)
    sides = 4 if block.far else 6
    if post and not block.far:
        block.stick(at, at + Vector((0, 0, 0.6 * size)), 0.1, 0.1, "iron", sides=4)
    block.lathe(at + Vector((0, 0, 0.55 * size)), [(0.3 * size, 0), (0.46 * size, 0.85 * size)], "glass", sides=sides)
    if block.far:
        return
    block.lathe(at + Vector((0, 0, 1.38 * size)), [(0.6 * size, 0), (0.1 * size, 0.45 * size)], "trim", sides=sides)


def quarter_gallery(hull, block, side):
    """The windowed balcony at each stern corner of a big ship."""
    z0, z1 = hull.sheer(0) * 0.62, hull.sheer(0) + hull.raised(0) * 0.62
    s0, s1 = 0.015, 0.135
    o = 1.0

    def ring(z, out):
        sunk = -0.6 if block.far else 0
        a, b = hull.at(s0, z, side, sunk), hull.at(s1, z, side, sunk)
        a2, b2 = hull.at(s0 + 0.01, z, side, out), hull.at(s1 - 0.03, z, side, out)
        return [a, a2, b2, b]
    block.loft([ring(z0 - 1.1, 0.1), ring(z0, o)], "trim", 0.9)
    block.loft([ring(z0, o * 0.86), ring(z1, o * 0.86)], "planks")
    block.loft([ring(z1, o * 1.05), ring(z1 + 0.25, o * 1.05), ring(z1 + 1.0, 0.1)], "band")
    if block.far:
        return
    block.loft([ring(z0, o * 1.05), ring(z0 + 0.25, o * 1.05)], "trim")
    for q in (0.27, 0.72):
        z = lerp(z0, z1, q)
        tall = (z1 - z0) * 0.27
        for t0, t1 in ((0.06, 0.46), (0.54, 0.94)):
            _, a, b, _ = ring(z, o * 0.9)
            p, r = a.lerp(b, t0), a.lerp(b, t1)
            up = Vector((0, 0, tall / 2))
            block.solid(slab([p - up, r - up, r + up, p + up], (-side * 0.2, 0, 0)), "glass")


def guns(hull, ss, height, far, size=1.0):
    """Ports, lids and muzzles down both sides."""
    block = Block(7, far)
    for s in ss:
        z = hull.sheer(s) * height
        for side in SIDES:
            p = hull.at(s, z, side, 0.1)
            out = hull.at(s, z, side, 1.1) - p
            out.normalize()
            along = Vector((-out.y, out.x, 0))
            half = 0.46 * size

            def corner(x, y, o):
                return p + along * x * half + Vector((0, 0, y * half)) + out * o
            if not far:
                block.solid(slab([corner(-1, -1, 0), corner(1, -1, 0), corner(1, 1, 0), corner(-1, 1, 0)], out * 0.12), "iron", 0.55)
                lid = [corner(-1.05, 1.1, 0.1), corner(1.05, 1.1, 0.1), corner(1.05, 1.75, 0.95 * size), corner(-1.05, 1.75, 0.95 * size)]
                block.solid(slab(lid, (0, 0, 0.14)), "band", 0.92)
            muzzle = p + out * 1.15 * size
            block.stick(p - out * 0.2, muzzle, 0.27 * size, 0.2 * size, "iron", sides=3 if far else 6, caps=not far)
            if not far:
                block.stick(muzzle - out * 0.05, muzzle + out * 0.2, 0.27 * size, 0.27 * size, "iron", sides=6)
    return block


# --- masts, yards and sails -----------------------------------------------------------------------


def mast(block, y, foot, top, radius, tops=(), rake=0.0):
    """A pole with iron hoops. `tops` are the heights of lookout platforms."""
    far = block.far
    lean = lambda z: y - (z - foot) * rake
    block.stick((0, y, foot), (0, lean(top), top), radius, radius * 0.45, "spar", sides=4 if far else 7, caps=not far)
    if far:
        for z in tops:
            block.lathe((0, lean(z), z), [(radius * 1.6, 0), (radius * 3, 0.6)], "band", sides=4)
        return
    block.lathe((0, y, foot), [(radius * 1.8, 0), (radius * 1.8, 0.35), (radius * 1.1, 0.55)], "trim", sides=8)
    for i in range(1, 4):
        z = lerp(foot, top, i * 0.13)
        r = lerp(radius, radius * 0.45, i * 0.13) + 0.06
        block.stick((0, lean(z), z), (0, lean(z + 0.3), z + 0.3), r, r, "iron", sides=7, caps=False)
    block.lathe((0, lean(top), top), [(radius * 0.8, -0.1), (radius * 0.9, 0.15), (radius * 0.3, 0.4)], "trim", sides=6)
    for z in tops:
        block.lathe((0, lean(z), z), [(radius * 1.1, -0.9), (radius * 2.5, -0.1), (radius * 2.7, 0.78)], "band", sides=8)  # its top is the floor inside the rim
        block.lathe((0, lean(z), z + 0.7), [(radius * 2.9, 0), (radius * 2.9, 0.28), (radius * 2.2, 0.28), (radius * 2.2, 0.04)], "trim", sides=8)


def shrouds(block, hull, y, top_z, count, spread, ratlines=5, radius=0.09):
    """The rope ladders holding a mast up, from a shelf on the ship's side."""
    if block.far:
        return
    for side in SIDES:
        feet = []
        for i in range(count):
            yy = y - 0.4 - i * spread
            s = hull.s_at(yy, hull.sheer(0.5))
            z = hull.top(s) - 0.25
            feet.append(hull.at(hull.s_at(yy, z), z, side, 0.45))
        head = Vector((side * 0.35, y, top_z))
        block.sweep([f + Vector((0, d, 0)) for f, d in ((feet[0], 0.5), (feet[-1], -0.5))], 0.7, 0.22, "trim")
        for f in feet:
            block.stick(f, head, radius, radius, "iron", sides=3, caps=False)
        for i in range(1, ratlines + 1):
            t = i / (ratlines + 1) * 0.86
            block.stick(feet[0].lerp(head, t), feet[-1].lerp(head, t), radius * 0.75, radius * 0.75, "iron", sides=3, caps=False)


def stay(block, a, b, radius=0.08):
    if not block.far:
        block.stick(a, b, radius, radius, "iron", sides=3, caps=False)


def cloth(shape, nu, nv, seed, torn=False, seams=True, far=False, rough=1.0):
    """A sail. `shape` maps (across, down) in 0..1 to a point. Torn ones have holes and ragged edges."""
    block = Block(seed, far)
    r = block.random

    def shade(u, v):
        panel = 0.955 if seams and int(u * nu * 0.999) % 2 else 1
        return panel * (1 - 0.07 * v) * (0.93 if v < 0.06 else 1)
    if not torn:
        for i in range(nu):
            for j in range(nv):
                c = [(i / nu, j / nv), ((i + 1) / nu, j / nv), ((i + 1) / nu, (j + 1) / nv), (i / nu, (j + 1) / nv)]
                points = [shape(*p) for p in c]
                if (points[0] - points[1]).length < 1e-5:
                    points.pop(0)
                t = shade((i + 0.5) / nu, (j + 0.5) / nv)
                if far:
                    block.face(points, "sail", t)
                else:  # two facets a square, so the belly looks chiselled
                    for k in range(1, len(points) - 1):
                        block.face([points[0], points[k], points[k + 1]], "sail", t * (1 if k == 1 else 0.985))
        return block

    # Ragged round the foot and sides, whole at the head where it is laced on.
    def edge(a, b, n, depth):
        out = []
        for i in range(n):
            t = (i + (r.random() * 0.5 if i else 0)) / n
            bite = (depth * (0.25 + 0.75 * r.random()) if i % 2 else 0) * rough
            u, v = lerp(a[0], b[0], t), lerp(a[1], b[1], t)
            du, dv = b[1] - a[1], a[0] - b[0]
            out.append((min(1, max(0, u - du * bite)), min(1, max(0, v - dv * bite))))
        return out
    k = 3 if far else 11
    outline = [(0, 0)] + [(i / 6, 0) for i in range(1, 6)] + edge((1, 0), (1, 1), k, 0.13) + edge((1, 1), (0, 1), k, 0.24) + edge((0, 1), (0, 0.02), k, 0.13)
    outline = [outline[0]] + [p for q, p in zip(outline, outline[1:]) if (p[0] - q[0]) ** 2 + (p[1] - q[1]) ** 2 > 1e-5]
    holes = []
    spots = [(0.3, 0.34, 0.13), (0.66, 0.5, 0.17), (0.36, 0.7, 0.08), (0.74, 0.2, 0.06), (0.17, 0.55, 0.05)]
    for u, v, size in spots[1:2] if far else spots:
        u, v = u + (r.random() - 0.5) * 0.1, v + (r.random() - 0.5) * 0.08
        n = 5 if far else 9
        holes.append([(u + math.cos(t) * size * w, v + math.sin(t) * size * w * 1.15) for t, w in
                      ((i / n * 2 * math.pi, (1.0 if i % 2 else 0.55) * (0.8 + r.random() * 0.4)) for i in range(n))])
    for f in cut(outline, holes, (nu, nv), r):
        u, v = sum(p[0] for p in f) / 3, sum(p[1] for p in f) / 3
        points = [shape(*p) for p in f]
        if (points[0] - points[1]).cross(points[0] - points[2]).length > 1e-4:
            block.face(points, "sail", shade(u, v) * 0.9 * block.vary(0.05))
    return block


def rounded(u, v):
    """How far the wind pushes out a square sail, from 0 at the edges to 1 at its fullest."""
    return math.sin(math.pi * u) ** 0.75 * math.sin(math.pi * (0.92 * v ** 0.8))


class Rig:
    """Hangs sails on a ship, numbering them in the order they are added."""

    def __init__(self, root, far):
        self.root, self.far, self.n = root, far, 0

    def hang(self, yard, shape, spars, grid, at=(0, 0, 0)):
        i = self.n
        self.n += 1
        nu, nv = (3, 2) if self.far else grid
        cloth(shape, nu, nv, 20 + i, far=self.far).build(f"Sail_{i}", yard, at)
        cloth(shape, max(1, nu - 3), max(1, nv - 2), 40 + i, torn=True, far=self.far).build(f"Torn_{i}", yard, at)
        if spars is not None and spars.faces:
            spars.build(f"Spar_{i}", yard)

    def square(self, y, z, head, foot, drop, belly=0.24, mast_radius=0.5, arch=0.1, thick=0.3):
        """A square sail and its yard. `head` and `foot` are widths."""
        yard = pivot(f"Yard_{self.n}", self.root, (0, y, z), extras={"kind": "square"})
        front = mast_radius + thick * 0.8

        def shape(u, v):
            x = (u - 0.5) * lerp(head, foot, v)
            lift = arch * drop * (1 - (2 * u - 1) ** 2) * v ** 3
            return Vector((x, rounded(u, v) * belly * (head + foot) / 2, -v * drop + lift))
        spars = Block(3, self.far)
        sides = 3 if self.far else 6
        for side in SIDES:
            spars.stick((0, front, 0.12), (side * head * 0.56, front, 0.12), thick, thick * 0.5, "spar", sides=sides, caps=not self.far)
            if not self.far:
                for q in (0.16, 0.4):
                    x = side * head * q
                    spars.stick((x - 0.09, front, 0.12), (x + 0.09, front, 0.12), thick * 1.25, thick * 1.25, "spar", sides=6, shade=0.55)
        if not self.far:
            spars.box((0, front * 0.5, 0.12), (0.5, front, 0.5), "spar", 0.45)
        self.hang(yard, shape, spars, (9, 5), (0, front, 0))

    def gaff(self, y, throat, rise, gaff, boom, tack, belly=0.16, mast_radius=0.4, clew_lift=0.6, thick=0.28, lateen=0.0):
        """A fore-and-aft sail between a gaff and a boom. The pivot is halfway up the gaff, on the mast."""
        z = throat + rise / 2
        yard = pivot(f"Yard_{self.n}", self.root, (0, y, z), extras={"kind": "fore"})
        start = mast_radius + 0.1

        def shape(u, v):
            up = Vector((0, -start - u * gaff, lerp(-rise / 2, rise / 2, u)))
            down = Vector((0, -start - u * boom, tack - z + clew_lift * u))
            p = up.lerp(down, v)
            hollow = math.sin(math.pi * v) * 0.03 * boom * u  # the free edge curves in
            fullness = math.sin(math.pi * u ** 0.8) * math.sin(math.pi * (0.1 + 0.8 * v))
            return p + Vector((fullness * belly * boom, hollow, 0))
        spars = Block(4, self.far)
        sides = 3 if self.far else 6
        slope = Vector((0, -gaff, rise)).normalized()
        head = Vector((0, -start, -rise / 2 + 0.15))
        spars.stick(head - slope * (0.3 + lateen), head + slope * (math.hypot(gaff, rise) + 0.8), thick, thick * 0.5, "spar", sides=sides)
        low = Vector((0, -mast_radius * 0.5, tack - z - 0.3))
        if boom and not lateen:
            spars.stick(low, low + Vector((0, -boom - start - 0.8, clew_lift)), thick * 1.1, thick * 0.6, "spar", sides=sides)
        if not self.far:
            for q in (0.25, 0.5, 0.75):
                c = head + slope * gaff * q
                spars.stick(c - slope * 0.09, c + slope * 0.09, thick * 1.25, thick * 1.25, "spar", sides=6, shade=0.55)
        self.hang(yard, shape, spars, (8, 7))

    def jib(self, foot, head, clew, belly=0.16):
        """A three-cornered sail on a stay. Its pivot leans with the stay, so turning it keeps it on the rope."""
        foot, head, clew = Vector(foot), Vector(head), Vector(clew)
        run = head - foot
        lean = math.atan2(-run.y, run.z)  # the stay leans aft as it rises
        i = self.n
        holder = pivot(f"Stay_{i}", self.root, head, turn=(lean, 0, 0))
        yard = pivot(f"Yard_{i}", holder, extras={"kind": "jib"})
        back = Matrix.Rotation(lean, 4, "X").inverted()
        low, corner = back @ (foot - head), back @ (clew - head)

        def shape(u, v):
            p = (Vector((0, 0, 0)).lerp(low, v)).lerp(Vector((0, 0, 0)).lerp(corner, v), u)
            hollow = math.sin(math.pi * v) * 0.05 * corner.length * u
            full = math.sin(math.pi * u ** 0.85) * math.sin(math.pi * (0.08 + 0.75 * v)) * v
            return p + Vector((full * belly * corner.length, hollow, 0)) + Vector((0, -0.05, 0))
        self.hang(yard, shape, None, (5, 7))

    def flag(self, y, z, wide=5.0, high=3.0):
        """A plain cloth streaming ahead; the game paints the nation's flag on it."""
        mastness = pivot("Flag", self.root, (0, y, z))
        block = Block(5, self.far)
        n, m = (2, 1) if self.far else (8, 3)
        for i in range(n):
            for j in range(m):
                c = [(i / n, j / m), ((i + 1) / n, j / m), ((i + 1) / n, (j + 1) / m), (i / n, (j + 1) / m)]
                block.face([(0, 0.15 + u * wide, -v * high) for u, v in c], "flag", out=(1, 0, 0), uv=[(u, 1 - v) for u, v in c], smooth=True)
        block.build("Cloth", mastness)


# --- wreckage -------------------------------------------------------------------------------------


def wreck(hull, seed, holes, rails, far, spars=()):
    """Shot holes with splintered edges, bites out of the rail and fallen timber."""
    block = Block(seed, far)
    r = block.random

    def splinter(at, way, long, wide, shade=1.0):
        at, way = Vector(at), Vector(way).normalized()
        block.stick(at, at + way * long, wide, 0.02, "deck", sides=3, shade=shade * block.vary(0.08), caps=not far)
    for s, q, side, size in holes:
        z = hull.sheer(s) * q
        n = 5 if far else 11
        ring, frames = [], []
        for i in range(n):
            t = i / n * 2 * math.pi
            w = size * (1.0 if i % 2 else 0.62) * (0.85 + 0.3 * r.random())
            zz = z + math.sin(t) * w * 0.8
            ss = s + math.cos(t) * w / hull.length
            ring.append(hull.at(min(0.98, max(0.01, ss)), zz, side, 0.24))
            frames.append(t)
        middle = hull.at(s, z, side, 0.24)
        for a, b in zip(ring, ring[1:] + ring[:1]):
            block.face([middle, a, b], "iron", 0.35, out=(side, 0, 0))
        outward = hull.at(s, z, side, 1) - hull.at(s, z, side, 0)
        for p, t in list(zip(ring, frames))[::4 if far else 1]:
            away = (p - middle).normalized()
            splinter(p + away * 0.25 - outward * 0.05, -away * (0.5 + r.random() * 0.5) + outward * (0.5 + r.random() * 0.8), size * (0.5 + 0.5 * r.random()), 0.17)
        # Sprung planks either side of the hole.
        for d in (() if far else (-1, 1)):
            p = hull.at(min(0.98, max(0.01, s + d * size * 0.5 / hull.length)), z + d * size * 0.45, side, 0.2)
            q2 = hull.at(min(0.98, max(0.01, s + d * size * 1.7 / hull.length)), z + d * size * 0.62, side, 0.85)
            block.sweep([p, q2], 0.16, 0.42, "planks", 0.8)
    for s0, s1, side in rails:
        steps = [lerp(s0, s1, i / (1 if far else 5)) for i in range(2 if far else 6)]
        top = lambda s: hull.top(s)
        for a, b in zip(steps, steps[1:]):
            da, db = (0.5 + r.random() * 0.8 for _ in range(2))
            pa, pb = hull.at(a, top(a), side, 0.34), hull.at(b, top(b), side, 0.34)
            block.face([pa + Vector((0, 0, 0.32)), pb + Vector((0, 0, 0.32)), pb - Vector((0, 0, db)), (pa + pb) / 2 - Vector((0, 0, 1.5 if a != steps[0] else 0.5)), pa - Vector((0, 0, da))],
                       "iron", 0.35, out=(side, 0, 0))
            ia, ib = hull.at(a, top(a), side, -0.52), hull.at(b, top(b), side, -0.52)
            block.face([pa + Vector((0, 0, 0.32)), pb + Vector((0, 0, 0.32)), ib + Vector((0, 0, 0.32)), ia + Vector((0, 0, 0.32))], "iron", 0.4, out=(0, 0, 1))
            for _ in range(1 if far else 3):
                t = r.random()
                splinter(pa.lerp(pb, t) - Vector((side * 0.3, 0, 0.1)), (side * (r.random() - 0.35), (r.random() - 0.5) * 1.2, 1), 0.7 + r.random() * 1.1, 0.16)
    for a, b, radius in spars:
        block.stick(a, b, radius, radius * 0.6, "spar", sides=3 if far else 6, shade=0.9)
        for end, way in ((Vector(a), Vector(a) - Vector(b)), (Vector(b), Vector(b) - Vector(a))):
            for _ in range(1 if far else 4):
                splinter(end, way.normalized() + Vector((r.random() - 0.5, r.random() - 0.5, r.random() - 0.5)) * 0.9, 0.5 + r.random() * 0.6, radius * 0.5)
    return block


# --- deck clutter ---------------------------------------------------------------------------------


def hatch(block, y, z, size):
    block.box((0, y, z + 0.18), (size[0], size[1], 0.36), "trim", 0.9)
    block.box((0, y, z + 0.22), (size[0] - 0.4, size[1] - 0.4, 0.36), "iron", 0.9)
    if not block.far:
        n = round(size[0] / 0.55)
        for i in range(1, n):
            block.box((lerp(-size[0] / 2 + 0.2, size[0] / 2 - 0.2, i / n), y, z + 0.42), (0.13, size[1] - 0.4, 0.1), "deck")


def ships_boat(block, at, long, wide):
    """A rowing boat stowed on deck."""
    rings = []
    for t in (0, 0.2, 0.5, 0.8, 1):
        w = wide / 2 * (0.55 if t == 0 else math.sin(math.pi * (0.2 + 0.72 * t)) if t < 1 else 0.05)
        y = lerp(-long / 2, long / 2, t)
        lift = 0.25 * (2 * t - 1) ** 2
        rings.append([Vector(at) + Vector(p) for p in ((-w, y, 0.9 + lift), (-w * 0.6, y, lift), (w * 0.6, y, lift), (w, y, 0.9 + lift))])
    if block.far:
        rings = [rings[0], rings[2], rings[4]]
    block.loft(rings, "band", 0.95)
    for p, q in zip(rings, rings[1:]):
        block.face([p[0] + Vector((0.12, 0, 0.02)), p[3] + Vector((-0.12, 0, 0.02)), q[3] + Vector((-0.05, 0, 0.02)), q[0] + Vector((0.05, 0, 0.02))], "deck", 0.6, out=(0, 0, 1))
    if not block.far:
        for side in (0, 3):
            block.sweep([r[side] for r in rings], 0.18, 0.16, "trim")
        for t in (1, 2, 3):
            block.box((at[0], rings[t][0].y, rings[t][0].z + 0.02), (rings[t][3].x - rings[t][0].x, 0.35, 0.1), "deck")


def barrel(block, at, size=1.0, paint="spar"):
    if block.far:
        return
    block.lathe(at, [(0.38 * size, 0), (0.5 * size, 0.55 * size), (0.38 * size, 1.1 * size)], paint, sides=7)
    for z in (0.22, 0.78):
        block.lathe((at[0], at[1], at[2] + z * size), [(0.49 * size, 0), (0.49 * size, 0.12 * size)], "iron", sides=7)


def helm(block, y, z):
    if block.far:
        return
    block.box((0, y, z + 0.5), (0.34, 0.5, 1.0), "trim")
    block.stick((0, y + 0.3, z + 1.15), (0, y + 0.46, z + 1.15), 0.62, 0.62, "spar", sides=8)
    for i in range(4):
        t = i * math.pi / 4
        d = Vector((math.cos(t), 0, math.sin(t))) * 0.9
        block.stick(Vector((0, y + 0.38, z + 1.15)) - d, Vector((0, y + 0.38, z + 1.15)) + d, 0.06, 0.06, "trim", sides=3)


# --- the three ships ------------------------------------------------------------------------------


def sloop(far):
    hull = Hull(24, 7.4, [(0, 2.7), (0.35, 2.05), (0.6, 2.1), (1, 3.5)], 2.0,
                plan=[(0, 0.66), (0.2, 0.86), (0.45, 1), (0.65, 0.93), (0.82, 0.62), (0.93, 0.3), (1, 0.05)],
                waterline=[(0, 0.42), (0.2, 0.74), (0.45, 0.9), (0.65, 0.74), (0.82, 0.4), (0.93, 0.15), (1, 0.04)],
                bow_rake=3.0, stern_rake=1.7, castles=[(0, 0.26, 0.95)], bulwark=0.95, rows=4 if not far else 3, band=2 if not far else 1, stations=16 if not far else 5)
    body = Block(11, far)
    planking(hull, body)
    decking(hull, body)
    timbers(hull, body, [(0.5, "trim", 0.26)], head="scroll", windows=3)
    deck = lambda y: hull.deck(hull.s_at(y, 1.5))
    hatch(body, -1.6, deck(-1.6), (2.2, 2.6))
    if not far:
        body.box((0, 7.0, deck(7.0) + 0.35), (1.3, 1.5, 0.9), "planks", 1.05, bevel=0.12)
        body.box((0, 7.0, deck(7.0) + 0.85), (1.6, 1.8, 0.2), "trim")
        barrel(body, (1.7, 0.6, deck(0.6)))
        barrel(body, (2.3, -0.3, deck(-0.3)), 0.9)
        barrel(body, (-2.2, -4.4, deck(-4.4)), 0.95)
    helm(body, -8.4, hull.deck(0.12))
    rig = Block(12, far)
    my, top = 2.6, 22.0
    mast(rig, my, deck(my) - 0.1, top, 0.6)
    tip = Vector((0, 19.0, 6.4))
    rig.stick((0, 8.2, 3.0), tip, 0.5, 0.24, "spar", sides=4 if far else 7)
    shrouds(rig, hull, my, 16.2, 3, 1.05)
    stay(rig, tip, (0, my, 17.8))
    stay(rig, (0, 11.4, 4.0), (0, my, 14.6))

    def sails(root):
        r = Rig(root, far)
        r.gaff(my, throat=14.8, rise=4.6, gaff=9.6, boom=14.0, tack=5.0, mast_radius=0.52, clew_lift=1.2, belly=0.16, thick=0.36)
        r.jib((0, 12.0, 4.2), (0, my + 0.45, 14.4), (0, 3.9, 4.7), belly=0.13)
        r.jib((0, 18.4, 6.6), (0, my + 0.4, 17.9), (0, 8.4, 5.7), belly=0.14)
        r.flag(my, top)
    muzzles = guns(hull, [0.33, 0.47, 0.61], 0.66, far, 0.85)
    wrecks = [
        wreck(hull, 61, [(0.55, 0.5, 1, 1.15), (0.3, 0.45, -1, 1.1)], [(0.62, 0.74, -1)], far),
        wreck(hull, 62, [(0.76, 0.5, 1, 1.0), (0.66, 0.42, -1, 1.25)], [(0.36, 0.5, 1)], far),
        wreck(hull, 63, [(0.14, 0.75, 1, 1.35), (0.83, 0.5, -1, 0.95)], [(0.04, 0.2, -1)], far, [((-2.6, 3.8, 1.8), (4.3, 6.8, 3.4), 0.26)]),
    ]
    return hull, body, rig, sails, muzzles, wrecks


def brigantine(far):
    hull = Hull(34, 10.2, [(0, 4.1), (0.35, 3.1), (0.62, 3.15), (1, 4.9)], 2.6,
                plan=[(0, 0.66), (0.2, 0.87), (0.45, 1), (0.68, 0.97), (0.84, 0.72), (0.94, 0.38), (1, 0.05)],
                waterline=[(0, 0.4), (0.2, 0.74), (0.45, 0.92), (0.68, 0.84), (0.84, 0.52), (0.94, 0.2), (1, 0.04)],
                bow_rake=3.4, stern_rake=2.3, castles=[(0, 0.3, 1.75), (0.8, 1, 0.8)], bulwark=1.1, rows=5 if not far else 4, band=3 if not far else 2, tumble=0.12,
                stations=20 if not far else 6)
    body = Block(21, far)
    planking(hull, body)
    decking(hull, body)
    timbers(hull, body, [(0.6, "trim", 0.3), (0.2, "planks", 0.4)], head="bird", windows=4, lanterns=1)
    deck = lambda y: hull.deck(hull.s_at(y, 2.5))
    hatch(body, 2.0, deck(2.0), (2.8, 3.0))
    ships_boat(body, (2.9, -1.0, deck(-1.0) + 0.1), 4.6, 2.2)
    if not far:
        for x, y in ((3.2, 5.2), (3.4, 4.1), (-3.3, -1.0), (-3.2, 6.0)):
            barrel(body, (x, y, deck(y)))
        body.lathe((0, 5.4, deck(5.4)), [(0.75, 0), (0.45, 0.35), (0.45, 0.9), (0.8, 1.0), (0.8, 1.35)], "trim", sides=8)
    helm(body, -12.0, hull.deck(0.14))
    rig = Block(22, far)
    fy, my = 8.0, -4.0
    mast(rig, fy, deck(fy), 33.0, 0.78, tops=(17.2,))
    mast(rig, my, deck(my), 34.0, 0.78, tops=(21.6,))
    tip = Vector((0, 25.0, 9.6))
    rig.stick((0, 13.0, 4.9), tip, 0.64, 0.3, "spar", sides=4 if far else 7)
    shrouds(rig, hull, fy, 17.2, 4, 0.95, 6)
    shrouds(rig, hull, my, 21.6, 4, 0.95, 7)
    stay(rig, tip, (0, fy, 32.8))
    stay(rig, (0, my, 21.8), (0, fy, 5.0))
    for side in SIDES:  # backstays
        stay(rig, (0, fy, 32.4), hull.at(hull.s_at(0.5, 3), hull.top(0.5), side, 0.1))
        stay(rig, (0, my, 32.0), hull.at(hull.s_at(-13.5, 5), hull.top(0.1), side, 0.1))

    def sails(root):
        r = Rig(root, far)
        r.square(fy, 17.0, 15.4, 16.2, 9.2, mast_radius=0.72, thick=0.46)
        r.gaff(my, throat=19.6, rise=4.8, gaff=9.4, boom=14.2, tack=8.0, mast_radius=0.7, clew_lift=1.2, thick=0.42)
        r.square(fy, 25.4, 12.0, 14.6, 7.6, mast_radius=0.58, thick=0.38)
        r.jib((0, 24.1, 10.5), (0, 13.6, 24.8), (0, 14.4, 9.0), belly=0.17)
        r.square(fy, 31.4, 8.2, 11.2, 5.3, belly=0.18, mast_radius=0.46, thick=0.32)
        r.flag(my, 34.0)
    muzzles = guns(hull, [0.31, 0.41, 0.51, 0.61, 0.71], 0.72, far)
    wrecks = [
        wreck(hull, 71, [(0.56, 0.5, 1, 1.5), (0.36, 0.5, -1, 1.5)], [(0.6, 0.72, -1)], far),
        wreck(hull, 72, [(0.76, 0.55, 1, 1.35), (0.66, 0.45, -1, 1.6)], [(0.34, 0.47, 1)], far),
        wreck(hull, 73, [(0.16, 0.85, 1, 1.7), (0.84, 0.5, -1, 1.3)], [(0.03, 0.18, -1)], far, [((-3.6, 3.0, 2.7), (6.2, 6.4, 4.6), 0.34)]),
    ]
    return hull, body, rig, sails, muzzles, wrecks


def merchantman(far):
    hull = Hull(42, 15.2, [(0, 6.2), (0.35, 4.5), (0.6, 4.4), (1, 6.4)], 3.4,
                plan=[(0, 0.62), (0.2, 0.88), (0.42, 1), (0.7, 1), (0.86, 0.82), (0.95, 0.5), (1, 0.05)],
                waterline=[(0, 0.42), (0.2, 0.8), (0.42, 0.98), (0.7, 0.96), (0.86, 0.7), (0.95, 0.34), (1, 0.04)],
                bow_rake=2.8, stern_rake=2.6, castles=[(0, 0.18, 4.9), (0.18, 0.4, 2.5), (0.78, 1, 1.9)], bulwark=1.25, rows=6 if not far else 4, band=4 if not far else 2, tumble=0.22,
                stations=17 if not far else 6)
    body = Block(31, far)
    planking(hull, body)
    decking(hull, body)
    timbers(hull, body, [(0.667, "trim", 0.36), (0.333, "planks", 0.5)], head="bird", windows=5, gallery=True, lanterns=3 if not far else 1)
    deck = lambda y: hull.deck(hull.s_at(y, 3.5))
    hatch(body, 7.2, deck(7.2), (4.0, 3.2))
    ships_boat(body, (3.9, 1.4, deck(1.4) + 0.1), 5.8, 2.7)
    if not far:
        for x, y, k in ((5.2, 7.6, 1.15), (5.3, 6.2, 1.15), (4.4, 6.9, 1.15), (-5.3, 1.2, 1.15), (-5.2, 8.4, 1.15), (-5.2, 0, 1.0)):
            barrel(body, (x, y, deck(y)), k)
        for x, y, k in ((-4.6, 5.0, 1.5), (-5.0, 6.8, 1.2), (-3.4, 3.6, 1.3)):
            body.box((x, y, deck(y) + k / 2), (k, k, k), "deck", 0.85, turn=12, bevel=0.1)
    helm(body, -7.4, hull.deck(0.3))
    rig = Block(32, far)
    fy, my, zy = 13.4, 1.0, -12.6
    mast(rig, fy, hull.deck(0.83), 37.0, 0.92, tops=(20.4,))
    mast(rig, my, deck(my), 42.0, 1.05, tops=(23.0,))
    mast(rig, zy, hull.deck(0.2), 31.0, 0.78, tops=(19.8,))
    tip = Vector((0, 29.5, 13.2))
    rig.stick((0, 17.4, 7.0), tip, 0.78, 0.36, "spar", sides=4 if far else 7)
    shrouds(rig, hull, fy - 0.6, 20.2, 4, 1.05, 6)
    shrouds(rig, hull, my, 22.8, 4, 1.15, 7)
    shrouds(rig, hull, zy, 19.6, 3, 1.05, 4)
    stay(rig, tip, (0, fy, 36.8))
    stay(rig, (0, fy, 30.0), (0, my, 41.6))
    stay(rig, (0, my, 23.6), (0, zy, 30.6))
    for side in SIDES:  # backstays
        stay(rig, (0, fy, 36.4), hull.at(hull.s_at(6.0, 4), hull.top(0.62), side, 0.1))
        stay(rig, (0, my, 40.0), hull.at(hull.s_at(-8.4, 6), hull.top(0.3), side, 0.1))

    def sails(root):
        r = Rig(root, far)
        r.square(my, 22.6, 20.0, 20.8, 12.0, mast_radius=0.95, thick=0.58)
        r.square(fy, 20.0, 17.0, 17.6, 9.6, mast_radius=0.85, thick=0.54)
        r.square(my, 32.2, 14.6, 19.0, 9.2, mast_radius=0.78, thick=0.46)
        r.square(fy, 28.6, 12.6, 16.2, 8.2, mast_radius=0.66, thick=0.44)
        r.gaff(zy, throat=17.4, rise=4.8, gaff=7.4, boom=6.8, tack=13.3, mast_radius=0.7, clew_lift=0.4, thick=0.42, lateen=5.0)
        r.square(zy, 27.6, 9.6, 12.2, 6.6, mast_radius=0.58, thick=0.36)
        r.square(28.0, 12.4, 9.0, 9.6, 5.6, belly=0.2, mast_radius=0.0, thick=0.36)
        r.square(my, 39.2, 9.8, 13.8, 6.2, mast_radius=0.56, thick=0.36)
        r.square(fy, 34.8, 8.4, 11.8, 5.5, belly=0.18, mast_radius=0.52, thick=0.34)
        r.flag(my, 43.4)
    rig.stick((0, my, 41.8), (0, my, 43.8), 0.2, 0.14, "spar", sides=4)
    muzzles = guns(hull, [0.22, 0.295, 0.37, 0.445, 0.52, 0.595, 0.67, 0.745], 0.75, far, 1.1)
    wrecks = [
        wreck(hull, 81, [(0.55, 0.5, 1, 2.0), (0.38, 0.5, -1, 2.0)], [(0.6, 0.71, -1)], far),
        wreck(hull, 82, [(0.75, 0.55, 1, 1.8), (0.66, 0.5, -1, 2.1)], [(0.43, 0.56, 1)], far),
        wreck(hull, 83, [(0.24, 1.15, 1, 2.1), (0.82, 0.6, -1, 1.8)], [(0.03, 0.15, -1)], far, [((-5.0, 4.2, 4.0), (9.2, 8.4, 6.4), 0.44)]),
    ]
    return hull, body, rig, sails, muzzles, wrecks


FLEET = {"sloop": sloop, "brigantine": brigantine, "merchantman": merchantman}


def build(name, far=False, root=None):
    """Puts a ship in the current Blender file and returns its root."""
    hull, body, rig, sails, muzzles, wrecks = FLEET[name](far)
    # Make the hull exactly as long as the rules say, trim and all.
    low, high = min(v.y for v in body.verts), max(v.y for v in body.verts)
    grow = hull.length / (high - low)
    for block in (body, muzzles, *wrecks):
        for v in block.verts:
            v.y = (v.y - (low + high) / 2) * grow
    root = root or pivot(name.capitalize())
    base = pivot("Hull", root)
    body.build("Body", base)
    rig.build("Rigging", base)
    muzzles.build("Guns", root)
    sails(root)
    damage = pivot("Wreck", root)
    for i, block in enumerate(wrecks):
        block.build(f"Wreck_{i}", damage)
    return root


def main(out):
    out = pathlib.Path(out)
    out.mkdir(parents=True, exist_ok=True)
    for name in FLEET:
        for far in (False, True):
            fresh()
            build(name, far)
            export(out / f"{name}{'_far' if far else ''}.glb")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1])
