"""Run direct gameplay probes for supporting audit observations."""

import json
import subprocess
from pathlib import Path

import build_cache


def observe(root: Path, output: Path):
    result = output / "support-results.json"
    fixtures = root / "compliance/reference/ships.json"
    assembly = build_cache.ensure_built(
        root,
        "support",
        "tests/SupportCompliance/SupportCompliance.csproj",
        output=output,
        extra_files=("tests/OnTheAccount.Tests/GameData.cs",),
        copy_game_data=True,
    )
    subprocess.run(
        ["dotnet", str(assembly), str(fixtures), str(result)],
        cwd=root,
        check=True,
    )
    observations = json.loads(result.read_text(encoding="utf-8"))
    if not isinstance(observations, list) or not observations:
        raise ValueError("Support probe produced no observations.")
    ids = [entry["id"] for entry in observations]
    if len(set(ids)) != len(ids):
        raise ValueError("Support probe emitted duplicate IDs.")
    yield from observations
