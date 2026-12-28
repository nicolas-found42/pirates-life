"""Paints the surfaces of the land and its towns: walls, roofs, timber, stone, sand, grass, leaves and water.

    python3 tools/blender/ground.py game/art/textures [surface ...]

Every picture repeats without a seam and comes out the same each time. Those that go on models are pale, because the
model's own paint multiplies them. SPANS says how many metres one repeat covers, and craft.py lays them out by it.
"""
import math
import pathlib
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np


# Metres across one repeat of each surface.
SPANS = {"wall": 8, "plaster": 8, "brick": 7.2, "stone": 8, "rubble": 6, "cobble": 6, "roof": 7.2, "slate": 7.2, "shingle": 7.2, "thatch": 6, "wood": 6,
         "timber": 4, "door": 2, "shutter": 1.6, "pane": 1, "rock": 14, "bark": 3, "earth": 8}


# --- brushes ------------------------------------------------------------------------------------------


def rng(name, salt=0):
    return np.random.default_rng([ord(c) for c in name] + [salt])


def cloud(r, n, rough=2.0, low=1, high=None, stretch=(1, 1)):
    """Seamless noise from -1 to 1. `low` and `high` are waves per picture. `stretch` above 1 draws it out along x or y."""
    fx, fy = np.meshgrid(np.fft.rfftfreq(n) * n, np.fft.fftfreq(n) * n)
    f = np.hypot(fx * stretch[0], fy * stretch[1])
    power = np.where(f >= low, np.maximum(f, 1e-6) ** (-rough), 0)
    if high:
        power *= np.exp(-((f / high) ** 4))
    waves = np.fft.irfft2((r.normal(size=f.shape) + 1j * r.normal(size=f.shape)) * power, s=(n, n))
    return np.clip(waves / (waves.std() * 2.5 + 1e-9), -1, 1)


def grid(n):
    """x to the right and y down, from 0 to 1."""
    a = (np.arange(n) + 0.5) / n
    return np.meshgrid(a, a)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    t = t[..., None] if np.ndim(t) == 2 and (np.ndim(a) == 3 or np.ndim(b) == 3 or np.shape(a) == (3,) or np.shape(b) == (3,)) else t
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


def rgb(hexcode):
    return np.array([int(hexcode[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def bend(x, y, r, n, much, waves=6):
    """Pushes a pattern about, so that no line is quite straight."""
    return x + cloud(r, n, 1.6, 2, waves * 4) * much, y + cloud(r, n, 1.6, 2, waves * 4) * much


def cells(r, count, x, y, jitter=0.85, aspect=1.0):
    """Cracked mud, cobbles and boulders: distance to the nearest middle, how much nearer it is than the next, and which it is."""
    nx, ny = count, max(1, round(count * aspect))
    spots = (r.random((ny, nx, 2)) - 0.5) * jitter + 0.5
    gx, gy = x * nx, y * ny
    ix, iy = np.floor(gx).astype(int), np.floor(gy).astype(int)
    first, second = np.full(x.shape, 9.0), np.full(x.shape, 9.0)
    which = np.zeros(x.shape, int)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            cx, cy = (ix + dx) % nx, (iy + dy) % ny
            p = spots[cy, cx]
            d = np.hypot(ix + dx + p[..., 0] - gx, iy + dy + p[..., 1] - gy)
            nearer = d < first
            second = np.where(nearer, first, np.minimum(second, d))
            which = np.where(nearer, cy * nx + cx, which)
            first = np.where(nearer, d, first)
    return first, second - first, which


def courses(r, x, y, rows, across, offset=0.5, uneven=0.0, heights=None):
    """Rows of blocks. Gives each point its place in its block (0 to 1 both ways), the block's number and size in repeats."""
    edges = np.linspace(0, 1, rows + 1) if heights is None else np.concatenate([[0], np.cumsum(heights) / np.sum(heights)])
    y = y % 1
    row = np.clip(np.searchsorted(edges, y, "right") - 1, 0, rows - 1)
    v = (y - edges[row]) / (edges[row + 1] - edges[row])
    u, number, wide = np.zeros_like(x), np.zeros(x.shape, int), np.zeros_like(x)
    for i in range(rows):
        here = row == i
        w = 1 + (r.random(across) - 0.5) * 2 * uneven
        cut = np.concatenate([[0], np.cumsum(w) / w.sum()])
        px = (x[here] + (offset * (i % 2)) / across + (r.random() * uneven)) % 1
        k = np.clip(np.searchsorted(cut, px, "right") - 1, 0, across - 1)
        wide[here] = cut[k + 1] - cut[k]
        u[here] = (px - cut[k]) / wide[here]
        number[here] = i * across + k
    return u, v, number, wide, (edges[row + 1] - edges[row])


def inset(u, v, wide, high):
    """Distance in from the edge of a block, in repeats of the picture."""
    return np.minimum(np.minimum(u, 1 - u) * wide, np.minimum(v, 1 - v) * high)


def each(r, number, spread=1.0):
    """One random number from -1 to 1 for every block."""
    return ((r.random(number.max() + 1) - 0.5) * 2 * spread)[number]


def blur(a, radius):
    n = a.shape[0]
    fx, fy = np.meshgrid(np.fft.rfftfreq(n) * n, np.fft.fftfreq(n) * n)
    return np.fft.irfft2(np.fft.rfft2(a) * np.exp(-2 * (np.pi * radius / n) ** 2 * (fx ** 2 + fy ** 2)), s=a.shape)


def worn(colour, height, much=0.16, radius=3):
    """Catches light on edges and gathers grime in the cracks, which is what makes it look painted."""
    relief = height - blur(height, radius * colour.shape[0] / 1024)
    relief = np.clip(relief / (np.abs(relief).std() * 2.5 + 1e-9), -1, 1)
    return np.clip(colour * (1 + relief[..., None] * much), 0, 1)


def normal(height, deep):
    """Turns a height in repeats of the picture into directions. Green points up the picture."""
    n = height.shape[0]
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * n / 2 * deep
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * n / 2 * deep
    v = np.stack([-dx, dy, np.ones_like(dx)], -1)
    return v / np.linalg.norm(v, axis=-1, keepdims=True) * 0.5 + 0.5


# --- walls ----------------------------------------------------------------------------------------------


def wall(n, r):
    """Limewash: uneven coats, soft stains and a few places where the coat has dropped off."""
    big, fine = cloud(r, n, 1.9, 2), cloud(r, n, 1.0, 12, 200)
    trowel = cloud(r, n, 1.4, 4, 120, stretch=(1, 2.6))
    bare = step(0.52, 0.66, cloud(r, n, 1.7, 5, 90) * 0.75 + big * 0.35)
    u, v, k, w, h = courses(r, *bend(*grid(n), r, n, 0.004), 22, 12, uneven=0.25)
    joint = step(0.0, 0.006, inset(u, v, w, h))
    under = mix(rgb("d8b48c"), rgb("e9c9a0"), each(r, k) * 0.5 + 0.5) * (0.72 + 0.28 * joint)[..., None]
    coat = mix(rgb("fffaf0"), rgb("f0e0c4"), np.clip(big * 0.5 + 0.35, 0, 1)) * (1 + 0.05 * trowel + 0.03 * fine)[..., None]
    lip = np.clip(blur(bare, 5) - bare, 0, 1)
    colour = mix(coat, under, bare) * (1 - 0.25 * lip)[..., None]
    height = 0.004 * trowel + 0.0012 * fine + (1 - bare) * 0.010 + bare * joint * 0.005
    return colour, height, 0.86 + 0.08 * bare - 0.05 * trowel, 0.5


def plaster(n, r):
    """Coarser than limewash, with cracks, damp and patches of rubble showing."""
    x, y = bend(*grid(n), r, n, 0.006)
    big, fine = cloud(r, n, 1.8, 2), cloud(r, n, 0.9, 20, 300)
    _, gap, which = cells(r, 13, x, y)
    bare = step(0.45, 0.6, cloud(r, n, 1.7, 4, 80) * 0.9 + big * 0.2)
    _, crack, _ = cells(r, 5, *bend(*grid(n), r, n, 0.03, 12))
    crack = (1 - step(0.0, 0.02, crack)) * step(0.1, 0.5, cloud(r, n, 1.8, 2, 20))
    stones = mix(rgb("cbb79a"), rgb("e6d6ba"), each(r, which) * 0.5 + 0.5) * (0.6 + 0.4 * step(0.02, 0.2, gap))[..., None]
    coat = mix(rgb("fff6e2"), rgb("eed8b2"), np.clip(big * 0.6 + 0.4, 0, 1)) * (1 + 0.05 * fine)[..., None]
    colour = mix(coat * (1 - 0.35 * crack)[..., None], stones, bare)
    height = 0.002 * fine + 0.004 * big + (1 - bare) * 0.012 + bare * step(0, 0.3, gap) * 0.009 - crack * 0.004
    return colour, height, 0.9 - 0.04 * fine, 0.5


def brick(n, r):
    x, y = bend(*grid(n), r, n, 0.0014)
    u, v, k, w, h = courses(r, x, y, 32, 12, uneven=0.06)
    edge = inset(u, v, w, h)
    face = step(0.0018, 0.0046, edge)
    tone, warm = each(r, k), each(r, k)
    fine = cloud(r, n, 1.0, 20, 300)
    body = mix(rgb("e8c4b0"), rgb("fff0e2"), tone * 0.5 + 0.5)
    body = mix(body, rgb("c79a90"), step(0.72, 0.8, warm) * 0.8)
    body = mix(body, rgb("fbe3b8"), step(0.7, 0.8, -warm) * 0.6)
    colour = mix(rgb("f6ead6") * 0.94, body * (1 + 0.07 * fine)[..., None], face)
    colour = colour * (1 - 0.10 * step(0.1, 0.8, cloud(r, n, 1.9, 2)))[..., None]
    return colour, face * (0.006 + 0.0012 * tone) + 0.0008 * fine, 0.88 - 0.06 * face, 0.7


def stone(n, r):
    """Dressed blocks in rows of unequal height, chipped at the corners."""
    x, y = bend(*grid(n), r, n, 0.0022)
    heights = 1 + (r.random(14) - 0.5) * 0.7
    u, v, k, w, h = courses(r, x, y, 14, 9, uneven=0.42, heights=heights)
    edge = inset(u, v, w, h) + cloud(r, n, 1.3, 10, 160) * 0.0016
    face = step(0.0008, 0.0055, edge)
    tone, hue = each(r, k), each(r, k)
    pits, big = cloud(r, n, 1.1, 14, 260), cloud(r, n, 1.8, 2)
    body = mix(rgb("d9cdb6"), rgb("fffaec"), tone * 0.5 + 0.5)
    body = mix(body, rgb("e6c9a0"), np.clip(hue, 0, 1) * 0.55)
    body = mix(body, rgb("c4cbbd"), np.clip(-hue, 0, 1) * 0.5)
    moss = step(0.25, 0.7, big + 0.35 * pits) * 0.45
    colour = mix(rgb("a79a82"), body * (1 + 0.09 * pits)[..., None], face)
    colour = mix(colour, colour * rgb("c9cf9d"), moss)
    return colour, face * (0.009 + 0.0035 * tone) + 0.0018 * pits, 0.9 - 0.05 * tone, 0.62


def rubble(n, r):
    """Field stones bedded in mortar."""
    x, y = bend(*grid(n), r, n, 0.006)
    near, gap, k = cells(r, 11, x, y, aspect=1.45)
    face = step(0.05, 0.2, gap)
    tone, hue, pits = each(r, k), each(r, k), cloud(r, n, 1.2, 10, 200)
    body = mix(rgb("cdbb9e"), rgb("fbefd6"), tone * 0.5 + 0.5)
    body = mix(body, rgb("bfae9c"), np.clip(hue, 0, 1) * 0.7)
    body = mix(body, rgb("e8c48e"), np.clip(-hue, 0, 1) * 0.5)
    colour = mix(rgb("d8c7a6") * 0.78, body * (1 + 0.08 * pits)[..., None], face)
    return colour, face * 0.010 * (1.1 - 0.4 * near) + 0.0015 * pits, np.full((n, n), 0.9), 0.75


def cobble(n, r):
    x, y = bend(*grid(n), r, n, 0.004)
    near, gap, k = cells(r, 17, x, y, jitter=0.6)
    face = step(0.04, 0.24, gap)
    tone, pits, big = each(r, k), cloud(r, n, 1.2, 12, 200), cloud(r, n, 1.8, 2)
    body = mix(rgb("b9a88a"), rgb("f2e5c9"), tone * 0.5 + 0.5)
    grit = mix(rgb("a48e69"), rgb("bda77c"), pits * 0.5 + 0.5)
    face = face * (1 - 0.55 * step(0.3, 0.7, big))
    return mix(grit, body * (1 + 0.06 * pits)[..., None], face), face * 0.008 * (1.2 - 0.6 * near) + 0.001 * pits, 0.88 - 0.1 * face, 0.7


# --- roofs ----------------------------------------------------------------------------------------------


def roof(n, r):
    """Barrel tiles: hollow gutters between round backs, each row lapping the next. Rows run across the picture."""
    x, y = bend(*grid(n), r, n, 0.0016)
    u, v, k, w, h = courses(r, x, y, 14, 18, offset=0.0, uneven=0.03)
    tone, hue = each(r, k), each(r, k)
    shift = each(r, k) * 0.09
    back = np.sqrt(np.clip(1 - ((u - 0.5) / 0.36) ** 2, 0, 1))
    lap = step(0.0, 0.10, (1 - v) + shift * 0.4)
    height = back * 0.012 * (0.72 + 0.28 * v) + v * 0.007
    body = mix(rgb("e7b99c"), rgb("fff0da"), tone * 0.5 + 0.5)
    body = mix(body, rgb("ffd9a0"), np.clip(hue, 0, 1) * 0.6)
    body = mix(body, rgb("c98f80"), np.clip(-hue - 0.35, 0, 1) * 0.9)
    fine, big = cloud(r, n, 1.1, 16, 240), cloud(r, n, 1.8, 2)
    shade = (0.55 + 0.45 * step(0.0, 0.5, back)) * (0.62 + 0.38 * lap)
    colour = body * shade[..., None] * (1 + 0.06 * fine)[..., None]
    colour = mix(colour, colour * rgb("cfc79c"), step(0.3, 0.8, big + 0.3 * fine) * 0.45)
    return colour, height, 0.82 + 0.06 * tone, 0.62


def lapped(n, r, rows, across, cut, tones, uneven, ragged):
    """Slates or shakes, each row lying over the one below. `cut` rounds the lower corners."""
    x, y = bend(*grid(n), r, n, 0.0012)
    u, v, k, w, h = courses(r, x, y, rows, across, offset=0.5, uneven=uneven)
    slip = each(r, k) * ragged
    side = np.minimum(u, 1 - u)
    foot = v + slip + cut * np.clip(0.32 - side, 0, 1) ** 2 * 4  # past 1 the row below shows
    below = step(0.93, 0.99, foot)
    gap = step(0.012, 0.05, side)
    tone = each(r, k)
    body = mix(rgb(tones[0]), rgb(tones[1]), tone * 0.5 + 0.5)
    odd = each(r, k)
    body = mix(body, rgb(tones[2]), step(0.55, 0.75, odd))
    grain = cloud(r, n, 1.0, 16, 300, stretch=(0.35, 1.6))
    colour = body * ((0.62 + 0.38 * gap) * (1 - 0.42 * below) * (0.84 + 0.16 * step(0, 0.5, v)) * (1 + 0.07 * grain))[..., None]
    height = v * 0.010 * (1 - below) + tone * 0.0016 + gap * 0.003 + grain * 0.0006
    return colour, height, 0.75 + 0.1 * tone, 0.6


def slate(n, r):
    return lapped(n, r, 18, 16, 0.9, ("c9d6e4", "fafcff", "b4c2dc"), 0.12, 0.05)


def shingle(n, r):
    colour, height, rough, deep = lapped(n, r, 16, 19, 0.0, ("d8b894", "fff0d8", "c0a690"), 0.38, 0.13)
    moss = step(0.35, 0.8, cloud(r, n, 1.7, 2, 90))
    return mix(colour, colour * rgb("bccb96"), moss * 0.4), height, rough + 0.1, deep


def thatch(n, r):
    """Bundles of reed combed down the slope, in thick overlapping skirts."""
    x, y = grid(n)
    wave = cloud(r, n, 1.6, 2, 30)
    row = (y * 5 + wave * 0.06) % 1
    reeds = cloud(r, n, 0.7, 14, 420, stretch=(0.28, 5))
    clumps = cloud(r, n, 1.4, 5, 90, stretch=(0.5, 2.4))
    colour = mix(rgb("d3a765"), rgb("fff3c8"), np.clip(reeds * 0.42 + clumps * 0.34 + 0.55, 0, 1))
    under = 1 - step(0.0, 0.16, row)
    colour = colour * (1 - 0.42 * under)[..., None] * (0.86 + 0.14 * row)[..., None]
    return colour, row * 0.014 + reeds * 0.0028 + clumps * 0.004, np.full((n, n), 0.96), 0.5


# --- timber ---------------------------------------------------------------------------------------------


def grained(r, n, x, y, long=9.0, rings=16):
    """Wood grain running along x."""
    warp = cloud(r, n, 1.7, 2, 40, stretch=(3, 1))
    lines = np.sin((y * rings + warp * 1.5) * 2 * np.pi)
    streaks = cloud(r, n, 0.8, 10, 420, stretch=(long, 0.6))
    return lines * 0.35 + streaks * 0.65


def boards(n, r, rows, across, tones, gap=0.0025, nails=True):
    x, y = grid(n)
    u, v, k, w, h = courses(r, x, y, rows, across, offset=0.0, uneven=0.35)
    tone, hue, grain = each(r, k), each(r, k), grained(r, n, x, y)
    edge = inset(u, v, w, h)
    face = step(gap * 0.4, gap * 1.6, edge)
    body = mix(rgb(tones[0]), rgb(tones[1]), np.clip(tone * 0.4 + 0.5 + grain * 0.22, 0, 1))
    body = mix(body, rgb(tones[2]), np.clip(hue - 0.3, 0, 1) * 0.8)
    colour = mix(body * 0.42, body, face)
    if nails:
        away = np.hypot(np.minimum(u, 1 - u) * w - 0.007, (np.abs(v - 0.5) - 0.26) * h)
        colour = colour * (1 - 0.55 * (1 - step(0.0014, 0.0028, away)))[..., None]
    return colour, face * (0.006 + 0.0015 * tone) + grain * 0.0011, 0.84 + 0.08 * tone, 0.6


def wood(n, r):
    return boards(n, r, 12, 3, ("cfae88", "fff0d6", "d2c8b8"))


def door(n, r):
    return boards(n, r, 6, 1, ("d6b48c", "ffeccb", "e0b890"), gap=0.006, nails=False)


def timber(n, r):
    """A hewn beam: long grain, adze marks and splits."""
    x, y = grid(n)
    grain, adze = grained(r, n, x, y, 14, 20), cloud(r, n, 1.4, 6, 60, stretch=(0.7, 1.4))
    split = step(0.62, 0.8, cloud(r, n, 1.2, 4, 200, stretch=(14, 0.8)))
    colour = mix(rgb("cda983"), rgb("fff2dc"), np.clip(grain * 0.35 + adze * 0.25 + 0.5, 0, 1)) * (1 - 0.5 * split)[..., None]
    return colour, grain * 0.0012 + adze * 0.004 - split * 0.004, 0.86 + 0.05 * adze, 0.5


def shutter(n, r):
    """Louvres in a frame. One picture covers one leaf."""
    x, y = grid(n)
    frame = 1 - step(0.10, 0.12, np.minimum(np.minimum(x, 1 - x), np.minimum(np.minimum(y, 1 - y), np.abs(y - 0.5) + 0.05)))
    slat = (y * 14) % 1
    grain, chips = grained(r, n, x, y), step(0.62, 0.72, cloud(r, n, 1.3, 6, 120))
    shade = np.where(frame > 0.5, 1.0, 0.62 + 0.38 * step(0.05, 0.6, slat))
    colour = np.full((n, n, 3), 1.0) * (shade * (0.94 + 0.06 * grain))[..., None]
    colour = mix(colour, colour * rgb("e6d2ae") * 0.9, chips * 0.7)
    return colour, frame * 0.02 + (1 - frame) * slat * 0.014, 0.75 + 0.1 * chips, 0.7


def pane(n, r):
    """A window in leads. One picture covers one window."""
    x, y = grid(n)
    a, b = (x * 4 + y * 6) % 1, (x * 4 - y * 6) % 1
    lead = np.minimum(np.minimum(a, 1 - a), np.minimum(b, 1 - b))
    k = (np.floor(x * 4 + y * 6) * 7 + np.floor(x * 4 - y * 6 + 9) * 13).astype(int) % 97
    glass = mix(rgb("9fb9bd"), rgb("f4fbf6"), np.clip(0.45 + 0.4 * each(r, k) + 0.4 * (0.5 - y), 0, 1))
    line = step(0.06, 0.11, lead)
    return mix(rgb("4a4a48"), glass, line), line * -0.004 + each(r, k) * 0.004, 0.25 + 0.5 * (1 - line), 0.4


def bark(n, r):
    """Palm trunk: the scars of old fronds in uneven rings, going up the picture."""
    x, y = grid(n)
    wave = cloud(r, n, 1.6, 2, 24, stretch=(1, 1.5))
    ring = (y * 9 + wave * 0.22 + 0.05 * np.sin(x * 4 * np.pi)) % 1
    fibre = cloud(r, n, 0.8, 12, 300, stretch=(0.5, 3))
    colour = mix(rgb("b89a72"), rgb("fdf0d4"), np.clip(ring * 0.6 + fibre * 0.3 + 0.25, 0, 1)) * (0.62 + 0.38 * step(0.0, 0.16, ring))[..., None]
    return colour, ring * 0.02 + fibre * 0.003, np.full((n, n), 0.92), 0.45


# --- the ground, in its own colours ---------------------------------------------------------------------


def rock(n, r):
    """Warm limestone in ledges, cracked across. Pale enough for models to tint."""
    x, y = bend(*grid(n), r, n, 0.03, 8)
    _, crack, k = cells(r, 6, x, y, aspect=1.6)
    _, chips, j = cells(r, 19, *bend(*grid(n), r, n, 0.02, 10), aspect=1.5)
    beds = cloud(r, n, 1.6, 2, 70, stretch=(1.9, 0.7))
    fine, big = cloud(r, n, 1.1, 14, 300), cloud(r, n, 1.7, 2)
    tone = np.clip(0.5 + 0.22 * each(r, k) + 0.16 * each(r, j) + 0.26 * beds + 0.14 * fine, 0, 1)
    colour = mix(rgb("a99678"), rgb("fff4dc"), tone)
    colour = mix(colour, rgb("e2b37c"), step(0.1, 0.8, big) * 0.35)
    # Cracks open in some places and close in others, or the rock looks like a tortoise.
    wide = step(-0.35, 0.5, cloud(r, n, 1.7, 2, 24))
    crack, chips = 1 - (1 - step(0.0, 0.10, crack)) * wide, 1 - (1 - step(0.0, 0.14, chips)) * (1 - wide) * step(-0.2, 0.6, beds)
    ledge = step(-0.1, 0.12, np.sin((y * 6 + beds * 0.5 + big * 0.4) * 2 * np.pi))
    colour = colour * ((0.66 + 0.34 * crack) * (0.86 + 0.14 * chips) * (0.92 + 0.08 * ledge))[..., None]
    return colour, crack * 0.014 + chips * 0.005 + beds * 0.012 + ledge * 0.006 + fine * 0.0016, 0.9 - 0.05 * fine, 0.55


def sand(n, r):
    x, y = grid(n)
    warp, big = cloud(r, n, 1.7, 2, 20), cloud(r, n, 1.8, 2)
    fine = cloud(r, n, 0.5, 60, 460)
    ripples = np.sin((y * 34 + warp * 2.6 + 1.2 * np.sin(x * 2 * np.pi)) * 2 * np.pi) * step(-0.3, 0.5, cloud(r, n, 1.8, 2, 12))
    colour = mix(rgb("e6c98f"), rgb("f9e8bd"), np.clip(0.5 + 0.3 * big + 0.12 * fine + 0.10 * ripples, 0, 1))
    specks = step(0.9, 0.97, cloud(r, n, 0.2, 80, 500))
    colour = mix(colour, rgb("fffdf2"), specks * 0.5)
    drift = step(0.62, 0.8, cloud(r, n, 1.2, 8, 90, stretch=(0.6, 1.8)))
    colour = mix(colour, rgb("b99a62"), drift * 0.22)
    return colour, ripples * 0.0016 + fine * 0.0006 + big * 0.004, np.full((n, n), 0.95), 0.5


def blades(n, r, count, long, tones, lean=0.35, wide=2):
    """Strokes of grass laid one over another from the back to the front, wrapped round the edges."""
    from PIL import Image, ImageDraw
    picture = Image.new("RGB", (n, n), "#" + tones[0])
    draw = ImageDraw.Draw(picture)
    xs, ys = r.random(count) * n, np.sort(r.random(count)) * n
    tilts, reach, shade = r.normal(size=count) * lean, long * (0.6 + r.random(count) * 0.8) * n, r.random(count)
    patch = cloud(r, n, 1.7, 2, 24)
    paints = np.array([rgb(t) for t in tones[1:]])
    for i in range(count):
        light = np.clip(shade[i] * 0.62 + patch[int(ys[i]) % n, int(xs[i]) % n] * 0.3 + 0.2, 0, 0.999) * (len(paints) - 1)
        colour = paints[int(light)] * (1 - light % 1) + paints[int(light) + 1] * (light % 1)
        fill = tuple(int(c * 255) for c in colour)
        a, tip = (xs[i], ys[i]), (xs[i] + math.sin(tilts[i]) * reach[i], ys[i] - math.cos(tilts[i]) * reach[i])
        for ox in (-n, 0, n):
            for oy in (0, n):
                if -9 < tip[0] + ox < n + 9 and tip[1] + oy < n + 9 and a[1] + oy > -9:
                    draw.line([(a[0] + ox, a[1] + oy), (tip[0] + ox, tip[1] + oy)], fill=fill, width=wide)
    return np.asarray(picture, float) / 255


def grass(n, r):
    """Tufts with worn places and small flowers, bright as the old game's."""
    colour = blades(n, r, n * 32, 0.018, ("5c8a34", "4f8433", "74a840", "9cc453", "c3d768"))
    light = colour.mean(-1)
    dry = step(0.35, 0.8, cloud(r, n, 1.7, 3, 60))
    colour = mix(colour, colour * rgb("fff0b0") * 1.12, dry * 0.65)
    flowers = step(0.93, 0.96, cloud(r, n, 0.1, 60, 260)) * step(0.2, 0.6, cloud(r, n, 1.8, 2, 14))
    colour = mix(colour, rgb("fff3c4"), flowers * 0.75)
    return colour, light * 0.012, np.full((n, n), 0.92), 0.4


def scrub(n, r):
    """Dry hillside: straw, dust and low dark bushes."""
    colour = blades(n, r, n * 24, 0.016, ("b79a58", "8f8a45", "b9a554", "d9c273", "ecd793"), lean=0.7)
    dust = step(0.15, 0.7, cloud(r, n, 1.6, 3, 60))
    colour = mix(colour, rgb("d9b77d") * (1 + 0.05 * cloud(r, n, 0.8, 20, 300))[..., None], dust * 0.7)
    bush = step(0.55, 0.72, cloud(r, n, 1.3, 7, 90))
    colour = mix(colour, colour * rgb("7f9a4c"), bush * 0.8)
    return colour, colour.mean(-1) * 0.010 + bush * 0.008, np.full((n, n), 0.95), 0.4


def forest(n, r):
    """What lies under trees: layered leaves in deep greens."""
    x, y = bend(*grid(n), r, n, 0.012, 12)
    near, gap, k = cells(r, 46, x, y)
    colour = mix(rgb("2f5c2c"), rgb("76a344"), np.clip(0.45 + each(r, k) * 0.35 + 0.25 * cloud(r, n, 1.7, 2, 40), 0, 1))
    colour = colour * (0.55 + 0.45 * step(0.02, 0.3, gap))[..., None] * (1.12 - 0.3 * near)[..., None]
    bare = step(0.5, 0.75, cloud(r, n, 1.6, 4, 60))
    return mix(colour, rgb("7d6438"), bare * 0.55), step(0, 0.4, gap) * 0.012, np.full((n, n), 0.9), 0.45


def earth(n, r):
    """A trodden road with pebbles."""
    big, fine = cloud(r, n, 1.7, 2), cloud(r, n, 0.9, 20, 300)
    near, gap, k = cells(r, 40, *bend(*grid(n), r, n, 0.01, 12))
    pebble = step(0.55, 0.8, each(r, k)) * (1 - step(0.18, 0.34, near))
    colour = mix(rgb("b98d58"), rgb("e4c08a"), np.clip(0.5 + 0.35 * big + 0.16 * fine, 0, 1))
    colour = mix(colour, mix(rgb("c9b796"), rgb("f0e4c8"), each(r, k) * 0.5 + 0.5), pebble * 0.9)
    return colour, pebble * 0.006 + fine * 0.0012 + big * 0.004, np.full((n, n), 0.94), 0.5


# --- under water ----------------------------------------------------------------------------------------


def seabed(n, r):
    """Red: ripples in the sand. Green: coral heads. Blue: seagrass. The sea's shader colours and mixes them."""
    x, y = grid(n)
    warp = cloud(r, n, 1.7, 2, 16)
    ripples = np.abs(np.sin((y * 12 + warp * 1.6 + 0.6 * np.sin(x * 2 * np.pi)) * np.pi)) ** 0.7
    near, gap, k = cells(r, 14, *bend(x, y, r, n, 0.03, 14), jitter=0.95)
    size = 0.32 + 0.2 * each(r, k)
    coral = step(0.0, 0.16, size - near + 0.09 * cloud(r, n, 1.0, 10, 120)) * (0.55 + 0.3 * each(r, k) + 0.3 * cloud(r, n, 0.9, 20, 200))
    weed = step(0.05, 0.4, cloud(r, n, 1.5, 4, 70)) * np.clip(0.6 + 0.6 * cloud(r, n, 0.8, 20, 260, stretch=(0.8, 1.6)), 0, 1)
    return np.clip(np.stack([ripples, coral, weed], -1), 0, 1)


def ripples(n, r):
    """Slopes of small wind waves in red and green, their height in blue. The crests run along x."""
    height = np.zeros((n, n))
    x, y = grid(n)
    for i in range(130):  # whole waves only, so that the picture repeats
        a = r.normal() * 0.6
        k = 7 + 46 * r.random() ** 1.5
        kx, ky = round(math.sin(a) * k), max(1, round(math.cos(a) * k))
        p = np.sin((x * kx + y * ky + r.random()) * 2 * np.pi)
        height += (1 - np.abs(p)) ** 1.6 * 2.2 / math.hypot(kx, ky) ** 1.05  # sharp crests and round troughs
    height = (height - height.mean()) / height.std()
    dx, dy = (np.roll(height, -1, 1) - np.roll(height, 1, 1)), (np.roll(height, -1, 0) - np.roll(height, 1, 0))
    size = np.hypot(dx, dy).std() * 4
    return np.clip(np.stack([0.5 + dx / size / 2, 0.5 + dy / size / 2, 0.5 + height / 6], -1), 0, 1)


def foam(n, r):
    """Red: lacy froth. Green: finer bubbles. Blue: soft clouds to break up edges."""
    x, y = bend(*grid(n), r, n, 0.03, 12)
    _, a, _ = cells(r, 9, x, y)
    _, b, _ = cells(r, 23, *bend(*grid(n), r, n, 0.015, 16))
    lace = (1 - step(0.02, 0.22, a)) * 0.75 + (1 - step(0.02, 0.26, b)) * 0.5
    bubbles = 1 - step(0.02, 0.34, cells(r, 48, *bend(*grid(n), r, n, 0.006, 20))[1])
    return np.clip(np.stack([lace * (0.65 + 0.5 * cloud(r, n, 1.5, 3, 40)), bubbles, cloud(r, n, 1.5, 3, 120) * 0.5 + 0.5], -1), 0, 1)


# --- leaves ---------------------------------------------------------------------------------------------


# Where each leaf is on the sheet: left, top, width and height in eighths. craft.py reads this.
LEAVES = {"palm": (0, 0, 2, 4), "palm_dry": (2, 0, 1, 4), "banana": (3, 0, 1, 4), "broad": (4, 0, 2, 2), "broad2": (6, 0, 2, 2), "bush": (4, 2, 2, 2), "flower": (6, 2, 2, 2),
          "grass": (0, 4, 2, 2), "reed": (2, 4, 2, 2), "fern": (4, 4, 2, 2), "grape": (6, 4, 2, 2), "cane": (0, 6, 1, 2), "corn": (1, 6, 1, 2), "agave": (2, 6, 2, 2),
          "net": (4, 6, 1, 2), "solid": (5, 6, 1, 1), "canvas": (5, 7, 1, 1), "vine": (6, 6, 2, 2)}


def leaves(n, r):
    """Every leaf in the game on one sheet with a clear background, drawn at twice the size."""
    big = 2 * n
    unit = big // 8
    from PIL import Image, ImageDraw, ImageFilter
    sheet = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    ground = Image.new("RGB", (big, big), "#6b9a3f")  # what a leaf's edge fades into, so that no dark rim shows

    def blade(draw, base, tip, wide, fill, back=0.0):
        """A pointed leaf, one half lighter than the other."""
        (x0, y0), (x1, y1) = base, tip
        dx, dy = x1 - x0, y1 - y0
        long = math.hypot(dx, dy) or 1
        nx, ny = -dy / long * wide, dx / long * wide
        mid = (x0 + dx * 0.42 + nx * back, y0 + dy * 0.42 + ny * back)
        dark = tuple(int(c * 0.78) for c in fill)
        draw.polygon([base, (mid[0] + nx, mid[1] + ny), tip], fill=(*fill, 255))
        draw.polygon([base, (mid[0] - nx, mid[1] - ny), tip], fill=(*dark, 255))

    def tone(names, t):
        t = min(max(t, 0), 0.999) * (len(names) - 1)
        a, b = rgb(names[int(t)]), rgb(names[int(t) + 1])
        return tuple(int(c * 255) for c in a * (1 - t % 1) + b * (t % 1))

    def place(name, paint, fill):
        x, y, w, h = (v * unit for v in LEAVES[name])
        tile = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        paint(ImageDraw.Draw(tile), w, h)
        sheet.paste(tile, (x, y))
        ground.paste(Image.new("RGB", (w, h), fill), (x, y))
        spread = tile
        for size in (3, 7, 15, 31):  # bleed the leaf's own colour outwards
            soft = spread.filter(ImageFilter.GaussianBlur(size))
            a = np.asarray(soft, float)
            solid = a[..., :3] / np.maximum(a[..., 3:] / 255, 1e-3)
            keep = np.asarray(ground.crop((x, y, x + w, y + h)), float)
            t = np.clip(a[..., 3:] / 40, 0, 1)
            ground.paste(Image.fromarray(np.uint8(np.clip(keep * (1 - t) + solid * t, 0, 255))), (x, y))

    def frond(greens, count, sag):
        def paint(d, w, h):
            mid = w / 2
            for i in range(count):  # from the tip down, so that the lower leaflets lie on top
                t = 1 - i / count
                y = h * (0.97 - 0.83 * t)
                reach = w * 0.47 * math.sin(math.pi * min(1, 0.03 + 0.95 * (1 - t) ** 0.72)) ** 0.62 * (0.9 + r.random() * 0.14)
                for s in (-1, 1):
                    drop = reach * (0.62 - 0.35 * (1 - t)) * (0.85 + 0.3 * r.random()) - sag * reach
                    blade(d, (mid, y), (mid + s * reach, y - drop), w * 0.026, tone(greens, 0.25 + 0.55 * r.random() + 0.15 * s))
            d.polygon([(mid - w * 0.022, h), (mid + w * 0.022, h), (mid + 1, h * 0.12), (mid - 1, h * 0.12)], fill=(*tone(greens, 0.95), 255))
        return paint

    def banana(d, w, h):
        mid = w / 2
        for i in range(30):
            y0, y1 = h * (0.9 - 0.86 * i / 30), h * (0.9 - 0.86 * (i + 1.04) / 30)
            wide = w * 0.45 * math.sin(math.pi * (0.1 + 0.86 * i / 30)) ** 0.6
            for s in (-1, 1):
                if r.random() < 0.1:
                    continue  # torn by the wind
                cut = wide * (0.88 + 0.12 * r.random())
                d.polygon([(mid, y0), (mid + s * cut, y0 - h * 0.035), (mid + s * cut, y1 - h * 0.028), (mid, y1)], fill=(*tone(("3f7f35", "6cae45", "a5d062"), 0.35 + 0.35 * r.random() + 0.18 * s), 255))
        d.polygon([(mid - w * 0.035, h), (mid + w * 0.035, h), (mid, h * 0.05)], fill=(*rgb255("cfe08a"), 255))

    def cluster(greens, count, size, wide, spread=0.46, blooms=None):
        """A bough: many leaves round a middle, the dark ones underneath."""
        def paint(d, w, h):
            for i in range(count):
                t = i / count
                a, away = r.random() * 2 * math.pi, (r.random() ** 0.6) * spread * (1 - 0.35 * t)
                x, y = w * (0.5 + math.cos(a) * away), h * (0.5 + math.sin(a) * away)
                turn = a + r.normal() * 0.7
                long = w * size * (0.75 + 0.5 * r.random())
                tip = (min(max(x + math.cos(turn) * long, 3), w - 3), min(max(y + math.sin(turn) * long, 3), h - 3))
                light = 0.12 + 0.62 * t + 0.2 * r.random() - 0.22 * math.sin(a) * away / spread
                blade(d, (x, y), tip, w * wide, tone(greens, light))
            for _ in range(60 if blooms else 0):
                a, away = r.random() * 2 * math.pi, (r.random() ** 0.6) * spread
                x, y, s = w * (0.5 + math.cos(a) * away), h * (0.5 + math.sin(a) * away), w * (0.014 + 0.016 * r.random())
                d.ellipse([x - s, y - s, x + s, y + s], fill=(*tone(blooms, r.random()), 255))
        return paint

    def round_leaves(d, w, h):
        for i in range(120):
            t = i / 120
            a, away = r.random() * 2 * math.pi, (r.random() ** 0.6) * 0.41 * (1 - 0.3 * t)
            x, y, s = w * (0.5 + math.cos(a) * away), h * (0.5 + math.sin(a) * away), w * (0.045 + 0.025 * r.random())
            c = tone(("3a6b38", "5f9447", "8fb85a", "c9b45c"), 0.1 + 0.55 * t + 0.3 * r.random())
            d.ellipse([x - s, y - s * 0.86, x + s, y + s * 0.86], fill=(*c, 255), outline=(*tuple(int(v * 0.72) for v in c), 255), width=2)
            d.line([(x - s * 0.7, y), (x + s * 0.7, y)], fill=(*rgb255("d98f62"), 255), width=2)

    def tuft(greens, count, wide, lean, heads=None):
        def paint(d, w, h):
            for i in range(count):
                x = w * (0.5 + (r.random() - 0.5) * 0.5)
                tip = (min(max(x + r.normal() * w * lean + (x - w / 2) * 0.7, 4), w - 4), h * (0.04 + 0.5 * r.random() ** 1.3))
                blade(d, (x, h), tip, w * wide, tone(greens, 0.1 + 0.75 * i / count + 0.15 * r.random()))
                if heads and i % 5 == 0:
                    d.ellipse([tip[0] - w * 0.014, tip[1] - 2, tip[0] + w * 0.014, tip[1] + h * 0.1], fill=(*rgb255(heads), 255))
        return paint

    def fan(greens, count, wide):
        """Leaves from one point at the foot, as an agave or a fern has."""
        def paint(d, w, h):
            for i in sorted(range(count), key=lambda i: -abs(i - (count - 1) / 2)):
                a = math.pi * (0.04 + 0.92 * i / (count - 1))
                long = w * 0.47 * (0.86 + 0.14 * r.random())
                blade(d, (w / 2, h * 0.97), (w / 2 + math.cos(a) * long, h * 0.97 - math.sin(a) * long * 1.75), w * wide, tone(greens, 0.2 + 0.6 * r.random()))
        return paint

    def stalks(greens, count, leafy):
        def paint(d, w, h):
            for i in range(count):
                x, top = w * (0.16 + 0.68 * (i + 0.5) / count), h * (0.10 + 0.14 * r.random())
                d.line([(x, h), (x + r.normal() * w * 0.03, top)], fill=(*tone(greens, 0.75), 255), width=int(w * 0.035))
                for j in range(leafy):
                    y, s = h - (h - top) * (0.25 + 0.75 * j / leafy), (-1) ** (i + j)
                    end = (min(max(x + s * w * (0.16 + 0.2 * r.random()), 3), w - 3), y - h * (0.03 + 0.1 * r.random()))
                    blade(d, (x, y), end, w * 0.03, tone(greens, 0.2 + 0.7 * r.random()))
        return paint

    def net(d, w, h):
        for i in range(-16, 25):
            for lean in (-2, 2):
                x = w * i / 8
                d.line([(x, 0), (x + lean * w, h)], fill=(*rgb255("a98d62"), 255), width=6)
        d.rectangle([2, 2, w - 3, h - 3], outline=(*rgb255("7b5a3a"), 255), width=12)

    def solid(d, w, h):
        """The shadowed heart of a bush, behind its leaves."""
        d.rectangle([0, 0, w, h], fill=(*rgb255("2f5f30"), 255))
        for _ in range(900):
            x, y = r.random() * w, r.random() * h
            blade(d, (x, y), (x + r.normal() * w * 0.06, y + r.normal() * w * 0.06), w * 0.018, tone(("254d28", "3a6f35", "52863e"), r.random()))

    def vine(d, w, h):
        cluster(("35662f", "5c953c", "93bf52"), 420, 0.055, 0.018, 0.47, ("d8407c", "f0709c", "ffb0c4"))(d, w, h)

    place("palm", frond(("2f6b33", "4f9440", "82bd4c", "b9d968"), 62, 0.10), "#5f9f42")
    place("palm_dry", frond(("7a5a30", "a98246", "d3ae66"), 40, 0.55), "#a07c44")
    place("banana", banana, "#6cae45")
    place("broad", cluster(("23512c", "3c7a36", "68a03f", "a3cb58"), 620, 0.075, 0.022), "#4c8a3a")
    place("broad2", cluster(("2b5a35", "4b8443", "86ab4a", "c4ce62"), 460, 0.095, 0.024), "#5b8f43")
    place("bush", cluster(("2a5530", "4a823a", "7fae48", "b7cf6a"), 560, 0.06, 0.020, 0.47), "#5a9040")
    place("flower", cluster(("2f6035", "4f8a40", "86b552"), 420, 0.065, 0.021, 0.46, ("e0457a", "ff7aa2", "ffd05e", "fff2c8")), "#5a9040")
    place("grass", tuft(("5e8f38", "86b548", "b7d162", "dbe08a"), 90, 0.013, 0.13), "#94bc50")
    place("reed", tuft(("8a8a42", "b5ab58", "dbc97a", "f0e2a0"), 70, 0.011, 0.10, "9a6b3a"), "#b9ad5e")
    place("fern", fan(("336b35", "5a9a42", "93c158"), 15, 0.030), "#5a9a42")
    place("grape", round_leaves, "#6a9a4a")
    place("cane", stalks(("5d8f3c", "93b950", "cbd77c"), 5, 7), "#93b950")
    place("corn", stalks(("4d8436", "7dae45", "d9c869"), 4, 6), "#7dae45")
    place("agave", fan(("5f8f74", "8fb995", "c3dcb4"), 11, 0.042), "#8fb995")
    place("net", net, "#a98d62")
    place("solid", solid, "#2f5f30")
    place("canvas", lambda d, w, h: d.rectangle([0, 0, w, h], fill=(250, 244, 228, 255)), "#faf4e4")
    place("vine", vine, "#5c953c")
    small, under = sheet.resize((n, n), Image.LANCZOS), ground.resize((n, n), Image.LANCZOS)
    a = np.asarray(small, float)
    out = a[..., :3] * (a[..., 3:] / 255) + np.asarray(under, float) * (1 - a[..., 3:] / 255)
    return Image.fromarray(np.dstack([np.uint8(np.clip(out, 0, 255)), np.uint8(a[..., 3])]), "RGBA")


def rgb255(hexcode):
    return tuple(int(hexcode[i:i + 2], 16) for i in (0, 2, 4))


# --- saving ---------------------------------------------------------------------------------------------


SURFACES = {f.__name__: size for f, size in ((wall, 1024), (plaster, 1024), (brick, 1024), (stone, 1024), (rubble, 1024), (cobble, 1024), (roof, 1024), (slate, 1024),
                                             (shingle, 1024), (thatch, 1024), (wood, 1024), (timber, 512), (door, 512), (shutter, 256), (pane, 256), (bark, 512), (rock, 2048),
                                             (sand, 1024), (grass, 1024), (scrub, 1024), (forest, 1024), (earth, 1024))}
CHANNELS = {f.__name__: size for f, size in ((seabed, 1024), (ripples, 1024), (foam, 1024))}


def picture(a, size=None):
    from PIL import Image
    made = Image.fromarray(np.uint8(np.clip(a, 0, 1) * 255 + 0.5))
    return made.resize((size, size), Image.BOX) if size and size != made.size[0] else made


def paint(name, out):
    out = pathlib.Path(out)
    r = rng(name)
    if name == "leaves":
        leaves(2048, r).save(out / "leaves.png", optimize=True)
    elif name in CHANNELS:
        picture(globals()[name](CHANNELS[name], r)).save(out / f"{name}.jpg", quality=92, subsampling=0)
    else:
        n = SURFACES[name]
        colour, height, rough, deep = globals()[name](n, r)
        picture(worn(colour, height)).save(out / f"{name}_colour.jpg", quality=88)
        picture(normal(height, deep * 2.2)).save(out / f"{name}_normal.jpg", quality=86)
        picture(rough, min(n, 512)).save(out / f"{name}_rough.jpg", quality=80)
    return name


def main(args):
    out = pathlib.Path(args[0])
    out.mkdir(parents=True, exist_ok=True)
    names = args[1:] or [*SURFACES, *CHANNELS, "leaves"]
    with ProcessPoolExecutor(3) as pool:
        list(pool.map(paint, names, [str(out)] * len(names)))


if __name__ == "__main__":
    main(sys.argv[1:])
