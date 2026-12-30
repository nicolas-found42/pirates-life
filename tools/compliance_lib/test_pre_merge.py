"""Positive and negative controls for the fail-closed local pre-merge check."""

from __future__ import annotations

import copy
import json
import unittest

try:
    from . import pre_merge
except ImportError:
    import pre_merge


class PreMergeTests(unittest.TestCase):
    def setUp(self):
        self.head = "a" * 40
        self.main = "b" * 40
        self.pull = {
            "number": 275,
            "state": "open",
            "draft": False,
            "mergeable": True,
            "mergeable_state": "clean",
            "base": {"ref": "main", "sha": self.main},
            "head": {"sha": self.head},
        }
        self.check_runs = [
            {"id": 1, "name": "rules", "status": "completed", "conclusion": "success"},
            {"id": 2, "name": "behavior", "status": "completed", "conclusion": "success"},
            {"id": 3, "name": "rendered", "status": "completed", "conclusion": "success"},
            {"id": 4, "name": "original", "status": "completed", "conclusion": "skipped"},
        ]
        self.reviews = [{"user": {"login": "reviewer"}, "state": "APPROVED"}]
        marker = json.dumps(
            {
                "code_review": {
                    "commit_sha": self.head,
                    "status": "completed",
                    "has_any_findings": False,
                    "has_unresolved_findings": False,
                }
            }
        )
        self.comments = [
            {
                "user": {"login": pre_merge.CODEX_BOT},
                "body": f"Review ok\n<!-- codex-review-state:v1 {marker} -->",
            }
        ]

    def _run(self, **overrides):
        kwargs = dict(
            pull=copy.deepcopy(self.pull),
            main_sha=self.main,
            merge_base_sha=self.main,
            check_runs=copy.deepcopy(self.check_runs),
            reviews=copy.deepcopy(self.reviews),
            comments=copy.deepcopy(self.comments),
            unresolved_threads=[],
            expected_head=self.head,
        )
        kwargs.update(overrides)
        return pre_merge.evaluate(**kwargs)

    def test_passing_control_returns_ready_receipt(self):
        receipt = self._run()
        self.assertEqual(receipt["verdict"], "READY_TO_MERGE")
        self.assertEqual(receipt["head"], self.head)
        self.assertEqual(receipt["checks"]["original"], "skipped")

    def test_rejects_stale_base_head_mismatch_and_draft(self):
        with self.assertRaisesRegex(ValueError, "behind main"):
            self._run(merge_base_sha="c" * 40)
        with self.assertRaisesRegex(ValueError, "head mismatch"):
            self._run(expected_head="d" * 40)
        draft = copy.deepcopy(self.pull)
        draft["draft"] = True
        with self.assertRaisesRegex(ValueError, "draft"):
            self._run(pull=draft)

    def test_rejects_pending_failed_or_missing_required_checks(self):
        pending = copy.deepcopy(self.check_runs)
        pending[1]["status"] = "in_progress"
        pending[1]["conclusion"] = None
        with self.assertRaisesRegex(ValueError, "still in_progress"):
            self._run(check_runs=pending)

        failed = copy.deepcopy(self.check_runs)
        failed[0]["conclusion"] = "failure"
        with self.assertRaisesRegex(ValueError, "concluded 'failure'"):
            self._run(check_runs=failed)

        missing = [r for r in self.check_runs if r["name"] != "rendered"]
        with self.assertRaisesRegex(ValueError, "missing required check 'rendered'"):
            self._run(check_runs=missing)

        skipped_req = copy.deepcopy(self.check_runs)
        skipped_req[2]["conclusion"] = "skipped"
        with self.assertRaisesRegex(ValueError, "required check 'rendered' concluded 'skipped'"):
            self._run(check_runs=skipped_req)

    def test_rejects_changes_requested_unresolved_threads_and_stale_or_blocking_codex(self):
        with self.assertRaisesRegex(ValueError, "CHANGES_REQUESTED"):
            self._run(reviews=[{"user": {"login": "alice"}, "state": "CHANGES_REQUESTED"}])
        with self.assertRaisesRegex(ValueError, "unresolved review thread"):
            self._run(unresolved_threads=[{"isResolved": False, "path": "a.py", "line": 1}])

        stale_marker = json.dumps(
            {
                "code_review": {
                    "commit_sha": "e" * 40,
                    "status": "completed",
                    "has_any_findings": False,
                    "has_unresolved_findings": False,
                }
            }
        )
        with self.assertRaisesRegex(ValueError, "Codex review is stale"):
            self._run(
                comments=[
                    {
                        "user": {"login": pre_merge.CODEX_BOT},
                        "body": f"<!-- codex-review-state:v1 {stale_marker} -->",
                    }
                ]
            )

        findings_marker = json.dumps(
            {
                "code_review": {
                    "commit_sha": self.head,
                    "status": "completed",
                    "has_any_findings": True,
                    "has_unresolved_findings": True,
                }
            }
        )
        with self.assertRaisesRegex(ValueError, "unresolved findings"):
            self._run(
                comments=[
                    {
                        "user": {"login": pre_merge.CODEX_BOT},
                        "body": f"<!-- codex-review-state:v1 {findings_marker} -->",
                    }
                ]
            )


if __name__ == "__main__":
    unittest.main()
