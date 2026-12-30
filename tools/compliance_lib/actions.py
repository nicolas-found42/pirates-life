"""Run the simulation's deterministic campaign and action probes."""

import json
import subprocess
from pathlib import Path


def observe(root: Path, output: Path):
    output.mkdir(parents=True, exist_ok=True)
    results = output / "actions.json"
    project = root / "tests/ActionCompliance/ActionCompliance.csproj"
    if not project.is_file():
        raise FileNotFoundError(project)
    subprocess.run(
        [
            "dotnet",
            "run",
            "--project",
            str(project),
            "--configuration",
            "Release",
            "--artifacts-path",
            str(output / "action-build"),
            "--",
            str(results),
        ],
        cwd=root,
        check=True,
    )
    rows = json.loads(results.read_text(encoding="utf-8"))
    if not isinstance(rows, list) or not rows:
        raise ValueError("Action compliance produced no observations.")
    identifiers = [row["id"] for row in rows]
    if len(identifiers) != len(set(identifiers)):
        raise ValueError("Action compliance produced duplicate observation IDs.")
    return rows
