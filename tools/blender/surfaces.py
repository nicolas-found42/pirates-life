"""Paints the surfaces every ship shares: planks, paint, gilding, canvas, rope and iron.

    python3 tools/blender/surfaces.py game/art/textures

Each surface is a set of tiles: <name>_colour.jpg, <name>_normal.jpg and <name>_rough.jpg. The game lays them on every
material with that name and multiplies them by its colour, so the pictures are kept light. Their size in metres is TILE
in shape.py. All of them repeat without a seam, and the same script always gives the same files.
"""
import pathlib
import sys

import numpy as np
from PIL import Image, ImageFile

ImageFile.MAXBLOCK = 1 << 24  # room to write a noisy picture in one go


def noise(high, wide, seed, long=1.0, rough=1.0, coarse=2.0):
    """Cloudy noise that wraps round. `long` stretches it sideways, `rough` keeps more of the fine grain."""
    white = np.random.default_rng(seed).standard_normal((high, wide))
    fy = np.fft.fftfreq(high)[:, None] * high
    fx = np.fft.rfftfreq(wide)[None, :] * wide * long * high / wide
    f = np.hypot(fx, fy)
    out = np.fft.irfft2(np.fft.rfft2(white) / (f + coarse) ** (2.0 / rough), s=(high, wide))
    out -= out.mean()
    return out / out.std()


def soft(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def normals(height, strength):
    """A height map, in pixels, turned into the blue picture a normal map is."""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength / 2
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength / 2
    n = np.dstack([-dx, dy, np.ones_like(dx)])
    return n / np.linalg.norm(n, axis=2, keepdims=True) * 0.5 + 0.5


def save(folder, name, colour, height, rough, strength=1.0, small=2, quality=88):
    def put(kind, a, scale=1, **how):
        image = Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))
        if scale > 1:
            image = image.resize((image.width // scale, image.height // scale), Image.LANCZOS)
        image.save(folder / f"{name}_{kind}.jpg", quality=quality, optimize=True, **how)
    put("colour", colour)
    put("normal", normals(height, strength), subsampling=0)
    put("rough", np.dstack([rough] * 3), small)


def strakes(high, wide, rows, seed, joints=2, jitter=0.2):
    """Rows of planks with staggered ends. Gives each pixel its plank's number and how far it is from the plank's edges."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:high, 0:wide].astype(float)
    tall = high / rows
    row = (y // tall).astype(int)
    edge = np.minimum(y % tall, tall - y % tall)
    plank, end = np.zeros((high, wide), int), np.full((high, wide), 1e9)
    for r in range(rows):
        cuts = np.sort((np.arange(joints) / joints + (r * 0.382) % 1 + rng.uniform(-jitter, jitter) / joints) % 1) * wide
        here = row == r
        px = x[here]
        plank[here] = r * joints + np.searchsorted(cuts, px) % joints
        for c in cuts:
            d = np.abs(px - c)
            end[here] = np.minimum(end[here], np.minimum(d, wide - d))
    return plank, edge + 0.5, end, y % tall / tall


def per(plank, seed, low, high):
    """A random amount for each plank."""
    return np.random.default_rng(seed).uniform(low, high, plank.max() + 1)[plank]


def grain(plank, seed, long=22.0, rough=1.5):
    """Wood grain that is different on every plank."""
    high, wide = plank.shape
    n = noise(high, wide, seed, long, rough, 6)
    shift = np.random.default_rng(seed + 1).integers(0, wide, plank.max() + 1)[plank]
    x = (np.arange(wide)[None, :] + shift) % wide
    return n[np.arange(high)[:, None], x]


def nails(high, wide, rows, across, size, inset=0.24):
    """Pairs of treenails where each plank crosses a frame."""
    y, x = np.mgrid[0:high, 0:wide].astype(float)
    tall, step = high / rows, wide / across
    dx = (x + step / 2) % step - step / 2 + np.where((y // tall) % 2, 4, -4)
    v = y % tall / tall
    dy = np.minimum(np.abs(v - inset), np.abs(v - 1 + inset)) * tall
    return 1 - soft(np.hypot(dx, dy), size * 0.6, size * 1.3)


def tinted(shade, warm):
    """Grey turned into a colour that grows warmer as it darkens."""
    shade = shade[..., None]
    return shade * (1 - (1 - shade) * np.array(warm))


def planks(folder):
    high, wide = 1024, 2048
    plank, edge, end, v = strakes(high, wide, 16, 3)
    g, cloud, streak = grain(plank, 11), noise(high, wide, 12, 1.5, 1.0), noise(high, wide, 13, 0.12, 1.1, 4)
    seam = 1 - soft(np.minimum(edge, end), 0.8, 3.6)
    pin = nails(high, wide, 16, 8, 3.0)
    crack = soft(-grain(plank, 15, 60, 1.25), 2.0, 2.9)
    shade = per(plank, 4, 0.82, 0.99) + g * 0.035 + cloud * 0.03 - soft(streak, 0.6, 2.6) * 0.08
    shade += 0.05 * soft(v, 0.35, 0.05) - 0.10 * soft(v, 0.78, 1.0)  # each strake catches the light along its upper edge
    shade *= 1 - 0.62 * seam - 0.3 * pin - 0.28 * crack
    height = soft(np.minimum(edge, end), 0, 6) * 5 + g * 0.45 + per(plank, 5, 0, 1.6) - pin * 1.6 - crack * 1.5
    save(folder, "planks", tinted(shade, (0.0, 0.10, 0.24)), height, 0.74 - g * 0.04 + cloud * 0.03 + seam * 0.2, 0.55)


def band(folder):
    high, wide = 1024, 2048
    plank, edge, end, v = strakes(high, wide, 16, 23)
    g, cloud, chips = grain(plank, 31), noise(high, wide, 32, 1.0), noise(high, wide, 33, 5.0, 1.35, 5)
    seam = 1 - soft(np.minimum(edge, end), 0.6, 2.8)
    chip = soft(chips + seam * 0.9, 1.9, 2.3)
    shade = per(plank, 24, 0.92, 1.0) + g * 0.014 + cloud * 0.022 + 0.03 * soft(v, 0.3, 0.05) - 0.06 * soft(v, 0.8, 1.0)
    shade *= 1 - 0.45 * seam
    colour = tinted(shade, (0.0, 0.05, 0.12))
    bare = tinted(0.62 + g * 0.08, (0.0, 0.25, 0.5))
    colour += (bare - colour) * chip[..., None] * 0.8
    save(folder, "band", colour, soft(np.minimum(edge, end), 0, 6) * 3.2 + g * 0.2 - chip * 1.1, 0.5 + cloud * 0.05 + chip * 0.35, 0.55)


def deck(folder):
    high, wide = 1024, 2048
    plank, edge, end, _ = strakes(high, wide, 16, 43, 2)
    g, cloud, stain = grain(plank, 51, 26, 1.6), noise(high, wide, 52, 1.0), noise(high, wide, 53, 2.0, 0.9, 3)
    tar = 1 - soft(np.minimum(edge, end), 1.8, 3.6)
    pin = nails(high, wide, 16, 8, 2.6, 0.3)
    shade = per(plank, 44, 0.84, 1.0) + g * 0.04 + cloud * 0.025 - soft(stain, 0.8, 2.6) * 0.13
    shade *= 1 - 0.7 * tar - 0.24 * pin
    save(folder, "deck", tinted(shade, (0.0, 0.10, 0.28)), soft(np.minimum(edge, end), 0, 5) * 3 + g * 0.5 + per(plank, 45, 0, 1), 0.82 + g * 0.03 - tar * 0.25, 0.5)


def spar(folder):
    high, wide = 512, 1024
    whole = np.zeros((high, wide), int)
    g, fine, cloud = grain(whole, 61, 30, 1.4), grain(whole, 62, 40, 1.8), noise(high, wide, 63, 3.0)
    crack = soft(-noise(high, wide, 64, 34, 1.25, 4), 1.7, 2.5)
    shade = 0.88 + g * 0.05 + fine * 0.03 + cloud * 0.03
    save(folder, "spar", tinted(shade * (1 - 0.5 * crack), (0.0, 0.14, 0.32)), g * 0.8 + fine * 0.5 - crack * 3, 0.62 - g * 0.04 + crack * 0.3, 0.5)


def sail(folder):
    high = wide = 2048
    y, x = np.mgrid[0:high, 0:wide].astype(float)
    cloth = wide / 8  # eight cloths to the tile, each a metre wide
    u = x % cloth
    seam = np.exp(-((u - 6) / 2.2) ** 2) + np.exp(-((u - 24) / 2.2) ** 2)
    lap = soft(u, 0, 4) * (1 - soft(u, 26, 30))
    stitch = (np.exp(-((u - 10) / 1.6) ** 2) + np.exp(-((u - 20) / 1.6) ** 2)) * (np.sin(y * 2 * np.pi / 16) > 0.1)
    weave = np.sin(x * np.pi / 2) * np.sin(y * np.pi / 2)
    slub = noise(high, wide, 71, 0.05, 1.7, 30) + noise(high, wide, 72, 20, 1.7, 30)
    crease, cloud, stain = noise(high, wide, 73, 0.45, 1.05, 4), noise(high, wide, 74, 1.0, 1.0, 1.5), noise(high, wide, 75, 0.35, 1.0, 2)
    tone = np.random.default_rng(76).uniform(0.945, 1.0, 8)[(x // cloth).astype(int)]
    shade = 0.965 * tone + weave * 0.008 + slub * 0.009 + crease * 0.012 + cloud * 0.012 - seam * 0.14 - stitch * 0.09 - lap * 0.035
    colour = tinted(shade, (0.0, 0.18, 0.5))
    # Weather: salt green in the damp folds and rust where the iron has wept.
    damp, rust = soft(cloud, 0.7, 2.4)[..., None], soft(stain, 1.0, 2.8)[..., None]
    colour *= 1 - damp * np.array([0.085, 0.03, 0.075])
    colour *= 1 - rust * np.array([0.02, 0.075, 0.20])
    height = crease * 5 + lap * 1.6 - stitch * 1.0 + weave * 0.35 + slub * 0.25 - seam * 0.8
    save(folder, "sail", colour, height, 0.9 + cloud * 0.02, 0.5, 4, 84)


def stamp(height, cy, cx, ry, rx, turn, peak):
    """Raises one smooth bump, wrapping round the edges."""
    high, wide = height.shape
    r = int(max(ry, rx)) + 2
    yy, xx = np.mgrid[-r:r + 1, -r:r + 1].astype(float)
    c, s = np.cos(turn), np.sin(turn)
    a, b = (xx * c + yy * s) / rx, (-xx * s + yy * c) / ry
    bump = peak * np.sqrt(np.clip(1 - a * a - b * b, 0, 1))
    rows, cols = (np.arange(-r, r + 1) + int(cy)) % high, (np.arange(-r, r + 1) + int(cx)) % wide
    at = np.ix_(rows, cols)
    height[at] = np.maximum(height[at], bump)


def scroll(height, cy, cx, size, start, way, turns=1.6, thick=0.13):
    """An acanthus scroll: a stem winding in to a rosette, with leaves breaking from its back."""
    n = int(90 * turns)
    for i in range(n):
        t = i / n
        angle, r = start + way * t * turns * 2 * np.pi, size * (1 - t) ** 0.8
        y, x = cy + np.sin(angle) * r, cx + np.cos(angle) * r
        w = size * thick * (1 - 0.55 * t)
        stamp(height, y, x, w, w, 0, 0.75)
        if i % 9 == 4 and t < 0.75:
            lean = angle + way * 0.7
            for k, q in ((1.0, 1.0), (0.55, 0.75)):
                out = w * 1.1 + size * 0.15 * k * (1 - 0.5 * t)
                stamp(height, y + np.sin(lean) * out, x + np.cos(lean) * out, size * 0.055 * q, size * 0.17 * q * (1 - 0.4 * t), lean, 0.6)
    for k in range(6):
        a = k * np.pi / 3
        stamp(height, cy + np.sin(a) * size * 0.1, cx + np.cos(a) * size * 0.1, size * 0.07, size * 0.07, 0, 0.8)
    stamp(height, cy, cx, size * 0.07, size * 0.07, 0, 1.0)


GOLD, UMBER = np.array([1.0, 0.80, 0.42]), np.array([0.20, 0.115, 0.06])


def gilt(relief, wear, ground):
    """Gold leaf over carving: bright on the high places, brown in the hollows, rubbed through here and there."""
    lit = soft(relief, 0.06, 0.55)[..., None]
    colour = ground + (GOLD * (0.72 + 0.28 * soft(relief, 0.3, 0.95))[..., None] - ground) * lit
    rubbed = (soft(wear, 1.1, 2.2) * 0.45)[..., None]
    return colour * (1 - rubbed) + np.array([0.55, 0.33, 0.16]) * rubbed


def carving(folder):
    size = 1024
    relief = np.zeros((size, size))
    for row in range(2):
        for i in range(2):
            way = 1 if (i + row) % 2 else -1
            scroll(relief, size * (0.25 + row / 2), size * (0.25 + i / 2 + row * 0.25), size * 0.205, np.pi * (0.5 if way > 0 else 1.5) + np.pi * row, way)
            stamp(relief, size * (0.25 + row / 2), size * (0.5 + i / 2 + row * 0.25), size * 0.07, size * 0.032, 0, 0.9)
            for lean in (-0.8, 0.8):
                stamp(relief, size * (0.25 + row / 2), size * (0.5 + i / 2 + row * 0.25), size * 0.09, size * 0.024, lean, 0.7)
    for row in (0, 0.5):  # beaded borders between the rows
        for i in range(32):
            stamp(relief, size * row, size * (i + 0.5) / 32, 11, 11, 0, 0.8)
        for d in (-20, 20):
            y = (np.arange(size) - size * row + size / 2) % size - size / 2
            relief = np.maximum(relief, (0.55 * np.sqrt(np.clip(1 - ((y - d) / 5) ** 2, 0, 1)))[:, None])
    wear = noise(size, size, 81, 1, 1.3)
    save(folder, "carving", gilt(relief, wear, UMBER * 0.72), relief * 26 + wear * 0.2, 0.72 - soft(relief, 0.1, 0.6) * 0.34, 0.6)


def trim(folder):
    high, wide = 512, 1024
    y, x = np.mgrid[0:high, 0:wide].astype(float)
    g, wear = grain(np.zeros((high, wide), int), 91, 16, 1.5), noise(high, wide, 92, 1.6, 1.3)
    # A running leaf, shallow enough that a rail reads as one clean line from afar.
    step = wide / 16
    side = np.where((y // (high / 4)) % 2, 1, -1)
    phase = ((x + side * np.abs((y % (high / 4)) - high / 8) * 0.6) % step) / step
    leaf = np.sin(phase * np.pi) ** 0.7 * np.sin((y % (high / 4)) / (high / 4) * np.pi) ** 0.6
    shade = 0.86 + leaf * 0.12 + g * 0.018 + wear * 0.015
    colour = tinted(shade, (0.0, 0.28, 0.75))
    rubbed = (soft(wear, 1.4, 2.5) * 0.4)[..., None]
    colour = colour * (1 - rubbed) + np.array([0.66, 0.45, 0.28]) * rubbed
    save(folder, "trim", colour, leaf * 7 + g * 0.4, 0.42 + soft(wear, 1.0, 2.5) * 0.35 + (1 - leaf) * 0.08, 0.5)


def iron(folder):
    size = 512
    dents, rust, fine = noise(size, size, 101, 1, 1.25, 12), noise(size, size, 102, 1, 1.4), noise(size, size, 103, 1, 1.9, 40)
    colour = tinted(0.8 + dents * 0.05 + fine * 0.03, (0, 0, 0))
    bloom = (soft(rust, 0.9, 2.4) * 0.6)[..., None]
    colour = colour * (1 - bloom) + np.array([0.95, 0.62, 0.42]) * bloom * 0.9
    save(folder, "iron", colour, dents * 1.6 + fine * 0.3, 0.5 + soft(rust, 0.6, 2.2) * 0.35, 0.6)


def rope(folder):
    high, wide = 128, 512
    y, x = np.mgrid[0:high, 0:wide].astype(float)
    lay = (x / wide * 8 + y / high * 2) % 1  # strands wind round as they run
    strand = np.sin(lay * np.pi)
    yarn = np.sin((x / wide * 8 + y / high * 2) * 2 * np.pi * 5 + strand * 3)
    fuzz = noise(high, wide, 111, 1, 1.7, 20)
    shade = 0.5 + 0.45 * strand ** 0.6 + yarn * 0.04 + fuzz * 0.03
    save(folder, "rope", tinted(shade, (0.0, 0.08, 0.2)), strand * 9 + yarn * 0.6, 0.9 + fuzz * 0.02, 0.6, 1)


def keel(folder):
    high, wide = 1024, 1024
    plank, edge, end, _ = strakes(high, wide, 16, 123, 1)
    g, weed, cloud = grain(plank, 121), noise(high, wide, 122, 0.8, 1.3, 4), noise(high, wide, 124)
    rng = np.random.default_rng(125)
    shells = np.zeros((high, wide))
    for cy, cx, r in zip(rng.uniform(0, high, 420), rng.uniform(0, wide, 420), rng.uniform(2.5, 6.5, 420)):
        if weed[int(cy) % high, int(cx) % wide] > 0.1:
            stamp(shells, cy, cx, r, r, 0, 1)
    seam = 1 - soft(np.minimum(edge, end), 0.8, 3.6)
    shade = per(plank, 126, 0.72, 0.9) + g * 0.04 + cloud * 0.04
    colour = tinted(shade * (1 - 0.5 * seam), (0.0, 0.10, 0.22))
    green = (soft(weed, 0.4, 1.8) * 0.6)[..., None]
    colour = colour * (1 - green) + np.array([0.52, 0.62, 0.42]) * green
    colour += (0.92 - colour) * (soft(shells, 0.1, 0.8) * 0.7)[..., None]
    save(folder, "keel", colour, soft(np.minimum(edge, end), 0, 6) * 4 + g * 0.4 + shells * 6, 0.7 - green[..., 0] * 0.3, 0.55)


def main(out):
    out = pathlib.Path(out)
    out.mkdir(parents=True, exist_ok=True)
    for surface in (planks, band, deck, spar, sail, carving, trim, iron, rope, keel):
        surface(out)


if __name__ == "__main__":
    main(sys.argv[1])
