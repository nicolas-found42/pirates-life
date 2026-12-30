"""Replay a pinned checkpoint in the unmodified offline GOG game."""

from contextlib import contextmanager
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import signal
import struct
import subprocess
import sys
from tempfile import TemporaryDirectory
import time
from uuid import uuid4

FIXTURE = "west-a.pirates_savegame"
FIXTURE_SHA256 = "5a1682a470a27f02a50036a6fdbb8772854ffa88b307f32d79b3e946ffc125e1"
# The report inset loses its title and some dialogue choices at widescreen ratios.
VIEWPORT = (1600, 1200)
PNG = b"\x89PNG\r\n\x1a\n"
PROFILE = f"""[User Settings]
SkipIntro = 1
SkipMovie = 1
FullScreen = 1
WindowWidth = {VIEWPORT[0]}
WindowHeight = {VIEWPORT[1]}
MasterVolume = 0.000000
MusicVolume = 0.000000
DanceVolume = 0.000000
SFXVolume = 0.000000
KeypadStatus = 1
WaterDetail = 0
WorldDetail = 1
ObjectDetail = 1
DisplayShadows = 0
TrilinearFiltering = 0
DisableShaders = 1
AdvancedLighting = 0
IsSlowMachine = 1
"""


def digest(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def normalized(text: str) -> str:
    return " ".join(re.findall(r"[a-z0-9]+", text.lower()))


def parse_save(data: bytes) -> dict:
    """Read the Incognito GOG checkpoint, including the active journal and fleet destination."""
    def word(offset):
        if not 0 <= offset <= len(data) - 4:
            raise ValueError("Truncated GOG checkpoint")
        return struct.unpack_from("<I", data, offset)[0]

    end = word(0) + 4
    if not 4 < end <= 1028 or word(end + 8) != 100:
        raise ValueError("Unrecognized GOG checkpoint header")
    description = data[4:end].decode("latin1").split("|")
    if len(description) != 4 or description[:2] != ["Incognito", "(Journeyman)"]:
        raise ValueError("Checkpoint is not the pinned Incognito/Journeyman scenario")
    pos = end + 20
    cities = []
    for _ in range(128):
        size = word(pos)
        if size > 1024 or pos + 12 + size > len(data):
            raise ValueError("Invalid GOG port record size")
        cities.append(data[pos + 4:pos + 4 + size].decode("latin1"))
        pos += 12 + size

    # Build 30927 serializer 0x4014a0. The 1,000 journal slots precede
    # the cursor and fleet destination. Bytes in unused rows are not news.
    ships = pos + 12 + 0xd8
    journal = ships + 0x45c00 + 0x1000 + 0x4a00
    cursor = journal + 28000 + 0x200 + 0x100 + 4 + 0x800 + 0xc0
    destination = word(cursor + 4 + 0x4218c + 0x210c6 + 0x520 + 0x210c6 + 0xc00)
    count = word(cursor)
    if count > 999 or (destination != 0xffffffff and destination >= len(cities)):
        raise ValueError("Invalid GOG journal cursor or fleet destination")
    reports = []
    for index in range(count):
        row = journal + index * 28
        raw = data[row]
        if (raw & 0x7f) not in (0x40, 0x41):
            continue
        city = word(row + 4)
        if city >= len(cities):
            raise ValueError("Invalid GOG silver report city")
        reports.append({"index": index, "rawType": hex(raw), "cityId": city,
                        "city": cities[city], "ticks": word(row + 16)})
    x, y, _, speed = struct.unpack_from("<iiIi", data, ships + 12)
    return {"captain": description[0], "difficulty": description[1].strip("()"),
            "location": description[2], "date": description[3], "ticks": word(pos + 4),
            "journalCount": count, "silverReports": reports,
            "fleetDestination": None if destination == 0xffffffff else cities[destination],
            "position": [x / 1e6, y / 1e6], "rawSpeed": speed, "sha256": digest(data)}


@contextmanager
def interruptible():
    previous = signal.getsignal(signal.SIGTERM)

    def terminate(signum, frame):
        raise SystemExit(128 + signum)

    signal.signal(signal.SIGTERM, terminate)
    try:
        yield
    finally:
        signal.signal(signal.SIGTERM, previous)


class Replay:
    def __init__(self, scratch: Path, evidence: Path, engine: Path, frameworks: Path, helpers: Path):
        self.scratch = scratch
        self.evidence = evidence
        self.engine = engine
        self.helpers = helpers
        self.prefix = scratch / "prefix"
        self.commands = scratch / "cmd"
        self.commands.mkdir()
        self.game = None
        self.saves = []
        self.profile_env = {key: value for key, value in os.environ.items()
                            if not key.startswith(("WINE", "DYLD_", "PIRATES_"))}
        self.profile_env.update(
            WINEPREFIX=str(self.prefix),
            DYLD_FALLBACK_LIBRARY_PATH=f"{frameworks}:{engine / 'lib'}:/usr/lib",
        )
        self.game_env = dict(
            self.profile_env,
            WINEMSYNC="1",
            WINEDLLOVERRIDES="mscoree,mshtml,winemenubuilder.exe=",
            WINEDEBUG="err+all,fixme-all",
            DYLD_INSERT_LIBRARIES=str(helpers / "libpirates_shim.dylib"),
            PIRATES_SHIM_LOG=str(evidence / "shim.log"),
            PIRATES_WINDOW_ALPHA="0.0",
            PIRATES_MOVE_SPACE2="0",
            PIRATES_FRAME_SOCK=str(scratch / "frame.sock"),
        )

    def setup(self, app: Path, initial: bytes):
        # Clone to scratch so game-side relative file writes cannot touch the
        # reference installation. APFS cp -c falls back to an ordinary copy.
        game_dir = self.scratch / "game"
        subprocess.run(["cp", "-cR", str(app), str(game_dir)], check=True, timeout=150)
        shutil.copyfile(self.helpers / "pirates-inputd.exe", self.scratch / "inputd.exe")
        with (self.evidence / "wineboot.log").open("wb") as log:
            def wine(*args):
                subprocess.run([str(self.engine / "bin" / "wine"), *args], env=self.game_env, check=True,
                               stdout=log, stderr=subprocess.STDOUT, timeout=150)

            wine("wineboot", "-u")
            for key, property_name, kind, data in (
                (r"HKCU\Software\Wine\Direct3D", "renderer", "REG_SZ", "gl"),
                (r"HKCU\Software\Wine\Direct3D", "csmt", "REG_DWORD", "1"),
                (r"HKCU\Software\Wine\Mac Driver", "RetinaMode", "REG_SZ", "Y"),
                (r"HKCU\Software\Wine\Mac Driver", "EnableAppNap", "REG_SZ", "N"),
                (r"HKCU\Software\Wine\Mac Driver", "AllowVerticalSync", "REG_SZ", "N"),
                (r"HKCU\Software\Wine\Mac Driver", "CaptureDisplaysForFullscreen", "REG_SZ", "N"),
            ):
                wine("reg", "add", key, "/v", property_name, "/t", kind, "/d", data, "/f")

        users = self.prefix / "drive_c" / "users"
        for profile in users.iterdir():
            if not profile.is_dir() or profile.is_symlink():
                continue
            for child in profile.iterdir():
                if child.is_symlink():
                    child.unlink()
                    child.mkdir()
            for leaf in ("game", "Sid Meier's Pirates!"):
                folder = profile / "Documents" / "My Games" / leaf
                folder.mkdir(parents=True, exist_ok=True)
                (folder / "Config.ini").write_text(PROFILE)
                (folder / "slot1.pirates_savegame").write_bytes(initial)
                self.saves.append(folder / "quick.pirates_savegame")
        if not self.saves:
            raise RuntimeError("Wine did not create a disposable user profile")

        devices = self.prefix / "dosdevices"
        for device in devices.iterdir():
            if device.name not in {"c:", "c::"} and device.is_symlink():
                device.unlink()
        (devices / "t:").symlink_to(self.scratch)
        (self.scratch / "start.bat").write_bytes(
            b'@echo off\r\nstart "" /B "T:\\inputd.exe" "T:\\cmd"\r\ncd /D "T:\\game"\r\n"Pirates!.exe"\r\n'
        )
        with (self.evidence / "wine.log").open("wb") as log:
            self.game = subprocess.Popen(
                [str(self.engine / "bin" / "wine"), "explorer", f"/desktop=PiratesStock,{VIEWPORT[0]}x{VIEWPORT[1]}", "cmd", "/c",
                 r"T:\start.bat"], env=self.game_env, cwd=self.scratch, stdin=subprocess.DEVNULL,
                stdout=log, stderr=subprocess.STDOUT,
            )

    def close(self):
        if self.prefix.is_dir():
            server = str(self.engine / "bin" / "wineserver")
            result = subprocess.run([server, "-k"],
                                    env=self.profile_env, capture_output=True, timeout=25)
            if result.returncode and self.game is not None and self.game.poll() is None:
                raise RuntimeError("Could not stop the disposable Wine prefix")
            subprocess.run([server, "-w"], env=self.profile_env, capture_output=True, check=True, timeout=25)
        if self.game is not None:
            try:
                self.game.wait(timeout=10)
            except subprocess.TimeoutExpired:
                self.game.kill()
                self.game.wait(timeout=5)

    def send(self, command):
        request, pending = self.commands / "cmd.req", self.commands / "cmd.pending"
        acknowledge = self.commands / "cmd.ack"
        acknowledge.unlink(missing_ok=True)
        pending.write_text(command + "\n")
        pending.replace(request)
        until = time.monotonic() + 8
        while time.monotonic() < until:
            if acknowledge.exists():
                text = acknowledge.read_text().strip()
                acknowledge.unlink()
                return text
            time.sleep(.045)
        raise RuntimeError("Isolated Wine input daemon did not acknowledge a command")

    def input(self, command):
        status = self.send("status")
        size = re.search(r"\bw=(\d+) h=(\d+)\b", status)
        if (not re.search(r"hwnd=0*[1-9a-f]", status, re.IGNORECASE) or "Pirates!" not in status
                or not size or tuple(map(int, size.groups())) != VIEWPORT):
            raise RuntimeError("Input refused because the isolated Windows game window was not identified")
        if not self.send(command).startswith("ok "):
            raise RuntimeError("Isolated Wine rejected input")

    def key(self, name):
        self.input(f"burst {name}@0.16")

    def screen(self, name, expect, *, seconds=35):
        frame = self.evidence / f"{name}.png"
        # Use only the game's published IOSurface. The receiver is a CLI and
        # never opens a host viewer or captures the user's desktop.
        until = time.monotonic() + seconds
        while time.monotonic() < until:
            frame.unlink(missing_ok=True)
            result = subprocess.run([str(self.helpers / "frame_snap"), str(self.scratch / "frame.sock"),
                                     str(frame), "1.7"], capture_output=True, timeout=9)
            if result.returncode or not frame.exists():
                continue
            with frame.open("rb") as stream:
                header = stream.read(24)
            if not header.startswith(PNG) or struct.unpack_from(">II", header, 16) != VIEWPORT:
                raise RuntimeError("IOSurface receiver did not produce the expected full game viewport")
            rows = json.loads(subprocess.check_output(
                [str(self.helpers / "vision_ocr"), str(frame)], timeout=15, text=True,
            ))
            text = "\n".join(row["text"] for row in rows)
            frame.with_suffix(".txt").write_text(text + "\n")
            if expect(normalized(text)):
                return rows
        raise RuntimeError(f"Timed out waiting for the rendered {name} state")

    def save_after(self, initial):
        self.key("shift+s")
        until = time.monotonic() + 16
        while time.monotonic() < until:
            for path in self.saves:
                if path.is_file() and path.stat().st_size > 100_000:
                    checkpoint = parse_save(path.read_bytes())
                    if checkpoint["ticks"] > initial["ticks"] and checkpoint["position"] != initial["position"]:
                        return checkpoint
            time.sleep(.2)
        raise RuntimeError("No advancing stock quicksave appeared in the isolated career folder")


def keyboard_select(replay, name, visible, match, entries, *, preview=None):
    # The stock widescreen mouse hit zones do not align with the rendered rows.
    # Use the yellow guest selection and confirm only after two matching reads.
    confirmed = False
    for _ in range(10):
        rows = replay.screen(name, visible, seconds=12)
        choices = [row for row in rows if match(normalized(row["text"]))]
        if len(choices) != 1:
            raise RuntimeError(f"Expected exactly one {name} target, found {len(choices)}")
        target = choices[0]
        if target["yellow"] >= .08:
            if confirmed and (preview is None or preview(normalized(" ".join(row["text"] for row in rows)))):
                replay.key("Return")
                return rows
            confirmed = True
            continue
        confirmed = False
        selected = [row for row in rows if row["yellow"] >= .08 and entries(normalized(row["text"]))]
        current = max(selected, key=lambda row: row["yellow"], default=None)
        replay.key("Up" if current and current["cy"] > target["cy"] else "Down")
    raise RuntimeError(f"Could not verify the yellow {name} selection")


def menu_visible(text):
    return "load a game" in text and ("main menu" in text or "system options" in text)


def at_sea(text):
    return "knots" in text and ("crew" in text or "fame" in text)


def play(replay: Replay, initial: dict) -> dict:
    opening = replay.screen("opening", lambda text: menu_visible(text) or "live the line" in text, seconds=100)
    if not menu_visible(normalized(" ".join(row["text"] for row in opening))):
        replay.key("space")
    keyboard_select(replay, "main-menu", menu_visible, lambda text: "load a game" in text,
                    lambda text: any(word in text for word in ("play sid", "load a game", "system options", "visit the", "view credits", "quit")))
    keyboard_select(replay, "load-list", lambda text: "slot" in text and "cancel" in text,
                    lambda text: re.search(r"\bslot\s*[1il]\b", text),
                    lambda text: bool(re.search(r"\bslot\s*\w+\b|\bcancel\b", text)),
                    preview=lambda text: all(term in text for term in ("incognito", "journeyman", "guadeloupe")))
    replay.screen("at-sea", at_sea, seconds=45)

    replay.key("F4")
    replay.screen("captains-log", lambda text: "captainslog" in text.replace(" ", "")
                  and "visited the town of guadeloupe" in text)
    replay.key("Escape")
    replay.screen("sea-after-log", at_sea)

    replay.key("F8")
    replay.screen("pirate-o-pedia", lambda text: ("abaft" in text and "barque" in text and "cannon" in text)
                  or "pirate o pedia" in text or "pirateopedia" in text)
    replay.key("Escape")
    replay.screen("sea-after-reference", at_sea)
    return replay.save_after(initial)


def run(root: Path, output: Path) -> dict:
    """Return live observations and remove the standalone profile and installation copy."""
    if sys.platform != "darwin":
        raise RuntimeError("The stock replay requires the local macOS CrossOver and IOSurface capture helper")
    root, output = root.resolve(), output.resolve()
    catalog = json.loads((root / "compliance" / "reference" / "pc.json").read_text())
    app = Path(os.environ.get("OTA_PC_STOCK_APP", str(root / "resources/pirates-gog/installed"))).expanduser().resolve()
    app_hash = digest((app / "Pirates!.exe").read_bytes())
    if app_hash != catalog["files"]["gogExecutable"]["sha256"] or not (app / "Assets" / "Pak0.FPK").is_file():
        raise ValueError("Install must be the complete audited offline GOG build 1.0.2.0 (30927)")
    default_fixture = root / "resources/pirates-gog/checkpoints" / FIXTURE
    fixture = Path(os.environ.get("OTA_PC_STOCK_FIXTURE", str(default_fixture))).expanduser().resolve()
    starting_bytes = fixture.read_bytes()
    if digest(starting_bytes) != FIXTURE_SHA256:
        raise ValueError("Replay requires the pinned synthetic west-a checkpoint. Personal saves are not accepted.")
    initial = parse_save(starting_bytes)

    runtime = root / "resources/pirates-gog/runtime"
    engine = Path(os.environ.get("PIRATES_CX_BUNDLE", str(runtime / "wswine.bundle"))).resolve()
    frameworks = Path(os.environ.get("PIRATES_CX_FRAMEWORKS", str(runtime / "Frameworks"))).resolve()
    helpers = Path(os.environ.get("OTA_PC_STOCK_HELPERS", str(runtime / "helpers"))).resolve()
    prerequisites = [engine / "bin/wine", engine / "bin/wineserver",
                     *(helpers / name for name in ("libpirates_shim.dylib", "pirates-inputd.exe", "frame_snap", "vision_ocr"))]
    if not frameworks.is_dir() or not all(path.is_file() for path in prerequisites):
        raise ValueError("The original-game CrossOver frameworks, binaries or local capture helpers are missing")
    helper_hashes = {path.name: digest(path.read_bytes()) for path in prerequisites}
    run_id = f"ota-stock-{uuid4().hex[:12]}"
    evidence = output / run_id
    evidence.mkdir(parents=True)
    started = datetime.now(timezone.utc).isoformat()
    try:
        # The frame helper uses an AF_UNIX path with a fixed-size address field.
        with interruptible(), TemporaryDirectory(prefix="ota-stock-", dir="/private/tmp") as tmp:
            replay = Replay(Path(tmp).resolve(), evidence, engine, frameworks, helpers)
            try:
                replay.setup(app, starting_bytes)
                checkpoint = play(replay, initial)
            finally:
                replay.close()
    except BaseException as error:
        (evidence / "failure.txt").write_text(str(error) + "\n")
        raise
    if digest(fixture.read_bytes()) != FIXTURE_SHA256 or digest((app / "Pirates!.exe").read_bytes()) != app_hash:
        raise RuntimeError("The reference inputs changed during replay")
    return {
        "status": "PASSED", "startedAt": started, "auditCommit": catalog["auditCommit"],
        "reference": {"edition": "GOG Windows English offline", "version": "1.0.2.0", "build": 30927,
                      "executableSha256": app_hash, "fixture": FIXTURE, "runnerSha256": helper_hashes,
                      "clock": "unmodified", "display": list(VIEWPORT), "audio": "muted profile and intercepted output",
                      "runtime": "hidden CrossOver Wine desktop with IOSurface readback"},
        "observations": [
            {"id": "SYT-001.stock.title-load", "actual": "Stock Main Menu to Load screen", "frame": f"{run_id}/main-menu.png"},
            {"id": "SYT-033.stock.f4", "actual": "Captain's Log", "frame": f"{run_id}/captains-log.png"},
            {"id": "SYT-033.stock.f8", "actual": "Pirate-o-pedia", "frame": f"{run_id}/pirate-o-pedia.png"},
            {"id": "SYT-006.stock.quicksave", "initial": initial, "actual": checkpoint},
        ],
        "limitations": ["One English GOG checkpoint and the named UI paths only.",
                        "Intro movies and sound are disabled in the disposable profile.",
                        "Save clock advance is functional evidence, not a speed or determinism benchmark.",
                        "This live reference replay does not contribute to the primary behavioral locks."],
        "artifactDirectory": str(evidence),
    }
