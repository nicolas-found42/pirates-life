"""Run executable naval compliance scenarios against the shipped simulation and data."""

import json
import subprocess
import tempfile
from pathlib import Path


def observe(root: Path, output: Path):
    root = root.resolve()
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="naval-", dir=output) as temporary:
        work = Path(temporary).resolve()
        project = root / "tests/NavalCompliance/NavalCompliance.csproj"
        build = subprocess.run(
            [
                "dotnet",
                "build",
                str(project),
                "--configuration",
                "Release",
                "--artifacts-path",
                str(work / "artifacts"),
                "--output",
                str(work / "bin"),
                "--nologo",
                "--verbosity",
                "quiet",
            ],
            cwd=root,
            capture_output=True,
            text=True,
        )
        if build.returncode:
            raise RuntimeError(f"naval probe build failed\n{build.stdout}{build.stderr}")
        results = work / "findings.json"
        subprocess.run(
            ["dotnet", str(work / "bin/OnTheAccount.Tests.dll"), str(root / "game/data"), str(results)],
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
