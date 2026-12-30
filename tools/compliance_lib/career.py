"""Headless career gameplay observations from the shipping simulation and data."""

import json
import subprocess
import tempfile
from pathlib import Path

import build_cache

_PROJECT = "tests/CareerCompliance/CareerCompliance.csproj"


def observe(root: Path, output: Path):
    """Run deterministic career fixtures covering port rules and persistence."""
    return _run(root, output, "fast")


def extended(root: Path, output: Path):
    """Play whole careers through automatic retirement with the test bot."""
    return _run(root, output, "nightly")


def _run(root: Path, output: Path, mode: str):
    root = root.resolve(strict=True)
    scratch = Path(tempfile.mkdtemp(prefix=f"career-{mode}-", dir=output.resolve(strict=True)))
    executable = build_cache.ensure_built(
        root,
        "career",
        _PROJECT,
        output=scratch,
        extra_files=(
            "tests/OnTheAccount.Tests/GameData.cs",
            "tests/OnTheAccount.Tests/CareerBots.cs",
        ),
        copy_game_data=True,
    )
    result = scratch / "observations.json"
    subprocess.run(["dotnet", str(executable), mode, str(result)], cwd=root, check=True, timeout=900)
    observations = json.loads(result.read_text(encoding="utf-8"))
    if not isinstance(observations, list) or not observations:
        raise ValueError(f"Missing career observations in {result}")
    ids = [observation["id"] for observation in observations]
    if len(set(ids)) != len(ids):
        raise ValueError(f"Duplicate career observation IDs in {result}")
    return observations
