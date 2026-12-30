"""Fail-closed scripted pre-merge check when GitHub branch protection is unavailable."""

from __future__ import annotations

import json
import re
import subprocess
from typing import Any

from catalog import require, unique

REPO = "nicolas-found42/pirates-life"
DEFAULT_REQUIRED_CHECKS = ("rules", "behavior", "rendered")
CODEX_BOT = "chatgpt-codex-connector[bot]"
CODEX_MARKER = re.compile(r"<!-- codex-review-state:v1 (.+?) -->")
ACCEPTABLE_CONCLUSIONS = {"success", "skipped", "neutral"}


def _gh_api(path: str, *, pages: bool = False) -> Any:
    command = ["gh", "api", "--hostname", "github.com", f"repos/{REPO}/{path}"]
    if pages:
        command.extend(["--paginate", "--slurp"])
    raw = subprocess.check_output(command)
    parsed = json.loads(raw, object_pairs_hook=unique)
    if pages:
        return [item for page in parsed for item in page]
    return parsed


def _unresolved_threads(pr: int) -> list[dict]:
    owner, name = REPO.split("/", 1)
    query = """
    query($owner: String!, $repo: String!, $number: Int!, $endCursor: String) {
      repository(owner: $owner, name: $repo) {
        pullRequest(number: $number) {
          reviewThreads(first: 100, after: $endCursor) {
            pageInfo { hasNextPage endCursor }
            nodes { isResolved path line }
          }
        }
      }
    }
    """
    unresolved: list[dict] = []
    cursor: str | None = None
    while True:
        cmd = [
            "gh",
            "api",
            "--hostname",
            "github.com",
            "graphql",
            "-f",
            f"query={query}",
            "-f",
            f"owner={owner}",
            "-f",
            f"repo={name}",
            "-F",
            f"number={pr}",
        ]
        if cursor is not None:
            cmd.extend(["-f", f"endCursor={cursor}"])
        raw = subprocess.check_output(cmd)
        data = json.loads(raw, object_pairs_hook=unique)
        conn = data["data"]["repository"]["pullRequest"]["reviewThreads"]
        unresolved.extend(node for node in conn["nodes"] if not node.get("isResolved"))
        page_info = conn["pageInfo"]
        if not page_info.get("hasNextPage"):
            break
        next_cursor = page_info.get("endCursor")
        require(isinstance(next_cursor, str) and bool(next_cursor), "incomplete reviewThreads pagination cursor")
        cursor = next_cursor
    return unresolved


def evaluate(
    *,
    pull: dict,
    main_sha: str,
    merge_base_sha: str,
    check_runs: list[dict],
    reviews: list[dict],
    comments: list[dict],
    unresolved_threads: list[dict],
    expected_head: str | None = None,
    required_checks: tuple[str, ...] = DEFAULT_REQUIRED_CHECKS,
    skip_codex: bool = False,
) -> dict:
    """Validate merge readiness from live PR payloads. Raises ValueError with every refusal."""
    refusals: list[str] = []
    head = pull["head"]["sha"]
    if expected_head and head != expected_head:
        refusals.append(f"head mismatch: live PR is {head}, expected {expected_head}")
    if pull.get("state") != "open":
        refusals.append(f"PR is not open (state={pull.get('state')})")
    if pull.get("draft"):
        refusals.append("PR is still a draft")
    if pull["base"]["ref"] != "main":
        refusals.append(f"PR base is {pull['base']['ref']!r}, expected 'main'")
    if pull.get("mergeable") is False or pull.get("mergeable_state") in ("dirty", "behind"):
        refusals.append(
            f"PR is not cleanly mergeable (mergeable={pull.get('mergeable')}, state={pull.get('mergeable_state')})"
        )
    if merge_base_sha != main_sha:
        refusals.append(f"PR head {head[:12]} is behind main {main_sha[:12]} (merge-base {merge_base_sha[:12]})")

    latest_checks: dict[str, dict] = {}
    for run in check_runs:
        name = run["name"]
        prior = latest_checks.get(name)
        if prior is None or (run.get("id", 0) > prior.get("id", 0)):
            latest_checks[name] = run

    for name, run in sorted(latest_checks.items()):
        status = run.get("status")
        conclusion = run.get("conclusion")
        if status != "completed":
            refusals.append(f"check {name!r} is still {status}")
        elif conclusion not in ACCEPTABLE_CONCLUSIONS:
            refusals.append(f"check {name!r} concluded {conclusion!r}")

    for req in required_checks:
        run = latest_checks.get(req)
        if run is None:
            refusals.append(f"missing required check {req!r}")
        elif run.get("status") == "completed" and run.get("conclusion") != "success":
            refusals.append(f"required check {req!r} concluded {run.get('conclusion')!r} (expected 'success')")

    latest_reviews: dict[str, str] = {}
    for review in reviews:
        state = review.get("state")
        if state in ("APPROVED", "CHANGES_REQUESTED", "DISMISSED"):
            latest_reviews[review["user"]["login"]] = state
    changers = sorted(user for user, state in latest_reviews.items() if state == "CHANGES_REQUESTED")
    if changers:
        refusals.append(f"unresolved CHANGES_REQUESTED from {', '.join(changers)}")

    if unresolved_threads:
        refusals.append(f"{len(unresolved_threads)} unresolved review thread(s)")

    codex_state = None
    if not skip_codex:
        for comment in reversed(comments):
            if comment.get("user", {}).get("login") != CODEX_BOT:
                continue
            match = CODEX_MARKER.search(comment.get("body") or "")
            if match:
                codex_state = json.loads(match[1], object_pairs_hook=unique).get("code_review")
                break
        if codex_state is None:
            refusals.append("missing Codex review state (pass --skip-codex to override)")
        else:
            if codex_state.get("commit_sha") != head:
                refusals.append(
                    f"Codex review is stale (reviewed {str(codex_state.get('commit_sha'))[:12]}, head is {head[:12]})"
                )
            if codex_state.get("status") != "completed":
                refusals.append(f"Codex review status is {codex_state.get('status')!r}")
            if codex_state.get("has_unresolved_findings"):
                refusals.append("Codex review reported unresolved findings")

    require(not refusals, "Pre-merge check refused:\n- " + "\n- ".join(refusals))
    return {
        "pr": pull["number"],
        "head": head,
        "base": main_sha,
        "checks": {name: run["conclusion"] for name, run in sorted(latest_checks.items())},
        "reviews": latest_reviews,
        "codex": codex_state,
        "verdict": "READY_TO_MERGE",
    }


def check_pr(
    pr: int,
    *,
    expected_head: str | None = None,
    required_checks: tuple[str, ...] = DEFAULT_REQUIRED_CHECKS,
    skip_codex: bool = False,
) -> dict:
    """Query live GitHub PR state and enforce the fail-closed pre-merge gate."""
    pull = _gh_api(f"pulls/{pr}")
    head = pull["head"]["sha"]
    main_sha = _gh_api("branches/main")["commit"]["sha"]
    merge_base_sha = _gh_api(f"compare/{main_sha}...{head}")["merge_base_commit"]["sha"]
    check_runs = _gh_api(f"commits/{head}/check-runs?per_page=100")["check_runs"]
    reviews = _gh_api(f"pulls/{pr}/reviews?per_page=100", pages=True)
    comments = _gh_api(f"issues/{pr}/comments?per_page=100", pages=True)
    unresolved = _unresolved_threads(pr)
    return evaluate(
        pull=pull,
        main_sha=main_sha,
        merge_base_sha=merge_base_sha,
        check_runs=check_runs,
        reviews=reviews,
        comments=comments,
        unresolved_threads=unresolved,
        expected_head=expected_head,
        required_checks=required_checks,
        skip_codex=skip_codex,
    )
