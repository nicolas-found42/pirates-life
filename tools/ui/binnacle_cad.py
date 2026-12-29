#!/usr/bin/env python3
"""Draft the precision 360-degree navigator's binnacle bezel with Storytold's CADCraft.

Produces:
  - docs/design/ui/sources/cad/binnacle_bezel.dxf (editable CAD drawing)
  - docs/design/ui/sources/cad/binnacle_bezel.svg (exact orthographic vector draft)
  - docs/design/ui/sources/cad/binnacle_bezel_draft.png (reference CAD render)

The exact geometric rings, degree graduations, cardinal lugs, and recessed brass
screw heads feed directly into PhotoCraft for bevel, brass material, and glass compositing.
"""
from __future__ import annotations

import json
import math
import os
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CAD_DIR = ROOT / "docs" / "design" / "ui" / "sources" / "cad"
CC = os.environ.get("CADCRAFT_CLI") or shutil.which("cadcraft-cli")
if not CC:
    raise SystemExit("cadcraft-cli not found on PATH")


def run_cad() -> None:
    CAD_DIR.mkdir(parents=True, exist_ok=True)
    dxf_out = CAD_DIR / "binnacle_bezel.dxf"
    svg_out = CAD_DIR / "binnacle_bezel.svg"
    png_out = CAD_DIR / "binnacle_bezel_draft.png"

    cmds: list[str] = ["--metric"]

    def cmd(name: str, params: dict) -> None:
        cmds.extend(["--cmd", f"{name} {json.dumps(params, separators=(',', ':'))}"])

    # Concentric binnacle housing circles (millimetres; 240mm outer diameter)
    for r in (112.0, 108.5, 100.0, 96.5, 92.0, 88.5, 82.0):
        cmd("circle", {"center": [0, 0], "radius": r})

    # 72 precision 5-degree graduations on the brass chapter ring (R 88.5..96.5)
    for deg in range(0, 360, 5):
        rad = math.radians(90 - deg)
        if deg % 90 == 0:
            r0, r1 = 83.0, 99.5
        elif deg % 45 == 0:
            r0, r1 = 85.0, 96.5
        elif deg % 15 == 0:
            r0, r1 = 87.5, 95.8
        else:
            r0, r1 = 90.0, 95.0
        p0 = [round(r0 * math.cos(rad), 4), round(r0 * math.sin(rad), 4)]
        p1 = [round(r1 * math.cos(rad), 4), round(r1 * math.sin(rad), 4)]
        cmd("line", {"points": [p0, p1]})

    # 4 Cardinal notched brass lugs at N/E/S/W on outer flange
    for deg in (0, 90, 180, 270):
        rad = math.radians(90 - deg)
        nx, ny = math.cos(rad), math.sin(rad)
        tx, ty = -ny, nx
        pts = [
            [round(nx * 100.5 + tx * 6.5, 4), round(ny * 100.5 + ty * 6.5, 4)],
            [round(nx * 116.0 + tx * 4.0, 4), round(ny * 116.0 + ty * 4.0, 4)],
            [round(nx * 116.0 - tx * 4.0, 4), round(ny * 116.0 - ty * 4.0, 4)],
            [round(nx * 100.5 - tx * 6.5, 4), round(ny * 100.5 - ty * 6.5, 4)],
        ]
        cmd("line", {"points": pts, "closed": True})
        # Inner jewel sight index triangle at cardinal points
        tip = [round(nx * 83.5, 4), round(ny * 83.5, 4)]
        bl = [round(nx * 89.2 + tx * 2.8, 4), round(ny * 89.2 + ty * 2.8, 4)]
        br = [round(nx * 89.2 - tx * 2.8, 4), round(ny * 89.2 - ty * 2.8, 4)]
        cmd("line", {"points": [tip, bl, br], "closed": True})

    # 4 Slotted brass deck-mounting screws at intercardinals (45, 135, 225, 315)
    for idx, deg in enumerate((45, 135, 225, 315)):
        rad = math.radians(90 - deg)
        cx, cy = round(104.2 * math.cos(rad), 4), round(104.2 * math.sin(rad), 4)
        cmd("circle", {"center": [cx, cy], "radius": 3.4})
        cmd("circle", {"center": [cx, cy], "radius": 2.4})
        # Realistic slightly varied slot angles as hand-tightened screws have
        slot_ang = math.radians(deg + [18, -27, 42, -11][idx])
        sx, sy = math.cos(slot_ang) * 2.2, math.sin(slot_ang) * 2.2
        cmd("line", {"points": [[round(cx - sx, 4), round(cy - sy, 4)], [round(cx + sx, 4), round(cy + sy, 4)]]})

    cmds.extend([
        "--window=-122,-122,122,122",
        "--save", str(dxf_out),
        "--export", str(svg_out),
    ])

    res = subprocess.run([CC, "run", *cmds], capture_output=True, text=True)
    if res.returncode != 0:
        print(res.stdout[-1200:])
        print(res.stderr[-1200:])
        raise SystemExit("cadcraft-cli failed")

    # Also convert DXF -> PNG draft proof
    res2 = subprocess.run(
        [CC, "convert", "--window=-122,-122,122,122", str(dxf_out), str(png_out)],
        capture_output=True,
        text=True,
    )
    if res2.returncode != 0:
        print(res2.stdout[-800:])
        print(res2.stderr[-800:])
        raise SystemExit("cadcraft-cli png export failed")

    print(f"CADCraft drafted binnacle -> {dxf_out.name}, {svg_out.name}, {png_out.name}")


if __name__ == "__main__":
    run_cad()
