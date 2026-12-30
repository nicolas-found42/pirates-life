"""Run the simulation's deterministic campaign and action probes."""

import json
import subprocess
from pathlib import Path

import build_cache


def observe(root: Path, output: Path):
    output.mkdir(parents=True, exist_ok=True)
    results = output / "actions.json"
    assembly = build_cache.ensure_built(
        root,
        "actions",
        "tests/ActionCompliance/ActionCompliance.csproj",
        output=output,
        extra_files=("tests/OnTheAccount.Tests/GameData.cs",),
        copy_game_data=True,
    )
    subprocess.run(
        ["dotnet", str(assembly), str(results)],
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
