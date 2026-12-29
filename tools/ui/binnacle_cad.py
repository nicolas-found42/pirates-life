#!/usr/bin/env python3
"""Draft a hyper-detailed 18th-century gimbaled brass ship's binnacle bezel in CADCraft.

Outputs:
  - docs/design/ui/sources/cad/binnacle_bezel.dxf
  - docs/design/ui/sources/cad/binnacle_bezel.svg
  - docs/design/ui/sources/cad/binnacle_bezel_draft.png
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
CC = os.environ.get("CADCRAFT_CLI") or shutil.which("cadcraft-cli") or "/opt/homebrew/bin/cadcraft-cli"


def main() -> None:
    CAD_DIR.mkdir(parents=True, exist_ok=True)
    dxf = CAD_DIR / "binnacle_bezel.dxf"
    svg = CAD_DIR / "binnacle_bezel.svg"
    png = CAD_DIR / "binnacle_bezel_draft.png"

    cmds: list[str] = ["--metric"]

    def cmd(name: str, params: dict) -> None:
        cmds.extend(["--cmd", f"{name} {json.dumps(params, separators=(',', ':'))}"])

    def seg(x0: float, y0: float, x1: float, y1: float) -> None:
        cmd("line", {"points": [[round(x0, 4), round(y0, 4)], [round(x1, 4), round(y1, 4)]]})

    # Concentric turned brass rings & chamfer channels (window -128..128 mm)
    for r in (112.0, 108.5, 104.0, 101.8, 93.0, 84.5, 81.2, 78.0):
        cmd("circle", {"center": [0, 0], "radius": r})

    # 72 radial knurl serrations around outer grip collar (R=104.6..111.4)
    for deg in range(0, 360, 5):
        if deg % 90 in (0, 5, 355):
            continue
        a = math.radians(deg)
        seg(104.6 * math.cos(a), 104.6 * math.sin(a), 111.4 * math.cos(a), 111.4 * math.sin(a))

    # 72 fine 5-deg ticks, 24 bold 15-deg ticks, 8 45-deg diamond index pointers
    for deg in range(0, 360, 5):
        a = math.radians(deg)
        if deg % 90 == 0:
            r0, r1 = 81.5, 102.0
        elif deg % 45 == 0:
            r0, r1 = 83.2, 101.5
        elif deg % 15 == 0:
            r0, r1 = 86.2, 101.2
        else:
            r0, r1 = 92.8, 100.8
        seg(r0 * math.cos(a), r0 * math.sin(a), r1 * math.cos(a), r1 * math.sin(a))
        if deg % 45 == 0 and deg % 90 != 0:
            perp = a + math.pi / 2.0
            cx, cy = 89.2 * math.cos(a), 89.2 * math.sin(a)
            pts = [
                (94.5 * math.cos(a), 94.5 * math.sin(a)),
                (cx + 3.2 * math.cos(perp), cy + 3.2 * math.sin(perp)),
                (83.8 * math.cos(a), 83.8 * math.sin(a)),
                (cx - 3.2 * math.cos(perp), cy - 3.2 * math.sin(perp)),
            ]
            for i in range(4):
                seg(pts[i][0], pts[i][1], pts[(i + 1) % 4][0], pts[(i + 1) % 4][1])

    # 4 heavy gimbal mounting lugs at N, E, S, W with recessed slotted brass screws
    for deg in (0, 90, 180, 270):
        a = math.radians(deg)
        perp = a + math.pi / 2.0
        for sign in (-1.0, 1.0):
            ax, ay = 109.5 * math.cos(a) + sign * 11.5 * math.cos(perp), 109.5 * math.sin(a) + sign * 11.5 * math.sin(perp)
            bx, by = 122.5 * math.cos(a) + sign * 7.5 * math.cos(perp), 122.5 * math.sin(a) + sign * 7.5 * math.sin(perp)
            seg(ax, ay, bx, by)
        seg(
            122.5 * math.cos(a) - 7.5 * math.cos(perp), 122.5 * math.sin(a) - 7.5 * math.sin(perp),
            122.5 * math.cos(a) + 7.5 * math.cos(perp), 122.5 * math.sin(a) + 7.5 * math.sin(perp),
        )
        sx, sy = 116.2 * math.cos(a), 116.2 * math.sin(a)
        cmd("circle", {"center": [round(sx, 4), round(sy, 4)], "radius": 4.1})
        cmd("circle", {"center": [round(sx, 4), round(sy, 4)], "radius": 2.7})
        sa = a + 0.55
        seg(sx - 2.6 * math.cos(sa), sy - 2.6 * math.sin(sa), sx + 2.6 * math.cos(sa), sy + 2.6 * math.sin(sa))

    # 8 recessed brass bezel rivets at 22.5° intervals
    for deg in (22.5, 67.5, 112.5, 157.5, 202.5, 247.5, 292.5, 337.5):
        a = math.radians(deg)
        cmd("circle", {"center": [round(107.8 * math.cos(a), 4), round(107.8 * math.sin(a), 4)], "radius": 2.2})

    # Inner cardinal engraved triangular pointers
    for deg in (0, 90, 180, 270):
        a = math.radians(deg)
        perp = a + math.pi / 2.0
        tx, ty = 79.0 * math.cos(a), 79.0 * math.sin(a)
        lx, ly = 87.5 * math.cos(a) - 4.4 * math.cos(perp), 87.5 * math.sin(a) - 4.4 * math.sin(perp)
        rx, ry = 87.5 * math.cos(a) + 4.4 * math.cos(perp), 87.5 * math.sin(a) + 4.4 * math.sin(perp)
        seg(lx, ly, tx, ty)
        seg(rx, ry, tx, ty)
        seg(lx, ly, rx, ry)

    cmds.extend([
        "--window=-128,-128,128,128",
        "--save", str(dxf),
        "--export", str(svg),
    ])
    res = subprocess.run([CC, "run", *cmds], capture_output=True, text=True)
    if res.returncode != 0:
        print(res.stdout[-800:], res.stderr[-800:])
        raise SystemExit("cadcraft-cli run failed")
    res2 = subprocess.run(
        [CC, "convert", "--window=-128,-128,128,128", str(dxf), str(png)],
        capture_output=True, text=True,
    )
    if res2.returncode != 0:
        print(res2.stdout[-800:], res2.stderr[-800:])
        raise SystemExit("cadcraft-cli convert failed")
    print(f"CADCraft drafted hyper-detailed binnacle -> {dxf.name}, {svg.name}, {png.name} ({png.stat().st_size} bytes)")


if __name__ == "__main__":
    main()
