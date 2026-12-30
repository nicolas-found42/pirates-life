"""Exercise menu input and scroll restoration in a disposable headless game."""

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
        for name in ("global.json", "Directory.Build.props", "tools/godot"):
            (stage / name).parent.mkdir(exist_ok=True)
            shutil.copy2(ROOT / name, stage / name)
        for name in ("src", "game"):
            shutil.copytree(ROOT / name, stage / name, ignore=shutil.ignore_patterns(".godot", "bin", "obj"))
        for name in ("MenuProbe.cs", "menus.tscn"):
            shutil.copy2(HERE / name, stage / "game" / name)

        os.environ.pop("OTA_GODOT_SKIP_BUILD", None)
        output = run(stage, [
            "tools/godot", "--headless", "--audio-driver", "Dummy", "--fixed-fps", "60",
            "--resolution", "1440x900", "res://menus.tscn", "--",
            f"--capture={stage}/probe", f"--saves={stage}/saves", "--shots=600",
            '--options={"teaching":false,"textSize":1.5}',
        ], stage / "menus.log")
        if "Menu checks passed." not in output:
            raise RuntimeError(f"Menu probe did not finish\n{output}")
        print(output)


if __name__ == "__main__":
    verify()
