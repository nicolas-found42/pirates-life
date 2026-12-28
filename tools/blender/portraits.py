"""Cuts the portrait silhouettes: dark ink busts with a touch of watercolour, on a clear background.

    python3 tools/blender/portraits.py <output folder> [role ...]

A finished portrait can replace any of these by using the same file name and size (512 x 640).
"""
import math
import pathlib
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw

from ink import INK, Hand, blur, ramp, rgb

WIDE, HIGH, FINE = 512, 640, 3
RED, GREEN, GOLD, BLUE, CREAM, TEAL, RUST, PLUM = "b5402c", "3f7a55", "d9a441", "3b688c", "f3e7c9", "2f6f7a", "a5602f", "6f4a63"


def spline(points, closed=True, steps=10):
    """A smooth line through the points. A point given twice makes a corner."""
    n = len(points)
    out = []
    for i in range(n if closed else n - 1):
        p = [points[(i + k) % n] if closed else points[min(max(i + k, 0), n - 1)] for k in (-1, 0, 1, 2)]
        if p[1] == p[2]:
            continue
        for j in range(steps):
            t = j / steps
            out.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) for a, b, c, d in zip(*p)))
    return out if closed else out + [points[-1]]


class Bust:
    """A head and shoulders. Points are measured in face-lengths from the ear: x forward, y down."""

    def __init__(self, name, ear=(232, 262), size=104, tilt=0, left=False):
        self.name, self.ear, self.size, self.tilt, self.left = name, ear, size, math.radians(tilt), left
        self.body = Image.new("L", (WIDE * FINE, HIGH * FINE))
        self.tints, self.cuts = [], Image.new("L", self.body.size)

    def head(self, x, y):
        """A point that nods with the head."""
        c, s = math.cos(self.tilt), math.sin(self.tilt)
        return self.at(x * c - y * s, x * s + y * c)

    def at(self, x, y):
        return self.ear[0] + x * self.size, self.ear[1] + y * self.size

    def points(self, points, fixed):
        place = self.at if fixed else self.head
        return [place(*p) for p in points]

    def ink(self, points, fixed=False, sharp=False):
        """Adds to the silhouette."""
        line = self.points(points, fixed)
        line = line if sharp else spline(line)
        ImageDraw.Draw(self.body).polygon([(x * FINE, y * FINE) for x, y in line], fill=255)

    def dot(self, x, y, r, fixed=False, squash=1.0):
        x, y = (self.at if fixed else self.head)(x, y)
        r *= self.size
        ImageDraw.Draw(self.body).ellipse([(x - r) * FINE, (y - r * squash) * FINE, (x + r) * FINE, (y + r * squash) * FINE], fill=255)

    def rod(self, points, wide, fixed=False, layer=None):
        """A thick line with round ends."""
        line = [(x * FINE, y * FINE) for x, y in spline(self.points(points, fixed), closed=False)]
        draw, w = ImageDraw.Draw(layer or self.body), wide * self.size * FINE
        draw.line(line, fill=255, width=max(1, round(w)), joint="curve")
        for x, y in (line[0], line[-1]):
            draw.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=255)

    def cut(self, points, wide=0.022, fixed=False):
        """A line of bare paper inside the dark."""
        self.rod(points, wide, fixed, self.cuts)

    def tint(self, points, colour, fixed=False, sharp=False):
        """A patch of watercolour, inked round its edge."""
        layer = Image.new("L", self.body.size)
        line = self.points(points, fixed)
        line = line if sharp else spline(line)
        ImageDraw.Draw(layer).polygon([(x * FINE, y * FINE) for x, y in line], fill=255)
        self.tints.append((layer, colour))

    def stripe(self, points, wide, colour, fixed=False, within=False):
        """A band of colour. `within` trims it to the silhouette drawn so far."""
        layer = Image.new("L", self.body.size)
        self.rod(points, wide, fixed, layer)
        if within:
            layer = ImageChops.multiply(layer, self.body)
        self.tints.append((layer, colour))

    # --- parts --------------------------------------------------------------------------------

    def face(self, nose=0.0, hook=0.0, chin=0.0, brow=0.0, fat=0.0, lip=0.0, slope=0.0, age=0.0):
        """A profile looking right. Every measure is a small change from an ordinary face."""
        self.ink([(0.1, -1.0), (0.52 - slope, -0.94), (0.75 - slope * 0.6, -0.62), (0.85 + brow, -0.34), (0.86 + brow, -0.26), (0.77, -0.13),
                  (0.90 + nose * 0.35 + hook * 0.5, 0.04), (1.10 + nose, 0.24 + hook * 0.6), (1.09 + nose, 0.31 + hook * 0.8), (0.86, 0.35), (0.85, 0.40),
                  (0.93 + lip, 0.47), (0.94 + lip, 0.52), (0.85 - age * 0.06, 0.555), (0.92 + lip * 0.7, 0.62), (0.89 + lip * 0.3, 0.68), (0.81, 0.74), (0.88 + chin, 0.86),
                  (0.84 + chin, 0.99), (0.66 + chin * 0.5, 1.06 + fat * 0.1), (0.44 + fat * 0.5, 1.06 + fat * 0.7), (0.24 + fat * 0.6, 1.16 + fat), (0.2 + fat * 0.4, 1.6),
                  (-0.62 - fat * 0.3, 1.6), (-0.60 - fat * 0.3, 0.8), (-0.78 - fat * 0.1, 0.3), (-0.84, -0.3), (-0.55, -0.85)])

    def torso(self, wide=1.95, slope=0.55, front=None, neck=1.22, back=None):
        """Shoulders and chest running off the bottom of the page."""
        front, back = front or wide, back or wide
        self.ink([(-0.45, neck), (-0.72, neck + 0.18), (-back * 0.72, neck + slope * 0.62), (-back, neck + slope * 1.35), (-back * 1.07, 2.6), (-back * 1.09, 3.75), (-back * 1.09, 3.9),
                  (front * 1.08, 3.9), (front * 1.08, 3.75), (front * 1.05, 2.6), (front * 0.94, neck + slope * 1.3), (front * 0.66, neck + slope * 0.6), (0.6, neck + 0.16), (0.35, neck)], fixed=True)

    def coat(self, colour=None, lapel=0.55):
        """Open lapels drawn in bare paper, or washed with colour."""
        left = [(-0.30, 1.52), (-0.62, 1.95), (-0.45, 2.35), (-0.18, 2.6), (0.18, 3.62)]
        right = [(0.62, 1.52), (1.02, 1.92), (0.86, 2.34), (0.66, 2.6), (0.42, 3.62)]
        self.cut(left, 0.026, True)
        self.cut(right, 0.026, True)
        if colour:
            self.tint([(0.62, 1.55), (1.06, 1.9), (0.9, 2.36), (0.68, 2.62), (0.50, 3.4), (0.46, 2.6), (0.50, 2.0)], colour, True)
            self.tint([(-0.32, 1.55), (-0.70, 1.95), (-0.52, 2.38), (-0.24, 2.62), (0.06, 3.4), (0.02, 2.6), (-0.14, 2.0)], colour, True)

    def buttons(self, x, y0, y1, n, colour=GOLD, lean=0.0):
        for i in range(n):
            t = i / (n - 1)
            layer = Image.new("L", self.body.size)
            cx, cy = self.at(x + lean * t, y0 + (y1 - y0) * t)
            r = 0.055 * self.size
            ImageDraw.Draw(layer).ellipse([(cx - r) * FINE, (cy - r) * FINE, (cx + r) * FINE, (cy + r) * FINE], fill=255)
            self.tints.append((layer, colour))

    def cravat(self, colour=CREAM, long=0.85, lace=True):
        """A knotted neckcloth with a lace fall."""
        self.tint([(-0.28, 1.2), (0.12, 1.32), (0.52, 1.16), (0.56, 1.36), (0.14, 1.52), (-0.32, 1.4)], colour, True)
        w = 0.26
        fall = [(0.05, 1.46), (0.28, 1.46), (0.30 + w * 0.5, 1.46 + long * 0.55), (0.32 + w * 0.7, 1.46 + long)]
        hem = []
        if lace:
            for i in range(5):
                x = 0.32 + w * 0.7 - (i + 0.5) * 0.115
                hem += [(x + 0.03, 1.46 + long + 0.09), (x - 0.055, 1.46 + long)]
        self.tint(fall + hem + [(0.02 - w * 0.4, 1.46 + long), (0.0 - w * 0.2, 1.46 + long * 0.55)], colour, True)

    def tricorne(self, high=0.0, front=0.0, back=0.0, trim=None, drop=0.0):
        """Side on: crown, a cocked brim sweeping up to a point ahead and behind."""
        self.ink([(-0.70, -0.72 + drop), (-0.72, -1.15 - high), (-0.42, -1.40 - high), (0.14, -1.42 - high), (0.44, -1.18 - high), (0.52, -0.7 + drop)])
        brim = [(1.32 + front, -0.80 + drop), (0.86, -0.62 + drop), (0.3, -0.58 + drop), (-0.4, -0.56 + drop), (-0.92, -0.58 + drop), (-1.36 - back, -0.92 + drop - back * 0.4),
                (-0.92, -1.10 + drop), (-0.42, -1.22 + drop), (0.1, -1.24 + drop), (0.62, -1.08 + drop), (1.0 + front * 0.5, -0.92 + drop)]
        self.ink(brim)
        edge = [(1.30 + front, -0.81 + drop), (1.0 + front * 0.5, -0.92 + drop), (0.62, -1.08 + drop), (0.1, -1.24 + drop), (-0.42, -1.22 + drop), (-0.92, -1.10 + drop), (-1.34 - back, -0.92 + drop - back * 0.4)]
        self.stripe(edge, 0.075, trim, False) if trim else self.cut(edge, 0.024)

    def broad_hat(self, crown=0.6, front=1.5, back=1.45, droop=0.12, band=None, lift=0.0, flat=True):
        """A wide felt hat."""
        self.ink([(-0.68, -0.62), (-0.60, -0.68 - crown * 0.6), (-0.50, -0.70 - crown), (0.40 if flat else 0.1, -0.70 - crown - (0 if flat else 0.12)), (0.52, -0.68 - crown * 0.6), (0.60, -0.62)])
        self.ink([(front, -0.60 - lift + droop), (0.7, -0.76), (0, -0.80), (-0.7, -0.76), (-back, -0.60 + droop), (-0.8, -0.56), (0, -0.50), (0.8, -0.56)])
        if band:
            self.tint([(-0.66, -0.74), (-0.62, -0.95), (0, -0.98), (0.55, -0.95), (0.60, -0.74), (0, -0.79)], band)
        else:
            self.cut([(-0.64, -0.78), (0, -0.84), (0.57, -0.78)])

    def plume(self, start, sweep, high, colour, barbs=13):
        """An ostrich feather curling back over a hat."""
        x, y = start
        spine = spline([(x, y), (x - sweep * 0.3, y - high), (x - sweep * 0.75, y - high * 0.95), (x - sweep, y - high * 0.35), (x - sweep * 0.93, y + 0.05)], closed=False, steps=12)
        top, low = [], []
        for i, (px, py) in enumerate(spine):
            t = i / (len(spine) - 1)
            w = 0.20 * math.sin(math.pi * min(1, 0.12 + t * 0.95)) ** 0.7 * (1 + 0.26 * math.sin(i * math.pi * barbs / 24))
            qx, qy = spine[min(i + 1, len(spine) - 1)]
            ox, oy = spine[max(i - 1, 0)]
            n = math.hypot(qx - ox, qy - oy) or 1
            nx, ny = (qy - oy) / n, -(qx - ox) / n
            top.append((px + nx * w, py + ny * w))
            low.append((px - nx * w * 0.8, py - ny * w * 0.8))
        self.ink(top + low[::-1], sharp=True)
        self.tint(top + low[::-1], colour, sharp=True)
        self.cut(spine, 0.018)

    def curls(self, spots, lines=True):
        """Rolls of a wig or loose hair."""
        for x, y, r in spots:
            self.dot(x, y, r)
            if lines:
                self.cut([(x + math.cos(t) * r * 0.62, y + math.sin(t) * r * 0.62) for t in (2.5, 3.6, 4.7, 5.8)], 0.02)

    def periwig(self, high=0.0, long=1.0, wide=1.0):
        """A full-bottomed wig: two peaks above the brow and curls over the shoulders."""
        self.ink([(0.62, -0.78), (0.56, -1.12 - high), (0.24, -1.34 - high * 1.3), (-0.12, -1.18 - high), (-0.46, -1.32 - high), (-0.9 * wide, -0.98), (-1.12 * wide, -0.4), (-1.2 * wide, 0.4),
                  (-1.28 * wide, 1.1 * long), (-1.22 * wide, 1.9 * long), (-0.72, 2.12 * long), (-0.24, 1.86 * long), (-0.12, 1.2), (0.02, 0.6), (0.12, 0.1), (0.30, -0.32)])
        rows = [(0.40, -1.02 - high, 0.22), (-0.02, -1.0 - high * 0.6, 0.23), (-0.52, -1.02 - high, 0.24)]
        for i in range(8):
            y = -0.62 + i * 0.36 * (0.55 + 0.45 * long)
            rows += [(-1.02 * wide - 0.12 * math.sin(i * 0.5), y, 0.22), (-0.62 * wide, y + 0.16, 0.23)]
            if i > 1:
                rows.append((-0.22, y + 0.02, 0.21))
        self.curls(rows)

    def beard(self, points):
        self.ink(points)

    def eye(self, x=0.60, y=-0.12, wide=0.13, angry=0.0):
        """Only a brow and a glint, so the face stays a shadow."""
        self.cut([(x - wide, y + 0.02), (x, y - 0.03), (x + wide * 0.8, y + 0.015)], 0.022)
        self.cut([(x - wide * 1.2, y - 0.17 - angry), (x, y - 0.21), (x + wide * 1.1, y - 0.16 + angry)], 0.02)

    def ear_ring(self, colour=GOLD):
        layer = Image.new("L", self.body.size)
        x, y = self.head(-0.04, 0.34)
        r = 0.10 * self.size * FINE
        ImageDraw.Draw(layer).ellipse([x * FINE - r, y * FINE - r, x * FINE + r, y * FINE + r], outline=255, width=round(0.04 * self.size * FINE))
        self.tints.append((layer, colour))

    # --- finishing ----------------------------------------------------------------------------

    def finish(self, path):
        hand = Hand(self.name, WIDE, HIGH)
        small = lambda image: np.asarray(image.resize((WIDE, HIGH), Image.LANCZOS), np.float32) / 255
        dx, dy = hand.noise(26, 2) * 0.8, hand.noise(26, 2) * 0.8

        def wobble(x):
            yy, xx = np.mgrid[0:HIGH, 0:WIDE].astype(np.float32)
            sx, sy = np.clip(xx + dx, 0, WIDE - 1.001), np.clip(yy + dy, 0, HIGH - 1.001)
            x0, y0 = sx.astype(int), sy.astype(int)
            fx, fy = sx - x0, sy - y0
            return (x[y0, x0] * (1 - fx) + x[y0, x0 + 1] * fx) * (1 - fy) + (x[y0 + 1, x0] * (1 - fx) + x[y0 + 1, x0 + 1] * fx) * fy
        body, cuts = wobble(small(self.body)), wobble(small(self.cuts))
        # Ink pools darker at the edges and dries paler in the middle.
        bloom = hand.noise(70, 4) * 0.02 + hand.noise(3, 2) * 0.008
        inner = blur(body, 9)
        page = rgb(INK) * 1.0 + (rgb("5a4c40") - rgb(INK)) * (ramp(inner, 0.7, 1.0) * 0.42)[..., None] + bloom[..., None]
        alpha = body.copy()
        for layer, colour in self.tints:
            m = wobble(small(layer))
            wash = rgb(colour) * (1 + hand.noise(40, 3)[..., None] * 0.055)
            wash = wash * (0.80 + 0.22 * ramp(blur(m, 4), 0.45, 0.95))[..., None]
            line = np.clip(4 * m * (1 - m), 0, 1) * 0.7
            wash = wash + (rgb(INK) - wash) * line[..., None]
            page = page + (wash - page) * m[..., None]
            alpha = np.maximum(alpha, m)
        page = page + (rgb("d9c8a0") - page) * (cuts * 0.72 * body)[..., None]
        # Let the shoulders fade into dry brush at the foot of the page.
        yy = np.mgrid[0:HIGH, 0:WIDE][0].astype(np.float32)
        alpha *= 1 - ramp(yy + hand.noise(120, 4) * 11 + hand.noise(9, 2) * 2.2, HIGH - 34, HIGH - 20)
        image = np.concatenate([np.clip(page, 0, 1), alpha[..., None]], axis=2)
        out = Image.fromarray((image * 255 + 0.5).astype(np.uint8), "RGBA")
        if self.left:
            out = out.transpose(Image.FLIP_LEFT_RIGHT)
        out.save(path, optimize=True)


# --- who they are -----------------------------------------------------------------------------------


def governor_english():
    b = Bust("governor_english", (226, 268), 100)
    b.torso(1.95, 0.5)
    b.face(nose=0.06, fat=0.10, chin=0.02)
    b.periwig(0.0, 0.92)
    b.tricorne(0.05, 0.05, 0.1, GOLD, -0.16)
    b.eye()
    b.coat(RED)
    b.cravat(long=0.9)
    b.buttons(0.60, 2.75, 3.5, 4, lean=-0.1)
    return b


def governor_spanish():
    b = Bust("governor_spanish", (238, 262), 102)
    b.torso(1.8, 0.62)
    b.face(nose=0.10, hook=0.09, chin=0.02, brow=0.02)
    b.ink([(0.1, -0.9), (-0.7, -0.8), (-1.0, -0.2), (-1.08, 0.5), (-0.98, 1.08), (-0.55, 1.16), (-0.22, 0.86), (0.02, 0.3), (0.2, -0.3)])  # his own hair, cut at the collar
    for x in (-0.82, -0.6, -0.38):
        b.cut([(x + 0.18, -0.4), (x, 0.2), (x - 0.02, 0.95)], 0.018)
    b.ink([(0.74, 0.70), (0.96, 0.80), (1.03, 1.02), (0.92, 1.36), (0.80, 1.18), (0.66, 1.0)])  # pointed beard
    b.ink([(0.82, 0.37), (1.02, 0.40), (1.22, 0.30), (1.32, 0.16), (1.24, 0.42), (1.04, 0.52), (0.84, 0.48)])  # turned-up moustache
    b.broad_hat(0.66, 1.42, 1.5, 0.02, None, 0.18)
    b.plume((0.30, -0.92), 1.75, 0.62, RED)
    b.tint([(-0.72, 1.22), (0.1, 1.14), (0.98, 1.20), (1.16, 1.40), (0.98, 1.50), (0.1, 1.44), (-0.78, 1.50), (-0.92, 1.36)], CREAM, True)  # stiff golilla collar
    b.eye(angry=-0.03)
    b.stripe([(-1.75, 1.5), (-0.5, 2.5), (0.6, 3.75)], 0.3, RED, True, True)
    b.buttons(0.42, 1.78, 2.9, 5)
    return b


def governor_french():
    b = Bust("governor_french", (240, 278), 98, left=True)
    b.torso(1.85, 0.52)
    b.face(nose=0.13, slope=0.05, chin=-0.03, lip=0.02)
    b.periwig(0.34, 1.12, 1.12)
    b.eye(angry=-0.04)
    b.ink([(0.84, 0.40), (1.03, 0.41), (1.14, 0.36), (1.04, 0.47), (0.84, 0.465)])
    b.coat()
    b.cravat(long=1.1)
    b.tint([(-0.5, 1.30), (-0.12, 1.42), (0.14, 1.36), (0.44, 1.42), (0.80, 1.26), (0.72, 1.60), (0.36, 1.54), (0.14, 1.60), (-0.10, 1.54), (-0.42, 1.64)], BLUE, True)  # ribbon at the throat
    b.stripe([(1.75, 1.35), (0.85, 2.4), (-0.25, 3.7)], 0.30, BLUE, True, True)
    return b


def governor_pirate():
    b = Bust("governor_pirate", (238, 250), 102, 4)
    b.torso(1.7, 0.72)
    b.face(nose=0.10, hook=0.07, brow=0.05, age=1, slope=0.06)
    b.tint([(-0.02, 0.10), (0.22, 0.42), (0.52, 0.60), (0.80, 0.40), (1.02, 0.42), (0.98, 0.52), (0.90, 0.60), (1.04, 0.82), (1.20, 1.30), (1.12, 1.80), (0.86, 2.30), (0.66, 2.10), (0.48, 2.42), (0.30, 2.0), (0.10, 1.86), (0.08, 1.4), (-0.10, 0.8)], "e2d8c2")  # a long white beard
    strands = [[(x + 0.02, 0.86), (x + 0.12, 1.3), (x + 0.04, 1.84)] for x in (0.24, 0.46, 0.68, 0.88)]
    for line in strands:
        b.stripe(line, 0.018, "6b5f50")
    b.tint([(0.72, -0.62), (0.30, -1.08), (-0.30, -1.16), (-0.80, -0.82), (-0.92, -0.36), (-0.30, -0.44), (0.30, -0.52), (0.80, -0.48)], RED)  # headscarf
    b.tint([(-0.86, -0.42), (-1.22, -0.20), (-1.42, 0.22), (-1.20, 0.18), (-1.12, 0.50), (-0.94, 0.05), (-0.80, -0.22)], RED)
    b.cut([(-0.86, -0.38), (-0.2, -0.52), (0.74, -0.56)], 0.022)
    b.eye(y=-0.10)
    b.ear_ring()
    b.rod([(0.90, 0.545), (1.30, 0.62), (1.62, 0.72)], 0.045)  # clay pipe
    b.ink([(1.54, 0.50), (1.80, 0.50), (1.76, 0.80), (1.60, 0.82)])
    b.cut([(-0.62, 1.55), (-0.30, 2.3), (0.12, 3.5)], 0.026, True)
    b.cut([(1.05, 1.75), (0.92, 2.5), (0.62, 3.5)], 0.026, True)
    return b


def merchant():
    b = Bust("merchant", (232, 272), 100)
    b.torso(2.05, 0.46)
    b.face(nose=0.0, fat=0.26, chin=-0.03, lip=0.03)
    b.ink([(0.15, -0.8), (-0.7, -0.7), (-0.98, -0.1), (-0.98, 0.62), (-0.60, 0.86), (-0.26, 0.6), (-0.02, 0.1)])
    b.broad_hat(0.74, 1.24, 1.26, 0.04, GREEN)
    b.eye(y=-0.10)
    b.tint([(-0.86, 1.40), (0.1, 1.52), (0.92, 1.36), (1.18, 1.95), (0.55, 2.12), (0.18, 1.72), (-0.25, 2.14), (-1.05, 2.0)], CREAM, True)  # broad plain collar
    b.stripe([(-0.42, -0.22), (-0.10, -0.12), (0.28, -0.02)], 0.03, CREAM)
    b.tint([(-0.44, -0.24), (-0.72, -0.42), (-1.12, -0.52), (-1.42, -0.46), (-1.12, -0.30), (-0.76, -0.20)], CREAM)  # quill behind his ear
    b.buttons(0.30, 2.25, 3.4, 5, GOLD)
    return b


def tavern_contact():
    b = Bust("tavern_contact", (246, 262), 100, 6)
    b.torso(1.75, 0.85, back=1.9)
    b.face(nose=0.16, hook=0.02, chin=0.05, slope=0.02)
    b.ink([(0.62, -1.02), (0.92, -0.72), (0.74, -0.52), (0.60, -0.1), (0.46, 0.45), (0.40, 1.0), (0.62, 1.45), (0.2, 1.8), (-0.9, 1.8), (-1.25, 1.0), (-1.32, 0.1), (-1.18, -0.72), (-1.42, -1.28), (-0.78, -1.26), (-0.1, -1.32)])  # deep hood
    b.tint([(0.90, -0.72), (0.72, -0.52), (0.58, -0.1), (0.44, 0.45), (0.38, 1.0), (0.24, 0.98), (0.26, 0.4), (0.38, -0.12), (0.52, -0.58), (0.66, -0.86)], TEAL)
    b.cut([(-0.98, -0.9), (-0.80, 0.0), (-0.86, 0.9), (-1.0, 1.6)], 0.024)
    b.cut([(-0.45, -1.05), (-0.36, -0.2), (-0.42, 0.9), (-0.7, 1.7)], 0.02)
    b.cut([(0.50, -0.12), (0.60, -0.15), (0.70, -0.115)], 0.024)
    b.tint([(0.10, 1.62), (0.34, 1.50), (0.58, 1.62), (0.56, 1.86), (0.34, 1.98), (0.12, 1.86)], GOLD, True)  # cloak clasp
    b.cut([(0.34, 2.0), (0.30, 2.7), (0.10, 3.6)], 0.026, True)
    b.cut([(0.75, 1.75), (1.05, 2.6), (1.10, 3.5)], 0.02, True)
    b.cut([(-0.6, 1.95), (-0.75, 2.7), (-0.95, 3.5)], 0.02, True)
    # A finger raised to the lips.
    b.ink([(0.98, 0.98), (1.06, 0.42), (1.16, 0.40), (1.20, 0.95), (1.42, 1.10), (1.46, 1.50), (1.62, 2.3), (1.05, 2.4), (0.98, 1.6), (0.86, 1.25)], True)
    b.cut([(1.02, 1.14), (1.22, 1.08), (1.40, 1.18)], 0.02, True)
    b.cut([(1.0, 1.34), (1.24, 1.28), (1.43, 1.36)], 0.02, True)
    return b


def shipwright():
    b = Bust("shipwright", (222, 266), 100, left=True)
    b.torso(2.1, 0.42)
    b.face(nose=0.04, brow=0.06, chin=0.04)
    b.ink([(0.0, 0.30), (0.30, 0.52), (0.78, 0.36), (0.98, 0.44), (0.88, 0.56), (0.98, 0.74), (1.00, 1.04), (0.72, 1.26), (0.30, 1.28), (-0.10, 0.92)])  # square beard
    b.ink([(-0.5, -0.6), (-0.92, -0.1), (-0.90, 0.5), (-0.60, 0.72), (-0.2, 0.5), (0.0, -0.2)])
    b.tint([(0.80, -0.50), (0.74, -0.92), (0.40, -1.28), (-0.22, -1.36), (-0.78, -1.08), (-0.98, -0.52), (-0.60, -0.40), (0.1, -0.44)], RUST)  # knitted cap
    b.cut([(-0.92, -0.62), (-0.2, -0.68), (0.76, -0.68)], 0.03)
    for x in (-0.55, -0.15, 0.25):
        b.cut([(x, -0.76), (x + 0.04, -1.2)], 0.018)
    b.eye()
    # An adze across the shoulder.
    b.rod([(0.95, 3.0), (-0.35, 1.65), (-1.72, 0.18)], 0.13, True)
    b.ink([(-1.98, 0.42), (-1.42, -0.14), (-1.20, -0.10), (-1.02, 0.12), (-0.98, 0.60), (-1.20, 0.34), (-1.46, 0.30), (-1.84, 0.58)], True)
    b.cut([(-1.02, 0.50), (-1.10, 0.20), (-1.30, 0.02)], 0.03, True)
    b.ink([(0.55, 2.35), (0.95, 2.28), (1.22, 2.62), (1.05, 3.0), (0.62, 2.95)], True)  # fist
    for y in (2.52, 2.68, 2.84):
        b.cut([(0.72, y - 0.02), (0.98, y)], 0.02, True)
    b.tint([(-0.42, 1.62), (0.10, 1.80), (0.62, 1.60), (0.56, 1.85), (0.10, 2.05), (-0.42, 1.88)], CREAM, True)
    b.cut([(-0.7, 1.9), (-0.55, 2.6), (-0.60, 3.6)], 0.028, True)
    return b


def captain_proud():
    b = Bust("captain_proud", (226, 282), 100, -11)
    b.torso(1.95, 0.42)
    b.face(nose=0.10, hook=0.03, chin=0.09, lip=-0.01)
    b.curls([(-0.72, 0.0, 0.26), (-0.86, 0.36, 0.27), (-0.78, 0.76, 0.28), (-0.62, 1.14, 0.27), (-0.42, 0.42, 0.24), (-0.34, 0.86, 0.24)])
    b.tricorne(0.02, 0.12, 0.2, GOLD)
    b.plume((0.42, -1.10), 1.95, 0.52, RED, 15)
    b.eye(angry=-0.05)
    b.coat()
    b.cravat(long=0.95)
    b.tint([(-1.95, 2.02), (-1.72, 1.70), (-1.28, 1.60), (-0.98, 1.74), (-1.10, 1.92), (-1.52, 1.98), (-1.80, 2.22)], GOLD, True)  # shoulder knot
    for i in range(6):
        b.stripe([(-1.92 + i * 0.13, 2.10 - i * 0.04), (-1.98 + i * 0.13, 2.48 - i * 0.03)], 0.055, GOLD, True)
    b.buttons(0.66, 2.7, 3.5, 4, lean=-0.12)
    return b


def captain_cautious():
    b = Bust("captain_cautious", (206, 276), 98, 5)
    b.torso(1.7, 0.62, neck=1.18)
    b.face(nose=0.02, chin=-0.07, slope=0.03)
    b.ink([(-0.5, -0.5), (-0.95, 0.0), (-0.92, 0.55), (-0.55, 0.72), (-0.1, 0.4), (0.05, -0.2)])
    b.rod([(-0.70, 0.52), (-0.92, 1.0), (-0.86, 1.5)], 0.17)
    b.tint([(-1.02, 0.62), (-0.84, 0.72), (-0.62, 0.62), (-0.66, 0.86), (-0.84, 0.80), (-1.06, 0.90)], TEAL)
    b.tricorne(-0.10, -0.05, -0.12, None, 0.10)
    # A spyglass at his eye and the hands that hold it.
    b.ink([(0.70, -0.22), (1.30, -0.36), (1.30, 0.10), (0.70, 0.02)], True, True)
    b.ink([(1.26, -0.42), (2.00, -0.58), (2.00, 0.10), (1.26, 0.14)], True, True)
    b.ink([(1.96, -0.66), (2.52, -0.80), (2.52, 0.12), (1.96, 0.16)], True, True)
    for x, a, c in ((1.29, -0.42, 0.14), (1.98, -0.64, 0.15), (2.50, -0.78, 0.11)):
        b.stripe([(x, a), (x, c)], 0.085, GOLD, True)
    b.ink([(1.42, 0.0), (1.84, -0.06), (1.98, 0.22), (1.86, 0.56), (1.72, 1.0), (1.60, 1.9), (1.48, 2.6), (0.75, 2.6), (1.20, 1.4), (1.32, 0.55)], True)
    for i in range(4):
        b.cut([(1.46 + i * 0.12, 0.04), (1.48 + i * 0.12, 0.28)], 0.02, True)
    b.tint([(1.28, 0.72), (1.80, 0.80), (1.74, 1.10), (1.20, 1.02)], CREAM, True)
    b.tint([(-0.40, 1.24), (0.10, 1.40), (0.52, 1.24), (0.60, 1.52), (0.10, 1.72), (-0.46, 1.50)], TEAL, True)  # muffler
    b.tint([(0.14, 1.62), (0.42, 1.58), (0.62, 2.28), (0.30, 2.36)], TEAL, True)
    b.cut([(-0.45, 1.8), (-0.35, 2.6), (-0.2, 3.6)], 0.026, True)
    return b


def captain_ruthless():
    b = Bust("captain_ruthless", (226, 256), 106, 3, left=True)
    b.torso(2.12, 0.36, neck=1.16)
    b.face(nose=0.02, brow=0.09, chin=0.10, hook=0.05, lip=-0.03)
    b.ink([(-0.62, 0.0), (-0.66, 0.9), (-0.72, 1.4), (0.3, 1.4), (0.2, 0.9)])  # bull neck
    b.ink([(0.10, 0.60), (0.55, 0.82), (0.84, 0.74), (1.00, 0.86), (0.96, 1.06), (0.66, 1.16), (0.28, 1.12)])
    b.tint([(0.82, -0.44), (0.62, -0.88), (0.18, -1.10), (-0.38, -1.08), (-0.80, -0.72), (-0.90, -0.30), (-0.30, -0.40), (0.30, -0.44)], RED)
    b.tint([(-0.84, -0.40), (-1.18, -0.44), (-1.62, -0.22), (-1.38, -0.12), (-1.58, 0.22), (-1.20, 0.06), (-0.86, -0.16)], RED)
    b.cut([(-0.84, -0.34), (-0.2, -0.50), (0.78, -0.50)], 0.024)
    b.stripe([(-0.80, -0.16), (0.0, -0.22), (0.76, -0.12)], 0.05, CREAM)  # the strap of his patch
    b.ink([(0.48, -0.26), (0.80, -0.26), (0.78, 0.06), (0.60, 0.12), (0.46, 0.0)])
    b.cut([(0.50, -0.24), (0.47, 0.0), (0.60, 0.11), (0.76, 0.05)], 0.024)
    b.cut([(0.38, 0.12), (0.52, 0.38), (0.56, 0.66)], 0.03)  # scar
    for t in (0.22, 0.38, 0.54):
        b.cut([(0.40 + t * 0.1, 0.12 + t), (0.54 + t * 0.1, 0.06 + t)], 0.02)
    b.ear_ring()
    b.cut([(-0.6, 1.5), (0.0, 2.2), (0.30, 2.9)], 0.028, True)
    b.cut([(0.85, 1.5), (0.62, 2.2), (0.36, 2.9)], 0.028, True)
    b.stripe([(-2.1, 1.2), (-0.45, 2.45), (0.9, 3.75)], 0.24, RUST, True, True)  # pistol belt
    b.ink([(-0.98, 1.35), (-0.70, 1.55), (-0.42, 1.98), (-0.62, 2.10), (-1.05, 1.62), (-1.22, 1.66), (-1.30, 1.42)], True)
    b.cut([(-0.98, 1.52), (-0.70, 1.76), (-0.52, 2.02)], 0.022, True)
    return b


def captain_wily():
    b = Bust("captain_wily", (240, 272), 98, 8)
    b.torso(1.62, 0.78)
    b.face(nose=0.24, hook=0.05, chin=0.10, slope=0.06, lip=0.01)
    b.ink([(-0.4, -0.7), (-0.88, -0.2), (-0.88, 0.32), (-0.55, 0.52), (-0.1, 0.3), (0.1, -0.3)])
    b.rod([(-0.72, 0.30), (-1.12, 0.62), (-1.22, 1.12), (-1.42, 1.50)], 0.20)
    b.tint([(-1.10, 0.30), (-0.86, 0.46), (-0.72, 0.68), (-0.96, 0.66), (-1.02, 0.90), (-1.18, 0.62)], PLUM)
    b.ink([(0.82, 0.38), (1.04, 0.42), (1.28, 0.50), (1.46, 0.42), (1.34, 0.58), (1.06, 0.53), (0.84, 0.47)])
    b.ink([(0.80, 0.92), (0.98, 0.92), (1.10, 1.18), (0.90, 1.10)])
    b.cut([(0.62, 0.50), (0.76, 0.57), (0.88, 0.55)], 0.024)  # half a smile
    b.broad_hat(0.52, 1.72, 1.12, 0.22, PLUM, -0.02, False)
    b.plume((-0.42, -0.98), 1.25, 0.22, GREEN, 11)
    b.eye(wide=0.11, angry=0.04)
    b.coat()
    b.tint([(-0.34, 1.22), (0.12, 1.40), (0.56, 1.22), (0.70, 1.50), (0.40, 1.72), (0.52, 2.20), (0.22, 2.02), (0.02, 2.26), (0.04, 1.72), (-0.40, 1.52)], CREAM, True)
    return b


def captain_steady():
    b = Bust("captain_steady", (232, 266), 102)
    b.torso(2.0, 0.44)
    b.face(nose=0.0, chin=0.06, brow=0.03)
    b.ink([(0.18, 0.30), (0.22, 0.86), (0.62, 1.06), (0.40, 1.12), (-0.1, 0.95), (-0.3, 0.3)])
    b.ink([(-0.2, -0.7), (-0.86, -0.4), (-0.98, 0.15), (-0.80, 0.52), (-0.40, 0.56), (-0.05, 0.2), (0.06, -0.3)])
    b.curls([(-0.42, 0.06, 0.17), (-0.42, 0.38, 0.17)])
    b.rod([(-0.80, 0.42), (-0.98, 0.95), (-0.92, 1.52)], 0.20)
    b.tint([(-1.16, 0.60), (-0.94, 0.72), (-0.72, 0.60), (-0.74, 0.90), (-0.94, 0.82), (-1.18, 0.92)], BLUE)
    b.tricorne(-0.04, -0.12, -0.10, CREAM)
    b.eye()
    b.coat(BLUE)
    b.cravat(long=0.55, lace=False)
    b.buttons(0.58, 2.72, 3.5, 4, lean=-0.1)
    b.buttons(0.04, 2.72, 3.5, 4, lean=0.1)
    return b


def quartermaster():
    b = Bust("quartermaster", (222, 270), 102, left=True)
    b.torso(2.02, 0.46)
    b.face(nose=-0.01, brow=0.04, chin=0.0, lip=0.05)
    b.curls([(0.10, 0.86, 0.17), (0.34, 1.04, 0.17), (0.60, 1.06, 0.16), (0.80, 0.94, 0.14), (-0.06, 0.62, 0.15)], False)
    b.curls([(-0.62, 0.34, 0.24), (-0.84, 0.02, 0.22), (-0.70, 0.66, 0.24), (-0.86, 0.36, 0.22), (-0.44, 0.88, 0.22), (-0.92, 0.76, 0.2)])
    b.tint([(0.80, -0.44), (0.78, -0.72), (0.58, -1.18), (0.10, -1.52), (-0.42, -1.56), (-0.82, -1.18), (-0.98, -0.62), (-0.94, -0.38), (-0.30, -0.44), (0.30, -0.48)], TEAL)  # Monmouth cap
    b.cut([(-0.94, -0.60), (-0.2, -0.70), (0.78, -0.66)], 0.03)
    b.dot(-0.18, -1.60, 0.10)
    b.eye()
    b.ear_ring()
    b.tint([(-0.50, 1.36), (0.10, 1.52), (0.66, 1.34), (0.74, 1.62), (0.36, 1.78), (0.26, 2.34), (0.06, 2.30), (0.0, 1.80), (-0.52, 1.66)], RED, True)  # neckerchief
    # The boarding axe he keeps by him.
    b.rod([(1.62, 3.7), (1.62, 2.2), (1.60, 0.62)], 0.12, True)
    b.ink([(1.54, 0.72), (1.70, 0.70), (2.16, 0.52), (2.30, 0.96), (2.14, 1.42), (1.70, 1.14), (1.54, 1.14), (1.18, 0.96), (1.16, 0.88)], True)
    b.cut([(2.18, 0.62), (2.25, 0.96), (2.12, 1.32)], 0.035, True)
    b.ink([(1.36, 2.28), (1.80, 2.22), (1.94, 2.50), (1.88, 2.90), (1.62, 3.10), (1.30, 2.95)], True)
    for y in (2.42, 2.58, 2.74, 2.90):
        b.cut([(1.46, y), (1.80, y - 0.03)], 0.02, True)
    b.cut([(-0.75, 1.65), (-0.5, 2.5), (-0.55, 3.6)], 0.026, True)
    b.cut([(0.95, 1.7), (0.85, 2.5), (0.92, 3.6)], 0.026, True)
    return b


def jailer():
    b = Bust("jailer", (232, 282), 96, 4)
    b.torso(2.14, 0.30, neck=1.2)
    b.face(nose=-0.03, brow=0.07, fat=0.34, chin=-0.06, lip=0.04, slope=0.05)
    for x, y, w in ((-0.62, 0.62, 0.24), (-0.70, 0.94, 0.26), (-0.74, 1.24, 0.26)):  # rolls at the back of his neck
        b.dot(x, y, w, squash=0.8)
    b.cut([(-0.88, 0.80), (-0.70, 0.79), (-0.50, 0.72)], 0.022)
    b.cut([(-0.96, 1.10), (-0.76, 1.10), (-0.50, 1.02)], 0.022)
    for i in range(16):  # stubble
        x, y = 0.18 + (i * 0.137) % 0.62, 0.78 + (i * 0.083) % 0.30
        b.cut([(x, y), (x + 0.012, y + 0.035)], 0.014)
    b.cut([(-0.06, 0.16), (-0.14, 0.24), (-0.22, 0.10), (-0.24, -0.08), (-0.12, -0.18), (-0.02, -0.08), (-0.08, 0.04)], 0.024)
    b.eye(y=-0.10, wide=0.11, angry=0.03)
    b.cut([(-0.9, 1.58), (0.0, 1.86), (0.95, 1.60)], 0.026, True)
    b.tint([(-0.95, 1.55), (-0.2, 1.78), (0.10, 2.10), (0.42, 1.80), (1.00, 1.56), (0.92, 2.30), (0.86, 3.8), (-0.80, 3.8), (-0.88, 2.4)], RUST, True)  # leather jerkin
    for i in range(4):
        y = 2.34 + i * 0.3
        b.cut([(-0.02, y), (0.28, y + 0.14)], 0.03, True)
        b.stripe([(-0.02, y), (0.28, y + 0.14)], 0.03, CREAM, True)
        b.stripe([(0.28, y), (-0.02, y + 0.14)], 0.03, CREAM, True)
    # His ring of keys, held up.
    b.ink([(1.42, 1.62), (1.80, 1.52), (2.06, 1.76), (2.02, 2.12), (2.10, 3.2), (1.42, 3.2), (1.50, 2.2), (1.36, 1.95)], True)
    for y in (1.72, 1.88, 2.04):
        b.cut([(1.50, y + 0.02), (1.80, y - 0.02)], 0.022, True)
    ring = [(1.66 + math.cos(t) * 0.42, 1.22 + math.sin(t) * 0.42) for t in (i * math.pi / 8 for i in range(17))]
    b.stripe(ring, 0.075, GOLD, True)
    for t, long in ((2.5, 0.62), (2.0, 0.70), (0.7, 0.66)):
        x, y = 1.66 + math.cos(t) * 0.42, 1.22 + math.sin(t) * 0.42
        b.stripe([(x, y), (x + (0.10 if t < 1 else -0.10), y + long)], 0.075, GOLD, True)
        for d in (0.72, 0.92):
            ex, ey = x + (0.10 if t < 1 else -0.10) * d, y + long * d
            b.stripe([(ex, ey), (ex + (0.16 if t < 1 else -0.16), ey)], 0.06, GOLD, True)
    return b


ROLES = [governor_english, governor_spanish, governor_french, governor_pirate, merchant, tavern_contact, shipwright, captain_proud,
         captain_cautious, captain_ruthless, captain_wily, captain_steady, quartermaster, jailer]


def main(args):
    out = pathlib.Path(args[0])
    out.mkdir(parents=True, exist_ok=True)
    for role in ROLES:
        if not args[1:] or role.__name__ in args[1:]:
            role().finish(out / f"{role.__name__}.png")


if __name__ == "__main__":
    main(sys.argv[1:])
