#!/usr/bin/env python3
"""Build hyper-detailed procedural PBR UI materials using MaterialCraft + LightCraft.

Produces editable MaterialCraft packages (.sbs + published .mcmat) and graded
512px seamless textures:
  - laid_paper      -> game/art/ui/laid_paper.png
  - antique_brass   -> docs/design/ui/sources/materials/brass-graded.png
  - sealing_wax     -> docs/design/ui/sources/materials/wax-graded.png
  - morocco_leather -> docs/design/ui/sources/materials/crimson-leather-graded.png
  - ink_slate       -> docs/design/ui/sources/materials/ink-slate-graded.png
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

MC = shutil.which("materialcraft-cli") or "/opt/homebrew/bin/materialcraft-cli"
LC = shutil.which("lightcraft-cli") or "/opt/homebrew/bin/lightcraft-cli"


def fft_noise(n: int, beta: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    white = rng.normal(size=(n, n))
    f = np.fft.fft2(white)
    fy = np.fft.fftfreq(n)[:, None]
    fx = np.fft.fftfreq(n)[None, :]
    r = np.sqrt(fx * fx + fy * fy)
    r[0, 0] = 1.0
    filt = 1.0 / (r**beta)
    filt[0, 0] = 0.0
    out = np.real(np.fft.ifft2(f * filt))
    out -= out.mean()
    out /= out.std() + 1e-9
    return out


def tiled_fibers(n: int, seed: int, count: int = 3400, length: float = 58.0, spread: float = 0.35) -> np.ndarray:
    rng = np.random.default_rng(seed)
    img = Image.new("L", (n, n), 128)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y = rng.random(2) * n
        ang = rng.normal(0.0, spread) + (np.pi / 2 if rng.random() < 0.28 else 0.0)
        L = rng.uniform(length * 0.35, length * 1.45)
        bend = rng.normal(0.0, 9.0)
        pts = []
        for t in np.linspace(0.0, 1.0, 7):
            px = x + np.cos(ang) * L * t - np.sin(ang) * np.sin(t * np.pi) * bend
            py = y + np.sin(ang) * L * t + np.cos(ang) * np.sin(t * np.pi) * bend
            pts.append((px, py))
        val = int(128 + rng.choice([-1, 1]) * rng.uniform(14, 48))
        w = 1 if rng.random() < 0.72 else 2
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                d.line([(px + ox, py + oy) for px, py in pts], fill=val, width=w)
    img = img.filter(ImageFilter.GaussianBlur(0.55))
    return (np.asarray(img, dtype=np.float64) - 128.0) / 28.0


def tiled_specks(n: int, seed: int, count: int = 240, max_r: float = 2.6) -> np.ndarray:
    rng = np.random.default_rng(seed)
    img = Image.new("L", (n, n), 0)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y = rng.random(2) * n
        r = rng.uniform(0.6, max_r)
        v = int(rng.uniform(55, 165))
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                d.ellipse((x + ox - r, y + oy - r, x + ox + r, y + oy + r), fill=v)
    img = img.filter(ImageFilter.GaussianBlur(0.55))
    return np.asarray(img, dtype=np.float64) / 95.0


def tiled_foxing_blooms(n: int, seed: int, count: int = 22) -> np.ndarray:
    """Organic antique tea/salt water blooms and sepia foxing halos."""
    rng = np.random.default_rng(seed)
    img = Image.new("L", (n, n), 0)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        cx, cy = rng.random(2) * n
        rad = rng.uniform(18.0, 68.0)
        val = int(rng.uniform(22, 62))
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                d.ellipse((cx + ox - rad, cy + oy - rad, cx + ox + rad, cy + oy + rad), fill=val)
    img = img.filter(ImageFilter.GaussianBlur(14.0))
    return np.asarray(img, dtype=np.float64) / 110.0


def make_laid_paper_height(path: Path, n: int = 1024) -> None:
    """Authentic 17th-century Dutch laid cotton rag stock with unmistakable pulp tooth,
    horizontal laid wire ribs, vertical chain-wire bands, organic foxing and cotton flecks."""
    y = np.arange(n, dtype=np.float64)[:, None]
    x = np.arange(n, dtype=np.float64)[None, :]

    # Prominent horizontal laid wire lines (32 wires/tile) + vertical chain lines (4/tile)
    laid_wobble = fft_noise(n, 2.0, 7) * 1.1
    laid = np.sin(2.0 * np.pi * (y + laid_wobble) / (n / 32.0)) * 0.052
    chain_pos = (x % (n / 4.0)) / (n / 4.0)
    chain_dist = np.minimum(chain_pos, 1.0 - chain_pos)
    chain = np.exp(-((chain_dist * 46.0) ** 2)) * 0.068
    # Faint deckle-pulp shadow flank either side of each chain wire (authentic mould mark)
    chain_halo = np.exp(-(((chain_dist - 0.032) * 32.0) ** 2)) * -0.028

    mottle = fft_noise(n, 2.25, 101) * 0.095
    mid = fft_noise(n, 1.45, 102) * 0.068
    tooth = fft_noise(n, 0.80, 103) * 0.062
    fibers = tiled_fibers(n, 104, count=3600, length=56.0) * 0.088
    specks = np.clip(tiled_specks(n, 105, count=260, max_r=2.4), 0.0, 1.6) * 0.095
    foxing = tiled_foxing_blooms(n, 106, count=26) * 0.105

    h = 0.56 + laid + chain + chain_halo + mottle + mid + tooth + fibers - specks - foxing
    h = np.clip(h, 0.0, 1.0)
    Image.fromarray((h * 255).astype(np.uint8)).save(path)


def make_brass_height(path: Path, n: int = 1024) -> None:
    """Richly chased & lathe-turned antique brass with fine brushed striations,
    subtle hammer-peen patina pits, and warm specular micro-grain."""
    ang_noise = fft_noise(n, 1.7, 201)
    brush_x = np.fft.ifft2(np.fft.fft2(np.random.default_rng(202).normal(size=(n, n))) *
                           (1.0 / (1.0 + (np.fft.fftfreq(n)[:, None] * 14.0) ** 2 + (np.fft.fftfreq(n)[None, :] * 140.0) ** 2)))
    brush_x = np.real(brush_x)
    brush_x = (brush_x - brush_x.mean()) / (brush_x.std() + 1e-9)
    # Cross-directional satin burnishing
    brush_y = brush_x.T * 0.35
    pits = np.clip(tiled_specks(n, 203, count=420, max_r=2.2), 0.0, 1.8) * 0.11
    verdigris_mottle = fft_noise(n, 2.35, 204) * 0.095
    h = 0.54 + 0.11 * brush_x + 0.045 * brush_y + 0.075 * ang_noise + verdigris_mottle - pits
    h = np.clip(h, 0.0, 1.0)
    Image.fromarray((h * 255).astype(np.uint8)).save(path)


def make_wax_height(path: Path, n: int = 1024) -> None:
    """Organic molten Venetian sealing wax with resinous swirls, glossy pools and micro-bubbles."""
    swirl = fft_noise(n, 2.35, 301) * 0.15
    mid = fft_noise(n, 1.45, 302) * 0.068
    bubbles = np.clip(tiled_specks(n, 303, count=140, max_r=2.0), 0.0, 1.4) * 0.072
    h = 0.54 + swirl + mid - bubbles
    h = np.clip(h, 0.0, 1.0)
    Image.fromarray((h * 255).astype(np.uint8)).save(path)


def make_morocco_leather_height(path: Path, n: int = 1024) -> None:
    """Hand-grained 17th-century crimson Moroccan bookbinding leather: tight cellular
    pebble dimples, fine leather crease veins, and burnished crowns."""
    rng = np.random.default_rng(401)
    # Seamless cellular pebble Voronoi-like heightfield via jittered grid
    cells = 64
    step = n / cells
    pts_y = (np.arange(cells)[:, None] + rng.uniform(0.18, 0.82, (cells, cells))) * step
    pts_x = (np.arange(cells)[None, :] + rng.uniform(0.18, 0.82, (cells, cells))) * step
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float64)
    cy = np.floor(yy / step).astype(int)
    cx = np.floor(xx / step).astype(int)
    d1 = np.full((n, n), 1e9)
    d2 = np.full((n, n), 1e9)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            ny = (cy + dy) % cells
            nx = (cx + dx) % cells
            py = pts_y[ny, nx] + (cy + dy - ny) * step
            px = pts_x[ny, nx] + (cx + dx - nx) * step
            dist = np.hypot(yy - py, xx - px)
            closer = dist < d1
            d2 = np.where(closer, d1, np.minimum(d2, dist))
            d1 = np.where(closer, dist, d1)
    # Pebble domes high in center, dark creases along cell edges
    edge = np.clip((d2 - d1) / (step * 0.42), 0.0, 1.0)
    pebble = np.sqrt(edge) * 0.34
    broad = fft_noise(n, 2.2, 402) * 0.11
    fine = fft_noise(n, 1.1, 403) * 0.045
    h = 0.34 + pebble + broad + fine
    h = np.clip(h, 0.0, 1.0)
    Image.fromarray((h * 255).astype(np.uint8)).save(path)


def make_ink_slate_height(path: Path, n: int = 1024) -> None:
    """Rich weathered oak-gall charcoal / dark maritime folio slate texture."""
    broad = fft_noise(n, 2.15, 501) * 0.11
    tooth = fft_noise(n, 0.90, 502) * 0.075
    fibers = tiled_fibers(n, 503, count=1800, length=46.0) * 0.065
    h = 0.50 + broad + tooth + fibers
    h = np.clip(h, 0.0, 1.0)
    Image.fromarray((h * 255).astype(np.uint8)).save(path)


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

    subprocess.run([MC, "new", "pbr", str(sbs_path), "--size", "512", "--name", name], check=True, capture_output=True)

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
                    "highlight": [1.0, 0.97, 0.90, 0.28],
                    "shadow": [0.20, 0.13, 0.06, 0.22],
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
                "params": {"intensity": 1.8, "opengl": True},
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

    subprocess.run([MC, "publish", str(sbs_path), str(mcmat_path), "--graph", "0"], check=True, capture_output=True)
    with tempfile.TemporaryDirectory() as tmp:
        tmp_dir = Path(tmp)
        subprocess.run([MC, "export", str(mcmat_path), str(tmp_dir), "--format", "png", "--size", "512"], check=True, capture_output=True)
        base_png = next((p for p in tmp_dir.glob("*.png") if "basecolor" in p.name.lower() or "base" in p.name.lower()), None)
        if base_png is None:
            raise RuntimeError(f"No basecolor output exported for {name}: {list(tmp_dir.glob('*'))}")
        final_out.parent.mkdir(parents=True, exist_ok=True)
        lc_cmd = [LC, "render", str(base_png), "-o", str(final_out), "--size", "512", "--quality", "100"]
        for s in lc_sets:
            lc_cmd += ["--set", s]
        subprocess.run(lc_cmd, check=True, capture_output=True)
    shutil.rmtree(MAT_DIR / "resources", ignore_errors=True)
    print(f"MaterialCraft + LightCraft built {name} -> {final_out} ({final_out.stat().st_size} bytes)")


def main() -> None:
    MAT_DIR.mkdir(parents=True, exist_ok=True)
    UI_OUT.mkdir(parents=True, exist_ok=True)

    laid_h = MAT_DIR / "_tmp_laid_paper_height.png"
    brass_h = MAT_DIR / "_tmp_antique_brass_height.png"
    wax_h = MAT_DIR / "_tmp_sealing_wax_height.png"
    leather_h = MAT_DIR / "_tmp_morocco_leather_height.png"
    slate_h = MAT_DIR / "_tmp_ink_slate_height.png"
    temps = [laid_h, brass_h, wax_h, leather_h, slate_h]

    try:
        make_laid_paper_height(laid_h)
        make_brass_height(brass_h)
        make_wax_height(wax_h)
        make_morocco_leather_height(leather_h)
        make_ink_slate_height(slate_h)

        build_material(
            "laid_paper",
            laid_h,
            stops=[
                (0.00, "#BE9E72"),
                (0.22, "#D7BE94"),
                (0.48, "#EAD8B6"),
                (0.76, "#F4E7CA"),
                (1.00, "#FCF4E1"),
            ],
            emboss_intensity=0.72,
            emboss_angle=0.375,
            rough_low=0.72,
            rough_high=0.95,
            lc_sets=[
                "light.exposure=-0.02",
                "light.contrast=10",
                "light.highlights=-6",
                "light.shadows=6",
                "effects.clarity=12",
                "effects.texture=10",
                "grain.amount=5",
                "grain.size=1.0",
                "grain.roughness=55",
            ],
            final_out=UI_OUT / "laid_paper.png",
        )

        build_material(
            "antique_brass",
            brass_h,
            stops=[
                (0.00, "#3A2610"),
                (0.24, "#6F4E20"),
                (0.52, "#A97F38"),
                (0.78, "#D4AE5E"),
                (1.00, "#F0DA98"),
            ],
            emboss_intensity=0.95,
            emboss_angle=0.36,
            rough_low=0.18,
            rough_high=0.56,
            lc_sets=[
                "light.exposure=-0.02",
                "light.contrast=14",
                "light.highlights=4",
                "light.shadows=4",
                "effects.clarity=14",
                "effects.texture=10",
                "grain.amount=3",
                "grain.size=0.9",
                "grain.roughness=48",
            ],
            final_out=MAT_DIR / "brass-graded.png",
        )

        build_material(
            "sealing_wax",
            wax_h,
            stops=[
                (0.00, "#380705"),
                (0.25, "#66120C"),
                (0.54, "#941F15"),
                (0.82, "#B83020"),
                (1.00, "#D24630"),
            ],
            emboss_intensity=0.55,
            emboss_angle=0.375,
            rough_low=0.16,
            rough_high=0.38,
            lc_sets=[
                "light.exposure=-0.08",
                "light.contrast=14",
                "light.highlights=4",
                "light.shadows=-6",
                "effects.clarity=10",
                "effects.texture=5",
                "grain.amount=2",
                "grain.size=0.9",
                "grain.roughness=45",
            ],
            final_out=MAT_DIR / "wax-graded.png",
        )

        build_material(
            "morocco_leather",
            leather_h,
            stops=[
                (0.00, "#360A08"),
                (0.28, "#5F1611"),
                (0.58, "#8A241A"),
                (0.84, "#A73425"),
                (1.00, "#BD4531"),
            ],
            emboss_intensity=0.88,
            emboss_angle=0.375,
            rough_low=0.32,
            rough_high=0.68,
            lc_sets=[
                "light.exposure=-0.06",
                "light.contrast=14",
                "light.highlights=2",
                "light.shadows=-4",
                "effects.clarity=14",
                "effects.texture=12",
                "grain.amount=3",
                "grain.size=0.9",
                "grain.roughness=50",
            ],
            final_out=MAT_DIR / "crimson-leather-graded.png",
        )

        build_material(
            "ink_slate",
            slate_h,
            stops=[
                (0.00, "#140E09"),
                (0.34, "#211710"),
                (0.68, "#302218"),
                (1.00, "#413022"),
            ],
            emboss_intensity=0.52,
            emboss_angle=0.375,
            rough_low=0.65,
            rough_high=0.90,
            lc_sets=[
                "light.exposure=-0.16",
                "light.contrast=10",
                "effects.clarity=8",
                "effects.texture=6",
                "grain.amount=3",
                "grain.size=1.0",
                "grain.roughness=50",
            ],
            final_out=MAT_DIR / "ink-slate-graded.png",
        )
    finally:
        for p in temps:
            p.unlink(missing_ok=True)
        shutil.rmtree(MAT_DIR / "resources", ignore_errors=True)


if __name__ == "__main__":
    main()
