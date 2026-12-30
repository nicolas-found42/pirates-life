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


def _silver_dispatches(image, gog, text, writers):
    """Recheck the reviewed x86 argument sites in build 30927, not arbitrary executable versions."""
    readers = {}
    for reader, push, address, sites in (
        (0x43B8E0, 0x43BBF6, 0x700A14, [0x43CB07, 0x43D170]),
        (0x43AA10, 0x43AD22, 0x701550, [0x407247, 0x40CE20, 0x40D1AE]),
    ):
        _require(_direct_references(text, reader) == sites, "Silver Train formatter callers")
        _require(_matched_bytes(image, gog, push, 5) == struct.pack("<BI", 0x68, address), "city format")
        readers[hex(reader)] = [hex(site) for site in sites]
    _require(writers.get("0x40") == [hex(FLEET_WRITE)], "sea convoy control")
    _require(not {"0x41", "0xc1"}.intersection(writers), "possible Silver Train dispatch")
    return {"formatter_callers": readers, "direct_call_sites_by_raw_type": writers}


def _journal_writers(image, gog, calls):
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
    return writers


def _gold_reports(image, gog, writers):
    # The log readers can clear bit 7. Account for the hidden form too.
    _require(not {"0x0c", "0x8c"}.intersection(writers), "possible gold report writer")
    _require(writers.get("0x03") == ["0x44d755", "0x460b6f"], "immigration writers")
    _require(writers.get("0x05") == ["0x44db86", "0x44dc26", "0x460b25"], "governor writers")
    cases = {}
    for reader, selectors, targets, case, city, address in (
        ("journal", 0x43C95C, 0x43C8AC, 0x43BB02, "8d 0c 7f 8d 14 8d", 0x700AA0),
        ("news", 0x43B81C, 0x43B76C, 0x43AC2E, "8d 04 76 8d 0c 85", 0x7015FC),
    ):
        slot = _matched_bytes(image, gog, selectors + (0x0C - 3), 1)[0]
        target = _matched_bytes(image, gog, targets + 4 * slot, 4)
        _require(slot == 8 and target == struct.pack("<I", case), f"gold {reader} switch")
        code = _matched_bytes(image, gog, case, 33)
        _require(code[:10] == bytes.fromhex(city) + struct.pack("<I", 0x8DBD08)
                 and code[28:] == struct.pack("<BI", 0x68, address), f"gold {reader} city and format")
        cases[reader] = hex(case)

    # Recheck the reviewed gates in 30927. These code sites cannot establish
    # which route ran in a particular career. See gold-reports.md for trials.
    for site, instructions, meaning in (
        (0x407116, "80 b9 10 2d 86 00 23 75 01 4f", "skip one trailing town entry"),
        (0x407247, "e8 c4 37 03 00", "tavern report reader"),
        (0x460AB2, "b9 05 00 00 00", "monthly event upper index"),
        (0x460AD4, "83 c0 fd 3b c1 0f 87 01 01 00 00", "monthly event range"),
        (0x460BE0, "66 c7 45 00 ff ff", "clear out-of-range event"),
        (0x44C951, "83 c0 fd 83 f8 08 0f 87 a3 04 00 00", "bartender reply range"),
        (0x44D74A, "80 c3 0a 6a 03 88 98 75 0b 86 00", "immigration population and type"),
        (0x44D75D, "be 01 00 00 00 8b c7 e8 57 7a fb ff", "favorable faction mark"),
        (0x44DBFA, "99 2b c2 d1 f8 89 01", "halve prosperity on governor loss"),
        (0x44DC0B, "85 c0 74 09 83 f8 03 0f 85 a5 0c 00 00", "governor loss report reasons"),
    ):
        expected = bytes.fromhex(instructions)
        _require(_matched_bytes(image, gog, site, len(expected)) == expected, meaning)
    return {
        "status": "bounded_inconclusive",
        "case_targets": cases,
        "reviewed_gold_writers": {key: writers.get(key, []) for key in ("0x0c", "0x8c")},
        "immigration_control": writers["0x03"],
        "governor_control": writers["0x05"],
        "tavern_call": "0x407247",
        "remaining_test": "Watch the appender and active rows in fresh stock careers. Trace any natural "
                          "0x0c or 0x8c to its caller and compare the named market before and after reading.",
    }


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
    writers = _journal_writers(image, gog, calls)
    evidence["WLD-050"].update(_silver_dispatches(image, gog, text, writers))
    evidence["SYT-048"].update(_gold_reports(image, gog, writers))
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


def _speech_table(block, start, base):
    """Read the 32 static string constructors in one GOG 30927 table."""
    pointers = []
    pos = 0
    pointer = None
    for i in range(32):
        # MOV EBX, string. Two consecutive replacements reuse the same value.
        if block[pos:pos + 1] == b"\xbb":
            _require(pos + 5 <= len(block), "short speech pointer")
            pointer = struct.unpack_from("<I", block, pos + 1)[0]
            pos += 5
        _require(pointer is not None and pos + 10 <= len(block), "missing speech initializer")
        mov, slot, call, offset = struct.unpack_from("<BIBi", block, pos)
        pos += 10
        _require(mov == 0xB8 and slot == base + 4 * i and call == 0xE8 and
                 start + pos + offset == 0x412CB0, f"speech constructor {slot:#x}")
        pointers.append(pointer)
    _require(pos == len(block), "unexpected speech table length")
    return pointers


def _speech_dispatch(image, gog):
    for site, code in (
        # Locale bounds, Windows local time, month, day and write to the shared flag.
        (0x4CE5CD, "8b 47 04 83 f8 06 7c 30 83 f8 0b 7f 2b 8d 44 24 04 50 ff 15 54 00 6c 00 "
                   "66 83 7c 24 06 09 75 18 66 83 7c 24 0a 13 75 10 32 c0 c6 05 15 ac 8c 00 01"),
        (0x4CE3D0, "a0 15 ac 8c 00 84 c0 53 56 57 0f 84 6c 01 00 00"),  # Read flag and skip if clear.
        (0x4CE3F0, "8b 83 d8 9e 8e 00"),  # Search table.
        (0x4CE457, "8b 83 58 9e 8e 00"),  # Replacement table.
        (0x4CE469, "83 c3 04 81 fb 80 00 00 00 0f 8c 6f ff ff ff"),  # 32 pairs.
        (0x4CE47D, "83 f9 20 5d 0f 8c 1c 01 00 00"),  # At least 32 bytes.
        (0x4CE4BA, "83 fb 0a 0f 8d e0 00 00 00"),  # First alphanumeric before byte 10.
        (0x4CE4D6, "6b f6 21 0f be d1 03 f2 40 75 ef 33 d2 8b c6 b9 07 00 00 00 f7 f1 "
                   "83 fa 02 0f 87 ae 00 00 00 83 e6 03 83 fe 03 0f 87 a2 00 00 00 "
                   "ff 24 b5 ac e5 4c 00"),  # Rolling hash, remainder test and prefix switch.
    ):
        expected = bytes.fromhex(code)
        _require(_matched_bytes(image, gog, site, len(expected)) == expected, f"speech dispatch {site:#x}")
    sites = struct.unpack("<4I", _matched_bytes(image, gog, 0x4CE5AC, 16))
    _require(sites == (0x4CE508, 0x4CE519, 0x4CE52A, 0x4CE53B), "interjection switch")
    prefixes = (b"Ahoy! ", b"Avast! ", b"Arrr! ", b"Shiver me timbers! ")
    for i, site in enumerate(reversed(sites)):
        _require(_matched_bytes(image, gog, site, 5) == struct.pack("<BI", 0x68, 0x70DB98 + 8 * i),
                 f"interjection push {site:#x}")
        prefix = prefixes[i] + b"\0"
        _require(_matched_bytes(image, gog, 0x70DB98 + 8 * i, len(prefix)) == prefix,
                 f"interjection text {i}")

    def table(start, end, base):
        return _speech_table(_matched_bytes(image, gog, start, end - start), start, base)

    replace = table(0x6BAF81, 0x6BB157, 0x8E9E58)
    search = table(0x6BB171, 0x6BB351, 0x8E9ED8)
    for i, word, replacement in ((13, b"are", b"be"), (14, b"you", b"ye"), (17, b"Your", b"Yer")):
        for address, text in ((search[i], word), (replace[i], replacement)):
            _require(_matched_bytes(image, gog, address, len(text) + 1) == text + b"\0",
                     f"speech pair {i} at {address:#x}")
    # Ignore alignment padding, including the extra word before the last
    # replacement. Two slots reuse the string at index 11.
    for pointers, first, end in ((search, 0x70DBCC, 0x70DCF0), (replace, 0x70DCF0, 0x70DE80)):
        strings = _matched_bytes(image, gog, first, end - first)
        starts = [first + m.start() for m in re.finditer(rb"[^\0]+\0", strings)]
        if pointers is replace:
            _require(len(starts) == 30, "speech replacement count")
            starts[12:12] = [starts[11]] * 2
        _require(pointers == starts, "speech string pointers")
    return {"interjection_sites": len(sites), "initialized_pairs": len(search),
            "checked_pairs": ["are -> be", "you -> ye", "Your -> Yer"]}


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
        "status": "date_and_substitution_dispatch_verified_in_shipping_code",
        "dispatch": _speech_dispatch(image, gog),
        "trigger": {"system_local_month": 9, "system_local_day": 19, "locale_ids": list(range(6, 12))},
        "date_hook": "0x4ce5c0",
        "formatter": "0x4ce3d0",
        "flag": "0x8cac15",
        "vtable_slots": ["0x70db84", "0x70db8c"],
        "prior_runtime": "The English GOG prompt, menu and log followed the Windows launch date in "
                         "both cross-load directions. See pirate-speech.md. This check reads files only.",
        "remaining_test": "Repeat with a verified effective locale outside 6–11 and matching language "
                          "resources to distinguish exclusion from fallback to English.",
    }


def _joystick_calls(text):
    """Locate every direct operand for the audited WinMM import, including unexpected uses."""
    operand = struct.pack("<I", 0x6C0434)
    sites = [TEXT + match.start() - 2 for match in re.finditer(re.escape(operand), text)]
    _require(sites == [0x468221, 0x47763F, 0x4F0BD5], "WinMM joystick call sites")
    for site in sites:
        offset = site - TEXT
        _require(text[offset:offset + 2] == b"\xff\x15", f"WinMM indirect call {site:#x}")
        if site == 0x468221:
            # EAX is zero through structure initialization and is then pushed as the ID.
            setup = bytes.fromhex("33 c0 c7 44 24 44 34 00 00 00 c7 44 24 48 ff 00 00 00 "
                                  "b9 0b 00 00 00 8d 7c 24 4c f3 ab 8d 4c 24 44 51 50")
        else:
            setup = b"\x6a\x00"  # push 0
        _require(text[offset - len(setup):offset] == setup, f"WinMM device zero at {site:#x}")
    return sites


def _joystick_import(gog):
    # Only the installed file retains the import descriptors and unresolved thunks.
    pe_offset, = struct.unpack_from("<I", gog, 0x3C)
    directory, size = struct.unpack_from("<II", gog, pe_offset + 24 + 104)  # PE32 import directory
    _require((directory, size) == (0x314D18, 0x118), "GOG import directory")
    # WINMM is last. An earlier terminator would hide the descriptor from the loader.
    descriptors = list(struct.iter_unpack("<5I", reference._pe_section(gog, BASE + directory, size)))
    _require(all(row[3] for row in descriptors[:-1]) and not any(descriptors[-1]), "WinMM descriptor order")
    names, _, _, dll, slots = descriptors[-2]
    _require((names, slots) == (0x315250, 0x2C0420), "WinMM lookup and address tables")
    _require(reference._pe_section(gog, BASE + dll, 10) == b"WINMM.dll\0", "WinMM library")
    length = 0x6C0434 - (BASE + slots) + 4
    entries = reference._pe_section(gog, BASE + names, length)
    _require(entries == reference._pe_section(gog, BASE + slots, length), "WinMM import thunks")
    lookup = struct.unpack("<6I", entries)
    _require(all(lookup), "WinMM lookup terminated early")
    name_rva = lookup[-1]
    _require(reference._pe_section(gog, BASE + name_rva + 2, 12) == b"joyGetPosEx\0", "WinMM import")


def _controller(image, gog, listing, text):
    _require(_direct_references(text, 0x4F0560) == [0x4F0391], "known reconnect routine x86 call sites")
    _require(_direct_references(text, 0x4F0320) == [0x4ACA92], "known reconnect dispatcher x86 call sites")
    for site, signature in (
        (0x7253C0, "00 07 0d 0b 0c 0e 08"),  # seven title choices
        (0x4ACA6A, "8a 0d a8 e1 8e 00 b8 01 00 00 00 84 c8 75 10 09 05 a8 e1 8e 00 e8 3c 38 04 00"),
        (0x4ACA89, "a0 c1 ac 8c 00 84 c0 75 0a e8 89 38 04 00"),  # dispatch outside reconnect
        # Clear four 100-byte records. Only (1 << index) & 1 activates a record.
        (0x4F02C4, "33 f6 bb 38 a3 8c 00 bd 04 00 00 00 33 c0 b9 19 00 00 00 8b fb f3 ab "
                   "b8 01 00 00 00 8b ce d3 e0 a8 01 74 26"),
        (0x4F0300, "c7 03 01 00 00 00"),
        (0x4F030E, "46 83 c3 64 4d 75 bb"),
        (0x4F0338, "33 c0 74 6c"),  # skip removal
        (0x4F0391, "e8 ca 01 00 00"),  # skipped call
        (0x4F03A8, "33 c0 74 37"),  # skip arrival
        (0x4F03E3, "8b 85 38 a3 8c 00 85 c0 74 0b 8d b5 3c a3 8c 00 e8 a8 07 00 00"),
        (0x4F0976, "39 2d ac ab 8c 00 0f 84 f8 00 00 00"),  # second assignment
        (0x4F09D7, "68 20 04 71 00"),
        (0x4F0A10, "68 fc 03 71 00"),
        # Title clears analog input. Sailing and combat test the same flag.
        (0x42B825, "33 db 89 1d 58 a1 85 00 89 1d 5c a1 85 00"),
        (0x4681EC, "39 3d 5c a1 85 00 66 a3 1c 43 81 00 0f 84 d5 00 00 00"),
        (0x47760E, "a1 5c a1 85 00 85 c0 0f 84 ba 00 00 00"),
        (0x47761B, "33 c0 c7 44 24 14 34 00 00 00 c7 44 24 18 ff 00 00 00 "
                   "b9 0b 00 00 00 8d 7c 24 1c f3 ab 8d 44 24 14 50"),
        (0x7264C8, "a7 00 00 00"),  # nonzero bypasses the generic poll
        (0x4F0BB1, "a1 c8 64 72 00 85 c0 c7 44 24 04 34 00 00 00 c7 44 24 08 ff 08 00 00 5f 0f 85 a0 01 00 00"),
        (0x4F0BDB, "85 c0 0f 85 8c 01 00 00"),  # nonzero WinMM result
    ):
        expected = bytes.fromhex(signature)
        _require(_matched_bytes(image, gog, site, len(expected)) == expected, f"controller dispatch {site:#x}")
    _joystick_import(gog)
    sites = _joystick_calls(text)
    for site in sites:
        start = 0x4681FE if site == 0x468221 else site - 2
        _matched_bytes(image, gog, start, site + 6 - start)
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
        "arrival_skip": "0x4f03a8 to 0x4f03e3",
        "active_startup_slots": [0],
        "winmm_id_zero_calls": [hex(site) for site in sites],
        "generic_poll_guard": "0x7264c8 = 0xa7",
        "analog_title_setting": "0x85a15c = 0",
        "remaining_test": "Repeat with physical WinMM devices on native Windows. See docs/research/second-controller.md for the separate Wine trials.",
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
