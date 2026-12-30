"""Summarize measured results separately from unresolved scope and stale references."""

import csv
import json
import os
import subprocess
from collections import Counter, defaultdict
from datetime import datetime, timezone
from pathlib import Path

from catalog import load, require
from engine import dump

REPO = "https://github.com/nicolas-found42/pirates-life/issues/"


def revision(root):
    override = os.environ.get("COMPLIANCE_REVISION")
    if override:
        return override

    def git(*args):
        return subprocess.check_output(["git", *args], cwd=root, text=True).strip()

    return git("rev-parse", "HEAD") + ("+local" if git("status", "--porcelain") else "")


def _validate_results(results, bindings):
    seen = set()
    for r in results:
        cid = r["id"]
        require(cid not in seen, f"duplicate check result in report: {cid}")
        require(cid in bindings, f"unknown check result in report: {cid}")
        seen.add(cid)


def aggregate(catalog, selected, results, bindings):
    _validate_results(results, bindings)
    by_key = defaultdict(list)
    for r in results:
        by_key[r["id"].split(".")[0]].append(r)
    required = Counter(k.split(".")[0] for k in bindings)
    for k in sorted(selected):
        spec, cases = catalog.records[k], by_key[k]
        ran = len(cases)
        reference = [x for x in cases if x["expected"] is not None]
        complete = bool(ran) and ran == required[k] and all(x.get("complete") for x in cases)
        # One measurement is not evidence for all claims in a multi-part audit ID.
        parity = "EXTRA" if spec["classification"] == "Extra" else "UNKNOWN"
        if reference and spec["classification"] not in ("Extra", "Unverified"):
            kinds = {x["parity"] for x in reference}
            if "DIFFERENT" in kinds:
                parity = "PARTIAL" if "MATCH" in kinds else "DIFFERENT"
            elif complete and spec["review"] == "Supported":
                parity = "MATCH"
            else:
                parity = "PARTIAL"
        design = (
            "RESEARCH_REQUIRED"
            if spec["review"] in ("Check evidence", "Check reachability")
            else "DECISION_REQUIRED"
        )
        if any(x["compliance"] == "VIOLATION" for x in cases):
            design = "VIOLATION"
        elif complete and all(x["compliance"] == "COMPLIANT" for x in cases):
            design = "COMPLIANT"
        elif any(x["compliance"] == "COMPLIANT" for x in cases):
            design = "PARTIAL"
        progress = {x["regression"] for x in cases}
        delta = "UNCHANGED"
        if "REGRESSED" in progress:
            delta = "REGRESSED"
        elif "IMPROVED" in progress:
            delta = "IMPROVED"
        elif ran < required[k] or not ran:
            delta = "STALE" if catalog.stale[k] else "NOT_RUN"
        yield dict(
            spec,
            parity=parity,
            compliance=design,
            regression=delta,
            observed=ran,
            required=required[k],
            complete=complete,
            changedSources=catalog.stale[k],
            remaining=catalog.outstanding.get(k),
        )


def summarize(root, catalog, selected, names, results, bindings, errors, contracts=None):
    _validate_results(results, bindings)
    results.sort(key=lambda c: c["id"])
    records = list(aggregate(catalog, selected, results, bindings))
    primary = [r for r in records if r["id"] == r["primary"]]
    gameplay_primary = [r for r in primary if r["classification"] != "Unverified"]
    research_primary = [r for r in primary if r["classification"] == "Unverified"]
    issues = {str(r["issue"]): catalog.issues[str(r["issue"])] for r in records}
    failures = [x for x in results if x["regression"] == "REGRESSED"]
    improved = [x for x in results if x["regression"] == "IMPROVED"]
    # An issue is eligible for review only when all linked records have complete
    # measurements. Never close a ticket from this report or use it as manual evidence.
    for number, issue in issues.items():
        assigned = [r for r in records if str(r["issue"]) == number]
        issue = dict(issue)
        issues[number] = issue
        owners = {k for k, r in catalog.records.items() if str(r["issue"]) == number}
        issue["measured"] = sum(bool(r["observed"]) for r in assigned)
        issue["owners"] = len(owners)
        # A selection may omit other owners of a criterion. Never award a full
        # result from a subset or from historical prose.
        outcomes = {}
        for index in issue["criteria"]:
            required = sorted(k for k in owners if int(index) in catalog.records[k]["criteria"])
            seen = [r for r in assigned if r["id"] in required]
            measured = sum(bool(r["observed"]) for r in seen)
            status = "PARTIAL" if measured else "NOT_RUN"
            if any(r["regression"] == "REGRESSED" for r in seen):
                status = "FAILED"
            elif (
                not errors
                and len(seen) == len(required)
                and all(
                    r["complete"]
                    and r["regression"] == "UNCHANGED"
                    and (r["compliance"] == "COMPLIANT" or r["parity"] == "MATCH")
                    for r in seen
                )
            ):
                status = "READY_FOR_REVIEW"
            outcomes[index] = dict(status=status, records=required, measured=measured)
        issue["outcomes"] = outcomes
        issue["readyForReview"] = all(x["status"] == "READY_FOR_REVIEW" for x in outcomes.values())
    state = "FAILED" if failures or errors else "PROMOTION_REQUIRED" if improved else "PASSED"
    return dict(
        build=revision(root),
        at=datetime.now(timezone.utc).isoformat(),
        gate=state,
        suites=list(names),
        contracts=dict(contracts) if contracts else {},
        errors=errors,
        checks=results,
        records=records,
        issues=issues,
        areas=catalog.areas,
        historical=catalog.inventory["previousMatches"],
        research={
            item["id"]: item
            for item in load(catalog.base / "reference/content-reachability.json")["records"]
            if item["id"] in selected
        },
        totals=dict(
            primary=len(primary),
            supporting=len(records) - len(primary),
            exercised=sum(bool(r["observed"]) for r in primary),
            supportingExercised=sum(bool(r["observed"]) for r in records if r["id"] != r["primary"]),
            complete=sum(r["complete"] for r in primary),
            checks=len(results),
            stale=sum(bool(r["changedSources"]) for r in records),
            pending=sum(r["required"] - r["observed"] for r in records),
            parity=Counter(r["parity"] for r in primary),
            comparisons=Counter(r["parity"] for r in results),
            design=Counter(r["compliance"] for r in results),
            criteria=Counter(c["status"] for issue in issues.values() for c in issue["outcomes"].values()),
            failed=len(failures),
            improved=len(improved),
            gameplay=dict(
                total=len(gameplay_primary),
                exercised=sum(bool(r["observed"]) for r in gameplay_primary),
                complete=sum(r["complete"] for r in gameplay_primary),
                parity=Counter(r["parity"] for r in gameplay_primary),
                compliance=Counter(r["compliance"] for r in gameplay_primary),
            ),
            research=dict(
                total=len(research_primary),
                exercised=sum(bool(r["observed"]) for r in research_primary),
                complete=sum(r["complete"] for r in research_primary),
            ),
            automation=dict(
                registered=len(bindings),
                executed=len(results),
                passed=len(results) - len(failures),
                failed=len(failures),
                improved=len(improved),
                unmeasuredPrimary=sum(not r["required"] for r in primary),
                bySuite=Counter(r["suite"] for r in results),
            ),
        ),
    )


def compact(value):
    text = json.dumps(value, ensure_ascii=False)
    return (
        text[:165]
        .replace("<", "&lt;")
        .replace(">", "&gt;")
        .replace("|", "&#124;")
        .replace("`", "'")
        .replace("\n", " ")
    )


def markdown(report):
    t = report["totals"]
    gp = t.get("gameplay")
    res = t.get("research")
    auto = t.get("automation")
    lines = [
        f"## Behavior checks · {report['gate']}",
        "",
        f"Revision `{report['build']}` · {', '.join(report['suites'])}",
        "",
        f"Measurements {t['checks']} · Regressions {t['failed']} · Improvements {t['improved']}",
        f"Exercised {t['exercised']}/{t['primary']} primary and "
        f"{t['supportingExercised']}/{t['supporting']} supporting records. "
        f"Full primary coverage {t['complete']}/{t['primary']}.",
    ]
    if gp and res and auto:
        suite_counts = ", ".join(f"{k}={v}" for k, v in sorted(auto["bySuite"].items())) or "none"
        lines.extend(
            [
                f"Gameplay delivery scope (excluding research): {gp['exercised']}/{gp['total']} exercised, "
                f"{gp['complete']}/{gp['total']} complete.",
                f"Research scope (tracked separately): {res['exercised']}/{res['total']} exercised, "
                f"{res['complete']}/{res['total']} complete.",
                f"Automation: {auto['executed']}/{auto['registered']} registered checks executed "
                f"({suite_counts}); {auto['unmeasuredPrimary']} primary records unmeasured.",
            ]
        )
    lines.extend(
        [
            f"Outside this run {t['pending']} · Records citing changed files {t['stale']}",
            "",
            "Partial coverage and untested findings remain open in the [audit tracker](" + REPO + "157).",
        ]
    )
    for error in report["errors"]:
        lines.append(f"\n- Runner error `{compact(error)}`")
    changes = [c for c in report["checks"] if c["regression"] != "UNCHANGED"]
    if changes:
        records = {r["id"]: r for r in report["records"]}
        lines.extend(["", "| Check | PC | Previous | Observed | Result |", "|---|---|---|---|---|"])
        for c in changes[:40]:
            issue = records[c["id"].split(".")[0]]["issue"]
            values = " | ".join(compact(c[f]) for f in ("expected", "previous", "actual"))
            lines.append(f"| [{c['id']}]({REPO}{issue}) | {values} | {c['regression']} |")
        if t["improved"]:
            lines.extend(
                ["", "Review improved cases and run `tools/compliance promote` to protect the new matches."]
            )
    return "\n".join(lines) + "\n"


def save(report, output):
    dump(output / "results.json", report)
    with (output / "coverage.csv").open("w", encoding="utf-8", newline="") as stream:
        columns = [
            "id",
            "primary",
            "issue",
            "criteria",
            "classification",
            "observed",
            "required",
            "complete",
            "parity",
            "compliance",
            "regression",
            "changedSources",
        ]
        writer = csv.DictWriter(stream, fieldnames=columns, extrasaction="ignore")
        writer.writeheader()
        for row in report["records"]:
            writer.writerow(
                {
                    k: ", ".join(map(str, v)) if isinstance(v, list) else v
                    for k, v in row.items()
                    if k in columns
                }
            )
    with (output / "criteria.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["issue", "criterion", "status", "records", "measured", "requirement"])
        for number, issue in sorted(report["issues"].items()):
            for index, outcome in issue["outcomes"].items():
                writer.writerow(
                    [
                        number,
                        index,
                        outcome["status"],
                        ", ".join(outcome["records"]),
                        outcome["measured"],
                        issue["criteria"][index],
                    ]
                )
    md = markdown(report)
    (output / "summary.md").write_text(md, encoding="utf-8")
    history_path = output / "history.json"
    history = json.loads(history_path.read_bytes()) if history_path.is_file() else []
    history.append({k: report[k] for k in ("build", "at", "gate", "totals", "suites")})
    dump(history_path, history[-100:])
    write_page(report, history, output)
    print(md)
    print(f"Report at {output / 'index.html'}", flush=True)
    if os.getenv("GITHUB_STEP_SUMMARY"):
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as f:
            f.write(md)


def write_page(report, history, output):
    template = Path(__file__).with_name("report.html").read_text(encoding="utf-8")
    payload = json.dumps([report, history[-100:]], ensure_ascii=False).replace("<", "\\u003c")
    (output / "index.html").write_text(template.replace("__DATA__", payload), encoding="utf-8")
