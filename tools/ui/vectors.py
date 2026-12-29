#!/usr/bin/env python3
"""Draw hyper-detailed copperplate engravings, compass roses, hardware masks,
bookplate cartouches, watermarks, and 22 hand-tinted woodcut maritime icons
with Storytold's VectorCraft (https://github.com/storytold/vectorcraft).

Writes editable .vectorcraft sources to docs/design/ui/sources/vectors and crisp 2x
transparent PNGs to game/art/ui (and game/art/ui/icons).

    python3 tools/ui/vectors.py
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
TMP_MASKS = ROOT / "docs" / "design" / "ui" / "sources"
OUT.mkdir(parents=True, exist_ok=True)
ICON_OUT.mkdir(parents=True, exist_ok=True)
SRC.mkdir(parents=True, exist_ok=True)

# Master 17th-century hydrographer & copperplate illumination palette
INK = "#22160E"
INK_M = "#3B281B"
SEPIA = "#5E4631"
FADED = "#7B6145"
RED = "#9E2E1D"
RED_D = "#6F1D12"
GOLD = "#AF7E2A"
GOLD_L = "#DFB864"
GOLD_P = "#F3DCA0"
PAPER = "#F4EAD5"
PAPER_L = "#FAF3E4"
PAPER_S = "#E3D2AE"
SEA = "#225D63"
SEA_L = "#5A8E91"
STEEL = "#8C9396"
STEEL_L = "#C8CFD1"
WOOD = "#7A4C2A"
WOOD_D = "#4A2C16"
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


def style(fill: str | None = None, stroke: str | None = None, weight: float = 1.6, cap: str = "round", join: str = "round", dash=None) -> dict:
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
        ln = math.hypot(dx, dy) or 1.0
        nx, ny = -dy / ln, dx / ln
        hw = w_fn(t) * 0.5
        left.append((x + nx * hw, y + ny * hw))
        right.append((x - nx * hw, y - ny * hw))
    ring = left + list(reversed(right))
    return "M " + " L ".join(f"{fmt(x)} {fmt(y)}" for x, y in ring) + " Z"


def sample_cubic(p0, p1, p2, p3, steps: int = 24) -> list[tuple[float, float]]:
    pts = []
    for i in range(steps + 1):
        t = i / steps
        mt = 1.0 - t
        x = mt**3 * p0[0] + 3 * mt**2 * t * p1[0] + 3 * mt * t**2 * p2[0] + t**3 * p3[0]
        y = mt**3 * p0[1] + 3 * mt**2 * t * p1[1] + 3 * mt * t**2 * p2[1] + t**3 * p3[1]
        pts.append((x, y))
    return pts


def diamond(cx: float, cy: float, rx: float, ry: float) -> dict:
    return poly([(cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)], True)


def fleur_de_lis(cx: float, cy: float, scale: float = 1.0, fill: str = RED, accent: str = GOLD_L, stroke: str = INK) -> list[dict]:
    """Heraldic 17th-century fleur-de-lis pointing up (centered at base cx, cy)."""
    s = scale
    cmds: list[dict] = []
    # Side petals
    cmds.append(style(fill=fill, stroke=stroke, weight=1.1 * s))
    left_petal = (
        f"M {fmt(cx - 2*s)} {fmt(cy - 3*s)} "
        f"C {fmt(cx - 10*s)} {fmt(cy - 5*s)} {fmt(cx - 13*s)} {fmt(cy - 14*s)} {fmt(cx - 8*s)} {fmt(cy - 18*s)} "
        f"C {fmt(cx - 5*s)} {fmt(cy - 20*s)} {fmt(cx - 3*s)} {fmt(cy - 15*s)} {fmt(cx - 5*s)} {fmt(cy - 12*s)} "
        f"C {fmt(cx - 6*s)} {fmt(cy - 10*s)} {fmt(cx - 4*s)} {fmt(cy - 7*s)} {fmt(cx - 1.5*s)} {fmt(cy - 6*s)} Z"
    )
    cmds.append(path(left_petal, True))
    cmds.append(path(mirror_d(left_petal, cx), True))
    # Central spear petal
    center_petal = (
        f"M {fmt(cx)} {fmt(cy - 26*s)} "
        f"C {fmt(cx + 4.8*s)} {fmt(cy - 19*s)} {fmt(cx + 4.5*s)} {fmt(cy - 10*s)} {fmt(cx + 1.8*s)} {fmt(cy - 3*s)} "
        f"L {fmt(cx - 1.8*s)} {fmt(cy - 3*s)} "
        f"C {fmt(cx - 4.5*s)} {fmt(cy - 10*s)} {fmt(cx - 4.8*s)} {fmt(cy - 19*s)} {fmt(cx)} {fmt(cy - 26*s)} Z"
    )
    cmds.append(path(center_petal, True))
    # Highlight rib down center spear
    cmds.append(style(stroke=accent, weight=1.0 * s))
    cmds.append(path(f"M {fmt(cx)} {fmt(cy - 22*s)} L {fmt(cx)} {fmt(cy - 5*s)}", False))
    # Horizontal collar band + lower flared foot
    cmds.append(style(fill=accent, stroke=stroke, weight=1.0 * s))
    cmds.append(rect(cx - 5.5 * s, cy - 4.5 * s, 11 * s, 3.0 * s, r=1.0 * s))
    cmds.append(style(fill=fill, stroke=stroke, weight=0.9 * s))
    cmds.append(poly([(cx - 3.5 * s, cy - 1.5 * s), (cx + 3.5 * s, cy - 1.5 * s), (cx + 5.2 * s, cy + 3.5 * s), (cx, cy + 1.6 * s), (cx - 5.2 * s, cy + 3.5 * s)], True))
    return cmds


def shaded_star_point(cx: float, cy: float, deg: float, r_tip: float, r_waist: float, half_ang: float, dark: str, light: str, stroke: str = INK, weight: float = 0.85) -> list[dict]:
    """One classic Willem Blaeu faceted compass needle (split dark/light halves)."""
    a = math.radians(deg - 90.0)
    al = math.radians(deg - 90.0 - half_ang)
    ar = math.radians(deg - 90.0 + half_ang)
    tip = (cx + r_tip * math.cos(a), cy + r_tip * math.sin(a))
    wl = (cx + r_waist * math.cos(al), cy + r_waist * math.sin(al))
    wr = (cx + r_waist * math.cos(ar), cy + r_waist * math.sin(ar))
    return [
        style(fill=dark, stroke=stroke, weight=weight),
        poly([(cx, cy), wl, tip], True),
        style(fill=light, stroke=stroke, weight=weight),
        poly([(cx, cy), tip, wr], True),
    ]


# =============================================================================
# 1. ROYAL HYDROGRAPHER'S TITLE CREST (420x270 @ 2x = 840x540)
# =============================================================================
def build_crest() -> None:
    w, h = 420, 270
    cx, cy = 210.0, 122.0
    c: list[dict] = []

    # --- Crossed naval cutlasses tucked behind the cartouche ---
    for sign in (-1.0, 1.0):
        ang = math.radians(-38.0 if sign < 0 else 218.0)
        ca, sa = math.cos(ang), math.sin(ang)
        px, py = -sa, ca

        def pt(u: float, v: float) -> tuple[float, float]:
            return (cx + u * ca + v * px, cy + u * sa + v * py)

        # Slightly curved steel blade
        blade = [
            pt(-28, -3.2), pt(54, -4.4), pt(92, -3.0), pt(112, 0.2),
            pt(94, 4.4), pt(52, 4.2), pt(-28, 3.0),
        ]
        c.append(style(fill=STEEL_L, stroke=INK, weight=1.4))
        c.append(poly(blade, True))
        # Dark lower blade bevel + fuller line
        c.append(style(fill=STEEL, stroke=None))
        c.append(poly([pt(-24, 0.4), pt(96, 1.2), pt(110, 0.3), pt(94, 3.8), pt(-24, 2.7)], True))
        c.append(style(stroke=INK_M, weight=0.9))
        c.append(poly([pt(-18, -1.2), pt(84, -0.8)], False))
        # Brass cup basket-guard & knuckle bow
        c.append(style(fill=GOLD_L, stroke=INK, weight=1.4))
        c.append(poly([pt(-27, -11), pt(-33, -10), pt(-35, 11), pt(-28, 12)], True))
        c.append(style(fill=None, stroke=GOLD, weight=2.4))
        c.append(poly([pt(-33, 10), pt(-48, 12), pt(-60, 7), pt(-66, 0)], False))
        c.append(style(fill=None, stroke=INK, weight=1.0))
        c.append(poly([pt(-33, 10), pt(-48, 12), pt(-60, 7), pt(-66, 0)], False))
        # Wire-wrapped dark leather grip & brass pommel
        c.append(style(fill=WOOD_D, stroke=INK, weight=1.3))
        c.append(poly([pt(-33, -4.0), pt(-62, -3.2), pt(-62, 3.2), pt(-33, 4.0)], True))
        c.append(style(stroke=GOLD_L, weight=0.9))
        for g in (-40, -46, -52, -58):
            c.append(poly([pt(g, -3.4), pt(g - 2.5, 3.4)], False))
        c.append(style(fill=GOLD, stroke=INK, weight=1.3))
        c.append(ellipse(*pt(-66, 0), 5.0, 5.0))

    # --- Symmetrical Baroque Acanthus & Calligraphic Scrollwork Flourishes ---
    def add_scroll_pair(pts: list[tuple[float, float]], w_fn, fill: str = INK) -> None:
        d = tapered_stroke(pts, w_fn)
        c.append(style(fill=fill))
        c.append(path(d, True))
        c.append(path(mirror_d(d, cx), True))

    # Major upper & lower S-scrolls flanking the medallion
    s1 = sample_cubic((cx - 64, cy - 10), (cx - 98, cy - 42), (cx - 140, cy - 28), (cx - 154, cy - 2), 28)
    s1 += sample_cubic((cx - 154, cy - 2), (cx - 160, cy + 12), (cx - 146, cy + 20), (cx - 134, cy + 12), 18)[1:]
    add_scroll_pair(s1, lambda t: 4.8 * math.sin(t * math.pi) ** 0.72 + 1.0, INK)

    s2 = sample_cubic((cx - 66, cy + 8), (cx - 98, cy + 36), (cx - 144, cy + 34), (cx - 174, cy + 12), 26)
    s2 += sample_cubic((cx - 174, cy + 12), (cx - 188, cy + 2), (cx - 182, cy - 16), (cx - 166, cy - 14), 16)[1:]
    add_scroll_pair(s2, lambda t: 3.6 * math.sin(t * math.pi) ** 0.8 + 0.85, INK)

    # Secondary gold-accented counter-curl & laurel sprig
    s3 = sample_cubic((cx - 88, cy - 18), (cx - 114, cy - 48), (cx - 158, cy - 44), (cx - 178, cy - 26), 22)
    add_scroll_pair(s3, lambda t: 2.6 * math.sin(t * math.pi) + 0.7, GOLD)

    # Engraved laurel leaves & crimson/gold berries along the scroll wings
    leaves = [
        (cx - 104, cy - 26, -34, 10.5, 4.2, GOLD_L),
        (cx - 122, cy - 30, -18, 9.5, 3.8, GOLD),
        (cx - 142, cy - 24, 14, 8.5, 3.4, GOLD_L),
        (cx - 108, cy + 22, 26, 10.0, 3.9, GOLD_L),
        (cx - 130, cy + 26, 10, 9.0, 3.5, GOLD),
        (cx - 156, cy + 18, -16, 8.2, 3.2, GOLD_L),
    ]
    for lx, ly, ang, rx, ry, col in leaves:
        for sx in (lx, cx * 2.0 - lx):
            rot = ang if sx == lx else -ang
            c.append(style(fill=col, stroke=INK, weight=1.0))
            c.append(ellipse(sx, ly, rx, ry, rot=rot))
    # Berry triplets & stipple dots
    for bx, by, r, col in [
        (cx - 134, cy + 11, 2.8, RED),
        (cx - 166, cy - 13, 2.5, RED),
        (cx - 184, cy - 24, 2.1, GOLD),
        (cx - 194, cy - 6, 1.8, INK),
        (cx - 199, cy + 3, 1.3, SEPIA),
        (cx - 94, cy - 36, 1.6, INK),
    ]:
        c.append(style(fill=col))
        c.append(ellipse(bx, by, r))
        c.append(ellipse(cx * 2.0 - bx, by, r))

    # --- 32-Ray Sunburst Compass Halo behind the Medallion ---
    for i in range(32):
        deg = i * 11.25
        a = math.radians(deg - 90.0)
        if i % 4 == 0:
            r_out = 68.0
            hw = 5.5
            col_d, col_l = INK, GOLD_L
        elif i % 2 == 0:
            r_out = 61.5
            hw = 4.0
            col_d, col_l = SEPIA, GOLD_P
        else:
            r_out = 56.5
            hw = 2.6
            col_d, col_l = FADED, PAPER_L
        c.extend(shaded_star_point(cx, cy, deg, r_out, 46.0, hw, col_d, col_l, INK, 0.7))

    # --- Ornate Rope-Twist & Beaded Brass Medallion Cartouche ---
    c.append(style(fill=GOLD, stroke=INK, weight=1.8))
    c.append(ellipse(cx, cy, 52.0))
    c.append(style(fill=GOLD_L, stroke=INK, weight=1.2))
    c.append(ellipse(cx, cy, 48.0))
    # 36 braided rope-twist slanted ticks around the brass collar
    c.append(style(stroke=WOOD_D, weight=1.35))
    for i in range(36):
        a = math.radians(i * 10.0)
        a2 = a + 0.12
        c.append(poly([
            (cx + 46.2 * math.cos(a), cy + 46.2 * math.sin(a)),
            (cx + 51.6 * math.cos(a2), cy + 51.6 * math.sin(a2)),
        ], False))
    # Inner ivory ground + compass degree tick track
    c.append(style(fill=PAPER_L, stroke=INK, weight=1.6))
    c.append(ellipse(cx, cy, 43.0))
    c.append(style(fill=PAPER, stroke=SEPIA, weight=0.9))
    c.append(ellipse(cx, cy, 37.5))
    # 48 fine degree ticks around the inner bezel
    c.append(style(stroke=INK_M, weight=0.9))
    for i in range(48):
        a = math.radians(i * 7.5)
        r0 = 37.5 if i % 4 == 0 else 39.6
        c.append(poly([
            (cx + r0 * math.cos(a), cy + r0 * math.sin(a)),
            (cx + 42.6 * math.cos(a), cy + 42.6 * math.sin(a)),
        ], False))
    # Small gold pearl rivets at the 4 cardinal points on the brass collar
    for deg in (90, 180, 270):
        a = math.radians(deg - 90.0)
        c.append(style(fill=GOLD_P, stroke=INK, weight=1.0))
        c.append(ellipse(cx + 48.5 * math.cos(a), cy + 48.5 * math.sin(a), 2.8))
    # Crowning crimson & gold fleur-de-lis at North (top of medallion)
    c.extend(fleur_de_lis(cx, cy - 48.5, scale=1.05, fill=RED, accent=GOLD_L, stroke=INK))

    # --- Turned-Wood & Brass 17th-Century Hourglass (perfectly centered at cx, cy) ---
    hg_w = 21.0
    hg_h = 28.0
    # Top & bottom stepped turned walnut & brass plinths
    for sgn in (-1.0, 1.0):
        y_outer = cy + sgn * hg_h
        y_inner = cy + sgn * (hg_h - 4.8)
        c.append(style(fill=WOOD, stroke=INK, weight=1.4))
        c.append(rect(cx - hg_w, min(y_outer, y_inner), hg_w * 2.0, abs(y_outer - y_inner), r=1.5))
        c.append(style(fill=GOLD_L, stroke=INK, weight=1.0))
        y_trim = cy + sgn * (hg_h - 6.8)
        c.append(rect(cx - hg_w + 2.5, min(y_inner, y_trim), (hg_w - 2.5) * 2.0, abs(y_inner - y_trim), r=0.8))

    # 4 turned baluster columns (outer pair + inner back pair)
    for col_x, col_w, col_fill in [
        (cx - 16.5, 3.2, WOOD), (cx + 16.5, 3.2, WOOD),
        (cx - 12.2, 2.0, GOLD), (cx + 12.2, 2.0, GOLD),
    ]:
        c.append(style(fill=col_fill, stroke=INK, weight=1.0))
        c.append(rect(col_x - col_w * 0.5, cy - hg_h + 6.5, col_w, (hg_h - 6.5) * 2.0, r=0.8))
        # Turned central collar bead on each baluster
        c.append(style(fill=GOLD_L, stroke=INK, weight=0.9))
        c.append(ellipse(col_x, cy, col_w * 0.85, 2.4))

    # Blown crystal glass bulbs (upper & lower)
    glass_d = (
        f"M {fmt(cx - 12.5)} {fmt(cy - 21.0)} "
        f"C {fmt(cx - 12.5)} {fmt(cy - 7.5)} {fmt(cx - 2.8)} {fmt(cy - 2.2)} {fmt(cx - 1.5)} {fmt(cy)} "
        f"C {fmt(cx - 2.8)} {fmt(cy + 2.2)} {fmt(cx - 12.5)} {fmt(cy + 7.5)} {fmt(cx - 12.5)} {fmt(cy + 21.0)} "
        f"L {fmt(cx + 12.5)} {fmt(cy + 21.0)} "
        f"C {fmt(cx + 12.5)} {fmt(cy + 7.5)} {fmt(cx + 2.8)} {fmt(cy + 2.2)} {fmt(cx + 1.5)} {fmt(cy)} "
        f"C {fmt(cx + 2.8)} {fmt(cy - 2.2)} {fmt(cx + 12.5)} {fmt(cy - 7.5)} {fmt(cx + 12.5)} {fmt(cy - 21.0)} Z"
    )
    c.append(style(fill="#F7F1E2", stroke=INK, weight=1.5))
    c.append(path(glass_d, True))

    # Rich amber-gold sand in upper funnel & lower mound + pouring stream
    upper_sand = (
        f"M {fmt(cx - 8.6)} {fmt(cy - 11.2)} "
        f"Q {fmt(cx)} {fmt(cy - 9.0)} {fmt(cx + 8.6)} {fmt(cy - 11.2)} "
        f"C {fmt(cx + 6.5)} {fmt(cy - 5.2)} {fmt(cx + 1.6)} {fmt(cy - 1.8)} {fmt(cx)} {fmt(cy)} "
        f"C {fmt(cx - 1.6)} {fmt(cy - 1.8)} {fmt(cx - 6.5)} {fmt(cy - 5.2)} {fmt(cx - 8.6)} {fmt(cy - 11.2)} Z"
    )
    lower_sand = (
        f"M {fmt(cx - 11.4)} {fmt(cy + 20.6)} "
        f"C {fmt(cx - 9.2)} {fmt(cy + 14.0)} {fmt(cx - 3.6)} {fmt(cy + 10.6)} {fmt(cx)} {fmt(cy + 9.2)} "
        f"C {fmt(cx + 3.6)} {fmt(cy + 10.6)} {fmt(cx + 9.2)} {fmt(cy + 14.0)} {fmt(cx + 11.4)} {fmt(cy + 20.6)} Z"
    )
    c.append(style(fill=GOLD, stroke=SEPIA, weight=0.9))
    c.append(path(upper_sand, True))
    c.append(path(lower_sand, True))
    # Lit gold highlight facet on left side of sand & pouring gold thread
    c.append(style(fill=GOLD_P, stroke=None))
    c.append(poly([(cx - 7.0, cy - 10.8), (cx - 1.5, cy - 9.8), (cx - 0.5, cy - 2.0), (cx - 5.0, cy - 6.2)], True))
    c.append(poly([(cx - 8.5, cy + 19.6), (cx - 0.6, cy + 10.4), (cx - 1.2, cy + 19.6)], True))
    c.append(style(stroke=GOLD, weight=1.3))
    c.append(poly([(cx, cy + 0.5), (cx, cy + 9.5)], False))
    # Falling sand stipple dots & crisp glass specular highlights
    c.append(style(fill=GOLD_L))
    for sy in (3.0, 5.5, 8.0):
        c.append(ellipse(cx, cy + sy, 0.85))
    c.append(style(stroke=WHITE, weight=1.5))
    c.append(path(f"M {fmt(cx - 9.2)} {fmt(cy - 18.0)} C {fmt(cx - 8.8)} {fmt(cy - 11.5)} {fmt(cx - 5.2)} {fmt(cy - 7.0)} {fmt(cx - 3.6)} {fmt(cy - 4.2)}", False))
    c.append(path(f"M {fmt(cx - 9.2)} {fmt(cy + 17.5)} C {fmt(cx - 8.8)} {fmt(cy + 12.0)} {fmt(cx - 5.5)} {fmt(cy + 8.0)} {fmt(cx - 3.8)} {fmt(cy + 5.2)}", False))
    # Crimson velvet tie cord around waist
    c.append(style(fill=RED, stroke=INK, weight=0.9))
    c.append(rect(cx - 3.2, cy - 1.4, 6.4, 2.8, r=1.0))

    # --- Engraved Woodcut Ocean Swell below the medallion (clean clearance below R=68 -> y=190+) ---
    # Soft pale sea-teal under-wash behind wave crests
    c.append(style(fill=SEA_L, stroke=None))
    c.append(path(
        f"M {fmt(cx - 114)} 206 Q {fmt(cx - 72)} 195 {fmt(cx - 36)} 206 T {fmt(cx + 36)} 206 T {fmt(cx + 114)} 206 "
        f"Q {fmt(cx + 76)} 214 {fmt(cx + 36)} 212 T {fmt(cx - 36)} 212 T {fmt(cx - 114)} 206 Z",
        True,
    ))
    wave_rows = [
        (198.0, 122.0, 5.2, 4, 2.5, INK),
        (210.0, 96.0, 4.4, 3, 2.0, INK_M),
        (221.0, 68.0, 3.4, 3, 1.5, SEPIA),
        (231.0, 38.0, 2.2, 2, 1.1, FADED),
    ]
    for wy, half_w, amp, periods, max_thick, col in wave_rows:
        pts = []
        steps = 44
        for i in range(steps + 1):
            u = -1.0 + 2.0 * i / steps
            x = cx + u * half_w
            env = math.cos(u * math.pi * 0.5) ** 1.15
            y = wy - math.sin(u * periods * math.pi) * amp * env
            pts.append((x, y))
        d = tapered_stroke(pts, lambda t, mt=max_thick: mt * math.sin(t * math.pi) ** 0.75 + 0.45)
        c.append(style(fill=col))
        c.append(path(d, True))
    # Tiny engraved diamond & dots beneath the final wave
    c.append(style(fill=GOLD, stroke=INK, weight=0.9))
    c.append(diamond(cx, 244.0, 4.2, 4.2))
    c.append(style(fill=RED))
    c.append(ellipse(cx - 12.0, 244.0, 1.8))
    c.append(ellipse(cx + 12.0, 244.0, 1.8))

    build("crest", w, h, c, scale=2)


# =============================================================================
# 2. ILLUMINATED COPPERPLATE MARITIME FLEURON DIVIDER (480x56 @ 2x = 960x112)
# =============================================================================
def build_divider() -> None:
    w, h = 480, 56
    cx, cy = 240.0, 28.0
    c: list[dict] = []

    # Tapered calligraphic horizontal rules cleanly terminating outside central cartouche
    for side in (-1.0, 1.0):
        # Main tapered line
        x0 = cx + side * 66.0
        x1 = cx + side * 224.0
        pts = [(x0 + (x1 - x0) * (i / 24.0), cy) for i in range(25)]
        d = tapered_stroke(pts, lambda t: 2.3 * (1.0 - 0.65 * t) * math.sin(min(1.0, t * 5.0) * math.pi * 0.5) + 0.45)
        c.append(style(fill=INK))
        c.append(path(d, True))
        # Delicate parallel secondary filigree hairlines above & below near the center
        for dy in (-4.2, 4.2):
            sx0 = cx + side * 72.0
            sx1 = cx + side * 144.0
            spts = [(sx0 + (sx1 - sx0) * (i / 14.0), cy + dy) for i in range(15)]
            sd = tapered_stroke(spts, lambda t: 1.05 * (1.0 - t) + 0.25)
            c.append(style(fill=SEPIA))
            c.append(path(sd, True))
        # Terminal spear-tip & triple pearl finial at outer wing ends
        tx = cx + side * 229.0
        c.append(style(fill=GOLD, stroke=INK, weight=0.9))
        c.append(diamond(tx, cy, 4.0, 2.5))
        c.append(style(fill=RED))
        c.append(ellipse(cx + side * 237.0, cy, 1.8))
        c.append(style(fill=INK))
        c.append(ellipse(cx + side * 242.0, cy, 1.1))
        # Mid-wing compass pip
        c.append(style(fill=GOLD_L, stroke=INK, weight=0.85))
        c.append(diamond(cx + side * 150.0, cy, 3.6, 3.6))

    # Symmetrical baroque double-volute scrolls embracing the central lozenge
    upper_volute = sample_cubic((cx - 18, cy - 3), (cx - 32, cy - 22), (cx - 58, cy - 20), (cx - 63, cy - 5), 24)
    upper_volute += sample_cubic((cx - 63, cy - 5), (cx - 66, cy + 4), (cx - 56, cy + 9), (cx - 48, cy + 4), 14)[1:]
    du = tapered_stroke(upper_volute, lambda t: 3.1 * math.sin(t * math.pi) ** 0.75 + 0.65)
    c.append(style(fill=INK))
    c.append(path(du, True))
    c.append(path(mirror_d(du, cx), True))

    lower_volute = sample_cubic((cx - 18, cy + 3), (cx - 32, cy + 22), (cx - 58, cy + 20), (cx - 63, cy + 5), 24)
    dl = tapered_stroke(lower_volute, lambda t: 2.6 * math.sin(t * math.pi) ** 0.75 + 0.55)
    c.append(style(fill=INK_M))
    c.append(path(dl, True))
    c.append(path(mirror_d(dl, cx), True))

    # Gold botanical laurel leaves nestled inside each volute
    for lx, ly, ang in [(cx - 40, cy - 11, -24), (cx - 40, cy + 11, 24), (cx - 52, cy, 0)]:
        for sx in (lx, cx * 2.0 - lx):
            rot = ang if sx == lx else -ang
            c.append(style(fill=GOLD_L, stroke=INK, weight=0.9))
            c.append(ellipse(sx, ly, 6.2, 2.7, rot=rot))

    # Central faceted compass-star & crimson Venetian jewel medallion
    c.append(style(fill=GOLD_L, stroke=INK, weight=1.3))
    c.append(diamond(cx, cy, 20.0, 14.5))
    c.append(style(fill=PAPER_L, stroke=INK, weight=1.1))
    c.append(diamond(cx, cy, 14.2, 10.2))
    # 4-point mini rose inside diamond
    for deg in (0, 90, 180, 270):
        c.extend(shaded_star_point(cx, cy, deg, 12.0 if deg % 180 else 9.0, 3.2, 26.0, INK, GOLD, INK, 0.6))
    c.append(style(fill=RED, stroke=INK, weight=1.0))
    c.append(diamond(cx, cy, 6.2, 6.2))
    c.append(style(fill=GOLD_P))
    c.append(ellipse(cx, cy, 1.8))

    build("divider", w, h, c, scale=2)


# =============================================================================
# 3. 32-POINT WILLEM BLAEU COPPERPLATE COMPASS ROSE (360x360 @ 2x = 720x720)
# =============================================================================
def build_compass_rose() -> None:
    w, h = 360, 360
    cx, cy = 180.0, 180.0
    c: list[dict] = []

    # Warm parchment compass disk + alternating black/cream latitude-style degree track
    c.append(style(fill=PAPER, stroke=INK, weight=2.0))
    c.append(ellipse(cx, cy, 168.0))
    c.append(style(fill=PAPER_L, stroke=INK, weight=1.4))
    c.append(ellipse(cx, cy, 160.0))
    # 36 alternating dark sepia & gold degree blocks around R=160..168
    for i in range(36):
        if i % 2 == 0:
            a0 = math.radians(i * 10.0)
            a1 = math.radians((i + 1) * 10.0)
            pts = [
                (cx + 160.5 * math.cos(a0), cy + 160.5 * math.sin(a0)),
                (cx + 167.5 * math.cos(a0), cy + 167.5 * math.sin(a0)),
                (cx + 167.5 * math.cos(a1), cy + 167.5 * math.sin(a1)),
                (cx + 160.5 * math.cos(a1), cy + 160.5 * math.sin(a1)),
            ]
            c.append(style(fill=INK_M, stroke=None))
            c.append(poly(pts, True))

    # Inner degree ticks R=150..160 (72 x 5-degree ticks)
    c.append(style(fill=None, stroke=SEPIA, weight=1.0))
    c.append(ellipse(cx, cy, 150.0))
    c.append(style(stroke=INK, weight=0.9))
    for deg in range(0, 360, 5):
        a = math.radians(deg - 90.0)
        r0 = 148.0 if deg % 45 == 0 else 151.5 if deg % 15 == 0 else 154.5
        c.append(poly([(cx + r0 * math.cos(a), cy + r0 * math.sin(a)), (cx + 159.5 * math.cos(a), cy + 159.5 * math.sin(a))], False))

    # Dedicated clean annular ring for cardinal & intercardinal lettering (R=118..148)
    c.append(style(fill=PAPER, stroke=GOLD, weight=1.1))
    c.append(ellipse(cx, cy, 118.0))
    c.append(style(fill=PAPER_L, stroke=INK, weight=1.2))
    c.append(ellipse(cx, cy, 113.0))

    # 16 quarter-winds (every 22.5° offset by 11.25°)
    for i in range(16):
        deg = i * 22.5 + 11.25
        c.extend(shaded_star_point(cx, cy, deg, 84.0, 22.0, 7.5, FADED, PAPER_S, SEPIA, 0.7))

    # 8 half-winds (22.5°, 67.5°, ...)
    for i in range(8):
        deg = i * 45.0 + 22.5
        c.extend(shaded_star_point(cx, cy, deg, 96.0, 26.0, 9.5, SEA, GOLD_P, INK, 0.85))

    # 4 intercardinal winds (45°, 135°, 225°, 315°)
    for deg in (45.0, 135.0, 225.0, 315.0):
        c.extend(shaded_star_point(cx, cy, deg, 108.0, 28.0, 13.0, SEPIA, GOLD_L, INK, 1.0))

    # 4 principal cardinal winds (N=0° in Venetian red & gold; E/S/W in iron-gall & gold)
    for deg in (0.0, 90.0, 180.0, 270.0):
        dark = RED if deg == 0.0 else INK
        light = GOLD_L if deg == 0.0 else PAPER_L
        c.extend(shaded_star_point(cx, cy, deg, 114.0 if deg != 0.0 else 108.0, 30.0, 16.0, dark, light, INK, 1.15))

    # Sumptuous Fleur-de-lis crowning North (cleanly clear of bold crimson N at R=134)
    c.extend(fleur_de_lis(cx, cy - 97.0, scale=0.84, fill=RED, accent=GOLD_L, stroke=INK))

    # Central chased brass & crimson compass boss
    c.append(style(fill=GOLD, stroke=INK, weight=1.5))
    c.append(ellipse(cx, cy, 16.0))
    c.append(style(fill=GOLD_P, stroke=INK, weight=1.0))
    c.append(ellipse(cx, cy, 10.5))
    c.append(style(fill=RED, stroke=INK, weight=0.9))
    c.append(diamond(cx, cy, 5.5, 5.5))
    c.append(style(fill=PAPER_L))
    c.append(ellipse(cx, cy, 1.8))

    # Crisp cardinal & intercardinal letters safely seated inside R=133 band
    # Note: North has the fleur-de-lis, so place N neatly above or slightly flanked -> place crisp N at top outer plaque or inside R=135?
    # Let's place E, S, W at R=134 and NE/SE/SW/NW at R=134, and N crisp right at cy - 140 (clear of fleur-de-lis tip at cy-140? Wait: fleur tip is cy-110 - 26*1.18 = cy-140.7!).
    # So move fleur-de-lis down slightly to cy-103 (tip at cy-133) and place bold red N cleanly above? Even better: place N at (cx, cy-146) or keep fleur-de-lis as the classic North symbol and place bold crimson 'N' right inside an engraved gold cartouche at cy-144!
    # Wait: let's size fleur-de-lis at scale=0.88 anchored at cy-100 (tip at cy-123), leaving R=136 completely clear for bold crimson 'N'!
    c.pop()  # keep center boss clean
    c.append(style(fill=PAPER_L))
    c.append(ellipse(cx, cy, 1.8))

    # Cardinal letters (E, S, W) + small red N above the fleur-de-lis (recompute fleur scale neatly)
    for label, deg, sz, col in [
        ("E", 90.0, 21, INK),
        ("S", 180.0, 21, INK),
        ("W", 270.0, 21, INK),
        ("NE", 45.0, 12.5, SEPIA),
        ("SE", 135.0, 12.5, SEPIA),
        ("SW", 225.0, 12.5, SEPIA),
        ("NW", 315.0, 12.5, SEPIA),
    ]:
        a = math.radians(deg - 90.0)
        r_txt = 134.5
        tx = cx + r_txt * math.cos(a)
        ty = cy + r_txt * math.sin(a) + sz * 0.34
        c.append(text(tx, ty, label, "IM Fell English SC", sz, col, "center"))
    # Bold crimson N crowned cleanly at top of ring (above fleur-de-lis)
    c.append(text(cx, cy - 134.0 + 7.0, "N", "IM Fell English SC", 22, RED, "center"))

    build("compass_rose", w, h, c, scale=2)


# =============================================================================
# 4. ROTATING MARINER'S COMPASS CARD FOR WINDDIAL (256x256 @ 2x = 512x512)
# =============================================================================
def build_compass_card() -> None:
    """Dedicated aged-ivory mariner's card mounted inside the brass binnacle.
    Delicate low-contrast Blaeu star so live teal polar & red no-go wedge pop sharply."""
    w, h = 256, 256
    cx, cy = 128.0, 128.0
    c: list[dict] = []

    # Aged ivory parchment card with soft tea-tinted perimeter
    c.append(style(fill="#EBDAB6", stroke=SEPIA, weight=1.6))
    c.append(ellipse(cx, cy, 124.0))
    c.append(style(fill="#F6EBD2", stroke=None))
    c.append(ellipse(cx, cy, 114.0))
    c.append(style(fill="#FAF2DF", stroke=None))
    c.append(ellipse(cx, cy, 94.0))

    # Concentric rhumb-line & degree rings
    c.append(style(fill=None, stroke="#9A8364", weight=1.1))
    c.append(ellipse(cx, cy, 121.0))
    c.append(style(fill=None, stroke="#B7A180", weight=0.9))
    c.append(ellipse(cx, cy, 111.0))
    c.append(style(fill=None, stroke="#C9B799", weight=0.8))
    c.append(ellipse(cx, cy, 88.0))
    c.append(style(fill=None, stroke="#D2C2A6", weight=0.75))
    c.append(ellipse(cx, cy, 56.0))

    # 72 inner degree ticks around R=111..121
    c.append(style(stroke="#6E573E", weight=0.9))
    for deg in range(0, 360, 5):
        a = math.radians(deg - 90.0)
        r0 = 111.5 if deg % 15 == 0 else 115.2
        c.append(poly([(cx + r0 * math.cos(a), cy + r0 * math.sin(a)), (cx + 120.5 * math.cos(a), cy + 120.5 * math.sin(a))], False))

    # 16 ultra-fine radiating rhumb lines across the ivory card
    c.append(style(stroke="#D4C4A8", weight=0.65))
    for i in range(16):
        a = math.radians(i * 22.5)
        c.append(poly([(cx + 18.0 * math.cos(a), cy + 18.0 * math.sin(a)), (cx + 110.0 * math.cos(a), cy + 110.0 * math.sin(a))], False))

    # Subtle 16-point Blaeu star (warm muted sepia/gold so live sailing polar remains king)
    for i in range(8):
        deg = i * 45.0 + 22.5
        c.extend(shaded_star_point(cx, cy, deg, 66.0, 18.0, 9.0, "#CEBE9E", "#EFE4CA", "#B7A382", 0.6))
    for deg in (45.0, 135.0, 225.0, 315.0):
        c.extend(shaded_star_point(cx, cy, deg, 82.0, 21.0, 11.5, "#BDA988", "#EDE0C2", "#9F8B6B", 0.7))
    for deg in (0.0, 90.0, 180.0, 270.0):
        dark = "#B44B38" if deg == 0.0 else "#9F896A"
        light = "#E6C785" if deg == 0.0 else "#EFE4CB"
        c.extend(shaded_star_point(cx, cy, deg, 92.0, 24.0, 13.5, dark, light, "#7F694D", 0.8))

    # Small crimson North fleur-de-lis spear tip + cardinal calligraphy inside the card
    c.extend(fleur_de_lis(cx, cy - 84.0, scale=0.62, fill=RED, accent=GOLD_L, stroke=INK_M))
    for label, deg, sz, col in [
        ("E", 90.0, 14.5, SEPIA),
        ("S", 180.0, 14.5, SEPIA),
        ("W", 270.0, 14.5, SEPIA),
        ("NE", 45.0, 9.5, FADED),
        ("SE", 135.0, 9.5, FADED),
        ("SW", 225.0, 9.5, FADED),
        ("NW", 315.0, 9.5, FADED),
    ]:
        a = math.radians(deg - 90.0)
        tx = cx + 99.5 * math.cos(a)
        ty = cy + 99.5 * math.sin(a) + sz * 0.34
        c.append(text(tx, ty, label, "IM Fell English SC", sz, col, "center"))

    build("compass_card", w, h, c, scale=2)


# =============================================================================
# 5. DUTCH PAPER-MILL WATERMARK (256x256 @ 2x = 512x512, sampled by paper.gdshader)
# =============================================================================
def build_watermark() -> None:
    """Fine copperplate etching compass + rhumb lines blended faintly into Ledger paper."""
    w, h = 256, 256
    cx, cy = 128.0, 128.0
    c: list[dict] = []

    c.append(style(fill=None, stroke=INK, weight=1.4))
    c.append(ellipse(cx, cy, 108.0))
    c.append(style(fill=None, stroke=INK, weight=0.9))
    c.append(ellipse(cx, cy, 98.0))
    c.append(ellipse(cx, cy, 68.0))
    c.append(ellipse(cx, cy, 34.0))

    # 16 full radiating rhumb lines to the canvas corners
    c.append(style(stroke=INK, weight=0.75))
    for i in range(16):
        a = math.radians(i * 22.5)
        c.append(poly([(cx + 34.0 * math.cos(a), cy + 34.0 * math.sin(a)), (cx + 126.0 * math.cos(a), cy + 126.0 * math.sin(a))], False))

    # 36 degree ticks around outer astrolabe ring
    c.append(style(stroke=INK, weight=1.0))
    for deg in range(0, 360, 10):
        a = math.radians(deg)
        r0 = 98.0 if deg % 30 == 0 else 102.0
        c.append(poly([(cx + r0 * math.cos(a), cy + r0 * math.sin(a)), (cx + 108.0 * math.cos(a), cy + 108.0 * math.sin(a))], False))

    # Open wireframe 16-point compass rose
    for i in range(16):
        deg = i * 22.5
        a = math.radians(deg - 90.0)
        al = math.radians(deg - 90.0 - (11.0 if i % 2 == 0 else 7.0))
        ar = math.radians(deg - 90.0 + (11.0 if i % 2 == 0 else 7.0))
        r_tip = 94.0 if i % 4 == 0 else 76.0 if i % 2 == 0 else 58.0
        r_w = 22.0 if i % 2 == 0 else 16.0
        c.append(style(fill=None, stroke=INK, weight=1.15 if i % 4 == 0 else 0.85))
        c.append(poly([
            (cx, cy),
            (cx + r_w * math.cos(al), cy + r_w * math.sin(al)),
            (cx + r_tip * math.cos(a), cy + r_tip * math.sin(a)),
            (cx + r_w * math.cos(ar), cy + r_w * math.sin(ar)),
        ], True))
        c.append(poly([(cx, cy), (cx + r_tip * math.cos(a), cy + r_tip * math.sin(a))], False))

    c.extend(fleur_de_lis(cx, cy - 94.0, scale=0.85, fill=INK, accent=INK, stroke=INK))
    build("watermark", w, h, c, scale=2)


# =============================================================================
# 6. ORNATE BAROQUE CORNER CLASP, HUD BRACKET & DISPATCH FINIAL MASKS
# =============================================================================
def build_hardware() -> None:
    # --- A. Corner Ledger (100x100 @ 2x = 200x200) — Baroque brass & copperplate folio clasp ---
    # Exported as white relief mask for PhotoCraft brass cladding + rich fallback directly to corner.png
    w, h = 100, 100
    for mode in ("mask", "ink"):
        fg = WHITE if mode == "mask" else GOLD_L
        st = WHITE if mode == "mask" else INK
        c: list[dict] = []
        # Heavy molded corner L-flange with stepped outer lip
        flange = [
            (4, 4), (92, 4), (82, 12), (24, 12), (12, 24), (12, 82), (4, 92),
        ]
        c.append(style(fill=fg, stroke=st, weight=1.4))
        c.append(poly(flange, True))
        # Inner triangular pierced corner plate with concave baroque curve
        c.append(style(fill=fg, stroke=st, weight=1.2))
        c.append(path("M 10 10 L 44 10 C 30 16 16 30 10 44 Z", True))
        # Ornate mirrored acanthus scroll curlicues hugging both arms
        arm_scroll = sample_cubic((40, 11), (56, 12), (66, 20), (54, 26), 18)
        arm_scroll += sample_cubic((54, 26), (44, 30), (36, 22), (42, 17), 12)[1:]
        d_h = tapered_stroke(arm_scroll, lambda t: 3.4 * math.sin(t * math.pi) + 0.9)
        c.append(style(fill=fg, stroke=st, weight=0.8))
        c.append(path(d_h, True))
        # Diagonal transposed copy for vertical arm
        arm_v = [(y, x) for x, y in arm_scroll]
        c.append(path(tapered_stroke(arm_v, lambda t: 3.4 * math.sin(t * math.pi) + 0.9), True))
        # Central diagonal trefoil flourish radiating inward from the corner
        diag = sample_cubic((18, 18), (28, 22), (34, 34), (42, 42), 14)
        c.append(style(fill=fg, stroke=st, weight=0.9))
        c.append(path(tapered_stroke(diag, lambda t: 4.0 * math.sin(t * math.pi) + 0.8), True))
        c.append(diamond(45, 45, 4.5, 4.5))
        # 3 embossed rosette rivets (corner + arm ends)
        for rx, ry, r in [(13.5, 13.5, 4.4), (72.0, 8.2, 3.0), (8.2, 72.0, 3.0)]:
            c.append(style(fill=fg, stroke=st, weight=1.1))
            c.append(ellipse(rx, ry, r))
        # Delicate pearl beading along outer arms
        for p in (28, 36, 44, 52, 60):
            c.append(style(fill=fg, stroke=None))
            c.append(ellipse(p, 7.6, 1.5))
            c.append(ellipse(7.6, p, 1.5))
        if mode == "mask":
            build("corner_ledger_mask", w, h, c, scale=2, out_path=TMP_MASKS / "corner_ledger_mask.png")
        else:
            build("corner", w, h, c, scale=2, out_path=OUT / "corner.png")

    # --- B. Corner Slip (64x64 @ 2x = 128x128) — Riveted brass HUD instrument corner mount ---
    c = []
    c.append(style(fill=WHITE, stroke=WHITE, weight=1.2))
    c.append(poly([(4, 4), (56, 4), (50, 13), (20, 13), (13, 20), (13, 50), (4, 56)], True))
    c.append(path("M 10 10 L 32 10 C 22 14 14 22 10 32 Z", True))
    for rx, ry, r in [(12.5, 12.5, 3.6), (42.0, 8.5, 2.8), (8.5, 42.0, 2.8)]:
        c.append(ellipse(rx, ry, r))
    build("corner_slip_mask", 64, 64, c, scale=2, out_path=TMP_MASKS / "corner_slip_mask.png")

    # --- C. Dispatch Finial (44x84 @ 2x = 88x168) — Curled brass & heraldic scroll end-cap ---
    c = []
    c.append(style(fill=WHITE, stroke=WHITE, weight=1.2))
    # Symmetrical vertical double-volute bracket hugging the left edge of a Dispatch banner
    top_curl = sample_cubic((18, 42), (18, 22), (26, 8), (36, 10), 18)
    top_curl += sample_cubic((36, 10), (40, 12), (38, 20), (31, 18), 10)[1:]
    c.append(path(tapered_stroke(top_curl, lambda t: 4.2 * math.sin(t * math.pi) + 1.4), True))
    bot_curl = [(x, 84.0 - y) for x, y in top_curl]
    c.append(path(tapered_stroke(bot_curl, lambda t: 4.2 * math.sin(t * math.pi) + 1.4), True))
    # Central spearhead & brass mounting boss
    c.append(poly([(6, 42), (18, 34), (24, 42), (18, 50)], True))
    c.append(ellipse(18, 42, 5.2))
    build("dispatch_finial_mask", 44, 84, c, scale=2, out_path=TMP_MASKS / "dispatch_finial_mask.png")


# =============================================================================
# 7. ILLUMINATED 17TH-CENTURY BOOKPLATE PORTRAIT CARTOUCHE (160x160 @ 2x = 320x320)
# =============================================================================
def build_portrait_frame() -> None:
    w, h = 160, 160
    cx, cy = 80.0, 80.0
    c: list[dict] = []

    # Outer double-ruled copperplate bookplate border with mitered corner squares
    c.append(style(fill=None, stroke=INK, weight=2.2))
    c.append(rect(6, 10, 148, 144, r=3.0))
    c.append(style(fill=None, stroke=GOLD, weight=3.6))
    c.append(rect(10.5, 14.5, 139, 135, r=2.0))
    c.append(style(fill=None, stroke=INK, weight=1.3))
    c.append(rect(13.5, 17.5, 133, 129, r=1.5))

    # Braided rope-twist bead dashes along the gold molding perimeter
    c.append(style(stroke=WOOD_D, weight=1.15))
    for x in range(18, 144, 6):
        c.append(poly([(x - 1.5, 12.6), (x + 1.8, 16.4)], False))
        c.append(poly([(x - 1.5, 147.6), (x + 1.8, 151.4)], False))
    for y in range(22, 144, 6):
        c.append(poly([(8.6, y - 1.5), (12.4, y + 1.8)], False))
        c.append(poly([(147.6, y - 1.5), (151.4, y + 1.8)], False))

    # Ornate corner brass rosettes & inner diagonal bevel ticks
    for rx, ry in [(10.5, 14.5), (149.5, 14.5), (10.5, 149.5), (149.5, 149.5)]:
        c.append(style(fill=GOLD_L, stroke=INK, weight=1.2))
        c.append(ellipse(rx, ry, 6.2))
        c.append(style(fill=RED, stroke=INK, weight=0.9))
        c.append(diamond(rx, ry, 2.8, 2.8))
        # Inner baroque corner spandrel scroll
        sx = 1 if rx < cx else -1
        sy = 1 if ry < cy else -1
        c.append(style(fill=GOLD_P, stroke=INK, weight=1.0))
        c.append(poly([
            (rx + sx * 3.5, ry + sy * 3.5),
            (rx + sx * 19.0, ry + sy * 3.5),
            (rx + sx * 12.5, ry + sy * 12.5),
            (rx + sx * 3.5, ry + sy * 19.0),
        ], True))

    # Crowning maritime scallop-shell & gilded diamond finial at top center
    c.append(style(fill=GOLD_L, stroke=INK, weight=1.2))
    c.append(path("M 64 13 C 66 3 74 2 80 2 C 86 2 94 3 96 13 Z", True))
    c.append(style(stroke=WOOD_D, weight=0.9))
    for dx in (-8, -4, 0, 4, 8):
        c.append(poly([(80 + dx * 0.4, 12.5), (80 + dx, 4.0)], False))
    c.append(style(fill=RED, stroke=INK, weight=1.0))
    c.append(diamond(80, 12.5, 5.2, 4.2))
    c.append(style(fill=GOLD_P))
    c.append(ellipse(80, 12.5, 1.5))

    # Bottom engraved filigree clasp
    c.append(style(fill=GOLD_L, stroke=INK, weight=1.1))
    c.append(poly([(66, 149.5), (80, 155.5), (94, 149.5), (80, 145.5)], True))
    c.append(style(fill=RED, stroke=INK, weight=0.85))
    c.append(diamond(80, 150.2, 3.2, 3.2))

    build("portrait_frame", w, h, c, scale=2)


# =============================================================================
# 8. DEEP-RELIEF WAX SEAL DIE MASK (200x200 @ 2x = 400x400)
# =============================================================================
def build_seal_die() -> None:
    w, h = 200, 200
    cx, cy = 100.0, 100.0
    c: list[dict] = []

    # Outer double molded rim + 44 pearl beads + 4 cardinal compass diamonds
    c.append(style(fill=None, stroke=WHITE, weight=4.8))
    c.append(ellipse(cx, cy, 80.0))
    c.append(style(fill=None, stroke=WHITE, weight=2.2))
    c.append(ellipse(cx, cy, 66.0))
    c.append(style(fill=None, stroke=WHITE, weight=1.8))
    c.append(ellipse(cx, cy, 50.0))

    c.append(style(fill=WHITE))
    for i in range(44):
        a = math.radians(i * (360.0 / 44.0))
        if i % 11 == 0:
            c.append(diamond(cx + 73.0 * math.cos(a), cy + 73.0 * math.sin(a), 4.2, 4.2))
        else:
            c.append(ellipse(cx + 73.0 * math.cos(a), cy + 73.0 * math.sin(a), 2.1))

    # 32 radial engraved sunburst notches between R=52 and R=64
    c.append(style(stroke=WHITE, weight=1.8))
    for i in range(32):
        a = math.radians(i * 11.25)
        r0 = 51.5 if i % 2 == 0 else 55.5
        c.append(poly([(cx + r0 * math.cos(a), cy + r0 * math.sin(a)), (cx + 64.0 * math.cos(a), cy + 64.0 * math.sin(a))], False))

    # Centered turned-post hourglass pressed deeply into the center
    c.append(style(fill=WHITE))
    c.append(rect(cx - 24, cy - 34, 48, 6.2, r=2.0))
    c.append(rect(cx - 24, cy + 27.8, 48, 6.2, r=2.0))
    for px in (cx - 19.5, cx + 19.5):
        c.append(rect(px - 2.4, cy - 28, 4.8, 56, r=1.2))
        c.append(ellipse(px, cy, 4.0, 3.2))
    # Hourglass bulb outlines + sand heaps
    c.append(style(fill=None, stroke=WHITE, weight=3.2))
    c.append(path(
        f"M {fmt(cx - 14)} {fmt(cy - 27)} C {fmt(cx - 14)} {fmt(cy - 10)} {fmt(cx - 3)} {fmt(cy - 3)} {fmt(cx - 1.5)} {fmt(cy)} "
        f"C {fmt(cx - 3)} {fmt(cy + 3)} {fmt(cx - 14)} {fmt(cy + 10)} {fmt(cx - 14)} {fmt(cy + 27)}",
        False,
    ))
    c.append(path(
        f"M {fmt(cx + 14)} {fmt(cy - 27)} C {fmt(cx + 14)} {fmt(cy - 10)} {fmt(cx + 3)} {fmt(cy - 3)} {fmt(cx + 1.5)} {fmt(cy)} "
        f"C {fmt(cx + 3)} {fmt(cy + 3)} {fmt(cx + 14)} {fmt(cy + 10)} {fmt(cx + 14)} {fmt(cy + 27)}",
        False,
    ))
    c.append(style(fill=WHITE))
    c.append(poly([(cx - 9, cy - 16), (cx + 9, cy - 16), (cx, cy - 2)], True))
    c.append(poly([(cx - 12, cy + 26), (cx, cy + 12), (cx + 12, cy + 26)], True))
    c.append(ellipse(cx, cy + 5, 1.8))
    c.append(ellipse(cx, cy + 9, 1.8))

    build("seal_die", w, h, c, scale=2, out_path=TMP_MASKS / "seal_die.png")


# =============================================================================
# 9. 22 HAND-TINTED MULTI-TONE COPPERPLATE WOODCUT MARITIME ICONS (48x48 @ 2x)
# =============================================================================
def icon(name: str, cmds: list[dict]) -> None:
    build(f"icon_{name}", 48, 48, cmds, scale=2, out_path=ICON_OUT / f"{name}.png")


def build_icons() -> None:
    # 1. star — Gilded 8-point mariner's star (work for you / orders)
    c: list[dict] = []
    for deg in (45, 135, 225, 315):
        c.extend(shaded_star_point(24, 24, deg, 16.0, 5.5, 18.0, SEPIA, GOLD_P, INK, 0.9))
    for deg in (0, 90, 180, 270):
        c.extend(shaded_star_point(24, 24, deg, 21.0, 6.2, 18.0, RED, GOLD_L, INK, 1.0))
    c.append(style(fill=GOLD_P, stroke=INK, weight=1.0))
    c.append(ellipse(24, 24, 4.2))
    icon("star", c)

    # 2. up — Gilded brass rising chevron pennant (morale rising)
    icon("up", [
        style(fill="#3A6442", stroke=INK, weight=1.4),
        poly([(24, 7), (40, 24), (32, 24), (32, 40), (16, 40), (16, 24), (8, 24)], True),
        style(fill="#6D9B73", stroke=None),
        poly([(24, 10), (12, 23), (18, 23), (18, 38), (24, 38)], True),
        style(stroke=GOLD_P, weight=1.2),
        poly([(24, 13), (24, 35)], False),
    ])

    # 3. down — Crimson falling chevron pennant (morale falling)
    icon("down", [
        style(fill=RED, stroke=INK, weight=1.4),
        poly([(24, 41), (40, 24), (32, 24), (32, 8), (16, 8), (16, 24), (8, 24)], True),
        style(fill="#C84D38", stroke=None),
        poly([(24, 38), (12, 25), (18, 25), (18, 10), (24, 10)], True),
        style(stroke=GOLD_P, weight=1.2),
        poly([(24, 13), (24, 35)], False),
    ])

    # 4. hull — Planked 17th-century oak ship hull with gunports, wale & gilded trim
    icon("hull", [
        style(fill=WOOD, stroke=INK, weight=1.5),
        path("M 5 18 L 15 21 L 34 21 L 43 15 L 38 35 C 31 39 16 39 9 35 Z", True),
        style(fill=WOOD_D, stroke=None),
        path("M 9 30 L 39 30 L 37.5 34.5 C 31 38.2 16 38.2 10 34.5 Z", True),
        style(stroke=GOLD_L, weight=1.7),
        poly([(7, 22.5), (41, 20.5)], False),
        style(stroke=INK_M, weight=0.9),
        poly([(8, 27.5), (39.5, 27.0)], False),
        # 4 square gunports
        style(fill=INK, stroke=GOLD_P, weight=0.7),
        rect(13, 24, 4.0, 3.6), rect(20, 24, 4.0, 3.6), rect(27, 24, 4.0, 3.6), rect(34, 23.2, 4.0, 3.6),
        # Stern lantern dot
        style(fill=GOLD_P, stroke=INK, weight=0.9),
        ellipse(42.5, 13.5, 2.2),
    ])

    # 5. sails — Billowing square-rigged mast with reef points & crimson pennant
    icon("sails", [
        style(fill=WOOD_D, stroke=INK, weight=1.3),
        rect(22.5, 5, 3.0, 38, r=1.0),
        # Crimson masthead pennant
        style(fill=RED, stroke=INK, weight=1.0),
        poly([(25, 6), (40, 8.5), (34, 11.5), (25, 12)], True),
        # Lower & upper square sails with warm ivory shading
        style(fill=PAPER_L, stroke=INK, weight=1.4),
        path("M 10 21 C 19 19 29 19 38 21 C 35 28 35 33 39 37 C 29 35 19 35 9 37 C 13 33 13 28 10 21 Z", True),
        path("M 14 12 C 21 10.5 27 10.5 34 12 C 32 16 32 18 35 20 C 27 18.8 21 18.8 13 20 C 16 18 16 16 14 12 Z", True),
        style(fill=PAPER_S, stroke=None),
        path("M 26 21 C 31 21 35 21.5 37 22 C 34.5 28 34.5 32.5 37.5 36 C 32 35 28 34.8 26 35 Z", True),
        # Yardarms & reef lines
        style(stroke=WOOD_D, weight=2.2),
        poly([(8, 20.5), (40, 20.5)], False),
        poly([(12, 11.8), (36, 11.8)], False),
        style(stroke=SEPIA, weight=0.9),
        poly([(14, 27), (34, 27)], False),
        poly([(14, 31.5), (34, 31.5)], False),
    ])

    # 6. guns — Cast-bronze naval cannon on stepped wooden truck carriage
    icon("guns", [
        # Barrel
        style(fill=GOLD, stroke=INK, weight=1.4),
        poly([(7, 17), (36, 13.5), (41, 12.2), (41, 22.8), (36, 21.5), (7, 23.5)], True),
        # Upper bronze specular band + reinforcing rings
        style(fill=GOLD_P, stroke=None),
        poly([(9, 17.8), (35, 14.8), (35, 17.2), (9, 19.6)], True),
        style(stroke=INK, weight=1.2),
        poly([(16, 16.0), (16, 23.0)], False),
        poly([(27, 14.6), (27, 22.2)], False),
        poly([(36, 13.5), (36, 21.5)], False),
        # Cascabel knob at breech
        style(fill=GOLD_L, stroke=INK, weight=1.2),
        ellipse(6.0, 20.2, 3.0),
        # Stepped oak carriage
        style(fill=WOOD, stroke=INK, weight=1.3),
        poly([(10, 23.5), (33, 22.2), (33, 33), (12, 33), (12, 28), (10, 28)], True),
        # Iron-tyred carriage trucks (wheels)
        style(fill=WOOD_D, stroke=INK, weight=1.4),
        ellipse(17, 34.5, 5.2),
        ellipse(30, 34.5, 5.2),
        style(fill=GOLD_L, stroke=INK, weight=0.9),
        ellipse(17, 34.5, 1.8),
        ellipse(30, 34.5, 1.8),
    ])

    # 7. hands — Mariner in period tricorn hat & sea coat
    icon("hands", [
        # Sea coat shoulders
        style(fill=SEA, stroke=INK, weight=1.4),
        path("M 9 42 C 10 31 16 28 24 28 C 32 28 38 31 39 42 Z", True),
        style(fill=PAPER_L, stroke=INK, weight=1.0),
        poly([(20, 28.5), (24, 35.5), (28, 28.5)], True),
        # Head
        style(fill="#E8C9A2", stroke=INK, weight=1.3),
        ellipse(24, 21.5, 6.2, 7.0),
        # Tricorn hat with gold braid trim
        style(fill=INK_M, stroke=INK, weight=1.4),
        path("M 9 16 C 14 14 19 8 24 8 C 29 8 34 14 39 16 C 32 18.5 16 18.5 9 16 Z", True),
        style(stroke=GOLD_L, weight=1.2),
        path("M 12 15.5 C 18 11 30 11 36 15.5", False),
    ])

    # 8. shot_round — Shaded cast-iron roundshot with crosshatch & highlight glint
    icon("shot_round", [
        style(fill=INK_M, stroke=INK, weight=1.6),
        ellipse(24, 24, 15.5),
        style(fill="#52463E", stroke=None),
        ellipse(20.5, 19.5, 10.0),
        style(fill=STEEL_L, stroke=None),
        ellipse(17.5, 16.5, 4.2, 2.8, rot=-35),
        style(stroke=INK, weight=1.1),
        path("M 26 35 C 31 33 35 28 36 23", False),
        path("M 22 36 C 28 35 34 31 37 25", False),
    ])

    # 9. shot_chain — Twin iron hemispheres joined by forged chain links
    icon("shot_chain", [
        # Connecting forged chain links
        style(fill=None, stroke=INK, weight=3.6),
        poly([(16, 32), (32, 16)], False),
        style(fill=None, stroke=GOLD_L, weight=1.8),
        ellipse(21.5, 26.5, 4.8, 2.4, rot=-45),
        ellipse(26.5, 21.5, 4.8, 2.4, rot=-45),
        # Two iron shot balls with specular gleam
        style(fill=INK_M, stroke=INK, weight=1.5),
        ellipse(13.5, 34.5, 8.2),
        ellipse(34.5, 13.5, 8.2),
        style(fill=STEEL_L, stroke=None),
        ellipse(11.0, 32.0, 2.4, 1.6, rot=-35),
        ellipse(32.0, 11.0, 2.4, 1.6, rot=-35),
    ])

    # 10. shot_grape — Quilted canvas & rope-lashed cluster of lead grapeshot
    grape_cmds: list[dict] = [
        # Iron wooden baseplate & central spindle
        style(fill=WOOD, stroke=INK, weight=1.3),
        rect(11, 36, 26, 4.5, r=1.5),
        style(fill=GOLD, stroke=INK, weight=1.2),
        rect(22.5, 9, 3.0, 27),
    ]
    for gx, gy in [(17, 31), (24, 31), (31, 31), (17, 23), (24, 23), (31, 23), (20.5, 15.5), (27.5, 15.5)]:
        grape_cmds.append(style(fill=INK_M, stroke=INK, weight=1.2))
        grape_cmds.append(ellipse(gx, gy, 4.8))
        grape_cmds.append(style(fill=STEEL_L, stroke=None))
        grape_cmds.append(ellipse(gx - 1.5, gy - 1.5, 1.4))
    # Criss-cross lashing cords
    grape_cmds.append(style(stroke=GOLD_P, weight=1.3))
    grape_cmds.append(poly([(13, 27), (35, 27)], False))
    grape_cmds.append(poly([(15, 19), (33, 19)], False))
    icon("shot_grape", grape_cmds)

    # 11. battle — Crossed naval cutlasses with gilded basket guards
    icon("battle", [
        style(fill=STEEL_L, stroke=INK, weight=1.3),
        poly([(10, 8), (15, 10), (35, 32), (31, 35), (11, 13)], True),
        poly([(38, 8), (33, 10), (13, 32), (17, 35), (37, 13)], True),
        style(fill=GOLD_L, stroke=INK, weight=1.2),
        poly([(28, 36), (37, 28), (39, 30), (30, 38)], True),
        poly([(20, 36), (11, 28), (9, 30), (18, 38)], True),
        style(fill=WOOD_D, stroke=INK, weight=1.3),
        poly([(33, 35), (40, 41), (38, 43), (31, 37)], True),
        poly([(15, 35), (8, 41), (10, 43), (17, 37)], True),
        style(fill=RED, stroke=INK, weight=0.9),
        ellipse(24, 21.5, 2.5),
    ])

    # 12. port — Fouled Admiralty anchor with wooden stock & hemp hawser
    icon("port", [
        # Timber stock across top
        style(fill=WOOD, stroke=INK, weight=1.3),
        rect(11, 13.5, 26, 4.5, r=1.2),
        style(fill=GOLD, stroke=INK, weight=1.2),
        rect(22.2, 11, 3.6, 26.5, r=1.0),
        style(fill=None, stroke=INK, weight=3.6),
        path("M 10 28 C 11 38 17 41 24 41 C 31 41 37 38 38 28", False),
        style(fill=None, stroke=GOLD_L, weight=1.6),
        path("M 10 28 C 11 38 17 41 24 41 C 31 41 37 38 38 28", False),
        # Fluke barbs
        style(fill=GOLD, stroke=INK, weight=1.2),
        poly([(7, 30), (11, 24), (15, 29)], True),
        poly([(41, 30), (37, 24), (33, 29)], True),
        # Ring
        style(fill=None, stroke=INK, weight=2.4),
        ellipse(24, 8.5, 4.0),
        # Coiled hemp rope
        style(fill=None, stroke=RED, weight=1.5),
        path("M 26 11 C 31 19 18 22 25 32", False),
    ])

    # 13. crew — Crossed bosun's pipe & tricorn / crew emblem
    icon("crew", [
        style(fill=SEA, stroke=INK, weight=1.3),
        path("M 6 40 C 7 31 12 28 18 28 C 24 28 28 31 29 40 Z", True),
        style(fill=WOOD, stroke=INK, weight=1.3),
        path("M 21 40 C 22 32 26 29 32 29 C 38 29 41 32 42 40 Z", True),
        style(fill="#E8C9A2", stroke=INK, weight=1.2),
        ellipse(17.5, 21.5, 5.0),
        ellipse(31.5, 22.5, 4.5),
        style(fill=INK_M, stroke=INK, weight=1.2),
        path("M 9 17 C 14 11 21 11 26 17 Z", True),
        style(fill=RED, stroke=INK, weight=1.1),
        path("M 25 18 C 29 14 35 14 38 18 Z", True),
    ])

    # 14. nation — Gilded heraldic royal crown with crimson velvet cap & pearls
    icon("nation", [
        style(fill=RED, stroke=INK, weight=1.2),
        path("M 11 28 C 12 16 20 14 24 14 C 28 14 36 16 37 28 Z", True),
        style(fill=GOLD_L, stroke=INK, weight=1.4),
        poly([(8, 35), (6, 17), (15, 24), (24, 12), (33, 24), (42, 17), (40, 35)], True),
        style(fill=GOLD, stroke=INK, weight=1.1),
        rect(8, 32, 32, 5.5, r=1.5),
        # Pearls & gems
        style(fill=PAPER_L, stroke=INK, weight=0.9),
        ellipse(6, 16, 2.5), ellipse(24, 10.5, 2.8), ellipse(42, 16, 2.5),
        style(fill=RED, stroke=INK, weight=0.8),
        diamond(24, 34.8, 3.0, 2.2),
        style(fill=SEA_L, stroke=INK, weight=0.8),
        ellipse(14.5, 34.8, 1.8), ellipse(33.5, 34.8, 1.8),
    ])

    # 15. trade — Iron-banded oak treasure chest overflowing with gold doubloons
    icon("trade", [
        style(fill=WOOD, stroke=INK, weight=1.4),
        rect(8, 22, 32, 18, r=2.0),
        style(fill=WOOD_D, stroke=INK, weight=1.3),
        path("M 8 22 C 9 12 15 10 24 10 C 33 10 39 12 40 22 Z", True),
        # Brass strapping bands
        style(fill=GOLD, stroke=INK, weight=1.1),
        rect(13, 11, 4.0, 29),
        rect(31, 11, 4.0, 29),
        rect(8, 20.5, 32, 3.5),
        # Central brass lockplate
        style(fill=GOLD_P, stroke=INK, weight=1.2),
        rect(20.5, 19.5, 7.0, 8.5, r=1.5),
        style(fill=INK),
        ellipse(24, 23.5, 1.4),
    ])

    # 16. skull — Anatomically shaded Jolly Roger skull & crossed femurs
    icon("skull", [
        style(fill=PAPER_L, stroke=INK, weight=1.4),
        poly([(8, 35), (38, 13), (40, 16), (10, 38)], True),
        poly([(40, 35), (10, 13), (8, 16), (38, 38)], True),
        # Skull cranium & jaw
        style(fill=PAPER_L, stroke=INK, weight=1.5),
        path("M 14 20 C 14 11 19 8 24 8 C 29 8 34 11 34 20 C 34 24 31 27 30 29 L 30 34 L 18 34 L 18 29 C 17 27 14 24 14 20 Z", True),
        style(fill=INK),
        ellipse(19.5, 20.5, 3.0, 3.2),
        ellipse(28.5, 20.5, 3.0, 3.2),
        poly([(24, 23.5), (22.2, 27.5), (25.8, 27.5)], True),
        style(stroke=INK, weight=1.0),
        poly([(21, 30.5), (21, 34)], False),
        poly([(24, 30.5), (24, 34)], False),
        poly([(27, 30.5), (27, 34)], False),
    ])

    # 17. note — Goose-quill feather & sealed log scroll
    icon("note", [
        style(fill=PAPER_L, stroke=INK, weight=1.3),
        rect(10, 11, 22, 28, r=2.0),
        style(stroke=SEPIA, weight=1.2),
        poly([(14, 18), (28, 18)], False),
        poly([(14, 24), (28, 24)], False),
        poly([(14, 30), (24, 30)], False),
        # Feather quill diagonally across right side
        style(fill=RED, stroke=INK, weight=1.2),
        path("M 26 35 C 29 22 35 12 42 7 C 41 16 36 27 28 36 Z", True),
        style(stroke=GOLD_P, weight=1.2),
        poly([(23, 39), (40, 10)], False),
    ])

    # 18. manicule — Ornate 17th-century printer's pointing hand with ruffled cuff
    icon("manicule", [
        # Ruffled lace cuff
        style(fill=RED, stroke=INK, weight=1.3),
        rect(5, 16, 7.5, 16, r=1.5),
        style(fill=GOLD_L, stroke=INK, weight=1.0),
        rect(11.5, 15, 3.2, 18, r=1.0),
        # Pointing hand & curled fingers
        style(fill=PAPER_L, stroke=INK, weight=1.4),
        path(
            "M 14.5 17.5 L 39.5 17.5 C 42.5 17.5 42.5 22.8 39.5 22.8 L 28.5 22.8 "
            "C 31.5 23.2 31.5 27.2 28.2 27.4 C 30.8 27.8 30.5 31.6 27.2 31.8 "
            "C 29.0 32.5 28.0 35.8 24.5 35.8 L 14.5 32.0 Z",
            True,
        ),
        # Thumb curl & shading crease
        style(fill=PAPER_S, stroke=INK, weight=1.1),
        path("M 17 17.5 C 20 13 26 13 28 17.5", False),
        style(stroke=SEPIA, weight=0.9),
        poly([(22, 23), (28, 23)], False),
        poly([(22, 27.5), (27.5, 27.5)], False),
    ])

    # 19-22. Section Header Cartouche Icons (sec_ashore, sec_ship, sec_charts, sec_arms)
    # sec_ashore — Harbour lighthouse / stone fort turret with sea wave
    icon("sec_ashore", [
        style(fill=PAPER_L, stroke=INK, weight=1.4),
        poly([(16, 37), (19, 15), (29, 15), (32, 37)], True),
        style(fill=RED, stroke=INK, weight=1.2),
        poly([(17, 15), (24, 7), (31, 15)], True),
        style(fill=GOLD_P, stroke=INK, weight=1.1),
        rect(20, 15, 8, 5.5),
        style(stroke=RED, weight=2.2),
        poly([(18, 25), (30, 25)], False),
        style(fill=SEA, stroke=INK, weight=1.2),
        path("M 7 39 Q 15 35 24 39 T 41 39 L 41 43 L 7 43 Z", True),
    ])

    # sec_ship — Brass ship's helm wheel with 8 turned spokes
    wheel: list[dict] = [style(stroke=WOOD, weight=2.8)]
    for i in range(8):
        a = math.radians(i * 45.0)
        wheel.append(poly([(24 + 5 * math.cos(a), 24 + 5 * math.sin(a)), (24 + 20 * math.cos(a), 24 + 20 * math.sin(a))], False))
    wheel.extend([
        style(fill=None, stroke=INK, weight=5.2),
        ellipse(24, 24, 13.5),
        style(fill=None, stroke=GOLD_L, weight=2.8),
        ellipse(24, 24, 13.5),
        style(fill=GOLD, stroke=INK, weight=1.4),
        ellipse(24, 24, 5.2),
        style(fill=RED),
        ellipse(24, 24, 2.0),
    ])
    icon("sec_ship", wheel)

    # sec_charts — Brass navigator's dividers / calipers over compass arc
    icon("sec_charts", [
        style(fill=None, stroke=SEA, weight=1.5),
        path("M 10 34 C 16 40 32 40 38 34", False),
        style(fill=GOLD_L, stroke=INK, weight=1.4),
        poly([(24, 11), (12, 39), (16, 39), (24, 18), (32, 39), (36, 39)], True),
        style(fill=GOLD, stroke=INK, weight=1.4),
        ellipse(24, 11.5, 4.8),
        style(fill=RED, stroke=INK, weight=0.9),
        ellipse(24, 11.5, 1.8),
    ])

    # sec_arms — Gilded Admiralty wax seal & crossed quill/sword (Chronicle / Options)
    icon("sec_arms", [
        style(fill=RED, stroke=INK, weight=1.4),
        ellipse(24, 22, 14.0),
        style(fill=GOLD_L, stroke=INK, weight=1.1),
        ellipse(24, 22, 9.5),
        style(fill=RED, stroke=INK, weight=1.0),
        diamond(24, 22, 4.5, 4.5),
        style(fill=RED, stroke=INK, weight=1.2),
        poly([(16, 33), (12, 43), (19, 39), (22, 43), (24, 34)], True),
        poly([(32, 33), (36, 43), (29, 39), (26, 43), (24, 34)], True),
    ])


def main() -> None:
    targets = set(sys.argv[1:]) or {
        "crest", "divider", "compass_rose", "compass_card",
        "watermark", "hardware", "portrait_frame", "seal_die", "icons",
    }
    if "crest" in targets:
        build_crest()
    if "divider" in targets:
        build_divider()
    if "compass_rose" in targets:
        build_compass_rose()
    if "compass_card" in targets:
        build_compass_card()
    if "watermark" in targets:
        build_watermark()
    if "hardware" in targets:
        build_hardware()
    if "portrait_frame" in targets:
        build_portrait_frame()
    if "seal_die" in targets:
        build_seal_die()
    if "icons" in targets:
        build_icons()


if __name__ == "__main__":
    main()
