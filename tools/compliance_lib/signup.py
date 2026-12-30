"""Exercise first-career choices, both embarkation routes and the returning captain."""

import json
import re
import shutil
from urllib.parse import quote

from rendered import observation

FACES = ("Cocked hat", "Headscarf", "Watch cap")
WATCH_CAP = ["portraits/career_woman_2.png"]
LATEST = "Tom Blackwood - latest"
WAR = "The Nine Years’ War sets England, Spain, and the Netherlands against France."
PRESETS = {
    "Landsman": ("0.8", "-10"), "Able Seaman": ("1", "0"),
    "Sea Dog": ("1.16", "+8"), "Terror": ("1.32", "+16"),
}


class Sequence:
    """Fixed frame clock. Name the frames at each action so insertions cannot renumber checks."""

    def __init__(self):
        self.time = .55
        self.keys = []
        self.shots = {}

    def shot(self, name):
        self.shots[name] = f"{self.time:.2f}"
        self.time += .25

    def choose(self, label, focused=None):
        self.keys.append(f"focus.{quote(label)}@{self.time:.2f}")
        self.time += .35
        if focused:
            self.shot(focused)
        self.keys.append(f"Enter@{self.time:.2f}")
        self.time += .60

    def play(self, root, output, capture, name, seed_save=None, extra=()):
        saves = output / (name + "-saves")
        saves.mkdir()
        if seed_save:
            shutil.copyfile(seed_save, saves / seed_save.name)
        frames, _ = capture(root, output, name, ",".join(self.shots.values()), ",".join(self.keys),
                            (f"--saves={saves}", "--seed=7", "--trace-portraits=1", *extra))
        log = (output / (name + ".log")).read_text(encoding="utf-8")
        artwork = re.findall(r"^captain-art (.+)$", log, re.MULTILINE)
        if len(artwork) != len(frames):
            raise ValueError(f"{name}: missing captain texture trace")
        return {key: dict(frame, faces=json.loads(art)) for key, frame, art in zip(self.shots, frames, artwork)}


def labels(frame):
    return [s["text"] for s in frame["labels"] if s["inView"]]


def choices(frame):
    return [s["text"] for s in frame["buttons"] if s["inView"] and s["enabled"]]


def options(frame):
    return [s.partition("\n")[0] for s in choices(frame) if s != "Back"]


def signup_summary(frame):
    # A second visible kit can contradict the expected one even when the saved state is correct.
    rows = [line for line in labels(frame) if re.search(r", \d{4} · ", line)]
    return rows[0] if len(rows) == 1 else ""


def first_visit(frames):
    summary = re.match(r"^Tortuga, (\d+) · (.+) · (.+)\n", signup_summary(frames["defaults"]))
    defaults = observation(
        "CAR-001.ui.first.defaults",
        [int(summary[1]), summary[2], summary[3]] if summary and "A new career" in labels(frames["defaults"]) else [],
        [1690, "Gunnery", "Able Seaman"],
        "First visible signup summary before editing a name in an empty profile. PC year, skill and "
        "experience from English GOG 1.0.2.0 signup initialization at 0x471a40 and the recorded menu.",
    )
    defaults["expected"] = [1660, "Fencing", "Apprentice"]
    yield defaults
    yield observation(
        "CAR-001.ui.first.access",
        [options(frames["Specialty"]), options(frames["Difficulty"])],
        [["Gunnery", "Navigation", "Medicine", "Charm", "Cunning"], list(PRESETS)],
        "Visible, enabled specialties and difficulty levels on the first visit without an existing save.",
    )
    years = frames["Historical era"]
    yield observation(
        "CAR-003.ui.era.options",
        [[s.partition(" — ")[0] for s in options(years)],
         any(text.endswith(WAR) for text in choices(frames["defaults"])),
         any(text.startswith("1690 — ") and text.endswith(WAR) for text in choices(years))],
        [["1600", "1620", "1640", "1660", "1680", "1690"], True, True],
        "Enabled first-career dates and the named combatants in the default and 1690 choice descriptions.",
    )
    yield observation(
        "CAR-006.ui.presets.effects",
        {level: any(text.startswith(level + "\n") and
                    f"Enemy aim and reload ×{factor}. Boarding and shore pressure {step} points." in text
                    for text in choices(frames["Difficulty"])) for level, (factor, step) in PRESETS.items()},
        dict.fromkeys(PRESETS, True),
        "Match aim, reload and signed boarding and shore pressure to each enabled preset before selection.",
    )


def portraits(root, output, capture):
    steps = Sequence()
    steps.choose("New career")
    for gender in ("Man", "Woman"):
        if gender == "Woman":
            steps.choose("Gender")
            steps.choose(gender)
        for face in FACES:
            steps.choose("Portrait")
            if face == FACES[0]:
                steps.shot(gender)
            steps.choose(face)
            steps.shot(gender + face)
    changes = (("Historical era", "1660"), ("Nation", "England"), ("Specialty", "Cunning"),
               ("Difficulty", "Terror"))
    for setting, value in changes:
        steps.choose(setting)
        steps.choose(value)
        steps.shot(setting)
    frames = steps.play(root, output, capture, "signup-portraits")
    result = {}
    for gender in ("Man", "Woman"):
        result[gender] = (options(frames[gender]) == list(FACES) and frames[gender]["faces"] ==
                          [f"portraits/career_{gender.lower()}_{i}.png" for i in range(len(FACES))])
        for index, face in enumerate(FACES):
            frame = frames[gender + face]
            result[gender + " " + face] = (
                frame["faces"] == [f"portraits/career_{gender.lower()}_{index}.png"]
                and "Gender · " + gender in choices(frame) and "Portrait · " + face in choices(frame)
            )
    kit = "Brigantine · 46 hands, 20 guns, 1,000 pesos"
    summaries = ["Gunnery · Able Seaman\nSloop · 48 hands, 12 guns, 950 pesos",
                 "Gunnery · Able Seaman\n" + kit, "Cunning · Able Seaman\n" + kit, "Cunning · Terror\n" + kit]
    for (setting, _), summary in zip(changes, summaries):
        frame = frames[setting]
        result[setting] = frame["faces"] == WATCH_CAP and signup_summary(frame) == "Tortuga, 1660 · " + summary
    yield observation(
        "CAR-005.ui.selection.portraits", result, dict.fromkeys(result, True),
        "Choose all three faces for each gender. Inspect the visible captain texture and check that the "
        "woman in a Watch cap persists as the opening summary changes after four edits.",
    )


def embark(berth, level, preview, first):
    steps = Sequence()
    steps.choose("New career")
    if first:
        steps.shot("defaults")
    for setting, value in (("Gender", "Woman"), ("Portrait", "Watch cap"), ("Historical era", "1660"),
                           ("Nation", "England"), ("Departure", berth), ("Specialty", "Charm"),
                           ("Difficulty", level)):
        steps.choose(setting)
        if first and setting in ("Historical era", "Specialty", "Difficulty"):
            steps.shot(setting)
        steps.choose(value)
    steps.shot("ready")
    if preview:
        steps.choose("Read embarkation papers")
        steps.shot("papers")
        steps.choose("Confirm and begin the career", focused="confirm")
    else:
        steps.choose("Set sail")
    steps.shot("port")
    return steps


def opening(path, towns):
    data = json.loads(path.read_text(encoding="utf-8"))
    state = data["career"]
    ship, = (s for s in data["world"]["ships"] if s["id"] == 0)
    port = state["inPort"]
    return {
        "year": state["startYear"], "calendar": state["calendar"], "port": port,
        "ruler": state["ports"][port]["ruler"] or towns[port]["nation"],
        "name": state["captain"], "profile": state["profile"], "level": state["difficulty"],
        "standing": state["standing"]["england"], "hull": ship["kind"], "crew": ship["crew"],
        "guns": ship["guns"], "cash": state["company"]["fortune"],
        "provisions": state["company"]["cargo"]["provisions"],
    }


def routes(frames, port, level, cash):
    preview = frames["preview"]
    paper = labels(preview["papers"])
    berth = "a free port" if port == "Tortuga" else "a yard under your home flag"
    bonus = " including 500 for Landsman" if level == "Landsman" else ""
    summary = f"{port}, 1660 · Charm · {level}\nBrigantine · 46 hands, 20 guns, {cash:,} pesos"
    origins = [s for s in paper if s.startswith("You sign on at ")]
    profiles = [s for s in paper if s.partition(" · ")[0] in ("Gunnery", "Navigation", "Medicine", "Charm", "Cunning")
                or "Your last day at sea" in s]
    result = {
        "papers": "Embarkation papers" in paper and
                  [s for s in paper if s.startswith("Tom Blackwood · ")] == [f"Tom Blackwood · {port} · 1 March 1660"],
        "allegiance": [s for s in paper if "standing at departure" in s] == ["England · +5 standing at departure."]
                      and len(origins) == 1 and origins[0].startswith(f"You sign on at {berth}."),
        "manifest": [s for s in paper if "tons of provisions" in s] ==
                    ["Brigantine · 46 hands · 20 guns · 10 tons of provisions"],
        "purse": [s for s in paper if "pesos in your purse" in s] == [f"{cash:,} pesos in your purse{bonus}."],
        "profile": profiles == [f"Charm · {level} · Your last day at sea is 31 December 1692."],
        "confirm": "Confirm and begin the career" in choices(preview["confirm"]),
    }
    for route, shots in frames.items():
        action = "Read embarkation papers" if route == "preview" else "Set sail"
        result[route + " summary"] = signup_summary(shots["ready"]) == summary and action in choices(shots["ready"])
        docked = labels(shots["port"])
        totals = [line for line in docked if "Your purse" in line]
        arrivals = [line for line in docked if re.search(r"  ·  \d+ \w+ \d{4}$", line)]
        result[route + " arrival"] = (arrivals == [f"{port}  ·  1 March 1660"] and len(totals) == 1
                                      and f"Your purse {cash:,} pesos · 46 hands · 10/70 t" in totals[0])
    return result


def returning(root, output, capture, save):
    steps = Sequence()
    steps.choose("Continue")
    steps.shot("port")
    steps.choose("Ship’s papers")
    steps.shot("ships")
    reload = steps.play(root, output, capture, "signup-reload", save)
    steps = Sequence()
    steps.choose("Divide")
    steps.choose("Retire today")
    steps.choose("Retire and finish the career")
    steps.shot("epilogue")
    ending = steps.play(root, output, capture, "signup-ending", save,
                        ("--scene=career", "--open=" + LATEST, "--rich=1"))
    ships = labels(reload["ships"])
    final = labels(ending["epilogue"])
    return {
        "reloaded": "Bridgetown · Barbados  ·  1 March 1660" in labels(reload["port"]),
        "ships": "Ships" in ships and "The Good Intent, your flagship" in ships
                 and any(s.startswith("Brigantine.") for s in ships) and reload["ships"]["faces"] == WATCH_CAP,
        "ending": "A Quiet Retirement" in final and "Tom Blackwood  ·  Age 20  ·  1 March 1660" in final
                  and ending["epilogue"]["faces"] == WATCH_CAP,
    }


def visual(root, output, capture):
    yield from portraits(root, output, capture)
    towns = json.loads((root / "game/data/career.json").read_text(encoding="utf-8"))["towns"]
    for case, level, cash in (("able", "Able Seaman", 1000), ("landsman", "Landsman", 1500)):
        for berth, port in (("barbados", "Bridgetown · Barbados"), ("tortuga", "Tortuga")):
            name = case + "-" + berth
            first = name == "able-barbados"
            frames, saves = {}, {}
            for route in ("preview", "direct"):
                scene = f"signup-{name}-{route}"
                steps = embark(port, level, route == "preview", first and route == "preview")
                frames[route] = steps.play(root, output, capture, scene)
                saves[route] = output / (scene + "-saves") / (LATEST + ".career")
            if first:
                yield from first_visit(frames["preview"])
                faces = returning(root, output, capture, saves["preview"])
                for key in ("ready", "papers"):
                    faces[key] = frames["preview"][key]["faces"] == WATCH_CAP
                yield observation(
                    "CAR-005.ui.continuity.watch-cap", faces, dict.fromkeys(faces, True),
                    "The selected texture in setup, Embarkation papers, Ship’s papers after Continue and "
                    "the epilogue. Two copies of the same save. Only the retirement run stages funds.",
                )
            ui = routes(frames, port, level, cash)
            yield observation(
                f"CAR-002.ui.{name}.routes", ui, dict.fromkeys(ui, True),
                f"From empty profiles compare both summaries and arrivals with the dated papers and "
                f"focused confirmation for 1660 England, {port}, {level}.",
            )
            expected = {
                "year": 1660, "calendar": 0, "port": berth, "ruler": "england" if berth == "barbados" else "pirates",
                "name": "Tom Blackwood", "level": "ableSeaman" if case == "able" else "landsman",
                "profile": {"gender": "woman", "portrait": 2, "nation": "england", "specialty": "charm"},
                "standing": 5, "hull": "brigantine", "crew": 46, "guns": 20, "cash": cash, "provisions": 10,
            }
            yield observation(
                f"CAR-004.ui.{name}.saves", {route: opening(path, towns) for route, path in saves.items()},
                {"preview": expected, "direct": expected},
                f"Compare first autosaves after confirming the papers or choosing Set sail at {port}, {level}. "
                "Check patron and local ruler separately, profile, date, flagship and supplies.",
            )
