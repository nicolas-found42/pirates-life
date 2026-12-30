"""The reviewed audit inventory. A source fingerprint detects stale evidence, never parity."""

import hashlib
import json
import re
from collections import Counter
from pathlib import Path

BUILD = "86862d143146b3b0b8d92aa85747cea24333d62d"
SOURCE = re.compile(
    r"\b(?:src|game|tests|tools|docs)/[\w./-]+\.(?:cs|json|md|py|txt|tscn)\b|tools/mac/package\b"
)


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def unique(pairs):
    obj = {}
    for k, v in pairs:
        require(k not in obj, f"duplicate key {k}")
        obj[k] = v
    return obj


def load(path):
    return json.loads(path.read_bytes(), object_pairs_hook=unique)


def digest(value):
    return hashlib.sha256(
        json.dumps(value, sort_keys=True, allow_nan=False, separators=(",", ":")).encode()
    ).hexdigest()


def fingerprints(paths, root):
    return {
        p: hashlib.sha256((root / p).read_bytes()).hexdigest() if (root / p).is_file() else "absent"
        for p in sorted(paths)
    }


class Catalog:
    def __init__(self, root: Path):
        self.base = root / "compliance"
        self.inventory = load(self.base / "inventory.json")
        self.issues = load(self.base / "issues.json")
        self.areas = self.inventory["areas"]
        self.outstanding = {}
        for group in load(self.base / "outstanding.json"):
            require(
                group["method"] and len(group["required"]) >= 60 and group["records"],
                "missing evidence instructions",
            )
            for k in group["records"]:
                require(k not in self.outstanding, f"duplicate evidence route for {k}")
                self.outstanding[k] = dict(method=group["method"], required=group["required"])
        require(self.inventory["build"] == BUILD and self.inventory["tracker"] == 157, "wrong audit version")
        require(set(self.issues) == {str(n) for n in range(158, 258)}, "issue inventory changed")
        matches = self.inventory["previousMatches"]
        require(len({x["prior"] for x in matches if x["now"] == "Match"}) == 21, "historical matches missing")
        keys = set()
        for issue, data in self.issues.items():
            cases = data["criteria"]
            require(
                data["title"]
                and data["steps"]
                and all(data["steps"])
                and all(cases.values())
                and list(cases) == [str(n + 1) for n in range(len(cases))],
                f"bad issue #{issue}",
            )
            keys.update((int(issue), int(case)) for case in cases)
        require(len(keys) == 440, "acceptance criteria changed")
        schema = load(self.base / "schema/behavior.schema.json")
        self.records = {}
        owners = set()
        self.paths = {}
        for path in sorted((self.base / "behaviors").glob("*.json")):
            require(path.stem in self.areas, f"unknown area {path}")
            for r in load(path):
                k = r["id"]
                require(set(r) == set(schema["required"]), f"invalid fields for {k}")
                require(
                    re.fullmatch(path.stem + r"-\d{3}", k) and k not in self.records, f"invalid/duplicate {k}"
                )
                for name, spec in schema["properties"].items():
                    val = r[name]
                    if spec["type"] == "string":
                        require(
                            isinstance(val, str) and (name == "prior" or val.strip()), f"empty {k}.{name}"
                        )
                    if "enum" in spec:
                        require(val in spec["enum"], f"unknown {k}.{name}")
                require(
                    type(r["issue"]) is int
                    and isinstance(r["criteria"], list)
                    and r["criteria"]
                    and all(type(c) is int for c in r["criteria"])
                    and len(set(r["criteria"])) == len(r["criteria"]),
                    f"criteria missing for {k}",
                )
                owners.update((r["issue"], c) for c in r["criteria"])
                self.paths[k] = sorted(set(SOURCE.findall(r["gameSource"])))
                require(
                    self.paths[k] and not any(".." in p for p in self.paths[k]), f"invalid game source {k}"
                )
                self.records[k] = r
        require(keys == owners, f"criterion coverage changed {keys ^ owners}")
        for k, record in self.records.items():
            owner = self.records.get(record["primary"])
            require(
                owner
                and owner["primary"] == owner["id"]
                and owner["issue"] == record["issue"]
                and (k == owner["id"] or owner["criteria"] == record["criteria"]),
                f"invalid primary for {k}",
            )
        primary = [r for k, r in self.records.items() if k == r["primary"]]
        require(len(self.records) == 769 and len(primary) == 738, "audit inventory changed")
        require(
            Counter(r["classification"] for r in primary)
            == dict(Different=444, Partial=120, Extra=88, Missing=80, Unverified=5, Defect=1),
            "classification drift",
        )
        self.hash = digest([self.inventory, self.issues, self.records, schema])
        self.sources = fingerprints({p for paths in self.paths.values() for p in paths}, root)
        self.lock = load(self.base / "locks/inventory.json")
        require(self.lock["catalog"] == self.hash, "catalog changed without a reviewed migration")
        require(set(self.lock["sources"]) == set(self.sources), "source monitor inventory changed")
        self.stale = {
            k: [s for s in paths if self.sources[s] != self.lock["sources"][s]]
            for k, paths in self.paths.items()
        }

    def select(self, target=None, issue=None, area=None):
        keys = {
            k
            for k, r in self.records.items()
            if (not target or k == target.split(".")[0])
            and (not issue or issue == r["issue"])
            and (not area or area.lower() in (k[:3].lower(), self.areas[k[:3]]))
        }
        require(keys, "no such behavior, area or issue")
        return keys
