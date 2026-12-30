"""Linux captures must not share Godot's writable user:// shader cache."""

import os
from pathlib import Path
import runpy
import subprocess
import sys
import unittest
from unittest.mock import patch


class CaptureTests(unittest.TestCase):
    def test_overlapping_linux_captures_isolate_and_clean_up_godot_data(self):
        capture = runpy.run_path(str(Path(__file__).resolve().parents[1] / "capture"))["main"]
        roots = []

        def launch(command, *, env, stdin):
            root = Path(env["XDG_DATA_HOME"])
            self.assertTrue(root.is_absolute())
            self.assertNotEqual(root, Path(os.environ["XDG_DATA_HOME"]))
            self.assertNotIn(root, roots)
            roots.append(root)
            cache = root / "godot/app_userdata/On the Account/shader_cache"
            cache.mkdir(parents=True)
            if len(roots) == 1:
                self.assertEqual(capture(["--stress"]), 0)
                self.assertTrue(cache.is_dir())
                self.assertFalse(roots[1].exists())
            return subprocess.CompletedProcess(command, 0)

        with (
            patch.object(sys, "platform", "linux"),
            patch.dict(os.environ, XDG_DATA_HOME="/shared"),
            patch.object(subprocess, "run", side_effect=launch),
        ):
            self.assertEqual(capture(["--stress"]), 0)
            self.assertEqual(os.environ["XDG_DATA_HOME"], "/shared")
        self.assertEqual(len(roots), 2)
        self.assertFalse(roots[0].exists())
