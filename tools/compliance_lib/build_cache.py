"""Deterministic content-addressed build cache for .NET compliance probes."""

from __future__ import annotations

import fcntl
import functools
import hashlib
import os
import shutil
import subprocess
import sys
import tempfile
from contextlib import contextmanager
from pathlib import Path

ROOT_BUILD_FILES = (
    "global.json",
    "Directory.Build.props",
    "Directory.Build.targets",
    "Directory.Packages.props",
)
PROJECT_SUFFIXES = {".cs", ".csproj", ".props", ".targets"}
SKIP_DIRS = {"bin", "obj", ".git", ".godot", "TestResults"}
MAX_ENTRIES_PER_SUITE = 5


@functools.lru_cache(maxsize=1)
def dotnet_version() -> str:
    result = subprocess.run(
        ["dotnet", "--version"],
        capture_output=True,
        text=True,
        check=True,
    )
    return result.stdout.strip()


def _iter_tree_files(base: Path, *, suffixes: set[str] | None = None) -> list[Path]:
    if not base.exists():
        return []
    found: list[Path] = []
    for current, dirs, files in os.walk(base):
        dirs[:] = sorted(d for d in dirs if d not in SKIP_DIRS)
        current_path = Path(current)
        for name in sorted(files):
            path = current_path / name
            if suffixes is None or path.suffix.lower() in suffixes:
                found.append(path)
    return found


def compute_input_hash(
    root: Path,
    suite_key: str,
    project_relpath: str,
    *,
    configuration: str = "Release",
    extra_files: tuple[str, ...] = (),
    copy_game_data: bool = False,
    extra_digest_data: str = "",
) -> str:
    """Hash every source, build file, copied data file, and toolchain parameter."""
    root = root.resolve()
    hasher = hashlib.sha256()
    header = (
        f"v1\0{suite_key}\0{project_relpath}\0{configuration}\0"
        f"{sys.platform}\0{dotnet_version()}\0"
    )
    hasher.update(header.encode("utf-8"))
    if extra_digest_data:
        hasher.update(b"EXTRA\0")
        hasher.update(extra_digest_data.encode("utf-8"))
        hasher.update(b"\0")

    paths: list[Path] = []
    for rel in ROOT_BUILD_FILES:
        candidate = root / rel
        if candidate.is_file():
            paths.append(candidate)

    paths.extend(_iter_tree_files(root / "src/OnTheAccount.Sim", suffixes=PROJECT_SUFFIXES))

    project_path = root / project_relpath
    if project_path.exists():
        project_dir = project_path.parent if project_path.is_file() else project_path
        paths.extend(_iter_tree_files(project_dir, suffixes=PROJECT_SUFFIXES))

    for rel in extra_files:
        candidate = root / rel
        if candidate.is_dir():
            paths.extend(_iter_tree_files(candidate))
        elif candidate.is_file():
            paths.append(candidate)

    if copy_game_data:
        paths.extend(_iter_tree_files(root / "game/data", suffixes={".json"}))

    seen: set[str] = set()
    for path in sorted(paths, key=lambda p: p.relative_to(root).as_posix()):
        rel = path.relative_to(root).as_posix()
        if rel in seen:
            continue
        seen.add(rel)
        hasher.update(rel.encode("utf-8"))
        hasher.update(b"\0")
        hasher.update(hashlib.sha256(path.read_bytes()).hexdigest().encode("ascii"))
        hasher.update(b"\n")

    return hasher.hexdigest()


def cache_root_for(root: Path) -> Path | None:
    """Return a safe persistent cache root, or None when cold/isolated builds are requested."""
    if os.environ.get("COMPLIANCE_FORCE_COLD") == "1" or os.environ.get("COMPLIANCE_NO_BUILD_CACHE") == "1":
        return None
    override = os.environ.get("COMPLIANCE_BUILD_CACHE")
    if override:
        return Path(override).resolve()
    if (root / ".git").exists():
        return (root / "TestResults" / ".build-cache").resolve()
    return None


@contextmanager
def _suite_lock(cache_root: Path, suite_key: str):
    lock_dir = cache_root / "locks"
    lock_dir.mkdir(parents=True, exist_ok=True)
    lock_path = lock_dir / f"{suite_key}.lock"
    with lock_path.open("w", encoding="utf-8") as handle:
        fcntl.flock(handle.fileno(), fcntl.LOCK_EX)
        try:
            yield
        finally:
            fcntl.flock(handle.fileno(), fcntl.LOCK_UN)


def _prune_old_entries(bins_dir: Path, suite_key: str, keep: Path) -> None:
    prefix = f"{suite_key}-"
    candidates = [
        p for p in bins_dir.iterdir()
        if p.is_dir() and p.name.startswith(prefix) and not p.name.endswith(".tmp") and p != keep
    ]
    candidates.sort(key=lambda p: p.stat().st_mtime, reverse=True)
    for stale in candidates[MAX_ENTRIES_PER_SUITE - 1 :]:
        shutil.rmtree(stale, ignore_errors=True)


def _entry_ready(entry_dir: Path, assembly_name: str, input_hash: str) -> Path | None:
    marker = entry_dir / ".ready"
    assembly = entry_dir / assembly_name
    if marker.is_file() and assembly.is_file():
        try:
            if marker.read_text(encoding="utf-8").strip() == input_hash:
                return assembly
        except OSError:
            return None
    return None


def _run_dotnet_build(root: Path, project: Path, artifacts: Path, configuration: str) -> None:
    result = subprocess.run(
        [
            "dotnet",
            "build",
            str(project),
            "-c",
            configuration,
            "--artifacts-path",
            str(artifacts),
            "--nologo",
            "-v",
            "quiet",
        ],
        cwd=root,
        capture_output=True,
        text=True,
    )
    if result.returncode != 0:
        raise RuntimeError(
            f"dotnet build failed for {project.name} (exit {result.returncode})\n"
            f"{result.stdout}{result.stderr}"
        )


def _sync_game_data(root: Path, destination: Path) -> None:
    data_dst = destination / "data"
    if data_dst.exists():
        shutil.rmtree(data_dst)
    data_src = root / "game/data"
    if data_src.is_dir():
        shutil.copytree(data_src, data_dst)


def ensure_built(
    root: Path,
    suite_key: str,
    project_relpath: str,
    *,
    output: Path,
    assembly_name: str = "OnTheAccount.Tests.dll",
    configuration: str = "Release",
    extra_files: tuple[str, ...] = (),
    copy_game_data: bool = False,
    extra_digest_data: str = "",
    project_generator=None,
) -> Path:
    """Build or reuse a verified content-addressed .NET probe binary."""
    root = root.resolve()
    output = output.resolve()
    cache_root = cache_root_for(root)
    input_hash = compute_input_hash(
        root,
        suite_key,
        project_relpath,
        configuration=configuration,
        extra_files=extra_files,
        copy_game_data=copy_game_data,
        extra_digest_data=extra_digest_data,
    )

    if cache_root is not None:
        bins_dir = cache_root / "bins"
        entry_dir = bins_dir / f"{suite_key}-{input_hash[:24]}"
        ready = _entry_ready(entry_dir, assembly_name, input_hash)
        if ready is not None:
            return ready

        with _suite_lock(cache_root, suite_key):
            ready = _entry_ready(entry_dir, assembly_name, input_hash)
            if ready is not None:
                return ready

            bins_dir.mkdir(parents=True, exist_ok=True)
            # Only share incremental MSBuild obj/ when building from a stable git checkout path;
            # isolated snapshots under /tmp use a local obj/ to avoid stale absolute ProjectReference paths.
            use_incremental = (root / ".git").exists() and project_generator is None
            artifacts = (
                cache_root / "msbuild" / suite_key
                if use_incremental
                else output / f"{suite_key}-build"
            )
            bin_src = _build_into(
                root,
                project_relpath,
                artifacts,
                configuration,
                output,
                project_generator,
            )
            stage_dir = Path(tempfile.mkdtemp(prefix=f"{suite_key}-", suffix=".tmp", dir=bins_dir))
            try:
                shutil.copytree(bin_src, stage_dir, dirs_exist_ok=True)
                if copy_game_data:
                    _sync_game_data(root, stage_dir)
                (stage_dir / ".ready").write_text(input_hash + "\n", encoding="utf-8")
                if entry_dir.exists():
                    shutil.rmtree(entry_dir, ignore_errors=True)
                os.replace(stage_dir, entry_dir)
            except BaseException:
                shutil.rmtree(stage_dir, ignore_errors=True)
                raise
            _prune_old_entries(bins_dir, suite_key, entry_dir)
            assembly = entry_dir / assembly_name
            if not assembly.is_file():
                raise FileNotFoundError(f"Expected compiled probe at {assembly}")
            return assembly

    artifacts = output / f"{suite_key}-build"
    bin_src = _build_into(
        root,
        project_relpath,
        artifacts,
        configuration,
        output,
        project_generator,
    )
    if copy_game_data:
        _sync_game_data(root, bin_src)
    assembly = bin_src / assembly_name
    if not assembly.is_file():
        raise FileNotFoundError(f"Expected compiled probe at {assembly}")
    return assembly


def _build_into(
    root: Path,
    project_relpath: str,
    artifacts: Path,
    configuration: str,
    output: Path,
    project_generator,
) -> Path:
    if project_generator is not None:
        gen_dir = Path(tempfile.mkdtemp(prefix="gen-probe-", dir=output))
        try:
            project = project_generator(gen_dir)
            _run_dotnet_build(root, project, artifacts, configuration)
            project_name = project.stem
            return artifacts / "bin" / project_name / configuration.lower()
        finally:
            shutil.rmtree(gen_dir, ignore_errors=True)
    project = root / project_relpath
    if not project.is_file():
        raise FileNotFoundError(project)
    _run_dotnet_build(root, project, artifacts, configuration)
    return artifacts / "bin" / project.stem / configuration.lower()
