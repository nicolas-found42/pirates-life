"""Paints the rendered sets as ink and watercolour on chart paper, and makes the blank chart itself.

    python3 tools/blender/ink.py <work folder> <output folder> [scene ...]
"""
import json
import multiprocessing
import pathlib
import sys
import zlib

import numpy as np
from PIL import Image

PAPER, INK = (243, 231, 201), (43, 38, 32)
WIDE, HIGH = 1920, 1080


def rgb(c):
    if isinstance(c, str):
        c = [int(c[i:i + 2], 16) for i in (0, 2, 4)]
    return np.array(c, np.float32) / 255


def display(x):
    """Linear light to screen values."""
    x = np.clip(x, 0, 1)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - 0.055)


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def blur(x, r):
    """Three passes of a box, close enough to a soft brush."""
    r = int(max(1, r))
    for _ in range(3):
        for axis in (0, 1):
            pad = [(0, 0)] * x.ndim
            pad[axis] = (r + 1, r)
            c = np.cumsum(np.pad(x, pad, mode="edge"), axis=axis, dtype=np.float64)
            n = x.shape[axis]
            hi, lo = np.take(c, np.arange(2 * r + 1, 2 * r + 1 + n), axis), np.take(c, np.arange(0, n), axis)
            x = ((hi - lo) / (2 * r + 1)).astype(np.float32)
    return x


class Hand:
    """Everything irregular about paper, brush and pen. The same name always gives the same marks."""

    def __init__(self, name, wide=WIDE, high=HIGH):
        self.random = np.random.default_rng(zlib.crc32(name.encode()))
        self.wide, self.high = wide, high

    def noise(self, size, octaves=3, stretch=1.0):
        """Smooth noise about 0, with blotches `size` pixels across."""
        out, weight = np.zeros((self.high, self.wide), np.float32), 0
        for o in range(octaves):
            s = max(1.0, size / 2 ** o)
            grid = self.random.standard_normal((int(self.high / s) + 3, int(self.wide / (s * stretch)) + 3)).astype(np.float32)
            layer = Image.fromarray(grid, "F").resize((self.wide, self.high), Image.BICUBIC)
            out += np.asarray(layer) * 0.5 ** o
            weight += 0.25 ** o
        return out / weight ** 0.5

    def paper(self):
        fibre = self.noise(2.2, 2) * 0.012 + self.noise(5, 1, 6) * 0.006
        stain = self.noise(420, 3) * 0.018
        sheet = rgb(PAPER) * (1 + (fibre + stain)[..., None])
        return sheet - np.clip(self.noise(260, 3), 0, 3)[..., None] * np.array([0.006, 0.012, 0.022], np.float32)


def shift(x, dx, dy):
    """Moves every pixel a little, as an unsteady hand would."""
    h, w = x.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    return x[np.clip(np.rint(yy + dy), 0, h - 1).astype(np.int32), np.clip(np.rint(xx + dx), 0, w - 1).astype(np.int32)]


def outlines(depth, facing, mark, far):
    """Pen lines, at twice the size: strong round shapes, light on folds and changes of paint."""
    near = 1 / np.maximum(depth, 0.1)
    near = np.where(depth > 0, near, 0)
    strong = np.zeros_like(near)
    light = np.zeros_like(near)
    for axis in (0, 1):
        a, c = np.roll(near, 1, axis), np.roll(near, -1, axis)
        bend = np.abs(a + c - 2 * near) / np.maximum(np.maximum(a, c), 1e-5)
        strong = np.maximum(strong, ramp(bend, 0.02, 0.05))
        turn = 1 - np.sum(facing * np.roll(facing, 1, axis), axis=2)
        light = np.maximum(light, ramp(turn, 0.12, 0.5) * 0.75)
        light = np.maximum(light, (np.abs(mark - np.roll(mark, 1, axis)) > 0.004) * 0.6)
    for edge in (strong, light):
        edge[:3], edge[-3:], edge[:, :3], edge[:, -3:] = 0, 0, 0, 0
    away = np.where(depth > 0, np.clip(1.1 - depth / far * 0.6, 0.22, 1), 0.6)
    away = np.maximum(away, np.maximum(np.roll(away, 1, 0), np.roll(away, 1, 1)))
    # Fine lines run together in the distance, so let them go.
    crowd = blur(light, 9)
    light = light * np.clip(1.25 - crowd * 2.4, 0.12, 1)
    thick = np.clip(blur(strong, 1) * 2.6, 0, 1)
    thin = np.clip(blur(light, 1) * 1.7, 0, 1)
    return np.maximum(thick * np.clip(away * 1.1, 0, 1), thin * away ** 1.5 * 0.8)


def half(x):
    return (x[::2, ::2] + x[1::2, ::2] + x[::2, 1::2] + x[1::2, 1::2]) / 4


def paint_sky(hand, look):
    y = (1 - np.arange(HIGH, dtype=np.float32) / HIGH)[:, None]
    base = look["horizon"]
    up = np.clip((y - base) / max(0.15, 1 - base), 0, 1) + hand.noise(300, 3, 2.5) * 0.09
    top, low = rgb(look["sky"][0]), rgb(look["sky"][1])
    sky = low + (top - low) * ramp(up, 0.05, 0.75)[..., None]
    # Dry patches of bare paper are the clouds.
    cloud = ramp(hand.noise(170, 4, 2.6) + 0.5 * np.exp(-((up - 0.45) / 0.25) ** 2), 0.35, 1.25) * look["clouds"] * 1.5
    sky = sky + (rgb(PAPER) * 1.01 - sky) * np.clip(cloud, 0, 0.92)[..., None]
    if "disc" in look:
        cx, cy, r = look["disc"]
        yy, xx = np.mgrid[0:HIGH, 0:WIDE].astype(np.float32)
        d = np.hypot((xx - cx * WIDE) / HIGH, yy / HIGH - cy) / r + hand.noise(50, 2) * 0.012
        glow = np.exp(-np.maximum(d - 1, 0) * 0.9) * 0.55
        sky = sky + (rgb("fff0c4") - sky) * glow[..., None]
        sky = sky + (rgb("fff7df") - sky) * (1 - ramp(d, 0.97, 1.03))[..., None]
        sky = sky - 0.12 * (np.exp(-((d - 1.02) / 0.03) ** 2))[..., None] * np.array([0.2, 0.7, 1], np.float32)
    return sky


def picture(job):
    work, out, name = job
    data = np.load(work / f"{name}.npz")
    look = json.loads((work / f"{name}.json").read_text())
    hand = Hand(name)
    flat, light = data["flat"].astype(np.float32), data["light"].astype(np.float32)
    cover = np.clip(data["cover"].astype(np.float32), 0, 1)[..., None]
    colour = display(np.where(cover > 0.02, flat / np.maximum(cover, 0.02), 0))
    lit = np.where(cover > 0.02, light / np.maximum(cover, 0.02), 1)

    # Colour is laid down after the drawing and never quite meets it.
    dx, dy = hand.noise(46, 2) * 1.8, hand.noise(46, 2) * 1.8
    colour, lit, cover = shift(colour, dx, dy), shift(blur(lit, 2), dx, dy), shift(cover, dx, dy)
    tone = lit @ np.array([0.3, 0.55, 0.15], np.float32) * look["exposure"]
    # Shade gathers behind and beneath whatever stands in front.
    near = half(np.where(data["depth"][..., 0] > 0, 1 / np.maximum(data["depth"][..., 0], 0.1), 0))
    behind = np.clip((blur(near, 16) - near) / np.maximum(near, 1e-5), 0, 0.3)
    tone = tone * (1 - 0.75 * shift(behind, dx, dy)) + hand.noise(26, 2) * 0.016
    first, second = ramp(tone, 0.52, 0.66), ramp(tone, 0.24, 0.36)
    tint = np.array([0.46, 0.45, 0.55], np.float32)
    middle = np.array([0.74, 0.74, 0.80], np.float32) if "warm" not in look else np.array([0.86, 0.83, 0.79], np.float32)
    shade = tint + (middle - tint) * second[..., None]
    shade = shade + (1 - shade) * first[..., None]
    if "warm" in look:  # firelight
        shade = shade * (1 + (np.array([1.06, 0.93, 0.74], np.float32) - 1) * look["warm"] * 2 * (0.4 + 0.6 * first[..., None]))
    grey = colour.mean(axis=2, keepdims=True)
    colour = np.clip(grey + (colour - grey) * 0.98, 0, 1) * 0.94 + 0.06
    wash = colour * shade * np.array(look["sun"], np.float32) ** 0.35
    distance = half(data["depth"][..., 0])
    haze = np.where(distance > 0, 1 - np.exp(-distance / look["far"] * 0.55), 0)
    haze = shift(haze, dx, dy)[..., None] * 0.72
    sky = paint_sky(hand, look)
    air = rgb(look["sky"][1]) * 0.5 + rgb(look["sky"][0]) * 0.5
    wash = wash + (air - wash) * haze
    wash = sky * (1 - cover) + wash * cover

    # Pigment gathers at the edge of each wash and settles into the grain.
    level = wash.mean(axis=2)
    pool = np.clip(blur(level, 5) - level, 0, 0.2)
    grain, bloom = hand.noise(2.6, 2), hand.noise(150, 4)
    strength = 1 + pool * 1.5 + bloom * 0.075 + grain * 0.05 * (1 - level)
    paper = hand.paper()
    pigment = np.clip(1 - wash / rgb(PAPER), 0, 1)
    pigment = np.clip(pigment * strength[..., None] + pool[..., None] * 0.35, 0, 0.97) * look["wash"]

    # Leave a bare, uneven margin, and let the side under the menu run dry.
    yy, xx = np.mgrid[0:HIGH, 0:WIDE].astype(np.float32)
    rim = np.minimum(np.minimum(xx, WIDE - xx), np.minimum(yy, HIGH - yy) * 1.1) + hand.noise(120, 4) * 16 + hand.noise(14, 2) * 3
    mask = ramp(rim, 26, 40)
    edge = np.exp(-((rim - 42) / 7) ** 2) * 0.16
    across = xx / WIDE + hand.noise(260, 3) * 0.05
    if look.get("side") == "left":
        across = 1 - across
    quiet = 1 - look["calm"] * ramp(across, 0.5, 0.86)
    pigment = np.clip(pigment * (1 + edge[..., None]), 0, 0.97) * (mask * quiet)[..., None]
    page = paper * (1 - pigment)

    # Then the pen.
    lines = outlines(data["depth"][..., 0], data["facing"].astype(np.float32), data["mark"][..., 0].astype(np.float32), look["far"])
    lines = half(lines)
    lines = shift(lines, hand.noise(60, 2) * 1.1, hand.noise(60, 2) * 1.1)
    press = np.clip(0.86 + hand.noise(34, 3) * 0.2, 0.35, 1)
    lines = lines * press * ramp(rim, 14, 30) * (1 - 0.45 * (1 - quiet))
    page = page + (rgb(INK) - page) * np.clip(lines, 0, 0.94)[..., None]

    # A few drops off the brush.
    for _ in range(26):
        x, y, r = hand.random.random() * WIDE, hand.random.random() * HIGH, 0.8 + hand.random.random() ** 3 * 4
        x0, y0 = int(max(0, x - 8)), int(max(0, y - 8))
        patch = page[y0:y0 + 17, x0:x0 + 17]
        py, px = np.mgrid[y0:y0 + patch.shape[0], x0:x0 + patch.shape[1]]
        patch *= 1 - 0.22 * (1 - ramp(np.hypot(px - x, py - y), r - 0.7, r + 0.7))[..., None]
    save(page, out / f"{name}.jpg")
    return name


def save(page, path):
    image = Image.fromarray((np.clip(page, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB")
    for quality in (88, 84, 80, 76):  # busy pictures are squeezed a little harder
        image.save(path, quality=quality, optimize=True, progressive=True, subsampling="4:2:0")
        if path.stat().st_size < 500_000:
            break


def chart_paper(out):
    """A blank sheet: folded, handled, foxed and browned at the edges."""
    wide, high = 2048, 1280
    hand = Hand("chart_paper", wide, high)
    page = hand.paper()
    yy, xx = np.mgrid[0:high, 0:wide].astype(np.float32)
    rim = np.minimum(np.minimum(xx, wide - xx), np.minimum(yy, high - yy)) + hand.noise(150, 5) * 12
    brown = np.exp(-np.maximum(rim + 24, 0) / 42) * 0.34 + np.exp(-np.maximum(rim, 0) / 240) * 0.10
    page = page * (1 - brown[..., None] * np.array([0.55, 0.85, 1.35], np.float32))
    for axis, places in ((xx, (0.25, 0.5, 0.75)), (yy, (1 / 3, 2 / 3))):  # creases
        size = wide if axis is xx else high
        for p in places:
            d = axis - p * size + hand.noise(200, 2) * 1.2
            worn = np.clip(0.75 + hand.noise(70, 3) * 0.5, 0.1, 1.4)
            page = page * (1 - (np.exp(-(d / 1.6) ** 2) * 0.10 * worn)[..., None]) + (np.exp(-((d - 3.2) / 2.2) ** 2) * 0.035 * worn)[..., None]
            page = page * (1 - (np.exp(-np.abs(d) / 26) * 0.028)[..., None] * np.array([0.6, 1, 1.5], np.float32))
    for _ in range(4):  # tide marks
        cx, cy, r = hand.random.random() * wide, hand.random.random() * high, 90 + hand.random.random() * 190
        d = np.hypot(xx - cx, yy - cy) + hand.noise(90, 3) * 18
        mark = np.exp(-((d - r) / 5) ** 2) * 0.05 + (1 - ramp(d, r - 12, r)) * 0.018
        page = page * (1 - mark[..., None] * np.array([0.6, 1, 1.5], np.float32))
    for _ in range(90):  # foxing
        cx, cy, r = hand.random.random() * wide, hand.random.random() * high, 1.2 + hand.random.random() ** 4 * 9
        x0, y0, n = int(max(0, cx - 24)), int(max(0, cy - 24)), 49
        patch = page[y0:y0 + n, x0:x0 + n]
        py, px = np.mgrid[y0:y0 + patch.shape[0], x0:x0 + patch.shape[1]]
        patch *= 1 - 0.13 * np.exp(-(np.hypot(px - cx, py - cy) / r) ** 2)[..., None] * np.array([0.5, 1, 1.4], np.float32)
    save(page, out / "chart_paper.jpg")


def main(args):
    work, out, names = pathlib.Path(args[0]), pathlib.Path(args[1]), args[2:]
    out.mkdir(parents=True, exist_ok=True)
    ready = sorted(p.stem for p in work.glob("*.npz"))
    with multiprocessing.Pool(min(6, multiprocessing.cpu_count())) as pool:
        for done in pool.imap(picture, [(work, out, n) for n in ready if not names or n in names]):
            print("  painted", done)
    if not names or "chart_paper" in names:
        chart_paper(out)


if __name__ == "__main__":
    main(sys.argv[1:])
