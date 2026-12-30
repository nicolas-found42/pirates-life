"""Criterion inventory and candidate decisions. Offline data cannot authorize closure."""

from collections import defaultdict
from datetime import date
import re

from catalog import digest, load, require

GAMEPLAY = {"fixed", "implemented", "verified_existing", "deliberately_retained"}
RESEARCH = {"research_resolved", "confirmed_inaccessible", "bounded_inconclusive"}
# The question and its allowed stopping point are part of the pinned issue, not
# a caller-supplied switch. These two investigations explicitly allow a bound.
BOUNDED = {"159.1", "159.3", "163.1", "163.3"}
DIMENSIONS = ("saves", "coldReload", "reentry", "input", "rendering", "timing", "audio",
              "hardware", "edgeCases", "adjacentFlows")
ORIGINAL = ("edition", "build", "source", "confidence", "trigger", "checkpoint", "inputs",
            "expected", "observed", "limits", "nextTest")
CURRENT = ("setup", "route", "information", "consequence", "before", "after", "design",
           "rationale", "change", "files")
HASH = re.compile("[a-f0-9]{64}")
COMMIT = re.compile("[a-f0-9]{40}")


def exact(value, keys, label):
    require(isinstance(value, dict) and set(value) == set(keys), f"wrong fields in {label}")


def text(value, label):
    require(isinstance(value, str) and value.strip() and value.strip().lower() not in
            {"n/a", "none", "unknown", "pending", "tbd", "todo", "-"}, f"missing {label}")


def unique_list(value, label, allow_empty=False):
    require(isinstance(value, list) and (allow_empty or value), f"missing {label}")
    for item in value:
        text(item, label)
    require(len(value) == len(set(value)), f"duplicate {label}")


def reference(value, pattern, label):
    require(isinstance(value, str) and pattern.fullmatch(value) and len(set(value)) > 1,
            f"invalid {label}")


def _fields(value, keys, label):
    exact(value, keys, label)
    for key in keys:
        text(value[key], f"{label}.{key}")


def _proposal(row, proposed):
    key = row["id"]
    exact(proposed, ("scope", "disposition", "original", "current", "conditions", "controls",
                     "trials", "commands", "observations", "artifacts", "environment", "date"), key)
    require(proposed["scope"] == row["scope"], f"{key} evidence scope changed")
    outcome = proposed["disposition"]
    require(outcome in (RESEARCH if row["research"] else GAMEPLAY), f"{key} unsupported disposition")
    original = proposed["original"]
    if row["issue"] == 158 and "inapplicable" in original:
        # WLD-101 is a contradiction between our menu and action, with no PC price contract.
        _fields(original, ("inapplicable",), key + " original")
    else:
        _fields(original, ORIGINAL, key + " original")
    _fields(proposed["current"], CURRENT, key + " current")
    exact(proposed["conditions"], DIMENSIONS, key + " applicability")
    for field, observation in proposed["conditions"].items():
        if isinstance(observation, dict) and "inapplicable" in observation:
            require(field not in {"edgeCases", "adjacentFlows"}, f"{key} missing {field}")
            _fields(observation, ("inapplicable",), key + " " + field)
        else:
            _fields(observation, ("method", "result"), key + " " + field)
    unique_list(proposed["commands"], "reproduction commands")
    text(proposed["environment"], "test environment")
    require(isinstance(proposed["date"], str) and date.fromisoformat(proposed["date"]) <= date.today(),
            "invalid evidence date")
    artifacts = proposed["artifacts"]
    unique_list(artifacts, "evidence hashes")
    for sha in artifacts:
        reference(sha, HASH, "evidence hash")
    # Link every required trial to an actual artifact. Reuse is explicit.
    trials = proposed["trials"]
    exact(trials, row["trials"], key + " trials")
    require(all(sha in artifacts for sha in trials.values()), f"{key} missing trial evidence")
    if outcome == "bounded_inconclusive":
        require(key in BOUNDED, f"{key} no bounded outcome authorized")
        require(original["nextTest"].strip() != original["limits"].strip(), f"{key} next test missing")
    if outcome == "fixed":
        require(proposed["current"]["before"] != proposed["current"]["after"], f"{key} no failure reproduced")
    exact(proposed["observations"], row["checks"], key + " asserted checks")
    controls = proposed["controls"]
    exact(controls, row["checks"] or [key], key + " controls")
    for check, trial in controls.items():
        exact(trial, ("positive", "negative", "fault", "expectedFailure", "observedFailure", "restored"), check)
        text(trial["fault"], "deliberate fault")
        text(trial["expectedFailure"], "expected failure")
        require(trial["expectedFailure"] == trial["observedFailure"], f"{check} wrong failure")
        require(
            trial["negative"] in artifacts
            and trial["negative"] not in (trial["positive"], trial["restored"])
            and trial["negative"] not in set(trials.values()),
            f"{check} missing distinct negative evidence",
        )
        require(trial["positive"] in artifacts and trial["restored"] in artifacts,
                f"{check} unsupported positive or restored control")


def inventory(catalog, bindings, manifest=None):
    """Join protected requirements and findings; never infer acceptance from record counts."""
    data = load(catalog.base / "acceptance.json") if manifest is None else manifest
    exact(data, ("version", "catalog", "scope", "plans", "proposals", "blockers"), "acceptance manifest")
    require(type(data["version"]) is int and data["version"] == 1 and data["catalog"] == catalog.hash,
            "unsupported matrix version or changed catalog")
    links = defaultdict(list)
    checks = defaultdict(list)
    for check in bindings:
        checks[check.partition(".")[0]].append(check)
    for name, record in catalog.records.items():
        for num in record["criteria"]:
            links[f"{record['issue']}.{num}"].append(name)

    plans, proposals = data["plans"], data["proposals"]
    require(isinstance(plans, dict) and isinstance(proposals, dict) and
            proposals.keys() <= plans.keys() <= links.keys(), "unknown or unplanned criterion")
    blockers = data["blockers"]
    require(isinstance(blockers, dict) and blockers.keys() <= links.keys() and
            not blockers.keys() & proposals.keys(), "unknown or contradictory blocker")
    rows, scopes, owners = {}, {}, {}
    for n, issue in catalog.issues.items():
        for i, requirement in issue["criteria"].items():
            key = f"{n}.{i}"
            names = sorted(links[key])
            records = [catalog.records[k] for k in names]
            primary = [r["id"] for r in records if r["primary"] == r["id"]]
            supporting = sorted(set(names) - set(primary))
            require(primary and len(names) == len(set(names)), f"missing or repeated links at {key}")
            scope = dict(primary=primary, supporting=supporting)
            scopes[key] = digest([requirement, scope])
            available = sorted(check for k in names for check in checks[k])
            plan = plans.get(key)
            if plan is not None:
                exact(plan, ("checks", "route", "observed", "next", "at", "source"), key + " plan")
                for field in ("route", "observed", "next", "source"):
                    text(plan[field], key + " " + field)
                reference(plan["at"], COMMIT, key + " observation revision")
                unique_list(plan["checks"], key + " checks", allow_empty=True)
                for check in plan["checks"]:
                    require(check in available and check not in owners, f"{key} repeated or unrelated check {check}")
                    owners[check] = key
            trials = {f"{n}.step.{j}": step for j, step in enumerate(issue["steps"], 1)}
            proposed = proposals.get(key)
            row = dict(id=key, issue=int(n), requirement=requirement, owner=f"#{n}", **scope,
                       research=all(r["classification"] == "Unverified" for r in records),
                       decision=issue["title"], consequences={r["id"]: r["consequence"] for r in records},
                       registered=available, checks=plan["checks"] if plan else [], trials=trials,
                       plan=plan, proposal=proposed, next=plan["next"] if plan else requirement,
                       missing=[] if proposed else ["evidence proposal"], support="pending",
                       disposition="pending", prReady=False, closureEligible=False)
            row["requiredEvidence"] = {
                k: catalog.outstanding.get(k, {"method": "Replay and inspect coverage",
                    "required": f"Check {catalog.records[k]['topic']} against criterion {key}. " + requirement})
                for k in names
            }
            row["scope"] = digest([key, scopes[key], records, trials, available, plan])
            if key in proposals:
                require(proposed is not None, f"empty proposal for {key}")
                _proposal(row, proposed)
                row.update(disposition=proposed["disposition"], support="proposed",
                           next="Verify independent controls and reconcile the live review.",
                           missing=["independent review", "live reconciliation", "merged receipt"])
            if key in blockers:
                block = blockers[key]
                _fields(block, ("reason", "attempts", "owner", "next", "revisit"), key + " blocker")
                row.update(disposition="blocked", support="blocked", blocker=block, owner=block["owner"],
                           next=block["next"], missing=[block["reason"]])
            rows[key] = row
    require(data["scope"] == digest(scopes), "criterion inventory changed")
    require(set(rows) == set(links), "orphaned criteria")
    for row in rows.values():
        if row["proposal"]:
            require(set(row["registered"]) <= owners.keys(), f"{row['id']} unowned checks")
    return rows


def render(rows, output, issue=None):
    """All presentations use the same decision objects, including refusal reasons."""
    from engine import dump
    data = list(rows.values())
    known = {k for r in data for k in r["registered"]}
    owned = {k for r in data for k in r["checks"]}
    counts = dict(issues=len({r["issue"] for r in data}), criteria=len(data),
                  registered=len(known), assigned=len(owned), prReady=sum(r["prReady"] for r in data),
                  closureEligible=sum(r["closureEligible"] for r in data))
    dump(output / "acceptance.json", dict(version=1, totals=counts, rows=rows))
    label = f"#{issue}" if issue else "all audit issues"
    summary = (f"{label} · {len(data)} criteria · {len(owned)}/{len(known)} registered checks assigned"
               f" · {counts['prReady']} PR-ready · {counts['closureEligible']} closure-eligible")
    print(summary)
    matrix = ["# Acceptance matrix", "", summary]
    pr = ["## Acceptance evidence", "", summary]
    closure = ["## Closure evidence", "", summary]
    if not all(r["closureEligible"] for r in data):
        closure += ["", "**Closure blocked.** Review the missing evidence below."]
    for row in data:
        key, plan = row["id"], row["plan"]
        title = f"{key} · {row['requirement']}"
        status = f"{row['disposition']} · {row['support']}"
        missing = ", ".join(row["missing"])
        note = f"Missing {missing}. {row['owner']} — {row['next']}" if missing else row["next"]
        details = ["", f"### {title}", "", status, "", "Findings " + ", ".join(
            row["primary"] + row["supporting"]), "",
            "Assigned checks " + (", ".join(row["checks"]) or "—"), ""]
        if plan:
            details.extend([f"Earlier observation at `{plan['at']}` · {plan['observed']}", ""])
        if row.get("receipt"):
            details.extend([f"Review of `{row['receipt']['head']}` · {row['receipt']['verifier']}", ""])
        matrix.extend([*details, note])
        pr.extend(["", f"- [{'x' if row['prReady'] else ' '}] {title}", f"  {status}. {note}"])
        if row["closureEligible"]:
            receipt = row["receipt"]
            note = (f"{row['proposal']['current']['after']} PR #{receipt['pr']} merged at "
                    f"`{receipt['merge']}`. Evidence `{receipt['evidence']}`.")
        closure.extend(["", f"- **{key}** · {status}. {note}"])
    for name, parts in (("acceptance", matrix), ("pr", pr), ("closure", closure)):
        (output / (name + ".md")).write_text("\n".join(parts) + "\n", encoding="utf-8")
