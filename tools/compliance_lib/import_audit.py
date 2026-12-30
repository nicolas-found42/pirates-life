"""Reproduce the versioned behavior catalog from the audit and verified issue export."""

import argparse
import csv
import hashlib
import json
import re
from collections import defaultdict
from pathlib import Path


def write(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def read_issues(folder):
    issues = {}
    for path in sorted((folder / "readback").glob("*.json")):
        receipt = json.loads(path.read_bytes())
        number = receipt["number"]
        if number == 157:
            continue
        body = path.with_suffix(".md").read_bytes()
        if hashlib.sha256(body).hexdigest() != receipt["sha256"]:
            raise ValueError(f"Saved issue #{number} differs from its verified receipt")
        text = body.decode().replace("\r", "")
        actions = text.split("## Acceptance criteria\n")[0]
        scenario = re.findall(r"^\d+\. (.+)", actions, re.M)
        section = text.split("## Acceptance criteria\n")[1].split("\n## ")[0]
        cases = re.findall(r"^- \[ \] \*\*(\d+)\.\*\* (.+)", section, re.M)
        if len(cases) != receipt["checks"] or number in issues:
            raise ValueError(f"Duplicate or incomplete issue #{number}")
        issues[number] = dict(
            title=receipt["title"], steps=scenario, criteria={key: value.strip() for key, value in cases}
        )
    return dict(sorted(issues.items()))


def convert(audit_path, folder, output):
    audit = json.loads(audit_path.read_bytes())
    issues = read_issues(folder)
    with (folder / "issue-map.csv").open(encoding="utf-8-sig") as f:
        rows = list(csv.DictReader(f))
    bindings = {r["id"]: r for r in rows}
    if len(rows) != len(bindings):
        raise ValueError("Duplicate issue ownership")
    areas = defaultdict(list)
    for finding in sorted(audit["findings"] + audit["supplement"], key=lambda f: f["id"]):
        key = finding["id"]
        row = bindings.pop(key)
        issue = int(row["issue"])
        if issues[issue]["title"] != row["title"] or row["primary"] != finding.get("primary", key):
            raise ValueError(f"{key} has conflicting owners")
        areas[key[:3]].append(
            {
                "id": key,
                "primary": row["primary"],
                "issue": issue,
                "criteria": [int(n) for n in row["criteria"].split(", ")],
                "topic": finding["topic"],
                "classification": finding["kind"],
                "intent": row["intent"].replace("Undecided", "Unspecified"),
                "review": finding.get("review", "Supporting"),
                "confidence": finding["confidence"],
                "impact": finding["impact"],
                "original": finding["original"],
                "audited": finding["ours"],
                "consequence": finding["effect"],
                "evidence": finding["basis"],
                "pcSource": finding["pc_ref"],
                "gameSource": finding["our_ref"],
                "prior": finding["prior"],
            }
        )
    if bindings:
        raise ValueError("Unmapped issue records")
    for area, records in areas.items():
        write(output / "behaviors" / (area + ".json"), records)
    write(output / "issues.json", issues)
    write(
        output / "inventory.json",
        {
            "build": audit["build"],
            "tracker": 157,
            "auditSha256": hashlib.sha256(audit_path.read_bytes()).hexdigest(),
            "mappingSha256": hashlib.sha256((folder / "issue-map.csv").read_bytes()).hexdigest(),
            "areas": {
                "ACN": "actions",
                "CAR": "career",
                "COM": "commerce",
                "NAV": "naval",
                "PLT": "politics",
                "PRS": "presentation",
                "QST": "quests",
                "SYT": "systems",
                "WLD": "world",
            },
            "previousMatches": [r for r in audit["previous"] if r["now"] == "Match"],
        },
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("audit_json", "issue_export", "output"):
        parser.add_argument(arg, type=Path)
    args = parser.parse_args()
    convert(args.audit_json, args.issue_export, args.output)
