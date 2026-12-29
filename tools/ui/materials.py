#!/usr/bin/env python3
"""Author procedural UI base materials with Storytold's MaterialCraft and LightCraft.

Produces editable MaterialCraft packages (.sbs + published .mcmat) and graded
512 px seamless PNG maps:
  - laid_paper   -> game/art/ui/laid_paper.png (tiling 17th-c. laid cotton rag paper)
  - antique_brass -> docs/design/ui/sources/materials/brass-graded.png
  - sealing_wax  -> docs/design/ui/sources/materials/wax-graded.png
  - ink_slate    -> docs/design/ui/sources/materials/ink-slate-graded.png

Requires materialcraft-cli and lightcraft-cli on PATH or via MATERIALCRAFT_CLI / LIGHTCRAFT_CLI.
"""
from __future__ import annotations

import json
import os
import shutil
import subprocess
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
MAT_DIR = ROOT / "docs" / "design" / "ui" / "sources" / "materials"
UI_OUT = ROOT / "game" / "art" / "ui"

MC = os.environ.get("MATERIALCRAFT_CLI") or shutil.which("materialcraft-cli")
LC = os.environ.get("LIGHTCRAFT_CLI") or shutil.which("lightcraft-cli")
if not MC or not LC:
    raise SystemExit("materialcraft-cli and lightcraft-cli must be on PATH")


def fft_noise(n: int, beta: float, seed: int, stretch_x: float = 1.0, stretch_y: float = 1.0) -> np.ndarray:
    rng = np.random.default_rng(seed)
    white = rng.normal(size=(n, n))
    f = np.fft.fft2(white)
    fy = np.fft.fftfreq(n)[:, None] * stretch_y
    fx = np.fft.fftfreq(n)[None, :] * stretch_x
    r = np.sqrt(fx * fx + fy * fy)
    r[0, 0] = 1.0
    filt = 1.0 / (r ** beta)
    filt[0, 0] = 0.0
    out = np.real(np.fft.ifft2(f * filt))
    out -= out.mean()
    out /= out.std() + 1e-9
    return out


def tiled_fibres(n: int, seed: int, count: int = 2400, length: float = 42.0, horiz_bias: float = 0.72) -> np.ndarray:
    rng = np.random.default_rng(seed)
    img = Image.new("L", (n, n), 128)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y = rng.random(2) * n
        ang = rng.normal(0.0, 0.22) if rng.random() < horiz_bias else rng.normal(np.pi / 2, 0.35)
        L = rng.uniform(length * 0.35, length * 1.35)
        bend = rng.normal(0.0, 5.5)
        pts = []
        for t in np.linspace(0.0, 1.0, 6):
            px = x + np.cos(ang) * L * t - np.sin(ang) * np.sin(t * np.pi) * bend
            py = y + np.sin(ang) * L * t + np.cos(ang) * np.sin(t * np.pi) * bend
            pts.append((px, py))
        val = int(128 + rng.choice([-1, 1]) * rng.uniform(8, 22))
        w = 1
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                d.line([(px + ox, py + oy) for px, py in pts], fill=val, width=w)
    img = img.filter(ImageFilter.GaussianBlur(0.45))
    return (np.asarray(img).astype(np.float64) - 128.0) / 36.0


def save_gray(arr: np.ndarray, path: Path) -> None:
    arr = np.clip(arr, 0.0, 1.0)
    Image.fromarray((arr * 255.0 + 0.5).astype(np.uint8), "L").save(path)


def make_laid_paper_height(path: Path, n: int = 1024) -> None:
    """Authentic 17th-century handmade laid cotton rag height field (seamless)."""
    y, x = np.mgrid[0:n, 0:n].astype(np.float64)
    # Fine horizontal laid wire impressions (period 6 px at 1024 -> 3 px at 512)
    warp = fft_noise(n, 2.2, 101) * 0.45
    laid = np.sin(2.0 * np.pi * (y + warp) / 6.0) * 0.028
    # Vertical chain lines every 128 px (64 px at 512), subtle mould rib shadows
    chain_phase = ((x + fft_noise(n, 2.4, 102) * 0.8) % 128.0) - 64.0
    chain = np.exp(-((chain_phase / 2.6) ** 2)) * 0.042 - np.exp(-(((chain_phase - 3.5) / 3.2) ** 2)) * 0.018
    # Gentle cotton pulp tooth & very soft broad sheet warmth (NO heavy cloud blotches!)
    broad = fft_noise(n, 2.6, 103) * 0.068
    mid = fft_noise(n, 1.8, 104) * 0.032
    tooth = fft_noise(n, 1.05, 105) * 0.026
    fib = tiled_fibres(n, 106, count=2400, length=46.0) * 0.042
    # Very sparse tiny natural rag inclusions
    rng = np.random.default_rng(107)
    speck = Image.new("L", (n, n), 0)
    sd = ImageDraw.Draw(speck)
    for _ in range(95):
        sx, sy = rng.random(2) * n
        r = rng.uniform(0.5, 1.4)
        v = int(rng.uniform(22, 68))
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                sd.ellipse((sx + ox - r, sy + oy - r, sx + ox + r, sy + oy + r), fill=v)
    spk = np.asarray(speck.filter(ImageFilter.GaussianBlur(0.4))).astype(np.float64) / 255.0
    field = 0.54 + broad + mid + tooth + laid + chain + fib - spk * 0.14
    save_gray(field, path)


def make_brass_height(path: Path, n: int = 1024) -> None:
    """Finely lathe-brushed antique maritime brass height map (seamless)."""
    brush_fine = fft_noise(n, 1.15, 201, stretch_x=0.04, stretch_y=1.0) * 0.052
    brush_med = fft_noise(n, 1.65, 202, stretch_x=0.10, stretch_y=1.0) * 0.058
    patina = fft_noise(n, 2.5, 203) * 0.13
    field = 0.54 + brush_fine + brush_med + patina
    save_gray(field, path)


def make_wax_height(path: Path, n: int = 1024) -> None:
    """Smooth lustrous Venetian sealing wax texture (seamless)."""
    flow = fft_noise(n, 2.7, 301) * 0.14
    swirl = fft_noise(n, 2.1, 302) * 0.052
    tooth = fft_noise(n, 1.5, 303) * 0.016
    field = 0.50 + flow + swirl + tooth
    save_gray(field, path)


def make_ink_slate_height(path: Path, n: int = 1024) -> None:
    """Fine iron-gall walnut bookcloth height map (seamless)."""
    weave_x = np.sin(2.0 * np.pi * np.arange(n)[None, :] / 6.0) * 0.014
    weave_y = np.sin(2.0 * np.pi * np.arange(n)[:, None] / 6.0) * 0.014
    wash = fft_noise(n, 2.3, 401) * 0.12 + fft_noise(n, 1.5, 402) * 0.04
    fib = tiled_fibres(n, 403, count=1400, length=34.0, horiz_bias=0.5) * 0.028
    field = 0.48 + wash + weave_x + weave_y + fib
    save_gray(field, path)


def hex_rgba(h: str) -> list[float]:
    h = h.lstrip("#")
    return [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)] + [1.0]


def build_material(
    name: str,
    height_png: Path,
    stops: list[tuple[float, str]],
    emboss_intensity: float,
    emboss_angle: float,
    rough_low: float,
    rough_high: float,
    lc_sets: list[str],
    final_out: Path,
) -> None:
    sbs_path = MAT_DIR / f"{name}.sbs"
    mcmat_path = MAT_DIR / f"{name}.mcmat"
    if sbs_path.exists():
        sbs_path.unlink()

    # 1. Create PBR package at 512px
    subprocess.run([MC, "new", "pbr", str(sbs_path), "--size", "512", "--name", name], check=True, capture_output=True)

    # Import height bitmap and add bitmap node
    grad_keys = [{"pos": pos, "midpoint": 0.5, "color": hex_rgba(col)} for pos, col in stops]
    steps = [
        {"id": "file.importBitmap", "params": {"path": str(height_png), "name": f"{name}_height"}},
        {"id": "graph.resource.add", "params": {"resource": f"{name}_height", "at": [-480, 0]}},
    ]
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as tf:
        json.dump({"open": str(sbs_path), "steps": steps, "save": str(sbs_path)}, tf)
        batch1 = tf.name
    try:
        subprocess.run([MC, "batch", batch1], check=True, capture_output=True, text=True)
    finally:
        os.unlink(batch1)

    # Inspect nodes (integer IDs)
    info2 = json.loads(subprocess.run([MC, "info", str(sbs_path)], check=True, capture_output=True, text=True).stdout)
    nodes2 = info2["graph"]["nodes"]
    bmp_id: int | None = None
    out_map: dict[str, int] = {}
    for node in nodes2:
        nid = int(node["id"])
        ndef = str(node.get("def", ""))
        if ndef == "bitmap":
            bmp_id = nid
        elif ndef == "output":
            ident = node.get("params", {}).get("identifier", {}).get("v", "")
            if ident:
                out_map[str(ident).lower()] = nid

    assert bmp_id is not None, f"bitmap node not found in {nodes2}"

    # Ensure bitmap outputs grayscale (color_mode=False) so gradient_map/normal/emboss receive Gray
    steps2 = [
        {"id": "graph.node.param", "params": {"id": bmp_id, "param": "color_mode", "value": False}},
        {
            "id": "graph.node.add",
            "params": {
                "def": "gradient_map",
                "at": [-200, -140],
                "label": "colour_ramp",
                "connectFrom": {"node": bmp_id},
                "params": {"gradient": {"t": "gradient", "v": {"keys": grad_keys}}, "interpolation": 1, "color_mode": True},
            },
        },
        {
            "id": "graph.node.add",
            "params": {
                "def": "emboss",
                "at": [60, -140],
                "label": "paper_relief",
                "params": {
                    "intensity": emboss_intensity,
                    "light_angle": emboss_angle,
                    "highlight": [1.0, 0.97, 0.90, 0.24],
                    "shadow": [0.22, 0.15, 0.08, 0.18],
                },
            },
        },
        {
            "id": "graph.node.add",
            "params": {
                "def": "normal",
                "at": [-200, 120],
                "label": "surface_normal",
                "connectFrom": {"node": bmp_id},
                "params": {"intensity": 1.6, "opengl": True},
            },
        },
        {
            "id": "graph.node.add",
            "params": {
                "def": "levels",
                "at": [-200, 280],
                "label": "surface_roughness",
                "connectFrom": {"node": bmp_id},
                "params": {
                    "out_low": [rough_low] * 4,
                    "out_high": [rough_high] * 4,
                },
            },
        },
    ]
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as tf:
        json.dump({"open": str(sbs_path), "steps": steps2, "save": str(sbs_path)}, tf)
        batch2 = tf.name
    try:
        res2 = subprocess.run([MC, "batch", batch2], check=True, capture_output=True, text=True)
    finally:
        os.unlink(batch2)

    added = json.loads(res2.stdout)["results"]
    gmap_id = int(added[1]["id"])
    emb_id = int(added[2]["id"])
    norm_id = int(added[3]["id"])
    rough_id = int(added[4]["id"])

    steps3 = [
        {"id": "graph.connect", "params": {"from": gmap_id, "to": emb_id, "toPort": "input"}},
        {"id": "graph.connect", "params": {"from": bmp_id, "to": emb_id, "toPort": "height"}},
    ]
    if "basecolor" in out_map:
        steps3.append({"id": "graph.connect", "params": {"from": emb_id, "to": out_map["basecolor"]}})
    if "normal" in out_map:
        steps3.append({"id": "graph.connect", "params": {"from": norm_id, "to": out_map["normal"]}})
    if "roughness" in out_map:
        steps3.append({"id": "graph.connect", "params": {"from": rough_id, "to": out_map["roughness"]}})
    if "height" in out_map:
        steps3.append({"id": "graph.connect", "params": {"from": bmp_id, "to": out_map["height"]}})

    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as tf:
        json.dump({"open": str(sbs_path), "steps": steps3, "save": str(sbs_path)}, tf)
        batch3 = tf.name
    try:
        subprocess.run([MC, "batch", batch3], check=True, capture_output=True, text=True)
    finally:
        os.unlink(batch3)

    # Publish .mcmat and export PBR maps
    subprocess.run([MC, "publish", str(sbs_path), str(mcmat_path), "--graph", "0"], check=True, capture_output=True)
    with tempfile.TemporaryDirectory() as tmp:
        tmp_dir = Path(tmp)
        subprocess.run([MC, "export", str(mcmat_path), str(tmp_dir), "--format", "png", "--size", "512"], check=True, capture_output=True)
        base_png = next((p for p in tmp_dir.glob("*.png") if "basecolor" in p.name.lower() or "base" in p.name.lower()), None)
        if base_png is None:
            raise RuntimeError(f"No basecolor output exported for {name}: {list(tmp_dir.glob('*'))}")
        # Grade in LightCraft CLI for unified warm archival tone & subtle grain
        final_out.parent.mkdir(parents=True, exist_ok=True)
        lc_cmd = [LC, "render", str(base_png), "-o", str(final_out), "--size", "512", "--quality", "100"]
        for s in lc_sets:
            lc_cmd += ["--set", s]
        subprocess.run(lc_cmd, check=True, capture_output=True)
    # Remove MaterialCraft's local bitmap import cache folder if created next to .sbs
    shutil.rmtree(MAT_DIR / "resources", ignore_errors=True)
    print(f"MaterialCraft + LightCraft built {name} -> {final_out} ({final_out.stat().st_size} bytes)")


def main() -> None:
    MAT_DIR.mkdir(parents=True, exist_ok=True)
    UI_OUT.mkdir(parents=True, exist_ok=True)

    with tempfile.TemporaryDirectory() as htmp:
        hdir = Path(htmp)
        laid_h = hdir / "laid_paper_height.png"
        brass_h = hdir / "antique_brass_height.png"
        wax_h = hdir / "sealing_wax_height.png"
        slate_h = hdir / "ink_slate_height.png"

        make_laid_paper_height(laid_h)
        make_brass_height(brass_h)
        make_wax_height(wax_h)
        make_ink_slate_height(slate_h)

        build_material(
            "laid_paper",
            laid_h,
            stops=[
                (0.00, "#D6C19B"),
                (0.26, "#E5D4B2"),
                (0.55, "#F1E3C5"),
                (0.84, "#F6EBCE"),
                (1.00, "#FAF2DF"),
            ],
            emboss_intensity=0.55,
            emboss_angle=0.375,
            rough_low=0.72,
            rough_high=0.94,
            lc_sets=[
                "light.exposure=-0.04",
                "light.contrast=4",
                "light.highlights=-6",
                "light.shadows=4",
                "effects.clarity=5",
                "effects.texture=4",
                "grain.amount=3",
                "grain.size=1.0",
                "grain.roughness=50",
            ],
            final_out=UI_OUT / "laid_paper.png",
        )

        build_material(
            "antique_brass",
            brass_h,
            stops=[
                (0.00, "#463117"),
                (0.28, "#7B5B2B"),
                (0.56, "#AC8542"),
                (0.82, "#CCA65D"),
                (1.00, "#E4C989"),
            ],
            emboss_intensity=0.85,
            emboss_angle=0.36,
            rough_low=0.22,
            rough_high=0.58,
            lc_sets=[
                "light.exposure=-0.05",
                "light.contrast=8",
                "light.highlights=-6",
                "light.shadows=6",
                "effects.clarity=8",
                "effects.texture=5",
                "grain.amount=2",
                "grain.size=0.9",
                "grain.roughness=45",
            ],
            final_out=MAT_DIR / "brass-graded.png",
        )

        build_material(
            "sealing_wax",
            wax_h,
            stops=[
                (0.00, "#440B08"),
                (0.28, "#6E1610"),
                (0.56, "#962117"),
                (0.84, "#B02E20"),
                (1.00, "#C23D2B"),
            ],
            emboss_intensity=0.38,
            emboss_angle=0.375,
            rough_low=0.22,
            rough_high=0.40,
            lc_sets=[
                "light.exposure=-0.12",
                "light.contrast=10",
                "light.highlights=-8",
                "light.shadows=-4",
                "effects.clarity=6",
                "effects.texture=2",
                "grain.amount=2",
                "grain.size=0.9",
                "grain.roughness=45",
            ],
            final_out=MAT_DIR / "wax-graded.png",
        )

        build_material(
            "ink_slate",
            slate_h,
            stops=[
                (0.00, "#17110C"),
                (0.35, "#231A13"),
                (0.68, "#31241A"),
                (1.00, "#3F2F22"),
            ],
            emboss_intensity=0.42,
            emboss_angle=0.375,
            rough_low=0.65,
            rough_high=0.90,
            lc_sets=[
                "light.exposure=-0.18",
                "light.contrast=8",
                "effects.clarity=5",
                "effects.texture=3",
                "grain.amount=3",
                "grain.size=1.0",
                "grain.roughness=50",
            ],
            final_out=MAT_DIR / "ink-slate-graded.png",
        )


if __name__ == "__main__":
    main()
