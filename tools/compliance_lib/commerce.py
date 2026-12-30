"""Run the deterministic commerce, equipment, and story simulation probes."""

import json
import subprocess
from pathlib import Path

import build_cache


def observe(root: Path, output: Path):
    result = output / "commerce-results.json"
    fixtures = root / "compliance/reference/equipment.json"
    assembly = build_cache.ensure_built(
        root,
        "commerce",
        "tests/CommerceCompliance/CommerceCompliance.csproj",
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
        raise ValueError("Commerce probe produced no observations.")
    ids = [entry["id"] for entry in observations]
    if len(set(ids)) != len(ids):
        raise ValueError("Commerce probe emitted duplicate IDs.")
    yield from observations
