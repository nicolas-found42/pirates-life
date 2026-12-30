"""Explicit operator-only reconciliation. Never imported by CI, hooks or the watcher."""

import copy
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess

from acceptance import COMMIT, HASH, exact, reference, text
from catalog import Catalog, digest, load, require, unique
import engine
from engine import matches

REPO = "nicolas-found42/pirates-life"


def _api(path, pages=False):
    command = ["gh", "api", "--hostname", "github.com", f"repos/{REPO}/{path}"]
    if pages:
        command.extend(["--paginate", "--slurp"])
    result = json.loads(subprocess.check_output(command), object_pairs_hook=unique)
    return [item for page in result for item in page] if pages else result


def _reviewed(pr, head, author):
    """Return sorted set of verified independent reviewer logins for the exact head SHA."""
    decisions = {}
    for review in _api(f"pulls/{pr}/reviews?per_page=100", True):
        if review["state"] in ("APPROVED", "CHANGES_REQUESTED", "DISMISSED"):
            decisions[review["user"]["login"]] = review
    require(not any(r["state"] == "CHANGES_REQUESTED" for r in decisions.values()),
            "outstanding changes requested")
    reviewers = {
        user for user, r in decisions.items()
        if user != author and r["state"] == "APPROVED" and r["commit_id"] == head
    }
    for comment in reversed(_api(f"issues/{pr}/comments?per_page=100", True)):
        if comment["user"]["login"] != "chatgpt-codex-connector[bot]":
            continue
        match = re.search(r"<!-- codex-review-state:v1 (.+?) -->", comment["body"])
        if match:
            state = json.loads(match[1], object_pairs_hook=unique)["code_review"]
            if (state["commit_sha"] == head and state["status"] == "completed"
                    and state["has_any_findings"] is False and state["has_unresolved_findings"] is False):
                reviewers.add("chatgpt-codex-connector[bot]")
            break
    return sorted(reviewers)


def _github(issue, pr, rows, closing):
    live = _api(f"issues/{issue}")
    require("pull_request" not in live and live["number"] == issue, "wrong live issue")
    body = live["body"].replace("\r", "")
    for row in rows.values():
        number = row["id"].partition(".")[2]
        lines = re.findall(r"^- \[[ xX]\] \*\*" + number + r"\.\*\* (.+)$", body, re.M)
        require(len(lines) == 1 and lines[0].strip() == row["requirement"], "live criterion changed")
    pull = _api(f"pulls/{pr}")
    require(pull["base"]["repo"]["full_name"] == REPO and pull["base"]["ref"] == "main"
            and pull["head"]["repo"]["full_name"] == REPO and pull["number"] == pr
            and re.search(rf"\bRefs #{issue}\b", pull["body"] or "", re.I), "unrelated PR")
    head = pull["head"]["sha"]
    author = pull["user"]["login"]
    reviewers = _reviewed(pr, head, author)
    require(reviewers, "missing current independent GitHub review")
    main = _api("branches/main")["commit"]["sha"]
    if closing:
        require(pull["merged"] and pull["merge_commit_sha"] == main, "unverified or superseded merge")
        commit = _api(f"git/commits/{main}")
        require(len(commit["parents"]) == 2 and commit["parents"][1]["sha"] == head,
                "merge does not include reviewed head as second parent")
        base = commit["parents"][0]["sha"]
    else:
        require(pull["state"] == "open" and not pull["draft"] and pull["base"]["sha"] == main,
                "stale base or inactive PR")
        base = main
    require(_api(f"compare/{base}...{head}")["merge_base_commit"]["sha"] == base,
            "reviewed head is behind its base")
    tree = _api(f"git/commits/{head}")["tree"]["sha"]
    if closing:
        require(commit["tree"]["sha"] == tree, "merge changed the reviewed tree")
    return dict(pr=pr, author=author, reviewers=reviewers, head=head, tree=tree, base=base,
                baseTree=_api(f"git/commits/{base}")["tree"]["sha"], merge=main if closing else None)


def _file(directory, name):
    path = directory / name
    require(path.is_file() and not path.is_symlink() and path.resolve().parent == directory,
            "missing or redirected receipt")
    return path


def _artifact(directory, sha):
    reference(sha, HASH, "artifact identity")
    path = _file(directory, sha)
    hasher = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(65536), b""):
            hasher.update(chunk)
    require(hasher.hexdigest() == sha, "artifact bytes changed")
    return path


def _timestamp(value):
    text(value, "verification timestamp")
    normalized = value[:-1] + "+00:00" if value.endswith(("Z", "z")) else value
    when = datetime.fromisoformat(normalized)
    require(when.tzinfo and when <= datetime.now(timezone.utc), "unverifiable evidence date")
    return when


def _run(directory, receipt, revision, expected, locks, catalog):
    """Recompute eligibility and protected assertion contracts directly from full-suite checks.

    Accepts unfiltered reports (for example `tools/compliance check --all` or full suite runs
    covering the issue's suites) and validates every suite required by the issue against its
    protected lock without rejecting unrelated suites present in the same passing report.
    """
    report = load(_artifact(directory, receipt["results"]))
    require(report["build"] == revision and report["gate"] == "PASSED" and report["errors"] == [],
            "stale or failed run")
    values = report["checks"]
    cases = {c["id"]: c for c in values}
    require(len(cases) == len(values) and expected.keys() <= cases.keys(), "missing or repeated observations")
    require(not any(c.get("regression") == "REGRESSED" for c in values), "regressed observation in report")
    suites = {suite for suite, lock in locks.items() if expected.keys() & set(lock["ids"])}
    require(suites <= set(report["suites"]), "mismatched executed suites")
    by_suite = {suite: [] for suite in suites}
    for k, case in cases.items():
        suite = case["suite"]
        if suite not in suites:
            require(suite in locks and k in locks[suite]["ids"], f"{k} wrong suite")
            continue
        require(k in locks[suite]["ids"], f"{k} wrong suite")
        by_suite[suite].append(case)
    for suite, suite_cases in by_suite.items():
        raw_rows = [{f: c[f] for f in engine.FIELDS if f in c} for c in suite_cases]
        derived = engine.contract(raw_rows, catalog)
        require(derived["ids"] == locks[suite]["ids"], f"{suite} incomplete suite coverage")
        require(derived["assertions"] == locks[suite]["assertions"], f"{suite} mismatched assertion contract")
    for k, expected_actual in expected.items():
        case = cases[k]
        suite = case["suite"]
        require(case["actual"] is not None and digest(case["actual"]) == digest(expected_actual),
                f"{k} contradicts independently reviewed value")
        design, pc = case.get("design"), case["expected"]
        tolerance = case.get("tolerance", 0)
        require(type(tolerance) in (int, float) and 0 <= tolerance < float("inf"), "invalid tolerance")
        require(design is not None or pc is not None, f"{k} missing expectation")
        if k in locks[suite]["differences"]:
            require(pc is not None, f"{k} mismatched assertion contract")
        require((design is None or matches(case["actual"], design, tolerance))
                and case["compliance"] == ("UNASSESSED" if design is None else "COMPLIANT"),
                f"{k} design violation")
        parity = "UNKNOWN" if pc is None else "MATCH" if matches(case["actual"], pc, tolerance) else "DIFFERENT"
        require(case["parity"] == parity and case["regression"] == "UNCHANGED", f"{k} unsupported result")
        if parity == "DIFFERENT":
            require(digest(locks[suite]["differences"].get(k)) == digest(case["actual"]),
                    f"{k} unapproved difference")
    return digest([cases[k] for k in sorted(expected)])


def reconcile(root, rows, trusted, closing, locks, catalog=None):
    """The operator supplies a private, independently maintained store outside this checkout."""
    require(not os.environ.get("CI"), "live receipts are unavailable to CI")
    if catalog is None:
        catalog = Catalog(root)
    require(rows and all(r["proposal"] and r["support"] == "proposed" for r in rows.values()),
            "incomplete issue evidence")
    issues = {r["issue"] for r in rows.values()}
    require(len(issues) == 1, "one issue per review")
    issue = issues.pop()
    directory = trusted.resolve()
    require(not directory.is_relative_to(root.resolve()) and directory.is_dir() and
            not trusted.is_symlink() and not directory.stat().st_mode & 0o077,
            "use a private external receipt directory")
    review = load(_file(directory, "review.json"))
    exact(review, ("version", "issue", "pr", "head", "tree", "base", "baseTree", "verifier", "method",
                   "at", "objections", "outcomes", "results", "locks", "evidence"), "review")
    require(type(review["pr"]) is int and review["pr"] > 0 and review["issue"] == issue
            and type(review["version"]) is int and review["version"] == 1, "incorrect review scope")
    require(review["locks"] == digest(locks), "changed suite contracts")
    text(review["verifier"], "independent verifier")
    text(review["method"], "verification method")
    require(review["objections"] == [], "unresolved independent objection")
    reviewed = _timestamp(review["at"])
    exact(review["outcomes"], rows, "independent outcomes")
    expected = {}
    checked = set()
    for k, row in rows.items():
        claim = row["proposal"]
        result = review["outcomes"][k]
        exact(result, ("claim", "result", "controls", "evidence"), k + " verdict")
        require(result["claim"] == digest([k, claim]) and result["result"] == "supported"
                and reviewed.date().isoformat() >= claim["date"], f"{k} stale or unsupported claim")
        require(result["controls"] == {name: digest(c) for name,c in claim["controls"].items()},
                f"{k} independent challenge missing")
        require(result["evidence"] == sorted(claim["artifacts"]), f"{k} mismatched artifact bindings")
        for artifact in set(result["evidence"]) - checked:
            _artifact(directory, artifact)
            checked.add(artifact)
        require(not expected.keys() & claim["observations"].keys(), "repeated assertion")
        expected.update(claim["observations"])
    require(review["evidence"] == sorted(checked), "unassigned or duplicate evidence")
    info = _github(issue, review["pr"], rows, closing)
    require(info["author"].strip().casefold() != review["verifier"].strip().casefold(), "self review")
    allowed_reviewers = {r.strip().casefold() for r in info.get("reviewers", ())}
    require(review["verifier"].strip().casefold() in allowed_reviewers,
            "missing current independent review identity")
    for key in ("head", "tree", "base", "baseTree"):
        reference(review[key], COMMIT, key)
        require(review[key] == info[key], f"stale {key}")
    first = _run(directory, review, review["head"], expected, locks, catalog)
    if closing:
        final = load(_file(directory, "merged.json"))
        exact(final, ("review", "merge", "tree", "results", "at"), "merged receipt")
        require(final["review"] == digest(review) and final["merge"] == info["merge"]
                and final["tree"] == info["tree"] and _timestamp(final["at"]) > reviewed,
                "mismatched final receipt")
        require(first == _run(directory, final, info["merge"], expected, locks, catalog), "post-merge observations changed")
    accepted = copy.deepcopy(rows)
    for row in accepted.values():
        row.update(prReady=True, closureEligible=closing, support="merged" if closing else "reviewed",
                   missing=[] if closing else ["merged receipt"],
                   next="Reconcile issue on GitHub." if closing else "Verify the merge and repeat the issue trials.",
                   receipt=dict(**info, verifier=review["verifier"], method=review["method"],
                                at=review["at"], evidence=digest(review), final=digest(final) if closing else None))
    return accepted
