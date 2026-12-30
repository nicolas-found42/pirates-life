"""Verify bounded PC reachability evidence separately from gameplay parity."""

import hashlib
import re
import struct
import subprocess
import tempfile
from pathlib import Path

if __package__:
    from . import reference
else:
    import reference

BASE = 0x400000
TEXT = 0x401000
TEXT_SIZE = 2878602
APPEND = 0x43A970
FLEET_WRITE = 0x4088F4
# Heading, artwork, source article, inline link line, one-based focus position, anchor.
BOOK = (
    ("Dread Pirate Chris", "pedia_bonus3.dds", "Campeche", 71, 4, "."),
    ("Frank the Green Monkey", "pedia_bonus.dds", "Florida Keys", 155, 6, "."),
    ("Dead Money", "pedia_bonus2.dds", "Maracaibo", 239, 5, "."),
    ("The Sprinkler", "pedia_bonus4.dds", "San Juan", 419, 4, "."),
    ("There Are No Easter Eggs", "pedia_bonus5.dds", "St. Eustatius", 489, 3, "Easter"),
)
VIDEO = Path("resources/captures/debian-native/fast-02-governor.mkv")
VIDEO_SHA256 = "cd53b52d9496c2dc93d4ed4d9ddc8311433d3b65697e1773d6bed9bd7d7bf776"


def _require(condition, detail):
    if not condition:
        raise ValueError(f"PC reachability evidence changed: {detail}")


def _matched_bytes(image, gog, address, size):
    binary = reference._pe_section(gog, address, size)
    offset = address - BASE
    _require(binary == image[offset : offset + size], f"mapped image and GOG differ at {address:#x}")
    return binary


def _function(listing, address):
    match = re.search(rf"^//@@ {address:08x}\n(.*?)(?=^//@@ |\Z)", listing, re.M | re.S)
    _require(match is not None, f"missing listing function {address:#x}")
    return match[1]


def _direct_references(text, target):
    """Candidates for direct rel32 calls/jumps, including potential x86 false positives."""
    return [
        TEXT + match.start()
        for match in re.finditer(rb"[\xe8\xe9]", text[:-4])
        if TEXT + match.start() + 5 + struct.unpack_from("<i", text, match.start() + 1)[0] == target
    ]


def _silver_dispatches(image, gog, text, calls):
    """Recheck the reviewed x86 argument sites in build 30927, not arbitrary executable versions."""
    readers = {}
    for reader, push, address, sites in (
        (0x43B8E0, 0x43BBF6, 0x700A14, [0x43CB07, 0x43D170]),
        (0x43AA10, 0x43AD22, 0x701550, [0x407247, 0x40CE20, 0x40D1AE]),
    ):
        _require(_direct_references(text, reader) == sites, "Silver Train formatter callers")
        _require(_matched_bytes(image, gog, push, 5) == struct.pack("<BI", 0x68, address), "city format")
        readers[hex(reader)] = [hex(site) for site in sites]

    # At most sites the type is a PUSH imm8 immediately before the call.
    # These 18 sites have other instructions between the push and the call.
    distance = {
        0x4059B2: 8, 0x405A86: 14, 0x40862E: 12, 0x40F433: 14, 0x44D755: 8, 0x44D937: 8,
        0x44DB86: 4, 0x45DCB4: 13, 0x45DDE5: 8, 0x45E018: 23, 0x45EAC6: 7, 0x45F0ED: 15,
        0x45F2B8: 12, 0x45F342: 12, 0x45F47E: 8, 0x4656FC: 8, 0x46A961: 8, 0x479AD1: 12,
    }
    _require(distance.keys() | {0x45ED87, 0x460F0B} <= set(calls), "journal argument sites")
    writers = {}
    for site in calls:
        _require(_matched_bytes(image, gog, site, 5)[0] == 0xE8, "direct journal call")
        if site == 0x45ED87:
            # SETNE DL produces 0 or 1. The appender takes only the low byte.
            code = _matched_bytes(image, gog, site - 11, 11)
            _require(code[:3] == bytes.fromhex("0f 95 c2") and code[-4:] == bytes.fromhex("83 c2 21 52"),
                     "computed capture event")
            values = [0x21, 0x22]
        else:
            push = _matched_bytes(image, gog, site - distance.get(site, 2), 2)
            _require(push[0] == 0x6A, f"journal type argument at {site:#x}")
            values = [push[1]]
            if site == 0x460F0B:
                # A second predecessor pushes a different event and jumps straight to this call.
                branch = _matched_bytes(image, gog, 0x460EA2, 4)
                _require(branch == bytes.fromhex("6a 11 eb 65") and values == [0x13], "diplomacy events")
                values.append(branch[1])
        for value in values:
            writers.setdefault(f"{value:#04x}", []).append(hex(site))
    _require(writers.get("0x40") == [hex(FLEET_WRITE)], "sea convoy control")
    _require(not {"0x41", "0xc1"}.intersection(writers), "possible Silver Train dispatch")
    return {"formatter_callers": readers, "direct_call_sites_by_raw_type": writers}


def _journal(image, gog, listing, text):
    appender = _function(listing, APPEND)
    _require(
        "(&DAT_00862d10)[iVar4] = param_1;" in appender
        and "(&DAT_00862d14)[iVar3 * 7] = param_2;" in appender,
        "journal type/city write",
    )
    _matched_bytes(image, gog, APPEND, 0xA0)
    calls = _direct_references(text, APPEND)
    _require(len(calls) == 64 and FLEET_WRITE in calls, "journal appender candidate references")
    arguments = [
        line.strip()
        for line in re.findall(r"\bFUN_0043a970\(([^,\n]+)", listing)
        if not line.startswith("undefined1 ")
    ]
    constants = []
    computed = []
    for argument in arguments:
        constant = re.fullmatch(r"(0x[0-9a-f]+|[0-9]+)(?:\);)?", argument)
        if constant:
            constants.append(int(constant[1], 0))
        else:
            computed.append(argument)
    _require(
        len(computed) == 2 and 0x40 in constants and 0x41 not in constants and 0x0C not in constants,
        "journal writer argument scan",
    )
    _require("FUN_0043a970(0x40,DAT_00722a08,0,0);" in _function(listing, 0x406F60), "annual fleet writer")
    _require(
        re.search(r"case 3:.*?iVar18 / 2 < 0x73.*?FUN_0043a970\(0x40,", _function(listing, 0x406F60), re.S),
        "annual fleet news proximity gate",
    )
    control = _matched_bytes(image, gog, FLEET_WRITE - 7, 12)
    _require(
        control == bytes.fromhex("6a 00 6a 00 50 6a 40 e8 77 20 03 00"), "GOG annual fleet call arguments"
    )

    evidence = {}
    for id_, code, addresses, token, followup in (
        (
            "WLD-050",
            0x41,
            (0x700A14, 0x701550),
            b"silver train",
            "Observe an unmodified save writing event 0x41 with its city, then seek an independent dated route and an interaction. Use nearby annual fleet event 0x40 as the positive control.",
        ),
        (
            "SYT-048",
            0x0C,
            (0x700AA0, 0x7015FC),
            b"discovered",
            "Observe an unmodified save writing event 0x0c, then compare town wealth, merchant prices and the date before and after asking for news. Use an ordinary town report as a positive control.",
        ),
    ):
        immediate8 = bytes((0x6A, code))
        immediate32 = b"\x68" + struct.pack("<I", code)
        nearby_pushes = sum(
            immediate8 in text[site - TEXT - 20 : site - TEXT]
            or immediate32 in text[site - TEXT - 20 : site - TEXT]
            for site in calls
        )
        _require(nearby_pushes == 0, f"{id_} direct call argument scan")
        for handler, address in zip((0x43B8E0, 0x43AA10), addresses):
            case = _function(listing, handler).split(f"case 0x{code:x}:", 1)
            _require(
                len(case) == 2 and f"{address:08x}" in case[1].split("case ", 1)[0].lower(),
                f"{id_} case and text pointer",
            )
            phrase = _matched_bytes(image, gog, address, 27).split(b"\0", 1)[0]
            _require(token in phrase.lower(), f"{id_} addressed English text")
        evidence[id_] = {
            "status": "producer_unverified",
            "event": f"{code:#04x}",
            "formatter_entries": [hex(address) for address in (0x43B8E0, 0x43AA10)],
            "format_addresses": [hex(address) for address in addresses],
            "journal_appender": hex(APPEND),
            "candidate_direct_writer_count": len(calls),
            "literal_calls_with_this_event": constants.count(code),
            "computed_decompiler_call_sites": len(computed),
            "gog_direct_call_candidates_with_nearby_literal_push": nearby_pushes,
            "annual_fleet_control": {"routine": "0x406f60", "call": hex(FLEET_WRITE), "event": "0x40"},
            "remaining_test": followup,
        }
    evidence["WLD-050"].update(_silver_dispatches(image, gog, text, calls))
    return evidence


def _archive_file(archive, wanted):
    _, entries = struct.unpack_from("<II", archive)
    offset = 8
    for _ in range(entries):
        (size,) = struct.unpack_from("<I", archive, offset)
        offset += 4
        name = bytes(byte - 1 for byte in archive[offset : offset + size] if byte > 3)
        offset += (size + 3) & ~3
        length, start = struct.unpack_from("<II", archive, offset + 8)
        offset += 16
        if name.lower() == wanted:
            return archive[start : start + length]
    raise ValueError(f"File absent in audited archive: {wanted.decode()}")


def _book_route(lines, headings, parent, line, ordinal, anchor, target):
    start = max(n for n in headings if n < line)
    _require(headings[start] == parent, f"indexed book source {parent}")
    links = [
        (n, key.lower(), text)
        for n in range(start + 1, line + 1)
        for key, text in re.findall(r"<L:([^>]+)>(.*?)</L>", lines[n - 1])
    ]
    _require(len(links) >= ordinal, f"missing link {ordinal} on {parent}")
    number, key, text = links[ordinal - 1]
    # The reader tries the marked key first, then falls back to the ordinary title.
    names = {value.lower() for value in headings.values()}
    resolved = key + "%" if key + "%" in names else key
    _require(
        (number, text, resolved) == (line, anchor, target.lower()) and resolved in names,
        f"link {ordinal} on {parent} to {target}",
    )
    return {"from": parent, "line": line, "ordinal": ordinal, "anchor": anchor, "key": resolved}


def _book_articles(lines):
    headings = {n: s[1:].strip() for n, s in enumerate(lines, 1) if s.startswith("%")}
    groups = sum(s.startswith("%") for s in headings.values())
    hidden = sum(s.endswith("%") for s in headings.values())
    indexed = sum(not s.startswith("%") and not s.endswith("%") for s in headings.values())
    _require((len(headings), groups, hidden, indexed) == (305, 20, 49, 236), "English A–Z filter")
    records = []
    for index, (title, art, parent, link, ordinal, anchor) in enumerate(BOOK):
        line = 7 + 4 * index
        artwork = lines[line].split(",", 1)[0].strip()
        _require(headings.get(line) == title + "%" and artwork == f"#{art}", f"book bonus header {line}")
        route = _book_route(lines, headings, parent, link, ordinal, anchor, title + "%")
        records.append({"title": title, "line": line, "artwork": art, "route": route})
    _require(headings.get(32) == "Points of Sailing", "ordinary book positive control header")
    control = _book_route(lines, headings, "Barque", 890, 1, "Broad Beam Reach", "Points of Sailing")
    return {"indexed": indexed, "link_only": hidden, "groups": groups, "records": records, "control": control}


def _book(image, gog, listing, archive):
    lines = _archive_file(archive, b"opedia_enu.txt").decode("utf-16").splitlines()
    _require("s_MenuPedia_0070ce44" in _function(listing, 0x4B19E0), "pause-menu book binding")
    _require("FUN_004cb470(" in _function(listing, 0x4C9A10), "book render call")
    _matched_bytes(image, gog, 0x4C9A35, 5)
    for site, code in (
        (0x4CA4E6, "80 7d 00 25 0f 84"),  # Skip leading percent on registered headings.
        (0x4CA54B, "80 7c 38 ff 25 74"),  # Skip trailing percent.
        (0x4C7A5B, "e8 f0 e1 ff ff"),     # Link activation.
        (0x4C3F9F, "e8 1c 80 05 00 84 c0 75 0e"),  # Marked lookup, branch on success.
        (0x4C3FB1, "e8 0a 80 05 00"),     # Plain lookup.
    ):
        expected = bytes.fromhex(code)
        _require(_matched_bytes(image, gog, site, len(expected)) == expected, f"book dispatch {site:#x}")
    return {
        **_book_articles(lines),
        "status": "link_routes_verified_in_archive",
        "archive_member": "lang0.FPK/opedia_enu.txt",
        "menu_entry": "0x4b19e0",
        "render_entry": "0x4cb470",
        "prior_runtime": "All five port links and the Barque control opened in clean, restarted and "
                         "post-retirement English GOG trials. See book-links.md. This check reads files only.",
    }


def _language(image, gog, listing):
    flag = _function(listing, 0x4CE5C0)
    for marker in ("imp_GetLocalTime", "sStack_e == 9", "sStack_a == 0x13", "DAT_008cac15 = 1;"):
        _require(marker in flag, f"speech hook marker {marker}")
    hooks = _matched_bytes(image, gog, 0x70DB84, 12)
    _require(
        struct.unpack_from("<I", hooks)[0] == 0x4CE3D0 and struct.unpack_from("<I", hooks, 8)[0] == 0x4CE5C0,
        "speech vtable entries",
    )
    _matched_bytes(image, gog, 0x4CE3D0, 0x1ED)
    _matched_bytes(image, gog, 0x4CE5C0, 176)
    _matched_bytes(image, gog, 0x6BAF80, 60)
    _require(
        _matched_bytes(image, gog, 0x4CE53C, 4) == struct.pack("<I", 0x70DB98)
        and _matched_bytes(image, gog, 0x6BAFAF, 4) == struct.pack("<I", 0x70DD08),
        "speech string references",
    )
    (iat,) = struct.unpack("<I", reference._pe_section(gog, 0x6C0054, 4))
    _require(reference._pe_section(gog, BASE + iat + 2, 13) == b"GetLocalTime\0", "GOG Windows date import")
    return {
        "status": "trigger_verified_in_shipping_code_runtime_unobserved",
        "trigger": {"system_local_month": 9, "system_local_day": 19, "locale_ids": list(range(6, 12))},
        "date_hook": "0x4ce5c0",
        "formatter": "0x4ce3d0",
        "flag": "0x8cac15",
        "vtable_slots": ["0x70db84", "0x70db8c"],
        "remaining_test": "On an isolated PC, run the same save and conversation on September 18 and 19 with supported language settings. Compare dialogue, a journal entry and a menu label, then reboot the game to establish scope and persistence.",
    }


def _controller(image, gog, listing, text):
    _require(_direct_references(text, 0x4F0560) == [0x4F0391], "known reconnect routine x86 call sites")
    _require(_direct_references(text, 0x4F0320) == [0x4ACA92], "known reconnect dispatcher x86 call sites")
    _require(
        _matched_bytes(image, gog, 0x4F0338, 4) == bytes.fromhex("33 c0 74 6c"),
        "unconditional skip over call at 0x4f0391",
    )
    _matched_bytes(image, gog, 0x4F0391, 5)
    _matched_bytes(image, gog, 0x4ACA92, 5)
    _require("DAT_008cabac != 0" in _function(listing, 0x4F0560), "second player guard")
    for address in (0x7103FC, 0x710420):
        _require(_matched_bytes(image, gog, address, 12).startswith(b"Player 2"), "second player message")
    return {
        "status": "known_reconnect_route_inaccessible_in_audited_gog",
        "dispatcher_call": "0x4aca92",
        "unconditional_skip": "0x4f0338",
        "skip_destination": "0x4f03a8",
        "skipped_call": "0x4f0391",
        "reconnect_entry": "0x4f0560",
        "remaining_test": "Look for an independent indirect join path in the stock Windows shell. If one is found, independently enumerate two physical or virtual controllers and verify separate actor actions through a disconnect. The disabled reconnect path says nothing about other platform builds.",
    }


def _recorded_control(root, output):
    source = root / VIDEO
    with source.open("rb") as handle:
        digest = hashlib.sha256()
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    _require(digest.hexdigest() == VIDEO_SHA256, "recorded tavern control checksum")
    frame = Path(tempfile.mkdtemp(prefix="pc-research-", dir=output)) / "tavern-news-control.png"
    subprocess.run(
        [
            "ffmpeg",
            "-nostdin",
            "-v",
            "error",
            "-ss",
            "106.562",
            "-i",
            str(source),
            "-frames:v",
            "1",
            "-y",
            str(frame),
        ],
        cwd=root,
        check=True,
        timeout=30,
    )
    ocr = subprocess.run(
        ["tesseract", str(frame), "stdout"], cwd=root, capture_output=True, text=True, check=True, timeout=30
    )
    words = set(re.findall(r"[a-z]+", ocr.stdout.lower()))
    anchors = {"governor", "nevis", "beauty"}
    _require(anchors <= words, "recorded PC conversation OCR control")
    return {
        "recording": str(VIDEO),
        "seconds": 106.562,
        "frame": str(frame.relative_to(output)),
        "recognized_words": sorted(anchors),
        "scope": "Recorded ordinary tavern dialogue control. A targeted trigger was not exercised.",
    }


def revalidate(root: Path, output: Path):
    """Recheck local original-game evidence. The result is outside automated parity."""
    root, output = root.resolve(), output.resolve()
    specs = reference._fixture(root, "pc.json")["files"]
    image, gog, raw_listing, archive = [
        reference._binary(root, specs[key])
        for key in ("mappedImage", "gogExecutable", "decompiledListing", "englishArchive")
    ]
    listing = raw_listing.decode("utf-8")
    text = reference._pe_section(gog, TEXT, TEXT_SIZE)
    evidence = _journal(image, gog, listing, text)
    evidence["SYT-027"] = _book(image, gog, listing, archive)
    evidence["SYT-030"] = _language(image, gog, listing)
    evidence["SYT-031"] = _controller(image, gog, listing, text)
    output.mkdir(parents=True, exist_ok=True)
    return {"findings": evidence, "recorded_control": _recorded_control(root, output)}
