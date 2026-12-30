"""Exercise the real quit path with a busy .NET finalizer thread and no window or sound."""

import os
from pathlib import Path
import shutil
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "tools/compliance_lib"))
from rendered import run


def verify():
    with TemporaryDirectory() as tmp:
        stage = Path(tmp).resolve()
        for name in ("global.json", "Directory.Build.props", "tools/godot",
                     "game/project.godot", "game/OnTheAccount.csproj"):
            (stage / name).parent.mkdir(exist_ok=True)
            shutil.copy2(ROOT / name, stage / name)
        for name in ("src", "game/scripts", "game/audio"):
            shutil.copytree(ROOT / name, stage / name, ignore=shutil.ignore_patterns("bin", "obj"))
        for name in ("ShutdownProbe.cs", "probe.tscn"):
            shutil.copy2(HERE / name, stage / "game" / name)

        # This scratch project always needs its own assembly with the probe included.
        os.environ.pop("OTA_GODOT_SKIP_BUILD", None)
        output = run(stage, [
            "tools/godot", "--headless", "--audio-driver", "Dummy", "--max-fps", "30",
            "res://probe.tscn", "--", f"--capture={stage}/probe", f"--saves={stage}/saves",
        ], stage / "shutdown.log")
        if "Finalizer drained before tree exit." not in output:
            raise RuntimeError(f"Shutdown probe did not finish\n{output}")
        print("Finalizer drained before tree exit.")


if __name__ == "__main__":
    verify()
