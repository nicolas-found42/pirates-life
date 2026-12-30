"""Run compliance checks on isolated Git snapshots."""

from __future__ import annotations

import os
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import time
from collections import defaultdict
from contextlib import contextmanager
from pathlib import Path, PurePosixPath
from typing import Iterator

BASELINE = "86862d143146b3b0b8d92aa85747cea24333d62d"
RUNNER = Path("tools/compliance")
LOCKS = Path("compliance/locks")
LOCAL_REPORTS = Path("TestResults/compliance")
OBJECT_ID = re.compile(r"(?:[0-9a-f]{40}|[0-9a-f]{64})")


def _git(
    root: Path, *args: str, capture: bool = True, allowed: tuple[int, ...] = (0,)
) -> subprocess.CompletedProcess:
    result = subprocess.run(
        ["git", *args],
        cwd=root,
        env={**os.environ, "GIT_NO_REPLACE_OBJECTS": "1"},
        stdout=subprocess.PIPE if capture else None,
        stderr=subprocess.PIPE,
    )
    if result.returncode not in allowed:
        detail = result.stderr.decode(errors="replace").strip()
        raise RuntimeError(f"git {args[0]} failed: {detail or result.returncode}")
    return result


def _text(root: Path, *args: str) -> str:
    return os.fsdecode(_git(root, *args).stdout).rstrip("\n")


def _commit(root: Path, revision: str) -> str:
    return _text(root, "rev-parse", "--verify", "--end-of-options", f"{revision}^{{commit}}")


def _optional_commit(root: Path, revision: str) -> str | None:
    result = _git(
        root,
        "rev-parse",
        "--verify",
        "--quiet",
        "--end-of-options",
        f"{revision}^{{commit}}",
        allowed=(0, 1),
    )
    return result.stdout.decode().strip() or None


def _is_zero(revision: str) -> bool:
    return bool(OBJECT_ID.fullmatch(revision) and not revision.strip("0"))


def install(root: Path) -> None:
    """Enable repository hooks without replacing a different hook configuration."""
    for name in ("pre-commit", "pre-push"):
        hook = root / ".githooks" / name
        if not hook.is_file() or not os.access(hook, os.X_OK):
            raise RuntimeError(f"Missing or non-executable hook: {hook}")

    current = _git(
        root,
        "config",
        "--path",
        "--get",
        "core.hooksPath",
        allowed=(0, 1),
    )
    if current.returncode == 0:
        configured = os.fsdecode(current.stdout).rstrip("\n")
        if (root / configured).resolve() != (root / ".githooks").resolve():
            raise RuntimeError(
                f"Existing core.hooksPath is {configured!r}. Migrate those hooks before installing."
            )
        print("Compliance hooks are already enabled.", flush=True)
        return

    default = Path(_text(root, "rev-parse", "--path-format=absolute", "--git-path", "hooks"))
    if default.exists():
        hooks = sorted(hook.name for hook in default.iterdir() if not hook.name.endswith(".sample"))
        if hooks:
            raise RuntimeError(f"Existing Git hooks in {default}: {', '.join(hooks)}")
    _git(root, "config", "--local", "core.hooksPath", ".githooks")
    print("Enabled compliance hooks in .githooks.", flush=True)


def _verify_history(root: Path) -> None:
    if _text(root, "rev-parse", "--is-shallow-repository") == "true":
        raise RuntimeError("Compliance needs full Git history. Fetch full history before checking revisions.")
    if _optional_commit(root, BASELINE) != BASELINE:
        raise RuntimeError(f"Compliance baseline {BASELINE} is unavailable. Fetch the audit baseline.")


def _introduced(root: Path, before: str | None, tip: str) -> list[str]:
    exclusions = [f"^{BASELINE}"]
    if before and not _is_zero(before):
        old = _optional_commit(root, before)
        if old is None:
            raise RuntimeError(f"Previous revision {before} is unavailable. Fetch the destination and retry.")
        exclusions.append(f"^{old}")
    commits = _text(root, "rev-list", "--reverse", "--topo-order", tip, *exclusions).splitlines()
    if tip not in commits:
        # A previously uploaded commit can be promoted to the destination tip.
        # Skip it only when Git proves it falls within the audit baseline history.
        ancestor = _git(root, "merge-base", "--is-ancestor", tip, BASELINE, allowed=(0, 1))
        if ancestor.returncode == 1:
            commits.append(tip)
    return commits


def _unpack(archive: Path, destination: Path) -> set[str]:
    paths = set()
    with tarfile.open(archive) as source:
        for entry in source:
            name = PurePosixPath(entry.name)
            if name.is_absolute() or ".." in name.parts:
                raise RuntimeError(f"Unsafe snapshot member: {entry.name!r}")
            path = destination / name
            if not path.resolve().is_relative_to(destination):
                raise RuntimeError(f"Snapshot member escapes the snapshot: {entry.name!r}")
            if entry.isdir():
                path.mkdir(parents=True, exist_ok=True)
                continue
            path.parent.mkdir(parents=True, exist_ok=True)
            if entry.issym():
                target = PurePosixPath(entry.linkname)
                if target.is_absolute() or not (path.parent / target).resolve().is_relative_to(destination):
                    raise RuntimeError(f"Unsafe snapshot symlink: {entry.name!r}")
                path.symlink_to(entry.linkname)
            elif entry.isfile():
                contents = source.extractfile(entry)
                if contents is None:
                    raise RuntimeError(f"Missing snapshot contents: {entry.name!r}")
                with contents, path.open("xb") as output:
                    shutil.copyfileobj(contents, output)
                path.chmod(entry.mode & 0o777)
            else:
                raise RuntimeError(f"Unsupported snapshot member: {entry.name!r}")
            paths.add(name.as_posix())
    return paths


def _archive(root: Path, revision: str, destination: Path, scratch: Path, *scope: str) -> None:
    listing = _git(root, "ls-tree", "-r", "-z", "--name-only", revision, "--", *scope).stdout
    expected = {os.fsdecode(path) for path in listing.split(b"\0") if path}
    destination.mkdir()
    if not expected:
        return

    archive = scratch / "snapshot.tar"
    # Archiving the tree directly disables export-subst and preserves blob bytes.
    _git(root, "archive", "--format=tar", f"--output={archive}", f"{revision}^{{tree}}", "--", *scope)
    paths = _unpack(archive, destination)
    archive.unlink()
    if paths != expected:
        missing = ", ".join(sorted(expected - paths)[:5])
        raise RuntimeError(f"Git archive did not include the complete tree at {revision}: {missing}")


def _environment(root: Path, revision: str, previous: Path) -> dict[str, str]:
    git_variables = _text(root, "rev-parse", "--local-env-vars").splitlines()
    environment = {key: value for key, value in os.environ.items() if key not in git_variables}
    environment.update(
        COMPLIANCE_REVISION=revision,
        COMPLIANCE_PREVIOUS=str(previous),
        PYTHONDONTWRITEBYTECODE="1",
    )
    return environment


def _run(command: list[str], cwd: Path, environment: dict[str, str]) -> None:
    try:
        result = subprocess.run(command, cwd=cwd, env=environment)
    except OSError as exc:
        raise RuntimeError(f"Could not start {command[0]}: {exc}") from exc
    if result.returncode:
        raise RuntimeError(f"{' '.join(command)} exited with status {result.returncode}")


def _check(snapshot: Path, mode: str, output: Path, environment: dict[str, str], *args: str) -> None:
    entrypoint = snapshot / RUNNER
    if not entrypoint.is_file():
        raise RuntimeError(f"{RUNNER} is missing in {environment['COMPLIANCE_REVISION']}.")
    output.mkdir(parents=True, exist_ok=True)
    _run(
        [sys.executable, str(entrypoint), "check", mode, *args, "--output", str(output)],
        snapshot,
        environment,
    )


@contextmanager
def _snapshot(root: Path, revision: str | None) -> Iterator[tuple[Path, Path, dict[str, str]]]:
    with tempfile.TemporaryDirectory(prefix="compliance-snapshot-") as directory:
        scratch = Path(directory).resolve()
        snapshot = scratch / "tree"
        if revision is None:
            if _git(root, "ls-files", "--unmerged", "-z").stdout:
                raise RuntimeError("Resolve unmerged index entries before running staged compliance.")
            snapshot.mkdir()
            _git(
                root, "checkout-index", "--all", "--ignore-skip-worktree-bits", f"--prefix={snapshot}{os.sep}"
            )
            parent = _optional_commit(root, "HEAD")
        else:
            _archive(root, revision, snapshot, scratch)
            parent = _optional_commit(root, f"{revision}^1")

        previous = scratch / "previous"
        if parent is None:
            previous.mkdir()
        else:
            _archive(root, parent, previous, scratch, LOCKS.as_posix())
        (previous / LOCKS).mkdir(parents=True, exist_ok=True)
        yield snapshot, scratch, _environment(root, revision or "staged", previous / LOCKS)


def staged(root: Path) -> None:
    """Check the same index that Git is about to commit, including alternate indexes."""
    with _snapshot(root, None) as (snapshot, _, environment):
        print("Checking staged compliance snapshot.", flush=True)
        _check(snapshot, "--fast", root / LOCAL_REPORTS / "staged", environment)


def _check_revisions(root: Path, commits: list[str], output: Path, suite_tips: set[str]) -> None:
    failures = []
    for revision in commits:
        print(f"Checking compliance at {revision}.", flush=True)
        with _snapshot(root, revision) as (snapshot, _, environment):
            try:
                _check(snapshot, "--ci", output / revision, environment)
                if revision in suite_tips:
                    _run(
                        [
                            "dotnet",
                            "test",
                            "--project",
                            "tests/OnTheAccount.Tests",
                            "--minimum-expected-tests",
                            "1284",
                            "--fail-skips",
                            "on",
                        ],
                        snapshot,
                        environment,
                    )
            except RuntimeError as exc:
                failures.append(f"Compliance failed at {revision}: {exc}")
    if failures:
        raise RuntimeError("\n".join(failures))


def revisions(root: Path, before: str | None, after: str, output: Path) -> None:
    """Check all introduced commits and the after tip, with reports by full SHA."""
    _verify_history(root)
    commits = _introduced(root, before, _commit(root, after))
    _check_revisions(root, commits, output.resolve(), set())


def local_push(root: Path) -> None:
    """Manual preview of a single-branch push without touching any remote."""
    _verify_history(root)
    tip = _commit(root, "HEAD")
    upstream = _optional_commit(root, "@{upstream}")
    _check_revisions(root, _introduced(root, upstream, tip), root / LOCAL_REPORTS / "commits", {tip})


def pre_push(root: Path, remote: str) -> None:
    """Check Git's pre-push input, including all updates in a multi-ref push."""
    updates = defaultdict(list)
    for line in sys.stdin:
        fields = line.split()
        if len(fields) != 4 or any(not OBJECT_ID.fullmatch(fields[i]) for i in (1, 3)):
            raise RuntimeError(f"Malformed pre-push instruction for {remote}: {line.strip()!r}")
        _, new, _, old = fields
        if not _is_zero(new):
            updates[new].append(old)
    if not updates:
        return

    _verify_history(root)
    commits = {}
    tips = set()
    for new, old_revisions in updates.items():
        tip = _commit(root, new)
        for old in old_revisions:
            selected = _introduced(root, old, tip)
            commits.update(dict.fromkeys(selected))
            if selected:
                tips.add(tip)

    _check_revisions(root, list(commits), root / LOCAL_REPORTS / "commits", tips)


def _signature(root: Path) -> tuple:
    files = _git(root, "ls-files", "-z", "--cached", "--others", "--exclude-standard").stdout
    signatures = []
    for name in sorted(set(files.split(b"\0")) - {b""}):
        try:
            status = (root / os.fsdecode(name)).lstat()
        except FileNotFoundError:
            signatures.append((name,))
        else:
            signatures.append((name, status.st_mode, status.st_size, status.st_mtime_ns, status.st_ctime_ns))
    return _optional_commit(root, "HEAD"), tuple(signatures)


def _watch_scope(previous: tuple | None, current: tuple) -> list[str]:
    """Limit probe-only edits to one suite. Shared or unknown edits exercise all portable checks."""
    if not previous or previous[0] != current[0]:
        return ["--fast"]
    projects = {
        "Action": "actions",
        "Career": "career",
        "Commerce": "commerce",
        "Content": "content",
        "Naval": "naval",
        "Support": "support",
    }
    changed = {os.fsdecode(entry[0]) for entry in set(current[1]) ^ set(previous[1])}
    for project, name in projects.items():
        if changed and all(
            path.startswith(f"tests/{project}Compliance/") or path == f"tools/compliance_lib/{name}.py"
            for path in changed
        ):
            return ["--suite", name]
    return ["--fast"]


def watch(root: Path) -> None:
    """Keep checking saved edits until interrupted."""
    last = None
    healthy = False
    print("Watching working-tree compliance. Press Ctrl-C to stop.", flush=True)
    try:
        while True:
            signature = _signature(root)
            if signature != last:
                head, _ = signature
                with tempfile.TemporaryDirectory(prefix="compliance-watch-") as directory:
                    scratch = Path(directory).resolve()
                    previous = scratch / "previous"
                    if head:
                        _archive(root, head, previous, scratch, LOCKS.as_posix())
                    else:
                        previous.mkdir()
                    (previous / LOCKS).mkdir(parents=True, exist_ok=True)
                    environment = _environment(root, "working-tree", previous / LOCKS)
                    try:
                        flags = _watch_scope(last if healthy else None, signature)
                        _check(root, flags[0], root / LOCAL_REPORTS / "watch", environment, *flags[1:])
                        healthy = True
                    except RuntimeError as exc:
                        healthy = False
                        print(f"Compliance check failed: {exc}", file=sys.stderr, flush=True)
                last = signature
            time.sleep(1)
    except KeyboardInterrupt:
        print("\nStopped compliance watch.", flush=True)
