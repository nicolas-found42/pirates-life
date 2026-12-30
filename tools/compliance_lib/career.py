"""Headless career gameplay observations from the shipping simulation and data."""

import json
import subprocess
import tempfile
from pathlib import Path

_PROJECT = Path("tests/CareerCompliance/CareerCompliance.csproj")


def observe(root: Path, output: Path):
    """Run deterministic career fixtures covering port rules and persistence."""
    return _run(root, output, "fast")


def extended(root: Path, output: Path):
    """Play whole careers through automatic retirement with the test bot."""
    return _run(root, output, "nightly")


def _run(root: Path, output: Path, mode: str):
    root = root.resolve(strict=True)
    scratch = Path(tempfile.mkdtemp(prefix=f"career-{mode}-", dir=output.resolve(strict=True)))
    artifacts = scratch / "dotnet"
    subprocess.run(
        [
            "dotnet",
            "build",
            str(_PROJECT),
            "-c",
            "Release",
            "--nologo",
            "-v",
            "quiet",
            "--artifacts-path",
            str(artifacts),
        ],
        cwd=root,
        capture_output=True,
        text=True,
        check=True,
    )
    executable = artifacts / "bin" / "CareerCompliance" / "release" / "OnTheAccount.Tests.dll"
    result = scratch / "observations.json"
    subprocess.run(["dotnet", str(executable), mode, str(result)], cwd=root, check=True, timeout=900)
    observations = json.loads(result.read_text(encoding="utf-8"))
    if not isinstance(observations, list) or not observations:
        raise ValueError(f"Missing career observations in {result}")
    ids = [observation["id"] for observation in observations]
    if len(set(ids)) != len(ids):
        raise ValueError(f"Duplicate career observation IDs in {result}")
    return observations
