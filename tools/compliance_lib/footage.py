"""Keep only the frame and public UI state of each scripted scene in the report."""

from catalog import load, require
from engine import dump

# Prefixes of DevCapture manifests. Some scenes share a single sequence of inputs.
SCENES = {
    "rendered/controller": "SYT-005",
    "rendered/shared-helm": "SYT-031.ui.helm",
    "rendered/keyboard": "SYT-028.ui SYT-033",
    "rendered/silver-convoy": "WLD-050.ui.sea-convoy",
    "rendered/silver-convoy-aged": "WLD-050.ui.aged-convoy",
    "content-services": "PRS-006 PRS-007 PRS-015",
    "content-trade": "PRS-009 PRS-010",
    "content-book": "SYT-018 SYT-019 SYT-021",
    "content-sailing-guide": "SYT-027.ui",
    **{f"speech-{case}": f"SYT-030.ui.{case}" for case in ("ordinary", "large", "rank")},
    **{f"market-{case}": f"SYT-048.ui.{case}" for case in ("neutral", "governor", "seedling", "reload")},
    "signup-portraits": "CAR-005.ui.selection",
    "signup-reload": "CAR-005.ui.continuity",
    "signup-ending": "CAR-005.ui.continuity",
    **{
        f"signup-{case}-{route}": f"CAR-002.ui.{case} CAR-004.ui.{case}" + (
            " CAR-001.ui.first CAR-003.ui.era CAR-005.ui.continuity CAR-006.ui.presets"
            if case == "able-barbados" and route == "preview" else ""
        )
        for case in ("able-barbados", "able-tortuga", "landsman-barbados", "landsman-tortuga")
        for route in ("preview", "direct")
    },
    "content-options": "PRS-028 SYT-011 SYT-014 SYT-016",
    "content-log": "SYT-028.content",
    "presentation/signup": "PRS-001",
    "presentation/sea-battle": "PRS-002 PRS-003 SYT-003",
    "presentation/fitting": "SYT-010",
    "presentation/display": "SYT-012 SYT-013 PRS-036",
    "encounters/storm-lively": "PRS-043 WLD-088",
    "encounters/storm-calm": "PRS-043 WLD-088",
    **{
        f"encounters/rehearsal-{score}": "ACN-135 ACN-136 ACN-137 PRS-025"
        for score in ("poor", "passing", "perfect")
    },
    **{f"rendered/{case}": f"WLD-101.ui.{case}" for case in ("clear", "farther", "nearest", "negative")},
}


def collect(folder, output, observations):
    """Bind artifacts from this invocation only. Never publish saves or raw engine logs."""
    evidence = {}
    for scene, owners in SCENES.items():
        trace = scene + ".json"
        states = load(folder / trace)
        require(
            states
            and all(
                set(frame) == {"buttons", "labels", "controller", "purse", "dispatches"} for frame in states
            ),
            f"unexpected capture state for {scene}",
        )
        dump(output / "frames" / trace, states)
        paths = ["frames/" + trace]
        for i in range(1, len(states) + 1):
            frame = f"{scene}-{i}.png"
            (folder / frame).replace(output / "frames" / frame)
            paths.append("frames/" + frame)
        for item in observations:
            if any(item["id"].startswith(owner + ".") for owner in owners.split()):
                evidence.setdefault(item["id"], []).extend(paths)
    require(len(evidence) == len(observations), "missing screenshot binding")
    return evidence
