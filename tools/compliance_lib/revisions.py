"""Run compliance checks on isolated Git snapshots."""

from __future__ import annotations

import json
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

from catalog import digest

BASELINE = "86862d143146b3b0b8d92aa85747cea24333d62d"
RUNNER = Path("tools/compliance")
LOCKS = Path("compliance/locks")
LOCAL_REPORTS = Path("TestResults/compliance")
OBJECT_ID = re.compile(r"(?:[0-9a-f]{40}|[0-9a-f]{64})")
MAIN_REFS = {"refs/heads/main", "main"}


def _force_cold_enabled(force_cold: bool = False) -> bool:
    return force_cold or os.environ.get("COMPLIANCE_FORCE_COLD") == "1"


def _default_remote_base(root: Path, remote: str | None = None) -> str | None:
    names = [remote] if remote else ["origin"]
    for name in names:
        for ref in (f"refs/remotes/{name}/main", f"refs/remotes/{name}/HEAD"):
            commit = _optional_commit(root, ref)
            if commit is not None:
                return commit
    return None


def _toolchain_fingerprint() -> dict[str, str] | None:
    try:
        result = subprocess.run(
            ["dotnet", "--version"],
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
        )
    except OSError:
        return None
    if result.returncode != 0 or not result.stdout.strip():
        return None
    return {
        "python": ".".join(map(str, sys.version_info[:3])),
        "platform": sys.platform,
        "dotnet": result.stdout.strip(),
    }


def _parent_locks_digest(root: Path, parent: str | None) -> str:
    if parent is None:
        return "none"
    listing = _git(root, "ls-tree", "-r", parent, "--", LOCKS.as_posix()).stdout.decode("utf-8", errors="replace")
    return digest(sorted(line for line in listing.splitlines() if line.strip()))


def _receipt_payload(root: Path, revision: str, mode: str, toolchain: dict[str, str]) -> dict | None:
    parents = _text(root, "rev-list", "--parents", "-n", "1", revision).split()[1:]
    if len(parents) > 1:
        # Never reuse cached commit receipts for merge commits.
        return None
    parent = parents[0] if parents else None
    tree = _text(root, "rev-parse", "--verify", f"{revision}^{{tree}}")
    return {
        "version": 1,
        "revision": revision,
        "tree": tree,
        "parentLocks": _parent_locks_digest(root, parent),
        "mode": mode,
        "toolchain": toolchain,
        "gate": "PASSED",
    }


def _receipt_path(root: Path, payload: dict) -> Path:
    key = digest(payload)[:32]
    return root / LOCAL_REPORTS / "receipts" / f"{payload['revision'][:12]}-{key}.json"


def _has_valid_receipt(root: Path, payload: dict) -> bool:
    path = _receipt_path(root, payload)
    if not path.is_file() or path.is_symlink():
        return False
    try:
        stored = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return False
    if not isinstance(stored, dict) or stored.get("payload") != payload:
        return False
    return stored.get("digest") == digest(payload)


def _write_receipt(root: Path, payload: dict, results_path: Path) -> None:
    if not results_path.is_file():
        return
    try:
        results = json.loads(results_path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return
    if not isinstance(results, dict) or results.get("gate") != "PASSED":
        return
    path = _receipt_path(root, payload)
    path.parent.mkdir(parents=True, exist_ok=True)
    record = {"payload": payload, "digest": digest(payload)}
    tmp = path.with_suffix(".tmp")
    tmp.write_text(json.dumps(record, sort_keys=True, indent=2) + "\n", encoding="utf-8")
    tmp.replace(path)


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


def _introduced(
    root: Path,
    before: str | None,
    tip: str,
    *,
    remote: str | None = None,
    dest_ref: str | None = None,
    force_cold: bool = False,
) -> list[str]:
    exclusions = [f"^{BASELINE}"]
    default_base = None
    if before and not _is_zero(before):
        old = _optional_commit(root, before)
        if old is None:
            raise RuntimeError(f"Previous revision {before} is unavailable. Fetch the destination and retry.")
        exclusions.append(f"^{old}")
        # Rebasing a feature can import main commits absent from its old tip.
        # Keep explicit CI ranges, tags and main pushes on the full path.
        feature = dest_ref and dest_ref.startswith("refs/heads/") and dest_ref not in MAIN_REFS
        if feature and not _force_cold_enabled(force_cold):
            default_base = _optional_commit(root, f"refs/remotes/{remote or 'origin'}/main")
    elif not _force_cold_enabled(force_cold) and dest_ref not in MAIN_REFS:
        default_base = _default_remote_base(root, remote)
    if default_base is not None:
        exclusions.append(f"^{default_base}")
    commits = _text(root, "rev-list", "--reverse", "--topo-order", tip, *exclusions).splitlines()
    if tip not in commits:
        # A previously uploaded commit can be promoted to the destination tip.
        # Skip it only when Git proves it falls within the audit baseline or already-verified default branch.
        in_baseline = _git(root, "merge-base", "--is-ancestor", tip, BASELINE, allowed=(0, 1)).returncode == 0
        in_default = (
            default_base is not None
            and _git(root, "merge-base", "--is-ancestor", tip, default_base, allowed=(0, 1)).returncode == 0
        )
        if not in_baseline and not in_default:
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


def _environment(root: Path, revision: str, previous: Path, *, force_cold: bool = False) -> dict[str, str]:
    git_variables = _text(root, "rev-parse", "--local-env-vars").splitlines()
    environment = {key: value for key, value in os.environ.items() if key not in git_variables}
    environment.update(
        COMPLIANCE_REVISION=revision,
        COMPLIANCE_PREVIOUS=str(previous),
        PYTHONDONTWRITEBYTECODE="1",
    )
    if _force_cold_enabled(force_cold):
        environment["COMPLIANCE_FORCE_COLD"] = "1"
        environment.pop("COMPLIANCE_BUILD_CACHE", None)
    else:
        environment["COMPLIANCE_BUILD_CACHE"] = str((root / "TestResults" / ".build-cache").resolve())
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
def _snapshot(
    root: Path, revision: str | None, *, force_cold: bool = False
) -> Iterator[tuple[Path, Path, dict[str, str]]]:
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
        yield snapshot, scratch, _environment(
            root, revision or "staged", previous / LOCKS, force_cold=force_cold
        )


def staged(root: Path, *, force_cold: bool = False) -> None:
    """Check the same index that Git is about to commit, including alternate indexes."""
    with _snapshot(root, None, force_cold=force_cold) as (snapshot, _, environment):
        print("Checking staged compliance snapshot.", flush=True)
        _check(snapshot, "--fast", root / LOCAL_REPORTS / "staged", environment)


def _check_revisions(
    root: Path,
    commits: list[str],
    output: Path,
    suite_tips: set[str],
    *,
    force_cold: bool = False,
    full_verify_commits: set[str] | None = None,
) -> None:
    cold = _force_cold_enabled(force_cold)
    in_ci = bool(os.environ.get("CI"))
    must_verify = set(full_verify_commits or ())
    toolchain = None if (cold or in_ci) else _toolchain_fingerprint()
    failures = []
    for revision in commits:
        payload = (
            None
            if (cold or in_ci or toolchain is None or revision in must_verify)
            else _receipt_payload(root, revision, "--ci", toolchain)
        )
        reused = payload is not None and _has_valid_receipt(root, payload)
        if reused and revision not in suite_tips:
            print(
                f"Reusing verified compliance receipt for {revision} (pass --force-cold to re-run).",
                flush=True,
            )
            continue

        if reused:
            print(
                f"Reusing verified compliance receipt for {revision}; running tip rule tests.",
                flush=True,
            )
        else:
            print(f"Checking compliance at {revision}.", flush=True)

        with _snapshot(root, revision, force_cold=cold) as (snapshot, _, environment):
            try:
                if not reused:
                    _check(snapshot, "--ci", output / revision, environment)
                    if payload is not None:
                        _write_receipt(root, payload, output / revision / "results.json")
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


def revisions(
    root: Path, before: str | None, after: str, output: Path, *, force_cold: bool = False
) -> None:
    """Check all introduced commits and the after tip, with reports by full SHA."""
    _verify_history(root)
    cold = _force_cold_enabled(force_cold)
    commits = _introduced(root, before, _commit(root, after), force_cold=cold)
    _check_revisions(root, commits, output.resolve(), set(), force_cold=cold)


def local_push(root: Path, *, force_cold: bool = False) -> None:
    """Manual preview of a single-branch push without touching any remote."""
    _verify_history(root)
    cold = _force_cold_enabled(force_cold)
    tip = _commit(root, "HEAD")
    upstream = _optional_commit(root, "@{upstream}")
    sym = _git(root, "symbolic-ref", "--quiet", "HEAD", allowed=(0, 1))
    branch = sym.stdout.decode().strip() if sym.returncode == 0 else None
    full_verify = {tip} if branch in MAIN_REFS else set()
    commits = _introduced(root, upstream, tip, dest_ref=branch, force_cold=cold)
    _check_revisions(
        root,
        commits,
        root / LOCAL_REPORTS / "commits",
        {tip},
        force_cold=cold,
        full_verify_commits=full_verify,
    )


def pre_push(root: Path, remote: str, *, force_cold: bool = False) -> None:
    """Check Git's pre-push input, including all updates in a multi-ref push."""
    updates = defaultdict(list)
    for line in sys.stdin:
        fields = line.split()
        if len(fields) != 4 or any(not OBJECT_ID.fullmatch(fields[i]) for i in (1, 3)):
            raise RuntimeError(f"Malformed pre-push instruction for {remote}: {line.strip()!r}")
        _, new, dest_ref, old = fields
        if not _is_zero(new):
            updates[new].append((dest_ref, old))
    if not updates:
        return

    _verify_history(root)
    cold = _force_cold_enabled(force_cold)
    commits = {}
    tips = set()
    main_commits = set()
    for new, refs in updates.items():
        tip = _commit(root, new)
        for dest_ref, old in refs:
            selected = _introduced(root, old, tip, remote=remote, dest_ref=dest_ref, force_cold=cold)
            commits.update(dict.fromkeys(selected))
            if selected:
                tips.add(tip)
            if dest_ref in MAIN_REFS:
                main_commits.update(selected)

    _check_revisions(
        root,
        list(commits),
        root / LOCAL_REPORTS / "commits",
        tips,
        force_cold=cold,
        full_verify_commits=main_commits,
    )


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
