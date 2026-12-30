"""Rendered Godot scene probes with disposable careers and dummy audio."""

from __future__ import annotations

import json
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys

import build_cache


OPTIONS = json.dumps({"teaching": False, "calmCamera": True, "commandKeypad": True})
PNG_HEADER = struct.Struct(">8sI4sII")
JOURNAL_ENTRY = re.compile(r"Audit voyage entry (\d{3})")


def run(root: Path, args: list[str], log: Path, *, size="1650x1150", timeout=150) -> str:
    env = {**os.environ, "CAPTURE_SIZE": size}
    with log.open("w") as stream:
        result = subprocess.run(args, cwd=root, env=env, stdout=stream, stderr=subprocess.STDOUT,
                                check=False, timeout=timeout)
    output = log.read_text(errors="replace")
    # Godot may report a failed GPU readback and still exit successfully.
    # Lead with the cause since the job summary is clipped and the log is temporary.
    error = re.search(r"^[ \t]*(?:SCRIPT )?ERROR:.*", output, re.MULTILINE)
    if result.returncode or error:
        cause = error.group().strip() if error else f"exit status {result.returncode}"
        raise RuntimeError(f"{log.stem} failed ({cause})\n{output[-4000:]}")
    if sys.platform == "linux" and Path(args[0]).name == "capture":
        driver = re.search(r"^captured \d+ on opengl3 using llvmpipe.*", output, re.MULTILINE)
        if not driver:
            raise RuntimeError(f"{log.stem} did not confirm Mesa software rendering\n{output[-1500:]}")
        print(f"{log.stem} {driver.group()}", flush=True)
    return output


def capture(root: Path, output: Path, fixtures: Path, name: str, fixture: str,
            keys: str, times: tuple[float, ...], *, trace_pads=False) -> list[dict]:
    saves = output / f"{name}-saves"
    saves.mkdir()
    shutil.copyfile(fixtures / f"{fixture}.career", saves / f"{fixture}.career")
    prefix = output / name
    manifest = prefix.with_suffix(".json")
    run(root, ["tools/capture", str(prefix), "--scene=career", f"--open={fixture}",
               f"--saves={saves}", f"--observe-ui={manifest}", "--movie-fps=30",
               f"--options={OPTIONS}", f"--keys={keys}", *(["--trace-pads=1"] if trace_pads else []),
               "--shots=" + ",".join(map(str, times))], prefix.with_suffix(".log"))
    frames = json.loads(manifest.read_text())
    if not isinstance(frames, list) or len(frames) != len(times):
        raise ValueError(f"{manifest} did not contain all {len(times)} requested frame observations")
    for index, frame in enumerate(frames, 1):
        image = prefix.with_name(f"{prefix.name}-{index}.png")
        with image.open("rb") as stream:
            signature, size, kind, width, height = PNG_HEADER.unpack(stream.read(PNG_HEADER.size))
        if (signature, size, kind, width, height) != (b"\x89PNG\r\n\x1a\n", 13, b"IHDR", 1650, 1150) or image.stat().st_size < 1024:
            raise ValueError(f"{image} was not a full-size rendered frame")
        if not frame["labels"] and not frame["buttons"]:
            raise ValueError(f"{manifest} contains an empty observation for frame {index}")
    return frames


def label_present(frame: dict, wanted: str) -> bool:
    return any(label["text"] == wanted and label["inView"] for label in frame["labels"])


def observation(identifier: str, actual, design, source: str, *, complete: bool = False) -> dict:
    return {
        "id": identifier,
        "expected": None,
        "actual": actual,
        "design": design,
        "source": source,
        "complete": complete,
    }


AMNESTY_EXACT_220 = re.compile(r" · 220 pesos$")
AMNESTY_EXACT_180 = re.compile(r" · 180 pesos$")
AMNESTY_LETTER_BODY = "Letter takes one day and clears heat at Veracruz"
AMNESTY_FIXTURES = {
    "nearest": {"spain_standing": 0, "veracruz_heat": 25, "santiago_heat": 0},
    "farther": {"spain_standing": 0, "veracruz_heat": 0, "santiago_heat": 25},
    "clear": {"spain_standing": 0, "veracruz_heat": 0, "santiago_heat": 0},
    "negative": {"spain_standing": -1, "veracruz_heat": 0, "santiago_heat": 0},
}


def read_amnesty_fixture_state(save_path: Path) -> dict:
    """Bind the rendered mission check to the actual starting standing and port heat."""
    data = json.loads(save_path.read_text(encoding="utf-8"))
    career = data["career"]
    standing = career["standing"]
    spain_standing = standing.get("Spain", standing.get("spain"))
    ports = career["ports"]
    return {
        "spain_standing": int(round(spain_standing)),
        "veracruz_heat": int(round(ports["veracruz"]["heat"])),
        "santiago_heat": int(round(ports["santiago"]["heat"])),
    }


def evaluate_amnesty_menu(menu: dict, fixture_state: dict) -> dict:
    """Tight menu parser rejecting substring price inflation, hidden/disabled/altered letters, and swapped saves."""
    priest = "Dispatch an amnesty priest to Spain"
    options = [button for button in menu["buttons"] if button["text"].startswith(priest)]
    letters = [
        button
        for button in menu["buttons"]
        if " to intercede with Spain" in button["text"].partition("\n")[0]
    ]
    valid_letters = [
        button
        for button in letters
        if button["enabled"]
        and button["inView"]
        and AMNESTY_EXACT_180.search(button["text"].partition("\n")[0])
        and button["text"].partition("\n")[2].strip() == AMNESTY_LETTER_BODY
    ]
    return {
        "voyages": len(options),
        "selectable": sum(button["enabled"] for button in options),
        "on_screen": sum(button["inView"] for button in options),
        "quoted_220": sum(
            bool(AMNESTY_EXACT_220.search(button["text"].partition("\n")[0])) for button in options
        ),
        "local_letters": len(letters),
        "local_letters_valid": len(valid_letters),
        "fixture": dict(fixture_state),
    }


def amnesty(root: Path, output: Path, fixtures: Path):
    for name, voyage, letter in [
        ("nearest", True, True),
        ("farther", True, False),
        ("clear", False, False),
        ("negative", True, True),
    ]:
        keys = "Enter@0.65"
        times = (1.9,)
        if voyage:
            keys += ",focus.Dispatch%20an%20amnesty%20priest%20to%20Spain@1.6,Enter@2.4"
            times = (1.9, 3.2)
        fixture_state = read_amnesty_fixture_state(fixtures / f"{name}.career")
        frames = capture(root, output, fixtures, name, name, keys, times)
        menu = frames[0]
        if not label_present(menu, "The Abbot"):
            # Focusing the voyage can scroll the Abbot heading outside the viewport.
            if not any(label["text"] == "The Abbot" for label in menu["labels"]):
                raise ValueError(f"The {name} fixture did not reach San Timon's mission sheet")
        yield observation(
            f"WLD-101.ui.{name}.menu",
            evaluate_amnesty_menu(menu, fixture_state),
            {
                "voyages": int(voyage),
                "selectable": int(voyage),
                "on_screen": int(voyage),
                "quoted_220": int(voyage),
                "local_letters": int(letter),
                "local_letters_valid": int(letter),
                "fixture": dict(AMNESTY_FIXTURES[name]),
            },
            f"San Timon seed 7 fixture {name}. Enter opens the abbot; rendered controls and starting save state at {times[0]} s.",
            complete=True,
        )
        outcome = frames[-1]
        ships = [dispatch["destination"] for dispatch in outcome["dispatches"]
                 if dispatch["purpose"] == "Amnesty" and dispatch["recipient"] == "Spain"]
        yield observation(
            f"WLD-101.ui.{name}.dispatch",
            {"initial_purse": menu["purse"], "cost": menu["purse"] - outcome["purse"], "destinations": ships},
            {"initial_purse": 1000, "cost": 220 if voyage else 0, "destinations": ["veracruz"] if voyage else []},
            f"San Timon {name}. Live Godot career state {'after pressing Enter on the voyage' if voyage else 'with no eligible voyage'}.",
            complete=True,
        )


def silver_convoy(root: Path, output: Path, fixtures: Path):
    ask = "Ask which way the silver fleet sailed"
    plot = "Plot for Havana"
    date = "Reported 4 Apr 1691"
    leg = "Reported from Santiago de Cuba · next stop Havana"
    report = "Silver convoy report"
    chronicle = "focus.Caribbean%20chronicle@.6,Enter@.9"
    keys = (
        f"{chronicle},Escape@1.7,focus.Tavern@2,Enter@2.3,"
        "focus.Ask%20which%20way%20the%20silver%20fleet%20sailed@2.8,Enter@3.5,"
        "focus.Plot%20for%20Havana@4.25,Enter@5,Enter@5.8,"
        "Escape@6.4,Escape@6.9,Escape@7.4,focus.Make%20sail@7.8,Enter@8.15,Tab@9.2"
    )
    before, tavern, fresh, chart, course_set, afloat, target = capture(
        root, output, fixtures, "silver-convoy", "convoy", keys, (1.5, 3.2, 4.6, 5.55, 6.1, 9.0, 10.5)
    )

    def available(frame, prefix):
        return any(button["text"].startswith(prefix) and button["enabled"] and button["inView"]
                   for button in frame["buttons"])

    def visible_labels(frame):
        return [label["text"] for label in frame["labels"] if label["inView"]]

    yield observation(
        "WLD-050.ui.sea-convoy.unasked",
        {"chronicle_open": label_present(before, "Caribbean chronicle"),
         "recorded_report": any(button["text"].startswith(report) for button in before["buttons"]),
         "tavern_question": available(tavern, ask)},
        {"chronicle_open": True, "recorded_report": False, "tavern_question": True},
        "Seed 7 docked at Santiago de Cuba on 4 April 1691. Open the chronicle before asking and check the tavern offer.",
    )
    yield observation(
        "WLD-050.ui.sea-convoy.report",
        {"report_open": label_present(fresh, report),
         "dated_today": label_present(fresh, f"{date} · today"),
         "source": label_present(fresh, "Shipping news at Santiago de Cuba"),
         "route": label_present(fresh, leg),
         "three_ships": label_present(fresh, "3 ships reported on this passage."),
         "last_position": any(text.startswith("Last confirmed · ") and text.endswith(" off Santiago de Cuba")
                              for text in visible_labels(fresh)),
         "plot_available": available(fresh, plot)},
        {"report_open": True, "dated_today": True, "source": True, "route": True,
         "three_ships": True, "last_position": True, "plot_available": True},
        "Enter activates the tavern question and opens the dated report for the live coastal convoy.",
    )
    yield observation(
        "WLD-050.ui.sea-convoy.pursuit",
        {"chart_open": label_present(chart, "Chart"),
         "havana_available": available(chart, "Havana\n"),
         "chart_closes_after_course": label_present(course_set, report),
         "selected_course": any("\nTo Havana: " in text for text in visible_labels(afloat)),
         "convoy_contact": any("silver convoy escort" in text and "Santiago de Cuba → Havana" in text
                               for text in visible_labels(target))},
        {"chart_open": True, "havana_available": True, "chart_closes_after_course": True,
         "selected_course": True, "convoy_contact": True},
        "From the report, open the chart and accept the focused destination with Enter. Make sail and use Tab to identify a convoy escort on the named leg.",
    )

    aged_keys = (f"{chronicle},focus.Silver%20convoy%20report@1.5,Enter@2,"
                 "focus.Plot%20for%20Havana@2.6,Enter@3.1")
    saved, aged, aged_chart = capture(
        root, output, fixtures, "silver-convoy-aged", "convoy-stale", aged_keys, (1.9, 2.9, 3.75)
    )
    old_date = f"{date} · 8 days ago · stale"
    yield observation(
        "WLD-050.ui.aged-convoy.report",
        {"chronicle_report": available(saved, f"{report}\n{old_date}"),
         "original_date_and_stale_mark": label_present(aged, old_date),
         "witness_leg": label_present(aged, leg),
         "plot_available": available(aged, plot),
         "havana_still_available": label_present(aged_chart, "Chart") and available(aged_chart, "Havana\n")},
        {"chronicle_report": True, "original_date_and_stale_mark": True, "witness_leg": True,
         "plot_available": True, "havana_still_available": True},
        "Reload a Santiago career eight days after asking. The report still plots the recorded destination and explicitly marks the sighting stale.",
    )


def journal_and_controls(root: Path, output: Path, fixtures: Path):
    # Each Down goes through the game's focus links and scrolls the actual log rows.
    downs = ",".join(f"Down@{2.1 + index * 0.17:.2f}" for index in range(80))
    route = f"J@0.75,Bracketleft@1.35,{downs},Escape@16.0,F11@16.5"
    first, last, quests = capture(root, output, fixtures, "keyboard", "journal", route, (1.9, 15.9, 17.3))
    entries = [int(match[1]) for label in first["labels"] if (match := JOURNAL_ENTRY.fullmatch(label["text"]))]
    shown_after_scroll = [int(match[1]) for label in last["labels"]
                          if label["inView"] and (match := JOURNAL_ENTRY.fullmatch(label["text"]))]
    yield observation(
        "SYT-028.ui.journal-window",
        {"rendered_rows": len(entries), "newest": entries[0] if entries else "absent",
         "oldest": entries[-1] if entries else "absent", "newest_in_view": label_present(first, "Audit voyage entry 100"),
         "oldest_in_view_after_down": 21 in shown_after_scroll},
        {"rendered_rows": 80, "newest": 100, "oldest": 21, "newest_in_view": True, "oldest_in_view_after_down": True},
        "100 marked save entries, J and bracket to Log, then keyboard navigation inside the rendered scroll view. Storage retention is separate.",
    )
    yield observation(
        "SYT-033.ui.f11-quest-log", label_present(quests, "Quest log"), True,
        "From the log, Escape and F11 open a quest sheet in the running career.",
    )
    (pad,) = capture(root, output, fixtures, "controller", "journal",
                     "pad.DpadLeft@0.75,pad.LeftShoulder@1.35", (2.0,))
    yield observation(
        "SYT-005.ui.synthetic-controller-log",
        {"controller_hints": pad["controller"], "journal_open": label_present(pad, "Audit voyage entry 100")},
        {"controller_hints": True, "journal_open": True},
        "Synthetic Godot D-pad Left opens Ship's papers; L1 changes its tab to the rendered log. Hardware pairing is outside this check.",
    )


def shared_helm(frames, log):
    # A correct sailing display alone would also pass if every event defaulted to device zero.
    events = [line.removeprefix("pad-event ") for line in log.splitlines() if line.startswith("pad-event ")]
    reef = ["17 DpadDown down", "17 DpadDown up"]
    hoist = ["29 DpadUp down", "29 DpadUp up"]
    yield observation(
        "SYT-031.ui.helm.delivery", events,
        [*reef, *hoist, "29 disconnected", *reef, "29 connected", *hoist],
        "Godot received the button edges and synthetic connection signals. No OS device was attached or removed.",
    )
    sails = []
    for frame in frames:
        visible = [label["text"] for label in frame["labels"] if label["inView"]]
        sails.append([text.partition("  ·  ")[0] for text in visible if " sail  ·  " in text])
    yield observation(
        "SYT-031.ui.helm.response",
        {"sail": sails, "flagship": all(label_present(frame, "Good Intent") for frame in frames),
         "pad_hints": all(frame["controller"] for frame in frames[1:])},
        {"sail": [["Full sail"], *([["Reduced sail"], ["Changing sail"], ["Full sail"]] * 2)],
         "flagship": True, "pad_hints": True},
        "Seed 7 outside Tortuga. Device 17 reefs and 29 sets full sail on Good Intent. Repeat with 29 absent "
        "during reefing and reconnected for full sail. This tests shared helm control in one career.",
    )


def observe(root: Path, output: Path):
    rendered = output / "rendered"
    rendered.mkdir()
    fixtures = rendered / "fixtures"
    assembly = build_cache.ensure_built(
        root,
        "fixtures",
        "tools/gameplay-probes/Fixtures.csproj",
        output=rendered,
    )
    run(root, ["dotnet", str(assembly), str(root / "game" / "data"), str(fixtures)], rendered / "fixtures.log")
    yield from amnesty(root, rendered, fixtures)
    yield from journal_and_controls(root, rendered, fixtures)
    frames = capture(root, rendered, fixtures, "shared-helm", "journal",
                     "pad.17.DpadDown@0.8,pad.29.DpadUp@1.65,pad.29.unplug@4.9,"
                     "pad.17.DpadDown@5.45,pad.29.replug@6.2,pad.29.DpadUp@6.9",
                     (0.55, 1.4, 2.15, 4.55, 5.9, 7.45, 10.15), trace_pads=True)
    yield from shared_helm(frames, (rendered / "shared-helm.log").read_text())
    yield from silver_convoy(root, rendered, fixtures)
