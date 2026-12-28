"""Standing rigging stays with the ship. Each yard carries its own canvas and running gear."""
import math

import numpy as np

from shape import Node, Shape, lerp, unit
from hull import V, BLACK

# Mast positions, heights and course widths in hull lengths. Main comes first so its course survives longest.
# A negative width denotes a fore-and-aft sail. The last number counts the square sails above the course.
PLANS = {
    "pinnace": [(.015, .79, -.72, 0)],
    "sloop": [(.082, 1.13, -.69, 1)],
    "brig": [(-.142, 1.02, -.53, 1), (.237, .78, .31, 1)],
    "barque": [(-.082, .83, -.314, 0), (.24, .75, -.415, 0), (-.357, .64, -.254, 0)],
    "fluyt": [(-.073, .93, .51, 1), (.296, .76, .41, 1), (-.324, .62, -.31, 0)],
    "merchant": [(-.092, .85, .46, 1), (.23, .73, .37, 1), (-.337, .61, -.28, 0)],
    "frigate": [(-.074, .98, .48, 2), (.247, .88, .39, 2), (-.306, .82, -.34, 2)],
    "war": [(-.018, 1.07, .43, 2), (.268, .94, .35, 2), (-.211, .81, -.198, 1), (-.387, .69, -.154, 1)],
    "treasure": [(-.107, .84, .44, 1), (.218, .76, .38, 1), (-.34, .63, -.32, 0)],
}


def cord(b, a, c, radius=.046, tint=.36, material="rope", sag=0):
    path = [a, (a + c) * .5 - V(0, 0, sag), c] if sag else [a, c]
    b.tube(material, path, radius, 3, tint, caps=False)


def mast(b, h, y, top, course, stages, radius):
    base = V(0, y, h.deck_z(y))
    tip = V(0, y, top)
    ends = [base[2], course + .55, top] if stages else [base[2], top]
    if stages > 1:
        ends.insert(2, lerp(course, top, .56))
    for i, (lo, hi) in enumerate(zip(ends, ends[1:])):
        r = radius * .68 ** i
        axis = V(0, y, lo)
        b.tube("spar", [axis, V(0, y, hi)], [r, r * .72], 5 if h.far else 10, .86)
        if i:
            size = r * 6
            b.lathe("band", axis, [(size * .58, -.52), (size, -.16), (size, .07), (.04, .07)], 6 if h.far else 12)
            if not h.far:
                b.lathe("trim", axis, [(size * 1.02, -.16), (size * 1.02, .02)], 12)
                for x in (-r, r):
                    b.box("planks", axis + V(x, 0, -.56), (.24, size * 1.86, .24), BLACK)
                b.box("iron", axis + V(0, 0, .52), (r * 2.7, r * 3.6, .19))
        if not h.far:
            for t in np.linspace(.08, .97, 7 if not i else 4):
                b.tube("iron", [axis + V(0, 0, t * (hi - lo) + dz) for dz in (0, .125)],
                       r * (1.08 - .28 * t), 8, .5, caps=False)
    b.ball("trim", tip, radius * .78, 5 if h.far else 8)
    count = (3 if h.length < 30 else 2) if h.far else 4 if h.length < 31 else 5
    feet = h.channel(y + h.length * .018, max(h.y0 + .6, y - h.length * .091), count)
    side = Shape()
    head = V(radius, y, course + .24)
    for p in feet:
        cord(side, p, head, .067, .18)
    if not h.far or h.length <= 32 or not stages:
        for z in np.arange(1, head[2] - feet[0, 2] - .7, .56):
            a, c = lerp(feet[[0, -1]], head, z / (head[2] - feet[0, 2]))
            cord(side, a, c, .032, .39)
        cord(side, feet[-1], tip - V(0, 0, .96), .058, .22)
        if stages:
            for dy in (-.63, 0, .63):
                cord(side, head + V(radius * 2, dy, .36), tip - V(0, 0, 1.64), .038)
        cord(side, base + V(radius + .18, 0, .48), head + V(.18, 0, 0), .045, .92)
    b.add(side.mirror())
    return tip


def canvas(surface, far, seed, width, height, torn, square):
    """The same cutting pattern makes the whole sail and its shot-through twin."""
    b = Shape(far, seed)
    cols, rows = (5, 4) if far else (max(10, int(width * .85)), max(9, int(height * .88)))
    u, v = np.meshgrid(np.linspace(0, 1, cols + 1), np.linspace(0, 1, rows + 1))
    if torn:
        # Break the weave around a hole, so the torn edges don't betray the rectangular grid.
        u[1:-1, 1:-1] += b.random.uniform(-.31, .31, (rows - 1, cols - 1)) / cols
        v[1:-1, 1:-1] += b.random.uniform(-.31, .31, (rows - 1, cols - 1)) / rows
        v[-1, 1:-1] -= b.random.uniform(.04, .29, cols - 1)
        u[1:-1, 0] += b.random.uniform(.01, .12, rows - 1)
        u[1:-1, -1] -= b.random.uniform(.01, .12, rows - 1)
    p = surface(u, v)
    shade = (.99 - .145 * v - .095 * np.abs(2 * u - 1) ** 6) * (.82 if torn else 1)
    uv = np.stack([width * u, v * height], -1)
    b.grid("sail", p, shade[..., None], uv)
    if torn:
        points, _, tex, colour, faces = b.parts.pop("sail")[0]
        centres = tex[faces].mean(1) / (width, height)
        keep = np.ones(len(faces), bool)
        for x, y, r in [(.32, .38, .15), (.68, .57, .16), (.59, .20, .078), (.24, .74, .083)]:
            keep &= np.linalg.norm(centres - (x, y), axis=1) > r * b.random.uniform(.67, 1.25, len(faces))
        b.put("sail", points, faces[keep], tex, colour)
    elif not far:
        for edge in (p[:, 0], p[:, -1], p[-1]):
            if np.linalg.norm(edge[-1] - edge[0]) > .25:
                b.tube("sail", edge, .047, 3, "a67f51", caps=False)
        if square:
            for row in (rows // 3, rows // 2):
                # A doubled strip of canvas at each reef, with short hanging ties.
                strip = p[row:row + 2]
                a = strip[0] + V(0, .04, 0)
                b.grid("sail", np.stack([a, a + unit(strip[1] - strip[0]) * .18]), "d1ba90")
                for point in a[1:-1:2]:
                    cord(b, point, point + V(.08, .10, -.54), .038, "88633c", "sail")
    return b


class Rig:
    def __init__(self, root, far):
        self.root, self.far, self.count = root, far, 0

    def hang(self, at, kind, surface, width, height, spar=None, lean=0):
        i = self.count
        self.count += 1
        parent = self.root
        if kind == "jib":
            parent = Node(f"Stay_{i}", self.root, at, lean)
            at = (0, 0, 0)
        yard = Node(f"Yard_{i}", parent, at, extras={"kind": kind})
        if spar:
            Node(f"Spar_{i}", yard, shape=spar)
        for torn in (False, True):
            cloth = canvas(surface, self.far, i + 81, width, height, torn, kind == "square")
            Node(f"{'Torn' if torn else 'Sail'}_{i}", yard, shape=cloth)

    def square(self, y, z, width, drop, taper):
        b = Shape()
        arm = width * .5
        reach = arm * 1.13
        r = .06 + width * .007
        b.tube("spar", [(-reach, 0, 0), (0, 0, 0), (reach, 0, 0)], [r * .54, r, r * .54], 4 if self.far else 8)
        if not self.far:
            for sign in (-1, 1):
                end = V(sign * reach, 0, 0)
                cord(b, end, V(0, 0, min(3.6, drop * .31)), .052, .22, "spar")
                cord(b, end, V(0, 0, -.3), .038, .24, "spar", .54)
                cord(b, end, V(0, 0, -drop * .71), .044, .24, "spar", .38)
                b.tube("spar", [end * .86, end * .95], r * .78, 6, .18)
        def surface(u, v):
            x = u * 2 - 1
            arc = (1 - x * x)
            belly = drop * (.245 + .11 * arc) * np.sin(np.pi * v ** .81 * .92)
            folds = .084 * np.sin(12 * np.pi * u + v) * (1 - v) ** 3 * np.sin(np.pi * v * 2)
            return np.stack([x * arm * lerp(1, taper, v), belly * (1 - .85 * x ** 6) + folds,
                             -drop * v * (1 - .094 * arc * v)], -1)
        self.hang((0, y + .27, z), "square", surface, width, drop, b)

    def fore(self, y, z, span, low, lateen):
        b = Shape()
        # The lateen yard crosses the mast, unlike a gaff which starts there.
        start = V(0, span * .43, -(z - low) * .93) if lateen else V(0, 0, 0)
        end = V(0, -span * (.57 if lateen else .72), (z - low) * (.92 if lateen else .24))
        tack = V(0, -span * .56, low - z) if lateen else V(0, 0, low - z)
        clew = V(0, -span * (.60 if lateen else 1), low - z + span * .086)
        b.tube("spar", [lerp(start, end, -.05), lerp(start, end, .48), lerp(start, end, 1.07)],
               [.1, .165, .072], 4 if self.far else 8)
        if not lateen:
            b.tube("spar", [tack, clew * V(1, 1.055, 1)], [.15, .09], 4 if self.far else 7)
        if not self.far:
            cord(b, end, clew, .05, .33, "spar")
            cord(b, end, V(0, 0, end[2] * .92), .05, .32, "spar")
        def surface(u, v):
            sheet = lerp(lerp(start, end, u[..., None]), lerp(tack, clew, u[..., None]), v[..., None])
            sheet[..., 0] = span * .19 * abs(np.sin(np.pi * u)) ** .7 * abs(np.sin(np.pi * v)) ** .8
            return sheet
        self.hang((0, y, z), "fore", surface, span, z - low, b)

    def jib(self, head, tack, width):
        length = np.linalg.norm(head - tack)
        lean = math.atan2(tack[1] - head[1], head[2] - tack[2])
        def surface(u, v):
            w = width * u * v
            return np.stack([width * .21 * np.sin(np.pi * u) * np.sin(v * 2.4), -w,
                             -length * v + w * math.tan(lean) * .69], -1)
        self.hang(head, "jib", surface, width, length, lean=lean)


def rig(root, hull, h, family, tier):
    b, layout, length = Shape(h.far), Rig(root, h.far), h.length
    Node("Rigging", hull, shape=b)
    tips, tops = [], []
    for i, (station, height, width, stages) in enumerate(PLANS[family]):
        y = length * station
        top = height * length * (.94 + .057 * tier)
        low = h.top_z(y) + 1.14
        if tier == 2 and i == 0 and stages == 1 and family != "sloop":
            stages += 1
        lateen = width < 0 and family not in ("sloop", "brig", "frigate")
        course = lerp(low, top, .47 if lateen else .58 if width < 0 else .46 if stages == 1 else .392)
        tips.append(mast(b, h, y, top, course, stages, .14 + length * (.005 if i < 2 else .003)))
        spread = abs(width) * length * (.94 + .06 * tier)
        if width < 0:
            layout.fore(y, course, spread, low, lateen)
        else:
            layout.square(y, course, spread, course - low, 1.06)
        edges = np.linspace(course + .66, top - 2.65, stages + 1)
        for j in range(stages):
            wide = spread * (.76 if not j else .49)
            tops.append((y, edges[j + 1], wide, edges[j + 1] - edges[j] - .28, 1.25))
    fore = max(tips, key=lambda a: a[1])
    for tip in tips:
        ahead = [t for t in tips if t[1] > tip[1]]
        if ahead:
            next_mast = min(ahead, key=lambda a: a[1])
            for f in (.29, .71):
                cord(b, tip - V(0, 0, 1.5), next_mast * V(1, 1, f), .063, .23)
    base = V(0, h.y1 - length * .09, h.top_z(h.y1) - .48)
    reach = {"sloop": .84, "brig": .65, "barque": .54, "pinnace": .58, "fluyt": .72}.get(family, .646)
    end = V(0, length * reach, base[2] + length * (.06 if family in ("barque", "pinnace") else .158))
    b.tube("spar", [base, end], [length * .009, length * .0038], 5 if h.far else 10)
    cord(b, end, V(0, h.y1 - .1, .64), .059)
    for sign in (-1, 1):
        cord(b, end, h.at(.86, h.rail(.86)) * V(sign, 1, 1), .056)
    count = {"sloop": 2 + (tier > 0), "brig": 2, "pinnace": 1 + (tier == 2), "frigate": 2}.get(family, 0)
    for i in range(max(1, count)):
        head = fore - V(0, 0, length * (.086 + .113 * i))
        tack = lerp(end, base, i * .32)
        cord(b, head, tack, .057, .32)
        if count:
            layout.jib(head, tack, min((head[2] - tack[2]) * .48, length * (.22 if count > 1 else .29)))
    if family == "barque" and tier == 2:
        layout.jib(fore - V(0, 0, length * .086), end, length * .19)
    if family in ("brig", "frigate"):
        head = tips[0] - V(0, 0, length * .18)
        layout.jib(head, fore * V(1, 1, .29), length * .222)
        cord(b, head, fore * V(1, 1, .29))
    if family not in ("sloop", "pinnace", "barque"):
        spot = lerp(base, end, .87)
        layout.square(spot[1], spot[2], length * .242, spot[2] * .68, .92)
        if family == "treasure" or family in ("fluyt", "merchant") and tier == 2:
            b.tube("spar", [spot, spot + V(0, 0, length * .18)], [.154, .084], 5)
            tops.append((spot[1], spot[2] + length * .167, length * .196, length * .13, 1.14))
    for square in tops:
        layout.square(*square)
    flag = Shape()
    u, v = np.meshgrid(np.linspace(0, 1, 6 if h.far else 14), np.linspace(0, 1, 4 if h.far else 7))
    flag.grid("flag", np.stack([.42 * np.sin(u * 9 + v) * u, 5 * u, -3 * v - .18 * u * np.sin(6 * u)], -1),
              uv=np.stack([u, v], -1))
    Node("Cloth", Node("Flag", root, tips[0]), shape=flag)
