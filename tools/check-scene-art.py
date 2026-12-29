#!/usr/bin/env python3
"""Fail when scene illustration paths in product code are absent or empty."""

import re
import sys
from pathlib import Path

SCENE = re.compile(r'"(?:res://art/)?(scenes/[^"\n]+\.(?:jpg|jpeg|png|webp))"', re.IGNORECASE)
# PictureOf(Nation) bypasses Word for the Dutch, whose sheet uses chart_paper.
# Keep the single computed path covered alongside the literal paths.
COMPUTED = {
    "scenes/port_{Word(nation)}.jpg": [
        f"scenes/port_{word}.jpg" for word in ("english", "french", "spanish", "pirate")
    ],
}


def main():
    root = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path(__file__).resolve().parents[1]
    art = root / "game/art"
    available = {
        p.relative_to(art).as_posix()
        for p in (art / "scenes").rglob("*")
        if p.is_file() and p.stat().st_size > 0
    }
    checked = set()
    failures = []
    for directory in ("game/scripts", "src"):
        for code in sorted((root / directory).rglob("*.cs")):
            if any(part in {"obj", "bin", ".godot"} for part in code.parts):
                continue
            for nr, line in enumerate(code.read_text(encoding="utf-8-sig").splitlines(), 1):
                if line.lstrip().startswith("//"):
                    continue
                for match in SCENE.finditer(line):
                    picture = match[1]
                    if "{" in picture and picture not in COMPUTED:
                        failures.append(f"{code.relative_to(root)}:{nr}: enumerate scene variants for {picture}")
                        continue
                    for path in COMPUTED.get(picture, [picture]):
                        checked.add(path)
                        if path not in available:
                            failures.append(f"{code.relative_to(root)}:{nr}: missing or empty game/art/{path}")
    if not checked:
        failures.append("No scene references found. Run from a checkout with game/scripts and src.")
    if failures:
        print("\n".join(failures), file=sys.stderr)
        return 1
    print(f"Checked {len(checked)} distinct scene illustration paths.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
