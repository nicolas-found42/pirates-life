"""Live weather and social rehearsal observations from embedded Godot."""

import re
import sys
from pathlib import Path
from urllib.parse import quote

from presentation import button, captures
from rendered import label_present, observation


def choose(name: str, time: float) -> str:
    return f"focus.{quote(name)}@{time:.2f},Enter@{time + 0.25:.2f}"


def storm(root: Path, output: Path):
    fixture = ("--scene=career", "--seed=3", "--call=tortuga", "--sail=1", "--storm=70", "--hour=0.8")
    keys = "V@1.2,S@1.85,I@2.5"
    runs = [
        captures(
            root,
            output,
            f"storm-{name}",
            (0.85, 1.65, 3.7),
            keys,
            options={"calmCamera": calm, "muted": True, "commandKeypad": True},
            args=fixture,
        )
        for name, calm in (("lively", False), ("calm", True))
    ]
    warning = "A storm to the east. Steer clear, or take in sail"
    yield observation(
        "PRS-043.scene.muted-storm-warning",
        [
            {
                "warning": [label_present(frame, warning) for frame in frames[:2]],
                "camera_switch": button(frames[0], "Chase") is not None
                and button(frames[1], "Orbit") is not None,
            }
            for frames in runs
        ],
        [{"warning": [True, True], "camera_switch": True}] * 2,
        "Seed 3 off Tortuga with a storm staged 70 m to the east. The rendered warning is read before and after V switches camera in both normal and calm-camera modes with audio muted. Rain direction and lightning intensity are separate.",
    )
    wind = re.compile(r"(Light airs|Fair breeze|Strong wind|Gale) · (?:north|south|east|west)")

    def sail_state(frame):
        lines = [label["text"] for label in frame["labels"] if label["inView"]]
        status = next((text for text in lines if wind.search(text)), "")
        return {
            "sail": status.partition("  ·  ")[0] or "absent",
            "wind_band_and_bearing": bool(wind.search(status)),
            "figures": "Wind ×" in status,
        }

    yield observation(
        "WLD-088.scene.storm-wind-and-reef",
        [sail_state(runs[1][index]) for index in (0, 2)],
        [
            {"sail": "Full sail", "wind_band_and_bearing": True, "figures": False},
            {"sail": "Reduced sail", "wind_band_and_bearing": True, "figures": True},
        ],
        "Read the live helm HUD before and after S takes in sail and I exposes wind figures. This samples a storm route, while the four band boundaries and damage states are separate.",
    )


def rehearsal(root: Path, output: Path):
    setup = [
        ("Contacts and leads", 0.55),
        ("Shore contacts", 1.2),
        ("Mara Vale", 1.85),
        ("Ask a local contact to introduce you", 2.5),
        ("Keep the pilot's name", 3.15),
        ("Practise an introduction together", 3.8),
    ]
    first_cue = ("Step in with your story now", "Wait for the glass to come down")
    second_cue = ("Raise your glass and change the subject", "Ask what they are working toward")
    final_cue = ("Ask for one more long story", "Thank them for their time and close")
    ending = []
    scoring_feedback = []
    playback = []
    for name, score, answers in [
        ("poor", 0, (0, 0, 0)),
        ("passing", 2, (1, 1, 0)),
        ("perfect", 3, (1, 1, 1)),
    ]:
        replies = list(
            zip(
                (choices[pick] for choices, pick in zip((first_cue, second_cue, final_cue), answers)),
                (7.1, 7.7, 8.3),
            )
        )
        actions = [
            *setup,
            *replies,
            ("Return to the conversation", 8.95),
            ("Practise an introduction together", 9.6),
        ]
        opening, progress, ending_frame, repeat = captures(
            root,
            output,
            f"rehearsal-{name}",
            (6.9, 7.6, 8.85, 10.25),
            ",".join(choose(text, time) for text, time in actions),
            options={"muted": True},
            args=("--scene=career", "--seed=3", "--call=tortuga", "--trace-sound=1"),
        )

        def shown(frame, phrase):
            return any(entry["inView"] and phrase in entry["text"] for entry in frame["labels"])

        def cue(frame):
            return (
                label_present(frame, "Practise the introduction")
                and label_present(frame, "Mara Vale")
                and shown(frame, "There is no time limit.")
                and all(button(frame, choice) is not None for choice in first_cue)
            )

        if name == "poor":
            yield observation(
                "ACN-135.scene.rehearsal-start-and-repeat",
                [cue(opening), cue(repeat)],
                [True, True],
                "Ordinary Tortuga port contacts lead to Mara Vale. After keeping her confidence, the first and repeat visits name the partner and present two untimed choices. The first rehearsal is left unanswered for 3 seconds.",
            )
        feedback = (
            "Your first words land on top of theirs."
            if answers[0] == 0
            else "You leave room for the introduction, then take up the conversation."
        )
        outcome = "talked past one another" if score < 2 else "handover felt natural"
        scoring_feedback.append(shown(progress, feedback))
        ending.append(
            {
                "score": score,
                "tally_visible": shown(ending_frame, f"{score} of 3 cues met."),
                "result_visible": shown(ending_frame, outcome),
                "port_news_in_result": shown(ending_frame, "what they have heard about Petit-Goâve"),
            }
        )
        trace = (output / f"rehearsal-{name}.log").read_text()
        cues = re.findall(r"(?m)^sound \d+ (\w+)", trace)
        playback.append([sound for sound in cues if sound in {"encounter_gain", "encounter_loss"}])
    yield observation(
        "ACN-136.scene.rehearsal-outcome-bands",
        ending,
        [
            {"score": score, "tally_visible": True, "result_visible": True, "port_news_in_result": score >= 2}
            for score in (0, 2, 3)
        ],
        "Three fresh seed-3 Tortuga careers exercise distinct rehearsal responses with audio muted. The 2/3 and 3/3 outcomes both offer port news while recording different tallies. This reads the result text rather than inspecting the persistent report in the log.",
    )
    yield observation(
        "ACN-137.scene.rehearsal-written-feedback",
        scoring_feedback,
        [True, True, True],
        "Inspect the second rehearsal page after interrupting Mara in the poor attempt and waiting for her cue in both successful attempts. This checks written feedback, without inferring a heart meter.",
    )
    yield observation(
        "PRS-025.scene.rehearsal-outcome-cues",
        playback,
        [["encounter_loss"], ["encounter_gain"], ["encounter_gain"]],
        "The muted rehearsal's mixer trace records one distinct outcome cue for each of 0/3, 2/3 and 3/3. It measures dispatched cues, not audibility or timed dance music.",
    )


def visual(root: Path, output: Path):
    if sys.platform != "darwin":
        raise RuntimeError("Encounter probes require macOS embedded Godot with Metal")
    folder = output / "encounters"
    folder.mkdir()
    yield from storm(root, folder)
    yield from rehearsal(root, folder)
