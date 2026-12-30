"""Mounted scene and control-state observations from real, muted Godot frames."""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

from rendered import PNG_HEADER, label_present, observation, run


def captures(
    root: Path,
    output: Path,
    scenario: str,
    shots: tuple[float, ...],
    keys: str,
    *,
    options: dict | None = None,
    args: tuple[str, ...] = (),
) -> list[dict]:
    prefix = output / scenario
    manifest = prefix.with_suffix(".json")
    settings = {"teaching": False, "calmCamera": True, "textSize": 1, **(options or {})}
    run(
        root,
        [
            "tools/capture",
            str(prefix),
            "--movie-fps=30",
            f"--observe-ui={manifest}",
            f"--options={json.dumps(settings)}",
            f"--keys={keys}",
            "--shots=" + ",".join(map(str, shots)),
            *args,
        ],
        prefix.with_suffix(".log"),
    )
    frames = json.loads(manifest.read_text())
    if len(frames) != len(shots):
        raise ValueError(f"{scenario}: expected {len(shots)} observations, received {len(frames)}")
    for index, frame in enumerate(frames, 1):
        image = output / f"{scenario}-{index}.png"
        with image.open("rb") as stream:
            header = PNG_HEADER.unpack(stream.read(PNG_HEADER.size))
        if header != (b"\x89PNG\r\n\x1a\n", 13, b"IHDR", 1650, 1150) or image.stat().st_size < 1024:
            raise ValueError(f"{image}: expected a full-size Godot image")
        if not frame["buttons"] and not frame["labels"]:
            raise ValueError(f"{manifest}: frame {index} has no UI controls")
    return frames


def button(frame: dict, prefix: str, *, in_view: bool = True) -> dict | None:
    return next(
        (
            entry
            for entry in frame["buttons"]
            if entry["text"].startswith(prefix) and (entry["inView"] or not in_view)
        ),
        None,
    )


def title(frame: dict, prefix: str) -> str:
    entry = button(frame, prefix, in_view=False)
    return entry["text"].splitlines()[0] if entry else "absent"


def signup(root: Path, output: Path):
    form, first, second_form, second, papers = captures(
        root,
        output,
        "signup",
        (1.25, 2.45, 4.3, 5.3, 7.0),
        "Enter@.65,focus.Portrait@1.55,Enter@1.95,Escape@2.75,"
        "focus.Gender@3.05,Enter@3.3,focus.Woman@3.7,Enter@3.95,"
        "focus.Portrait@4.65,Enter@4.9,Escape@5.65,"
        "focus.Read%20embarkation%20papers@6.05,Enter@6.4",
    )
    portraits = [
        [
            entry["text"]
            for entry in frame["buttons"]
            if entry["enabled"] and entry["inView"] and entry["text"] != "Back"
        ]
        for frame in (first, second)
    ]
    preview = next(
        (
            entry["text"]
            for entry in papers["labels"]
            if entry["inView"] and re.search(r"\d+ hands · \d+ guns · \d+ tons of provisions", entry["text"])
        ),
        "absent",
    )
    yield observation(
        "PRS-001.scene.signup-preview",
        {
            "form": label_present(form, "A new career"),
            "portrait_choices": [len(items) for items in portraits],
            "chosen_gender": title(second_form, "Gender"),
            "papers": label_present(papers, "Embarkation papers"),
            "starting_kit": preview != "absent",
            "confirm_available": button(papers, "Confirm and begin the career", in_view=False) is not None,
        },
        {
            "form": True,
            "portrait_choices": [3, 3],
            "chosen_gender": "Gender · Woman",
            "papers": True,
            "starting_kit": True,
            "confirm_available": True,
        },
        "Open the live signup form and count the three visible portrait choices per gender, then open Embarkation papers.",
    )


def sea(root: Path, output: Path):
    before, figures, target, fight = captures(
        root,
        output,
        "sea-battle",
        (0.55, 1.3, 2.1, 2.8),
        "I@.85,Tab@1.65,Space@2.5",
        options={"commandKeypad": True},
        args=("--scene=career", "--seed=3", "--call=tortuga", "--sail=1", "--ships=4", "--near=170"),
    )
    all_sea = (before, figures, target, fight)
    speed = [
        any(
            re.search(r"\d+(?:\.\d+)?\s*/\s*\d+(?:\.\d+)?\s+m/s\b", line["text"]) and line["inView"]
            for line in frame["labels"]
        )
        for frame in (before, figures)
    ]
    yield observation(
        "PRS-002.scene.underway-figures",
        speed,
        [False, True],
        "Embedded Tortuga sailing, before and after keyboard I. Numeric speed must become visible in metres per second.",
    )
    yield observation(
        "SYT-003.scene.separate-pad-commands",
        [
            [
                entry["enabled"] if (entry := button(frame, name)) else "absent"
                for name in ("Target", "Pursue", "Fire")
            ]
            for frame in all_sea
        ],
        [[True, False, False], [True, False, False], [True, True, True], [True, False, False]],
        "Seed 3 off Tortuga. Inspect the distinct pad controls before selection, after Tab targets, and during the Space-triggered volley. Pointer race handling is separate.",
    )

    # The same ship and ammunition panels are measured on actual scene frames.
    def combat_text(frame: dict) -> list[str]:
        return [entry["text"] for entry in frame["labels"] if entry["inView"]]

    yield observation(
        "PRS-003.scene.target-and-ammunition",
        {
            "targeted_before_engagement": label_present(target, "Another sail"),
            "loaded_before_fire": any(re.search(r"\d+ of \d+ loaded", text) for text in combat_text(target)),
            "broadside_in_progress": any("Firing broadside" in text for text in combat_text(fight)),
            "land_command_retained": button(fight, "Land") is not None,
        },
        {
            "targeted_before_engagement": True,
            "loaded_before_fire": True,
            "broadside_in_progress": True,
            "land_command_retained": True,
        },
        "Target a ship with Tab and fire with Space in the same staged coast scene. The visible target, ammunition status and retained helm pad are observed separately from scenery.",
    )


def fitting(root: Path, output: Path):
    plain, staged, cancelled, applied = captures(
        root,
        output,
        "fitting",
        (1.75, 2.8, 4.5, 7.25),
        "focus.Options@.4,Enter@.7,focus.Custom%20flag@1.05,Enter@1.35,"
        "focus.Try%20the%20compass@2.05,Enter@2.3,focus.Cancel@3.05,Enter@3.3,"
        "focus.Custom%20flag@3.8,Enter@4.05,focus.Try%20the%20compass@4.9,Enter@5.2,"
        "focus.Apply%20both%20designs@5.65,Enter@5.95,focus.Custom%20flag@6.4,Enter@6.7",
    )

    def staged_swatches(frame: dict) -> list[str]:
        selected = []
        # The available-file inventory follows the filesystem instruction. Only the
        # swatches above it describe the pair being tried on the ship.
        for entry in frame["labels"]:
            text = entry["text"]
            if text.startswith("Add PNG"):
                break
            if entry["inView"] and (text in {"Hourglass", "Plain sail"} or text.endswith(".png")):
                selected.append(text)
        return selected

    defaults = ["Hourglass", "Plain sail"]
    samples = ["crimson-compass-flag.png", "golden-sun-sail.png"]
    yield observation(
        "SYT-010.scene.cancel-and-apply-fit",
        [staged_swatches(frame) for frame in (plain, staged, cancelled, applied)],
        [defaults, samples, defaults, samples],
        "Open the fitting room, stage the ship's built-in compass and sun sample pair, cancel and reopen, then stage, apply and reopen. Mounted swatch labels establish the session state. Import validation and restart persistence are separate.",
    )


def presentation_settings(root: Path, output: Path):
    start, small, large, larger, largest, restored = captures(
        root,
        output,
        "display",
        (1.25, 2.2, 3.4, 4.35, 5.3, 6.55),
        "focus.Options@.35,Enter@.6,focus.Text%20size@.95,"
        "focus.Low-cost%20preset@1.5,Enter@1.8,"
        "focus.Text%20size@2.5,Enter@2.75,focus.Text%20size@3.1,"
        "Enter@3.7,focus.Text%20size@4.0,Enter@4.65,focus.Text%20size@4.95,"
        "focus.Restore%20a%20safe%20window@5.6,Enter@5.95,focus.Window%20size@6.25",
        options={
            "waterDetail": 0,
            "objectDetail": 1,
            "shadows": True,
            "fullScreen": True,
            "resolutionWidth": 2560,
            "resolutionHeight": 1440,
        },
    )
    names = ("Water detail", "Object detail", "Shadows", "Low-cost preset")
    settings = [[title(frame, name) for name in names] for frame in (start, small, restored)]
    saved = ["Water detail: low", "Object detail: medium", "Shadows: on"]
    yield observation(
        "SYT-012.scene.saved-quality-under-override",
        settings,
        [[*saved, "Low-cost preset: off"], [*saved, "Low-cost preset: on"], [*saved, "Low-cost preset: off"]],
        "Toggle the low-cost override and clear it through safe-window recovery. The mounted controls preserve the separate quality choices. This does not measure mesh density or rig draw distance.",
    )
    yield observation(
        "PRS-036.scene.text-size-cycle",
        [title(frame, "Text size") for frame in (start, large, larger, largest)],
        ["Text size: ordinary", "Text size: large", "Text size: larger", "Text size: largest"],
        "Enter on Text size three times and read the resulting preference from each rebuilt folio. Screenshots accompany the four states. Font identity and scroll restoration are separate.",
    )
    yield observation(
        "SYT-013.scene.safe-window-choice",
        [[title(frame, "Window:"), title(frame, "Window size")] for frame in (start, restored)],
        [
            ["Window: full screen", "Window size: 2560 × 1440"],
            ["Window: in a window", "Window size: 1280 × 720"],
        ],
        "Select Restore a safe window in the live settings sheet and read the resulting preference. Embedded rehearsal deliberately leaves the physical window alone.",
    )


def visual(root: Path, output: Path):
    if sys.platform != "darwin":
        raise RuntimeError("Presentation probes require macOS embedded Godot with Metal")
    folder = output / "presentation"
    folder.mkdir()
    yield from signup(root, folder)
    yield from sea(root, folder)
    yield from fitting(root, folder)
    yield from presentation_settings(root, folder)
