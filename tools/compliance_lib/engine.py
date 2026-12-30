"""Compare independent observations, approved invariants, and protected history."""

import importlib
import json
import math
import os
import re
from pathlib import Path
from tempfile import TemporaryDirectory

from catalog import digest, fingerprints, load, require

FAST = ("reference", "naval", "commerce", "career", "actions", "content", "support")
SUITES = (*FAST, "rendered", "extended")
FIELDS = {"id", "source", "expected", "actual", "tolerance", "design", "unit", "complete"}


def dump(path, obj):
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(".new")
    tmp.write_text(
        json.dumps(obj, sort_keys=True, indent=2, ensure_ascii=False, allow_nan=False) + "\n",
        encoding="utf-8",
    )
    tmp.replace(path)


def numeric(v):
    return type(v) in (int, float) and math.isfinite(v)


def matches(value, expected, tolerance=0):
    if numeric(value) and numeric(expected):
        return abs(value - expected) <= tolerance
    # Distinguish JSON true from 1 even inside structured observations.
    return digest(value) == digest(expected)


def contract(raw, catalog):
    """Derive the asserted surface from this execution, excluding all observations."""
    checks = {}
    differing = {}
    for c in raw:
        key = c["id"]
        require(
            set(c) <= FIELDS
            and key not in checks
            and re.fullmatch(r"[A-Z]{3}-\d{3}\.[a-z0-9][a-z0-9_.-]*", key)
            and key.split(".")[0] in catalog.records,
            f"invalid or repeated check {key}",
        )
        require(
            isinstance(c["source"], str)
            and c["source"].strip()
            and type(c.get("complete", False)) is bool
            and ("unit" not in c or isinstance(c["unit"], str)),
            f"invalid metadata for {key}",
        )
        require(
            c["actual"] is not None and (c["expected"] is not None or c.get("design") is not None),
            f"empty measurement or expectation for {key}",
        )
        tolerance = c.get("tolerance", 0)
        require(numeric(tolerance) and tolerance >= 0, f"invalid tolerance for {key}")
        for label in ("expected", "design"):
            if c.get(label) is not None:
                require(
                    not tolerance or (numeric(c["actual"]) and numeric(c[label])),
                    f"non-numeric tolerance for {key}",
                )
        if c["expected"] is not None and not matches(c["actual"], c["expected"], tolerance):
            differing[key] = c["actual"]
        checks[key] = {k: v for k, v in c.items() if k != "actual"}
    require(checks, "empty suite")
    return {"ids": sorted(checks), "assertions": digest(checks), "differences": differing}


def measure(name, root, output, catalog, evidence=None):
    module = importlib.import_module("career" if name == "extended" else name)
    runner = module.extended if name == "extended" else module.observe
    if name == "rendered":
        from concurrent.futures import ThreadPoolExecutor
        import subprocess
        from functools import partial
        from content import visual_groups
        from encounters import visual as encounters
        from presentation import visual as scenes

        output.mkdir(exist_ok=True, parents=True)
        # Build the game assembly once up front so parallel capture workers never race on MSBuild.
        subprocess.run(
            ["dotnet", "build", str(root / "game/OnTheAccount.csproj"), "--nologo", "-v", "quiet"],
            cwd=root,
            check=True,
        )
        prior_skip = os.environ.get("OTA_GODOT_SKIP_BUILD")
        os.environ["OTA_GODOT_SKIP_BUILD"] = "1"
        try:
            with TemporaryDirectory(dir=output, prefix="captures-") as td:
                folder = Path(td)
                # Keep dependent steps together (for example, seedling delivery
                # and reload) while idle workers pick up independent captures.
                tasks = (
                    partial(runner, root, folder),
                    *visual_groups(root, folder),
                    partial(encounters, root, folder),
                    partial(scenes, root, folder),
                )
                with ThreadPoolExecutor(max_workers=min(4, os.cpu_count() or 1)) as pool:
                    obs = [item for group in pool.map(lambda fn: list(fn()), tasks) for item in group]
                from footage import collect

                frames = collect(folder, output, obs)
                if evidence is not None:
                    evidence.update(frames)
        finally:
            if prior_skip is None:
                os.environ.pop("OTA_GODOT_SKIP_BUILD", None)
            else:
                os.environ["OTA_GODOT_SKIP_BUILD"] = prior_skip
    else:
        with TemporaryDirectory(prefix=f"ota-{name}-") as tmp:
            obs = list(runner(root, Path(tmp)))
    return obs, contract(obs, catalog)


def evaluate(suite, obs, current, lock):
    require(current["ids"] == lock["ids"], f"{suite} changed its executed check inventory")
    require(
        current["assertions"] == lock["assertions"],
        f"{suite} changed an expectation, tolerance or evidence binding",
    )
    results = []
    for item in obs:
        k = item["id"]
        tolerance = item.get("tolerance", 0)
        accepted = lock["differences"]
        parity = (
            "UNKNOWN"
            if item["expected"] is None
            else ("DIFFERENT" if k in current["differences"] else "MATCH")
        )
        design = "UNASSESSED"
        if item.get("design") is not None:
            design = "COMPLIANT" if matches(item["actual"], item["design"], tolerance) else "VIOLATION"
        regression = "UNCHANGED"
        if design == "VIOLATION" or (
            parity == "DIFFERENT"
            and (k not in accepted or not matches(item["actual"], accepted[k], tolerance))
        ):
            regression = "REGRESSED"
        elif k in accepted and parity == "MATCH":
            regression = "IMPROVED"
        result = dict(
            item,
            suite=suite,
            parity=parity,
            compliance=design,
            regression=regression,
            previous=accepted.get(k, item.get("design", item["expected"])),
        )
        results.append(result)
    return sorted(results, key=lambda row: row["id"])


def fixture_hashes(root):
    return fingerprints(
        [
            "compliance/outstanding.json",
            "compliance/acceptance.json",
            *[
                p.relative_to(root).as_posix()
                for p in (root / "compliance/reference").rglob("*")
                if p.is_file()
            ],
        ],
        root,
    )


def locks_for(catalog, root):
    folder = catalog.base / "locks"
    locks = {name: load(folder / f"{name}.json") for name in SUITES}
    keys = {}
    for name, lock in locks.items():
        ids = lock["ids"]
        require(
            ids
            and ids == sorted(set(ids))
            and set(lock["differences"]) <= set(ids)
            and re.fullmatch("[0-9a-f]{64}", lock["assertions"]),
            f"bad lock {name}",
        )
        for key in ids:
            require(
                key not in keys and key.split(".")[0] in catalog.records, f"repeated or missing binding {key}"
            )
            keys[key] = name
    require(
        load(folder / "fixtures.json") == fixture_hashes(root),
        "reference inventory changed, restore or explicitly review the evidence",
    )
    pending = set(catalog.records) - {key.split(".")[0] for key in keys}
    require(
        pending == set(catalog.outstanding),
        f"review evidence routes for {sorted(pending ^ set(catalog.outstanding))}",
    )
    prior = os.environ.get("COMPLIANCE_PREVIOUS")
    if prior and (Path(prior) / "inventory.json").exists():
        compare_history(Path(prior), folder, locks)
    return locks, keys


def compare_history(prior, folder, locks):
    """A promotion can only remove outstanding exceptions. Other changes need a decision."""
    old_files = {p.name: load(p) for p in prior.glob("*.json")}
    new_files = {p.name: load(p) for p in folder.glob("*.json")}
    require(old_files.keys() <= new_files.keys(), "deleted protected file")
    review = []
    for filename, before in old_files.items():
        current = new_files[filename]
        if digest(before) == digest(current):
            continue
        if filename[:-5] in locks:
            require(set(before["ids"]) <= set(current["ids"]), f"checks removed in {filename}")
            if (
                before["assertions"] == current["assertions"]
                and before["ids"] == current["ids"]
                and all(
                    k in before["differences"] and matches(v, before["differences"][k])
                    for k, v in current["differences"].items()
                )
            ):
                continue
        review.append(filename)
    if review:
        transition = digest([old_files, new_files])
        decision = folder.parent / "decisions" / f"{transition}.json"
        require(decision.is_file(), f"review changes to {review} and record evidence in {decision.name}")
        data = load(decision)
        require(
            data.get("files") == sorted(review)
            and type(data.get("issue")) is int
            and all(
                isinstance(data.get(k), str) and len(data[k].strip()) >= 20 for k in ("reason", "evidence")
            ),
            "incomplete baseline change decision",
        )
