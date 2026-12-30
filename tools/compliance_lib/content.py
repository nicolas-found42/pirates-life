"""Reference catalog and journal cross-checks plus optional game captures."""

import configparser
import json
import re
import struct
import subprocess
from functools import partial
from pathlib import Path

import build_cache
import market_news
import signup
import speech

REFERENCE = Path("compliance/reference")
# English bonus heading line -> current source port and its ordinary link controls.
# The PC links and the current port data were checked separately in book-links.md.
BONUS_PORTS = {
    7: ("port:campeche", "nation:spain", "good:logwood"),
    11: ("port:keys", "nation:pirates", "good:provisions"),
    15: ("port:maracaibo", "nation:spain", "good:cocoa"),
    19: ("port:sanJuan", "nation:spain", "good:sugar"),
    23: ("port:eustatius", "nation:netherlands", "good:sugar"),
}
ARTICLE_TOPICS = {
    "Bonus and diagrams": "SYT-025",
    "Ports": "SYT-021",
    "Townsfolk": "SYT-021",
    "Personal Items": "SYT-020",
    "Nautical Terms": "SYT-022",
    "Ship Statistics": "SYT-022",
    "Rankings": "SYT-023",
    "Indian Nationalities": "SYT-023",
    "Habitats": "SYT-023",
    "Land Combat Units": "SYT-024",
    "Land Combat Terminology": "SYT-024",
}


def check(id_, expected, actual, source, design=None):
    result = {"id": id_, "expected": expected, "actual": actual, "source": source}
    if design is not None:
        result["design"] = design
    return result


def fixture(root, name, size, key):
    data = json.loads((root / REFERENCE / name).read_text(encoding="utf-8"))
    records = data["records"]
    keys = [row[key] for row in records]
    if len(records) != size or len(set(keys)) != size or not data["source"]:
        raise ValueError(f"{name}: expected {size} unique, sourced {key} records")
    return data["source"], records


def run(root, args, timeout=90):
    result = subprocess.run(args, cwd=root, capture_output=True, text=True, timeout=timeout)
    if result.returncode != 0:
        raise RuntimeError(
            f"{args[0]} failed with status {result.returncode}\n{result.stdout}\n{result.stderr}"
        )
    return result.stdout


def simulation(root, output):
    path = output / "content-runtime.json"
    assembly = build_cache.ensure_built(
        root,
        "content",
        "tests/ContentCompliance/ContentCompliance.csproj",
        output=output,
    )
    run(
        root,
        ["dotnet", str(assembly), "game/data", str(path)],
        timeout=150,
    )
    result = json.loads(path.read_text(encoding="utf-8"))
    if not result["articles"] or not result["journal"]["snapshots"]:
        raise ValueError("The content probe returned an empty book or journal.")
    return result


def normalized(text):
    return " ".join(re.findall(r"\w+", text.casefold()))


def book_link_checks(articles, reference):
    line = reference["line"]
    port, nation, export = BONUS_PORTS[line]
    page = articles.get(port)
    links = set(page["links"]) if page and page["resolves"] and page["hasText"] else set()
    destinations = {
        key for key in links
        if key in articles and articles[key]["resolves"] and articles[key]["hasText"]
    }
    title = reference["title"]
    yield check(
        f"SYT-027.content.bonus-link-{line}",
        True,
        any(normalized(articles[key]["title"]) == normalized(title) for key in destinations),
        f"English GOG 30927 opened {title} from the port corresponding to {port} in three runs "
        "(docs/research/book-links.md). Compare resolved outgoing links by title.",
    )
    required = {nation, export, "good:cloth", "term:divide-the-plunder"}
    yield check(
        f"SYT-027.content.port-links-{line}",
        None,
        sorted(required - destinations),
        f"Missing ordinary links from {port} to its nation, trade goods and company shares.",
        [],
    )


def article_checks(root, runtime):
    source, records = fixture(root, "articles.json", 285, "line")
    articles = {a["id"]: a for a in runtime["articles"]}
    if len(articles) != len(runtime["articles"]):
        raise ValueError("The runtime encyclopedia returned duplicate article IDs.")

    rendered_titles = {normalized(a["title"]): a for a in runtime["articles"]}
    for reference in records:
        line = reference["line"]
        topic = "SYT-027" if line in BONUS_PORTS else ARTICLE_TOPICS.get(reference["category"], "SYT-019")
        mapped = {key: articles.get(key) for key in reference["ids"]}
        if not mapped:
            title = rendered_titles.get(normalized(reference["title"]))
            if title is not None:
                mapped[title["id"]] = title

        # These are live compiled book entries. A related topic is useful context
        # and does not establish that the reference topic has a direct entry.
        available = bool(mapped) and all(a and a["hasText"] and a["resolves"] for a in mapped.values())
        direct = available and (not reference["ids"] or reference["relation"] == "Direct topic")
        relation = "direct" if direct else "related" if available else "no indexed match"
        expected = "direct"
        design = None
        if line in BONUS_PORTS:
            # GOG filters these headings out of A–Z. Opening a link is a separate observation.
            expected = design = "no indexed match"
            yield from book_link_checks(articles, reference)
        elif reference["ids"]:
            design = "direct" if reference["relation"] == "Direct topic" else "related"
        yield check(
            f"{topic}.content.article-{line}",
            expected,
            relation,
            f"{source} Record {line}. Current: compiled EncyclopediaBook indexed lookup.",
            design,
        )

    barque = articles.get("ship:barque")
    points = articles.get("sea:points")
    yield check(
        "SYT-027.content.barque-sailing-link",
        True,
        bool(barque and points and "sea:points" in barque["links"]
             and all(a["resolves"] and a["hasText"] for a in (barque, points))),
        "Barque links to the sailing guide in English GOG 30927 and the generated book.",
        True,
    )

    # Check entry and link integrity separately from the comparison of topics.
    invalid = sorted(
        a["id"]
        for a in articles.values()
        if not a["resolves"]
        or not a["hasText"]
        or any(link == a["id"] or link not in articles for link in a["links"])
    )
    yield check(
        "SYT-025.content.broken-book-links",
        None,
        invalid,
        "Resolve generated links and categorization through the compiled encyclopedia.",
        [],
    )
    yield check(
        "SYT-019.content.article-count",
        285,
        len(articles),
        "PC English archive record count includes map companions and bonus entries. Current count is the compiled book.",
    )

    gear_count = sum(bool(re.fullmatch(r"gear:[^:]+:[12]", id_)) for id_ in articles)
    yield check(
        "SYT-020.content.gear-pages",
        34,
        gear_count,
        "PC English help lists 34 tiers. Current count is from the generated book's gear entries.",
        34,
    )


def reference_articles(root: Path, article_path: Path):
    _, records = fixture(root, "articles.json", 285, "line")
    lines = article_path.read_text(encoding="utf-8-sig").splitlines()
    observed = {
        number: line.strip().strip("%").strip()
        for number, line in enumerate(lines, 1)
        if re.match(r"^%[^%]", line)
    }
    expected = {row["line"]: row["title"] for row in records}
    if observed != expected:
        changed = sorted(
            number
            for number in observed.keys() | expected.keys()
            if observed.get(number) != expected.get(number)
        )
        raise ValueError(f"Reference help headings changed at lines {changed}")
    return len(observed)


def reference_image_checks(root: Path, image_path: Path):
    source, records = fixture(root, "formats.json", 145, "address")
    # The original executable is intentionally not part of a clean checkout.
    image = image_path.resolve().read_bytes()
    for row in records:
        offset = int(row["address"], 16) - 0x400000
        end = image.find(b"\0", offset, offset + 1024)
        if offset < 0 or end < offset:
            raise ValueError(
                f"{row['address']}: reference is missing or edition does not use the mapped image layout"
            )
        text = image[offset:end]
        fields = [match.decode("ascii") for match in re.findall(rb"@[A-Z][A-Z0-9_]+", text)]
        expected = {"length": row["length"], "fields": row["fields"]}
        actual = {"length": len(text), "fields": fields}
        topic = row["auditId"] or "SYT-028"
        yield check(f"{topic}.content.reference-format-{row['address'][2:]}", expected, actual, source)


def journal_checks(runtime):
    journal = runtime["journal"]
    for result in journal["snapshots"]:
        count = result["appended"]
        yield check(
            f"SYT-028.content.append-{count}",
            count,
            result["stored"],
            "PC native writer retains up to 999 eligible records. Current real append boundary measured in a seeded career.",
            count if count <= 400 else 301,
        )
    yield check(
        "SYT-028.content.first-retained-after-trim",
        "Journal fixture 001",
        journal["snapshots"][-1]["first"],
        "Compare the PC 999-row writer with the first row remaining from 401 appends in the current career.",
        "Journal fixture 101",
    )
    yield check(
        "SYT-028.content.journal-round-trip",
        True,
        journal["roundTrip"],
        "GOG retained the 999-record imported log after stock save. Current compares all simulated rows after save and reload.",
        True,
    )
    for key in ("opened", "arrest", "roundTrip"):
        yield check(
            f"SYT-034.content.warrant-{key.lower()}",
            None,
            runtime["warrants"][key],
            "Seed 7 opens a warrant, gathers corroborating hints, arrests the named fugitive and reloads the career. The PC formats do not establish the same trigger.",
            True,
        )


def port_news_checks(runtime):
    results = runtime["portNews"]
    yield check(
        "SYT-043.content.priest-delivery-news",
        None,
        results["amnesty"],
        "Dispatch a priest, branch to interception or arrival, and check effect and matching news.",
        True,
    )
    yield check(
        "SYT-049.content.seedlings-delivery-news",
        None,
        results["seedlings"],
        "Send sugar seedlings, branch to interception or arrival, and check crop effects and named reports.",
        True,
    )
    for topic, scenario, label in (
        ("SYT-050", "governor", "new governor"),
        ("SYT-051", "immigration", "settlers"),
    ):
        for attribute, value in results[scenario].items():
            yield check(
                f"{topic}.content.{scenario}-{attribute.lower()}",
                None,
                value,
                f"Seed 7 civic escort of {label}: accept the named offer and branch to delivery or loss. Simulation advances the actual dispatch at its terminal waypoint.",
                True,
            )


def event_journal_checks(runtime):
    story = runtime["storyJournal"]
    political = runtime["politicalJournal"]
    battle = runtime["battleJournal"]
    events = (
        (
            "035",
            "named-crown-offense",
            battle["offense"],
            "The simulated capture records a named ship and crown offense. The reference foreign-privateer complaint is a distinct trigger.",
        ),
        (
            "036",
            "subscriber-milestones",
            story["inquiry"],
            "Open the Good Intent inquiry, speak to the insurer's witness and reload. Compare actual named journal entries for the two actions.",
        ),
        (
            "037",
            "hostage-rescue-log",
            story["hostage"],
            "Trigger Mendoza, wait for the ship to land, reopen the career and pay for shore rescue. Check the three named journal milestones and saved rescue state.",
        ),
        (
            "038",
            "tavern-rival-sighting",
            political["sighting"],
            "Ask a tavern about a nearby named rival. Verify the live sighting record and the matching source and actor in the journal.",
        ),
        (
            "039",
            "flagship-change-log",
            battle["command"],
            "Keep the captured ship and simulate loss of the former flagship. Verify that the prize takes over and that both ship names and the reason appear in the battle log.",
        ),
        (
            "040",
            "relationship-milestones",
            story["courtship"],
            "Meet the port contact and progress through a gift and favor to courtship. Check for the named introduction and courtship entries from the real choices.",
        ),
        (
            "041",
            "opposing-crowns-encouragement",
            battle["encouragement"],
            "Capture a Spanish merchant when both France and England are at war with Spain. Their standing improves and the capture log credits both crowns.",
        ),
        (
            "041",
            "separate-loyalty-entries",
            political["loyalty"],
            "Declare for England in two real loyalty choices. Check the rival crowns' reduced ranks and separate journal entries.",
        ),
        (
            "042",
            "merchant-capture-entry",
            battle["captured"],
            "Run the capture resolver on a physically spawned merchant. Compare the spoil and purse changes to the named entry. This covers a generic capture.",
        ),
        (
            "044",
            "war-and-peace-entries",
            political["diplomacy"],
            "Deliver staged war and peace terms to the normal resolver while in the affected English port. Verify reported hostilities and named war and peace entries.",
        ),
        (
            "046",
            "dated-silver-convoy-log",
            political["convoy"],
            "Assemble the Spanish fleet from ready ships, ask for the report at Santiago and reopen. Verify the destination, date, and corresponding named log entry.",
        ),
        (
            "047",
            "hunted-offense-entry",
            battle["hunting"],
            "Capture from just above the hostility threshold. Verify the threshold crossing and the journal warning about closed ports and hunters. The PC per-town price is outside this check.",
        ),
    )
    for number, suffix, actual, source in events:
        yield check(f"SYT-{number}.content.{suffix}", None, actual, source, True)


def vorbis_duration(path):
    data = path.read_bytes()
    offset = 0
    sample_rate = 0
    last_index = 0
    while offset < len(data):
        if offset + 27 > len(data) or data[offset : offset + 5] != b"OggS\0":
            raise ValueError(f"{path.name}: invalid Ogg page")
        count = data[offset + 26]
        body = offset + 27 + count
        end = body + sum(data[offset + 27 : body])
        if end > len(data):
            raise ValueError(f"{path.name}: truncated Ogg page")
        if offset == 0:
            if data[body : body + 7] != b"\x01vorbis" or end - body < 16:
                raise ValueError(f"{path.name}: expected a Vorbis identification packet")
            sample_rate = struct.unpack_from("<I", data, body + 12)[0]
        granule = struct.unpack_from("<q", data, offset + 6)[0]
        if granule >= 0:
            last_index = granule
        offset = end
    if sample_rate <= 0 or last_index <= 0:
        raise ValueError(f"{path.name}: no measurable Vorbis duration")
    return round(last_index / sample_rate, 2)


def audio_checks(root):
    source, records = fixture(root, "content-audio.json", 5, "room")
    audio = root / "game/audio"
    durations = {path.stem: vorbis_duration(path) for path in sorted(audio.glob("*.ogg"))}
    if not durations:
        raise ValueError("No shipped Ogg streams found.")
    yield check(
        "PRS-038.content.vorbis-streams",
        None,
        len(durations),
        "Inspect shipped Ogg/Vorbis identification headers and terminal sample positions. This does not count audible cue paths.",
        73,
    )
    for record in records:
        room = record["room"]
        actual = {"fileCount": 1, "durationRange": [durations[f"music_{room}"]] * 2}
        expected = {"fileCount": record["referenceCount"], "durationRange": record["referenceDuration"]}
        yield check(
            f"PRS-013.content.{room}-score-files",
            expected,
            actual,
            f"{source} Current content is measured from Ogg sample granules.",
            {"fileCount": 1, "durationRange": [48.0, 48.0]},
        )


def captures(root, output, key, shots, keys, extra=()):
    from rendered import run as run_capture

    prefix = output / key
    ui_path = prefix.with_suffix(".json")
    stdout = run_capture(
        root,
        [
            str(root / "tools/capture"),
            str(prefix),
            "--movie-fps=30",
            f"--shots={shots}",
            f"--keys={keys}",
            f"--observe-ui={ui_path}",
            '--options={"teaching":false,"calmCamera":true,"textSize":1}',
            "--trace-sound=1",
            *extra,
        ],
        prefix.with_suffix(".log"),
        size="1440x900",
        timeout=180,
    )
    snapshots = json.loads(ui_path.read_text(encoding="utf-8"))
    if len(snapshots) != len(shots.split(",")):
        raise ValueError(f"{key}: capture returned {len(snapshots)} frames")
    for index, snapshot in enumerate(snapshots, 1):
        with (output / f"{key}-{index}.png").open("rb") as image:
            header = image.read(24)
        if (
            len(header) != 24
            or header[0:8] != b"\x89PNG\r\n\x1a\n"
            or not all(struct.unpack(">II", header[16:24]))
        ):
            raise ValueError(f"{key}: missing or invalid rendered frame {index}")
        if not snapshot["buttons"] and not snapshot["labels"]:
            raise ValueError(f"{key}: no rendered UI widgets in frame {index}")
    cues = [match[1] for match in re.finditer(r"(?m)^sound \d+ (\w+)", stdout)]
    return snapshots, cues


def frame_text(frame, in_view=True):
    return [
        entry["text"] for entry in [*frame["buttons"], *frame["labels"]] if not in_view or entry["inView"]
    ]


def labels_present(frame, labels, in_view=True):
    words = [normalized(text) for text in frame_text(frame, in_view)]
    return sorted(label for label in labels if any(normalized(label) in text for text in words))


def book_route(frames):
    # Index buttons include the destination name too. Only an in-view article
    # heading counts as arrival. Check the source link before activating it.
    def heading(frame, title):
        return any(label["inView"] and label["text"] == title for label in frame["labels"])

    barque, points, sloop, back = frames
    return {
        "barque": heading(barque, "Barque"),
        "sailing_link": any(
            button["inView"] and button["enabled"] and button["text"].partition("\n")[0] == "Points of sail"
            for button in barque["buttons"]
        ),
        "sailing_guide": heading(points, "Points of sail"),
        "beam_reach": any(
            label["inView"] and "through a beam reach" in label["text"] for label in points["labels"]
        ),
        "sloop": heading(sloop, "Sloop"),
        "back_to_guide": heading(back, "Points of sail"),
    }


def visual_groups(root: Path, output: Path):
    # The speech, market and journal flows read the same generated careers.
    # Prepare them once before any readers start. Each group owns its saves.
    simulation(root, output)
    return (
        partial(signup.visual, root, output, captures),
        partial(market_news.visual, root, output, captures),
        partial(speech.visual, root, output, captures),
        partial(_menus, root, output),
    )


def _menus(root: Path, output: Path):
    services, cues = captures(
        root,
        output,
        "content-services",
        "0.5,1.4,2.5,4.1",
        "focus.Tavern@.6,Enter@1,focus.Ask%20the%20bartender@1.6,Enter@2,Escape@2.8,focus.Meet%20the%20traveler@3.2,Enter@3.6",
        ("--scene=career", "--seed=3", "--call=antigua"),
    )
    items = ["Merchant", "Shipwright", "Tavern"]
    yield check(
        "PRS-006.content.antigua-services",
        sorted(items),
        labels_present(services[0], items),
        "PC Antigua capture at 2.656s; current seed 3 Antigua services, visible controls inside the rendered viewport.",
        sorted(items),
    )
    items = ["Ask the bartender", "Meet the traveler"]
    yield check(
        "PRS-007.content.tavern-topics",
        None,
        labels_present(services[1], items),
        "Navigate into Antigua's tavern and inspect its current in-view contact controls.",
        sorted(items),
    )
    yield check(
        "PRS-015.content.tavern-cue-dispatch",
        None,
        sorted(set(cues) & {"tavern_keeper", "tavern_offer"}),
        "Muted embedded rehearsal traces successfully loaded cues sent to the mixer. It cannot assess audibility or dialogue intelligibility.",
        ["tavern_keeper", "tavern_offer"],
    )

    trade, _ = captures(
        root,
        output,
        "content-trade",
        "1.6,3.4",
        "focus.Merchant@.5,Enter@.9,Escape@2,focus.Shipwright@2.4,Enter@2.8",
        ("--scene=career", "--seed=3", "--call=antigua"),
    )
    items = ["Merchant", "Provisions"]
    yield check(
        "PRS-009.content.antigua-trade",
        None,
        labels_present(trade[0], items),
        "Navigate from Antigua Port to the active merchant quote and inspect the visible pane.",
        sorted(items),
    )
    items = ["Shipwright", "Base hold", "mounted cannon", "Review work"]
    yield check(
        "PRS-010.content.yard-inspection",
        None,
        labels_present(trade[1], items, in_view=False),
        "Navigate to the Antigua yard and read the selected hull's actual detail and work controls. This does not assess the model in the separate viewport.",
        sorted(items),
    )

    saved = output / "content-runtime.career"
    log, _ = captures(
        root, output, "content-log", "2.2", "J@.65,focus.Log@1.3,Enter@1.75", (f"--open-file={saved}",)
    )
    labels = [
        text for text in frame_text(log[0], in_view=False) if re.fullmatch(r"Journal fixture \d{3}", text)
    ]
    chapters = [int(text.split()[-1]) for text in labels]
    yield check(
        "SYT-028.content.rendered-log-count",
        999,
        len(chapters),
        "Open a disposable current save after 401 actual appends. Count the prepared journal markers in the live view tree. PC GOG page scrolled through a 999-record imported save.",
        80,
    )
    yield check(
        "SYT-028.content.rendered-log-range",
        None,
        [chapters[-1], chapters[0]] if chapters else [],
        "Oldest and newest of the 80 entries mounted in the actual journal. This check does not claim all 80 rows fit the viewport.",
        [322, 401],
    )

    title, _ = captures(
        root,
        output,
        "content-book",
        ".5,1.5,2.7",
        "focus.Pirate-o-pedia@.6,Enter@1,focus.Ports@1.75,Enter@2.1",
    )
    items = ["New career", "Try a ship", "Pirate-o-pedia", "Options"]
    yield check(
        "SYT-018.content.title-entries",
        None,
        labels_present(title[0], items),
        "Clean profile title controls rendered in embedded game; presence alone does not measure standalone save isolation.",
        sorted(items),
    )
    yield check(
        "SYT-019.content.displayed-categories",
        None,
        labels_present(title[1], ["Categories", "Ports", "Ship Classes"]),
        "Open the encyclopedia from the title and observe its category controls.",
        ["Categories", "Ports", "Ship Classes"],
    )
    yield check(
        "SYT-021.content.port-index-route",
        None,
        labels_present(title[2], ["Ports (53)"], in_view=False),
        "Follow the Ports category in the live encyclopedia. This is a view-tree check, independent of the compiled catalog count.",
        ["Ports (53)"],
    )

    guide, _ = captures(
        root,
        output,
        "content-sailing-guide",
        "3.7,4.6,5.8,6.7",
        "focus.Pirate-o-pedia@.6,Enter@1,focus.Ship%20Classes@1.5,Enter@1.9,"
        "focus.Barque%0A@2.4,Enter@2.8,focus.Points%20of%20sail%0A@3.25,Enter@4,"
        "focus.Sloop%0A@4.9,Enter@5.3,Escape@6.1",
    )
    yield check(
        "SYT-027.ui.sailing-guide",
        None,
        book_route(guide),
        "From the title, follow Barque to the beam reach explanation, open Sloop and return with Escape.",
        {"barque": True, "sailing_link": True, "sailing_guide": True,
         "beam_reach": True, "sloop": True, "back_to_guide": True},
    )

    options, _ = captures(root, output, "content-options", ".5,1.6", "focus.Options@.65,Enter@1.1")
    items = ["Master volume", "Mute all sound", "Music", "Guns and other effects", "Sea, wind and rain"]
    yield check(
        "PRS-028.content.audio-options",
        None,
        labels_present(options[1], items),
        "Open Options from the title and inspect the Audio controls visible in the viewport.",
        sorted(items),
    )
    items = ["Water detail", "Object detail", "Shadows", "Low-cost preset"]
    yield check(
        "SYT-011.content.graphics-options",
        None,
        labels_present(options[1], items, in_view=False),
        "Live options view presents the three saved graphics settings and the low-cost override. This check is limited to the control surface.",
        sorted(items),
    )
    items = ["Text size", "Flags", "Camera", "Figures"]
    yield check(
        "SYT-014.content.interface-options",
        None,
        labels_present(options[1], items, in_view=False),
        "Live options view exposes interface, flag and motion controls.",
        sorted(items),
    )
    items = ["First voyage prompts", "Replay first-voyage lessons"]
    yield check(
        "SYT-016.content.lesson-settings",
        None,
        labels_present(options[1], items, in_view=False),
        "The rendered Options page exposes the two paths to change lesson settings.",
        sorted(items),
    )


def observe(root: Path, output: Path):
    # Installed platforms and exported language packs need their own runtime trials.
    settings = configparser.ConfigParser(interpolation=None)
    settings.read(root / "game/export_presets.cfg", encoding="utf-8")
    platforms = sorted(
        json.loads(settings[k]["platform"]) for k in settings if k.startswith("preset.") and k.count(".") == 1
    )
    yield check(
        "SYT-009.content.export-targets",
        ["Windows"],
        platforms,
        "PC executable platform versus configured Godot export targets.",
        ["macOS"],
    )
    yield check(
        "SYT-009.content.architecture",
        None,
        json.loads(settings["preset.0.options"]["binary_format/architecture"]),
        "Declared architecture of the first export preset. Installation is a separate check.",
        "arm64",
    )
    project = configparser.ConfigParser(interpolation=None)
    project.read_string("[version]\n" + (root / "game/project.godot").read_text(encoding="utf-8"))
    translations = project.get("internationalization", "locale/translations", fallback="PackedStringArray()")
    yield check(
        "SYT-029.content.registered-translations",
        None,
        translations,
        "Registered translation catalog in the project settings. PC locale keys do not prove installed language packs.",
        "PackedStringArray()",
    )
    runtime = simulation(root, output)
    yield speech.conversation(runtime["conversation"])
    yield from market_news.simulation(runtime["marketNews"])
    yield from article_checks(root, runtime)
    yield from journal_checks(runtime)
    yield from port_news_checks(runtime)
    yield from event_journal_checks(runtime)
    orig = runtime["originalMechanics"]
    yield check(
        "SYT-026.content.original-mechanics",
        None,
        orig,
        "Original mechanics encyclopedia articles cover operational limits for hideouts, protected savings, northers, currents, lost cities, prison/marooning, hostage rescue, and direct seamanship glossary terms.",
        {k: True for k in orig},
    )
    smug = runtime["smugglingJournal"]
    yield check(
        "SYT-045.content.smuggling-journal",
        None,
        smug,
        "Closed-harbour boatload smuggling is traceable in the ship's log across reload alongside autonomous Consignment.Smuggler dispatch support.",
        {k: True for k in smug},
    )
    yield from audio_checks(root)
    fixture(root, "formats.json", 145, "address")
