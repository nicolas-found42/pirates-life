"""SYT-030 controls for authored text. The English PC date trials are in pirate-speech.md."""

import json
import shutil

from rendered import label_present, observation

SAVE = "Tom Blackwood - latest"
GREETING = "“Keep your voice low and your purse ready, friend. Here’s what’s moving.”"
CAPTAIN = "“Evening, Captain. Care for word from the harbour?”"
ADVICE = (
    "Sacha van der Linde lives in Willemstad · Curaçao, south-west of here. "
    "Ask your shore contacts to introduce you when you arrive. "
    "If they need a recommendation, keep a contract there or return for a second visit."
)
CHOICE = "Introductions  ·  Chart Willemstad · Curaçao\n" + ADVICE
TARGET = "Willemstad · Curaçao\nNetherlands, open to you · close shoals · exit 006°, 40 days"


def conversation(result):
    return observation(
        "SYT-030.content.introduction",
        result,
        {"advice": {"text": ADVICE, "port": "curacao"}, "repeated": True, "unchanged": True,
         "journal": True},
        "Seed 3 Antigua. Read the introduction twice and after load. Compare the port, wording, "
        "serialized state before and after asking, and the complete journal after load.",
    )


def selectable(frame, text):
    return any(b["inView"] and b["enabled"] and b["text"] == text for b in frame["buttons"])


def visit(greeting, choice, chart):
    # ChartSheet inserts a requested port before the nearby harbours. A list
    # containing the port somewhere else does not demonstrate the selected route.
    ports = [b for b in chart["buttons"] if "\n" in b["text"]]
    return {
        "greeting": label_present(greeting, GREETING) and not label_present(greeting, CAPTAIN),
        "choice": selectable(choice, CHOICE),
        "chart": label_present(chart, "Chart") and bool(ports) and ports[0]["text"] == TARGET
                 and ports[0]["inView"] and ports[0]["enabled"],
    }


def journal_matches(frame, log, saved_log):
    return (
        label_present(frame, "Log") and len(log) == 2 and log[-1]["text"] == "You anchor at St John’s · Antigua."
        and all(label_present(frame, row["text"]) for row in log) and saved_log == log
    )


def visual(root, output, capture):
    fixture = output / "content-runtime.speech.career"
    log = json.loads(fixture.read_text(encoding="utf-8"))["career"]["log"]

    def run(case, times, keys, *extra):
        name = "speech-" + case
        saves = output / (name + "-saves")
        saves.mkdir()
        saved = saves / (SAVE + ".career")
        shutil.copyfile(fixture, saved)
        frames, _ = capture(root, output, name, times, keys, (f"--saves={saves}", *extra))
        return frames, json.loads(saved.read_text(encoding="utf-8"))["career"]["log"]

    ordinary, ordinary_log = run(
        "ordinary", ".4,1.2,2,2.9,3.6,4.4,6.2,6.9,7.7,9.7,10.9",
        "focus.Continue@.5,Enter@.85,focus.Tavern@1.3,Enter@1.65,focus.Ask%20the%20bartender@2.1,"
        "Enter@2.5,focus.Introductions@3,Enter@3.9,Escape@4.6,Escape@5,focus.Ask%20the%20bartender@5.35,"
        "Enter@5.8,focus.Introductions@6.35,Enter@7.2,Escape@7.95,Escape@8.4,Escape@8.85,Escape@9.3,"
        "focus.Ship%E2%80%99s%20log@9.85,Enter@10.3",
    )
    resized, large_log = run(
        "large", "1.8,3.4,4.25,5.1,6,6.95,7.6,8.4,10.5,11.7",
        "focus.Options@.5,Enter@.9,focus.Text%20size%3A%20ordinary@1.3,Enter@2.1,"
        "focus.On-screen%20command%20keypad@2.5,focus.Text%20size%3A%20large@2.95,Escape@3.7,"
        "focus.Continue@4.3,Enter@4.7,focus.Tavern@5.25,Enter@5.65,focus.Ask%20the%20bartender@6.1,"
        "Enter@6.5,focus.Introductions@7,Enter@7.9,Escape@8.65,Escape@9.1,Escape@9.55,Escape@10,"
        "focus.Ship%E2%80%99s%20log@10.65,Enter@11.1",
    )
    before, after, *large = resized
    for case, frames, saved_log in (("ordinary", ordinary, ordinary_log), ("large", large, large_log)):
        title, port, tavern, greeting, choice, chart, *repeat, pause, log_frame = frames
        checks = {
            "continue": selectable(title, "Continue\n" + SAVE),
            "port": label_present(port, "St John’s · Antigua  ·  4 March 1690"),
            "tavern": selectable(tavern, "Ask the bartender\nWork, introductions, warrants and shipyards"),
            **visit(greeting, choice, chart),
            "menu": selectable(pause, "Ship’s log"),
            "journal": journal_matches(log_frame, log, saved_log),
        }
        expected = dict.fromkeys(("continue", "port", "tavern", "greeting", "choice", "chart", "menu", "journal"), True)
        if case == "ordinary":
            expected.update(repeat_greeting=True, repeat_choice=True, repeat_chart=True)
            checks.update({"repeat_" + key: value for key, value in visit(*repeat).items()})
        else:
            expected["resize"] = True
            checks["resize"] = selectable(before, "Text size: ordinary") and selectable(after, "Text size: large")
        yield observation(
            f"SYT-030.ui.{case}.conversation", checks, expected,
            f"Continue the Antigua save with {case} text. Check the bartender, introduction, chart, "
            "pause label and both saved journal rows. Ordinary repeats the choice. Large changes size in Options.",
        )

    (rank,), _ = run(
        "rank", "2.4", "focus.Tavern@.5,Enter@.9,focus.Ask%20the%20bartender@1.4,Enter@1.9",
        "--scene=career", f"--open={SAVE}", "--rank=england:1",
    )
    yield observation(
        "SYT-030.ui.rank.greeting", label_present(rank, CAPTAIN) and not label_present(rank, GREETING), True,
        "Stage English rank one on the same save. The bartender now uses the Captain greeting.",
    )
