"""Audit-backed checks for loaded hull ratings and newly initialized town eras."""

import hashlib
import json
import os
import struct
import subprocess
import tempfile
from pathlib import Path
from xml.sax.saxutils import quoteattr

REFERENCE = Path("compliance/reference")
ERA_COUNTS = {1600: 28, 1620: 32, 1640: 39, 1660: 43, 1680: 42}
CURVE_ANGLES = (11.25, 33.75, 56.25, 78.75, 101.25, 123.75, 146.25, 168.75, 191.25)
TOWN_RULES = "Production Career initialization with seed 8, before advancing time"
IMAGE_BASE = 0x400000
SHIP_TABLE = 0x723B08
WIND_TABLE = 0x724239
TOWN_TABLE = 0x7242D0
CROWNS = ("Spain", "England", "France", "Netherlands", "Pirates")

PROBE = """
using System.Text.Json;
using System.Text.Json.Serialization;
using OnTheAccount.Sim;

var data = args[0];
T Load<T>(string name) => DataFile.Load<T>(Path.Combine(data, name));
var ships = Load<Dictionary<string, ShipClass>>("ships.json");
var chart = new Chart(Load<MapData>("map.json"));
var rules = new CareerRules(
    Load<CareerData>("career.json"), Load<Tuning>("tuning.json"),
    Load<WeatherTuning>("weather.json"), ships,
    Load<Dictionary<string, Temperament>>("temperaments.json"),
    Load<BoardingData>("boardings.json").Tuning, chart);
var towns = args.Skip(1).Select(int.Parse).ToDictionary(year => year, year =>
{
    var career = new Career(rules, 8, startYear: year);
    return career.State.Ports.Where(port => career.IsActivePort(port.Key)).ToDictionary(
        port => port.Key, port => new
        {
            ruler = career.RulerOf(port.Key).ToString(),
            population = port.Value.Population,
            wealth = port.Value.Wealth,
            garrison = port.Value.Garrison,
        });
});
var wind = ships.ToDictionary(ship => ship.Key, ship =>
    ShipClass.CurveAngles.Select(ship.Value.WindShare).ToArray());
var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
Console.WriteLine(JsonSerializer.Serialize(new { ships, towns, wind, ShipClass.CurveAngles }, options));
"""


def _fixture(root, name):
    file = root / REFERENCE / name
    with file.open(encoding="utf-8") as document:
        data = json.load(document, object_pairs_hook=_unique_object)
    if not data:
        raise ValueError(f"Empty reference fixture: {file}")
    return data


def _unique_object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"Duplicate JSON key: {key}")
        result[key] = value
    return result


def _fixtures(root):
    ships = _fixture(root, "ships.json")
    towns = _fixture(root, "towns.json")
    if len(ships) != 27 or {ship["record"] for ship in ships} != set(range(27)):
        raise ValueError("Ship fixture must cover 27 unique PC records")
    if len({ship["key"] for ship in ships}) != len(ships):
        raise ValueError("Duplicate ship fixture keys")
    if len(towns) != sum(ERA_COUNTS.values()) or len({(town["year"], town["key"]) for town in towns}) != len(
        towns
    ):
        raise ValueError("Town fixture must contain 184 unique town-era pairs")
    if {town["year"] for town in towns} != ERA_COUNTS.keys():
        raise ValueError("Town fixture omits an opening era")
    for year, count in ERA_COUNTS.items():
        if sum(town["year"] == year for town in towns) != count:
            raise ValueError(f"Town fixture has the wrong number of pairs for {year}")
    if len({town["key"] for town in towns}) != 44 or len({town["pcName"] for town in towns}) != 44:
        raise ValueError("Town fixture must cover 44 shared towns on both sides")
    return ships, towns


def _run(args, root):
    result = subprocess.run(args, cwd=root, capture_output=True, text=True, timeout=120)
    if result.returncode:
        raise RuntimeError(
            f"Reference probe failed with exit {result.returncode}\n{result.stdout}{result.stderr}"
        )
    return result.stdout


def _production(root, output):
    output.mkdir(parents=True, exist_ok=True)
    sim = root / "src/OnTheAccount.Sim/OnTheAccount.Sim.csproj"
    with tempfile.TemporaryDirectory(prefix="reference-static-", dir=output) as folder:
        project = Path(folder)
        (project / "Program.cs").write_text(PROBE, encoding="utf-8")
        csproj = project / "ReferenceProbe.csproj"
        csproj.write_text(
            '<Project Sdk="Microsoft.NET.Sdk">'
            "<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>"
            "<ImplicitUsings>enable</ImplicitUsings></PropertyGroup>"
            f"<ItemGroup><ProjectReference Include={quoteattr(str(sim))}/></ItemGroup></Project>",
            encoding="utf-8",
        )
        artifacts = project / "artifacts"
        _run(
            [
                "dotnet",
                "build",
                str(csproj),
                "--nologo",
                "-v",
                "quiet",
                "-c",
                "Release",
                "--artifacts-path",
                str(artifacts),
            ],
            root,
        )
        assembly = artifacts / "bin/ReferenceProbe/release/ReferenceProbe.dll"
        data = _run(["dotnet", str(assembly), str(root / "game/data"), *map(str, ERA_COUNTS)], root)
    result = json.loads(data, object_pairs_hook=_unique_object)
    if not result["ships"] or any(not result["towns"][str(year)] for year in ERA_COUNTS):
        raise ValueError("Reference probe returned an empty ship or town catalog")
    return result


def _check(id_, actual, design, source, expected=None, unit=None, tolerance=0):
    check = {"id": id_, "actual": actual, "design": design, "expected": expected, "source": source}
    if unit is not None:
        check["unit"] = unit
    if tolerance:
        check["tolerance"] = tolerance
    return check


def _ship_checks(ships, actual):
    base_handling = {ship["record"]: ship["reference"]["handling"] for ship in ships if ship["record"] < 9}
    comparable = {"hold": ("hold", "tons"), "guns": ("guns", "guns"), "crew": ("crew", "people")}
    units = {
        "speed": "m/s",
        "turning": "deg/s",
        "length": "m",
        "speedSeconds": "s",
        "helmSeconds": "s",
        "price": "pesos",
        "hull": "hits",
        "rigging": "hits",
    }
    yield _check(
        "NAV-001.data.wind_sample_angles",
        actual["curveAngles"],
        list(CURVE_ANGLES),
        "Production ShipClass.CurveAngles. Check geometry of the nine sampled wind headings.",
        list(CURVE_ANGLES),
        unit="degrees",
    )
    for ship in ships:
        key, record = ship["key"], ship["record"]
        family = record % 9
        prefix = f"NAV-{family + 1:03}.data.{key}"
        observed = actual["ships"].get(key, {})
        pc, design = ship["reference"], ship["design"]
        origin = f"Production ShipClass loaded from ships.json by DataFile. PC hull record {record}."
        for field, value in design.items():
            if field == "windCurve":
                continue
            if field == "windResponse":
                yield _check(
                    f"NAV-012.data.{key}.wind_response",
                    observed.get(field, "absent"),
                    value,
                    f"{origin} PC reference uses base-family handling {base_handling[family]} / 14.",
                    base_handling[family] / 14,
                    tolerance=0.005,
                )
                continue
            expected, unit = None, units.get(field)
            if field in comparable:
                reference_field, unit = comparable[field]
                expected = pc[reference_field]
            elif field == "minCrew":
                expected, unit = 2 * pc["size"], "people"
            source = origin if expected is not None else f"{origin} Current calibration only."
            yield _check(
                f"{prefix}.{field.lower()}", observed.get(field, "absent"), value, source, expected, unit
            )

        knots = pc["polarKnots"]
        if (
            len(knots) != len(CURVE_ANGLES)
            or len(design["windCurve"]) != len(CURVE_ANGLES)
            or max(knots) <= 0
        ):
            raise ValueError(f"Invalid wind fixture for {key}")
        configured = observed.get("windCurve", [])
        sampled = actual["wind"].get(key, [])
        for i, angle in enumerate(CURVE_ANGLES):
            source = f"{origin} PC wind sample {angle:g}° normalized by the maximum in that family row."
            expected, value = knots[i] / max(knots), design["windCurve"][i]
            yield _check(
                f"{prefix}.wind_sample_{i + 1}",
                configured[i] if i < len(configured) else "absent",
                value,
                source,
                expected,
                tolerance=0.001,
            )
            yield _check(
                f"{prefix}.wind_at_{i + 1}",
                sampled[i] if i < len(sampled) else "absent",
                value,
                f"{source} Actual from ShipClass.WindShare.",
                expected,
                tolerance=0.001,
            )


def _town_checks(towns, actual):
    all_shared = {town["key"] for town in towns}
    for year, count in ERA_COUNTS.items():
        year_rows = [town for town in towns if town["year"] == year]
        active = actual["towns"][str(year)]
        shared = sorted(key for key in active if key in all_shared)
        expected_keys = sorted(town["key"] for town in year_rows)
        prefix = f"WLD-{102 + (year - 1600) // 20}.data.{year}"
        yield _check(
            f"{prefix}.active_shared",
            shared,
            expected_keys,
            f"{TOWN_RULES}. PC scenario activity mapped to shared town keys.",
            expected_keys,
        )
        yield _check(
            f"WLD-002.data.{year}.active_markets",
            len(active),
            count + 9,
            f"{TOWN_RULES}. PC comparison includes its active main-town rows only.",
            count,
            "markets",
        )
        for town in year_rows:
            key = town["key"]
            pc, design = town["reference"], town["design"]
            port = active.get(key, {})
            source = f"{TOWN_RULES}. PC scenario table for {town['pcName']}."
            yield _check(
                f"{prefix}.{key.lower()}.ruler",
                port.get("ruler", "absent"),
                design["ruler"],
                source,
                pc["ruler"],
            )
            for field, pc_field, unit, explanation in (
                ("population", "populationSeed", "people", "pre-randomization population seed"),
                ("garrison", "soldiersSeed", "soldiers", "pre-randomization garrison seed"),
                ("wealth", "wealthIndex", "pesos", "dimensionless pre-adjustment wealth index"),
            ):
                yield _check(
                    f"{prefix}.{key.lower()}.{field}",
                    port.get(field, "absent"),
                    design[field],
                    f"{source} PC {explanation} {pc[pc_field]}. Current opening comparison only.",
                    unit=unit,
                )


def observe(root: Path, output: Path):
    """Measure the shipped rules. Original binaries are required only for revalidation."""
    ships, towns = _fixtures(root)
    production = _production(root.resolve(), output.resolve())
    yield from _ship_checks(ships, production)
    yield from _town_checks(towns, production)


def _binary(root, specification):
    override = specification.get("override")
    supplied = os.environ.get(override) if override else None
    path = root / (supplied or specification["path"])
    if not path.is_file():
        guidance = f"; set {override} to the audited executable" if override else ""
        raise FileNotFoundError(f"Missing local PC reference file {path}{guidance}")
    data = path.read_bytes()
    digest = hashlib.sha256(data).hexdigest()
    if digest != specification["sha256"]:
        raise ValueError(f"PC reference checksum mismatch for {path}: {digest}")
    return data


def _pe_section(data, address, length):
    (pe_offset,) = struct.unpack_from("<I", data, 0x3C)
    if data[:2] != b"MZ" or data[pe_offset : pe_offset + 4] != b"PE\0\0":
        raise ValueError("Expected a PE executable for the audited GOG build")
    (sections,) = struct.unpack_from("<H", data, pe_offset + 6)
    (optional_size,) = struct.unpack_from("<H", data, pe_offset + 20)
    optional = pe_offset + 24
    (magic,) = struct.unpack_from("<H", data, optional)
    if magic != 0x10B:
        raise ValueError("Expected a 32-bit PE executable for the audited GOG build")
    (image_base,) = struct.unpack_from("<I", data, optional + 28)
    rva = address - image_base
    for index in range(sections):
        offset = optional + optional_size + index * 40
        _, virtual_address, raw_size, raw_offset = struct.unpack_from("<4I", data, offset + 8)
        relative = rva - virtual_address
        if 0 <= relative and relative + length <= raw_size:
            start = raw_offset + relative
            section = data[start : start + length]
            if len(section) == length:
                return section
    raise ValueError(f"GOG reference table {address:#x} is not backed by executable file bytes")


def _pc_town_names(archive):
    _, count = struct.unpack_from("<II", archive)
    offset = 8
    for _ in range(count):
        (name_length,) = struct.unpack_from("<I", archive, offset)
        offset += 4
        name = bytes(byte - 1 for byte in archive[offset : offset + name_length] if byte > 3)
        offset += (name_length + 3) & ~3
        length, start = struct.unpack_from("<II", archive, offset + 8)
        offset += 16
        if name.lower() == b"citynames_enu.txt":
            lines = archive[start : start + length].decode("utf-16").splitlines()
            output = [line.split(",", 1)[0] for line in lines if line.strip() and not line.startswith("#")][
                :44
            ]
            if len(output) == 44 and len(set(output)) == 44:
                return output
            break
    raise ValueError("PC language archive does not contain 44 unique English town names")


def _verify_pc_tables(ships, towns, hulls, winds, scenarios, names):
    for ship in ships:
        record = ship["record"]
        size, handling, _, crew, guns, hold = struct.unpack_from("<6I", hulls, record * 68)
        polar = list(struct.unpack_from("<9b", winds, (record % 9) * 16))
        extracted = {
            "hold": hold,
            "guns": guns,
            "crew": crew,
            "size": size,
            "handling": handling,
            "polarKnots": polar,
        }
        if ship["reference"] != extracted:
            raise ValueError(f"PC hull fixture disagrees with executable data for {ship['key']}")
    by_name_year = {(row["pcName"], row["year"]): row for row in towns}
    matched = set()
    for index, name in enumerate(names):
        row = scenarios[index * 32 : (index + 1) * 32]
        (wealth,) = struct.unpack_from("<I", row, 20)
        for year in ERA_COUNTS:
            bit = (1680 - year) // 20
            available = (row[28 + bit // 2] >> (4 * (bit % 2))) & 15
            key = (name, year)
            if not available:
                continue
            extracted = {
                "ruler": CROWNS[row[12]],
                "populationSeed": row[13] * 200,
                "wealthIndex": wealth,
                "soldiersSeed": max(1, row[14]) * 20,
            }
            if key not in by_name_year or extracted != by_name_year[key]["reference"]:
                raise ValueError(f"PC scenario fixture disagrees with executable data for {name}, {year}")
            matched.add(key)
    if matched != by_name_year.keys():
        raise ValueError(
            f"Town fixture contains rows absent in the original scenario: {sorted(by_name_year.keys() - matched)}"
        )


def revalidate(root: Path, output: Path):
    """Verify local artifact hashes and reproduce the semantic reference fixtures."""
    ships, towns = _fixtures(root)
    references = _fixture(root, "pc.json")["files"]
    binaries = {name: _binary(root, spec) for name, spec in references.items()}
    image, gog = binaries["mappedImage"], binaries["gogExecutable"]
    tables = []
    for address, length in ((SHIP_TABLE, 27 * 68), (WIND_TABLE, 9 * 16), (TOWN_TABLE, 44 * 32)):
        extracted = _pe_section(gog, address, length)
        image_offset = address - IMAGE_BASE
        if extracted != image[image_offset : image_offset + length]:
            raise ValueError(f"PC data at {address:#x} differs between the mapped image and GOG executable")
        tables.append(extracted)
    names = _pc_town_names(binaries["englishArchive"])
    _verify_pc_tables(ships, towns, *tables, names)
    return {
        "verified_files": len(binaries),
        "ship_rows": len(ships),
        "wind_rows": 9,
        "town_rows": len(names),
        "town_era_rows": len(towns),
    }
