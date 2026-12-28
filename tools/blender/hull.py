"""Hulls and everything built into them: planking, wales, decks, castles, guns, sterns, heads and channels.

`s` runs from 0 at the stern to 1 at the bow and `z` is height above the water, so a place on the side is (s, z).
Most pieces are made for the starboard side and then mirrored.
"""
import math

import numpy as np

from shape import Curve, Shape, frame, lerp, paint, turned, unit

GILT, TAN, CREAM = "f2c063", "d9a765", "f3e6c8"
BLACK, WINE, GREEN = "2b2726", "5e2220", "47592b"
V = lambda *p: np.array(p, float)
STEEP = 1.8  # how fast the raked ends straighten towards the middle


class Span:
    """A stretch of deck from `a` to `b`. `deck` and `top` are heights above the hull's rail line, or curves of `s`."""

    def __init__(self, a, b, deck, top, paints=None, inner=None, rail=None, front=None):
        flat = lambda v: v if callable(v) else (lambda s, v=v: np.full(np.shape(s), float(v)))
        self.a, self.b, self.deck, self.top = a, b, flat(deck), flat(top)
        self.paints, self.inner, self.rail, self.front = paints or [], inner, rail, front


class Hull:
    def __init__(self, far, length, beam, draught, head, tail, stem, transom, plan, wale, rail, full, tumble, spans, inner="8a5a38", cap=TAN, deck=1.0):
        self.far, self.length, self.beam, self.draught = far, length, beam, draught
        self.y0, self.y1 = -length / 2 + tail, length / 2 - head
        self.stem, self.transom = stem, transom
        self.plan, self.wale, self.rail, self.full, self.tumble = (Curve(*c) for c in (plan, wale, rail, full, tumble))
        self.spans, self.inner, self.cap, self.deck_tint = spans, inner, cap, deck
        self.body, self.guns = Shape(far, 5), Shape(far, 6)
        self.count = 0  # guns

    # --- the form -----------------------------------------------------------------------------

    def half(self, s, z):
        """Half the breadth at a height: full amidships, fine at the ends, and leaning in above the wale."""
        s, z = np.broadcast_arrays(np.asarray(s, float), np.asarray(z, float))
        broad, widest, f = self.plan(s) * self.beam / 2, self.wale(s), self.full(s)
        t = np.clip((z + self.draught) / (widest + self.draught), 0, 1)
        fine = 1.15 + 2.6 * (1 - f) ** 2 * np.where(s < 0.5, 1.15, 0.55)
        below = broad * ((1 - f) * t ** fine + f * (1 - (1 - t) ** 2.7) ** 0.45)
        up = np.maximum(z - widest, 0)
        above = broad - self.tumble(s) * up * up / (up + 1.2) * np.minimum(1, 2.6 * broad / self.beam)
        return np.maximum(np.where(z <= widest, below, above), 0.17)

    def y(self, s, z):
        s, z = np.broadcast_arrays(np.asarray(s, float), np.asarray(z, float))
        top, d = self.rail(1.0), self.draught
        bow = self.stem * np.clip((top - z) / (top + d), 0, 1) ** 2.1
        stern = self.transom * (self.rail(0.0) - z) / (self.rail(0.0) + d)
        return lerp(self.y0, self.y1, s) - bow * s ** 3 + stern * (1 - s) ** STEEP

    def at(self, s, z, out=0.0):
        """A place on the starboard side, `out` metres off it."""
        s, z = np.broadcast_arrays(np.asarray(s, float), np.asarray(z, float))
        p = np.stack([self.half(s, z), self.y(s, z), z], -1)
        return p + self.away(s, z) * np.asarray(out, float)[..., None] if np.any(out) else p

    def away(self, s, z):
        """The level direction straight out from the side."""
        e = 0.004
        a, b = np.clip(np.asarray(s) - e, 0, 1), np.clip(np.asarray(s) + e, 0, 1)
        d = np.stack([self.half(b, z) - self.half(a, z), self.y(b, z) - self.y(a, z)], -1)
        return unit(np.stack([d[..., 1], -d[..., 0], np.zeros(d.shape[:-1])], -1))

    def s_at(self, y, z):
        s = np.linspace(0, 1, 201)
        return np.interp(y, self.y(s, np.full(201, float(z))), s)

    def line(self, q=0.0, d=0.0):
        """A line along the ship: `q` of the way from the wale up to the rail, and `d` metres more."""
        return lambda s: self.wale(s) + (self.rail(s) - self.wale(s)) * q + d

    def span(self, s):
        for span in self.spans:
            if span.a <= s <= span.b:
                return span
        return self.spans[-1]

    def deck_z(self, y, x=0):
        z = float(self.rail(0.5))
        for _ in range(3):
            s = float(self.s_at(y, z))
            z = float(self.rail(s) + self.span(s).deck(s))
        return z

    def top_z(self, y):
        z = float(self.rail(0.5))
        for _ in range(3):
            s = float(self.s_at(y, z))
            z = float(self.rail(s) + self.span(s).top(s))
        return z

    def steps(self, a=0.0, b=1.0):
        """Where the ribs stand, closer together towards the bow and stern."""
        n = (28 if self.length < 30 else 16) if self.far else (54 if self.length < 24 else 38)
        t = np.linspace(0, 1, n)
        s = t + 0.085 * np.sin(2 * np.pi * t) * -1 + 0.02 * t * (1 - t)
        s = s[(s > a + 0.006) & (s < b - 0.006)]
        return np.r_[a, s, b]

    # --- planking -----------------------------------------------------------------------------

    def shell(self, zones):
        """The planked sides. Each zone is (its upper line, material, tint, rows); they follow the sheer as planks do."""
        body, s = Shape(self.far), self.steps()
        low, v = (lambda s: np.full(np.shape(s), -self.draught)), 0.0
        rng = np.random.default_rng(8)
        for line, material, tint, rows in zones:
            rows = max(1, rows // 4) if self.far else rows
            q = np.linspace(0, 1, rows + 1)
            z = lerp(low(s)[:, None], line(s)[:, None], q)
            p = self.at(np.repeat(s[:, None], rows + 1, 1), z)
            tall = float(np.mean(line(np.array([0.3, 0.5, 0.7])) - low(np.array([0.3, 0.5, 0.7])))) * 1.12
            uv = np.stack([p[..., 1], np.broadcast_to(v + q * tall, z.shape)], -1)
            wear = (0.62 + 0.38 * np.clip((z + 0.2) / 1.5, 0, 1)) * (1 - 0.07 * rng.random(z.shape))
            body.grid(material, p, paint(tint) * wear[..., None], uv, out=(1, 0, 0))
            low, v = line, v + tall
        for span in self.spans:
            self.side(body, span, v)
        self.body.add(body.mirror())
        self.transom_face(zones)
        self.keel()

    def side(self, body, span, v):
        """The raised sides of a castle, the inside of the bulwark, the capping and the solid ends."""
        s = self.steps(span.a, span.b)
        rail, top, deck = self.rail(s), self.rail(s) + span.top(s), self.rail(s) + span.deck(s)
        if np.any(top - rail > 0.02):
            q0 = 0.0
            for q1, material, tint, rows in span.paints or [(1, "planks", self.inner, 2)]:
                q = np.linspace(q0, q1, 2 if self.far else rows + 1)
                z = lerp(rail[:, None], top[:, None], q)
                p = self.at(np.repeat(s[:, None], len(q), 1), z)
                body.grid(material, p, tint, np.stack([p[..., 1], v + z - rail[:, None]], -1), out=(1, 0, 0))
                q0 = q1
        thick = 0.24
        q = np.array([0, 1]) if self.far else np.array([0, 0.5, 1])
        z = lerp(deck[:, None], top[:, None], q)
        p = self.at(np.repeat(s[:, None], len(q), 1), z)
        p[..., 0] = np.maximum(p[..., 0] - thick, 0)
        body.grid("planks", p, span.inner or self.inner, np.stack([p[..., 1], z], -1), out=(-1, 0, 0))
        edge = self.at(s, top)
        edge[:, 0] = np.maximum(edge[:, 0] - thick / 2, 0.02)
        wide = 0.3
        body.sweep("planks", edge, [(-wide, -0.02), (wide, -0.02), (wide, 0.1), (wide - 0.1, 0.17), (-wide + 0.1, 0.17), (-wide, 0.1)] if not self.far
                   else [(-wide, 0), (wide, 0), (wide, 0.18), (-wide, 0.18)], tint=span.rail or self.cap, open_side=0 if not self.far else None)
        for end, way in ((0, -1), (-1, 1)):  # close the end where the next span is lower
            here = s[end]
            beyond = [o for o in self.spans if abs((o.b if way < 0 else o.a) - here) < 1e-6]
            low = float(self.rail(here) + (beyond[0].top(here) if beyond else span.top(here) - 0.01))
            if top[end] - low > 0.05:
                a, b = self.at(here, low), self.at(here, top[end])
                body.quad("planks", [a - V(thick, 0, 0), a, b, b - V(thick, 0, 0)], span.rail or self.cap, out=(0, way, 0))

    def transom_face(self, zones):
        """The flat of the stern below its carvings."""
        top = float(self.rail(0) + self.spans[0].top(0))
        z = np.linspace(-self.draught, top, 5 if self.far else 22)
        q = np.linspace(-1, 1, 3 if self.far else 9)
        half = self.half(np.zeros_like(z), z)
        p = np.stack([np.outer(half, q), np.repeat(self.y(0 * z, z)[:, None], len(q), 1), np.repeat(z[:, None], len(q), 1)], -1)
        tints = np.zeros((*p.shape[:2], 3))
        marks = [(float(line(0.0)), tint) for line, material, tint, _ in zones if material in ("planks", "keel")]
        for i, h in enumerate(z):
            tint = next((t for m, t in marks if h <= m + 0.01), marks[-1][1])
            tints[i] = paint(tint) * (0.62 + 0.38 * np.clip((h + 0.2) / 1.5, 0, 1))
        uv = np.stack([p[..., 0], p[..., 2]], -1)
        self.body.grid("planks", p, tints, uv, out=(0, -1, 0))

    def keel(self):
        """Stem, keel, sternpost and rudder."""
        b, d = self.body, self.draught
        z = np.linspace(-d, float(self.rail(1.0)) + 0.35, 4 if self.far else 14)
        path = np.stack([0 * z, self.y(np.ones_like(z), z) + 0.05, z], -1)
        b.sweep("planks", path, [(-0.2, -0.3), (0.2, -0.3), (0.2, 0.22), (-0.2, 0.22)], up=(0, 1, 0.01), tint="6b4a30")
        zr = float(self.rail(0)) * 0.72
        ends = self.y(np.zeros(2), np.array([zr, -d]))
        blade = [(0, ends[0] - 0.06, zr), (0, ends[0] - 0.8, zr), (0, ends[0] - 0.95, zr * 0.35), (0, ends[1] - 1.75, -d * 0.55), (0, ends[1] - 1.75, -d), (0, ends[1] - 0.06, -d)]
        b.slab("planks", blade, (0.26, 0, 0), "6b4a30")
        if not self.far:
            for k in range(4):
                h = lerp(zr * 0.8, -d * 0.5, k / 3)
                y = float(self.y(0.0, h))
                b.box("iron", (0, y - 0.45, h), (0.34, 1.3, 0.13), 0.7)

    def mould(self, line, wide=0.12, high=0.2, material="trim", tint=1.0, a=0.0, b=1.0, round_=True):
        """A strake standing proud of the side: a wale, a rubbing band or a gilded line."""
        if self.far and high < 0.3 and material == "trim":
            wide, high = wide * 1.1, high * 1.2
        s = self.steps(a, b)
        if self.far:
            s = s[::2] if len(s) % 2 else np.r_[s[:-1:2], s[-1]]
        body = Shape(self.far)
        h = high / 2
        profile = [(-0.12, -h), (wide * 0.7, -h), (wide, -h * 0.45), (wide, h * 0.45), (wide * 0.7, h), (-0.12, h)] if round_ and not self.far else [(-0.12, -h), (wide, -h), (wide, h), (-0.12, h)]
        body.sweep(material, self.at(s, line(s)), profile, tint=tint, open_side=len(profile) - 1)
        self.body.add(body.mirror())

    def riders(self, where, low, high, tint=CREAM, wide=0.2, thick=0.13):
        """Upright timbers standing on the side, from one line to another."""
        body = Shape(self.far)
        for s in where:
            z = np.linspace(float(low(s)), float(high(s)), 2 if self.far else 6)
            path = self.at(np.full_like(z, s), z)
            out = self.away(s, float(z.mean()))
            along = np.cross((0, 0, 1), out)
            corners = [path + along * a + out * o for a, o in ((-wide / 2, -0.05), (-wide / 2, thick), (wide / 2, thick), (wide / 2, -0.05))]
            for p, q, way in ((0, 1, -along), (1, 2, out), (2, 3, along)):
                body.grid("planks", np.stack([corners[p], corners[q]], 1), tint, out=way)
        self.body.add(body.mirror())

    def chevrons(self, low, high, a, b, count, tint=CREAM, lean=0.7, share=0.46):
        """Slanting stripes painted along the side."""
        body = Shape(self.far)
        q = np.linspace(0, 1, 2 if self.far else 4)
        for i in range(count):
            s0 = lerp(a, b, i / count)
            step = (b - a) / count
            left, right = s0 + q * step * lean, s0 + step * share + q * step * lean
            edge = [self.at(x, lerp(low(x), high(x), q), 0.025) for x in (np.minimum(left, b), np.minimum(right, b))]
            body.grid("planks", np.stack(edge, 1), tint, out=(1, 0, 0))
        self.body.add(body.mirror())

    # --- decks --------------------------------------------------------------------------------

    def decks(self):
        b = self.body
        for span in self.spans:
            s = self.steps(span.a, span.b)
            z = self.rail(s) + span.deck(s)
            q = np.array([-1, 0, 1]) if self.far else np.array([-1, -0.93, -0.6, -0.3, 0, 0.3, 0.6, 0.93, 1])
            half = np.maximum(self.half(s, z) - 0.22, 0.02)
            p = np.stack([half[:, None] * q, np.repeat(self.y(s, z)[:, None], len(q), 1), z[:, None] + 0.09 * (1 - q * q)], -1)
            b.grid("deck", p, self.deck_tint, np.stack([p[..., 1], p[..., 0]], -1), out=(0, 0, 1))
        for low, high in zip(self.spans, self.spans[1:]):
            s = low.b
            a, c = float(low.deck(s)), float(high.deck(s))
            if abs(a - c) > 0.25:
                style = (low if a > c else high).front or {}
                self.bulkhead(s, min(a, c), max(a, c), 1 if a > c else -1, **style)

    def bulkhead(self, s, low, high, facing, ground=BLACK, columns=GILT, bays=None, doors=True, rails=True, stairs=1, windows=True):
        """The front of a cabin where the deck steps up: doors and windows between gilded columns, a rail above, stairs beside."""
        b, r = self.body, float(self.rail(s))
        z0, z1 = r + low, r + high
        y0, y1 = float(self.y(s, z0)), float(self.y(s, z1))
        y, tall = (max(y0, y1) if facing > 0 else min(y0, y1)), z1 - z0
        w0, w1 = float(self.half(s, z0)) - 0.24, float(self.half(s, z1)) - 0.24
        n = 1 if self.far else 6
        x = np.linspace(-1, 1, n + 1)
        b.grid("planks", np.stack([np.stack([x * w0, 0 * x + y, 0 * x + z0 - 0.05], -1), np.stack([x * w1, 0 * x + y, 0 * x + z1 + 0.06], -1)], 1), ground, out=(0, facing, 0))
        b.box("trim", (0, y + facing * 0.1, z1 + 0.02), (2 * w1 + 0.1, 0.34, 0.26), columns)
        # The lower deck stops short where the hull leans, so carry it on to the bulkhead.
        b.quad("deck", [(-w0, y0 - facing * 0.2, z0), (w0, y0 - facing * 0.2, z0), (w0, y + facing * 0.3, z0), (-w0, y + facing * 0.3, z0)], self.deck_tint, out=(0, 0, 1))
        if self.far:
            if windows and tall > 1.3:
                b.box("glass", (0, y + facing * 0.04, z0 + tall * 0.6), (w0 * 1.3, 0.1, tall * 0.3))
            return
        w = min(w0, w1)
        bays = bays or max(3, int(round(2 * w / 1.15)) | 1)
        if tall > 1.2:
            for i in range(bays + 1):
                px = lerp(-w + 0.08, w - 0.08, i / bays)
                b.box("trim", (px, y + facing * 0.08, (z0 + z1) / 2), (0.15, 0.2, tall), columns, skip="-z+z")
                b.box("trim", (px, y + facing * 0.12, z0 + 0.12), (0.24, 0.26, 0.24), columns, skip="-z")
            wide = 2 * w / bays
            for i in range(bays):
                px = lerp(-w, w, (i + 0.5) / bays)
                door = doors and (i == bays // 2 if bays < 7 else i in (bays // 2 - 1, bays // 2 + 1))
                if door:
                    high_ = min(1.95, tall * 0.86)
                    b.box("planks", (px, y + facing * 0.05, z0 + high_ / 2), (wide * 0.66, 0.1, high_), "7a4a2a")
                    b.box("trim", (px, y + facing * 0.09, z0 + high_ + 0.06), (wide * 0.8, 0.18, 0.13), columns)
                    b.box("glass", (px, y + facing * 0.08, z0 + high_ * 0.7), (wide * 0.36, 0.1, high_ * 0.28))
                elif windows:
                    self.window((px, y, z0 + tall * 0.58), wide * 0.62, tall * 0.42, (0, facing, 0), columns)
        if rails:
            self.balusters([(-w1 + 0.1, y - facing * 0.05, z1 + 0.05), (w1 - 0.1, y - facing * 0.05, z1 + 0.05)], 0.95, columns)
        for side in ((1, -1) if stairs == 2 or w > 2.4 else (1,)) if stairs else ():
            self.ladder((side * (w - 0.62), y, z0), tall, facing)

    def window(self, at, wide, high, out, tint=GILT, bars=(1, 2)):
        """A framed window with little panes."""
        b, at, out = self.body, V(*at), unit(out)
        turn = np.array([np.cross((0, 0, 1), out), out, (0, 0, 1)]).T if abs(out[2]) < 0.5 else np.eye(3)
        place = lambda x, y, z: at + turn @ V(x, y, z)
        b.quad("glass", [place(-wide / 2, 0.05, -high / 2), place(wide / 2, 0.05, -high / 2), place(wide / 2, 0.05, high / 2), place(-wide / 2, 0.05, high / 2)], 0.75, out=out)
        if self.far:
            return
        t = 0.11
        for x in (-1, 1):
            b.box("trim", place(x * wide / 2, 0.06, 0), (t, 0.13, high + t), tint, basis=turn, skip="-y")
        for z in (-1, 1):
            b.box("trim", place(0, 0.06, z * high / 2), (wide - t, 0.13, t), tint, basis=turn, skip="-y-x+x")
        for i in range(bars[0]):
            b.box("trim", place(lerp(-wide / 2, wide / 2, (i + 1) / (bars[0] + 1)), 0.06, 0), (0.05, 0.05, high - t), tint, basis=turn, skip="-y-z+z")
        for i in range(bars[1]):
            b.box("trim", place(0, 0.06, lerp(-high / 2, high / 2, (i + 1) / (bars[1] + 1))), (wide - t, 0.05, 0.05), tint, basis=turn, skip="-y-x+x")

    def balusters(self, path, high=0.9, tint=GILT, step=0.62, shape=None, material="trim", rail=0.16):
        """An open rail on turned posts."""
        b, path = shape or self.body, np.asarray(path, float)
        long = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
        n = max(2, int(round(long[-1] / (step * (2.5 if self.far else 1)))) + 1)
        if not self.far:
            post = Shape()
            post.lathe(material, (0, 0, 0), [(0.05, 0), (0.05, 0.1), (0.095, 0.3), (0.045, 0.62), (0.05, 1)], 4, tint)
            spots = np.stack([np.interp(np.linspace(0, long[-1], n), long, path[:, k]) for k in range(3)], 1)
            b.add(post, spots, scale=(1, 1, high))
        b.sweep(material, path + V(0, 0, high), [(-rail / 2 - 0.02, -0.05), (rail / 2 + 0.02, -0.05), (rail / 2 + 0.02, 0.08), (-rail / 2 - 0.02, 0.08)], tint=tint)

    def ladder(self, foot, tall, facing, wide=0.95):
        """Steps from one deck to the next, coming down towards `facing`."""
        b, foot = self.body, V(*foot)
        run = tall * 0.72
        n = max(2, int(round(tall / 0.32)))
        for i in range(n):
            q = (i + 0.5) / n
            b.box("deck", foot + V(0, facing * (0.15 + run * (1 - q)), tall * q), (wide, 0.3, 0.07), 0.85)
        slope = math.degrees(math.atan2(tall, run)) * -facing
        for side in (-1, 1):
            b.box("planks", foot + V(side * wide / 2, facing * (0.15 + run / 2), tall / 2 - 0.02), (0.08, math.hypot(run, tall) + 0.1, 0.24), "8a5a38", tilt=slope)
            b.box("trim", foot + V(side * wide / 2, facing * (0.15 + run / 2), tall / 2 + 0.82), (0.07, math.hypot(run, tall), 0.08), TAN, tilt=slope)
            for q in (0.05, 0.95):
                b.box("trim", foot + V(side * wide / 2, facing * (0.15 + run * (1 - q)), tall * q + 0.42), (0.07, 0.07, 0.84), TAN, skip="-z+z")

    # --- guns ---------------------------------------------------------------------------------

    def ports(self, where, height, size=1.0, lid=WINE, frame_=None, aboard=False, runs=0.95):
        """A row of guns down each side. `height` is a line; guns that stand on an open deck show their carriages."""
        side, guns = Shape(self.far), Shape(self.far)
        for s in where:
            z = float(self.rail(s) + self.span(s).deck(s)) + 0.78 * size if aboard else float(height(s))
            p, out = self.at(s, z), self.away(s, z)
            along = np.cross((0, 0, 1), out)
            lean = unit(self.at(s, z + 0.4) - self.at(s, z - 0.4))
            half = 0.46 * size
            spot = lambda a, h, o: p + along * a * half + lean * h * half + out * o
            side.quad("iron", [spot(-1, -1, 0.05), spot(1, -1, 0.05), spot(1, 1, 0.05), spot(-1, 1, 0.05)], 0.05, out=out)
            basis = np.array([out, along, (0, 0, 1)]).T
            if self.far:
                guns.tube("iron", [p - out * 0.1, p + out * runs * size], 0.2 * size, 3, 0.35, caps=False)
                continue
            if frame_ is not None:
                for a in (-1, 1):
                    side.box("trim", spot(a * 1.1, 0, 0.04), (0.14, 0.13 * size, 2.35 * half), frame_, basis=basis, skip="-x")
                side.box("trim", spot(0, -1.1, 0.04), (0.14, 2 * half, 0.13 * size), frame_, basis=basis, skip="-x-y+y")
            swing = basis @ turned("Y", 62)
            hinge = spot(0, 1.12, 0.08)
            guns.box("planks", hinge + swing @ V(0, 0, half * 0.98), (0.09, 2.1 * half, 2 * half), lid, basis=swing)
            guns.box("iron", hinge + swing @ V(-0.055, 0, half * 0.98), (0.03, 1.6 * half, 0.1), 0.8, basis=swing)
            gun = Shape()
            self.cannon(gun, aboard)
            guns.add(gun, p + out * (runs - 0.95) * size, basis=basis, scale=size)
        self.count += 2 * len(where)
        self.body.add(side.mirror())
        self.guns.add(guns.mirror())

    @staticmethod
    def cannon(shape, whole):
        """A carved gun pointing along +X, its muzzle a metre out from the ship's side."""
        out = np.array([(0, 0, 1), (0, 1, 0), (1, 0, 0)], float).T
        out[:, 1] *= -1
        muzzle = [(0.135, 0.5), (0.13, 0.72), (0.185, 0.82), None, (0.19, 0.9), (0.15, 0.95), None, (0.085, 0.93), (0.02, 0.8)]
        shape.lathe("iron", (0, 0, 0), ([(0.03, -1.62), (0.09, -1.56), (0.05, -1.48), None, (0.2, -1.42), (0.215, -1.3), None, (0.2, -1.28), (0.17, -0.5), (0.185, -0.46), (0.165, -0.4)] if whole else [(0.17, -0.1)]) + muzzle, 8, 0.42, out)
        if not whole:
            return
        for side in (-1, 1):
            shape.box("planks", (-0.75, side * 0.24, -0.27), (1.25, 0.12, 0.3), "8f3b22")
            shape.box("planks", (-0.4, side * 0.24, -0.06), (0.5, 0.12, 0.16), "8f3b22", skip="-z")
            for x in (-0.3, -1.2):
                shape.lathe("planks", (x, side * 0.38, -0.55), [(0.02, -0.06), (0.19, -0.06), None, (0.19, 0.06), None, (0.02, 0.06)], 7, "5b3a22", turned("X", 90))
        shape.box("planks", (-0.75, 0, -0.38), (1.1, 0.36, 0.1), "7a3520")

    # --- the head -----------------------------------------------------------------------------

    def knee(self, reach, rise, tint="8a3a22", rails=3, gild=GILT, deep=0.55, figure="lion", trail=True):
        """The carved head under the bowsprit: a curved knee, a figure at its tip, sweeping rails and a grating to stand on."""
        b, d = self.body, self.draught
        z1 = float(self.rail(1.0))
        y1 = self.y1
        tip = V(0, y1 + reach - 0.55, z1 + rise)
        n = 5 if self.far else 9
        t = np.linspace(0, 1, n)
        lower = np.stack([0 * t, lerp(float(self.y(1.0, -d * 0.1)) - 0.1, tip[1] - 0.1, t),
                          lerp(-d * 0.1, tip[2] - 0.45, t ** 1.7)], -1)
        upper = np.stack([0 * t, lerp(y1 - 0.2, tip[1], t), z1 - 0.15 + (tip[2] - z1 + 0.15) * t ** 1.5 - 0.35 * np.sin(t * np.pi) * deep], -1)
        b.slab("planks", np.r_[lower, upper[::-1]], (0.34, 0, 0), tint)
        if self.far:
            b.ball("trim", tip + V(0, 0.15, 0.25), (0.4, 0.55, 0.6), 5, gild)
        else:
            if trail:
                for side in (-1, 1):
                    q = np.linspace(0.12, 0.97, 7)
                    mid = np.stack([0 * q + side * 0.19, np.interp(q, t, upper[:, 1]), np.interp(q, t, upper[:, 2]) - 0.14], -1)
                    b.grid("carving", np.stack([mid - V(0, 0, 0.6) * (1 - q[:, None] * 0.55), mid], 1), 1.0, out=(side, 0, 0))
            self.figurehead(tip, gild, figure)
        head = Shape(self.far)
        for i in range(1 if self.far else rails):
            q = i / max(1, rails - 1)
            s, h = 0.955 - 0.03 * (1 - q), z1 + lerp(-0.05, -1.15, q)
            a = self.at(s, h, 0.03)
            end = tip + V(0.16, -0.35 - 0.3 * q, -0.1 - 0.42 * q)
            u = np.linspace(0, 1, 3 if self.far else 9)[:, None]
            path = lerp(a, end, u)
            path[:, 0] = lerp(a[0], end[0], u[:, 0] ** 0.75) + 0.10 * np.sin(u[:, 0] * np.pi)
            path[:, 2] -= np.sin(u[:, 0] * np.pi) * (0.32 + 0.12 * reach / 3) * (1 - 0.35 * q)
            head.sweep("trim", path, [(-0.06, -0.09), (0.07, -0.09), (0.09, 0), (0.07, 0.09), (-0.06, 0.09)] if not self.far else [(-0.08, -0.12), (0.08, -0.12), (0.08, 0.12), (-0.08, 0.12)], tint=gild)
            if i == 0:
                first = path
            last = path
        if not self.far and rails > 1:
            for k in (2, 3, 4, 5, 6):
                head.tube("trim", [first[k] - V(0.02, 0, 0), (first[k] + last[k]) / 2 + V(0.05, 0, 0), last[k]], 0.065, 4, gild, caps=False)
            ledge = np.array([(0.02, first[k][1], first[k][2] - 0.12) for k in range(1, 7)])
            wide = np.array([first[k] - V(0.08, 0, 0.12) for k in range(1, 7)])
            head.grid("deck", np.stack([ledge, wide], 1), 0.62, out=(0, 0, 1))
        self.body.add(head.mirror())
        return tip

    def figurehead(self, tip, tint, kind):
        """A gilded beast or lady leaning out under the bowsprit."""
        b = self.body
        lean = lambda y, z: tip + V(0, y, z)
        if kind == "scroll":
            a = np.linspace(0, 1, 16)
            r, turn = 0.5 * (1 - a * 0.8), a * 9
            path = np.stack([0 * a, tip[1] - 0.15 + np.sin(turn) * r, tip[2] + 0.3 - np.cos(turn) * r], -1)
            b.tube("trim", path, 0.16 * (1 - a * 0.4), 6, tint)
            return
        b.tube("trim", [lean(-1.0, -0.65), lean(-0.55, -0.3), lean(-0.1, 0.12), lean(0.08, 0.55)], [0.2, 0.33, 0.36, 0.22], 8, tint)
        b.ball("trim", lean(0.2, 0.78), (0.24, 0.28, 0.27), 8, tint)
        if kind == "lion":
            b.ball("trim", lean(0.02, 0.72), (0.38, 0.24, 0.42), 9, "d99a45")
            b.box("trim", lean(0.45, 0.72), (0.2, 0.2, 0.16), tint)
        for side in (-1, 1):
            if kind == "lion":
                b.tube("trim", [lean(-0.1, 0.25) + V(side * 0.26, 0, 0), lean(0.25, 0.1) + V(side * 0.3, 0, 0), lean(0.42, 0.28) + V(side * 0.24, 0, 0)], [0.13, 0.1, 0.09], 5, tint)
            else:  # wings swept back along the knee
                b.slab("trim", [lean(-0.05, 0.42) + V(side * 0.3, 0, 0), lean(-0.7, 0.62) + V(side * 0.55, 0, 0), lean(-1.55, 0.3) + V(side * 0.6, 0, 0), lean(-1.0, 0.0) + V(side * 0.5, 0, 0), lean(-0.35, -0.12) + V(side * 0.34, 0, 0)], (side * 0.09, 0, 0), CREAM)

    def prow(self, reach, rise, thick=0.42, tint="a86a3a"):
        """The long, sharp beak of the Mediterranean boats."""
        z = float(self.rail(1.0))
        t = np.linspace(0, 1, 3 if self.far else 8)
        tall, wide = lerp(1.0, 0.16, t ** 0.7), lerp(thick, 0.12, t)
        mid = np.stack([0 * t, self.y1 - 0.5 + (reach + 0.5) * t, z - 0.35 + (rise + 0.35) * t ** 1.4], -1)
        right, up = V(1, 0, 0), V(0, 0, 1)
        ring = [mid + right * wide[:, None] * a / 2 + up * tall[:, None] * h for a, h in ((-1, -0.55), (1, -0.55), (1.25, 0.45), (-1.25, 0.45))]
        for i in range(4):
            self.body.grid("planks", np.stack([ring[i], ring[(i + 1) % 4]], 1), tint, out=[(0, 0, -1), (1, 0, 0), (0, 0, 1), (-1, 0, 0)][i])
        self.body.fan("planks", [r[-1] for r in ring], tint, (0, 1, 0))
        return mid[-1]

    def beak(self, reach, rise, tint="b58a5e", chevron=True):
        """The long low beakhead of a galleon: a pointed platform with painted sides, a net floor and a rail."""
        b = self.body
        z, s0 = float(self.rail(1.0)), 0.93
        root = self.at(s0, z - 0.7)
        t = np.linspace(0, 1, 3 if self.far else 9)
        tip = V(0.16, self.y1 + reach - 0.12, z + rise)
        low = lerp(root, tip - V(0, 0, 0.35), t[:, None])
        low[:, 0] = lerp(root[0] * 0.92, 0.16, t ** 0.86)
        high = low + V(0, 0, 1) * lerp(1.0, 0.5, t)[:, None]
        side = Shape(self.far)
        side.grid("band", np.stack([low, high], 1), 1.0, out=(1, 0, 0))
        side.grid("planks", np.stack([high - V(0.13, 0, 0), low - V(0.13, 0, 0)], 1), tint, out=(-1, 0, 0))
        if chevron:
            for i in range(0, len(t) - 1, 1):
                a, c = i / (len(t) - 1), (i + 0.5) / (len(t) - 1)
                pick = lambda line, q: np.array([np.interp(q, t, line[:, k]) for k in range(3)]) + V(0.03, 0, 0)
                side.quad("planks", [pick(low, a), pick(low, c), pick(high, min(1, c + 0.05)), pick(high, a + 0.05)], CREAM, out=(1, 0, 0))
        side.sweep("trim", high, [(-0.2, -0.04), (0.1, -0.04), (0.1, 0.12), (-0.2, 0.12)], tint=TAN)
        side.sweep("trim", low, [(-0.15, -0.12), (0.12, -0.12), (0.12, 0.08), (-0.15, 0.08)], tint=GILT)
        self.body.add(side.mirror())
        floor = np.stack([low * V(-1, 1, 1), low * V(0, 1, 1), low], 1) + V(0, 0, 0.12)
        b.grid("deck", floor, 0.45, out=(0, 0, 1))
        if not self.far:
            for i in range(1, 24):  # the net
                q = i / 24
                p = [np.interp(q, t, low[:, k]) for k in range(3)]
                b.box("deck", (0, p[1], p[2] + 0.17), (2 * p[0], 0.09, 0.08), 0.9, skip="-z-x+x")
            for x in np.linspace(-0.8, 0.8, 7):
                q = np.clip(1 - abs(x) ** 1.1, 0.08, 1)
                end = [np.interp(q, t, low[:, k]) for k in range(3)]
                b.box("deck", (x * root[0] * 0.9, (root[1] + end[1]) / 2, (low[0][2] + end[2]) / 2 + 0.17), (0.09, end[1] - root[1], 0.08), 0.9, skip="-z-y+y", tilt=math.degrees(math.atan2(end[2] - root[2], end[1] - root[1])))
            rails = Shape()
            self.balusters(high + V(-0.05, 0, 0.1), 0.62, CREAM, 0.8, shape=rails)
            self.body.add(rails.mirror())
        # The knee that carries it.
        d = self.draught
        outline = [(0, float(self.y(1.0, -d * 0.15)) - 0.2, -d * 0.15), (0, float(self.y(1.0, 1.0)) + 0.7, 0.9), (0, self.y1 + reach * 0.45, z - 0.75 + rise * 0.3),
                   (0, tip[1], tip[2] - 0.5), (0, tip[1], tip[2] - 0.28), (0, self.y1, z - 0.5), (0, self.y1 - 0.4, 0.8)]
        b.slab("planks", outline, (0.34, 0, 0), tint)
        if not self.far:
            self.figurehead(tip * V(0, 1, 1) + V(0, -0.45, -0.1), GILT, "lion")
        return tip * V(0, 1, 1)

    # --- the stern ----------------------------------------------------------------------------

    def back(self, x, z, out=0.0):
        """A place on the flat of the stern."""
        x, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(z, float))
        return np.stack([x, self.y(np.zeros(x.shape), z) - out, z], -1)

    def ribbon(self, inner, outer, out, thick, material="carving", tint=1.0, back=BLACK):
        """A carved band between two lines of (x, z) on the stern, with its pattern running along it."""
        a, b = np.asarray(inner, float), np.asarray(outer, float)
        pa, pb = self.back(a[:, 0], a[:, 1], out), self.back(b[:, 0], b[:, 1], out)
        mid = (pa + pb) / 2
        u = np.r_[0, np.cumsum(np.linalg.norm(np.diff(mid, axis=0), axis=1))]
        wide = float(np.linalg.norm(pb - pa, axis=1).mean())
        scale = max(1, round(wide / 1.6)) * 1.6 / wide  # fit whole rows of scrolls across it
        uv = np.stack([np.stack([u * scale, 0 * u], 1), np.stack([u * scale, 0 * u + wide * scale], 1)], 1)
        self.body.grid(material, np.stack([pa, pb], 1), tint, uv, out=(0, -1, 0))
        deep = V(0, thick, 0)
        self.body.grid("planks", np.stack([pa + deep, pb + deep], 1), back, out=(0, 1, 0))
        for edge, way in ((pb, 1), (pa, -1)):
            rim = np.stack([edge, edge + deep], 1)
            toward = (pb - pa)[0] * way
            self.body.grid("trim", rim if np.dot(np.cross(rim[1, 0] - rim[0, 0], rim[0, 1] - rim[0, 0]), toward) > 0 else rim[:, ::-1], GILT)

    def bead(self, points, out, size=0.16, tint=GILT, material="trim"):
        """A gilded moulding along a line of (x, z) on the stern."""
        points = np.asarray(points, float)
        path = self.back(points[:, 0], points[:, 1], out)
        self.body.tube(material, path, size, 4 if self.far else 6, tint)

    def stern_windows(self, z, high, wide, count, out=0.05, bulge=0.0, tint=GILT, columns=True):
        """A row of windows across the stern between gilded columns, with a ledge above and below."""
        b = self.body
        x = np.linspace(-wide / 2, wide / 2, count + 1)
        push = lambda x: out + bulge * (1 - (2 * x / wide) ** 2)
        if self.far:
            b.quad("glass", self.back(V(-wide / 2, wide / 2, wide / 2, -wide / 2), V(z, z, z + high, z + high), out + bulge * 0.5 + 0.05), 0.8, out=(0, -1, 0))
            for h in (z - 0.1, z + high + 0.1):
                b.box("trim", self.back(0, h, out + 0.1), (wide + 0.2, 0.3, 0.22), tint)
            return
        if bulge:
            line = np.linspace(-wide / 2, wide / 2, 2 * count + 1)
            for h, d in ((z - 0.12, 0.12), (z + high + 0.12, 0.12)):
                for lo, hi, way in ((h - 0.1, h + 0.1, (0, -1, 0)),):
                    b.grid("trim", np.stack([self.back(line, lo + 0 * line, push(line) + d), self.back(line, hi + 0 * line, push(line) + d)], 1), tint, out=way)
                for h2, way in ((h - 0.1, (0, 0, -1)), (h + 0.1, (0, 0, 1))):
                    b.grid("trim", np.stack([self.back(line, h2 + 0 * line, push(line) + d), self.back(line, h2 + 0 * line, -0.1)], 1), tint, out=way)
            b.grid("planks", np.stack([self.back(line, z + 0 * line, push(line) - 0.02), self.back(line, z + high + 0 * line, push(line) - 0.02)], 1), BLACK, out=(0, -1, 0))
        else:
            for h in (z - 0.1, z + high + 0.1):
                b.box("trim", self.back(0, h, out + 0.06), (wide + 0.3, 0.26, 0.2), tint)
        for i in range(count):
            mid = (x[i] + x[i + 1]) / 2
            a, c = self.back(x[i], z, push(x[i])), self.back(x[i + 1], z, push(x[i + 1]))
            way = unit(np.cross(c - a, (0, 0, 1)) * V(1, 1, 0))
            way = way if way[1] < 0 else -way
            self.window(self.back(mid, z + high / 2, push(mid) - 0.03), (x[1] - x[0]) * 0.74, high * 0.84, way, tint)
        if columns:
            for px in x:
                b.lathe("trim", self.back(px, z - 0.02, push(px) + 0.06), [(0.13, 0), (0.13, 0.1), None, (0.07, 0.14), (0.1, high * 0.35), (0.065, high - 0.14), None, (0.13, high - 0.1), (0.13, high + 0.02)], 6, tint)

    def corbels(self, z, wide, count, out=0.05, high=0.7, tint=GILT):
        """Carved brackets in a row, holding up whatever is above them."""
        if self.far:
            return
        for px in np.linspace(-wide / 2, wide / 2, count):
            p = self.back(px, z, 0)
            self.body.slab("trim", [p + V(0, 0.1, 0), p + V(0, -out - 0.3, 0), p + V(0, -out - 0.22, -high * 0.3), p + V(0, -out - 0.02, -high * 0.55), p + V(0, -0.04, -high), p + V(0, 0.1, -high)], (0.2, 0, 0), tint)

    def balcony(self, z, wide, deep, along=0.0, tint=GILT, floor=0.8, high=0.85):
        """A walk outside the stern, with a railing. `along` carries it forward round the quarters, as a share of the ship."""
        b = self.body
        y = float(self.y(0.0, z))
        s1 = along
        q = np.linspace(0, 1, 2 if self.far else 7)
        edge = [(-wide / 2, y - deep * 0.72), (-wide / 2 * 0.72, y - deep * 0.95), (0, y - deep), (wide / 2 * 0.72, y - deep * 0.95), (wide / 2, y - deep * 0.72)]
        if along:
            s = lerp(s1, 0.0, q)
            p = self.at(s, 0 * s + z)
            reach = wide / 2 - self.half(0.0, z)
            grow = lerp(0.12, 1, np.clip(q * 2.2, 0, 1)) * reach
            star = np.stack([p[:, 0] + grow, p[:, 1]], 1)
            inner = np.stack([p[:, 0] - 0.2, p[:, 1]], 1)
        else:
            star, inner = np.array([(wide / 2, y + 0.1)]), np.array([(self.half(0.0, z) - 0.2, y + 0.1)])
        line = [*star.tolist(), *reversed(edge[1:]), edge[0], *(star[::-1] * [-1, 1]).tolist()]
        outline = np.array([(px, py, z) for px, py in line])
        b.slab("planks", np.r_[outline, [(-inner[k][0], inner[k][1], z) for k in range(len(inner))], [(inner[-1 - k][0], inner[-1 - k][1], z) for k in range(len(inner))]] if along
               else outline, (0, 0, 0.16), floor, edge=("trim", tint))
        self.balusters(outline + V(0, 0, 0.08), high, tint, 0.5)
        if not self.far:
            lower = outline - V(0, 0, 0.1)
            tuck = lower * V(0.86, 1, 1) + V(0, 0.45, -0.62)
            b.grid("carving", np.stack([tuck, lower], 1), 1.0, out=(0, -1, 0))
        return outline

    def quarter(self, a, b_, z0, z1, deep=0.9, rows=1, tint=GILT, dome=1.1, foot=1.1, ground=BLACK):
        """A windowed turret on each quarter, with a domed roof and a scroll underneath."""
        side = Shape(self.far)
        n = 4 if self.far else 6
        ang = np.linspace(0, np.pi, n + 1)

        def ring(z, k):
            zc = np.clip(z, z0 - 0.4, z1 + 0.3)
            p, q = self.at(a, zc), self.at(b_, zc)
            mid, reach = (p + q) / 2, np.linalg.norm(q - p) / 2
            along, out = unit(q - p), self.away((a + b_) / 2, zc)
            r = np.array([mid - along * np.cos(t) * reach * max(k, 0.05) + out * (np.sin(t) ** 0.7 * deep * k - 0.05) for t in ang])
            r[:, 2] = z
            return r
        low = [(z0 - foot, 0.05), (z0 - foot * 0.75, 0.42), (z0 - foot * 0.35, 0.8), (z0 - 0.08, 1.0)]
        high = [(z1 + 0.1, 1.06), (z1 + dome * 0.35, 0.86), (z1 + dome * 0.7, 0.5), (z1 + dome, 0.12)]
        if self.far:
            low, high = [low[0], low[-1]], [high[0], high[-1]]
        out = self.away((a + b_) / 2, z0)
        side.grid("carving", np.array([ring(*r) for r in low]), 1.0, out=out)
        side.grid("carving", np.array([ring(*r) for r in high]), 1.0, out=out)
        side.grid("planks", np.array([ring(z0, 0.96), ring(z1, 0.96)]), ground, out=out, smooth=False)
        for z in [z0, z1] if rows == 1 or self.far else [z0, (z0 + z1) / 2, z1]:
            r = ring(z, 1.0)
            side.sweep("trim", r[::-1], [(-0.05, -0.1), (0.12, -0.1), (0.12, 0.1), (-0.05, 0.1)], tint=tint)
        if self.far:
            r0, r1 = ring(z0 + (z1 - z0) * 0.25, 1.0), ring(z0 + (z1 - z0) * 0.8, 1.0)
            side.grid("glass", np.array([r0, r1]), 0.75, out=out)
        else:
            keep, self.body = self.body, side
            for row in range(rows):
                h0, h1 = lerp(z0, z1, row / rows), lerp(z0, z1, (row + 1) / rows)
                r = ring((h0 + h1) / 2, 0.97)
                for p, q in zip(r, r[1:]):
                    wide = np.linalg.norm(q - p)
                    way = np.cross(q - p, (0, 0, 1))
                    way = way if way @ out > 0 or way[1] < 0 else -way
                    if wide > 0.35:
                        self.window((p + q) / 2, wide * 0.78, (h1 - h0) * 0.72, way, tint, bars=(1, 2))
                for p, q in zip(ring(h0, 1.0), ring(h1, 1.0)):
                    side.tube("trim", [p, q], 0.07, 4, tint, caps=False)
            self.body = keep
            top = ring(z1 + dome, 0.05)[n // 2]
            side.lathe("trim", top - V(0, 0, 0.1), [(0.12, 0), (0.05, 0.12), (0.13, 0.28), (0.02, 0.45)], 6, tint)
        self.body.add(side.mirror())

    def lantern(self, at, size=1.0, foot=None, tint=GILT):
        """A great stern lantern, on an iron arm if `foot` says where that springs from."""
        b, at = self.body, V(*at)
        if foot is not None:
            foot = V(*foot)
            knee = V(*(foot * 0.35 + at * 0.65)[:2], foot[2] * 0.75 + at[2] * 0.25 - 0.1)
            b.tube("iron", [foot, knee, at], 0.07 * size, 3 if self.far else 5, 0.6)
        k = size
        sides = 4 if self.far else 6
        b.lathe("trim", at, [(0.03 * k, 0), (0.3 * k, 0.12 * k), None, (0.34 * k, 0.2 * k)], sides, tint)
        b.lathe("glass", at, [(0.27 * k, 0.18 * k), (0.4 * k, 0.95 * k)], sides, 1.0)
        b.lathe("trim", at, [(0.5 * k, 0.92 * k), (0.46 * k, 1.04 * k), None, (0.26 * k, 1.2 * k), (0.2 * k, 1.36 * k), (0.02 * k, 1.5 * k)], sides, tint)
        if not self.far:
            for t in (np.arange(6) + 0.5) * np.pi / 3:
                d = V(math.cos(t), math.sin(t), 0)
                b.tube("trim", [at + d * 0.29 * k + V(0, 0, 0.18 * k), at + d * 0.42 * k + V(0, 0, 0.96 * k)], 0.035 * k, 3, tint, caps=False)
            b.ball("trim", at + V(0, 0, 1.58 * k), 0.09 * k, 6, tint)

    def crest(self, x, z, size=1.0, out=0.3, tint=GILT):
        """A shield under a crown, with leaves on either side."""
        if self.far:
            self.body.ball("trim", self.back(x, z, out), (size * 0.7, 0.2, size * 0.6), 5, tint)
            return
        k, p = size, self.back(x, z, out)
        shield = [(-0.36, 0.4), (0.36, 0.4), (0.38, 0.0), (0.2, -0.36), (0, -0.52), (-0.2, -0.36), (-0.38, 0.0)]
        self.body.slab("trim", [p + V(a * k, 0, h * k) for a, h in shield], (0, 0.16, 0), tint)
        self.body.slab("band", [p + V(a * k * 0.68, -0.09, h * k * 0.68) for a, h in shield], (0, 0.05, 0), 1.0)
        for a in (-0.3, -0.1, 0.1, 0.3):
            self.body.tube("trim", [p + V(a * k * 0.8, 0, 0.46 * k), p + V(a * k * 1.25, 0, 0.82 * k)], [0.09 * k, 0.03 * k], 5, tint)
        for side in (-1, 1):
            for i in range(4):
                t = i / 3
                self.body.tube("trim", [p + V(side * 0.36 * k, 0, (0.2 - 0.6 * t) * k), p + V(side * (0.72 - 0.1 * t) * k, 0, (0.42 - 0.75 * t) * k), p + V(side * (1.05 - 0.3 * t) * k, 0, (0.28 - 0.85 * t) * k)], [0.09 * k, 0.1 * k, 0.02 * k], 5, tint)

    # --- where the rigging is made fast --------------------------------------------------------

    def channel(self, y0, y1, count, line=None, wide=0.62, tint=TAN):
        """A shelf on each side that spreads the shrouds. Gives the starboard deadeyes, from forward to aft."""
        z = (float(line(self.s_at((y0 + y1) / 2, self.rail(0.5)))) if line else self.top_z((y0 + y1) / 2) - 0.35)
        z = min(z, min(self.top_z(y) for y in np.linspace(y0, y1, 4)) - 0.12)
        ys = np.linspace(y0, y1, count)
        feet = np.array([self.at(self.s_at(y, z), z, wide - 0.12) for y in ys])
        if self.far:
            return feet
        side = Shape()
        s = self.s_at(np.linspace(y0 + 0.45, y1 - 0.45, 5), z)
        path = self.at(s, 0 * s + z)
        out = self.away(s, 0 * s + z)
        for h, way in ((0.07, (0, 0, 1)), (-0.07, (0, 0, -1))):
            side.grid("planks", np.stack([path + V(0, 0, h) - out * 0.1, path + V(0, 0, h) + out * wide], 1), tint, out=way)
        side.grid("trim", np.stack([path + V(0, 0, 0.09) + out * wide, path - V(0, 0, 0.09) + out * wide], 1), GILT, out=(1, 0, 0))
        eye = Shape()
        eye.lathe("planks", (0, 0, 0), [(0.02, -0.07), (0.13, -0.07), (0.15, 0), (0.13, 0.07), (0.02, 0.07)], 7, "3a2a20", turned("Y", 90))
        side.add(eye, feet + V(0, 0, 0.2))
        side.add(eye, feet + V(-0.05, 0, 0.72))
        for foot in feet:
            low = self.at(self.s_at(foot[1], z - 0.95), z - 0.95, 0.04)
            side.tube("iron", [low, foot + V(0.03, 0, 0.1)], 0.045, 3, 0.7, caps=False)
            for d in (-0.07, 0.07):
                side.tube("rope", [foot + V(0, d, 0.2), foot + V(-0.05, d, 0.72)], 0.03, 3, 0.6, caps=False)
        self.body.add(side.mirror())
        return feet + V(-0.05, 0, 0.8)

    def cathead(self, s, reach=1.9, size=1.0):
        """A beam over each bow with an anchor hanging from it."""
        z = float(self.rail(s) + self.span(s).top(s))
        side = Shape(self.far)
        p, out = self.at(s, z), unit(self.away(s, z) + V(0, 0.55, 0.12))
        side.box("planks", p + out * (reach / 2 - 0.35), (reach + 0.6, 0.3 * size, 0.32 * size), "8a5a38", basis=frame(out))
        if not self.far:
            tip = p + out * (reach - 0.12)
            side.box("trim", p + out * (reach - 0.03), (0.08, 0.36 * size, 0.38 * size), GILT, basis=frame(out))
            side.tube("rope", [tip, tip - V(0, 0, 0.7)], 0.05, 4, 0.8, caps=False)
            self.anchor(side, tip - V(0, 0, 0.7), size)
        self.body.add(side.mirror())

    @staticmethod
    def anchor(shape, ring, k=1.0):
        """An anchor hanging by its ring."""
        ring = V(*ring)
        shape.tube("iron", [ring, ring - V(0, 0, 2.0 * k)], [0.07 * k, 0.1 * k], 5, 0.45)
        shape.box("planks", ring - V(0, 0, 0.3 * k), (0.16 * k, 1.7 * k, 0.18 * k), "6b4a30")
        a = np.linspace(-1.05, 1.05, 9)
        arms = np.stack([0 * a + ring[0], ring[1] + np.sin(a) * 0.85 * k, ring[2] - (1.15 + 0.85 * np.cos(a)) * k], -1)
        shape.tube("iron", arms, 0.1 * k * (1.1 - np.abs(a) * 0.5), 5, 0.45)
        for end, way in ((arms[0], -1), (arms[-1], 1)):
            shape.slab("iron", [end + V(0, way * 0.12 * k, 0.32 * k), end + V(0.22 * k, -way * 0.1 * k, -0.02), end + V(0, -way * 0.2 * k, -0.22 * k), end + V(-0.22 * k, -way * 0.1 * k, -0.02)], (0, 0.05, 0.03), 0.45)
