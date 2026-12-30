"""Integration tests for staged and committed compliance snapshots."""

from __future__ import annotations

import os
import shutil
import subprocess
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
from pathlib import Path
from unittest.mock import patch

try:
    from . import revisions
except ImportError:
    import revisions


RUNNER = """\
from pathlib import Path
import os
import sys

assert sys.argv[1] == "check", sys.argv
assert sys.argv[2] in ("--fast", "--ci"), sys.argv
assert "GIT_INDEX_FILE" not in os.environ
snapshot = os.environ["COMPLIANCE_REVISION"]
assert Path(".git").exists() == (snapshot == "working-tree")
previous = Path(os.environ["COMPLIANCE_PREVIOUS"])
assert previous.is_dir(), previous
mode = sys.argv[2]
value = Path("state with spaces").read_text().strip()
baseline = previous / "old.json"
prior = baseline.read_text().strip() if baseline.exists() else "none"
output = Path(sys.argv[sys.argv.index("--output") + 1])
(output / "result").write_text(f"{snapshot}:{mode}:{value}:{prior}")
if value == "bad":
    sys.exit(5)
"""


class RevisionsTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory(prefix="compliance tests ")
        self.addCleanup(directory.cleanup)
        self.directory = Path(directory.name)
        self.root = self.directory / "repo with spaces"
        self.root.mkdir()
        local_config = self.directory / "config"
        local_config.touch()
        git_env = {
            "GIT_CONFIG_GLOBAL": str(local_config),
            "GIT_CONFIG_NOSYSTEM": "1",
        }
        environment = patch.dict(os.environ, git_env)
        environment.start()
        self.addCleanup(environment.stop)
        self.git("init", "--initial-branch=main")
        self.git("config", "user.name", "Compliance Test")
        self.git("config", "user.email", "compliance@example.invalid")

        self.ancestor = self.commit("historical ancestor")
        (self.root / "historical").write_text("audit baseline\n")
        self.baseline = self.commit("audit baseline")
        baseline = patch.object(revisions, "BASELINE", self.baseline)
        baseline.start()
        self.addCleanup(baseline.stop)
        silence = redirect_stdout(StringIO())
        silence.__enter__()
        self.addCleanup(silence.__exit__, None, None, None)

    def git(self, *args, check=True):
        return subprocess.run(
            ["git", *args],
            cwd=self.root,
            capture_output=True,
            text=True,
            check=check,
        )

    def commit(self, message):
        self.git("add", "--all")
        self.git("commit", "--allow-empty", "-m", message)
        return self.git("rev-parse", "HEAD").stdout.strip()

    def framework(self):
        tools = self.root / "tools"
        tools.mkdir()
        (tools / "compliance").write_text(RUNNER)
        (self.root / "state with spaces").write_text("good\n")
        return self.commit("framework")

    def test_revision_range_detects_regression_hidden_by_later_repair(self):
        first = self.framework()
        state = self.root / "state with spaces"
        state.write_text("bad\n")
        regression = self.commit("regression")
        state.write_text("good\n")
        tip = self.commit("repair")
        output = self.directory / "out"

        with self.assertRaisesRegex(RuntimeError, regression):
            revisions.revisions(self.root, self.baseline, tip, output)

        self.assertEqual((output / first / "result").read_text(), f"{first}:--ci:good:none")
        self.assertEqual((output / regression / "result").read_text(), f"{regression}:--ci:bad:none")
        self.assertEqual((output / tip / "result").read_text(), f"{tip}:--ci:good:none")
        self.assertEqual(self.git("rev-parse", "HEAD").stdout.strip(), tip)

    def test_revision_checks_after_and_reads_first_parent_locks(self):
        self.framework()
        lock = self.root / revisions.LOCKS / "old.json"
        lock.parent.mkdir(parents=True)
        lock.write_text("original\n")
        before = self.commit("previous lock")
        lock.write_text("updated\n")
        after = self.commit("updated lock")
        output = self.directory / "out"

        revisions.revisions(self.root, before, after, output)

        self.assertEqual(list(output.iterdir()), [output / after])
        self.assertEqual((output / after / "result").read_text(), f"{after}:--ci:good:original")

    def test_archive_keeps_literal_blob_bytes(self):
        before = self.framework()
        (self.root / ".gitattributes").write_text("state* export-subst\n")
        (self.root / "state with spaces").write_text("$Format:%H$\n")
        after = self.commit("mark a file for archive substitution")
        output = self.directory / "out"

        revisions.revisions(self.root, before, after, output)

        self.assertEqual(
            (output / after / "result").read_text(),
            f"{after}:--ci:$Format:%H$:none",
        )

    def test_new_branch_skips_proven_baseline_ancestry(self):
        tip = self.framework()
        historic_output = self.directory / "historic"
        revisions.revisions(self.root, None, self.ancestor, historic_output)
        self.assertFalse(historic_output.exists())

        output = self.directory / "out"
        revisions.revisions(self.root, "0" * 40, tip, output)
        self.assertEqual(list(output.iterdir()), [output / tip])

    def test_framework_removal_and_unavailable_remote_fail_closed(self):
        self.framework()
        (self.root / revisions.RUNNER).unlink()
        removed = self.commit("remove framework")

        with self.assertRaisesRegex(RuntimeError, f"failed at {removed}"):
            revisions.revisions(self.root, self.baseline, removed, self.directory / "missing")
        with self.assertRaisesRegex(RuntimeError, "Previous revision"):
            revisions.revisions(self.root, "f" * 40, removed, self.directory / "remote")

    def test_staged_snapshot_uses_alternate_index_and_ignores_working_tree(self):
        self.framework()
        state = self.root / "state with spaces"
        state.write_text("bad\n")
        alternate = self.directory / "index with spaces"
        shutil.copyfile(self.root / ".git/index", alternate)
        with patch.dict(os.environ, {"GIT_INDEX_FILE": str(alternate)}):
            revisions.staged(self.root)
            report = self.root / revisions.LOCAL_REPORTS / "staged" / "result"
            self.assertIn(":good:", report.read_text())
            self.git("add", "state with spaces")
            with self.assertRaisesRegex(RuntimeError, "status 5"):
                revisions.staged(self.root)
        self.assertIn(":bad:", report.read_text())
        self.assertEqual(state.read_text(), "bad\n")
        self.assertEqual(self.git("diff", "--cached", "--name-only").stdout, "")

    def test_pre_push_checks_distinct_tips_and_uses_isolated_suite(self):
        first = self.framework()
        state = self.root / "state with spaces"
        state.write_text("also good\n")
        second = self.commit("second tip")
        logs = self.directory / "dotnet.log"
        commands = self.directory / "bin"
        commands.mkdir()
        dotnet = commands / "dotnet"
        dotnet.write_text(
            "#!/bin/sh\n"
            '[ "$*" = "test --project tests/OnTheAccount.Tests --minimum-expected-tests 1284 --fail-skips on" ] || exit 3\n'
            "[ ! -e .git ] || exit 4\n"
            'printf "%s:%s\\n" "$COMPLIANCE_REVISION" "$(cat "state with spaces")" >> "$TEST_DOTNET_LOG"\n'
        )
        dotnet.chmod(0o755)
        zero = "0" * 40
        lines = [
            f"refs/heads/first {first} refs/heads/first {self.baseline}",
            f"refs/heads/second {second} refs/heads/second {zero}",
            f"refs/heads/duplicate {second} refs/heads/duplicate {first}",
            f"(delete) {zero} refs/heads/deleted {first}",
        ]
        state.write_text("bad\n")
        suite_environment = {
            "PATH": f"{commands}{os.pathsep}{os.environ['PATH']}",
            "TEST_DOTNET_LOG": str(logs),
        }
        with (
            patch("sys.stdin", StringIO("\n".join(lines))),
            patch.dict(os.environ, suite_environment),
        ):
            revisions.pre_push(self.root, "origin")
        self.assertEqual(logs.read_text().splitlines(), [f"{first}:good", f"{second}:also good"])
        for commit in (first, second):
            report = self.root / revisions.LOCAL_REPORTS / "commits" / commit / "result"
            self.assertTrue(report.read_text().startswith(commit))

    def test_rebased_feature_only_excludes_verified_main_history_on_branch_push(self):
        fork = self.framework()
        old = self.commit("superseded feature")
        self.git("switch", "--detach", fork)
        merged = self.commit("merged change")
        self.git("update-ref", "refs/remotes/origin/main", merged)
        state = self.root / "state with spaces"
        state.write_text("bad")
        broken = self.commit("regression on rebased branch")
        state.write_text("good")
        tip = self.commit("repair")

        feature = "refs/heads/topic"
        full = [merged, broken, tip]
        for dest, cold in (("refs/heads/main", False), (None, False), ("refs/tags/v1", False), (feature, True)):
            with self.subTest(dest=dest, cold=cold):
                self.assertEqual(revisions._introduced(self.root, old, tip, dest_ref=dest, force_cold=cold), full)
        self.assertEqual(revisions._introduced(self.root, old, tip, remote="other", dest_ref=feature), full)
        selected = revisions._introduced(self.root, old, tip, dest_ref=feature)
        self.assertEqual(selected, [broken, tip])
        with self.assertRaisesRegex(RuntimeError, broken):
            revisions._check_revisions(self.root, selected, self.directory / "out", set())

    def test_force_push_includes_commits_from_rewritten_side(self):
        common = self.framework()
        (self.root / "state with spaces").write_text("old side")
        old = self.commit("old")
        self.git("switch", "--detach", common)
        (self.root / "state with spaces").write_text("new side")
        new = self.commit("new")
        output = self.directory / "out"

        revisions.revisions(self.root, old, new, output)

        self.assertEqual(list(output.iterdir()), [output / new])
        self.assertEqual((output / new / "result").read_text(), f"{new}:--ci:new side:none")

    def test_watch_scope_only_narrows_for_isolated_probe_edits(self):
        start = ("head", ())
        isolated = ("head", ((b"tests/NavalCompliance/FleetScenarios.cs", 2),))
        shared = ("head", isolated[1] + ((b"game/data/ships.json", 2),))
        self.assertEqual(["--suite", "naval"], revisions._watch_scope(start, isolated))
        self.assertEqual(["--fast"], revisions._watch_scope(start, shared))
        self.assertEqual(["--fast"], revisions._watch_scope(None, isolated))
        self.assertEqual(["--fast"], revisions._watch_scope(("old", ()), isolated))

    def test_watch_checks_saved_edits_and_continues_after_failure(self):
        self.framework()
        state = self.root / "state with spaces"
        changes = iter(("bad\n", "also good\n", None))

        def edit_on_poll(_):
            change = next(changes)
            if change is None:
                raise KeyboardInterrupt
            state.write_text(change)

        errors = StringIO()
        with (
            patch.object(revisions.time, "sleep", side_effect=edit_on_poll),
            patch.object(revisions, "_run", wraps=revisions._run) as runner,
            redirect_stderr(errors),
        ):
            revisions.watch(self.root)

        self.assertEqual(runner.call_count, 3)
        self.assertIn("status 5", errors.getvalue())
        self.assertEqual(errors.getvalue().count("Compliance check failed"), 1)

    def test_install_preserves_existing_hooks_and_existing_configuration(self):
        hooks = self.root / ".githooks"
        hooks.mkdir()
        for name in ("pre-commit", "pre-push"):
            path = hooks / name
            path.write_text("#!/bin/sh\n")
            path.chmod(0o755)
        existing = self.root / ".git/hooks/commit-msg"
        existing.write_text("existing hook\n")
        with self.assertRaisesRegex(RuntimeError, "commit-msg"):
            revisions.install(self.root)
        self.assertEqual(existing.read_text(), "existing hook\n")
        self.assertEqual(self.git("config", "--get", "core.hooksPath", check=False).returncode, 1)

        self.git("config", "--local", "core.hooksPath", "someone else's hooks")
        with self.assertRaisesRegex(RuntimeError, "Existing core.hooksPath"):
            revisions.install(self.root)
        self.assertEqual(self.git("config", "--get", "core.hooksPath").stdout.strip(), "someone else's hooks")

        self.git("config", "--local", "--unset", "core.hooksPath")
        existing.unlink()
        revisions.install(self.root)
        revisions.install(self.root)
        self.assertEqual(self.git("config", "--get", "core.hooksPath").stdout.strip(), ".githooks")

    def test_new_branch_excludes_verified_origin_main_unless_force_cold(self):
        first = self.framework()
        (self.root / "state with spaces").write_text("main-tip\n")
        main_tip = self.commit("merged on main")
        self.git("update-ref", "refs/remotes/origin/main", main_tip)

        self.git("checkout", "-b", "feature", main_tip)
        (self.root / "state with spaces").write_text("branch-work\n")
        branch_commit = self.commit("branch commit")

        # Default new-branch push (old=0*40) excludes origin/main ancestry and checks only branch_commit.
        self.assertEqual(
            revisions._introduced(self.root, "0" * 40, branch_commit, remote="origin", dest_ref="refs/heads/feature"),
            [branch_commit],
        )
        # Pushing a branch sitting at origin/main introduces zero new commits.
        self.assertEqual(
            revisions._introduced(self.root, "0" * 40, main_tip, remote="origin", dest_ref="refs/heads/feature"),
            [],
        )
        # Force-cold replays back to BASELINE.
        self.assertEqual(
            revisions._introduced(
                self.root, "0" * 40, branch_commit, remote="origin", dest_ref="refs/heads/feature", force_cold=True
            ),
            [first, main_tip, branch_commit],
        )
        # Pushing directly to refs/heads/main never excludes origin/main when before is zero.
        self.assertEqual(
            revisions._introduced(self.root, "0" * 40, main_tip, remote="origin", dest_ref="refs/heads/main"),
            [first, main_tip],
        )

    def test_verified_commit_receipts_reuse_invalidate_and_respect_force_cold(self):
        runner = RUNNER + '\nimport json\n(output / "results.json").write_text(json.dumps({"gate": "PASSED"}))\n'
        tools = self.root / "tools"
        tools.mkdir()
        (tools / "compliance").write_text(runner)
        (self.root / "state with spaces").write_text("good\n")
        first = self.commit("verified commit")
        out1 = self.directory / "out1"
        out2 = self.directory / "out2"
        out3 = self.directory / "out3"
        out4 = self.directory / "out4"

        with (
            patch.dict(os.environ, {"CI": ""}),
            patch.object(revisions, "_toolchain_fingerprint", return_value={"python": "3.13.0", "platform": "darwin", "dotnet": "10.0.100"}),
            patch.object(revisions, "_check", wraps=revisions._check) as check_spy,
        ):
            revisions.revisions(self.root, self.baseline, first, out1)
            self.assertEqual(check_spy.call_count, 1)

            # Identical commit reuses the verified receipt without re-running _check.
            revisions.revisions(self.root, self.baseline, first, out2)
            self.assertEqual(check_spy.call_count, 1)

            # Force-cold bypasses the receipt and re-runs _check.
            revisions.revisions(self.root, self.baseline, first, out3, force_cold=True)
            self.assertEqual(check_spy.call_count, 2)

            # Tampering with a receipt invalidates it and forces a fresh run.
            receipt_files = list((self.root / revisions.LOCAL_REPORTS / "receipts").glob("*.json"))
            self.assertEqual(len(receipt_files), 1)
            receipt_files[0].write_text('{"payload": {}, "digest": "bad"}\n', encoding="utf-8")
            revisions.revisions(self.root, self.baseline, first, out4)
            self.assertEqual(check_spy.call_count, 3)

            # Merge commits never reuse receipts.
            self.git("checkout", "-b", "side", first)
            (self.root / "side.txt").write_text("side\n")
            side = self.commit("side commit")
            self.git("checkout", "main")
            (self.root / "main.txt").write_text("main\n")
            main_two = self.commit("main two")
            self.git("merge", "--no-ff", side, "-m", "merge side")
            merge_sha = self.git("rev-parse", "HEAD").stdout.strip()
            revisions.revisions(self.root, main_two, merge_sha, self.directory / "out5")
            calls_after_first_merge = check_spy.call_count
            revisions.revisions(self.root, main_two, merge_sha, self.directory / "out6")
            self.assertEqual(check_spy.call_count, calls_after_first_merge + 1)


if __name__ == "__main__":
    unittest.main()
