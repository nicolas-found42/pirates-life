#!/usr/bin/env python3
"""Rebuild every UI art asset, FigCraft mock-up and DesignCraft field guide
from the Storytold Craft suite (https://github.com/storytold).

    python3 tools/ui/build.py
"""
from __future__ import annotations

import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]


def run(cmd: list[str]) -> None:
    print("+", " ".join(cmd), flush=True)
    subprocess.run(cmd, cwd=ROOT, check=True)


def main() -> None:
    py = sys.executable
    run([py, str(HERE / "materials.py")])
    run([py, str(HERE / "binnacle_cad.py")])
    run([py, str(HERE / "vectors.py")])
    run([py, str(HERE / "raster_craft.py")])
    run([py, str(HERE / "mockups.py")])

    designcraft = shutil.which("designcraft-cli") or "/tmp/storytold-cli/designcraft-cli"
    with tempfile.NamedTemporaryFile(suffix=".json", delete=False) as tf:
        fg_json = Path(tf.name)
    try:
        run([py, str(HERE / "field_guide.py"), str(fg_json)])
        run([
            designcraft, "script", str(fg_json),
            "--save", str(ROOT / "docs/design/ui/field-guide.designcraft"),
            "--export", str(ROOT / "docs/design/ui/field-guide.pdf"),
        ])
    finally:
        fg_json.unlink(missing_ok=True)


if __name__ == "__main__":
    main()
