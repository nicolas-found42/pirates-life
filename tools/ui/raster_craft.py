#!/usr/bin/env python3
"""Composite hyper-detailed handcrafted UI raster assets using Storytold's
PhotoCraft, EffectCraft, and AniCraft.

Consumes:
  - MaterialCraft + LightCraft PBR textures (laid_paper, brass, wax, morocco_leather, ink_slate)
  - CADCraft precision 360° gimbaled binnacle draft (binnacle_bezel.dxf / -128..128 mm)
  - VectorCraft relief masks (seal_die, corner_ledger_mask, corner_slip_mask, dispatch_finial_mask)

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

PC = os.environ.get("PHOTOCRAFT_CLI") or (
    "/tmp/storytold-cli/photocraft/photocraft-cli-0.25.0-macos-aarch64/photocraft-cli"
    if Path("/tmp/storytold-cli/photocraft/photocraft-cli-0.25.0-macos-aarch64/photocraft-cli").exists()
    else shutil.which("photocraft-cli")
)
EC = os.environ.get("EFFECTCRAFT_CLI") or shutil.which("effectcraft-cli")
AC = os.environ.get("ANICRAFT_CLI") or shutil.which("anicraft-cli")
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


# =============================================================================
# 1. CHASED ANTIQUE BRASS HARDWARE (corner_ledger, corner_slip, dispatch_finial)
# =============================================================================
def build_hardware_brass(tmp: Path) -> None:
    """Clad VectorCraft corner clasps, HUD brackets and dispatch finials in brushed
    MaterialCraft antique brass with PhotoCraft chiseled Bevel & Emboss and engraved detail."""
    brass_tex = MAT / "brass-graded.png"

    # Helper to draw engraved ink/screw detail over a PhotoCraft brass shape
    def clad_mask(mask_path: Path, size: tuple[int, int], out_name: str, bevel_size: int, shadow_dist: int, engraving_fn=None) -> None:
        W, H = size
        cx, cy = W // 2, H // 2
        # Normalize DPI to 72 so PhotoCraft places the 2x VectorCraft PNG 1:1 pixel-exact
        norm_mask = tmp / f"{out_name}_mask72.png"
        Image.open(mask_path).convert("RGBA").resize((W, H), Image.Resampling.LANCZOS).save(norm_mask, dpi=(72, 72))
        cmds: list[tuple[str, dict]] = [
            ("file.placeEmbedded", {"path": str(norm_mask), "center": [cx, cy], "smartObject": False}),
            ("layer.layerStyle.colorOverlay", {"color": "#B58735", "opacity": 100, "blend": "Normal"}),
            ("layer.layerStyle.dropShadow", {"color": "#1E1208", "opacity": 52, "angle": 128, "distance": shadow_dist, "size": shadow_dist * 2 + 1}),
            ("layer.layerStyle.bevelEmboss", {
                "style": "inner", "technique": "chiselSoft", "depth": 320, "size": bevel_size, "soften": 1,
                "angle": 132, "altitude": 44, "highlightColor": "#FFF4C4", "highlightOpacity": 86,
                "shadowColor": "#281706", "shadowOpacity": 88,
            }),
            ("file.placeEmbedded", {"path": str(brass_tex), "center": [cx, cy], "scale": 75, "smartObject": False}),
            ("layer.createClippingMask", {}),
            ("layer.setProps", {"blend": "Overlay", "opacity": 0.90}),
        ]
        if engraving_fn is not None:
            eng_p = tmp / f"{out_name}_eng.png"
            engraving_fn(eng_p, W, H)
            cmds.append(("file.placeEmbedded", {"path": str(eng_p), "center": [cx, cy], "smartObject": False}))
            cmds.append(("layer.setProps", {"blend": "Multiply", "opacity": 0.92}))
        pc_run(W, H, cmds, UI_OUT / f"{out_name}.png", SRC / f"{out_name}.pcraft")

    def eng_ledger(path: Path, W: int, H: int) -> None:
        im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        ink = (38, 24, 12, 245)
        for rx, ry, r, ang in [(27, 27, 8.2, 0.72), (144, 16.4, 5.6, 0.2), (16.4, 144, 5.6, 1.32)]:
            d.ellipse((rx - r, ry - r, rx + r, ry + r), outline=ink, width=2)
            dx, dy = math.cos(ang) * (r - 1.5), math.sin(ang) * (r - 1.5)
            d.line((rx - dx, ry - dy, rx + dx, ry + dy), fill=ink, width=2)
        d.line((9, 9, 21, 21), fill=ink, width=2)
        im.save(path, dpi=(72, 72))

    def eng_slip(path: Path, W: int, H: int) -> None:
        im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        ink = (38, 24, 12, 245)
        for rx, ry, r, ang in [(25, 25, 6.5, 0.78), (84, 17, 5.0, -0.35), (17, 84, 5.0, 1.15)]:
            d.ellipse((rx - r, ry - r, rx + r, ry + r), outline=ink, width=2)
            dx, dy = math.cos(ang) * (r - 1.4), math.sin(ang) * (r - 1.4)
            d.line((rx - dx, ry - dy, rx + dx, ry + dy), fill=ink, width=2)
        im.save(path, dpi=(72, 72))

    def eng_finial(path: Path, W: int, H: int) -> None:
        im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        ink = (38, 24, 12, 240)
        d.ellipse((36 - 9, 84 - 9, 36 + 9, 84 + 9), outline=ink, width=2)
        d.ellipse((36 - 4, 84 - 4, 36 + 4, 84 + 4), fill=(150, 42, 26, 240), outline=ink, width=2)
        im.save(path, dpi=(72, 72))

    clad_mask(SRC / "corner_ledger_mask.png", (200, 200), "corner_ledger", bevel_size=5, shadow_dist=3, engraving_fn=eng_ledger)
    clad_mask(SRC / "corner_slip_mask.png", (128, 128), "corner_slip", bevel_size=4, shadow_dist=2, engraving_fn=eng_slip)
    clad_mask(SRC / "dispatch_finial_mask.png", (88, 168), "dispatch_finial", bevel_size=4, shadow_dist=2, engraving_fn=eng_finial)


# =============================================================================
# 2. VENETIAN WAX SEAL WITH GOLD-TRIMMED SILK RIBBON TAILS (420x420)
# =============================================================================
def make_organic_wax_masks(tmp: Path) -> tuple[Path, Path, Path, Path]:
    S = 420
    Y, X = np.mgrid[0:S, 0:S].astype(np.float64)
    cx = cy = 210.0
    dx, dy = X - cx, Y - cy
    r = np.hypot(dx, dy)
    th = np.arctan2(dy, dx)

    rng = np.random.default_rng(77)
    wobble = np.zeros_like(th)
    for k, amp in [(2, 7.2), (3, 5.1), (4, 2.8), (5, 3.4), (7, 1.8), (9, 1.2), (13, 0.7)]:
        wobble += amp * np.sin(k * th + rng.uniform(0, 2 * math.pi))
    R_outer = 166.0 + wobble
    puddle_a = np.clip((R_outer - r) * 0.75 + 0.5, 0.0, 1.0)
    puddle_rgba = np.zeros((S, S, 4), dtype=np.uint8)
    puddle_rgba[..., :3] = (152, 32, 22)
    puddle_rgba[..., 3] = (puddle_a * 255 + 0.5).astype(np.uint8)
    puddle_p = tmp / "wax_puddle.png"
    Image.fromarray(puddle_rgba, "RGBA").save(puddle_p)

    # Raised lip ring + recessed flat pressed signet bed
    R_well = 136.0 + np.sin(3 * th + 0.7) * 1.4 + np.sin(5 * th - 1.2) * 0.8
    well_a = np.clip((R_well - r) * 0.85 + 0.5, 0.0, 1.0)
    well_rgba = np.zeros((S, S, 4), dtype=np.uint8)
    well_rgba[..., :3] = (128, 24, 16)
    well_rgba[..., 3] = (well_a * 255 + 0.5).astype(np.uint8)
    well_p = tmp / "wax_well.png"
    Image.fromarray(well_rgba, "RGBA").save(well_p)

    # Glossy molten highlight crescent on the upper-left wax lip
    glint = np.zeros((S, S, 4), dtype=np.float64)
    lip_band = np.exp(-(((r - 148.0) / 8.5) ** 2)) * np.clip(np.cos(th + 2.35), 0.0, 1.0) ** 3.0
    glint[..., :3] = (1.0, 0.84, 0.74)
    glint[..., 3] = np.clip(lip_band * 0.52, 0.0, 0.52)
    glint_p = tmp / "wax_glint.png"
    Image.fromarray((glint * 255 + 0.5).astype(np.uint8), "RGBA").save(glint_p)

    # Twin crimson silk swallowtail ribbon tails with fine woven gold edge trim
    rib = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(rib)
    left_poly = [(146, 306), (196, 326), (160, 412), (138, 384), (104, 400)]
    right_poly = [(228, 322), (278, 300), (322, 392), (288, 378), (268, 408)]
    d.polygon(left_poly, fill=(118, 22, 16, 255))
    d.polygon(right_poly, fill=(98, 18, 14, 255))
    # Woven antique gold selvedge stripes along the ribbon edges
    gold = (212, 166, 78, 220)
    d.line([(149, 314), (112, 394)], fill=gold, width=3)
    d.line([(190, 330), (156, 404)], fill=gold, width=3)
    d.line([(234, 326), (271, 401)], fill=gold, width=3)
    d.line([(273, 308), (314, 386)], fill=gold, width=3)
    rib = rib.filter(ImageFilter.GaussianBlur(0.35))
    rib_p = tmp / "wax_ribbon.png"
    rib.save(rib_p)
    return puddle_p, well_p, rib_p, glint_p


def build_wax_seal(tmp: Path) -> None:
    puddle_p, well_p, rib_p, glint_p = make_organic_wax_masks(tmp)
    wax_tex = MAT / "wax-graded.png"
    die_png = SRC / "seal_die.png"

    cmds = [
        # 1. Silk ribbon swallowtails with gold selvedge
        ("file.placeEmbedded", {"path": str(rib_p), "center": [210, 210], "smartObject": False}),
        ("layer.layerStyle.dropShadow", {"color": "#1A0E06", "opacity": 48, "angle": 126, "distance": 5, "size": 9}),
        ("layer.layerStyle.bevelEmboss", {
            "style": "inner", "technique": "smooth", "depth": 140, "size": 4, "soften": 2,
            "angle": 130, "altitude": 42, "highlightColor": "#E87A62", "highlightOpacity": 34,
            "shadowColor": "#240402", "shadowOpacity": 72,
        }),
        # 2. Poured wax rim puddle + MaterialCraft sealing wax + deep glossy bevel
        ("file.placeEmbedded", {"path": str(puddle_p), "center": [210, 210], "smartObject": False}),
        ("layer.layerStyle.dropShadow", {"color": "#1A0E06", "opacity": 58, "angle": 128, "distance": 7, "size": 14, "spread": 5}),
        ("layer.layerStyle.bevelEmboss", {
            "style": "inner", "technique": "smooth", "depth": 320, "size": 18, "soften": 3,
            "angle": 132, "altitude": 44, "highlightColor": "#FFB89E", "highlightOpacity": 70,
            "shadowColor": "#260301", "shadowOpacity": 88,
        }),
        ("file.placeEmbedded", {"path": str(wax_tex), "center": [210, 210], "scale": 88, "smartObject": False}),
        ("layer.createClippingMask", {}),
        ("layer.setProps", {"blend": "SoftLight", "opacity": 0.72}),
        # 3. Recessed pressed signet bed
        ("file.placeEmbedded", {"path": str(well_p), "center": [210, 210], "smartObject": False}),
        ("layer.layerStyle.innerShadow", {"color": "#220301", "opacity": 82, "angle": 132, "distance": 6, "size": 11, "choke": 8}),
        ("layer.layerStyle.gradientOverlay", {
            "style": "radial", "from": "#BD3624", "to": "#66120B", "opacity": 54, "blend": "SoftLight",
            "offset": [-0.15, -0.15], "scale": 118,
        }),
        # 4. Deep-relief VectorCraft hourglass + 44-pearl double ring die pressed in wax
        ("file.placeEmbedded", {"path": str(die_png), "center": [210, 210], "scale": 76, "smartObject": False}),
        ("layer.layerStyle.colorOverlay", {"color": "#9B2216", "opacity": 100, "blend": "Normal"}),
        ("layer.layerStyle.bevelEmboss", {
            "style": "inner", "technique": "chiselSoft", "depth": 360, "size": 5, "soften": 1,
            "angle": 132, "altitude": 48, "highlightColor": "#FFCBB2", "highlightOpacity": 84,
            "shadowColor": "#220301", "shadowOpacity": 92,
        }),
        ("layer.layerStyle.dropShadow", {"color": "#220301", "opacity": 68, "angle": 132, "distance": 2, "size": 4}),
        # 5. Molten specular highlight gleam on outer lip
        ("file.placeEmbedded", {"path": str(glint_p), "center": [210, 210], "smartObject": False}),
        ("layer.setProps", {"blend": "Screen", "opacity": 0.72}),
    ]
    pc_run(420, 420, cmds, UI_OUT / "seal.png", SRC / "seal.pcraft")


# =============================================================================
# 3. 18TH-CENTURY GIMBALED BRASS BINNACLE BEZEL + OPTICAL WATCH GLASS (640x640)
# =============================================================================
def make_binnacle_masks(tmp: Path) -> tuple[Path, Path, Path, Path, Path]:
    """Pixel-exact masks aligned to CADCraft binnacle_bezel.dxf ([-128..128 mm] -> 640x640)."""
    S = 640
    cx = cy = 320.0
    scale = 320.0 / 128.0  # 2.5 px/mm
    Y, X = np.mgrid[0:S, 0:S].astype(np.float64)
    r = np.hypot(X - cx, Y - cy) / scale

    # 1. Outer knurled gimbal flange + 4 heavy mounting lugs (R 101.8..112.0 + lugs to 122.5)
    outer_arr = np.zeros((S, S, 4), dtype=np.uint8)
    outer_a = np.clip((112.0 - r) * scale + 0.5, 0.0, 1.0) * np.clip((r - 101.5) * scale + 0.5, 0.0, 1.0)
    outer_arr[..., :3] = (176, 134, 62)
    outer_arr[..., 3] = (outer_a * 255 + 0.5).astype(np.uint8)
    outer_img = Image.fromarray(outer_arr, "RGBA")
    od = ImageDraw.Draw(outer_img)
    for deg in (0, 90, 180, 270):
        a = math.radians(deg)
        perp = a + math.pi / 2.0
        pts = [
            (cx + (108.5 * math.cos(a) - 11.5 * math.cos(perp)) * scale, cy + (108.5 * math.sin(a) - 11.5 * math.sin(perp)) * scale),
            (cx + (122.5 * math.cos(a) - 7.5 * math.cos(perp)) * scale, cy + (122.5 * math.sin(a) - 7.5 * math.sin(perp)) * scale),
            (cx + (122.5 * math.cos(a) + 7.5 * math.cos(perp)) * scale, cy + (122.5 * math.sin(a) + 7.5 * math.sin(perp)) * scale),
            (cx + (108.5 * math.cos(a) + 11.5 * math.cos(perp)) * scale, cy + (108.5 * math.sin(a) + 11.5 * math.sin(perp)) * scale),
        ]
        od.polygon(pts, fill=(176, 134, 62, 255))
    outer_p = tmp / "binnacle_outer.png"
    outer_img.save(outer_p)

    # 2. Recessed graduated silvered/antique-ivory-brass chapter ring (R 84.0..102.2)
    chap_arr = np.zeros((S, S, 4), dtype=np.uint8)
    chap_a = np.clip((102.2 - r) * scale + 0.5, 0.0, 1.0) * np.clip((r - 84.0) * scale + 0.5, 0.0, 1.0)
    chap_arr[..., :3] = (232, 212, 168)
    chap_arr[..., 3] = (chap_a * 255 + 0.5).astype(np.uint8)
    chap_p = tmp / "binnacle_chapter.png"
    Image.fromarray(chap_arr, "RGBA").save(chap_p)

    # 3. Inner bright chamfered brass crystal-retaining flange (R 78.0..84.8)
    inner_arr = np.zeros((S, S, 4), dtype=np.uint8)
    inner_a = np.clip((84.8 - r) * scale + 0.5, 0.0, 1.0) * np.clip((r - 78.0) * scale + 0.5, 0.0, 1.0)
    inner_arr[..., :3] = (194, 152, 74)
    inner_arr[..., 3] = (inner_a * 255 + 0.5).astype(np.uint8)
    inner_p = tmp / "binnacle_inner.png"
    Image.fromarray(inner_arr, "RGBA").save(inner_p)

    # 4. Crisp 2x supersampled CADCraft engraving overlay (knurls, ticks, diamond indexes, screws, rivets)
    eng = Image.new("RGBA", (S * 2, S * 2), (0, 0, 0, 0))
    ed = ImageDraw.Draw(eng)
    sc2 = scale * 2.0
    c2 = S
    INK_R = (30, 20, 11, 255)
    SEP_R = (68, 48, 28, 235)
    RED_R = (158, 44, 28, 255)

    for rad_mm, w, col in [
        (112.0, 5, INK_R), (108.5, 2, SEP_R), (104.0, 3, INK_R),
        (101.8, 4, INK_R), (93.0, 2, SEP_R), (84.5, 4, INK_R),
        (81.2, 2, SEP_R), (78.0, 5, INK_R),
    ]:
        rr = rad_mm * sc2
        ed.ellipse((c2 - rr, c2 - rr, c2 + rr, c2 + rr), outline=col, width=w)

    # 72 machined radial grip knurls around outer brass collar
    for deg in range(0, 360, 5):
        if deg % 90 in (0, 5, 355):
            continue
        a = math.radians(deg)
        ed.line(
            (c2 + 104.6 * sc2 * math.cos(a), c2 + 104.6 * sc2 * math.sin(a),
             c2 + 111.4 * sc2 * math.cos(a), c2 + 111.4 * sc2 * math.sin(a)),
            fill=(56, 38, 18, 210), width=3,
        )

    # 72 fine 5-deg ticks, 24 bold 15-deg ticks, 4 diamond intercardinal indexes
    for deg in range(0, 360, 5):
        a = math.radians(deg - 90)
        if deg % 90 == 0:
            r0, r1, w, col = 81.5, 102.0, 5, INK_R
        elif deg % 45 == 0:
            r0, r1, w, col = 83.2, 101.5, 4, INK_R
        elif deg % 15 == 0:
            r0, r1, w, col = 86.2, 101.2, 3, INK_R
        else:
            r0, r1, w, col = 92.8, 100.8, 2, SEP_R
        ed.line(
            (c2 + r0 * sc2 * math.cos(a), c2 + r0 * sc2 * math.sin(a),
             c2 + r1 * sc2 * math.cos(a), c2 + r1 * sc2 * math.sin(a)),
            fill=col, width=w,
        )
        if deg % 45 == 0 and deg % 90 != 0:
            perp = a + math.pi / 2.0
            mx, my = c2 + 89.2 * sc2 * math.cos(a), c2 + 89.2 * sc2 * math.sin(a)
            dpts = [
                (c2 + 94.5 * sc2 * math.cos(a), c2 + 94.5 * sc2 * math.sin(a)),
                (mx + 3.2 * sc2 * math.cos(perp), my + 3.2 * sc2 * math.sin(perp)),
                (c2 + 83.8 * sc2 * math.cos(a), c2 + 83.8 * sc2 * math.sin(a)),
                (mx - 3.2 * sc2 * math.cos(perp), my - 3.2 * sc2 * math.sin(perp)),
            ]
            ed.polygon(dpts, fill=(138, 96, 36, 220), outline=INK_R, width=2)

    # 4 gimbal mounting lugs with deep slotted brass screws + inner cardinal pointer triangles
    for idx, deg in enumerate((0, 90, 180, 270)):
        a = math.radians(deg - 90)
        perp = a + math.pi / 2.0
        lug = [
            (c2 + (109.5 * math.cos(a) - 11.5 * math.cos(perp)) * sc2, c2 + (109.5 * math.sin(a) - 11.5 * math.sin(perp)) * sc2),
            (c2 + (122.5 * math.cos(a) - 7.5 * math.cos(perp)) * sc2, c2 + (122.5 * math.sin(a) - 7.5 * math.sin(perp)) * sc2),
            (c2 + (122.5 * math.cos(a) + 7.5 * math.cos(perp)) * sc2, c2 + (122.5 * math.sin(a) + 7.5 * math.sin(perp)) * sc2),
            (c2 + (109.5 * math.cos(a) + 11.5 * math.cos(perp)) * sc2, c2 + (109.5 * math.sin(a) + 11.5 * math.sin(perp)) * sc2),
        ]
        ed.polygon(lug, outline=INK_R, width=5)
        sx, sy = c2 + 116.2 * sc2 * math.cos(a), c2 + 116.2 * sc2 * math.sin(a)
        ro, ri = 4.2 * sc2, 2.8 * sc2
        ed.ellipse((sx - ro, sy - ro, sx + ro, sy + ro), fill=(92, 64, 28, 255), outline=INK_R, width=3)
        ed.ellipse((sx - ri, sy - ri, sx + ri, sy + ri), fill=(214, 174, 96, 255), outline=INK_R, width=2)
        sa = a + [0.42, -0.58, 0.72, -0.25][idx]
        ed.line((sx - 2.6 * sc2 * math.cos(sa), sy - 2.6 * sc2 * math.sin(sa), sx + 2.6 * sc2 * math.cos(sa), sy + 2.6 * sc2 * math.sin(sa)), fill=INK_R, width=4)
        # Inner cardinal triangular index pointers
        tri = [
            (c2 + 78.8 * sc2 * math.cos(a), c2 + 78.8 * sc2 * math.sin(a)),
            (c2 + (87.5 * math.cos(a) - 4.4 * math.cos(perp)) * sc2, c2 + (87.5 * math.sin(a) - 4.4 * math.sin(perp)) * sc2),
            (c2 + (87.5 * math.cos(a) + 4.4 * math.cos(perp)) * sc2, c2 + (87.5 * math.sin(a) + 4.4 * math.sin(perp)) * sc2),
        ]
        ed.polygon(tri, fill=RED_R if deg == 0 else INK_R, outline=INK_R, width=2)

    # 8 recessed brass bezel rivets at 22.5° intervals
    for deg in (22.5, 67.5, 112.5, 157.5, 202.5, 247.5, 292.5, 337.5):
        a = math.radians(deg - 90)
        rx, ry = c2 + 107.8 * sc2 * math.cos(a), c2 + 107.8 * sc2 * math.sin(a)
        rr = 2.3 * sc2
        ed.ellipse((rx - rr, ry - rr, rx + rr, ry + rr), fill=(224, 188, 112, 255), outline=INK_R, width=3)

    eng_p = tmp / "binnacle_engraving.png"
    eng.resize((S, S), Image.Resampling.LANCZOS).save(eng_p)

    # 5. Convex optical watch-glass specular + inner dome rim depth shadow (for EffectCraft)
    gl_arr = np.zeros((S, S, 4), dtype=np.float64)
    in_glass = np.clip((78.2 - r) * scale + 0.5, 0.0, 1.0)
    nx = (X - cx) / (78.0 * scale)
    ny = (Y - cy) / (78.0 * scale)
    rr_n = np.hypot(nx, ny)
    # Upper-left convex crystal specular sweep
    arc_top = np.exp(-(((nx + 0.30) ** 2 / 0.24 + (ny + 0.42) ** 2 / 0.12))) * in_glass * np.clip((rr_n - 0.56) / 0.32, 0.0, 1.0)
    # Sharp secondary crescent highlight
    arc_sharp = np.exp(-(((nx + 0.42) ** 2 / 0.07 + (ny + 0.52) ** 2 / 0.05))) * in_glass
    # Warm lower-right brass caustic reflection
    arc_bot = np.exp(-(((nx - 0.36) ** 2 / 0.26 + (ny - 0.46) ** 2 / 0.14))) * in_glass * np.clip((rr_n - 0.62) / 0.28, 0.0, 1.0)
    # Subtle concave glass-bezel inner rim shadow
    rim_sh = np.clip((rr_n - 0.84) / 0.16, 0.0, 1.0) ** 1.6 * in_glass * 0.28
    # Composite warm white specular + dark inner glass rim cleanly
    spec_a = np.clip(arc_top * 0.40 + arc_sharp * 0.26 + arc_bot * 0.18, 0.0, 0.52)
    out_a = np.clip(spec_a + rim_sh * (1.0 - spec_a), 0.0, 0.65)
    spec_rgb = np.array([1.0, 0.98, 0.90])
    sh_rgb = np.array([0.14, 0.09, 0.04])
    rgb = np.where(
        out_a[..., None] > 1e-4,
        (spec_rgb * spec_a[..., None] + sh_rgb * (rim_sh * (1.0 - spec_a))[..., None]) / np.maximum(out_a[..., None], 1e-4),
        0.0,
    )
    gl_arr[..., :3] = np.clip(rgb, 0.0, 1.0)
    gl_arr[..., 3] = out_a
    glass_src = tmp / "glass_crescent.png"
    Image.fromarray((gl_arr * 255 + 0.5).astype(np.uint8), "RGBA").save(glass_src)

    return outer_p, chap_p, inner_p, eng_p, glass_src


def build_binnacle(tmp: Path) -> None:
    outer_p, chap_p, inner_p, eng_p, glass_src = make_binnacle_masks(tmp)
    brass_tex = MAT / "brass-graded.png"

    cmds = [
        # 1. Recessed antique-ivory-brass chapter ring with cast inner shadow
        ("file.placeEmbedded", {"path": str(chap_p), "center": [320, 320], "smartObject": False}),
        ("layer.layerStyle.innerShadow", {"color": "#261608", "opacity": 68, "angle": 132, "distance": 5, "size": 10}),
        ("file.placeEmbedded", {"path": str(brass_tex), "center": [320, 320], "scale": 130, "smartObject": False}),
        ("layer.createClippingMask", {}),
        ("layer.setProps", {"blend": "SoftLight", "opacity": 0.48}),
        # 2. Inner chamfered brass glass-retaining flange
        ("file.placeEmbedded", {"path": str(inner_p), "center": [320, 320], "smartObject": False}),
        ("layer.layerStyle.bevelEmboss", {
            "style": "inner", "technique": "chiselHard", "depth": 320, "size": 6, "soften": 1,
            "angle": 132, "altitude": 46, "highlightColor": "#FFF6CE", "highlightOpacity": 86,
            "shadowColor": "#281706", "shadowOpacity": 86,
        }),
        ("file.placeEmbedded", {"path": str(brass_tex), "center": [320, 320], "scale": 115, "smartObject": False}),
        ("layer.createClippingMask", {}),
        ("layer.setProps", {"blend": "Overlay", "opacity": 0.85}),
        # 3. Outer turned & knurled brass gimbal housing + 4 lugs
        ("file.placeEmbedded", {"path": str(outer_p), "center": [320, 320], "smartObject": False}),
        ("layer.layerStyle.dropShadow", {"color": "#1A1006", "opacity": 54, "angle": 128, "distance": 6, "size": 13}),
        ("layer.layerStyle.bevelEmboss", {
            "style": "inner", "technique": "chiselSoft", "depth": 340, "size": 10, "soften": 2,
            "angle": 132, "altitude": 44, "highlightColor": "#FFF5C8", "highlightOpacity": 84,
            "shadowColor": "#261505", "shadowOpacity": 88,
        }),
        ("file.placeEmbedded", {"path": str(brass_tex), "center": [320, 320], "scale": 135, "smartObject": False}),
        ("layer.createClippingMask", {}),
        ("layer.setProps", {"blend": "Overlay", "opacity": 0.92}),
        # 4. Crisp CADCraft knurls, ticks, diamond indexes, rivets & slotted lug screws
        ("file.placeEmbedded", {"path": str(eng_p), "center": [320, 320], "smartObject": False}),
        ("layer.setProps", {"blend": "Multiply", "opacity": 0.97}),
    ]
    pc_run(640, 640, cmds, UI_OUT / "binnacle_bezel.png", SRC / "binnacle_bezel.pcraft")

    # EffectCraft: optical glass sheen & soft bloom pass -> binnacle_glass.png
    ecproj = SRC / "binnacle_glass.ecproj"
    ec_steps = [
        {"command": "file.newProject", "params": {}},
        {"command": "comp.new", "params": {"name": "BinnacleGlass", "width": 640, "height": 640, "frameRate": 30, "duration": 1.0}},
        {"command": "file.import", "params": {"paths": [str(glass_src)], "addToComp": True}},
        {"command": "effect.apply", "params": {"effect": "Gaussian Blur"}},
    ]
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as tf:
        json.dump(ec_steps, tf)
        ec_script = tf.name
    try:
        r1 = subprocess.run([EC, "--empty", "--save-as", str(ecproj), "run", "--commands", ec_script], capture_output=True, text=True)
        if r1.returncode != 0:
            Path(ec_script).write_text(json.dumps(ec_steps[:3]))
            subprocess.run([EC, "--empty", "--save-as", str(ecproj), "run", "--commands", ec_script], check=True, capture_output=True, text=True)
        subprocess.run(
            [EC, "--project", str(ecproj), "render-frame", "--comp", "BinnacleGlass", "--frame", "0", "--transparent", "--out", str(UI_OUT / "binnacle_glass.png")],
            check=True, capture_output=True, text=True,
        )
        print(f"  effectcraft binnacle_glass.png ({(UI_OUT / 'binnacle_glass.png').stat().st_size} bytes)")
    finally:
        os.unlink(ec_script)


# =============================================================================
# 4. WATERCOLOR WASHES & GILDED MOROCCO-LEATHER CRIMSON BANNERS (1024px wide)
# =============================================================================
def wave_pts(x0: float, x1: float, y: float, amp: float, seed: int, count: int = 36, p_lo: float = 0.72, p_hi: float = 1.0) -> list[list[float]]:
    rng = np.random.default_rng(seed)
    pts = []
    phase = rng.uniform(0, 6.28)
    for i in range(count):
        t = i / (count - 1)
        x = x0 + (x1 - x0) * t
        yy = y + math.sin(t * math.pi * 3.5 + phase) * amp + rng.normal(0, amp * 0.25)
        edge = min(1.0, t / 0.08, (1.0 - t) / 0.08)
        p = p_lo + (p_hi - p_lo) * (0.45 + 0.55 * math.sin(t * math.pi * 2.2 + phase) ** 2) * (0.5 + 0.5 * edge)
        pts.append([round(x, 2), round(yy, 2), round(float(np.clip(p, 0.2, 1.0)), 3)])
    return pts


def make_gilded_banner_filigree(path: Path, W: int, H: int) -> None:
    """Continuous top & bottom antique-gold bookbinding tooling lines for any cropped width.
    Vertical end-caps & corner rosettes are drawn dynamically at exact button bounds in InkButton.cs."""
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    gold = (232, 192, 102, 230)
    gold_soft = (205, 160, 74, 150)
    # Continuous horizontal double gilded rails cleanly inside the brushed crimson lacquer (y=24..88)
    d.line((18, 24, W - 18, 24), fill=gold, width=2)
    d.line((18, H - 24, W - 18, H - 24), fill=gold, width=2)
    d.line((18, 29, W - 18, 29), fill=gold_soft, width=1)
    d.line((18, H - 29, W - 18, H - 29), fill=gold_soft, width=1)
    # Fine gilded leather-tooling bead pips every 24px
    for x in range(32, W - 28, 24):
        d.ellipse((x - 1, 22, x + 1, 25), fill=gold)
        d.ellipse((x - 1, H - 25, x + 1, H - 22), fill=gold)
    im.save(path, dpi=(72, 72))


def build_brush_washes(tmp: Path) -> None:
    W, H = 1024, 96
    # 1. Focus watercolor wash — richer ochre + warm sienna edge pooling
    focus_cmds = [
        ("paint.stroke", {
            "preset": "Watercolor Wash", "size": 80, "color": "#D79E3F", "opacity": 0.62, "flow": 0.86, "seed": 11,
            "points": wave_pts(20, W - 20, H * 0.50, 1.4, seed=11, count=48),
        }),
        ("paint.stroke", {
            "preset": "Watercolor Wet Edges", "size": 70, "color": "#C4862C", "opacity": 0.52, "flow": 0.82, "seed": 19,
            "points": wave_pts(24, W - 24, H * 0.50, 1.7, seed=19, count=44),
        }),
        ("paint.stroke", {
            "preset": "Watercolor Wet Edges", "size": 46, "color": "#B36F24", "opacity": 0.24, "flow": 0.68, "seed": 23,
            "points": wave_pts(32, W - 32, H * 0.54, 2.0, seed=23, count=36),
        }),
    ]
    pc_run(W, H, focus_cmds, UI_OUT / "brush_focus.png", SRC / "brush_focus.pcraft")

    # 2. Hover watercolor glaze
    hover_cmds = [
        ("paint.stroke", {
            "preset": "Watercolor Wash", "size": 76, "color": "#DFB054", "opacity": 0.42, "flow": 0.78, "seed": 31,
            "points": wave_pts(24, W - 24, H * 0.50, 1.5, seed=31, count=42),
        }),
        ("paint.stroke", {
            "preset": "Watercolor Wet Edges", "size": 58, "color": "#D19A3C", "opacity": 0.34, "flow": 0.72, "seed": 37,
            "points": wave_pts(30, W - 30, H * 0.52, 1.6, seed=37, count=36),
        }),
    ]
    pc_run(W, H, hover_cmds, UI_OUT / "brush_hover.png", SRC / "brush_hover.pcraft")

    # 3. Primary crimson morocco-leather gilded command banners
    PW, PH = 1024, 112
    leather_tex = MAT / "crimson-leather-graded.png"
    filigree_p = tmp / "banner_filigree.png"
    make_gilded_banner_filigree(filigree_p, PW, PH)

    for name, c_base, c_mid, c_deep, seed in [
        ("btn_primary_strip", "#8E1F15", "#761810", "#58100A", 51),
        ("btn_primary_focus_strip", "#A6281A", "#8C1E14", "#68140C", 61),
    ]:
        cmds = [
            ("paint.stroke", {
                "preset": "Oil Bristle", "size": 70, "color": c_base, "opacity": 0.99, "flow": 0.98, "seed": seed,
                "points": wave_pts(28, PW - 28, PH * 0.38, 0.8, seed=seed, count=48, p_lo=0.93, p_hi=1.0),
            }),
            ("paint.stroke", {
                "preset": "Oil Bristle", "size": 70, "color": c_mid, "opacity": 0.99, "flow": 0.98, "seed": seed + 2,
                "points": wave_pts(28, PW - 28, PH * 0.62, 0.8, seed=seed + 2, count=48, p_lo=0.93, p_hi=1.0),
            }),
            ("paint.stroke", {
                "preset": "Dry Bristle", "size": 60, "color": c_base, "opacity": 0.94, "flow": 0.96, "seed": seed + 5,
                "points": wave_pts(24, PW - 24, PH * 0.50, 1.1, seed=seed + 5, count=48, p_lo=0.90, p_hi=1.0),
            }),
            ("paint.stroke", {
                "preset": "Dry Bristle", "size": 34, "color": c_deep, "opacity": 0.56, "flow": 0.84, "seed": seed + 8,
                "points": wave_pts(32, PW - 32, PH * 0.72, 0.9, seed=seed + 8, count=42, p_lo=0.80, p_hi=0.98),
            }),
            ("layer.layerStyle.dropShadow", {"color": "#1A0D05", "opacity": 52, "angle": 124, "distance": 4, "size": 8}),
            ("layer.layerStyle.bevelEmboss", {
                "style": "inner", "technique": "smooth", "depth": 180, "size": 6, "soften": 3,
                "angle": 125, "altitude": 42, "highlightColor": "#F08B72", "highlightOpacity": 38,
                "shadowColor": "#240402", "shadowOpacity": 70,
            }),
            # Clip genuine pebbled MaterialCraft Morocco bookbinding leather across the banner!
            ("file.placeEmbedded", {"path": str(leather_tex), "center": [PW // 2, PH // 2], "scale": 210, "smartObject": False}),
            ("layer.createClippingMask", {}),
            ("layer.setProps", {"blend": "SoftLight", "opacity": 0.62}),
            # Embossed antique gold-leaf bookbinding border tooling
            ("file.placeEmbedded", {"path": str(filigree_p), "center": [PW // 2, PH // 2], "smartObject": False}),
            ("layer.layerStyle.dropShadow", {"color": "#260502", "opacity": 65, "angle": 128, "distance": 1, "size": 2}),
        ]
        pc_run(PW, PH, cmds, UI_OUT / f"{name}.png", SRC / f"{name}.pcraft")


# =============================================================================
# 5. ANICRAFT ILLUMINATED BOOKMARK RIBBON WITH GOLD EMBROIDERY STITCH
# =============================================================================
def build_anicraft_ribbon() -> None:
    doc = SRC / "ribbon_mark.anicraft"
    if doc.exists():
        doc.unlink()
    subprocess.run([AC, "new", "--out", str(doc), "--width", "36", "--height", "104", "--fps", "12"], check=True, capture_output=True)
    pts = []
    for i in range(19):
        t = i / 18.0
        y = 10.0 + t * 82.0
        x = 18.0 + math.sin(t * math.pi * 1.15) * 1.25
        p = 0.82 + 0.18 * math.sin(t * math.pi)
        pts.append([round(x, 2), round(y, 2), round(p, 3)])
    script = [
        {
            "cmd": "draw.brush",
            "params": {
                "points": pts,
                "size": 10.5,
                "color": "#9E2B1B",
                "taper_start": 10,
                "taper_end": 16,
                "jitter": 9,
                "texture": 28,
                "smoothing": 65,
            },
        },
        # Dark velvet side shading
        {
            "cmd": "draw.brush",
            "params": {
                "points": [[15.8, 16.0, 0.7], [16.2, 52.0, 0.9], [15.6, 86.0, 0.6]],
                "size": 2.6,
                "color": "#58130B",
                "taper_start": 20,
                "taper_end": 22,
                "jitter": 6,
                "texture": 20,
                "smoothing": 70,
            },
        },
        # Illuminated antique-gold embroidery highlight thread down the ribbon spine
        {
            "cmd": "draw.brush",
            "params": {
                "points": [[18.8, 18.0, 0.6], [19.2, 52.0, 0.8], [18.8, 82.0, 0.5]],
                "size": 1.6,
                "color": "#E2BA64",
                "taper_start": 24,
                "taper_end": 24,
                "jitter": 4,
                "texture": 16,
                "smoothing": 72,
            },
        },
    ]
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as sf:
        json.dump(script, sf)
        sp = sf.name
    try:
        subprocess.run([AC, "run", str(doc), sp, "--save", str(doc), "--in-place"], check=True, capture_output=True, text=True)
        out_ribbon = UI_OUT / "ribbon_mark.png"
        if out_ribbon.exists():
            out_ribbon.unlink()
        subprocess.run([AC, "render", str(doc), "--frame", "1", "--scale", "2", "--out", str(out_ribbon)], check=True, capture_output=True, text=True)
        raw = np.asarray(Image.open(out_ribbon).convert("RGB"), dtype=np.float64) / 255.0
        dist = 1.0 - np.min(raw, axis=2)
        alpha = np.clip((dist - 0.04) / 0.72, 0.0, 1.0)
        unmixed = np.where(alpha[..., None] > 1e-4, np.clip((raw - (1.0 - alpha[..., None])) / np.maximum(alpha[..., None], 1e-4), 0.0, 1.0), 0.0)
        Image.fromarray((np.dstack([unmixed, alpha]) * 255.0 + 0.5).astype(np.uint8), "RGBA").save(out_ribbon)
        print(f"  anicraft ribbon_mark.png ({out_ribbon.stat().st_size} bytes, alpha-unmixed)")
    finally:
        os.unlink(sp)


# =============================================================================
# 6. FALLBACK LAID-PAPER SURFACES & WARM VIGNETTE
# =============================================================================
def build_fallback_surfaces() -> None:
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
        rng = np.random.default_rng(seed)
        white = rng.normal(size=(size, size))
        fy, fx = np.fft.fftfreq(size)[:, None], np.fft.fftfreq(size)[None, :]
        rr = np.hypot(fx, fy)
        rr[0, 0] = 1.0
        wave = np.real(np.fft.ifft2(np.fft.fft2(white) / (rr ** 2.15)))
        wave = (wave - wave.mean()) / (wave.std() + 1e-9) * 1.6
        d = base + wave
        inside = np.clip(-d, 0.0, None)
        mask = np.clip(0.5 - d, 0.0, 1.0)
        burn = 1.0 - smoothstep(0.0, burn_w, inside)
        rgb = P * (1.0 - burn[..., None] * 0.14 * np.array([0.30, 0.62, 1.0]))
        rim = np.exp(-(((inside - 1.6) / 1.1) ** 2))
        rgb = np.clip(rgb + rim[..., None] * np.array([0.09, 0.08, 0.05]), 0.0, 1.0)
        rule_a = np.exp(-(((inside - (pad * 0.55)) / 0.9) ** 2)) * 0.28
        rgb = rgb * (1.0 - rule_a[..., None]) + np.array([0.14, 0.09, 0.06]) * rule_a[..., None]

        m = Image.fromarray(((d < 0) * 255).astype(np.uint8))
        sh = np.roll(np.asarray(m.filter(ImageFilter.GaussianBlur(pad * 0.44)), dtype=np.float64) / 255.0, int(pad * 0.24), axis=0) * 0.46
        out_a = mask + sh * (1.0 - mask)
        sh_col = np.array([0.13, 0.08, 0.04])
        out_rgb = (rgb * mask[..., None] + sh_col * sh[..., None] * (1.0 - mask[..., None])) / np.maximum(out_a, 1e-6)[..., None]
        Image.fromarray((np.dstack([np.clip(out_rgb, 0.0, 1.0), out_a]) * 255 + 0.5).astype(np.uint8), "RGBA").save(out)
        print(f"  fallback {out.name} ({out.stat().st_size} bytes)")

    make_sheet(UI_OUT / "panel.png", 1024, 18.0, 10.0, 44.0, seed=101)
    make_sheet(UI_OUT / "card.png", 512, 10.0, 7.0, 26.0, seed=202)

    S = 512
    Y, X = np.mgrid[0:S, 0:S].astype(np.float64) / (S - 1) * 2.0 - 1.0
    r = np.hypot(X * 0.86, Y * 0.96)
    a = np.clip((r - 0.56) / 0.78, 0.0, 1.0) ** 1.8 * 0.52
    vig = np.zeros((S, S, 4), dtype=np.float64)
    vig[..., :3] = np.array([0.09, 0.06, 0.038])
    vig[..., 3] = a
    Image.fromarray((vig * 255 + 0.5).astype(np.uint8), "RGBA").save(UI_OUT / "vignette.png")
    print(f"  vignette.png ({(UI_OUT / 'vignette.png').stat().st_size} bytes)")


def main() -> None:
    targets = set(sys.argv[1:] or ["hardware", "seal", "binnacle", "brushes", "ribbon", "surfaces"])
    with tempfile.TemporaryDirectory() as td:
        tmp = Path(td)
        if "hardware" in targets:
            build_hardware_brass(tmp)
        if "seal" in targets:
            build_wax_seal(tmp)
        if "binnacle" in targets:
            build_binnacle(tmp)
        if "brushes" in targets:
            build_brush_washes(tmp)
        if "ribbon" in targets:
            build_anicraft_ribbon()
        if "surfaces" in targets:
            build_fallback_surfaces()


if __name__ == "__main__":
    main()
