#!/usr/bin/env python3
"""Draw the interface's copperplate-engraved ornaments and maritime icons with Storytold's VectorCraft.

Writes editable .vectorcraft sources to docs/design/ui/sources/vectors and crisp 2x
transparent PNGs to game/art/ui (and game/art/ui/icons).

    python3 tools/ui/vectors.py
    python3 tools/ui/vectors.py crest compass_rose divider corner portrait_frame seal_die icons
"""
from __future__ import annotations

import json
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BIN = os.environ.get("VECTORCRAFT_CLI") or shutil.which("vectorcraft-cli")
if not BIN:
    raise SystemExit("vectorcraft-cli not found: set VECTORCRAFT_CLI or put it on PATH")

OUT = ROOT / "game" / "art" / "ui"
ICON_OUT = OUT / "icons"
SRC = ROOT / "docs" / "design" / "ui" / "sources" / "vectors"
OUT.mkdir(parents=True, exist_ok=True)
ICON_OUT.mkdir(parents=True, exist_ok=True)
SRC.mkdir(parents=True, exist_ok=True)

# Master archival hydrographer palette (harmonized with ink.py)
INK = "#231A12"
SEPIA = "#5C4733"
FADED = "#7A6247"
RED = "#9E2E1E"
GOLD = "#B38534"
GOLD_L = "#D6AF62"
PAPER = "#F4EAD5"
PAPER_L = "#FAF3E4"
SEA = "#275E63"
WHITE = "#FFFFFF"


def fmt(v: float) -> str:
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return "0" if s == "-0" else s


def mirror_d(d: str, cx: float) -> str:
    toks = re.findall(r"[A-Za-z]|-?\d+(?:\.\d+)?", d)
    out: list[str] = []
    i = 0
    cmd = ""
    while i < len(toks):
        t = toks[i]
        if t.isalpha():
            cmd = t
            out.append(t)
            i += 1
            continue
        if cmd in "MLCSTQ":
            x, y = float(toks[i]), float(toks[i + 1])
            out.extend([fmt(cx * 2.0 - x), fmt(y)])
            i += 2
        elif cmd in "mlcstq":
            dx, dy = float(toks[i]), float(toks[i + 1])
            out.extend([fmt(-dx), fmt(dy)])
            i += 2
        else:
            raise ValueError(f"Unsupported SVG cmd {cmd} in mirror_d")
    return " ".join(out)


def swap_xy(d: str) -> str:
    toks = re.findall(r"[A-Za-z]|-?\d+(?:\.\d+)?", d)
    out: list[str] = []
    i = 0
    while i < len(toks):
        t = toks[i]
        if t.isalpha():
            out.append(t)
            i += 1
            continue
        x, y = float(toks[i]), float(toks[i + 1])
        out.extend([fmt(y), fmt(x)])
        i += 2
    return " ".join(out)


def build(name: str, w: int, h: int, commands: list[dict], scale: int = 2, out_path: Path | None = None) -> None:
    script = [
        {
            "command": "file.new",
            "params": {
                "name": name,
                "width": w,
                "height": h,
                "units": "Pixels",
                "artboards": 1,
                "colorMode": "rgb",
            },
        },
        *commands,
    ]
    src = SRC / f"{name}.vectorcraft"
    png = out_path or (OUT / f"{name}.png")
    png.parent.mkdir(parents=True, exist_ok=True)
    script.append({"command": "file.saveAs", "params": {"path": str(src)}})
    script.append({"command": "document.export", "params": {"path": str(png), "format": "png", "scale": scale}})
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as sf:
        json.dump(script, sf, indent=1)
        script_path = sf.name
    try:
        res = subprocess.run([BIN, "run", "--commands", script_path, "--background", "transparent"], capture_output=True, text=True)
    finally:
        os.unlink(script_path)
    if res.returncode != 0:
        print(res.stdout[-1200:])
        print(res.stderr[-1200:])
        raise SystemExit(f"VectorCraft failed on {name}")
    print(f"  vectorcraft {name} -> {png.relative_to(ROOT)} ({png.stat().st_size} bytes)")


def style(fill: str | None = None, stroke: str | None = None, weight: float = 1.8, cap: str = "round", join: str = "round", dash=None) -> dict:
    p: dict = {
        "fill": {"none": True} if fill is None else {"color": fill},
        "stroke": {"none": True} if stroke is None else {"color": stroke},
        "weight": weight,
        "cap": cap,
        "join": join,
    }
    if dash is not None:
        p["dash"] = dash
    return {"command": "appearance.setNewArt", "params": p}


def path(d: str, closed: bool = False) -> dict:
    return {"command": "path.create", "params": {"d": d, "closed": closed}}


def poly(pts: list[tuple[float, float]], closed: bool = True) -> dict:
    d = "M " + " L ".join(f"{fmt(x)} {fmt(y)}" for x, y in pts) + (" Z" if closed else "")
    return path(d, closed)


def ellipse(cx: float, cy: float, rx: float, ry: float | None = None, rot: float = 0.0) -> dict:
    if ry is None:
        ry = rx
    p: dict = {"x": cx - rx, "y": cy - ry, "width": rx * 2.0, "height": ry * 2.0}
    if rot:
        p["rotation"] = rot
    return {"command": "shape.ellipse", "params": p}


def rect(x: float, y: float, w: float, h: float, r: float = 0.0) -> dict:
    p: dict = {"x": x, "y": y, "width": w, "height": h}
    if r:
        p["radius"] = r
    return {"command": "shape.rectangle", "params": p}


def text(x: float, y: float, s: str, font: str = "IM Fell English SC", size: float = 18, color: str = INK, justify: str = "center") -> dict:
    return {"command": "text.create", "params": {"x": x, "y": y, "text": s, "font": font, "size": size, "color": color, "justify": justify}}


def tapered_stroke(pts: list[tuple[float, float]], w_fn) -> str:
    """Convert a polyline into a filled calligraphic ribbon with variable nib width."""
    left: list[tuple[float, float]] = []
    right: list[tuple[float, float]] = []
    n = len(pts)
    for i, (x, y) in enumerate(pts):
        t = i / max(1, n - 1)
        if i == 0:
            dx, dy = pts[1][0] - x, pts[1][1] - y
        elif i == n - 1:
            dx, dy = x - pts[i - 1][0], y - pts[i - 1][1]
        else:
            dx, dy = pts[i + 1][0] - pts[i - 1][0], pts[i + 1][1] - pts[i - 1][1]
        L = math.hypot(dx, dy) + 1e-9
        nx, ny = -dy / L, dx / L
        hw = w_fn(t) * 0.5
        left.append((x + nx * hw, y + ny * hw))
        right.append((x - nx * hw, y - ny * hw))
    ring = left + list(reversed(right))
    return "M " + " L ".join(f"{fmt(x)} {fmt(y)}" for x, y in ring) + " Z"


def sample_cubic(p0, p1, p2, p3, n=28) -> list[tuple[float, float]]:
    pts = []
    for i in range(n + 1):
        t = i / n
        mt = 1.0 - t
        x = mt**3 * p0[0] + 3 * mt**2 * t * p1[0] + 3 * mt * t**2 * p2[0] + t**3 * p3[0]
        y = mt**3 * p0[1] + 3 * mt**2 * t * p1[1] + 3 * mt * t**2 * p2[1] + t**3 * p3[1]
        pts.append((x, y))
    return pts


def diamond_pts(cx: float, cy: float, rx: float, ry: float) -> list[tuple[float, float]]:
    return [(cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)]


# ---------------- 1. DIVIDER (True typographic printer's fleuron) ----------------
def divider() -> None:
    W, H = 760, 46
    cx, cy = W / 2.0, 23.0
    c: list[dict] = []

    # Tapered calligraphic rule: crisp hairline outer tip -> confident ink swell -> clean stop BEFORE curls
    rule_pts = [(18 + (292 - 18) * i / 36.0, cy + math.sin(i / 36.0 * math.pi) * 0.30) for i in range(37)]
    c.append(style(fill=INK, stroke=None))
    r_d = tapered_stroke(rule_pts, lambda t: 1.0 + 1.85 * (t ** 0.70) * (1.0 - 0.12 * t))
    c.append(path(r_d, True))
    c.append(path(mirror_d(r_d, cx), True))

    # Outer terminal finials (delicate lozenge + pin dot)
    for sx in (-1, 1):
        c.append(poly(diamond_pts(cx + sx * 366, cy, 4.4, 2.6)))
        c.append(ellipse(cx + sx * 375, cy, 1.5))

    # Upper & lower calligraphic acanthus S-scrolls flanking centerpiece
    upper = sample_cubic((302, cy), (313, 8), (336, 5), (347, 13), 24) + sample_cubic((347, 13), (353, 18), (347, 24), (340, 21), 16)[1:]
    u_d = tapered_stroke(upper, lambda t: 1.0 + 2.6 * math.sin(t * math.pi))
    c.append(style(fill=INK, stroke=None))
    c.append(path(u_d, True))
    c.append(path(mirror_d(u_d, cx), True))

    lower = sample_cubic((302, cy), (312, 34), (329, 40), (340, 34), 20) + sample_cubic((340, 34), (347, 30), (344, 24), (337, 26), 14)[1:]
    l_d = tapered_stroke(lower, lambda t: 0.8 + 2.0 * math.sin(t * math.pi))
    c.append(style(fill=SEPIA, stroke=None))
    c.append(path(l_d, True))
    c.append(path(mirror_d(l_d, cx), True))

    # Engraved bay leaves tucked beside central lozenge
    c.append(style(fill=INK, stroke=None))
    for leaf in (
        "M 353 18 C 354 10, 361 6, 369 7 C 367 14, 360 18, 353 18 Z",
        "M 353 28 C 354 36, 361 40, 369 39 C 367 32, 360 28, 353 28 Z",
    ):
        c.append(path(leaf, True))
        c.append(path(mirror_d(leaf, cx), True))

    # Faceted 4-point compass-star centerpiece with vermilion ruby heart
    c.append(style(fill=None, stroke=INK, weight=1.6))
    c.append(poly(diamond_pts(cx, cy, 16.5, 16.5)))
    c.append(style(fill=GOLD, stroke=None))
    c.append(poly([(cx, cy - 12), (cx + 12, cy), (cx, cy), (cx - 12, cy)]))
    c.append(style(fill=INK, stroke=None))
    c.append(poly(diamond_pts(cx, cy, 10.5, 10.5)))
    c.append(style(fill=PAPER, stroke=None))
    c.append(poly(diamond_pts(cx, cy, 6.2, 6.2)))
    c.append(style(fill=RED, stroke=None))
    c.append(poly(diamond_pts(cx, cy, 3.5, 3.5)))

    c.append(style(fill=INK, stroke=None))
    for x, y, r in [(cx, 3.5, 1.6), (cx, 42.5, 1.6), (297, cy, 2.0), (cx * 2 - 297, cy, 2.0)]:
        c.append(ellipse(x, y, r))

    build("divider", W, H, c)


# ---------------- 2. CORNER (Delicate architectural folio corner clasp) ----------------
def corner() -> None:
    S = 160
    c: list[dict] = []
    # Crisp double mitered folio frame rule
    c.append(style(stroke=INK, weight=1.8))
    c.append(path("M 10 144 L 10 26 L 26 10 L 144 10"))
    c.append(style(stroke=SEPIA, weight=0.9))
    c.append(path("M 17 132 L 17 30 L 30 17 L 132 17"))

    # Corner brass/vermilion miter lozenge
    c.append(style(fill=GOLD, stroke=INK, weight=1.1))
    c.append(poly(diamond_pts(22, 22, 5.2, 5.2)))
    c.append(style(fill=RED, stroke=None))
    c.append(ellipse(22, 22, 1.8))

    # Slim non-overlapping tapered tendrils hugging the inner rule
    tendril = sample_cubic((25, 36), (25, 58), (30, 74), (40, 84), 20)
    t_d = tapered_stroke(tendril, lambda t: 0.6 + 1.45 * math.sin(t * math.pi))
    c.append(style(fill=SEPIA, stroke=None))
    c.append(path(t_d, True))
    c.append(path(swap_xy(t_d), True))

    # Small crisp ink diamond pips
    c.append(style(fill=INK, stroke=None))
    for x, y in [(10, 148), (148, 10), (35, 35)]:
        c.append(ellipse(x, y, 1.6))

    build("corner", S, S, c)


# ---------------- 3. CREST (Perfectly centered copperplate ship's hourglass) ----------------
def crest() -> None:
    W, H = 480, 268
    cx, cy = 240.0, 114.0
    c: list[dict] = []

    # Outer engraved sun-compass medallion (clean double ring + 32 ticks)
    c.append(style(fill=None, stroke=INK, weight=2.5))
    c.append(ellipse(cx, cy, 80))
    c.append(style(fill=None, stroke=SEPIA, weight=1.1))
    c.append(ellipse(cx, cy, 73))
    c.append(style(fill=None, stroke=FADED, weight=0.75))
    c.append(ellipse(cx, cy, 64))

    # 32 compass ticks between r=64 and r=73
    for k in range(32):
        a = math.radians(k * 11.25 - 90)
        major = k % 4 == 0
        r1 = 64.5 if major else 67.5
        r2 = 72.5
        c.append(style(stroke=INK if major else SEPIA, weight=1.7 if major else 0.95))
        c.append(path(f"M {fmt(cx + r1 * math.cos(a))} {fmt(cy + r1 * math.sin(a))} L {fmt(cx + r2 * math.cos(a))} {fmt(cy + r2 * math.sin(a))}"))

    # 4 miniature engraved intercardinal star spikes outside the medallion
    for deg in (45, 135, 225, 315):
        a = math.radians(deg - 90)
        tip = (cx + 95 * math.cos(a), cy + 95 * math.sin(a))
        l = (cx + 80 * math.cos(a - 0.08), cy + 80 * math.sin(a - 0.08))
        r = (cx + 80 * math.cos(a + 0.08), cy + 80 * math.sin(a + 0.08))
        mid = (cx + 80 * math.cos(a), cy + 80 * math.sin(a))
        c.append(style(fill=INK, stroke=None))
        c.append(poly([tip, l, mid]))
        c.append(style(fill=GOLD, stroke=None))
        c.append(poly([tip, mid, r]))

    # Top North vermilion finial & fleur crown
    c.append(style(fill=RED, stroke=INK, weight=1.2))
    c.append(poly([(cx, 12), (cx + 9, 24), (cx, 35), (cx - 9, 24)]))
    c.append(style(fill=GOLD_L, stroke=None))
    c.append(poly([(cx, 18), (cx + 3.5, 24), (cx, 29), (cx - 3.5, 24)]))

    # --- CENTERED 17TH-CENTURY SHIP'S HALF-HOUR SANDGLASS (all symmetric around cx=240!) ---
    # Top & bottom turned wooden/brass end-plates
    c.append(style(fill=INK, stroke=None))
    c.append(rect(cx - 35, cy - 45, 70, 5.2, 2.0))
    c.append(rect(cx - 35, cy + 39.8, 70, 5.2, 2.0))
    c.append(style(fill=GOLD, stroke=INK, weight=1.0))
    c.append(rect(cx - 30, cy - 40.2, 60, 2.8, 0.8))
    c.append(rect(cx - 30, cy + 37.4, 60, 2.8, 0.8))

    # Turned corner baluster posts (left & right pillars at cx +/- 28)
    for sx in (-1, 1):
        px = cx + sx * 28.0
        c.append(style(stroke=INK, weight=2.2))
        c.append(path(f"M {fmt(px)} {fmt(cy - 38)} L {fmt(px)} {fmt(cy + 38)}"))
        c.append(style(fill=INK, stroke=None))
        c.append(ellipse(px, cy, 3.0, 4.2))
        c.append(ellipse(px, cy - 22, 2.3, 2.3))
        c.append(ellipse(px, cy + 22, 2.3, 2.3))
        # Outer cap finials on plates
        c.append(ellipse(cx + sx * 37.5, cy - 42.4, 2.5))
        c.append(ellipse(cx + sx * 37.5, cy + 42.4, 2.5))

    # Symmetric glass ampoules centered strictly on cx=240 (width 42px: 219..261)
    top_glass = f"M {fmt(cx - 20)} {fmt(cy - 37)} C {fmt(cx - 20)} {fmt(cy - 17)}, {fmt(cx - 3.5)} {fmt(cy - 9)}, {fmt(cx - 2.2)} {fmt(cy)} L {fmt(cx + 2.2)} {fmt(cy)} C {fmt(cx + 3.5)} {fmt(cy - 9)}, {fmt(cx + 20)} {fmt(cy - 17)}, {fmt(cx + 20)} {fmt(cy - 37)}"
    bot_glass = f"M {fmt(cx - 20)} {fmt(cy + 37)} C {fmt(cx - 20)} {fmt(cy + 17)}, {fmt(cx - 3.5)} {fmt(cy + 9)}, {fmt(cx - 2.2)} {fmt(cy)} L {fmt(cx + 2.2)} {fmt(cy)} C {fmt(cx + 3.5)} {fmt(cy + 9)}, {fmt(cx + 20)} {fmt(cy + 17)}, {fmt(cx + 20)} {fmt(cy + 37)}"
    c.append(style(fill=None, stroke=INK, weight=2.3))
    c.append(path(top_glass))
    c.append(path(bot_glass))

    # Delicate copperplate specular & hatch lines inside glass bulbs
    c.append(style(stroke=FADED, weight=0.9))
    c.append(path(f"M {fmt(cx - 14)} {fmt(cy - 32)} C {fmt(cx - 14)} {fmt(cy - 22)}, {fmt(cx - 9)} {fmt(cy - 16)}, {fmt(cx - 6)} {fmt(cy - 12)}"))
    c.append(path(f"M {fmt(cx - 14)} {fmt(cy + 32)} C {fmt(cx - 14)} {fmt(cy + 22)}, {fmt(cx - 9)} {fmt(cy + 16)}, {fmt(cx - 6)} {fmt(cy + 12)}"))

    # Upper & lower sand cones (warm gold + iron-gall ink shading)
    c.append(style(fill=GOLD, stroke=INK, weight=1.1))
    c.append(path(f"M {fmt(cx - 14.5)} {fmt(cy - 21)} Q {fmt(cx)} {fmt(cy - 17)} {fmt(cx + 14.5)} {fmt(cy - 21)} L {fmt(cx + 3.2)} {fmt(cy - 4.5)} Q {fmt(cx)} {fmt(cy - 1.5)} {fmt(cx - 3.2)} {fmt(cy - 4.5)} Z", True))
    c.append(path(f"M {fmt(cx - 16.5)} {fmt(cy + 35.5)} Q {fmt(cx)} {fmt(cy + 15)} {fmt(cx + 16.5)} {fmt(cy + 35.5)} Z", True))
    # Falling sand thread & waist cord
    c.append(style(stroke=INK, weight=1.6))
    c.append(path(f"M {fmt(cx)} {fmt(cy - 1)} L {fmt(cx)} {fmt(cy + 25)}"))
    c.append(style(fill=RED, stroke=INK, weight=0.9))
    c.append(rect(cx - 4.2, cy - 2.2, 8.4, 4.4, 1.4))

    # --- GRACEFUL CALLIGRAPHIC SIDE SCROLLS (tapered filled ribbons) ---
    s1 = sample_cubic((46, cy), (74, cy - 16), (104, cy + 4), (132, cy - 10), 26) + sample_cubic((132, cy - 10), (146, cy - 18), (142, cy - 36), (126, cy - 33), 18)[1:] + sample_cubic((126, cy - 33), (114, cy - 31), (116, cy - 18), (126, cy - 19), 12)[1:]
    s1_d = tapered_stroke(s1, lambda t: 1.0 + 3.1 * math.sin(t * math.pi) * (1.0 - 0.25 * t))
    c.append(style(fill=INK, stroke=None))
    c.append(path(s1_d, True))
    c.append(path(mirror_d(s1_d, cx), True))

    s2 = sample_cubic((72, cy + 16), (98, cy + 28), (124, cy + 12), (144, cy + 22), 22) + sample_cubic((144, cy + 22), (154, cy + 27), (156, cy + 15), (148, cy + 11), 12)[1:]
    s2_d = tapered_stroke(s2, lambda t: 0.8 + 2.0 * math.sin(t * math.pi))
    c.append(style(fill=SEPIA, stroke=None))
    c.append(path(s2_d, True))
    c.append(path(mirror_d(s2_d, cx), True))

    # Engraved bay leaves along flourishes
    c.append(style(fill=INK, stroke=None))
    for leaf in (
        f"M 84 {fmt(cy - 9)} C 78 {fmt(cy - 23)}, 64 {fmt(cy - 28)}, 50 {fmt(cy - 25)} C 56 {fmt(cy - 14)}, 70 {fmt(cy - 7)}, 84 {fmt(cy - 9)} Z",
        f"M 114 {fmt(cy - 4)} C 110 {fmt(cy - 14)}, 101 {fmt(cy - 18)}, 92 {fmt(cy - 16)} C 96 {fmt(cy - 8)}, 104 {fmt(cy - 3)}, 114 {fmt(cy - 4)} Z",
    ):
        c.append(path(leaf, True))
        c.append(path(mirror_d(leaf, cx), True))

    # --- CALM ENGRAVED SEA SWELL BELOW MEDALLION (clear of circle: cy+80 = 194, waves start at y=214!) ---
    for wy, span, amp, col, wmax in [
        (216.0, 148.0, 5.5, INK, 2.7),
        (233.0, 108.0, 4.5, SEPIA, 2.0),
        (248.0, 62.0, 3.0, FADED, 1.5),
    ]:
        pts = []
        steps = 48
        for i in range(steps + 1):
            u = i / steps
            x = (cx - span) + u * (2.0 * span)
            y = wy + math.sin(u * math.pi * 6.0) * amp * math.sin(u * math.pi)
            pts.append((x, y))
        c.append(style(fill=col, stroke=None))
        c.append(path(tapered_stroke(pts, lambda t, wm=wmax: 0.6 + wm * math.sin(t * math.pi)), True))

    c.append(style(fill=INK, stroke=None))
    for x, y, r in [(36, cy, 2.2), (W - 36, cy, 2.2), (cx, 259, 2.0)]:
        c.append(ellipse(x, y, r))

    build("crest", W, H, c)


# ---------------- 4. COMPASS ROSE (Zero-overlap Blaeu copperplate mariner's rose) ----------------
def compass_rose() -> None:
    S = 360
    cx = cy = 180.0
    c: list[dict] = []

    # Outer graduated rings
    c.append(style(fill=None, stroke=INK, weight=2.4))
    c.append(ellipse(cx, cy, 168))
    c.append(style(fill=None, stroke=INK, weight=1.1))
    c.append(ellipse(cx, cy, 158))
    c.append(style(fill=None, stroke=SEPIA, weight=0.9))
    c.append(ellipse(cx, cy, 124))  # Inner boundary of the dedicated cardinal letter ring!

    # 72 degree ticks inside the outer ring (158..168)
    for deg in range(0, 360, 5):
        a = math.radians(deg - 90)
        major = deg % 15 == 0
        r1 = 158.5 if major else 162.0
        r2 = 167.5
        c.append(style(stroke=INK if major else SEPIA, weight=1.5 if major else 0.9))
        c.append(path(f"M {fmt(cx + r1 * math.cos(a))} {fmt(cy + r1 * math.sin(a))} L {fmt(cx + r2 * math.cos(a))} {fmt(cy + r2 * math.sin(a))}"))

    # 16 beveled chiaroscuro compass points: cardinals terminate at R=112 (leaving R=124..158 completely clear for N/E/S/W!)
    def star_halves(deg: float, R: float, shoulder_r: float, halfw_deg: float):
        a = math.radians(deg - 90)
        def P(r: float, off_deg: float) -> tuple[float, float]:
            aa = a + math.radians(off_deg)
            return (cx + r * math.cos(aa), cy + r * math.sin(aa))
        tip = P(R, 0)
        l = P(shoulder_r, -halfw_deg)
        r = P(shoulder_r, halfw_deg)
        return [l, tip, (cx, cy)], [tip, r, (cx, cy)]

    # Draw back-to-front: 8 half-winds -> 4 intercardinals -> 4 cardinals
    for deg in [22.5 + k * 45 for k in range(8)]:
        lh, rh = star_halves(deg, 68, 18, 12)
        c.append(style(fill=SEPIA, stroke=INK, weight=0.7))
        c.append(poly(lh))
        c.append(style(fill=PAPER_L, stroke=INK, weight=0.7))
        c.append(poly(rh))

    for deg in [45 + k * 90 for k in range(4)]:
        lh, rh = star_halves(deg, 92, 23, 14)
        c.append(style(fill=INK, stroke=INK, weight=0.8))
        c.append(poly(lh))
        c.append(style(fill=GOLD, stroke=INK, weight=0.8))
        c.append(poly(rh))

    for deg in [0, 90, 180, 270]:
        lh, rh = star_halves(deg, 114, 26, 16)
        c.append(style(fill=INK, stroke=INK, weight=1.0))
        c.append(poly(lh))
        c.append(style(fill=RED if deg == 0 else GOLD_L, stroke=INK, weight=1.0))
        c.append(poly(rh))

    # Ornate North Fleur-de-Lis pointer accent right on the North ring tick (no collision with N)
    c.append(style(fill=RED, stroke=INK, weight=1.0))
    c.append(path(f"M {fmt(cx)} 17 L {fmt(cx + 6)} 28 L {fmt(cx)} 25 L {fmt(cx - 6)} 28 Z", True))

    # Centre pivot medallion
    c.append(style(fill=PAPER, stroke=INK, weight=2.0))
    c.append(ellipse(cx, cy, 18))
    c.append(style(fill=GOLD, stroke=INK, weight=1.1))
    c.append(ellipse(cx, cy, 11))
    c.append(style(fill=RED, stroke=INK, weight=1.1))
    c.append(ellipse(cx, cy, 5.2))

    # Crisp cardinal letters cleanly centred inside the dedicated band (R=141, zero overlap with R=114 tips!)
    c.append(style(fill=RED, stroke=None))
    c.append(text(cx, cy - 129, "N", "IM Fell English SC", 23, RED))
    c.append(style(fill=INK, stroke=None))
    c.append(text(cx + 141, cy + 8, "E", "IM Fell English SC", 22, INK))
    c.append(text(cx, cy + 149, "S", "IM Fell English SC", 22, INK))
    c.append(text(cx - 141, cy + 8, "W", "IM Fell English SC", 22, INK))

    build("compass_rose", S, S, c)


# ---------------- 5. PORTRAIT FRAME (Copperplate engraved oval/arch medallion) ----------------
def portrait_frame() -> None:
    W, H = 256, 304
    cx, cy = W / 2.0, H / 2.0
    c: list[dict] = []

    # Subtle arch-topped rectangular engraved bookplate border
    # Outer dark rule + fine inner rule + mitered corner notches
    c.append(style(fill=None, stroke=INK, weight=2.4))
    c.append(path("M 18 286 L 18 32 Q 18 18 32 18 L 224 18 Q 238 18 238 32 L 238 286 Q 238 292 232 292 L 24 292 Q 18 292 18 286 Z", True))
    c.append(style(fill=None, stroke=SEPIA, weight=1.1))
    c.append(path("M 26 280 L 26 36 Q 26 26 36 26 L 220 26 Q 230 26 230 36 L 230 280 Q 230 284 226 284 L 30 284 Q 26 284 26 280 Z", True))

    # Four subtle engraved corner rosettes
    c.append(style(fill=GOLD, stroke=INK, weight=1.0))
    for x, y in [(22, 22), (234, 22), (22, 288), (234, 288)]:
        c.append(poly(diamond_pts(x, y, 5.5, 5.5)))

    # Top crown lozenge & bottom nameplate bracket
    c.append(style(fill=RED, stroke=INK, weight=1.0))
    c.append(poly(diamond_pts(cx, 18, 7.5, 5.5)))
    c.append(style(fill=INK, stroke=None))
    c.append(ellipse(cx - 14, 18, 1.8))
    c.append(ellipse(cx + 14, 18, 1.8))
    c.append(poly(diamond_pts(cx, 292, 6.0, 4.0)))

    build("portrait_frame", W, H, c)


# ---------------- 6. SEAL DIE (Crisp relief height mask for PhotoCraft wax embossing) ----------------
def seal_die() -> None:
    """Pure white embossed relief art on transparent ground for PhotoCraft Bevel & Emboss."""
    S = 360
    cx = cy = 180.0
    c: list[dict] = []

    # Outer raised rim & beaded pearl ring
    c.append(style(fill=None, stroke=WHITE, weight=6.0))
    c.append(ellipse(cx, cy, 108))
    c.append(style(fill=None, stroke=WHITE, weight=2.5))
    c.append(ellipse(cx, cy, 94))
    c.append(style(fill=WHITE, stroke=None))
    for k in range(36):
        a = math.radians(k * 10)
        c.append(ellipse(cx + 101 * math.cos(a), cy + 101 * math.sin(a), 2.5))

    # Perfectly centered bold hourglass die
    c.append(style(fill=WHITE, stroke=None))
    c.append(rect(cx - 44, cy - 56, 88, 9.0, 3.0))
    c.append(rect(cx - 44, cy + 47, 88, 9.0, 3.0))
    # Side balusters
    for sx in (-1, 1):
        c.append(rect(cx + sx * 35 - 3.2, cy - 49, 6.4, 98, 2.0))
        c.append(ellipse(cx + sx * 35, cy, 5.2, 6.5))
    # Glass outline
    c.append(style(fill=None, stroke=WHITE, weight=6.2))
    c.append(path(f"M {fmt(cx - 25)} {fmt(cy - 47)} C {fmt(cx - 24)} {fmt(cy - 20)}, {fmt(cx - 5)} {fmt(cy - 10)}, {fmt(cx - 2.5)} {fmt(cy)} L {fmt(cx + 2.5)} {fmt(cy)} C {fmt(cx + 5)} {fmt(cy - 10)}, {fmt(cx + 24)} {fmt(cy - 20)}, {fmt(cx + 25)} {fmt(cy - 47)}"))
    c.append(path(f"M {fmt(cx - 25)} {fmt(cy + 47)} C {fmt(cx - 24)} {fmt(cy + 20)}, {fmt(cx - 5)} {fmt(cy + 10)}, {fmt(cx - 2.5)} {fmt(cy)} L {fmt(cx + 2.5)} {fmt(cy)} C {fmt(cx + 5)} {fmt(cy + 10)}, {fmt(cx + 24)} {fmt(cy + 20)}, {fmt(cx + 25)} {fmt(cy + 47)}"))
    # Sand heaps & stream
    c.append(style(fill=WHITE, stroke=None))
    c.append(path(f"M {fmt(cx - 18)} {fmt(cy - 25)} Q {fmt(cx)} {fmt(cy - 21)} {fmt(cx + 18)} {fmt(cy - 25)} L {fmt(cx + 3)} {fmt(cy - 4)} L {fmt(cx - 3)} {fmt(cy - 4)} Z", True))
    c.append(path(f"M {fmt(cx - 20)} {fmt(cy + 45)} Q {fmt(cx)} {fmt(cy + 19)} {fmt(cx + 20)} {fmt(cy + 45)} Z", True))
    c.append(rect(cx - 2.2, cy - 2, 4.4, 34))

    # Small flanking maritime stars inside the ring
    for sx in (-1, 1):
        c.append(poly(diamond_pts(cx + sx * 66, cy, 8.5, 8.5)))

    build("seal_die", S, S, c, scale=1, out_path=ROOT / "docs" / "design" / "ui" / "sources" / "seal_die.png")


# ---------------- 7. BESPOKE MARITIME ICON SET (Replaces jarring Unicode glyphs!) ----------------
def build_icon(name: str, cmds: list[dict]) -> None:
    build(f"icon_{name}", 64, 64, cmds, scale=2, out_path=ICON_OUT / f"{name}.png")


def icons() -> None:
    # 1. star: 8-point engraved admiralty star (for work/missions)
    pts = []
    for i in range(16):
        a = math.radians(i * 22.5 - 90)
        r = 25 if i % 4 == 0 else (18 if i % 2 == 0 else 8.5)
        pts.append((32 + r * math.cos(a), 32 + r * math.sin(a)))
    build_icon("star", [
        style(fill=RED, stroke=INK, weight=2.2),
        poly(pts),
        style(fill=GOLD_L, stroke=None),
        ellipse(32, 32, 4.5),
    ])

    # 2. up / down: engraved morale & market trend pennants
    build_icon("up", [
        style(fill=SEA, stroke=INK, weight=2.4),
        poly([(32, 10), (50, 34), (39, 34), (39, 54), (25, 54), (25, 34), (14, 34)]),
    ])
    build_icon("down", [
        style(fill=RED, stroke=INK, weight=2.4),
        poly([(32, 54), (50, 30), (39, 30), (39, 10), (25, 10), (25, 30), (14, 30)]),
    ])

    # 3. battle: crossed curved naval cutlasses
    blade_l = "M 18 46 C 28 36, 40 24, 53 10 C 48 22, 38 35, 22 49 Z"
    blade_r = mirror_d(blade_l, 32)
    build_icon("battle", [
        style(fill=INK, stroke=INK, weight=1.4),
        path(blade_l, True),
        path(blade_r, True),
        style(stroke=RED, weight=3.0),
        path("M 11 39 L 25 53"),
        path("M 53 39 L 39 53"),
        style(fill=GOLD, stroke=INK, weight=1.6),
        ellipse(14, 50, 4.0),
        ellipse(50, 50, 4.0),
    ])

    # 4. port: fluked admiralty anchor
    build_icon("port", [
        style(fill=None, stroke=INK, weight=4.0),
        ellipse(32, 14, 6.5),
        path("M 32 21 L 32 52"),
        path("M 18 28 L 46 28"),
        path("M 14 40 C 16 52, 24 55, 32 55 C 40 55, 48 52, 50 40"),
        style(fill=INK, stroke=None),
        poly([(11, 41), (15, 34), (19, 43)]),
        poly([(53, 41), (49, 34), (45, 43)]),
    ])

    # 5. crew: figure-eight rope knot / mariner's wheel
    c_crew = [style(fill=None, stroke=INK, weight=3.6), ellipse(32, 32, 15)]
    for k in range(8):
        a = math.radians(k * 45)
        c_crew.append(path(f"M {fmt(32 + 9 * math.cos(a))} {fmt(32 + 9 * math.sin(a))} L {fmt(32 + 25 * math.cos(a))} {fmt(32 + 25 * math.sin(a))}"))
    c_crew.extend([style(fill=GOLD, stroke=INK, weight=2.2), ellipse(32, 32, 6.5)])
    build_icon("crew", c_crew)

    # 6. nation: heraldic crown
    build_icon("nation", [
        style(fill=GOLD, stroke=INK, weight=2.6),
        poly([(10, 46), (10, 22), (22, 34), (32, 15), (42, 34), (54, 22), (54, 46)]),
        style(fill=RED, stroke=INK, weight=1.8),
        rect(11, 45, 42, 7, 2),
        style(fill=RED, stroke=None),
        ellipse(32, 14, 3.5),
        ellipse(10, 21, 3.0),
        ellipse(54, 21, 3.0),
    ])

    # 7. trade: merchant balance scales
    build_icon("trade", [
        style(stroke=INK, weight=3.4),
        path("M 32 12 L 32 52"),
        path("M 20 52 L 44 52"),
        path("M 12 22 L 52 22"),
        style(stroke=SEPIA, weight=2.0),
        path("M 15 22 L 9 37 L 21 37 Z", True),
        path("M 49 22 L 43 37 L 55 37 Z", True),
        style(fill=GOLD, stroke=INK, weight=2.0),
        path("M 7 37 Q 15 45 23 37 Z", True),
        path("M 41 37 Q 49 45 57 37 Z", True),
    ])

    # 8. skull: woodcut Jolly Roger
    build_icon("skull", [
        style(stroke=INK, weight=4.0),
        path("M 13 52 L 51 36"),
        path("M 51 52 L 13 36"),
        style(fill=PAPER_L, stroke=INK, weight=2.8),
        ellipse(32, 26, 15, 13.5),
        rect(24, 34, 16, 8, 3),
        style(fill=INK, stroke=None),
        ellipse(26, 26, 3.6, 4.0),
        ellipse(38, 26, 3.6, 4.0),
        poly([(32, 31), (34.5, 36), (29.5, 36)]),
    ])

    # 9. note: calligraphic quill nib
    build_icon("note", [
        style(fill=SEPIA, stroke=INK, weight=2.2),
        path("M 48 12 C 36 16, 22 28, 14 52 C 26 46, 40 38, 48 12 Z", True),
        style(stroke=PAPER_L, weight=1.6),
        path("M 15 51 L 44 18"),
    ])

    # 10-12. Shot types: round, chain, grape
    build_icon("shot_round", [
        style(fill=INK, stroke=INK, weight=2.0),
        ellipse(32, 32, 18),
        style(fill=PAPER_L, stroke=None),
        ellipse(25, 25, 4.5, 3.2, -35),
    ])
    build_icon("shot_chain", [
        style(stroke=INK, weight=3.6),
        path("M 22 40 L 42 24"),
        style(fill=INK, stroke=INK, weight=2.0),
        ellipse(19, 43, 11.5),
        ellipse(45, 21, 11.5),
        style(fill=PAPER_L, stroke=None),
        ellipse(15, 39, 3.0, 2.2),
        ellipse(41, 17, 3.0, 2.2),
    ])
    c_grape = [style(fill=INK, stroke=INK, weight=1.5)]
    for gx, gy in [(32, 16), (22, 26), (32, 26), (42, 26), (17, 37), (27, 37), (37, 37), (47, 37), (24, 48), (34, 48), (40, 48)]:
        c_grape.append(ellipse(gx, gy, 5.2))
    build_icon("shot_grape", c_grape)

    # 13-16. Ship condition icons: hull, sails, guns, hands
    build_icon("hull", [
        style(fill=SEPIA, stroke=INK, weight=2.6),
        path("M 10 26 L 54 26 L 46 46 Q 32 52 18 46 Z", True),
        style(stroke=PAPER_L, weight=1.8),
        path("M 16 34 L 48 34"),
    ])
    build_icon("sails", [
        style(stroke=INK, weight=3.2),
        path("M 32 10 L 32 54"),
        path("M 14 18 L 50 18"),
        style(fill=PAPER_L, stroke=INK, weight=2.4),
        path("M 16 18 C 20 30, 18 40, 14 48 Q 32 42 50 48 C 46 40, 44 30, 48 18 Z", True),
    ])
    build_icon("guns", [
        style(fill=INK, stroke=INK, weight=2.2),
        path("M 12 34 L 48 26 L 50 36 L 14 42 Z", True),
        ellipse(12, 38, 4.5),
        style(fill=GOLD, stroke=INK, weight=2.2),
        ellipse(24, 45, 7.5),
        ellipse(40, 44, 6.0),
    ])
    build_icon("hands", [
        style(fill=INK, stroke=INK, weight=2.2),
        ellipse(32, 21, 9.5),
        path("M 14 52 C 14 38, 22 33, 32 33 C 42 33, 50 38, 50 52 Z", True),
    ])

    # 17. manicule / bookmark pointer (17th-c. admiralty nib arrow)
    build_icon("manicule", [
        style(fill=RED, stroke=INK, weight=2.2),
        poly([(10, 26), (36, 26), (36, 15), (55, 32), (36, 49), (36, 38), (10, 38)]),
        style(fill=GOLD_L, stroke=None),
        poly(diamond_pts(22, 32, 4.5, 4.5)),
    ])


if __name__ == "__main__":
    all_targets = ["divider", "corner", "crest", "compass_rose", "portrait_frame", "seal_die", "icons"]
    which = sys.argv[1:] or all_targets
    for w in which:
        globals()[w]()
