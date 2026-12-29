#!/usr/bin/env python3
"""Composite handcrafted UI raster assets using Storytold's PhotoCraft, EffectCraft, and AniCraft.

Consumes:
  - MaterialCraft + LightCraft base plates (laid_paper.png, brass-graded.png, wax-graded.png, ink-slate-graded.png)
  - CADCraft precision binnacle draft (binnacle_bezel.svg)
  - VectorCraft crisp hourglass seal die (seal_die.png)

Writes editable .pcraft / .ecproj / .anicraft sources to docs/design/ui/sources/
and final game-ready PNGs to game/art/ui/.
"""
from __future__ import annotations

import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
UI_OUT = ROOT / "game" / "art" / "ui"
SRC = ROOT / "docs" / "design" / "ui" / "sources"
MAT = SRC / "materials"
CAD = SRC / "cad"

PC = os.environ.get("PHOTOCRAFT_CLI") or (
    "/tmp/storytold-cli/photocraft/photocraft-cli-0.25.0-macos-aarch64/photocraft-cli"
    if Path("/tmp/storytold-cli/photocraft/photocraft-cli-0.25.0-macos-aarch64/photocraft-cli").exists()
    else shutil.which("photocraft-cli")
)
EC = os.environ.get("EFFECTCRAFT_CLI") or shutil.which("effectcraft-cli")
AC = os.environ.get("ANICRAFT_CLI") or shutil.which("anicraft-cli")
VC = os.environ.get("VECTORCRAFT_CLI") or shutil.which("vectorcraft-cli")
if not (PC and EC and AC):
    raise SystemExit("photocraft-cli, effectcraft-cli, and anicraft-cli must be available")


def pc_run(width: int, height: int, cmds: list[tuple[str, dict]], out_png: Path, out_pcraft: Path | None = None, bg: str = "transparent") -> None:
    args = [PC, "run", "--new", json.dumps({"width": width, "height": height, "background": bg, "name": out_png.stem})]
    for cid, params in cmds:
        args.extend(["--cmd", cid, "--params", json.dumps(params, separators=(",", ":"))])
    out_png.parent.mkdir(parents=True, exist_ok=True)
    if out_pcraft is not None:
        out_pcraft.parent.mkdir(parents=True, exist_ok=True)
        args.extend(["--cmd", "file.export.quickExport", "--params", json.dumps({"path": str(out_png)})])
        args.extend(["--out", str(out_pcraft)])
    else:
        args.extend(["--out", str(out_png)])
    res = subprocess.run(args, capture_output=True, text=True)
    if res.returncode != 0:
        print("PHOTOCRAFT FAILED:", out_png.name)
        print(res.stdout[-1500:])
        print(res.stderr[-1500:])
        raise SystemExit(1)
    print(f"  photocraft {out_png.name} ({out_png.stat().st_size} bytes)")


def make_organic_wax_masks(tmp: Path) -> tuple[Path, Path, Path]:
    """Generate clean alpha shape masks (poured wax puddle, pressed stamp well, silk ribbon tails)."""
    S = 360
    Y, X = np.mgrid[0:S, 0:S].astype(np.float64)
    cx = cy = 180.0
    dx, dy = X - cx, Y - cy
    r = np.hypot(dx, dy)
    th = np.arctan2(dy, dx)

    # Organic poured wax lip (authentic slight lobes, not robotic circle)
    rng = np.random.default_rng(77)
    wobble = np.zeros_like(th)
    for k, amp in [(2, 5.2), (3, 3.8), (4, 2.2), (5, 2.6), (7, 1.5), (9, 0.9), (13, 0.5)]:
        wobble += amp * np.sin(k * th + rng.uniform(0, 2 * math.pi))
    R_outer = 144.0 + wobble
    puddle_a = np.clip((R_outer - r) * 0.75 + 0.5, 0.0, 1.0)
    puddle_rgba = np.zeros((S, S, 4), dtype=np.uint8)
    puddle_rgba[..., :3] = (152, 34, 23)
    puddle_rgba[..., 3] = (puddle_a * 255 + 0.5).astype(np.uint8)
    puddle_p = tmp / "wax_puddle.png"
    Image.fromarray(puddle_rgba, "RGBA").save(puddle_p)

    # Recessed central circular die well (pressed flat by brass signet)
    R_well = 118.0 + np.sin(3 * th + 0.7) * 1.1 + np.sin(5 * th - 1.2) * 0.6
    well_a = np.clip((R_well - r) * 0.85 + 0.5, 0.0, 1.0)
    well_rgba = np.zeros((S, S, 4), dtype=np.uint8)
    well_rgba[..., :3] = (130, 26, 17)
    well_rgba[..., 3] = (well_a * 255 + 0.5).astype(np.uint8)
    well_p = tmp / "wax_well.png"
    Image.fromarray(well_rgba, "RGBA").save(well_p)

    # Subtle crimson silk ribbon swallowtails emerging beneath bottom-left / bottom-right
    rib = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(rib)
    # Left tail
    d.polygon([(126, 268), (168, 286), (138, 352), (118, 330), (92, 344)], fill=(122, 24, 18, 255))
    # Right tail
    d.polygon([(196, 282), (238, 262), (274, 334), (246, 324), (230, 348)], fill=(104, 20, 15, 255))
    rib = rib.filter(ImageFilter.GaussianBlur(0.4))
    rib_p = tmp / "wax_ribbon.png"
    rib.save(rib_p)
    return puddle_p, well_p, rib_p


def build_wax_seal(tmp: Path) -> None:
    """Multi-layer Venetian sealing wax composited in PhotoCraft with Bevel & Emboss."""
    puddle_p, well_p, rib_p = make_organic_wax_masks(tmp)
    wax_tex = MAT / "wax-graded.png"
    die_png = SRC / "seal_die.png"

    cmds = [
        # 1. Subtle silk ribbon tails with drop shadow
        ("file.placeEmbedded", {"path": str(rib_p), "center": [180, 180], "smartObject": False}),
        ("layer.layerStyle.dropShadow", {"color": "#1E1109", "opacity": 42, "angle": 125, "distance": 4, "size": 7}),
        ("layer.layerStyle.bevelEmboss", {
            "style": "inner", "technique": "smooth", "depth": 120, "size": 4, "soften": 2,
            "angle": 130, "altitude": 40, "highlightColor": "#E36F58", "highlightOpacity": 30,
            "shadowColor": "#280503", "shadowOpacity": 65,
        }),
        # 2. Poured wax rim puddle + clipped MaterialCraft sealing_wax texture + sculpted bevel
        ("file.placeEmbedded", {"path": str(puddle_p), "center": [180, 180], "smartObject": False}),
        ("layer.layerStyle.dropShadow", {"color": "#1C1008", "opacity": 52, "angle": 128, "distance": 6, "size": 12, "spread": 4}),
        ("layer.layerStyle.bevelEmboss", {
            "style": "inner", "technique": "smooth", "depth": 280, "size": 15, "soften": 3,
            "angle": 132, "altitude": 42, "highlightColor": "#FFAE94", "highlightOpacity": 62,
            "shadowColor": "#2A0402", "shadowOpacity": 82,
        }),
        ("file.placeEmbedded", {"path": str(wax_tex), "center": [180, 180], "scale": 80, "smartObject": False}),
        ("layer.createClippingMask", {}),
        ("layer.setProps", {"blend": "SoftLight", "opacity": 0.65}),
        # 3. Recessed circular stamp bed (signet depression)
        ("file.placeEmbedded", {"path": str(well_p), "center": [180, 180], "smartObject": False}),
        ("layer.layerStyle.innerShadow", {"color": "#260402", "opacity": 76, "angle": 132, "distance": 5, "size": 9, "choke": 6}),
        ("layer.layerStyle.gradientOverlay", {
            "style": "radial", "from": "#B83424", "to": "#6E150E", "opacity": 48, "blend": "SoftLight",
            "offset": [-0.14, -0.14], "scale": 115,
        }),
        # 4. VectorCraft centered hourglass + beaded rim embossed directly in wax!
        ("file.placeEmbedded", {"path": str(die_png), "center": [180, 180], "smartObject": False}),
        ("layer.layerStyle.colorOverlay", {"color": "#9B2318", "opacity": 100, "blend": "Normal"}),
        ("layer.layerStyle.bevelEmboss", {
            "style": "inner", "technique": "chiselSoft", "depth": 320, "size": 4, "soften": 1,
            "angle": 132, "altitude": 46, "highlightColor": "#FFC2A8", "highlightOpacity": 78,
            "shadowColor": "#280402", "shadowOpacity": 88,
        }),
        ("layer.layerStyle.dropShadow", {"color": "#260402", "opacity": 62, "angle": 132, "distance": 2, "size": 3}),
    ]
    pc_run(360, 360, cmds, UI_OUT / "seal.png", SRC / "seal.pcraft")


def make_binnacle_masks(tmp: Path) -> tuple[Path, Path, Path, Path]:
    """Generate pixel-exact masks matching CADCraft's binnacle_bezel.dxf ([-122..122] -> 480x480)."""
    S = 480
    cx = cy = 240.0
    scale = 240.0 / 122.0  # 1.967213 px/mm matching CADCraft --window=-122,-122,122,122
    Y, X = np.mgrid[0:S, 0:S].astype(np.float64)
    r = np.hypot(X - cx, Y - cy) / scale

    # Outer brass housing ring (R 92..112) + 4 cardinal lugs (to 116)
    ring_img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ring_arr = np.zeros((S, S, 4), dtype=np.uint8)
    outer_a = np.clip((112.0 - r) * scale + 0.5, 0.0, 1.0) * np.clip((r - 92.0) * scale + 0.5, 0.0, 1.0)
    ring_arr[..., :3] = (176, 138, 72)
    ring_arr[..., 3] = (outer_a * 255 + 0.5).astype(np.uint8)
    ring_img = Image.fromarray(ring_arr, "RGBA")
    d = ImageDraw.Draw(ring_img)
    for deg in (0, 90, 180, 270):
        rad = math.radians(deg - 90)
        nx, ny = math.cos(rad), math.sin(rad)
        tx, ty = -ny, nx
        pts = [
            (cx + (nx * 100.5 + tx * 6.5) * scale, cy + (ny * 100.5 + ty * 6.5) * scale),
            (cx + (nx * 116.0 + tx * 4.0) * scale, cy + (ny * 116.0 + ty * 4.0) * scale),
            (cx + (nx * 116.0 - tx * 4.0) * scale, cy + (ny * 116.0 - ty * 4.0) * scale),
            (cx + (nx * 100.5 - tx * 6.5) * scale, cy + (ny * 100.5 - ty * 6.5) * scale),
        ]
        d.polygon(pts, fill=(176, 138, 72, 255))
    outer_p = tmp / "binnacle_outer.png"
    ring_img.save(outer_p)

    # Inner recessed chapter ring (R 82..94, warm brushed ivory-brass)
    chap_arr = np.zeros((S, S, 4), dtype=np.uint8)
    chap_a = np.clip((94.0 - r) * scale + 0.5, 0.0, 1.0) * np.clip((r - 82.0) * scale + 0.5, 0.0, 1.0)
    chap_arr[..., :3] = (232, 214, 174)
    chap_arr[..., 3] = (chap_a * 255 + 0.5).astype(np.uint8)
    chap_p = tmp / "binnacle_chapter.png"
    Image.fromarray(chap_arr, "RGBA").save(chap_p)

    # Crisp ink engraving layer derived directly from CADCraft geometry (rendered clean transparent PNG)
    eng = Image.new("RGBA", (S * 2, S * 2), (0, 0, 0, 0))
    ed = ImageDraw.Draw(eng)
    sc2 = scale * 2.0
    c2 = S
    INK_RGBA = (35, 26, 18, 255)
    SEPIA_RGBA = (78, 58, 38, 230)
    RED_RGBA = (158, 46, 30, 255)

    for rad_mm, w, col in [(112.0, 4, INK_RGBA), (108.5, 2, SEPIA_RGBA), (96.5, 3, INK_RGBA), (92.0, 3, INK_RGBA), (88.5, 2, SEPIA_RGBA), (82.0, 4, INK_RGBA)]:
        rr = rad_mm * sc2
        ed.ellipse((c2 - rr, c2 - rr, c2 + rr, c2 + rr), outline=col, width=w)

    # 72 CAD-specified degree graduations
    for deg in range(0, 360, 5):
        rad = math.radians(deg - 90)
        if deg % 90 == 0:
            r0, r1, w, col = 83.0, 99.0, 4, INK_RGBA
        elif deg % 45 == 0:
            r0, r1, w, col = 84.8, 96.2, 3, INK_RGBA
        elif deg % 15 == 0:
            r0, r1, w, col = 87.5, 95.5, 2, INK_RGBA
        else:
            r0, r1, w, col = 90.0, 94.8, 2, SEPIA_RGBA
        ed.line(
            (c2 + r0 * sc2 * math.cos(rad), c2 + r0 * sc2 * math.sin(rad), c2 + r1 * sc2 * math.cos(rad), c2 + r1 * sc2 * math.sin(rad)),
            fill=col,
            width=w,
        )

    # 4 cardinal lugs outline + inner cardinal index triangles
    for deg in (0, 90, 180, 270):
        rad = math.radians(deg - 90)
        nx, ny = math.cos(rad), math.sin(rad)
        tx, ty = -ny, nx
        lug = [
            (c2 + (nx * 100.5 + tx * 6.5) * sc2, c2 + (ny * 100.5 + ty * 6.5) * sc2),
            (c2 + (nx * 116.0 + tx * 4.0) * sc2, c2 + (ny * 116.0 + ty * 4.0) * sc2),
            (c2 + (nx * 116.0 - tx * 4.0) * sc2, c2 + (ny * 116.0 - ty * 4.0) * sc2),
            (c2 + (nx * 100.5 - tx * 6.5) * sc2, c2 + (ny * 100.5 - ty * 6.5) * sc2),
        ]
        ed.polygon(lug, outline=INK_RGBA, width=4)
        tri = [
            (c2 + nx * 82.8 * sc2, c2 + ny * 82.8 * sc2),
            (c2 + (nx * 89.2 + tx * 2.8) * sc2, c2 + (ny * 89.2 + ty * 2.8) * sc2),
            (c2 + (nx * 89.2 - tx * 2.8) * sc2, c2 + (ny * 89.2 - ty * 2.8) * sc2),
        ]
        ed.polygon(tri, fill=RED_RGBA if deg == 0 else INK_RGBA, outline=INK_RGBA, width=2)

    # 4 slotted brass screws
    for idx, deg in enumerate((45, 135, 225, 315)):
        rad = math.radians(deg - 90)
        sx, sy = c2 + 104.2 * sc2 * math.cos(rad), c2 + 104.2 * sc2 * math.sin(rad)
        r_out, r_in = 3.6 * sc2, 2.5 * sc2
        ed.ellipse((sx - r_out, sy - r_out, sx + r_out, sy + r_out), fill=(118, 86, 40, 255), outline=INK_RGBA, width=3)
        ed.ellipse((sx - r_in, sy - r_in, sx + r_in, sy + r_in), fill=(198, 160, 88, 255), outline=INK_RGBA, width=2)
        ang = math.radians(deg + [18, -27, 42, -11][idx])
        dx, dy = math.cos(ang) * 2.2 * sc2, math.sin(ang) * 2.2 * sc2
        ed.line((sx - dx, sy - dy, sx + dx, sy + dy), fill=INK_RGBA, width=3)

    eng_p = tmp / "binnacle_engraving.png"
    eng.resize((S, S), Image.Resampling.LANCZOS).save(eng_p)

    # Domed watch-glass crescent highlight source (for EffectCraft optical pass)
    gl = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gl_arr = np.zeros((S, S, 4), dtype=np.float64)
    in_glass = np.clip((82.0 - r) * scale + 0.5, 0.0, 1.0)
    # Upper-left crescent glare
    nx = (X - cx) / (82.0 * scale)
    ny = (Y - cy) / (82.0 * scale)
    arc_top = np.exp(-(((nx + 0.32) ** 2 / 0.28 + (ny + 0.42) ** 2 / 0.14))) * in_glass
    arc_top *= np.clip((r - 52.0) / 26.0, 0.0, 1.0)
    # Soft warm lower-right brass bounce
    arc_bot = np.exp(-(((nx - 0.35) ** 2 / 0.32 + (ny - 0.45) ** 2 / 0.18))) * in_glass * np.clip((r - 58.0) / 22.0, 0.0, 1.0)
    gl_arr[..., 0] = 1.0
    gl_arr[..., 1] = 0.97
    gl_arr[..., 2] = 0.88
    gl_arr[..., 3] = np.clip(arc_top * 0.36 + arc_bot * 0.16, 0.0, 0.42)
    glass_src = tmp / "glass_crescent.png"
    Image.fromarray((gl_arr * 255 + 0.5).astype(np.uint8), "RGBA").save(glass_src)

    return outer_p, chap_p, eng_p, glass_src


def build_binnacle(tmp: Path) -> None:
    """Composite CADCraft binnacle geometry + MaterialCraft brass in PhotoCraft, and glass in EffectCraft."""
    outer_p, chap_p, eng_p, glass_src = make_binnacle_masks(tmp)
    brass_tex = MAT / "brass-graded.png"

    cmds = [
        # 1. Inner chapter ring (warm recessed pale brass/ivory)
        ("file.placeEmbedded", {"path": str(chap_p), "center": [240, 240], "smartObject": False}),
        ("layer.layerStyle.innerShadow", {"color": "#2A1B0C", "opacity": 62, "angle": 130, "distance": 4, "size": 8}),
        # 2. Outer turned brass bezel + clipped MaterialCraft brass + PhotoCraft bevel/emboss + drop shadow
        ("file.placeEmbedded", {"path": str(outer_p), "center": [240, 240], "smartObject": False}),
        ("layer.layerStyle.dropShadow", {"color": "#1C130A", "opacity": 44, "angle": 128, "distance": 5, "size": 10}),
        ("layer.layerStyle.bevelEmboss", {
            "style": "inner", "technique": "chiselSoft", "depth": 260, "size": 8, "soften": 2,
            "angle": 130, "altitude": 42, "highlightColor": "#FFF3C6", "highlightOpacity": 72,
            "shadowColor": "#2A1A09", "shadowOpacity": 80,
        }),
        ("file.placeEmbedded", {"path": str(brass_tex), "center": [240, 240], "scale": 100, "smartObject": False}),
        ("layer.createClippingMask", {}),
        ("layer.setProps", {"blend": "Overlay", "opacity": 0.85}),
        # 3. Crisp CADCraft degree graduations, lugs & slotted screws engraved in warm iron-gall ink
        ("file.placeEmbedded", {"path": str(eng_p), "center": [240, 240], "smartObject": False}),
        ("layer.setProps", {"blend": "Multiply", "opacity": 0.96}),
    ]
    pc_run(480, 480, cmds, UI_OUT / "binnacle_bezel.png", SRC / "binnacle_bezel.pcraft")

    # EffectCraft: optical glass sheen & soft Gaussian bloom pass -> binnacle_glass.png
    ecproj = SRC / "binnacle_glass.ecproj"
    ec_steps = [
        {"command": "file.newProject", "params": {}},
        {"command": "comp.new", "params": {"name": "BinnacleGlass", "width": 480, "height": 480, "frameRate": 30, "duration": 1.0}},
        {"command": "file.import", "params": {"paths": [str(glass_src)], "addToComp": True}},
        {"command": "effect.apply", "params": {"effect": "Gaussian Blur"}},
    ]
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as tf:
        json.dump(ec_steps, tf)
        ec_script = tf.name
    try:
        r1 = subprocess.run([EC, "--empty", "--save-as", str(ecproj), "run", "--commands", ec_script], capture_output=True, text=True)
        if r1.returncode != 0:
            print("EFFECTCRAFT SETUP WARN:", r1.stdout[-800:], r1.stderr[-800:])
            # Fallback clean comp without unknown effect name
            ec_steps2 = ec_steps[:3]
            Path(ec_script).write_text(json.dumps(ec_steps2))
            subprocess.run([EC, "--empty", "--save-as", str(ecproj), "run", "--commands", ec_script], check=True, capture_output=True, text=True)
        r2 = subprocess.run(
            [EC, "--project", str(ecproj), "render-frame", "--comp", "BinnacleGlass", "--frame", "0", "--transparent", "--out", str(UI_OUT / "binnacle_glass.png")],
            capture_output=True,
            text=True,
        )
        if r2.returncode != 0:
            print("EFFECTCRAFT RENDER FAIL:", r2.stdout[-800:], r2.stderr[-800:])
            raise SystemExit(1)
        print(f"  effectcraft binnacle_glass.png ({(UI_OUT / 'binnacle_glass.png').stat().st_size} bytes)")
    finally:
        os.unlink(ec_script)


def wave_pts(x0: float, x1: float, y: float, amp: float, seed: int, count: int = 36, p_lo: float = 0.72, p_hi: float = 1.0) -> list[list[float]]:
    rng = np.random.default_rng(seed)
    pts = []
    phase = rng.uniform(0, 6.28)
    for i in range(count):
        t = i / (count - 1)
        x = x0 + (x1 - x0) * t
        yy = y + math.sin(t * math.pi * 3.5 + phase) * amp + rng.normal(0, amp * 0.25)
        # Gentle entry/exit pressure taper so brush ends feel naturally lifted
        edge = min(1.0, t / 0.08, (1.0 - t) / 0.08)
        p = p_lo + (p_hi - p_lo) * (0.45 + 0.55 * math.sin(t * math.pi * 2.2 + phase) ** 2) * (0.5 + 0.5 * edge)
        pts.append([round(x, 2), round(yy, 2), round(float(np.clip(p, 0.2, 1.0)), 3)])
    return pts


def build_brush_washes() -> None:
    """Paint wide 1024px unstretched watercolor & gouache button strips in PhotoCraft."""
    W, H = 1024, 96

    # 1. Focus wash: real PhotoCraft Watercolor Wash + Watercolor Wet Edges (rich warm ochre-gold highlight, zero streak)
    focus_cmds = [
        ("paint.stroke", {
            "preset": "Watercolor Wash", "size": 78, "color": "#DBA74B", "opacity": 0.56, "flow": 0.84, "seed": 11,
            "points": wave_pts(22, W - 22, H * 0.50, 1.3, seed=11, count=46),
        }),
        ("paint.stroke", {
            "preset": "Watercolor Wet Edges", "size": 68, "color": "#CE9538", "opacity": 0.44, "flow": 0.78, "seed": 19,
            "points": wave_pts(26, W - 26, H * 0.50, 1.6, seed=19, count=42),
        }),
    ]
    pc_run(W, H, focus_cmds, UI_OUT / "brush_focus.png", SRC / "brush_focus.pcraft")

    # 2. Hover wash: warm sunlit ochre watercolor glaze (clearly visible on cream laid paper)
    hover_cmds = [
        ("paint.stroke", {
            "preset": "Watercolor Wash", "size": 74, "color": "#DFB45E", "opacity": 0.38, "flow": 0.75, "seed": 31,
            "points": wave_pts(24, W - 24, H * 0.50, 1.4, seed=31, count=42),
        }),
        ("paint.stroke", {
            "preset": "Watercolor Wet Edges", "size": 56, "color": "#D4A148", "opacity": 0.28, "flow": 0.68, "seed": 37,
            "points": wave_pts(32, W - 32, H * 0.52, 1.6, seed=37, count=36),
        }),
    ]
    pc_run(W, H, hover_cmds, UI_OUT / "brush_hover.png", SRC / "brush_hover.pcraft")

    # 3. Primary crimson admiralty banner (Make sail / Begin) — full-bodied Venetian crimson lacquer
    PW, PH = 1024, 112
    wax_tex = MAT / "wax-graded.png"
    for name, c_base, c_mid, c_deep, seed in [
        ("btn_primary_strip", "#932318", "#7E1B12", "#62130C", 51),
        ("btn_primary_focus_strip", "#A92B1D", "#8F2015", "#72160E", 61),
    ]:
        cmds = [
            # Full-bodied overlapping Oil Bristle + Dry Bristle strokes spanning y=24..88 cleanly
            ("paint.stroke", {
                "preset": "Oil Bristle", "size": 68, "color": c_base, "opacity": 0.98, "flow": 0.98, "seed": seed,
                "points": wave_pts(30, PW - 30, PH * 0.38, 0.9, seed=seed, count=48, p_lo=0.92, p_hi=1.0),
            }),
            ("paint.stroke", {
                "preset": "Oil Bristle", "size": 68, "color": c_mid, "opacity": 0.98, "flow": 0.98, "seed": seed + 2,
                "points": wave_pts(30, PW - 30, PH * 0.62, 0.9, seed=seed + 2, count=48, p_lo=0.92, p_hi=1.0),
            }),
            ("paint.stroke", {
                "preset": "Dry Bristle", "size": 58, "color": c_base, "opacity": 0.92, "flow": 0.95, "seed": seed + 5,
                "points": wave_pts(26, PW - 26, PH * 0.50, 1.2, seed=seed + 5, count=48, p_lo=0.90, p_hi=1.0),
            }),
            ("paint.stroke", {
                "preset": "Dry Bristle", "size": 32, "color": c_deep, "opacity": 0.50, "flow": 0.80, "seed": seed + 8,
                "points": wave_pts(34, PW - 34, PH * 0.72, 1.0, seed=seed + 8, count=42, p_lo=0.80, p_hi=0.98),
            }),
            ("layer.layerStyle.dropShadow", {"color": "#1E1109", "opacity": 42, "angle": 122, "distance": 3, "size": 7}),
            ("file.placeEmbedded", {"path": str(wax_tex), "center": [PW // 2, PH // 2], "scale": 210, "smartObject": False}),
            ("layer.createClippingMask", {}),
            ("layer.setProps", {"blend": "SoftLight", "opacity": 0.55}),
        ]
        pc_run(PW, PH, cmds, UI_OUT / f"{name}.png", SRC / f"{name}.pcraft")


def build_anicraft_ribbon() -> None:
    """Author a crisp calligraphic vermilion bookmark ribbon with AniCraft's textured brush."""
    doc = SRC / "ribbon_mark.anicraft"
    if doc.exists():
        doc.unlink()
    subprocess.run([AC, "new", "--out", str(doc), "--width", "32", "--height", "96", "--fps", "12"], check=True, capture_output=True)
    # Tapered organic hand-inked vermilion margin stroke
    pts = []
    for i in range(19):
        t = i / 18.0
        y = 10.0 + t * 76.0
        x = 16.0 + math.sin(t * math.pi * 1.15) * 1.35
        p = 0.78 + 0.22 * math.sin(t * math.pi)
        pts.append([round(x, 2), round(y, 2), round(p, 3)])
    script = [
        {
            "cmd": "draw.brush",
            "params": {
                "points": pts,
                "size": 8.5,
                "color": "#9E2E1E",
                "taper_start": 14,
                "taper_end": 18,
                "jitter": 10,
                "texture": 28,
                "smoothing": 65,
            },
        },
        {
            "cmd": "draw.brush",
            "params": {
                "points": [[15.0, 18.0, 0.6], [15.4, 48.0, 0.85], [14.8, 76.0, 0.5]],
                "size": 2.4,
                "color": "#5E160D",
                "taper_start": 25,
                "taper_end": 25,
                "jitter": 6,
                "texture": 20,
                "smoothing": 70,
            },
        },
    ]
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as sf:
        json.dump(script, sf)
        sp = sf.name
    try:
        res = subprocess.run([AC, "run", str(doc), sp, "--save", str(doc), "--in-place"], capture_output=True, text=True)
        if res.returncode != 0:
            print("ANICRAFT WARN:", res.stdout[-800:], res.stderr[-800:])
            raise SystemExit(1)
        out_ribbon = UI_OUT / "ribbon_mark.png"
        if out_ribbon.exists():
            out_ribbon.unlink()
        res2 = subprocess.run([AC, "render", str(doc), "--frame", "1", "--scale", "2", "--out", str(out_ribbon)], capture_output=True, text=True)
        if res2.returncode != 0:
            print("ANICRAFT RENDER FAIL:", res2.stdout[-800:], res2.stderr[-800:])
            raise SystemExit(1)
        # AniCraft renders on its opaque white stage; unmix white background cleanly into pure alpha
        # so the dry-brush bristle texture & paper grain holes float transparently on laid rag paper.
        raw = np.asarray(Image.open(UI_OUT / "ribbon_mark.png").convert("RGB"), dtype=np.float64) / 255.0
        # White background is (1,1,1); compute exact minimum alpha needed to unmix against white
        dist = 1.0 - np.min(raw, axis=2)
        alpha = np.clip((dist - 0.04) / 0.72, 0.0, 1.0)
        unmixed = np.where(alpha[..., None] > 1e-4, np.clip((raw - (1.0 - alpha[..., None])) / np.maximum(alpha[..., None], 1e-4), 0.0, 1.0), 0.0)
        rgba = np.dstack([unmixed, alpha])
        Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), "RGBA").save(UI_OUT / "ribbon_mark.png")
        print(f"  anicraft ribbon_mark.png ({(UI_OUT / 'ribbon_mark.png').stat().st_size} bytes, alpha-unmixed)")
    finally:
        os.unlink(sp)


def build_fallback_surfaces() -> None:
    """Clean seamless fallback panel.png (1024px), card.png (512px) and warm sepia vignette."""
    tile = np.asarray(Image.open(UI_OUT / "laid_paper.png").convert("RGB"), dtype=np.float64) / 255.0

    def smoothstep(a: float, b: float, x):
        t = np.clip((x - a) / (b - a), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)

    def rounded_rect_sdf(X, Y, cx, cy, hw, hh, r):
        dx = np.abs(X - cx) - (hw - r)
        dy = np.abs(Y - cy) - (hh - r)
        return np.hypot(np.maximum(dx, 0.0), np.maximum(dy, 0.0)) + np.minimum(np.maximum(dx, dy), 0.0) - r

    def make_sheet(out: Path, size: int, pad: float, rad: float, burn_w: float, seed: int) -> None:
        reps = size // tile.shape[0] + 1
        P = np.tile(tile, (reps, reps, 1))[:size, :size, :].copy()
        Y, X = np.mgrid[0:size, 0:size].astype(np.float64) + 0.5
        cx = cy = size * 0.5
        base = rounded_rect_sdf(X, Y, cx, cy, size * 0.5 - pad, size * 0.5 - pad, rad)
        # Subtle organic deckle edge
        rng = np.random.default_rng(seed)
        white = rng.normal(size=(size, size))
        fy, fx = np.fft.fftfreq(size)[:, None], np.fft.fftfreq(size)[None, :]
        rr = np.hypot(fx, fy)
        rr[0, 0] = 1.0
        wave = np.real(np.fft.ifft2(np.fft.fft2(white) / (rr ** 2.15)))
        wave = (wave - wave.mean()) / (wave.std() + 1e-9) * 1.4
        d = base + wave
        inside = np.clip(-d, 0.0, None)
        mask = np.clip(0.5 - d, 0.0, 1.0)
        burn = 1.0 - smoothstep(0.0, burn_w, inside)
        rgb = P * (1.0 - burn[..., None] * 0.075 * np.array([0.35, 0.65, 1.0]))
        rim = np.exp(-(((inside - 1.5) / 1.1) ** 2))
        rgb = np.clip(rgb + rim[..., None] * np.array([0.09, 0.08, 0.05]), 0.0, 1.0)
        # Subtle inked inner folio rule
        rule_a = np.exp(-(((inside - (pad * 0.55)) / 0.9) ** 2)) * 0.22
        rgb = rgb * (1.0 - rule_a[..., None]) + np.array([0.14, 0.10, 0.07]) * rule_a[..., None]

        m = Image.fromarray(((d < 0) * 255).astype(np.uint8))
        sh = np.roll(np.asarray(m.filter(ImageFilter.GaussianBlur(pad * 0.42)), dtype=np.float64) / 255.0, int(pad * 0.22), axis=0) * 0.40
        out_a = mask + sh * (1.0 - mask)
        sh_col = np.array([0.14, 0.09, 0.05])
        out_rgb = (rgb * mask[..., None] + sh_col * sh[..., None] * (1.0 - mask[..., None])) / np.maximum(out_a, 1e-6)[..., None]
        Image.fromarray((np.dstack([np.clip(out_rgb, 0.0, 1.0), out_a]) * 255 + 0.5).astype(np.uint8), "RGBA").save(out)
        print(f"  fallback {out.name} ({out.stat().st_size} bytes)")

    make_sheet(UI_OUT / "panel.png", 1024, 18.0, 10.0, 34.0, seed=101)
    make_sheet(UI_OUT / "card.png", 512, 10.0, 7.0, 20.0, seed=202)

    # Warm vignette
    S = 512
    Y, X = np.mgrid[0:S, 0:S].astype(np.float64) / (S - 1) * 2.0 - 1.0
    r = np.hypot(X * 0.86, Y * 0.96)
    a = np.clip((r - 0.58) / 0.78, 0.0, 1.0) ** 1.8 * 0.48
    vig = np.zeros((S, S, 4), dtype=np.float64)
    vig[..., :3] = np.array([0.09, 0.065, 0.045])
    vig[..., 3] = a
    Image.fromarray((vig * 255 + 0.5).astype(np.uint8), "RGBA").save(UI_OUT / "vignette.png")
    print(f"  vignette.png ({(UI_OUT / 'vignette.png').stat().st_size} bytes)")


def main() -> None:
    targets = set(sys.argv[1:] or ["seal", "binnacle", "brushes", "ribbon", "surfaces"])
    with tempfile.TemporaryDirectory() as td:
        tmp = Path(td)
        if "seal" in targets:
            build_wax_seal(tmp)
        if "binnacle" in targets:
            build_binnacle(tmp)
        if "brushes" in targets:
            build_brush_washes()
        if "ribbon" in targets:
            build_anicraft_ribbon()
        if "surfaces" in targets:
            build_fallback_surfaces()


if __name__ == "__main__":
    main()
