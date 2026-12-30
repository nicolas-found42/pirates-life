"""Run the deterministic commerce, equipment, and story simulation probes."""

import json
import subprocess
from pathlib import Path


def observe(root: Path, output: Path):
    build = output / "commerce-build"
    result = output / "commerce-results.json"
    project = root / "tests/CommerceCompliance/CommerceCompliance.csproj"
    fixtures = root / "compliance/reference/equipment.json"
    subprocess.run(
        [
            "dotnet",
            "build",
            str(project),
            "-c",
            "Release",
            "--artifacts-path",
            str(build),
            "--nologo",
        ],
        cwd=root,
        capture_output=True,
        text=True,
        check=True,
    )
    assembly = build / "bin/CommerceCompliance/release/OnTheAccount.Tests.dll"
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
