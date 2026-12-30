"""Unit and invalidation tests for the deterministic .NET probe build cache."""

from __future__ import annotations

import os
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

try:
    from . import build_cache
except ImportError:
    import build_cache


class BuildCacheTests(unittest.TestCase):
    def setUp(self):
        td = tempfile.TemporaryDirectory(prefix="ota-build-cache-test-")
        self.addCleanup(td.cleanup)
        self.tmp = Path(td.name).resolve()
        self.root = self.tmp / "repo"
        (self.root / ".git").mkdir(parents=True)
        (self.root / "global.json").write_text('{"sdk":{"version":"10.0.100"}}\n', encoding="utf-8")
        (self.root / "src/OnTheAccount.Sim").mkdir(parents=True)
        (self.root / "src/OnTheAccount.Sim/Sim.cs").write_text("class Sim {}\n", encoding="utf-8")
        (self.root / "tests/FakeCompliance").mkdir(parents=True)
        (self.root / "tests/FakeCompliance/FakeCompliance.csproj").write_text("<Project />\n", encoding="utf-8")
        (self.root / "tests/FakeCompliance/Program.cs").write_text("class P {}\n", encoding="utf-8")
        (self.root / "game/data").mkdir(parents=True)
        (self.root / "game/data/ships.json").write_text('{"sloop":12}\n', encoding="utf-8")

    def _fake_build(self, builds: list[Path]):
        def builder(root: Path, project: Path, artifacts: Path, configuration: str) -> None:
            builds.append(artifacts)
            out = artifacts / "bin" / project.stem / configuration.lower()
            out.mkdir(parents=True, exist_ok=True)
            sim_text = (root / "src/OnTheAccount.Sim/Sim.cs").read_text(encoding="utf-8")
            (out / "OnTheAccount.Tests.dll").write_text(sim_text, encoding="utf-8")

        return builder

    def test_cache_reuses_binary_and_invalidates_on_source_or_data_change(self):
        builds: list[Path] = []
        out1 = self.tmp / "out1"
        out2 = self.tmp / "out2"
        out1.mkdir()
        out2.mkdir()

        with (
            patch.object(build_cache, "dotnet_version", return_value="10.0.100"),
            patch.object(build_cache, "_run_dotnet_build", side_effect=self._fake_build(builds)),
            patch.dict(os.environ, {}, clear=False),
        ):
            os.environ.pop("COMPLIANCE_FORCE_COLD", None)
            os.environ.pop("COMPLIANCE_NO_BUILD_CACHE", None)
            os.environ.pop("COMPLIANCE_BUILD_CACHE", None)

            first = build_cache.ensure_built(
                self.root,
                "fake",
                "tests/FakeCompliance/FakeCompliance.csproj",
                output=out1,
                copy_game_data=True,
            )
            self.assertEqual(len(builds), 1)
            self.assertEqual((first.parent / "data/ships.json").read_text(encoding="utf-8"), '{"sloop":12}\n')

            # Second call with identical inputs must hit cache with zero rebuilds.
            second = build_cache.ensure_built(
                self.root,
                "fake",
                "tests/FakeCompliance/FakeCompliance.csproj",
                output=out2,
                copy_game_data=True,
            )
            self.assertEqual(len(builds), 1)
            self.assertEqual(first, second)

            # Mutating game/data must invalidate and copy updated JSON.
            (self.root / "game/data/ships.json").write_text('{"sloop":14}\n', encoding="utf-8")
            third = build_cache.ensure_built(
                self.root,
                "fake",
                "tests/FakeCompliance/FakeCompliance.csproj",
                output=out2,
                copy_game_data=True,
            )
            self.assertEqual(len(builds), 2)
            self.assertNotEqual(first, third)
            self.assertEqual((third.parent / "data/ships.json").read_text(encoding="utf-8"), '{"sloop":14}\n')

            # Mutating Sim source must invalidate and recompile.
            (self.root / "src/OnTheAccount.Sim/Sim.cs").write_text("class Sim { int x = 1; }\n", encoding="utf-8")
            fourth = build_cache.ensure_built(
                self.root,
                "fake",
                "tests/FakeCompliance/FakeCompliance.csproj",
                output=out2,
                copy_game_data=True,
            )
            self.assertEqual(len(builds), 3)
            self.assertIn("int x = 1", fourth.read_text(encoding="utf-8"))

            # Force-cold bypasses cache and builds directly inside output.
            with patch.dict(os.environ, {"COMPLIANCE_FORCE_COLD": "1"}):
                cold = build_cache.ensure_built(
                    self.root,
                    "fake",
                    "tests/FakeCompliance/FakeCompliance.csproj",
                    output=out2,
                    copy_game_data=True,
                )
            self.assertEqual(len(builds), 4)
            self.assertTrue(cold.is_relative_to(out2))

    def test_snapshot_without_git_uses_isolated_obj_when_sharing_binary_cache(self):
        snapshot = self.tmp / "snapshot"
        (snapshot / "global.json").parent.mkdir(parents=True)
        (snapshot / "global.json").write_text('{"sdk":{"version":"10.0.100"}}\n', encoding="utf-8")
        (snapshot / "src/OnTheAccount.Sim").mkdir(parents=True)
        (snapshot / "src/OnTheAccount.Sim/Sim.cs").write_text("class Sim {}\n", encoding="utf-8")
        (snapshot / "tests/FakeCompliance").mkdir(parents=True)
        (snapshot / "tests/FakeCompliance/FakeCompliance.csproj").write_text("<Project />\n", encoding="utf-8")
        (snapshot / "tests/FakeCompliance/Program.cs").write_text("class P {}\n", encoding="utf-8")

        shared_cache = self.tmp / "shared-cache"
        out = self.tmp / "snap-out"
        out.mkdir()
        builds: list[Path] = []
        with (
            patch.object(build_cache, "dotnet_version", return_value="10.0.100"),
            patch.object(build_cache, "_run_dotnet_build", side_effect=self._fake_build(builds)),
            patch.dict(os.environ, {"COMPLIANCE_BUILD_CACHE": str(shared_cache)}),
        ):
            first = build_cache.ensure_built(
                snapshot,
                "fake",
                "tests/FakeCompliance/FakeCompliance.csproj",
                output=out,
            )
            self.assertEqual(len(builds), 1)
            # Snapshot builds keep MSBuild obj inside output, never in shared_cache/msbuild.
            self.assertTrue(builds[0].is_relative_to(out))
            # A second snapshot with identical bytes reuses the compiled bin without rebuilding.
            second = build_cache.ensure_built(
                snapshot,
                "fake",
                "tests/FakeCompliance/FakeCompliance.csproj",
                output=out,
            )
            self.assertEqual(len(builds), 1)
            self.assertEqual(first, second)


if __name__ == "__main__":
    unittest.main()
