"""Builds the town parts: houses, churches, forts, the waterfront and what grows between them.

Each part stands on the ground at 0,0,0 and faces +Y here, which is -Z in the game.
Run through tools/blender/build.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).parent))

from mathutils import Matrix, Vector

import craft
import nature
from kit import curve, fresh, lerp, pivot
from craft import Work as Block, barrel, card, flagstaff, hull, lantern, rail, export_part, slab, tuft

SIDES = (1, -1)


# --- shared pieces --------------------------------------------------------------------------------


def gable(b, at, size, rise, paint, over=0.6, turn=0, wall="wall", thick=0.35, courses=3, hip=0.0):
    """A pitched roof with its ridge along X, laid in stepped courses. `at` is the top of the walls."""
    piece = Block(3)
    piece.random = b.random
    w, d = size[0] / 2, size[1] / 2
    if not hip:
        for s in SIDES:  # the wall under the slope
            piece.solid(slab([(s * (w - 0.02), -d, 0), (s * (w - 0.02), d, 0), (s * (w - 0.02), 0, rise)], (-s * 0.3, 0, 0)), wall)
    slope = rise / d
    if not craft.PLAIN and paint in craft.ROWS:
        courses = max(courses, round(math.hypot(1, slope) * (d + over) * craft.ROWS[paint] / craft.SPANS[paint]))
        thick = min(thick, 0.32 if paint == "thatch" else 0.155)
    for side in SIDES:
        for i in range(courses):
            lo, hi = lerp(d + over, 0, i / courses), lerp(d + over, 0, (i + 1) / courses)
            zl, zh = (d - lo) * slope, (d - hi) * slope
            step = thick * (1 if courses > 1 else 0.8)
            inl, inh = ((d + over - lo) * hip, (d + over - hi) * hip)
            a, c = w + over * 0.8 - inl, w + over * 0.8 - inh
            shade = b.vary(0.05)
            top = [(-a, side * lo, zl + step), (a, side * lo, zl + step), (c, side * hi, zh + step * 0.45), (-c, side * hi, zh + step * 0.45)]
            low = [(x, y, z - step) for x, y, z in top]
            piece.solid([top, list(reversed(low))] + [[top[j], low[j], low[(j + 1) % 4], top[(j + 1) % 4]] for j in range(4)], paint, shade)
    ridge = w + over * 0.8 - (d + over) * hip
    piece.sweep([(-ridge, 0, rise + thick * 0.35), (ridge, 0, rise + thick * 0.35)], 0.5, 0.4, paint, 0.82)
    if hip:
        for s in SIDES:
            e = w + over * 0.8
            piece.face([(s * e, -d - over, -over * slope + thick * 0.5), (s * e, d + over, -over * slope + thick * 0.5), (s * ridge, 0, rise + thick * 0.4)], paint, 0.94, out=(s, 0, 0.5))
    if paint == "roof" and not craft.PLAIN:
        count = max(1, round(ridge * 3))
        for i in range(count):
            x = ridge * (2 * i / count - 1)
            piece.stick((x, 0, rise + 0.22), (x + 2 * ridge / count, 0, rise + 0.22), 0.23, 0.19, paint, 7, b.vary(0.08))
    b.add(piece, at, turn)


def pyramid(b, at, size, rise, paint, over=0.5, courses=3, flare=0.0):
    """A four-sided roof or spire."""
    x, y = size[0] / 2 + over, size[1] / 2 + over
    for i in range(courses):
        def ring(t, grow):
            k = (1 - t) * (1 - flare * math.sin(math.pi * t))
            return [(at[0] + sx * (x * k + grow), at[1] + sy * (y * k + grow), at[2] + rise * t) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
        lo, hi = i / courses, (i + 1) / courses
        b.loft([ring(lo, 0.12 if i else 0), ring(min(hi, 0.995), 0)], paint, b.vary(0.04))


def opening(b, at, facing, wide, high, paint="glass", frame="wood", shutters=None, arch=False, sill=True):
    """A window or door on a wall. `facing` is degrees: 0 is the front (+Y)."""
    p = Block(4)
    if not craft.PLAIN:
        if paint in ("dark", "glass") and high < 3.7:
            paint = "pane"
            p.box((0, 0.16, 0), (0.09, 0.11, high), frame)
            p.box((0, 0.16, 0), (wide, 0.11, 0.09), frame)
        if paint == "door":
            for h in (-0.32, 0.25):
                p.box((0, 0.17, high * h), (wide * 0.96, 0.08, 0.12), "ironwork")
            p.lump((wide * 0.32, 0.24, -0.16), 0.12, "gold", detail=0)
        for side in SIDES:
            if not arch:
                p.box((side * (wide / 2 + 0.06), 0.1, 0), (0.13, 0.2, high), frame)
            if shutters:
                for h in (-0.35, 0.35):
                    p.box((side * (wide * 0.78 + 0.06), 0.2, h * high), (wide * 0.52, 0.08, 0.12), frame)
    if arch:
        n = 6 if wide > 2 else 4
        curve = [(wide / 2 * math.cos(math.pi * i / n), 0, high / 2 - wide / 2 + wide / 2 * math.sin(math.pi * i / n)) for i in range(n + 1)]
        shape = [(-wide / 2, 0, -high / 2), (wide / 2, 0, -high / 2)] + curve
        p.solid(slab(shape, (0, 0.14, 0)), paint)
        outer = [(x * (1 + 0.36 / wide * 2 * 0.5), -0.02, z + (0.2 if z > high / 2 - wide / 2 else 0)) for x, _, z in curve]
        p.sweep([(wide / 2 + 0.15, 0.08, -high / 2)] + [(x, 0.08, z) for x, _, z in outer] + [(-wide / 2 - 0.15, 0.08, -high / 2)], 0.3, 0.3, frame, up=(0, 1, 0))
    else:
        if paint == "pane":
            p.face([(-wide/2, 0.12, -high/2), (wide/2, 0.12, -high/2), (wide/2, 0.12, high/2), (-wide/2, 0.12, high/2)],
                   paint, out=(0, 1, 0), uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
        else:
            p.box((0, 0.04, 0), (wide, 0.16, high), paint)
        p.box((0, 0.08, high / 2 + 0.12), (wide + 0.5, 0.3, 0.26), frame)
    if sill and not arch:
        p.box((0, 0.12, -high / 2 - 0.1), (wide + 0.5, 0.42, 0.22), frame)
    if shutters:
        for s in SIDES:
            p.box((s * (wide * 0.78 + 0.06), 0.1, 0), (wide * 0.5, 0.16, high * 1.02), shutters, b.vary(0.05))
    b.add(p, at, facing)


def chimney(b, at, high, paint="brick", size=1.1):
    b.box((at[0], at[1], at[2] + high / 2), (size, size, high), paint, 0.92)
    b.box((at[0], at[1], at[2] + high), (size + 0.4, size + 0.4, 0.35), paint, 0.75)
    b.box((at[0], at[1], at[2] + high + 0.4), (size * 0.5, size * 0.5, 0.6), "roof", 0.8)


def beam(b, a, c, thick, paint="timber", shade=1.0):
    b.sweep([a, c], thick, thick, paint, shade, up=(0, 0, 1) if abs(Vector(c).z - Vector(a).z) < (Vector(c) - Vector(a)).length * 0.9 else (0, 1, 0))


def cross(b, at, high, paint="gold"):
    at = Vector(at)
    b.box(at + Vector((0, 0, high / 2)), (0.24, 0.24, high), paint)
    b.box(at + Vector((0, 0, high * 0.68)), (high * 0.58, 0.24, 0.24), paint)


def crate(b, at, size, turn=0, paint="wood"):
    x, y, z = at
    b.box((x, y, z + size / 2), (size, size, size), paint, b.vary(0.08), turn, bevel=0.0)
    for q in (0.08, 0.92):
        b.box((x, y, z + size * q), (size * 1.08, size * 1.08, size * 0.16), paint, 0.78, turn)


def sack(b, at, size=0.7):
    """A tied sack, sagging a little to one side."""
    turn = b.random.random()
    b.lathe(at, [(0.38 * size, 0), (0.56 * size, 0.24 * size), (0.52 * size, 0.62 * size), (0.15 * size, 0.98 * size), (0.26 * size, 1.16 * size)], "sand", sides=7, twist=turn, per_side=0.05)


def awning(b, at, size, drop, paint, stripes=6, legs=0.0, turn=0):
    """A striped cloth on a slope, front edge lower."""
    p = Block(6)
    w, d = size
    for i in range(stripes):
        x0, x1 = lerp(-w / 2, w / 2, i / stripes), lerp(-w / 2, w / 2, (i + 1) / stripes)
        c = paint if i % 2 == 0 else "wall"
        p.face([(x0, 0, 0), (x1, 0, 0), (x1, d, -drop), (x0, d, -drop)], c, 1, out=(0, 0, 1))
        p.face([(x0, 0, -0.06), (x1, 0, -0.06), (x1, d, -drop - 0.06), (x0, d, -drop - 0.06)], c, 0.7, out=(0, 0, -1))
        p.face([(x0, d, -drop), (x1, d, -drop), ((x0 + x1) / 2, d + 0.03, -drop - 0.55)], c, 0.95, out=(0, 1, 0))
    if legs:
        for s in SIDES:
            p.stick((s * (w / 2 - 0.15), d - 0.1, -legs), (s * (w / 2 - 0.15), d - 0.1, -drop), 0.11, 0.11, "wood", sides=4)
    b.add(p, at, turn)


def battlements(b, path, high, thick, paint="stone", gap=1.6, tooth=1.5):
    """Merlons along a wall top."""
    path = [Vector(p) for p in path]
    for p, q in zip(path, path[1:]):
        run = q - p
        n = max(1, int(run.length // (gap + tooth)))
        way = run.normalized()
        turn = math.degrees(math.atan2(way.y, way.x))
        for i in range(n):
            c = p + run * ((i + 0.5) / n)
            b.box(c + Vector((0, 0, high / 2)), (run.length / n * tooth / (gap + tooth), thick, high), paint, b.vary(0.05), turn)


def cannon(b, at, turn, size=1.0):
    p = Block(9)
    p.box((0, -0.3, 0.5), (0.9, 1.9, 0.6), "wood", 0.8)
    for s in SIDES:
        for y in (-0.9, 0.4):
            p.stick((s * 0.4, y, 0.35), (s * 0.7, y, 0.35), 0.35, 0.35, "wood", sides=5, shade=0.7)
    p.stick((0, -1.2, 0.95), (0, 1.6, 1.15), 0.42, 0.28, "ironwork", sides=6)
    p.stick((0, 1.5, 1.14), (0, 1.8, 1.16), 0.36, 0.36, "ironwork", sides=6)
    b.add(p, at, turn, size)


# --- houses ---------------------------------------------------------------------------------------


def house_english(root):
    b = Block(1)
    b.box((0, 0, 0.4), (12.6, 9.2, 0.8), "stone", 0.9)
    b.box((0, 0, 4.0), (12, 8.6, 7.0), "brick")
    for z in (3.9, 7.4):
        b.box((0, 0, z), (12.35, 8.95, 0.36), "wall", 0.95)
    gable(b, (0, 0, 7.5), (10.8, 8.6), 4.2, "shingle", wall="brick")
    for s in SIDES:  # stepped gable ends
        for i, (w, z) in enumerate(((8.8, 0.0), (6.4, 1.3), (4.0, 2.6), (1.7, 3.9))):
            b.box((s * 6.1, 0, 7.4 + z + 0.7), (0.7, w, 1.5), "brick", 0.96 - i * 0.01)
            b.box((s * 6.1, 0, 7.4 + z + 1.5), (0.95, w + 0.2, 0.22), "wall")
        chimney(b, (s * 4.9, -0.9, 9.6), 4.6)
    opening(b, (0, 4.3, 2.0), 0, 1.7, 2.8, "door", "wall", sill=False)
    b.box((0, 4.9, 0.3), (2.6, 1.4, 0.6), "stone")
    gable(b, (0, 4.6, 3.7), (2.4, 1.6), 0.8, "slate", over=0.25, turn=90, courses=1, thick=0.25)
    for x in (-4.1, 4.1):
        opening(b, (x, 4.3, 2.3), 0, 1.4, 1.8, shutters="shutter", frame="wall")
        opening(b, (x, -4.3, 2.3), 180, 1.4, 1.8, frame="wall")
    for x in (-4.1, 0, 4.1):
        opening(b, (x, 4.3, 5.7), 0, 1.4, 1.7, shutters="shutter", frame="wall")
        opening(b, (x, -4.3, 5.7), 180, 1.4, 1.7, frame="wall")
    for s in SIDES:
        opening(b, (s * 6, 2.2, 5.7), -90 * s, 1.2, 1.6, frame="wall")
        opening(b, (s * 6, -2.2, 2.3), -90 * s, 1.2, 1.6, frame="wall")
    for side in SIDES:
        for i in range(10):
            b.box((side * 5.82, 4.18, 0.94 + 0.65 * i), (0.5 + 0.36 * (i % 2), 0.48, 0.6), "stone")
        x = side * 2.5
        b.box((x, 2.8, 9.1), (1.8, 2.1, 1.6), "wall")
        gable(b, (x, 2.8, 9.9), (2.2, 1.8), 1.05, "shingle", turn=90, over=0.25)
        opening(b, (x, 3.85, 9.1), 0, 1, 1.22, frame="timber")
    awning(b, (3.8, 4.3, 3.66), (3.65, 1.65), 0.63, "cloth_red")
    b.build("House", root, wobble=0.05)


def house_spanish(root):
    b = Block(2)
    b.box((0, 0, 3.4), (13, 9, 6.8), "wall", bevel=0.25)
    b.box((0, 0, 0.45), (13.2, 9.2, 0.9), "plaster", 0.85)
    gable(b, (0, 0, 6.7), (13, 9), 2.6, "roof", over=0.9, hip=0.75, thick=0.45, courses=4)
    # A lower wing with an arcade, and a balcony on the main floor.
    for x in (-5.4, -2.6, 0.2, 3.0, 5.8):
        b.box((x, 6.3, 1.55), (0.6, 0.6, 3.1), "wall")
    for x0, x1 in ((-5.4, -2.6), (-2.6, 0.2), (0.2, 3.0), (3.0, 5.8)):
        for j in range(10):
            a, c = (math.pi * k / 10 for k in (j, j + 1))
            def voussoir(t, radius):
                return ((x0 + x1) / 2 + radius * math.cos(t), 6.0, 2.0 + radius * math.sin(t))
            b.solid(slab([voussoir(a, 1.08), voussoir(c, 1.08), voussoir(c, 1.4), voussoir(a, 1.4)], (0, 0.63, 0)), "wall", b.vary())
    for x in (-5.4, -2.6, 0.2, 3, 5.8):
        for z in (0.25, 2.03):
            b.box((x, 6.3, z), (0.84, 0.86, 0.32), "plaster")
    for x in (-4, 0, 4):
        b.box((x, 5.12, 4.5), (3.1, 1.4, 0.2), "timber")
        rail(b, [(x - 1.42, 4.5, 4.6), (x - 1.42, 5.7, 4.6), (x + 1.42, 5.7, 4.6), (x + 1.42, 4.5, 4.6)], 0.84, 13)
        if not craft.PLAIN:
            card(b, "vine", (x, 5.87, 4.13), (0, 0, 1.4), (2, 0, 0))
    p = Block(7)
    p.random = b.random
    for i in range(3):  # lean-to tiles
        y0, y1 = lerp(7.1, 4.4, i / 3), lerp(7.1, 4.4, (i + 1) / 3)
        p.box((0.2, (y0 + y1) / 2, 3.45 + i * 0.32), (12.4, 1.05, 0.34), "roof", b.vary(0.05), tilt=-16)
    b.add(p)
    opening(b, (-1.2, 4.5, 1.6), 0, 1.8, 2.9, "door", "wood", arch=True, sill=False)
    for x in (-4.4, 3.2):
        opening(b, (x, 4.5, 1.8), 0, 1.3, 1.7, "dark", "wood")
    for x in (-4.0, 0, 4.0):
        opening(b, (x, 4.5, 5.4), 0, 1.3, 1.5, "dark", "wood", shutters="cloth_blue")
        opening(b, (x, -4.5, 4.4), 180, 1.3, 1.9, "dark", "wood", shutters="cloth_blue")
    for s in SIDES:
        for y in (-2, 2):
            opening(b, (s * 6.5, y, 4.4), -90 * s, 1.3, 1.9, "dark", "wood", shutters="cloth_blue")
    b.box((4.6, -2.2, 9.0), (1.2, 1.2, 2.2), "wall")
    b.box((4.6, -2.2, 10.2), (1.6, 1.6, 0.3), "roof")
    b.build("House", root)


def house_french(root):
    b = Block(3)
    b.box((0, 0, 0.5), (12, 9.4, 1.0), "stone", 0.88)
    b.box((0, 0, 3.6), (10, 7.4, 5.4), "plaster")
    # Half-timbering.
    for x in (-5, -2.5, 0, 2.5, 5):
        for y in (3.72, -3.72):
            b.box((x, y, 3.6), (0.34, 0.2, 5.4), "timber")
    for y in (3.72, -3.72):
        for z in (1.15, 3.7, 6.2):
            b.box((0, y, z), (10.3, 0.24, 0.34), "timber")
    for s in SIDES:
        for y in (-3.7, 0, 3.7):
            b.box((s * 5.02, y, 3.6), (0.2, 0.34, 5.4), "timber")
        b.box((s * 5.02, 0, 3.7), (0.22, 7.6, 0.34), "timber")
        opening(b, (s * 5, 1.9, 2.4), -90 * s, 1.2, 1.7, "dark", "timber", shutters="cloth_blue")
    # The gallery: a deep porch on posts under a kicked-out roof.
    for x in (-5.8, -2.9, 0, 2.9, 5.8):
        b.box((x, 6.1, 2.9), (0.36, 0.36, 5.0), "timber")
    b.box((0, 5.2, 0.55), (12.6, 3.0, 1.1), "wood")
    for x0, x1 in ((-5.8, -2.9), (-2.9, 0), (2.9, 5.8)):
        rail(b, [(x0, 6.1, 1.1), (x1, 6.1, 1.1)], 1.1, 5, "wood")
    for i in range(3):
        b.box((1.45, 7.0 + i * 0.4, 0.75 - i * 0.28), (2.4, 0.5, 0.3), "wood", 0.92)
    d = 3.7
    for side, reach in ((1, 3.4), (-1, 1.4)):  # low skirt of the roof
        y0, y1 = side * (d + reach), side * (d - 0.6)
        b.solid(slab([(-6.9, y0, 5.3), (6.9, y0, 5.3), (6.0, y1, 6.9), (-6.0, y1, 6.9)], (0, 0, 0.3)), "slate", 0.94)
    gable(b, (0, 0, 6.4), (10.6, 7.0), 6.2, "slate", over=0.5, hip=0.32, thick=0.4, courses=4)
    for x in (-2.6, 2.6):  # dormers
        b.box((x, 2.1, 8.6), (1.6, 2.2, 1.9), "plaster")
        gable(b, (x, 2.1, 9.5), (2.2, 1.7), 1.2, "slate", over=0.3, turn=90, courses=1, thick=0.25, wall="plaster")
        opening(b, (x, 3.2, 8.7), 0, 0.9, 1.2, "glass", "timber")
    opening(b, (1.3, 3.8, 2.6), 0, 1.6, 2.8, "door", "timber", sill=False)
    for x in (-3.7, -1.25, 3.7):
        opening(b, (x, 3.8, 2.8), 0, 0.95, 1.8, "dark", "timber", shutters="cloth_blue")
    for x in (-3.7, 0, 3.7):
        opening(b, (x, -3.8, 2.8), 180, 1.0, 1.8, "dark", "timber", shutters="cloth_blue")
    chimney(b, (3.6, -1.2, 9.4), 4.2, "stone")
    b.build("House", root)


def shack(root):
    b = Block(4)
    b.box((0, 0, 1.3), (8.6, 6.8, 0.4), "wood")
    for x in (-3.8, 0, 3.8):
        for y in (-3, 3):
            b.stick((x * 1.03, y * 1.03, -0.6), (x, y, 1.3), 0.26, 0.24, "timber", sides=5)
    n = 9
    for i in range(n):  # uneven boards
        x = lerp(-3.3, 3.3, i / (n - 1))
        for y, s in ((2.2, 1), (-2.6, -1)):
            if s > 0 and 3 <= i <= 4:
                continue
            h = 3.1 + b.random.random() * 0.25
            b.box((x, y, 1.4 + h / 2), (0.78, 0.22, h), "wood", b.vary(0.13))
    for s in SIDES:
        for i in range(6):
            y = lerp(-2.3, 1.9, i / 5)
            h = 2.8 + (1 - abs(y + 0.2) / 2.5) * 2.0
            b.box((s * 3.6, y, 1.4 + h / 2), (0.22, 0.8, h), "wood", b.vary(0.13))
    b.box((-0.85, 1.9, 2.6), (1.6, 0.1, 2.6), "dark")
    gable(b, (0, -0.2, 4.3), (7.4, 5.0), 2.9, "thatch", over=1.0, thick=0.65, courses=3, wall="wood")
    for x in (-3.6, 3.6):
        b.stick((x, 3.2, 1.4), (x, 3.0, 4.0), 0.15, 0.13, "timber", sides=5)
    b.box((2.2, 2.4, 3.2), (1.3, 0.2, 1.1), "dark")
    b.box((2.2, 2.75, 3.9), (1.6, 0.9, 0.12), "wood", 0.85, tilt=-28)
    awning(b, (0.6, 3.0, 4.1), (5.4, 2.0), 0.7, "cloth_red", 5, 0)
    for i in range(4):
        b.box((-0.85, 3.6 + i * 0.42, 1.15 - i * 0.32), (1.7, 0.44, 0.22), "wood", 0.88)
    barrel(b, (3.0, 4.7, 0), 1.25, "wood")
    crate(b, (-3.4, 4.8, 0), 1.3, 20)
    if not craft.PLAIN:
        card(b, "net", (-2.6, 3.25, 1), (0, 0, 2.85), (2.3, 0, 0))
    for j in range(24):
        x = -4.5 + j * 0.39
        b.stick((x, 3.16, 3.45), (x + 0.14, 3.62, b.random.uniform(2.63, 3.1)), 0.18, 0.06, "thatch", 4)
    b.build("Shack", root, wobble=0.14)


def tavern(root):
    b = Block(5)
    b.box((0, 0, 0.35), (14.4, 10.4, 0.7), "stone", 0.9)
    b.box((0, 0, 2.4), (13.4, 9.0, 4.0), "stone")
    b.box((0, 0.3, 6.0), (14.2, 10.0, 3.6), "wall")
    for x in (-7.05, -4.2, -1.4, 1.4, 4.2, 7.05):
        for y in (5.32, -4.72):
            b.box((x, y, 6.0), (0.36, 0.22, 3.6), "timber")
    for y in (5.34, -4.74):
        for z in (4.3, 7.7):
            b.box((0, y, z), (14.5, 0.3, 0.42), "timber")
    for x0, x1 in ((-7.05, -4.2), (7.05, 4.2)):
        beam(b, (x0, 5.32, 4.4), (x1, 5.32, 7.6), 0.28)
    for s in SIDES:
        for z in (4.3, 7.7):
            b.box((s * 7.1, 0.3, z), (0.3, 10.2, 0.42), "timber")
        for y in (-2.6, 0.3, 3.2):
            b.box((s * 7.1, y, 6), (0.22, 0.34, 3.6), "timber")
        opening(b, (s * 7.1, 1.8, 6.1), -90 * s, 1.3, 1.5, frame="timber")
    gable(b, (0, 0.3, 7.8), (14.2, 10.0), 4.8, "roof", over=0.8, thick=0.45, courses=4, wall="wall")
    chimney(b, (-5.2, -1.4, 10.0), 5.0, "stone", 1.5)
    opening(b, (0, 4.5, 2.2), 0, 2.2, 3.0, "door", "timber", arch=True, sill=False)
    for x in (-4.4, 4.4):
        opening(b, (x, 4.5, 2.5), 0, 2.4, 1.7, frame="timber")
        opening(b, (x, -4.5, 2.5), 180, 2.0, 1.5, frame="timber")
    for x in (-2.8, 0, 2.8):
        opening(b, (x, 5.3, 6.1), 0, 1.3, 1.6, frame="timber")
    # The sign: a gilded mug on a bracket.
    beam(b, (3.0, 5.3, 4.9), (3.0, 7.9, 4.9), 0.24)
    beam(b, (3.0, 5.3, 4.1), (3.0, 6.7, 4.8), 0.18)
    b.box((3.0, 7.1, 3.8), (0.22, 1.7, 1.5), "cloth_red")
    b.lathe((3.0, 7.1, 3.25), [(0.38, 0), (0.34, 0.9)], "gold", sides=7)
    b.box((3.0, 7.62, 3.75), (0.2, 0.3, 0.5), "gold")
    for x, y in ((-5.2, 6.6), (-6.3, 6.5), (-5.7, 7.4)):
        barrel(b, (x, y, 0), 1.35, "wood")
    b.box((5.6, 7.0, 1.1), (2.6, 1.3, 0.2), "wood")
    for x in (4.7, 6.5):
        b.box((x, 7.0, 0.5), (0.24, 1.1, 1.0), "wood", 0.8)
    b.build("Tavern", root)


def warehouse(root):
    b = Block(6)
    b.box((0, 0, 0.5), (18.6, 12.6, 1.0), "stone", 0.88)
    b.box((0, 0, 4.5), (17.6, 11.6, 7.2), "wood")
    for i in range(12):
        x = lerp(-8.3, 8.3, i / 11)
        for y in (5.86, -5.86):
            b.box((x, y, 4.5), (0.3, 0.16, 7.2), "timber", 0.95)
    for s in SIDES:
        for i in range(7):
            b.box((s * 8.86, lerp(-5.3, 5.3, i / 6), 4.5), (0.16, 0.3, 7.2), "timber", 0.95)
    gable(b, (0, 0, 8.0), (17.6, 11.6), 4.6, "roof", over=0.9, thick=0.45, courses=4, wall="wood")
    # Tall doors and a hoist loft on the front.
    for x in (-4.6, 4.6):
        b.box((x, 5.9, 3.1), (4.2, 0.3, 4.4), "door")
        for s in SIDES:
            beam(b, (x + s * 0.1, 6.08, 1.1), (x + s * 1.95, 6.08, 5.1), 0.24, "wood")
        b.box((x, 5.95, 5.5), (5.0, 0.4, 0.4), "timber")
    b.box((0, 5.6, 9.6), (4.0, 3.0, 4.4), "wood", 0.95)
    gable(b, (0, 5.4, 11.8), (3.6, 4.0), 1.8, "roof", over=0.5, turn=90, courses=2, wall="wood")
    b.box((0, 7.15, 9.4), (2.2, 0.2, 2.6), "dark")
    beam(b, (0, 6.6, 12.1), (0, 9.4, 12.1), 0.34)
    b.stick((0, 9.1, 12.0), (0, 9.1, 8.2), 0.07, 0.07, "dark", sides=4)
    crate(b, (0, 9.1, 6.7), 1.5, 18)
    for x, y, s, t in ((-8.0, 7.9, 1.7, 5), (-6.2, 8.1, 1.4, -12), (-7.4, 7.9, 1.2, 25), (8.0, 7.7, 1.6, 8)):
        crate(b, (x, y, 1.7 if s == 1.2 else 0), s, t)
    for x, y in ((6.3, 8.2), (5.2, 7.9)):
        barrel(b, (x, y, 0), 1.35, "wood")
    b.build("Warehouse", root)


def governor_house(root):
    b = Block(7)
    b.box((0, 0, 0.6), (25, 13.4, 1.2), "stone", 0.92)
    b.box((0, 0, 5.4), (21, 11, 8.6), "wall")
    for s in SIDES:
        b.box((s * 9.2, 0.6, 5.4), (5.2, 12.6, 8.6), "wall")
        for y in (-5.7, 6.9):
            for x in (6.7, 11.7):
                b.box((s * x, y, 5.4), (0.7, 0.3, 8.6), "stone")
        pyramid(b, (s * 9.2, 0.6, 9.7), (5.2, 12.6), 4.0, "roof", 0.8, 3)
        for z in (3.4, 7.4):
            opening(b, (s * 9.2, 6.9, z), 0, 1.7, 2.2, frame="stone", shutters="shutter")
            for y in (-3, 0.6, 4.2):
                opening(b, (s * 11.8, y, z), -90 * s, 1.4, 2.0, frame="stone")
    gable(b, (0, 0, 9.7), (15, 11), 3.6, "roof", over=0.7, thick=0.45, courses=4, wall="roof")
    # A pillared porch with a pediment.
    b.box((0, 7.4, 0.6), (11.4, 4.6, 1.2), "stone")
    for i in range(3):
        b.box((0, 9.9 + i * 0.5, 0.75 - i * 0.28), (7, 0.6, 0.3 + 0.02), "stone", 0.95)
    for x in (-4.6, -1.7, 1.7, 4.6):
        b.lathe((x, 8.8, 1.2), [(0.7, 0), (0.7, 0.4), (0.5, 0.5), (0.42, 6.6), (0.7, 6.9), (0.7, 7.3)], "wall", sides=8)
    b.box((0, 7.5, 8.85), (11.6, 4.2, 0.8), "wall", 0.98)
    gable(b, (0, 7.5, 9.25), (4.2, 10.4), 2.6, "roof", over=0.6, turn=90, courses=3)
    b.lathe((0, 9.72, 10.2), [(0.75, 0)] * 0 + [(0.1, -0.7), (0.8, 0), (0.1, 0.7)], "gold", sides=8, squash=(1, 0.25))
    opening(b, (0, 5.5, 3.0), 0, 2.3, 3.6, "door", "stone", arch=True, sill=False)
    opening(b, (0, 5.5, 7.2), 0, 1.8, 2.2, frame="stone", arch=True)
    for x in (-4.0, 4.0):
        for z in (3.4, 7.2):
            opening(b, (x, 5.5, z), 0, 1.5, 2.1, frame="stone", shutters="shutter")
    for x in (-5, -1.7, 1.7, 5):
        for z in (3.4, 7.4):
            opening(b, (x, -5.5, z), 180, 1.4, 2.0, frame="stone")
    # A little cupola on the ridge.
    b.lathe((0, 0, 12.8), [(1.7, 0), (1.7, 1.0), (1.3, 1.0), (1.3, 3.0)], "wall", sides=8)
    b.lathe((0, 0, 15.8), [(1.9, 0), (1.5, 0.9), (0.8, 1.5), (0.1, 2.0)], "shutter", sides=8)
    b.build("House", root)
    flagstaff(root, (0, 0, 17.4), 7.5)


# --- churches -------------------------------------------------------------------------------------


def church_english(root):
    b = Block(8)
    b.box((0, -5.5, 0.4), (13, 21, 0.8), "stone", 0.85)
    b.box((0, -5.5, 4.6), (11, 19, 7.8), "stone")
    gable(b, (0, -5.5, 8.4), (19, 11), 5.4, "slate", over=0.6, turn=90, thick=0.45, courses=4, wall="stone")
    for s in SIDES:
        for y in (-13, -9, -5, -1):
            b.box((s * 5.9, y, 3.4), (1.0, 1.1, 6.6), "stone", 0.9, taper=0.8)
        for y in (-11, -7, -3):
            opening(b, (s * 5.5, y, 4.8), -90 * s, 1.7, 4.0, frame="wall", arch=True)
    opening(b, (0, -15, 5.4), 180, 3.2, 5.6, frame="wall", arch=True)
    # The square tower with battlements and corner pinnacles.
    b.box((0, 7.0, 0.5), (9.4, 9.4, 1.0), "stone", 0.85)
    b.box((0, 7.0, 13.5), (8, 8, 27), "stone", 1.0, taper=0.95)
    for z in (9.5, 18.5, 26.6):
        w = lerp(8, 7.6, z / 27) + 0.6
        b.box((0, 7.0, z), (w, w, 0.5), "wall")
    for sx in SIDES:
        for sy in SIDES:
            b.box((sx * 3.9, 7 + sy * 3.9, 12.8), (1.5, 1.5, 25.6), "stone", 0.93, taper=0.75)
            b.box((sx * 3.6, 7 + sy * 3.6, 28.4), (1.3, 1.3, 3.2), "stone")
            pyramid(b, (sx * 3.6, 7 + sy * 3.6, 30.0), (1.3, 1.3), 3.0, "slate", 0.2, 1)
    battlements(b, [(3.6, 10.6, 26.8), (-3.6, 10.6, 26.8), (-3.6, 3.4, 26.8), (3.6, 3.4, 26.8), (3.6, 10.6, 26.8)], 1.6, 0.6, gap=1.0, tooth=1.2)
    for turn in (0, 90, 180, 270):
        c = Matrix.Rotation(math.radians(turn), 3, "Z") @ Vector((0, 3.83, 0))
        opening(b, (c.x, 7 + c.y, 22.4), turn, 2.4, 4.4, "dark", "wall", arch=True)
        if turn != 180:
            p = Block(5)
            p.stick((0, -0.02, 0), (0, 0.25, 0), 1.45, 1.45, "wall", sides=10)
            p.box((0, 0.3, 0.45), (0.2, 0.1, 1.0), "dark")
            p.box((0.3, 0.3, 0), (0.75, 0.1, 0.2), "dark")
            b.add(p, (c.x * 1.015, 7 + c.y * 1.015, 14.8), turn)
    opening(b, (0, 11, 3.0), 0, 2.6, 4.6, "door", "wall", arch=True, sill=False)
    b.stick((0, 7, 27), (0, 7, 34.5), 0.16, 0.1, "wood", sides=5)
    b.box((0, 7.7, 33.8), (0.12, 1.6, 0.7), "gold")
    b.build("Church", root)


def bell_tower(b, x, y, high, wide=6.0):
    b.box((x, y, high / 2), (wide, wide, high), "wall")
    b.box((x, y, high * 0.5), (wide + 0.6, wide + 0.6, 0.5), "plaster")
    b.box((x, y, high), (wide + 0.9, wide + 0.9, 0.6), "plaster")
    for sx in SIDES:
        for sy in SIDES:
            b.box((x + sx * (wide / 2 - 0.55), y + sy * (wide / 2 - 0.55), high + 2.9), (1.1, 1.1, 5.4), "wall")
    b.stick((x - wide / 2, y, high + 4.4), (x + wide / 2, y, high + 4.4), 0.2, 0.2, "timber", sides=4)
    b.lathe((x, y, high + 1.9), [(1.6, 0), (1.15, 0.6), (0.9, 2.0), (0.3, 2.5)], "gold", sides=8)
    b.box((x, y, high + 5.6), (wide + 0.8, wide + 0.8, 0.6), "plaster")
    b.lathe((x, y, high + 5.9), [(wide * 0.5, 0), (wide * 0.48, 1.2), (wide * 0.36, 2.5), (wide * 0.17, 3.3), (0.1, 3.7)], "roof", sides=8, per_side=0.05)
    cross(b, (x, y, high + 9.3), 2.6)


def church_spanish(root):
    b = Block(9)
    b.box((0, -3, 0.5), (22, 30, 1.0), "stone", 0.92)
    b.box((0, -4, 6.0), (13, 25, 11), "wall")
    for s in SIDES:
        b.box((s * 8.0, -5, 3.6), (4.6, 21, 6.2), "wall", 0.98)
        b.solid(slab([(s * 10.6, -15.8, 6.5), (s * 10.6, 5.6, 6.5), (s * 6.3, 5.6, 8.6), (s * 6.3, -15.8, 8.6)], (0, 0, 0.45)), "roof")
        for y in (-13, -9, -5, -1):
            opening(b, (s * 10.3, y, 4.0), -90 * s, 1.4, 2.6, "dark", "plaster", arch=True)
            opening(b, (s * 6.5, y, 9.9), -90 * s, 1.1, 1.4, "dark", "plaster")
    gable(b, (0, -4, 11.4), (25, 13), 3.0, "roof", over=0.6, turn=90, thick=0.45, courses=4)
    # The dome over the crossing.
    b.lathe((0, -9.5, 12.4), [(5.4, 0), (5.4, 3.6), (5.9, 3.8), (5.9, 4.3)], "wall", sides=10)
    for i in range(10):
        t = i * 36 + 18
        r = Matrix.Rotation(math.radians(t), 3, "Z") @ Vector((0, 5.15, 0))
        opening(b, (r.x, -9.5 + r.y, 14.4), t, 1.0, 1.9, "dark", "plaster", sill=False)
    b.lathe((0, -9.5, 16.7), [(5.5, 0), (5.3, 1.6), (4.5, 3.4), (3.0, 4.9), (1.2, 5.7)], "cloth_yellow", sides=10, per_side=0.06)
    b.lathe((0, -9.5, 22.2), [(1.2, 0), (1.2, 1.8), (1.6, 1.9), (0.2, 3.3)], "wall", sides=8)
    cross(b, (0, -9.5, 25.3), 2.6)
    # The front: curling gable between twin bell towers.
    front = [(-4.6, 9.4, 1), (4.6, 9.4, 1), (4.6, 9.4, 13), (3.7, 9.4, 14.4), (2.4, 9.4, 14.8), (2.0, 9.4, 16.6), (0, 9.4, 18.0),
             (-2.0, 9.4, 16.6), (-2.4, 9.4, 14.8), (-3.7, 9.4, 14.4), (-4.6, 9.4, 13)]
    b.solid(slab(front, (0, -1.6, 0)), "wall")
    b.box((0, 9.5, 11.6), (9.4, 0.5, 0.5), "plaster")
    b.stick((0, 9.35, 9.0), (0, 9.65, 9.0), 1.5, 1.5, "glass", sides=10)
    b.stick((0, 9.3, 9.0), (0, 9.55, 9.0), 1.9, 1.9, "plaster", sides=10)
    opening(b, (0, 9.4, 3.6), 0, 3.2, 5.2, "door", "plaster", arch=True, sill=False)
    opening(b, (0, 9.4, 14.3), 0, 1.1, 1.8, "dark", "plaster", arch=True, sill=False)
    cross(b, (0, 8.7, 17.9), 2.0)
    for s in SIDES:
        bell_tower(b, s * 7.6, 7.6, 21)
        for z in (5, 15):
            opening(b, (s * 7.6, 10.6, z), 0, 1.2, 2.2, "dark", "plaster", arch=True)
    for i in range(3):
        b.box((0, 11.0 + i * 0.7, 0.8 - i * 0.3), (9, 1.0, 0.36), "stone", 0.96)
    b.build("Church", root)


def chapel_french(root):
    b = Block(10)
    b.box((0, -2, 0.4), (11, 19, 0.8), "stone", 0.88)
    b.box((0, -2, 3.8), (9, 17, 6.4), "plaster")
    gable(b, (0, -2, 6.9), (17, 9), 7.0, "slate", over=0.7, turn=90, thick=0.45, courses=5, wall="plaster")
    for s in SIDES:
        for y in (-9.6, -5.8, -2, 1.8, 5.6):
            b.box((s * 4.6, y, 3.1), (0.5, 0.6, 5.4), "stone")
        for y in (-7.7, -3.9, -0.1, 3.7):
            opening(b, (s * 4.5, y, 4.0), -90 * s, 1.2, 3.0, frame="stone", arch=True)
    # The steeple rides on the front of the ridge.
    b.box((0, 4.6, 9.8), (4.6, 4.6, 12.4), "plaster")
    for sx in SIDES:
        for sy in SIDES:
            b.box((sx * 2.2, 4.6 + sy * 2.2, 9.6), (0.6, 0.6, 12.8), "timber")
    for z in (12.2, 16.0):
        b.box((0, 4.6, z), (5.2, 5.2, 0.45), "timber")
    for turn in (0, 90, 180, 270):
        c = Matrix.Rotation(math.radians(turn), 3, "Z") @ Vector((0, 2.3, 0))
        opening(b, (c.x, 4.6 + c.y, 14.0), turn, 1.7, 2.6, "dark", "timber", sill=False)
    pyramid(b, (0, 4.6, 16.2), (4.6, 4.6), 15.0, "slate", 0.7, 5, flare=0.32)
    cross(b, (0, 4.6, 31.0), 2.8)
    opening(b, (0, 6.9, 2.7), 0, 2.2, 4.0, "door", "stone", arch=True, sill=False)
    b.stick((0, 6.85, 8.0), (0, 7.15, 8.0), 1.3, 1.3, "stone", sides=9)
    b.stick((0, 6.9, 8.0), (0, 7.25, 8.0), 1.0, 1.0, "glass", sides=9)
    b.build("Chapel", root)


# --- forts and lights -----------------------------------------------------------------------------


def fort_star(root):
    """Four arrow-headed bastions: 62 m across the walls and 84 m from point to point."""
    b = Block(11)
    inner, shoulder, tip = 17.0, 24.5, 35.0

    def outline(shrink, z):
        points = []
        for i in range(4):
            t = math.radians(45 + 90 * i)
            for a, r in ((-29, inner * 1.22), (-24, shoulder), (0, tip), (24, shoulder), (29, inner * 1.22)):
                points.append(Vector((math.cos(t + math.radians(a)) * (r - shrink), math.sin(t + math.radians(a)) * (r - shrink), z)))
        return points
    levels = [(-1.4, -1.5, 0.78), (-0.5, 1.6, 0.86), (0.4, 4.6, 0.94), (1.3, 7.4, 1.0)]
    for (s0, z0, k0), (s1, z1, _) in zip(levels, levels[1:]):
        a, c = outline(s0, z0), outline(s1, z1)
        for i in range(len(a)):
            j = (i + 1) % len(a)
            b.face([a[i], a[j], c[j], c[i]], "stone", k0 * b.vary(0.05), out=a[i] + a[j])
    # A rounded cordon, then the parapet with openings for guns.
    ring = outline(1.1, 7.4)
    b.sweep(ring + ring[:1], 0.8, 0.55, "wall", 0.95, caps=False)
    walk = outline(1.2, 7.4)
    b.face(walk, "stone", 0.86, out=(0, 0, 1))
    top = outline(1.9, 7.6)
    battlements(b, top + top[:1], 1.9, 1.3, gap=2.0, tooth=3.6)
    for i in range(4):
        t = 45 + 90 * i
        for a in (-13, 13):
            r = math.radians(t + a)
            cannon(b, (math.cos(r) * 24.6, math.sin(r) * 24.6, 7.4), t + a * 2.4 - 90, 1.5)
        # Sentry box on each point.
        r = math.radians(t)
        c = (math.cos(r) * 33.0, math.sin(r) * 33.0)
        b.lathe((*c, 5.4), [(0.5, 0), (1.5, 1.6), (1.5, 5.2)], "wall", sides=6)
        b.lathe((*c, 10.6), [(1.9, 0), (0.1, 1.9)], "roof", sides=6)
    # The yard: barracks round three sides and a keep.
    for x, y, w, d in ((-12.0, 0, 6, 15), (12.0, 0, 6, 15)):
        b.box((x, y, 9.8), (w, d, 5), "wall")
        gable(b, (x, y, 12.2), (d, w), 2.6, "roof", over=0.5, turn=90, courses=3)
        for yy in (-5, 0, 5):
            opening(b, (x - math.copysign(w / 2, x), yy, 9.7), 90 if x > 0 else -90, 1.3, 2.0, "dark", "stone")
    b.box((0, -8, 12.4), (11, 9, 10), "stone")
    b.box((0, -8, 17.6), (12, 10, 0.7), "wall", 0.95)
    battlements(b, [(5.5, -3.5, 17.9), (-5.5, -3.5, 17.9), (-5.5, -12.5, 17.9), (5.5, -12.5, 17.9), (5.5, -3.5, 17.9)], 1.4, 0.8, gap=1.2, tooth=1.5)
    for x in (-3, 3):
        opening(b, (x, -3.5, 14.6), 0, 1.3, 2.2, "dark", "wall", arch=True)
    opening(b, (0, -3.5, 9.6), 0, 2.4, 4.0, "door", "wall", arch=True, sill=False)
    # The gate, facing the sea.
    b.box((0, 18.0, 4.8), (9, 4.4, 11.6), "stone", 0.98)
    b.box((0, 18.0, 10.8), (9.8, 5.2, 0.6), "wall")
    gable(b, (0, 18.0, 11.1), (9, 4.4), 2.4, "roof", over=0.5, courses=2)
    opening(b, (0, 20.2, 2.8), 0, 3.6, 5.4, "door", "wall", arch=True, sill=False)
    b.box((0, 24.0, 0.35), (4.4, 8.4, 0.5), "wood")
    b.box((0, 2, 7.44), (17.6, 22, 0.12), "cobble")
    for i in range(16):
        b.box((6.8, -2 + 0.45 * i, 12.1 - 0.3 * i), (2.3, 0.54, 0.42), "stone")
    for x in (-6.5, -4.9):
        barrel(b, (x, 3, 7.5), 1.4)
        crate(b, (x, 5, 7.5), 1.52)
    for x in (-23.3, 23.3):
        for y in (-23.3, 23.3):
            for a in range(0, 360, 60):
                t = math.radians(a)
                b.box((x - math.sin(t) * 1.32, y + math.cos(t) * 1.32, 9.45), (0.38, 0.12, 1.22), "dark", turn=a)
    big = Block(1).add(b, scale=1.2)
    big.build("Fort", root)
    flagstaff(root, (0, -9.6, 21.3), 14.0, 5.0, 3.0)


def rock_shelf(b, rings, sides, seed_squash=(1, 1), paint="rock"):
    """A craggy base: stacked rings of unequal stone."""
    made = []
    for r, z, rough in rings:
        made.append([Vector((math.cos(t) * r * (1 + (b.random.random() - 0.5) * rough) * seed_squash[0],
                             math.sin(t) * r * (1 + (b.random.random() - 0.5) * rough) * seed_squash[1], z + (b.random.random() - 0.5) * rough * 3))
                     for t in (i * 2 * math.pi / sides for i in range(sides))])
    for a, c in zip(made, made[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            tint = b.vary(0.09)
            b.face([a[i], a[j], c[i]], paint, tint, out=a[i] + a[j])
            b.face([a[j], c[j], c[i]], paint, tint * 0.93, out=a[i] + a[j])
    b.face(made[-1], paint, 1.0, out=(0, 0, 1))
    return made


def fort_round(root):
    b = Block(12)
    rock_shelf(b, [(20, -2.5, 0.2), (18.5, 2, 0.24), (15.5, 6, 0.2), (12.5, 9.2, 0.1)], 13)
    b.lathe((0, 0, 8.6), [(10.6, 0), (9.6, 6.5), (9.2, 9.6)], "stone", sides=12, per_side=0.05)
    b.lathe((0, 0, 18.0), [(9.2, 0), (10.4, 0.8), (10.4, 1.4)], "wall", sides=12)
    ring = [Vector((math.cos(t) * 9.7, math.sin(t) * 9.7, 19.4)) for t in (i * math.pi / 6 + math.pi / 12 for i in range(13))]
    battlements(b, ring, 1.7, 1.0, gap=1.7, tooth=2.8)
    for i in range(5):
        t = i * 60 - 30
        r = math.radians(t)
        cannon(b, (math.cos(r) * 7.2, math.sin(r) * 7.2, 19.4), t - 90, 1.35)
    b.lathe((0, 0, 19.2), [(3.8, 0), (3.5, 5.0)], "stone", sides=8, per_side=0.05)
    b.lathe((0, 0, 24.2), [(4.5, 0), (0.2, 4.0)], "roof", sides=8, per_side=0.06)
    for t in (0, 55, -55, 180):
        c = Matrix.Rotation(math.radians(t), 3, "Z") @ Vector((0, 9.62, 0))
        opening(b, (c.x, c.y, 14.6), t, 1.2, 1.9, "dark", "wall")
    c = Matrix.Rotation(math.radians(0), 3, "Z") @ Vector((0, 10.1, 0))
    opening(b, (c.x, c.y, 10.9), 0, 2.0, 3.2, "door", "wall", arch=True, sill=False)
    slope = [(10, 9.3), (12.5, 9.2), (15.5, 6.0), (18.5, 2.0), (21, -2.5)]
    for i in range(11):  # steps cut in the rock
        y = 10.9 + i * 0.95
        b.box((0, y, curve(slope, y) - 0.1), (3.2, 1.15, 1.5), "stone", b.vary(0.05))
    for x, y, z, s in ((11.5, 6.5, 6.4, 1.8), (-12, 5.0, 6.2, 2.0), (-10.5, -8, 6.6, 1.6)):
        b.lump((x, y, z), (s, s, s * 0.8), "leaf", 0.2, 1)
    b.build("Fort", root)
    flagstaff(root, (0, 0, 27.6), 8.0)


def lighthouse(root):
    b = Block(13)
    rock_shelf(b, [(11, -2, 0.25), (9.6, 1.4, 0.25), (7.4, 3.6, 0.12)], 11)
    stripes = 6
    for i in range(stripes):
        r0, r1 = lerp(5.0, 3.0, i / stripes), lerp(5.0, 3.0, (i + 1) / stripes)
        b.lathe((0, 0, lerp(3.2, 27, i / stripes)), [(r0, 0), (r1, 23.8 / stripes)], "cloth_red" if i % 2 else "wall", sides=9)
    b.lathe((0, 0, 27), [(3.0, 0), (4.4, 0.9), (4.4, 1.3)], "stone", sides=9)
    ring = [Vector((math.cos(t) * 4.1, math.sin(t) * 4.1, 28.3)) for t in (i * 2 * math.pi / 9 for i in range(10))]
    rail(b, ring, 1.2, 10, "wood")
    b.lathe((0, 0, 28.3), [(2.1, 0), (2.1, 3.6)], "glass", sides=8)
    for i in range(8):
        t = (i + 0.5) * math.pi / 4
        b.stick((math.cos(t) * 2.15, math.sin(t) * 2.15, 28.3), (math.cos(t) * 2.15, math.sin(t) * 2.15, 31.9), 0.16, 0.16, "timber", sides=4)
    b.lathe((0, 0, 31.9), [(3.0, 0), (1.9, 1.6), (0.3, 2.7)], "slate", sides=8)
    b.lathe((0, 0, 34.4), [(0.45, 0), (0.45, 0.6), (0.05, 1.7)], "gold", sides=6)
    opening(b, (0, 4.75, 5.0), 0, 1.6, 2.8, "door", "stone", arch=True, sill=False)
    for z, r in ((12, 4.1), (20, 3.45)):
        opening(b, (0, r, z), 0, 0.9, 1.5, "dark", "stone")
    for i in range(4):
        b.box((0, 5.6 + i * 1.0, 3.35 - max(0, i - 1) * 0.95), (2.4, 1.2, 1.3), "stone", b.vary(0.05))
    b.build("Lighthouse", root)


def windmill(root):
    b = Block(14)
    b.lathe((0, 0, -0.4), [(5.4, 0), (5.2, 1.2)], "stone", sides=9, shade=0.88)
    b.lathe((0, 0, 0.8), [(4.7, 0), (4.0, 6.0), (3.4, 11.6)], "wall", sides=9, per_side=0.03)
    b.lathe((0, 0, 12.2), [(3.9, 0), (3.6, 1.0), (0.3, 5.0)], "thatch", sides=9, per_side=0.06)
    opening(b, (0, 4.5, 2.4), 0, 1.7, 3.0, "door", "wood", arch=True, sill=False)
    for t, z, r in ((90, 6.6, 3.85), (-90, 6.6, 3.85), (180, 6.6, 3.85)):
        c = Matrix.Rotation(math.radians(t), 3, "Z") @ Vector((0, r, 0))
        opening(b, (c.x, c.y, z), t, 1.0, 1.4, "dark", "wood")
    b.stick((0, 2.0, 12.6), (0, 5.4, 12.9), 0.45, 0.4, "timber", sides=6)
    b.build("Mill", root)
    # The arms turn about their own axis.
    sails = Block(15)
    sails.stick((0, -0.3, 0), (0, 0.5, 0), 0.75, 0.6, "timber", sides=6)
    for i in range(4):
        arm = Block(16)
        arm.sweep([(0, 0.1, 0), (0, 0.1, 10.4)], 0.3, 0.3, "timber", up=(0, 1, 0))
        for z in (2.6, 4.5, 6.4, 8.3, 10.2):
            arm.box((1.0, 0.1, z), (2.2, 0.16, 0.18), "wood")
        arm.box((2.05, 0.1, 6.4), (0.16, 0.16, 7.8), "wood")
        for j in range(4):
            z0, z1 = 2.6 + j * 1.9, 4.5 + j * 1.9
            pts = [(0.12, 0.2, z0), (2.0, 0.34, z0), (2.0, 0.34, z1), (0.12, 0.2, z1)]
            arm.face(pts, "wall", 1 - 0.03 * (j % 2), out=(0, 1, 0))
            arm.face([(x, y - 0.05, z) for x, y, z in pts], "wall", 0.85, out=(0, -1, 0))
        sails.add(arm, matrix=Matrix.Rotation(math.radians(90 * i + 22), 4, "Y"))
    sails.build("Arms", root, (0, 5.3, 12.9))


# --- the waterfront -------------------------------------------------------------------------------


def dock(root):
    """Runs 45 m out to sea from its origin; the deck is 2.6 m above the water."""
    b = Block(17)
    z = 2.6
    n = 30
    for i in range(n):
        y = (i + 0.5) * 45 / n
        w = 5.4 + (b.random.random() - 0.5) * 0.4
        b.box(((b.random.random() - 0.5) * 0.2, y, z - 0.14), (w, 45 / n - (0.12 if 0 < i < n - 1 else 0), 0.28), "wood", b.vary(0.12))
    for x in (-2.2, 2.2):
        b.box((x, 22.4, z - 0.5), (0.4, 44.4, 0.45), "timber")
    for i in range(7):
        y = 1.2 + i * 7.1
        for s in SIDES:
            tall = 1.0 if i % 2 else 0.2
            b.stick((s * 2.75, y, -4), (s * 2.6, y, z + tall), 0.42, 0.36, "timber", sides=6)
            if tall > 0.5:
                b.stick((s * 2.6, y, z + 0.55), (s * 2.6, y, z + 0.8), 0.48, 0.48, "wall", sides=6)
        beam(b, (-2.8, y, -0.5), (2.8, y, z - 0.6), 0.24)
    b.box((0, 40.4, z - 0.14), (11, 8.6, 0.3), "wood", 0.95)
    for x in (-5, 5):
        for y in (36.8, 44.2):
            b.stick((x * 1.02, y, -4), (x, y, z + 1.1), 0.46, 0.4, "timber", sides=6)
            b.stick((x, y, z + 0.6), (x, y, z + 0.86), 0.52, 0.52, "wall", sides=6)
    crate(b, (-3.6, 39.0, z), 1.5, 12)
    crate(b, (-3.4, 41.0, z), 1.2, -8)
    crate(b, (-3.7, 39.1, z + 1.5), 1.0, 30)
    barrel(b, (3.6, 42.4, z), 1.25, "wood")
    barrel(b, (4.0, 41.0, z), 1.25, "wood")
    sack(b, (1.9, 14, z), 1.1)
    sack(b, (1.8, 15.2, z), 1.0)
    b.stick((4.6, 38.0, z), (4.6, 38.0, z + 4), 0.16, 0.13, "timber", sides=5)
    beam(b, (4.6, 38.0, z + 3.9), (3.6, 38.0, z + 3.9), 0.14)
    lantern(b, (3.7, 38.0, z + 1.9), 0.9)
    for y in (6, 23, 31):
        barrel(b, (-1.75, y, z), 1.15)
        crate(b, (-1.84, y + 1.4, z), 1.12, 8)
    if not craft.PLAIN:
        card(b, "net", (-2.79, 18.9, 0.32), (0.1, 0, 2.8), (0, 6.4, 0))
        sailor(b, (1.3, 31, z))
        sailor(b, (-1.2, 43, z), "cloth_red")
    b.build("Dock", root, ground=None)


def crane(root):
    b = Block(18)
    b.box((0, 0, 0.5), (6, 6, 1.0), "stone", 0.92)
    b.stick((0, 0, 1), (0, 0, 12), 0.6, 0.45, "timber", sides=6)
    for x, y in ((2.4, 0), (-2.4, 0), (0, -2.4), (0, 2.4)):
        beam(b, (x, y, 1.0), (x * 0.12, y * 0.12, 6.2), 0.36)
    beam(b, (0, -3.4, 8.8), (0, 8.4, 13.2), 0.55)
    beam(b, (0, 0.2, 5.6), (0, 4.8, 11.6), 0.36)
    b.stick((0, 0, 11.9), (0, 8.2, 13.3), 0.06, 0.06, "dark", sides=3)
    b.stick((-0.3, 8.1, 12.9), (0.3, 8.1, 12.9), 0.5, 0.5, "wood", sides=8)
    b.stick((0, 8.5, 12.9), (0, 8.5, 5.8), 0.07, 0.07, "dark", sides=3)
    # A net of cargo on the hook and a treadwheel behind.
    b.lump((0, 8.5, 4.8), (1.4, 1.3, 1.1), "sand", 0.08, 1, 0.9)
    for t in range(4):
        r = t * math.pi / 2 + 0.4
        b.stick((0, 8.5, 6.3), (math.cos(r) * 1.4, 8.5 + math.sin(r) * 1.3, 4.7), 0.06, 0.06, "timber", sides=3)
    for x in (-1.5, 1.5):
        ring = [(x, -3.6 + math.cos(t) * 2.1, 3.4 + math.sin(t) * 2.1) for t in (i * math.pi / 6 for i in range(13))]
        b.sweep(ring, 0.24, 0.3, "wood", up=(1, 0, 0), caps=False)
        for t in range(3):
            r = t * math.pi / 3
            d = Vector((0, math.cos(r) * 2.0, math.sin(r) * 2.0))
            beam(b, Vector((x, -3.6, 3.4)) - d, Vector((x, -3.6, 3.4)) + d, 0.16, "wood", 0.85)
    for i in range(12):
        t = i * math.pi / 6
        b.box((0, -3.6 + math.cos(t) * 1.95, 3.4 + math.sin(t) * 1.95), (3.0, 0.4, 0.14), "wood", 0.9, tilt=math.degrees(t) + 90)
    beam(b, (-2.1, -3.6, 0.4), (-2.1, -3.6, 3.7), 0.36)
    beam(b, (2.1, -3.6, 0.4), (2.1, -3.6, 3.7), 0.36)
    b.stick((-2.2, -3.6, 3.4), (2.2, -3.6, 3.4), 0.2, 0.2, "timber", sides=6)
    b.build("Crane", root)


def small_boat(root):
    b = Block(19)
    hull(b, (0, 0, 0), 7.2, 2.9, gunwale="cloth_blue")
    b.stick((0, 1.0, 0.0), (0, 0.8, 6.8), 0.17, 0.11, "timber", sides=5)
    b.stick((0.12, 0.8, 5.4), (0.3, -2.9, 6.6), 0.1, 0.07, "timber", sides=4)
    # A little spritsail, patched.
    n = 4
    for i in range(n):
        for j in range(n):
            def p(u, v):
                a = Vector((0.1, 0.72, 6.2)).lerp(Vector((0.2, -2.6, 6.3)), u)
                c = Vector((0.1, 0.9, 1.6)).lerp(Vector((0.2, -3.0, 2.0)), u)
                return a.lerp(c, v) + Vector((math.sin(math.pi * u) * math.sin(math.pi * v) * 0.7, 0, 0))
            q = [p(i / n, j / n), p((i + 1) / n, j / n), p((i + 1) / n, (j + 1) / n), p(i / n, (j + 1) / n)]
            paint = "cloth_red" if (i, j) != (1, 2) else "cloth_yellow"
            b.face(q, paint, 1 - 0.05 * (i % 2))
    for s in SIDES:
        b.stick((s * 0.7, -2.4, 0.9), (s * 0.9, 2.3, 1.0), 0.07, 0.07, "wood", sides=4)
    b.build("Boat", root)


def buoy(root):
    b = Block(20)
    b.lathe((0, 0, -0.9), [(0.4, 0), (1.3, 0.7), (1.3, 1.5), (0.7, 2.2)], "cloth_red", sides=8)
    b.lathe((0, 0, -0.1), [(1.36, 0), (1.36, 0.35)], "wall", sides=8)
    for i in range(3):
        t = i * 2 * math.pi / 3
        b.stick((math.cos(t) * 0.6, math.sin(t) * 0.6, 1.2), (0, 0, 3.8), 0.09, 0.07, "timber", sides=4)
    b.lathe((0, 0, 2.1), [(0.5, 0), (0.34, 0.6), (0.1, 0.75)], "gold", sides=6)
    b.face([(0.02, 0, 3.7), (0.02, 0, 5.1), (0.02, -1.7, 4.4)], "cloth_yellow")
    b.stick((0, 0, 3.6), (0, 0, 5.2), 0.07, 0.06, "timber", sides=4)
    b.build("Buoy", root)


def hut_market(root):
    b = Block(21)
    for i, (x, paint, turn) in enumerate(((-4.6, "cloth_red", 4), (1.0, "cloth_blue", -3), (6.2, "cloth_yellow", 6))):
        p = Block(30 + i)
        for sx in SIDES:
            p.stick((sx * 2.1, -1.5, 0), (sx * 2.1, -1.5, 4.3), 0.14, 0.12, "timber", sides=4)
        awning(p, (0, -1.6, 4.3), (4.8, 3.8), 1.2, paint, 6, 4.3)
        p.box((0, 0.9, 1.1), (4.2, 1.5, 0.24), "wood")
        for sx in SIDES:
            p.box((sx * 1.8, 0.9, 0.5), (0.24, 1.3, 1.0), "timber")
        for j in range(5):
            fx = lerp(-1.6, 1.6, j / 4)
            if (i + j) % 3 == 2:
                p.box((fx, 0.9, 1.42), (0.6, 1.0, 0.4), "wood", 0.85)
            for k in range(2):
                p.lump((fx, 0.6 + k * 0.6, 1.55), 0.36, ("roof", "cloth_yellow", "leaf")[(i + j) % 3], 0.12, 0)
        b.add(p, (x, 0.4 * (i % 2), 0), turn)
    barrel(b, (-1.7, 2.4, 0), 1.2, "wood")
    crate(b, (3.7, 2.6, 0), 1.2, 15)
    sack(b, (8.6, 2.4, 0), 1.1)
    sack(b, (-7.6, 2.0, 0), 1.2)
    sack(b, (-7.0, 2.9, 0), 0.9)
    b.build("Market", root)


# --- land -----------------------------------------------------------------------------------------


def frond(b, at, way, long, wide, droop, paint, shade=1.0):
    """One palm leaf: a folded blade that arches over and hangs."""
    at = Vector(at)
    way = Vector((math.cos(way), math.sin(way), 0))
    side = Vector((-way.y, way.x, 0))
    n = 4
    spine = [at + way * long * (i / n) * (1 - 0.12 * (i / n)) + Vector((0, 0, long * (0.34 * (i / n) - droop * (i / n) ** 2))) for i in range(n + 1)]
    widths = [0.15, 1.0, 0.95, 0.62, 0.04]
    for s in SIDES:
        edge = [p + side * s * wide * w + Vector((0, 0, -wide * w * 0.55)) for p, w in zip(spine, widths)]
        for i in range(n):
            b.face([spine[i], spine[i + 1], edge[i + 1], edge[i]], paint, shade * (1 if s > 0 else 0.86), out=(0, 0, 1))


def palm_tree(b, at, high, lean, way, size=1.0):
    at = Vector(at)
    out = Vector((math.cos(way), math.sin(way), 0))
    n = 6
    points = [at + out * lean * (i / n) ** 1.7 + Vector((0, 0, high * i / n)) for i in range(n + 1)]
    points[0].z -= 0.6
    for i in range(n):  # each length of trunk flares over the one below
        r = lerp(0.62, 0.34, i / n) * size
        b.stick(points[i], points[i + 1], r * 0.82, r * 1.05, "wood", sides=6, shade=1 - 0.12 * (i % 2))
    crown = points[-1]
    for i in range(9):
        t = way + i * 2 * math.pi / 9 + (b.random.random() - 0.5) * 0.35
        frond(b, crown, t, (4.8 + b.random.random() * 1.3) * size, 0.85 * size, 0.62 + b.random.random() * 0.34, "leaf" if i % 2 else "leafdark", b.vary(0.06))
    for i in range(3):
        frond(b, crown, way + i * 2.1 + 0.5, 3.2 * size, 0.7 * size, 0.1, "leaf")
        t = i * 2.1
        b.lump(crown + Vector((math.cos(t) * 0.5, math.sin(t) * 0.5, -0.4)) * size, 0.38 * size, "timber", 0.05, 0)


def palm(root):
    b = Block(22)
    palm_tree(b, (0, 0, 0), 11.5, 2.4, 0.5, 1.1)
    b.build("Palm", root)


def palm_clump(root):
    b = Block(23)
    for x, y, h, lean, way in ((-2.4, 0.6, 12.5, 3.0, 2.7), (2.2, -0.8, 10.4, 2.6, 0.1), (0.4, 2.4, 8.2, 2.2, 1.5)):
        palm_tree(b, (x, y, 0), h, lean, way, 1.05)
    for x, y, s in ((-0.2, -1.6, 1.5), (3.4, 1.4, 1.2), (-3.4, 2.0, 1.2)):
        b.lump((x, y, 0.4), (s, s, s * 0.75), "leafdark", 0.2, 1)
    b.build("Palms", root)


def tree_clump(root):
    b = Block(24)
    for x, y, h, s in ((-3.6, 0.4, 6.0, 3.4), (2.6, -1.8, 7.4, 3.9), (1.8, 3.4, 4.6, 2.9), (-1.0, -4.0, 4.0, 2.6)):
        b.stick((x, y, -0.6), (x + 0.3, y, h), 0.5, 0.35, "timber", sides=5)
        b.lump((x, y, h), (s, s, s * 0.78), "leafdark", 0.16, 1)
        b.lump((x + s * 0.35, y + s * 0.3, h + s * 0.5), (s * 0.7, s * 0.7, s * 0.55), "leaf", 0.16, 1)
    b.build("Trees", root)


def rocks(root):
    b = Block(25)
    for x, y, sx, sy, sz in ((0, 0, 4.6, 3.8, 5.6), (-4.6, 1.6, 3.2, 2.8, 3.0), (4.2, -1.4, 2.8, 3.2, 3.6), (2.4, 3.6, 2.2, 1.8, 1.8), (-2.6, -3.6, 2.0, 1.8, 1.6)):
        b.lump((x, y, -0.6), (sx, sy, sz), "rock", 0.3, 1, vary=0.12)
    b.build("Rocks", root)


def beached_hulk(root):
    """The ribs and stern of a wreck, rolled over on the sand."""
    b = Block(26)
    r = b.random
    keel = [(0, y, 0.15 + 0.012 * (y / 3) ** 2) for y in (-11, -5, 0, 5, 10)]
    b.sweep(keel, 0.8, 0.9, "timber")
    b.sweep([(0, 10, 0.4), (0, 11.4, 2.4), (0, 12.2, 5.6)], 0.7, 0.8, "timber", up=(1, 0, 0))
    for i in range(9):
        y = -9.6 + i * 2.3
        w = 4.1 * math.sin(math.pi * (0.2 + 0.68 * i / 8)) + 0.4
        for s in SIDES:
            top = (5.4 if s < 0 else 4.4) * (0.55 + 0.45 * r.random())
            if i in (3, 4) and s > 0:
                top *= 0.55
            points = [Vector((s * w * math.sin(t * 1.5), y, 0.4 + top * (1 - math.cos(t * 1.5)))) for t in (0, 0.35, 0.7, 1.0)]
            b.sweep(points, 0.42, 0.42, "wood", b.vary(0.1), up=(0, 1, 0))
    for s, rows, cut_at in ((-1, 5, 0), (1, 3, 5)):  # what is left of the planking
        for j in range(rows):
            for i in range(8):
                if (j >= 2 and r.random() < 0.38) or (s > 0 and i in (2, 3, 4) and j > 0):
                    continue
                def p(i, t):
                    y = -9.6 + i * 2.3
                    w = 4.1 * math.sin(math.pi * (0.2 + 0.68 * i / 8)) + 0.6
                    return Vector((s * w * math.sin(t * 1.5), y, 0.35 + 4.6 * (1 - math.cos(t * 1.5))))
                t = 0.2 + j * 0.15
                q = [p(i, t), p(i + 1, t), p(i + 1, t + 0.13), p(i, t + 0.13)]
                b.solid(slab(q, (s * 0.2, 0, -0.05)), "wood", b.vary(0.13) * 0.85)
    # The stern still stands, with empty windows.
    b.solid(slab([(-2.6, -10.4, 1.0), (2.6, -10.4, 1.0), (3.6, -11.0, 4.6), (2.9, -11.3, 6.8), (0.6, -11.3, 6.1), (-1.0, -11.3, 7.6), (-3.4, -11.0, 5.0)], (0, 0.4, 0)), "wood", 0.88)
    for x in (-1.9, 0, 1.9):
        b.box((x, -10.95, 4.2), (1.1, 0.6, 1.2), "dark")
    b.stick((-1.0, 2.0, 0.6), (4.6, 5.4, 7.4), 0.5, 0.3, "timber", sides=6)
    turned = Block(1)
    turned.add(b, matrix=Matrix.Rotation(math.radians(13), 4, "Y"))
    turned.lump((-1.5, -1, -1.0), (7.4, 13.5, 1.5), "sand", 0.06, 1, vary=0.03)
    turned.build("Hulk", root)


def sailor(b, at, coat="cloth_blue"):
    p = Block()
    for s in SIDES:
        p.stick((0.19 * s, 0, 0), (0.1 * s, 0, 0.87), 0.12, 0.15, "timber")
        p.stick((0.36 * s, 0.15, 0.81), (0.25 * s, 0, 1.32), 0.09, 0.11, coat)
    p.lathe((0, 0, 0), [(0.3, 0.68), (0.32, 1.3), (0.15, 1.42)], coat)
    p.lump((0, 0, 1.56), 0.21, "wood", detail=0)
    p.lathe((0, 0, 1.69), [(0.4, 0), (0.4, 0.06), (0.23, 0.08), (0.2, 0.26)], "thatch")
    b.add(p, at, b.random.uniform(-140, 140))


def cart(root):
    b = Block(31)
    b.box((0, 0, 1), (2.3, 3.4, 0.25), "wood")
    for side in SIDES:
        x = side * 1.32
        for i in range(3):
            b.box((side * 1.12, 0, 1.25 + 0.3 * i), (0.13, 3.4, 0.25), "wood")
        for i in range(12):
            y, z = math.sin(i * math.pi / 6), math.cos(i * math.pi / 6)
            b.stick((x, 0, 1), (x, y, 1 + z), 0.07, 0.06, "wood", 4)
            b.box((x, y, 1 + z), (0.23, 0.56, 0.14), "timber", tilt=-30 * i)
        beam(b, (side, -1.75, 0.8), (side, 4.3, 0.45), 0.18)
    b.stick((-1.62, 0, 1), (1.62, 0, 1), 0.22, 0.22, "timber")
    for i in range(6):
        sack(b, ((i % 2) - 0.5, i // 2 - 1, 1.1), 0.95)
    sailor(b, (-2, 1, 0))
    b.build("Cart", root)


def well(root):
    b = Block(32)
    for row in range(4):
        for i in range(12):
            a = (i + row / 2) * math.pi / 6
            b.box((1.4 * math.cos(a), 1.4 * math.sin(a), row * 0.38 + 0.17), (0.53, 0.81, 0.36), "rubble", b.vary(), math.degrees(a))
    b.lathe((0, 0, 0), [(1.3, 0), (1.3, 0.75)], "dark")
    for x in (-1.4, 1.4):
        b.box((x, 0, 2.1), (0.25, 0.24, 4.2), "timber")
    b.stick((-1.8, 0, 2.82), (1.8, 0, 2.82), 0.21, 0.21, "wood")
    b.stick((0, 0, 0.53), (0, 0, 3), 0.05, 0.05, "cord")
    gable(b, (0, 0, 3.55), (3.6, 2.4), 1.25, "roof", wall="wood")
    sailor(b, (2.1, 0, 0), "cloth_red")
    b.build("Well", root)


def garden(root):
    b = Block(33)
    b.box((0, 0, -0.24), (12, 9, 0.64), "earth")
    for s in SIDES:
        for i in range(9):
            b.box((6 * s, i - 4, 0.58), (0.15, 0.28, b.random.uniform(1.55, 1.8)), "wood")
        for z in (0.46, 1.12):
            b.box((6 * s, 0, z), (0.24, 9, 0.16), "timber")
        b.stick((s * 4.5, 3, 0), (s * 4.5, 3, 3.6), 0.12, 0.09, "wood")
    def line(x):
        return (x, 3, 2.75 + 0.036 * x * x)
    for i in range(9):
        x = i - 4.5
        beam(b, line(x), line(x + 1), 0.044, "cord")
        a, c = Vector(line(x)), Vector(line(x + 0.88))
        drop = Vector((0, b.random.uniform(0.12, 0.6), -b.random.uniform(0.83, 1.7)))
        b.face([a, c, c + drop, a + drop], ("cloth_red", "cloth_blue", "cloth_yellow")[i % 3])
    for x in range(-5, 6):
        for y in range(-3, 3):
            tuft(b, (x, y, 0.04), "corn" if x < 0 else "cane", b.random.uniform(1.6, 2.5), 1.5, 2)
    b.build("Garden", root)


def cottage(root, style):
    b = Block(40 + style)
    wall, tile, rise, cloth = [("plaster", "thatch", 4, "cloth_red"), ("wall", "roof", 2, "cloth_yellow"),
                               ("plaster", "slate", 5, "cloth_blue"), ("wood", "thatch", 3, "cloth_red")][style]
    b.box((0, 0, -0.2), (10.4, 8.4, 1.5), "rubble")
    b.box((0, 0, 2.65), (10, 8, 4.3), wall)
    gable(b, (0, 0, 4.8), (10, 8), rise, tile, wall=wall, hip=0.6 if style else 0)
    for x in (-3.2, 3.2):
        opening(b, (x, 4, 2.36), 0, 1.36, 1.8, shutters="shutter")
        opening(b, (x, -4, 2.36), 180, 1.36, 1.8)
    opening(b, (0, 4, 2.08), 0, 1.68, 3.12, "door", arch=style == 1)
    if style == 0:
        for x in (-4.92, -1.65, 1.65, 4.92):
            b.box((x, 4, 2.7), (0.26, 0.24, 4.3), "timber")
        for s in SIDES:
            beam(b, (5 * s, -3.9, 0.5), (5 * s, 3.9, 4.6), 0.26)
            beam(b, (5 * s, 3.9, 0.5), (5 * s, -3.9, 4.6), 0.26)
    if style != 3:
        chimney(b, (-3.1, -1.5, 4.8), rise + 0.75, wall)
    awning(b, (0, 4.05, 4.15), (6, 2.2), 0.92, cloth, legs=4.25)
    b.box((0, 4.8, 0.2), (3, 1.6, 0.48), "rubble")
    for i in range(3):
        tuft(b, (3 + i, 5.2, -0.15), "flower", 1.62, 1.85)
    b.build("Cottage", root, wobble=0.06)


PARTS = [house_english, house_spanish, house_french, shack, tavern, warehouse, church_english, church_spanish, chapel_french, fort_star,
         fort_round, governor_house, dock, crane, palm, palm_clump, tree_clump, windmill, lighthouse, hut_market, rocks, beached_hulk, small_boat, buoy]


COTTAGES = ["cottage_english", "cottage_spanish", "cottage_french", "cottage_pirate"]


def build(name, root=None):
    # The illustrated menus use flat paint and solid leaves.
    craft.PLAIN = root is not None
    root = root or pivot("".join(w.capitalize() for w in name.split("_")))
    if name in COTTAGES:
        cottage(root, COTTAGES.index(name))
    elif not craft.PLAIN and name in nature.PARTS:
        nature.build(name, root)
    else:
        globals()[name](root)
    return root


def main(out, names):
    out = pathlib.Path(out)
    out.mkdir(parents=True, exist_ok=True)
    parts = [part.__name__ for part in PARTS + [cart, well, garden]] + COTTAGES + nature.PARTS
    for name in names or dict.fromkeys(parts):
        fresh()
        build(name)
        export_part(out / name)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    main(args[0], args[1:])
