"""Check that isolated, deliberate regressions trip the compliance gates."""

import os
import shutil
import subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from tempfile import TemporaryDirectory

import engine
from catalog import Catalog, load, require

GUN_CHECK = "NAV-002.data.sloop.guns"
PURCHASE_CHECK = "COM-024.trade.buy_lot"
PRICE_CHECK = "COM-071.trade.buyback_ratio"
TRADE_FILE = "src/OnTheAccount.Sim/Careers/Career.Port.cs"
SHIP_FILE = "game/data/ships.json"
REFERENCE_SHIPS = "compliance/reference/ships.json"


def _capture(root: Path, snapshot: Path) -> None:
    listed = subprocess.check_output(
        ["git", "ls-files", "--cached", "--others", "--exclude-standard", "-z"],
        cwd=root,
    )
    for name in sorted(set(listed.split(b"\0")) - {b""}):
        relative = Path(os.fsdecode(name))
        source = root / relative
        if not source.exists() and not source.is_symlink():
            continue  # A tracked file deleted in the working tree stays absent.
        require(source.resolve().is_relative_to(root), f"snapshot file escapes repository: {relative}")
        require(source.is_file(), f"unsupported snapshot file: {relative}")
        destination = snapshot / relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, destination)


def _healthy(suite, root, output, catalog, lock):
    observations, surface = engine.measure(suite, root, output, catalog)
    rows = engine.evaluate(suite, observations, surface, lock)
    failures = [row["id"] for row in rows if row["regression"] == "REGRESSED"]
    require(not failures, f"{suite} healthy control already regresses: {failures}")
    return observations, {row["id"]: row for row in rows}


def _outcome(suite, root, output, catalog, lock, healthy, check):
    observations, surface = engine.measure(suite, root, output, catalog)
    rows = {row["id"]: row for row in engine.evaluate(suite, observations, surface, lock)}
    require(check in rows and check in healthy, f"{suite} did not execute {check}")
    control, mutant = healthy[check], rows[check]
    require(
        control["compliance"] == "COMPLIANT"
        and mutant["compliance"] == "VIOLATION"
        and mutant["regression"] == "REGRESSED"
        and not engine.matches(mutant["actual"], control["actual"], control.get("tolerance", 0)),
        f"{check} mutant did not produce the expected observed regression",
    )
    return {
        "check": check,
        "control": control["actual"],
        "mutant": mutant["actual"],
        "failure": mutant["regression"],
        "compliance": mutant["compliance"],
    }


def _guard(name, action, reason):
    try:
        action()
    except ValueError as exc:
        require(str(exc) == reason, f"{name} failed for an unexpected reason: {exc}")
        return {"mutation": name, "control": "PASSED", "failure": str(exc)}
    raise ValueError(f"{name} survived mutation testing")


def _guns(root, output, lock):
    catalog = Catalog(root)
    _, healthy = _healthy("reference", root, output, catalog, lock)
    path = root / SHIP_FILE
    data = load(path)
    require(data["sloop"]["guns"] == 12, "Sloop gun mutation needs the audited 12-gun control")
    data["sloop"]["guns"] = 14
    engine.dump(path, data)
    case = _outcome("reference", root, output, catalog, lock, healthy, GUN_CHECK)
    require(
        (case["control"], case["mutant"]) == (12, 14),
        "Sloop gun mutation did not reach the production ship loader",
    )
    return {"mutation": "Raise live Sloop capacity from 12 to 14 guns", "file": SHIP_FILE, **case}


def _commerce(root, output, lock):
    catalog = Catalog(root)
    observations, healthy = _healthy("commerce", root, output, catalog, lock)
    widened = [
        dict(row, tolerance=max(0.5, row.get("tolerance", 0) * 2)) if row["id"] == PRICE_CHECK else row
        for row in observations
    ]
    tolerance = _guard(
        f"Widen tolerance of {PRICE_CHECK}",
        lambda: engine.evaluate("commerce", widened, engine.contract(widened, catalog), lock),
        "commerce changed an expectation, tolerance or evidence binding",
    )
    remaining = [row for row in observations if row["id"] != PURCHASE_CHECK]
    removed = _guard(
        f"Remove executed assertion {PURCHASE_CHECK}",
        lambda: engine.evaluate("commerce", remaining, engine.contract(remaining, catalog), lock),
        "commerce changed its executed check inventory",
    )
    path = root / TRADE_FILE
    source = path.read_text(encoding="utf-8")
    transfer = "            Company.Cargo[good] += lot.Tons;"
    require(source.count(transfer) == 1, "purchase cargo mutation needs one production transfer")
    path.write_text(
        source.replace(transfer, "            // Mutation: debit the purchase without crediting cargo."),
        encoding="utf-8",
    )
    case = _outcome("commerce", root, output, catalog, lock, healthy, PURCHASE_CHECK)
    control, mutant = case["control"], case["mutant"]
    require(
        control["cargoMoved"] == 5 and mutant == {**control, "cargoMoved": 0},
        "purchase mutation failed to isolate the lost cargo credit",
    )
    purchase = {
        "mutation": "Debit a five-ton sugar purchase without crediting cargo",
        "file": TRADE_FILE,
        **case,
    }
    return [purchase, tolerance, removed]


def _integrity(root):
    catalog = Catalog(root)
    engine.locks_for(catalog, root)

    path = catalog.base / "behaviors/NAV.json"
    original = path.read_bytes()
    inventory = load(path)
    next(row for row in inventory if row["id"] == "NAV-002")["audited"] = "The Sloop mounts fourteen guns."
    engine.dump(path, inventory)
    try:
        inventory_result = _guard(
            "Rewrite the NAV-002 audit observation without a reviewed migration",
            lambda: Catalog(root),
            "catalog changed without a reviewed migration",
        )
    finally:
        path.write_bytes(original)

    path = root / REFERENCE_SHIPS
    ships = load(path)
    sloop = next(ship for ship in ships if ship["key"] == "sloop")
    sloop["reference"]["guns"] += 1
    engine.dump(path, ships)
    fixtures = _guard(
        "Change the locked PC Sloop gun fixture",
        lambda: engine.locks_for(Catalog(root), root),
        "reference inventory changed, restore or explicitly review the evidence",
    )
    return [inventory_result, fixtures]


def run(root: Path, output: Path) -> None:
    """Reject each mutant for its own measured regression or integrity violation."""
    root = root.resolve()
    output = output.resolve()
    require(
        not output.is_relative_to(root / "compliance"), "write mutation reports outside the approved catalog"
    )
    with TemporaryDirectory(prefix="ota-mutations-") as temporary:
        scratch = Path(temporary)
        checkout = scratch / "control"
        _capture(root, checkout)
        catalog = Catalog(checkout)
        locks, _ = engine.locks_for(catalog, checkout)

        guns = scratch / "guns"
        commerce = scratch / "commerce"
        shutil.copytree(checkout, guns)
        shutil.copytree(checkout, commerce)
        with ThreadPoolExecutor(max_workers=2) as pool:
            gun_test = pool.submit(_guns, guns, scratch / "gun-results", locks["reference"])
            purchase_test = pool.submit(_commerce, commerce, scratch / "commerce-results", locks["commerce"])
            integrity = _integrity(checkout)
            results = [gun_test.result(), *purchase_test.result(), *integrity]

    report = output / "mutation-results.json"
    engine.dump(report, {"gate": "PASSED", "mutations": results})
    print(f"Rejected {len(results)} mutations. See {report}.", flush=True)
