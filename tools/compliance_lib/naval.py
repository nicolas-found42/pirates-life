"""Run executable naval compliance scenarios against the shipped simulation and data."""

import json
import subprocess
import tempfile
from pathlib import Path

import build_cache


def observe(root: Path, output: Path):
    root = root.resolve()
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="naval-", dir=output) as temporary:
        work = Path(temporary).resolve()
        assembly = build_cache.ensure_built(
            root,
            "naval",
            "tests/NavalCompliance/NavalCompliance.csproj",
            output=work,
        )
        results = work / "findings.json"
        subprocess.run(
            ["dotnet", str(assembly), str(root / "game/data"), str(results)],
            cwd=root,
            check=True,
        )
        observations = json.loads(results.read_text(encoding="utf-8"))
        if not isinstance(observations, list) or not observations:
            raise ValueError("the naval simulation produced no observations")
        ids = [observation["id"] for observation in observations]
        if len(ids) != len(set(ids)):
            raise ValueError("duplicate naval simulation observation IDs")
        return observations
