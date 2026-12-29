#!/usr/bin/env python3
"""Paint the interface's paper: rag sheets, painted buttons, wax seal and vignette.

Reads the toned parchment tile produced by MaterialCraft and LightCraft
(docs/design/ui/sources/paper-graded.png) and writes the tiles in game/art/ui.
The same script on the same machine gives the same files.

    python3 tools/ui/paint.py
"""
from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "docs" / "design" / "ui" / "sources" / "paper-graded.png"
OUT = ROOT / "game" / "art" / "ui"


def smoothstep(a: float, b: float, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def fft_noise(n: int, beta: float, seed: int) -> np.ndarray:
    """Tileable cloud noise with a 1/f spectrum."""
    rng = np.random.default_rng(seed)
    white = rng.normal(size=(n, n))
    f = np.fft.fft2(white)
    fy = np.fft.fftfreq(n)[:, None]
    fx = np.fft.fftfreq(n)[None, :]
    r = np.sqrt(fx * fx + fy * fy)
    r[0, 0] = 1
    filt = 1.0 / (r ** beta)
    filt[0, 0] = 0
    out = np.real(np.fft.ifft2(f * filt))
    out -= out.mean()
    out /= out.std() + 1e-9
    return out


def rounded_rect_sdf(X, Y, cx, cy, hw, hh, r):
    """Signed distance to a rounded rectangle; negative inside."""
    dx = np.abs(X - cx) - (hw - r)
    dy = np.abs(Y - cy) - (hh - r)
    outside = np.sqrt(np.maximum(dx, 0) ** 2 + np.maximum(dy, 0) ** 2)
    inside = np.minimum(np.maximum(dx, dy), 0)
    return outside + inside - r


def paper_tile(source: Path, size: int = 512) -> np.ndarray:
    img = Image.open(source).convert("RGB")
    if img.size != (size, size):
        img = img.resize((size, size), Image.Resampling.LANCZOS)
    return np.asarray(img).astype(np.float64) / 255.0


def grain_layer(w: int, h: int, seed: int = 1, amount: float = 0.035) -> np.ndarray:
    rng = np.random.default_rng(seed)
    return 1.0 + np.clip(rng.normal(0, 1, (h, w, 1)), -2, 2) * amount


def make_panel(tile: np.ndarray, out: Path, size: int = 640, seed: int = 3) -> None:
    """A 640px sheet whose 512px middle tiles and whose edge is cut by hand."""
    reps = size // 512 + 1
    P = np.tile(tile, (reps, reps, 1))[:size, :size, :]
    Y, X = np.mgrid[0:size, 0:size].astype(np.float64) + 0.5
    cx = cy = size / 2
    hw, hh, r = size / 2 - 18, size / 2 - 17, 17
    base = rounded_rect_sdf(X, Y, cx, cy, hw, hh, r)
    edge_wave = fft_noise(size, 2.1, seed) * 2.0 + fft_noise(size, 1.15, seed + 5) * 0.35
    d = base + edge_wave
    inside = np.clip(-d, 0, None)
    mask = np.minimum((d < 0).astype(np.float64), np.clip(1.0 - (d + 0.5), 0, 1))

    # Warm dye gathers near the cut; a pale fibre edge just inside it.
    burn = 1.0 - smoothstep(0.0, 42.0, inside)
    burn2 = 1.0 - smoothstep(0.0, 12.0, inside)
    rgb = P.copy()
    dye = np.array([0.80, 0.69, 0.50])
    rgb = rgb * (1 - (burn * 0.45)[..., None]) + (rgb * dye) * (burn * 0.45)[..., None]
    rgb *= (1 - burn2 * 0.10)[..., None]
    rim = np.exp(-(((inside - 1.6) / 1.1) ** 2))
    rgb = np.clip(rgb + rim[..., None] * np.array([0.14, 0.12, 0.08]), 0, 1)

    # A little foxing, only in the border so the middle stays calm under type.
    rng = np.random.default_rng(seed + 30)
    fox = Image.new("L", (size, size), 0)
    fd = ImageDraw.Draw(fox)
    for _ in range(90):
        side = rng.integers(0, 4)
        t = rng.uniform(16, size - 16)
        off = rng.uniform(8, 38)
        x, y = [(t, off), (size - t, off), (off, t), (off, size - t)][side]
        rr = rng.uniform(0.7, 2.4)
        fd.ellipse((x - rr, y - rr, x + rr, y + rr), fill=int(rng.uniform(25, 75)))
    fa = np.asarray(fox.filter(ImageFilter.GaussianBlur(0.7))).astype(np.float64) / 255.0
    rgb = rgb * (1 - fa[..., None] * 0.4) + np.array([0.45, 0.30, 0.15]) * fa[..., None] * 0.4

    # Soft cast shadow and a tight contact shadow.
    m = Image.fromarray(((d < 0) * 255).astype("uint8"))
    sh_far = np.roll(np.asarray(m.filter(ImageFilter.GaussianBlur(7.5))).astype(np.float64) / 255.0, 4, axis=0) * 0.40
    sh_near = np.roll(np.asarray(m.filter(ImageFilter.GaussianBlur(1.8))).astype(np.float64) / 255.0, 1, axis=0) * 0.33
    shadow_alpha = np.clip(sh_far + sh_near * (1 - sh_far), 0, 0.62)
    sh_col = np.array([0.18, 0.12, 0.065])
    out_a = mask + shadow_alpha * (1 - mask)
    premul = rgb * mask[..., None] + sh_col * shadow_alpha[..., None] * (1 - mask[..., None])
    out_rgb = premul / np.maximum(out_a, 1e-6)[..., None]
    rgba = np.dstack([np.clip(out_rgb, 0, 1), out_a])
    Image.fromarray((rgba * 255 + 0.5).astype("uint8"), "RGBA").save(out / "panel.png")


def make_card(tile: np.ndarray, out: Path, size: int = 256, seed: int = 13) -> None:
    """A smaller 256px card for instruments and notices over the sea."""
    P = tile[:size, :size, :].copy()
    Y, X = np.mgrid[0:size, 0:size].astype(np.float64) + 0.5
    cx = cy = size / 2
    base = rounded_rect_sdf(X, Y, cx, cy, size / 2 - 9, size / 2 - 9, 11)
    d = base + fft_noise(size, 2.0, seed) * 1.3 + fft_noise(size, 1.2, seed + 5) * 0.25
    inside = np.clip(-d, 0, None)
    mask = np.minimum((d < 0).astype(np.float64), np.clip(1.0 - (d + 0.5), 0, 1))
    burn = 1.0 - smoothstep(0, 18, inside)
    burn2 = 1.0 - smoothstep(0, 7, inside)
    rgb = P.copy()
    dye = np.array([0.80, 0.69, 0.50])
    rgb = rgb * (1 - (burn * 0.42)[..., None]) + (rgb * dye) * (burn * 0.42)[..., None]
    rgb *= (1 - burn2 * 0.10)[..., None]
    rgb = np.clip(rgb + np.exp(-(((inside - 1.4) / 1.0) ** 2))[..., None] * np.array([0.12, 0.10, 0.06]), 0, 1)
    m = Image.fromarray(((d < 0) * 255).astype("uint8"))
    sh_far = np.roll(np.asarray(m.filter(ImageFilter.GaussianBlur(3.8))).astype(np.float64) / 255.0, 2, axis=0) * 0.42
    sh_near = np.roll(np.asarray(m.filter(ImageFilter.GaussianBlur(1.0))).astype(np.float64) / 255.0, 1, axis=0) * 0.30
    shadow_alpha = np.clip(sh_far + sh_near * (1 - sh_far), 0, 0.64)
    sh_col = np.array([0.18, 0.12, 0.065])
    out_a = mask + shadow_alpha * (1 - mask)
    premul = rgb * mask[..., None] + sh_col * shadow_alpha[..., None] * (1 - mask[..., None])
    out_rgb = premul / np.maximum(out_a, 1e-6)[..., None]
    rgba = np.dstack([np.clip(out_rgb, 0, 1), out_a])
    Image.fromarray((rgba * 255 + 0.5).astype("uint8"), "RGBA").save(out / "card.png")


def make_button(out: Path, name: str, w: int, h: int, kind: str, seed: int) -> None:
    Y, X = np.mgrid[0:h, 0:w].astype(np.float64)
    buf = np.zeros((h, w, 4))

    def over(rgb, a):
        rgb = np.broadcast_to(np.asarray(rgb, dtype=np.float64), (h, w, 3)) if np.ndim(rgb) == 1 else rgb
        a = np.clip(a, 0, 1)
        a0 = buf[..., 3]
        oa = a + a0 * (1 - a)
        orgb = (rgb * a[..., None] + buf[..., :3] * a0[..., None] * (1 - a[..., None])) / np.maximum(oa, 1e-6)[..., None]
        buf[..., :3] = orgb
        buf[..., 3] = oa

    if kind in ("focus", "hover"):
        m = 24
        x0, x1, y0, y1 = m, w - m, 7, h - 9
        sdf = rounded_rect_sdf(X, Y, w / 2, h / 2, (x1 - x0) / 2, (y1 - y0) / 2, 5)
        n = fft_noise(max(w, h), 1.6, seed)[:h, :w]
        d = sdf + n * 1.4
        a = np.clip(0.5 - d / 1.6, 0, 1)
        if kind == "focus":
            t = Y / h
            rgb = np.array([0.97, 0.835, 0.54])[None, None, :] * (1 - t[..., None]) + np.array([0.94, 0.76, 0.40])[None, None, :] * t[..., None]
            rgb *= grain_layer(w, h, seed, 0.03)
            over(rgb, a * 0.78)
            yl = h - 9.5
            for x in range(m + 8, w - m - 8):
                ya = yl + np.sin(x * 0.11 + seed) * 0.35
                thick = np.clip(1.3 + 0.7 * np.sin(x * 0.19 + 1.3), 0.6, 2.0)
                al = np.clip(1 - np.abs(np.arange(h)[:, None] - ya) / thick, 0, 1)[:, 0] * 0.45
                a2 = np.zeros((h, w))
                a2[:, x] = al
                over(np.array([0.25, 0.16, 0.09]), a2)
            left = 1.5 + np.sin(Y * 0.14 + seed) * 1.2
            right = 8.5 + np.sin(Y * 0.11 + seed + 1) * 1.2
            ra = np.clip(X - left, 0, 1) * np.clip(right - X, 0, 1)
            ra *= np.clip(Y - 11, 0, 1) * np.clip(h - 12 - Y, 0, 1)
            over(np.array([0.64, 0.205, 0.13]) * grain_layer(w, h, seed + 9, 0.06), ra * 0.95)
            over(np.array([0.34, 0.10, 0.065]), np.exp(-(((Y - (h - 13)) / 2.2) ** 2)) * ra * 0.6)
        else:
            over(np.array([0.98, 0.915, 0.72])[None, None, :] * grain_layer(w, h, seed, 0.02), a * 0.42)
            yl = h - 8.5
            for x in range(m + 8, w - m - 8):
                ya = yl + np.sin(x * 0.09 + seed) * 0.3
                al = np.clip(1 - np.abs(np.arange(h)[:, None] - ya) / 0.9, 0, 1)[:, 0] * 0.25
                a2 = np.zeros((h, w))
                a2[:, x] = al
                over(np.array([0.30, 0.20, 0.12]), a2)
    else:
        m = 18
        sdf = rounded_rect_sdf(X, Y, w / 2, h / 2, w / 2 - m, h / 2 - 12, 8)
        n1 = fft_noise(max(w, h), 1.4, seed)[:h, :w]
        n2 = fft_noise(max(w, h), 1.0, seed + 4)[:h, :w]
        d = sdf + n1 * 2.2 + n2 * 0.6
        a = np.clip(0.5 - d / 1.8, 0, 1)
        c1, c2 = (np.array([0.655, 0.205, 0.128]), np.array([0.505, 0.135, 0.085]))
        if kind == "primary_focus":
            c1, c2 = np.array([0.72, 0.235, 0.14]), np.array([0.57, 0.15, 0.09])
        t = np.clip((Y / h - 0.1) / 0.9, 0, 1)
        rgb = c1[None, None, :] * (1 - t[..., None]) + c2[None, None, :] * t[..., None]
        rgb *= 1 + fft_noise(max(w, h), 1.8, seed + 11)[:h, :w, None] * 0.06
        rgb *= grain_layer(w, h, seed + 2, 0.045)
        sh = np.roll(np.asarray(Image.fromarray((a * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(4))).astype(np.float64) / 255.0, 3, axis=0)
        over(np.array([0.14, 0.07, 0.035]), sh * 0.40)
        over(np.clip(rgb, 0, 1), a)
        inner = rounded_rect_sdf(X, Y, w / 2, h / 2, w / 2 - m - 9, h / 2 - 21, 4)
        line = np.exp(-((inner / 1.1) ** 2))
        gold = np.array([0.90, 0.73, 0.38]) if kind == "primary" else np.array([1.0, 0.84, 0.48])
        over(gold, line * a * (0.60 if kind == "primary" else 0.92))
        for cx in (w - m - 8, m + 8):
            dia = np.clip(1 - (np.abs(X - cx) + np.abs(Y - h / 2) - 3.2) / 0.8, 0, 1)
            over(gold, dia * a * 0.85)
        hl = np.exp(-(((sdf + 6) / 1.4) ** 2)) * np.clip(0.35 - np.abs(Y - h * 0.25) / (h * 0.5), 0, 1)
        over(np.array([1.0, 0.58, 0.42]), hl * a * 0.20)

    Image.fromarray((np.clip(buf, 0, 1) * 255 + 0.5).astype("uint8"), "RGBA").save(out / name)


def make_seal(out: Path, scale: int = 2) -> None:
    """A red wax seal pressed with the ship's hourglass from the player's flag."""
    S = scale
    W = H = 180 * S
    Y, X = np.mgrid[0:H, 0:W].astype(np.float64) / S
    cx = cy = 90.0
    dx, dy = X - cx, Y - cy
    r = np.sqrt(dx * dx + dy * dy)
    th = np.arctan2(dy, dx)
    rng = np.random.default_rng(42)
    noise = np.zeros_like(th)
    for k, amp in [(2, 2.6), (3, 1.8), (5, 1.4), (7, 0.9), (11, 0.6), (17, 0.35)]:
        noise += amp * np.sin(k * th + rng.uniform(0, 6.28))
    R = 64.0 + noise
    blob = np.clip((R - r) * S / 1.7 + 0.5, 0, 1)
    shadow = np.roll(np.asarray(Image.fromarray((blob * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(3.2 * S))).astype(np.float64) / 255.0, 3 * S, axis=0)
    light = np.clip(1.0 - (dx * 0.35 + dy * 0.55) / 150.0, 0.55, 1.25)
    t = np.clip(r / R, 0, 1)
    rgb = np.array([0.66, 0.175, 0.115])[None, None, :] * (1 - 0.35 * t[..., None]) + np.array([0.42, 0.095, 0.065])[None, None, :] * (0.35 * t[..., None])
    rgb *= light[..., None]
    rgb *= 1 + np.random.default_rng(7).normal(0, 0.035, (H, W, 1))
    rgb += np.exp(-(((r - (R - 2.2)) / 1.8) ** 2))[..., None] * np.array([0.20, 0.10, 0.07])
    inner_dark = np.clip((r - (R - 7)) / 7, 0, 1) * np.clip((dx * 0.4 + dy * 0.6) / 50, 0, 1)
    rgb *= 1 - inner_dark[..., None] * 0.28

    stamp = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(stamp)
    sc = lambda v: v * S
    d.ellipse((sc(90 - 44), sc(90 - 44), sc(90 + 44), sc(90 + 44)), outline=255, width=int(2.6 * S))
    d.line((sc(71), sc(64), sc(109), sc(64)), fill=255, width=int(4.2 * S))
    d.line((sc(71), sc(116), sc(109), sc(116)), fill=255, width=int(4.2 * S))
    for sgn in (-1, 1):
        pts = []
        for i in range(21):
            u = i / 20
            yy = 68 + 44 * u
            hw = 1.5 + 15.5 * abs(2 * u - 1) ** 1.5
            pts.append((sc(90 + sgn * hw), sc(yy)))
        d.line(pts, fill=255, width=int(2.6 * S), joint="curve")
    d.polygon([(sc(79), sc(82)), (sc(101), sc(82)), (sc(93), sc(96)), (sc(87), sc(96))], fill=255)
    d.line((sc(90), sc(96), sc(90), sc(112)), fill=255, width=int(2 * S))
    d.pieslice((sc(79), sc(104), sc(101), sc(120)), 180, 360, fill=255)
    st = np.asarray(stamp.filter(ImageFilter.GaussianBlur(0.6 * S))).astype(np.float64) / 255.0
    shift = int(1.2 * S)
    hi = np.clip(st - np.roll(np.roll(st, shift, axis=0), shift, axis=1), 0, 1)
    lo = np.clip(st - np.roll(np.roll(st, -shift, axis=0), -shift, axis=1), 0, 1)
    rgb += (hi * 0.28 + st * 0.08)[..., None] * np.array([1.0, 0.62, 0.48])
    rgb *= 1 - lo[..., None] * 0.55
    rgb = np.clip(rgb, 0, 1)

    alpha = blob
    out_a = alpha + shadow * (1 - alpha) * 0.45
    out_rgb = rgb * alpha[..., None] + np.array([0.12, 0.08, 0.05]) * shadow[..., None] * (1 - alpha[..., None]) * 0.45
    out_rgb /= np.maximum(out_a, 1e-6)[..., None]
    Image.fromarray((np.dstack([np.clip(out_rgb, 0, 1), out_a]) * 255 + 0.5).astype("uint8"), "RGBA").save(out / "seal.png")


def make_vignette(out: Path, size: int = 512) -> None:
    Y, X = np.mgrid[0:size, 0:size].astype(np.float64) / (size - 1) * 2 - 1
    r = np.sqrt(X * X * 0.85 + Y * Y * 0.95)
    a = np.clip((r - 0.55) / 0.8, 0, 1) ** 1.7 * 0.55
    rgba = np.zeros((size, size, 4))
    rgba[..., :3] = np.array([0.09, 0.065, 0.045])
    rgba[..., 3] = a
    Image.fromarray((rgba * 255 + 0.5).astype("uint8"), "RGBA").save(out / "vignette.png")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--paper", type=Path, default=SOURCE)
    parser.add_argument("--out", type=Path, default=OUT)
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    tile = paper_tile(args.paper)
    make_panel(tile, args.out)
    make_card(tile, args.out)
    make_button(args.out, "btn_focus.png", 128, 64, "focus", 3)
    make_button(args.out, "btn_hover.png", 128, 64, "hover", 4)
    make_button(args.out, "btn_primary.png", 192, 96, "primary", 5)
    make_button(args.out, "btn_primary_focus.png", 192, 96, "primary_focus", 6)
    make_seal(args.out)
    make_vignette(args.out)
    print(f"Painted paper tiles into {args.out}")


if __name__ == "__main__":
    main()
